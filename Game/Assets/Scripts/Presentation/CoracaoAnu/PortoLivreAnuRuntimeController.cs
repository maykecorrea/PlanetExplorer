using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Combat.FFXI;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Mounts;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Environment;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Mounts;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    public sealed class PortoLivreInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public PortoLivreInteractKind Kind;
        public string RefId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public string DialogueBodyPt = "";
        public string DialogueBodyEn = "";
        public string PortraitKey = "";
        public float SearchRadiusMeters = 4.6f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    internal sealed class PortoLivreMinimapSceneSource :
        IKharDunMinimapSource,
        IKharDunHabitatMapSource,
        IKharDunFastTravelSource,
        IKharDunMapWalkTargetSource
    {
        private const int GridSize = 125;
        private const float TileMeters = 8.0f;
        private const float StepMeters = 0.5f;
        private const float OriginMeters = -500.0f;

        private readonly PortoLivreAnuRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public PortoLivreMinimapSceneSource(PortoLivreAnuRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    PortoLivreAnuWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = PortoLivreAnuWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null && _ctrl.HabitatDirector?.CurrentHabitat != null
            ? $"PORTO LIVRE · {_ctrl.HabitatDirector.CurrentHabitat.GetName(false).ToUpperInvariant()}"
            : "PORTO LIVRE DE ANU · EPILOGO";
        public bool IsCave => false;
        public Transform Hero => _ctrl != null ? _ctrl.HeroTransform : null;
        public Transform Partner => null;
        public float CameraYawDegrees => _ctrl != null && _ctrl.MainCamera != null
            ? _ctrl.MainCamera.transform.eulerAngles.y
            : (_ctrl != null ? _ctrl.OrbitYawDegrees : 0f);

        public void CollectMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectPortoLivreMinimapMarkers(into);
        }

        public void CollectHabitatLabels(List<HabitatMapLabel> into)
        {
            if (_ctrl?.HabitatDirector != null)
                _ctrl.HabitatDirector.CollectHabitatLabels(into);
        }

        public void CollectFastTravelPoints(List<FastTravelMapPoint> into)
        {
            if (_ctrl == null || into == null) return;
            _ctrl.CollectFastTravelCheckpoints(into);
        }

        public bool TryFastTravelTo(string checkpointId)
        {
            return _ctrl != null && _ctrl.TryFastTravelToCheckpoint(checkpointId);
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            return _ctrl != null && _ctrl.TryNavigateToWorldPoint(worldX, worldZ);
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_ctrl != null) return _ctrl.TryGetActiveWalkDestination(out worldX, out worldZ);
            worldX = 0f;
            worldZ = 0f;
            return false;
        }
    }

    /// <summary>
    /// Controlador Runtime do <b>Epilogo - Porto Livre de ANU</b> (<c>Scene_PortoLivreAnu.unity</c>, 1000m x 1000m):
    /// - Capital costeira aberta em chunks 4x4 com 7 habitats, 6 santuarios de lore e tapete procedural AAA;
    /// - Renderiza dinamicamente o Monumento escolhido (<c>mon_brasao_ponte</c>, <c>mon_circulo_dez</c>, <c>mon_flor_vyr</c>);
    /// - Memorial de Pedra de ANU lendo epitafios reais de <see cref="MainStoryChroniclesState.FallenAnchorMemorial"/>;
    /// - Spawna dinamicamente SOMENTE os NPCs Ancora salvos (<see cref="MainStoryChroniclesState.SavedAnchorNpcs"/>);
    /// - Posiciona os 10 Herois da tripulacao com falas de epilogo;
    /// - Inclui Portal Pos-Jogo das 22 Supremas Divindades, Portal de retorno a Nave-Mae e 5 checkpoints Fast-Travel [M].
    /// </summary>
    public sealed class PortoLivreAnuRuntimeController : MonoBehaviour, IKharDunMapWalkTargetSource
    {
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 10.6f;

        public string ActiveMonumentId { get; private set; } = CoracaoAnuIds.MonumentCircleOfTenId;
        public int SpawnedSavedAnchorCount { get; private set; }
        public Transform HeroTransform => _heroActor;
        public PlanetaryHabitatRuntimeDirector HabitatDirector => _habitatDirector;

        private GameSession _session;
        private CoracaoAnuProgress _progress;
        private readonly CoracaoAnuAssetSlotLoader _loader = new CoracaoAnuAssetSlotLoader();
        private readonly List<PortoLivreInteractableStation> _interactables = new List<PortoLivreInteractableStation>();
        private readonly Dictionary<string, CheckpointMonolithVisual> _checkpoints = new Dictionary<string, CheckpointMonolithVisual>(StringComparer.OrdinalIgnoreCase);

        private OpenWorldTerrainBuildResult _terrainResult;
        private PlanetaryHabitatRuntimeDirector _habitatDirector;
        private ProceduralFoliageCarpetController _foliageCarpet;
        private Transform _shrinesHost;
        private Material _fallbackSeaScrollMat;

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        private const float MapWalkWaypointPassRadius = 1.8f;
        private const float MapWalkStuckTimeoutSeconds = 0.65f;
        private readonly List<NavPoint> _mapWalkPath = new List<NavPoint>();
        private int _mapWalkIndex;
        private bool _hasMapWalkTarget;
        private float _mapWalkDestX;
        private float _mapWalkDestZ;
        private float _mapWalkStuckTimer;

        private PortoLivreInteractableStation _nearestStation;
        private HabitatLoreShrineStation _nearestShrine;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private bool _modalOpen;
        private PartyDialogueBoxPanel _dialogueModal;
        private GameplayUiRuntime _gameplayUi;
        private SaveSlotsModalPanel _saveSlotsModal;
        private KharDunHudMinimap _minimap;
        private PortoLivreMinimapSceneSource _minimapSource;
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;

        private bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;
        private bool IsUiBlockingMovement =>
            _modalOpen || (_gameplayUi != null && _gameplayUi.IsBlockingWorld())
            || (_saveSlotsModal != null && _saveSlotsModal.IsOpen) || UIInputBlocker.IsModalOpen;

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
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.72f, 0.48f, 0.40f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_heroActor != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(11100);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _progress = CoracaoAnuProgress.FromSaveString(_session.CoracaoAnuProgressSerialized);

            _session.CurrentSaveSceneName = CoracaoAnuIds.EpilogueSceneName;
            _session.CurrentSaveLocationLabel = "Porto Livre de ANU - Capital Costeira";
            _session.NotifyWorldPlanetVisited(PlayerJourneyProgressState.PortoLivreRadarId);

            ActiveMonumentId = ResolveChosenMonumentId();
            BuildOpenHarborWorld();
            SpawnHero();
            InitializeHabitatsAndShrines();
            BuildHud();
            _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            _saveSlotsModal = gameObject.GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;

            if (Application.isPlaying)
            {
                _session.TryAutoSaveOnFirstPlanetEntry(
                    PlayerJourneyProgressState.PortoLivreRadarId,
                    "Porto Livre de ANU - Capital Costeira",
                    CoracaoAnuIds.EpilogueSceneName,
                    out _);
                GlobalOnlineChatOverlay.EnsureActive(_session);
                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(MainCamera);
                if (bgm != null)
                {
                    bgm.SetBgmSuspended(false);
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                    if (!bgm.IsManualTrackOverrideActive
                        && (bgm.CurrentBgm == GameBgmTrack.None
                            || bgm.CurrentBgm == GameBgmTrack.MainMenu
                            || bgm.CurrentBgm == GameBgmTrack.Login
                            || string.IsNullOrEmpty(bgm.CurrentEntryId)))
                    {
                        bgm.PlayBgm(GameBgmTrack.PortoLivreAnu);
                    }
                }
            }

            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "PortoLivreAnu");
            ShowToast(LocalizationCatalog.T(
                "✦ Bem-vindo ao Porto Livre de ANU - As Cronicas se encerram sob um ceu aberto.",
                "✦ Welcome to the Free Port of ANU - The Chronicles conclude under an open sky."), 5.2f);
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(_heroActor.position.x, _heroActor.position.z, _heroActor.eulerAngles.y, CoracaoAnuIds.EpilogueSceneName);
            targetSession.CurrentSaveLocationLabel = _habitatDirector?.CurrentHabitat != null
                ? $"Porto Livre de ANU · {_habitatDirector.CurrentHabitat.GetName(false)}"
                : "Porto Livre de ANU - Capital Costeira";
            if (_progress != null) targetSession.SaveCoracaoAnuProgress(_progress.ToSaveString());
        }

        private string ResolveChosenMonumentId()
        {
            string m = _session?.MainStory?.EpilogueMonumentId;
            if (string.IsNullOrWhiteSpace(m)) m = _progress?.EpilogueMonumentId;
            if (string.IsNullOrWhiteSpace(m)) return CoracaoAnuIds.MonumentCircleOfTenId;
            return m.Trim();
        }

        private void BuildOpenHarborWorld()
        {
            var root = new GameObject("PortoLivreAnu_World3D");
            root.transform.SetParent(transform, false);

            // Iluminacao dourada de por do sol quente (epilogo cinematografico pos-Noite Eterna)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.86f, 0.58f, 0.44f, 1f);
            RenderSettings.fogDensity = 0.00105f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.82f, 0.58f, 0.52f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.96f, 0.66f, 0.42f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.42f, 0.28f, 0.22f, 1f);

            var sunGo = new GameObject("PortoLivre_SunsetSun");
            sunGo.transform.SetParent(root.transform, false);
            sunGo.transform.rotation = Quaternion.Euler(13f, 155f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.68f, 0.38f, 1f);
            sun.intensity = 1.95f;
            sun.shadowStrength = 0.78f;
            sun.shadows = LightShadows.Soft;

            EndlessHorizonVistaController.Attach(root.transform, EndlessHorizonBiome.Epilogue_PortoLivreGoldenHorizon, Vector3.zero, true, true);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root.transform, "PortoLivre_PostVolume", BiomePostPreset.PortoLivreSunset);

            // Terreno costeiro 1000m x 1000m esculpido AAA em chunks 6x6 (48x48 quads/chunk)
            _terrainResult = BuildPortoLivreSculptedTerrain(root.transform);

            // Oceano realista com ondas de Gerstner, espuma costeira e reflexo dourado do por do sol
            BuildSunsetHarborOcean(root.transform);

            // Petaladas douradas suaves flutuando na brisa do entardecer
            BuildGoldenSunsetPetals(root.transform);

            // Tapete procedural AAA 1000m (excluindo mar, avenidas e pisos de pedra do Centro/Cais/Estaleiro/Pinaculo/Memorial)
            _foliageCarpet = ProceduralFoliageCarpetController.AttachAndPopulate(
                root.transform,
                GroundCarpetBiome.VaelMoraEmerald,
                new Bounds(Vector3.zero, new Vector3(1000f, 30f, 1000f)),
                PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY,
                isExcluded: (x, z) =>
                {
                    float y = PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY(x, z);
                    if (y < 0.0f) return true;
                    // Praca Central
                    if (x * x + z * z < 98f * 98f) return true;
                    // Cais Sul (0, -310)
                    float qdx = x - PortoLivreAnuTerrainSculptRules.OpenQuayCenterX;
                    float qdz = z - PortoLivreAnuTerrainSculptRules.OpenQuayCenterZ;
                    if (qdx * qdx + qdz * qdz < 82f * 82f) return true;
                    // Estaleiro de Dante & Vex (280, 0)
                    float sdx = x - PortoLivreAnuTerrainSculptRules.ShipyardCenterX;
                    float sdz = z - PortoLivreAnuTerrainSculptRules.ShipyardCenterZ;
                    if (sdx * sdx + sdz * sdz < 88f * 88f) return true;
                    // Pinaculo Astral (0, 340)
                    float pdx = x - PortoLivreAnuTerrainSculptRules.AstralPinnacleCenterX;
                    float pdz = z - PortoLivreAnuTerrainSculptRules.AstralPinnacleCenterZ;
                    if (pdx * pdx + pdz * pdz < 82f * 82f) return true;
                    // Nucleo de pedra do Memorial (NO -240, 225)
                    float mdx = x - PortoLivreAnuTerrainSculptRules.MemorialGardenCenterX;
                    float mdz = z - PortoLivreAnuTerrainSculptRules.MemorialGardenCenterZ;
                    if (mdx * mdx + mdz * mdz < 46f * 46f) return true;
                    // Mantem avenidas cardinais limpas
                    if (Mathf.Abs(x) < 28f && z > -390f && z < 380f) return true;
                    if (Mathf.Abs(z) < 28f && x > -380f && x < 380f) return true;
                    return false;
                },
                maxTotalInstances: 22000);

            var goldMat = _loader.GetOrCreateMaterial("HarborGold", new Color(1.00f, 0.84f, 0.36f), 0.7f, 0.82f, new Color(1.00f, 0.82f, 0.32f) * 1.1f);

            // Props cenicos reais em todos os 7 habitats
            var scenicProps = PortoLivreAnuWorldData.GetScenicProps();
            var propsHost = new GameObject("PortoLivre_ScenicProps");
            propsHost.transform.SetParent(root.transform, false);
            for (int i = 0; i < scenicProps.Count; i++)
            {
                var sp = scenicProps[i];
                _loader.SpawnStandaloneModel(propsHost.transform, sp.SlotId, sp.FallbackResourcePath, new Vector3(sp.PosX, sp.PosY, sp.PosZ), sp.YawDegrees, sp.ExpectedSizeY, sp.SolidCollider);
            }

            // 1. Monumento Cosmetico escolhido no centro da praca (0, 0)
            float monY = PortoLivreAnuWorldData.SampleTerrainVisualY(0f, 0f);
            string monModel = PortoLivreAnuWorldData.ResolveMonumentFallbackModelPath(ActiveMonumentId);
            var monGo = _loader.SpawnStandaloneModel(root.transform, "ChosenMonument_" + ActiveMonumentId, monModel, new Vector3(0f, monY, 0f), 0f, 8.2f, true, true);
            if (ActiveMonumentId == CoracaoAnuIds.MonumentVyrFlowerId)
                _loader.SpawnStandaloneModel(monGo.transform, "VyrMonumentBase", "Models/AureaNexo/Props/prop_crystal_flora_planter", Vector3.zero, 0f, 2.0f);
            AddStation(monGo, PortoLivreInteractKind.MonumentInspect, ActiveMonumentId,
                $"Monumento: {PortoLivreAnuWorldData.GetMonumentTitlePt(ActiveMonumentId)}",
                $"Monument: {PortoLivreAnuWorldData.GetMonumentTitleEn(ActiveMonumentId)}",
                CoracaoAnuDialogueCatalog.GetMonumentDescription(ActiveMonumentId, false),
                CoracaoAnuDialogueCatalog.GetMonumentDescription(ActiveMonumentId, true), 6.8f,
                portraitKey: "cronicas_de_anu");
            AddPointLight(monGo.transform, "MonumentGlow", new Vector3(0f, 5.2f, 0f),
                ActiveMonumentId == CoracaoAnuIds.MonumentVyrFlowerId ? new Color(0.32f, 0.98f, 0.68f) : new Color(1.00f, 0.86f, 0.36f), 4.4f, 40f);

            // 2. Jardim do Memorial de Pedra de ANU (NO)
            float memX = -240f, memZ = 225f;
            float memY = PortoLivreAnuWorldData.SampleTerrainVisualY(memX, memZ);
            var memGo = _loader.SpawnStandaloneModel(root.transform, "MemorialPedraAnu", "Models/AureaNexo/Props/prop_floating_cyan_crystal_obelisk", new Vector3(memX, memY, memZ), 25f, 7.2f, true, true);
            AddStation(memGo, PortoLivreInteractKind.StoneMemorial, "memorial_anu",
                "Memorial de Pedra de ANU (Epitafios)", "Stone Memorial of ANU (Epitaphs)", "", "", 5.8f,
                portraitKey: "cronicas_de_anu");

            // 3. Pinaculo Astral: Portal Pos-Jogo das 22 Supremas Divindades (Norte)
            float dX = 0f, dZ = 360f;
            float dY = PortoLivreAnuWorldData.SampleTerrainVisualY(dX, dZ);
            var deitiesGo = _loader.SpawnStandaloneModel(root.transform, "Portal_22SupremasDivindades", "Models/AureaNexo/Architecture/door_cosmic_portal_arch", new Vector3(dX, dY, dZ), 180f, 10.5f, true, true);
            AddStation(deitiesGo, PortoLivreInteractKind.SupremeDeitiesPortal, "portal_22_deities",
                "Portal Pos-Jogo: 22 Supremas Divindades", "Post-Game Portal: 22 Supreme Deities", "", "", 6.8f,
                portraitKey: "cronicas_de_anu");
            PlanetDiscover.Presentation.Vfx.EtherealAssetMistAuraController.Attach(deitiesGo, EtherealMistTheme.CosmicPortal, 1.35f, 0.95f);

            // 4. Cais Sul: Portal de retorno a Nave-Mae
            float sX = 0f, sZ = -368f;
            float sY = PortoLivreAnuWorldData.SampleTerrainVisualY(sX, sZ);
            var shipGo = _loader.SpawnStandaloneModel(root.transform, "Portal_MothershipReturn", "Models/AureaNexo/Tech/tech_astral_fast_travel_beacon", new Vector3(sX, sY, sZ), 0f, 4.8f, true, true);
            AddStation(shipGo, PortoLivreInteractKind.MothershipReturnPortal, "return_mothership",
                "Retornar a Nave-Mae Planetaria", "Return to Planetary Mothership", "", "", 5.4f);

            // 5. 5 Checkpoints espalhados pelos distritos (Fast-Travel [M])
            var cps = PortoLivreAnuWorldData.GetCheckpoints();
            for (int i = 0; i < cps.Count; i++)
            {
                var cp = cps[i];
                float cpY = PortoLivreAnuWorldData.SampleTerrainVisualY(cp.PosX, cp.PosZ);
                var cpGo = _loader.SpawnStandaloneModel(root.transform, "CP_" + cp.CheckpointId, "Prefabs/World/PD_CheckpointMonolith", new Vector3(cp.PosX, cpY, cp.PosZ), cp.YawDegrees, 3.0f, true, true);
                var vis = cpGo.GetComponentInChildren<CheckpointMonolithVisual>(true);
                if (vis != null)
                {
                    _checkpoints[cp.CheckpointId] = vis;
                    vis.SetActivated(_progress.ActivatedCheckpoints.Contains(cp.CheckpointId) || cp.CheckpointId == CoracaoAnuIds.Checkpoint03PortoLivre, true);
                }
                AddStation(cpGo, PortoLivreInteractKind.Checkpoint, cp.CheckpointId,
                    $"Checkpoint · {cp.LabelPt}", $"Checkpoint · {cp.LabelEn}", "", "", 4.8f);
            }

            // 6. Os 10 Herois da Tripulacao com falas de epilogo
            var crewHost = new GameObject("PortoLivre_TenCrewHeroes");
            crewHost.transform.SetParent(root.transform, false);
            var heroes = PortoLivreAnuWorldData.GetTenCrewHeroes();
            for (int i = 0; i < heroes.Count; i++)
            {
                var h = heroes[i];
                float hy = PortoLivreAnuWorldData.SampleTerrainVisualY(h.PosX, h.PosZ);
                var hGo = _loader.SpawnStandaloneModel(crewHost.transform, "Crew_" + h.HeroKey, h.ModelResourcePath, new Vector3(h.PosX, hy, h.PosZ), h.YawDegrees, 1.85f, false, true);
                AddStation(hGo, PortoLivreInteractKind.CrewHero, h.HeroKey,
                    $"{h.DisplayNamePt} ({h.RolePt})", $"{h.DisplayNameEn} ({h.RoleEn})",
                    h.EpilogueLinePt, h.EpilogueLineEn, 4.2f,
                    portraitKey: h.HeroKey);
            }

            // 7. NPCs Ancora Vivos - spawnados dinamicamente SOMENTE para os salvos!
            SpawnSavedAnchorNpcs(root.transform);

            // Anel dourado decorativo ao redor do monumento central
            var ring = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            ring.name = "MonumentGoldRing";
            Destroy(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.position = new Vector3(0f, monY + 0.04f, 0f);
            ring.transform.localScale = new Vector3(18f, 0.04f, 18f);
            ring.GetComponent<MeshRenderer>().sharedMaterial = goldMat;

            PortoLivreAnuRealisticDresser.EnsureDressed(root.transform, PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY);

            var shrinesHostGo = new GameObject("PortoLivre_LoreShrines");
            shrinesHostGo.transform.SetParent(root.transform, false);
            _shrinesHost = shrinesHostGo.transform;
            _habitatDirector = root.AddComponent<PlanetaryHabitatRuntimeDirector>();
        }

        private void BuildSunsetHarborOcean(Transform root)
        {
            var seaGo = new GameObject("PortoLivre_GoldenHarborSea");
            seaGo.transform.SetParent(root, false);
            seaGo.transform.position = new Vector3(0f, PortoLivreAnuWorldData.SeaLevelY, 0f);
            seaGo.layer = 4; // Water

            RealisticWaterSurfaceLibrary.EnsureCameraWaterFeatures(MainCamera);
            var mf = seaGo.AddComponent<MeshFilter>();
            var mr = seaGo.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;

            if (RealisticWaterSurfaceLibrary.LoadUnifiedShader() != null)
            {
                // Subdivided ocean grid for real 3D Gerstner waves + Beer-Lambert depth + shoreline foam
                mf.sharedMesh = RealisticWaterSurfaceLibrary.CreateSubdividedWaterMesh(
                    "PortoLivre_HarborOceanMesh", 2400f, 2400f, 128, 128);
                var seaMat = RealisticWaterSurfaceLibrary.CreateWaterMaterial(
                    RealisticWaterPreset.OceanCrystalBlue, "PortoLivre_SunsetHarborSea");
                // Shift water chromatic palette gently toward warm sunset reflections while keeping standard Gerstner physics
                if (seaMat.HasProperty("_ShallowColor")) seaMat.SetColor("_ShallowColor", new Color(0.18f, 0.44f, 0.52f, 0.62f));
                if (seaMat.HasProperty("_DeepColor")) seaMat.SetColor("_DeepColor", new Color(0.05f, 0.12f, 0.24f, 0.92f));
                if (seaMat.HasProperty("_FoamColor")) seaMat.SetColor("_FoamColor", new Color(1.00f, 0.88f, 0.72f, 0.88f));
                if (seaMat.HasProperty("_FresnelColor")) seaMat.SetColor("_FresnelColor", new Color(1.00f, 0.68f, 0.42f, 1.00f));
                if (seaMat.HasProperty("_CausticColor")) seaMat.SetColor("_CausticColor", new Color(1.00f, 0.76f, 0.46f, 1.00f));
                if (seaMat.HasProperty("_ScatterColor")) seaMat.SetColor("_ScatterColor", new Color(0.84f, 0.52f, 0.36f, 1.00f));
                mr.sharedMaterial = seaMat;
                mr.receiveShadows = false;
                _fallbackSeaScrollMat = null;
            }
            else
            {
                // Safe normal-mapped animated Fresnel fallback if PD_RealisticWater is unavailable
                mf.sharedMesh = RealisticWaterSurfaceLibrary.CreateSubdividedWaterMesh(
                    "PortoLivre_HarborOceanFallbackMesh", 2400f, 2400f, 48, 48);
                var seaMat = _loader.GetOrCreateMaterial(
                    "HarborSunsetSeaFallback",
                    new Color(0.16f, 0.36f, 0.48f, 0.88f),
                    0.32f, 0.90f,
                    new Color(0.62f, 0.36f, 0.22f) * 0.28f,
                    "Textures/PBR/ground_water",
                    "Textures/PBR/ground_water_normal",
                    new Vector2(64f, 64f),
                    0.95f);
                mr.sharedMaterial = seaMat;
                mr.receiveShadows = true;
                _fallbackSeaScrollMat = seaMat;
            }
        }

        private static void BuildGoldenSunsetPetals(Transform root)
        {
            var go = new GameObject("Vfx_PortoLivre_GoldenSunsetPetals");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(0f, 14f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(8f, 14f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 1.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.46f);
            main.gravityModifier = 0.03f;
            main.maxParticles = 380;
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.80f, 0.42f, 0.90f),
                new Color(1.00f, 0.62f, 0.46f, 0.84f));
            var em = ps.emission;
            em.rateOverTime = 42f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(880f, 24f, 880f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = new ParticleSystem.MinMaxCurve(0.4f, 1.2f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.8f, -0.25f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.4f, 0.5f);
            var ren = go.GetComponent<ParticleSystemRenderer>();
            if (ren != null)
            {
                var mat = BiomeVisualPolishUtility.CreateSoftParticleMaterial(
                    "MAT_PortoLivre_SunsetPetals",
                    new Color(1.00f, 0.78f, 0.44f, 0.88f),
                    additive: false);
                if (mat != null) ren.sharedMaterial = mat;
                ren.shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        private static OpenWorldTerrainBuildResult BuildPortoLivreSculptedTerrain(Transform root)
        {
            var terrainCfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_PortoLivreAnu_AAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_sand",
                    "Textures/PBR/ground_grass",
                    "Textures/PBR/ground_pbr_01_sovereign_plaza",
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/ground_soil",
                    "Textures/PBR/ground_ice"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_sand_normal",
                    "Textures/PBR/ground_grass_normal",
                    "Textures/PBR/ground_pbr_01_sovereign_plaza_normal",
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/ground_soil_normal",
                    "Textures/PBR/ground_ice_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.96f, 0.88f, 0.70f, 1f), // L0: Coastal golden sand
                    new Color(0.58f, 0.82f, 0.52f, 1f), // L1: Harbor garden grass
                    new Color(0.96f, 0.92f, 0.84f, 1f), // L2: Sovereign marble plaza
                    new Color(0.66f, 0.62f, 0.56f, 1f), // L3: Scenic cliff headlands (triplanar)
                    new Color(0.62f, 0.50f, 0.38f, 1f), // L4: Fertile garden soil
                    new Color(0.84f, 0.94f, 1.00f, 1f)  // L5: Sunlit shoreline seafoam sheen
                },
                LayerScales = new[] { 14.0f, 12.0f, 12.0f, 14.0f, 11.0f, 10.0f },
                LayerSmoothness = new[] { 0.34f, 0.28f, 0.62f, 0.26f, 0.22f, 0.86f },
                EmissiveColor = new Color(1.00f, 0.88f, 0.56f, 1f),
                EmissiveIntensity = 0.72f,
                EmissivePulseSpeed = 0.95f,
                WetSmoothness = 0.90f,
                WetDarken = 0.22f,
                MacroStrength = 0.22f,
                HeightBlendContrast = 1.55f,
                TriplanarStartSlope = 0.32f,
                TriplanarSharpness = 3.8f,
                NormalStrength = 1.05f,
                SplatResolution = 512,
                WorldSizeMeters = PortoLivreAnuWorldData.HalfExtentMeters * 2f
            };

            return PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "PortoLivre_CoastalTerrain",
                sizeMeters: PortoLivreAnuWorldData.HalfExtentMeters * 2f,
                sampleVisualY: PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY,
                sampleSoil: PortoLivreAnuTerrainSculptRules.ComputeSoilWeights,
                cfg: terrainCfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void InitializeHabitatsAndShrines()
        {
            if (_habitatDirector == null) return;
            _habitatDirector.Initialize(
                _session,
                "porto_livre_anu",
                PortoLivreAnuWorldData.GetPlanetaryHabitats(),
                PortoLivreAnuWorldData.GetLoreShrines(),
                () => _heroActor != null ? _heroActor.position : Vector3.zero,
                (msg, sec) => ShowToast(msg, sec),
                IsEnglish,
                _shrinesHost,
                (x, z) => PortoLivreAnuWorldData.SampleTerrainVisualY(x, z));
        }

        private void SpawnSavedAnchorNpcs(Transform parent)
        {
            SpawnedSavedAnchorCount = 0;
            var savedList = _session?.MainStory?.SavedAnchorNpcs;
            if (savedList == null || savedList.Count == 0) return;

            var catalog = PortoLivreAnuWorldData.GetAnchorVisualCatalog();
            var host = new GameObject("PortoLivre_SavedAnchorNpcs");
            host.transform.SetParent(parent, false);

            for (int i = 0; i < catalog.Count; i++)
            {
                var spec = catalog[i];
                AnchorFateRecord rec = savedList.Find(r => r != null && r.Survived && string.Equals(r.AnchorNpcId, spec.AnchorNpcId, StringComparison.OrdinalIgnoreCase));
                if (rec == null) continue;

                float ny = PortoLivreAnuWorldData.SampleTerrainVisualY(spec.PosX, spec.PosZ);
                var npcGo = _loader.SpawnStandaloneModel(host.transform, "SavedAnchor_" + spec.AnchorNpcId, spec.ModelResourcePath, new Vector3(spec.PosX, ny, spec.PosZ), spec.YawDegrees, 1.85f, false, true);
                string note = !string.IsNullOrWhiteSpace(rec.NoteOrEpitaph) ? rec.NoteOrEpitaph : $"{spec.DisplayNamePt} vive livre no Porto de ANU.";
                // Leave PortraitKey empty so LoadForDialogueSpeaker is not shadowed by cronicas_de_anu.
                AddStation(npcGo, PortoLivreInteractKind.SavedAnchorNpc, spec.AnchorNpcId,
                    $"{spec.DisplayNamePt} (Salvo)", $"{spec.DisplayNameEn} (Saved)", note, note, 4.2f,
                    portraitKey: "");
                SpawnedSavedAnchorCount++;
            }
        }

        private void AddStation(GameObject go, PortoLivreInteractKind kind, string refId, string namePt, string nameEn, string bodyPt, string bodyEn, float radius, string portraitKey = "")
        {
            var st = go.AddComponent<PortoLivreInteractableStation>();
            st.Kind = kind; st.RefId = refId;
            st.DisplayNamePt = namePt; st.DisplayNameEn = nameEn;
            st.DialogueBodyPt = bodyPt; st.DialogueBodyEn = bodyEn;
            st.PortraitKey = portraitKey ?? "";
            st.SearchRadiusMeters = radius;
            _interactables.Add(st);
        }

        private void SpawnHero()
        {
            float sy = PortoLivreAnuWorldData.SampleWalkableFloorY(PortoLivreAnuWorldData.DefaultSpawnX, PortoLivreAnuWorldData.DefaultSpawnZ, out _);
            _floorY = sy;
            Vector3 spawnPos = new Vector3(PortoLivreAnuWorldData.DefaultSpawnX, sy, PortoLivreAnuWorldData.DefaultSpawnZ);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, 0f, _session, null, false, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_PortoLivreAnu";
                _heroActor.position = new Vector3(spawnPos.x, sy + _heroRig.FootOffsetY, spawnPos.z);
            }
            else
            {
                var fb = PlanetDiscover.Presentation.Combat.WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_PortoLivreAnu"; fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }
            if (_heroActor != null)
                HeroMountRigController.AttachOrGet(_heroActor.gameObject, _session, "Scene_PortoLivreAnu");
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private void OnDisable()
        {
            ClearMapWalkTarget();
            _modalOpen = false;
            UIInputBlocker.SetModalOpen("porto_livre_modal", false);
        }

        private void OnDestroy()
        {
            ClearMapWalkTarget();
            _smartOccluderFader.RestoreAll();
            _modalOpen = false;
            UIInputBlocker.SetModalOpen("porto_livre_modal", false);
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
        }

        public bool TryNavigateToWorldPoint(float worldX, float worldZ)
        {
            var nav = _minimapSource != null ? _minimapSource.Nav : null;
            if (_heroActor == null || nav == null) return false;

            if (!MapDoubleClickWalkRules.TryResolveGridDestination(
                    nav, worldX, worldZ, MapDoubleClickWalkRules.DefaultSnapRadiusCells,
                    out float rx, out float rz))
                return false;

            if (MapDoubleClickWalkRules.HasArrivedXZ(
                    _heroActor.position.x, _heroActor.position.z,
                    rx, rz, MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
            {
                ClearMapWalkTarget();
                return true;
            }

            _mapWalkPath.Clear();
            bool foundPath = nav.FindPathWorld(
                _heroActor.position.x, _heroActor.position.z,
                rx, rz,
                _mapWalkPath,
                snapRadius: MapDoubleClickWalkRules.DefaultSnapRadiusCells);

            if (!foundPath || _mapWalkPath.Count == 0)
            {
                _mapWalkPath.Clear();
                nav.WorldToCell(rx, rz, out int dgx, out int dgy);
                float ry = PortoLivreAnuWorldData.SampleWalkableFloorY(rx, rz, out _);
                _mapWalkPath.Add(new NavPoint(rx, ry, rz, dgx, dgy));
            }

            _mapWalkIndex = 0;
            if (_mapWalkPath.Count > 1)
            {
                var p0 = _mapWalkPath[0];
                var p1 = _mapWalkPath[1];
                float segX = p1.X - p0.X;
                float segZ = p1.Z - p0.Z;
                float toHeroX = _heroActor.position.x - p0.X;
                float toHeroZ = _heroActor.position.z - p0.Z;
                if (segX * toHeroX + segZ * toHeroZ > 0f
                    && nav.CanMoveWorld(_heroActor.position.x, _heroActor.position.z, p1.X, p1.Z))
                {
                    _mapWalkIndex = 1;
                }
            }

            _mapWalkDestX = rx;
            _mapWalkDestZ = rz;
            _mapWalkStuckTimer = 0f;
            _hasMapWalkTarget = true;
            return true;
        }

        public bool TryGetActiveWalkDestination(out float worldX, out float worldZ)
        {
            if (_hasMapWalkTarget)
            {
                worldX = _mapWalkDestX;
                worldZ = _mapWalkDestZ;
                return true;
            }
            worldX = 0f;
            worldZ = 0f;
            return false;
        }

        private void ClearMapWalkTarget()
        {
            _hasMapWalkTarget = false;
            _mapWalkIndex = 0;
            _mapWalkDestX = 0f;
            _mapWalkDestZ = 0f;
            _mapWalkStuckTimer = 0f;
            _mapWalkPath.Clear();
        }

        private GameplayShortcutHost BuildPortoLivreShortcutHost()
        {
            if (_gameplayUi == null) _gameplayUi = GameplayUiRuntime.Ensure(gameObject, _session);
            if (_gameplayUi == null) return null;
            return _gameplayUi.BuildHost(
                _session,
                LocalizationCatalog.T(
                    "Visite o Memorial de Pedra e consagre as Crônicas no Portal das 22 Divindades.",
                    "Visit the Stone Memorial and consecrate the Chronicles at the Portal of the 22 Deities."),
                toggleMap: () => _minimap?.ToggleExpanded(),
                quickSave: () => ActivateCheckpoint(
                    CoracaoAnuIds.Checkpoint03PortoLivre,
                    LocalizationCatalog.T("Porto Livre de ANU", "Free Port of ANU")),
                cycleMinimap: () => _minimap?.CycleMode(),
                tryCloseLegacy: () =>
                {
                    if (_minimap != null && _minimap.CloseExpandedIfOpen()) return true;
                    if (_modalOpen) { CloseModal(); return true; }
                    if (_saveSlotsModal != null && _saveSlotsModal.IsOpen) { _saveSlotsModal.Close(); return true; }
                    return false;
                });
        }

        private void PollGlobalShortcutsInPortoLivre()
        {
            var host = BuildPortoLivreShortcutHost();
            if (host != null) GameplayShortcutRouter.Poll(host);
        }

        private void Update()
        {
            if (_fallbackSeaScrollMat != null)
            {
                float t = Time.time;
                Vector2 off = new Vector2(t * 0.018f, t * 0.011f);
                if (_fallbackSeaScrollMat.HasProperty("_BaseMap")) _fallbackSeaScrollMat.SetTextureOffset("_BaseMap", off);
                if (_fallbackSeaScrollMat.HasProperty("_BumpMap")) _fallbackSeaScrollMat.SetTextureOffset("_BumpMap", -off * 0.7f);
            }
            if (_heroActor == null) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);
            TickToast(dt);
            PollGlobalShortcutsInPortoLivre();

            var kb = Keyboard.current;
            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput();
                TickLocomotion(dt);
                TickInteraction(dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
                if (_modalOpen && kb != null && kb.escapeKey.wasPressedThisFrame) CloseModal();
            }
            UpdateCamera();
            UpdateZoneBanner();
        }

        private void UpdateZoneBanner()
        {
            if (_zoneBannerText == null || _habitatDirector?.CurrentHabitat == null) return;
            string habName = _habitatDirector.CurrentHabitat.GetName(IsEnglish).ToUpperInvariant();
            _zoneBannerText.text = LocalizationCatalog.T(
                $"PORTO LIVRE DE ANU · {habName}",
                $"FREE PORT OF ANU · {habName}");
        }

        private void TickCameraOrbitInput()
        {
            var mouse = Mouse.current; if (mouse == null) return;
            var kb = Keyboard.current;
            bool ctrl = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
            if ((mouse.rightButton.isPressed || ctrl) && (_orbitDragging || !UIInputBlocker.IsWorldPointerBlocked))
            {
                Vector2 pos = mouse.position.ReadValue();
                if (_orbitDragging)
                {
                    Vector2 d = pos - _lastPointer;
                    OrbitYawDegrees += d.x * 0.24f;
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - d.y * 0.18f, 8f, 60f);
                }
                _orbitDragging = true; _lastPointer = pos;
            }
            else _orbitDragging = false;
            if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
            {
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f) OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - s * 0.012f, 5.5f, 22f);
            }
        }

        private bool TryStepPortoLivreCandidate(Vector3 cur, float candX, float candZ, out float sculptedY)
        {
            float ny = PortoLivreAnuWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            sculptedY = ok ? PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY(candX, candZ) : _floorY;
            if (!ok || Mathf.Abs(sculptedY - _floorY) > 3.2f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(sculptedY - _floorY) <= 0.75f ? sculptedY : _floorY;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(cur.x, _floorY, cur.z),
                    new Vector3(candX, sculptedY, candZ),
                    sweepY,
                    CharacterCollisionSweep.DefaultRadius,
                    CharacterCollisionSweep.DefaultHeight,
                    0.75f,
                    _heroIgnoreScratch))
                return false;
            return true;
        }

        private void TickLocomotion(float dt)
        {
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool hasManualMove = move.sqrMagnitude > 0.01f;
            if (hasManualMove && _hasMapWalkTarget)
                ClearMapWalkTarget();

            float habSpeed = _habitatDirector != null ? _habitatDirector.CurrentMoveSpeedMultiplier : 1f;
            bool isMounted = _session != null && _session.IsMounted && _session.ActiveMountSpeedMetersPerSec > 0.01f;
            bool isFlying = isMounted && _session.ActiveMountMode == MountTravelMode.Flight;

            Vector3 cur = _heroActor.position;
            PortoLivreAnuWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curOk);
            if (!isFlying && !curOk)
            {
                _heroIgnoreScratch[0] = _heroActor;
                if (HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                        cur,
                        (Vector3 p, out float gy) =>
                        {
                            PortoLivreAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                            gy = ok ? PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY(p.x, p.z) : p.y;
                            return ok && !CharacterCollisionSweep.IsBlockedAt(p, gy, CharacterCollisionSweep.DefaultRadius, CharacterCollisionSweep.DefaultHeight, 0.75f, _heroIgnoreScratch);
                        },
                        out Vector3 snapped, out float snappedY, 16f))
                {
                    cur.x = snapped.x; cur.z = snapped.z; _floorY = snappedY;
                }
            }

            bool autoWalking = false;
            bool isFinalWaypoint = false;
            float distToTarget = 0f;
            Vector3 wish = Vector3.zero;
            if (hasManualMove)
            {
                wish = (Quaternion.Euler(0f, OrbitYawDegrees, 0f) * new Vector3(move.x, 0f, move.y)).normalized;
            }
            else if (_hasMapWalkTarget)
            {
                if (MapDoubleClickWalkRules.HasArrivedXZ(
                        cur.x, cur.z, _mapWalkDestX, _mapWalkDestZ,
                        MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                {
                    ClearMapWalkTarget();
                }
                else
                {
                    while (_mapWalkIndex < _mapWalkPath.Count - 1
                        && MapDoubleClickWalkRules.HasArrivedXZ(
                            cur.x, cur.z,
                            _mapWalkPath[_mapWalkIndex].X, _mapWalkPath[_mapWalkIndex].Z,
                            MapWalkWaypointPassRadius))
                    {
                        _mapWalkIndex++;
                    }

                    isFinalWaypoint = _mapWalkPath.Count == 0 || _mapWalkIndex >= _mapWalkPath.Count - 1;
                    float targetX = isFinalWaypoint ? _mapWalkDestX : _mapWalkPath[_mapWalkIndex].X;
                    float targetZ = isFinalWaypoint ? _mapWalkDestZ : _mapWalkPath[_mapWalkIndex].Z;
                    float toX = targetX - cur.x;
                    float toZ = targetZ - cur.z;
                    distToTarget = Mathf.Sqrt(toX * toX + toZ * toZ);
                    if (distToTarget > 0.001f)
                    {
                        wish = new Vector3(toX / distToTarget, 0f, toZ / distToTarget);
                        autoWalking = true;
                    }
                    else if (isFinalWaypoint)
                    {
                        ClearMapWalkTarget();
                    }
                }
            }

            bool sprint = !autoWalking && !keysBlocked && DesktopInputRouter.IsSprintHeld();
            float speed = isMounted
                ? TerraNovaLocomotionRules.ComputeEffectiveSpeedMetersPerSec(false, false, sprint, habSpeed, 1f, _session.ActiveMountSpeedMetersPerSec)
                : HeroMoveSpeed * habSpeed * (sprint ? TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier : 1.0f);

            if (wish.sqrMagnitude > 0.001f)
            {
                float prevX = cur.x;
                float prevZ = cur.z;
                float stepLen = autoWalking && isFinalWaypoint ? Mathf.Min(speed * dt, distToTarget) : speed * dt;
                float dx = wish.x * stepLen;
                float dz = wish.z * stepLen;
                if (isFlying)
                {
                    float maxExtent = PortoLivreAnuWorldData.HalfExtentMeters;
                    float candX = Mathf.Clamp(cur.x + dx, -maxExtent, maxExtent);
                    float candZ = Mathf.Clamp(cur.z + dz, -maxExtent, maxExtent);
                    PortoLivreAnuWorldData.SampleWalkableFloorY(candX, candZ, out bool flyOk);
                    cur.x = candX;
                    cur.z = candZ;
                    float targetY = flyOk
                        ? PortoLivreAnuTerrainSculptRules.SampleTerrainSculptedY(candX, candZ)
                        : Mathf.Max(PortoLivreAnuWorldData.SeaLevelY, _floorY);
                    _floorY = Mathf.Lerp(_floorY, targetY, 1f - Mathf.Exp(-8f * dt));
                }
                else if (TryStepPortoLivreCandidate(cur, cur.x + dx, cur.z + dz, out float nextY))
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepPortoLivreCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepPortoLivreCandidate(cur, cur.x, cur.z + dz, out float yZ))
                { cur.z += dz; _floorY = yZ; }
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
                        if (TryStepPortoLivreCandidate(cur, rx, rz, out float ry))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));

                if (autoWalking)
                {
                    if (MapDoubleClickWalkRules.HasArrivedXZ(
                            cur.x, cur.z, _mapWalkDestX, _mapWalkDestZ,
                            MapDoubleClickWalkRules.DefaultArrivalDistanceMeters))
                    {
                        ClearMapWalkTarget();
                    }
                    else
                    {
                        float movedX = cur.x - prevX;
                        float movedZ = cur.z - prevZ;
                        float minMoved = stepLen * 0.08f;
                        if (stepLen > 1e-4f && movedX * movedX + movedZ * movedZ < minMoved * minMoved)
                        {
                            _mapWalkStuckTimer += dt;
                            if (_mapWalkStuckTimer >= MapWalkStuckTimeoutSeconds)
                                ClearMapWalkTarget();
                        }
                        else
                        {
                            _mapWalkStuckTimer = 0f;
                        }
                    }
                }
            }
            cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
            _heroActor.position = cur;
            if (!isMounted)
            {
                var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
                animCtrl?.SetExplorationLocomotion(wish.sqrMagnitude > 0.01f ? (sprint ? 1f : 0.65f) : 0f, sprint, _floorY, dt);
            }
        }

        private void TickInteraction(float dt)
        {
            _nearestStation = null;
            _nearestShrine = null;
            float best = float.MaxValue;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(_heroActor.position, st.transform.position);
                if (d <= st.SearchRadiusMeters && d < best) { best = d; _nearestStation = st; }
            }
            if (_nearestStation == null && _habitatDirector != null)
            {
                _nearestShrine = _habitatDirector.FindNearestShrine(_heroActor.position, 5.2f);
            }

            if (_nearestStation != null)
                _worldPrompt.Tick(MainCamera, _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(IsEnglish ? _nearestStation.DisplayNameEn : _nearestStation.DisplayNamePt, false), true, dt);
            else if (_nearestShrine != null)
                _worldPrompt.Tick(MainCamera, _nearestShrine.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(_nearestShrine.GetTitle(IsEnglish), false), true, dt);
            else _worldPrompt.Hide(dt);

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame)
            {
                if (_nearestStation != null) HandleStation(_nearestStation);
                else if (_nearestShrine != null)
                {
                    ClearMapWalkTarget();
                    _habitatDirector?.TryReadShrine(_nearestShrine, out _);
                }
            }
        }

        private void HandleStation(PortoLivreInteractableStation st)
        {
            ClearMapWalkTarget();
            switch (st.Kind)
            {
                case PortoLivreInteractKind.Checkpoint:
                    ActivateCheckpoint(st.RefId, IsEnglish ? st.DisplayNameEn : st.DisplayNamePt);
                    break;
                case PortoLivreInteractKind.MonumentInspect:
                    OpenModal(
                        IsEnglish ? st.DisplayNameEn : st.DisplayNamePt,
                        IsEnglish ? st.DialogueBodyEn : st.DialogueBodyPt,
                        null,
                        portraitKey: "cronicas_de_anu");
                    break;
                case PortoLivreInteractKind.CrewHero:
                case PortoLivreInteractKind.SavedAnchorNpc:
                    OpenModal(
                        IsEnglish ? st.DisplayNameEn : st.DisplayNamePt,
                        IsEnglish ? st.DialogueBodyEn : st.DialogueBodyPt,
                        null,
                        portraitKey: st.PortraitKey);
                    break;
                case PortoLivreInteractKind.StoneMemorial:
                    OpenStoneMemorialModal();
                    break;
                case PortoLivreInteractKind.SupremeDeitiesPortal:
                    OpenSupremeDeitiesPortalModal();
                    break;
                case PortoLivreInteractKind.MothershipReturnPortal:
                    ReturnToMotherShip();
                    break;
            }
        }

        private void OpenStoneMemorialModal()
        {
            var fallen = _session?.MainStory?.FallenAnchorMemorial;
            var sb = new StringBuilder();
            if (fallen == null || fallen.Count == 0)
            {
                sb.AppendLine(LocalizationCatalog.T(
                    "O Memorial de Pedra brilha intacto. Nenhum Ancora caiu - todas as vidas do Prologo ao Cap. X sobreviveram a sua jornada!",
                    "The Stone Memorial shines blank and unbroken. Every Anchor from the Prologue through Chapter X survived your journey!"));
            }
            else
            {
                sb.AppendLine(LocalizationCatalog.T(
                    "Em memoria de quem ficou pelo caminho:",
                    "In memory of those who fell along the path:"));
                sb.AppendLine();
                for (int i = 0; i < fallen.Count; i++)
                {
                    var rec = fallen[i];
                    if (rec == null) continue;
                    sb.Append("✦ ").Append(rec.AnchorNpcName).Append("\n  ").AppendLine(rec.NoteOrEpitaph);
                }
            }
            OpenModal(
                LocalizationCatalog.T("Memorial de Pedra de ANU", "Stone Memorial of ANU"),
                sb.ToString(),
                null,
                portraitKey: "cronicas_de_anu");
        }

        private void OpenSupremeDeitiesPortalModal()
        {
            bool en = IsEnglish;
            bool epilogueDone = (_progress != null && _progress.EpilogueCompleted)
                || (_session?.Journey != null && _session.Journey.EpilogueCompleted);
            var sb = new StringBuilder();
            sb.AppendLine(CoracaoAnuDialogueCatalog.GetEpilogueClosing(en));
            sb.AppendLine();
            bool hasNucleo = _session?.SideQuests != null && _session.SideQuests.UnlockedArcanaClassIds.Contains(CoracaoAnuIds.NucleoPrimordialClassId);
            sb.AppendLine(hasNucleo
                ? LocalizationCatalog.T("✦ Classe Suprema LIBERADA: Nucleo Primordial (Arcano XXI)", "✦ Supreme Class UNLOCKED: Nucleo Primordial (Arcana XXI)")
                : LocalizationCatalog.T("Conclua o Cap. X para liberar Nucleo Primordial (Arcano XXI).", "Complete Chapter X to unlock Nucleo Primordial (Arcana XXI)."));
            sb.AppendLine();
            var deities = SupremeDeityCatalog.All;
            sb.AppendLine(LocalizationCatalog.T(
                $"22 Supremas Divindades Registradas ({deities.Count}):",
                $"22 Supreme Deities Registered ({deities.Count}):"));
            int shownDeities = 0;
            foreach (var d in deities)
            {
                if (shownDeities++ >= 8) break;
                sb.Append("· ").Append(d.DeityTitle).Append(" (").Append(d.ArcanaClassId).AppendLine(")");
            }
            if (deities.Count > 8)
            {
                sb.AppendLine(LocalizationCatalog.T(
                    $"... (+{deities.Count - 8} na aba de Profissões/Classes)",
                    $"... (+{deities.Count - 8} in Professions/Classes tab)"));
            }

            var btns = new List<(string, Action)>();
            if (!epilogueDone)
            {
                btns.Add((LocalizationCatalog.T(
                    "✦ Consagrar o Memorial e Encerrar Cronicas",
                    "✦ Consecrate the Memorial and End Chronicles"), () =>
                {
                    _session?.CompleteEpiloguePortoLivre();
                    if (_progress != null)
                    {
                        _progress.EpilogueCompleted = true;
                        _session?.SaveCoracaoAnuProgress(_progress.ToSaveString());
                    }
                    CloseModal();
                    ShowToast(LocalizationCatalog.T(
                        "✦ Memorial consagrado! As Cronicas de ANU foram encerradas — Pos-Jogo das 22 Divindades aberto!",
                        "✦ Memorial consecrated! The Chronicles of ANU are complete — 22 Supreme Deities Post-Game unlocked!"), 5.5f);
                }));
            }
            btns.Add((LocalizationCatalog.T(
                "✦ Abrir Classes & 22 Supremas Divindades",
                "✦ Open Classes & 22 Supreme Deities"), () =>
            {
                CloseModal();
                _gameplayUi?.ToggleCharacterTab(_session, CharacterModalTab.Professions);
            }));
            btns.Add((LocalizationCatalog.T(
                "Retornar a Nave-Mae Planetaria",
                "Return to Planetary Mothership"), ReturnToMotherShip));
            OpenModal(
                LocalizationCatalog.T("✦ Portal Pos-Jogo - 22 Supremas Divindades", "✦ Post-Game Portal - 22 Supreme Deities"),
                sb.ToString(),
                btns,
                portraitKey: "cronicas_de_anu");
        }

        private void ActivateCheckpoint(string cpId, string label)
        {
            if (_session == null) return;
            _progress.ActivatedCheckpoints.Add(cpId);
            if (_checkpoints.TryGetValue(cpId, out var vis) && vis != null) vis.SetActivated(true, false);
            _session.SaveCoracaoAnuProgress(_progress.ToSaveString());
            _session.ActivateAndPersistCheckpoint(
                cpId,
                $"Porto Livre de ANU - {label}",
                CoracaoAnuIds.EpilogueSceneName,
                out _, _heroActor.position.x, _heroActor.position.z, _heroActor.eulerAngles.y);
            ShowToast(LocalizationCatalog.T($"✦ Checkpoint Salvo: {label}!", $"✦ Checkpoint Saved: {label}!"), 3.6f);
            _saveSlotsModal?.Open(_session, label, () => ShowToast(LocalizationCatalog.T("Save sincronizado.", "Save synced.")));
        }

        internal void CollectFastTravelCheckpoints(List<FastTravelMapPoint> into)
        {
            if (into == null) return;
            var cps = PortoLivreAnuWorldData.GetCheckpoints();
            for (int i = 0; i < cps.Count; i++)
            {
                var cp = cps[i];
                bool unlocked = cp.CheckpointId == CoracaoAnuIds.Checkpoint03PortoLivre
                             || (_progress != null && _progress.ActivatedCheckpoints.Contains(cp.CheckpointId));
                into.Add(new FastTravelMapPoint
                {
                    CheckpointId = cp.CheckpointId,
                    Label = LocalizationCatalog.T(cp.LabelPt, cp.LabelEn),
                    WorldX = cp.PosX,
                    WorldZ = cp.PosZ,
                    Unlocked = unlocked
                });
            }
        }

        internal bool TryFastTravelToCheckpoint(string checkpointId)
        {
            if (_heroActor == null || string.IsNullOrEmpty(checkpointId)) return false;
            var cps = PortoLivreAnuWorldData.GetCheckpoints();
            for (int i = 0; i < cps.Count; i++)
            {
                var cp = cps[i];
                if (!string.Equals(cp.CheckpointId, checkpointId, StringComparison.OrdinalIgnoreCase)) continue;
                ClearMapWalkTarget();
                float fy = PortoLivreAnuWorldData.SampleWalkableFloorY(cp.PosX, cp.PosZ, out _);
                _floorY = fy;
                _heroActor.position = new Vector3(cp.PosX, fy + (_heroRig != null ? _heroRig.FootOffsetY : 0f), cp.PosZ);
                _habitatDirector?.ForceEvaluateNow(snapFog: false);
                ShowToast(LocalizationCatalog.T($"Viagem rapida: {cp.LabelPt}", $"Fast travel: {cp.LabelEn}"), 2.8f);
                return true;
            }
            return false;
        }

        internal void CollectPortoLivreMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                Vector3 p = st.transform.position;
                switch (st.Kind)
                {
                    case PortoLivreInteractKind.Checkpoint:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "CP", AlwaysVisible = true });
                        break;
                    case PortoLivreInteractKind.MothershipReturnPortal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = LocalizationCatalog.T("NAVE", "SHIP"), AlwaysVisible = true });
                        break;
                    case PortoLivreInteractKind.SupremeDeitiesPortal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = "22 DIV", AlwaysVisible = true });
                        break;
                    case PortoLivreInteractKind.MonumentInspect:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = LocalizationCatalog.T("MONUMENTO", "MONUMENT"), AlwaysVisible = true });
                        break;
                    case PortoLivreInteractKind.CrewHero:
                    case PortoLivreInteractKind.SavedAnchorNpc:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Ally, WorldX = p.x, WorldZ = p.z });
                        break;
                }
            }
        }

        public void ReturnToMotherShip()
        {
            ClearMapWalkTarget();
            if (_session != null)
            {
                _session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private float _smartCamDist = float.NaN;
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _camIgnore = new Transform[1];

        private void UpdateCamera()
        {
            if (MainCamera == null || _heroActor == null) return;
            _camIgnore[0] = _heroActor;
            Vector3 feet = _heroActor.position;
            Vector3 pivot = feet + Vector3.up * 1.75f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(OrbitDistanceMeters, CameraCollisionRules.EmergencyMinDistance);
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                pivot, OrbitYawDegrees, OrbitPitchDegrees, OrbitDistanceMeters, 2.2f, emergencyFloor,
                _smartYawOffsetDeg, _camIgnore, out float smartYawOffset, out float smartPitch, out float smartDist, floorMinY: floorMinY);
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
            float len = delta.magnitude;
            Vector3 camPos = len > 0.05f ? pivot + (delta / len) * Mathf.Min(_smartCamDist, len) : effFullPos;
            if (camPos.y < floorMinY) camPos.y = floorMinY;
            MainCamera.transform.position = camPos;
            MainCamera.transform.LookAt(pivot);
            _smartOccluderFader.Update(MainCamera, feet, pivot, _camIgnore);
        }

        private void BuildHud()
        {
            var canvasGo = new GameObject("PortoLivre_HudCanvas");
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
            brt.anchorMin = new Vector2(0.5f, 1f); brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f); brt.sizeDelta = new Vector2(680f, 38f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.90f, 0.52f), Vector2.zero, new Vector2(660f, 32f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = LocalizationCatalog.T("PORTO LIVRE DE ANU · EPILOGO", "FREE PORT OF ANU · EPILOGUE");

            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.86f); trt.anchorMax = new Vector2(0.5f, 0.86f);
            trt.sizeDelta = new Vector2(820f, 44f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.96f, 0.80f), Vector2.zero, new Vector2(780f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            _minimapSource = new PortoLivreMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, _hudFont, _minimapSource);
            _minimap?.SetHabitatMapSource(_habitatDirector != null ? (IKharDunHabitatMapSource)_habitatDirector : _minimapSource);
            _minimap?.SetFastTravelSource(_minimapSource);
            _minimap?.SetMapWalkTargetSource(_minimapSource);
            _minimap?.SetTeleportToShipHandler(ReturnToMotherShip, () => true);

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () =>
            {
                if (_nearestStation != null) HandleStation(_nearestStation);
                else if (_nearestShrine != null)
                {
                    ClearMapWalkTarget();
                    _habitatDirector?.TryReadShrine(_nearestShrine, out _);
                }
            });
        }

        private void OpenModal(string title, string body, List<(string Label, Action OnClick)> buttons, string portraitKey = "")
        {
            ClearMapWalkTarget();
            if (_dialogueModal == null)
            {
                _dialogueModal = GetComponent<PartyDialogueBoxPanel>() ?? gameObject.AddComponent<PartyDialogueBoxPanel>();
                _dialogueModal.Build(transform);
            }
            _modalOpen = true;
            UIInputBlocker.SetModalOpen("porto_livre_modal", true);
            _dialogueModal.ShowInteractiveDialogue(title, portraitKey ?? "", body, buttons ?? new List<(string, Action)>(), () =>
            {
                _modalOpen = false;
                UIInputBlocker.SetModalOpen("porto_livre_modal", false);
            }, LocalizationCatalog.T("Fechar [ESC]", "Close [ESC]"));
        }

        private void CloseModal()
        {
            if (_dialogueModal != null && _dialogueModal.IsOpen) _dialogueModal.Close();
            _modalOpen = false;
            UIInputBlocker.SetModalOpen("porto_livre_modal", false);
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

        private static void AddPointLight(Transform parent, string name, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.position = pos;
            var l = go.AddComponent<Light>(); l.type = LightType.Point; l.color = col; l.intensity = intensity; l.range = range; l.shadows = LightShadows.None;
        }

        private static Text CreateUiText(string name, Transform parent, Font font, int fontSize, TextAnchor align, Color color, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>(); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var t = go.GetComponent<Text>(); t.font = font; t.fontSize = fontSize; t.alignment = align; t.color = color;
            return t;
        }
    }
}
