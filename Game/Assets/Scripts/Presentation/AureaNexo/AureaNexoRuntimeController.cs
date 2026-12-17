using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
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
    /// Controlador Runtime AAA da Capital Estelar Circular <b>Áurea-Nexo</b> (<c>Scene_AureaNexo.unity</c>):
    /// - Carrega a base caminhável 1:1 (<c>Models/AureaNexo/aurea_nexo_city_base.fbx</c>) em formato de
    ///   <b>Grande Círculo com Ruas em Estrela de 8 Pontas</b> + as 6 texturas PBR mestras;
    /// - Popula todos os 57 modelos 3D reais via <see cref="AureaNexoAssetSlotLoader"/> (Prédios, Entradas [F],
    ///   Casas dos 8 Quarteirões, Arquitetura Modular, Naves, Veículos Hover em Órbita, Tecnologias, NPCs, Props e Fauna Cósmica);
    /// - Câmera Orbital 360° em 3ª pessoa + <b>Vista Cósmica Orbital (<c>[V]</c>)</b> elevada mostrando a estrela completa vista de cima;
    /// - Entradas reais 3D (<c>[F] Entrar ...</c>) para todos os prédios funcionais dos 9 Distritos:
    ///   Cidadela do Conclave, Chancelaria de Clãs, Grande Empório (Loja AAA), Bolsa Prismática, Docas &amp; Estaleiro,
    ///   Liceu Astral &amp; Observatório, Câmara dos Contratos, Banco &amp; Cofre Quântico, Botica Cósmica,
    ///   Taverna/Galé Imperial (Cozinha &amp; Descanso), Forja Hidrelétrica Aether (Ferreiro &amp; Gemas) e Disco de Checkpoint.
    /// </summary>
    public sealed class AureaNexoRuntimeController : MonoBehaviour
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
        private const float SprintMultiplier = 1.75f;
        private const float HeroJumpVelocity = 7.4f;
        private const float HeroJumpGravity = 22.0f;
        private const string ModalGateOwner = "AureaNexoRuntimeController";

        public bool IsInitialized { get; private set; }
        public bool IsCosmicOverviewActive { get; private set; }
        public AureaNexoDistrict CurrentDistrict { get; private set; } = AureaNexoDistrict.AtrioDoSoberano;
        public AureaNexoAssetLoadReport LastAssetLoadReport { get; private set; }
        public Transform HeroTransform => _heroActor;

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
        private RuntimeStation _nearestStation;
        private List<AureaNexoContractOffer> _contracts;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();

        // HUD de distrito + Modal interativo rolável de serviços de Áurea-Nexo
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _districtTitleText;
        private Text _districtSubText;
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
            InitializeHub();
        }

        public void InitializeHub()
        {
            if (IsInitialized) return;
            IsInitialized = true;

            _session = KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            _session.SynchronizeChronologicalStoryProgress();
            _session.LiveWorldPoseSync = SyncLiveHeroPoseToSession;
            _loader = new AureaNexoAssetSlotLoader();
            _contracts = AureaNexoHubRules.BuildDefaultContracts();

            EnsureCameraAndLighting();
            BuildCosmicSkyAndPlanetBackdrop();
            BuildCityBaseMesh();
            PopulateDropIn3DAssets();
            SpawnHeroAndPet();
            BuildOverlayHud();

            if (Application.isPlaying)
            {
                GameAudioManager.EnsureGlobal()?.PlayBgm(GameBgmTrack.CosmicStarMap);
                if (_session != null)
                {
                    SyncLiveHeroPoseToSession(_session);
                    var autoSaveRes = _session.TryAutoSaveOnFirstPlanetEntry(
                        "planet_aurea_nexo",
                        "Áurea-Nexo · Cidade Estelar",
                        AureaNexoWorldData.SceneName,
                        out _);
                    if (autoSaveRes.Ok)
                        ShowToast(autoSaveRes.Message, 3.6f);
                }
            }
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

        private void OnDestroy()
        {
            if (_session != null && _session.LiveWorldPoseSync == SyncLiveHeroPoseToSession)
                _session.LiveWorldPoseSync = null;
            if (_serviceModalOpen)
                UIInputBlocker.SetModalOpen(ModalGateOwner, false);
        }

        private bool IsAnyModalOpen()
        {
            return _serviceModalOpen
                || UIInputBlocker.IsModalOpen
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
            var pMr = planetBelow.GetComponent<MeshRenderer>();
            if (pMr != null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                var pMat = new Material(sh) { name = "MAT_AureaNexo_HorizonPlanet" };
                pMat.SetColor("_BaseColor", new Color(0.22f, 0.36f, 0.56f, 1f));
                pMat.SetFloat("_Smoothness", 0.32f);
                pMat.EnableKeyword("_EMISSION");
                pMat.SetColor("_EmissionColor", new Color(0.08f, 0.18f, 0.30f));
                pMr.sharedMaterial = pMat;
                pMr.shadowCastingMode = ShadowCastingMode.Off;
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
            for (int i = 0; i < LastAssetLoadReport.Slots.Count; i++)
            {
                var ps = LastAssetLoadReport.Slots[i];
                if (!ps.Spec.IsInteractable || ps.RootObject == null) continue;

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

            if (kb.escapeKey.wasPressedThisFrame && _serviceModalOpen)
            {
                CloseServiceModal();
                return;
            }
            if (IsAnyModalOpen()) return;

            if (kb.vKey.wasPressedThisFrame)
                ToggleCosmicOverview();
            if (kb.mKey.wasPressedThisFrame)
                OpenFastTravelModal();
            if (kb.fKey.wasPressedThisFrame && _nearestStation != null)
                InteractWithStation(_nearestStation);
        }

        public void ToggleCosmicOverview()
        {
            IsCosmicOverviewActive = !IsCosmicOverviewActive;
            ShowToast(IsCosmicOverviewActive
                ? "VISTA CÓSMICA ESTELAR ATIVA · Arraste o mouse para girar 360° · Scroll aproxima/afasta · [V] voltar"
                : "Retornando à câmera do herói em Áurea-Nexo");
        }

        private void TickHeroLocomotion(float dt)
        {
            if (_heroActor == null) return;
            var kb = Keyboard.current;
            Vector2 move = Vector2.zero;
            bool sprint = false;
            bool jump = false;

            if (kb != null)
            {
                if (kb.wKey.isPressed || kb.upArrowKey.isPressed) move.y += 1f;
                if (kb.sKey.isPressed || kb.downArrowKey.isPressed) move.y -= 1f;
                if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) move.x += 1f;
                if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) move.x -= 1f;
                sprint = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
            }
            jump = DesktopInputRouter.WasJumpPressed();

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
            float speed = HeroMoveSpeed * (sprint ? SprintMultiplier : 1f);
            bool moving = move.sqrMagnitude > 0.001f;
            Vector3 worldDelta = Vector3.zero;
            if (moving)
            {
                move.Normalize();
                Quaternion yawRot = Quaternion.Euler(0f, OrbitYawDegrees, 0f);
                Vector3 dir = (yawRot * new Vector3(move.x, 0f, move.y)).normalized;
                float nx = cur.x + dir.x * speed * dt;
                float nz = cur.z + dir.z * speed * dt;
                AureaNexoWorldData.ClampWalkablePosition(cur.x, cur.z, nx, nz, out float cx, out float cz, out float fy);
                _floorY = Mathf.Lerp(_floorY, fy, 1f - Mathf.Exp(-18f * dt));
                Vector3 nextPos = new Vector3(cx, _floorY + footOff + _jumpOffsetY, cz);
                worldDelta = nextPos - cur;
                _heroActor.position = nextPos;

                Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, targetRot, 1f - Mathf.Exp(-14f * dt));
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

            if (kb != null)
            {
                float q = (kb.qKey.isPressed ? -1f : 0f) + (kb.eKey.isPressed ? 1f : 0f);
                if (Mathf.Abs(q) > 0.01f)
                {
                    if (IsCosmicOverviewActive) _cosmicOverviewYaw += q * 48f * dt;
                    else OrbitYawDegrees += q * 95f * dt;
                }
            }

            if (mouse != null)
            {
                bool dragBtn = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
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

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                {
                    if (IsCosmicOverviewActive)
                        _cosmicOverviewAltitude = Mathf.Clamp(_cosmicOverviewAltitude - scroll * 0.28f, 210f, 520f);
                    else
                        OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.015f, MinOrbitDistance, MaxOrbitDistance);
                }
            }

            if (IsCosmicOverviewActive && !_orbitDragging)
                _cosmicOverviewYaw += 3.8f * dt;
        }

        private void UpdateCamera(float dt)
        {
            if (MainCamera == null || _heroActor == null) return;
            _cosmicOverviewBlend = Mathf.MoveTowards(_cosmicOverviewBlend, IsCosmicOverviewActive ? 1f : 0f, dt * 1.4f);

            Vector3 heroPivot = _heroActor.position + Vector3.up * 1.65f;
            Quaternion orbitRot = Quaternion.Euler(OrbitPitchDegrees, OrbitYawDegrees, 0f);
            Vector3 heroCamPos = heroPivot + orbitRot * (Vector3.back * OrbitDistanceMeters);
            Quaternion heroCamRot = Quaternion.LookRotation((heroPivot - heroCamPos).normalized, Vector3.up);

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
                _worldPrompt.Tick(MainCamera, best.WorldPos + Vector3.up * 1.35f, $"[F] {best.Spec.DisplayNamePt}", true, Time.unscaledDeltaTime);
            }
            else
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
            }
        }

        private void InteractWithStation(RuntimeStation st)
        {
            if (st == null) return;
            switch (st.Spec.StationKind)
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
                    ShowToast($"{st.Spec.DisplayNamePt}: \"{st.Spec.NpcDialoguePt}\"", 5.5f);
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
            }
            if (!MapTransitionLoadingController.TransitionToScene(ReturnSceneName, AureaNexoWorldData.MapLoadingId, _session))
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

            const string cpId = "AureaNexo_CheckpointVault";
            const string cpLabel = "Áurea-Nexo · Cofre de Checkpoint";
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

            string bannerText = savedSlot >= 1
                ? LocalizationCatalog.T($"JOGO SALVO · Slot {savedSlot}", $"GAME SAVED · Slot {savedSlot}", _session.ActiveLanguage)
                : LocalizationCatalog.T("JOGO SALVO · Checkpoint", "GAME SAVED · Checkpoint", _session.ActiveLanguage);
            ShowCheckpointSavedBanner(bannerText);

            if (!openSaveSlotsModal && saveRes.Ok)
            {
                ShowToast(savedSlot >= 1
                    ? $"✦ Jogo salvo automaticamente no Slot {savedSlot}! ([F] p/ 4 Slots)"
                    : "✦ Jogo salvo automaticamente na Campanha! ([F] p/ 4 Slots)", 3.5f);
                return;
            }

            if (_saveSlotsModal == null)
                _saveSlotsModal = GetComponent<SaveSlotsModalPanel>() ?? gameObject.AddComponent<SaveSlotsModalPanel>();
            _saveSlotsModal.Open(_session, cpLabel, () => ShowToast("Progresso sincronizado no Cofre de Checkpoint de Áurea-Nexo."));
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
                ("Decolar ao Espaço 3D (Vista Cósmica)", LaunchToCosmicSpaceFlight),
            };
            string statusLine = LastAssetLoadReport != null
                ? $"\nModelos 3D ativos: {LastAssetLoadReport.CustomLoadedCount}/{LastAssetLoadReport.Slots.Count} reais · {_stations.Count} entradas/estações [F]."
                : "";
            OpenServiceModal("ASTROLÁBIO DO SOBERANO · VIAGEM RÁPIDA (9 DISTRITOS)",
                "Escolha qualquer ponta da Estrela de Áurea-Nexo ou abra a Vista Cósmica Orbital:" + statusLine, buttons);
        }

        private void OpenPrismaticExchangeModal()
        {
            int hour = DateTime.UtcNow.Hour;
            var quotes = AureaNexoHubRules.BuildExchangeQuotes(_session?.Galaxy, hour);
            var sb = new StringBuilder();
            sb.AppendLine($"Saldo atual: {(_session?.Inventory != null ? _session.Inventory.Gold : 0)} SOB\n");
            for (int i = 0; i < quotes.Count; i++)
            {
                var q = quotes[i];
                string arrow = q.TrendPercent >= 0f ? $"+{q.TrendPercent:0.#}%" : $"{q.TrendPercent:0.#}%";
                sb.AppendLine($"- {q.DisplayNamePt} ({q.BestOriginPlanet}) — Compra: {q.BuyPriceSob} SOB | Venda: {q.SellPriceSob} SOB [{arrow}]");
            }
            var buttons = new List<(string, Action)>
            {
                ("Abrir Loja Completa do Grande Empório", OpenGrandEmporiumShopModal),
                ("Atualizar Cotações da Bolsa", OpenPrismaticExchangeModal),
                ("Ir às Docas Imperiais (Decolar ao Espaço)", LaunchToCosmicSpaceFlight)
            };
            OpenServiceModal("BOLSA PRISMÁTICA · COTAÇÕES GALÁCTICAS (SOB)", sb.ToString(), buttons);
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
            buttons.Add(("Abrir Cofre de Checkpoint (Salvar / Carregar)", OpenCheckpointVaultModal));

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
            CloseServiceModal();
            ShowToast("Equipe revigorada nas Termas Imperiais de Áurea-Nexo: 100% HP e MP restaurados!", 4.2f);
        }

        private void OpenContractsModal()
        {
            var sb = new StringBuilder();
            var buttons = new List<(string, Action)>();
            for (int i = 0; i < _contracts.Count; i++)
            {
                var c = _contracts[i];
                string st = c.Completed ? "[CONCLUÍDO]" : (c.Accepted ? "[ATIVO]" : "[DISPONÍVEL]");
                sb.AppendLine($"{st} {c.TitlePt} — {c.RewardSob} SOB · {c.RewardXp} XP");
                sb.AppendLine($"   {c.DescriptionPt}");
                var captured = c;
                if (!c.Accepted)
                {
                    buttons.Add(($"Aceitar: {c.TitlePt}", () =>
                    {
                        captured.Accepted = true;
                        ShowToast($"Contrato aceito: {captured.TitlePt} ({captured.RewardSob} SOB)!");
                        OpenContractsModal();
                    }));
                }
                else if (!c.Completed)
                {
                    buttons.Add(($"Entregar & Receber: {c.TitlePt} (+{c.RewardSob} SOB)", () =>
                    {
                        captured.Completed = true;
                        if (_session?.Inventory != null) _session.Inventory.Gold += captured.RewardSob;
                        if (_session?.PlayerSquad != null)
                        {
                            for (int u = 0; u < _session.PlayerSquad.Count; u++)
                                if (_session.PlayerSquad[u] != null) _session.PlayerSquad[u].Experience += captured.RewardXp;
                        }
                        ShowToast($"Contrato concluído! +{captured.RewardSob} SOB e +{captured.RewardXp} XP creditados!");
                        OpenContractsModal();
                    }));
                }
            }
            OpenServiceModal("CÂMARA DOS CONTRATOS · ORDENS IMPERIAIS (SUL)", sb.ToString(), buttons);
        }

        private void OpenLyceumArchiveModal()
        {
            int planets = _session?.Galaxy?.Planets != null ? _session.Galaxy.Planets.Count : 11;
            int knownMonsters = _session?.Bestiary != null ? _session.Bestiary.DiscoveredCount : 0;
            string body =
                $"Arquivo Vivo de Áurea-Nexo — Registros Galácticos Ativos:\n\n" +
                $"- Planetas Mapeados no Setor: {planets}\n" +
                $"- Espécies Catalogadas no Bestiário: {knownMonsters}\n" +
                $"- Domo de Vitral Cósmico & Esfera Celeste: Alinhamento Nominal\n\n" +
                $"Use os Telescópios da Varanda Oeste ou pressione [V] para contemplar toda a Cidade Circular Estelar vista do espaço.";
            var buttons = new List<(string, Action)>
            {
                ("Abrir Vista Cósmica Estelar [V]", () => { CloseServiceModal(); ToggleCosmicOverview(); }),
                ("Teletransporte para a Praça da Estrela", () => TeleportToDistrict(AureaNexoDistrict.AtrioDoSoberano))
            };
            OpenServiceModal("LICEU ASTRAL & ARQUIVO VIVO · OESTE", body, buttons);
        }

        private void OpenConclaveDiplomacyModal()
        {
            var briefs = AureaNexoHubRules.BuildConclaveFactionBriefs();
            var sb = new StringBuilder();
            sb.AppendLine("Trégua Imperial das Cinco Facções em Áurea-Nexo:\n");
            for (int i = 0; i < briefs.Count; i++)
            {
                var f = briefs[i];
                sb.AppendLine($"- {f.NamePt} — Sede: {f.SeatDistrictPt}");
                sb.AppendLine($"   Especialidade: {f.SpecialtyPt}");
            }
            var buttons = new List<(string, Action)>
            {
                ("Abrir Chancelaria de Clãs (Organização & Guerras)", OpenClanCitadelModal),
                ("Salvar Progresso no Cofre do Conclave", OpenCheckpointVaultModal)
            };
            OpenServiceModal("CIDADELA DO CONCLAVE · CONSELHO DAS 5 FACÇÕES (NORTE)", sb.ToString(), buttons);
        }

        // ==================== HUD LEVE E MODAL ROLÁVEL ====================
        private void BuildOverlayHud()
        {
            var canvasGo = new GameObject("AureaNexo_HudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 40;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            canvasGo.AddComponent<GraphicRaycaster>();

            _hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            Font font = _hudFont;

            var topBar = CreateUiPanel("DistrictBanner", canvasGo.transform,
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -38f), new Vector2(760f, 64f),
                new Color(0.04f, 0.06f, 0.11f, 0.88f));
            _districtTitleText = CreateUiText("Title", topBar.transform, font, 20, TextAnchor.MiddleCenter,
                new Color(0.96f, 0.83f, 0.46f), new Vector2(0f, 11f), new Vector2(740f, 28f));
            _districtSubText = CreateUiText("Sub", topBar.transform, font, 13, TextAnchor.MiddleCenter,
                new Color(0.55f, 0.90f, 1.00f), new Vector2(0f, -15f), new Vector2(740f, 22f));
            _districtSubText.text = "[WASD] Mover · [Shift] Correr · [Mouse Dir] Girar 360° · [F] Entrar/Interagir · [V] Vista Cósmica · [M] 9 Distritos";

            _toastText = CreateUiText("Toast", canvasGo.transform, font, 16, TextAnchor.MiddleCenter,
                new Color(0.92f, 0.97f, 1.00f), new Vector2(0f, -445f), new Vector2(1040f, 44f));
            _toastText.gameObject.SetActive(false);

            // Modal central elegante com área de botões rolável (suporta 9+ distritos / itens da Botica / Banco!)
            _serviceModalPanel = CreateUiPanel("ServiceModal", canvasGo.transform,
                new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 600f),
                new Color(0.04f, 0.055f, 0.105f, 0.96f));
            _serviceModalTitle = CreateUiText("ModalTitle", _serviceModalPanel.transform, font, 22, TextAnchor.MiddleCenter,
                new Color(0.98f, 0.84f, 0.42f), new Vector2(0f, 262f), new Vector2(740f, 38f));
            _serviceModalBody = CreateUiText("ModalBody", _serviceModalPanel.transform, font, 14, TextAnchor.UpperLeft,
                new Color(0.88f, 0.93f, 0.98f), new Vector2(0f, 112f), new Vector2(720f, 225f));

            // ScrollRect para a lista de botões
            var scrollGo = new GameObject("ButtonsScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(RectMask2D));
            scrollGo.transform.SetParent(_serviceModalPanel.transform, false);
            var srt = scrollGo.GetComponent<RectTransform>();
            srt.anchoredPosition = new Vector2(0f, -148f);
            srt.sizeDelta = new Vector2(720f, 255f);
            scrollGo.GetComponent<Image>().color = new Color(0.02f, 0.03f, 0.06f, 0.55f);

            var contentGo = new GameObject("ButtonsContent", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            contentGo.transform.SetParent(scrollGo.transform, false);
            var crt = contentGo.GetComponent<RectTransform>();
            crt.anchorMin = new Vector2(0f, 1f);
            crt.anchorMax = new Vector2(1f, 1f);
            crt.pivot = new Vector2(0.5f, 1f);
            crt.anchoredPosition = Vector2.zero;
            crt.sizeDelta = new Vector2(0f, 0f);
            var vlg = contentGo.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6f;
            vlg.padding = new RectOffset(8, 8, 8, 8);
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
                Destroy(_serviceModalButtonsRoot.GetChild(i).gameObject);

            Font font = _hudFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (buttons != null)
            {
                for (int i = 0; i < buttons.Count; i++)
                    AddModalButton(buttons[i].Label, buttons[i].OnClick, font, new Color(0.09f, 0.24f, 0.39f, 0.96f));
            }
            AddModalButton("Fechar [ESC]", CloseServiceModal, font, new Color(0.28f, 0.13f, 0.16f, 0.96f));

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

        private void AddModalButton(string label, Action onClick, Font font, Color bgColor)
        {
            var go = new GameObject("Btn_" + label, typeof(RectTransform), typeof(Image), typeof(Button), typeof(LayoutElement));
            go.transform.SetParent(_serviceModalButtonsRoot, false);
            go.GetComponent<Image>().color = bgColor;
            go.GetComponent<LayoutElement>().preferredHeight = 36f;
            var btn = go.GetComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());
            var txt = CreateUiText("Label", go.transform, font, 15, TextAnchor.MiddleCenter, Color.white, Vector2.zero, new Vector2(680f, 32f));
            txt.text = label;
        }

        private void UpdateDistrictHud()
        {
            if (_heroActor == null || _districtTitleText == null) return;
            var d = AureaNexoWorldData.ClassifyDistrict(_heroActor.position.x, _heroActor.position.z);
            CurrentDistrict = d;
            _districtTitleText.text = IsCosmicOverviewActive
                ? "ÁUREA-NEXO · VISTA CÓSMICA ESTELAR (360°)"
                : $"ÁUREA-NEXO · {AureaNexoWorldData.GetDistrictDisplayName(d).ToUpperInvariant()}";
        }

        private void ShowToast(string msg, float seconds = 3.2f)
        {
            if (_toastText == null) return;
            _toastText.text = msg;
            _toastText.gameObject.SetActive(true);
            _toastTimer = seconds;
        }

        private void TickToast(float dt)
        {
            if (_toastTimer <= 0f) return;
            _toastTimer -= dt;
            if (_toastTimer <= 0f && _toastText != null)
                _toastText.gameObject.SetActive(false);
        }

        private static GameObject CreateUiPanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color bg)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = bg;
            return go;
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
