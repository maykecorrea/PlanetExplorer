using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.ArchonBase;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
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

namespace PlanetDiscover.Presentation.ArchonBase
{
    public sealed class ArchonBaseInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public ArchonBaseInteractKind Kind;
        public string RefId = "";
        public string DisplayNamePt = "";
        public string DisplayNameEn = "";
        public string DescriptionPt = "";
        public string DescriptionEn = "";
        public float SearchRadiusMeters = 5.8f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    internal sealed class ArchonBaseMinimapSceneSource : IKharDunMinimapSource
    {
        private const int GridSize = 125;
        private const float TileMeters = 8.0f;
        private const float StepMeters = 0.5f;
        private const float OriginMeters = -500.0f;

        private readonly ArchonBaseRuntimeController _ctrl;
        private readonly WalkGridNavGraph _nav;

        public ArchonBaseMinimapSceneSource(ArchonBaseRuntimeController ctrl)
        {
            _ctrl = ctrl;
            _nav = new WalkGridNavGraph(
                GridSize, GridSize, TileMeters, StepMeters,
                walkable: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    ArchonBaseWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok;
                },
                elevationSteps: (gx, gy) =>
                {
                    float wx = OriginMeters + (gx + 0.5f) * TileMeters;
                    float wz = OriginMeters + ((GridSize - 1) - gy + 0.5f) * TileMeters;
                    float fy = ArchonBaseWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
                    return ok ? Mathf.RoundToInt(fy / StepMeters) : 0;
                },
                originX: OriginMeters,
                originZ: OriginMeters);
        }

        public WalkGridNavGraph Nav => _nav;
        public string ZoneTitle => _ctrl != null ? _ctrl.CurrentDistrictBanner : "FORTALEZA ARCONDE";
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

    /// <summary>
    /// Controlador Runtime da <b>Fortaleza Imperial Arconde</b> (<c>Scene_ArchonBase.unity</c>, 1000m x 1000m):
    /// - Exploracao em 3a pessoa WASD + camera orbital sobre cidadela obsidiana/carmesim;
    /// - Carregamento plug-and-play <c>Resources.Load(Models/ArchonBase/...)</c> com fallback 3D real
    ///   (zero caixas cinzas e zero retrabalho ao colar os FBXs definitivos);
    /// - 9 predios imperiais e 6 Generais Arcondes em pedestais do Conselho de Guerra com retratos PNG reais;
    /// - Interagiveis [F] validados por <see cref="InteractableVisualGuard"/> e lancamento direto da
    ///   Conquista Planetaria RTS via <see cref="SquadBattleLauncher.LaunchPlanetaryConquest"/>;
    /// - Zero emojis ou glifos Unicode proibidos em textos de UI (somente PNGs reais).
    /// </summary>
    public sealed class ArchonBaseRuntimeController : MonoBehaviour
    {
        private const string IconArchonCitadelPath = "Textures/UI/PlanetaryConquest/Modules/icon_mod_archon_citadel";
        private const string IconLaunchShipPath = "Textures/UI/Icons/icon_ui_launch_ship";
        private const string BgWarRoomPath = "Textures/UI/PlanetaryConquest/bg_conquest_war_room";

        public Camera MainCamera;
        public float HeroMoveSpeed = 6.8f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 11.2f;

        public Transform HeroTransform => _heroActor;
        public int LoadedDropInCount { get; private set; }
        public int LoadedFallbackCount { get; private set; }
        public int LoadedProceduralFallbackCount { get; private set; }
        public string CurrentDistrictBanner { get; private set; } = "FORTALEZA IMPERIAL ARCONDE";

        private GameSession _session;
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
        private readonly List<ArchonBaseInteractableStation> _interactables = new List<ArchonBaseInteractableStation>();
        private readonly List<(Transform Tr, Vector3 BasePos, float Phase, float Amp, float Speed)> _floatingShips =
            new List<(Transform, Vector3, float, float, float)>();
        private readonly List<(Transform Tr, Vector3 Center, float Radius, float Speed, float Phase)> _patrolSentinels =
            new List<(Transform, Vector3, float, float, float)>();
        private readonly Dictionary<string, bool> _manifestLoadStatus = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);

        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private float _floorY;
        private bool _orbitDragging;
        private Vector2 _lastPointer;

        private ArchonBaseInteractableStation _nearestStation;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();
        private bool _modalOpen;
        private bool _warCouncilOpen;
        private PartyDialogueBoxPanel _dialogueModal;
        private GameplayUiRuntime _gameplayUi;
        private KharDunHudMinimap _minimap;
        private ArchonBaseMinimapSceneSource _minimapSource;
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _zoneBannerText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;

        private GameObject _warCouncilRootGo;
        private Text _warCouncilSelectedText;
        private readonly List<Button> _difficultyButtons = new List<Button>();
        private readonly List<Image> _difficultyBtnImages = new List<Image>();
        private ArchonBaseGeneralSpec _selectedGeneral;
        private SquadAiDifficulty _selectedDifficulty = SquadAiDifficulty.Normal;
        private IReadOnlyList<ArchonBaseGeneralSpec> _generals;
        private IReadOnlyList<PlanetaryHabitatDef> _habitats;

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };
        private readonly Transform[] _heroIgnoreScratch = new Transform[1];

        private bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;
        private bool IsUiBlockingMovement =>
            SquadBattleLauncher.IsActive
            || _modalOpen
            || _warCouncilOpen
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
            MainCamera.clearFlags = CameraClearFlags.Skybox;
            MainCamera.backgroundColor = new Color(0.08f, 0.03f, 0.07f, 1f);
        }

        private void Start() => InitializeRuntime();

        public void InitializeRuntime(GameSession injectedSession = null)
        {
            if (_heroActor != null) return;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession(11900);
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.CurrentSaveSceneName = ArchonBaseWorldData.SceneName;
            _session.CurrentSaveLocationLabel = "Fortaleza Imperial Arconde";

            _generals = ArchonBaseWorldData.GetGenerals();
            _habitats = ArchonBaseWorldData.GetPlanetaryHabitats();
            if (_generals.Count > 0) _selectedGeneral = _generals[0];

            BuildFortressWorld();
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
                    bgm.PlayBgm(GameBgmTrack.DarkCavernAbyss);
                }
            }

            InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "ArchonBase");
            ShowToast(IsEnglish
                ? "Archon Imperial Fortress - Approach the War Table [F] to launch Planetary Conquest RTS."
                : "Fortaleza Imperial Arconde - Acesse a Mesa de Guerra [F] para iniciar a Conquista Planetaria RTS.", 5.0f);
        }

        private void BuildFortressWorld()
        {
            var root = new GameObject("ArchonBase_World3D");
            root.transform.SetParent(transform, false);

            ConfigureAtmosphereAndLighting(root.transform);

            EndlessHorizonVistaController.Attach(
                root.transform,
                EndlessHorizonBiome.Phase8_EclipsePerpetuoTwinSunHorizon,
                Vector3.zero,
                applySkybox: true,
                addSkyFillLight: true);
            BiomeVisualPolishUtility.EnsureBiomePostVolume(root.transform, "ArchonBase_PostVolume", BiomePostPreset.FerrumIX);

            BuildFortressTerrain(root.transform);
            BuildAvenueRunesAndDecorRings(root.transform);
            BuildPlugAndPlayBuildings(root.transform);
            BuildGeneralCouncilPedestals(root.transform);
            BuildCanonicalInteractables(root.transform);
            BuildScenicProps(root.transform);
            BuildAmbientVoidPatrols(root.transform);
            BuildCrimsonEmberParticles(root.transform, "Embers_Altar", new Vector3(ArchonBaseWorldData.AltarCenterX, 3.0f, ArchonBaseWorldData.AltarCenterZ), 6.0f);
            BuildCrimsonEmberParticles(root.transform, "Embers_WarTable", new Vector3(ArchonBaseWorldData.WarTableX, 2.2f, ArchonBaseWorldData.WarTableZ), 4.0f);
            BuildCrimsonEmberParticles(root.transform, "Embers_CitadelGate", new Vector3(ArchonBaseWorldData.CitadelPortalX, 7.5f, ArchonBaseWorldData.CitadelPortalZ), 6.5f);
        }

        private static void ConfigureAtmosphereAndLighting(Transform root)
        {
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.11f, 0.05f, 0.09f, 1f);
            RenderSettings.fogDensity = 0.0018f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.14f, 0.28f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.14f, 0.18f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.10f, 1f);

            var sunGo = new GameObject("Archon_EclipseSun");
            sunGo.transform.SetParent(root, false);
            sunGo.transform.rotation = Quaternion.Euler(34f, -42f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(0.96f, 0.54f, 0.44f, 1f);
            sun.intensity = 1.45f;
            sun.shadows = LightShadows.Soft;

            var rimGo = new GameObject("Archon_VoidRimLight");
            rimGo.transform.SetParent(root, false);
            rimGo.transform.rotation = Quaternion.Euler(26f, 148f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.56f, 0.34f, 0.88f, 1f);
            rim.intensity = 0.58f;
            rim.shadows = LightShadows.None;
        }

        private static void BuildFortressTerrain(Transform root)
        {
            var cfg = new BiomeTerrainMaterialConfig
            {
                MaterialName = "Mat_ArchonBase_ObsidianAAA",
                LayerAlbedoPaths = new[]
                {
                    "Textures/PBR/ground_rock",
                    "Textures/PBR/mat_basalt_ore",
                    "Textures/PBR/mat_slate_armor",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock",
                    "Textures/PBR/ground_asphalt",
                    "Textures/PBR/ground_mud"
                },
                LayerNormalPaths = new[]
                {
                    "Textures/PBR/ground_rock_normal",
                    "Textures/PBR/mat_basalt_ore_normal",
                    "Textures/PBR/mat_slate_armor_normal",
                    "Textures/PBR/ground_pbr_03_crystal_vein_bedrock_normal",
                    "Textures/PBR/ground_asphalt_normal",
                    "Textures/PBR/ground_mud_normal"
                },
                LayerTints = new[]
                {
                    new Color(0.24f, 0.18f, 0.22f, 1f),
                    new Color(0.16f, 0.13f, 0.17f, 1f),
                    new Color(0.22f, 0.19f, 0.26f, 1f),
                    new Color(0.46f, 0.12f, 0.20f, 1f),
                    new Color(0.14f, 0.12f, 0.16f, 1f),
                    new Color(0.18f, 0.11f, 0.13f, 1f)
                },
                LayerScales = new[] { 14.0f, 12.0f, 10.0f, 12.0f, 11.0f, 13.0f },
                LayerSmoothness = new[] { 0.28f, 0.36f, 0.62f, 0.72f, 0.44f, 0.22f },
                EmissiveColor = new Color(0.95f, 0.16f, 0.24f, 1f),
                EmissiveIntensity = 0.92f,
                EmissivePulseSpeed = 0.85f,
                WetSmoothness = 0.82f,
                WetDarken = 0.26f,
                MacroStrength = 0.28f,
                HeightBlendContrast = 1.65f,
                TriplanarStartSlope = 0.28f,
                TriplanarSharpness = 4.2f,
                NormalStrength = 1.15f,
                SplatResolution = 512,
                WorldSizeMeters = ArchonBaseWorldData.HalfExtentMeters * 2f
            };

            PlanetaryRealisticTerrainHelper.BuildSculptedChunkedTerrain(
                root,
                "ArchonBase_ObsidianTerrain",
                sizeMeters: ArchonBaseWorldData.HalfExtentMeters * 2f,
                sampleVisualY: ArchonBaseWorldData.SampleTerrainVisualY,
                sampleSoil: ArchonBaseWorldData.ComputeSoilWeights,
                cfg: cfg,
                chunksPerSide: 6,
                quadsPerChunk: 48,
                addMeshColliders: false);
        }

        private void BuildAvenueRunesAndDecorRings(Transform root)
        {
            var crimsonGlowMat = GetOrCreateMaterial(
                "ArchonCrimsonGlow",
                new Color(0.92f, 0.14f, 0.24f, 1f),
                0.35f, 0.88f,
                new Color(1.00f, 0.16f, 0.26f) * 2.2f);
            var obsidianRingMat = GetOrCreateMaterial(
                "ArchonObsidianSlab",
                new Color(0.11f, 0.09f, 0.14f, 1f),
                0.58f, 0.72f,
                null,
                "Textures/PBR/mat_slate_armor");

            float altarY = ArchonBaseWorldData.SampleTerrainVisualY(ArchonBaseWorldData.AltarCenterX, ArchonBaseWorldData.AltarCenterZ);
            var daisBase = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            daisBase.name = "CouncilDais_ObsidianBase";
            DestroySafe(daisBase.GetComponent<Collider>());
            daisBase.transform.SetParent(root, false);
            daisBase.transform.position = new Vector3(ArchonBaseWorldData.AltarCenterX, altarY - 0.10f, ArchonBaseWorldData.AltarCenterZ);
            daisBase.transform.localScale = new Vector3(68f, 0.16f, 68f);
            daisBase.GetComponent<MeshRenderer>().sharedMaterial = obsidianRingMat;

            var daisRing = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            daisRing.name = "CouncilDais_CrimsonRing";
            DestroySafe(daisRing.GetComponent<Collider>());
            daisRing.transform.SetParent(root, false);
            daisRing.transform.position = new Vector3(ArchonBaseWorldData.AltarCenterX, altarY + 0.02f, ArchonBaseWorldData.AltarCenterZ);
            daisRing.transform.localScale = new Vector3(24f, 0.03f, 24f);
            daisRing.GetComponent<MeshRenderer>().sharedMaterial = crimsonGlowMat;

            float wtY = ArchonBaseWorldData.SampleTerrainVisualY(ArchonBaseWorldData.WarTableX, ArchonBaseWorldData.WarTableZ);
            var wtRing = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
            wtRing.name = "WarTable_CrimsonRing";
            DestroySafe(wtRing.GetComponent<Collider>());
            wtRing.transform.SetParent(root, false);
            wtRing.transform.position = new Vector3(ArchonBaseWorldData.WarTableX, wtY + 0.03f, ArchonBaseWorldData.WarTableZ);
            wtRing.transform.localScale = new Vector3(14f, 0.03f, 14f);
            wtRing.GetComponent<MeshRenderer>().sharedMaterial = crimsonGlowMat;
        }

        private void BuildPlugAndPlayBuildings(Transform root)
        {
            var host = new GameObject("ArchonBase_NineBuildings_PlugAndPlay");
            host.transform.SetParent(root, false);

            var buildings = ArchonBaseWorldData.GetBuildings();
            for (int i = 0; i < buildings.Count; i++)
            {
                var b = buildings[i];
                float y = ArchonBaseWorldData.SampleTerrainVisualY(b.PosX, b.PosZ);
                var go = SpawnPlugAndPlayModel(
                    host.transform,
                    "Building_" + b.AssetKey,
                    b.PrimaryModelResourcePath,
                    b.FallbackModelResourcePath,
                    b.ArchitecturalFallbackPath,
                    new Vector3(b.PosX, y, b.PosZ),
                    b.YawDegrees,
                    b.TargetHeightMeters,
                    b.SolidCollider,
                    isInteractable: false,
                    applyObsidianTintOnFallback: true,
                    out bool usedDropIn);

                _manifestLoadStatus[b.AssetKey] = usedDropIn;
                AddPointLight(
                    go.transform,
                    "Light_" + b.AssetKey,
                    new Vector3(0f, Mathf.Clamp(b.TargetHeightMeters * 0.55f, 4f, 14f), 0f),
                    new Color(0.96f, 0.22f, 0.30f),
                    b.AssetKey == ArchonBaseWorldData.KeyCathedralCitadel ? 6.0f : 3.2f,
                    b.AssetKey == ArchonBaseWorldData.KeyCathedralCitadel ? 48f : 26f);
            }
        }

        private void BuildGeneralCouncilPedestals(Transform root)
        {
            var host = new GameObject("ArchonBase_SixGenerals_Council");
            host.transform.SetParent(root, false);

            var pedMat = GetOrCreateMaterial(
                "ArchonGeneralPedestal",
                new Color(0.14f, 0.11f, 0.18f, 1f),
                0.65f, 0.72f,
                new Color(0.32f, 0.06f, 0.10f),
                "Textures/PBR/mat_basalt_ore");
            var ringMat = GetOrCreateMaterial(
                "ArchonPedestalRing",
                new Color(0.94f, 0.18f, 0.28f, 1f),
                0.3f, 0.9f,
                new Color(1.00f, 0.18f, 0.26f) * 2.0f);

            for (int i = 0; i < _generals.Count; i++)
            {
                var g = _generals[i];
                float baseY = ArchonBaseWorldData.SampleTerrainVisualY(g.PosX, g.PosZ);

                var slot = new GameObject("GeneralPedestal_" + g.GeneralId);
                slot.transform.SetParent(host.transform, false);
                slot.transform.position = new Vector3(g.PosX, baseY, g.PosZ);
                slot.transform.rotation = Quaternion.Euler(0f, g.YawDegrees, 0f);

                const float pedestalHeight = 1.05f;
                WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    "PedestalBase_" + g.GeneralId,
                    slot.transform,
                    new Vector3(0f, pedestalHeight * 0.5f, 0f),
                    new Vector3(2.4f, pedestalHeight * 0.5f, 2.4f),
                    pedMat,
                    addCollider: true);

                var glowRing = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Cylinder);
                glowRing.name = "PedestalRing_" + g.GeneralId;
                DestroySafe(glowRing.GetComponent<Collider>());
                glowRing.transform.SetParent(slot.transform, false);
                glowRing.transform.localPosition = new Vector3(0f, pedestalHeight + 0.02f, 0f);
                glowRing.transform.localScale = new Vector3(3.6f, 0.04f, 3.6f);
                glowRing.GetComponent<MeshRenderer>().sharedMaterial = ringMat;

                SpawnPlugAndPlayModel(
                    slot.transform,
                    "Model_" + g.GeneralId,
                    g.PrimaryModelResourcePath,
                    g.FallbackModelResourcePath,
                    null,
                    new Vector3(g.PosX, baseY + pedestalHeight, g.PosZ),
                    g.YawDegrees,
                    g.TargetHeightMeters,
                    solidCollider: false,
                    isInteractable: true,
                    applyObsidianTintOnFallback: false,
                    out bool usedDropIn);

                _manifestLoadStatus[g.GeneralId] = usedDropIn;
                AddPointLight(slot.transform, "Light_" + g.GeneralId, new Vector3(0f, pedestalHeight + 2.4f, 1.2f), new Color(1.00f, 0.28f, 0.34f), 2.6f, 14f);

                AddStation(
                    slot,
                    ArchonBaseInteractKind.GeneralPedestal,
                    g.GeneralId,
                    $"{g.DisplayNamePt} - {g.TitlePt}",
                    $"{g.DisplayNameEn} - {g.TitlePt}",
                    g.LorePt,
                    g.LorePt,
                    4.8f);
            }
        }

        private void BuildCanonicalInteractables(Transform root)
        {
            var host = new GameObject("ArchonBase_Interactables");
            host.transform.SetParent(root, false);

            var specs = ArchonBaseWorldData.GetInteractables();
            for (int i = 0; i < specs.Count; i++)
            {
                var st = specs[i];
                float y = ArchonBaseWorldData.SampleTerrainVisualY(st.PosX, st.PosZ);
                var go = SpawnPlugAndPlayModel(
                    host.transform,
                    "Interactable_" + st.StationId,
                    st.PrimaryModelResourcePath,
                    st.FallbackModelResourcePath,
                    null,
                    new Vector3(st.PosX, y, st.PosZ),
                    st.YawDegrees,
                    st.TargetHeightMeters,
                    st.SolidCollider,
                    isInteractable: true,
                    applyObsidianTintOnFallback: st.Kind == ArchonBaseInteractKind.CitadelPortal || st.Kind == ArchonBaseInteractKind.WarTable,
                    out _);

                AddStation(go, st.Kind, st.RefId, st.DisplayNamePt, st.DisplayNameEn, st.DescriptionPt, st.DescriptionEn, st.SearchRadiusMeters);
                AddPointLight(
                    go.transform,
                    "Beacon_" + st.StationId,
                    new Vector3(0f, Mathf.Clamp(st.TargetHeightMeters * 0.85f, 2.2f, 8.5f), 0f),
                    st.Kind == ArchonBaseInteractKind.StarshipDock ? new Color(0.55f, 0.78f, 1.00f) : new Color(1.00f, 0.24f, 0.30f),
                    3.8f,
                    22f);
            }
        }

        private void BuildScenicProps(Transform root)
        {
            var host = new GameObject("ArchonBase_ScenicProps");
            host.transform.SetParent(root, false);

            var props = ArchonBaseWorldData.GetScenicProps();
            for (int i = 0; i < props.Count; i++)
            {
                var sp = props[i];
                var go = SpawnPlugAndPlayModel(
                    host.transform,
                    sp.SlotId,
                    null,
                    sp.ResourcePath,
                    null,
                    new Vector3(sp.PosX, sp.PosY, sp.PosZ),
                    sp.YawDegrees,
                    sp.TargetHeightMeters,
                    sp.SolidCollider,
                    isInteractable: false,
                    applyObsidianTintOnFallback: sp.ApplyObsidianTint,
                    out _);

                if (sp.IsFloatingShip)
                    _floatingShips.Add((go.transform, go.transform.position, i * 1.13f, 1.35f, 0.55f + (i % 3) * 0.14f));
            }
        }

        private void BuildAmbientVoidPatrols(Transform root)
        {
            var host = new GameObject("ArchonBase_PatrolSentinels");
            host.transform.SetParent(root, false);

            SpawnPatrol(host.transform, "Patrol_VoidBeetle", "Models/Monsters/monster_void_beetle", new Vector3(-28f, 0f, -92f), 14f, 0.34f, 0f, 2.15f);
            SpawnPatrol(host.transform, "Patrol_ObsidianHound", "Models/Monsters/monster_obsidian_hound", new Vector3(28f, 0f, -92f), 14f, 0.42f, Mathf.PI, 1.85f);
        }

        private void SpawnPatrol(Transform parent, string name, string path, Vector3 center, float radius, float speed, float phase, float height)
        {
            float cy = ArchonBaseWorldData.SampleTerrainVisualY(center.x, center.z);
            var go = SpawnPlugAndPlayModel(
                parent, name, null, path, null,
                new Vector3(center.x + radius, cy, center.z),
                0f, height, solidCollider: false, isInteractable: false, applyObsidianTintOnFallback: false, out _);
            _patrolSentinels.Add((go.transform, center, radius, speed, phase));
        }

        private void BuildCrimsonEmberParticles(Transform parent, string name, Vector3 pos, float radius)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;

            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 4.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.45f, 1.25f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.18f, 0.48f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.24f, 0.26f, 0.80f),
                new Color(0.68f, 0.22f, 0.88f, 0.55f));
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;

            var emission = ps.emission;
            emission.rateOverTime = 10f;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = radius;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.y = new ParticleSystem.MinMaxCurve(0.55f, 1.35f);

            var ren = go.GetComponent<ParticleSystemRenderer>();
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "MAT_ArchonEmbers_" + name };
            var softTex = BiomeVisualPolishUtility.GetSoftRadialTexture();
            if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", softTex);
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", softTex);
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
            ren.sharedMaterial = mat;
        }

        private GameObject SpawnPlugAndPlayModel(
            Transform parent,
            string name,
            string primaryPath,
            string fallbackPath,
            string secondaryFallbackPath,
            Vector3 worldPos,
            float yawDegrees,
            float targetHeight,
            bool solidCollider,
            bool isInteractable,
            bool applyObsidianTintOnFallback,
            out bool usedDropIn)
        {
            usedDropIn = false;
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.position = worldPos;
            root.transform.rotation = Quaternion.Euler(0f, yawDegrees, 0f);

            GameObject prefab = null;
            if (!string.IsNullOrEmpty(primaryPath))
            {
                prefab = Resources.Load<GameObject>(primaryPath);
                if (prefab != null)
                {
                    usedDropIn = true;
                    LoadedDropInCount++;
                }
            }

            if (prefab == null && !string.IsNullOrEmpty(fallbackPath))
            {
                prefab = Resources.Load<GameObject>(fallbackPath);
                if (prefab != null) LoadedFallbackCount++;
            }

            if (prefab == null && !string.IsNullOrEmpty(secondaryFallbackPath))
            {
                prefab = Resources.Load<GameObject>(secondaryFallbackPath);
                if (prefab != null) LoadedFallbackCount++;
            }

            if (prefab != null)
            {
                var inst = Instantiate(prefab, root.transform);
                inst.name = name + "_Model";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    DestroySafe(col);

                SanitizeAndTintMaterials(inst, name, !usedDropIn && applyObsidianTintOnFallback);
                NormalizeAndGround(inst, targetHeight, isInteractable);
            }
            else
            {
                LoadedProceduralFallbackCount++;
                BuildObsidianCrimsonFallbackVisual(root.transform, name, targetHeight, isInteractable);
            }

            if (solidCollider)
            {
                var col = root.AddComponent<BoxCollider>();
                float width = Mathf.Clamp(targetHeight * 0.65f, 1.2f, 18f);
                col.center = new Vector3(0f, targetHeight * 0.5f, 0f);
                col.size = new Vector3(width, Mathf.Max(1.4f, targetHeight), width);
            }

            return root;
        }

        private void SanitizeAndTintMaterials(GameObject inst, string label, bool applyObsidianTint)
        {
            var fallbackObsidian = GetOrCreateMaterial(
                "ArchonObsidianFallback",
                new Color(0.16f, 0.12f, 0.20f, 1f),
                0.62f, 0.68f,
                new Color(0.42f, 0.08f, 0.14f),
                "Textures/PBR/mat_basalt_ore");

            var renderers = inst.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                var ren = renderers[r];
                if (ren == null) continue;
                var mats = ren.sharedMaterials;
                if (mats == null || mats.Length == 0)
                {
                    ren.sharedMaterial = fallbackObsidian;
                    continue;
                }

                bool dirty = false;
                for (int m = 0; m < mats.Length; m++)
                {
                    var mat = mats[m];
                    if (mat == null || mat.shader == null || !mat.shader.isSupported
                        || string.Equals(mat.shader.name, "Hidden/InternalErrorShader", StringComparison.OrdinalIgnoreCase))
                    {
                        mats[m] = fallbackObsidian;
                        dirty = true;
                    }
                    else if (applyObsidianTint)
                    {
                        var cloned = new Material(mat) { name = mat.name + "_ArchonTint" };
                        Color baseTint = new Color(0.42f, 0.30f, 0.40f, 1f);
                        if (cloned.HasProperty("_BaseColor"))
                            cloned.SetColor("_BaseColor", cloned.GetColor("_BaseColor") * baseTint);
                        if (cloned.HasProperty("_Color"))
                            cloned.SetColor("_Color", cloned.GetColor("_Color") * baseTint);
                        if (cloned.HasProperty("_EmissionColor"))
                        {
                            cloned.EnableKeyword("_EMISSION");
                            cloned.SetColor("_EmissionColor", new Color(0.48f, 0.06f, 0.12f, 1f));
                        }
                        mats[m] = cloned;
                        dirty = true;
                    }
                }
                if (dirty) ren.sharedMaterials = mats;
            }

            if (!applyObsidianTint)
                AAAVisualMaterialUpgrader.UpgradeInstantiatedModel(inst, string.IsNullOrEmpty(label) ? "ArchonBase" : label);
        }

        private static void NormalizeAndGround(GameObject inst, float targetHeight, bool isInteractable)
        {
            if (inst == null || !TryComputeCombinedBounds(inst, out var bounds)) return;
            float curH = Mathf.Max(0.05f, bounds.size.y);
            float curHoriz = Mathf.Max(0.05f, Mathf.Max(bounds.size.x, bounds.size.z));
            float scale = targetHeight > 0.1f ? (targetHeight / curH) : 1f;
            if (isInteractable && curHoriz * scale > 22.5f)
                scale = 22.5f / curHoriz;

            scale = Mathf.Clamp(scale, 0.01f, 60f);
            inst.transform.localScale = Vector3.one * scale;

            if (TryComputeCombinedBounds(inst, out var scaledBounds))
            {
                float parentY = inst.transform.parent != null ? inst.transform.parent.position.y : 0f;
                inst.transform.localPosition += new Vector3(0f, parentY - scaledBounds.min.y, 0f);
            }
        }

        private void BuildObsidianCrimsonFallbackVisual(Transform parent, string name, float targetHeight, bool isInteractable)
        {
            float w = Mathf.Clamp(targetHeight * 0.45f, 1.0f, isInteractable ? 14f : 22f);
            float h = Mathf.Clamp(targetHeight, 1.2f, 28f);
            var obsMat = GetOrCreateMaterial(
                "ArchonProceduralObsidian",
                new Color(0.14f, 0.10f, 0.18f, 1f),
                0.70f, 0.65f,
                new Color(0.20f, 0.04f, 0.08f),
                "Textures/PBR/mat_gunmetal_steel");
            var crimMat = GetOrCreateMaterial(
                "ArchonProceduralCrimson",
                new Color(0.92f, 0.14f, 0.24f, 1f),
                0.4f, 0.9f,
                new Color(1.00f, 0.14f, 0.24f) * 2.1f);

            WorldSculptedPrimitiveUtility.CreateLocalColumn(
                name + "_Body", parent, new Vector3(0f, h * 0.5f, 0f), new Vector3(w * 0.65f, h * 0.5f, w * 0.65f), obsMat, addCollider: false);
            WorldSculptedPrimitiveUtility.CreateLocalDome(
                name + "_Core", parent, new Vector3(0f, h * 0.86f, 0f), new Vector3(w * 0.36f, h * 0.22f, w * 0.36f), crimMat, addCollider: false);
        }

        private Material GetOrCreateMaterial(string key, Color color, float metallic, float smoothness, Color? emission = null, string albedoTexPath = null)
        {
            if (_matCache.TryGetValue(key, out var cached) && cached != null) return cached;

            var shader = Shader.Find("Universal Render Pipeline/Lit")
                      ?? Shader.Find("Universal Render Pipeline/Simple Lit")
                      ?? Shader.Find("Standard")
                      ?? Shader.Find("Sprites/Default");
            var mat = new Material(shader) { name = "MAT_ArchonBase_" + key };
            if (!string.IsNullOrEmpty(albedoTexPath))
            {
                var tex = Resources.Load<Texture2D>(albedoTexPath);
                if (tex != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                    if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
                }
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (emission.HasValue && mat.HasProperty("_EmissionColor"))
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", emission.Value);
            }
            _matCache[key] = mat;
            return mat;
        }

        private void AddStation(GameObject go, ArchonBaseInteractKind kind, string refId, string namePt, string nameEn, string descPt, string descEn, float radius)
        {
            var st = go.AddComponent<ArchonBaseInteractableStation>();
            st.Kind = kind;
            st.RefId = refId;
            st.DisplayNamePt = namePt;
            st.DisplayNameEn = nameEn;
            st.DescriptionPt = descPt;
            st.DescriptionEn = descEn;
            st.SearchRadiusMeters = radius;
            _interactables.Add(st);
        }

        private void SpawnHero()
        {
            float sy = ArchonBaseWorldData.SampleWalkableFloorY(ArchonBaseWorldData.DefaultSpawnX, ArchonBaseWorldData.DefaultSpawnZ, out _);
            _floorY = sy;
            Vector3 spawnPos = new Vector3(ArchonBaseWorldData.DefaultSpawnX, sy, ArchonBaseWorldData.DefaultSpawnZ);
            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(null, spawnPos, ArchonBaseWorldData.DefaultSpawnYaw, _session, null, false, true);
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_ArchonBase";
                _heroActor.position = new Vector3(spawnPos.x, sy + _heroRig.FootOffsetY, spawnPos.z);
            }
            else
            {
                var fb = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                fb.name = "Hero_ArchonBase";
                fb.transform.position = spawnPos + Vector3.up;
                _heroActor = fb.transform;
            }
        }

        private void OnDisable()
        {
            _modalOpen = false;
            _warCouncilOpen = false;
            UIInputBlocker.SetModalOpen("archon_base_modal", false);
        }

        private void OnDestroy()
        {
            _modalOpen = false;
            _warCouncilOpen = false;
            UIInputBlocker.SetModalOpen("archon_base_modal", false);
        }

        private void Update()
        {
            if (_heroActor == null || SquadBattleLauncher.IsActive) return;

            float dt = Mathf.Min(0.05f, Time.deltaTime);
            TickToast(dt);
            TickAmbientAnimations();

            var kb = Keyboard.current;
            if (!UIInputBlocker.AreGameplayKeysBlocked && GameInputBindings.WasPressed(GameInputAction.Map) && !_modalOpen && !_warCouncilOpen)
                _minimap?.ToggleExpanded();

            if (!IsUiBlockingMovement)
            {
                TickCameraOrbitInput();
                TickLocomotion(dt);
                TickInteraction(dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
                if (kb != null && kb.escapeKey.wasPressedThisFrame)
                {
                    if (_warCouncilOpen) CloseWarCouncilModal();
                    else if (_modalOpen) CloseModal();
                }
            }

            UpdateCamera();
            UpdateZoneBanner();
        }

        private void TickAmbientAnimations()
        {
            float t = Time.time;
            for (int i = 0; i < _floatingShips.Count; i++)
            {
                var s = _floatingShips[i];
                if (s.Tr == null) continue;
                s.Tr.position = s.BasePos + new Vector3(0f, Mathf.Sin(t * s.Speed + s.Phase) * s.Amp, 0f);
            }

            for (int i = 0; i < _patrolSentinels.Count; i++)
            {
                var p = _patrolSentinels[i];
                if (p.Tr == null) continue;
                float ang = t * p.Speed + p.Phase;
                float px = p.Center.x + Mathf.Cos(ang) * p.Radius;
                float pz = p.Center.z + Mathf.Sin(ang) * p.Radius;
                float py = ArchonBaseWorldData.SampleTerrainVisualY(px, pz);
                Vector3 nextPos = new Vector3(px, py, pz);
                Vector3 dir = new Vector3(-Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                p.Tr.position = nextPos;
                if (dir.sqrMagnitude > 0.001f)
                    p.Tr.rotation = Quaternion.LookRotation(dir, Vector3.up);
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
                    OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - d.y * 0.18f, 8f, 62f);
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
                float s = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(s) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - s * 0.012f, 5.5f, 24f);
            }
        }

        private bool TryStepCandidate(Vector3 cur, float candX, float candZ, out float outY)
        {
            outY = ArchonBaseWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || Mathf.Abs(outY - _floorY) > 3.2f) return false;
            _heroIgnoreScratch[0] = _heroActor;
            float sweepY = Mathf.Abs(outY - _floorY) <= 0.75f ? outY : _floorY;
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(
                    new Vector3(cur.x, _floorY, cur.z),
                    new Vector3(candX, outY, candZ),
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
                { cur.x += dx; cur.z += dz; _floorY = nextY; }
                else if (Mathf.Abs(dx) > 1e-4f && TryStepCandidate(cur, cur.x + dx, cur.z, out float yX))
                { cur.x += dx; _floorY = yX; }
                else if (Mathf.Abs(dz) > 1e-4f && TryStepCandidate(cur, cur.x, cur.z + dz, out float yZ))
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
                        if (TryStepCandidate(cur, rx, rz, out float ry))
                        { cur.x = rx; cur.z = rz; _floorY = ry; break; }
                    }
                }
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(wish, Vector3.up), 1f - Mathf.Exp(-12f * dt));
            }

            cur.y = _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f);
            _heroActor.position = cur;
            var animCtrl = _heroActor.GetComponentInChildren<HeroAnimationController>(true);
            animCtrl?.SetExplorationLocomotion(wish.sqrMagnitude > 0.01f ? (sprint ? 1f : 0.65f) : 0f, sprint, _floorY, dt);
        }

        private void TickInteraction(float dt)
        {
            _nearestStation = null;
            float best = float.MaxValue;
            for (int i = 0; i < _interactables.Count; i++)
            {
                var st = _interactables[i];
                if (st == null || !st.gameObject.activeInHierarchy) continue;
                float d = Vector3.Distance(_heroActor.position, st.transform.position);
                if (d <= st.SearchRadiusMeters && d < best)
                {
                    best = d;
                    _nearestStation = st;
                }
            }

            if (_nearestStation != null)
            {
                string lbl = IsEnglish ? _nearestStation.DisplayNameEn : _nearestStation.DisplayNamePt;
                _worldPrompt.Tick(
                    MainCamera,
                    _nearestStation.transform.position + Vector3.up * WorldInteractPromptView.WorldHeightOffset,
                    WorldInteractPromptView.CurrentInteractText(lbl, false),
                    true,
                    dt);
            }
            else
            {
                _worldPrompt.Hide(dt);
            }

            var kb = Keyboard.current;
            if (kb != null && kb.fKey.wasPressedThisFrame && _nearestStation != null)
                HandleStation(_nearestStation);
        }

        private void HandleStation(ArchonBaseInteractableStation st)
        {
            switch (st.Kind)
            {
                case ArchonBaseInteractKind.WarTable:
                case ArchonBaseInteractKind.GeneralsAltar:
                    OpenWarCouncilModal();
                    break;
                case ArchonBaseInteractKind.StarshipDock:
                    OpenStarshipDockModal();
                    break;
                case ArchonBaseInteractKind.DarkExtractor:
                    OpenDarkExtractorManifestModal();
                    break;
                case ArchonBaseInteractKind.CitadelPortal:
                    SelectGeneralById("gen_archon_malakor_avatar");
                    OpenWarCouncilModal();
                    break;
                case ArchonBaseInteractKind.GeneralPedestal:
                    SelectGeneralById(st.RefId);
                    OpenGeneralDossierModal(_selectedGeneral);
                    break;
            }
        }

        private void SelectGeneralById(string generalId)
        {
            if (_generals == null) return;
            for (int i = 0; i < _generals.Count; i++)
            {
                if (string.Equals(_generals[i].GeneralId, generalId, StringComparison.OrdinalIgnoreCase))
                {
                    _selectedGeneral = _generals[i];
                    RefreshWarCouncilSelectionLabel();
                    return;
                }
            }
        }

        public void LaunchConquestAgainstGeneral(ArchonBaseGeneralSpec gen)
        {
            if (gen == null && _generals != null && _generals.Count > 0) gen = _generals[0];
            if (gen == null) return;

            CloseWarCouncilModal();
            CloseModal();
            SquadBattleLauncher.LaunchPlanetaryConquest(
                gen.TargetPlanetId,
                gen.TargetPlanetNamePt,
                Mathf.Max(1, gen.MinPlanetTier),
                _selectedDifficulty);
        }

        public void ReturnToMotherShip()
        {
            CloseWarCouncilModal();
            CloseModal();
            if (_session != null)
            {
                _session.EnterMotherShipDeck(MotherShipDeckLevel.Level1_Cockpit);
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
            }
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base", LoadSceneMode.Single);
        }

        private void OpenStarshipDockModal()
        {
            bool en = IsEnglish;
            var btns = new List<(string, Action)>
            {
                (en ? "Return to Mothership / Space" : "Retornar a Nave-Mae / Espaco", ReturnToMotherShip),
                (en ? "Open War Council" : "Abrir Conselho de Guerra", () => { CloseModal(); OpenWarCouncilModal(); })
            };
            OpenModal(
                en ? "Imperial Starship Dock" : "Doca Estelar Imperial",
                en
                    ? "Imperial orbital berth active. Embark back to the Planetary Mothership or review active RTS conquests."
                    : "Plataforma orbital ativa. Embarque de volta para a Nave-Mae Planetaria ou acesse o Conselho de Guerra.",
                btns);
        }

        private void OpenDarkExtractorManifestModal()
        {
            bool en = IsEnglish;
            var entries = ArchonBaseAssetManifest.AllEntries;
            int dropInBuildings = 0;
            int dropInGenerals = 0;
            for (int i = 0; i < entries.Count; i++)
            {
                if (_manifestLoadStatus.TryGetValue(entries[i].AssetKey, out bool isDrop) && isDrop)
                {
                    if (entries[i].Category == ArchonBaseAssetCategory.Building) dropInBuildings++;
                    else dropInGenerals++;
                }
            }

            var sb = new StringBuilder();
            sb.AppendLine(en
                ? $"Plug-and-Play Status ({ArchonBaseAssetManifest.DiskModelsRelativeFolder}/):"
                : $"Status Plug-and-Play ({ArchonBaseAssetManifest.DiskModelsRelativeFolder}/):");
            sb.AppendLine($"- Predios FBX customizados ativos: {dropInBuildings}/9");
            sb.AppendLine($"- Generais FBX customizados ativos: {dropInGenerals}/6");
            sb.AppendLine($"- Fallbacks 3D reais carregados: {LoadedFallbackCount}");
            sb.AppendLine();
            sb.AppendLine(en
                ? "Drop matching .fbx files into Models/ArchonBase/ to replace fallbacks automatically."
                : "Cole os arquivos .fbx correspondentes em Models/ArchonBase/ para substituir automaticamente os fallbacks.");

            var btns = new List<(string, Action)>
            {
                (en ? "Open War Council (RTS)" : "Abrir Conselho de Guerra (RTS)", () => { CloseModal(); OpenWarCouncilModal(); })
            };
            OpenModal(en ? "Dark Extractor - Asset Telemetry" : "Extrator Sombrio - Telemetria 3D", sb.ToString(), btns);
        }

        private void OpenGeneralDossierModal(ArchonBaseGeneralSpec gen)
        {
            if (gen == null) return;
            bool en = IsEnglish;
            var def = SquadConquestCatalog.GetArchonGeneral(gen.GeneralId);
            int skillCount = def != null && def.HeroDef != null ? def.HeroDef.Abilities.Count : 4;
            var sb = new StringBuilder();
            sb.AppendLine($"{gen.TitlePt} | {gen.RolePt}");
            sb.AppendLine($"Tier Minimo: T{gen.MinPlanetTier} | Teatro: {gen.TargetPlanetNamePt} | Skills: {skillCount}");
            sb.AppendLine();
            sb.AppendLine(gen.LorePt);

            var btns = new List<(string, Action)>
            {
                (en ? $"Challenge {gen.DisplayNameEn} (RTS)" : $"Desafiar {gen.DisplayNamePt} (RTS)", () => LaunchConquestAgainstGeneral(gen)),
                (en ? "View All 6 Generals" : "Ver Todos os 6 Generais", () => { CloseModal(); OpenWarCouncilModal(); })
            };
            OpenModal(en ? gen.DisplayNameEn : gen.DisplayNamePt, sb.ToString(), btns);
        }

        public void OpenWarCouncilModal()
        {
            if (_warCouncilRootGo == null) BuildWarCouncilModal();
            if (_modalOpen) CloseModal();
            _warCouncilOpen = true;
            _warCouncilRootGo.SetActive(true);
            RefreshWarCouncilSelectionLabel();
            RefreshDifficultyButtonsVisual();
            UIInputBlocker.SetModalOpen("archon_base_modal", true);
        }

        public void CloseWarCouncilModal()
        {
            _warCouncilOpen = false;
            if (_warCouncilRootGo != null) _warCouncilRootGo.SetActive(false);
            if (!_modalOpen) UIInputBlocker.SetModalOpen("archon_base_modal", false);
        }

        private void RefreshWarCouncilSelectionLabel()
        {
            if (_warCouncilSelectedText == null || _selectedGeneral == null) return;
            _warCouncilSelectedText.text = IsEnglish
                ? $"Selected: {_selectedGeneral.DisplayNameEn} | {_selectedGeneral.TargetPlanetNamePt} (T{_selectedGeneral.MinPlanetTier}) | Difficulty: {_selectedDifficulty}"
                : $"Alvo: {_selectedGeneral.DisplayNamePt} | Teatro: {_selectedGeneral.TargetPlanetNamePt} (T{_selectedGeneral.MinPlanetTier}) | Dificuldade: {_selectedDifficulty}";
        }

        private void RefreshDifficultyButtonsVisual()
        {
            for (int i = 0; i < _difficultyBtnImages.Count; i++)
            {
                if (_difficultyBtnImages[i] == null) continue;
                bool active = (int)_selectedDifficulty == i;
                _difficultyBtnImages[i].color = active
                    ? new Color(0.76f, 0.16f, 0.24f, 0.96f)
                    : new Color(0.16f, 0.12f, 0.20f, 0.90f);
            }
        }

        private void UpdateZoneBanner()
        {
            if (_zoneBannerText == null || _habitats == null || _heroActor == null) return;
            Vector3 p = _heroActor.position;
            string label = IsEnglish ? "ARCHON IMPERIAL FORTRESS" : "FORTALEZA IMPERIAL ARCONDE";
            for (int i = 0; i < _habitats.Count; i++)
            {
                var h = _habitats[i];
                float nx = (p.x - h.CenterX) / Mathf.Max(1f, h.RadiusX);
                float nz = (p.z - h.CenterZ) / Mathf.Max(1f, h.RadiusZ);
                if (nx * nx + nz * nz <= 1.0f)
                {
                    label = (IsEnglish ? "ARCHON BASE - " : "BASE ARCONDE - ") + h.GetName(IsEnglish).ToUpperInvariant();
                    break;
                }
            }
            CurrentDistrictBanner = label;
            _zoneBannerText.text = label;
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
                    case ArchonBaseInteractKind.WarTable:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = "RTS", AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.StarshipDock:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Exit, WorldX = p.x, WorldZ = p.z, Label = "NAVE", AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.CitadelPortal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Mission, WorldX = p.x, WorldZ = p.z, Label = "CIDADELA", AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.GeneralsAltar:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Checkpoint, WorldX = p.x, WorldZ = p.z, Label = "ALTAR", AlwaysVisible = true });
                        break;
                    case ArchonBaseInteractKind.GeneralPedestal:
                        into.Add(new KharDunHudMinimap.Marker { Kind = KharDunHudMinimap.MarkerKind.Enemy, WorldX = p.x, WorldZ = p.z });
                        break;
                }
            }
        }

        private void UpdateCamera()
        {
            if (MainCamera == null || _heroActor == null) return;
            Vector3 pivot = _heroActor.position + Vector3.up * 1.85f;
            Quaternion rot = Quaternion.Euler(OrbitPitchDegrees, OrbitYawDegrees, 0f);
            MainCamera.transform.position = pivot + rot * (Vector3.back * OrbitDistanceMeters);
            MainCamera.transform.LookAt(pivot);
        }

        private void BuildHud()
        {
            var canvasGo = new GameObject("ArchonBase_HudCanvas");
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

            // Banner superior com icone PNG real (zero emoji)
            var banner = new GameObject("ZoneBanner", typeof(RectTransform));
            banner.transform.SetParent(canvasGo.transform, false);
            var brt = banner.GetComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -24f);
            brt.sizeDelta = new Vector2(720f, 40f);
            CosmicOrnateGraphic.Create(banner.transform, "BannerFrame", CosmicOrnateStyle.Header, 7f);
            CreatePngIcon("BannerIcon", banner.transform, IconArchonCitadelPath, new Vector2(-326f, 0f), new Vector2(26f, 26f));
            _zoneBannerText = CreateUiText("ZoneTitle", banner.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.72f, 0.68f), new Vector2(14f, 0f), new Vector2(650f, 34f));
            _zoneBannerText.fontStyle = FontStyle.Bold;
            _zoneBannerText.text = IsEnglish ? "ARCHON IMPERIAL FORTRESS" : "FORTALEZA IMPERIAL ARCONDE";

            // Botoes rapidos no topo-esquerdo com icones PNG reais
            CreateHudActionButton("BtnWarCouncil", canvasGo.transform, new Vector2(148f, -28f), new Vector2(246f, 42f),
                IconArchonCitadelPath, IsEnglish ? "WAR COUNCIL / RTS" : "CONSELHO / RTS",
                new Color(0.58f, 0.12f, 0.18f, 0.94f), OpenWarCouncilModal);
            CreateHudActionButton("BtnReturnShip", canvasGo.transform, new Vector2(148f, -78f), new Vector2(246f, 42f),
                IconLaunchShipPath, IsEnglish ? "RETURN TO SHIP" : "VOLTAR A NAVE-MAE",
                new Color(0.14f, 0.22f, 0.34f, 0.92f), ReturnToMotherShip);

            // Toast transitorio
            _toastRootGo = new GameObject("ToastCard", typeof(RectTransform));
            _toastRootGo.transform.SetParent(canvasGo.transform, false);
            var trt = _toastRootGo.GetComponent<RectTransform>();
            trt.anchorMin = new Vector2(0.5f, 0.85f);
            trt.anchorMax = new Vector2(0.5f, 0.85f);
            trt.sizeDelta = new Vector2(840f, 46f);
            CosmicOrnateGraphic.Create(_toastRootGo.transform, "ToastFrame", CosmicOrnateStyle.Pill, 13f);
            _toastText = CreateUiText("ToastText", _toastRootGo.transform, _hudFont, 14, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.82f), Vector2.zero, new Vector2(800f, 38f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastRootGo.SetActive(false);

            _minimapSource = new ArchonBaseMinimapSceneSource(this);
            _minimap = KharDunHudMinimap.Build(_hudCanvas.transform, _hudFont, _minimapSource);
            _minimap?.SetTeleportToShipHandler(ReturnToMotherShip, () => true);

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () =>
            {
                if (_nearestStation != null) HandleStation(_nearestStation);
            });
        }

        private void BuildWarCouncilModal()
        {
            _warCouncilRootGo = new GameObject("ArchonWarCouncilModal", typeof(RectTransform), typeof(Image));
            _warCouncilRootGo.transform.SetParent(_hudCanvas.transform, false);
            var overlayRt = _warCouncilRootGo.GetComponent<RectTransform>();
            overlayRt.anchorMin = Vector2.zero;
            overlayRt.anchorMax = Vector2.one;
            overlayRt.offsetMin = Vector2.zero;
            overlayRt.offsetMax = Vector2.zero;
            _warCouncilRootGo.GetComponent<Image>().color = new Color(0.03f, 0.01f, 0.04f, 0.84f);

            var panel = new GameObject("WarCouncilPanel", typeof(RectTransform), typeof(Image));
            panel.transform.SetParent(_warCouncilRootGo.transform, false);
            var prt = panel.GetComponent<RectTransform>();
            prt.anchorMin = new Vector2(0.5f, 0.5f);
            prt.anchorMax = new Vector2(0.5f, 0.5f);
            prt.sizeDelta = new Vector2(1180f, 700f);
            var panelImg = panel.GetComponent<Image>();
            var bgTex = Resources.Load<Texture2D>(BgWarRoomPath);
            if (bgTex != null)
            {
                panelImg.sprite = Sprite.Create(bgTex, new Rect(0, 0, bgTex.width, bgTex.height), new Vector2(0.5f, 0.5f));
                panelImg.color = new Color(0.45f, 0.30f, 0.36f, 0.96f);
            }
            else
            {
                panelImg.color = new Color(0.08f, 0.04f, 0.09f, 0.96f);
            }
            CosmicOrnateGraphic.Create(panel.transform, "WarCouncilFrame", CosmicOrnateStyle.Header, 12f);

            CreatePngIcon("ModalIcon", panel.transform, IconArchonCitadelPath, new Vector2(-340f, 304f), new Vector2(36f, 36f));
            var title = CreateUiText("ModalTitle", panel.transform, PartyUiKit.TitleFont ?? _hudFont, 28, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.82f, 0.52f), new Vector2(0f, 304f), new Vector2(640f, 44f));
            title.text = IsEnglish ? "ARCHON WAR COUNCIL" : "CONSELHO DE GUERRA ARCONDE";

            _warCouncilSelectedText = CreateUiText("SelectedSummary", panel.transform, _hudFont, 15, TextAnchor.MiddleCenter,
                new Color(0.95f, 0.78f, 0.76f), new Vector2(0f, 260f), new Vector2(960f, 28f));

            // Seletor de dificuldade
            _difficultyButtons.Clear();
            _difficultyBtnImages.Clear();
            string[] diffLabels = IsEnglish ? new[] { "EASY", "NORMAL", "HARD" } : new[] { "FACIL", "NORMAL", "DIFICIL" };
            for (int d = 0; d < diffLabels.Length; d++)
            {
                int diffIdx = d;
                var dGo = new GameObject("DiffBtn_" + d, typeof(RectTransform), typeof(Image), typeof(Button));
                dGo.transform.SetParent(panel.transform, false);
                var drt = dGo.GetComponent<RectTransform>();
                drt.anchoredPosition = new Vector2((d - 1) * 148f, 218f);
                drt.sizeDelta = new Vector2(132f, 34f);
                var dImg = dGo.GetComponent<Image>();
                var dBtn = dGo.GetComponent<Button>();
                dBtn.onClick.AddListener(() =>
                {
                    _selectedDifficulty = (SquadAiDifficulty)diffIdx;
                    RefreshDifficultyButtonsVisual();
                    RefreshWarCouncilSelectionLabel();
                });
                var dTxt = CreateUiText("Lbl", dGo.transform, _hudFont, 13, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(124f, 30f));
                dTxt.fontStyle = FontStyle.Bold;
                dTxt.text = diffLabels[d];
                _difficultyButtons.Add(dBtn);
                _difficultyBtnImages.Add(dImg);
            }

            // Grade 3x2 com retratos PNG reais dos 6 Generais Arcondes
            if (_generals != null)
            {
                for (int i = 0; i < _generals.Count; i++)
                {
                    var gen = _generals[i];
                    int col = i % 3;
                    int row = i / 3;
                    float cx = (col - 1) * 366f;
                    float cy = 62f - row * 212f;

                    var card = new GameObject("GeneralCard_" + gen.GeneralId, typeof(RectTransform), typeof(Image), typeof(Button));
                    card.transform.SetParent(panel.transform, false);
                    var crt = card.GetComponent<RectTransform>();
                    crt.anchoredPosition = new Vector2(cx, cy);
                    crt.sizeDelta = new Vector2(342f, 192f);
                    var cImg = card.GetComponent<Image>();
                    cImg.color = new Color(0.11f, 0.05f, 0.11f, 0.92f);
                    var cBtn = card.GetComponent<Button>();
                    var captured = gen;
                    cBtn.onClick.AddListener(() =>
                    {
                        _selectedGeneral = captured;
                        RefreshWarCouncilSelectionLabel();
                    });

                    var portGo = new GameObject("Portrait_" + gen.GeneralId, typeof(RectTransform), typeof(Image));
                    portGo.transform.SetParent(card.transform, false);
                    var portRt = portGo.GetComponent<RectTransform>();
                    portRt.anchoredPosition = new Vector2(-104f, 10f);
                    portRt.sizeDelta = new Vector2(110f, 132f);
                    var portImg = portGo.GetComponent<Image>();
                    portImg.preserveAspect = true;
                    var portTex = Resources.Load<Texture2D>(gen.PortraitResourcePath);
                    if (portTex != null)
                        portImg.sprite = Sprite.Create(portTex, new Rect(0, 0, portTex.width, portTex.height), new Vector2(0.5f, 0.5f));
                    else
                        portImg.color = new Color(0.45f, 0.12f, 0.18f, 1f);

                    var nameLbl = CreateUiText("Name", card.transform, _hudFont, 15, TextAnchor.UpperLeft,
                        new Color(1.00f, 0.84f, 0.54f), new Vector2(54f, 62f), new Vector2(196f, 28f));
                    nameLbl.fontStyle = FontStyle.Bold;
                    nameLbl.text = IsEnglish ? gen.DisplayNameEn : gen.DisplayNamePt;

                    var roleLbl = CreateUiText("Role", card.transform, _hudFont, 12, TextAnchor.UpperLeft,
                        new Color(0.90f, 0.72f, 0.74f), new Vector2(54f, 34f), new Vector2(196f, 38f));
                    roleLbl.text = $"{gen.TitlePt}\nT{gen.MinPlanetTier} | {gen.TargetPlanetNamePt}";

                    var challengeGo = new GameObject("Challenge_" + gen.GeneralId, typeof(RectTransform), typeof(Image), typeof(Button));
                    challengeGo.transform.SetParent(card.transform, false);
                    var chRt = challengeGo.GetComponent<RectTransform>();
                    chRt.anchoredPosition = new Vector2(54f, -44f);
                    chRt.sizeDelta = new Vector2(182f, 36f);
                    challengeGo.GetComponent<Image>().color = new Color(0.68f, 0.14f, 0.22f, 0.96f);
                    challengeGo.GetComponent<Button>().onClick.AddListener(() => LaunchConquestAgainstGeneral(captured));
                    var chLbl = CreateUiText("Lbl", challengeGo.transform, _hudFont, 12, TextAnchor.MiddleCenter,
                        Color.white, Vector2.zero, new Vector2(174f, 32f));
                    chLbl.fontStyle = FontStyle.Bold;
                    chLbl.text = IsEnglish ? "LAUNCH RTS" : "DESAFIAR RTS";
                }
            }

            // Rodape de acoes
            CreateModalButton("BtnLaunchSelected", panel.transform, new Vector2(-240f, -296f), new Vector2(320f, 44f),
                new Color(0.76f, 0.16f, 0.24f, 0.98f),
                IsEnglish ? "LAUNCH SELECTED CONQUEST" : "LANCAR CONQUISTA RTS",
                () => LaunchConquestAgainstGeneral(_selectedGeneral));
            CreateModalButton("BtnBackShip", panel.transform, new Vector2(88f, -296f), new Vector2(280f, 44f),
                new Color(0.16f, 0.26f, 0.42f, 0.96f),
                IsEnglish ? "RETURN TO MOTHERSHIP" : "VOLTAR A NAVE-MAE",
                ReturnToMotherShip);
            CreateModalButton("BtnCloseModal", panel.transform, new Vector2(380f, -296f), new Vector2(200f, 44f),
                new Color(0.22f, 0.20f, 0.26f, 0.96f),
                IsEnglish ? "CLOSE [ESC]" : "FECHAR [ESC]",
                CloseWarCouncilModal);

            _warCouncilRootGo.SetActive(false);
        }

        private void CreateHudActionButton(string name, Transform parent, Vector2 topLeftPos, Vector2 size, string iconPath, string label, Color bgCol, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgCol;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            CreatePngIcon(name + "_Icon", go.transform, iconPath, new Vector2(-size.x * 0.5f + 24f, 0f), new Vector2(26f, 26f));
            var txt = CreateUiText(name + "_Lbl", go.transform, _hudFont, 13, TextAnchor.MiddleCenter,
                Color.white, new Vector2(14f, 0f), new Vector2(size.x - 48f, size.y - 6f));
            txt.fontStyle = FontStyle.Bold;
            txt.text = label;
        }

        private void CreateModalButton(string name, Transform parent, Vector2 pos, Vector2 size, Color bgCol, string label, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bgCol;
            go.GetComponent<Button>().onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateUiText(name + "_Lbl", go.transform, _hudFont, 13, TextAnchor.MiddleCenter, Color.white, Vector2.zero, size - new Vector2(12f, 6f));
            txt.fontStyle = FontStyle.Bold;
            txt.text = label;
        }

        private static void CreatePngIcon(string name, Transform parent, string resourcePath, Vector2 pos, Vector2 size)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            img.sprite = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            img.preserveAspect = true;
            img.raycastTarget = false;
        }

        private void OpenModal(string title, string body, List<(string Label, Action OnClick)> buttons)
        {
            if (_warCouncilOpen) CloseWarCouncilModal();
            if (_dialogueModal == null)
            {
                _dialogueModal = GetComponent<PartyDialogueBoxPanel>() ?? gameObject.AddComponent<PartyDialogueBoxPanel>();
                _dialogueModal.Build(transform);
            }
            _modalOpen = true;
            UIInputBlocker.SetModalOpen("archon_base_modal", true);
            _dialogueModal.ShowInteractiveDialogue(title, "", body, buttons ?? new List<(string, Action)>(), () =>
            {
                _modalOpen = false;
                if (!_warCouncilOpen) UIInputBlocker.SetModalOpen("archon_base_modal", false);
            }, IsEnglish ? "Close [ESC]" : "Fechar [ESC]");
        }

        private void CloseModal()
        {
            if (_dialogueModal != null && _dialogueModal.IsOpen) _dialogueModal.Close();
            _modalOpen = false;
            if (!_warCouncilOpen) UIInputBlocker.SetModalOpen("archon_base_modal", false);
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
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
        }

        private static bool TryComputeCombinedBounds(GameObject root, out Bounds bounds)
        {
            bounds = default;
            bool has = false;
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null || !r.enabled) continue;
                var b = r.bounds;
                if (b.size.sqrMagnitude < 1e-6f) continue;
                if (!has) { bounds = b; has = true; }
                else bounds.Encapsulate(b);
            }
            return has;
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
            t.raycastTarget = false;
            return t;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
