using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.SquadBattle;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SecretPlanets
{
    public enum SecretPlanetInteractKind
    {
        Altar = 0,
        Guardian = 1,
        OrbitalPortal = 2,
        ConquestGate = 3
    }

    /// <summary>
    /// Componente <see cref="IWorldInteractable"/> oficial dos interagíveis 3D nas 5 cenas dedicadas de
    /// Planetas Secretos (Altar, Guardião, Portal Orbital e Portão de Conquista RTS), garantindo conformidade
    /// com <see cref="InteractableVisualGuard"/> (malha 3D real, material válido e extensão &lt; 24m).
    /// </summary>
    public sealed class SecretPlanetInteractable : MonoBehaviour, IWorldInteractable
    {
        public SecretPlanetInteractKind Kind;
        public string InteractableId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public float SearchRadiusMeters = 4.6f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    /// <summary>
    /// Controlador Runtime compartilhado pelas 5 cenas dedicadas de Planetas Secretos:
    /// <list type="bullet">
    /// <item><c>Scene_Secret_SantuarioEter</c> (<c>planet_secret_aether</c> — EXTERIOR = INTERIOR, 7/7 texturas, desbloqueia <c>arconte_eter</c>)</item>
    /// <item><c>Scene_Secret_OrbeObsidiana</c> (<c>cosmos_planet_14</c> — caldeira vulcânica + Conquista RTS)</item>
    /// <item><c>Scene_Secret_NebulaDraconis</c> (<c>cosmos_planet_17</c> — cidadela dracônica lendária + Conquista RTS)</item>
    /// <item><c>Scene_Secret_ForjaEter</c> (<c>cosmos_planet_19</c> — terraços vulcânicos-etéreos + Conquista RTS)</item>
    /// <item><c>Scene_Secret_TronoEstrelas</c> (<c>cosmos_planet_25</c> — cidadela cristalina celestial + Conquista RTS)</item>
    /// </list>
    /// Funciona diretamente ao abrir qualquer cena no Unity Editor via <see cref="DefaultPlanetId"/>.
    /// Zero emojis ou glifos-ícone Unicode proibidos em strings de UI (ícones PNG reais em <c>Resources/Textures/UI/</c>).
    /// </summary>
    internal sealed class SecretPlanetMinimapSceneSource : IKharDunMinimapSource
    {
        private const int GridSize = 80;
        private const float TileMeters = 4.0f;
        private const float StepMeters = 0.5f;

        private readonly SecretPlanetSceneRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public SecretPlanetMinimapSceneSource(SecretPlanetSceneRuntimeController ctrl)
        {
            _ctrl = ctrl;
            float half = ctrl != null && ctrl.CurrentSpec != null ? ctrl.CurrentSpec.WorldHalfExtentMeters : 120f;
            float span = Mathf.Max(80f, half * 2f);
            float tile = span / GridSize;
            float orig = -half;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, tile, StepMeters,
                walkable: (gx, gy) =>
                {
                    if (ctrl == null || ctrl.CurrentSpec == null) return true;
                    float wx = orig + (gx + 0.5f) * tile;
                    float wz = orig + ((GridSize - 1) - gy + 0.5f) * tile;
                    return Mathf.Abs(wx) <= half - 8f && Mathf.Abs(wz) <= half - 8f;
                },
                elevationSteps: (gx, gy) =>
                {
                    if (ctrl == null || ctrl.CurrentSpec == null) return 0;
                    float wx = orig + (gx + 0.5f) * tile;
                    float wz = orig + ((GridSize - 1) - gy + 0.5f) * tile;
                    float fy = SecretPlanetSceneCatalog.SampleFloorY(ctrl.CurrentSpec, wx, wz);
                    return Mathf.RoundToInt(fy / StepMeters);
                },
                originX: orig,
                originZ: orig);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null && _ctrl.CurrentSpec != null ? _ctrl.CurrentSpec.DisplayNamePt : "PLANETA SECRETO";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectMinimapMarkers(into);
        }
    }

    public sealed class SecretPlanetSceneRuntimeController : MonoBehaviour
    {
        private const string ModalOwnerKey = "secret_planet_modal";
        private const string SecretIconsRoot = "Textures/UI/SecretPlanets/Icons/";
        private const string SecretRoot = "Textures/UI/SecretPlanets/";
        private const string StrikeIconPath = SecretIconsRoot + "icon_secret_strike";
        private const string BurstIconPath = SecretIconsRoot + "icon_secret_resonance_burst";
        private const string AegisIconPath = SecretIconsRoot + "icon_secret_aegis_guard";
        private const string ProfessionsIconPath = SecretIconsRoot + "icon_secret_professions";
        private const string PortalIconPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string AltarIconPath = SecretIconsRoot + "icon_secret_altar";
        private const string FallbackReturnIconPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string FallbackStrikeIconPath = "Textures/UI/Icons/icon_ui_warning_overload";
        private const string FallbackSpinIconPath = "Textures/UI/Icons/icon_ui_orbit_spin";
        private const string ConquestIconPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
        private const string CloseIconPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_close";
        private const string ModalFramePath = SecretRoot + "frame_secret_planet_modal";
        private const string ModalFrameFallbackPath = "Textures/UI/PlanetaryConquest/frame_conquest_modal_anu";
        private const string CardSlotFallbackPath = "Textures/UI/PlanetaryConquest/frame_conquest_card_slot";

        private const float StrikeMaxRangeMeters = 16.0f;
        private const float BurstMaxRangeMeters = 20.0f;

        [Header("Configuração da Cena")]
        public string DefaultPlanetId = SecretPlanetSceneCatalog.SanctuaryPlanetId;
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 10.6f;

        public SecretPlanetSceneSpec CurrentSpec { get; private set; }
        public Transform HeroTransform => _heroActor;
        public GameObject AltarObject => _altarGo;
        public GameObject GuardianObject => _guardianGo;
        public GameObject OrbitalPortalObject => _orbitalPortalGo;
        public GameObject ConquestGateObject => _conquestGateGo;
        public bool GuardianDefeated { get; private set; }
        public int GuardianHp { get; private set; }
        public int GuardianMaxHp { get; private set; }
        public int HeroResonance { get; private set; }
        public int HeroMaxResonance { get; private set; }
        public bool AltarClaimed { get; private set; }
        public int VisualGuardFailureCount { get; private set; }
        public bool UsedSharedAetherInteriorMaterial => _aetherInteriorTerrainMat != null;

        private GameSession _session;
        private readonly List<SecretPlanetInteractable> _interactables = new List<SecretPlanetInteractable>();
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private readonly List<Mesh> _runtimeMeshes = new List<Mesh>();
        private readonly List<Transform> _rotatingVisuals = new List<Transform>();
        private readonly List<Transform> _auroraRibbons = new List<Transform>();

        private Material _aetherInteriorTerrainMat;
        private GameObject _worldRoot;
        private GameObject _altarGo;
        private GameObject _guardianGo;
        private GameObject _guardianTelegraphRingGo;
        private Material _guardianTelegraphRingMat;
        private GameObject _guardianHitRingGo;
        private Material _guardianHitRingMat;
        private Light _guardianAuraLight;
        private GameObject _orbitalPortalGo;
        private GameObject _conquestGateGo;
        private Transform _skyPlanetSpinTarget;
        private Transform _runicSealTransform;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        private SecretPlanetInteractable _nearestInteractable;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private bool _modalOpen;
        private GameObject _dedicatedModalRootGo;
        private GameplayUiRuntime _gameplayUi;
        private KharDunHudMinimap _minimap;
        private SecretPlanetMinimapSceneSource _minimapSource;

        // Estado de combate contra o Guardião
        private float _sceneClock;
        private float _strikeCd;
        private float _burstCd;
        private float _guardCd;
        private float _guardBuffTimer;
        private float _guardianAttackTimer = 3.8f;
        private float _guardianTelegraphTimer;
        private float _guardianHitFlashTimer;
        private int _guardianAtk;
        private int _guardianLevel;
        private bool _guardianRewardsGranted;
        private bool _conquestLaunched;
        private string _statusLinePt = "";
        private string _statusLineEn = "";

        // HUD uGUI cósmico zero-emoji
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _zoneBannerText;
        private Text _zoneSubText;
        private GameObject _guardianPanelGo;
        private Text _guardianNameText;
        private Text _guardianHpText;
        private Image _guardianHpFill;
        private Text _heroResonanceText;
        private Image _heroResonanceFill;
        private Text _combatStatusText;
        private Button _strikeBtn;
        private Text _strikeBtnTxt;
        private Button _burstBtn;
        private Text _burstBtnTxt;
        private Button _guardBtn;
        private Text _guardBtnTxt;
        private Button _professionsBtn;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;

        private readonly Transform[] _heroIgnoreScratch = new Transform[1];
        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };

        private bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;
        private bool IsUiBlockingMovement =>
            _modalOpen
            || _conquestLaunched
            || (_gameplayUi != null && _gameplayUi.IsBlockingWorld())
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
            MainCamera.farClipPlane = Mathf.Max(EndlessHorizonVistaRules.MinFarClipMeters, 3600f);
            MainCamera.clearFlags = CameraClearFlags.SolidColor;
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null, string overridePlanetId = null)
        {
            if (_worldRoot != null && CurrentSpec != null && string.IsNullOrEmpty(overridePlanetId))
                return;

            CurrentSpec = ResolveSpec(overridePlanetId);
            if (CurrentSpec == null)
            {
                Debug.LogError($"[SecretPlanet] Spec não encontrada para DefaultPlanetId='{DefaultPlanetId}' / cena='{gameObject.scene.name}'.");
                return;
            }

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(11100);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.CurrentSaveSceneName = CurrentSpec.SceneName;
            _session.CurrentSaveLocationLabel = CurrentSpec.LocationLabelPt;
            _session.Galaxy?.GetPlanetOrSecret(CurrentSpec.PlanetId);
            StarMapSecretDiscovery.MarkDiscovered(CurrentSpec.PlanetId, _session);

            ResetEncounterState();
            BuildSecretPlanetWorld();
            SpawnHero();
            BuildHud();
            _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);

            if (Application.isPlaying)
            {
                GlobalOnlineChatOverlay.EnsureActive(_session);
                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    bgm.PlayBgm(ResolveBgmTrack(CurrentSpec.BgmTrackKey));
                }
            }

            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    CurrentSpec.PlanetId,
                    CurrentSpec.LocationLabelPt,
                    CurrentSpec.SceneName,
                    out _);
            }

            VisualGuardFailureCount = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "SecretPlanet_" + CurrentSpec.SceneName);
            ShowToast(LocalizationCatalog.T(
                $"{CurrentSpec.DisplayNamePt} - {CurrentSpec.SubtitlePt}",
                $"{CurrentSpec.DisplayNameEn} - {CurrentSpec.SubtitleEn}"), 4.6f);
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null || CurrentSpec == null) return;
            targetSession.UpdateLiveHeroPose(_heroActor.position.x, _heroActor.position.z, _heroActor.eulerAngles.y, CurrentSpec.SceneName);
            targetSession.CurrentSaveLocationLabel = CurrentSpec.LocationLabelPt;
        }

        private SecretPlanetSceneSpec ResolveSpec(string overridePlanetId)
        {
            if (!string.IsNullOrWhiteSpace(overridePlanetId)
                && SecretPlanetSceneCatalog.TryGetByPlanetId(overridePlanetId, out var byOverride))
                return byOverride;

            if (SecretPlanetSceneCatalog.TryGetBySceneName(gameObject.scene.name, out var byScene))
                return byScene;

            if (!string.IsNullOrWhiteSpace(DefaultPlanetId)
                && SecretPlanetSceneCatalog.TryGetByPlanetId(DefaultPlanetId, out var byDefault))
                return byDefault;

            SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetSceneCatalog.SanctuaryPlanetId, out var fallback);
            return fallback;
        }

        private void ResetEncounterState()
        {
            _sceneClock = 0f;
            _strikeCd = 0f;
            _burstCd = 0f;
            _guardCd = 0f;
            _guardBuffTimer = 0f;
            _guardianAttackTimer = 3.8f;
            _guardianTelegraphTimer = 0f;
            _guardianHitFlashTimer = 0f;
            _guardianRewardsGranted = false;
            _conquestLaunched = false;

            int heroLevel = ResolveMainHeroLevel();
            _guardianLevel = Mathf.Clamp(Mathf.Max(CurrentSpec.GuardianRecommendedLevel, heroLevel + 2), 1, 105);
            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_guardianLevel, MonsterCombatRank.UniqueBoss);

            bool classAlreadyUnlocked = !string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId)
                && _session?.SideQuests != null
                && _session.SideQuests.IsClassUnlocked(CurrentSpec.UnlocksArcanaClassId);
            bool relicAlreadyClaimed = _session != null && _session.HasClaimedSecretPlanetRelic(CurrentSpec.PlanetId);
            bool guardianAlreadyDefeated = _session != null && _session.IsSecretPlanetGuardianDefeated(CurrentSpec.PlanetId);

            AltarClaimed = classAlreadyUnlocked || relicAlreadyClaimed;
            GuardianDefeated = AltarClaimed || guardianAlreadyDefeated;
            _guardianRewardsGranted = guardianAlreadyDefeated || AltarClaimed;
            GuardianMaxHp = Mathf.Max(CurrentSpec.GuardianMaxHpBase, snap.MaxHp);
            GuardianHp = GuardianDefeated ? 0 : GuardianMaxHp;
            _guardianAtk = Mathf.Max(CurrentSpec.GuardianAtkBase, snap.Atk);

            HeroMaxResonance = Mathf.Max(180, 140 + heroLevel * 12);
            HeroResonance = HeroMaxResonance;

            if (GuardianDefeated)
            {
                _statusLinePt = $"{CurrentSpec.GuardianNamePt} pacificado. O altar está disponível [F].";
                _statusLineEn = $"{CurrentSpec.GuardianNameEn} pacified. The altar is ready [F].";
            }
            else
            {
                _statusLinePt = $"{CurrentSpec.GuardianNamePt} protege o altar. Use [ESPAÇO] Golpe, [E] Pulso e [Q] Égide.";
                _statusLineEn = $"{CurrentSpec.GuardianNameEn} guards the altar. Use [SPACE] Strike, [E] Burst, and [Q] Aegis.";
            }
        }

        private int ResolveMainHeroLevel()
        {
            var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            return leader != null ? Mathf.Max(1, leader.Level) : 10;
        }

        private void BuildSecretPlanetWorld()
        {
            ClearWorldObjects();
            _interactables.Clear();
            _rotatingVisuals.Clear();
            _auroraRibbons.Clear();
            _aetherInteriorTerrainMat = null;

            _worldRoot = new GameObject($"SecretPlanetWorld_{CurrentSpec.SceneName}");
            _worldRoot.transform.SetParent(transform, false);

            // Iluminação, atmosfera e neblina dedicadas
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = ToColor(CurrentSpec.FogColor);
            RenderSettings.fogDensity = CurrentSpec.FogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = ToColor(CurrentSpec.AmbientSkyColor);
            RenderSettings.ambientEquatorColor = ToColor(CurrentSpec.AmbientEquatorColor);
            RenderSettings.ambientGroundColor = ToColor(CurrentSpec.AmbientGroundColor);

            if (MainCamera != null)
            {
                MainCamera.backgroundColor = ToColor(CurrentSpec.SkyColor);
                MainCamera.clearFlags = CameraClearFlags.SolidColor;
                MainCamera.farClipPlane = Mathf.Max(EndlessHorizonVistaRules.MinFarClipMeters, 3600f);
            }

            var sunGo = new GameObject("SecretPlanet_KeySunLight");
            sunGo.transform.SetParent(_worldRoot.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(CurrentSpec.SunPitchDeg, CurrentSpec.SunYawDeg, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = ToColor(CurrentSpec.SunColor);
            sun.intensity = CurrentSpec.SunIntensity;
            sun.shadows = LightShadows.Soft;

            EndlessHorizonVistaController.Attach(_worldRoot.transform, CurrentSpec.HorizonBiome, Vector3.zero, false, true);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(
                _worldRoot.transform,
                "SecretPlanet_PostVolume",
                ResolvePostPreset(CurrentSpec.Atmosphere));

            // Terreno esculpido AAA (no Santuário do Éter: usa as texturas compartilhadas EXTERIOR = INTERIOR)
            BuildTerrain(_worldRoot.transform);

            // Mar de energia / lava / névoa abaixo do platô
            if (CurrentSpec.HasSeaOrLavaPlane)
                BuildHorizonEnergyPlane(_worldRoot.transform);

            // Planeta exterior no céu (garante EXTERIOR = INTERIOR visual imediato!)
            BuildExteriorPlanetLandmarkInSky(_worldRoot.transform);

            // Materiais compartilhados para props do Santuário do Éter
            Material sharedGold = null, sharedPlasma = null, sharedSeal = null;
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
                BuildSharedAetherAccentMaterials(out sharedGold, out sharedPlasma, out sharedSeal);

            // Props cênicos reais em disco
            var propsHost = new GameObject("SecretPlanet_ScenicProps");
            propsHost.transform.SetParent(_worldRoot.transform, false);
            for (int i = 0; i < CurrentSpec.ScenicProps.Count; i++)
            {
                var p = CurrentSpec.ScenicProps[i];
                float py = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, p.PosX, p.PosZ);
                var go = SpawnModelWithFallback(
                    propsHost.transform,
                    p.PropId,
                    p.PrimaryModelPath,
                    p.FallbackModelPath,
                    new Vector3(p.PosX, py, p.PosZ),
                    p.YawDegrees,
                    p.TargetHeightMeters,
                    p.SolidCollider,
                    ToColor(CurrentSpec.AccentColor));
                if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures && _aetherInteriorTerrainMat != null)
                    BindSanctumSharedMaterials(go, _aetherInteriorTerrainMat, sharedGold, sharedPlasma, sharedSeal);
            }

            // Auroras e selo rúnico (reaproveita secret_planet_plasma_ribbon e secret_planet_orbital_ring -> 7/7 texturas!)
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
                BuildAetherSharedSealAndAuroras(_worldRoot.transform);

            // 1. Altar / Relíquia [F]
            float altarY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.AltarX, CurrentSpec.AltarZ);
            _altarGo = SpawnModelWithFallback(
                _worldRoot.transform,
                $"Interact_Altar_{CurrentSpec.PlanetId}",
                CurrentSpec.AltarModelPath,
                CurrentSpec.AltarFallbackModelPath,
                new Vector3(CurrentSpec.AltarX, altarY, CurrentSpec.AltarZ),
                0f,
                CurrentSpec.AltarHeightMeters,
                solidCollider: true,
                fallbackTint: ToColor(CurrentSpec.SecondaryAccentColor));
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures && _aetherInteriorTerrainMat != null)
                BindSanctumSharedMaterials(_altarGo, _aetherInteriorTerrainMat, sharedGold, sharedPlasma, sharedSeal);
            AddPointLight(_altarGo.transform, "AltarGlow", new Vector3(0f, CurrentSpec.AltarHeightMeters * 0.85f, 0f), ToColor(CurrentSpec.AccentColor), 5.2f, 28f);
            AttachInteractable(_altarGo, SecretPlanetInteractKind.Altar, $"altar_{CurrentSpec.PlanetId}", CurrentSpec.AltarTitlePt, CurrentSpec.AltarTitleEn, 5.2f);

            // 2. Guardião Chefe [F]
            float guardianY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.GuardianX, CurrentSpec.GuardianZ);
            _guardianGo = SpawnModelWithFallback(
                _worldRoot.transform,
                $"Interact_Guardian_{CurrentSpec.PlanetId}",
                CurrentSpec.GuardianModelPath,
                CurrentSpec.GuardianFallbackModelPath,
                new Vector3(CurrentSpec.GuardianX, guardianY, CurrentSpec.GuardianZ),
                180f,
                CurrentSpec.GuardianHeightMeters,
                solidCollider: false,
                fallbackTint: ToColor(CurrentSpec.AccentColor));
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures && _aetherInteriorTerrainMat != null)
                BindSanctumSharedMaterials(_guardianGo, _aetherInteriorTerrainMat, sharedGold, sharedPlasma, sharedSeal);
            if (GuardianDefeated)
                _guardianGo.transform.localScale = Vector3.one * 0.72f;
            _guardianAuraLight = AddPointLight(_guardianGo.transform, "GuardianAura", new Vector3(0f, CurrentSpec.GuardianHeightMeters * 0.65f, 0f), ToColor(CurrentSpec.SecondaryAccentColor), 4.0f, 22f);

            // Aneis de telegraph de ataque e VFX de impacto no Guardiao
            _guardianTelegraphRingMat = CreateThemedLitMaterial("GuardianTelegraphRingMat", new Color(1f, 0.24f, 0.16f, 0.9f), 0f, 0.2f, new Color(1.6f, 0.25f, 0.12f));
            _guardianTelegraphRingGo = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            _guardianTelegraphRingGo.name = "GuardianTelegraphRing";
            var tCol = _guardianTelegraphRingGo.GetComponent<Collider>(); if (tCol != null) DestroySafe(tCol);
            _guardianTelegraphRingGo.transform.SetParent(_guardianGo.transform, false);
            _guardianTelegraphRingGo.transform.localPosition = new Vector3(0f, 0.12f, 0f);
            _guardianTelegraphRingGo.transform.localScale = new Vector3(5.5f, 0.04f, 5.5f);
            var tmr = _guardianTelegraphRingGo.GetComponent<MeshRenderer>();
            if (tmr != null) { tmr.sharedMaterial = _guardianTelegraphRingMat; tmr.shadowCastingMode = ShadowCastingMode.Off; }
            _guardianTelegraphRingGo.SetActive(false);

            _guardianHitRingMat = CreateThemedLitMaterial("GuardianHitRingMat", new Color(0.55f, 0.96f, 1f, 0.95f), 0f, 0.2f, new Color(0.65f, 1.4f, 1.8f));
            _guardianHitRingGo = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            _guardianHitRingGo.name = "GuardianHitRing";
            var hCol = _guardianHitRingGo.GetComponent<Collider>(); if (hCol != null) DestroySafe(hCol);
            _guardianHitRingGo.transform.SetParent(_guardianGo.transform, false);
            _guardianHitRingGo.transform.localPosition = new Vector3(0f, 0.20f, 0f);
            _guardianHitRingGo.transform.localScale = new Vector3(3.2f, 0.05f, 3.2f);
            var hmr = _guardianHitRingGo.GetComponent<MeshRenderer>();
            if (hmr != null) { hmr.sharedMaterial = _guardianHitRingMat; hmr.shadowCastingMode = ShadowCastingMode.Off; }
            _guardianHitRingGo.SetActive(false);

            AttachInteractable(_guardianGo, SecretPlanetInteractKind.Guardian, $"guardian_{CurrentSpec.PlanetId}", CurrentSpec.GuardianNamePt, CurrentSpec.GuardianNameEn, 6.2f);

            // 3. Portal Orbital de retorno ao Espaço / Mapa Estelar [F]
            float portalY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.OrbitalPortalX, CurrentSpec.OrbitalPortalZ);
            _orbitalPortalGo = SpawnModelWithFallback(
                _worldRoot.transform,
                $"Interact_OrbitalPortal_{CurrentSpec.PlanetId}",
                CurrentSpec.OrbitalPortalModelPath,
                CurrentSpec.OrbitalPortalFallbackModelPath,
                new Vector3(CurrentSpec.OrbitalPortalX, portalY, CurrentSpec.OrbitalPortalZ),
                0f,
                CurrentSpec.OrbitalPortalHeightMeters,
                solidCollider: true,
                fallbackTint: new Color(0.32f, 0.84f, 1.00f));
            AddPointLight(_orbitalPortalGo.transform, "OrbitalPortalGlow", new Vector3(0f, 3.8f, 0f), new Color(0.36f, 0.84f, 1.00f), 4.2f, 26f);
            AttachInteractable(_orbitalPortalGo, SecretPlanetInteractKind.OrbitalPortal, "orbital_portal",
                "Portal Orbital (Retornar ao Espaço)", "Orbital Portal (Return to Space)", 5.8f);

            // 4. Portão de Conquista Planetária RTS [F] (nos 4 cosmos_planet_*)
            if (CurrentSpec.SupportsPlanetaryConquestRts)
            {
                float gateY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.ConquestGateX, CurrentSpec.ConquestGateZ);
                _conquestGateGo = SpawnModelWithFallback(
                    _worldRoot.transform,
                    $"Interact_ConquestGate_{CurrentSpec.PlanetId}",
                    CurrentSpec.ConquestGateModelPath,
                    CurrentSpec.ConquestGateFallbackModelPath,
                    new Vector3(CurrentSpec.ConquestGateX, gateY, CurrentSpec.ConquestGateZ),
                    -45f,
                    CurrentSpec.ConquestGateHeightMeters,
                    solidCollider: true,
                    fallbackTint: new Color(1.00f, 0.38f, 0.24f));
                AddPointLight(_conquestGateGo.transform, "ConquestGateGlow", new Vector3(0f, 4.2f, 0f), new Color(1.00f, 0.38f, 0.20f), 4.8f, 30f);
                AttachInteractable(_conquestGateGo, SecretPlanetInteractKind.ConquestGate, $"conquest_gate_{CurrentSpec.PlanetId}",
                    $"Portão de Conquista RTS: {CurrentSpec.DisplayNamePt}",
                    $"RTS Conquest Gate: {CurrentSpec.DisplayNameEn}", 6.4f);
            }
        }

        private void BuildTerrain(Transform parent)
        {
            float size = CurrentSpec.WorldHalfExtentMeters * 2f;
            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
            {
                _aetherInteriorTerrainMat = SecretPlanetMaterialFactory.CreateInteriorTerrainMaterial(null);
                if (_aetherInteriorTerrainMat != null)
                {
                    if (_aetherInteriorTerrainMat.HasProperty("_SunWorldPos"))
                        _aetherInteriorTerrainMat.SetVector("_SunWorldPos", new Vector4(40f, 65f, 35f, 1f));
                    _runtimeMaterials.Add(_aetherInteriorTerrainMat);
                }

                OpenWorldTerrainMeshBuilder.BuildChunkedTerrain(
                    parent: parent,
                    namePrefix: "SecretAether_Terrain",
                    sizeMeters: size,
                    sampleVisualY: (x, z) => SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, x, z),
                    sampleVertexColor: null,
                    uvMetersPerTile: 24f,
                    albedoTexPath: SecretPlanetBiomeRegistry.CrustAlbedoPath,
                    normalTexPath: SecretPlanetBiomeRegistry.CrustNormalPath,
                    metallic: 0.18f,
                    smoothness: 0.56f,
                    tint: Color.white,
                    skipChunkPredicate: null,
                    chunksPerSide: 4,
                    quadsPerChunk: 32,
                    addMeshColliders: false,
                    originOffsetX: 0f,
                    originOffsetZ: 0f,
                    customMaterialOverride: _aetherInteriorTerrainMat);
                return;
            }

            var cfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = $"Mat_{CurrentSpec.SceneName}_Terrain",
                LayerAlbedoPaths = CurrentSpec.TerrainLayerAlbedoPaths,
                LayerNormalPaths = CurrentSpec.TerrainLayerNormalPaths,
                LayerTints = ToColorArray(CurrentSpec.TerrainLayerTints),
                LayerScales = CurrentSpec.TerrainLayerScales,
                LayerSmoothness = CurrentSpec.TerrainLayerSmoothness,
                EmissiveColor = ToColor(CurrentSpec.AccentColor),
                EmissiveIntensity = CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.VolcanicCaldera ? 0.55f : 0.36f,
                EmissivePulseSpeed = 1.15f,
                WetSmoothness = 0.86f,
                WetDarken = 0.24f,
                MacroStrength = 0.22f,
                HeightBlendContrast = 1.6f,
                TriplanarStartSlope = 0.32f,
                TriplanarSharpness = 3.8f,
                NormalStrength = 1.05f,
                SplatResolution = 256,
                WorldSizeMeters = size
            };

            PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                parent,
                $"Secret_{CurrentSpec.SceneName}_Terrain",
                sizeMeters: size,
                sampleVisualY: (x, z) => SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, x, z),
                sampleSoil: (x, z, y, slope) => SecretPlanetSceneCatalog.ComputeSoilWeights(CurrentSpec, x, z, y, slope),
                cfg: cfg,
                chunksPerSide: 4,
                quadsPerChunk: 32,
                addMeshColliders: false);
        }

        private void BuildHorizonEnergyPlane(Transform parent)
        {
            var plane = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Plane);
            plane.name = $"SecretPlanet_EnergySea_{CurrentSpec.SceneName}";
            var col = plane.GetComponent<Collider>();
            if (col != null) DestroySafe(col);
            plane.transform.SetParent(parent, false);
            plane.transform.position = new Vector3(0f, CurrentSpec.SeaOrLavaLevelY, 0f);
            plane.transform.localScale = new Vector3(120f, 1f, 120f);

            Color c = ToColor(CurrentSpec.SeaOrLavaColor);
            var mat = CreateThemedLitMaterial(
                $"Mat_{CurrentSpec.SceneName}_Sea",
                c,
                metallic: 0.20f,
                smoothness: 0.84f,
                emission: c * (CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.VolcanicCaldera ? 1.45f : 0.45f),
                albedoPath: CurrentSpec.UsesSharedAetherExteriorInteriorTextures
                    ? SecretPlanetBiomeRegistry.PlasmaCorePath
                    : "Textures/PBR/ground_pbr_06_liquid_aether_shallows");
            if (mat.HasProperty("_BaseMap")) mat.SetTextureScale("_BaseMap", new Vector2(28f, 28f));
            var mr = plane.GetComponent<MeshRenderer>();
            if (mr != null)
            {
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private void BuildExteriorPlanetLandmarkInSky(Transform parent)
        {
            var skyRoot = new GameObject($"SecretPlanet_SkyLandmark_{CurrentSpec.PlanetId}");
            skyRoot.transform.SetParent(parent, false);
            skyRoot.transform.position = new Vector3(68f, 118f, 195f);

            var visual = SpawnModelWithFallback(
                skyRoot.transform,
                "ExteriorPlanetMesh",
                CurrentSpec.ExteriorPlanetModelPath,
                CurrentSpec.ExteriorPlanetFallbackModelPath,
                skyRoot.transform.position,
                18f,
                targetHeight: 84f,
                solidCollider: false,
                fallbackTint: ToColor(CurrentSpec.AccentColor));
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(14f, 0f, 18f);
            _skyPlanetSpinTarget = visual.transform;

            if (CurrentSpec.UsesSharedAetherExteriorInteriorTextures)
            {
                var sunAnchor = new GameObject("TempSunRef").transform;
                sunAnchor.position = new Vector3(-160f, 220f, -120f);
                var extMat = SecretPlanetMaterialFactory.CreateExteriorMaterial(sunAnchor, null);
                DestroySafe(sunAnchor.gameObject);
                if (extMat != null)
                {
                    _runtimeMaterials.Add(extMat);
                    ApplySingleMaterial(visual, extMat);
                }

                Mesh bandMesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radius: 52f, height: 22f, segments: 48);
                _runtimeMeshes.Add(bandMesh);
                var ribMat = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(0.15f, 1.9f);
                if (ribMat != null) _runtimeMaterials.Add(ribMat);
                var ribGo = CreateMeshObject("SkyPlanet_PlasmaRibbon", skyRoot.transform, bandMesh, ribMat);
                ribGo.transform.localRotation = Quaternion.Euler(22f, -20f, 12f);
                _rotatingVisuals.Add(ribGo.transform);

                var ringMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.65f);
                if (ringMat != null) _runtimeMaterials.Add(ringMat);
                var ringGo = CreateMeshObject("SkyPlanet_OrbitalRing", skyRoot.transform, BuildQuadMesh("SkyRingQuad"), ringMat);
                ringGo.transform.localRotation = Quaternion.Euler(70f, -12f, 0f);
                ringGo.transform.localScale = Vector3.one * 126f;
                _rotatingVisuals.Add(ringGo.transform);
            }
            else if (CurrentSpec.SharedTexturePaths != null && CurrentSpec.SharedTexturePaths.Length > 0)
            {
                string albedo = CurrentSpec.SharedTexturePaths.Length > 0 ? CurrentSpec.SharedTexturePaths[0] : null;
                string normal = CurrentSpec.SharedTexturePaths.Length > 1 ? CurrentSpec.SharedTexturePaths[1] : null;
                string emissive = CurrentSpec.SharedTexturePaths.Length > 2 ? CurrentSpec.SharedTexturePaths[2] : null;
                var planetMat = CreateThemedLitMaterial(
                    $"Mat_SkyPlanet_{CurrentSpec.PlanetId}",
                    Color.white,
                    metallic: 0.12f,
                    smoothness: 0.52f,
                    emission: ToColor(CurrentSpec.AccentColor) * 0.45f,
                    albedoPath: albedo,
                    normalPath: normal,
                    emissivePath: emissive);
                ApplySingleMaterial(visual, planetMat);
            }
        }

        private void BuildSharedAetherAccentMaterials(out Material goldMat, out Material plasmaMat, out Material sealMat)
        {
            goldMat = CreateThemedLitMaterial(
                "Mat_SecretAether_Gold",
                new Color(0.98f, 0.80f, 0.36f, 1f),
                metallic: 0.88f,
                smoothness: 0.72f,
                emission: new Color(0.32f, 0.24f, 0.08f),
                albedoPath: SecretPlanetBiomeRegistry.CrustAlbedoPath,
                normalPath: SecretPlanetBiomeRegistry.CrustNormalPath);

            plasmaMat = CreateThemedLitMaterial(
                "Mat_SecretAether_Plasma",
                new Color(0.92f, 0.42f, 1.00f, 1f),
                metallic: 0.15f,
                smoothness: 0.82f,
                emission: new Color(1.35f, 0.58f, 1.75f),
                albedoPath: SecretPlanetBiomeRegistry.PlasmaCorePath,
                emissivePath: SecretPlanetBiomeRegistry.FlowEnergyPath);

            sealMat = CreateThemedLitMaterial(
                "Mat_SecretAether_Seal",
                new Color(1.00f, 0.88f, 0.56f, 1f),
                metallic: 0.35f,
                smoothness: 0.78f,
                emission: new Color(1.35f, 1.00f, 0.38f),
                albedoPath: SecretPlanetBiomeRegistry.OrbitalRingPath,
                emissivePath: SecretPlanetBiomeRegistry.OrbitalRingPath);
        }

        private void BuildAetherSharedSealAndAuroras(Transform parent)
        {
            float altarY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.AltarX, CurrentSpec.AltarZ);
            var sealMat = SecretPlanetMaterialFactory.CreateOrbitalRingMaterial(1.85f);
            if (sealMat != null) _runtimeMaterials.Add(sealMat);
            var sealGo = CreateMeshObject("SecretAether_ArchonRunicSeal", parent, BuildQuadMesh("ArchonSealQuad"), sealMat);
            sealGo.transform.position = new Vector3(CurrentSpec.AltarX, altarY + 0.12f, CurrentSpec.AltarZ);
            sealGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            sealGo.transform.localScale = new Vector3(11.5f, 11.5f, 1f);
            _runicSealTransform = sealGo.transform;

            float[] radii = { 26f, 32f };
            float[] heights = { 12f, 15f };
            for (int i = 0; i < 2; i++)
            {
                Mesh mesh = SecretPlanetMaterialFactory.BuildOpenCylinderRibbonMesh(radii[i], heights[i], 48);
                _runtimeMeshes.Add(mesh);
                var mat = SecretPlanetMaterialFactory.CreatePlasmaRibbonMaterial(i == 0 ? 0.14f : -0.11f, i == 0 ? 1.85f : 1.40f);
                if (mat != null) _runtimeMaterials.Add(mat);
                var aurora = CreateMeshObject($"SecretAether_SkyAurora_{i + 1}", parent, mesh, mat);
                aurora.transform.position = new Vector3(0f, 16f + i * 5f, 0f);
                aurora.transform.rotation = Quaternion.Euler(i == 0 ? 7f : -9f, i * 42f, i == 0 ? -5f : 6f);
                _auroraRibbons.Add(aurora.transform);
            }
        }

        private void SpawnHero()
        {
            float sy = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.SpawnX, CurrentSpec.SpawnZ);
            _floorY = sy;
            Vector3 spawnPos = new Vector3(CurrentSpec.SpawnX, sy, CurrentSpec.SpawnZ);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, 0f, _session, null, false, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = $"Hero_{CurrentSpec.SceneName}";
                _heroActor.position = new Vector3(spawnPos.x, sy + _heroRig.FootOffsetY, spawnPos.z);
            }
            else
            {
                var fb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = $"Hero_{CurrentSpec.SceneName}";
                fb.transform.position = spawnPos + Vector3.up;
                var mr = fb.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.sharedMaterial = CreateThemedLitMaterial("HeroFallback", new Color(0.28f, 0.72f, 1.00f), 0.3f, 0.6f, new Color(0.10f, 0.34f, 0.56f));
                _heroActor = fb.transform;
            }
        }

        private void AttachInteractable(GameObject go, SecretPlanetInteractKind kind, string id, string namePt, string nameEn, float radius)
        {
            var inter = go.AddComponent<SecretPlanetInteractable>();
            inter.Kind = kind;
            inter.InteractableId = id;
            inter.DisplayNamePt = namePt;
            inter.DisplayNameEn = nameEn;
            inter.SearchRadiusMeters = radius;
            _interactables.Add(inter);
        }

        private GameObject SpawnModelWithFallback(
            Transform parent,
            string objName,
            string primaryPath,
            string fallbackPath,
            Vector3 worldPos,
            float yawDeg,
            float targetHeight,
            bool solidCollider,
            Color fallbackTint)
        {
            var root = new GameObject(objName);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            GameObject prefab = !string.IsNullOrEmpty(primaryPath) ? Resources.Load<GameObject>(primaryPath) : null;
            if (prefab == null && !string.IsNullOrEmpty(fallbackPath))
                prefab = Resources.Load<GameObject>(fallbackPath);

            if (prefab != null)
            {
                var inst = Instantiate(prefab, root.transform);
                inst.name = objName + "_Model";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true))
                    DestroySafe(c);
                SanitizeMaterials(inst, fallbackTint);
                NormalizeAndGround(inst, targetHeight, targetHeight < 30f ? 20f : 0f);
            }
            else
            {
                // Fallback esculpido colorido com material URP/Lit (nunca caixa cinza!)
                var crystal = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                crystal.name = objName + "_FallbackCrystal";
                var col = crystal.GetComponent<Collider>();
                if (col != null) DestroySafe(col);
                crystal.transform.SetParent(root.transform, false);
                float h = Mathf.Max(1.0f, targetHeight);
                crystal.transform.localScale = new Vector3(h * 0.34f, h * 0.5f, h * 0.34f);
                crystal.transform.localPosition = new Vector3(0f, h * 0.5f, 0f);
                var mr = crystal.GetComponent<MeshRenderer>();
                if (mr != null)
                    mr.sharedMaterial = CreateThemedLitMaterial("Fallback_" + objName, fallbackTint, 0.45f, 0.72f, fallbackTint * 0.45f);
            }

            if (solidCollider)
            {
                var box = root.AddComponent<BoxCollider>();
                float w = Mathf.Clamp(targetHeight * 0.45f, 1.0f, 3.6f);
                float h = Mathf.Max(1.4f, targetHeight * 0.85f);
                box.size = new Vector3(w, h, w);
                box.center = new Vector3(0f, h * 0.5f, 0f);
            }

            return root;
        }

        private void SanitizeMaterials(GameObject inst, Color fallbackTint)
        {
            if (inst == null) return;
            var fallback = CreateThemedLitMaterial("SanitizedFallback", fallbackTint, 0.42f, 0.62f, fallbackTint * 0.25f);
            foreach (var ren in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallback;
                    continue;
                }
                bool dirty = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || InteractableVisualGuard.IsErrorShader(mats[i].shader))
                    {
                        mats[i] = fallback;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }
            AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, CurrentSpec != null ? CurrentSpec.SceneName : "SecretPlanet");
        }

        private static void NormalizeAndGround(GameObject inst, float targetHeight, float maxHorizontalExtent = 0f)
        {
            if (inst == null || targetHeight <= 0.1f) return;
            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;

            Bounds combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float currentH = Mathf.Max(0.05f, combined.size.y);
            float scale = Mathf.Clamp(targetHeight / currentH, 0.05f, 60f);
            float currentHoriz = Mathf.Max(combined.size.x, combined.size.z);
            if (maxHorizontalExtent > 0.5f && currentHoriz * scale > maxHorizontalExtent)
                scale = maxHorizontalExtent / Mathf.Max(0.05f, currentHoriz);
            inst.transform.localScale *= scale;

            combined = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                combined.Encapsulate(renderers[i].bounds);

            float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
            Vector3 p = inst.transform.position;
            p.y += parentY - combined.min.y;
            inst.transform.position = p;
        }

        private void BindSanctumSharedMaterials(GameObject root, Material terrainMat, Material goldMat, Material plasmaMat, Material sealMat)
        {
            if (root == null) return;
            foreach (var ren in root.GetComponentsInChildren<Renderer>(true))
            {
                if (ren == null) continue;
                var orig = ren.sharedMaterials;
                int len = Mathf.Max(1, orig != null ? orig.Length : 1);
                var bound = new Material[len];
                for (int i = 0; i < len; i++)
                {
                    string slot = (orig != null && i < orig.Length && orig[i] != null) ? orig[i].name : "";
                    if (slot.IndexOf("AetherGold", StringComparison.OrdinalIgnoreCase) >= 0 && goldMat != null) bound[i] = goldMat;
                    else if (slot.IndexOf("PlasmaCore", StringComparison.OrdinalIgnoreCase) >= 0 && plasmaMat != null) bound[i] = plasmaMat;
                    else if (slot.IndexOf("OrbitalSeal", StringComparison.OrdinalIgnoreCase) >= 0 && sealMat != null) bound[i] = sealMat;
                    else bound[i] = terrainMat;
                }
                ren.sharedMaterials = bound;
                ren.enabled = true;
            }
        }

        private Material CreateThemedLitMaterial(
            string name,
            Color baseColor,
            float metallic,
            float smoothness,
            Color? emission = null,
            string albedoPath = null,
            string normalPath = null,
            string emissivePath = null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                         ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                         ?? Shader.Find("Standard")
                         ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            mat.color = baseColor;
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);

            if (!string.IsNullOrEmpty(albedoPath))
            {
                var tex = Resources.Load<Texture2D>(albedoPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    mat.mainTexture = tex;
                }
            }
            if (!string.IsNullOrEmpty(normalPath))
            {
                var nTex = Resources.Load<Texture2D>(normalPath);
                if (nTex != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", nTex);
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.0f);
                }
            }
            if (emission.HasValue || !string.IsNullOrEmpty(emissivePath))
            {
                mat.EnableKeyword("_EMISSION");
                if (!string.IsNullOrEmpty(emissivePath))
                {
                    var eTex = Resources.Load<Texture2D>(emissivePath);
                    if (eTex != null && mat.HasProperty("_EmissionMap"))
                        mat.SetTexture("_EmissionMap", eTex);
                }
                if (mat.HasProperty("_EmissionColor"))
                    mat.SetColor("_EmissionColor", emission ?? Color.white);
            }
            _runtimeMaterials.Add(mat);
            return mat;
        }

        private GameObject CreateMeshObject(string name, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private Mesh BuildQuadMesh(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            };
            mesh.normals = new[] { Vector3.back, Vector3.back, Vector3.back, Vector3.back };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            mesh.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            mesh.RecalculateBounds();
            _runtimeMeshes.Add(mesh);
            return mesh;
        }

        private static void ApplySingleMaterial(GameObject root, Material mat)
        {
            if (root == null || mat == null) return;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                int len = Mathf.Max(1, r.sharedMaterials != null ? r.sharedMaterials.Length : 1);
                var arr = new Material[len];
                for (int i = 0; i < len; i++) arr[i] = mat;
                r.sharedMaterials = arr;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
            }
        }

        // =========================================================================
        // UPDATE: LOCOMOÇÃO, CÂMERA ORBITAL, COMBATE & INTERAÇÃO [F]
        // =========================================================================
        private void Update()
        {
            if (_heroActor == null || CurrentSpec == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            _sceneClock += dt;

            TickToast(dt);
            TickAmbientAnimations(dt);
            TickGuardianCombat(dt);

            var kb = Keyboard.current;
            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput();
                TickLocomotion(dt);
                TickInteraction(dt, kb);
                if (!GuardianDefeated && kb != null)
                {
                    if (kb.spaceKey.wasPressedThisFrame) PerformStrike();
                    if (kb.eKey.wasPressedThisFrame) PerformResonanceBurst();
                    if (kb.qKey.wasPressedThisFrame) PerformAegisGuard();
                }
            }
            else
            {
                _worldPrompt.Hide(dt);
                if (_modalOpen && kb != null && kb.escapeKey.wasPressedThisFrame) CloseModal();
            }

            UpdateCamera();
            RefreshHud(dt);
        }

        private void TickAmbientAnimations(float dt)
        {
            if (_skyPlanetSpinTarget != null)
                _skyPlanetSpinTarget.Rotate(Vector3.up, 3.2f * dt, Space.Self);
            if (_runicSealTransform != null)
                _runicSealTransform.Rotate(Vector3.forward, 11f * dt, Space.Self);
            for (int i = 0; i < _auroraRibbons.Count; i++)
                if (_auroraRibbons[i] != null)
                    _auroraRibbons[i].Rotate(Vector3.up, (i == 0 ? 7f : -5.5f) * dt, Space.Self);
            for (int i = 0; i < _rotatingVisuals.Count; i++)
                if (_rotatingVisuals[i] != null)
                    _rotatingVisuals[i].Rotate(Vector3.up, (i == 0 ? 10f : -7f) * dt, Space.Self);
        }

        private void TickGuardianCombat(float dt)
        {
            if (_strikeCd > 0f) _strikeCd = Mathf.Max(0f, _strikeCd - dt);
            if (_burstCd > 0f) _burstCd = Mathf.Max(0f, _burstCd - dt);
            if (_guardCd > 0f) _guardCd = Mathf.Max(0f, _guardCd - dt);
            if (_guardBuffTimer > 0f) _guardBuffTimer = Mathf.Max(0f, _guardBuffTimer - dt);
            if (_guardianHitFlashTimer > 0f) _guardianHitFlashTimer = Mathf.Max(0f, _guardianHitFlashTimer - dt);

            if (_guardianGo != null && !GuardianDefeated)
            {
                float hoverY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, CurrentSpec.GuardianX, CurrentSpec.GuardianZ);
                float bob = CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.AetherSanctum
                    || CurrentSpec.Atmosphere == SecretPlanetAtmosphereKind.DraconicCitadel
                    ? Mathf.Sin(_sceneClock * 2.1f) * 0.25f
                    : 0f;
                float lunge = _guardianTelegraphTimer > 0f ? Mathf.Sin(_sceneClock * 18f) * 0.35f : 0f;
                _guardianGo.transform.position = new Vector3(
                    CurrentSpec.GuardianX + Mathf.Sin(_sceneClock * 0.55f) * 2.6f,
                    hoverY + bob,
                    CurrentSpec.GuardianZ + lunge);

                if (_heroActor != null)
                {
                    Vector3 look = _heroActor.position - _guardianGo.transform.position;
                    look.y = 0f;
                    if (look.sqrMagnitude > 0.01f)
                        _guardianGo.transform.rotation = Quaternion.LookRotation(look.normalized, Vector3.up);
                }

                float hitScale = _guardianHitFlashTimer > 0f ? 1.08f : 1.0f;
                _guardianGo.transform.localScale = Vector3.one * hitScale;

                if (_guardianTelegraphRingGo != null)
                {
                    bool teleOn = _guardianTelegraphTimer > 0f;
                    _guardianTelegraphRingGo.SetActive(teleOn);
                    if (teleOn)
                    {
                        float p = Mathf.Clamp01(1f - _guardianTelegraphTimer / 1.15f);
                        float rad = Mathf.Lerp(4.0f, 11.5f, p);
                        _guardianTelegraphRingGo.transform.localScale = new Vector3(rad, 0.04f, rad);
                    }
                }
                if (_guardianHitRingGo != null)
                {
                    bool hitOn = _guardianHitFlashTimer > 0f;
                    _guardianHitRingGo.SetActive(hitOn);
                    if (hitOn)
                    {
                        float hp = Mathf.Clamp01(1f - _guardianHitFlashTimer / 0.28f);
                        float rad = Mathf.Lerp(2.8f, 8.2f, hp);
                        _guardianHitRingGo.transform.localScale = new Vector3(rad, 0.06f, rad);
                    }
                }
                if (_guardianAuraLight != null)
                {
                    _guardianAuraLight.intensity = _guardianHitFlashTimer > 0f ? 8.5f
                        : _guardianTelegraphTimer > 0f ? (5.5f + Mathf.Sin(_sceneClock * 18f) * 2.5f)
                        : 4.0f;
                    _guardianAuraLight.color = _guardianTelegraphTimer > 0f
                        ? new Color(1f, 0.22f, 0.14f)
                        : ToColor(CurrentSpec.SecondaryAccentColor);
                }

                // Só ataca ativamente quando o herói entra na arena próxima
                float heroDist = _heroActor != null ? Vector3.Distance(_heroActor.position, _guardianGo.transform.position) : 99f;
                if (heroDist < 22f && !IsUiBlockingMovement)
                {
                    if (_guardianTelegraphTimer > 0f)
                    {
                        _guardianTelegraphTimer -= dt;
                        if (_guardianTelegraphTimer <= 0f)
                        {
                            float mult = _guardBuffTimer > 0f ? 0.25f : 1.0f;
                            int dmg = Mathf.Max(6, Mathf.RoundToInt(_guardianAtk * 0.68f * mult));
                            HeroResonance = Mathf.Max(0, HeroResonance - dmg);
                            if (HeroResonance <= 0)
                            {
                                HeroResonance = Mathf.Max(40, HeroMaxResonance / 2);
                                _statusLinePt = "Ressonância restaurada pelo núcleo! Use [Q] Égide antes do golpe forte.";
                                _statusLineEn = "Resonance stabilized by the core! Raise [Q] Aegis before heavy strikes.";
                            }
                            else
                            {
                                _statusLinePt = $"{CurrentSpec.GuardianNamePt} desferiu pulso de {dmg} dano!";
                                _statusLineEn = $"{CurrentSpec.GuardianNameEn} unleashed a {dmg} damage pulse!";
                            }
                            _guardianAttackTimer = 4.2f;
                        }
                    }
                    else
                    {
                        _guardianAttackTimer -= dt;
                        if (_guardianAttackTimer <= 0f)
                        {
                            _guardianTelegraphTimer = 1.15f;
                            _statusLinePt = $"ALERTA: {CurrentSpec.GuardianNamePt} carrega ataque! Use [Q] ou [E]!";
                            _statusLineEn = $"ALERT: {CurrentSpec.GuardianNameEn} is charging an attack! Use [Q] or [E]!";
                        }
                    }
                }
            }
        }

        private void TickCameraOrbitInput()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;
            if (mouse.rightButton.isPressed)
            {
                Vector2 pos = mouse.position.ReadValue();
                if (_orbitDragging)
                {
                    Vector2 d = pos - _lastPointer;
                    OrbitYawDegrees += d.x * 0.24f;
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - d.y * 0.18f, 8f, 60f);
                }
                _orbitDragging = true;
                _lastPointer = pos;
            }
            else _orbitDragging = false;

            if (!UIInputBlocker.IsWorldPointerBlocked)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - s * 0.012f, 5.5f, 22f);
            }
        }

        private void TickLocomotion(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            Vector3 wish = move.sqrMagnitude > 0.01f
                ? (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized
                : Vector3.zero;

            Vector3 cur = _heroActor.position;
            if (wish.sqrMagnitude > 0.001f)
            {
                float stepLen = HeroMoveSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f) * dt;
                float dx = wish.x * stepLen;
                float dz = wish.z * stepLen;
                if (TryStepCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.x + dx); cur.z = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.z + dz); _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.x + dx); _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepCandidate(cur, cur.x, cur.z + dz, out float yZ))
                { cur.z = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, cur.z + dz); _floorY = yZ; }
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
                        if (TryStepCandidate(cur, rx, rz, out float ry))
                        { cur.x = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, rx); cur.z = SecretPlanetSceneCatalog.ClampToPlayableBounds(CurrentSpec, rz); _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));
            }
            cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
            _heroActor.position = cur;
            var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
            animCtrl?.SetExplorationLocomotion(wish.sqrMagnitude > 0.01f ? (sprint ? 1f : 0.65f) : 0f, sprint, _floorY, dt);
        }

        private bool TryStepCandidate(Vector3 cur, float candX, float candZ, out float floorY)
        {
            float half = CurrentSpec.WorldHalfExtentMeters - 10f;
            if (Mathf.Abs(candX) > half || Mathf.Abs(candZ) > half)
            {
                floorY = _floorY;
                return false;
            }
            floorY = SecretPlanetSceneCatalog.SampleFloorY(CurrentSpec, candX, candZ);
            if (Mathf.Abs(floorY - _floorY) > 3.2f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(floorY - _floorY) <= 0.75f ? floorY : _floorY;
            return !CharacterCollisionSweep.IsMoveBlockedBySolid(
                new Vector3(cur.x, _floorY, cur.z),
                new Vector3(candX, floorY, candZ),
                sweepY,
                CharacterCollisionSweep.DefaultRadius,
                CharacterCollisionSweep.DefaultHeight,
                0.75f,
                _heroIgnoreScratch);
        }

        private void TickInteraction(float dt, Keyboard kb)
        {
            _nearestInteractable = null;
            float best = float.MaxValue;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(_heroActor.position, st.transform.position);
                if (d <= st.SearchRadiusMeters && d < best)
                {
                    best = d;
                    _nearestInteractable = st;
                }
            }

            if (_nearestInteractable != null)
            {
                string lbl = IsEnglish ? _nearestInteractable.DisplayNameEn : _nearestInteractable.DisplayNamePt;
                _worldPrompt.Tick(
                    MainCamera,
                    _nearestInteractable.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(lbl, false),
                    true,
                    dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
            }

            if (kb != null && kb.fKey.wasPressedThisFrame && _nearestInteractable != null)
                HandleInteractable(_nearestInteractable);
        }

        private void HandleInteractable(SecretPlanetInteractable inter)
        {
            if (inter == null) return;
            switch (inter.Kind)
            {
                case SecretPlanetInteractKind.Altar:
                    TryAttuneAltar();
                    break;
                case SecretPlanetInteractKind.Guardian:
                    if (!GuardianDefeated) PerformStrike();
                    else ShowToast(IsEnglish ? $"{CurrentSpec.GuardianNameEn} has already been defeated." : $"{CurrentSpec.GuardianNamePt} já foi derrotado.", 2.8f);
                    break;
                case SecretPlanetInteractKind.OrbitalPortal:
                    ReturnToSpaceOrStarMap();
                    break;
                case SecretPlanetInteractKind.ConquestGate:
                    LaunchConquestRts();
                    break;
            }
        }

        // =========================================================================
        // AÇÕES PÚBLICAS DE COMBATE, ALTAR, CONQUISTA RTS E RETORNO AO ESPAÇO
        // =========================================================================
        public bool PerformStrike()
        {
            if (CurrentSpec == null || GuardianDefeated || _strikeCd > 0f) return false;
            if (!IsHeroWithinGuardianRange(StrikeMaxRangeMeters))
            {
                ShowToast(IsEnglish
                    ? $"Move closer to {CurrentSpec.GuardianNameEn} to strike (<= {StrikeMaxRangeMeters:0}m)."
                    : $"Aproxime-se de {CurrentSpec.GuardianNamePt} para golpear (<= {StrikeMaxRangeMeters:0}m).", 2.2f);
                return false;
            }
            _strikeCd = 0.85f;
            ApplyDamageToGuardian(ComputeHeroDamage(1.0f), false, false);
            return true;
        }

        public bool PerformResonanceBurst()
        {
            if (CurrentSpec == null || GuardianDefeated || _burstCd > 0f) return false;
            if (!IsHeroWithinGuardianRange(BurstMaxRangeMeters))
            {
                ShowToast(IsEnglish
                    ? $"Move closer to {CurrentSpec.GuardianNameEn} for Resonance Burst (<= {BurstMaxRangeMeters:0}m)."
                    : $"Aproxime-se de {CurrentSpec.GuardianNamePt} para usar Pulso (<= {BurstMaxRangeMeters:0}m).", 2.2f);
                return false;
            }
            _burstCd = 3.8f;
            bool interrupted = _guardianTelegraphTimer > 0f;
            if (interrupted)
            {
                _guardianTelegraphTimer = 0f;
                _guardianAttackTimer = 4.2f;
            }
            ApplyDamageToGuardian(ComputeHeroDamage(2.35f), true, interrupted);
            return true;
        }

        private bool IsHeroWithinGuardianRange(float maxDist)
        {
            if (_heroActor == null || _guardianGo == null) return true;
            return Vector3.Distance(_heroActor.position, _guardianGo.transform.position) <= maxDist;
        }

        public bool PerformAegisGuard()
        {
            if (CurrentSpec == null || GuardianDefeated || _guardCd > 0f) return false;
            _guardCd = 3.4f;
            _guardBuffTimer = 2.2f;
            int heal = Mathf.Max(18, HeroMaxResonance / 8);
            HeroResonance = Mathf.Min(HeroMaxResonance, HeroResonance + heal);
            _statusLinePt = $"Égide ativada (-75% dano por 2.2s | +{heal} Ressonância).";
            _statusLineEn = $"Aegis raised (-75% damage for 2.2s | +{heal} Resonance).";
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.MagicCast, 0.8f);
            return true;
        }

        private int ComputeHeroDamage(float multiplier)
        {
            var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
            int atk = leader != null ? Mathf.Max(leader.EffectiveAtk, leader.EffectiveMag) : 45;
            int lv = leader != null ? Mathf.Max(1, leader.Level) : 12;
            return Mathf.Max(22, Mathf.RoundToInt(Mathf.Max(34f, atk * 1.45f + lv * 4.5f) * multiplier));
        }

        private void ApplyDamageToGuardian(int dmg, bool isBurst, bool interrupted)
        {
            GuardianHp = Mathf.Max(0, GuardianHp - Mathf.Max(1, dmg));
            _guardianHitFlashTimer = 0.28f;
            GameAudioManager.Instance?.PlaySfx(isBurst ? GameSfxKind.SkillchainBurst : GameSfxKind.SwordSlash, 0.9f);
            string guardianSfxId = PlanetDiscover.Core.Audio.MysticAudioCatalog.ResolveSecretGuardianIdForPlanet(CurrentSpec.PlanetId);
            Vector3 guardianPos = _guardianGo != null ? _guardianGo.transform.position : transform.position;
            if (GuardianHp > 0)
                MysticAudioRuntimeService.PlayMonster(guardianSfxId, PlanetDiscover.Core.Audio.MysticMonsterAction.Hurt, guardianPos, 0.85f);

            if (GuardianHp <= 0)
            {
                GuardianDefeated = true;
                MysticAudioRuntimeService.PlayMonster(guardianSfxId, PlanetDiscover.Core.Audio.MysticMonsterAction.Death, guardianPos, 1.0f);
                bool firstDefeat = _session == null || _session.MarkSecretPlanetGuardianDefeated(CurrentSpec.PlanetId);
                if (firstDefeat)
                    GrantGuardianRewards();
                if (_guardianTelegraphRingGo != null) _guardianTelegraphRingGo.SetActive(false);
                if (_guardianHitRingGo != null) _guardianHitRingGo.SetActive(false);
                if (_guardianGo != null)
                    _guardianGo.transform.localScale = Vector3.one * 0.72f;
                _statusLinePt = $"{CurrentSpec.GuardianNamePt} derrotado! Interaja com {CurrentSpec.AltarTitlePt} [F].";
                _statusLineEn = $"{CurrentSpec.GuardianNameEn} defeated! Interact with {CurrentSpec.AltarTitleEn} [F].";
                ShowToast(IsEnglish ? _statusLineEn : _statusLinePt, 4.4f);
            }
            else if (interrupted)
            {
                _statusLinePt = $"Ressonância interrompeu o pulso! (-{dmg} HP)";
                _statusLineEn = $"Resonance Burst interrupted the surge! (-{dmg} HP)";
            }
            else
            {
                _statusLinePt = isBurst
                    ? $"Ressonância Cósmica atingiu {CurrentSpec.GuardianNamePt}: -{dmg} HP."
                    : $"Golpe atingiu {CurrentSpec.GuardianNamePt}: -{dmg} HP.";
                _statusLineEn = isBurst
                    ? $"Cosmic Resonance hit {CurrentSpec.GuardianNameEn}: -{dmg} HP."
                    : $"Strike hit {CurrentSpec.GuardianNameEn}: -{dmg} HP.";
            }
        }

        private void GrantGuardianRewards()
        {
            if (_guardianRewardsGranted || _session == null || CurrentSpec == null) return;
            _guardianRewardsGranted = true;

            var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(_guardianLevel, MonsterCombatRank.UniqueBoss);
            if (_session.Inventory != null)
                _session.Inventory.Gold += Mathf.Max(CurrentSpec.RewardSovereigns / 2, snap.SovereignsReward);
            _session.CrystalDust += Mathf.Max(CurrentSpec.RewardCrystalDust / 2, snap.CrystalDustReward);

            if (_session.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                {
                    var u = _session.PlayerSquad[i];
                    if (u != null && u.IsAlive)
                        ExperienceSystem.AwardExperience(u, CurrentSpec.RewardXp, CurrentSpec.RewardJobPoints, null);
                }
            }
            _session.NotifyStateChanged();
        }

        public bool TryAttuneAltar()
        {
            if (CurrentSpec == null) return false;
            if (!GuardianDefeated)
            {
                string blockMsg = IsEnglish
                    ? $"{CurrentSpec.GuardianNameEn} blocks the altar. Defeat the Guardian first."
                    : $"{CurrentSpec.GuardianNamePt} bloqueia o altar. Derrote o Guardião primeiro.";
                ShowToast(blockMsg, 3.6f);
                return false;
            }

            bool newlyGranted = false;
            if (!string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId) && _session != null)
            {
                if (_session.SideQuests != null)
                    newlyGranted = _session.SideQuests.UnlockClass(CurrentSpec.UnlocksArcanaClassId);

                // Desbloqueia o Job core real da classe arcana em TODOS os herois elegiveis (party + reserva!)
                var arcanaDef = AetherChroniclesCatalog.GetClass(CurrentSpec.UnlocksArcanaClassId)
                    ?? (string.Equals(CurrentSpec.UnlocksArcanaClassId, SpecialCosmicMageClassSystem.ClassId, StringComparison.OrdinalIgnoreCase)
                        ? SpecialCosmicMageClassSystem.BuildClassDefinition()
                        : null);
                if (arcanaDef != null)
                {
                    JobType mappedJob = arcanaDef.MappedCoreJob;
                    var allRoster = _session.GetAllRosterUnits();
                    for (int i = 0; i < allRoster.Count; i++)
                    {
                        var hero = allRoster[i];
                        if (hero != null && hero.StudiedUnlockedJobs != null && !hero.StudiedUnlockedJobs.Contains(mappedJob))
                            hero.StudiedUnlockedJobs.Add(mappedJob);
                    }
                }
            }

            if (_session != null && !_session.HasClaimedSecretPlanetRelic(CurrentSpec.PlanetId))
            {
                _session.MarkSecretPlanetRelicClaimed(CurrentSpec.PlanetId);
                newlyGranted = true;
                if (_session.Inventory != null)
                    _session.Inventory.Gold += CurrentSpec.RewardSovereigns;
                _session.CrystalDust += CurrentSpec.RewardCrystalDust;
                if (_session.ResourceMine != null)
                {
                    _session.ResourceMine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Metals, CurrentSpec.RewardMetals, _session.Inventory);
                    _session.ResourceMine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.Minerals, CurrentSpec.RewardMinerals, _session.Inventory);
                    _session.ResourceMine.AddResource(PlanetDiscover.Core.Base.PlanetResourceType.OrganicMatter, CurrentSpec.RewardOrganicMatter, _session.Inventory);
                }
            }

            AltarClaimed = true;
            _session?.NotifyStateChanged();
            GameAudioManager.Instance?.PlaySfx(GameSfxKind.LevelUp, 1.0f);

            string title = LocalizationCatalog.T(CurrentSpec.AltarTitlePt, CurrentSpec.AltarTitleEn);
            string desc = LocalizationCatalog.T(CurrentSpec.AltarDescriptionPt, CurrentSpec.AltarDescriptionEn);
            string reward = LocalizationCatalog.T(CurrentSpec.RewardTitlePt, CurrentSpec.RewardTitleEn);
            string header = newlyGranted
                ? LocalizationCatalog.T($"Recompensa Desbloqueada: {reward}", $"Reward Claimed: {reward}")
                : LocalizationCatalog.T($"Altar já sintonizado: {reward}", $"Already Attuned: {reward}");

            var buttons = new List<(string Label, string IconPath, Action OnClick)>();
            if (!string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId))
            {
                buttons.Add((LocalizationCatalog.T("Abrir Profissões", "Open Professions"), AltarIconPath, () =>
                {
                    CloseModal();
                    _gameplayUi?.ToggleCharacterTab(_session, CharacterModalTab.Professions);
                }));
            }
            if (CurrentSpec.SupportsPlanetaryConquestRts)
            {
                buttons.Add((IsEnglish ? "Launch RTS Conquest" : "Lançar Conquista RTS", ConquestIconPath, () =>
                {
                    CloseModal();
                    LaunchConquestRts();
                }));
            }
            buttons.Add((IsEnglish ? "Return to Space" : "Retornar ao Espaço", PortalIconPath, () =>
            {
                CloseModal();
                ReturnToSpaceOrStarMap();
            }));

            OpenDedicatedModal(title, $"{desc}\n\n{header}", buttons);
            return true;
        }

        public void LaunchConquestRts()
        {
            if (CurrentSpec == null || !CurrentSpec.SupportsPlanetaryConquestRts)
            {
                ShowToast(IsEnglish
                    ? "This secret sanctuary is not a planetary RTS conquest theater."
                    : "Este santuário secreto não possui teatro de Conquista RTS.", 3.2f);
                return;
            }

            CloseModal();
            _conquestLaunched = true;
            SquadAiDifficulty diff = CurrentSpec.PlanetTier >= 4 ? SquadAiDifficulty.Hard : SquadAiDifficulty.Normal;
            SquadBattleLauncher.LaunchPlanetaryConquest(
                _session,
                CurrentSpec.PlanetId,
                IsEnglish ? CurrentSpec.DisplayNameEn : CurrentSpec.DisplayNamePt,
                CurrentSpec.PlanetTier,
                diff,
                onComplete: victory =>
                {
                    _conquestLaunched = false;
                    ShowToast(victory
                        ? (IsEnglish ? $"Victory! {CurrentSpec.DisplayNameEn} conquered!" : $"Vitória! {CurrentSpec.DisplayNamePt} conquistado!")
                        : (IsEnglish ? "Returned from planetary conquest." : "Retornou da Conquista Planetária."), 4.0f);
                },
                onShowToast: (msg, _, dur) => ShowToast(msg, dur));
        }

        public void ReturnToSpaceOrStarMap()
        {
            CloseModal();
            if (_session != null)
            {
                _session.LaunchIntoSpaceFlight3D();
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
                GameBootstrapController.PendingCrossScenePlanetResume = true;
                GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            }
            if (Application.isPlaying)
            {
                if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", _session))
                {
                    if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                        SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
                }
            }
        }

        internal void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                Vector3 p = st.transform.position;
                switch (st.Kind)
                {
                    case SecretPlanetInteractKind.Altar:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "ALTAR", AlwaysVisible = true });
                        break;
                    case SecretPlanetInteractKind.Guardian:
                        if (!GuardianDefeated)
                            into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Enemy, WorldX = p.x, WorldZ = p.z, Label = IsEnglish ? "BOSS" : "CHEFE", AlwaysVisible = true });
                        break;
                    case SecretPlanetInteractKind.OrbitalPortal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = IsEnglish ? "SPACE" : "ESPAÇO", AlwaysVisible = true });
                        break;
                    case SecretPlanetInteractKind.ConquestGate:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = "RTS", AlwaysVisible = true });
                        break;
                }
            }
        }

        // =========================================================================
        // HUD CÓSMICO ZERO-EMOJI + MINIMAPA + MODAIS DEDICADOS
        // =========================================================================
        private void BuildHud()
        {
            var canvasGo = new GameObject($"SecretPlanetHud_{CurrentSpec.SceneName}");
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

            // Banner superior central
            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f); brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -34f); brt.sizeDelta = new Vector2(680f, 58f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 18, TextAnchor.MiddleCenter,
                ToColor(CurrentSpec.SecondaryAccentColor), new Vector2(0f, 9f), new Vector2(640f, 28f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = (IsEnglish ? CurrentSpec.DisplayNameEn : CurrentSpec.DisplayNamePt).ToUpperInvariant();
            _zoneSubText = CreateUiText("ZoneSubtitle", banner.transform, _hudFont, 12, TextAnchor.MiddleCenter,
                new Color(0.86f, 0.90f, 0.98f), new Vector2(0f, -13f), new Vector2(640f, 20f));
            _zoneSubText.text = IsEnglish ? CurrentSpec.SubtitleEn : CurrentSpec.SubtitlePt;

            // Painel do Guardião (topo direito, com icones PNG dedicados + cooldown live!)
            _guardianPanelGo = new GameObject("GuardianPanel", typeof(RectTransform));
            _guardianPanelGo.transform.SetParent(canvasGo.transform, false);
            var grt = _guardianPanelGo.GetComponent<RectTransform>();
            grt.anchorMin = new Vector2(1f, 1f); grt.anchorMax = new Vector2(1f, 1f);
            grt.anchoredPosition = new Vector2(-220f, -94f); grt.sizeDelta = new Vector2(400f, 148f);
            CosmicOrnateGraphic.Create(_guardianPanelGo.transform, "GuardianFrame", CosmicOrnateStyle.Card, 6f);

            _guardianNameText = CreateUiText("GuardianName", _guardianPanelGo.transform, _hudFont, 14, TextAnchor.MiddleLeft,
                ToColor(CurrentSpec.AccentColor), new Vector2(0f, 48f), new Vector2(360f, 24f));
            _guardianNameText.fontStyle = FontStyle.Bold;

            _guardianHpFill = CreateBar(_guardianPanelGo.transform, "GuardianHpBar", new Vector2(0f, 24f), new Vector2(360f, 16f),
                new Color(0.16f, 0.06f, 0.12f, 0.92f), new Color(0.92f, 0.24f, 0.36f, 1f), out _guardianHpText);

            _heroResonanceFill = CreateBar(_guardianPanelGo.transform, "HeroResonanceBar", new Vector2(0f, -2f), new Vector2(360f, 14f),
                new Color(0.06f, 0.12f, 0.22f, 0.92f), new Color(0.24f, 0.80f, 1.00f, 1f), out _heroResonanceText);

            _combatStatusText = CreateUiText("CombatStatus", _guardianPanelGo.transform, _hudFont, 11, TextAnchor.MiddleLeft,
                new Color(0.92f, 0.94f, 0.98f), new Vector2(0f, -26f), new Vector2(360f, 24f));

            _strikeBtn = CreateIconButton(_guardianPanelGo.transform, "BtnStrike", StrikeIconPath, FallbackStrikeIconPath,
                IsEnglish ? "[SPC] Strike" : "[ESP] Golpe", new Vector2(-120f, -52f), new Vector2(114f, 30f), () => PerformStrike(), out _strikeBtnTxt);
            _burstBtn = CreateIconButton(_guardianPanelGo.transform, "BtnBurst", BurstIconPath, FallbackSpinIconPath,
                IsEnglish ? "[E] Burst" : "[E] Pulso", new Vector2(0f, -52f), new Vector2(114f, 30f), () => PerformResonanceBurst(), out _burstBtnTxt);
            _guardBtn = CreateIconButton(_guardianPanelGo.transform, "BtnGuard", AegisIconPath, FallbackReturnIconPath,
                IsEnglish ? "[Q] Aegis" : "[Q] Égide", new Vector2(120f, -52f), new Vector2(114f, 30f), () => PerformAegisGuard(), out _guardBtnTxt);

            // Barra inferior esquerda de navegação/portais com ícones PNG dedicados
            var navBar = new GameObject("SecretPlanetNavBar", typeof(RectTransform));
            navBar.transform.SetParent(canvasGo.transform, false);
            var nrt = navBar.GetComponent<RectTransform>();
            nrt.anchorMin = new Vector2(0f, 0f); nrt.anchorMax = new Vector2(0f, 0f);
            nrt.anchoredPosition = new Vector2(228f, 44f); nrt.sizeDelta = new Vector2(420f, 52f);

            CreateIconButton(navBar.transform, "BtnReturnSpace", PortalIconPath, FallbackReturnIconPath,
                IsEnglish ? "Return to Space" : "Retornar ao Espaço",
                new Vector2(-104f, 0f), new Vector2(204f, 42f), ReturnToSpaceOrStarMap, out _);

            if (CurrentSpec.SupportsPlanetaryConquestRts)
            {
                CreateIconButton(navBar.transform, "BtnConquestRts", ConquestIconPath, ConquestIconPath,
                    IsEnglish ? "Conquest RTS" : "Conquista RTS",
                    new Vector2(108f, 0f), new Vector2(198f, 42f), LaunchConquestRts, out _);
            }
            else if (!string.IsNullOrEmpty(CurrentSpec.UnlocksArcanaClassId))
            {
                _professionsBtn = CreateIconButton(navBar.transform, "BtnProfessions", ProfessionsIconPath, AltarIconPath,
                    LocalizationCatalog.T("Profissões", "Professions"),
                    new Vector2(108f, 0f), new Vector2(198f, 42f), () => _gameplayUi?.ToggleCharacterTab(_session, CharacterModalTab.Professions), out _);
            }

            // Minimapa (Altar, Guardiao, Portal Orbital, Portao RTS!)
            _minimapSource = new SecretPlanetMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, _hudFont, _minimapSource);
            _minimap?.SetTeleportToShipHandler(ReturnToSpaceOrStarMap, () => true);

            // Toast flutuante
            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.84f); trt.anchorMax = new Vector2(0.5f, 0.84f);
            trt.sizeDelta = new Vector2(780f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.96f, 0.84f), Vector2.zero, new Vector2(740f, 36f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () => HandleInteractable(_nearestInteractable));
            RefreshHud(0f);
        }

        private void RefreshHud(float dt)
        {
            if (_guardianPanelGo == null || CurrentSpec == null) return;
            bool en = IsEnglish;
            _guardianNameText.text = GuardianDefeated
                ? (en ? $"{CurrentSpec.GuardianNameEn} (Defeated)" : $"{CurrentSpec.GuardianNamePt} (Derrotado)")
                : (en ? $"{CurrentSpec.GuardianNameEn} | Lv.{_guardianLevel}" : $"{CurrentSpec.GuardianNamePt} | Nv.{_guardianLevel}");

            float hpFrac = GuardianMaxHp > 0 ? Mathf.Clamp01(GuardianHp / (float)GuardianMaxHp) : 0f;
            if (_guardianHpFill != null) _guardianHpFill.fillAmount = hpFrac;
            if (_guardianHpText != null) _guardianHpText.text = $"HP {GuardianHp}/{GuardianMaxHp}";

            float resFrac = HeroMaxResonance > 0 ? Mathf.Clamp01(HeroResonance / (float)HeroMaxResonance) : 0f;
            if (_heroResonanceFill != null) _heroResonanceFill.fillAmount = resFrac;
            if (_heroResonanceText != null) _heroResonanceText.text = en ? $"Resonance {HeroResonance}/{HeroMaxResonance}" : $"Ressonância {HeroResonance}/{HeroMaxResonance}";

            if (_combatStatusText != null) _combatStatusText.text = en ? _statusLineEn : _statusLinePt;

            if (_strikeBtn != null) _strikeBtn.interactable = !GuardianDefeated && _strikeCd <= 0f;
            if (_burstBtn != null) _burstBtn.interactable = !GuardianDefeated && _burstCd <= 0f;
            if (_guardBtn != null) _guardBtn.interactable = !GuardianDefeated && _guardCd <= 0f;

            if (_strikeBtnTxt != null)
                _strikeBtnTxt.text = _strikeCd > 0f
                    ? $"{(en ? "Strike" : "Golpe")} ({_strikeCd:0.0}s)"
                    : (en ? "[SPC] Strike" : "[ESP] Golpe");
            if (_burstBtnTxt != null)
                _burstBtnTxt.text = _burstCd > 0f
                    ? $"{(en ? "Burst" : "Pulso")} ({_burstCd:0.0}s)"
                    : (en ? "[E] Burst" : "[E] Pulso");
            if (_guardBtnTxt != null)
                _guardBtnTxt.text = _guardCd > 0f
                    ? $"{(en ? "Aegis" : "Égide")} ({_guardCd:0.0}s)"
                    : (en ? "[Q] Aegis" : "[Q] Égide");
        }

        private Image CreateBar(Transform parent, string name, Vector2 pos, Vector2 size, Color bgCol, Color fillCol, out Text label)
        {
            var bgGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(parent, false);
            var brt = bgGo.GetComponent<RectTransform>();
            brt.anchoredPosition = pos;
            brt.sizeDelta = size;
            bgGo.GetComponent<Image>().color = bgCol;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(bgGo.transform, false);
            var frt = fillGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(1f, 1f); frt.offsetMax = new Vector2(-1f, -1f);
            var fill = fillGo.GetComponent<Image>();
            fill.color = fillCol;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillAmount = 1f;

            label = CreateUiText("Label", bgGo.transform, _hudFont, 11, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size);
            label.fontStyle = FontStyle.Bold;
            return fill;
        }

        private Button CreateIconButton(Transform parent, string name, string iconResourcePath, string fallbackIconPath, string text, Vector2 pos, Vector2 size, Action onClick, out Text labelOut)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.color = new Color(0.08f, 0.12f, 0.22f, 0.92f);
            ApplySlicedFrameOverlay(go.transform, CardSlotFallbackPath, 38f, 0f);

            var iconTex = Resources.Load<Texture2D>(iconResourcePath)
                       ?? (!string.IsNullOrEmpty(fallbackIconPath) ? Resources.Load<Texture2D>(fallbackIconPath) : null);
            float textOffsetX = 0f;
            if (iconTex != null)
            {
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(go.transform, false);
                var irt = iconGo.GetComponent<RectTransform>();
                irt.anchorMin = new Vector2(0f, 0.5f); irt.anchorMax = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(18f, 0f);
                irt.sizeDelta = new Vector2(20f, 20f);
                var ri = iconGo.GetComponent<RawImage>();
                ri.texture = iconTex;
                ri.raycastTarget = false;
                textOffsetX = 12f;
            }

            labelOut = CreateUiText("Label", go.transform, _hudFont, 11, TextAnchor.MiddleCenter,
                new Color(0.96f, 0.94f, 0.88f), new Vector2(textOffsetX, 0f), new Vector2(size.x - 32f, size.y - 4f));
            labelOut.fontStyle = FontStyle.Bold;
            labelOut.text = text;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private string ResolveSecretBgPath()
        {
            switch (CurrentSpec?.PlanetId)
            {
                case "planet_secret_aether": return SecretRoot + "bg_secret_santuario_eter";
                case "cosmos_planet_14": return SecretRoot + "bg_secret_orbe_obsidiana";
                case "cosmos_planet_17": return SecretRoot + "bg_secret_nebula_draconis";
                case "cosmos_planet_19": return SecretRoot + "bg_secret_forja_eter";
                case "cosmos_planet_25": return SecretRoot + "bg_secret_trono_estrelas";
                default: return SecretRoot + "bg_secret_santuario_eter";
            }
        }

        private string ResolveGuardianPortraitPath()
        {
            switch (CurrentSpec?.PlanetId)
            {
                case "planet_secret_aether": return SecretRoot + "portrait_secret_guardian_1";
                case "cosmos_planet_14": return SecretRoot + "portrait_secret_guardian_2";
                case "cosmos_planet_17": return SecretRoot + "portrait_secret_guardian_3";
                case "cosmos_planet_19": return SecretRoot + "portrait_secret_guardian_4";
                case "cosmos_planet_25": return SecretRoot + "portrait_secret_guardian_5";
                default: return SecretRoot + "portrait_secret_guardian_1";
            }
        }

        private void OpenDedicatedModal(string title, string body, List<(string Label, string IconPath, Action OnClick)> buttons)
        {
            CloseModal();
            if (_hudCanvas == null) return;

            _dedicatedModalRootGo = new GameObject("SecretPlanetDedicatedModal", typeof(RectTransform), typeof(Image));
            _dedicatedModalRootGo.transform.SetParent(_hudCanvas.transform, false);
            var ovRt = _dedicatedModalRootGo.GetComponent<RectTransform>();
            ovRt.anchorMin = Vector2.zero; ovRt.anchorMax = Vector2.one;
            ovRt.offsetMin = Vector2.zero; ovRt.offsetMax = Vector2.zero;
            _dedicatedModalRootGo.GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.06f, 0.84f);

            const float w = 1020f, h = 580f;
            var panel = new GameObject("ModalPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_dedicatedModalRootGo.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(w, h);
            var pImg = panel.GetComponent<Image>();
            var bgTex = Resources.Load<Texture2D>(ResolveSecretBgPath());
            if (bgTex != null)
            {
                pImg.sprite = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f));
                pImg.color = new Color(0.60f, 0.56f, 0.72f, 0.97f);
            }
            else
            {
                pImg.color = new Color(0.06f, 0.07f, 0.14f, 0.97f);
            }

            var scrim = new GameObject("Scrim", typeof(RectTransform), typeof(Image));
            scrim.transform.SetParent(panel.transform, false);
            var srt = scrim.GetComponent<RectTransform>();
            srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
            srt.offsetMin = Vector2.zero; srt.offsetMax = Vector2.zero;
            var sImg = scrim.GetComponent<Image>();
            sImg.color = new Color(0.03f, 0.04f, 0.09f, 0.62f);
            sImg.raycastTarget = false;

            ApplySlicedFrameOverlay(panel.transform, ModalFramePath, 88f, -10f, ModalFrameFallbackPath);

            // Retrato do Guardiao do Planeta Secreto
            var portTex = Resources.Load<Texture2D>(ResolveGuardianPortraitPath());
            if (portTex != null)
            {
                var pfGo = new GameObject("GuardianPortraitFrame", typeof(RectTransform), typeof(Image));
                pfGo.transform.SetParent(panel.transform, false);
                var pfrt = pfGo.GetComponent<RectTransform>();
                pfrt.anchoredPosition = new Vector2(-338f, 16f);
                pfrt.sizeDelta = new Vector2(216f, 260f);
                pfGo.GetComponent<Image>().color = new Color(0.08f, 0.09f, 0.18f, 0.92f);

                var piGo = new GameObject("Img", typeof(RectTransform), typeof(Image));
                piGo.transform.SetParent(pfGo.transform, false);
                var pirt = piGo.GetComponent<RectTransform>();
                pirt.anchorMin = Vector2.zero; pirt.anchorMax = Vector2.one;
                pirt.offsetMin = new Vector2(6f, 6f); pirt.offsetMax = new Vector2(-6f, -6f);
                var pi = piGo.GetComponent<Image>();
                pi.sprite = Sprite.Create(portTex, new Rect(0, 0, portTex.width, portTex.height), new Vector2(0.5f, 0.5f));
                pi.preserveAspect = true;
                ApplySlicedFrameOverlay(pfGo.transform, CardSlotFallbackPath, 40f, -4f);
            }

            var tLbl = CreateUiText("Title", panel.transform, PartyUiKit.TitleFont ?? _hudFont, 26, TextAnchor.MiddleLeft,
                ToColor(CurrentSpec.SecondaryAccentColor), new Vector2(portTex != null ? 102f : 0f, 224f), new Vector2(portTex != null ? 620f : 860f, 44f));
            tLbl.fontStyle = FontStyle.Bold;
            tLbl.text = title;

            var bLbl = CreateUiText("Body", panel.transform, _hudFont, 15, TextAnchor.UpperLeft,
                new Color(0.92f, 0.95f, 1f), new Vector2(portTex != null ? 102f : 0f, 36f), new Vector2(portTex != null ? 620f : 860f, 286f));
            bLbl.text = body;

            // Botao fechar canto superior direito
            CreateIconButton(panel.transform, "BtnCloseX", CloseIconPath, null, "", new Vector2(w * 0.5f - 44f, h * 0.5f - 44f), new Vector2(40f, 40f), CloseModal, out _);

            if (buttons != null && buttons.Count > 0)
            {
                float bw = buttons.Count >= 3 ? 256f : 310f;
                float gap = 18f;
                float total = buttons.Count * bw + (buttons.Count - 1) * gap;
                for (int i = 0; i < buttons.Count; i++)
                {
                    var captured = buttons[i].OnClick;
                    CreateIconButton(panel.transform, "ModalBtn_" + i, buttons[i].IconPath, AltarIconPath,
                        buttons[i].Label, new Vector2(-total * 0.5f + bw * 0.5f + i * (bw + gap), -220f), new Vector2(bw, 46f),
                        () => captured?.Invoke(), out _);
                }
            }

            _modalOpen = true;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, true);
        }

        private void ApplySlicedFrameOverlay(Transform parent, string resourcePath, float sliceBorder, float expandPx, string fallbackPath = null)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null && !string.IsNullOrEmpty(fallbackPath))
                tex = Resources.Load<Texture2D>(fallbackPath);
            if (tex == null) return;
            var go = new GameObject("FrameOverlay", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(expandPx, expandPx);
            rt.offsetMax = new Vector2(-expandPx, -expandPx);
            var img = go.GetComponent<Image>();
            float b = Mathf.Min(sliceBorder, Mathf.Min(tex.width, tex.height) * 0.28f);
            img.sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                new Vector4(b, b, b, b));
            img.type = Image.Type.Sliced;
            img.raycastTarget = false;
        }

        private void CloseModal()
        {
            if (_dedicatedModalRootGo != null)
            {
                DestroySafe(_dedicatedModalRootGo);
                _dedicatedModalRootGo = null;
            }
            _modalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
        }

        private void ShowToast(string msg, float seconds = 3.2f)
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

        private void UpdateCamera()
        {
            if (MainCamera == null || _heroActor == null) return;
            Vector3 pivot = _heroActor.position + Vector3.up * 1.75f;
            Quaternion rot = Quaternion.Euler(OrbitPitchDegrees, OrbitYawDegrees, 0f);
            MainCamera.transform.position = pivot + rot * (Vector3.back * OrbitDistanceMeters);
            MainCamera.transform.LookAt(pivot);
        }

        private static GameBgmTrack ResolveBgmTrack(string key)
        {
            if (!string.IsNullOrWhiteSpace(key) && Enum.TryParse(key, true, out GameBgmTrack track))
                return track;
            return GameBgmTrack.DreamWorld;
        }

        private static BiomePostPreset ResolvePostPreset(SecretPlanetAtmosphereKind kind)
        {
            switch (kind)
            {
                case SecretPlanetAtmosphereKind.VolcanicCaldera: return BiomePostPreset.FerrumIX;
                case SecretPlanetAtmosphereKind.DraconicCitadel: return BiomePostPreset.MiragemDeVidro;
                case SecretPlanetAtmosphereKind.EtherForge: return BiomePostPreset.NoZero;
                case SecretPlanetAtmosphereKind.CelestialThrone: return BiomePostPreset.AureaNexo;
                default: return BiomePostPreset.NoZero;
            }
        }

        private static Color ToColor(SecretPlanetRgb c) => new Color(c.R, c.G, c.B, c.A);

        private static Color[] ToColorArray(SecretPlanetRgb[] src)
        {
            if (src == null) return Array.Empty<Color>();
            var arr = new Color[src.Length];
            for (int i = 0; i < src.Length; i++) arr[i] = ToColor(src[i]);
            return arr;
        }

        private static Light AddPointLight(Transform parent, string name, Vector3 localPos, Color col, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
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

        private void ClearWorldObjects()
        {
            if (_worldRoot != null)
            {
                DestroySafe(_worldRoot);
                _worldRoot = null;
            }
            for (int i = 0; i < _runtimeMaterials.Count; i++)
                DestroySafe(_runtimeMaterials[i]);
            _runtimeMaterials.Clear();
            for (int i = 0; i < _runtimeMeshes.Count; i++)
                DestroySafe(_runtimeMeshes[i]);
            _runtimeMeshes.Clear();
        }

        private void OnDisable()
        {
            _modalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
        }

        private void OnDestroy()
        {
            _modalOpen = false;
            UIInputBlocker.SetModalOpen(ModalOwnerKey, false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            ClearWorldObjects();
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
