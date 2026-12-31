using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Dream;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Loading;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.Dream;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Loading;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.UI.PlanetaryConquest;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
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
    ///     * Deck 3: Cozinha unificada + Quarto do Capitão & Cabines -> descanso direto com fade rápido (0.5s) e restauração 100% HP/MP da equipe.
    /// </summary>
    public sealed class MotherShipInteriorRuntimeController : MonoBehaviour
    {
        [Header("Câmera Principal & Estado Inicial")]
        public Camera ShipCamera;
        public MotherShipDeckLevel ActiveDeck = MotherShipDeckLevel.Level2_EngineRoom;
        public float HeroMoveSpeed = 2.7f;

        /// <summary>Velocidade base × Speed do herói (Fluxo de Movimento, +1%/pt, teto +30%).</summary>
        public float EffectiveHeroMoveSpeed => HeroMoveSpeed * (_session != null ? _session.HeroMovementSpeedMultiplier : 1f);
        public float InteractionRadiusMeters = 3.55f;
        /// <summary>Raio em que a trava de visual procura o modelo de um ponto interagível da nave.</summary>
        public const float ShipSpotVisualRadiusMeters = 2.5f;
        private const string ModalGateOwner = "MotherShipInteriorRuntimeController";
        private const float DwarfInteractionRadiusMeters = 5.35f;
        private const float ClickArriveDistanceMeters = 0.28f;
        private const float WalkSpeedMultiplier = 0.52f;
        private const float SprintSpeedMultiplier = 1.38f;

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

        private const string ElevatorPromptPt = "Teletransporte Quântico (Escolher Convés: 1 · 2 · 3 · 4 (Hangar 360°))";
        private const string ElevatorPromptEn = "Quantum Teleport (Choose Deck: 1 · 2 · 3 · 4 (360° Hangar))";

        private static PlanetDiscover.Core.GameLanguage ActiveUiLanguage =>
            PlanetDiscover.Core.LocalizationCatalog.ActiveLanguage;

        private static string TLoc(string pt, string en) =>
            PlanetDiscover.Core.LocalizationCatalog.T(pt, en, ActiveUiLanguage);

        private static string TLocFmt(string pt, string en, params object[] args)
        {
            string pattern = TLoc(pt, en);
            if (args == null || args.Length == 0)
                return pattern;
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        private static string TConquestOrLoc(string key, string pt, string en)
        {
            string val = ConquestLocalization.Get(ActiveUiLanguage, key, string.Empty, string.Empty);
            if (!string.IsNullOrEmpty(val) && !string.Equals(val, key, StringComparison.Ordinal))
                return val;
            return TLoc(pt, en);
        }

        private sealed class InteractableSpot
        {
            public string Id;
            public string Label;
            public string LabelEn;
            public MotherShipDeckLevel Deck;
            public Vector3 WorldPos;
            public Vector3 PromptWorldPos;
            public float CustomInteractionRadius;
            public float ClickPickRadius = 1.35f;
            public Vector3[] ExtraClickAnchors;
            public bool RequiresDwarf;
            public Action OnInteract;

            public float EffectiveRadius(float defaultRadius) =>
                CustomInteractionRadius > 0.1f ? CustomInteractionRadius : defaultRadius;
        }

        private GameSession _session;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _currentFloorY = 0.232f;
        private float _heroJumpOffsetY;
        private float _heroJumpVelocityY;
        private const float HeroJumpVelocity = 7.0f;
        private const float HeroJumpGravity = 22.0f;
        private PetCompanionController _petController;
        private DwarfBlacksmithLivingController _livingDwarf;
        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _dwarfBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(1);
        public PetCompanionController PetController => _petController;
        public DwarfBlacksmithLivingController LivingDwarf => _livingDwarf;

        private GameObject _deck1RoomRoot;
        private GameObject _deck2RoomRoot;
        private GameObject _deck3RoomRoot;
        private MotherShipDeckNavBounds _activeNavBounds;
        private readonly List<InteractableSpot> _interactables = new List<InteractableSpot>();
        private InteractableSpot _currentNearestSpot;

        // Navegação Clique-para-Andar / Clique-para-Interagir + Câmera Dinâmica Suave
        private bool _hasClickMoveTarget;
        private Vector3 _clickMoveTarget;
        private InteractableSpot _pendingInteractSpot;
        private float _clickMoveStuckTimer;
        private Vector3 _lastClickProgressPos;
        private GameObject _clickTargetRing;
        private Material _clickTargetRingMat;
        private float _clickRingPulse;

        private Vector3 _deckBaseCamPos;
        private Vector3 _deckBaseCamTarget;
        private float _deckBaseFov;
        private float _cameraZoomOffsetDeg;
        private bool _hasDeckCameraAnchor;

        // UI & Modais reais
        private UIThemeAndPanelManager _uiTheme;
        private CombatFloatingFeedbackController _feedback;
        private DwarfMerchantAndBlacksmithModal _dwarfModal;
        private SaveSlotsModalPanel _saveSlotsPanel;
        private CheckpointBannerUI _checkpointBanner;
        private MotherShipQuantumAndCommsModal _shipInfoModal;
        private PlanetaryConquestBriefingModalView _conquestBriefingModal;

        // HUD minimalista + Modais nativos da Nave (Mapa Estelar, Elevador & Diálogo da Tripulação)
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _deckBannerText;
        private Text _promptText;
        private Text _toastText;
        private HudQuestTrackerCard _questTrackerCard;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private System.Action _shipPromptClick;
        private float _toastTimer;

        private const string SpaceFlightBannerResourcePath = "Textures/UI/MotherShip/space_flight_launch_banner";
        private GameObject _starMapOverlay;
        private Transform _starMapListRoot;
        private Texture2D _spaceFlightBannerTex;
        private MotherShipElevatorModalView _elevatorModal;
        private KitchenCookingModalView _kitchenModal;

        // Descanso direto nas Cabines (Deck 3): fade rápido (0.5s) + pulso VFX curto sem abrir modal de conversa
        private const float CabinRestFadeTotalDuration = 0.50f;
        private UnityEngine.UIElements.VisualElement _cabinRestFadeVeil;
        private float _cabinRestFadeElapsed = -1f;
        private GameObject _cabinRestVfxRing;
        private Material _cabinRestVfxMat;
        private float _cabinRestVfxTimer;

        public Transform HeroTransform => _heroActor;
        public GameObject Deck1RoomRoot => _deck1RoomRoot;
        public GameObject Deck2RoomRoot => _deck2RoomRoot;
        public GameObject Deck3RoomRoot => _deck3RoomRoot;
        public Animator HeroAnimator => _heroActor != null ? _heroActor.GetComponentInChildren<Animator>(true) : null;
        public HeroAnimationController HeroAnimatorController => _heroRig?.AnimatorController;
        public float CurrentHeroGroundY => _currentFloorY;
        public float CurrentHeroGroundDelta => _heroActor != null
            ? HeroRuntimeSpawnAndLocomotion.ComputeGroundFootDelta(_heroActor, _currentFloorY)
            : 0f;
        public string ActiveNearestInteractableId => _currentNearestSpot != null ? _currentNearestSpot.Id : "";
        /// <summary>Lei de Câmera: dentro da Nave-Mãe a câmera é sempre fixa (cenário interno pequeno); no mundo aberto a câmera é livre.</summary>
        public bool IsFixedInteriorCamera => true;
        public bool IsDwarfWorkshopModalOpen => _dwarfModal != null && _dwarfModal.IsOpen;
        public bool IsElevatorModalOpen => _elevatorModal != null && _elevatorModal.IsOpen;
        public bool IsKitchenModalOpen => _kitchenModal != null && _kitchenModal.IsOpen;
        public bool IsShipInfoModalOpen => _shipInfoModal != null && _shipInfoModal.IsOpen;
        public bool IsConquestBriefingModalOpen =>
            (_conquestBriefingModal != null && _conquestBriefingModal.IsOpen)
            || UIInputBlocker.IsModalOpenFor(PlanetaryConquestBriefingModalView.InputOwner);
        public DreamReturnTicket LastCaptainCabinDreamTicket { get; private set; }
        public bool LastSleepEnteredDreamWorld { get; private set; }
        public bool LastCabinRestCompletedDirect { get; private set; }
        public string LastToastMessage { get; private set; }
        private bool _dreamPreloadRegistered;
        private bool _shipCheckpointAutoSavedInRange;
        private const float ShipCheckpointAutoTriggerRadiusMeters = 3.8f;
        private const float ShipCheckpointRearmRadiusMeters = 6.2f;

        private bool IsAnyModalOpen =>
            (_dwarfModal != null && _dwarfModal.IsVisibleOrClosing) || // fechando ainda segura o input
            (_saveSlotsPanel != null && _saveSlotsPanel.IsVisibleOrClosing) ||
            (_starMapOverlay != null && _starMapOverlay.activeSelf) ||
            IsShipInfoModalOpen ||
            IsConquestBriefingModalOpen ||
            (_elevatorModal != null && _elevatorModal.IsOpen) ||
            (_kitchenModal != null && _kitchenModal.IsOpen) ||
            (GetComponent<GameplayUiRuntime>() != null && GetComponent<GameplayUiRuntime>().IsBlockingWorld()) ||
            HudShortcutsMenu.IsAnyBlockingInput;

        private void OnEnable()
        {
            SplitCharacterModalPanel.OnUnitEquipmentChanged += OnModalUnitEquipmentChanged;
            LevelUpCelestialVfxController.RegisterTargetResolver(ResolveLevelUpTarget);
            EquipmentVisualSyncWatcher.Attach(gameObject,
                () => _session != null && _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null,
                OnModalUnitEquipmentChanged);
        }

        private void OnDisable()
        {
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            SplitCharacterModalPanel.OnUnitEquipmentChanged -= OnModalUnitEquipmentChanged;
            LevelUpCelestialVfxController.UnregisterTargetResolver(ResolveLevelUpTarget);
            UnregisterDreamPreloadSource();
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            // Cursor: a Nave sempre quer o cursor do jogo visível; ao sair devolve o controle para a próxima cena.
            GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, false);
            if (Application.isPlaying) GameCursorTheme.SetSoftwareCursorDesired(false);
        }

        private bool ResolveLevelUpTarget(CombatUnitState unit, out Transform target, out float footOffsetY)
        {
            target = null;
            footOffsetY = 0f;
            if (unit == null || _heroActor == null || _session == null || _session.PlayerSquad == null || _session.PlayerSquad.Count == 0)
                return false;
            if (ReferenceEquals(_session.PlayerSquad[0], unit)
                || string.Equals(_session.PlayerSquad[0]?.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase))
            {
                target = _heroActor;
                footOffsetY = _heroRig != null ? _heroRig.FootOffsetY : 0f;
                return true;
            }
            return false;
        }

        private void OnModalUnitEquipmentChanged(CombatUnitState unit)
        {
            if (unit == null || _session == null || _session.PlayerSquad == null || _session.PlayerSquad.Count == 0)
                return;
            if (!ReferenceEquals(_session.PlayerSquad[0], unit)
                && !string.Equals(_session.PlayerSquad[0]?.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase))
                return;
            RefreshLiveHeroEquipment(_session);
            UpdatePetCompanion(0f);
        }

        private const string ShipCursorOwner = "mothership-modal";
        private bool _savedMotherShipFog;
        private bool _prevMsFogEnabled;
        private FogMode _prevMsFogMode;
        private Color _prevMsFogColor;
        private float _prevMsFogDensity;
        private Light _deck1KeyShadowSpot;
        private Light _deck2KeyShadowSpot;
        private Light _deck3KeyShadowSpot;

        private void OnDestroy()
        {
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            RestoreMotherShipFog();
            if (_cabinRestFadeVeil != null)
            {
                _cabinRestFadeVeil.RemoveFromHierarchy();
                _cabinRestFadeVeil = null;
            }
            if (_cabinRestVfxRing != null)
            {
                if (Application.isPlaying) Destroy(_cabinRestVfxRing);
                else DestroyImmediate(_cabinRestVfxRing);
                _cabinRestVfxRing = null;
            }
            if (_cabinRestVfxMat != null)
            {
                if (Application.isPlaying) Destroy(_cabinRestVfxMat);
                else DestroyImmediate(_cabinRestVfxMat);
                _cabinRestVfxMat = null;
            }
            if (_clickTargetRing != null)
            {
                if (Application.isPlaying) Destroy(_clickTargetRing);
                else DestroyImmediate(_clickTargetRing);
                _clickTargetRing = null;
            }
            if (_clickTargetRingMat != null)
            {
                if (Application.isPlaying) Destroy(_clickTargetRingMat);
                else DestroyImmediate(_clickTargetRingMat);
                _clickTargetRingMat = null;
            }
            _worldPrompt.Dispose();
        }

        private void RestoreMotherShipFog()
        {
            if (!_savedMotherShipFog) return;
            RenderSettings.fog = _prevMsFogEnabled;
            RenderSettings.fogMode = _prevMsFogMode;
            RenderSettings.fogColor = _prevMsFogColor;
            RenderSettings.fogDensity = _prevMsFogDensity;
            _savedMotherShipFog = false;
        }

        private void Start()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec; // DS-215: mesma velocidade em todos os mapas
            // cena pré-carregada errada sendo descartada sob o loading (t547u): não inicializa
            if (PlanetDiscover.Presentation.Loading.LoadingPreloadDirector.SuppressSceneInitialization) { enabled = false; return; }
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
            bool korrAbandonedInit = _session.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
            if (korrAbandonedInit && _session.Journey != null)
                _session.Journey.MotherShipQuestTalkedToDwarf = true;
            _session.Journey?.EnsureDwarfForgeMissionStartedAfterChapter02(korrAbandonedInit);
            _session.SynchronizeChronologicalStoryProgress();
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "MotherShipInteriorRuntimeController.Start");

            if (_session.ActiveMotherShipDeck == MotherShipDeckLevel.Level1_Cockpit ||
                _session.ActiveMotherShipDeck == MotherShipDeckLevel.Level2_EngineRoom ||
                _session.ActiveMotherShipDeck == MotherShipDeckLevel.Level3_CrewQuarters)
            {
                ActiveDeck = _session.ActiveMotherShipDeck;
            }

            // Acordou do Mundo dos Sonhos (Scene_DreamWorld): volta ao Deck 3 e à pose exata diante do Quarto do Capitão
            bool wakingFromDream = TryConsumeMotherShipDreamReturn(out Vector3 dreamReturnPos, out float dreamReturnYaw, out string dreamReturnSocket);
            if (wakingFromDream && (string.Equals(dreamReturnSocket, "Socket_L3_CaptainCabin", StringComparison.OrdinalIgnoreCase)
                || string.Equals(dreamReturnSocket, "Socket_L3_KorrAndLegendariesCabins", StringComparison.OrdinalIgnoreCase)))
            {
                ActiveDeck = MotherShipDeckLevel.Level3_CrewQuarters;
                _session.EnterMotherShipDeck(ActiveDeck);
            }

            if (_session.Journey != null)
            {
                _session.Journey.SyncFromCompletedCosmicActs(_session.CosmicStory?.CompletedActIds);
                _session.Journey.MotherShipDiscovered = true;
                _session.Journey.MotherShipUnlocked = true;
                _session.Journey.DiscoverRadarBody(PlanetDiscover.Core.Story.PlayerJourneyProgressState.MotherShipRadarId);
            }
            _session.GetOrCreateMothershipLoadout();

            if (createHud)
                EnsureEventSystem();
            EnsureRoomsAndPropsBootstrapped();
            EnsureMotherShipInteriorAtmosphereAndLighting();
            EnsureShipCheckpointVisualReady();
            if (createHud)
            {
                EnsureUiHostAndModals();
                GameplayUiRuntime.Ensure(gameObject, _session);
            }
            BiomeVisualPolishUtility.EnsureBiomePostVolume(transform, "MotherShip_BiomePostVolume", BiomePostPreset.MotherShip);
            HD2DEnvironmentController.HarmonizeActiveSceneVolumes(false);
            BiomeVisualPolishUtility.ReassertMotherShipPost();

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
            _questTrackerCard?.Refresh(_session);
            // Chegada pelo feixe (botão TELETRANSPORTE → NAVE): o herói se materializa em energia após a tela de loading.
            if (Application.isPlaying && PlanetDiscover.Presentation.Vfx.TransporterBeamFx.ConsumePendingArrival())
                PlayTransporterMaterialize(0.25f, PlanetDiscover.Presentation.Vfx.TransporterBeamTimeline.DefaultDuration, waitForLoading: true);

            if (wakingFromDream)
            {
                ApplyDreamReturnPose(dreamReturnPos, dreamReturnYaw);
                ShowToast(TLoc(
                    "Despertar no Quarto do Capitão — você voltou do Mundo dos Sonhos com HP/MP 100% restaurados.",
                    "Awakening in the Captain's Quarters — you returned from the Dream World with 100% HP/MP restored."));
            }
            else if (_session.ConsumePendingRestoreExactSavedPose())
            {
                TryRestoreSavedMotherShipPose();
            }
            else if (_session?.Journey != null && _session.Journey.IsDwarfForgeMissionActive)
            {
                bool onForgeStep = _session.Journey.DwarfForgeMission == DwarfForgeMissionStage.GoToForgeAndLearn;
                ShowToast(onForgeStep
                    ? TLoc(
                        "★ MISSÃO ATIVA: Fale com o Anão [F] na Sala de Máquinas (Deck 2) e entre na FORJA para aprender como ela funciona!",
                        "★ ACTIVE MISSION: Talk to the Dwarf [F] in the Engine Room (Deck 2) and enter the FORGE to learn how it works!")
                    : TLoc(
                        "★ MISSÃO ATIVA: Fale com o Anão [F] na Sala de Máquinas (Deck 2) e clique no Shopping de Itens!",
                        "★ ACTIVE MISSION: Talk to the Dwarf [F] in the Engine Room (Deck 2) and open the Item Shop!"));
            }

            if (Application.isPlaying)
            {
                EnsureDreamPreloadRegistration();
                // Cursor do jogo sempre visível na Nave (o combate de Khar-Dûn desliga o desejo ao sair da cena).
                GameCursorTheme.SetSoftwareCursorDesired(true);
                CelestialManaCursorOverlay.Ensure();
                // Nave Viva: reator, holomapa, telas, tripulação e checkpoint em pé.
                ShipAlive.MotherShipAliveFx.Install(this, _session);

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

                SquadBattleLauncher.TryRefreshConquestStateFromBackend(_session);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.RestoreActiveMotherShipDeck(ActiveDeck);
            string sceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (string.IsNullOrWhiteSpace(sceneName)) sceneName = "Scene_MotherShip_Base";
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                sceneName);
        }

        private void TryRestoreSavedMotherShipPose()
        {
            if (_session == null || _heroActor == null) return;
            bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                || string.Equals(_session.CurrentSaveSceneName, "Scene_MotherShip_Base", StringComparison.OrdinalIgnoreCase);
            if (!sceneMatches) return;

            Vector3 targetPos = _heroActor.position;
            bool hasSavedCoords = Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f;
            bool applied = false;
            if (hasSavedCoords)
            {
                Vector3 candidate = new Vector3(_session.HeroWorldX, _currentFloorY, _session.HeroWorldZ);
                if (IsPointWalkableOnActiveDeck(candidate, out float savedFloorY))
                {
                    targetPos = new Vector3(candidate.x, savedFloorY, candidate.z);
                    applied = true;
                }
            }

            if (!applied && ActiveDeck == MotherShipDeckLevel.Level2_EngineRoom
                && string.Equals(_session.LastCheckpointSocketName, "Socket_L2_ShipCheckpoint", StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < _interactables.Count; i++)
                {
                    if (_interactables[i].Id == "Socket_L2_ShipCheckpoint")
                    {
                        Vector3 nearCp = _interactables[i].WorldPos + new Vector3(0f, 0f, -1.6f);
                        if (IsPointWalkableOnActiveDeck(nearCp, out float cpFloorY))
                        {
                            targetPos = new Vector3(nearCp.x, cpFloorY, nearCp.z);
                            applied = true;
                        }
                        break;
                    }
                }
            }

            if (applied)
            {
                float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
                _currentFloorY = targetPos.y;
                _heroActor.position = new Vector3(targetPos.x, targetPos.y + footOff, targetPos.z);
                _heroActor.rotation = Quaternion.Euler(0f, _session.HeroYawDegrees, 0f);
                if (ActiveDeck == MotherShipDeckLevel.Level2_EngineRoom)
                {
                    for (int i = 0; i < _interactables.Count; i++)
                    {
                        if (_interactables[i].Id != "Socket_L2_ShipCheckpoint") continue;
                        if (Vector2.Distance(
                            new Vector2(targetPos.x, targetPos.z),
                            new Vector2(_interactables[i].WorldPos.x, _interactables[i].WorldPos.z)) < ShipCheckpointRearmRadiusMeters)
                        {
                            _shipCheckpointAutoSavedInRange = true;
                        }
                        break;
                    }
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
        /// Chamado pelo `DwarfMerchantAndBlacksmithModal` após evoluir uma arma (+0..+17) para atualizar o brilho 3D na mão do herói.
        /// </summary>
        public void RefreshLiveHeroEquipment(GameSession session)
        {
            var s = session ?? _session;
            if (_heroRig == null || s == null) return;
            var leader = (s.PlayerSquad != null && s.PlayerSquad.Count > 0) ? s.PlayerSquad[0] : null;
            if (_heroActor != null && leader != null)
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, s.Avatar);
            if (_heroRig.WeaponController != null)
                _heroRig.WeaponController.ApplyLoadoutForUnit(leader, _heroRig.ProfileId, s.WeaponEnchants);
            if (_heroActor != null && _heroJumpOffsetY <= 0.02f)
            {
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _currentFloorY, 0f);
            }
        }

        public void SyncDwarfWorkshopVisibility()
        {
            bool abandoned = _session?.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
            if (!abandoned)
                _session?.ReconcileDwarfRescueStateForMotherShip();

            if (DwarfWorkshopConditionalGroup != null)
                DwarfWorkshopConditionalGroup.SetActive(!abandoned);

            // DS-224 anti-softlock: se o Anão ficou na Cidade do Korr (oficina vazia), a etapa 1/5 "Falar com o Anão"
            // não pode ser cumprida — considera concluída para a missão "Explorar os 4 Módulos" nunca travar.
            if (abandoned && _session?.Journey != null && _session.Journey.Chapter01Completed && !_session.Journey.MotherShipQuestTalkedToDwarf)
                _session.Journey.MotherShipQuestTalkedToDwarf = true;
        }

        private void AttachDwarfNpcIdleAnimation()
        {
            var dwarfGo = FindWorkshopObjectIncludingInactive("Socket_L2_DwarfNpc3D_Model3D");
            if (dwarfGo == null) return;

            var anvilGo = FindWorkshopObjectIncludingInactive("Socket_L2_DwarfAnvil3D_Model3D")
                          ?? FindWorkshopObjectIncludingInactive("Socket_L2_DwarfAnvil3D");
            var counterGo = FindWorkshopObjectIncludingInactive("Socket_L2_DwarfCounter3D_Model3D")
                            ?? FindWorkshopObjectIncludingInactive("Socket_L2_DwarfCounter3D");

            // Reaplica PBR oficial do Anão no SkinnedMeshRenderer + garante reflexões e sombra
            ApplyRuntimePropPbr(dwarfGo, "Textures/KharDun/npc_koor_dwarf_merchant");

            // Garante colliders clicáveis no Anão, Balcão e Bigorna para clique direto 100% confiável
            EnsureWorkshopClickCollider(dwarfGo, new Vector3(0f, 0.72f, 0f), new Vector3(1.1f, 1.55f, 1.1f));
            EnsureWorkshopClickCollider(counterGo, new Vector3(0f, 0.52f, 0f), new Vector3(1.6f, 1.15f, 2.2f));
            EnsureWorkshopClickCollider(anvilGo, new Vector3(0f, 0.48f, 0f), new Vector3(1.1f, 1.05f, 1.1f));

            _livingDwarf = dwarfGo.GetComponent<DwarfBlacksmithLivingController>()
                           ?? dwarfGo.AddComponent<DwarfBlacksmithLivingController>();
            _livingDwarf.Configure(
                heroTarget: _heroActor,
                anvilTransform: anvilGo != null ? anvilGo.transform : null,
                counterTransform: counterGo != null ? counterGo.transform : null,
                isInMotherShip: true,
                onGreetingToast: msg => ShowToast(msg));
        }

        private GameObject FindWorkshopObjectIncludingInactive(string targetName)
        {
            if (string.IsNullOrEmpty(targetName)) return null;
            if (DwarfWorkshopConditionalGroup != null)
            {
                foreach (var tr in DwarfWorkshopConditionalGroup.GetComponentsInChildren<Transform>(true))
                {
                    if (tr != null && string.Equals(tr.name, targetName, StringComparison.OrdinalIgnoreCase))
                        return tr.gameObject;
                }
            }
            if (_deck2RoomRoot != null)
            {
                foreach (var tr in _deck2RoomRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (tr != null && string.Equals(tr.name, targetName, StringComparison.OrdinalIgnoreCase))
                        return tr.gameObject;
                }
            }
            return GameObject.Find(targetName);
        }

        private static void EnsureWorkshopClickCollider(GameObject go, Vector3 center, Vector3 size)
        {
            if (go == null) return;
            if (go.GetComponent<Collider>() != null) return;
            var bc = go.AddComponent<BoxCollider>();
            bc.isTrigger = true;
            bc.center = center;
            bc.size = size;
        }

        public void SwitchToDeck(MotherShipDeckLevel deck)
        {
            var previousDeck = ActiveDeck;
            ActiveDeck = deck;
            _shipCheckpointAutoSavedInRange = false;
            _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(deck);
            if (_session != null) _session.EnterMotherShipDeck(deck);
            ClearClickMoveTarget();
            CloseElevatorModal();
            CloseKitchenCookingModal();

            // Ativa apenas o cômodo do deck atual (reduz em 3x o pico de VRAM/GPU e leitura de texturas 2K!)
            if (_deck1RoomRoot != null) _deck1RoomRoot.SetActive(deck == MotherShipDeckLevel.Level1_Cockpit);
            if (_deck2RoomRoot != null) _deck2RoomRoot.SetActive(deck == MotherShipDeckLevel.Level2_EngineRoom);
            if (_deck3RoomRoot != null) _deck3RoomRoot.SetActive(deck == MotherShipDeckLevel.Level3_CrewQuarters);
            ApplyDeckAtmosphereFog(deck);
            if (_deck1KeyShadowSpot != null) _deck1KeyShadowSpot.enabled = deck == MotherShipDeckLevel.Level1_Cockpit;
            if (_deck2KeyShadowSpot != null) _deck2KeyShadowSpot.enabled = deck == MotherShipDeckLevel.Level2_EngineRoom;
            if (_deck3KeyShadowSpot != null) _deck3KeyShadowSpot.enabled = deck == MotherShipDeckLevel.Level3_CrewQuarters;
            if (DwarfWorkshopConditionalGroup != null)
            {
                bool abandoned = _session?.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
                bool showDwarf = deck == MotherShipDeckLevel.Level2_EngineRoom && !abandoned;
                DwarfWorkshopConditionalGroup.SetActive(showDwarf);
                if (showDwarf)
                    AttachDwarfNpcIdleAnimation();
            }
            if (deck == MotherShipDeckLevel.Level2_EngineRoom)
                EnsureShipCheckpointVisualReady();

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
                    deckLabel = TLoc(
                        "NAVE-MÃE · NÍVEL 1 — PONTE DE COMANDO (MAPA ESTELAR)",
                        "MOTHERSHIP · DECK 1 — COMMAND BRIDGE (STAR MAP)");
                    break;

                case MotherShipDeckLevel.Level2_EngineRoom:
                    camPos = Deck2CameraPos;
                    camTgt = Deck2CameraTarget;
                    spawn = Deck2HeroSpawn;
                    fov = NormalizeVerticalFov(Deck2Fov, MotherShipInteriorGridData.Deck2VerticalFov);
                    deckLabel = TLoc(
                        "NAVE-MÃE · NÍVEL 2 — SALA DE MÁQUINAS & OFICINA DO ANÃO",
                        "MOTHERSHIP · DECK 2 — ENGINE ROOM & DWARF WORKSHOP");
                    break;

                case MotherShipDeckLevel.Level3_CrewQuarters:
                    camPos = Deck3CameraPos;
                    camTgt = Deck3CameraTarget;
                    spawn = Deck3HeroSpawn;
                    fov = NormalizeVerticalFov(Deck3Fov, MotherShipInteriorGridData.Deck3VerticalFov);
                    deckLabel = TLoc(
                        "NAVE-MÃE · NÍVEL 3 — COZINHA & QUARTOS DA TRIPULAÇÃO",
                        "MOTHERSHIP · DECK 3 — GALLEY & CREW QUARTERS");
                    break;
            }

            _cameraZoomOffsetDeg = 0f;
            if (ShipCamera != null && camPos != null && camTgt != null)
            {
                _deckBaseCamPos = camPos.position;
                _deckBaseCamTarget = camTgt.position;
                _deckBaseFov = fov;
                _hasDeckCameraAnchor = true;

                ShipCamera.fieldOfView = fov;
                ShipCamera.transform.position = _deckBaseCamPos;
                ShipCamera.transform.LookAt(_deckBaseCamTarget, Vector3.up);
            }
            else
            {
                _hasDeckCameraAnchor = false;
            }

            if (_heroActor != null)
            {
                Vector3 targetPos = spawn != null
                    ? spawn.position
                    : new Vector3(MotherShipInteriorGridData.GetDeckOffsetX(deck), _activeNavBounds.DefaultFloorY, 4.0f);

                if (!IsPointWalkableOnActiveDeck(targetPos, out float navFloorY))
                {
                    if (MotherShipNavigationRules.ResolveClickDestinationWalkable(
                            _activeNavBounds, targetPos.x, targetPos.z, MotherShipNavigationRules.DefaultAgentRadius,
                            out float rx, out float rz, out float ry))
                    {
                        targetPos = new Vector3(rx, ry, rz);
                        navFloorY = ry;
                    }
                    else if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(targetPos, IsPointWalkableOnActiveDeck, out Vector3 snapped, out float snappedY))
                    {
                        targetPos = snapped;
                        navFloorY = snappedY;
                    }
                }

                float realGroundY = SampleShipGroundY(targetPos, navFloorY);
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
            UpdateSmartShipCamera(0f, instant: true);
            CheckNearestInteraction(allowInputTrigger: false);
            _questTrackerCard?.Refresh(_session);
            string teleportPrefix = TLoc("Teletransporte Quântico", "Quantum Teleport");
            if (_session?.Journey != null && _session.Journey.IsMotherShipExploreQuestActive)
            {
                string deckTutorialPt = PlayerJourneyProgressState.GetMotherShipDeckTutorialText((int)deck, false);
                string deckTutorialEn = PlayerJourneyProgressState.GetMotherShipDeckTutorialText((int)deck, true);
                ShowToast(string.IsNullOrEmpty(deckTutorialPt)
                    ? $"{teleportPrefix}: {deckLabel}"
                    : TLoc(deckTutorialPt, deckTutorialEn));
            }
            else
            {
                ShowToast($"{teleportPrefix}: {deckLabel}");
            }

            // Elevador quântico: o herói (e o pet) se materializam no novo deck — teletransporte estilo Star Trek.
            if (Application.isPlaying && _deckSwitchedOnce && previousDeck != deck)
                PlayTransporterMaterialize(0f, 1.6f, waitForLoading: false);
            _deckSwitchedOnce = true;
        }

        private bool _deckSwitchedOnce;
        private static readonly List<Transform> TransporterTargets = new List<Transform>(4);

        private void PlayTransporterMaterialize(float delay, float duration, bool waitForLoading)
        {
            TransporterTargets.Clear();
            if (_heroActor != null) TransporterTargets.Add(_heroActor);
            _petController?.CollectVisualRoots(TransporterTargets);
            for (int i = 0; i < TransporterTargets.Count; i++)
            {
                PlanetDiscover.Presentation.Vfx.TransporterBeamFx.Play(
                    TransporterTargets[i], PlanetDiscover.Presentation.Vfx.TransporterBeamMode.Materialize, duration,
                    startDelay: delay + 0.16f * i, playSound: i == 0, waitForLoadingOverlay: waitForLoading);
            }
            TransporterTargets.Clear();
        }

        private void EnsurePetController()
        {
            if (_petController != null) return;
            _petController = gameObject.GetComponent<PetCompanionController>()
                ?? gameObject.AddComponent<PetCompanionController>();
            _petController.EnsureRoot(transform);
            // O pet respeita a mesma planta caminhável do herói (paredes, balcões, reator, mesa holo...).
            _petController.WalkableConstraint = IsPetPointWalkableOnActiveDeck;
        }

        private bool IsPetPointWalkableOnActiveDeck(Vector3 worldPos)
        {
            if (_activeNavBounds == null) _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);
            return _activeNavBounds.IsWorldPointWalkable(worldPos.x, worldPos.z, out _, MotherShipNavigationRules.DefaultAgentRadius);
        }

        private float SampleShipGroundY(Vector3 worldPos, float navFloorY)
        {
            float rawY = HeroRuntimeSpawnAndLocomotion.SampleGroundY(worldPos, navFloorY, _heroActor, null);
            return MotherShipNavigationRules.ClampSampledFloorY(rawY, navFloorY);
        }

        private float SamplePetGroundY(Vector3 worldPos)
        {
            float fallbackY = IsPointWalkableOnActiveDeck(worldPos, out float navY) ? navY : _currentFloorY;
            // Pet sempre "no chão": soleiras de porta / bases de móveis (raycast) não podem erguê-lo até 0,45 m
            // (ele aparecia metade dentro do painel). Só acompanha rampas suaves do piso do deck.
            float y = SampleShipGroundY(worldPos, fallbackY);
            return Mathf.Clamp(y, fallbackY - 0.04f, fallbackY + 0.10f);
        }

        private void UpdatePetCompanion(float dt)
        {
            if (_session == null || _heroActor == null) return;
            EnsurePetController();
            _petController.UpdateLiveForActor(_session, _heroActor, SamplePetGroundY, dt, visible: true, isNight: false);
        }

        private bool _survivalRewindPending;

        private void Update()
        {
            DesktopInputRouter.PollActiveDeviceAndRumble();
            if (_session != null && _session.Galaxy != null)
                _session.TickBackgroundColonies(Time.deltaTime);

            TickMotherShipCosmicTimeAndSurvival(Time.deltaTime);

            if (!IsShipInfoModalOpen
                && !IsConquestBriefingModalOpen
                && (_starMapOverlay == null || !_starMapOverlay.activeSelf)
                && !IsElevatorModalOpen
                && !IsKitchenModalOpen)
            {
                GameplayShortcutRouter.Poll(BuildShortcutHost());
            }

            if (IsShipInfoModalOpen)
            {
                bool toastVisible = _toastText != null
                    && _toastText.transform.parent != null
                    && _toastText.transform.parent.parent != null
                    && _toastText.transform.parent.parent.gameObject.activeSelf;
                if (_toastTimer > 0f || toastVisible)
                    ClearToastVisual();
            }
            else if (_toastTimer > 0f)
            {
                _toastTimer -= Time.deltaTime;
                if (_toastTimer <= 0f)
                    ClearToastVisual();
            }

            UpdateFastCabinRestFx(Time.unscaledDeltaTime);

            // Sincroniza o bloqueio global de ponteiro/teclas enquanto qualquer modal da Nave estiver aberto
            bool anyModal = IsAnyModalOpen;
            UIInputBlocker.SetModalOpen(ModalGateOwner, anyModal);
            GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, anyModal);

            if (IsConquestBriefingModalOpen)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                return;
            }

            // Fechamento dos overlays nativos da Nave via ESC / Botão B
            if (_starMapOverlay != null && _starMapOverlay.activeSelf)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                if (GameAudioManager.Instance != null && !GameAudioManager.Instance.IsManualTrackOverrideActive)
                    GameAudioManager.Instance.PlayBgm(GameBgmTrack.CosmicStarMap);
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    _starMapOverlay.SetActive(false);
                    UIInputBlocker.SetModalOpen(ModalGateOwner, IsAnyModalOpen);
                    if (GameAudioManager.Instance != null && !GameAudioManager.Instance.IsManualTrackOverrideActive)
                        GameAudioManager.Instance.PlayBgm(GameBgmTrack.MotherShip);
                }
                return;
            }
            if (Application.isPlaying && GameAudioManager.Instance != null &&
                !GameAudioManager.Instance.IsManualTrackOverrideActive &&
                GameAudioManager.Instance.CurrentBgm != GameBgmTrack.MotherShip)
            {
                GameAudioManager.Instance.PlayBgm(GameBgmTrack.MotherShip);
            }

            if (IsElevatorModalOpen)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    CloseElevatorModal();
                }
                else if (DesktopInputRouter.WasDigitPressed(1)) SelectDeckFromElevatorModal(MotherShipDeckLevel.Level1_Cockpit);
                else if (DesktopInputRouter.WasDigitPressed(2)) SelectDeckFromElevatorModal(MotherShipDeckLevel.Level2_EngineRoom);
                else if (DesktopInputRouter.WasDigitPressed(3)) SelectDeckFromElevatorModal(MotherShipDeckLevel.Level3_CrewQuarters);
                else if (DesktopInputRouter.WasDigitPressed(MotherShipElevatorModalView.HangarDeckIndex)) EnterShipHangarFromElevator();
                else if (DesktopInputRouter.WasDigitPressed(MotherShipElevatorModalView.AureaNexoEntryIndex)) TravelToAureaNexoFromElevator();
                return;
            }

            if (IsKitchenModalOpen)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                if (DesktopInputRouter.WasCloseModalPressed()
                    && (!Item3DFullInspectorModal.IsOpenOrClosedThisFrame || Item3DFullInspectorModal.IsAnyOpen))
                {
                    _kitchenModal.RequestClose();
                }
                return;
            }

            if (IsShipInfoModalOpen)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                if (DesktopInputRouter.WasCloseModalPressed())
                {
                    _shipInfoModal?.TryRequestClose();
                    UIInputBlocker.SetModalOpen(ModalGateOwner, IsAnyModalOpen);
                }
                else if (_shipInfoModal != null && !_shipInfoModal.IsTutorialActive && !_shipInfoModal.IsUpgradeModalOpen)
                {
                    if (DesktopInputRouter.WasDigitPressed(1))
                    {
                        _shipInfoModal.SelectTab(ReactorConsoleTab.Fuel);
                    }
                    else if (DesktopInputRouter.WasDigitPressed(2))
                    {
                        _shipInfoModal.SelectTab(ReactorConsoleTab.EngineConfig);
                    }
                    else if (DesktopInputRouter.WasDigitPressed(3))
                    {
                        _shipInfoModal.SelectTab(ReactorConsoleTab.Upgrades);
                    }
                    else if (DesktopInputRouter.WasDigitPressed(4))
                    {
                        _shipInfoModal.SelectTab(ReactorConsoleTab.Comms);
                    }
                }
                return;
            }

            if (IsAnyModalOpen)
            {
                ClearClickMoveTarget();
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                // Mantém o herói em Idle suave enquanto negocia ou salva
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                    _heroRig?.AnimatorController, Vector3.zero, _currentFloorY, Time.deltaTime, false, HeroMoveSpeed);
                return;
            }

            // Atalhos rápidos de andar (1/2/3/4 Hangar 360°) — Q/E não teleportam mais por acidente!
            if (!UIInputBlocker.AreGameplayKeysBlocked)
            {
                if (DesktopInputRouter.WasDigitPressed(1)) SwitchToDeck(MotherShipDeckLevel.Level1_Cockpit);
                else if (DesktopInputRouter.WasDigitPressed(2)) SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom);
                else if (DesktopInputRouter.WasDigitPressed(3)) SwitchToDeck(MotherShipDeckLevel.Level3_CrewQuarters);
                else if (DesktopInputRouter.WasDigitPressed(MotherShipElevatorModalView.HangarDeckIndex)) EnterShipHangarFromElevator();
            }

            HandleShipPointerInput();
            UpdateHeroMovementAndClickNavigation(Time.deltaTime);
            UpdateSmartShipCamera(Time.deltaTime, instant: false);
            UpdateClickTargetRingVisual(Time.deltaTime);
            UpdatePetCompanion(Time.deltaTime);
            CheckNearestInteraction(allowInputTrigger: true);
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
                    _saveSlotsPanel.Open(_session, TLoc("Nave-Mãe · Save Rápido", "Mothership · Quick Save"));
                },
                cycleMinimap: null,
                tryCloseLegacy: () =>
                {
                    if (IsConquestBriefingModalOpen)
                        return true;
                    if (IsKitchenModalOpen)
                    {
                        if (!Item3DFullInspectorModal.IsOpenOrClosedThisFrame || Item3DFullInspectorModal.IsAnyOpen)
                            _kitchenModal.RequestClose();
                        return true;
                    }
                    if (IsElevatorModalOpen)
                    {
                        CloseElevatorModal();
                        return true;
                    }
                    if (_starMapOverlay != null && _starMapOverlay.activeSelf)
                    {
                        _starMapOverlay.SetActive(false);
                        return true;
                    }
                    if (IsShipInfoModalOpen)
                    {
                        _shipInfoModal?.TryRequestClose();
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

        private void ClearClickMoveTarget()
        {
            _hasClickMoveTarget = false;
            _pendingInteractSpot = null;
            _clickMoveStuckTimer = 0f;
            if (_clickTargetRing != null)
                _clickTargetRing.SetActive(false);
        }

        private void HandleShipPointerInput()
        {
            if (_heroActor == null || ShipCamera == null) return;
            if (UIInputBlocker.IsWorldPointerBlocked || VitalCrystalHintOverlay.IsPointerOverInteractive()) return;

            var mouse = Mouse.current;
            if (mouse == null) return;

            // Movimento na Nave-Mãe é exclusivo pelas Setas / WASD / Gamepad (sem clique-para-andar no piso).
            // Clique direto em um NPC/console/estação só interage se o herói já estiver no alcance.
            bool leftPressed = UIInputBlocker.WorldLeftPressedThisFrame();
            if (!leftPressed) return;

            Vector2 screenPos = mouse.position.ReadValue();
            Ray ray = ShipCamera.ScreenPointToRay(screenPos);

            if (TryPickInteractableFromRay(ray, out InteractableSpot pickedSpot))
            {
                Vector2 heroXZ = new Vector2(_heroActor.position.x, _heroActor.position.z);
                float distToSpot = Vector2.Distance(heroXZ, new Vector2(pickedSpot.WorldPos.x, pickedSpot.WorldPos.z));
                if (distToSpot <= pickedSpot.EffectiveRadius(InteractionRadiusMeters))
                {
                    FaceHeroToward(pickedSpot.PromptWorldPos);
                    ClearClickMoveTarget();
                    pickedSpot.OnInteract?.Invoke();
                }
            }
        }

        private bool TryPickInteractableFromRay(Ray ray, out InteractableSpot picked)
        {
            picked = null;
            bool dwarfPresent = DwarfWorkshopConditionalGroup == null || DwarfWorkshopConditionalGroup.activeSelf;
            float bestRayDist = float.MaxValue;

            for (int i = 0; i < _interactables.Count; i++)
            {
                var spot = _interactables[i];
                if (spot.Deck != ActiveDeck) continue;
                if (spot.RequiresDwarf && !dwarfPresent) continue;

                float hitRad = Mathf.Max(0.95f, spot.ClickPickRadius);
                float rayDist;
                if (DoesRayHitSphere(ray, spot.PromptWorldPos + Vector3.up * 0.75f, hitRad, out rayDist) && rayDist < bestRayDist)
                {
                    bestRayDist = rayDist;
                    picked = spot;
                }
                if (DoesRayHitSphere(ray, spot.WorldPos + Vector3.up * 0.75f, hitRad, out rayDist) && rayDist < bestRayDist)
                {
                    bestRayDist = rayDist;
                    picked = spot;
                }

                if (spot.ExtraClickAnchors != null)
                {
                    for (int a = 0; a < spot.ExtraClickAnchors.Length; a++)
                    {
                        if (DoesRayHitSphere(ray, spot.ExtraClickAnchors[a] + Vector3.up * 0.85f, hitRad, out rayDist) && rayDist < bestRayDist)
                        {
                            bestRayDist = rayDist;
                            picked = spot;
                        }
                    }
                }
            }

            return picked != null;
        }

        private static bool DoesRayHitSphere(Ray ray, Vector3 center, float radius, out float alongRayDist)
        {
            alongRayDist = float.MaxValue;
            Vector3 toCenter = center - ray.origin;
            float t = Vector3.Dot(toCenter, ray.direction);
            if (t < 0.1f) return false;
            Vector3 closest = ray.origin + ray.direction * t;
            float sqrDist = (closest - center).sqrMagnitude;
            if (sqrDist <= radius * radius)
            {
                alongRayDist = t;
                return true;
            }
            return false;
        }

        private bool TrySampleFloorPointFromRay(Ray ray, out Vector3 worldPoint)
        {
            // Usa plano do piso atual para manter precisão absoluta mesmo atrás de arcos, colunas ou janelas transparentes
            Plane floorPlane = new Plane(Vector3.up, new Vector3(0f, _currentFloorY, 0f));
            if (floorPlane.Raycast(ray, out float enter) && enter > 0.2f && enter < 80f)
            {
                worldPoint = ray.GetPoint(enter);
                return true;
            }
            worldPoint = Vector3.zero;
            return false;
        }

        private bool ResolveApproachPointForSpot(InteractableSpot spot, out Vector3 approachPos)
        {
            approachPos = spot.WorldPos;
            if (_activeNavBounds == null) _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);
            if (MotherShipNavigationRules.ResolveClickDestinationWalkable(
                    _activeNavBounds, spot.WorldPos.x, spot.WorldPos.z, MotherShipNavigationRules.DefaultAgentRadius,
                    out float rx, out float rz, out float ry))
            {
                approachPos = new Vector3(rx, SampleShipGroundY(new Vector3(rx, ry, rz), ry), rz);
                return true;
            }
            return false;
        }

        private void FaceHeroToward(Vector3 worldTarget)
        {
            if (_heroActor == null) return;
            Vector3 look = worldTarget - _heroActor.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.001f)
                _heroActor.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
        }

        private void UpdateHeroMovementAndClickNavigation(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool isSprinting = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            bool isWalking = !keysBlocked && !isSprinting && GameInputBindings.IsHeld(GameInputAction.Walk);

            // Teclado/Controle sempre assume controle imediato e cancela Clique-para-Andar
            if (move.sqrMagnitude > 0.001f)
            {
                ClearClickMoveTarget();
                StepHeroWalkRelativeToFixedCamera(move, dt, isSprinting, isWalking);
                return;
            }

            if (_hasClickMoveTarget && _heroActor != null)
            {
                Vector3 toTarget = _clickMoveTarget - _heroActor.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;

                // Se estamos andando até um interagível e já entramos no raio dele, abre na hora!
                if (_pendingInteractSpot != null)
                {
                    Vector2 heroXZ = new Vector2(_heroActor.position.x, _heroActor.position.z);
                    float spotDist = Vector2.Distance(heroXZ, new Vector2(_pendingInteractSpot.WorldPos.x, _pendingInteractSpot.WorldPos.z));
                    if (spotDist <= Mathf.Min(_pendingInteractSpot.EffectiveRadius(InteractionRadiusMeters) * 0.85f, 2.35f) ||
                        dist <= ClickArriveDistanceMeters)
                    {
                        var spotToOpen = _pendingInteractSpot;
                        FaceHeroToward(spotToOpen.PromptWorldPos);
                        ClearClickMoveTarget();
                        HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                            _heroRig?.AnimatorController, Vector3.zero, _currentFloorY, dt, false, HeroMoveSpeed);
                        spotToOpen.OnInteract?.Invoke();
                        return;
                    }
                }
                else if (dist <= ClickArriveDistanceMeters)
                {
                    ClearClickMoveTarget();
                    StepHeroWalkRelativeToFixedCamera(Vector2.zero, dt, false, false);
                    return;
                }

                Vector3 worldDir = toTarget / Mathf.Max(0.001f, dist);
                float speedScale = isSprinting ? SprintSpeedMultiplier : (isWalking ? WalkSpeedMultiplier : 1f);
                StepHeroAlongWorldDirection(worldDir, dt, isSprinting, speedScale, maxStepLength: dist);

                // Proteção anti-travamento se o alvo estiver atrás de um obstáculo fechado
                float moved = Vector2.Distance(
                    new Vector2(_heroActor.position.x, _heroActor.position.z),
                    new Vector2(_lastClickProgressPos.x, _lastClickProgressPos.z));
                if (moved > 0.04f)
                {
                    _lastClickProgressPos = _heroActor.position;
                    _clickMoveStuckTimer = 0f;
                }
                else
                {
                    _clickMoveStuckTimer += dt;
                    if (_clickMoveStuckTimer > 0.45f)
                    {
                        var fallbackSpot = _pendingInteractSpot;
                        ClearClickMoveTarget();
                        if (fallbackSpot != null)
                        {
                            Vector2 heroXZ = new Vector2(_heroActor.position.x, _heroActor.position.z);
                            float spotDist = Vector2.Distance(heroXZ, new Vector2(fallbackSpot.WorldPos.x, fallbackSpot.WorldPos.z));
                            if (spotDist <= fallbackSpot.EffectiveRadius(InteractionRadiusMeters))
                            {
                                FaceHeroToward(fallbackSpot.PromptWorldPos);
                                fallbackSpot.OnInteract?.Invoke();
                            }
                        }
                    }
                }
                return;
            }

            StepHeroWalkRelativeToFixedCamera(Vector2.zero, dt, isSprinting, isWalking);
        }

        private void StepHeroWalkRelativeToFixedCamera(Vector2 move, float dt, bool isSprinting, bool isWalking = false)
        {
            if (_heroActor == null || ShipCamera == null) return;
            if (_activeNavBounds == null) _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);

            Vector3 worldDir = Vector3.zero;
            if (move.sqrMagnitude > 0.001f)
            {
                Vector3 fwd = ShipCamera.transform.forward;
                if (MotherShipNavigationRules.ComputeCameraRelativePlanarDirection(
                        fwd.x, fwd.z, move.x, move.y, out float dirX, out float dirZ))
                {
                    worldDir = new Vector3(dirX, 0f, dirZ);
                }
            }

            float speedScale = isSprinting ? SprintSpeedMultiplier : (isWalking ? WalkSpeedMultiplier : 1f);
            StepHeroAlongWorldDirection(worldDir, dt, isSprinting, speedScale, maxStepLength: float.MaxValue);
        }

        private void StepHeroAlongWorldDirection(Vector3 worldDir, float dt, bool isSprinting, float speedScale, float maxStepLength)
        {
            if (_heroActor == null) return;
            if (_activeNavBounds == null) _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);

            float footOffset = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            Vector3 actualVelocity = Vector3.zero;

            // Recupera posição se por acaso o herói ficar fora dos limites caminháveis
            Vector3 currentFlatPos = new Vector3(_heroActor.position.x, _currentFloorY, _heroActor.position.z);
            if (!IsPointWalkableOnActiveDeck(currentFlatPos, out float curNavY))
            {
                if (MotherShipNavigationRules.ResolveClickDestinationWalkable(
                        _activeNavBounds, currentFlatPos.x, currentFlatPos.z, MotherShipNavigationRules.DefaultAgentRadius,
                        out float rx, out float rz, out float ry))
                {
                    float realY = SampleShipGroundY(new Vector3(rx, ry, rz), ry);
                    _currentFloorY = realY;
                    currentFlatPos = new Vector3(rx, realY, rz);
                    _heroActor.position = new Vector3(rx, realY + footOffset, rz);
                }
            }

            if (worldDir.sqrMagnitude > 0.0004f)
            {
                float spd = EffectiveHeroMoveSpeed * Mathf.Clamp(speedScale, 0.35f, 1.6f);
                float stepDist = Mathf.Min(spd * dt, maxStepLength);
                Vector3 normDir = worldDir.normalized;
                float dx = normDir.x * stepDist;
                float dz = normDir.z * stepDist;

                if (MotherShipNavigationRules.ComputeSmartSlideStep(
                        _activeNavBounds,
                        currentFlatPos.x, currentFlatPos.z,
                        dx, dz,
                        MotherShipNavigationRules.DefaultAgentRadius,
                        out float nextX, out float nextZ, out float navFloorY))
                {
                    if (_livingDwarf != null && _livingDwarf.gameObject.activeInHierarchy)
                    {
                        Vector3 dp = _livingDwarf.transform.position;
                        if (Mathf.Abs(dp.y - currentFlatPos.y) < 3.0f)
                        {
                            _dwarfBodyScratch.Clear();
                            _dwarfBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(
                                dp.x, dp.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.NpcBodyRadius, false, 0f));
                            if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                                    currentFlatPos.x, currentFlatPos.z, nextX, nextZ,
                                    PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius,
                                    _dwarfBodyScratch, out float sx, out float sz)
                                && IsPointWalkableOnActiveDeck(new Vector3(sx, navFloorY, sz), out float slidY))
                            {
                                nextX = sx;
                                nextZ = sz;
                                navFloorY = slidY;
                            }
                            else if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.StepPenetratesAny(
                                         currentFlatPos.x, currentFlatPos.z, nextX, nextZ,
                                         PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, _dwarfBodyScratch))
                            {
                                nextX = currentFlatPos.x;
                                nextZ = currentFlatPos.z;
                            }
                        }
                    }
                    Vector3 nextFlat = new Vector3(nextX, navFloorY, nextZ);
                    float realY = SampleShipGroundY(nextFlat, navFloorY);
                    Vector3 stepFlat = new Vector3(nextX - currentFlatPos.x, 0f, nextZ - currentFlatPos.z);
                    if (dt > 0.0001f)
                        actualVelocity = stepFlat / dt;

                    _currentFloorY = Mathf.Lerp(_currentFloorY, realY, Mathf.Clamp01(dt * 18f));
                    _heroActor.position = new Vector3(nextX, _currentFloorY + _heroJumpOffsetY + footOffset, nextZ);

                    Vector3 lookDir = stepFlat.sqrMagnitude > 0.00004f ? stepFlat.normalized : normDir;
                    _heroActor.rotation = Quaternion.Slerp(
                        _heroActor.rotation,
                        Quaternion.LookRotation(lookDir, Vector3.up),
                        Mathf.Clamp01(dt * 15f));
                }
                else
                {
                    // Mesmo encostado em uma parede/balcão, vira suavemente para onde o jogador aponta
                    _heroActor.rotation = Quaternion.Slerp(
                        _heroActor.rotation,
                        Quaternion.LookRotation(normDir, Vector3.up),
                        Mathf.Clamp01(dt * 12f));
                }
            }
            else
            {
                float realY = SampleShipGroundY(currentFlatPos, curNavY > 0.001f ? curNavY : _currentFloorY);
                _currentFloorY = Mathf.Lerp(_currentFloorY, realY, Mathf.Clamp01(dt * 12f));
                _heroActor.position = new Vector3(_heroActor.position.x, _currentFloorY + _heroJumpOffsetY + footOffset, _heroActor.position.z);
            }

            // Pulo com Espaço (padrão global em todas as cenas)
            if (!UIInputBlocker.AreGameplayKeysBlocked && _heroJumpOffsetY <= 0.02f && _heroJumpVelocityY <= 0f && DesktopInputRouter.WasJumpPressed())
            {
                _heroJumpVelocityY = HeroJumpVelocity;
                _heroRig?.AnimatorController?.TriggerJump(actualVelocity.magnitude > 1.5f);
            }
            if (_heroJumpOffsetY > 0f || _heroJumpVelocityY > 0f)
            {
                _heroJumpOffsetY += _heroJumpVelocityY * dt;
                _heroJumpVelocityY -= HeroJumpGravity * dt;
                if (_heroJumpOffsetY <= 0f)
                {
                    _heroJumpOffsetY = 0f;
                    _heroJumpVelocityY = 0f;
                }
                _heroActor.position = new Vector3(_heroActor.position.x, _currentFloorY + _heroJumpOffsetY + footOffset, _heroActor.position.z);
            }

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController,
                actualVelocity,
                _currentFloorY,
                dt,
                isSprinting,
                EffectiveHeroMoveSpeed);

            if (_heroRig != null && Application.isPlaying && _heroJumpOffsetY <= 0.02f)
            {
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _currentFloorY, dt);
            }
        }

        /// <summary>
        /// LEI DE CÂMERA DA NAVE-MÃE:
        /// Apenas dentro da Nave-Mãe (3 decks internos pequenos) a câmera permanece FIXA no ângulo calibrado
        /// de cada cômodo (sem órbita livre / sem rotação por botão direito), evitando sair das paredes.
        /// Nos mapas abertos (Khar-Dûn, Vael-Mora, Mundo dos Sonhos, Espaço 3D, etc.) a câmera livre continua ativa.
        /// </summary>
        private void UpdateSmartShipCamera(float dt, bool instant)
        {
            if (ShipCamera == null || !_hasDeckCameraAnchor || _heroActor == null) return;

            // Garante que gestos de órbita do mouse direito nunca girem a câmera dentro da Nave nem vazem estado.
            if (!instant)
                CameraOrbitInput.CancelGesture();

            // Zoom óptico bem sutil pela roda do mouse (±6° de FOV sem deslocar a câmera para fora do cômodo)
            if (!instant && !IsAnyModalOpen && !UIInputBlocker.IsModalOpen && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
                if (Mathf.Abs(zoomDelta) > 0.0001f)
                    _cameraZoomOffsetDeg = Mathf.Clamp(_cameraZoomOffsetDeg - zoomDelta * 5.5f, -6f, 6f);
            }

            // Enquadramento fixo calibrado do cômodo com acompanhamento mínimo contido dentro das paredes
            Vector3 heroOffset = _heroActor.position - _deckBaseCamTarget;
            heroOffset.y = 0f;

            Vector3 targetFollow = new Vector3(
                Mathf.Clamp(heroOffset.x * 0.28f, -1.65f, 1.65f),
                0f,
                Mathf.Clamp(heroOffset.z * 0.20f, -1.25f, 1.25f));

            Vector3 camFollow = new Vector3(
                Mathf.Clamp(heroOffset.x * 0.14f, -0.85f, 0.85f),
                0f,
                Mathf.Clamp(heroOffset.z * 0.10f, -0.65f, 0.65f));
            Vector3 desiredCamPos = _deckBaseCamPos + camFollow;
            Vector3 desiredLookTarget = _deckBaseCamTarget + targetFollow;

            float desiredFov = Mathf.Clamp(_deckBaseFov + _cameraZoomOffsetDeg, 24f, 52f);

            if (instant || dt <= 0.0001f)
            {
                ShipCamera.transform.position = desiredCamPos;
                ShipCamera.transform.LookAt(desiredLookTarget, Vector3.up);
                ShipCamera.fieldOfView = desiredFov;
            }
            else
            {
                float t = Mathf.Clamp01(dt * 5.5f);
                ShipCamera.transform.position = Vector3.Lerp(ShipCamera.transform.position, desiredCamPos, t);
                Quaternion desiredRot = Quaternion.LookRotation((desiredLookTarget - ShipCamera.transform.position).normalized, Vector3.up);
                ShipCamera.transform.rotation = Quaternion.Slerp(ShipCamera.transform.rotation, desiredRot, t);
                ShipCamera.fieldOfView = Mathf.Lerp(ShipCamera.fieldOfView, desiredFov, Mathf.Clamp01(dt * 7.5f));
            }
        }

        private void ShowClickTargetRing(Vector3 worldPos)
        {
            if (_clickTargetRing == null)
            {
                _clickTargetRing = InstantiateMotherShipSpaceProp("Models/SpaceProps/space_starmap_warp_ring", "MotherShip_ClickTargetRing", null);
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? PlayableShipVisualHelper.ResolveShipLitShader();
                _clickTargetRingMat = new Material(shader);
                Color ringCol = new Color(0.28f, 0.92f, 1.0f, 0.65f);
                if (_clickTargetRingMat.HasProperty("_BaseColor")) _clickTargetRingMat.SetColor("_BaseColor", ringCol);
                _clickTargetRingMat.color = ringCol;
                if (_clickTargetRingMat.HasProperty("_Surface")) _clickTargetRingMat.SetFloat("_Surface", 1f);
                if (_clickTargetRingMat.HasProperty("_Blend")) _clickTargetRingMat.SetFloat("_Blend", 2f);
                if (_clickTargetRingMat.HasProperty("_SrcBlend")) _clickTargetRingMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                if (_clickTargetRingMat.HasProperty("_DstBlend")) _clickTargetRingMat.SetInt("_DstBlend", (int)BlendMode.One);
                if (_clickTargetRingMat.HasProperty("_ZWrite")) _clickTargetRingMat.SetInt("_ZWrite", 0);
                _clickTargetRingMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                _clickTargetRingMat.SetOverrideTag("RenderType", "Transparent");
                _clickTargetRingMat.renderQueue = (int)RenderQueue.Transparent + 8;
                ApplyMotherShipMaterialToAllRenderers(_clickTargetRing, _clickTargetRingMat, castShadows: false, receiveShadows: false);
            }
            _clickRingPulse = 0f;
            _clickTargetRing.transform.position = new Vector3(worldPos.x, worldPos.y + 0.03f, worldPos.z);
            _clickTargetRing.transform.localScale = new Vector3(0.55f, 0.08f, 0.55f);
            _clickTargetRing.SetActive(true);
        }

        private void UpdateClickTargetRingVisual(float dt)
        {
            if (_clickTargetRing == null || !_clickTargetRing.activeSelf) return;
            if (!_hasClickMoveTarget)
            {
                _clickTargetRing.SetActive(false);
                return;
            }
            _clickRingPulse += dt * 4.5f;
            float s = 0.48f + Mathf.Sin(_clickRingPulse) * 0.08f;
            _clickTargetRing.transform.localScale = new Vector3(s, 0.08f, s);
        }

        private bool IsPointWalkableOnActiveDeck(Vector3 worldPos, out float floorY)
        {
            if (_activeNavBounds == null)
                _activeNavBounds = MotherShipInteriorGridData.GetNavBounds(ActiveDeck);
            return _activeNavBounds.IsWorldPointWalkable(worldPos.x, worldPos.z, out floorY, MotherShipNavigationRules.DefaultAgentRadius);
        }

        /// <summary>
        /// Dispara a interação do ponto mais próximo atual (usado em testes EditMode e acessibilidade).
        /// </summary>
        public bool TryInteractNearestForTest()
        {
            CheckNearestInteraction(allowInputTrigger: false);
            if (_currentNearestSpot == null) return false;
            _currentNearestSpot.OnInteract?.Invoke();
            return true;
        }

        private void CheckNearestInteraction(bool allowInputTrigger = true)
        {
            if (_heroActor == null)
            {
                _currentNearestSpot = null;
                return;
            }

            bool dwarfPresent = DwarfWorkshopConditionalGroup == null || DwarfWorkshopConditionalGroup.activeSelf;
            InteractableSpot nearest = null;
            float bestNormalizedDist = float.MaxValue;
            float shipCheckpointDist = float.MaxValue;

            Vector2 heroXZ = new Vector2(_heroActor.position.x, _heroActor.position.z);
            for (int i = 0; i < _interactables.Count; i++)
            {
                var spot = _interactables[i];
                if (spot.Deck != ActiveDeck) continue;
                if (spot.RequiresDwarf && !dwarfPresent) continue;

                float radius = spot.EffectiveRadius(InteractionRadiusMeters);
                float d = Vector2.Distance(heroXZ, new Vector2(spot.WorldPos.x, spot.WorldPos.z));
                // Também considera proximidade direta às âncoras 3D (ex.: Anão, Balcão ou Bigorna)
                if (spot.ExtraClickAnchors != null)
                {
                    for (int a = 0; a < spot.ExtraClickAnchors.Length; a++)
                    {
                        float da = Vector2.Distance(heroXZ, new Vector2(spot.ExtraClickAnchors[a].x, spot.ExtraClickAnchors[a].z));
                        if (da < d) d = da;
                    }
                }

                if (spot.Id == "Socket_L2_ShipCheckpoint")
                    shipCheckpointDist = d;

                if (d <= radius)
                {
                    float norm = d / Mathf.Max(0.1f, radius);
                    if (norm < bestNormalizedDist)
                    {
                        bestNormalizedDist = norm;
                        nearest = spot;
                    }
                }
            }

            if (Application.isPlaying && ActiveDeck == MotherShipDeckLevel.Level2_EngineRoom && !IsAnyModalOpen)
            {
                if (shipCheckpointDist <= ShipCheckpointAutoTriggerRadiusMeters)
                {
                    if (!_shipCheckpointAutoSavedInRange)
                    {
                        _shipCheckpointAutoSavedInRange = true;
                        ActivateAndAutoSaveShipCheckpoint(openSaveSlotsModal: false);
                    }
                }
                else if (shipCheckpointDist >= ShipCheckpointRearmRadiusMeters)
                {
                    _shipCheckpointAutoSavedInRange = false;
                }
            }

            _currentNearestSpot = nearest;

            if (_promptText != null)
            {
                string move = GameInputBindings.KeycapOf(GameInputAction.MoveForward)
                    + GameInputBindings.KeycapOf(GameInputAction.MoveLeft)
                    + GameInputBindings.KeycapOf(GameInputAction.MoveBack)
                    + GameInputBindings.KeycapOf(GameInputAction.MoveRight);
                string deckHint = DesktopInputRouter.IsUsingGamepad
                    ? PlanetDiscover.Core.LocalizationCatalog.T(
                        "Analógico Esq: Andar  |  A/X: Interagir",
                        "Left Stick: Walk  |  A/X: Interact")
                    : PlanetDiscover.Core.LocalizationCatalog.T(
                        $"[{move}] ou Clique: Andar  |  [1] Comando  [2] Máquinas  [3] Quartos  [4] Hangar 360°",
                        $"[{move}] or Click: Walk  |  [1] Bridge  [2] Engineering  [3] Quarters  [4] 360° Hangar");
                _promptText.text = nearest != null
                    ? deckHint
                    : $"{deckHint}   |   " + PlanetDiscover.Core.LocalizationCatalog.T(
                        "Aproxime-se ou clique em um console, teletransporte ou NPC",
                        "Approach or click a console, teleporter, or NPC");
            }

            // TRAVA: ponto com prompt precisa de algo 3D em cima (console/porta/NPC); erro alto 1× (editor/dev build)
            if (nearest != null)
                InteractableVisualGuard.VerifyRuntimePoint(gameObject.scene, nearest.Id, nearest.WorldPos, ShipSpotVisualRadiusMeters, "nave " + ActiveDeck);

            if (allowInputTrigger && nearest != null && !UIInputBlocker.AreConfirmKeysBlocked && DesktopInputRouter.WasInteractOrConfirmPressed())
            {
                ClearClickMoveTarget();
                FaceHeroToward(nearest.PromptWorldPos);
                nearest.OnInteract?.Invoke();
                return;
            }

            _shipPromptClick = nearest != null ? nearest.OnInteract : null;
            if (_hudCanvas != null)
            {
                Font font = _hudFont != null ? _hudFont : (_promptText != null ? _promptText.font : PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont);
                _worldPrompt.Ensure(_hudCanvas.transform, font, () =>
                {
                    ClearClickMoveTarget();
                    _shipPromptClick?.Invoke();
                });
                bool show = nearest != null && !IsAnyModalOpen;
                string resolvedLabel = show
                    ? (!string.IsNullOrEmpty(nearest.LabelEn)
                        ? PlanetDiscover.Core.LocalizationCatalog.T(nearest.Label, nearest.LabelEn)
                        : nearest.Label)
                    : "";
                string text = show ? WorldInteractPromptView.CurrentInteractText(resolvedLabel, socketIsName: false) : "";
                Vector3 anchor = show ? nearest.PromptWorldPos : Vector3.zero;
                Vector3 world = show ? anchor + Vector3.up * WorldInteractPromptView.WorldHeightOffset : Vector3.zero;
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

            Vector3 dwarfNpcPos = new Vector3(MotherShipInteriorGridData.Deck2OffsetX - 4.98f, 0.3644f, 8.55f);
            Vector3 dwarfCounterPos = new Vector3(MotherShipInteriorGridData.Deck2OffsetX - 4.42f, 0.3644f, 8.55f);
            Vector3 dwarfAnvilPos = new Vector3(MotherShipInteriorGridData.Deck2OffsetX - 4.58f, 0.3644f, 6.15f);
            Vector3 diningTablePos = new Vector3(MotherShipInteriorGridData.Deck3OffsetX + 2.00f, 0.250f, 3.50f);
            foreach (var s in sockets)
            {
                if (s.SocketId == "Socket_L2_DwarfNpc3D") dwarfNpcPos = ResolveSocketWorldPos(s);
                else if (s.SocketId == "Socket_L2_DwarfCounter3D") dwarfCounterPos = ResolveSocketWorldPos(s);
                else if (s.SocketId == "Socket_L2_DwarfAnvil3D") dwarfAnvilPos = ResolveSocketWorldPos(s);
                else if (s.SocketId == "Socket_L3_BanterDiningTable") diningTablePos = ResolveSocketWorldPos(s);
            }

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
                            PromptWorldPos = pos,
                            ClickPickRadius = 1.65f,
                            Label = "Voo Espacial (Decolar no Modo Nave 3D)",
                            LabelEn = "Space Flight (Launch in 3D Ship Mode)",
                            OnInteract = OpenStarMapTravelModal
                        });
                        break;

                    case "Socket_L1_PilotHelm":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level1_Cockpit,
                            WorldPos = pos,
                            PromptWorldPos = pos,
                            ClickPickRadius = 1.50f,
                            Label = "Console de Comando — Voo Espacial (Modo Nave 3D)",
                            LabelEn = "Command Console — Space Flight (3D Ship Mode)",
                            OnInteract = OpenStarMapTravelModal
                        });
                        break;

                    case "Socket_L1_Elevator":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level1_Cockpit,
                            WorldPos = pos,
                            PromptWorldPos = pos,
                            ClickPickRadius = 1.65f,
                            Label = ElevatorPromptPt,
                            LabelEn = ElevatorPromptEn,
                            OnInteract = OpenElevatorDeckSelectorModal
                        });
                        break;

                    case "Trigger_L2_DwarfShopAndForge":
                    {
                        bool abandoned = _session?.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            PromptWorldPos = dwarfCounterPos + Vector3.up * 0.28f,
                            CustomInteractionRadius = DwarfInteractionRadiusMeters,
                            ClickPickRadius = 2.15f,
                            ExtraClickAnchors = new[] { dwarfNpcPos, dwarfCounterPos, dwarfAnvilPos },
                            RequiresDwarf = false,
                            Label = abandoned
                                ? "Terminal de Forja Automatizado (Loja · Forja +0→+17 · Gemas · Reparo)"
                                : "Falar com O Anão (Loja · Forja +0→+17 · Gemas · Reparo)",
                            LabelEn = abandoned
                                ? "Automated Forge Terminal (Shop · Forge +0→+17 · Gems · Repair)"
                                : "Talk to The Dwarf (Shop · Forge +0→+17 · Gems · Repair)",
                            OnInteract = OpenDwarfWorkshopModal
                        });
                        break;
                    }

                    case "Socket_L2_ShipCheckpoint":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            PromptWorldPos = pos + Vector3.up * 0.30f,
                            ClickPickRadius = 1.45f,
                            Label = "Checkpoint da Nave (Salvar nos 4 Slots)",
                            LabelEn = "Ship Checkpoint (Save in 4 Slots)",
                            OnInteract = OpenShipCheckpointModal
                        });
                        break;

                    case "Socket_L2_ReactorCore":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            PromptWorldPos = pos + Vector3.up * 0.40f,
                            CustomInteractionRadius = 3.85f,
                            ClickPickRadius = 1.85f,
                            Label = "Núcleo Quântico & Motor (Combustível · Motor · Reator · Escudo)",
                            LabelEn = "Quantum Core & Engine (Fuel · Engine · Reactor · Shield)",
                            OnInteract = ShowReactorCoreStatus
                        });
                        break;

                    case "Socket_L2_Elevator":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level2_EngineRoom,
                            WorldPos = pos,
                            PromptWorldPos = pos,
                            ClickPickRadius = 1.65f,
                            Label = ElevatorPromptPt,
                            LabelEn = ElevatorPromptEn,
                            OnInteract = OpenElevatorDeckSelectorModal
                        });
                        break;

                    case "Socket_L3_KitchenCounter":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            PromptWorldPos = pos + Vector3.up * 0.25f,
                            CustomInteractionRadius = 4.45f,
                            ClickPickRadius = 2.05f,
                            ExtraClickAnchors = new[] { diningTablePos },
                            Label = "Cozinha (Cozinhar Alimentos & Refeições)",
                            LabelEn = "Kitchen (Cook Food & Buff Meals)",
                            OnInteract = OpenKitchenCookingModal
                        });
                        break;

                    // Socket_L3_BanterDiningTable: conversas/banters da mesa removidos;
                    // a mesa de refeições faz parte da zona interativa da Cozinha (mesmo sistema da Base).

                    case "Socket_L3_CaptainCabin":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            PromptWorldPos = pos,
                            ClickPickRadius = 1.50f,
                            Label = "Quarto do Capitão (Dormir · 100% HP/MP · Mundo dos Sonhos)",
                            LabelEn = "Captain's Quarters (Sleep · 100% HP/MP · Dream World)",
                            OnInteract = SleepInCaptainCabinAndEnterDreamWorld
                        });
                        break;

                    case "Socket_L3_KorrAndLegendariesCabins":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            PromptWorldPos = pos,
                            ClickPickRadius = 1.50f,
                            Label = "Cabines da Tripulação (Descansar · 100% HP/MP)",
                            LabelEn = "Crew Cabins (Rest · 100% HP/MP)",
                            OnInteract = () => RestDirectlyInCrewCabins("Cabines da Tripulação")
                        });
                        break;

                    case "Socket_L3_Elevator":
                        _interactables.Add(new InteractableSpot
                        {
                            Id = s.SocketId,
                            Deck = MotherShipDeckLevel.Level3_CrewQuarters,
                            WorldPos = pos,
                            PromptWorldPos = pos + Vector3.up * 0.35f,
                            CustomInteractionRadius = 3.85f,
                            ClickPickRadius = 2.25f,
                            ExtraClickAnchors = new[] { pos + new Vector3(0f, 0.90f, -0.45f) },
                            Label = ElevatorPromptPt,
                            LabelEn = ElevatorPromptEn,
                            OnInteract = OpenElevatorDeckSelectorModal
                        });
                        break;
                }
            }
        }

        private void OpenElevatorDeckSelectorModal()
        {
            ClearClickMoveTarget();
            if ((_elevatorModal == null || !_elevatorModal.IsReady) && (_uiTheme != null || _hudCanvas != null))
                EnsureUiHostAndModals();

            if (_elevatorModal == null || !_elevatorModal.IsReady)
            {
                // Fallback seguro quando sem HUD (ex.: cena headless sem UI)
                int next = ((int)ActiveDeck + 1) > 3 ? 1 : ((int)ActiveDeck + 1);
                SwitchToDeck((MotherShipDeckLevel)next);
                return;
            }

            _elevatorModal.Open((int)ActiveDeck);
            if (_elevatorModal.IsOpen)
            {
                _worldPrompt.Hide(1f);
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
                GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, true);
            }
        }

        /// <summary>Entrada escolhida no modal do Teletransporte: 1..3 = conveses internos; 4 = Hangar das Naves (cena própria).</summary>
        private void OnElevatorEntryChosen(int entryIndex)
        {
            if (entryIndex == MotherShipElevatorModalView.HangarDeckIndex)
            {
                EnterShipHangarFromElevator();
                return;
            }
            SelectDeckFromElevatorModal((MotherShipDeckLevel)Mathf.Clamp(entryIndex, 1, 3));
        }

        /// <summary>
        /// Hangar das Naves: a Nave-Mãe não tem hangar interno; o hangar existente é a cena <c>Scene_Hangar_360</c>
        /// (<see cref="HangarInteriorRuntimeController.EnterHangar360"/>), que devolve o jogador para a Nave-Mãe.
        /// Se a cena não estiver disponível (build sem ela / edit mode), cai na Sala de Máquinas (Deck 2) em vez de quebrar.
        /// </summary>
        private void EnterShipHangarFromElevator()
        {
            CloseElevatorModal();
            if (_session == null) return;
            string hangarTeleportToast = $"{TLoc("Teletransporte Quântico", "Quantum Teleport")}: {TLoc("HANGAR DAS NAVES", "SHIP HANGAR")}";
            if (_session.Journey != null && _session.Journey.IsMotherShipExploreQuestActive)
            {
                string deckTutorialPt = PlayerJourneyProgressState.GetMotherShipDeckTutorialText(MotherShipElevatorModalView.HangarDeckIndex, false);
                string deckTutorialEn = PlayerJourneyProgressState.GetMotherShipDeckTutorialText(MotherShipElevatorModalView.HangarDeckIndex, true);
                ShowToast(string.IsNullOrEmpty(deckTutorialPt)
                    ? hangarTeleportToast
                    : TLoc(deckTutorialPt, deckTutorialEn));
            }
            else
            {
                ShowToast(hangarTeleportToast);
            }
            if (HangarInteriorRuntimeController.EnterHangar360(_session, "Scene_MotherShip_Base"))
                return;

            ShowToast(TLoc(
                "Hangar das Naves indisponível agora — levando você à Sala de Máquinas (Deck 2).",
                "Ship Hangar unavailable right now — taking you to the Engine Room (Deck 2)."));
            if (ActiveDeck != MotherShipDeckLevel.Level2_EngineRoom)
                SwitchToDeck(MotherShipDeckLevel.Level2_EngineRoom);
        }

        /// <summary>
        /// Capital Confederada Áurea-Nexo (Cidade Principal): fecha o modal do elevador e transiciona
        /// para <c>Scene_AureaNexo</c> preservando a cena atual como retorno e usando a tela de loading oficial.
        /// </summary>
        public void TravelToAureaNexoFromElevator()
        {
            CloseElevatorModal();
            var session = _session ?? KharDunSceneRuntimeController.SharedPhase1Session;
            if (session != null)
            {
                session.RestoreIsInsideMotherShip(false);
                session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            }
            string activeScene = SceneManager.GetActiveScene().name;
            AureaNexoRuntimeController.ReturnSceneName = !string.IsNullOrEmpty(activeScene)
                ? activeScene
                : "Scene_MotherShip_Base";
            if (!MapTransitionLoadingController.TransitionToScene(
                    AureaNexoWorldData.SceneName,
                    AureaNexoWorldData.MapLoadingId,
                    session))
            {
                SceneManager.LoadScene(AureaNexoWorldData.SceneName);
            }
        }

        private void SelectDeckFromElevatorModal(MotherShipDeckLevel targetDeck)
        {
            if (targetDeck == ActiveDeck)
            {
                CloseElevatorModal();
                return;
            }
            SwitchToDeck(targetDeck);
        }

        private void CloseElevatorModal()
        {
            if (_elevatorModal != null) _elevatorModal.Hide();
            bool anyModal = IsAnyModalOpen;
            UIInputBlocker.SetModalOpen(ModalGateOwner, anyModal);
            GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, anyModal);
        }

        public void OpenKitchenCookingModal()
        {
            if (_session == null) return;
            ClearClickMoveTarget();
            if ((_kitchenModal == null || !_kitchenModal.IsReady) && (_uiTheme != null || _hudCanvas != null))
                EnsureUiHostAndModals();

            if (_kitchenModal == null || !_kitchenModal.IsReady)
            {
                _kitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                _kitchenModal.Initialize(_uiTheme, CloseKitchenCookingModal, ShowToast);
                _kitchenModal.OnDishCooked -= HandleKitchenDishCooked;
                _kitchenModal.OnDishCooked += HandleKitchenDishCooked;
            }

            if (_kitchenModal == null || !_kitchenModal.IsReady)
            {
                ShowToast(TLoc(
                    "Cozinha da Nave-Mãe indisponível neste modo sem UI.",
                    "Mothership Kitchen unavailable in this headless mode."));
                return;
            }

            _kitchenModal.Open(_session, KitchenLocation.MotherShipGalley);
            if (_kitchenModal.IsOpen)
            {
                _worldPrompt.Hide(1f);
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
                GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, true);
            }
        }

        public void CloseKitchenCookingModal()
        {
            if (_kitchenModal != null) _kitchenModal.Hide();
            _questTrackerCard?.Refresh(_session);
            bool anyModal = IsAnyModalOpen;
            UIInputBlocker.SetModalOpen(ModalGateOwner, anyModal);
            GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, anyModal);
        }

        private void HandleKitchenDishCooked()
        {
            _questTrackerCard?.Refresh(_session);
            if (_session?.Journey != null && _session.Journey.IsMotherShipExploreQuestActive)
                ShowToast(TLoc(
                    "Etapa 3/5 concluida! Cozinha prepara buffs de viagem; Cabines restauram 100% HP/MP.",
                    "Step 3/5 complete! Kitchen cooks travel buffs; Cabins restore 100% HP/MP."));
        }

        private void OpenDwarfWorkshopModal()
        {
            if (_session == null) return;
            ClearClickMoveTarget();
            bool abandoned = _session.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned;
            if (abandoned)
            {
                ShowToast(TLoc(
                    "Oficina sem o Anão — Terminal de Forja Automatizado ativado (Loja · Forja +0→+17 · Gemas · Reparo).",
                    "Workshop without the Dwarf — Automated Forge Terminal activated (Shop · Forge +0→+17 · Gems · Repair)."));
                EnsureUiHostAndModals();
                _dwarfModal.BindSession(_session);
                _dwarfModal.Open(DwarfModalView.ChoiceHub, openedFromShip: true);
                _questTrackerCard?.Refresh(_session);
                _worldPrompt.Hide(1f);
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
                return;
            }

            _session.ReconcileDwarfRescueStateForMotherShip();
            bool firstDwarfVisit = _session.Journey != null && !_session.Journey.MotherShipQuestTalkedToDwarf;
            if (_session.Journey != null) _session.Journey.MotherShipQuestTalkedToDwarf = true;
            _livingDwarf?.TriggerTradeCheer();
            var talkRes = _session.TalkToDwarfInShipEngineRoom(out var dialogueLines);
            if (firstDwarfVisit && _session.Journey != null && _session.Journey.IsMotherShipExploreQuestActive)
            {
                ShowToast(TLoc(
                    "Etapa 1/5 concluida! Oficina do Anao: Loja de itens, Forja +0->+17, Gemas e Reparo.",
                    "Step 1/5 complete! Dwarf Workshop: Item Shop, Forge +0->+17, Gems and Repair."));
            }
            else if (dialogueLines != null && dialogueLines.Count > 0)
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
            _dwarfModal.Open(DwarfModalView.ChoiceHub, openedFromShip: true);
            _questTrackerCard?.Refresh(_session);
            _worldPrompt.Hide(1f);
            UIInputBlocker.SetModalOpen(ModalGateOwner, true);
        }

        private void OpenShipCheckpointModal()
        {
            ActivateAndAutoSaveShipCheckpoint(openSaveSlotsModal: true);
        }

        private void ActivateAndAutoSaveShipCheckpoint(bool openSaveSlotsModal)
        {
            if (_session == null) return;
            // Checkpoint não cura (HP/MP só descansando nas cabines/quarto, com cura ou poção). Caído levanta com 1 HP (disco de checkpoint).
            PlanetDiscover.Core.Items.ConsumableAndFoodRules.ReviveDownedAtRestPoint(_session.PlayerSquad, isCampOrShip: false);
            string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            if (string.IsNullOrWhiteSpace(activeSceneName)) activeSceneName = "Scene_MotherShip_Base";
            const string cpLabel = "Nave-Mãe · Sala de Máquinas — Checkpoint";
            _session.RestoreActiveMotherShipDeck(ActiveDeck);
            Vector3 heroPos = _heroActor != null ? _heroActor.position : Vector3.zero;
            float heroYaw = _heroActor != null ? _heroActor.eulerAngles.y : _session.HeroYawDegrees;

            var saveRes = _session.ActivateAndPersistCheckpoint(
                "Socket_L2_ShipCheckpoint",
                cpLabel,
                activeSceneName,
                out int savedSlot,
                worldX: _heroActor != null ? heroPos.x : (float?)null,
                worldZ: _heroActor != null ? heroPos.z : (float?)null,
                yawDegrees: heroYaw);

            EnsureUiHostAndModals();
            string bannerText = savedSlot >= 1
                ? PlanetDiscover.Core.LocalizationCatalog.T($"JOGO SALVO · Slot {savedSlot}", $"GAME SAVED · Slot {savedSlot}", _session.ActiveLanguage)
                : PlanetDiscover.Core.LocalizationCatalog.T("JOGO SALVO · Nave-Mãe", "GAME SAVED · Mothership", _session.ActiveLanguage);
            _checkpointBanner?.ShowBanner(bannerText);

            if (!openSaveSlotsModal)
            {
                if (saveRes.Ok)
                {
                    ShowToast(savedSlot >= 1
                        ? TLocFmt(
                            "Jogo salvo automaticamente no Slot {0}! ([F] p/ 4 Slots)",
                            "Game auto-saved to Slot {0}! ([F] for 4 Slots)",
                            savedSlot)
                        : TLoc(
                            "Jogo salvo automaticamente na Campanha! ([F] p/ 4 Slots)",
                            "Game auto-saved to Campaign! ([F] for 4 Slots)"));
                }
                return;
            }

            _saveSlotsPanel.Open(_session, _session.CurrentSaveLocationLabel, onClosed: () =>
            {
                ShowToast(TLoc("Checkpoint da Nave-Mãe pronto.", "Mothership Checkpoint ready."));
            });
        }

        private void ShowReactorCoreStatus()
        {
            if (_session?.Journey != null)
            {
                bool firstClick = !_session.Journey.MotherShipQuestClickedWarpDrive;
                _session.Journey.MotherShipQuestClickedWarpDrive = true;
                if (firstClick)
                {
                    _questTrackerCard?.Refresh(_session);
                    ShowToast(TLoc(
                        "Etapa 2/5 concluída! Motor de Dobra / Núcleo Quântico: Combustível, Modos (Econômico/Equilibrado/Sobrecarga) e Upgrades.",
                        "Step 2/5 complete! Warp Drive / Quantum Core: Fuel, Modes (Economical/Balanced/Overdrive) and Upgrades."));
                }
            }
            if (_session?.Galaxy?.Ship == null)
            {
                ShowToast(TLoc("Núcleo Quântico estável em 100% de eficiência.", "Quantum Core stable at 100% efficiency."));
                return;
            }
            ClearClickMoveTarget();
            var ship = _session.Galaxy.Ship;
            MotherShipEngineControlSystem.EnsureConfig(ship);
            int warpTier = ship.WarpTier(_session.Upgrades != null ? _session.Upgrades.WarpDockLevel : 1);
            int shieldTier = ship.ShieldTier(_session.Upgrades != null ? _session.Upgrades.PlanetaryShieldLevel : 0);
            string planetName = _session.ActivePlanet != null ? _session.ActivePlanet.Name : TLoc("Órbita Segura", "Safe Orbit");
            string commanderName = (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0 && !string.IsNullOrWhiteSpace(_session.PlayerSquad[0].Name))
                ? _session.PlayerSquad[0].Name
                : (_session.MainStory != null ? _session.MainStory.GetBearerShortName() : TLoc("Comandante", "Commander"));

            EnsureUiHostAndModals();
            if (_shipInfoModal != null && _uiTheme != null && _uiTheme.Root != null)
            {
                Texture2D portrait = CharacterPortraitView.LoadForDialogueSpeaker(null, commanderName, fallbackToHero: true);
                _shipInfoModal.OpenReactorConsole(
                    session: _session,
                    portraitTex: portrait,
                    commanderName: commanderName,
                    onToast: ShowToast,
                    onStateMutated: () => _questTrackerCard?.Refresh(_session));
                ClearToastVisual();
                _worldPrompt.Hide(1f);
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
                GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, true);
                return;
            }

            ShowToast(TLocFmt(
                "Núcleo Quântico ESTÁVEL · Combustível {0}/{1} · Warp Tier {2} · Escudo Tier {3} · {4}",
                "Quantum Core STABLE · Fuel {0}/{1} · Warp Tier {2} · Shield Tier {3} · {4}",
                ship.Fuel, ship.MaxFuel, warpTier, shieldTier, planetName));
        }

        public void OpenShipCommsModal()
        {
            if (_session == null) return;
            ClearClickMoveTarget();
            CloseElevatorModal();
            CloseKitchenCookingModal();
            if (_starMapOverlay != null)
                _starMapOverlay.SetActive(false);

            string commanderName = (_session.PlayerSquad != null && _session.PlayerSquad.Count > 0
                && _session.PlayerSquad[0] != null && !string.IsNullOrWhiteSpace(_session.PlayerSquad[0].Name))
                ? _session.PlayerSquad[0].Name
                : (_session.MainStory != null ? _session.MainStory.GetBearerShortName() : TLoc("Comandante", "Commander"));

            EnsureUiHostAndModals();
            if (_shipInfoModal != null && _uiTheme != null && _uiTheme.Root != null)
            {
                Texture2D portrait = CharacterPortraitView.LoadForDialogueSpeaker(null, commanderName, fallbackToHero: true);
                _shipInfoModal.OpenCommsConsole(
                    session: _session,
                    portraitTex: portrait,
                    commanderName: commanderName,
                    onToast: ShowToast,
                    onStateMutated: () => _questTrackerCard?.Refresh(_session));
                ClearToastVisual();
                _worldPrompt.Hide(1f);
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
                GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, true);
                return;
            }

            ShowToast(TConquestOrLoc(
                "mothership.comms_unavailable",
                "Console de Comunicações indisponível no momento.",
                "Comms Console is currently unavailable."));
        }

        private void TickMotherShipCosmicTimeAndSurvival(float dt)
        {
            if (_session == null || _survivalRewindPending) return;
            bool paused = IsAnyModalOpen
                          || (_starMapOverlay != null && _starMapOverlay.activeSelf)
                          || TimeLoopRewindOverlay.IsPlaying
                          || InvulnerabilityGuard.IsInvulnerable;
            var surv = _session.TickCosmicTimeAndSurvival(dt, paused);
            if (surv == null) return;
            if (surv.SecondaryDeathMessages.Count > 0)
                ShowToast(surv.SecondaryDeathMessages[0]);
            else if (surv.WarningMessages.Count > 0)
                ShowToast(surv.WarningMessages[0]);

            if (surv.TriggerGameOver)
                HandleMotherShipSurvivalGameOver(surv.GameOverReason);
        }

        private void HandleMotherShipSurvivalGameOver(string reason)
        {
            if (_survivalRewindPending || _session == null) return;
            _survivalRewindPending = true;
            ClearClickMoveTarget();
            CloseElevatorModal();
            CloseShipInfoModal();
            CloseKitchenCookingModal();
            if (_conquestBriefingModal != null && _conquestBriefingModal.IsOpen) _conquestBriefingModal.Close();
            if (_dwarfModal != null) _dwarfModal.Close();
            if (_saveSlotsPanel != null) _saveSlotsPanel.Close();
            if (_starMapOverlay != null) _starMapOverlay.SetActive(false);

            string lore = string.IsNullOrWhiteSpace(reason)
                ? TLoc(
                    "GAME OVER — Fome e Sede esgotadas! Retornando ao último Checkpoint...",
                    "GAME OVER — Hunger and Thirst depleted! Returning to the last Checkpoint...")
                : reason;

            void Restore()
            {
                _session.TryRewindToLastCheckpoint(out _);
                HealEntireSquadFull();
                _survivalRewindPending = false;
            }

            if (Application.isPlaying)
                TimeLoopRewindOverlay.Play(lore, midRestore: Restore);
            else
                Restore();

            ShowToast(lore);
        }

        /// <summary>
        /// Quarto do Capitão (Deck 3): pressionar [F] executa descanso direto (sem abrir tela de conversa),
        /// restaura 100% HP/MP + checkpoint e leva ao Mundo dos Sonhos quando disponível, ou executa fade rápido (0.5s) + aviso discreto.
        /// </summary>
        private void SleepInCaptainCabinAndEnterDreamWorld()
        {
            if (_session == null) return;
            ClearClickMoveTarget();
            CloseElevatorModal();
            CloseShipInfoModal();

            _session.EnterMotherShipDeck(MotherShipDeckLevel.Level3_CrewQuarters);
            var rest = _session.RestAtCampOrShip("Quarto do Capitão", "Socket_L3_CaptainCabin");
            if (!rest.Ok)
            {
                HandleMotherShipSurvivalGameOver(rest.Message);
                return;
            }
            HealEntireSquadFull();
            PlanetDiscover.Presentation.Audio.SfxBus.RaiseRest("Quarto do Capitão");
            _worldPrompt.Hide(1f);

            var ticket = BuildCaptainCabinDreamTicket();
            LastCaptainCabinDreamTicket = ticket;
            LastSleepEnteredDreamWorld = TryBeginDreamFromCaptainCabin(ticket);
            if (LastSleepEnteredDreamWorld)
            {
                string clk = _session.Clock != null ? _session.Clock.FormatCosmicDateAndTimeCompact() : "";
                ShowToast(TLocFmt(
                    "Quarto do Capitão (-12h · {0}): adormecendo… entrando no Mundo dos Sonhos.",
                    "Captain's Quarters (-12h · {0}): falling asleep… entering the Dream World.",
                    clk));
                return;
            }

            LastCabinRestCompletedDirect = true;
            PlayFastCabinRestFadeAndFx();
            ShowToast(TLoc("HP/MP 100% restaurados", "HP/MP 100% restored"));
        }

        public DreamReturnTicket BuildCaptainCabinDreamTicket()
        {
            string sceneName = !string.IsNullOrEmpty(gameObject.scene.name)
                ? gameObject.scene.name
                : "Scene_MotherShip_Base";
            Vector3 hp = _heroActor != null
                ? _heroActor.position
                : new Vector3(MotherShipInteriorGridData.Deck3OffsetX - 2.60f, _currentFloorY, 3.00f);
            float footOffset = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            float feetY = hp.y - footOffset;
            float yaw = _heroActor != null ? _heroActor.eulerAngles.y : 90f;
            return DreamWorldRules.MakeTicket(
                sceneName,
                MapTransitionLoadingController.ResolveDefaultMapIdForScene(sceneName),
                "Socket_L3_CaptainCabin",
                hp.x, feetY, hp.z, yaw);
        }

        private bool TryBeginDreamFromCaptainCabin(DreamReturnTicket ticket)
        {
            if (!Application.isPlaying || _heroActor == null || _session == null) return false;
            if (!ticket.IsValid) return false;
            if (MapTransitionLoadingController.IsAnyTransitioning || DreamWorldState.IsDreaming) return false;
            if (!DreamWorldRules.RollDreamEntry(UnityEngine.Random.value)) return false; // t727u: 15% de chance de sonhar
            if (!Application.CanStreamedLevelBeLoaded(DreamWorldRules.SceneName)) return false;

            int crystals = DreamWorldRules.CountCollectedCrystals(_session.MainStory?.CollectedSwordFragmentNames);
            var prog = _session.Chapter01Trilogy;
            bool partner = prog != null && (prog.ValeriusKorrRecruited || prog.IsPartyMember(PartyCompanionIds.ValeriusKorr));
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            return DreamWorldDirector.BeginDream(_session, ticket, crystals, partner);
        }

        private bool TryConsumeMotherShipDreamReturn(out Vector3 pos, out float yaw, out string campSocket)
        {
            pos = Vector3.zero;
            yaw = 90f;
            campSocket = null;
            var t = KharDunSceneRuntimeController.PendingDreamReturn;
            if (!t.IsValid) return false;
            string myScene = !string.IsNullOrEmpty(gameObject.scene.name)
                ? gameObject.scene.name
                : "Scene_MotherShip_Base";
            if (!string.Equals(t.SceneName, myScene, StringComparison.OrdinalIgnoreCase))
                return false;

            KharDunSceneRuntimeController.PendingDreamReturn = default;
            pos = new Vector3(t.X, t.Y, t.Z);
            yaw = t.YawDegrees;
            campSocket = t.CampSocketName;
            return true;
        }

        private void ApplyDreamReturnPose(Vector3 dreamPos, float dreamYaw)
        {
            if (_heroActor == null) return;
            Vector3 targetPos = dreamPos;
            float navFloorY = _activeNavBounds != null ? _activeNavBounds.DefaultFloorY : dreamPos.y;

            if (!IsPointWalkableOnActiveDeck(targetPos, out navFloorY))
            {
                if (MotherShipNavigationRules.ResolveClickDestinationWalkable(
                        _activeNavBounds, targetPos.x, targetPos.z, MotherShipNavigationRules.DefaultAgentRadius,
                        out float rx, out float rz, out float ry))
                {
                    targetPos = new Vector3(rx, ry, rz);
                    navFloorY = ry;
                }
                else if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(targetPos, IsPointWalkableOnActiveDeck, out Vector3 snapped, out float snappedY))
                {
                    targetPos = snapped;
                    navFloorY = snappedY;
                }
            }

            float realGroundY = SampleShipGroundY(targetPos, navFloorY);
            _currentFloorY = realGroundY;
            float footOffset = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            _heroActor.position = new Vector3(targetPos.x, realGroundY + footOffset, targetPos.z);
            _heroActor.rotation = Quaternion.Euler(0f, dreamYaw, 0f);

            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f);
            UpdateSmartShipCamera(0f, instant: true);
            CheckNearestInteraction(allowInputTrigger: false);
        }

        private void EnsureDreamPreloadRegistration()
        {
            if (_dreamPreloadRegistered || !Application.isPlaying) return;
            _dreamPreloadRegistered = true;
            LoadingPreloadDirector.Ensure().RegisterSource(this, CollectDreamPreloadCandidates);
        }

        private void UnregisterDreamPreloadSource()
        {
            if (_dreamPreloadRegistered && LoadingPreloadDirector.Instance != null)
                LoadingPreloadDirector.Instance.UnregisterSource(this);
            _dreamPreloadRegistered = false;
        }

        private bool CollectDreamPreloadCandidates(List<PreloadCandidate> into, out bool inHeavyCombat)
        {
            inHeavyCombat = false;
            if (this == null || !isActiveAndEnabled || _heroActor == null || _session == null) return false;
            if (ActiveDeck != MotherShipDeckLevel.Level3_CrewQuarters || DreamWorldState.IsDreaming) return false;
            if (!Application.CanStreamedLevelBeLoaded(DreamWorldRules.SceneName)) return false;

            InteractableSpot cabin = null;
            for (int i = 0; i < _interactables.Count; i++)
            {
                if (string.Equals(_interactables[i].Id, "Socket_L3_CaptainCabin", StringComparison.Ordinal))
                {
                    cabin = _interactables[i];
                    break;
                }
            }
            if (cabin == null) return false;

            int crystals = DreamWorldRules.CountCollectedCrystals(_session.MainStory?.CollectedSwordFragmentNames);
            string dreamMap = DreamWorldRules.MapIdForTier(DreamWorldRules.TierForCrystals(crystals));
            float dist = Vector2.Distance(
                new Vector2(_heroActor.position.x, _heroActor.position.z),
                new Vector2(cabin.WorldPos.x, cabin.WorldPos.z));
            into.Add(new PreloadCandidate
            {
                Id = "mothership_captain_cabin_dream",
                SceneName = DreamWorldRules.SceneName,
                MapId = dreamMap,
                Distance = dist,
                StartRadius = ScenePreloadRules.CampStartRadius,
                Available = true,
                Approaching = false,
                AllowSceneLoad = false
            });
            return true;
        }

        /// <summary>
        /// Descanso direto nas Cabines (Deck 3): não abre nenhuma tela de conversa; executa fade rápido (0.5s),
        /// restaura 100% HP/MP de todo o grupo, dispara efeito visual/sonoro curto e exibe aviso discreto.
        /// </summary>
        private void RestDirectlyInCrewCabins(string areaLabel)
        {
            if (_session == null) return;
            ClearClickMoveTarget();
            CloseElevatorModal();
            CloseShipInfoModal();

            var rest = _session.RestAtCampOrShip(areaLabel);
            if (!rest.Ok)
            {
                HandleMotherShipSurvivalGameOver(rest.Message);
                return;
            }

            HealEntireSquadFull();
            PlanetDiscover.Presentation.Audio.SfxBus.RaiseRest(areaLabel);
            _worldPrompt.Hide(1f);
            LastCabinRestCompletedDirect = true;

            PlayFastCabinRestFadeAndFx();
            ShowToast(TLoc("HP/MP 100% restaurados", "HP/MP 100% restored"));
        }

        private void PlayFastCabinRestFadeAndFx()
        {
            if (!Application.isPlaying) return;

            // 1. Fade rápido não-bloqueante de 0.5s (devolve controle imediatamente)
            EnsureUiHostAndModals();
            if (_uiTheme != null && _uiTheme.Root != null)
            {
                if (_cabinRestFadeVeil == null)
                {
                    _cabinRestFadeVeil = new UnityEngine.UIElements.VisualElement { name = "MotherShipCabinFastRestFade" };
                    _cabinRestFadeVeil.pickingMode = UnityEngine.UIElements.PickingMode.Ignore;
                    _cabinRestFadeVeil.AddToClassList(CosmicThemeApplier.SkipClass);
                    _cabinRestFadeVeil.style.position = UnityEngine.UIElements.Position.Absolute;
                    _cabinRestFadeVeil.style.left = 0;
                    _cabinRestFadeVeil.style.right = 0;
                    _cabinRestFadeVeil.style.top = 0;
                    _cabinRestFadeVeil.style.bottom = 0;
                    _cabinRestFadeVeil.style.backgroundColor = new Color(0.02f, 0.04f, 0.10f, 1f);
                    _cabinRestFadeVeil.style.opacity = 0f;
                    _uiTheme.Root.Add(_cabinRestFadeVeil);
                }
                _cabinRestFadeVeil.style.display = UnityEngine.UIElements.DisplayStyle.Flex;
                _cabinRestFadeVeil.BringToFront();
                _cabinRestFadeElapsed = 0f;
            }

            // 2. Pulso visual curto de restauração (anel ciano-dourado AAA ao redor do herói)
            if (_heroActor != null)
            {
                if (_cabinRestVfxRing == null)
                {
                    _cabinRestVfxRing = InstantiateMotherShipSpaceProp("Models/SpaceProps/space_starmap_warp_ring", "MotherShipCabinRestPulseVfx", null);
                    var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                          ?? Shader.Find("Universal Render Pipeline/Unlit")
                          ?? PlayableShipVisualHelper.ResolveShipLitShader();
                    _cabinRestVfxMat = new Material(sh);
                    if (_cabinRestVfxMat.HasProperty("_Surface")) _cabinRestVfxMat.SetFloat("_Surface", 1f);
                    if (_cabinRestVfxMat.HasProperty("_Blend")) _cabinRestVfxMat.SetFloat("_Blend", 2f);
                    if (_cabinRestVfxMat.HasProperty("_SrcBlend")) _cabinRestVfxMat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    if (_cabinRestVfxMat.HasProperty("_DstBlend")) _cabinRestVfxMat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.One);
                    if (_cabinRestVfxMat.HasProperty("_ZWrite")) _cabinRestVfxMat.SetInt("_ZWrite", 0);
                    _cabinRestVfxMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    _cabinRestVfxMat.SetOverrideTag("RenderType", "Transparent");
                    _cabinRestVfxMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 12;
                    if (_cabinRestVfxMat.HasProperty("_BaseColor")) _cabinRestVfxMat.SetColor("_BaseColor", new Color(0.32f, 0.96f, 0.88f, 0.65f));
                    _cabinRestVfxMat.color = new Color(0.32f, 0.96f, 0.88f, 0.65f);
                    ApplyMotherShipMaterialToAllRenderers(_cabinRestVfxRing, _cabinRestVfxMat, castShadows: false, receiveShadows: false);
                }
                _cabinRestVfxRing.transform.position = new Vector3(_heroActor.position.x, _currentFloorY + 0.08f, _heroActor.position.z);
                _cabinRestVfxRing.transform.localScale = new Vector3(0.95f, 0.25f, 0.95f);
                _cabinRestVfxRing.SetActive(true);
                _cabinRestVfxTimer = CabinRestFadeTotalDuration;
            }
        }

        private void UpdateFastCabinRestFx(float dt)
        {
            if (_cabinRestFadeElapsed >= 0f && _cabinRestFadeVeil != null)
            {
                _cabinRestFadeElapsed += Mathf.Max(0f, dt);
                const float fadeInTime = 0.20f;
                const float fadeOutTime = 0.30f;
                if (_cabinRestFadeElapsed >= CabinRestFadeTotalDuration)
                {
                    _cabinRestFadeElapsed = -1f;
                    _cabinRestFadeVeil.style.opacity = 0f;
                    _cabinRestFadeVeil.style.display = UnityEngine.UIElements.DisplayStyle.None;
                }
                else if (_cabinRestFadeElapsed <= fadeInTime)
                {
                    float t = Mathf.Clamp01(_cabinRestFadeElapsed / fadeInTime);
                    _cabinRestFadeVeil.style.opacity = Mathf.SmoothStep(0f, 0.78f, t);
                }
                else
                {
                    float t = Mathf.Clamp01((_cabinRestFadeElapsed - fadeInTime) / fadeOutTime);
                    _cabinRestFadeVeil.style.opacity = Mathf.SmoothStep(0.78f, 0f, t);
                }
            }

            if (_cabinRestVfxTimer > 0f && _cabinRestVfxRing != null)
            {
                _cabinRestVfxTimer -= Mathf.Max(0f, dt);
                float p = 1f - Mathf.Clamp01(_cabinRestVfxTimer / CabinRestFadeTotalDuration);
                float radius = Mathf.Lerp(0.95f, 2.65f, p);
                float height = Mathf.Lerp(0.03f, 1.35f, p * 0.55f);
                _cabinRestVfxRing.transform.localScale = new Vector3(radius, height, radius);
                if (_heroActor != null)
                    _cabinRestVfxRing.transform.position = new Vector3(_heroActor.position.x, _currentFloorY + height * 0.5f, _heroActor.position.z);

                if (_cabinRestVfxMat != null)
                {
                    float alpha = (1f - p) * 0.52f;
                    Color c = Color.Lerp(new Color(0.28f, 0.96f, 0.88f, alpha), new Color(1.00f, 0.86f, 0.36f, alpha), p);
                    if (_cabinRestVfxMat.HasProperty("_BaseColor")) _cabinRestVfxMat.SetColor("_BaseColor", c);
                    _cabinRestVfxMat.color = c;
                }

                if (_cabinRestVfxTimer <= 0f)
                    _cabinRestVfxRing.SetActive(false);
            }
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

        /// <summary>Cena da 3ª fase (mesmo nome de VaelMoraFeature.SceneName, que fica no assembly de Vael-Mora).</summary>
        public const string VaelMoraSceneName = "Scene_VaelMora";

        private void LaunchSpaceFlight3DFromMotherShip()
        {
            if (_session == null) return;
            // DS-224: durante a missão "Explorar os 4 Módulos", zarpar só após cumprir as etapas anteriores (ordem cronológica).
            var jq = _session.Journey;
            if (jq != null && jq.IsMotherShipExploreQuestActive)
            {
                if (!jq.MotherShipQuestTalkedToDwarf && _session.CenarioCBossDilemma != null && _session.CenarioCBossDilemma.KorrCityAbandoned)
                    jq.MotherShipQuestTalkedToDwarf = true;
            }
            if (jq != null && jq.IsMotherShipExploreQuestActive
                && !(jq.MotherShipQuestTalkedToDwarf && jq.MotherShipQuestClickedWarpDrive && jq.MotherShipQuestCookedFirstDish && jq.MotherShipHangarStepCompleted))
            {
                ShowToast(TLoc(jq.GetMotherShipExploreQuestObjectivePt(), jq.GetMotherShipExploreQuestObjectiveEn()));
                return;
            }
            if (_session.Journey != null)
            {
                _session.Journey.CompleteMotherShipBridgeLaunch();
                if (string.IsNullOrWhiteSpace(_session.PendingCosmicStoryActId))
                {
                    string pendingAct = _session.Journey.GetPendingInterleavedCosmicActId();
                    if (!string.IsNullOrWhiteSpace(pendingAct)
                        && !string.Equals(pendingAct, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase))
                    {
                        _session.PendingCosmicStoryActId = pendingAct;
                    }
                }
            }
            var launch = _session.LaunchIntoSpaceFlight3D();
            if (!launch.Ok)
            {
                ShowToast(launch.Message);
                return;
            }
            _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            GameBootstrapController.PendingCrossScenePlanetResume = true;
            GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            if (_starMapOverlay != null)
                _starMapOverlay.SetActive(false);
            ShowToast(launch.Message);
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
            {
                if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", _session))
                    UnityEngine.SceneManagement.SceneManager.LoadScene("PlanetDiscover", UnityEngine.SceneManagement.LoadSceneMode.Single);
            }
        }

        private static CosmicStoryActDefinition ResolveCosmicActIncludingExtended(string actId)
        {
            if (string.IsNullOrWhiteSpace(actId)) return null;
            var allActs = PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.GetAllActsWithExtended();
            for (int i = 0; i < allActs.Count; i++)
            {
                if (string.Equals(allActs[i].ActId, actId.Trim(), StringComparison.OrdinalIgnoreCase))
                    return allActs[i];
            }
            return PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.GetAct(actId);
        }

        private struct QuickConquestEntry
        {
            public string PlanetId;
            public string PlanetName;
            public bool IsSiege;
            public bool IsSecret;
        }

        private static readonly string[] SecretQuickConquestPlanetIds =
        {
            SecretPlanetSceneCatalog.ObsidianOrbPlanetId,
            SecretPlanetSceneCatalog.NebulaDraconisPlanetId,
            SecretPlanetSceneCatalog.EtherForgePlanetId,
            SecretPlanetSceneCatalog.ThroneOfStarsPlanetId
        };

        private static bool IsSecretQuickConquestPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            for (int i = 0; i < SecretQuickConquestPlanetIds.Length; i++)
            {
                if (string.Equals(planetId, SecretQuickConquestPlanetIds[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsQuickConquestDisabledBySecretCatalog(string planetId)
        {
            return SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec)
                && !spec.SupportsPlanetaryConquestRts;
        }

        private void OpenArchonFortressFromMotherShip()
        {
            if (_session == null) return;
            string archonScene = PlanetDiscover.Core.ArchonBase.ArchonBaseWorldData.SceneName;
            if (!Application.CanStreamedLevelBeLoaded(archonScene))
            {
                ShowToast(ConquestLocalization.Format(
                    "conquest.archon_fortress_missing",
                    "{0}: cena indisponível no build.",
                    "{0}: scene unavailable in build.",
                    ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress")));
                return;
            }

            try
            {
                if (!_session.SaveActiveCampaignDirect())
                    Debug.LogWarning("[MotherShip] SaveActiveCampaignDirect retornou falso antes de abrir Fortaleza Arconde.");
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MotherShip] Falha ao salvar sessao antes de abrir Fortaleza Arconde: " + ex.Message);
            }

            _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            if (_starMapOverlay != null)
                _starMapOverlay.SetActive(false);

            if (!SquadBattleLauncher.LaunchArchonBase())
            {
                if (_starMapOverlay != null)
                    _starMapOverlay.SetActive(true);
                ShowToast(ConquestLocalization.Format(
                    "conquest.archon_fortress_failed",
                    "Não foi possível abrir {0}.",
                    "Could not open {0}.",
                    ConquestLocalization.T("conquest.archon_fortress", "Fortaleza Arconde", "Archon Fortress")));
            }
        }

        private PlanetNode ResolveOrCreateBriefingPlanetNode(string planetId, string planetName, int fallbackTier)
        {
            var node = _session?.Galaxy?.GetPlanetOrSecret(planetId);
            if (node != null) return node;
            return new PlanetNode
            {
                PlanetId = planetId,
                Name = !string.IsNullOrWhiteSpace(planetName) ? planetName : planetId,
                DangerLevel = Math.Max(1, fallbackTier)
            };
        }

        private void OpenConquestBriefingFromMotherShip(PlanetNode planet, Func<string, SquadAiDifficulty, bool> onLaunch)
        {
            if (_session == null || planet == null) return;
            bool restoreStarMap = _starMapOverlay != null && _starMapOverlay.activeSelf;
            if (restoreStarMap)
                _starMapOverlay.SetActive(false);

            bool launchedFromBriefing = false;
            _conquestBriefingModal = PlanetaryConquestBriefingModalView.GetOrCreate(transform);
            _conquestBriefingModal.Show(
                _session,
                planet,
                onLaunch: (chosenPid, chosenDifficulty) =>
                {
                    if (this == null || _session == null) return;
                    bool launched = onLaunch != null && onLaunch(chosenPid, chosenDifficulty);
                    launchedFromBriefing = launched;
                    if (launched)
                    {
                        if (_starMapOverlay != null)
                            _starMapOverlay.SetActive(false);
                    }
                    else if (restoreStarMap && _starMapOverlay != null)
                    {
                        _starMapOverlay.SetActive(true);
                    }
                },
                onClose: () =>
                {
                    if (this == null) return;
                    if (!launchedFromBriefing && restoreStarMap && _starMapOverlay != null)
                        _starMapOverlay.SetActive(true);
                    bool anyModal = IsAnyModalOpen;
                    UIInputBlocker.SetModalOpen(ModalGateOwner, anyModal);
                    GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, anyModal);
                });

            UIInputBlocker.SetModalOpen(ModalGateOwner, true);
            GameCursorTheme.SetUiPointerRequired(ShipCursorOwner, true);
        }

        private void LaunchPlanetaryConquestFromMotherShip(string planetId, string planetName)
        {
            if (_session == null || string.IsNullOrWhiteSpace(planetId)) return;

            if (StarGalaxySystem.IsExtraCosmosConquestPlanetId(planetId))
                _session.Galaxy?.EnsureExtraConquestPlanetRegistered(planetId);
            _session.PlanetConquest?.EnsureInitializedForGalaxy(_session.Galaxy);
            bool isUnderSiege = _session.PlanetConquest != null && _session.PlanetConquest.IsPlanetUnderSiege(planetId);
            if (!isUnderSiege && IsQuickConquestDisabledBySecretCatalog(planetId))
            {
                ShowToast(ConquestLocalization.Format(
                    "conquest.not_supported_secret",
                    "{0} não suporta Conquista Planetária RTS.",
                    "{0} does not support Planetary Conquest RTS.",
                    !string.IsNullOrWhiteSpace(planetName) ? planetName : planetId));
                return;
            }
            bool isSecretPlanet = IsSecretQuickConquestPlanetId(planetId);

            if (isUnderSiege || isSecretPlanet)
            {
                var targetNode = _session.Galaxy?.GetPlanetOrSecret(planetId);
                string resolvedName = !string.IsNullOrWhiteSpace(targetNode?.Name)
                    ? targetNode.Name
                    : (!string.IsNullOrWhiteSpace(planetName) ? planetName : planetId);
                int tier = targetNode != null ? Math.Max(1, targetNode.DangerLevel) : 1;
                var briefingNode = targetNode ?? ResolveOrCreateBriefingPlanetNode(planetId, resolvedName, tier);

                OpenConquestBriefingFromMotherShip(briefingNode, (chosenPid, chosenDifficulty) =>
                {
                    string launchPlanetId = !string.IsNullOrWhiteSpace(chosenPid) ? chosenPid : planetId;
                    _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                    KharDunSceneRuntimeController.SharedPhase1Session = _session;

                    ShowToast(isUnderSiege
                        ? ConquestLocalization.Format(
                            "conquest.launching_siege_defense",
                            "Iniciando defesa contra cerco em {0}...",
                            "Launching siege defense on {0}...",
                            resolvedName)
                        : ConquestLocalization.Format(
                            "conquest.launching_rts",
                            "Iniciando Conquista Planetária RTS em {0}...",
                            "Launching Planetary Conquest RTS on {0}...",
                            resolvedName));

                    return SquadBattleLauncher.LaunchPlanetaryConquest(
                        _session,
                        launchPlanetId,
                        resolvedName,
                        tier,
                        chosenDifficulty,
                        onComplete: won =>
                        {
                            if (this == null || _session == null) return;
                            _session.RestoreIsInsideMotherShip(true);
                            KharDunSceneRuntimeController.SharedPhase1Session = _session;
                            if (won)
                            {
                                ShowToast(isUnderSiege
                                    ? ConquestLocalization.Format(
                                        "conquest.siege_defended",
                                        "Cerco repelido em {0}! Tributos restaurados.",
                                        "Siege repelled on {0}! Tributes restored.",
                                        resolvedName)
                                    : ConquestLocalization.Format(
                                        "conquest.victory_return_ship",
                                        "Vitória em {0}! Retornando à Nave-Mãe.",
                                        "Victory on {0}! Returning to the MotherShip.",
                                        resolvedName));
                            }
                            else
                            {
                                ShowToast(ConquestLocalization.Format(
                                    "conquest.not_completed_retry",
                                    "Batalha em {0} não concluída. Reorganize sua frota e tente novamente.",
                                    "Battle on {0} not completed. Regroup your fleet and try again.",
                                    resolvedName));
                            }
                        },
                        onRefreshAfterConquest: _ => { },
                        onSaveGame: () => _session?.SaveActiveCampaignDirect(),
                        onShowToast: (msg, style, dur) => { if (this != null) ShowToast(msg); },
                        allowAutoFoundBase: false);
                });
                return;
            }

            if (TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(planetId))
            {
                string terraNovaId = TerraNovaOrbitalEntryRules.TerraNovaPlanetId;
                var terraNovaNode = _session.Galaxy?.GetPlanet(terraNovaId);
                var terraNovaRec = _session.PlanetConquest != null && terraNovaNode != null
                    ? _session.PlanetConquest.GetOrCreateRecord(terraNovaNode)
                    : _session.PlanetConquest?.GetRecord(terraNovaId);

                bool mustLaunchConquestFirst = terraNovaRec != null
                    ? (!terraNovaRec.GroundBattleWon && !terraNovaRec.IsConquered)
                    : _session.ShouldLaunchTerraNovaConquestFirst();

                if (mustLaunchConquestFirst)
                {
                    string tnName = !string.IsNullOrWhiteSpace(terraNovaNode?.Name)
                        ? terraNovaNode.Name
                        : (!string.IsNullOrWhiteSpace(planetName) ? planetName : "Terra Nova");
                    int tnTier = terraNovaNode != null ? Math.Max(1, terraNovaNode.DangerLevel) : 1;
                    var briefingNode = terraNovaNode ?? ResolveOrCreateBriefingPlanetNode(terraNovaId, tnName, tnTier);

                    OpenConquestBriefingFromMotherShip(briefingNode, (chosenPid, chosenDifficulty) =>
                    {
                        _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                        KharDunSceneRuntimeController.SharedPhase1Session = _session;

                        ShowToast(ConquestLocalization.Format(
                            "conquest.launching_rts",
                            "Iniciando Conquista Planetária RTS em {0}...",
                            "Launching Planetary Conquest RTS on {0}...",
                            tnName));
                        return SquadBattleLauncher.LaunchPlanetaryConquest(
                            _session,
                            terraNovaId,
                            tnName,
                            tnTier,
                            chosenDifficulty,
                            onComplete: won =>
                            {
                                if (this == null || _session == null) return;
                                KharDunSceneRuntimeController.SharedPhase1Session = _session;
                                var postRec = _session.PlanetConquest?.GetRecord(terraNovaId);
                                if (won && postRec != null && postRec.IsConquered)
                                {
                                    _session.RestoreIsInsideMotherShip(false);
                                    _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
                                    _session.CurrentMode = GameModeState.FarmAndExplore;
                                    if (_session.Galaxy?.Ship != null)
                                        _session.Galaxy.Ship.CurrentPlanetId = terraNovaId;
                                    GameBootstrapController.PendingCrossScenePlanetResume = true;
                                    GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = false;
                                    GameBootstrapController.PendingCrossSceneOrbitalCombatLaunch = false;
                                    GameBootstrapController.PendingCrossSceneConquestPlanetId = null;
                                    if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
                                    {
                                        if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", terraNovaId, _session))
                                            UnityEngine.SceneManagement.SceneManager.LoadScene("PlanetDiscover", UnityEngine.SceneManagement.LoadSceneMode.Single);
                                    }
                                }
                                else if (won)
                                {
                                    _session.RestoreIsInsideMotherShip(true);
                                    ShowToast(ConquestLocalization.Format(
                                        "conquest.victory_return_ship",
                                        "Vitória em {0}! Retornando à Nave-Mãe.",
                                        "Victory on {0}! Returning to the MotherShip.",
                                        tnName));
                                }
                                else
                                {
                                    _session.RestoreIsInsideMotherShip(true);
                                    ShowToast(ConquestLocalization.Format(
                                        "conquest.not_completed_retry",
                                        "Conquista de {0} não concluída. Reorganize sua frota e tente novamente.",
                                        "Conquest of {0} not completed. Regroup your fleet and try again.",
                                        tnName));
                                }
                            },
                            onRefreshAfterConquest: _ => { },
                            onSaveGame: () => _session?.SaveActiveCampaignDirect(),
                            onShowToast: (msg, style, dur) => { if (this != null) ShowToast(msg); });
                    });
                    return;
                }
            }

            _session.RestoreIsInsideMotherShip(false);
            _session.KoorDwarfMerchant?.ClearBuybackOnLeaveShip();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.CurrentMode = GameModeState.FarmAndExplore;
            if (_session.Galaxy?.Ship != null)
                _session.Galaxy.Ship.CurrentPlanetId = planetId;
            GameBootstrapController.PendingCrossScenePlanetResume = true;
            GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = false;
            GameBootstrapController.PendingCrossSceneOrbitalCombatLaunch = false;
            GameBootstrapController.PendingCrossSceneConquestPlanetId = planetId;
            if (_starMapOverlay != null)
                _starMapOverlay.SetActive(false);
            ShowToast(ConquestLocalization.Format(
                "conquest.preparing_rts",
                "Preparando Conquista Planetária RTS em {0}...",
                "Preparing Planetary Conquest RTS on {0}...",
                !string.IsNullOrWhiteSpace(planetName) ? planetName : planetId));
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
            {
                if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", planetId, _session))
                    UnityEngine.SceneManagement.SceneManager.LoadScene("PlanetDiscover", UnityEngine.SceneManagement.LoadSceneMode.Single);
            }
        }

        private void OpenStarMapTravelModal()
        {
            if (_starMapOverlay == null || _starMapListRoot == null || _session == null) return;

            for (int i = _starMapListRoot.childCount - 1; i >= 0; i--)
                Destroy(_starMapListRoot.GetChild(i).gameObject);

            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            if (_spaceFlightBannerTex == null)
                _spaceFlightBannerTex = Resources.Load<Texture2D>(SpaceFlightBannerResourcePath);

            // Moldura externa neon ciano do banner clicável (proporção exata 16:9 sem distorção)
            // Compactada verticalmente com segurança para exibir Fortaleza Arconde, Bônus de Império, Cercos e grade RTS rolável abaixo.
            var frameGo = new GameObject("SpaceFlightHeroFrame");
            frameGo.transform.SetParent(_starMapListRoot, false);
            var frameRt = frameGo.AddComponent<RectTransform>();
            frameRt.anchoredPosition = new Vector2(0f, 100f);
            frameRt.sizeDelta = new Vector2(656f, 376f);
            CosmicOrnateGraphic.Create(frameGo.transform, "OrnateFrame", CosmicOrnateStyle.Card, 11f);

            // Cartão clicável da arte VOO ESPACIAL (640 x 360 = 16:9 exato)
            var heroCard = new GameObject("SpaceFlightHeroCard");
            heroCard.transform.SetParent(frameGo.transform, false);
            var cardRt = heroCard.AddComponent<RectTransform>();
            cardRt.anchoredPosition = Vector2.zero;
            cardRt.sizeDelta = new Vector2(640f, 360f);

            var heroArt = heroCard.AddComponent<RawImage>();
            heroArt.texture = _spaceFlightBannerTex;
            heroArt.color = _spaceFlightBannerTex != null
                ? new Color(0.96f, 0.98f, 1.00f, 1.00f)
                : new Color(0.05f, 0.14f, 0.28f, 1.00f);
            heroArt.uvRect = new Rect(0f, 0f, 1f, 1f);

            var cardBtn = heroCard.AddComponent<Button>();
            cardBtn.targetGraphic = heroArt;
            var cardColors = cardBtn.colors;
            cardColors.normalColor = new Color(0.95f, 0.98f, 1.00f, 1.00f);
            cardColors.highlightedColor = Color.white;
            cardColors.pressedColor = new Color(0.76f, 0.94f, 1.00f, 1.00f);
            cardColors.selectedColor = Color.white;
            cardBtn.colors = cardColors;
            cardBtn.onClick.AddListener(LaunchSpaceFlight3DFromMotherShip);

            // Atos Cósmicos II-X intercalados (incluindo os estendidos VII-X via GetAllActsWithExtended)
            var allCosmicActs = PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.GetAllActsWithExtended();
            int completedActsCount = 0;
            if (_session.CosmicStory != null && allCosmicActs != null)
            {
                for (int i = 0; i < allCosmicActs.Count; i++)
                {
                    if (_session.CosmicStory.IsActCompleted(allCosmicActs[i].ActId))
                        completedActsCount++;
                }
            }

            string pendingActId = _session?.Journey != null ? _session.Journey.GetPendingInterleavedCosmicActId() : string.Empty;
            if (_session?.Journey != null && _session.Journey.IsMotherShipExploreQuestActive && string.IsNullOrEmpty(pendingActId))
                pendingActId = PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act2Id;
            if (string.IsNullOrEmpty(pendingActId) && !string.IsNullOrWhiteSpace(_session?.PendingCosmicStoryActId))
                pendingActId = _session.PendingCosmicStoryActId;

            var pendingActDef = !string.IsNullOrEmpty(pendingActId)
                && !string.Equals(pendingActId, PlanetDiscover.Core.Cosmos.CosmicStoryCampaignCatalog.Act1Id, StringComparison.OrdinalIgnoreCase)
                ? ResolveCosmicActIncludingExtended(pendingActId)
                : null;
            string revealedPlanetId = pendingActDef != null
                ? PlayerJourneyProgressState.GetRevealedPlanetIdForCosmicAct(pendingActDef.ActId)
                : string.Empty;
            string revealedNextBody = pendingActDef != null
                ? TLoc(
                    PlayerJourneyProgressState.GetBodyDisplayNamePt(revealedPlanetId),
                    PlayerJourneyProgressState.GetBodyDisplayNameEn(revealedPlanetId))
                : string.Empty;

            // Badge superior esquerdo indicando Modo Nave 3D (ou próximo Ato Cósmico II-X)
            var badgeGo = new GameObject("SpaceFlightModeBadge");
            badgeGo.transform.SetParent(heroCard.transform, false);
            var badgeRt = badgeGo.AddComponent<RectTransform>();
            badgeRt.anchorMin = new Vector2(0f, 1f);
            badgeRt.anchorMax = new Vector2(0f, 1f);
            badgeRt.pivot = new Vector2(0f, 1f);
            badgeRt.anchoredPosition = new Vector2(16f, -14f);
            badgeRt.sizeDelta = new Vector2(360f, 28f);
            CosmicOrnateGraphic.Create(badgeGo.transform, "OrnateFrame", CosmicOrnateStyle.Pill);
            string badgeLabel = pendingActDef != null
                ? TLocFmt(
                    "PRÓXIMO: {0} CÓSMICO · ATOS {1}/{2}",
                    "NEXT: {0} COSMIC · ACTS {1}/{2}",
                    pendingActDef.CodeLabel, completedActsCount, allCosmicActs.Count)
                : TLocFmt(
                    "MODO NAVE 3D · ATOS CÓSMICOS {0}/{1}",
                    "3D SHIP MODE · COSMIC ACTS {0}/{1}",
                    completedActsCount, allCosmicActs.Count);
            var badgeTxt = CreateText(badgeGo.transform, "BadgeLbl", badgeLabel,
                font, 11, new Color(0.54f, 0.96f, 1.00f), Vector2.zero, new Vector2(346f, 24f));
            badgeTxt.raycastTarget = false;

            // Faixa inferior translúcida sobre a arte com o título VOO ESPACIAL
            var scrimGo = new GameObject("SpaceFlightBannerScrim");
            scrimGo.transform.SetParent(heroCard.transform, false);
            var scrimRt = scrimGo.AddComponent<RectTransform>();
            scrimRt.anchorMin = new Vector2(0f, 0f);
            scrimRt.anchorMax = new Vector2(1f, 0f);
            scrimRt.pivot = new Vector2(0.5f, 0f);
            scrimRt.anchoredPosition = Vector2.zero;
            scrimRt.sizeDelta = new Vector2(0f, 96f);
            var scrimImg = scrimGo.AddComponent<Image>();
            scrimImg.color = new Color(0.01f, 0.03f, 0.08f, 0.84f);
            scrimImg.raycastTarget = false;

            var scrimLineGo = new GameObject("ScrimAccentLine");
            scrimLineGo.transform.SetParent(scrimGo.transform, false);
            var scrimLineRt = scrimLineGo.AddComponent<RectTransform>();
            scrimLineRt.anchorMin = new Vector2(0f, 1f);
            scrimLineRt.anchorMax = new Vector2(1f, 1f);
            scrimLineRt.pivot = new Vector2(0.5f, 1f);
            scrimLineRt.anchoredPosition = Vector2.zero;
            scrimLineRt.sizeDelta = new Vector2(0f, 2f);
            var scrimLineImg = scrimLineGo.AddComponent<Image>();
            scrimLineImg.color = new Color(1.00f, 0.83f, 0.42f, 0.78f);
            scrimLineImg.raycastTarget = false;

            string titleLabel = pendingActDef != null
                ? $"{pendingActDef.CodeLabel}: {TLoc(pendingActDef.TitlePt, pendingActDef.TitleEn)}"
                : TLoc("VOO ESPACIAL", "SPACE FLIGHT");
            var heroTitle = CreateText(scrimGo.transform, "SpaceFlightTitle", titleLabel,
                font, pendingActDef != null ? 20 : 25, new Color(1.00f, 0.95f, 0.80f), new Vector2(0f, 17f), new Vector2(608f, 36f));
            heroTitle.raycastTarget = false;
            var titleShadow = heroTitle.gameObject.AddComponent<Shadow>();
            titleShadow.effectColor = new Color(0.06f, 0.68f, 0.96f, 0.85f);
            titleShadow.effectDistance = new Vector2(0f, -2f);

            string subLabel = pendingActDef != null
                ? TLocFmt(
                    "Sair da Nave-Mãe inicia {0} Cósmico. Vença para liberar {1} no Atlas Estelar.",
                    "Leaving the Mothership starts Cosmic {0}. Win to unlock {1} on the Star Atlas.",
                    pendingActDef.CodeLabel, revealedNextBody)
                : TLoc(
                    "Clique na imagem ou no botão abaixo para pilotar sua nave pelo Espaço 3D — a única maneira de chegar nos planetas.",
                    "Click the image or the button below to pilot your ship through 3D Space — the only way to reach planets.");
            var heroSub = CreateText(scrimGo.transform, "SpaceFlightSubtitle", subLabel,
                font, 11, new Color(0.76f, 0.94f, 1.00f), new Vector2(0f, -19f), new Vector2(608f, 34f));
            heroSub.fontStyle = FontStyle.Normal;
            heroSub.raycastTarget = false;

            // Botão principal de decolagem (mesmo nome LaunchSpaceBtn) + atalhos Fortaleza Arconde e Comunicações
            var btnGo = new GameObject("LaunchSpaceBtn");
            btnGo.transform.SetParent(_starMapListRoot, false);
            var btnRt = btnGo.AddComponent<RectTransform>();
            btnRt.anchoredPosition = new Vector2(-199f, -118f);
            btnRt.sizeDelta = new Vector2(434f, 46f);
            var btnImg = btnGo.AddComponent<Image>();
            btnImg.color = Color.white;
            var launchBtn = btnGo.AddComponent<Button>();
            launchBtn.targetGraphic = btnImg;
            launchBtn.onClick.AddListener(LaunchSpaceFlight3DFromMotherShip);
            CosmicOrnateGraphic.DressButton(launchBtn, CosmicOrnateStyle.HeroButton);
            string btnLabel = pendingActDef != null
                ? TLocFmt(
                    "SAIR DA NAVE -> {0} CÓSMICO",
                    "LEAVE SHIP -> COSMIC {0}",
                    pendingActDef.CodeLabel)
                : TLoc("DECOLAR — VOO ESPACIAL", "LAUNCH — SPACE FLIGHT");
            var btnLbl = CreateText(btnGo.transform, "Lbl", btnLabel,
                font, 15, new Color(1.00f, 0.97f, 0.86f), Vector2.zero, new Vector2(394f, 36f));
            btnLbl.resizeTextForBestFit = true;
            btnLbl.resizeTextMinSize = 10;
            btnLbl.resizeTextMaxSize = 15;
            btnLbl.raycastTarget = false;
            var btnLblGlow = btnLbl.gameObject.AddComponent<Shadow>();
            btnLblGlow.effectColor = new Color(0.00f, 0.10f, 0.22f, 0.95f);
            btnLblGlow.effectDistance = new Vector2(1.5f, -1.5f);

            string archonLabel = ConquestLocalization.T(
                "conquest.archon_fortress",
                "Fortaleza Arconde",
                "Archon Fortress").ToUpperInvariant();
            CreateCompactStarMapButton(
                _starMapListRoot,
                "BtnArchonFortress",
                archonLabel,
                new Color(0.36f, 0.16f, 0.18f, 0.96f),
                CosmicOrnateStyle.Button,
                new Vector2(132f, -118f),
                new Vector2(204f, 46f),
                font,
                12,
                OpenArchonFortressFromMotherShip);

            string commsLabel = TConquestOrLoc(
                "mothership.comms_btn",
                "Comunicações",
                "Comms").ToUpperInvariant();
            CreateCompactStarMapButton(
                _starMapListRoot,
                "BtnShipComms",
                commsLabel,
                new Color(0.16f, 0.18f, 0.20f, 0.96f),
                CosmicOrnateStyle.Button,
                new Vector2(331f, -118f),
                new Vector2(170f, 46f),
                font,
                12,
                OpenShipCommsModal);

            // Faixa de Bônus de Império Galáctico + Alerta de Cerco Arconde
            var conquestMgr = _session.PlanetConquest;
            conquestMgr?.EnsureInitializedForGalaxy(_session.Galaxy);
            var empireBonuses = conquestMgr != null ? conquestMgr.GetGalacticConquestBonuses() : new GalacticConquestBonuses();
            var activeSieges = new List<ColonySiegeAlert>();
            if (conquestMgr?.ActiveSieges != null)
            {
                for (int i = 0; i < conquestMgr.ActiveSieges.Count; i++)
                {
                    var siege = conquestMgr.ActiveSieges[i];
                    if (siege != null && siege.Active)
                        activeSieges.Add(siege);
                }
            }

            var empireGo = new GameObject("GalacticEmpireSummaryBar");
            empireGo.transform.SetParent(_starMapListRoot, false);
            var empireRt = empireGo.AddComponent<RectTransform>();
            empireRt.anchoredPosition = new Vector2(0f, -168f);
            empireRt.sizeDelta = new Vector2(832f, 38f);
            var empireBg = empireGo.AddComponent<Image>();
            bool hasSiege = activeSieges.Count > 0;
            empireBg.color = hasSiege
                ? new Color(0.28f, 0.08f, 0.08f, 0.92f)
                : new Color(0.04f, 0.10f, 0.18f, 0.88f);
            var empireOutline = empireGo.AddComponent<Outline>();
            empireOutline.effectColor = hasSiege
                ? new Color(0.96f, 0.36f, 0.24f, 0.85f)
                : new Color(0.28f, 0.72f, 0.92f, 0.65f);
            empireOutline.effectDistance = new Vector2(1.5f, -1.5f);

            string extraSiegesSuffix = activeSieges.Count > 1 ? $" (+{activeSieges.Count - 1})" : string.Empty;
            string empireText = hasSiege
                ? ConquestLocalization.Format(
                    "conquest.empire_siege_bar",
                    "ALERTA DE CERCO ARCONDE em {0}{1} (Tributo -50%) · Colônias: {2} · Prod. +{3:0}% · Warp -{4:0}% · RTS +{5} Supr.",
                    "ARCHON SIEGE ALERT on {0}{1} (Tribute -50%) · Colonies: {2} · Prod. +{3:0}% · Warp -{4:0}% · RTS +{5} Supply",
                    activeSieges[0].PlanetName,
                    extraSiegesSuffix,
                    empireBonuses.ConqueredColonyCount,
                    empireBonuses.PassiveProductionBonusPct,
                    empireBonuses.WarpFuelDiscountPct,
                    empireBonuses.InitialRtsSupplyBonus)
                : ConquestLocalization.Format(
                    "conquest.empire_summary_bar",
                    "IMPÉRIO GALÁCTICO · Colônias: {0} · Prod. Passiva: +{1:0}% · Combustível Warp: -{2:0}% · Supr. RTS Inicial: +{3}",
                    "GALACTIC EMPIRE · Colonies: {0} · Passive Prod.: +{1:0}% · Warp Fuel: -{2:0}% · Starting RTS Supply: +{3}",
                    empireBonuses.ConqueredColonyCount,
                    empireBonuses.PassiveProductionBonusPct,
                    empireBonuses.WarpFuelDiscountPct,
                    empireBonuses.InitialRtsSupplyBonus);
            var empireLbl = CreateText(empireGo.transform, "EmpireLbl", empireText,
                font, 11,
                hasSiege ? new Color(1.00f, 0.84f, 0.72f) : new Color(0.80f, 0.94f, 1.00f),
                Vector2.zero, new Vector2(812f, 32f));
            empireLbl.resizeTextForBestFit = true;
            empireLbl.resizeTextMinSize = 8;
            empireLbl.resizeTextMaxSize = 11;
            empireLbl.raycastTarget = false;

            // Atalhos rápidos de Conquista Planetária RTS:
            // 1) Planetas sob cerco (sempre primeiro, nunca ocultos)
            // 2) Planetas base da campanha + 11 cosmos_planet_* extras + 4 mundos secretos em grade rolável 3 colunas
            var seenQuickIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var quickEntries = new List<QuickConquestEntry>();
            var eligibleBase = new List<QuickConquestEntry>();
            var eligibleExtra = new List<QuickConquestEntry>();
            var eligibleSecret = new List<QuickConquestEntry>();

            if (conquestMgr != null)
            {
                for (int i = 0; i < activeSieges.Count; i++)
                {
                    var siege = activeSieges[i];
                    if (siege == null || string.IsNullOrWhiteSpace(siege.PlanetId)) continue;
                    if (!seenQuickIds.Add(siege.PlanetId)) continue;
                    var p = _session.Galaxy?.GetPlanetOrSecret(siege.PlanetId);
                    string pId = p != null && !string.IsNullOrWhiteSpace(p.PlanetId) ? p.PlanetId : siege.PlanetId;
                    string pName = p != null && !string.IsNullOrWhiteSpace(p.Name)
                        ? p.Name
                        : (!string.IsNullOrWhiteSpace(siege.PlanetName) ? siege.PlanetName : pId);
                    quickEntries.Add(new QuickConquestEntry
                    {
                        PlanetId = pId,
                        PlanetName = pName,
                        IsSiege = true,
                        IsSecret = IsSecretQuickConquestPlanetId(pId)
                    });
                }

                if (_session.Galaxy?.Planets != null)
                {
                    for (int i = 0; i < _session.Galaxy.Planets.Count; i++)
                    {
                        var p = _session.Galaxy.Planets[i];
                        if (p == null || string.IsNullOrWhiteSpace(p.PlanetId)) continue;
                        if (seenQuickIds.Contains(p.PlanetId)) continue;
                        string pName = string.IsNullOrWhiteSpace(p.Name) ? p.PlanetId : p.Name;
                        if (conquestMgr.IsPlanetUnderSiege(p.PlanetId))
                        {
                            seenQuickIds.Add(p.PlanetId);
                            quickEntries.Add(new QuickConquestEntry
                            {
                                PlanetId = p.PlanetId,
                                PlanetName = pName,
                                IsSiege = true,
                                IsSecret = IsSecretQuickConquestPlanetId(p.PlanetId)
                            });
                            continue;
                        }
                        if (IsSecretQuickConquestPlanetId(p.PlanetId) || IsQuickConquestDisabledBySecretCatalog(p.PlanetId)) continue;
                        if (!SquadPlanetTheaterCatalog.IsConquerablePlanetId(p.PlanetId)) continue;
                        var rec = conquestMgr.GetOrCreateRecord(p);
                        if (rec == null || rec.IsConquered) continue;
                        bool isTerraNova = TerraNovaOrbitalEntryRules.IsTerraNovaPlanetId(p.PlanetId);
                        bool orbitCleared = isTerraNova
                            ? (rec.OrbitCleared || rec.IsConquered || DevModeController.IsDevModeEnabled)
                            : (rec.OrbitCleared || p.OrbitalDefenseCleared || DevModeController.IsDevModeEnabled);
                        if (orbitCleared)
                        {
                            eligibleBase.Add(new QuickConquestEntry
                            {
                                PlanetId = p.PlanetId,
                                PlanetName = pName,
                                IsSiege = false,
                                IsSecret = false
                            });
                        }
                    }
                }

                // 10 mundos extras não-secretos do Cosmos (consulta read-only via GetPlanetOrSecret / GetRecord para não alterar Galaxy.Planets)
                for (int i = 0; i < StarGalaxySystem.ExtraCosmosConquestPlanetIds.Length; i++)
                {
                    string extraId = StarGalaxySystem.ExtraCosmosConquestPlanetIds[i];
                    if (string.IsNullOrWhiteSpace(extraId) || seenQuickIds.Contains(extraId) || IsQuickConquestDisabledBySecretCatalog(extraId)) continue;
                    var p = _session.Galaxy?.GetPlanetOrSecret(extraId);
                    if (p == null || string.IsNullOrWhiteSpace(p.PlanetId)) continue;
                    string pName = string.IsNullOrWhiteSpace(p.Name) ? p.PlanetId : p.Name;
                    if (conquestMgr.IsPlanetUnderSiege(p.PlanetId))
                    {
                        seenQuickIds.Add(p.PlanetId);
                        quickEntries.Add(new QuickConquestEntry
                        {
                            PlanetId = p.PlanetId,
                            PlanetName = pName,
                            IsSiege = true,
                            IsSecret = false
                        });
                        continue;
                    }
                    if (!SquadPlanetTheaterCatalog.IsConquerablePlanetId(p.PlanetId)) continue;
                    var rec = conquestMgr.GetRecord(p.PlanetId);
                    if (rec != null && rec.IsConquered) continue;
                    bool orbitCleared = (rec != null && rec.OrbitCleared) || p.OrbitalDefenseCleared || DevModeController.IsDevModeEnabled;
                    if (orbitCleared)
                    {
                        eligibleExtra.Add(new QuickConquestEntry
                        {
                            PlanetId = p.PlanetId,
                            PlanetName = pName,
                            IsSiege = false,
                            IsSecret = false
                        });
                    }
                }

                // Mundos secretos conquistáveis (consulta read-only via GetPlanetOrSecret / GetRecord para não alterar Galaxy.Planets)
                for (int i = 0; i < SecretQuickConquestPlanetIds.Length; i++)
                {
                    string secretId = SecretQuickConquestPlanetIds[i];
                    if (string.IsNullOrWhiteSpace(secretId) || seenQuickIds.Contains(secretId) || IsQuickConquestDisabledBySecretCatalog(secretId)) continue;
                    var p = _session.Galaxy?.GetPlanetOrSecret(secretId);
                    if (p == null || string.IsNullOrWhiteSpace(p.PlanetId)) continue;
                    string pName = string.IsNullOrWhiteSpace(p.Name) ? p.PlanetId : p.Name;
                    if (conquestMgr.IsPlanetUnderSiege(p.PlanetId))
                    {
                        seenQuickIds.Add(p.PlanetId);
                        quickEntries.Add(new QuickConquestEntry
                        {
                            PlanetId = p.PlanetId,
                            PlanetName = pName,
                            IsSiege = true,
                            IsSecret = true
                        });
                        continue;
                    }
                    if (!SquadPlanetTheaterCatalog.IsConquerablePlanetId(p.PlanetId)) continue;
                    var rec = conquestMgr.GetRecord(p.PlanetId);
                    if (rec != null && rec.IsConquered) continue;
                    bool orbitCleared = (rec != null && rec.OrbitCleared) || p.OrbitalDefenseCleared || DevModeController.IsDevModeEnabled;
                    if (orbitCleared)
                    {
                        eligibleSecret.Add(new QuickConquestEntry
                        {
                            PlanetId = p.PlanetId,
                            PlanetName = pName,
                            IsSiege = false,
                            IsSecret = true
                        });
                    }
                }

                // Intercala para garantir que cercos, campanha base, cosmos_planet_* e mundos secretos apareçam logo nas 6 posições visíveis
                const int visibleSlots = 6;
                int maxTotalEntries = Math.Max(26, quickEntries.Count);
                int secretReserve = Math.Min(2, eligibleSecret.Count);
                int firstBatchBase = Math.Max(0, visibleSlots - quickEntries.Count - secretReserve);
                int baseIdx = 0;
                int extraIdx = 0;
                int secretIdx = 0;

                while (baseIdx < eligibleBase.Count && baseIdx < firstBatchBase && quickEntries.Count < maxTotalEntries)
                {
                    var e = eligibleBase[baseIdx++];
                    if (seenQuickIds.Add(e.PlanetId)) quickEntries.Add(e);
                }
                while (secretIdx < eligibleSecret.Count && quickEntries.Count < visibleSlots && quickEntries.Count < maxTotalEntries)
                {
                    var e = eligibleSecret[secretIdx++];
                    if (seenQuickIds.Add(e.PlanetId)) quickEntries.Add(e);
                }
                while (baseIdx < eligibleBase.Count && quickEntries.Count < maxTotalEntries)
                {
                    var e = eligibleBase[baseIdx++];
                    if (seenQuickIds.Add(e.PlanetId)) quickEntries.Add(e);
                }
                while (extraIdx < eligibleExtra.Count && quickEntries.Count < maxTotalEntries)
                {
                    var e = eligibleExtra[extraIdx++];
                    if (seenQuickIds.Add(e.PlanetId)) quickEntries.Add(e);
                }
                while (secretIdx < eligibleSecret.Count && quickEntries.Count < maxTotalEntries)
                {
                    var e = eligibleSecret[secretIdx++];
                    if (seenQuickIds.Add(e.PlanetId)) quickEntries.Add(e);
                }
            }

            if (quickEntries.Count > 0)
            {
                const int cols = 3;
                const float viewW = 832f;
                const float viewH = 92f;
                const float btnH = 38f;
                const float gapY = 8f;
                const float topPad = 4f;

                int count = quickEntries.Count;
                int rows = (count + cols - 1) / cols;
                bool needsScroll = rows > 2;
                float contentHeight = topPad * 2f + rows * btnH + (rows - 1) * gapY;

                var scrollGo = new GameObject("QuickConquestScrollView");
                scrollGo.transform.SetParent(_starMapListRoot, false);
                var scrollRt = scrollGo.AddComponent<RectTransform>();
                scrollRt.anchoredPosition = new Vector2(0f, -240f);
                scrollRt.sizeDelta = new Vector2(viewW, viewH);

                var scrollRect = scrollGo.AddComponent<ScrollRect>();
                scrollRect.horizontal = false;
                scrollRect.vertical = needsScroll;
                scrollRect.movementType = ScrollRect.MovementType.Clamped;
                scrollRect.scrollSensitivity = 24f;

                var viewportGo = new GameObject("Viewport");
                viewportGo.transform.SetParent(scrollGo.transform, false);
                var viewportRt = viewportGo.AddComponent<RectTransform>();
                viewportRt.anchorMin = Vector2.zero;
                viewportRt.anchorMax = Vector2.one;
                viewportRt.offsetMin = Vector2.zero;
                viewportRt.offsetMax = new Vector2(needsScroll ? -14f : 0f, 0f);
                var viewportImg = viewportGo.AddComponent<Image>();
                viewportImg.color = new Color(0f, 0f, 0f, 0.01f);
                viewportImg.raycastTarget = true;
                viewportGo.AddComponent<RectMask2D>();
                scrollRect.viewport = viewportRt;

                var contentGo = new GameObject("Content");
                contentGo.transform.SetParent(viewportGo.transform, false);
                var contentRt = contentGo.AddComponent<RectTransform>();
                contentRt.anchorMin = new Vector2(0f, 1f);
                contentRt.anchorMax = new Vector2(1f, 1f);
                contentRt.pivot = new Vector2(0.5f, 1f);
                contentRt.anchoredPosition = Vector2.zero;
                contentRt.sizeDelta = new Vector2(0f, contentHeight);
                scrollRect.content = contentRt;

                if (needsScroll)
                {
                    var sbGo = new GameObject("Scrollbar");
                    sbGo.transform.SetParent(scrollGo.transform, false);
                    var sbRt = sbGo.AddComponent<RectTransform>();
                    sbRt.anchorMin = new Vector2(1f, 0f);
                    sbRt.anchorMax = new Vector2(1f, 1f);
                    sbRt.pivot = new Vector2(1f, 0.5f);
                    sbRt.anchoredPosition = new Vector2(-2f, 0f);
                    sbRt.sizeDelta = new Vector2(8f, -4f);
                    var sbTrack = sbGo.AddComponent<Image>();
                    sbTrack.color = new Color(0.06f, 0.14f, 0.24f, 0.85f);

                    var slideGo = new GameObject("SlidingArea");
                    slideGo.transform.SetParent(sbGo.transform, false);
                    var slideRt = slideGo.AddComponent<RectTransform>();
                    slideRt.anchorMin = Vector2.zero;
                    slideRt.anchorMax = Vector2.one;
                    slideRt.offsetMin = Vector2.zero;
                    slideRt.offsetMax = Vector2.zero;

                    var handleGo = new GameObject("Handle");
                    handleGo.transform.SetParent(slideGo.transform, false);
                    var handleRt = handleGo.AddComponent<RectTransform>();
                    handleRt.anchorMin = Vector2.zero;
                    handleRt.anchorMax = Vector2.one;
                    handleRt.offsetMin = Vector2.zero;
                    handleRt.offsetMax = Vector2.zero;
                    var handleImg = handleGo.AddComponent<Image>();
                    handleImg.color = new Color(0.32f, 0.84f, 0.98f, 0.82f);

                    var sb = sbGo.AddComponent<Scrollbar>();
                    sb.targetGraphic = handleImg;
                    sb.handleRect = handleRt;
                    sb.direction = Scrollbar.Direction.BottomToTop;
                    scrollRect.verticalScrollbar = sb;
                    scrollRect.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;
                }

                string underSiegeTag = ConquestLocalization.T("modal.under_siege", "Sob Cerco", "Under Siege").ToUpperInvariant();
                string secretTag = ConquestLocalization.T("conquest.secret_tag", "Secreto", "Secret").ToUpperInvariant();

                for (int i = 0; i < count; i++)
                {
                    var entry = quickEntries[i];
                    int row = i / cols;
                    int col = i % cols;
                    int itemsInRow = Math.Min(cols, count - row * cols);
                    float btnW = count == 1 ? 380f : (count == 2 ? 340f : 260f);
                    float gapX = count == 2 ? 16f : 12f;
                    float rowW = itemsInRow * btnW + (itemsInRow - 1) * gapX;
                    float rowStartX = -rowW * 0.5f + btnW * 0.5f;
                    float x = rowStartX + col * (btnW + gapX);
                    float y = -topPad - row * (btnH + gapY) - btnH * 0.5f;

                    string capturedId = entry.PlanetId;
                    string capturedName = entry.PlanetName;
                    string upperName = capturedName.ToUpperInvariant();
                    string label = entry.IsSiege
                        ? $"[{underSiegeTag}] {upperName}"
                        : (entry.IsSecret
                            ? $"[{secretTag}] {upperName}"
                            : ConquestLocalization.Format(
                                "conquest.quick_rts_label",
                                "CONQUISTA RTS: {0}",
                                "RTS CONQUEST: {0}",
                                upperName));
                    Color bgCol = entry.IsSiege
                        ? new Color(0.56f, 0.11f, 0.11f, 0.98f)
                        : (entry.IsSecret
                            ? new Color(0.24f, 0.14f, 0.44f, 0.96f)
                            : new Color(0.10f, 0.28f, 0.42f, 0.96f));
                    CosmicOrnateStyle style = entry.IsSiege ? CosmicOrnateStyle.DangerButton : CosmicOrnateStyle.Button;

                    var btnRtItem = CreateCompactStarMapButton(
                        contentGo.transform,
                        $"BtnQuickConquest_{capturedId}",
                        label,
                        bgCol,
                        style,
                        new Vector2(x, y),
                        new Vector2(btnW, btnH),
                        font,
                        11,
                        () => LaunchPlanetaryConquestFromMotherShip(capturedId, capturedName));
                    btnRtItem.anchorMin = new Vector2(0.5f, 1f);
                    btnRtItem.anchorMax = new Vector2(0.5f, 1f);
                    btnRtItem.pivot = new Vector2(0.5f, 0.5f);
                    btnRtItem.anchoredPosition = new Vector2(x, y);
                }

                scrollRect.verticalNormalizedPosition = 1f;
            }
            else
            {
                var hintTxt = CreateText(_starMapListRoot, "SpaceFlightHint",
                    ConquestLocalization.T(
                        "conquest.quick_empty_hint",
                        "Aproxime-se de qualquer planeta com a Nave-Mãe no Espaço 3D para limpar a órbita e liberar a Conquista Planetária RTS.",
                        "Approach any planet with the MotherShip in 3D Space to clear its orbit and unlock Planetary Conquest RTS."),
                    font, 11, new Color(0.56f, 0.76f, 0.90f, 0.92f), new Vector2(0f, -240f), new Vector2(832f, 34f));
                hintTxt.fontStyle = FontStyle.Normal;
                hintTxt.raycastTarget = false;
            }

            _starMapOverlay.SetActive(true);
        }

        private static RectTransform CreateCompactStarMapButton(
            Transform parent,
            string name,
            string label,
            Color bg,
            CosmicOrnateStyle style,
            Vector2 pos,
            Vector2 size,
            Font font,
            int maxFontSize,
            Action onClick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            CosmicOrnateGraphic.DressButton(btn, style);
            var lbl = CreateText(go.transform, "Lbl", label, font, maxFontSize, new Color(1.00f, 0.93f, 0.74f), Vector2.zero, new Vector2(size.x - 16f, size.y - 6f));
            lbl.resizeTextForBestFit = true;
            lbl.resizeTextMinSize = 8;
            lbl.resizeTextMaxSize = maxFontSize;
            lbl.horizontalOverflow = HorizontalWrapMode.Wrap;
            lbl.verticalOverflow = VerticalWrapMode.Truncate;
            lbl.raycastTarget = false;
            var lblShadow = lbl.gameObject.AddComponent<Shadow>();
            lblShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            lblShadow.effectDistance = new Vector2(1f, -1f);
            return rt;
        }

        private void CloseShipInfoModal()
        {
            VoiceLineService.Instance?.Stop();
            if (_shipInfoModal != null && _shipInfoModal.IsOpen) _shipInfoModal.Close();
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
                _dwarfModal.OnForgeActionPerformed += ok =>
                {
                    _livingDwarf?.TriggerForgeWorkBurst(ok);
                    _questTrackerCard?.Refresh(_session);
                };
                _dwarfModal.OnTradeCompleted += () =>
                {
                    _livingDwarf?.TriggerTradeCheer();
                    _questTrackerCard?.Refresh(_session);
                };
                _dwarfModal.OnMissionProgressChanged += () => _questTrackerCard?.Refresh(_session);
            }

            if (_saveSlotsPanel == null)
                _saveSlotsPanel = GetComponent<SaveSlotsModalPanel>() ?? FindFirstObjectByType<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();

            if (_checkpointBanner == null)
            {
                _checkpointBanner = GetComponent<CheckpointBannerUI>() ?? FindFirstObjectByType<CheckpointBannerUI>() ?? gameObject.AddComponent<CheckpointBannerUI>();
                _checkpointBanner.Initialize(_uiTheme);
            }

            if (_shipInfoModal == null && _uiTheme != null)
            {
                _shipInfoModal = new MotherShipQuantumAndCommsModal(_uiTheme, onClosed: () =>
                {
                    VoiceLineService.Instance?.Stop();
                    _questTrackerCard?.Refresh(_session);
                    UIInputBlocker.SetModalOpen(ModalGateOwner, IsAnyModalOpen);
                });
            }

            if (_uiTheme != null && (_elevatorModal == null || !_elevatorModal.IsReady))
            {
                _elevatorModal = GetComponent<MotherShipElevatorModalView>() ?? gameObject.AddComponent<MotherShipElevatorModalView>();
                _elevatorModal.Initialize(
                    _uiTheme,
                    OnElevatorEntryChosen,
                    CloseElevatorModal,
                    onTravelToAureaNexo: TravelToAureaNexoFromElevator);
            }

            if (_uiTheme != null && (_kitchenModal == null || !_kitchenModal.IsReady))
            {
                _kitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                _kitchenModal.Initialize(_uiTheme, CloseKitchenCookingModal, ShowToast);
                _kitchenModal.OnDishCooked -= HandleKitchenDishCooked;
                _kitchenModal.OnDishCooked += HandleKitchenDishCooked;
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

            RenderSettings.ambientLight = new Color(0.28f, 0.31f, 0.36f);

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

        /// <summary>
        /// Garante que o Checkpoint 3D do Deck 2 (`Socket_L2_ShipCheckpoint` + `Socket_L2_ShipCheckpoint_Model3D`)
        /// exista, esteja ativo (incluindo toda a cadeia de pais), com materiais URP válidos em D3D11,
        /// posicionado na coordenada visível calibrada (Z=8.60 acima da barra HUD), em pé com 1,85m e com colisor clicável.
        /// </summary>
        public void EnsureShipCheckpointVisualReady()
        {
            MotherShipSocketDefinition cpDef = null;
            foreach (var s in MotherShipInteriorGridData.GetAllSockets())
            {
                if (s != null && string.Equals(s.SocketId, "Socket_L2_ShipCheckpoint", StringComparison.Ordinal))
                {
                    cpDef = s;
                    break;
                }
            }
            if (cpDef == null) return;

            Vector3 targetPos = ResolveSocketWorldPos(cpDef);

            GameObject socketGo = FindObjectByNameIncludingInactive("Socket_L2_ShipCheckpoint");
            if (socketGo == null)
            {
                var socketsParent = FindObjectByNameIncludingInactive("MotherShip_OfficialSockets")
                    ?? FindObjectByNameIncludingInactive("Deck2_EngineRoom_And_DwarfBay");
                socketGo = new GameObject("Socket_L2_ShipCheckpoint");
                if (socketsParent != null)
                    socketGo.transform.SetParent(socketsParent.transform, false);
            }
            ActivateHierarchyChain(socketGo.transform);
            socketGo.transform.position = targetPos;
            socketGo.transform.rotation = Quaternion.Euler(0f, cpDef.YawDegrees, 0f);
            socketGo.transform.localScale = Vector3.one;

            GameObject modelGo = FindObjectByNameIncludingInactive(ShipAlive.MotherShipAliveFx.CheckpointModelName);
            bool hasRenderableMesh = HasValidRenderableMesh(modelGo);

            if (modelGo == null || !hasRenderableMesh)
            {
                GameObject prefab = !string.IsNullOrEmpty(cpDef.ResourcePath)
                    ? Resources.Load<GameObject>(cpDef.ResourcePath)
                    : null;
                if (prefab == null)
                    prefab = Resources.Load<GameObject>("Prefabs/World/PD_CheckpointMonolith");
                if (prefab == null)
                    prefab = Resources.Load<GameObject>("Models/SpaceProps/space_mothership_checkpoint_pedestal");
                if (prefab == null)
                    prefab = Resources.Load<GameObject>("Models/SpaceProps/space_hangar_holo_plinth");

                if (modelGo != null)
                {
                    if (Application.isPlaying) Destroy(modelGo);
                    else DestroyImmediate(modelGo);
                    modelGo = null;
                }

                if (prefab != null)
                {
                    modelGo = Instantiate(prefab, socketGo.transform, false);
                    modelGo.name = ShipAlive.MotherShipAliveFx.CheckpointModelName;
                    modelGo.transform.localPosition = Vector3.zero;
                    modelGo.transform.localRotation = Quaternion.identity;
                    modelGo.transform.localScale = Vector3.one;
                    StripMotherShipCollidersRecursive(modelGo);
                }
                else
                {
                    modelGo = BuildEmergencyCheckpointMonolith(socketGo.transform);
                }
            }

            if (modelGo != null)
            {
                if (modelGo.transform.parent != socketGo.transform)
                    modelGo.transform.SetParent(socketGo.transform, false);
                ActivateHierarchyChain(modelGo.transform);
                foreach (var r in modelGo.GetComponentsInChildren<Renderer>(true))
                    if (r != null) r.enabled = true;

                EnsureCheckpointUrpMaterials(modelGo);
                ShipAlive.MotherShipAliveFx.FixCheckpointUpright(modelGo, ShipAlive.MotherShipAliveFx.CheckpointUprightHeight);

                var fxChild = socketGo.transform.Find("Checkpoint_VisualFxRoot");
                if (fxChild != null && !fxChild.gameObject.activeSelf)
                    fxChild.gameObject.SetActive(true);

                EnsureWorkshopClickCollider(
                    socketGo,
                    new Vector3(0f, ShipAlive.MotherShipAliveFx.CheckpointUprightHeight * 0.5f, 0f),
                    new Vector3(1.55f, ShipAlive.MotherShipAliveFx.CheckpointUprightHeight, 1.55f));
            }
        }

        private static void ActivateHierarchyChain(Transform tr)
        {
            var cur = tr;
            while (cur != null)
            {
                if (!cur.gameObject.activeSelf) cur.gameObject.SetActive(true);
                cur = cur.parent;
            }
        }

        private static bool HasValidRenderableMesh(GameObject modelGo)
        {
            if (modelGo == null) return false;
            foreach (var r in modelGo.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (r is SkinnedMeshRenderer smr && smr.sharedMesh != null && smr.sharedMesh.vertexCount > 0)
                    return true;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && mf.sharedMesh.vertexCount > 0 && mf.sharedMesh.bounds.size.sqrMagnitude > 1e-6f)
                    return true;
            }
            return false;
        }

        /// <summary>
        /// Garante que todos os sub-materiais do Checkpoint (`base_checkpoint_anu.fbx`) usem shader URP Lit suportado
        /// no build Standalone D3D11 (nunca Standard/null/invisível), preservando basalto, alabastro, ouro e emissão ciano/dourada.
        /// </summary>
        private static void EnsureCheckpointUrpMaterials(GameObject modelGo)
        {
            if (modelGo == null) return;
            Shader urpLit = PlayableShipVisualHelper.ResolveShipLitShader();
            if (urpLit == null) return;

            var mrs = modelGo.GetComponentsInChildren<MeshRenderer>(true);
            for (int rIdx = 0; rIdx < mrs.Length; rIdx++)
            {
                var mr = mrs[rIdx];
                if (mr == null) continue;
                mr.shadowCastingMode = ShadowCastingMode.On;
                mr.receiveShadows = true;

                var shared = mr.sharedMaterials;
                if (shared == null || shared.Length == 0) continue;

                bool anyChanged = false;
                var updated = new Material[shared.Length];
                for (int i = 0; i < shared.Length; i++)
                {
                    var src = shared[i];
                    string matName = src != null ? src.name : $"CheckpointMat_{i}";
                    string low = matName.ToLowerInvariant();
                    bool alreadyUpgraded = src != null && src.name.StartsWith("PD_ShipCP_", StringComparison.Ordinal)
                                        && src.shader != null && src.shader.isSupported;
                    if (alreadyUpgraded)
                    {
                        updated[i] = src;
                        continue;
                    }

                    bool needsUpgrade = src == null || src.shader == null || !src.shader.isSupported
                        || !src.shader.name.Contains("Universal Render Pipeline")
                        || low.Contains("aether") || low.Contains("star script") || low.Contains("starscript")
                        || low.Contains("sun script") || low.Contains("sunscript")
                        || low.Contains("obsidian") || low.Contains("ivory") || low.Contains("electrum") || low.Contains("onyx");
                    if (!needsUpgrade)
                    {
                        updated[i] = src;
                        continue;
                    }

                    var m = new Material(urpLit) { name = "PD_ShipCP_" + matName };
                    Color baseCol = new Color(0.22f, 0.26f, 0.34f, 1f);
                    float metallic = 0.28f;
                    float smoothness = 0.62f;
                    bool emissive = false;
                    Color emCol = Color.black;

                    if (src != null)
                    {
                        if (src.HasProperty("_BaseColor")) baseCol = src.GetColor("_BaseColor");
                        else if (src.HasProperty("_Color")) baseCol = src.GetColor("_Color");
                        Texture mainTex = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.mainTexture;
                        if (mainTex != null)
                        {
                            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", mainTex);
                            m.mainTexture = mainTex;
                        }
                    }

                    if (low.Contains("obsidian") || low.Contains("onyx"))
                    {
                        baseCol = new Color(0.08f, 0.10f, 0.14f, 1f);
                        metallic = 0.35f;
                        smoothness = 0.72f;
                    }
                    else if (low.Contains("ivory") || low.Contains("alabaster"))
                    {
                        baseCol = new Color(0.84f, 0.80f, 0.72f, 1f);
                        metallic = 0.12f;
                        smoothness = 0.56f;
                    }
                    else if (low.Contains("electrum") || low.Contains("gold"))
                    {
                        baseCol = new Color(0.88f, 0.66f, 0.24f, 1f);
                        metallic = 0.86f;
                        smoothness = 0.78f;
                    }
                    else if (low.Contains("aether") || low.Contains("teal"))
                    {
                        baseCol = new Color(0.20f, 0.88f, 1.00f, 1f);
                        metallic = 0.20f;
                        smoothness = 0.90f;
                        emissive = true;
                        emCol = new Color(0.32f, 1.45f, 1.85f, 1f);
                    }
                    else if (low.Contains("star script") || low.Contains("starscript") || low.Contains("ion"))
                    {
                        baseCol = new Color(0.28f, 0.96f, 1.00f, 1f);
                        metallic = 0.15f;
                        smoothness = 0.85f;
                        emissive = true;
                        emCol = new Color(0.42f, 1.95f, 2.35f, 1f);
                    }
                    else if (low.Contains("sun script") || low.Contains("sunscript") || low.Contains("luminous"))
                    {
                        baseCol = new Color(1.00f, 0.78f, 0.26f, 1f);
                        metallic = 0.45f;
                        smoothness = 0.82f;
                        emissive = true;
                        emCol = new Color(2.15f, 1.45f, 0.35f, 1f);
                    }

                    baseCol.a = 1f;
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", baseCol);
                    if (m.HasProperty("_Color")) m.SetColor("_Color", baseCol);
                    if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                    if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                    if (emissive)
                    {
                        m.EnableKeyword("_EMISSION");
                        if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", emCol);
                    }

                    updated[i] = m;
                    anyChanged = true;
                }

                if (anyChanged) mr.sharedMaterials = updated;
            }
        }

        private static GameObject BuildEmergencyCheckpointMonolith(Transform parent)
        {
            var pedestalPrefab = Resources.Load<GameObject>("Models/SpaceProps/space_mothership_checkpoint_pedestal")
                ?? Resources.Load<GameObject>("Models/SpaceProps/space_hangar_holo_plinth");
            if (pedestalPrefab != null)
            {
                var inst = Instantiate(pedestalPrefab, parent, false);
                inst.name = ShipAlive.MotherShipAliveFx.CheckpointModelName;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                StripMotherShipCollidersRecursive(inst);
                EnsureCheckpointUrpMaterials(inst);
                return inst;
            }

            // Fallback procedural de último recurso sem nenhum asset no ambiente (nunca usa primitivas nativas Unity)
            var root = new GameObject(ShipAlive.MotherShipAliveFx.CheckpointModelName);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = Vector3.zero;
            root.transform.localRotation = Quaternion.identity;
            root.transform.localScale = Vector3.one;

            var ped = new GameObject("CheckpointPedestal");
            ped.transform.SetParent(root.transform, false);
            var pedMf = ped.AddComponent<MeshFilter>();
            pedMf.sharedMesh = BuildProceduralCheckpointColumnMesh();
            var pedMr = ped.AddComponent<MeshRenderer>();

            var orb = new GameObject("CheckpointOrb");
            orb.transform.SetParent(root.transform, false);
            orb.transform.localPosition = new Vector3(0f, 1.533f, 0f);
            orb.transform.localScale = Vector3.one * 0.42f;
            var orbMf = orb.AddComponent<MeshFilter>();
            orbMf.sharedMesh = SpaceFlightWorld3DController.BuildSmoothStarSphereMesh("MotherShip_EmergencyCheckpointOrb", 18, 12);
            var orbMr = orb.AddComponent<MeshRenderer>();

            var urp = PlayableShipVisualHelper.ResolveShipLitShader();
            if (urp != null)
            {
                var pMat = new Material(urp) { name = "PD_ShipCP_Obsidian" };
                if (pMat.HasProperty("_BaseColor")) pMat.SetColor("_BaseColor", new Color(0.10f, 0.13f, 0.18f, 1f));
                pedMr.sharedMaterial = pMat;

                var oMat = new Material(urp) { name = "PD_ShipCP_Aether" };
                if (oMat.HasProperty("_BaseColor")) oMat.SetColor("_BaseColor", new Color(0.24f, 0.92f, 1.0f, 1f));
                oMat.EnableKeyword("_EMISSION");
                if (oMat.HasProperty("_EmissionColor")) oMat.SetColor("_EmissionColor", new Color(0.35f, 1.75f, 2.2f, 1f));
                orbMr.sharedMaterial = oMat;
            }
            return root;
        }

        private static GameObject InstantiateMotherShipSpaceProp(string resourcePath, string objName, Transform parent)
        {
            var prefab = Resources.Load<GameObject>(resourcePath)
                ?? Resources.Load<GameObject>("Models/SpaceProps/space_starmap_node");
            GameObject go;
            if (prefab != null)
            {
                go = parent != null ? Instantiate(prefab, parent) : Instantiate(prefab);
                go.name = objName;
                go.transform.localPosition = Vector3.zero;
                go.transform.localRotation = Quaternion.identity;
                go.transform.localScale = Vector3.one;
                StripMotherShipCollidersRecursive(go);
            }
            else
            {
                go = new GameObject(objName);
                if (parent != null) go.transform.SetParent(parent, false);
                var mf = go.AddComponent<MeshFilter>();
                mf.sharedMesh = SpaceFlightWorld3DController.BuildSmoothStarSphereMesh("MotherShip_FallbackPropMesh", 14, 10);
                go.AddComponent<MeshRenderer>();
            }
            return go;
        }

        private static void StripMotherShipCollidersRecursive(GameObject root)
        {
            if (root == null) return;
            var cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                if (Application.isPlaying) Destroy(cols[i]);
                else DestroyImmediate(cols[i]);
            }
        }

        private static void ApplyMotherShipMaterialToAllRenderers(GameObject root, Material mat, bool castShadows, bool receiveShadows)
        {
            if (root == null || mat == null) return;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                int count = r.sharedMaterials != null && r.sharedMaterials.Length > 0 ? r.sharedMaterials.Length : 1;
                var mats = new Material[count];
                for (int m = 0; m < count; m++) mats[m] = mat;
                r.sharedMaterials = mats;
                r.shadowCastingMode = castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = receiveShadows;
            }
        }

        private static Mesh BuildProceduralCheckpointColumnMesh()
        {
            var mesh = new Mesh { name = "MotherShip_EmergencyCheckpointColumn" };
            const int sides = 8;
            const float botR = 0.44f;
            const float topR = 0.24f;
            const float height = 1.24f;
            var verts = new Vector3[sides * 2 + 2];
            verts[sides * 2] = Vector3.zero;
            verts[sides * 2 + 1] = new Vector3(0f, height, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a = (i / (float)sides) * Mathf.PI * 2f;
                verts[i] = new Vector3(Mathf.Cos(a) * botR, 0f, Mathf.Sin(a) * botR);
                verts[sides + i] = new Vector3(Mathf.Cos(a) * topR, height, Mathf.Sin(a) * topR);
            }
            var tris = new List<int>(sides * 12);
            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                tris.Add(i); tris.Add(sides + i); tris.Add(sides + next);
                tris.Add(i); tris.Add(sides + next); tris.Add(next);
                tris.Add(sides * 2 + 1); tris.Add(sides + next); tris.Add(sides + i);
                tris.Add(sides * 2); tris.Add(i); tris.Add(next);
            }
            mesh.vertices = verts;
            mesh.triangles = tris.ToArray();
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static GameObject FindObjectByNameIncludingInactive(string targetName)
        {
            if (string.IsNullOrEmpty(targetName)) return null;
            var active = GameObject.Find(targetName);
            if (active != null) return active;
            foreach (var tr in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (tr != null && string.Equals(tr.name, targetName, StringComparison.Ordinal))
                    return tr.gameObject;
            }
            return null;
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
            Shader urpLit = PlayableShipVisualHelper.ResolveShipLitShader();
            if (urpLit == null) return dict;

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
                _livingDwarf?.SetHeroTarget(_heroActor);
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
                case "Socket_L2_ShipCheckpoint":     return null; // usa coordenada calibrada em MotherShipInteriorGridData (Z=9.20, visível acima da HUD)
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
                case "Socket_L2_ShipCheckpoint": return 1.85f;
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
            var shader = PlayableShipVisualHelper.ResolveShipLitShader();
            if (shader == null) return;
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

        private void EnsureMotherShipInteriorAtmosphereAndLighting()
        {
            var deck1Parent = GameObject.Find("Deck1_Cockpit_Bridge") ?? (_deck1RoomRoot != null ? _deck1RoomRoot.transform.parent?.gameObject : null);
            var deck2Parent = GameObject.Find("Deck2_EngineRoom_And_DwarfBay") ?? (_deck2RoomRoot != null ? _deck2RoomRoot.transform.parent?.gameObject : null);
            var deck3Parent = GameObject.Find("Deck3_Kitchen_And_CrewQuarters") ?? (_deck3RoomRoot != null ? _deck3RoomRoot.transform.parent?.gameObject : null);

            float d1X = MotherShipInteriorGridData.Deck1OffsetX;
            float d2X = MotherShipInteriorGridData.Deck2OffsetX;
            float d3X = MotherShipInteriorGridData.Deck3OffsetX;

            if (deck1Parent != null)
            {
                ShipAlive.MotherShipAliveFx.AttachDeckReflectionProbe(deck1Parent.transform, MotherShipDeckLevel.Level1_Cockpit, new Vector3(d1X, 2.8f, 0.0f), new Vector3(18f, 8f, 20f), 1.45f);
                _deck1KeyShadowSpot = EnsureDeckKeyShadowSpot("Deck1_KeyShadowSpot", deck1Parent.transform, new Vector3(d1X + 0.8f, 5.4f, 1.8f), new Vector3(d1X + 0.4f, 0.2f, 0.5f), new Color(0.76f, 0.92f, 1.00f), 26f, 18f, 78f, 0.65f);
            }
            if (deck2Parent != null)
            {
                ShipAlive.MotherShipAliveFx.AttachDeckReflectionProbe(deck2Parent.transform, MotherShipDeckLevel.Level2_EngineRoom, new Vector3(d2X, 3.0f, 5.5f), new Vector3(13f, 9f, 34f), 1.55f);
                _deck2KeyShadowSpot = EnsureDeckKeyShadowSpot("Deck2_KeyShadowSpot", deck2Parent.transform, new Vector3(d2X + 0.4f, 6.2f, 8.2f), new Vector3(d2X - 0.2f, 0.3f, 5.2f), new Color(0.72f, 0.91f, 1.00f), 30f, 22f, 74f, 0.68f);
            }
            if (deck3Parent != null)
            {
                ShipAlive.MotherShipAliveFx.AttachDeckReflectionProbe(deck3Parent.transform, MotherShipDeckLevel.Level3_CrewQuarters, new Vector3(d3X, 2.8f, 1.5f), new Vector3(13f, 8f, 26f), 1.35f);
                _deck3KeyShadowSpot = EnsureDeckKeyShadowSpot("Deck3_KeyShadowSpot", deck3Parent.transform, new Vector3(d3X - 0.4f, 5.8f, 4.8f), new Vector3(d3X + 0.6f, 0.5f, 3.8f), new Color(1.00f, 0.87f, 0.68f), 28f, 20f, 82f, 0.62f);
            }

            if (_deck1KeyShadowSpot != null) _deck1KeyShadowSpot.enabled = ActiveDeck == MotherShipDeckLevel.Level1_Cockpit;
            if (_deck2KeyShadowSpot != null) _deck2KeyShadowSpot.enabled = ActiveDeck == MotherShipDeckLevel.Level2_EngineRoom;
            if (_deck3KeyShadowSpot != null) _deck3KeyShadowSpot.enabled = ActiveDeck == MotherShipDeckLevel.Level3_CrewQuarters;

            ApplyDeckAtmosphereFog(ActiveDeck);
        }

        private void ApplyDeckAtmosphereFog(MotherShipDeckLevel deck)
        {
            if (!_savedMotherShipFog)
            {
                _prevMsFogEnabled = RenderSettings.fog;
                _prevMsFogMode = RenderSettings.fogMode;
                _prevMsFogColor = RenderSettings.fogColor;
                _prevMsFogDensity = RenderSettings.fogDensity;
                _savedMotherShipFog = true;
            }

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            switch (deck)
            {
                case MotherShipDeckLevel.Level1_Cockpit:
                    RenderSettings.fogColor = new Color(0.035f, 0.055f, 0.095f, 1f);
                    RenderSettings.fogDensity = 0.012f;
                    break;
                case MotherShipDeckLevel.Level3_CrewQuarters:
                    RenderSettings.fogColor = new Color(0.062f, 0.048f, 0.036f, 1f);
                    RenderSettings.fogDensity = 0.012f;
                    break;
                default:
                    RenderSettings.fogColor = new Color(0.038f, 0.068f, 0.095f, 1f);
                    RenderSettings.fogDensity = 0.013f;
                    break;
            }
        }

        private static Light EnsureDeckKeyShadowSpot(
            string name,
            Transform parent,
            Vector3 pos,
            Vector3 target,
            Color col,
            float intensity,
            float range,
            float spotAngle,
            float shadowStrength)
        {
            Transform existing = parent.Find(name);
            Light spot;
            if (existing != null)
            {
                spot = existing.GetComponent<Light>() ?? existing.gameObject.AddComponent<Light>();
            }
            else
            {
                var go = new GameObject(name);
                go.transform.SetParent(parent, false);
                spot = go.AddComponent<Light>();
            }

            spot.transform.position = pos;
            spot.transform.LookAt(target, Vector3.up);
            spot.type = LightType.Spot;
            spot.color = col;
            spot.intensity = intensity;
            spot.range = range;
            spot.spotAngle = spotAngle;
            spot.innerSpotAngle = spotAngle * 0.45f;
            spot.shadows = LightShadows.Soft;
            spot.shadowStrength = shadowStrength;
            spot.shadowBias = 0.03f;
            spot.shadowNormalBias = 0.25f;
            return spot;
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
            l.shadows = LightShadows.None;
        }

        // =========================================================================
        // HUD DA NAVE + OVERLAYS DO MAPA ESTELAR & DIÁLOGOS DA TRIPULAÇÃO
        // =========================================================================
        private void BuildShipHudAndOverlays()
        {
            Font font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            _hudFont = font;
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
                new Vector2(0f, -148f), new Vector2(700f, 126f), font, 18, new Color(0.42f, 0.96f, 1f), HudUiKit.TexBanner);
            _toastText.resizeTextForBestFit = true;
            _toastText.resizeTextMinSize = 13;
            _toastText.resizeTextMaxSize = 18;
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)_toastText.transform.parent.parent, 700f, 126f, -148f);
            _toastText.transform.parent.parent.gameObject.SetActive(false);

            // Prompt solto no rodapé removido — o compact HUD moldurado ocupa essa faixa;
            // a interação na nave continua por proximidade nos consoles.
            _promptText = null;

            // HUD Unificado completo (Cartão Herói/Party, Vitais HP/MP/EXP, Skills, Loot e Dock lateral de itens) dentro da Nave-Mãe
            var compactHud = gameObject.GetComponent<CompactSceneVitalsAndClassBarHud>()
                ?? gameObject.AddComponent<CompactSceneVitalsAndClassBarHud>();
            compactHud.Initialize(cGo.transform, _session, font, showSkillSlots: true);
            _questTrackerCard = HudQuestTrackerCard.Build(
                cGo.transform,
                font,
                onOpenJournal: () => GameplayUiRuntime.Ensure(gameObject, _session)?.ToggleJournal(_session, ""),
                onClaimFeedback: ShowToast);
            _questTrackerCard?.Refresh(_session);
            LootFeedOverlay.Ensure();
            LootFeedOverlay.ConfigureRightColumn(480f, LootFeedLayout.DefaultBottomReserve);
            HudSideItemsDock.Build(cGo.transform, font, _session, BuildShortcutHost, ShowToast);
            LowHpBloodOverlay.Ensure().BindSession(_session);

            // Modal VOO ESPACIAL (Deck 1 — única porta de entrada para os planetas via Modo Nave 3D)
            _starMapOverlay = BuildModalFrame(cGo.transform, "StarMapTravelOverlay", TLoc("VOO ESPACIAL", "SPACE FLIGHT"),
                font, new Vector2(920f, 670f), () => _starMapOverlay.SetActive(false), out Transform starPanel);

            // Janela ornamentada cósmica vem do BuildModalFrame (CosmicOrnateGraphic Panel).
            var starTitleText = starPanel.Find("Title")?.GetComponent<Text>();
            if (starTitleText != null)
            {
                starTitleText.fontSize = 24;
                starTitleText.color = new Color(1.00f, 0.90f, 0.62f);
                starTitleText.alignment = TextAnchor.MiddleLeft;
                var stRt = (RectTransform)starTitleText.transform;
                stRt.anchoredPosition = new Vector2(-70f, 296f);
                stRt.sizeDelta = new Vector2(660f, 40f);
                var stGlow = starTitleText.gameObject.AddComponent<Shadow>();
                stGlow.effectColor = new Color(0.00f, 0.00f, 0.00f, 0.90f);
                stGlow.effectDistance = new Vector2(1.5f, -1.5f);
            }
            var starCloseRt = starPanel.Find("BtnClose") as RectTransform;
            if (starCloseRt != null)
            {
                starCloseRt.anchoredPosition = new Vector2(352f, 296f);
                starCloseRt.sizeDelta = new Vector2(150f, 38f);
            }

            // Faixa de cabeçalho ornamentada (atrás do título e do FECHAR, acima da moldura da janela)
            var headerGo = new GameObject("HeaderOrnateBar", typeof(RectTransform));
            headerGo.transform.SetParent(starPanel, false);
            var headerRt = (RectTransform)headerGo.transform;
            headerRt.anchoredPosition = new Vector2(0f, 296f);
            headerRt.sizeDelta = new Vector2(872f, 54f);
            CosmicOrnateGraphic.Create(headerGo.transform, "Frame", CosmicOrnateStyle.Header, 3f);
            headerGo.transform.SetSiblingIndex(1);

            var listGo = new GameObject("StarMapList");
            listGo.transform.SetParent(starPanel, false);
            var lrt = listGo.AddComponent<RectTransform>();
            lrt.anchorMin = new Vector2(0.5f, 0.5f);
            lrt.anchorMax = new Vector2(0.5f, 0.5f);
            lrt.pivot = new Vector2(0.5f, 0.5f);
            lrt.anchoredPosition = new Vector2(0f, -26f);
            lrt.sizeDelta = new Vector2(856f, 586f);

            _starMapListRoot = listGo.transform;
            _starMapOverlay.SetActive(false);

            // Modal Cyberpunk Futurístico Neon do Elevador Quântico (montado na raiz compartilhada do UIThemeAndPanelManager)
            try
            {
                if (_uiTheme == null)
                    EnsureUiHostAndModals();
                if (_elevatorModal == null || !_elevatorModal.IsReady)
                {
                    _elevatorModal = GetComponent<MotherShipElevatorModalView>() ?? gameObject.AddComponent<MotherShipElevatorModalView>();
                    _elevatorModal.Initialize(
                        _uiTheme,
                        OnElevatorEntryChosen,
                        CloseElevatorModal,
                        onTravelToAureaNexo: TravelToAureaNexoFromElevator);
                }
                if (_kitchenModal == null || !_kitchenModal.IsReady)
                {
                    _kitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                    _kitchenModal.Initialize(_uiTheme, CloseKitchenCookingModal, ShowToast);
                    _kitchenModal.OnDishCooked -= HandleKitchenDishCooked;
                    _kitchenModal.OnDishCooked += HandleKitchenDishCooked;
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[MotherShip] Falha ao inicializar modais do Elevador/Cozinha (prosseguindo sem abortar Nave Viva): " + ex);
            }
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
            // Janela cósmica ornamentada (vetor): a Image transparente só bloqueia cliques atrás do modal
            panel.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0f);
            CosmicOrnateGraphic.Create(panel.transform, "OrnateFrame", CosmicOrnateStyle.Panel, size.x * 0.37f).transform.SetAsFirstSibling();

            CreateText(panel.transform, "Title", title, font, 20, new Color(0.98f, 0.85f, 0.36f),
                new Vector2(-75f, size.y * 0.5f - 34f), new Vector2(size.x - 220f, 38f));

            CreateButton(panel.transform, "BtnClose", TLoc("FECHAR [ESC]", "CLOSE [ESC]"), new Color(0.45f, 0.16f, 0.16f),
                new Vector2(size.x * 0.5f - 95f, size.y * 0.5f - 34f), new Vector2(150f, 36f), font, onClose);

            panelOut = panel.transform;
            return dim;
        }

        private void ClearToastVisual()
        {
            _toastTimer = 0f;
            if (_toastText == null) return;
            _toastText.text = "";
            if (_toastText.transform.parent != null && _toastText.transform.parent.parent != null)
                _toastText.transform.parent.parent.gameObject.SetActive(false);
        }

        private void ShowToast(string msg)
        {
            LastToastMessage = msg;
            if (IsShipInfoModalOpen)
            {
                ClearToastVisual();
                PlanetDiscover.Presentation.Audio.SfxBus.RaiseToast(msg); // ui/error · notification · quest_complete (SfxEventRouter)
                return;
            }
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
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            bool danger = bg.r > bg.g * 1.6f && bg.r > bg.b * 1.6f;
            CosmicOrnateGraphic.DressButton(btn, danger ? CosmicOrnateStyle.DangerButton : CosmicOrnateStyle.Button);
            var lbl = CreateText(go.transform, "Lbl", label, font, 14, new Color(1.00f, 0.93f, 0.74f), Vector2.zero, size);
            lbl.raycastTarget = false;
            var lblShadow = lbl.gameObject.AddComponent<Shadow>();
            lblShadow.effectColor = new Color(0f, 0f, 0f, 0.85f);
            lblShadow.effectDistance = new Vector2(1f, -1f);
        }
    }
}
