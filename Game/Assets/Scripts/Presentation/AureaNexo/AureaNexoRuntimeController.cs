using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Environment;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.AureaNexo
{
    /// <summary>Estação interativa [F] de Áurea-Nexo (100% compatível com <see cref="InteractableVisualGuard"/>).</summary>
    public sealed class AureaNexoInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SlotId = "";
        public AureaNexoStationKind StationKind;
        public float SearchRadiusMeters = 5.5f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.8f, SearchRadiusMeters);
    }

    /// <summary>
    /// Controlador Runtime AAA da Capital Ecumenópole <b>Planeta Confederado Galáctico · Áurea-Nexo</b> (<c>Scene_AureaNexo.unity</c>):
    /// - Carrega a base caminhável 1:1 (<c>Models/AureaNexo/aurea_nexo_city_base.fbx</c>) em formato de
    ///   <b>Grande Círculo com Ruas em Estrela de 8 Pontas</b> + as 6 texturas PBR mestras;
    /// - Popula todos os 57 modelos 3D reais via <see cref="AureaNexoAssetSlotLoader"/> (Prédios, Entradas [F],
    ///   Casas dos 8 Quarteirões, Arquitetura Modular, Naves, Veículos Hover em Órbita, Tecnologias, NPCs, Props e Fauna Cósmica);
    /// - Integra 100% do HUD Unificado AAA do jogo (Cartão do Herói, Vitais HP/MP/EXP, Minimapa Holográfico,
    ///   Crônicas de ANU, Dock de Itens, Câmera Fluida Auto/Livre, Chat Online, Rádio Cósmica, Drops no Chão e Atalhos Globais);
    /// - Câmera Orbital 360° em 3ª pessoa + <b>Vista Cósmica Orbital (<c>[V]</c>)</b> elevada mostrando a estrela completa vista de cima;
    /// - Entradas reais 3D (<c>[F] Entrar ...</c>) para todos os prédios funcionais dos 9 Distritos:
    ///   Cidadela do Conclave, Chancelaria de Clãs, Grande Empório (Loja AAA), Bolsa Prismática negociável, Docas &amp; Estaleiro,
    ///   Liceu Astral &amp; Observatório, Câmara dos Contratos, Banco &amp; Cofre Quântico, Botica Cósmica,
    ///   Taverna/Galé Imperial (Cozinha &amp; Descanso), Forja Hidrelétrica Aether (Ferreiro &amp; Gemas) e Disco de Checkpoint.
    /// </summary>
    public sealed partial class AureaNexoRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        [Header("Câmera Orbital 360° & Locomoção")]
        public Camera MainCamera;
        public float HeroMoveSpeed = 6.6f;
        public float OrbitYawDegrees = 0f;
        public float OrbitPitchDegrees = 18f;
        public float OrbitDistanceMeters = 9.5f;

        private const float MinOrbitPitch = -22f;
        private const float MaxOrbitPitch = 64f;
        private const float MinOrbitDistance = 4.2f;
        private const float MaxOrbitDistance = 28.0f;
        private const float SprintMultiplier = TerraNovaLocomotionRules.UnifiedHeroSprintMultiplier;
        private const float HeroJumpVelocity = 7.4f;
        private const float HeroJumpGravity = 22.0f;
        private const string ModalGateOwner = "AureaNexoRuntimeController";

        public bool IsInitialized { get; private set; }
        public bool IsCosmicOverviewActive { get; private set; }
        public AureaNexoDistrict CurrentDistrict { get; private set; } = AureaNexoDistrict.AtrioDoSoberano;
        public AureaNexoAssetLoadReport LastAssetLoadReport { get; private set; }
        public int LastVisualGuardFailures { get; private set; }
        public Transform HeroTransform => _heroActor;
        public GameSession Session => _session;
        public IReadOnlyList<AureaNexoContractOffer> ActiveContracts => _contracts;

        private sealed class RuntimeStation
        {
            public AureaNexoAssetSlotSpec Spec;
            public Vector3 WorldPos;
            public AureaNexoInteractableStation StationComponent;
        }

        private GameSession _session;
        private AureaNexoAssetSlotLoader _loader;
        private GameObject _cityBaseRoot;
        private GameObject _dropInSlotsRoot;
        private GameObject _cosmosBackdropRoot;
        private Transform _horizonPlanetTransform;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private PetCompanionController _petController;

        private float _floorY;
        private float _jumpOffsetY;
        private float _jumpVelocityY;
        private bool _orbitDragging;
        private Vector2 _lastPointerPos;
        private float _cosmicOverviewYaw = 18f;
        private float _cosmicOverviewAltitude = 345f;
        private float _cosmicOverviewBlend;

        private readonly List<RuntimeStation> _stations = new List<RuntimeStation>();
        private readonly List<Transform> _npcBodyTransforms = new List<Transform>();
        private readonly List<PlanetDiscover.Core.Navigation.SolidBodyCircle> _npcBodyScratch = new List<PlanetDiscover.Core.Navigation.SolidBodyCircle>(32);
        private RuntimeStation _nearestStation;
        private List<AureaNexoContractOffer> _contracts;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();

        // HUD de distrito + Modal interativo rolável cósmico AAA de serviços de Áurea-Nexo
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _districtTitleText;
        private Text _districtSubText;
        private GameObject _toastRootGo;
        private Text _toastText;
        private float _toastTimer;
        private GameObject _serviceModalPanel;
        private Text _serviceModalTitle;
        private Text _serviceModalBody;
        private Transform _serviceModalButtonsRoot;
        private bool _serviceModalOpen;

        // Modais AAA nativos integrados diretamente às entradas dos prédios de Áurea-Nexo!
        private UIThemeAndPanelManager _uiTheme;
        private ShipEquipmentModalView _shipEquipModal;
        private DwarfMerchantAndBlacksmithModal _dwarfModal;
        private KitchenCookingModalView _kitchenModal;
        private SaveSlotsModalPanel _saveSlotsModal;
        private CheckpointBannerUI _checkpointBanner;
        private bool _checkpointVaultAutoSavedInRange;

        private void Start()
        {
            HeroMoveSpeed = TerraNovaLocomotionRules.UnifiedHeroMoveSpeedMetersPerSec; // DS-215: mesma velocidade em todos os mapas
            InitializeHub();
        }

        public void InitializeHub()
        {
            InitializeHub(null);
        }

        public void InitializeHub(GameSession injectedSession)
        {
            if (IsInitialized) return;
            IsInitialized = true;

            _session = injectedSession ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.SynchronizeChronologicalStoryProgress();
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            _loader = new AureaNexoAssetSlotLoader();
            _contracts = AureaNexoHubRules.BuildDefaultContracts();
            SyncContractsFromSession();

            EnsureCameraAndLighting();
            BuildCosmicSkyAndPlanetBackdrop();
            BuildCityBaseMesh();
            PopulateDropIn3DAssets();
            SpawnHeroAndPet();
            BuildOverlayHud();
            EnsureUnifiedCityHudAndSystems();

            // Trava oficial em runtime/EditMode: garante que todos os 47 interagíveis [F] possuem visual 3D renderizável (<24m).
            LastVisualGuardFailures = InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "AureaNexo");

            if (Application.isPlaying && _session != null)
            {
                SyncLiveHeroPoseToSession(_session);
                var autoSaveRes = _session.TryAutoSaveOnFirstPlanetEntry(
                    "planet_aurea_nexo",
                    $"{AureaNexoWorldData.ConfederatedPlanetNamePt} · Áurea-Nexo",
                    AureaNexoWorldData.SceneName,
                    out _);
                if (autoSaveRes.Ok)
                    ShowToast(autoSaveRes.Message, 3.6f);
            }
        }

        public void SyncContractsFromSession()
        {
            if (_contracts == null)
                _contracts = AureaNexoHubRules.BuildDefaultContracts();
            for (int i = 0; i < _contracts.Count; i++)
            {
                var c = _contracts[i];
                if (c == null) continue;
                bool done = _session != null && _session.IsAureaNexoContractCompleted(c.ContractId);
                c.Completed = done;
                if (done) c.Accepted = true;
            }
        }

        public bool CompleteContract(string contractId, out int levelsGained)
        {
            levelsGained = 0;
            if (string.IsNullOrWhiteSpace(contractId)) return false;
            if (_contracts == null)
                _contracts = AureaNexoHubRules.BuildDefaultContracts();

            AureaNexoContractOffer offer = null;
            for (int i = 0; i < _contracts.Count; i++)
            {
                if (_contracts[i] != null && string.Equals(_contracts[i].ContractId, contractId.Trim(), StringComparison.OrdinalIgnoreCase))
                {
                    offer = _contracts[i];
                    break;
                }
            }
            if (offer == null) return false;
            if (offer.Completed || (_session != null && _session.IsAureaNexoContractCompleted(offer.ContractId)))
            {
                offer.Accepted = true;
                offer.Completed = true;
                return false;
            }

            offer.Accepted = true;
            offer.Completed = true;
            _session?.MarkAureaNexoContractCompleted(offer.ContractId);
            if (_session?.Inventory != null)
                _session.Inventory.Gold += offer.RewardSob;
            if (_session?.PlayerSquad != null)
            {
                int jp = Math.Max(20, offer.RewardXp / 2);
                for (int u = 0; u < _session.PlayerSquad.Count; u++)
                {
                    var unit = _session.PlayerSquad[u];
                    if (unit == null) continue;
                    var award = ExperienceSystem.AwardExperience(unit, offer.RewardXp, jp, _session.PlayerSquad);
                    levelsGained += award.levelsGained;
                }
            }
            _unifiedCompactHud?.Refresh(_session);
            return true;
        }

        public void RenewContractsBoard()
        {
            _session?.ClearCompletedAureaNexoContracts();
            _contracts = AureaNexoHubRules.BuildDefaultContracts();
            SyncContractsFromSession();
        }

        private void SyncLiveHeroPoseToSession(GameSession targetSession)
        {
            if (targetSession == null || _heroActor == null) return;
            targetSession.UpdateLiveHeroPose(
                _heroActor.position.x,
                _heroActor.position.z,
                _heroActor.eulerAngles.y,
                AureaNexoWorldData.SceneName);
        }

        private static readonly float[] MoveSlideAnglesDeg = { 30f, -30f, 55f, -55f, 75f, -75f };

        private void OnDisable()
        {
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
        }

        private void OnDestroy()
        {
            _smartOccluderFader.RestoreAll();
            CleanupNpcDialogue();
            CleanupUnifiedCityHudSubscriptions();
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            _serviceModalOpen = false;
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
        }

        private bool IsAnyModalOpen()
        {
            return _serviceModalOpen
                || UIInputBlocker.IsModalOpen
                || PartyUiInputGate.IsBlocking
                || IsNpcDialogueOpen
                || IsGameplayUiBlockingWorld()
                || (_shipEquipModal != null && _shipEquipModal.IsOpen)
                || (_dwarfModal != null && _dwarfModal.IsOpen)
                || (_kitchenModal != null && _kitchenModal.IsOpen)
                || (_saveSlotsModal != null && _saveSlotsModal.IsVisibleOrClosing);
        }

        private void Update()
        {
            if (!Application.isPlaying || !IsInitialized) return;
            float dt = Mathf.Min(0.05f, Time.deltaTime);

            TickToast(dt);
            if (_horizonPlanetTransform != null)
                _horizonPlanetTransform.Rotate(Vector3.up, 0.85f * dt, Space.Self);

            PollGlobalShortcutsInCity();
            HandleHotkeys();

            bool uiBlocked = IsAnyModalOpen();
            if (!uiBlocked)
            {
                if (!IsCosmicOverviewActive)
                {
                    TickHeroLocomotion(dt);
                    UpdatePetCompanion(dt);
                    TickNearestStation();
                }
                else
                {
                    _worldPrompt.Hide(Time.unscaledDeltaTime);
                }
                TickOrbitCameraInput(dt);
            }
            else
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
            }

            UpdateCamera(dt);
            UpdateDistrictHud();
        }

        // ==================== CONSTRUÇÃO DO MUNDO BÁSICO & BACKDROP CÓSMICO ====================
        private void EnsureCameraAndLighting()
        {
            if (MainCamera == null) MainCamera = Camera.main;
            if (MainCamera == null)
            {
                var go = new GameObject("Main Camera");
                go.tag = "MainCamera";
                MainCamera = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
                var urp = go.AddComponent<UniversalAdditionalCameraData>();
                urp.renderPostProcessing = true;
            }
            MainCamera.clearFlags = CameraClearFlags.SolidColor;
            MainCamera.backgroundColor = new Color(0.012f, 0.018f, 0.042f, 1f);
            MainCamera.fieldOfView = 56f;
            MainCamera.nearClipPlane = 0.12f;
            MainCamera.farClipPlane = 2600f;

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.26f, 0.32f, 0.46f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.24f, 0.30f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.16f, 0.22f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.02f, 0.03f, 0.07f);
            RenderSettings.fogDensity = 0.00042f;
            BiomeVisualPolishUtility.EnsureBiomePostVolume(transform, "AureaNexo_BiomePostVolume", BiomePostPreset.AureaNexo);

            if (FindFirstObjectByType<Light>() == null)
            {
                var sunGo = new GameObject("Sun_AureaNexo_Astral");
                var sun = sunGo.AddComponent<Light>();
                sun.type = LightType.Directional;
                sun.color = new Color(1.00f, 0.94f, 0.84f);
                sun.intensity = 2.25f;
                sun.shadows = LightShadows.Soft;
                sunGo.transform.rotation = Quaternion.Euler(46f, -34f, 0f);
            }
        }

        private void BuildCosmicSkyAndPlanetBackdrop()
        {
            _cosmosBackdropRoot = new GameObject("AureaNexo_CosmicVistaBackdrop");
            _cosmosBackdropRoot.transform.SetParent(transform, false);

            var planetBelow = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            planetBelow.name = "VfxOrbitalPlanetHorizonBelow";
            SafeDestroy(planetBelow.GetComponent<Collider>());
            planetBelow.transform.SetParent(_cosmosBackdropRoot.transform, false);
            planetBelow.transform.position = new Vector3(0f, -720f, 140f);
            planetBelow.transform.localScale = Vector3.one * 1240f;
            _horizonPlanetTransform = planetBelow.transform;
            var pMr = planetBelow.GetComponent<MeshRenderer>();
            if (pMr != null)
            {
                string prefix = AureaNexoWorldData.ConfederatedPlanetTexturePrefix;
                var albedo = Resources.Load<Texture2D>($"{prefix}_albedo") ?? Resources.Load<Texture2D>($"{prefix}_tex");
                var normal = Resources.Load<Texture2D>($"{prefix}_normal");
                var emissive = Resources.Load<Texture2D>($"{prefix}_emissive");
                var clouds = Resources.Load<Texture2D>("Textures/Planets/planet_clouds_realistic");
                var realisticSh = Resources.Load<Shader>("Shaders/Environment/PD_RealisticPlanet")
                               ?? Shader.Find("PlanetDiscover/Environment/RealisticPlanet");

                Material pMat;
                if (realisticSh != null && realisticSh.isSupported && albedo != null)
                {
                    pMat = new Material(realisticSh) { name = "MAT_AureaNexo_HorizonConfederatedPlanet" };
                    pMat.SetTexture("_BaseMap", albedo);
                    if (normal != null) { pMat.SetTexture("_BumpMap", normal); pMat.EnableKeyword("_NORMALMAP"); }
                    if (emissive != null) { pMat.SetTexture("_EmissionMap", emissive); pMat.EnableKeyword("_EMISSION"); }
                    if (clouds != null) pMat.SetTexture("_CloudMap", clouds);
                    pMat.SetColor("_BaseColor", Color.white);
                    pMat.SetFloat("_BumpScale", 1.25f);
                    pMat.SetColor("_EmissionColor", new Color(1.00f, 0.92f, 0.72f, 1f));
                    pMat.SetFloat("_EmissionStrength", 1.95f);
                    pMat.SetFloat("_NightOnlyEmission", 0.35f);
                    pMat.SetFloat("_CloudOpacity", 0.24f);
                    pMat.SetColor("_AtmosphereColor", new Color(0.28f, 0.82f, 1.00f, 1f));
                    pMat.SetFloat("_AtmosphereIntensity", 0.95f);
                    pMat.SetFloat("_AmbientSpace", 0.38f);
                    pMat.SetVector("_SunWorldPos", new Vector4(1200f, 1400f, -900f, 1f));
                }
                else
                {
                    var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                    pMat = new Material(sh) { name = "MAT_AureaNexo_HorizonPlanet" };
                    if (albedo != null) { pMat.SetTexture("_BaseMap", albedo); pMat.SetColor("_BaseColor", Color.white); }
                    else pMat.SetColor("_BaseColor", new Color(0.22f, 0.36f, 0.56f, 1f));
                    pMat.SetFloat("_Smoothness", 0.42f);
                    pMat.EnableKeyword("_EMISSION");
                    if (emissive != null) { pMat.SetTexture("_EmissionMap", emissive); pMat.SetColor("_EmissionColor", new Color(1.0f, 0.88f, 0.54f) * 1.4f); }
                    else pMat.SetColor("_EmissionColor", new Color(0.08f, 0.18f, 0.30f));
                }
                pMr.sharedMaterial = pMat;
                pMr.shadowCastingMode = ShadowCastingMode.Off;
                pMr.receiveShadows = false;
            }

            // Halo atmosférico AAA azul-dourado envolvendo o Planeta Confederado Galáctico abaixo da cidade
            var atmoSh = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                      ?? Shader.Find("PlanetDiscover/Environment/PlanetAtmosphere");
            if (atmoSh != null)
            {
                var atmo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                atmo.name = "VfxOrbitalPlanetHorizonAtmosphere";
                SafeDestroy(atmo.GetComponent<Collider>());
                atmo.transform.SetParent(_cosmosBackdropRoot.transform, false);
                atmo.transform.position = planetBelow.transform.position;
                atmo.transform.localScale = Vector3.one * (1240f * 1.055f);
                var amr = atmo.GetComponent<MeshRenderer>();
                if (amr != null)
                {
                    var amat = new Material(atmoSh) { name = "MAT_AureaNexo_HorizonAtmo" };
                    amat.SetColor("_AtmosphereColor", new Color(0.26f, 0.82f, 1.00f, 1f));
                    amat.SetFloat("_FresnelPower", 3.2f);
                    amat.SetFloat("_Intensity", 1.18f);
                    amat.SetVector("_SunWorldPos", new Vector4(1200f, 1400f, -900f, 1f));
                    amat.renderQueue = (int)RenderQueue.Transparent + 6;
                    amr.sharedMaterial = amat;
                    amr.shadowCastingMode = ShadowCastingMode.Off;
                    amr.receiveShadows = false;
                }
            }

            var starsGo = new GameObject("VfxCosmicStarfield");
            starsGo.transform.SetParent(_cosmosBackdropRoot.transform, false);
            var ps = starsGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.maxParticles = 750;
            main.startLifetime = 9999f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.4f, 4.4f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.75f, 0.88f, 1.00f, 0.92f),
                new Color(1.00f, 0.92f, 0.72f, 0.88f));
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 750) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 900f;
            shape.radiusThickness = 0.12f;
            var psr = starsGo.GetComponent<ParticleSystemRenderer>();
            psr.sharedMaterial = VfxObjectPoolAndLibrary.GetMicroParticleMaterial(2)
                ?? SkillWorldVfx.MaterialFor(AetherMagicArtEffect3DController.GetSoftGlowTexture(), additive: true);
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;
            ps.Play();
        }

        private void BuildCityBaseMesh()
        {
            _cityBaseRoot = GameObject.Find("aurea_nexo_city_base_World3D");
            if (_cityBaseRoot == null)
            {
                var prefab = Resources.Load<GameObject>(AureaNexoWorldData.CityBaseModelPath);
                if (prefab != null)
                {
                    _cityBaseRoot = Instantiate(prefab);
                    _cityBaseRoot.name = "aurea_nexo_city_base_World3D";
                    _cityBaseRoot.transform.position = Vector3.zero;
                    _cityBaseRoot.transform.rotation = Quaternion.identity;
                }
                else
                {
                    _cityBaseRoot = new GameObject("aurea_nexo_city_base_World3D");
                    var floor = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    floor.name = "FallbackPlazaFloor";
                    floor.transform.SetParent(_cityBaseRoot.transform, false);
                    floor.transform.localPosition = new Vector3(0f, -0.5f, 0f);
                    floor.transform.localScale = new Vector3(76f, 0.5f, 76f);
                }
            }

            _loader.BindManifestMaterials(_cityBaseRoot, AureaNexoWorldData.CityBaseManifestPath);

            foreach (var mf in _cityBaseRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.GetComponent<Collider>() == null)
                    mf.gameObject.AddComponent<MeshCollider>();
            }
        }

        private void PopulateDropIn3DAssets()
        {
            var old = GameObject.Find("AureaNexo_DropIn3D_Slots");
            if (old != null) SafeDestroy(old);

            _dropInSlotsRoot = new GameObject("AureaNexo_DropIn3D_Slots");
            _dropInSlotsRoot.transform.SetParent(transform, false);

            var slots = AureaNexoWorldData.GetCityAssetSlots();
            LastAssetLoadReport = _loader.PopulateSlots(_dropInSlotsRoot.transform, slots, addColliders: true);

            _stations.Clear();
            _npcBodyTransforms.Clear();
            for (int i = 0; i < LastAssetLoadReport.Slots.Count; i++)
            {
                var ps = LastAssetLoadReport.Slots[i];
                if (ps.RootObject == null) continue;
                if (ps.Spec.Category == AureaNexoAssetCategory.Npc)
                    _npcBodyTransforms.Add(ps.RootObject.transform);
                if (!ps.Spec.IsInteractable) continue;

                var comp = ps.RootObject.AddComponent<AureaNexoInteractableStation>();
                comp.SlotId = ps.Spec.SlotId;
                comp.StationKind = ps.Spec.StationKind;
                comp.SearchRadiusMeters = Mathf.Max(2.0f, ps.Spec.InteractRadiusMeters * 0.65f);

                _stations.Add(new RuntimeStation
                {
                    Spec = ps.Spec,
                    WorldPos = ps.RootObject.transform.position,
                    StationComponent = comp
                });
            }

            Debug.Log($"[AureaNexo] {LastAssetLoadReport.CustomLoadedCount}/{LastAssetLoadReport.Slots.Count} modelos 3D reais carregados; {LastAssetLoadReport.ProxyActiveCount} proxies; {_stations.Count} estações/entradas [F] ativas.");
        }

        private void SpawnHeroAndPet()
        {
            Vector3 spawn = new Vector3(AureaNexoWorldData.DefaultSpawnX, AureaNexoWorldData.DefaultSpawnY, AureaNexoWorldData.DefaultSpawnZ);
            float spawnYaw = 0f;
            bool restoredSavedPose = false;
            if (_session != null && _session.ConsumePendingRestoreExactSavedPose())
            {
                bool sceneMatches = string.IsNullOrEmpty(_session.CurrentSaveSceneName)
                    || string.Equals(_session.CurrentSaveSceneName, AureaNexoWorldData.SceneName, StringComparison.OrdinalIgnoreCase);
                if (sceneMatches && (Mathf.Abs(_session.HeroWorldX) > 0.01f || Mathf.Abs(_session.HeroWorldZ) > 0.01f))
                {
                    float savedY = AureaNexoWorldData.SampleWalkableFloorY(_session.HeroWorldX, _session.HeroWorldZ, out bool walkable);
                    if (walkable)
                    {
                        spawn = new Vector3(_session.HeroWorldX, savedY, _session.HeroWorldZ);
                        spawnYaw = _session.HeroYawDegrees;
                        restoredSavedPose = true;
                    }
                }
            }
            _floorY = AureaNexoWorldData.SampleWalkableFloorY(spawn.x, spawn.z, out _);
            spawn.y = _floorY;

            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: GameObject.Find("Hero_AureaNexo"),
                fallbackSpawnPos: spawn,
                fallbackYawDegrees: spawnYaw,
                session: _session,
                parent: null,
                combatStance: false,
                equipWeapon: true);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hero_AureaNexo";
                _heroActor.position = new Vector3(spawn.x, _floorY + _heroRig.FootOffsetY, spawn.z);
                _heroActor.rotation = Quaternion.Euler(0f, spawnYaw, 0f);
                if (restoredSavedPose) OrbitYawDegrees = spawnYaw;
                var leader = _session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null;
                if (leader != null && _session != null)
                    HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            }
            else
            {
                var fb = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fb.name = "Hero_AureaNexo_Fallback";
                fb.transform.position = spawn + Vector3.up;
                _heroActor = fb.transform;
            }

            if (restoredSavedPose && _heroActor != null)
            {
                for (int i = 0; i < _stations.Count; i++)
                {
                    if (_stations[i].Spec.StationKind != AureaNexoStationKind.CheckpointSaveVault) continue;
                    if (Vector2.Distance(
                        new Vector2(_heroActor.position.x, _heroActor.position.z),
                        new Vector2(_stations[i].WorldPos.x, _stations[i].WorldPos.z)) < KharDunSceneRuntimeController.CheckpointRearmRadiusMeters)
                    {
                        _checkpointVaultAutoSavedInRange = true;
                        break;
                    }
                }
            }

            if (_heroActor != null && Application.isPlaying)
            {
                _petController = GetComponent<PetCompanionController>() ?? gameObject.AddComponent<PetCompanionController>();
                _petController.EnsureRoot(transform);
                _petController.WalkableConstraint = pos => { AureaNexoWorldData.SampleWalkableFloorY(pos.x, pos.z, out bool ok); return ok; };
                UpdatePetCompanion(0f);
            }
        }

        private void UpdatePetCompanion(float dt)
        {
            if (_petController == null || _session == null || _heroActor == null) return;
            _petController.UpdateLiveForActor(_session, _heroActor, pos => AureaNexoWorldData.SampleWalkableFloorY(pos.x, pos.z, out _), dt, visible: true, isNight: false);
        }

        // ==================== LOCOMOÇÃO, CÂMERA 360° & VISTA CÓSMICA [V] ====================
        private void HandleHotkeys()
        {
            var kb = Keyboard.current;
            if (kb == null) return;
            if (_npcDialogueClosedFrame == Time.frameCount) return;
            if (IsAnyModalOpen() || UIInputBlocker.AreGameplayKeysBlocked) return;

            if (kb.vKey.wasPressedThisFrame)
                ToggleCosmicOverview();
            if (!UIInputBlocker.AreConfirmKeysBlocked && GameInputBindings.WasPressed(GameInputAction.Interact) && _nearestStation != null)
                InteractWithStation(_nearestStation);
        }

        public void ToggleCosmicOverview()
        {
            IsCosmicOverviewActive = !IsCosmicOverviewActive;
            ShowToast(IsCosmicOverviewActive
                ? "VISTA CÓSMICA ESTELAR ATIVA · Arraste o mouse para girar 360° · Scroll aproxima/afasta · [V] voltar"
                : "Retornando à câmera do herói no Planeta Confederado Galáctico");
        }

        private void TickHeroLocomotion(float dt)
        {
            if (_heroActor == null) return;
            bool keysBlocked = UIInputBlocker.AreGameplayKeysBlocked;
            Vector2 move = keysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = !keysBlocked && DesktopInputRouter.IsSprintHeld();
            bool jump = !keysBlocked && DesktopInputRouter.WasJumpPressed();

            if (jump && _jumpOffsetY <= 0.02f)
                _jumpVelocityY = HeroJumpVelocity;

            if (_jumpOffsetY > 0f || _jumpVelocityY > 0f)
            {
                _jumpOffsetY += _jumpVelocityY * dt;
                _jumpVelocityY -= HeroJumpGravity * dt;
                if (_jumpOffsetY <= 0f)
                {
                    _jumpOffsetY = 0f;
                    _jumpVelocityY = 0f;
                }
            }

            Vector3 cur = _heroActor.position;
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            AureaNexoWorldData.SampleWalkableFloorY(cur.x, cur.z, out bool curWalkable);
            if (!curWalkable && HeroRuntimeSpawnAndLocomotion.SnapToNearestWalkable(
                    cur,
                    (Vector3 p, out float gy) => { gy = AureaNexoWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; },
                    out Vector3 snapped, out float snappedY, 16f))
            {
                cur.x = snapped.x;
                cur.z = snapped.z;
                _floorY = snappedY;
            }
            float speed = HeroMoveSpeed * (sprint ? SprintMultiplier : 1f);
            bool moving = move.sqrMagnitude > 0.001f;
            Vector3 worldDelta = Vector3.zero;
            if (moving)
            {
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                Vector3 dir = (yawRot * new Vector3(move.x, 0f, move.y)).normalized;
                float stepLen = speed * dt;
                float nx = cur.x + dir.x * stepLen;
                float nz = cur.z + dir.z * stepLen;
                AureaNexoWorldData.ClampWalkablePosition(cur.x, cur.z, nx, nz, out float cx, out float cz, out float fy);
                if (Mathf.Abs(cx - cur.x) < 1e-4f && Mathf.Abs(cz - cur.z) < 1e-4f)
                {
                    for (int a = 0; a < MoveSlideAnglesDeg.Length; a++)
                    {
                        float rad = MoveSlideAnglesDeg[a] * Mathf.Deg2Rad;
                        float cos = Mathf.Cos(rad);
                        float sin = Mathf.Sin(rad);
                        float scale = Mathf.Max(0.45f, cos) * stepLen;
                        float rx = cur.x + (dir.x * cos - dir.z * sin) * scale;
                        float rz = cur.z + (dir.x * sin + dir.z * cos) * scale;
                        float rfy = AureaNexoWorldData.SampleWalkableFloorY(rx, rz, out bool rok);
                        if (rok) { cx = rx; cz = rz; fy = rfy; break; }
                    }
                }
                if (_npcBodyTransforms.Count > 0)
                {
                    _npcBodyScratch.Clear();
                    for (int n = 0; n < _npcBodyTransforms.Count; n++)
                    {
                        var npcTr = _npcBodyTransforms[n];
                        if (npcTr == null || !npcTr.gameObject.activeInHierarchy) continue;
                        Vector3 np = npcTr.position;
                        if (Mathf.Abs(np.y - cur.y) > 2.5f) continue;
                        _npcBodyScratch.Add(new PlanetDiscover.Core.Navigation.SolidBodyCircle(
                            np.x, np.z, PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.NpcBodyRadius, movable: false, weight: 0f));
                    }
                    if (_npcBodyScratch.Count > 0)
                    {
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.ResolveMoveWithCircularSlide(
                                cur.x, cur.z, cx, cz,
                                PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius,
                                _npcBodyScratch, out float sx, out float sz))
                        {
                            AureaNexoWorldData.ClampWalkablePosition(cur.x, cur.z, sx, sz, out cx, out cz, out fy);
                        }
                        if (PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.StepPenetratesAny(
                                cur.x, cur.z, cx, cz,
                                PlanetDiscover.Core.Navigation.CharacterBodyConflictRules.HeroBodyRadius, _npcBodyScratch))
                        {
                            cx = cur.x;
                            cz = cur.z;
                        }
                    }
                }
                _floorY = Mathf.Lerp(_floorY, fy, 1f - Mathf.Exp(-18f * dt));
                Vector3 nextPos = new Vector3(cx, _floorY + footOff + _jumpOffsetY, cz);
                worldDelta = nextPos - cur;
                _heroActor.position = nextPos;

                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, targetRot, 1f - Mathf.Exp(-14f * dt));

                // Câmera Fluida Automática: acompanha suavemente a direção lateral do herói quando o jogador não está arrastando
                if (GameSettingsManager.CameraMode == CameraFollowMode.FluidAutoFollow && !_orbitDragging && Mathf.Abs(move.x) > 0.15f)
                {
                    float targetYaw = _heroActor.eulerAngles.y;
                    OrbitYawDegrees = Mathf.LerpAngle(OrbitYawDegrees, targetYaw, 1f - Mathf.Exp(-2.4f * dt));
                }
            }
            else
            {
                _heroActor.position = new Vector3(cur.x, _floorY + footOff + _jumpOffsetY, cur.z);
            }

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController, worldDelta, _floorY, dt, sprint, HeroMoveSpeed);
        }

        private void TickOrbitCameraInput(float dt)
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            if (!UIInputBlocker.AreGameplayKeysBlocked)
            {
                float q = (GameInputBindings.IsHeld(GameInputAction.CameraLeft) ? -1f : 0f)
                        + (GameInputBindings.IsHeld(GameInputAction.CameraRight) ? 1f : 0f);
                if (Mathf.Abs(q) > 0.01f)
                {
                    if (IsCosmicOverviewActive) _cosmicOverviewYaw += q * 48f * dt;
                    else OrbitYawDegrees += q * 95f * dt;
                }
            }

            if (mouse != null)
            {
                bool ctrlOrbit = kb != null && (kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed);
                bool dragBtn = mouse.rightButton.isPressed || mouse.middleButton.isPressed || (ctrlOrbit && (_orbitDragging || !UIInputBlocker.IsWorldPointerBlocked));
                Vector2 ptr = mouse.position.ReadValue();
                if (dragBtn)
                {
                    if (!_orbitDragging) { _orbitDragging = true; _lastPointerPos = ptr; }
                    Vector2 delta = ptr - _lastPointerPos;
                    _lastPointerPos = ptr;
                    if (IsCosmicOverviewActive)
                    {
                        _cosmicOverviewYaw += delta.x * 0.25f;
                        _cosmicOverviewAltitude = Mathf.Clamp(_cosmicOverviewAltitude - delta.y * 0.65f, 210f, 520f);
                    }
                    else
                    {
                        OrbitYawDegrees += delta.x * 0.30f;
                        OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - delta.y * 0.22f, MinOrbitPitch, MaxOrbitPitch);
                    }
                }
                else _orbitDragging = false;

                if (!KharDunHudMinimap.PointerCapturesScroll && !UIInputBlocker.IsWorldPointerBlocked)
                {
                    float scroll = mouse.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        if (IsCosmicOverviewActive)
                            _cosmicOverviewAltitude = Mathf.Clamp(_cosmicOverviewAltitude - scroll * 0.28f, 210f, 520f);
                        else
                            OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.015f, MinOrbitDistance, MaxOrbitDistance);
                    }
                }
            }

            if (IsCosmicOverviewActive && !_orbitDragging)
                _cosmicOverviewYaw += 3.8f * dt;
        }

        private float _smartPitchLiftDeg;
        private float _smartYawOffsetDeg;
        private float _smartCamDist = float.NaN;
        private readonly SmartCameraOccluderFader _smartOccluderFader = new SmartCameraOccluderFader();
        private readonly Transform[] _camIgnore = new Transform[1];

        private void UpdateCamera(float dt)
        {
            if (MainCamera == null || _heroActor == null) return;
            _cosmicOverviewBlend = Mathf.MoveTowards(_cosmicOverviewBlend, IsCosmicOverviewActive ? 1f : 0f, dt * 1.4f);

            Vector3 feet = _heroActor.position;
            Vector3 heroPivot = feet + Vector3.up * 1.65f;
            float floorMinY = feet.y + 0.42f;
            float emergencyFloor = Mathf.Min(OrbitDistanceMeters, CameraCollisionRules.EmergencyMinDistance);
            _camIgnore[0] = _heroActor;
            CameraCollisionRules.ResolveSmartCameraPoseIntelligent(
                heroPivot, OrbitYawDegrees, OrbitPitchDegrees, OrbitDistanceMeters, 2.2f, emergencyFloor,
                _smartYawOffsetDeg, _camIgnore, out float smartYawOffset, out float smartPitch, out float smartDist,
                floorMinY: floorMinY);
            float targetLift = Mathf.Max(0f, smartPitch - OrbitPitchDegrees);
            _smartYawOffsetDeg = CameraCollisionRules.SmoothSmartYawOffset(_smartYawOffsetDeg, smartYawOffset, dt);
            _smartPitchLiftDeg = CameraCollisionRules.SmoothSmartPitchOffset(_smartPitchLiftDeg, targetLift, dt);
            float effYaw = OrbitYawDegrees + _smartYawOffsetDeg;
            float effPitch = Mathf.Clamp(OrbitPitchDegrees + _smartPitchLiftDeg, CameraOrbitRules.MinPitchDegrees, CameraCollisionRules.MaxSmartPitchDegrees);
            Vector3 effFullPos = CameraCollisionRules.ComputeCandidateCameraPosition(heroPivot, effYaw, effPitch, OrbitDistanceMeters, floorMinY);
            float liveBlocked = CameraCollisionRules.ResolveLineOfSightDistance(heroPivot, effFullPos, emergencyFloor, _camIgnore);
            float targetDist = Mathf.Min(smartDist, liveBlocked);
            _smartCamDist = float.IsNaN(_smartCamDist)
                ? targetDist
                : CameraCollisionRules.SmoothDistance(_smartCamDist, targetDist, dt);
            Vector3 heroDelta = effFullPos - heroPivot;
            float heroFullLen = heroDelta.magnitude;
            Vector3 heroCamPos = heroFullLen > 0.05f ? heroPivot + (heroDelta / heroFullLen) * Mathf.Min(_smartCamDist, heroFullLen) : effFullPos;
            if (heroCamPos.y < floorMinY) heroCamPos.y = floorMinY;
            Quaternion heroCamRot = Quaternion.LookRotation((heroPivot - heroCamPos).normalized, Vector3.up);
            if (_cosmicOverviewBlend < 0.35f)
                _smartOccluderFader.Update(heroCamPos, feet, heroPivot, _camIgnore);
            else
                _smartOccluderFader.RestoreAll();

            // Pose Vista Cósmica Estelar elevada revelando o Grande Círculo e as Ruas em Estrela de 8 Pontas!
            float rad = _cosmicOverviewYaw * Mathf.Deg2Rad;
            float horizDist = Mathf.Lerp(320f, 180f, Mathf.InverseLerp(210f, 520f, _cosmicOverviewAltitude));
            Vector3 cosmicPos = new Vector3(Mathf.Sin(rad) * horizDist, _cosmicOverviewAltitude, -Mathf.Cos(rad) * horizDist);
            Quaternion cosmicRot = Quaternion.LookRotation((new Vector3(0f, 4f, 0f) - cosmicPos).normalized, Vector3.up);

            float t = _cosmicOverviewBlend * _cosmicOverviewBlend * (3f - 2f * _cosmicOverviewBlend);
            MainCamera.transform.position = Vector3.Lerp(heroCamPos, cosmicPos, t);
            MainCamera.transform.rotation = Quaternion.Slerp(heroCamRot, cosmicRot, t);
        }

        // ==================== ESTAÇÕES INTERATIVAS [F] & ENTRADAS DE TODOS OS PRÉDIOS ====================
        private void TickNearestStation()
        {
            if (_heroActor == null) return;
            Vector3 hp = _heroActor.position;
            RuntimeStation best = null;
            float bestD = float.MaxValue;
            RuntimeStation nearestCheckpointVault = null;
            float bestCpHorizDist = float.MaxValue;

            for (int i = 0; i < _stations.Count; i++)
            {
                var st = _stations[i];
                float d = Vector3.Distance(hp, st.WorldPos);
                if (d <= st.Spec.InteractRadiusMeters && d < bestD)
                {
                    bestD = d;
                    best = st;
                }
                if (st.Spec.StationKind == AureaNexoStationKind.CheckpointSaveVault)
                {
                    float hDist = Vector2.Distance(new Vector2(hp.x, hp.z), new Vector2(st.WorldPos.x, st.WorldPos.z));
                    if (hDist < bestCpHorizDist)
                    {
                        bestCpHorizDist = hDist;
                        nearestCheckpointVault = st;
                    }
                }
            }

            if (nearestCheckpointVault != null)
            {
                if (bestCpHorizDist <= KharDunSceneRuntimeController.CheckpointAutoTriggerRadiusMeters)
                {
                    if (!_checkpointVaultAutoSavedInRange)
                    {
                        _checkpointVaultAutoSavedInRange = true;
                        ActivateAndAutoSaveCheckpointVault(openSaveSlotsModal: false);
                    }
                }
                else if (bestCpHorizDist >= KharDunSceneRuntimeController.CheckpointRearmRadiusMeters)
                {
                    _checkpointVaultAutoSavedInRange = false;
                }
            }
            else
            {
                _checkpointVaultAutoSavedInRange = false;
            }

            _nearestStation = best;
            if (best != null)
            {
                if (best.StationComponent != null)
                    InteractableVisualGuard.VerifyRuntime(best.StationComponent.gameObject, $"AureaNexo.{best.Spec.SlotId}");
                string stationTitle = ResolveLocalizedStationName(best.Spec);
                _worldPrompt.Tick(MainCamera, best.WorldPos + Vector3.up * 1.35f, $"[F] {stationTitle}", true, Time.unscaledDeltaTime);
            }
            else
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
            }
        }

        private void InteractWithStation(RuntimeStation st)
        {
            if (st == null || st.Spec == null) return;
            if (st.Spec.Category == AureaNexoAssetCategory.Npc)
            {
                OpenNpcDialogue(st);
                return;
            }
            DispatchStationService(st.Spec.StationKind, st);
        }

        private void DispatchStationService(AureaNexoStationKind kind, RuntimeStation sourceStation = null)
        {
            switch (kind)
            {
                case AureaNexoStationKind.AstrolabeFastTravel:
                    OpenFastTravelModal();
                    break;
                case AureaNexoStationKind.PrismaticExchangeMarket:
                    OpenPrismaticExchangeModal();
                    break;
                case AureaNexoStationKind.GrandEmporiumShop:
                    OpenGrandEmporiumShopModal();
                    break;
                case AureaNexoStationKind.ImperialDocksLaunchSpace:
                    LaunchToCosmicSpaceFlight();
                    break;
                case AureaNexoStationKind.ShipyardEquipment:
                    OpenShipyardEquipmentModal();
                    break;
                case AureaNexoStationKind.ContractsBoard:
                    OpenContractsModal();
                    break;
                case AureaNexoStationKind.AstralLyceumCodex:
                    OpenLyceumArchiveModal();
                    break;
                case AureaNexoStationKind.CosmicObservatoryView:
                    ToggleCosmicOverview();
                    break;
                case AureaNexoStationKind.ConclaveDiplomacy:
                    OpenConclaveDiplomacyModal();
                    break;
                case AureaNexoStationKind.ClanCitadelHall:
                    OpenClanCitadelModal();
                    break;
                case AureaNexoStationKind.QuantumBankExchange:
                    OpenQuantumBankModal();
                    break;
                case AureaNexoStationKind.CosmicApothecary:
                    OpenCosmicApothecaryModal();
                    break;
                case AureaNexoStationKind.ImperialForgeWorkshop:
                    OpenImperialForgeModal();
                    break;
                case AureaNexoStationKind.ImperialTavernKitchen:
                    OpenImperialTavernModal();
                    break;
                case AureaNexoStationKind.CheckpointSaveVault:
                    OpenCheckpointVaultModal();
                    break;
                case AureaNexoStationKind.ReturnMotherShip:
                    ReturnToMotherShip();
                    break;
                case AureaNexoStationKind.NpcDialogue:
                    if (sourceStation != null)
                        OpenNpcDialogue(sourceStation);
                    break;
            }
        }

        public void TeleportToDistrict(AureaNexoDistrict district)
        {
            if (_heroActor == null) return;
            AureaNexoWorldData.GetDistrictFastTravelPoint(district, out float x, out float y, out float z, out float yaw);
            _floorY = y;
            _jumpOffsetY = 0f;
            _jumpVelocityY = 0f;
            float footOff = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            _heroActor.position = new Vector3(x, y + footOff, z);
            _heroActor.rotation = Quaternion.Euler(0f, yaw, 0f);
            OrbitYawDegrees = yaw;
            IsCosmicOverviewActive = false;
            CloseServiceModal();
            ShowToast($"Teletransporte Astral -> {AureaNexoWorldData.GetDistrictDisplayName(district)}");
        }

        public void LaunchToCosmicSpaceFlight()
        {
            CloseServiceModal();
            if (_session != null)
            {
                _session.CurrentMode = GameModeState.SpaceFlight3D;
                if (_session.Galaxy?.Ship != null)
                    _session.Galaxy.Ship.CurrentPlanetId = AureaNexoWorldData.HubBodyId;
                KharDunSceneRuntimeController.SharedPhase1Session = _session;
                GameBootstrapController.PendingCrossScenePlanetResume = true;
                GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            }
            if (!MapTransitionLoadingController.TransitionToScene(ReturnSceneName, "cosmic_universe_map", _session))
                SceneManager.LoadScene(ReturnSceneName);
        }

        public void ReturnToMotherShip()
        {
            CloseServiceModal();
            if (!MapTransitionLoadingController.TransitionToScene("Scene_MotherShip_Base", "mothership_hub", _session))
                SceneManager.LoadScene("Scene_MotherShip_Base");
        }

        // ==================== INTEGRAÇÃO DIRETA COM MODAIS AAA DO JOGO ====================
        private UIThemeAndPanelManager EnsureUiTheme()
        {
            if (_uiTheme == null)
            {
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();
                if (_uiTheme == null) _uiTheme = gameObject.AddComponent<UIThemeAndPanelManager>();
                _uiTheme.EnsureInitialized();
            }
            return _uiTheme;
        }

        private DwarfMerchantAndBlacksmithModal EnsureDwarfModal()
        {
            if (_dwarfModal == null)
            {
                var theme = EnsureUiTheme();
                _dwarfModal = GetComponent<DwarfMerchantAndBlacksmithModal>() ?? gameObject.AddComponent<DwarfMerchantAndBlacksmithModal>();
                _dwarfModal.Initialize(theme, _session);
            }
            return _dwarfModal;
        }

        private void OpenShipyardEquipmentModal()
        {
            CloseServiceModal();
            var theme = EnsureUiTheme();
            if (_shipEquipModal == null)
            {
                _shipEquipModal = GetComponent<ShipEquipmentModalView>() ?? gameObject.AddComponent<ShipEquipmentModalView>();
                _shipEquipModal.Initialize(theme, () => _shipEquipModal.Hide(), onLoadoutChanged: () => ShowToast("Módulos da nave atualizados no Estaleiro de Áurea-Nexo."));
            }
            if (_shipEquipModal != null && _session != null)
                _shipEquipModal.Open(_session);
        }

        private void OpenGrandEmporiumShopModal()
        {
            CloseServiceModal();
            if (_session == null) return;
            EnsureDwarfModal().Open(DwarfModalView.MerchantShop);
        }

        private void OpenImperialForgeModal()
        {
            CloseServiceModal();
            if (_session == null) return;
            EnsureDwarfModal().Open(DwarfModalView.BlacksmithForge);
        }

        private void OpenKitchenCookingModal()
        {
            CloseServiceModal();
            var theme = EnsureUiTheme();
            if (_kitchenModal == null)
            {
                _kitchenModal = GetComponent<KitchenCookingModalView>() ?? gameObject.AddComponent<KitchenCookingModalView>();
                _kitchenModal.Initialize(theme, () => _kitchenModal.Hide(), msg => ShowToast(msg));
            }
            if (_kitchenModal != null && _session != null)
                _kitchenModal.Open(_session, KitchenLocation.MotherShipGalley);
        }

        private void OpenClanCitadelModal()
        {
            CloseServiceModal();
            var panel = ClanManagementModalPanel.EnsureInstance();
            if (panel != null)
                panel.Open(_session);
        }

        private void OpenCheckpointVaultModal()
        {
            ActivateAndAutoSaveCheckpointVault(openSaveSlotsModal: true);
        }

        private void ActivateAndAutoSaveCheckpointVault(bool openSaveSlotsModal)
        {
            if (openSaveSlotsModal) CloseServiceModal();
            if (_session == null) return;

            long consolidatedXp = SessionUnconsolidatedXpRules.ConsolidateSquad(_session.PlayerSquad, _session.ReserveSquad);

            const string cpId = "AureaNexo_CheckpointVault";
            string cpLabel = $"{AureaNexoWorldData.ConfederatedPlanetNamePt} · Áurea-Nexo";
            Vector3 hp = _heroActor != null ? _heroActor.position : Vector3.zero;
            float yaw = _heroActor != null ? _heroActor.eulerAngles.y : _session.HeroYawDegrees;
            var saveRes = _session.ActivateAndPersistCheckpoint(
                cpId,
                cpLabel,
                AureaNexoWorldData.SceneName,
                out int savedSlot,
                worldX: _heroActor != null ? hp.x : (float?)null,
                worldZ: _heroActor != null ? hp.z : (float?)null,
                yawDegrees: yaw);

            string xpNote = consolidatedXp > 0L ? $" (+{consolidatedXp:N0} XP consolidado)" : "";
            string bannerText = savedSlot >= 1
                ? LocalizationCatalog.T($"JOGO SALVO · Slot {savedSlot}", $"GAME SAVED · Slot {savedSlot}", _session.ActiveLanguage)
                : LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", _session.ActiveLanguage);
            ShowCheckpointSavedBanner(bannerText);

            if (!openSaveSlotsModal && saveRes.Ok)
            {
                ShowToast(savedSlot >= 1
                    ? $"✦ Jogo salvo automaticamente no Slot {savedSlot}{xpNote}! ([F] p/ 4 Slots)"
                    : $"✦ Jogo salvo automaticamente na Campanha{xpNote}! ([F] p/ 4 Slots)", 3.8f);
                return;
            }

            if (_saveSlotsModal == null)
                _saveSlotsModal = GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _saveSlotsModal.Open(_session, cpLabel, () => ShowToast($"Progresso sincronizado no Cofre do Planeta Confederado Galáctico{xpNote}."));
        }

        private void ShowCheckpointSavedBanner(string bannerText)
        {
            if (_checkpointBanner == null)
            {
                _checkpointBanner = FindFirstObjectByType<CheckpointBannerUI>();
                if (_checkpointBanner == null)
                {
                    var theme = EnsureUiTheme();
                    _checkpointBanner = gameObject.AddComponent<CheckpointBannerUI>();
                    _checkpointBanner.Initialize(theme);
                }
            }
            _checkpointBanner.ShowBanner(bannerText);
        }

        // ==================== MODAIS INTERATIVOS DE SERVIÇOS DOS 9 DISTRITOS ====================
        private void OpenFastTravelModal()
        {
            var buttons = new List<(string, Action)>
            {
                ("Átrio do Soberano (Centro da Estrela)", () => TeleportToDistrict(AureaNexoDistrict.AtrioDoSoberano)),
                ("Cidadela do Conclave & Clãs (Norte)", () => TeleportToDistrict(AureaNexoDistrict.CidadelaDoConclave)),
                ("Docas Imperiais & Grande Empório (Leste)", () => TeleportToDistrict(AureaNexoDistrict.DocasImperiaisBolsa)),
                ("Liceu Astral & Observatório Cósmico (Oeste)", () => TeleportToDistrict(AureaNexoDistrict.LiceuAstralArquivo)),
                ("Câmara dos Contratos & Diplomacia (Sul)", () => TeleportToDistrict(AureaNexoDistrict.CamaraDosContratos)),
                ("Banco de Câmbio & Cofre Quântico (Nordeste)", () => TeleportToDistrict(AureaNexoDistrict.BancoCofreQuantico)),
                ("Botica de Relíquias Cósmicas (Noroeste)", () => TeleportToDistrict(AureaNexoDistrict.BoticaReliquiasCosmicas)),
                ("Taverna & Galé Imperial (Sudoeste)", () => TeleportToDistrict(AureaNexoDistrict.TavernaTermasImperiais)),
                ("Forja Hidrelétrica Aether & Gemas (Sudeste)", () => TeleportToDistrict(AureaNexoDistrict.ForjaEstaleiroAether)),
                ("Alternar Vista Cósmica Estelar [V]", () => { CloseServiceModal(); ToggleCosmicOverview(); }),
                ("Decolar ao Espaço 3D (Mapa Cósmico)", LaunchToCosmicSpaceFlight),
                ("Retornar à Nave-Mãe Planetária", ReturnToMotherShip),
            };
            string statusLine = LastAssetLoadReport != null
                ? $"\nModelos 3D ativos: {LastAssetLoadReport.CustomLoadedCount}/{LastAssetLoadReport.Slots.Count} reais · {_stations.Count} entradas/estações [F]."
                : "";
            OpenServiceModal("PLANETA CONFEDERADO GALÁCTICO · VIAGEM RÁPIDA (9 DISTRITOS)",
                "Escolha qualquer ponta da Estrela de Áurea-Nexo ou decole para o Mapa Cósmico:" + statusLine, buttons);
        }

        private void OpenPrismaticExchangeModal()
        {
            int hour = DateTime.UtcNow.Hour;
            var quotes = AureaNexoHubRules.BuildExchangeQuotes(_session?.Galaxy, hour);
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            var sb = new StringBuilder();
            sb.AppendLine($"Saldo atual: {gold} SOB  |  Negociação Galáctica em Tempo Real\n");
            var buttons = new List<(string, Action)>();

            for (int i = 0; i < quotes.Count; i++)
            {
                var q = quotes[i];
                int owned = _session?.Inventory != null ? _session.Inventory.GetCount(q.ItemId) : 0;
                string arrow = q.TrendPercent >= 0f ? $"+{q.TrendPercent:0.#}%" : $"{q.TrendPercent:0.#}%";
                sb.AppendLine($"• {q.DisplayNamePt} ({q.BestOriginPlanet}) [{arrow}] — Estoque: {owned} | Compra: {q.BuyPriceSob} SOB | Venda: {q.SellPriceSob} SOB");

                var captured = q;
                buttons.Add(($"Comprar 1× {captured.DisplayNamePt} (-{captured.BuyPriceSob} SOB)", () => ExecutePrismaticTrade(captured, buy: true)));
                if (owned > 0)
                    buttons.Add(($"Vender 1× {captured.DisplayNamePt} (+{captured.SellPriceSob} SOB · Em estoque: {owned})", () => ExecutePrismaticTrade(captured, buy: false)));
            }

            buttons.Add(("Abrir Loja Completa do Grande Empório", OpenGrandEmporiumShopModal));
            buttons.Add(("Atualizar Cotações da Bolsa", OpenPrismaticExchangeModal));
            buttons.Add(("Ir às Docas Imperiais (Decolar ao Espaço)", LaunchToCosmicSpaceFlight));
            OpenServiceModal("BOLSA PRISMÁTICA · MERCADO GALÁCTICO (SOB)", sb.ToString(), buttons);
        }

        private void ExecutePrismaticTrade(AureaNexoExchangeQuote quote, bool buy)
        {
            if (quote == null || _session?.Inventory == null) return;
            if (buy)
            {
                if (_session.Inventory.Gold < quote.BuyPriceSob)
                {
                    ShowToast($"SOB insuficiente para comprar {quote.DisplayNamePt} (precisa de {quote.BuyPriceSob} SOB).");
                    return;
                }
                if (!_session.Inventory.TryAddItemWithReason(quote.ItemId, 1, out _))
                {
                    ShowToast("Inventário sem espaço ou limite de peso atingido.");
                    return;
                }
                _session.Inventory.Gold -= quote.BuyPriceSob;
                ShowToast($"Compra na Bolsa: +1 {quote.DisplayNamePt} (-{quote.BuyPriceSob} SOB)!");
            }
            else
            {
                if (_session.Inventory.GetCount(quote.ItemId) <= 0 || !_session.Inventory.RemoveItem(quote.ItemId, 1))
                {
                    ShowToast($"Você não possui {quote.DisplayNamePt} no inventário para vender.");
                    return;
                }
                _session.Inventory.Gold += quote.SellPriceSob;
                ShowToast($"Venda na Bolsa: -1 {quote.DisplayNamePt} -> +{quote.SellPriceSob} SOB!");
            }
            _unifiedCompactHud?.Refresh(_session);
            OpenPrismaticExchangeModal();
        }

        private void OpenQuantumBankModal()
        {
            var rates = AureaNexoHubRules.BuildQuantumBankRates();
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            int metals = _session?.ResourceMine != null ? _session.ResourceMine.Metals : 0;
            int minerals = _session?.ResourceMine != null ? _session.ResourceMine.Minerals : 0;
            int organic = _session?.ResourceMine != null ? _session.ResourceMine.OrganicMatter : 0;
            int dust = _session != null ? _session.CrystalDust : 0;

            var sb = new StringBuilder();
            sb.AppendLine($"Saldo SOB: {gold}  |  Pó de Estrela: {dust}");
            sb.AppendLine($"Metais: {metals}  |  Minerais: {minerals}  |  Orgânicos: {organic}\n");
            sb.AppendLine("Câmbio Oficial Lastreado pelo Conclave (lotes de 10 unidades):");
            var buttons = new List<(string, Action)>();

            for (int i = 0; i < rates.Count; i++)
            {
                var r = rates[i];
                sb.AppendLine($"- {r.NamePt}: Vender {r.BundleAmount} -> +{r.SellToBankSob} SOB | Comprar {r.BundleAmount} -> -{r.BuyFromBankSob} SOB");
                var captured = r;
                buttons.Add(($"Vender {captured.BundleAmount} {captured.NamePt} (+{captured.SellToBankSob} SOB)", () => ExecuteBankExchange(captured, sellToBank: true)));
                buttons.Add(($"Comprar {captured.BundleAmount} {captured.NamePt} (-{captured.BuyFromBankSob} SOB)", () => ExecuteBankExchange(captured, sellToBank: false)));
            }
            buttons.Add(("Abrir Cofre de Checkpoint (Salvar / Consolidar XP)", OpenCheckpointVaultModal));

            OpenServiceModal("BANCO DE CÂMBIO & COFRE QUÂNTICO · NORDESTE", sb.ToString(), buttons);
        }

        private void ExecuteBankExchange(AureaNexoBankExchangeRate rate, bool sellToBank)
        {
            if (_session == null || _session.Inventory == null) return;
            int qty = rate.BundleAmount;
            if (sellToBank)
            {
                if (!TryAdjustBankResource(rate.Resource, -qty))
                {
                    ShowToast($"Recursos insuficientes: precisa de {qty} {rate.NamePt}.");
                    return;
                }
                _session.Inventory.Gold += rate.SellToBankSob;
                ShowToast($"Câmbio concluído: -{qty} {rate.NamePt} -> +{rate.SellToBankSob} SOB!");
            }
            else
            {
                if (_session.Inventory.Gold < rate.BuyFromBankSob)
                {
                    ShowToast($"SOB insuficiente: precisa de {rate.BuyFromBankSob} SOB.");
                    return;
                }
                _session.Inventory.Gold -= rate.BuyFromBankSob;
                TryAdjustBankResource(rate.Resource, qty);
                ShowToast($"Compra quântica concluída: +{qty} {rate.NamePt} (-{rate.BuyFromBankSob} SOB)!");
            }
            _unifiedCompactHud?.Refresh(_session);
            OpenQuantumBankModal();
        }

        private bool TryAdjustBankResource(AureaNexoBankResourceKind kind, int delta)
        {
            if (_session == null) return false;
            switch (kind)
            {
                case AureaNexoBankResourceKind.Metals:
                    if (_session.ResourceMine == null || _session.ResourceMine.Metals + delta < 0) return false;
                    _session.ResourceMine.Metals += delta;
                    return true;
                case AureaNexoBankResourceKind.Minerals:
                    if (_session.ResourceMine == null || _session.ResourceMine.Minerals + delta < 0) return false;
                    _session.ResourceMine.Minerals += delta;
                    return true;
                case AureaNexoBankResourceKind.OrganicMatter:
                    if (_session.ResourceMine == null || _session.ResourceMine.OrganicMatter + delta < 0) return false;
                    _session.ResourceMine.OrganicMatter += delta;
                    return true;
                case AureaNexoBankResourceKind.CrystalDust:
                    if (_session.CrystalDust + delta < 0) return false;
                    _session.CrystalDust += delta;
                    return true;
                default:
                    return false;
            }
        }

        private void OpenCosmicApothecaryModal()
        {
            var offers = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            int gold = _session?.Inventory != null ? _session.Inventory.Gold : 0;
            var sb = new StringBuilder();
            sb.AppendLine($"Saldo atual: {gold} SOB\n");
            sb.AppendLine("Elixires, Poções Raras e Bebidas Destiladas da Botica de Áurea-Nexo:");
            var buttons = new List<(string, Action)>();

            for (int i = 0; i < offers.Count; i++)
            {
                var off = offers[i];
                sb.AppendLine($"- {off.DisplayNamePt} ({off.PriceSob} SOB) · {off.BenefitNotePt}");
                var captured = off;
                buttons.Add(($"Comprar: {captured.DisplayNamePt} ({captured.PriceSob} SOB)", () =>
                {
                    if (_session?.Inventory == null) return;
                    if (_session.Inventory.Gold < captured.PriceSob)
                    {
                        ShowToast($"SOB insuficiente para {captured.DisplayNamePt} ({captured.PriceSob} SOB).");
                        return;
                    }
                    if (!_session.Inventory.TryAddItemWithReason(captured.ItemId, 1, out _))
                    {
                        ShowToast("Inventário sem espaço ou limite de peso atingido.");
                        return;
                    }
                    _session.Inventory.Gold -= captured.PriceSob;
                    ShowToast($"Adquirido na Botica: {captured.DisplayNamePt}!");
                    _unifiedCompactHud?.Refresh(_session);
                    OpenCosmicApothecaryModal();
                }));
            }

            OpenServiceModal("BOTICA DE RELÍQUIAS CÓSMICAS · NOROESTE", sb.ToString(), buttons);
        }

        private void OpenImperialTavernModal()
        {
            int members = _session?.PlayerSquad != null ? _session.PlayerSquad.Count : 0;
            string body =
                $"Bem-vindo à Taverna & Galé Imperial do Setor Sudoeste ({members} heróis na equipe ativa).\n\n" +
                "- Prepare banquetes de combate e bebidas raras na Cozinha Cósmica completa;\n" +
                "- Ou descanse nas Termas Imperiais para restaurar 100% de HP e MP de toda a equipe gratuitamente.";

            var buttons = new List<(string, Action)>
            {
                ("Abrir Cozinha Cósmica Imperial (Receitas & Banquetes)", OpenKitchenCookingModal),
                ("Descansar nas Termas Imperiais (Restaurar 100% HP & MP)", RestSquadAtImperialTavern),
                ("Ir à Botica Cósmica (Poções & Bebidas)", () => TeleportToDistrict(AureaNexoDistrict.BoticaReliquiasCosmicas))
            };
            OpenServiceModal("TAVERNA & GALÉ IMPERIAL · SUDOESTE", body, buttons);
        }

        private void RestSquadAtImperialTavern()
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
            _unifiedCompactHud?.Refresh(_session);
            CloseServiceModal();
            ShowToast("Equipe revigorada nas Termas Imperiais de Áurea-Nexo: 100% HP e MP restaurados!", 4.2f);
        }

        private void OpenContractsModal()
        {
            SyncContractsFromSession();
            int leaderLv = (_session?.PlayerSquad != null && _session.PlayerSquad.Count > 0 && _session.PlayerSquad[0] != null)
                ? _session.PlayerSquad[0].Level
                : 1;
            var sb = new StringBuilder();
            var buttons = new List<(string, Action)>();
            bool allCompleted = true;
            for (int i = 0; i < _contracts.Count; i++)
            {
                var c = _contracts[i];
                if (!c.Completed) allCompleted = false;
                string st = c.Completed ? "[CONCLUÍDO]" : (c.Accepted ? "[ATIVO]" : $"[NV. {c.MinLevel}+]");
                sb.AppendLine($"{st} {c.TitlePt} — {c.RewardSob} SOB · {c.RewardXp} XP");
                sb.AppendLine($"   {c.DescriptionPt}");
                var captured = c;
                if (!c.Accepted)
                {
                    buttons.Add(($"Aceitar: {c.TitlePt} (Nv. {c.MinLevel}+)", () =>
                    {
                        if (leaderLv < captured.MinLevel)
                        {
                            ShowToast($"Nível insuficiente para {captured.TitlePt}: requer Nv. {captured.MinLevel}+ (atual Nv. {leaderLv}).");
                            return;
                        }
                        captured.Accepted = true;
                        ShowToast($"Contrato aceito: {captured.TitlePt} ({captured.RewardSob} SOB)!");
                        OpenContractsModal();
                    }));
                }
                else if (!c.Completed)
                {
                    buttons.Add(($"Entregar & Receber: {c.TitlePt} (+{c.RewardSob} SOB · +{c.RewardXp} XP)", () =>
                    {
                        if (CompleteContract(captured.ContractId, out int totalLevelsGained))
                        {
                            string lvNote = totalLevelsGained > 0 ? $" · LEVEL UP! (+{totalLevelsGained})" : "";
                            ShowToast($"Contrato concluído! +{captured.RewardSob} SOB e +{captured.RewardXp} XP{lvNote}!");
                        }
                        OpenContractsModal();
                    }));
                }
            }
            if (allCompleted)
            {
                buttons.Add(("Renovar Mural de Ordens Imperiais", () =>
                {
                    RenewContractsBoard();
                    ShowToast("Novas ordens imperiais publicadas na Câmara dos Contratos!");
                    OpenContractsModal();
                }));
            }
            buttons.Add(("Abrir Diário de Missões & Crônicas [J]", () =>
            {
                CloseServiceModal();
                EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText());
            }));
            OpenServiceModal("CÂMARA DOS CONTRATOS · ORDENS IMPERIAIS (SUL)", sb.ToString(), buttons);
        }

        private void OpenLyceumArchiveModal()
        {
            int planets = _session?.Galaxy?.Planets != null ? _session.Galaxy.Planets.Count : 11;
            int knownMonsters = _session?.Bestiary != null ? _session.Bestiary.DiscoveredCount : 0;
            string body =
                $"Arquivo Vivo do Planeta Confederado Galáctico (Áurea-Nexo) — Registros Ativos:\n\n" +
                $"• Planetas Mapeados no Setor: {planets}\n" +
                $"• Espécies Catalogadas no Bestiário: {knownMonsters}\n" +
                $"• Domo de Vitral Cósmico & Esfera Celeste: Alinhamento Nominal\n\n" +
                $"Acesse diretamente o Bestiário Cósmico, o Diário de Crônicas ou a Vista Cósmica Estelar [V].";
            var buttons = new List<(string, Action)>
            {
                ("Abrir Bestiário Cósmico Completo [B]", () =>
                {
                    CloseServiceModal();
                    EnsureGameplayUi()?.ToggleBestiary(_session);
                }),
                ("Abrir Diário de Crônicas & Missões [J]", () =>
                {
                    CloseServiceModal();
                    EnsureGameplayUi()?.ToggleJournal(_session, CurrentCityObjectiveText());
                }),
                ("Abrir Vista Cósmica Estelar [V]", () => { CloseServiceModal(); ToggleCosmicOverview(); }),
                ("Teletransporte para a Praça da Estrela", () => TeleportToDistrict(AureaNexoDistrict.AtrioDoSoberano))
            };
            OpenServiceModal("LICEU ASTRAL & ARQUIVO VIVO · OESTE", body, buttons);
        }

        private void OpenConclaveDiplomacyModal()
        {
            var briefs = AureaNexoHubRules.BuildConclaveFactionBriefs();
            var sb = new StringBuilder();
            sb.AppendLine("Trégua Imperial das Cinco Facções no Planeta Confederado Galáctico:\n");
            for (int i = 0; i < briefs.Count; i++)
            {
                var f = briefs[i];
                sb.AppendLine($"- {f.NamePt} — Sede: {f.SeatDistrictPt}");
                sb.AppendLine($"   Especialidade: {f.SpecialtyPt}");
            }
            var buttons = new List<(string, Action)>
            {
                ("Abrir Chancelaria de Clãs (Organização & Guerras)", OpenClanCitadelModal),
                ("Salvar & Consolidar XP no Cofre do Conclave", OpenCheckpointVaultModal)
            };
            OpenServiceModal("CIDADELA DO CONCLAVE · CONSELHO DAS 5 FACÇÕES (NORTE)", sb.ToString(), buttons);
        }

        // ==================== HUD CÓSMICO AAA E MODAL ORNAMENTADO ROLÁVEL ====================
        private void BuildOverlayHud()
        {
            var canvasGo = new GameObject("AureaNexo_HudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 100;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            _hudFont = PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font font = _hudFont;

            // Banner Superior AAA Moldurado (alinhado na zona segura central — zero conflito com Cartão Herói e Minimapa!)
            var topBar = HudUiKit.CreateFramedRect(canvasGo.transform, "DistrictBanner",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -6f), new Vector2(720f, 118f), HudUiKit.TexBanner);
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)topBar.transform, 720f, 118f, -6f);
            var topInner = HudUiKit.CreateInsetHost(topBar.transform, "DistrictInner", HudUiKit.InsetBanner);

            _districtTitleText = CreateUiText("Title", topInner, font, 17, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.50f), new Vector2(0f, 10f), new Vector2(600f, 26f));
            _districtTitleText.fontStyle = FontStyle.Bold;
            _districtTitleText.resizeTextForBestFit = true;
            _districtTitleText.resizeTextMinSize = 12;
            _districtTitleText.resizeTextMaxSize = 17;
            AddSoftTextShadow(_districtTitleText);

            _districtSubText = CreateUiText("Sub", topInner, font, 11, TextAnchor.MiddleCenter,
                new Color(0.62f, 0.92f, 1.00f), new Vector2(0f, -12f), new Vector2(600f, 20f));
            _districtSubText.text = "[F] Interagir · [M] 9 Distritos · [V] Vista Cósmica · [N] Minimapa · [I] Ficha · [ESC] Menu";
            _districtSubText.resizeTextForBestFit = true;
            _districtSubText.resizeTextMinSize = 9;
            _districtSubText.resizeTextMaxSize = 11;
            AddSoftTextShadow(_districtSubText);

            // Toast central moldurado AAA (mesma linguagem visual da Fase 1 / Nave-Mãe)
            _toastRootGo = HudUiKit.CreateFramedRect(canvasGo.transform, "AureaNexoToast",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -132f), new Vector2(700f, 118f), HudUiKit.TexBanner);
            HudUiKit.ApplyTopCenterSafeArea((RectTransform)_toastRootGo.transform, 700f, 118f, -132f);
            var toastInner = HudUiKit.CreateInsetHost(_toastRootGo.transform, "ToastInner", HudUiKit.InsetBanner);
            _toastText = CreateUiText("Toast", toastInner, font, 16, TextAnchor.MiddleCenter,
                new Color(0.48f, 0.96f, 1.00f), Vector2.zero, new Vector2(580f, 64f));
            _toastText.fontStyle = FontStyle.Bold;
            _toastText.resizeTextForBestFit = true;
            _toastText.resizeTextMinSize = 12;
            _toastText.resizeTextMaxSize = 17;
            AddSoftTextShadow(_toastText);
            _toastRootGo.SetActive(false);

            // Modal central Cósmico Ornamentado AAA com moldura vetorial CosmicOrnateGraphic e área de botões rolável!
            _serviceModalPanel = new GameObject("ServiceModal", typeof(RectTransform));
            _serviceModalPanel.transform.SetParent(canvasGo.transform, false);
            var mrt = _serviceModalPanel.GetComponent<RectTransform>();
            mrt.anchorMin = new Vector2(0.5f, 0.5f);
            mrt.anchorMax = new Vector2(0.5f, 0.5f);
            mrt.pivot = new Vector2(0.5f, 0.5f);
            mrt.anchoredPosition = Vector2.zero;
            mrt.sizeDelta = new Vector2(840f, 640f);
            CosmicOrnateGraphic.Create(_serviceModalPanel.transform, "OrnateModalFrame", CosmicOrnateStyle.Panel, 17f);

            var headerBar = new GameObject("HeaderOrnateBar", typeof(RectTransform));
            headerBar.transform.SetParent(_serviceModalPanel.transform, false);
            var hrt = headerBar.GetComponent<RectTransform>();
            hrt.anchoredPosition = new Vector2(0f, 272f);
            hrt.sizeDelta = new Vector2(780f, 52f);
            CosmicOrnateGraphic.Create(headerBar.transform, "HeaderFrame", CosmicOrnateStyle.Header, 5f);

            _serviceModalTitle = CreateUiText("ModalTitle", headerBar.transform, font, 20, TextAnchor.MiddleCenter,
                new Color(1.00f, 0.88f, 0.48f), Vector2.zero, new Vector2(740f, 38f));
            _serviceModalTitle.fontStyle = FontStyle.Bold;
            _serviceModalTitle.resizeTextForBestFit = true;
            _serviceModalTitle.resizeTextMinSize = 14;
            _serviceModalTitle.resizeTextMaxSize = 20;
            AddSoftTextShadow(_serviceModalTitle);

            var bodyCard = new GameObject("BodyCard", typeof(RectTransform));
            bodyCard.transform.SetParent(_serviceModalPanel.transform, false);
            var brt = bodyCard.GetComponent<RectTransform>();
            brt.anchoredPosition = new Vector2(0f, 120f);
            brt.sizeDelta = new Vector2(768f, 224f);
            CosmicOrnateGraphic.Create(bodyCard.transform, "BodyFrame", CosmicOrnateStyle.Card, 9f);

            _serviceModalBody = CreateUiText("ModalBody", bodyCard.transform, font, 14, TextAnchor.UpperLeft,
                new Color(0.90f, 0.95f, 1.00f), Vector2.zero, new Vector2(732f, 196f));
            _serviceModalBody.resizeTextForBestFit = true;
            _serviceModalBody.resizeTextMinSize = 11;
            _serviceModalBody.resizeTextMaxSize = 14;
            AddSoftTextShadow(_serviceModalBody);

            // ScrollRect cósmico para a lista de ações dos distritos
            var scrollGo = new GameObject("ButtonsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_serviceModalPanel.transform, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, -154f);
            srt.sizeDelta = new Vector2(768f, 276f);
            scrollGo.GetComponent<Image>().color = new Color(0.02f, 0.04f, 0.09f, 0.68f);

            var contentGo = new GameObject("ButtonsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = contentGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 0f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 7f;
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.childControlHeight = true;
            vlg.childControlWidth = true;
            vlg.childForceExpandHeight = false;
            var csf = contentGo.GetComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sr = scrollGo.GetComponent<ScrollRect>();
            sr.content = crt;
            sr.horizontal = false;
            sr.vertical = true;
            sr.scrollSensitivity = 28f;

            _serviceModalButtonsRoot = contentGo.transform;
            _serviceModalPanel.SetActive(false);
            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () => { if (_nearestStation != null) InteractWithStation(_nearestStation); });
        }

        private void OpenServiceModal(string title, string body, List<(string Label, Action OnClick)> buttons)
        {
            if (_serviceModalPanel == null) return;
            _serviceModalTitle.text = title;
            _serviceModalBody.text = body;

            for (int i = _serviceModalButtonsRoot.childCount - 1; i >= 0; i--)
                SafeDestroy(_serviceModalButtonsRoot.GetChild(i).gameObject);

            Font font = _hudFont ?? PartyUiKit.BodyFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (buttons != null)
            {
                for (int i = 0; i < buttons.Count; i++)
                    AddModalButton(buttons[i].Label, buttons[i].OnClick, font, isDanger: false, seed: 21f + i * 3f);
            }
            AddModalButton("Fechar [ESC]", CloseServiceModal, font, isDanger: true, seed: 99f);

            _serviceModalPanel.SetActive(true);
            _serviceModalOpen = true;
            UIInputBlocker.SetModalOpen(ModalGateOwner, true);
        }

        private void CloseServiceModal()
        {
            if (_serviceModalPanel != null) _serviceModalPanel.SetActive(false);
            if (_serviceModalOpen)
            {
                _serviceModalOpen = false;
                UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            }
        }

        private void AddModalButton(string label, Action onClick, Font font, bool isDanger, float seed)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_serviceModalButtonsRoot, false);
            var hitImg = go.GetComponent<Image>();
            hitImg.color = new Color(0f, 0f, 0f, 0.004f); // alvo clicável transparente sob a moldura cósmica
            go.GetComponent<LayoutElement>().preferredHeight = 40f;

            var ornate = CosmicOrnateGraphic.Create(go.transform, "OrnateBtn",
                isDanger ? CosmicOrnateStyle.DangerButton : CosmicOrnateStyle.Button, seed);
            ornate.raycastTarget = false;

            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateUiText("Label", go.transform, font, 14, TextAnchor.MiddleCenter,
                isDanger ? new Color(1.00f, 0.86f, 0.86f) : new Color(0.96f, 0.98f, 1.00f),
                Vector2.zero, new Vector2(700f, 34f));
            txt.fontStyle = FontStyle.Bold;
            txt.raycastTarget = false;
            txt.text = label;
            AddSoftTextShadow(txt);
        }

        private void UpdateDistrictHud()
        {
            if (_heroActor == null || _districtTitleText == null) return;
            var d = AureaNexoWorldData.ClassifyDistrict(_heroActor.position.x, _heroActor.position.z);
            CurrentDistrict = d;
            _districtTitleText.text = IsCosmicOverviewActive
                ? "PLANETA CONFEDERADO GALÁCTICO · VISTA CÓSMICA (360°)"
                : $"PLANETA CONFEDERADO GALÁCTICO · {AureaNexoWorldData.GetDistrictDisplayName(d).ToUpperInvariant()}";
        }

        private void ShowToast(string msg, float seconds = 3.2f)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            if (_toastRootGo != null) _toastRootGo.SetActive(true);
            else _toastText.gameObject.SetActive(true);
            _toastTimer = seconds;
            SfxBus.RaiseToast(msg);
        }

        private void TickToast(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f)
            {
                if (_toastRootGo != null) _toastRootGo.SetActive(false);
                else if (_toastText != null) _toastText.gameObject.SetActive(false);
            }
        }

        private static void AddSoftTextShadow(Text t)
        {
            if (t == null) return;
            var sh = t.gameObject.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.92f);
            sh.effectDistance = new Vector2(1.2f, -1.2f);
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

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
