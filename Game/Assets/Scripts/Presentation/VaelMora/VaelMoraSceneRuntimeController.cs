using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.VaelMora;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.UI;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Presentation.VaelMora
{
    public enum VmMode { Surface = 0, Dialogue = 1, Tribunal = 2, DiveTransition = 3, Abyss = 4, Dead = 5, Arena = 6 }

    /// <summary>
    /// Controlador de runtime da Fase 3 — VAEL-MORA. Gera o mundo (VaelMoraWorldBuilder), põe o [Portador] + Aurelia + Valerius,
    /// e liga a lógica pura do Core (Templo/TimeShift, Guardiões, Tribunal, Imunidade, Aquatic2D, slimes, banter).
    /// Teclas próprias da fase (livres no mapa do projeto): Z = Anel Dimensional (Alternância Temporal), U = Pausa Tática.
    /// O resto passa por GameInputBindings (F interagir, Espaço atacar, 1 golpe pesado, Shift esquiva/braçada, R poção, Q/E câmera).
    /// </summary>
    public sealed partial class VaelMoraSceneRuntimeController : MonoBehaviour
    {
        public static VaelMoraSceneRuntimeController Instance { get; private set; }

        public static readonly string[] AureliaIntroVideoCandidates =
        {
            CutsceneVideoOverlayController.VaelMoraAureliaIntroVideoRelativePath,
            "Cutscenes/aurelia_intro.mp4",
            "Videos/aurelia_solis_intro.mp4",
            "Videos/aurelia_intro.mp4",
        };

        public bool AutoInitialize = true;
        public bool PlayArrivalCutscene = true;
        [Tooltip("Somente para testes/capturas sem Khar-Dûn: finge que o herói trouxe o Cristal da Gênese Viva.")]
        public bool DebugAssumeGenesisCrystal;
        public Key TimeShiftKey = Key.U; // Z é da Pausa Tática no jogo todo (DS-16); Alternância Temporal / Anel = U
        public Key TacticalPauseKey = Key.Z; // mesma tecla da Pausa Tática do mapa (GameInputAction.TacticalPause)

        public const float WalkSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec, SprintSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec * TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier;
        public const float HeroRadius = 0.38f;

        public GameSession Session;
        public VaelMoraWorld World { get; private set; }
        public VaelMoraProgress Progress { get; private set; } = new VaelMoraProgress();
        public readonly TemplePendulumPuzzle Temple = new TemplePendulumPuzzle();
        public readonly GiantTreeEncounter Tree = new GiantTreeEncounter();
        public readonly SerpentBossFight SerpentFight = new SerpentBossFight();
        public readonly SerpentTribunal Tribunal = new SerpentTribunal();
        public readonly CosmicSlimeEncounter Slime = new CosmicSlimeEncounter();
        public readonly VaelMoraBanterDirector Banter = new VaelMoraBanterDirector();
        public readonly RuinsPrismPuzzle RuinsPrisms = new RuinsPrismPuzzle();
        public readonly BreakableCrystalWall AbyssWall = new BreakableCrystalWall();
        public VmMode Mode { get; private set; } = VmMode.Surface;
        public bool TacticalPaused { get; private set; }
        public bool Initialized { get; private set; }

        public Transform Hero => _hero;
        public Transform Aurelia => _aurelia;
        public Transform Valerius => _valerius;
        public PetCompanionController PetController => _petController;
        public float HeroHp => _heroHp;

        private Transform _hero, _aurelia, _valerius;
        private PetCompanionController _petController;
        private HeroMountRigController _mountRig;
        private HeroAnimationController _heroAnim, _aurAnim, _valAnim;
        private CharacterWeaponAttachmentController _heroWeapon, _aurWeapon, _valWeapon;
        private float _heroFoot, _aurFoot, _valFoot;
        private VaelMoraInteractable _aureliaInteractable;
        private GameObject _aureliaBeaconFx;
        private bool _aureliaEncounterInProgress;
        private CutsceneVideoOverlayController _cutsceneVideoOverlay;
        private bool IsAureliaRecruited => Progress != null && Progress.AureliaRecruited;
        internal bool IsAureliaActiveInParty => IsAureliaRecruited && (Session == null || FindSquadUnitByTag("aurelia", "paladina_solar") != null);
        private bool IsValeriusActiveInParty => Session == null || ValeriusUnit != null;
        private bool IsAureliaInParty => IsAureliaActiveInParty;
        private GameSession _subscribedPartySession;
        private Camera _cam;
        private CinemachineBrain _brain;
        private CinemachineCamera _vSurface, _vSide, _vBoss;
        private Transform _camPivot, _sideTarget;
        private float _camYaw;
        private float _abyssLookYaw;
        private float _abyssLookPitch;
        private CinemachineFollow _vSurfaceFollow;
        private VaelMoraHud _hud;
        private VaelMoraAudio _audio;
        private float _heroHp = 1000f;
        private Vector3 _respawn;
        private Vector3 _heroVel;
        private float _vy;
        private float _dodgeT, _dodgeCd, _invulnT;
        private int _potions = 3;
        private VaelMoraInteractable _focus;
        private WorldLootDrop3D _focusLootDrop;
        private PlanetaryHabitatRuntimeDirector _habitatDirector;
        private HabitatLoreShrineStation _nearestShrine;
        public PlanetaryHabitatRuntimeDirector HabitatDirector => _habitatDirector;
        public HabitatLoreShrineStation NearestShrine => _nearestShrine;
        private PlanetDiscover.Presentation.UI.CheckpointBannerUI _checkpointBanner;
        private readonly PlanetDiscover.Presentation.UI.CheckpointFeedbackTracker _checkpointFeedback = new PlanetDiscover.Presentation.UI.CheckpointFeedbackTracker();
        private string _activeAutoCheckpointId;
        private float _deadT;
        private string _lastZoneLabel;
        private GameLanguage Lang => GameSettingsManager.CurrentLanguage;
        private string HeroName
        {
            get
            {
                if (Session?.Journey != null && !string.IsNullOrWhiteSpace(Session.Journey.HeroName))
                    return Session.Journey.HeroName.Trim();
                if (_heroUnit != null && !string.IsNullOrWhiteSpace(_heroUnit.Name))
                    return _heroUnit.Name.Trim();
                return "Portador";
            }
        }

        /// <summary>Mapa da fase 3 com a arte do Mayke (streaming por chunks).</summary>
        public VaelMoraMapDresser MapDresser { get; private set; }

        private void Awake()
        {
            Instance = this;
        }

        private void Start()
        {
            if (AutoInitialize && Application.isPlaying) InitializeRuntime();
        }

        private void OnDisable()
        {
            ClearVaelMoraInputGates();
        }

        private void OnDestroy()
        {
            _smartOccluderFader.RestoreAll();
            if (Session != null && Session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                Session.LiveWorldPoseSync = null;
            if (_subscribedPartySession != null)
            {
                _subscribedPartySession.OnStateChanged -= OnVaelMoraSessionStateChanged;
                _subscribedPartySession = null;
            }
            if (Progress != null)
                Progress.ItemGranted -= OnItemGranted;
            PlanetDiscover.Presentation.UI.SplitCharacterModalPanel.OnUnitEquipmentChanged -= OnModalUnitEquipmentChanged;
            LevelUpCelestialVfxController.UnregisterTargetResolver(ResolveLevelUpTarget);
            UnregisterHotbarCaster();
            ClearVaelMoraInputGates();
            if (Instance == this) Instance = null;
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _actorIgnoreScratch = new Transform[3];

        private Transform[] RefreshActorIgnoreScratch()
        {
            _actorIgnoreScratch[0] = _hero;
            _actorIgnoreScratch[1] = _valerius;
            _actorIgnoreScratch[2] = _aurelia;
            return _actorIgnoreScratch;
        }

        private void BindVaelMoraSessionStateChanged()
        {
            if (Session == null || ReferenceEquals(_subscribedPartySession, Session)) return;
            if (_subscribedPartySession != null)
                _subscribedPartySession.OnStateChanged -= OnVaelMoraSessionStateChanged;
            _subscribedPartySession = Session;
            _subscribedPartySession.OnStateChanged += OnVaelMoraSessionStateChanged;
        }

        private void OnVaelMoraSessionStateChanged()
        {
            SyncVaelMoraActivePartyInWorld();
        }

        /// <summary>
        /// Sincroniza imediatamente a visibilidade 3D dos companheiros em Vael-Mora com Formação Ativa vs Reserva:
        /// membros enviados para Reserva somem do mundo/combate/HUD e, ao voltarem para a formação ativa, reaparecem ao lado do herói!
        /// </summary>
        public void SyncVaelMoraActivePartyInWorld()
        {
            if (_valerius != null)
            {
                bool valActive = IsValeriusActiveInParty;
                bool wasActive = _valerius.gameObject.activeSelf;
                if (wasActive != valActive)
                {
                    _valerius.gameObject.SetActive(valActive);
                    _valeriusOverride = null;
                    if (valActive && _hero != null)
                    {
                        Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
                        Vector3 snap = heroFeet + _hero.right * 2.1f - _hero.forward * 1.6f;
                        _valerius.position = snap + Vector3.up * _valFoot;
                        if (Mode == VmMode.Surface) PlaceOnGround(_valerius, _valFoot);
                        _valVy = 0f;
                        SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);
                    }
                }
            }

            if (_aurelia != null)
            {
                bool aurShouldShow = !IsAureliaRecruited || IsAureliaActiveInParty;
                bool wasActive = _aurelia.gameObject.activeSelf;
                if (wasActive != aurShouldShow)
                {
                    _aurelia.gameObject.SetActive(aurShouldShow);
                    _aureliaOverride = null;
                    if (aurShouldShow && IsAureliaActiveInParty && _hero != null)
                    {
                        Vector3 heroFeet = _hero.position - Vector3.up * _heroFoot;
                        Vector3 snap = heroFeet - _hero.right * 2.1f - _hero.forward * 1.6f;
                        _aurelia.position = snap + Vector3.up * _aurFoot;
                        if (Mode == VmMode.Surface) PlaceOnGround(_aurelia, _aurFoot);
                        _aurVy = 0f;
                        SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);
                    }
                }
            }

            if (Banter != null)
                Banter.AureliaInParty = IsAureliaActiveInParty;
            RefreshVaelMoraPartyHud(force: true);
        }

        private static bool IsVaelMoraAllyAlive(PlanetDiscover.Core.Combat.CombatUnitState unit, HeroAnimationController anim)
            => (anim == null || !anim.IsDead) && (unit == null || (!unit.IsDowned && unit.CurrentHp > 0));

        private static void SyncVaelMoraAllyLifeState(HeroAnimationController anim, PlanetDiscover.Core.Combat.CombatUnitState unit, bool instantToDead)
        {
            if (anim == null || unit == null) return;
            bool shouldBeDead = unit.IsDowned || unit.CurrentHp <= 0;
            if (shouldBeDead)
            {
                if (instantToDead) anim.TriggerDeathInstant();
                else if (!anim.IsDead)
                {
                    var dc = anim.GetLoadedClip(HeroMotionState.Dying);
                    float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                    anim.TriggerDeath(Mathf.Clamp(fall / 1.3f, 1f, 2.4f));
                }
            }
            else if (anim.IsDead)
            {
                anim.ResetAlive(true);
            }
        }

        private bool ResolveLevelUpTarget(PlanetDiscover.Core.Combat.CombatUnitState unit, out Transform target, out float footOffsetY)
        {
            target = null;
            footOffsetY = 0f;
            if (unit == null) return false;
            if (_hero != null && (ReferenceEquals(_heroUnit, unit)
                || (Session?.PlayerSquad != null && Session.PlayerSquad.Count > 0
                    && (ReferenceEquals(Session.PlayerSquad[0], unit)
                        || string.Equals(Session.PlayerSquad[0]?.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase)))))
            {
                target = _hero;
                footOffsetY = _heroFoot;
                return true;
            }
            if (_valerius != null && !string.IsNullOrEmpty(unit.UnitId)
                && unit.UnitId.IndexOf("valerius", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                target = _valerius;
                footOffsetY = _valFoot;
                return true;
            }
            if (_aurelia != null && !string.IsNullOrEmpty(unit.UnitId)
                && (unit.UnitId.IndexOf("aurelia", StringComparison.OrdinalIgnoreCase) >= 0
                    || unit.UnitId.IndexOf("angelica", StringComparison.OrdinalIgnoreCase) >= 0
                    || unit.UnitId.IndexOf("paladina", StringComparison.OrdinalIgnoreCase) >= 0))
            {
                target = _aurelia;
                footOffsetY = _aurFoot;
                return true;
            }
            return false;
        }

        private void OnModalUnitEquipmentChanged(PlanetDiscover.Core.Combat.CombatUnitState unit)
        {
            Session?.SyncSquadWeaponMasteryBonuses();
            if (unit == null || _hero == null || Session == null || Session.PlayerSquad == null || Session.PlayerSquad.Count == 0)
                return;
            if (!ReferenceEquals(Session.PlayerSquad[0], unit)
                && !string.Equals(Session.PlayerSquad[0]?.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase))
                return;
            HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_hero.gameObject, unit, Session.Avatar);
            var wc = _hero.GetComponent<CharacterWeaponAttachmentController>();
            if (wc != null)
            {
                string profileId = !string.IsNullOrEmpty(wc.ActiveProfileId)
                    ? wc.ActiveProfileId
                    : GameSettingsManager.GetActiveHeroProfileId();
                wc.ApplyLoadoutForUnit(unit, profileId, Session.WeaponEnchants);
            }
            if (_hero != null && !IsHeroMountActive
                && (_mountRig == null || !_mountRig.IsMounted)
                && (_heroAnim == null || !_heroAnim.IsMountedPoseActive))
            {
                float groundY = _hero.position.y - _heroFoot;
                _heroFoot = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(_hero, _heroAnim, _heroFoot, groundY, 0f);
            }
            UpdatePetCompanion(0f, visible: Mode != VmMode.Abyss && Mode != VmMode.DiveTransition);
        }

        public void InitializeRuntime()
        {
            if (Initialized) return;
            if (!VaelMoraFeature.Enabled)
            {
                // greybox fora da progressão normal: build de jogador sem -vaelmora volta ao jogo normal
                Debug.LogWarning("[VaelMora] recurso desligado — cena ignorada.");
                enabled = false;
                if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover")) { if (!PlanetDiscover.Presentation.UI.MapTransitionLoadingController.TransitionToScene("PlanetDiscover")) UnityEngine.SceneManagement.SceneManager.LoadScene("PlanetDiscover"); }
                return;
            }
            Initialized = true;
            Time.timeScale = 1f;
            GameSettingsManager.EnsureLoaded();
            if (Session == null) Session = KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = Session;
            Session?.EnsureProtagonistStarterGear();
            if (Session != null && !string.IsNullOrWhiteSpace(Session.VaelMoraProgressSerialized))
            {
                Progress = VaelMoraProgress.FromSaveString(Session.VaelMoraProgressSerialized);
            }
            if (Session?.Journey != null && Session.Journey.Chapter02Completed)
            {
                Progress.Chapter02Completed = true;
                Progress.VaelDefeated = true;
                Progress.DestinyCrystalClaimed = true;
            }
            if (Session != null)
            {
                Session.CurrentSaveLocationLabel = Progress.Chapter02Completed
                    ? "Vael-Mora — Cidadela (Concluída)"
                    : "Vael-Mora — Superfície";
                Session.SynchronizeChronologicalStoryProgress();
                Session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            }
            SyncRuntimeMachinesFromRestoredProgress();
            PlanetDiscover.Presentation.UI.SplitCharacterModalPanel.OnUnitEquipmentChanged -= OnModalUnitEquipmentChanged;
            PlanetDiscover.Presentation.UI.SplitCharacterModalPanel.OnUnitEquipmentChanged += OnModalUnitEquipmentChanged;
            EquipmentVisualSyncWatcher.Attach(gameObject,
                () => Session != null && Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 ? Session.PlayerSquad[0] : null,
                OnModalUnitEquipmentChanged);
            LevelUpCelestialVfxController.RegisterTargetResolver(ResolveLevelUpTarget);
            Progress.HasCristalDaGeneseViva = DebugAssumeGenesisCrystal ||
                (Session != null && Session.Inventory != null && Session.Inventory.GetCount(VaelMoraIds.CristalDaGeneseVivaItemId) > 0);
            Progress.ItemGranted += OnItemGranted;
            InitCombatBridge();

            World = VaelMoraWorldBuilder.Build(transform);
            MapDresser = VaelMoraMapDresser.Attach(World, () => _hero != null ? _hero.position : VaelMoraVisuals.W(VaelMoraLayout.PlayerSpawn, 0f));
            SetupLightingAndAtmosphere();
            SetupCameras();
            _hud = VaelMoraHud.Create(_cam);
            _audio = VaelMoraAudio.Create(_cam.transform, VaelMoraVisuals.W(VaelMoraLayout.TempleHallCenter, 4f));
            SpawnParty();
            _habitatDirector = VaelMoraWorldBuilder.AttachHabitats(
                World,
                Session,
                () => _hero != null ? _hero.position : Vector3.zero,
                (msg, dur) => _hud?.Toast(msg, dur),
                Lang == GameLanguage.EN);
            bool playArrival = PlayArrivalCutscene && !Progress.ArrivalCutsceneSeen;
            SnapSurfaceCameraToHero(playArrival);
            EnsureUnifiedGroundHud();
            Banter.AureliaInParty = IsAureliaInParty;
            SpawnMobs();
            SetupAbyssPresentation();
            Banter.LineStarted += l => { };
            RefreshWorldFromProgress();
            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "VaelMora");

            if (playArrival)
            {
                PlayScene(VaelMoraDialogueCatalog.Cena1Chegada, false, () =>
                {
                    Progress.ArrivalCutsceneSeen = true;
                    SaveVaelMoraProgressToSession();
                    _camTargetPitch = CameraOrbitRules.ClampPitch(DefaultSurfacePitchDegrees);
                    _camTargetDistance = DefaultSurfaceDistanceMeters;
                });
            }

            if (Application.isPlaying && Session != null)
            {
                SyncLiveHeroPoseToSession(Session);
                SaveVaelMoraProgressToSession();
                string vmLabel = Progress != null && Progress.Chapter02Completed
                    ? "Vael-Mora · Cidadela (Concluída)"
                    : "Vael-Mora · Margem dos Destroços";
                var autoSaveRes = Session.TryAutoSaveOnFirstPlanetEntry(
                    "planet_vael_mora",
                    vmLabel,
                    VaelMoraIds.SceneName,
                    out _);
                if (autoSaveRes.Ok)
                    _hud?.Toast(autoSaveRes.Message, 3.6f);
            }
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _hero == null) return;
            targetSession.UpdateLiveHeroPose(
                _hero.position.x,
                _hero.position.z,
                _hero.eulerAngles.y,
                VaelMoraIds.SceneName);
        }

        private void SyncRuntimeMachinesFromRestoredProgress()
        {
            if (Progress == null) return;
            Temple.RestoreFromProgress(Progress.RingAwakened, Progress.FirstTimeShiftSeen, Progress.TempleSolved);
            Tree.RestoreFromOutcome(Progress.GiganteArvore);
            SerpentFight.RestoreFromOutcome(Progress.Serpente);
            Slime.RestoreFromOutcome(Progress.Slime);
            if (Progress.RuinsPrismsSolved || Progress.RuinsPrismRelicOpened) RuinsPrisms.RestoreSolved();
            if (Progress.VaelDefeated) _arenaDone = true;
        }

        public void SaveVaelMoraProgressToSession()
        {
            if (Session != null && Progress != null)
                Session.SaveVaelMoraProgress(Progress.ToSaveString());
        }

        private bool _suppressInventoryAddInGrant;
        private readonly Dictionary<VaelMoraInteractable, Vector3> _chestBaseScales = new Dictionary<VaelMoraInteractable, Vector3>();

        private void OnItemGranted(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return;
            var def = PlanetDiscover.Core.Items.ItemCatalog.Get(itemId);
            if (!_suppressInventoryAddInGrant && Session != null && Session.Inventory != null && !itemId.StartsWith("buff_", StringComparison.Ordinal))
            {
                if (!Session.Inventory.AddItem(itemId, 1))
                {
                    string itemLabel = def != null ? def.Name : itemId;
                    _hud?.Toast(LocalizationCatalog.T(
                        "Mochila cheia! Não foi possível guardar " + itemLabel + ".",
                        "Inventory full! Could not store " + itemLabel + ".",
                        Lang), 3f);
                    return;
                }
            }
            _hud?.Toast("+ " + (def != null ? def.Name : itemId), 3f);
            _audio?.Play(_audio.Chime, 0.6f);
            TryAutoEquipAmulet(itemId);
        }

        private Volume _globalPostVolume;
        private Bloom _globalBloom;
        private ColorAdjustments _globalColorAdj;
        private SplitToning _globalSplitToning;
        private Vignette _globalVignette;
        private float _cavernAtmoBlend = -1f;

        public Volume GlobalPostVolume => _globalPostVolume;
        public float CavernAtmosphereBlend01 => Mathf.Clamp01(_cavernAtmoBlend);

        // ================================================================ setup
        private void SetupLightingAndAtmosphere()
        {
            var sunGo = new GameObject("VaelMora_Sun");
            sunGo.transform.SetParent(World.Root, false);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 1.32f; sun.color = new Color(0.95f, 1.00f, 0.88f);
            sun.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -35f, 0f);
            RenderSettings.sun = sun; _sunLight = sun;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.72f, 0.66f);
            RenderSettings.ambientEquatorColor = new Color(0.36f, 0.48f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.16f, 0.20f, 0.16f);
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.54f, 0.70f, 0.60f); RenderSettings.fogStartDistance = 120f; RenderSettings.fogEndDistance = 920f;

            // Volume Global URP AAA (prioridade 1 — abaixo do Abyss local priority 10): ACES Filmic, Bloom HDR, SplitToning 3-tons e Vinheta
            var postGo = new GameObject("VaelMora_GlobalPostVolume");
            postGo.transform.SetParent(World.Root, false);
            _globalPostVolume = postGo.AddComponent<Volume>();
            _globalPostVolume.isGlobal = true;
            _globalPostVolume.priority = 1f;
            var postProf = ScriptableObject.CreateInstance<VolumeProfile>();
            var tm = postProf.Add<Tonemapping>(true);
            tm.mode.Override(TonemappingMode.ACES);
            _globalBloom = postProf.Add<Bloom>(true);
            _globalBloom.threshold.Override(EnchantedLookRules.CaveBloomThreshold);
            _globalBloom.intensity.Override(0.26f * GameSettingsManager.BloomIntensityScale);
            _globalBloom.scatter.Override(EnchantedLookRules.CaveBloomScatter);
            _globalColorAdj = postProf.Add<ColorAdjustments>(true);
            _globalColorAdj.postExposure.Override(0.04f);
            _globalColorAdj.contrast.Override(7f);
            _globalColorAdj.saturation.Override(6f);
            _globalSplitToning = postProf.Add<SplitToning>(true);
            _globalSplitToning.shadows.Override(EnchantedLookRules.SplitTone(new Color(0.18f, 0.28f, 0.34f, 1f)));
            _globalSplitToning.highlights.Override(EnchantedLookRules.SplitTone(new Color(1.00f, 0.94f, 0.78f, 1f)));
            _globalSplitToning.balance.Override(-4f);
            _globalVignette = postProf.Add<Vignette>(true);
            _globalVignette.color.Override(new Color(0.05f, 0.04f, 0.09f, 1f));
            _globalVignette.intensity.Override(0.12f);
            _globalVignette.smoothness.Override(0.45f);
            _globalPostVolume.sharedProfile = postProf;

            _cavernAtmoBlend = -1f;
            ApplyDynamicSurfaceCavernAtmosphere(0f);

            PlanetDiscover.Presentation.Environment.DynamicCloudAndRainController.EnsureFor(
                this,
                PlanetDiscover.Core.World.ScenarioWeatherPreset.VaelMoraSurface,
                anchorGetter: () => _hero != null ? (_hero.position - Vector3.up * _heroFoot) : (_camPivot != null ? _camPivot.position : Vector3.zero),
                sunLightGetter: () => _sunLight,
                outdoorSkyActiveGetter: () =>
                {
                    if (Mode != VmMode.Surface) return false;
                    if (_hero != null)
                    {
                        Vector3 f = _hero.position - Vector3.up * _heroFoot;
                        if (VaelMoraLayout.IsInsideSerpentSanctuary(new VmVec2(f.x, f.z), 0f)) return false;
                    }
                    return true;
                },
                standingInWaterGetter: () =>
                {
                    if (Mode == VmMode.Abyss || Mode == VmMode.DiveTransition) return true;
                    if (_hero == null) return false;
                    Vector3 f = _hero.position - Vector3.up * _heroFoot;
                    return IsHeroInAcid(f) || VaelMoraWorldBuilder.IsPointInSerpentCavernWater(f, out _);
                },
                cloudAltitudeAboveGround: 46f);
        }

        private void UpdateDynamicSurfaceCavernAtmosphere(float dt)
        {
            if (_arenaAtmo || Mode == VmMode.Abyss || Mode == VmMode.DiveTransition || Mode == VmMode.Arena) return;
            if (_hero == null) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;
            float target = VaelMoraLayout.IsInsideSerpentSanctuary(new VmVec2(feet.x, feet.z), 0f) ? 1f : 0f;
            float next = _cavernAtmoBlend < 0f
                ? target
                : Mathf.MoveTowards(_cavernAtmoBlend, target, dt * 1.25f);
            if (Mathf.Abs(next - _cavernAtmoBlend) > 0.0005f)
                ApplyDynamicSurfaceCavernAtmosphere(next);
        }

        private void ApplyDynamicSurfaceCavernAtmosphere(float blend01)
        {
            _cavernAtmoBlend = Mathf.Clamp01(blend01);
            float s = _cavernAtmoBlend * _cavernAtmoBlend * (3f - 2f * _cavernAtmoBlend); // smoothstep

            if (_sunLight != null)
            {
                _sunLight.intensity = Mathf.Lerp(1.32f, 0.36f, s);
                _sunLight.color = Color.Lerp(new Color(0.95f, 1.00f, 0.88f), new Color(0.68f, 0.80f, 0.96f), s);
            }

            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(0.55f, 0.72f, 0.66f), new Color(0.24f, 0.20f, 0.42f), s);
            RenderSettings.ambientEquatorColor = Color.Lerp(new Color(0.36f, 0.48f, 0.40f), new Color(0.15f, 0.22f, 0.30f), s);
            RenderSettings.ambientGroundColor = Color.Lerp(new Color(0.16f, 0.20f, 0.16f), new Color(0.09f, 0.07f, 0.15f), s);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            Color fogCol = Color.Lerp(new Color(0.54f, 0.70f, 0.60f), new Color(0.11f, 0.12f, 0.22f), s);
            RenderSettings.fogColor = fogCol;
            RenderSettings.fogStartDistance = Mathf.Lerp(120f, 22f, s);
            RenderSettings.fogEndDistance = Mathf.Lerp(920f, 165f, s);

            if (_cam != null && s > 0.05f)
                _cam.backgroundColor = fogCol;

            if (_globalBloom != null)
            {
                _globalBloom.threshold.Override(Mathf.Lerp(EnchantedLookRules.CaveBloomThreshold, EnchantedLookRules.BloomThresholdMin, s));
                _globalBloom.intensity.Override(Mathf.Lerp(0.26f, EnchantedLookRules.BossBloomIntensityMax, s) * GameSettingsManager.BloomIntensityScale);
                _globalBloom.scatter.Override(Mathf.Lerp(EnchantedLookRules.CaveBloomScatter, EnchantedLookRules.BloomScatterMax, s));
            }
            if (_globalColorAdj != null)
            {
                _globalColorAdj.postExposure.Override(Mathf.Lerp(0.04f, -0.06f, s));
                _globalColorAdj.contrast.Override(Mathf.Lerp(7f, EnchantedLookRules.ContrastMax, s));
                _globalColorAdj.saturation.Override(Mathf.Lerp(6f, EnchantedLookRules.SaturationMax, s));
            }
            if (_globalSplitToning != null)
            {
                _globalSplitToning.shadows.Override(EnchantedLookRules.SplitTone(Color.Lerp(new Color(0.18f, 0.28f, 0.34f, 1f), new Color(0.24f, 0.15f, 0.44f, 1f), s)));
                _globalSplitToning.highlights.Override(EnchantedLookRules.SplitTone(Color.Lerp(new Color(1.00f, 0.94f, 0.78f, 1f), new Color(0.86f, 1.00f, 0.80f, 1f), s)));
                _globalSplitToning.balance.Override(Mathf.Lerp(-4f, -10f, s));
            }
            if (_globalVignette != null)
            {
                _globalVignette.intensity.Override(Mathf.Lerp(0.12f, EnchantedLookRules.VignetteMax, s));
            }
            var dresser = World != null ? World.GetComponent<VaelMoraMapDresser>() : null;
            if (dresser != null) dresser.SetOutdoorVistaEnabled(s < 0.72f);
        }

        private void SetupCameras()
        {
            _cam = Camera.main;
            if (_cam == null)
            {
                var cgo = new GameObject("Main Camera"); cgo.tag = "MainCamera";
                _cam = cgo.AddComponent<Camera>(); cgo.AddComponent<AudioListener>();
            }
            float farClip = Mathf.Max(6400f, PlanetDiscover.Core.World.EndlessHorizonVistaRules.MinFarClipMeters);
            _cam.farClipPlane = farClip; _cam.nearClipPlane = 0.2f;
            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(_cam);

            // Posiciona o pivô já no spawn do herói na Margem (NUNCA em 0,0,0, onde fica o paredão da borda do mapa!).
            float spawnGy = VaelMoraWorldBuilder.TerrainHeight(VaelMoraLayout.PlayerSpawn.X, VaelMoraLayout.PlayerSpawn.Z);
            Vector3 initialPivotPos = new Vector3(VaelMoraLayout.PlayerSpawn.X, spawnGy + 0.9f, VaelMoraLayout.PlayerSpawn.Z);
            _camPivot = new GameObject("VM_CamPivot").transform;
            _camPivot.SetParent(World.Root, false);
            _camPivot.position = initialPivotPos;
            _camPivot.rotation = Quaternion.Euler(0f, _camYaw, 0f);

            _sideTarget = new GameObject("VM_SideTarget").transform; _sideTarget.SetParent(World.Root, false);
            _brain = _cam.GetComponent<CinemachineBrain>(); if (_brain == null) _brain = _cam.gameObject.AddComponent<CinemachineBrain>();
            _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 1f);

            Vector3 initialOffset = ComputeSurfaceFollowOffset(
                PlayArrivalCutscene && !Progress.ArrivalCutsceneSeen ? ArrivalCutscenePitchDegrees : DefaultSurfacePitchDegrees,
                PlayArrivalCutscene && !Progress.ArrivalCutsceneSeen ? ArrivalCutsceneDistanceMeters : DefaultSurfaceDistanceMeters);

            _vSurface = new GameObject("VCam_Surface_ThirdPerson").AddComponent<CinemachineCamera>();
            _vSurface.transform.SetParent(World.Root, false);
            _vSurface.transform.position = initialPivotPos + initialOffset;
            _vSurface.transform.LookAt(initialPivotPos + Vector3.up * 1.4f);
            _vSurface.Target.TrackingTarget = _camPivot; _vSurface.Lens = LensSettings.Default; _vSurface.Lens.FieldOfView = 50f; _vSurface.Lens.FarClipPlane = farClip;
            var fol = _vSurface.gameObject.AddComponent<CinemachineFollow>();
            _vSurfaceFollow = fol;
            fol.FollowOffset = initialOffset;
            fol.TrackerSettings.BindingMode = Unity.Cinemachine.TargetTracking.BindingMode.LockToTargetWithWorldUp;
            fol.TrackerSettings.PositionDamping = new Vector3(0.28f, 0.28f, 0.28f);
            var rot = _vSurface.gameObject.AddComponent<CinemachineRotationComposer>();
            rot.TargetOffset = new Vector3(0f, 1.4f, 0f);
            rot.Damping = new Vector2(0.18f, 0.18f);
            _vSurface.Priority = 20;
            _vSurface.PreviousStateIsValid = false;


            // Câmera lateral 2.5D do labirinto (Pass 2: FOV 32–36, distância 15–18, look-ahead, confinador)
            _vSide = MakeSideCam("VCam_Abyss_Side2_5D", 34f, 16.5f, 0.35f);
            // Câmara do Slime Cósmico: continua 2.5D, mais afastada (~Z 26)
            _vBoss = MakeSideCam("VCam_SlimeChamber_Wide", 36f, 26f, 0f);
        }

        private CinemachineCamera MakeSideCam(string name, float fov, float dist, float lookahead)
        {
            var v = new GameObject(name).AddComponent<CinemachineCamera>();
            v.transform.SetParent(World.Root, false);
            v.transform.rotation = Quaternion.identity; // olha para +Z (plano de jogo XY)
            v.Target.TrackingTarget = _sideTarget;
            v.Lens = LensSettings.Default; v.Lens.FieldOfView = fov; v.Lens.FarClipPlane = 400f;
            var pc = v.gameObject.AddComponent<CinemachinePositionComposer>();
            pc.CameraDistance = dist;
            pc.Lookahead.Enabled = lookahead > 0f; pc.Lookahead.Time = lookahead; pc.Lookahead.Smoothing = 6f;
            v.Priority = 0;
            return v;
        }

        private void SetActiveCam(CinemachineCamera c)
        {
            _vSurface.Priority = c == _vSurface ? 20 : 0;
            _vSide.Priority = c == _vSide ? 20 : 0;
            _vBoss.Priority = c == _vBoss ? 20 : 0;
        }

        private void SpawnParty()
        {
            bool spawnAtRuinsCp = Session != null
                && string.Equals(Session.LastCheckpointSocketName, VaelMoraWorldBuilder.RuinsHouseCheckpointId, StringComparison.Ordinal)
                && World != null && World.RuinsHouseCheckpoint != null;

            var sp = VaelMoraLayout.PlayerSpawn;
            Vector3 spawn = spawnAtRuinsCp
                ? World.RuinsHouseCheckpoint.position + new Vector3(-2.4f, 0.25f, 0f)
                : new Vector3(sp.X, 2f, sp.Z);
            float spawnYaw = spawnAtRuinsCp ? 90f : 0f;
            bool restoredSavedPose = false;

            if (Session != null && Session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(Session.CurrentSaveSceneName)
                    || string.Equals(Session.CurrentSaveSceneName, VaelMoraIds.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(Session.HeroWorldX) > 0.01f || Mathf.Abs(Session.HeroWorldZ) > 0.01f))
                {
                    Vector3 savedProbe = new Vector3(Session.HeroWorldX, 60f, Session.HeroWorldZ);
                    float gy = ProbeGround(savedProbe, out bool foundGround);
                    if (foundGround && gy >= VaelMoraWorldBuilder.RavineY + 8f)
                    {
                        spawn = new Vector3(Session.HeroWorldX, gy + 0.25f, Session.HeroWorldZ);
                        spawnYaw = Session.HeroYawDegrees;
                        restoredSavedPose = true;
                    }
                }
            }

            var rig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawn, spawnYaw, Session, World.Root, false, true);
            _hero = rig.Transform; _heroAnim = rig.AnimatorController; _heroFoot = rig.FootOffsetY;
            _heroWeapon = rig.WeaponController ?? (_hero != null ? _hero.GetComponent<CharacterWeaponAttachmentController>() : null);
            if (_hero != null)
                _mountRig = HeroMountRigController.AttachOrGet(_hero.gameObject, Session, "Scene_VaelMora");
            StripColliders(_hero);
            PlaceOnGround(_hero, _heroFoot);
            {
                Vector3 spFeet = _hero.position - Vector3.up * _heroFoot;
                float spGy = ProbeGround(spFeet + Vector3.up * 2.0f, out bool spFound);
                var ig = RefreshActorIgnoreScratch();
                if (!spFound || spGy < VaelMoraWorldBuilder.RavineY + 8f || CharacterCollisionSweep.IsBlockedAt(spFeet, spGy, HeroRadius, 1.7f, 0.75f, ig))
                {
                    HeroRuntimeSpawnAndLocomotion.WalkableQuery vmSpawnWalkable = (Vector3 cand, out float cGy) =>
                    {
                        cGy = ProbeGround(cand + Vector3.up * 2.0f, out bool ok);
                        if (!ok || cGy < VaelMoraWorldBuilder.RavineY + 8f) return false;
                        if (IsHeroInAcid(new Vector3(cand.x, cGy, cand.z))) return false;
                        return !CharacterCollisionSweep.IsBlockedAt(cand, cGy, HeroRadius, 1.7f, 0.75f, RefreshActorIgnoreScratch());
                    };
                    if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(spFeet, vmSpawnWalkable, out Vector3 snapped, out float snappedY, 9.6f)
                        || HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(spFeet, vmSpawnWalkable, out snapped, out snappedY, 18.0f))
                    {
                        _hero.position = new Vector3(snapped.x, snappedY + _heroFoot, snapped.z);
                    }
                }
            }
            _respawn = _hero.position;
            if (spawnAtRuinsCp
                || (restoredSavedPose && World != null && World.RuinsHouseCheckpoint != null
                    && Vector3.Distance(Flat(_hero.position), Flat(World.RuinsHouseCheckpoint.position)) < KharDunSceneRuntimeController.CheckpointRearmRadiusMeters))
            {
                _activeAutoCheckpointId = VaelMoraWorldBuilder.RuinsHouseCheckpointId;
            }

            // Valerius já acompanha o Portador desde Khar-Dûn / Nave-Mãe
            Vector3 valSpawn = spawnAtRuinsCp ? spawn + new Vector3(-1.4f, 0f, -1.6f) : spawn + new Vector3(2.2f, 0f, -2f);
            _valerius = SpawnCompanion("party_valerius_korr", "grao_arquiteto_lamina", valSpawn, HeroRuntimeSpawnAndLocomotion.DefaultPartnerHeightMeters, out _valAnim, out _valFoot, "Valerius_Korr");
            _valWeapon = _valerius != null ? _valerius.GetComponent<CharacterWeaponAttachmentController>() : null;
            SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);

            // Aurelia Solis NÃO brota do nada no spawn inicial: ela só acompanha desde a chegada se já foi recrutada antes;
            // caso contrário, é posicionada mais à frente no mapa (antes da Ponte Sul, de frente para o Portão de Luz) para ser encontrada!
            bool alreadyRecruited = Progress.AureliaRecruited
                || (Session?.MainStory?.RecruitedLegendaryIds != null
                    && Session.MainStory.RecruitedLegendaryIds.Contains("paladina_solar"));
            Progress.AureliaRecruited = alreadyRecruited;

            Vector3 aureliaPos = alreadyRecruited
                ? spawn + new Vector3(-2.2f, 0f, -2f)
                : new Vector3(VaelMoraLayout.AureliaEncounterSpot.X, 2f, VaelMoraLayout.AureliaEncounterSpot.Z);
            _aurelia = SpawnCompanion("party_aurelia_solis", "paladina_solar", aureliaPos, HeroRuntimeSpawnAndLocomotion.DefaultFemaleHeightMeters, out _aurAnim, out _aurFoot, "Aurelia_Solis");
            _aurWeapon = _aurelia != null ? _aurelia.GetComponent<CharacterWeaponAttachmentController>() : null;
            if (alreadyRecruited)
                SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);

            if (!alreadyRecruited && _aurelia != null)
            {
                // Olha para o norte (Portão de Luz / Ponte Sul) enquanto vigia a margem
                _aurelia.rotation = Quaternion.identity;
                SetupAureliaWaitingEncounter();
            }

            EnsurePetController();
            UpdatePetCompanion(0f, visible: true);
        }

        private void EnsurePetController()
        {
            if (_petController != null) return;
            _petController = gameObject.GetComponent<PetCompanionController>()
                ?? gameObject.AddComponent<PetCompanionController>();
            _petController.EnsureRoot(World != null && World.Root != null ? World.Root : transform);
            _petController.WalkableConstraint = IsPetPointWalkableInVaelMora;
        }

        private bool IsPetPointWalkableInVaelMora(Vector3 flatPos)
        {
            if (_hero == null) return true;
            float heroFeetY = _hero.position.y - _heroFoot;
            float gy = ProbeGround(new Vector3(flatPos.x, heroFeetY + 1.8f, flatPos.z), out bool found);
            if (!found) return false;
            if (gy < VaelMoraWorldBuilder.RavineY + 8f) return false;
            if (Mathf.Abs(gy - heroFeetY) > 4.5f) return false;
            if (!(Progress != null && Progress.HasAcidImmunity) && IsHeroInAcid(new Vector3(flatPos.x, gy, flatPos.z)))
                return false;
            const float petRadius = 0.26f;
            return !CharacterCollisionSweep.IsBlockedAt(flatPos, gy, petRadius, 1.15f, 0.55f, RefreshActorIgnoreScratch());
        }

        private float SamplePetGroundY(Vector3 worldPos)
        {
            float heroFeetY = _hero != null ? (_hero.position.y - _heroFoot) : 0f;
            float gy = ProbeGround(new Vector3(worldPos.x, heroFeetY + 1.8f, worldPos.z), out bool found);
            if (found) return gy;
            if (Mode == VmMode.Arena && World != null)
                return World.GuardianArenaCenter.y;
            return VaelMoraWorldBuilder.TerrainHeight(worldPos.x, worldPos.z);
        }

        public void UpdatePetCompanion(float dt, bool visible = true)
        {
            if (Session == null || _hero == null) return;
            EnsurePetController();
            bool isDarkZone = _arenaAtmo
                || _bannerZone == VaelMoraZone.TemploDoPendulo
                || _bannerZone == VaelMoraZone.CovilDaSerpente;
            _petController.UpdateLiveForActor(Session, _hero, SamplePetGroundY, dt, visible: visible, isNight: isDarkZone);
        }

        private void SetupAureliaWaitingEncounter()
        {
            if (_aurelia == null) return;

            var it = _aurelia.gameObject.GetComponent<VaelMoraInteractable>() ?? _aurelia.gameObject.AddComponent<VaelMoraInteractable>();
            it.Id = "npc_aurelia_encounter";
            it.Kind = VmInteractKind.AureliaEncounter;
            it.Radius = 6.5f;
            it.Consumed = false;
            _aureliaInteractable = it;

            // Farol/aura solar dourada sutil no chão para orientar o jogador ao longe no caminho até a Ponte Sul
            var fx = new GameObject("FX_AureliaEncounterBeacon");
            fx.transform.SetParent(_aurelia, false);
            fx.transform.localPosition = new Vector3(0f, -_aurFoot + 0.08f, 0f);
            var lr = fx.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = 48;
            lr.widthMultiplier = 0.045f;
            lr.sharedMaterial = VaelMoraVisuals.Gold(false);
            lr.startColor = new Color(0.98f, 0.80f, 0.34f, 0.72f);
            lr.endColor = new Color(0.98f, 0.80f, 0.34f, 0.72f);
            for (int i = 0; i < 48; i++)
            {
                float a = (i / 48f) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * 1.18f, 0.04f, Mathf.Sin(a) * 1.18f));
            }
            var lightGo = new GameObject("AureliaSolarBeaconLight");
            lightGo.transform.SetParent(fx.transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 2.2f, 0f);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.00f, 0.84f, 0.42f);
            pt.intensity = 1.45f;
            pt.range = 10f;
            pt.shadows = LightShadows.None;
            _aureliaBeaconFx = fx;
        }

        public static string ResolveAureliaIntroVideoRelativePath()
        {
            for (int i = 0; i < AureliaIntroVideoCandidates.Length; i++)
            {
                string rel = AureliaIntroVideoCandidates[i];
                string full = CutsceneVideoOverlayController.ResolveVideoAbsolutePath(rel);
                if (!string.IsNullOrEmpty(full) && File.Exists(full))
                    return rel;
            }
            return null;
        }

        private void TriggerAureliaEncounter()
        {
            if (IsAureliaRecruited || _aureliaEncounterInProgress) return;
            _aureliaEncounterInProgress = true;
            if (_aureliaInteractable != null) _aureliaInteractable.Consumed = true;
            _hud?.ShowPrompt(null);

            if (_aurelia != null && _hero != null)
            {
                var toHero = Flat(_hero.position - _aurelia.position);
                if (toHero.sqrMagnitude > 0.01f)
                    _aurelia.rotation = Quaternion.LookRotation(toHero.normalized, Vector3.up);
                var toAur = Flat(_aurelia.position - _hero.position);
                if (toAur.sqrMagnitude > 0.01f)
                    _hero.rotation = Quaternion.LookRotation(toAur.normalized, Vector3.up);
            }

            bool dialogueStarted = false;
            Action beginDialogue = () =>
            {
                if (dialogueStarted) return;
                dialogueStarted = true;
                PlayScene(VaelMoraDialogueCatalog.CenaEncontroAurelia, false, CompleteAureliaRecruitment);
            };
            string videoRel = ResolveAureliaIntroVideoRelativePath();
            if (!string.IsNullOrEmpty(videoRel))
            {
                if (_cutsceneVideoOverlay == null)
                    _cutsceneVideoOverlay = GetComponent<CutsceneVideoOverlayController>() ?? gameObject.AddComponent<CutsceneVideoOverlayController>();
                bool started = _cutsceneVideoOverlay.TryPlayStoryCutscene(
                    videoRel,
                    _ => beginDialogue(),
                    hideHud: true,
                    playVideoAudio: true);
                if (started) return;
            }
            else
            {
                Debug.Log($"[VaelMora] Vídeo de encontro da Aurélia ainda ausente em StreamingAssets/{CutsceneVideoOverlayController.VaelMoraAureliaIntroVideoRelativePath} — abrindo diálogo diretamente.");
            }

            beginDialogue();
        }

        private void CompleteAureliaRecruitment()
        {
            _aureliaEncounterInProgress = false;
            Progress.AureliaRecruited = true;
            Banter.AureliaInParty = true;
            if (_aureliaInteractable != null)
            {
                _aureliaInteractable.Consumed = true;
                _aureliaInteractable.enabled = false;
            }
            if (_aureliaBeaconFx != null)
            {
                _aureliaBeaconFx.SetActive(false);
            }

            EnsureAureliaInPlayerSquad();
            SaveVaelMoraProgressToSession();

            _hud?.Banner(Ui("vaelmora.ui.aurelia_joined"), 3.5f);
            _hud?.RadialFlash(new Color(1.00f, 0.88f, 0.45f), 0.45f);
            _audio?.Play(_audio.Chime, 0.9f);
        }

        private Transform SpawnCompanion(string slot, string profile, Vector3 pos, float height, out HeroAnimationController anim, out float foot, string name)
        {
            anim = null; foot = 0f;
            var go = VaelMoraVisuals.InstantiateSlot(slot, World.Root, out _);
            if (go == null)
            {
                go = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                go.transform.SetParent(World.Root, false);
                World.PlaceholderLog.Add(slot + ": cápsula (modelo não encontrado)");
            }
            go.name = name;
            go.transform.position = pos;
            go.transform.localScale = Vector3.one;
            StripColliders(go.transform);
            HeroRuntimeSpawnAndLocomotion.PrepareCharacterRenderersAndAnimator(go);
            HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(go.transform, height);
            anim = HeroRuntimeSpawnAndLocomotion.ConfigureExistingPartnerActor(go.transform, profile, pos.y, out foot, _hero);
            PlaceOnGround(go.transform, foot);
            return go.transform;
        }

        private static void StripColliders(Transform t)
        {
            foreach (var c in t.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(c); else DestroyImmediate(c);
            }
        }

        public const float DefaultSurfacePitchDegrees = 31f;
        public const float DefaultSurfaceDistanceMeters = 12.2f;
        public const float ArrivalCutscenePitchDegrees = 21f;
        public const float ArrivalCutsceneDistanceMeters = 10.2f;
        public const float SurfaceCameraMinCollisionMeters = 0.55f;
        public const float SurfaceCameraTerrainClearanceMeters = 1.15f;

        private float _camTargetYaw;
        private float _camPitch = DefaultSurfacePitchDegrees;
        private float _camTargetPitch = DefaultSurfacePitchDegrees;
        private float _camDistance = DefaultSurfaceDistanceMeters;
        private float _camTargetDistance = DefaultSurfaceDistanceMeters;
        private const float MinSurfaceCamDistance = CameraOrbitRules.MinFreeZoomDistance;
        private const float MaxSurfaceCamDistance = CameraOrbitRules.MaxFreeZoomDistance;
        private Vector3? _clickMoveGoal;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>();
        private int _mapWalkIndex;
        private Vector3? _mapWalkDest;
        private const float MapWalkWaypointReachMeters = 0.9f;

        private static bool SameXZ(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz <= 0.0004f;
        }

        private void ClearMapWalkPath()
        {
            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            _mapWalkDest = null;
        }

        private void ClearClickMove()
        {
            _clickMoveGoal = null;
            ClearMapWalkPath();
        }

        private bool HasActiveMapWalk()
        {
            if (!Initialized || _hero == null || _heroHp <= 0f) return false;
            if (Mode != VmMode.Surface) return false;
            if (!_clickMoveGoal.HasValue || !_mapWalkDest.HasValue) return false;
            return SameXZ(_clickMoveGoal.Value, _mapWalkDest.Value);
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
            => TryNavigateToWorldPoint(worldX, worldZ, _vmMinimapSource?.Nav);

        internal bool TryNavigateToWorldPoint(float worldX, float worldZ, WalkGridNavGraph nav)
        {
            // Do NOT reject solely because MenuOpenState.BigMapOpen is true (minimap calls right before closing [M]).
            if (!Initialized || _hero == null || _heroHp <= 0f) return false;
            if (Mode != VmMode.Surface) return false;
            if (BossVideoBlocking || CutsceneVideoOverlayController.AnyPlaying || _aureliaEncounterInProgress) return false;
            if (IsVaelMoraMenuOpen) return false;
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

            Vector3 heroPos = _hero.position - Vector3.up * _heroFoot;
            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    heroPos.x,
                    heroPos.z,
                    rx,
                    rz,
                    MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearClickMove();
                return true;
            }

            _mapWalkPath.Clear();
            _mapWalkIndex = 0;
            bool pathOk = nav.FindPathWorld(
                heroPos.x,
                heroPos.z,
                rx,
                rz,
                _mapWalkPath,
                MapDoubleClickWalkRules.DefaultSnapRadiusCells);
            if (pathOk && _mapWalkPath.Count > 1)
                _mapWalkIndex = 1;
            else if (!pathOk || _mapWalkPath.Count == 0)
                _mapWalkPath.Clear();

            var dest = new Vector3(rx, heroPos.y, rz);
            _mapWalkDest = dest;
            _clickMoveGoal = dest;
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (HasActiveMapWalk())
            {
                Vector3 dest = _mapWalkDest.Value;
                worldX = dest.x;
                worldZ = dest.z;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private Vector3 ComputeClickMoveWish(Vector3 pos)
        {
            if (_mapWalkDest.HasValue && !SameXZ(_clickMoveGoal.Value, _mapWalkDest.Value))
                ClearMapWalkPath();

            if (_mapWalkDest.HasValue)
            {
                Vector3 dest = _mapWalkDest.Value;
                if (MapDoubleClickWalkRules.HasArrivedXZ(
                        pos.x, pos.z, dest.x, dest.z, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    ClearClickMove();
                    return Vector3.zero;
                }

                while (_mapWalkIndex < _mapWalkPath.Count)
                {
                    NavPoint wp = _mapWalkPath[_mapWalkIndex];
                    bool isLast = _mapWalkIndex >= _mapWalkPath.Count - 1;
                    float reach = isLast
                        ? MapDoubleClickWalkRules.DefaultArrivalDistanceMeters
                        : MapWalkWaypointReachMeters;
                    float dx = wp.X - pos.x;
                    float dz = wp.Z - pos.z;
                    if (dx * dx + dz * dz <= reach * reach)
                    {
                        _mapWalkIndex++;
                        continue;
                    }
                    return new Vector3(dx, 0f, dz).normalized;
                }

                var toDest = Flat(dest - pos);
                if (toDest.sqrMagnitude <= 1e-6f)
                {
                    ClearClickMove();
                    return Vector3.zero;
                }
                return toDest.normalized;
            }

            var toGoal = Flat(_clickMoveGoal.Value - pos);
            if (toGoal.magnitude <= 0.55f)
            {
                ClearClickMove();
                return Vector3.zero;
            }
            return toGoal.normalized;
        }

        /// <summary>Calcula o offset local da câmera de superfície a partir do pitch (graus) e distância (m).</summary>
        public static Vector3 ComputeSurfaceFollowOffset(float pitchDegrees, float distanceMeters)
        {
            float pitchRad = Mathf.Clamp(pitchDegrees, CameraOrbitRules.MinPitchDegrees, CameraOrbitRules.MaxPitchDegrees) * Mathf.Deg2Rad;
            float dist = Mathf.Clamp(distanceMeters, MinSurfaceCamDistance, MaxSurfaceCamDistance);
            float y = Mathf.Max(0.30f, Mathf.Sin(pitchRad) * dist + 1.15f);
            return new Vector3(0f, y, -Mathf.Cos(pitchRad) * dist);
        }

        /// <summary>
        /// Recua a distância da câmera diante de um obstáculo SEM empurrá-la para dentro da parede/rocha quando
        /// <paramref name="hitDistance"/> for menor que <see cref="MinSurfaceCamDistance"/>.
        /// </summary>
        public static float ClampSurfaceCollisionDistance(float hitDistance, float desiredLength, float padding = 0.35f, float minCollisionDistance = SurfaceCameraMinCollisionMeters)
        {
            float maxSafe = Mathf.Max(0.25f, hitDistance - padding);
            float floor = Mathf.Min(minCollisionDistance, maxSafe);
            return Mathf.Clamp(maxSafe, floor, desiredLength);
        }

        /// <summary>Impede que a câmera de superfície mergulhe abaixo do relevo do terreno/borda do mapa.</summary>
        public static Vector3 ApplyTerrainFloorClearance(Vector3 pivotPosition, Quaternion pivotRotation, Vector3 localOffset, Func<float, float, float> terrainHeightAt, float minClearanceMeters = SurfaceCameraTerrainClearanceMeters)
        {
            if (terrainHeightAt == null || pivotPosition.y < -50f) return localOffset;
            Vector3 worldCam = pivotPosition + pivotRotation * localOffset;
            float minY = terrainHeightAt(worldCam.x, worldCam.z) + minClearanceMeters;
            if (worldCam.y < minY)
                localOffset.y += (minY - worldCam.y);
            return localOffset;
        }

        private Vector3 CurrentSurfaceFollowOffset() => ComputeSurfaceFollowOffset(_camPitch, _camDistance);

        private readonly RaycastHit[] _camHits = new RaycastHit[16];

        private bool ShouldIgnoreCameraHit(Collider col)
        {
            if (col == null) return true;
            var t = col.transform;
            if (_hero != null && t.IsChildOf(_hero)) return true;
            if (_valerius != null && t.IsChildOf(_valerius)) return true;
            if (_aurelia != null && t.IsChildOf(_aurelia)) return true;
            if (World != null)
            {
                if (World.SerpentRoot != null && t.IsChildOf(World.SerpentRoot)) return true;
                if (World.GiantTree != null && t.IsChildOf(World.GiantTree)) return true;
                if (World.CrystalGuardian != null && t.IsChildOf(World.CrystalGuardian)) return true;
            }
            if (Vael != null && Vael.Model != null && t.IsChildOf(Vael.Model.transform)) return true;
            return false;
        }

        private float _smartCamPitchLiftDeg;
        private float _smartCamYawOffsetDeg;
        private float _smartCamDistance = float.NaN;
        private readonly float[] _smartYawOrderScratch = new float[8];
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _surfaceCamIgnore = new Transform[3];

        private float ProbeSurfaceObstacleDistance(Vector3 pivotEye, Vector3 worldDir, float desiredLen, float emergencyFloor = -1f)
        {
            if (desiredLen <= 0.5f) return desiredLen;
            int n = Physics.SphereCastNonAlloc(pivotEye, 0.35f, worldDir / desiredLen, _camHits, desiredLen, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float nearest = float.MaxValue;
            for (int i = 0; i < n; i++)
            {
                if (ShouldIgnoreCameraHit(_camHits[i].collider)) continue;
                if (_camHits[i].distance > 0.01f && _camHits[i].distance < nearest)
                    nearest = _camHits[i].distance;
            }
            if (nearest >= float.MaxValue) return desiredLen;
            if (emergencyFloor > 0f && nearest < MinSurfaceCamDistance)
                return Mathf.Clamp(nearest - 0.12f, Mathf.Min(desiredLen, emergencyFloor), desiredLen);
            return ClampSurfaceCollisionDistance(nearest, desiredLen);
        }

        private Vector3 ResolveSafeSurfaceFollowOffset(Vector3 pivotPos, Quaternion pivotRot, Vector3 desiredLocal, float dt = -1f)
        {
            Vector3 pivotEye = pivotPos + Vector3.up * 1.4f;
            float basePitch = Mathf.Clamp(_camPitch, 6f, CameraCollisionRules.MaxSmartPitchDegrees);
            float baseDist = Mathf.Max(MinSurfaceCamDistance, _camDistance);
            float emergencyFloor = Mathf.Min(baseDist, CameraCollisionRules.EmergencyMinDistance);

            Vector3 baseWorldDir = pivotRot * desiredLocal;
            float desiredLen = baseWorldDir.magnitude;
            float baseClear = ProbeSurfaceObstacleDistance(pivotEye, baseWorldDir, desiredLen, emergencyFloor);

            float targetLift = 0f;
            float targetYawOffset = 0f;
            float targetDist = baseClear;

            if (baseClear < desiredLen - 0.15f)
            {
                float bestPitch = basePitch;
                float bestYawOff = 0f;
                float bestClear = baseClear;
                bool foundClear = false;
                float moderateMax = Mathf.Min(CameraCollisionRules.MaxSmartPitchDegrees, basePitch + CameraCollisionRules.ModerateSmartPitchLiftDegrees);

                // Stage 1: elevação moderada de pitch (+4°..+28°)
                for (float cand = basePitch + CameraCollisionRules.SmartPitchStepDegrees; cand <= moderateMax + 0.01f; cand += CameraCollisionRules.SmartPitchStepDegrees)
                {
                    float p = Mathf.Min(cand, CameraCollisionRules.MaxSmartPitchDegrees);
                    Vector3 candLocal = ComputeSurfaceFollowOffset(p, baseDist);
                    Vector3 candWorld = pivotRot * candLocal;
                    float candLen = candWorld.magnitude;
                    float candClear = ProbeSurfaceObstacleDistance(pivotEye, candWorld, candLen, emergencyFloor);
                    if (candClear >= candLen - 0.15f)
                    {
                        bestPitch = p;
                        bestYawOff = 0f;
                        bestClear = candClear;
                        foundClear = true;
                        break;
                    }
                    if (candClear > bestClear + 0.30f)
                    {
                        bestClear = candClear;
                        bestPitch = p;
                        bestYawOff = 0f;
                    }
                }

                // Stage 2: desvio lateral em yaw para contornar árvores/falésias altas
                if (!foundClear)
                {
                    int yawCount = CameraCollisionRules.BuildPreferredYawOffsetOrder(_smartCamYawOffsetDeg, _smartYawOrderScratch);
                    float dodgePitch = Mathf.Clamp(Mathf.Max(basePitch, 14f), 14f, CameraCollisionRules.MaxSmartPitchDegrees);
                    for (int pass = 0; pass < 2 && !foundClear; pass++)
                    {
                        float p = pass == 0 ? dodgePitch : Mathf.Clamp(dodgePitch + 16f, dodgePitch, CameraCollisionRules.MaxSmartPitchDegrees);
                        if (pass == 1 && p - dodgePitch < 1f) break;
                        Vector3 candLocal = ComputeSurfaceFollowOffset(p, baseDist);
                        for (int i = 0; i < yawCount; i++)
                        {
                            float yOff = _smartYawOrderScratch[i];
                            Vector3 candWorld = Quaternion.Euler(0f, yOff, 0f) * (pivotRot * candLocal);
                            float candLen = candWorld.magnitude;
                            float candClear = ProbeSurfaceObstacleDistance(pivotEye, candWorld, candLen, emergencyFloor);
                            if (candClear >= candLen - 0.15f)
                            {
                                bestPitch = p;
                                bestYawOff = yOff;
                                bestClear = candClear;
                                foundClear = true;
                                break;
                            }
                            if (candClear > bestClear + 0.45f)
                            {
                                bestClear = candClear;
                                bestPitch = p;
                                bestYawOff = yOff;
                            }
                        }
                    }
                }

                // Stage 3: elevação alta de pitch
                if (!foundClear)
                {
                    for (float cand = moderateMax + CameraCollisionRules.SmartPitchStepDegrees; cand <= CameraCollisionRules.MaxSmartPitchDegrees + 0.01f; cand += CameraCollisionRules.SmartPitchStepDegrees)
                    {
                        float p = Mathf.Min(cand, CameraCollisionRules.MaxSmartPitchDegrees);
                        Vector3 candLocal = ComputeSurfaceFollowOffset(p, baseDist);
                        Vector3 candWorld = pivotRot * candLocal;
                        float candLen = candWorld.magnitude;
                        float candClear = ProbeSurfaceObstacleDistance(pivotEye, candWorld, candLen, emergencyFloor);
                        if (candClear >= candLen - 0.15f)
                        {
                            bestPitch = p;
                            bestYawOff = 0f;
                            bestClear = candClear;
                            break;
                        }
                        if (candClear > bestClear + 0.30f)
                        {
                            bestClear = candClear;
                            bestPitch = p;
                            bestYawOff = 0f;
                        }
                    }
                }

                targetLift = Mathf.Max(0f, bestPitch - basePitch);
                targetYawOffset = bestYawOff;
                targetDist = bestClear;
            }

            if (dt > 0f)
            {
                _smartCamPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartCamPitchLiftDeg, targetLift, dt);
                _smartCamYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartCamYawOffsetDeg, targetYawOffset, dt);
                _smartCamDistance = float.IsNaN(_smartCamDistance)
                    ? targetDist
                    : CameraCollisionRules.SmoothDistance(_smartCamDistance, targetDist, dt);
            }
            else
            {
                _smartCamPitchLiftDeg = targetLift;
                _smartCamYawOffsetDeg = targetYawOffset;
                _smartCamDistance = targetDist;
            }

            float effPitch = Mathf.Clamp(basePitch + _smartCamPitchLiftDeg, 6f, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effLocal = Quaternion.Euler(0f, _smartCamYawOffsetDeg, 0f) * ComputeSurfaceFollowOffset(effPitch, baseDist);
            float effLen = effLocal.magnitude;
            Vector3 effWorld = pivotRot * effLocal;
            float liveClear = ProbeSurfaceObstacleDistance(pivotEye, effWorld, effLen, emergencyFloor);
            float finalDist = Mathf.Min(_smartCamDistance, liveClear);
            if (effLen > 0.05f && finalDist < effLen)
                effLocal *= (finalDist / effLen);

            Vector3 safeLocal = ApplyTerrainFloorClearance(pivotPos, pivotRot, effLocal, VaelMoraWorldBuilder.TerrainHeight);
            _surfaceCamIgnore[0] = _hero;
            _surfaceCamIgnore[1] = _valerius;
            _surfaceCamIgnore[2] = _aurelia;
            _smartOccluderFader.Update(pivotPos + pivotRot * safeLocal, pivotPos, pivotEye, _surfaceCamIgnore, dt <= 0f);
            return safeLocal;
        }

        private void SyncSurfaceCameraOffsetSafe(float dt)
        {
            float blend = CameraOrbitRules.DampingFactor(dt);
            _camYaw = Mathf.LerpAngle(_camYaw, _camTargetYaw, blend);
            _camPitch = Mathf.Lerp(_camPitch, _camTargetPitch, blend);
            _camDistance = Mathf.Lerp(_camDistance, _camTargetDistance, blend);

            if (_camPivot == null) return;
            _camPivot.rotation = Quaternion.Euler(0f, _camYaw, 0f);
            if (_vSurface == null || _serpCamS > 0.001f) return;
            var fol = _vSurfaceFollow != null ? _vSurfaceFollow : _vSurface.GetComponent<CinemachineFollow>();
            if (fol == null) return;
            fol.FollowOffset = ResolveSafeSurfaceFollowOffset(_camPivot.position, _camPivot.rotation, CurrentSurfaceFollowOffset(), dt);
        }

        private void SnapSurfaceCameraToHero(bool arrivalFraming = false)
        {
            if (_hero == null || _camPivot == null) return;
            ResetSerpentCameraImmediate();
            _camTargetYaw = _camYaw;
            float pitch = arrivalFraming ? ArrivalCutscenePitchDegrees : DefaultSurfacePitchDegrees;
            float dist = arrivalFraming ? ArrivalCutsceneDistanceMeters : DefaultSurfaceDistanceMeters;
            _camTargetPitch = _camPitch = CameraOrbitRules.ClampPitch(pitch);
            _camTargetDistance = _camDistance = Mathf.Clamp(dist, MinSurfaceCamDistance, MaxSurfaceCamDistance);

            _camPivot.position = _hero.position;
            _camPivot.rotation = Quaternion.Euler(0f, _camYaw, 0f);
            Vector3 safeOffset = ResolveSafeSurfaceFollowOffset(_camPivot.position, _camPivot.rotation, CurrentSurfaceFollowOffset());
            Vector3 camPos = _camPivot.position + _camPivot.rotation * safeOffset;
            Vector3 lookPoint = _camPivot.position + Vector3.up * 1.4f;
            Vector3 lookDir = lookPoint - camPos;
            Quaternion camRot = lookDir.sqrMagnitude > 1e-5f
                ? Quaternion.LookRotation(lookDir.normalized, Vector3.up)
                : Quaternion.Euler(pitch, _camYaw, 0f);

            if (_vSurface != null)
            {
                var fol = _vSurfaceFollow != null ? _vSurfaceFollow : _vSurface.GetComponent<CinemachineFollow>();
                if (fol != null) fol.FollowOffset = safeOffset;
                _vSurface.ForceCameraPosition(camPos, camRot);
                _vSurface.CancelDamping(true);
                _vSurface.PreviousStateIsValid = false;
            }
            if (_cam != null && Mode != VmMode.Abyss)
            {
                _cam.transform.SetPositionAndRotation(camPos, camRot);
            }
            if (Application.isPlaying && _brain != null && _brain.enabled && Mode != VmMode.Abyss)
            {
                var prevBlend = _brain.DefaultBlend;
                _brain.DefaultBlend = new CinemachineBlendDefinition(CinemachineBlendDefinition.Styles.EaseInOut, 0f);
                _brain.ManualUpdate();
                _brain.DefaultBlend = prevBlend;
            }
        }

        private float _vmCamAutoFollowGrace;

        private void UpdateSurfaceCamera(float dt, bool menuOpen)
        {
            if (_camPivot == null || _hero == null) return;

            bool manualOrbit = false;
            if (!menuOpen)
            {
                // Rotação Q/E (suave ao segurar) + Analógico direito X
                if (GameInputBindings.IsHeld(GameInputAction.CameraLeft)) { _camTargetYaw -= 115f * dt; manualOrbit = true; }
                if (GameInputBindings.IsHeld(GameInputAction.CameraRight)) { _camTargetYaw += 115f * dt; manualOrbit = true; }
                Vector2 rStick = DesktopInputRouter.GetRightStickVector();
                if (Mathf.Abs(rStick.x) > 0.05f) { _camTargetYaw += rStick.x * 125f * dt; manualOrbit = true; }

                // Órbita livre 360° com botão direito arrastando, botão do meio ou Ctrl + mouse (mesmo sistema de Khar-Dûn)
                Vector2 orbit = CameraOrbitInput.Poll().OrbitDelta;
                if (orbit.sqrMagnitude > 0f)
                {
                    _camTargetYaw = CameraOrbitRules.ApplyYaw(_camTargetYaw, orbit.x);
                    _camTargetPitch = CameraOrbitRules.ApplyPitch(_camTargetPitch, orbit.y);
                    manualOrbit = true;
                }

                // Câmera Fluida Automática ↔ Câmera Livre (alternável pelo ícone de câmera no HUD)
                Vector3 heroFwd = _hero.forward;
                heroFwd.y = 0f;
                Vector3 moveFlat = new Vector3(_heroVel.x, 0f, _heroVel.z);
                bool heroMoving = moveFlat.sqrMagnitude > 0.25f;
                bool inCombat = (_lockedTarget != null && _lockedTarget.Alive) || _lockedBossKind != VmBossTargetKind.None;
                CameraAutoFollowRules.StepFluidFollow(
                    GameSettingsManager.CameraMode,
                    dt,
                    manualOrbit,
                    heroMoving,
                    inCombat,
                    heroFwd,
                    moveFlat,
                    ref _vmCamAutoFollowGrace,
                    ref _camTargetYaw,
                    ref _camTargetPitch,
                    CameraAutoFollowRules.IdealPitchDegrees);

                // Zoom livre (scroll do mouse + analógico direito Y: 1,6 m .. 85 m)
                if (!UIInputBlocker.IsWorldPointerBlocked)
                {
                    float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
                    if (Mathf.Abs(zoomDelta) > 0.001f)
                        _camTargetDistance = _camDistance = CameraOrbitRules.ApplyZoom(_camDistance, zoomDelta, MinSurfaceCamDistance, MaxSurfaceCamDistance);
                }
            }
            else
            {
                CameraOrbitInput.Poll();
            }

            _camPivot.position = Vector3.Lerp(_camPivot.position, _hero.position, 1f - Mathf.Exp(-14f * dt));
            SyncSurfaceCameraOffsetSafe(dt);
        }

        // ================================================================ ganchos de teste (PlayMode smoke) — não usados pelo jogo
        /// <summary>Quando definido, substitui o direcional (testes automatizados).</summary>
        public Vector2? DebugMove;
        public void DebugSkipDialogue() { for (int i = 0; i < 64 && Mode == VmMode.Dialogue; i++) NextDialogueLine(); }
        public void DebugTeleport(Vector3 feet)
        {
            _hero.position = feet + Vector3.up * _heroFoot; PlaceOnGround(_hero, _heroFoot);
            _heroVel = Vector3.zero; _vy = 0f; ClearClickMove();
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f, visible: Mode != VmMode.Abyss && Mode != VmMode.DiveTransition);
            _cavernAtmoBlend = -1f;
            UpdateDynamicSurfaceCavernAtmosphere(0f);
            SnapSurfaceCameraToHero();
        }
        public void DebugDive() => TryDive();

        private const float FlightMaxStepUpMeters = 4.5f;

        private bool IsHeroMountActive =>
            Mode == VmMode.Surface
            && Session != null
            && Session.IsMounted
            && Session.ActiveMountSpeedMetersPerSec > 0.01f;

        private bool IsHeroMountFlying =>
            IsHeroMountActive && Session.ActiveMountMode == MountTravelMode.Flight;

        private static bool WouldEscapeOpenHorizonPerimeter(Vector3 from, Vector3 to)
        {
            const float min = VaelMoraLayout.OuterWorldMinWalkable + HeroRadius;
            const float max = VaelMoraLayout.OuterWorldMaxWalkable - HeroRadius;
            if (to.x < min && to.x < from.x) return true;
            if (to.x > max && to.x > from.x) return true;
            if (to.z < min && to.z < from.z) return true;
            if (to.z > max && to.z > from.z) return true;
            return false;
        }

        private void SyncMountAvailabilityForMode()
        {
            if (_mountRig == null) return;
            bool disallow = Mode == VmMode.Abyss || Mode == VmMode.DiveTransition || Mode == VmMode.Arena || Mode == VmMode.Dead;
            if (disallow)
            {
                if (_mountRig.IsMounted || (Session != null && Session.IsMounted))
                    _mountRig.ForceDismount();
                if (_mountRig.enabled)
                    _mountRig.enabled = false;
            }
            else if (Mode == VmMode.Surface && !_mountRig.enabled)
            {
                _mountRig.enabled = true;
            }
        }

        // ================================================================ loop
        private void Update()
        {
            if (!Initialized) return;
            float rawDt = Mathf.Min(Time.deltaTime, 0.05f);
            if (_arenaAtmo && (Mode == VmMode.Surface || Mode == VmMode.Abyss))
            {
                SetArenaAtmosphere(false); // saiu da arena
                _cavernAtmoBlend = -1f;
            }

            PollUnifiedShortcutsAndMenuGate();
            TickHeroUnitSkillCooldowns(rawDt);

            var pauseKb = Keyboard.current;
            if (!IsVaelMoraMenuOpen && !UIInputBlocker.IsModalOpen && !BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying
                && Mode != VmMode.Dialogue && Mode != VmMode.Tribunal && Mode != VmMode.Dead
                && pauseKb != null && GameInputBindings.KeyWasPressed(pauseKb, TacticalPauseKey))
            {
                TacticalPaused = !TacticalPaused;
                _hud?.SetPause(TacticalPaused, TacticalPaused ? LocalizationCatalog.T("PAUSA TÁTICA", "TACTICAL PAUSE", Lang) : "");
            }

            float dt = TacticalPaused ? 0f : rawDt;
            if (BossVideoBlocking || CutsceneVideoOverlayController.AnyPlaying) return; // vídeo de boss ou cutscene de história em tela cheia: jogo congelado até concluir

            SyncMountAvailabilityForMode();

            switch (Mode)
            {
                case VmMode.Surface:
                    if (_globHud != null && _globHud.Visible) _globHud.Show(false);
                    TickSurface(dt);
                    break;
                case VmMode.Dialogue: HideAllVaelMoraBossHuds(); TickDialogue(rawDt); UpdatePetCompanion(rawDt, visible: true); break;
                case VmMode.Tribunal: HideAllVaelMoraBossHuds(); TickTribunal(rawDt); UpdatePetCompanion(rawDt, visible: true); break;
                case VmMode.DiveTransition: HideAllVaelMoraBossHuds(); TickDiveTransition(rawDt); _petController?.SetVisible(false); break;
                case VmMode.Abyss: HideOtherBossHuds("glob"); TickAbyss(dt); _petController?.SetVisible(false); break;
                case VmMode.Dead: HideAllVaelMoraBossHuds(); TickDead(rawDt); UpdatePetCompanion(0f, visible: true); break;
                case VmMode.Arena: HideOtherBossHuds("vael"); TickSurface(dt); break;
            }
            UpdateDynamicSurfaceCavernAtmosphere(rawDt);
            ApplyAmuletEffects();
            TickVaelMoraCosmicTimeAndSurvival(dt);
            TickBanter(dt);
            SyncVaelMoraBgmTrack();
            UpdateHudStatus();
            TickUnifiedGroundHud();
            if (Mode != VmMode.Surface && Mode != VmMode.Arena)
            {
                UpdateWorldInteractPrompt(rawDt);
                UpdateSurfaceCombatOverlayUi(rawDt);
            }
        }

        // ================================================================ superfície
        private void TickSurface(float dt)
        {
            if (dt <= 0f) return;
            var kb = Keyboard.current;
            bool menuOpen = IsVaelMoraMenuOpen;
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked || menuOpen;

            Vector3 pos = _hero.position - Vector3.up * _heroFoot;
            UpdateSurfaceHoverAndCursor();
            HandleSurfaceCombatPointer(pos, menuOpen);

            Vector2 mv = DebugMove ?? (keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector());
            bool movingWithKeys = mv.sqrMagnitude > 0.01f;
            if (movingWithKeys) ClearClickMove(); // WASD cancela clique-para-andar

            TickVaelAutoAttackToggle(dt, pos, movingWithKeys, keysBlocked); // t812u
            Vector3 autoWish = (Mode == VmMode.Surface || Mode == VmMode.Arena)
                ? TickSurfaceAutoEngage(dt, pos, movingWithKeys, keysBlocked)
                : Vector3.zero;

            Vector3 wish;
            if (movingWithKeys)
            {
                var fwd = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.forward;
                var right = Quaternion.Euler(0f, _camYaw, 0f) * Vector3.right;
                wish = (fwd * mv.y + right * mv.x);
                if (wish.sqrMagnitude > 1f) wish.Normalize();
            }
            else if (autoWish.sqrMagnitude > 0.01f)
            {
                ClearClickMove();
                wish = autoWish;
            }
            else if (_clickMoveGoal.HasValue)
            {
                wish = ComputeClickMoveWish(pos);
            }
            else
            {
                ClearMapWalkPath();
                wish = Vector3.zero;
            }

            bool isMounted = IsHeroMountActive;
            bool isMountFlying = IsHeroMountFlying;
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld() && wish.sqrMagnitude > 0.01f;
            _dodgeCd -= dt; _dodgeT -= dt; _invulnT -= dt;
            if (!isMounted && !keysBlocked && GameInputBindings.WasPressed(GameInputAction.SprintDodge) && _dodgeCd <= 0f && wish.sqrMagnitude > 0.01f && !SerpentDodgeLocked)
            {
                if (IsVmHeroCastingActive) CancelVmActiveCast("dodge");
                NotifySerpentDodge();
                _dodgeT = 0.3f; _dodgeCd = 0.8f * SerpentDodgeCooldownScale; _invulnT = 0.35f; _heroAnim?.TriggerDodge();
                if (Mode == VmMode.Arena) NotifyVaelDash(_hero.position, wish);
            }
            float baseSpeed = (_dodgeT > 0f && !isMounted)
                ? 14f
                : (isMounted
                    ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(
                        isCrouching: false,
                        isWalking: false,
                        isSprinting: sprint,
                        waterMult: 1f,
                        speedStatMult: 1f,
                        mountSpeedOverrideMetersPerSec: Session.ActiveMountSpeedMetersPerSec)
                    : (sprint ? SprintSpeed : WalkSpeed));
            float speed = baseSpeed * (Mode == VmMode.Arena ? VaelMoveScale : 1f);
            if (_heroUnit?.Statuses != null && _heroUnit.Statuses.Count > 0)
                speed *= MapStatusRules.MoveSpeedMultiplier(_heroUnit.Statuses);
            if (IsVmHeroCastingActive)
                speed *= ResolveVmCastMoveSpeedMultiplier();
            if (RootSnared) speed = 0f;
            var target = wish * speed;
            float accelRate = wish.sqrMagnitude > 0.01f ? 14f : 18f;
            _heroVel = Vector3.Lerp(_heroVel, target, 1f - Mathf.Exp(-accelRate * dt));
            if (wish.sqrMagnitude <= 0.01f && _heroVel.sqrMagnitude < 0.02f) _heroVel = Vector3.zero;
            var delta = _heroVel * dt;
            if (delta.sqrMagnitude > 1e-6f)
            {
                Vector3 slidDelta = isMountFlying
                    ? delta
                    : SlideVaelMoraStepAroundSolidBodies(_hero, pos, delta, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius);
                if (TryMove(pos, slidDelta, out Vector3 np)) pos = np;
                else if (slidDelta != delta && TryMove(pos, delta, out np)) pos = np;
                else
                {
                    if (!isMountFlying)
                    {
                        float curGy = ProbeGround(pos, out bool curFound);
                        bool trappedInSolid = curFound && CharacterCollisionSweep.IsBlockedAt(pos, curGy, HeroRadius, 1.7f, 0.75f, RefreshActorIgnoreScratch());
                        if (!curFound || trappedInSolid)
                        {
                            HeroRuntimeSpawnAndLocomotion.WalkableQuery vmRecover = (Vector3 cand, out float cGy) =>
                            {
                                cGy = ProbeGround(cand + Vector3.up * 2.0f, out bool ok);
                                if (!ok || cGy < VaelMoraWorldBuilder.RavineY + 8f) return false;
                                if (Mathf.Abs(cGy - pos.y) > 2.4f) return false;
                                if (IsHeroInAcid(new Vector3(cand.x, cGy, cand.z))) return false;
                                return !CharacterCollisionSweep.IsBlockedAt(cand, cGy, HeroRadius, 1.7f, 0.75f, RefreshActorIgnoreScratch());
                            };
                            if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(pos, vmRecover, out Vector3 recPos, out float recGy, 6.0f))
                            {
                                pos = new Vector3(recPos.x, recGy, recPos.z);
                            }
                        }
                    }
                    _heroVel = Vector3.zero; ClearClickMove();
                }
                if (wish.sqrMagnitude > 0.01f) _hero.rotation = Quaternion.Slerp(_hero.rotation, Quaternion.LookRotation(wish), 1f - Mathf.Exp(-14f * dt));
            }
            // gravidade / chão / pulo com Espaço (padrão global)
            bool found;
            float gy = isMountFlying ? SampleFlightGroundY(pos, out found) : ProbeGround(pos, out found);
            bool grounded = found && pos.y - gy <= 0.45f && _vy <= 0f;
            if (!isMounted && grounded && !keysBlocked && !RootSnared && DesktopInputRouter.WasJumpPressed())
            {
                _vy = 8.4f;
                pos.y += _vy * dt;
                _heroAnim?.TriggerJump(_heroVel.magnitude > 1.5f);
            }
            else if (grounded)
            {
                pos.y = Mathf.Lerp(pos.y, gy, 1f - Mathf.Exp(-25f * dt));
                _vy = 0f;
            }
            else
            {
                _vy -= 24f * dt;
                pos.y += _vy * dt;
                if (found && pos.y < gy) { pos.y = gy; _vy = 0f; }
            }
            _hero.position = pos + Vector3.up * _heroFoot;
            if (!isMounted)
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_heroAnim, _heroVel, pos.y, dt, sprint, SprintSpeed);

            UpdateSurfaceCamera(dt, menuOpen);

            // hazards
            if (pos.y < VaelMoraWorldBuilder.RavineY + 8f)
            {
                if (InvulnerabilityGuard.IsInvulnerable)
                {
                    RecoverHeroFromRavineWhileInvulnerable();
                    return;
                }
                Die(VaelMoraDialogueCatalog.UiText("vaelmora.ui.fall_death", Lang));
                return;
            }
            if (!isMountFlying && IsHeroInAcid(pos))
            {
                var r = Progress.EvaluateAcidContact(true);
                if (r == AcidContactResult.MorteInstantanea && !InvulnerabilityGuard.IsInvulnerable)
                {
                    _audio.Play(_audio.AcidHiss);
                    Die(VaelMoraDialogueCatalog.UiText("vaelmora.ui.acid_death", Lang));
                    return;
                }
            }

            TickCompanionsSurface(dt);
            TickTemple(dt, pos);
            if (Mode == VmMode.Surface && SerpentFight != null && !SerpentFight.IsResolved
                && SerpentFight.Phase == GuardianPhase.Combate
                && World != null && World.SerpentRoot != null)
            {
                float distToCovil = Vector3.Distance(Flat(pos), Flat(VaelMoraVisuals.W(VaelMoraLayout.SerpentAltar)));
                if (distToCovil <= 62f)
                {
                    if (BossBuffWarningModalOverlay.IsAnyOpen) return;
                    if (!BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying
                        && BossBuffWarningModalOverlay.TryShowForBoss(
                            Session,
                            "vm_boss_serpent",
                            fallbackDisplayName: LocalizationCatalog.T("Serpente Cósmica", "Cosmic Serpent", Lang),
                            fallbackLevel: VaelMoraCombatRules.SerpentLevel,
                            isFinalBoss: false,
                            unitId: _heroUnit?.UnitId,
                            isBossDefeated: false))
                        return;
                }
            }
            TickGuardiansSurface(dt, pos);
            TickSurfaceCombat(dt, pos);
            EnforceVaelMoraCharacterBodySeparation();
            UpdateTargetHeaderHud(pos);
            UpdateSurfaceCombatOverlayUi(dt);
            if (Mode == VmMode.Arena) TickArena(dt, pos);
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null)
            {
                lootMgr.TickSobAutoMagnet(pos, _hero, Session, msg => _hud?.Toast(msg, 2.8f));
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (!menuOpen && !UIInputBlocker.IsWorldPointerBlocked && mouse != null && mouse.leftButton.wasPressedThisFrame)
                    lootMgr.TryHandleMouseClick(_cam != null ? _cam : Camera.main, mouse.position.ReadValue(), pos, _hero, Session, msg => _hud?.Toast(msg, 2.8f));
            }
            UpdateInteractFocus(pos);
            TickVaelMoraCheckpointProximity(pos);
            UpdateWorldInteractPrompt(dt);
            if (!UIInputBlocker.AreConfirmKeysBlocked && !menuOpen)
            {
                if (GameInputBindings.WasPressed(GameInputAction.Interact))
                {
                    if (_focusLootDrop != null) TryCollectFocusedVaelMoraLoot();
                    else if (_focus != null) HandleInteract(_focus);
                    else if (_nearestShrine != null) _habitatDirector?.TryReadShrine(_nearestShrine, out _);
                }
                if (_focus != null && _focus.Kind == VmInteractKind.AcidPocket) HandleHoldPurify(_focus, dt);
            }
            if (!keysBlocked)
            {
                if (GameInputBindings.WasPressed(GameInputAction.Potion)) DrinkPotion();
                if (kb != null && GameInputBindings.KeyWasPressed(kb, TimeShiftKey)) { if (Mode == VmMode.Arena) ArenaRingSlow(); else RequestTimeShift(); }
            }

            var zone = VaelMoraLayout.ZoneAt(new VmVec2(pos.x, pos.z), Progress.EastBridgeShortcutOpen);
            string zl = ZoneLabel(zone);
            if (zl != _lastZoneLabel) { _lastZoneLabel = zl; _hud.SetZone(zl); }
            _bannerZone = zone; _heroMovingForBanter = _heroVel.sqrMagnitude > 0.5f;
            _acidImmuneContact = Progress.HasAcidImmunity && IsHeroInAcid(pos);
            TickVaelMoraWaterRipples(dt, pos);
            if (Mode == VmMode.Surface && Application.isPlaying)
            {
                TryTriggerGateArrivalDialogue(pos);
                TryTriggerSerpentArrivalIntro(pos);
            }
            _hud.SetObjective(CurrentObjective());
        }

        private void TryTriggerGateArrivalDialogue(Vector3 heroFeet)
        {
            if (Progress == null || Progress.GateArrivalDialogueSeen || Progress.GateOpened || Progress.KeysOwned >= 3) return;
            if (Mode == VmMode.Dialogue || BossVideoBlocking || CutsceneVideoOverlayController.AnyPlaying || _aureliaEncounterInProgress) return;
            float dist = VmVec2.Distance(new VmVec2(heroFeet.x, heroFeet.z), VaelMoraLayout.Center);
            if (dist > 15.5f) return;
            TriggerGateArrivalDialogue();
        }

        private void TriggerGateArrivalDialogue()
        {
            if (Progress == null || Progress.GateArrivalDialogueSeen) return;
            Progress.GateArrivalDialogueSeen = true;
            SaveVaelMoraProgressToSession();
            _heroVel = Vector3.zero;
            ClearClickMove();
            PlayScene(VaelMoraDialogueCatalog.CenaChegadaPortao, false, () =>
            {
                RefreshWorldFromProgress();
                _hud?.SetObjective(CurrentObjective());
                _hud?.Banner(Ui("vaelmora.ui.gate_bosses_marked"), 4.2f);
            });
        }

        public const string SerpentIntroVideoSeenId = "video_serpent_intro_seen";

        /// <summary>Retorna true quando o herói acaba de entrar na Grande Caverna da Serpente e o vídeo de apresentação ainda não foi exibido.</summary>
        public bool ShouldTriggerSerpentArrivalVideo(Vector3 heroFeet)
        {
            if (Mode != VmMode.Surface || SerpentFight == null || SerpentFight.IsResolved) return false;
            if (Progress == null || Progress.SeenDialogueIds.Contains(SerpentIntroVideoSeenId)) return false;
            if (BossVideoBlocking || CutsceneVideoOverlayController.AnyPlaying) return false;
            return VaelMoraLayout.IsInsideSerpentSanctuary(new VmVec2(heroFeet.x, heroFeet.z), extraMargin: -1f);
        }

        /// <summary>Dispara Video_Serpent_Intro.mp4 imediatamente ao entrar na Grande Caverna da Serpente (nunca espera o combate começar).</summary>
        public bool TryTriggerSerpentArrivalIntro(Vector3 heroFeet)
        {
            if (!ShouldTriggerSerpentArrivalVideo(heroFeet)) return false;
            Progress.SeenDialogueIds.Add(SerpentIntroVideoSeenId);
            SaveVaelMoraProgressToSession();
            _heroVel = Vector3.zero;
            ClearClickMove();
            HideAllVaelMoraBossHuds();

            // Orienta o herói e a câmera rumo ao Altar/Trono da Serpente para o crossfade cinematográfico de saída do vídeo
            var toSerp = Flat(VaelMoraVisuals.W(VaelMoraLayout.SerpentBodyBase) - heroFeet);
            if (toSerp.sqrMagnitude > 0.25f)
            {
                if (_hero != null) _hero.rotation = Quaternion.LookRotation(toSerp.normalized, Vector3.up);
                _camYaw = Mathf.Atan2(toSerp.x, toSerp.z) * Mathf.Rad2Deg;
            }
            if (World != null && World.SerpentRoot != null)
            {
                var rig = World.SerpentRoot.GetComponent<VaelMoraSerpentRig>();
                rig?.ResetAllToRest();
            }

            if (BossVideoHook.Exists(BossVideoHook.SerpentIntro) || !Application.isPlaying)
            {
                PlayBossVideo(
                    BossVideoHook.SerpentIntro,
                    LocalizationCatalog.T("SERPENTE CÓSMICA", "COSMIC SERPENT", Lang),
                    onCrossfade: () => { if (_hero != null) SnapSurfaceCameraToHero(); },
                    onDone: () =>
                    {
                        _hud?.Banner(LocalizationCatalog.T("CAVERNA DA SERPENTE CÓSMICA", "COSMIC SERPENT CAVERN", Lang), 3.0f);
                        if (Application.isPlaying && SerpentFight != null && !SerpentFight.IsResolved
                            && !BossVideoBlocking && !CutsceneVideoOverlayController.AnyPlaying && !BossBuffWarningModalOverlay.IsAnyOpen)
                        {
                            BossBuffWarningModalOverlay.TryShowForBoss(
                                Session,
                                "vm_boss_serpent",
                                fallbackDisplayName: LocalizationCatalog.T("Serpente Cósmica", "Cosmic Serpent", Lang),
                                fallbackLevel: VaelMoraCombatRules.SerpentLevel,
                                isFinalBoss: false,
                                unitId: _heroUnit?.UnitId,
                                isBossDefeated: false);
                        }
                    });
            }
            return true;
        }

        private VaelMoraZone _bannerZone; private bool _heroMovingForBanter, _acidImmuneContact;
        private readonly WaterSurfaceRippleTracker _riverRipples = new WaterSurfaceRippleTracker();
        private readonly WaterSurfaceRippleTracker _cavernWaterRipples = new WaterSurfaceRippleTracker();
        private Renderer _acidRiverRenderer;
        private Material _serpentCavernWaterMat;

        private void TickVaelMoraWaterRipples(float dt, Vector3 heroFeetPos)
        {
            if (_acidRiverRenderer == null && World != null && World.SurfaceRoot != null)
            {
                var surf = VaelMoraMapDresser.FindDeep(World.SurfaceRoot, "Acid_River_Surface");
                if (surf != null) _acidRiverRenderer = surf.GetComponent<Renderer>();
            }
            if (_acidRiverRenderer != null && _acidRiverRenderer.sharedMaterial != null)
            {
                bool inRiver = IsHeroInAcid(heroFeetPos);
                _riverRipples.TickAndPush(dt, _acidRiverRenderer.sharedMaterial, heroFeetPos, inRiver, VaelMoraWorldBuilder.AcidSurfaceY);
            }

            if (_serpentCavernWaterMat == null && World != null && World.SurfaceRoot != null)
            {
                var pool0 = VaelMoraMapDresser.FindDeep(World.SurfaceRoot, "CavernWaterPool_0");
                var mr = pool0 != null ? pool0.GetComponent<MeshRenderer>() : null;
                if (mr != null) _serpentCavernWaterMat = mr.sharedMaterial;
            }
            if (_serpentCavernWaterMat != null)
            {
                bool inCavernWater = VaelMoraWorldBuilder.IsPointInSerpentCavernWater(heroFeetPos, out float cavernSurfY);
                _cavernWaterRipples.TickAndPush(dt, _serpentCavernWaterMat, heroFeetPos, inCavernWater, cavernSurfY);
            }
        }

        /// <summary>Ácido físico: pé abaixo da superfície do rio sobre água ácida do layout, ou no fosso do Templo no Presente.</summary>
        public bool IsHeroInAcid(Vector3 feet)
        {
            var p = new VmVec2(feet.x, feet.z);
            if (feet.y < VaelMoraWorldBuilder.AcidSurfaceY + 0.15f && VaelMoraLayout.IsAcidWater(p, Progress.EastBridgeShortcutOpen)) return true;
            if (!Temple.IsPast && !Temple.Solved && VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) < VaelMoraWorldBuilder.TemplePitOuterRadius
                && VmVec2.Distance(p, VaelMoraLayout.TempleHallCenter) > VaelMoraWorldBuilder.TempleIslandRadius && feet.y < VaelMoraWorldBuilder.TemplePitFloorY + 0.6f)
                return true;
            return false;
        }

        private readonly RaycastHit[] _hits = new RaycastHit[16];

        /// <summary>Altura do chão (colisores sólidos, ignora personagens e triggers).</summary>
        public float ProbeGround(Vector3 feet, out bool found)
        {
            var ignore = RefreshActorIgnoreScratch();
            int n = Physics.RaycastNonAlloc(feet + Vector3.up * 1.2f, Vector3.down, _hits, 80f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity; found = false;
            for (int i = 0; i < n; i++)
            {
                if (CharacterCollisionSweep.ShouldIgnore(_hits[i].transform, ignore)) continue;
                if (_hits[i].normal.y < 0.45f) continue;
                float y = _hits[i].point.y;
                if (y > feet.y + 1.2f) continue;
                if (y > best) { best = y; found = true; }
            }
            return found ? best : feet.y;
        }

        private float SampleFlightGroundY(Vector3 feet, out bool found)
        {
            float gy = ProbeGround(feet + Vector3.up * FlightMaxStepUpMeters, out found);
            if (found && gy > feet.y + FlightMaxStepUpMeters)
                gy = ProbeGround(feet, out found);
            if (Progress != null && VaelMoraLayout.IsAcidWater(new VmVec2(feet.x, feet.z), Progress.EastBridgeShortcutOpen))
            {
                float waterFloorY = VaelMoraWorldBuilder.AcidSurfaceY + 0.15f;
                if (!found || gy < waterFloorY) { gy = waterFloorY; found = true; }
            }
            return gy;
        }

        private bool TryMoveCandidate(Vector3 feet, Vector3 d, out Vector3 result)
        {
            result = feet;
            if (d.sqrMagnitude < 1e-8f || float.IsNaN(d.x) || float.IsNaN(d.z) || float.IsInfinity(d.x) || float.IsInfinity(d.z))
                return false;
            var p = feet + d;
            bool flying = IsHeroMountFlying;
            if (Mode == VmMode.Surface && IsHeroMountActive && WouldEscapeOpenHorizonPerimeter(feet, p))
                return false;
            float maxStepUp = flying ? FlightMaxStepUpMeters : 0.75f;
            bool found;
            float gy = flying ? SampleFlightGroundY(p, out found) : ProbeGround(p, out found);
            if (found && gy - feet.y > maxStepUp) return false; // degrau alto demais / parede
            float checkBaseY = found ? (gy > p.y ? gy : (p.y - gy <= maxStepUp ? gy : p.y)) : p.y;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    feet, p, checkBaseY, HeroRadius, 1.7f, maxStepUp, RefreshActorIgnoreScratch()))
                return false;
            if (found && gy > p.y) p.y = gy;
            result = p;
            return true;
        }

        private bool TryMove(Vector3 feet, Vector3 delta, out Vector3 result)
        {
            result = feet;
            if (TryMoveCandidate(feet, delta, out result)) return true;
            if (Mathf.Abs(delta.x) > 1e-4f && TryMoveCandidate(feet, new Vector3(delta.x, 0f, 0f), out result)) return true;
            if (Mathf.Abs(delta.z) > 1e-4f && TryMoveCandidate(feet, new Vector3(0f, 0f, delta.z), out result)) return true;

            float mag = Mathf.Sqrt(delta.x * delta.x + delta.z * delta.z);
            if (mag > 1e-4f)
            {
                float inv = 1f / mag;
                float nx = delta.x * inv;
                float nz = delta.z * inv;
                for (int i = 0; i < MoveSlideAnglesDeg.Length; i++)
                {
                    float rad = MoveSlideAnglesDeg[i] * Mathf.Deg2Rad;
                    float cos = Mathf.Cos(rad);
                    float sin = Mathf.Sin(rad);
                    float scale = Mathf.Max(0.45f, cos) * mag;
                    Vector3 rot = new Vector3((nx * cos - nz * sin) * scale, 0f, (nx * sin + nz * cos) * scale);
                    if (TryMoveCandidate(feet, rot, out result)) return true;
                }
            }
            return false;
        }

        private void PlaceOnGround(Transform t, float foot)
        {
            var feet = t.position - Vector3.up * foot;
            feet.y += 3f;
            float gy = ProbeGround(feet, out bool f);
            if (f) t.position = new Vector3(t.position.x, gy + foot, t.position.z);
        }

        private void TickCompanionsSurface(float dt)
        {
            var ai = ActivePartnerAiSettings;
            float keepDist = ai != null ? PlanetDiscover.Core.Story.PartnerAiRules.KeepDistanceMeters(ai.KeepDistance) : 2.2f;
            float back = -Mathf.Max(1.8f, keepDist);
            float side = Mathf.Max(1.8f, keepDist * 0.9f);

            if (IsAureliaActiveInParty && _aurelia != null && _aurelia.gameObject.activeInHierarchy)
            {
                SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: false);
                if (IsVaelMoraAllyAlive(AureliaUnit, _aurAnim))
                    FollowSurface(_aurelia, _aurAnim, _aurFoot, -side, back, dt, _aureliaOverride);
            }
            else if (!IsAureliaRecruited && _aurelia != null && _aurelia.gameObject.activeInHierarchy)
            {
                // Mantém Aurelia aguardando em vigília antes da Ponte Sul até o jogador encontrá-la!
                var aurFeet = _aurelia.position - Vector3.up * _aurFoot;
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(_aurAnim, Vector3.zero, aurFeet.y, dt, false, SprintSpeed);
                if (_hero != null && !_aureliaEncounterInProgress && Mode == VmMode.Surface)
                {
                    var toHero = Flat(_hero.position - _aurelia.position);
                    float dist = toHero.magnitude;
                    if (dist < 14f && dist > 0.05f)
                        _aurelia.rotation = Quaternion.Slerp(_aurelia.rotation, Quaternion.LookRotation(toHero / dist), 1f - Mathf.Exp(-6f * dt));
                    if (dist <= 5.0f)
                        TriggerAureliaEncounter();
                }
            }
            if (IsValeriusActiveInParty && _valerius != null && _valerius.gameObject.activeInHierarchy)
            {
                SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: false);
                if (IsVaelMoraAllyAlive(ValeriusUnit, _valAnim))
                    FollowSurface(_valerius, _valAnim, _valFoot, side, back, dt, _valeriusOverride);
            }
            UpdatePetCompanion(dt, visible: true);
        }

        private Vector3? _aureliaOverride, _valeriusOverride;
        private float _valVy, _aurVy;
        private int _heroDetourSide = 1, _valDetourSide = 1, _aurDetourSide = -1;

        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _vmBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(32);
        private readonly List<WorldBodyHandle> _vmHandleScratch = new List<WorldBodyHandle>(32);

        private void CollectVaelMoraSolidBodies(Transform excludeActor, Vector3 nearPos, List<PlanetDiscover.Core.Navigation.SolidBodyCircle> dst)
        {
            dst.Clear();
            if (_hero != null && _hero != excludeActor && _hero.gameObject.activeInHierarchy)
                dst.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_hero.position.x, _hero.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, true, 1.35f));
            if (_valerius != null && _valerius != excludeActor && _valerius.gameObject.activeInHierarchy)
                dst.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_valerius.position.x, _valerius.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius, true, 1.0f));
            if (_aurelia != null && _aurelia != excludeActor && _aurelia.gameObject.activeInHierarchy)
                dst.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(_aurelia.position.x, _aurelia.position.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, IsAureliaRecruited, IsAureliaRecruited ? 1.0f : 0f));

            const float maxMob2 = 12f * 12f;
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || m.T == excludeActor || !m.T.gameObject.activeInHierarchy) continue;
                Vector3 mp = m.T.position;
                float dx = mp.x - nearPos.x, dz = mp.z - nearPos.z;
                if (dx * dx + dz * dz > maxMob2) continue;
                dst.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(mp.x, mp.z, Mathf.Max(0.42f, m.Body), false, 0f));
            }
            if (World != null && World.CrystalGuardian != null && World.CrystalGuardian.gameObject.activeInHierarchy && (ArenaFight == null || !ArenaFight.Defeated))
            {
                Vector3 bp = World.CrystalGuardian.position;
                float dx = bp.x - nearPos.x, dz = bp.z - nearPos.z;
                if (dx * dx + dz * dz <= 14f * 14f)
                    dst.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(bp.x, bp.z, ArenaGuardianBodyRadius, false, 0f));
            }
        }

        private Vector3 SlideVaelMoraStepAroundSolidBodies(Transform mover, Vector3 feet, Vector3 delta, float moverRadius)
        {
            if (delta.sqrMagnitude < 1e-8f) return delta;
            CollectVaelMoraSolidBodies(mover, feet, _vmBodyScratch);
            if (_vmBodyScratch.Count == 0) return delta;
            Vector3 slid = WorldCharacterBodyConflictResolver.SlideStepAroundBodies(
                feet, feet + delta, moverRadius, _vmBodyScratch, out bool contacted);
            return contacted ? new Vector3(slid.x - feet.x, delta.y, slid.z - feet.z) : delta;
        }

        private void EnforceVaelMoraCharacterBodySeparation()
        {
            if (_hero == null || Mode == VmMode.Abyss || Mode == VmMode.DiveTransition || Mode == VmMode.Dead) return;
            _vmHandleScratch.Clear();

            int heroIdx = -1, valIdx = -1, aurIdx = -1;
            if (_hero.gameObject.activeInHierarchy)
            {
                heroIdx = _vmHandleScratch.Count;
                _vmHandleScratch.Add(new WorldBodyHandle(_hero, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, movable: !RootSnared, weight: 1.35f));
            }
            if (_valerius != null && _valerius.gameObject.activeInHierarchy && IsVaelMoraAllyAlive(ValeriusUnit, _valAnim))
            {
                valIdx = _vmHandleScratch.Count;
                _vmHandleScratch.Add(new WorldBodyHandle(_valerius, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius, movable: IsValeriusActiveInParty, weight: 1.0f));
            }
            if (_aurelia != null && _aurelia.gameObject.activeInHierarchy && (!IsAureliaRecruited || IsVaelMoraAllyAlive(AureliaUnit, _aurAnim)))
            {
                aurIdx = _vmHandleScratch.Count;
                _vmHandleScratch.Add(new WorldBodyHandle(_aurelia, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius, movable: IsAureliaActiveInParty, weight: 1.0f));
            }

            Vector3 hp = _hero.position;
            const float maxMob2 = 8f * 8f;
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                Vector3 mp = m.T.position;
                float dx = mp.x - hp.x, dz = mp.z - hp.z;
                if (dx * dx + dz * dz > maxMob2) continue;
                _vmHandleScratch.Add(new WorldBodyHandle(m.T, Mathf.Max(0.42f, m.Body), movable: false, weight: 0f));
            }

            if (_vmHandleScratch.Count < 2) return;

            WorldCharacterBodyConflictResolver.ResolveWorldOverlaps(
                _vmHandleScratch,
                canStep: (idx, from, to) =>
                {
                    float foot = idx == heroIdx ? _heroFoot : (idx == valIdx ? _valFoot : _aurFoot);
                    Vector3 fromFeet = from - Vector3.up * foot;
                    Vector3 toFeet = to - Vector3.up * foot;
                    if (IsHeroInAcid(toFeet)) return false;
                    return TryMove(fromFeet, toFeet - fromFeet, out _);
                },
                applyNewPos: (idx, newPos) =>
                {
                    float foot = idx == heroIdx ? _heroFoot : (idx == valIdx ? _valFoot : _aurFoot);
                    Vector3 feetPos = newPos - Vector3.up * foot;
                    float gy = ProbeGround(feetPos, out bool found);
                    float y = found ? gy : feetPos.y;
                    _vmHandleScratch[idx].Transform.position = new Vector3(newPos.x, y + foot, newPos.z);
                },
                maxPushPerFrame: 0.75f,
                iterations: 4);
        }

        private void FollowSurface(Transform c, HeroAnimationController anim, float foot, float side, float back, float dt, Vector3? overrideTarget)
        {
            if (c == null || (anim != null && anim.IsDead)) return;
            bool isVal = c == _valerius;
            float vy = isVal ? _valVy : _aurVy;

            var feet = c.position - Vector3.up * foot;
            var heroFeet = _hero.position - Vector3.up * _heroFoot;
            Vector3 goal = overrideTarget ?? (heroFeet + _hero.right * side + _hero.forward * back);

            var to = goal - feet; to.y = 0f;
            float dist = to.magnitude;
            Vector3 vel = Vector3.zero;

            if (dist > 30f)
            {
                float sgy = ProbeGround(goal + Vector3.up * 2.5f, out bool sf);
                if (sf && !IsHeroInAcid(new Vector3(goal.x, sgy, goal.z)))
                    feet = new Vector3(goal.x, sgy, goal.z);
                else
                {
                    float hgy = ProbeGround(heroFeet + Vector3.up * 2.5f, out bool hf);
                    feet = hf ? new Vector3(heroFeet.x, hgy, heroFeet.z) : heroFeet;
                }
                vy = 0f;
            }
            else
            {
                Vector3 desiredMove = Vector3.zero;
                if (dist > 0.6f)
                {
                    float sp = Mathf.Clamp(dist * 2.2f, 1.1f, SprintSpeed);
                    desiredMove = (to / dist) * Mathf.Min(dist, sp * dt);
                }

                // Separação física sólida + deslize tangencial para nunca sobrepor o herói, outro aliado nem monstros
                float selfR = isVal
                    ? PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius
                    : PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius;
                Vector3 fromHero = Flat(feet - heroFeet);
                float hd = fromHero.magnitude;
                float minHeroSep = PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius + selfR + 0.08f;
                if (hd > 1e-4f && hd < minHeroSep)
                    desiredMove += (fromHero / hd) * Mathf.Min(0.45f, (minHeroSep - hd) * 8f * dt + 0.02f);

                Transform other = isVal ? _aurelia : _valerius;
                if (other != null && other.gameObject.activeInHierarchy)
                {
                    Vector3 fromOther = Flat(feet - other.position);
                    float od = fromOther.magnitude;
                    float minAllySep = PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ArmoredCompanionBodyRadius
                                       + PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.CompanionBodyRadius + 0.06f;
                    if (od > 1e-4f && od < minAllySep)
                        desiredMove += (fromOther / od) * Mathf.Min(0.45f, (minAllySep - od) * 8f * dt + 0.02f);
                }

                if (desiredMove.sqrMagnitude > 1e-6f)
                {
                    desiredMove = SlideVaelMoraStepAroundSolidBodies(c, feet, desiredMove, selfR);
                    bool movedOk = false;
                    if (TryMove(feet, desiredMove, out var moved) && !IsHeroInAcid(moved))
                    {
                        float nextFloorY = ProbeGround(moved, out bool nextHasFloor);
                        bool cliffAhead = vy >= -0.5f && heroFeet.y >= feet.y - 1.5f
                                          && (!nextHasFloor || (feet.y - nextFloorY > 3.5f));
                        if (!cliffAhead)
                        {
                            vel = new Vector3(moved.x - feet.x, 0f, moved.z - feet.z) / Mathf.Max(dt, 1e-4f);
                            feet.x = moved.x;
                            feet.z = moved.z;
                            if (moved.y > feet.y)
                            {
                                feet.y = moved.y;
                                vy = 0f;
                            }
                            movedOk = true;
                        }
                    }
                    if (!movedOk && dist > 0.7f)
                    {
                        int sideHint = isVal ? _valDetourSide : _aurDetourSide;
                        Vector3 detDir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                            feet, goal, 2.0f, ref sideHint,
                            pt => IsHeroInAcid(pt) || VaelMoraLayout.IsChasm(new VmVec2(pt.x, pt.z)),
                            c, _hero);
                        if (isVal) _valDetourSide = sideHint; else _aurDetourSide = sideHint;
                        float stepMag = desiredMove.magnitude;
                        if (detDir.sqrMagnitude > 0.001f && TryMove(feet, detDir * stepMag, out var detMoved) && !IsHeroInAcid(detMoved))
                        {
                            float nextFloorY = ProbeGround(detMoved, out bool nextHasFloor);
                            bool cliffAhead = vy >= -0.5f && heroFeet.y >= feet.y - 1.5f
                                              && (!nextHasFloor || (feet.y - nextFloorY > 3.5f));
                            if (!cliffAhead)
                            {
                                vel = new Vector3(detMoved.x - feet.x, 0f, detMoved.z - feet.z) / Mathf.Max(dt, 1e-4f);
                                feet.x = detMoved.x;
                                feet.z = detMoved.z;
                                if (detMoved.y > feet.y) { feet.y = detMoved.y; vy = 0f; }
                                movedOk = true;
                            }
                        }
                    }
                    if (!movedOk && dist > 14f)
                    {
                        float sgy = ProbeGround(goal + Vector3.up * 2.5f, out bool sf);
                        if (sf && !IsHeroInAcid(new Vector3(goal.x, sgy, goal.z)))
                        {
                            feet = new Vector3(goal.x, sgy, goal.z);
                            vy = 0f;
                        }
                    }
                }

                // Gravidade real (24 m/s²) e pouso sólido no chão (idêntico ao herói; nunca flutua nem teleporta)
                float groundY = ProbeGround(feet, out bool hasGround);
                if (hasGround && feet.y - groundY <= 0.45f && vy <= 0f)
                {
                    feet.y = Mathf.Lerp(feet.y, groundY, 1f - Mathf.Exp(-25f * dt));
                    vy = 0f;
                }
                else
                {
                    vy -= 24f * dt;
                    feet.y += vy * dt;
                    if (hasGround && feet.y <= groundY)
                    {
                        feet.y = groundY;
                        vy = 0f;
                    }
                }

                // Queda no abismo/ácido: recupera o aliado em piso sólido seguro próximo ao herói
                if (feet.y < VaelMoraWorldBuilder.RavineY + 8f)
                {
                    float hgy = ProbeGround(heroFeet + Vector3.up * 2.0f, out bool hf);
                    feet = hf ? new Vector3(heroFeet.x, hgy, heroFeet.z) : heroFeet;
                    vy = 0f;
                }

                Vector3 face = vel.sqrMagnitude > 0.08f ? vel : (dist > 0.6f ? to : _hero.forward);
                face.y = 0f;
                if (face.sqrMagnitude > 1e-4f)
                    c.rotation = Quaternion.Slerp(c.rotation, Quaternion.LookRotation(face.normalized), 1f - Mathf.Exp(-10f * dt));
            }

            if (isVal) _valVy = vy; else _aurVy = vy;
            c.position = feet + Vector3.up * foot;
            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(anim, vel, feet.y, dt, vel.magnitude > WalkSpeed, SprintSpeed);
        }

        // ================================================================ interação
        private readonly List<VaelMoraInteractable> _interactables = new List<VaelMoraInteractable>();

        private void UpdateInteractFocus(Vector3 feet)
        {
            if (_interactables.Count == 0) _interactables.AddRange(World.GetComponentsInChildren<VaelMoraInteractable>(true));
            VaelMoraInteractable best = null; float bestD = float.MaxValue;
            foreach (var it in _interactables)
            {
                if (it == null || it.Consumed || !it.enabled || it.Radius <= 0f || !it.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(Flat(feet), Flat(it.transform.position));
                float maxDy = it.Id == "vm_chest_estatua_rampa" ? 2.2f : 6f;
                if (Mathf.Abs(feet.y - it.transform.position.y) > maxDy) continue;
                if (d <= it.Radius && d < bestD) { best = it; bestD = d; }
            }

            _focusLootDrop = null;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr != null)
            {
                var nearestLoot = lootMgr.FindNearestCollectible(feet, WorldLootDropRules.DefaultInteractRadiusMeters);
                if (nearestLoot != null)
                {
                    float ld = Vector3.Distance(Flat(feet), Flat(nearestLoot.transform.position));
                    if (ld <= bestD)
                    {
                        _focusLootDrop = nearestLoot;
                        best = null;
                    }
                }
            }

            _focus = best;
            _nearestShrine = null;
            if (_focus == null && _focusLootDrop == null && _habitatDirector != null && _hero != null)
            {
                _nearestShrine = _habitatDirector.FindNearestShrine(_hero.position, 5.2f);
            }
            if (_focusLootDrop != null)
                _hud.ShowPrompt("[F] " + _focusLootDrop.BuildPromptText(Lang));
            else if (best != null)
                _hud.ShowPrompt(PromptFor(best));
            else if (_nearestShrine != null)
                _hud.ShowPrompt("[F] " + _nearestShrine.GetTitle(Lang == GameLanguage.EN));
            else
                _hud.ShowPrompt(null);
        }

        public bool TryFastTravelToVaelMoraPoint(string pointId)
        {
            if (_hero == null || Mode != VmMode.Surface || string.IsNullOrEmpty(pointId))
                return false;

            VmVec2 target;
            string labelPt;
            string labelEn;
            bool unlocked = true;
            switch (pointId.Trim().ToLowerInvariant())
            {
                case "margem":
                    target = VaelMoraLayout.RestPoint;
                    labelPt = "Margem dos Destroços";
                    labelEn = "Wreckage Shore";
                    unlocked = true;
                    break;
                case "portao":
                    target = new VmVec2(VaelMoraLayout.Center.X, VaelMoraLayout.Center.Z - 10f);
                    labelPt = "Portão de Luz";
                    labelEn = "Gate of Light";
                    unlocked = Progress != null && (Progress.ScannerOutpostActivated || Progress.AureliaRecruited);
                    break;
                case "bosque":
                    target = VaelMoraLayout.GlassForestSwallowedDrone;
                    labelPt = "Bosque de Vidro";
                    labelEn = "Glass Grove";
                    unlocked = Progress != null && (Progress.AureliaRecruited || Progress.EastBridgeShortcutOpen);
                    break;
                case "ruinas":
                    target = VaelMoraLayout.RuinsHouseCheckpoint;
                    labelPt = "Ruínas Afundadas";
                    labelEn = "Sunken Ruins";
                    unlocked = Progress != null && (Progress.RuinsPrismRelicOpened || Progress.HasAcidImmunity || Progress.EastBridgeShortcutOpen || Progress.GateOpened);
                    break;
                case "templo":
                    target = VaelMoraLayout.TemplePortico;
                    labelPt = "Templo do Pêndulo";
                    labelEn = "Temple of the Pendulum";
                    unlocked = Progress != null && (Progress.RingAwakened || Progress.TempleSolved || Progress.EastBridgeShortcutOpen);
                    break;
                default:
                    return false;
            }
            if (!unlocked)
            {
                _hud?.Toast(LocalizationCatalog.T(
                    $"Ponto bloqueado: explore {labelPt} primeiro.",
                    $"Locked point: explore {labelEn} first.",
                    Lang), 2.4f);
                return false;
            }

            float terrainY = VaelMoraWorldBuilder.TerrainHeight(target.X, target.Z);
            float probedY = ProbeGround(new Vector3(target.X, terrainY + 4f, target.Z), out bool foundGround);
            float groundY = foundGround ? probedY : terrainY;
            Vector3 destFeet = new Vector3(target.X, groundY, target.Z);

            _heroVel = Vector3.zero;
            _vy = 0f;
            ClearClickMove();
            _hero.position = destFeet + Vector3.up * _heroFoot;

            if (_valerius != null && _valerius.gameObject.activeInHierarchy)
            {
                _valeriusOverride = null;
                Vector3 vPos = destFeet + _hero.right * 2.1f - _hero.forward * 1.6f;
                _valerius.position = vPos + Vector3.up * _valFoot;
                PlaceOnGround(_valerius, _valFoot);
                _valVy = 0f;
            }

            if (_aurelia != null && _aurelia.gameObject.activeInHierarchy && IsAureliaActiveInParty)
            {
                _aureliaOverride = null;
                Vector3 aPos = destFeet - _hero.right * 2.1f - _hero.forward * 1.6f;
                _aurelia.position = aPos + Vector3.up * _aurFoot;
                PlaceOnGround(_aurelia, _aurFoot);
                _aurVy = 0f;
            }

            _petController?.NotifyHeroTeleported();
            SnapSurfaceCameraToHero(arrivalFraming: false);
            _habitatDirector?.ForceEvaluateNow(snapFog: false);
            UpdateInteractFocus(destFeet);
            _hud?.Toast(LocalizationCatalog.T($"Viagem rápida: {labelPt}", $"Fast travel: {labelEn}", Lang), 2.8f);
            return true;
        }

        private void TryCollectFocusedVaelMoraLoot()
        {
            if (Session == null) return;
            var lootMgr = WorldLootDropManager.FindForScene(gameObject.scene);
            if (lootMgr == null)
            {
                _focusLootDrop = null;
                return;
            }

            Vector3 feet = _hero != null ? _hero.position - Vector3.up * _heroFoot : Vector3.zero;
            var targetDrop = (_focusLootDrop != null && _focusLootDrop.CanCollect)
                ? _focusLootDrop
                : lootMgr.FindNearestCollectible(feet, WorldLootDropRules.DefaultInteractRadiusMeters);
            if (targetDrop != null)
            {
                lootMgr.TryCollect(
                    targetDrop,
                    Session,
                    _hero,
                    msg => _hud?.Toast(msg, 2.8f));
            }
            _focusLootDrop = null;
            if (_hero != null)
                UpdateInteractFocus(feet);
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private string Ui(string key) => VaelMoraDialogueCatalog.UiText(key, Lang);

        private string PromptFor(VaelMoraInteractable it)
        {
            string k = "[F] ";
            switch (it.Kind)
            {
                case VmInteractKind.Scanner: return Progress.ScannerOutpostActivated ? null : k + Ui("vaelmora.ui.scanner");
                case VmInteractKind.Rest: return k + Ui("vaelmora.ui.rest");
                case VmInteractKind.CyanCrystal: return k + Ui("vaelmora.ui.crystal");
                case VmInteractKind.Inscription: return k + Ui("vaelmora.ui.inscription");
                case VmInteractKind.PrismRotate: return RuinsPrisms.Solved ? null : k + Ui("vaelmora.ui.prism_rotate");
                case VmInteractKind.Chest: case VmInteractKind.AbyssChest: return Progress.IsChestOpened(it.Id) ? null : k + Ui("vaelmora.ui.chest");
                case VmInteractKind.TreeTalk: return Tree.IsResolved ? null : k + Ui("vaelmora.ui.talk_tree");
                case VmInteractKind.AcidPocket: return Tree.Phase == GuardianPhase.MissaoDePaz && !Tree.IsPocketPurified(it.Index) ? Ui("vaelmora.ui.purify") : null;
                case VmInteractKind.SerpentAltar: return SerpentFight.IsResolved || SerpentFight.Phase == GuardianPhase.Combate ? null : k + Ui("vaelmora.ui.talk_serpent");
                case VmInteractKind.DivePoint: return Progress.CanDiveIntoAbyss ? k + Ui("vaelmora.ui.dive") : Ui("vaelmora.ui.dive_locked");
                case VmInteractKind.KeySocket:
                    if (Progress.KeysOwned > Progress.KeysInserted.Count) return k + Ui("vaelmora.ui.key_insert");
                    return !Progress.GateOpened ? k + string.Format(Ui("vaelmora.ui.key_examine"), Progress.KeysOwned) : null;
                case VmInteractKind.GateEnter: return Progress.GateOpened ? k + Ui("vaelmora.ui.gate_open") : null;
                case VmInteractKind.TempleChain: return Temple.ChainPhysicallyPresent ? k + Ui("vaelmora.ui.chain") : null;
                case VmInteractKind.TemplePrism: return !Temple.Lock2Broken && !Temple.IsPast && !Temple.AureliaChanneling ? k + Ui("vaelmora.ui.prism") : null;
                case VmInteractKind.TempleLock3: return Temple.Lock3ExposedRemaining > 0f ? "[Espaço/F] " + Ui("vaelmora.ui.lock3") : null;
                case VmInteractKind.AbyssAnchor: return k + Ui("vaelmora.ui.anchor_use");
                case VmInteractKind.AureliaEncounter: return IsAureliaRecruited ? null : k + Ui("vaelmora.ui.talk_aurelia");
                case VmInteractKind.BoardLandingShip: return k + Ui("vaelmora.ui.board_ship");
                case VmInteractKind.ArenaVictoryReturn: return (Progress.VaelDefeated || _arenaDone) ? k + Ui("vaelmora.ui.arena_return_portal") : null;
                case VmInteractKind.Checkpoint: return k + Ui("vaelmora.ui.checkpoint");
                default: return null;
            }
        }

        private void HandleInteract(VaelMoraInteractable it)
        {
            switch (it.Kind)
            {
                case VmInteractKind.Scanner:
                    if (Progress.ActivateScanner()) { SaveVaelMoraProgressToSession(); _hud.Toast(Ui("vaelmora.ui.scanner_done"), 4f); RefreshWorldFromProgress(); _audio.Play(_audio.Chime); }
                    break;
                case VmInteractKind.Rest:
                    _heroHp = HeroMaxHp; _respawn = _hero.position; _potions = Mathf.Max(_potions, 3);
                    SaveVaelMoraProgressToSession();
                    if (Session != null)
                    {
                        foreach (var u in Session.PlayerSquad) { if (u != null && !u.IsPermanentlyDead) { u.IsDowned = false; u.DownedRoundsRemaining = 0; u.Statuses?.Clear(); u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; } }
                        SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);
                        SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);
                        string restLabel = LocalizationCatalog.T("Vael-Mora · Ponto de Descanso", "Vael-Mora · Rest Point", Lang);
                        float restYaw = _hero != null ? _hero.eulerAngles.y : Session.HeroYawDegrees;
                        var restSave = Session.ActivateAndPersistCheckpoint(
                            "VaelMora_Rest",
                            restLabel,
                            VaelMoraIds.SceneName,
                            out int restSlot,
                            worldX: _hero != null ? _hero.position.x : (float?)null,
                            worldZ: _hero != null ? _hero.position.z : (float?)null,
                            yawDegrees: restYaw);
                        string bannerRest = restSlot >= 1
                            ? LocalizationCatalog.T($"JOGO SALVO · Slot {restSlot}", $"GAME SAVED · Slot {restSlot}", Lang)
                            : LocalizationCatalog.T("JOGO SALVO", "GAME SAVED", Lang);
                        ShowVaelMoraCheckpointBanner(bannerRest);
                        _hud.Toast(restSave.Ok && restSlot >= 1
                            ? LocalizationCatalog.T($"✦ Jogo salvo no Slot {restSlot} · HP/MP 100% restaurados!", $"✦ Game saved to Slot {restSlot} · HP/MP 100% restored!", Lang)
                            : LocalizationCatalog.T("✦ Jogo salvo · HP/MP 100% restaurados!", "✦ Game saved · HP/MP 100% restored!", Lang), 3.4f);
                    }
                    else
                    {
                        _hud.Toast(LocalizationCatalog.T("Ponto de Controle salvo · HP/MP 100% restaurados!", "Checkpoint saved · HP/MP 100% restored!", Lang), 3f);
                    }
                    break;
                case VmInteractKind.Checkpoint:
                    ActivateVaelMoraCheckpoint(it, openSaveSlotsModal: true);
                    break;
                case VmInteractKind.CyanCrystal:
                    it.Consumed = true; it.gameObject.SetActive(false);
                    Progress.CyanCrystalsCollected++; Progress.Grant(VaelMoraIds.CristalCianoItemId);
                    SaveVaelMoraProgressToSession();
                    break;
                case VmInteractKind.Inscription:
                    Progress.InscriptionsRead.Add(it.Id);
                    SaveVaelMoraProgressToSession();
                    var insc = SerpentTribunal.RuinsInscriptions[Mathf.Clamp(it.Index, 0, SerpentTribunal.RuinsInscriptions.Length - 1)];
                    PlayLines(new List<VaelMoraLine> { new VaelMoraLine { Key = insc.id, Speaker = Ui("vaelmora.ui.inscription_speaker"), TextPt = insc.pt, TextEn = insc.en, Seconds = 6f } }, null);
                    break;
                case VmInteractKind.PrismRotate:
                    if (RuinsPrisms.Rotate(it.Index)) { }
                    World.RuinsPrisms[it.Index].localRotation = Quaternion.Euler(0f, RuinsPrisms.Steps[it.Index] * 45f, 0f);
                    _audio.Play(_audio.Impact, 0.4f, 1.6f);
                    if (RuinsPrisms.Solved) { Progress.RuinsPrismsSolved = true; SaveVaelMoraProgressToSession(); _hud.Toast(Ui("vaelmora.ui.prism_solved"), 3f); _audio.Play(_audio.Chime); }
                    else _hud.Toast(string.Format(Ui("vaelmora.ui.prism_progress"), RuinsPrisms.LitSegments()), 1.5f);
                    break;
                case VmInteractKind.Chest:
                case VmInteractKind.AbyssChest:
                    TryOpenChest(it);
                    break;
                case VmInteractKind.TreeTalk: InteractTree(); break;
                case VmInteractKind.SerpentAltar: InteractSerpentAltar(); break;
                case VmInteractKind.DivePoint: TryDive(); break;
                case VmInteractKind.KeySocket: TryInsertNextKey(); break;
                case VmInteractKind.GateEnter: EnterGate(); break;
                case VmInteractKind.TempleChain: TempleChainStrike(); break;
                case VmInteractKind.TemplePrism: TemplePrismChannel(); break;
                case VmInteractKind.TempleLock3: TempleLock3Strike(); break;
                case VmInteractKind.AbyssAnchor: UseAnchor(it); break;
                case VmInteractKind.AureliaEncounter: TriggerAureliaEncounter(); break;
                case VmInteractKind.BoardLandingShip:
                case VmInteractKind.ArenaVictoryReturn:
                    ReturnToMotherShipFromVaelMora();
                    break;
            }
        }

        private void TickVaelMoraCheckpointProximity(Vector3 feet)
        {
            if (Mode != VmMode.Surface || _interactables.Count == 0) return;
            VaelMoraInteractable nearestCp = null;
            float bestDist = float.MaxValue;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var it = _interactables[i];
                if (it == null || it.Kind != VmInteractKind.Checkpoint || !it.enabled || !it.gameObject.activeInHierarchy) continue;
                if (Mathf.Abs(feet.y - it.transform.position.y) > 4f) continue;
                float d = Vector3.Distance(Flat(feet), Flat(it.transform.position));
                if (d < bestDist) { bestDist = d; nearestCp = it; }
            }

            if (nearestCp == null)
            {
                _activeAutoCheckpointId = null;
                return;
            }

            if (!string.IsNullOrEmpty(_activeAutoCheckpointId))
            {
                if (bestDist >= KharDunSceneRuntimeController.CheckpointRearmRadiusMeters)
                    _activeAutoCheckpointId = null;
                return;
            }

            if (bestDist <= KharDunSceneRuntimeController.CheckpointAutoTriggerRadiusMeters)
            {
                _activeAutoCheckpointId = nearestCp.Id;
                ActivateVaelMoraCheckpoint(nearestCp, openSaveSlotsModal: false);
            }
        }

        private void ActivateVaelMoraCheckpoint(VaelMoraInteractable it, bool openSaveSlotsModal)
        {
            if (it == null) return;
            string cpId = string.IsNullOrWhiteSpace(it.Id) ? VaelMoraWorldBuilder.RuinsHouseCheckpointId : it.Id;
            string cpLabel = LocalizationCatalog.T("Vael-Mora · Casa das Ruínas — Checkpoint", "Vael-Mora · Ruins Sanctuary — Checkpoint", Lang);

            // Ponto de respawn seguro dentro da casa sobre a laje de pedra, ao lado do monólito (fora do colisor do plinto)
            Vector3 safeRespawn = it.transform.position + new Vector3(-2.4f, _heroFoot + 0.05f, 0f);
            _respawn = safeRespawn;
            _heroHp = HeroMaxHp;
            _potions = Mathf.Max(_potions, 3);
            SaveVaelMoraProgressToSession();

            var monolith = CheckpointMonolithVisual.FindOn(it.transform) ?? World?.RuinsHouseCheckpointVisual;
            monolith?.SetActivated(true, instant: false);

            bool firstActivation = _checkpointFeedback.TryMarkFirst(Session, cpId);
            string bannerText = LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", Lang);
            if (Session != null)
            {
                if (Session.PlayerSquad != null)
                {
                    for (int i = 0; i < Session.PlayerSquad.Count; i++)
                    {
                        var u = Session.PlayerSquad[i];
                        if (u != null && !u.IsPermanentlyDead) { u.IsDowned = false; u.DownedRoundsRemaining = 0; u.Statuses?.Clear(); u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
                    }
                    SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);
                    SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);
                }
                Session.Chapter01Trilogy?.MarkCheckpointActivated(cpId);
                string activeSceneName = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
                if (string.IsNullOrWhiteSpace(activeSceneName)) activeSceneName = VaelMoraIds.SceneName;
                float heroYaw = _hero != null ? _hero.eulerAngles.y : 90f;
                var saveRes = Session.ActivateAndPersistCheckpoint(
                    cpId,
                    cpLabel,
                    activeSceneName,
                    out int savedSlot,
                    worldX: safeRespawn.x,
                    worldZ: safeRespawn.z,
                    yawDegrees: heroYaw);
                if (savedSlot >= 1)
                    bannerText = LocalizationCatalog.T($"JOGO SALVO · Slot {savedSlot}", $"GAME SAVED · Slot {savedSlot}", Lang);
                if (!openSaveSlotsModal && saveRes.Ok)
                {
                    if (savedSlot >= 1)
                    {
                        _hud?.Toast(LocalizationCatalog.T(
                            $"✦ Jogo salvo automaticamente no Slot {savedSlot}! ([F] p/ 4 Slots)",
                            $"✦ Game auto-saved to Slot {savedSlot}! ([F] for 4 Slots)", Lang), 3.6f);
                    }
                    else
                    {
                        _hud?.Toast(LocalizationCatalog.T(
                            "✦ Jogo salvo automaticamente na Campanha! (4 Slots ocupados — [F] p/ gerenciar)",
                            "✦ Campaign game auto-saved! (4 Slots full — [F] to manage)", Lang), 3.6f);
                    }
                }
                else
                {
                    _hud?.Toast(Ui("vaelmora.ui.checkpoint_saved"), 3f);
                }
            }
            else
            {
                _hud?.Toast(Ui("vaelmora.ui.checkpoint_saved"), 3f);
            }

            if (firstActivation || !openSaveSlotsModal)
                ShowVaelMoraCheckpointBanner(bannerText);

            if (openSaveSlotsModal)
            {
                if (_vmSaveSlots == null)
                    _vmSaveSlots = gameObject.GetComponent<PlanetDiscover.Presentation.UI.SaveSlotsModalPanel>()
                                   ?? gameObject.AddComponent<PlanetDiscover.Presentation.UI.SaveSlotsModalPanel>();
                _vmSaveSlots.Open(Session, cpLabel);
            }
        }

        private void ShowVaelMoraCheckpointBanner(string bannerText = null)
        {
            if (_checkpointBanner == null)
            {
                _checkpointBanner = FindFirstObjectByType<PlanetDiscover.Presentation.UI.CheckpointBannerUI>();
                if (_checkpointBanner == null)
                {
                    var theme = FindFirstObjectByType<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
                    if (theme == null) theme = gameObject.AddComponent<PlanetDiscover.Presentation.UI.UIThemeAndPanelManager>();
                    theme.EnsureInitialized();
                    _checkpointBanner = gameObject.AddComponent<PlanetDiscover.Presentation.UI.CheckpointBannerUI>();
                    _checkpointBanner.Initialize(theme);
                }
            }
            string label = !string.IsNullOrWhiteSpace(bannerText)
                ? bannerText
                : LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", Lang);
            _checkpointBanner.ShowBanner(label);
            var audio = PlanetDiscover.Presentation.Audio.GameAudioManager.EnsureGlobal();
            audio?.EnsureInitialized();
        }

        public void ReturnToMotherShipFromVaelMora()
        {
            ClearClickMove();
            Time.timeScale = 1f;
            HideAllVaelMoraBossHuds();
            _hud?.HideDialogue();
            SaveVaelMoraProgressToSession();
            bool startDwarfMission = false;
            if (Session != null)
            {
                if (Progress != null && Progress.Chapter02Completed && Session.Journey != null)
                {
                    Session.Journey.OnPlanet2DestinyCrystalObtained();
                    startDwarfMission = Session.Journey.IsDwarfForgeMissionActive;
                }

                var targetDeck = startDwarfMission
                    ? PlanetDiscover.Core.World.MotherShipDeckLevel.Level2_EngineRoom
                    : PlanetDiscover.Core.World.MotherShipDeckLevel.Level1_Cockpit;
                Session.EnterMotherShipDeck(targetDeck);
                Session.CurrentSaveLocationLabel = startDwarfMission
                    ? "Nave-Mãe — Deck 2 (Oficina do Anão)"
                    : "Nave-Mãe — Deck 1 (Ponte de Comando)";
                KharDunSceneRuntimeController.SharedPhase1Session = Session;
            }
            _hud?.Toast(startDwarfMission
                ? "NOVA MISSÃO: Fale com o Anão na Nave (Deck 2) e abra o Shopping de Itens!"
                : Ui("vaelmora.ui.returning_mothership"), 3.2f);
            _audio?.Play(_audio.Chime, 0.85f);
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("Scene_MotherShip_Base"))
            {
                if (!PlanetDiscover.Presentation.UI.MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", Session))
                    UnityEngine.SceneManagement.SceneManager.LoadScene("Scene_MotherShip_Base");
            }
        }

        private void ApplyChestVisualState(VaelMoraInteractable it, bool opened)
        {
            if (it == null) return;
            if (!_chestBaseScales.TryGetValue(it, out var baseScale))
            {
                baseScale = it.transform.localScale;
                _chestBaseScales[it] = baseScale;
            }
            it.Consumed = opened;
            it.transform.localScale = opened
                ? Vector3.Scale(baseScale, new Vector3(1f, 0.6f, 1f))
                : baseScale;
        }

        private void TryOpenChest(VaelMoraInteractable it)
        {
            if (it == null || Progress.IsChestOpened(it.Id)) return;
            if (it.Id == "vm_chest_ruinas_prisma" && !RuinsPrisms.Solved) { _hud.Toast(Ui("vaelmora.ui.chest_sealed_prism"), 2.5f); return; }
            if (it.Id == "vm_chest_bosque_tronco" && !Progress.ScannerOutpostActivated) { _hud.Toast(Ui("vaelmora.ui.chest_hidden"), 2.5f); return; }

            var rewards = ChestRewards(it.Id);
            var addedIds = new List<string>();
            if (Session != null && Session.Inventory != null)
            {
                foreach (var reward in rewards)
                {
                    if (string.IsNullOrEmpty(reward) || reward.StartsWith("buff_", StringComparison.Ordinal)) continue;
                    if (!Session.Inventory.AddItem(reward, 1))
                    {
                        for (int i = addedIds.Count - 1; i >= 0; i--)
                            Session.Inventory.RemoveItem(addedIds[i], 1);
                        _hud?.Toast(LocalizationCatalog.T(
                            "Mochila cheia! Libere espaço para abrir o baú.",
                            "Inventory full! Free up space to open the chest.",
                            Lang), 3f);
                        return;
                    }
                    addedIds.Add(reward);
                }
            }

            if (!Progress.MarkChestOpened(it.Id))
            {
                if (Session != null && Session.Inventory != null)
                    for (int i = addedIds.Count - 1; i >= 0; i--)
                        Session.Inventory.RemoveItem(addedIds[i], 1);
                return;
            }

            _suppressInventoryAddInGrant = Session != null && Session.Inventory != null;
            try
            {
                foreach (var reward in rewards) Progress.Grant(reward);
            }
            finally
            {
                _suppressInventoryAddInGrant = false;
            }

            if (it.Id == "vm_chest_ruinas_prisma") Progress.RuinsPrismRelicOpened = true;
            SaveVaelMoraProgressToSession();
            ApplyChestVisualState(it, true);
            _audio?.Play(_audio.Chime, 0.7f);
        }

        public static IEnumerable<string> ChestRewards(string chestId)
        {
            foreach (var c in VaelMoraAbyssLabyrinth.Chests) if (c.Id == chestId) return c.RewardItemIds;
            switch (chestId)
            {
                case "vm_chest_bosque_tronco": return new[] { "pot_heal_t2", VaelMoraIds.CristalCianoItemId };
                case "vm_chest_ruinas_prisma": return new[] { "ore_meteor", "pot_mana" };
                case "vm_chest_estatua_rampa": return new[] { "pot_heal_t2", "pot_heal_t2" };
                default: return Array.Empty<string>();
            }
        }

        private void DrinkPotion()
        {
            if (_heroHp >= HeroMaxHp) return;
            if (TryUseSessionPotion()) return;
            if (_potions <= 0) return;
            _potions--;
            float heal = HeroMaxHp * 0.35f;
            _heroHp = Mathf.Min(HeroMaxHp, _heroHp + heal);
            if (_hero != null)
                FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.4f, Mathf.RoundToInt(heal), DamagePopupKind.Heal);
            _hud?.Toast(string.Format(Ui("vaelmora.ui.potion"), _potions), 1.5f);
        }

        // ================================================================ dano / morte
        /// <summary>Testes/capturas: o herói recebe os golpes (reação, som) mas não perde vida.</summary>
        public bool DebugGodMode;
        public float LastHeroDamageTaken { get; private set; }

        public void DamageHero(float amount, Vector3 from)
        {
            if (_invulnT > 0f || InvulnerabilityGuard.IsInvulnerable || Mode == VmMode.Dead || amount <= 0f) return;
            LastHeroDamageTaken = amount;
            if (!DebugGodMode)
            {
                float prevHp = _heroHp;
                _heroHp = Mathf.Max(0f, _heroHp - amount);
                if (_heroHp < prevHp)
                {
                    int dmgInt = Mathf.Max(1, Mathf.RoundToInt(amount));
                    int maxHpInt = Mathf.Max(1, Mathf.RoundToInt(HeroMaxHp));
                    Session?.NotifyHeroDamagedAndRollMountKnockOff(dmgInt, maxHpInt, allowKnockOff: _heroHp > 0f);
                }
            }
            if (_hero != null)
            {
                FloatingDamageNumberSystem.Spawn(_hero.position + Vector3.up * 1.5f, Mathf.Max(1, Mathf.RoundToInt(amount)), DamagePopupKind.IncomingEnemyDamage);
                if (Application.isPlaying)
                {
                    VisceralCombatImpactController.PlayStaggeredHitSequence(_hero.position + Vector3.up * 0.9f, from,
                        PlanetDiscover.Core.Combat.ElementType.Physical, false, spawnBlood: true, intensity: 0.8f, allowHitStop: false);
                    TargetHitFlash.Flash(_hero, TargetHitFlash.HeroHurtColor, 0.14f, 1.1f);
                    CombatCameraFeel.TriggerShake(0.14f, 0.12f);
                }
            }
            _heroAnim?.TriggerTimedHitReact(from);
            _audio?.Play(Mode == VmMode.Abyss ? _audio.DeepImpact : _audio.Impact, 0.7f);
            _invulnT = 0.4f;
            if (_heroHp <= 0f)
            {
                Die(Ui("vaelmora.ui.party_down"));
                return;
            }
            NotifyVmHeroHitDuringCast();
            TryRetaliateOnHeroHit(from);
        }

        private void TryRetaliateOnHeroHit(Vector3 from)
        {
            if (!AutoAttackToggleState.Enabled || (Mode != VmMode.Surface && Mode != VmMode.Arena)) return;
            if (_hero == null || _heroHp <= 0f) return;
            Vector3 feet = _hero.position - Vector3.up * _heroFoot;

            Vector2 feetXZ = new Vector2(feet.x, feet.z);
            Vector2 fromXZ = new Vector2(from.x, from.z);
            float leash = AutoAttackToggleRules.LeashMeters;

            // Encontra o agressor mais próximo da origem do golpe (mob de superfície ou boss/soldado)
            SurfaceMob bestMob = null;
            float bestMobDist = float.MaxValue;
            float bestMobDistFeet = float.MaxValue;
            for (int i = 0; i < SurfaceMobs.Count; i++)
            {
                var m = SurfaceMobs[i];
                if (m == null || !m.Alive || m.T == null || !m.T.gameObject.activeInHierarchy) continue;
                Vector3 mPos = m.T.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, mPos.y)) continue;
                float mRadius = Mathf.Max(0.5f, m.Body);
                Vector2 mXZ = new Vector2(mPos.x, mPos.z);
                float dFeet = AutoCombatRules.SurfaceDistance(feetXZ, mXZ, mRadius);
                float dFrom = AutoCombatRules.SurfaceDistance(fromXZ, mXZ, mRadius);
                if (dFeet > leash || dFrom > leash) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, mPos, _hero, m.T)) continue;
                if (dFrom < bestMobDist)
                {
                    bestMobDist = dFrom;
                    bestMobDistFeet = dFeet;
                    bestMob = m;
                }
            }

            bool foundBoss = FindAutoBossTarget(feet, leash, out var bk, out int bi, out _);
            float bestBossDist = float.MaxValue;
            if (foundBoss && TryGetBossTargetInfo(bk, bi, feet, out Vector3 bpos, out _, out float brad, out _, out Transform bTransform))
            {
                Vector2 bXZ = new Vector2(bpos.x, bpos.z);
                float bDistFeet = AutoCombatRules.SurfaceDistance(feetXZ, bXZ, brad);
                float bDistFrom = AutoCombatRules.SurfaceDistance(fromXZ, bXZ, brad);
                if (bDistFeet <= leash && bDistFrom <= leash
                    && AutoAttackToggleRules.HasVerticalDeltaOk(feet.y, bpos.y)
                    && CombatLineOfSightAndDetour.HasCombatLineOfSight(feet, bpos, _hero, bTransform))
                    bestBossDist = bDistFrom;
                else
                    foundBoss = false;
            }
            else
                foundBoss = false;

            bool hasCurrent = (_lockedTarget != null && _lockedTarget.Alive)
                || (_lockedBossKind != VmBossTargetKind.None && IsBossTargetValid(_lockedBossKind, _lockedBossIndex));

            if (foundBoss && bestBossDist <= bestMobDist && bestBossDist <= leash)
            {
                if (!hasCurrent || _lockedBossKind == VmBossTargetKind.None)
                {
                    _lockedTarget = null;
                    _lockedBossKind = bk;
                    _lockedBossIndex = bi;
                }
                _autoHuntChainActive = true;
                ClearClickMove();
                _vmAutoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
            }
            else if (bestMob != null && bestMobDist <= leash)
            {
                if (!hasCurrent)
                {
                    _lockedTarget = bestMob;
                    ClearLockedBossTarget();
                }
                _autoHuntChainActive = true;
                ClearClickMove();
                _vmAutoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
            }
            else if (hasCurrent)
            {
                _autoHuntChainActive = true;
                _vmAutoAttackIdleSeconds = AutoAttackToggleRules.ResumeIdleSeconds;
            }
            // bestMob já passou por SurfaceDistance (feet e from <= leash), HasVerticalDeltaOk e HasCombatLineOfSight.
            if (bestMob != null && bestMobDistFeet <= leash && _atkCd > 0.08f)
                _atkCd = 0f;
        }

        private void TickVaelMoraCosmicTimeAndSurvival(float dt)
        {
            if (Session == null || Mode == VmMode.Dead || TimeLoopRewindOverlay.IsPlaying) return;
            bool paused = IsVaelMoraMenuOpen
                          || Mode == VmMode.Dialogue
                          || Mode == VmMode.Tribunal
                          || Mode == VmMode.DiveTransition
                          || InvulnerabilityGuard.IsInvulnerable;
            var surv = Session.TickCosmicTimeAndSurvival(dt, paused);
            if (surv == null) return;

            if (surv.SecondaryDeathMessages.Count > 0)
                _hud?.Toast(surv.SecondaryDeathMessages[0], 3.2f);
            else if (surv.WarningMessages.Count > 0)
                _hud?.Toast(surv.WarningMessages[0], 3.0f);

            if (surv.TriggerGameOver)
                Die(surv.GameOverReason);
        }

        private VmMode _modeBeforeDeath;
        private bool _deathRewindApplied;

        private void RecoverHeroFromRavineWhileInvulnerable()
        {
            if (_hero == null) return;
            if (Mode == VmMode.Arena && World != null)
            {
                _hero.position = World.GuardianArenaCenter + ArenaEntryLocal + Vector3.up * _heroFoot;
            }
            else
            {
                Vector3 safePos = _respawn.sqrMagnitude > 1f
                    ? _respawn
                    : VaelMoraVisuals.W(VaelMoraLayout.RestPoint, _heroFoot);
                if (safePos.y - _heroFoot < VaelMoraWorldBuilder.RavineY + 8f)
                    safePos = VaelMoraVisuals.W(VaelMoraLayout.RestPoint, _heroFoot);
                _hero.position = safePos;
                PlaceOnGround(_hero, _heroFoot);
            }
            _vy = 0f;
            _heroVel = Vector3.zero;
            ClearClickMove();
            _heroAnim?.SetExplorationLocomotion(0f, false, _hero.position.y - _heroFoot, 0.1f, 0f);
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f, visible: true);
            SnapSurfaceCameraToHero();
        }

        private void Die(string reason)
        {
            if (Mode == VmMode.Dead || InvulnerabilityGuard.IsInvulnerable) return;
            _modeBeforeDeath = Mode == VmMode.Abyss ? VmMode.Abyss : Mode == VmMode.Arena ? VmMode.Arena : VmMode.Surface;
            Mode = VmMode.Dead;
            SyncMountAvailabilityForMode();
            _deathRewindApplied = false;
            _deadT = TimeLoopRewindOverlay.DurationSeconds;
            _heroVel = Vector3.zero;
            _vy = 0f;
            ClearClickMove();
            _lockedTarget = null;
            ResetVmSkillRuntimeOnDeath();
            ResetTreeFightOnDeathRewind();
            _vmTargetHeader?.Hide();

            if (_heroAnim != null)
            {
                var dc = _heroAnim.GetLoadedClip(HeroMotionState.Dying);
                float fall = HeroAnimationController.GetDeathFallClipSeconds(dc != null ? HeroAnimationController.GetResourceNameOfClip(dc) : "");
                _heroAnim.TriggerDeath(Mathf.Clamp(fall / 1.3f, 1f, 2.4f));
            }
            Banter.Suspended = true;

            bool isExplicitGameOver = !string.IsNullOrWhiteSpace(reason) && reason.IndexOf("GAME OVER", StringComparison.OrdinalIgnoreCase) >= 0;
            string lore = isExplicitGameOver ? reason : LocalizationCatalog.Get("checkpoint.rewind.line", Lang);
            if (string.IsNullOrWhiteSpace(lore))
                lore = !string.IsNullOrWhiteSpace(reason) ? reason : LocalizationCatalog.T("Retornando ao último Ponto de Controle...", "Returning to last Checkpoint...", Lang);
            TimeLoopRewindOverlay.Play(lore, midRestore: CompleteDeathRewindToCheckpoint);
            _hud?.Toast(lore, 3.2f);
        }

        private void TickDead(float dt)
        {
            _deadT -= dt;
            if (_deadT > 0f) return;
            CompleteDeathRewindToCheckpoint();
        }

        private void CompleteDeathRewindToCheckpoint()
        {
            if (_deathRewindApplied) return;
            _deathRewindApplied = true;

            _heroHp = HeroMaxHp;
            _vy = 0f;
            _heroVel = Vector3.zero;
            ClearClickMove();
            _lockedTarget = null;
            _invulnT = 2.5f;
            ResetTreeFightOnDeathRewind();
            Banter.Suspended = false;

            bool rewoundToSavedPose = false;
            Vector3 restoredPose = Vector3.zero;
            if (Session != null)
            {
                bool rewound = Session.TryRewindToLastCheckpoint(out _);
                if (rewound)
                {
                    if (Progress != null) Progress.ItemGranted -= OnItemGranted;
                    Progress = !string.IsNullOrWhiteSpace(Session.VaelMoraProgressSerialized)
                        ? VaelMoraProgress.FromSaveString(Session.VaelMoraProgressSerialized)
                        : new VaelMoraProgress();
                    Progress.HasCristalDaGeneseViva = DebugAssumeGenesisCrystal ||
                        (Session.Inventory != null && Session.Inventory.GetCount(VaelMoraIds.CristalDaGeneseVivaItemId) > 0);
                    Progress.ItemGranted += OnItemGranted;
                    SyncRuntimeMachinesFromRestoredProgress();
                    RefreshWorldFromProgress();
                    if (string.Equals(Session.CurrentSaveSceneName, VaelMoraIds.SceneName, StringComparison.OrdinalIgnoreCase)
                        && (Mathf.Abs(Session.HeroWorldX) > 0.01f || Mathf.Abs(Session.HeroWorldZ) > 0.01f))
                    {
                        float rgy = ProbeGround(new Vector3(Session.HeroWorldX, VaelMoraWorldBuilder.TerrainHeight(Session.HeroWorldX, Session.HeroWorldZ) + 4f, Session.HeroWorldZ), out bool foundRg);
                        float ry = foundRg ? rgy : VaelMoraWorldBuilder.TerrainHeight(Session.HeroWorldX, Session.HeroWorldZ);
                        restoredPose = new Vector3(Session.HeroWorldX, ry + _heroFoot, Session.HeroWorldZ);
                        rewoundToSavedPose = true;
                        _respawn = restoredPose;
                    }
                }
                if (!rewound && Session.PlayerSquad != null)
                {
                    foreach (var u in Session.PlayerSquad)
                    {
                        if (u != null && !u.IsPermanentlyDead) { u.IsDowned = false; u.DownedRoundsRemaining = 0; u.Statuses?.Clear(); u.CurrentHp = u.MaxHp; u.CurrentMp = u.MaxMp; }
                    }
                }
                if (Session.PlayerSquad != null && Session.PlayerSquad.Count > 0 && Session.PlayerSquad[0] != null)
                {
                    _heroUnit = Session.PlayerSquad[0];
                    if (!_heroUnit.IsPermanentlyDead && (_heroUnit.IsDowned || _heroUnit.CurrentHp <= 0))
                    {
                        _heroUnit.IsDowned = false;
                        _heroUnit.DownedRoundsRemaining = 0;
                        _heroUnit.CurrentHp = Mathf.Max(1, _heroUnit.MaxHp);
                    }
                    _heroHp = Mathf.Clamp(_heroUnit.CurrentHp, 1, Mathf.Max(1, _heroUnit.MaxHp));
                    _lastSyncedSessionHp = _heroUnit.CurrentHp;
                    _lastSyncedSessionMaxHp = _heroUnit.MaxHp;
                }
            }

            if (_modeBeforeDeath == VmMode.Abyss)
            {
                _heroAnim?.ResetAlive(true);
                SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);
                SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);
                RespawnInAbyss();
                return;
            }
            if (_modeBeforeDeath == VmMode.Arena)
            {
                _heroAnim?.ResetAlive(true);
                SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);
                SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);
                RespawnOutsideArena();
                return;
            }

            Vector3 targetRespawn = rewoundToSavedPose
                ? restoredPose
                : (_respawn.sqrMagnitude > 1f
                    ? _respawn
                    : VaelMoraVisuals.W(VaelMoraLayout.RestPoint, _heroFoot));

            _hero.position = targetRespawn;
            PlaceOnGround(_hero, _heroFoot);
            _vy = 0f; _valVy = 0f; _aurVy = 0f;
            _heroAnim?.ResetAlive(true);
            _heroAnim?.SetCombatStance(false, false);
            _heroAnim?.SetExplorationLocomotion(0f, false, _hero.position.y - _heroFoot, 0.1f, 0f);

            if (IsAureliaActiveInParty && _aurelia != null)
            {
                _aurelia.position = targetRespawn + new Vector3(-2f, 0f, -2f);
                PlaceOnGround(_aurelia, _aurFoot);
                SyncVaelMoraAllyLifeState(_aurAnim, AureliaUnit, instantToDead: true);
            }
            if (IsValeriusActiveInParty && _valerius != null)
            {
                _valerius.position = targetRespawn + new Vector3(2f, 0f, -2f);
                PlaceOnGround(_valerius, _valFoot);
                SyncVaelMoraAllyLifeState(_valAnim, ValeriusUnit, instantToDead: true);
            }
            Mode = VmMode.Surface;
            _petController?.NotifyHeroTeleported();
            UpdatePetCompanion(0f, visible: true);
            SnapSurfaceCameraToHero();
        }

        // ================================================================ BGM dinâmica por estado / zona / boss
        private PlanetDiscover.Presentation.Audio.GameBgmTrack _activeVaelMoraBgmTrack = PlanetDiscover.Presentation.Audio.GameBgmTrack.None;

        public PlanetDiscover.Presentation.Audio.GameBgmTrack ResolveDesiredBgmTrack()
        {
            bool bossFightActive =
                (TreeFight != null && !Tree.IsResolved)
                || (SerpentCombat != null && !SerpentFight.IsResolved)
                || (GlobCombat != null && !GlobCombat.Defeated && !Slime.IsResolved)
                || (Mode == VmMode.Arena && !_arenaDone && !Progress.VaelDefeated
                    && ((ArenaFight != null && ArenaFight.Started) || _vaelBegun));

            if (bossFightActive)
                return PlanetDiscover.Presentation.Audio.GameBgmTrack.BossBattle;
            if (Mode == VmMode.Abyss || Mode == VmMode.DiveTransition)
                return PlanetDiscover.Presentation.Audio.GameBgmTrack.DarkCavernAbyss;
            if (Mode == VmMode.Arena)
                return (_arenaDone || Progress.VaelDefeated)
                    ? PlanetDiscover.Presentation.Audio.GameBgmTrack.CosmicStarMap
                    : PlanetDiscover.Presentation.Audio.GameBgmTrack.DarkCavernAbyss;
            if (_bannerZone == VaelMoraZone.TemploDoPendulo || _bannerZone == VaelMoraZone.CovilDaSerpente)
                return PlanetDiscover.Presentation.Audio.GameBgmTrack.DarkCavernAbyss;
            return PlanetDiscover.Presentation.Audio.GameBgmTrack.VaelMora;
        }

        private void SyncVaelMoraBgmTrack(bool force = false)
        {
            if (!Application.isPlaying) return;
            var bgm = PlanetDiscover.Presentation.Audio.GameAudioManager.Instance;
            if (bgm == null) return;
            var desired = ResolveDesiredBgmTrack();
            if (!force && desired == _activeVaelMoraBgmTrack) return;
            _activeVaelMoraBgmTrack = desired;
            bgm.PlayBgm(desired, immediate: false);
            _audio?.SetBgmDucking(true);
        }

        // ================================================================ estado do mundo
        public void RefreshWorldFromProgress()
        {
            foreach (var g in World.HiddenRouteVisuals) g.SetActive(Progress.ScannerOutpostActivated);
            if (World.EastBridge != null) World.EastBridge.gameObject.SetActive(Progress.EastBridgeShortcutOpen);
            SetLines(World.GoldenLinesTree, Progress.GoldenPathsRevealed, Progress.IsGoldenLineLit(VaelMoraGuardian.GiganteArvore));
            SetLines(World.GoldenLinesSerpent, Progress.GoldenPathsRevealed, Progress.IsGoldenLineLit(VaelMoraGuardian.SerpenteTresCabecas));
            SetLines(World.GoldenLinesSlime, Progress.GoldenPathsRevealed, Progress.IsGoldenLineLit(VaelMoraGuardian.SlimeCosmico));
            for (int i = 0; i < World.KeySocketGlows.Count; i++)
                World.KeySocketGlows[i].sharedMaterial = VaelMoraVisuals.Gold(i < Progress.KeysInserted.Count);
            var portal = World.GateRoot != null ? World.GateRoot.Find("GatePortal_Light") : null;
            if (portal != null) portal.gameObject.SetActive(Progress.GateOpened);
            bool templeDone = Temple.Solved || Progress.TempleSolved;
            if (World.TempleDome != null) World.TempleDome.gameObject.SetActive(!templeDone);
            if (templeDone)
            {
                if (World.TempleBarrier != null) World.TempleBarrier.gameObject.SetActive(false);
                if (World.TempleChain != null) World.TempleChain.gameObject.SetActive(false);
            }
            if (RuinsPrisms.Solved)
            {
                for (int i = 0; i < World.RuinsPrisms.Count && i < RuinsPrisms.Steps.Length; i++)
                    World.RuinsPrisms[i].localRotation = Quaternion.Euler(0f, RuinsPrisms.Steps[i] * 45f, 0f);
            }
            if (World.ArenaVictoryReturnPortal != null)
                World.ArenaVictoryReturnPortal.gameObject.SetActive(Progress.VaelDefeated || _arenaDone);
            if (World.RuinsHouseCheckpointVisual != null)
            {
                var cpIds = Session?.Chapter01Trilogy?.ActivatedCheckpointIds;
                bool active = cpIds != null && cpIds.Contains(VaelMoraWorldBuilder.RuinsHouseCheckpointId);
                World.RuinsHouseCheckpointVisual.SetActivated(active, instant: true);
            }
            if (Progress.AbyssWallBroken)
            {
                AbyssWall.ForceBreak();
                if (World.AbyssWallPieces != null)
                    for (int i = 0; i < World.AbyssWallPieces.Count; i++)
                        if (World.AbyssWallPieces[i] != null) World.AbyssWallPieces[i].SetActive(false);
                if (World.AbyssSecretFog != null) World.AbyssSecretFog.SetActive(false);
            }
            if (World != null)
            {
                if (_interactables.Count == 0) _interactables.AddRange(World.GetComponentsInChildren<VaelMoraInteractable>(true));
                for (int i = 0; i < _interactables.Count; i++)
                {
                    var it = _interactables[i];
                    if (it == null) continue;
                    if (it.Kind == VmInteractKind.Chest || it.Kind == VmInteractKind.AbyssChest)
                        ApplyChestVisualState(it, Progress != null && Progress.IsChestOpened(it.Id));
                }
            }
        }

        private static void SetLines(List<LineRenderer> lines, bool visible, bool lit)
        {
            foreach (var l in lines)
            {
                l.gameObject.SetActive(visible || lit);
                l.sharedMaterial = VaelMoraVisuals.Gold(lit);
                l.widthMultiplier = lit ? 0.7f : 0.35f;
            }
        }

        private string ZoneLabel(VaelMoraZone z)
        {
            var d = VaelMoraLayout.GetZone(z);
            if (d != null) return LocalizationCatalog.T(d.NamePt, d.NameEn, Lang);
            if (z == VaelMoraZone.RioAcido) return LocalizationCatalog.T("Rio Ácido", "Acid River", Lang);
            if (z == VaelMoraZone.PontesSobreORio) return LocalizationCatalog.T("Pontes sobre o Rio", "Bridges over the River", Lang);
            return "Vael-Mora";
        }

        private string CurrentObjective()
        {
            if (Progress.VaelDefeated || Progress.Chapter02Completed) return Ui("vaelmora.obj.vael_defeated");
            if (!Progress.ScannerOutpostActivated) return Ui("vaelmora.obj.scanner");
            if (!Progress.AureliaRecruited) return Ui("vaelmora.obj.find_aurelia");
            if (!Progress.GateArrivalDialogueSeen && Progress.KeysOwned == 0 && !Progress.GateOpened) return Ui("vaelmora.obj.reach_gate");
            if (Progress.GateOpened) return Ui("vaelmora.obj.enter_gate");
            if (Progress.KeysOwned >= 3) return Ui("vaelmora.obj.insert_keys");
            var parts = new List<string>();
            if (!Tree.IsResolved) parts.Add(Ui("vaelmora.obj.tree"));
            if (!SerpentFight.IsResolved) parts.Add(Ui("vaelmora.obj.serpent"));
            if ((SerpentFight.IsResolved || Progress.HasAcidImmunity) && !Slime.IsResolved) parts.Add(Ui("vaelmora.obj.abyss"));
            if (!Progress.TempleSolved) parts.Add(Ui("vaelmora.obj.temple"));
            return string.Join("\n", parts);
        }

        private void UpdateHudStatus()
        {
            if (_hud == null) return;
            _hud.SetHp(_heroHp / HeroMaxHp);
            var sb = new System.Text.StringBuilder();
            sb.Append(Ui("vaelmora.ui.keys")).Append(' ').Append(Progress.KeysOwned).Append("/3");
            if (Progress.KeysInserted.Count > 0) sb.Append("  (").Append(Progress.KeysInserted.Count).Append(' ').Append(Ui("vaelmora.ui.inserted")).Append(')');
            sb.Append('\n');
            if (Temple.Time.Awakened) sb.Append("[U] ").Append(Temple.IsPast ? Ui("vaelmora.ui.layer_past") : Ui("vaelmora.ui.layer_present")).Append('\n');
            if (Progress.HasAcidImmunity) sb.Append(Ui("vaelmora.ui.immunity")).Append('\n');
            if (Progress.HasMemoriaIntactaAnu) sb.Append(Ui("vaelmora.ui.memory")).Append('\n');
            sb.Append(Ui("vaelmora.ui.potions")).Append(' ').Append(_potions);
            _hud.SetStatus(sb.ToString());
        }
    }
}
