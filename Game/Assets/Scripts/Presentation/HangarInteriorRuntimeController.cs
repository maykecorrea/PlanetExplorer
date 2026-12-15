using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.Loading;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Marcador de estação interativa 3D dentro do Hangar 360° (100% compatível com <see cref="InteractableVisualGuard"/>).
    /// </summary>
    public sealed class HangarInteractableStation : MonoBehaviour, IWorldInteractable
    {
        public string SocketId = "";
        public HangarStationKind Kind;
        public float SearchRadiusMeters = 2.5f;
        public float VisualSearchRadiusMeters => Mathf.Max(0.5f, SearchRadiusMeters);
    }

    /// <summary>
    /// Controlador Runtime AAA do Hangar Espacial 360° (<c>Scene_Hangar_360.unity</c>):
    /// - Auto-bootstrap seguro do modelo completo fechado em 360° (<c>Models/Hangar/hangar_360_interior.fbx</c>)
    ///   com todos os materiais PBR URP do manifesto <c>Textures/Hangar/hangar_360_interior_materials.json</c>
    ///   (teto abobadado de rocha + aço, escotilha retrátil central, antepara sul com comporta/mezanino/janela
    ///   de observação, Caça Estelar Leve, Forja Fundida com capela de fundição, Console Âmbar, Mesa Tática Ciano,
    ///   Ponte Rolante, Braços Robóticos, Carrinho de Energia e cabos umbilicais).
    /// - Câmera orbital livre 360° completa (arraste com botão direito / meio, [Q][E], analógico direito,
    ///   zoom com scroll e inclinação vertical para olhar o teto abobadado) com trava anti-clipping dentro
    ///   do casco fechado do Hangar (<see cref="HangarInteriorGridData.ClampCameraInsideEnclosure"/>).
    /// - Herói animado (<see cref="HeroRuntimeSpawnAndLocomotion"/>) + Pet companheiro + locomoção WASD / Clique-para-Andar.
    /// - Estações interativas [F] com visual 3D validado pelo <see cref="InteractableVisualGuard"/> + modal flutuante AAA
    ///   (<see cref="WorldInteractPromptView"/>) abrindo Arsenal/Equipamentos da Nave (<see cref="ShipEquipmentModalView"/>),
    ///   Decolagem ao Espaço 3D e Retorno à Base / Nave-Mãe.
    /// - Trilha sonora oficial do Hangar (<see cref="GameBgmTrack.TerraNovaBase"/> / <c>bgm_ground_hangar_v2.ogg</c>)
    ///   + VFX vivo (luz pulsante da Forja Fundida + partículas de vapor/brasas + poeira sob a claraboia).
    /// </summary>
    public sealed class HangarInteriorRuntimeController : MonoBehaviour
    {
        public static string ReturnSceneName = "PlanetDiscover";

        [Header("Câmera Orbital 360° & Locomoção")]
        public Camera HangarCamera;
        public float HeroMoveSpeed = 3.2f;
        public float OrbitYawDegrees = 180f;   // 180° olha de Sul (+Z) para Norte (-Z): enquadra Caça, Forja, Mesa e Comporta!
        public float OrbitPitchDegrees = 15f;
        public float OrbitDistanceMeters = 7.4f;

        private const float MinOrbitPitch = -28f; // permite olhar livremente para cima no teto abobadado & ponte rolante!
        private const float MaxOrbitPitch = 56f;
        private const float MinOrbitDistance = 3.8f;
        private const float MaxOrbitDistance = 13.5f;
        private const float WalkSpeedMultiplier = 0.55f;
        private const float SprintSpeedMultiplier = 1.42f;
        private const float HeroJumpVelocity = 7.0f;
        private const float HeroJumpGravity = 22.0f;
        private const string ModalGateOwner = "HangarInteriorRuntimeController";
        private const string HangarCursorOwner = "hangar-360-cursor";

        public float EffectiveHeroMoveSpeed => HeroMoveSpeed * (_session != null ? _session.HeroMovementSpeedMultiplier : 1f);
        public bool IsFree360OrbitCamera => true;
        public bool IsInitialized { get; private set; }
        public Transform HeroTransform => _heroActor;
        public GameObject HangarRoomRoot => _roomRoot;
        public string ActiveNearestInteractableId => _nearestSpot != null && _nearestSpot.Def != null ? _nearestSpot.Def.SocketId : "";
        public bool IsShipEquipmentModalOpen => _shipEquipModal != null && _shipEquipModal.IsOpen;

        [Serializable]
        private sealed class HangarMatEntry
        {
            public string name;
            public string materialName;
            public string albedo;
            public string normal;
            public string metallicMap;
            public string emissive;
            public float[] baseColor;
            public float metallic;
            public float smoothness;
            public float alpha;
            public string blendMode;
            public float[] emissionColor;
            public float emissionStrength;
        }

        [Serializable]
        private sealed class HangarMatManifest
        {
            public string roomKey;
            public int materialCount;
            public HangarMatEntry[] items;
        }

        private sealed class RuntimeSpot
        {
            public HangarSocketDefinition Def;
            public Vector3 WorldPos;
            public HangarInteractableStation StationComponent;
            public Action OnInteract;
        }

        private GameSession _session;
        private GameObject _roomRoot;
        private GameObject _lightsAndFxRoot;
        private GameObject _stationsRoot;
        private HeroRuntimeSpawnAndLocomotion.SpawnedHeroRig _heroRig;
        private Transform _heroActor;
        private PetCompanionController _petController;
        private float _currentFloorY;
        private float _heroJumpOffsetY;
        private float _heroJumpVelocityY;

        private readonly List<RuntimeSpot> _spots = new List<RuntimeSpot>();
        private RuntimeSpot _nearestSpot;
        private Action _activePromptClick;

        private bool _hasClickTarget;
        private Vector3 _clickTarget;
        private RuntimeSpot _pendingInteractSpot;

        private bool _orbitDragging;
        private Vector2 _lastPointerPos;

        private Light _forgeGlowLight;
        private float _forgeLightBaseIntensity = 18f;
        private readonly List<Material> _runtimeMaterials = new List<Material>();
        private Texture2D _softParticleTex;

        private UIThemeAndPanelManager _uiTheme;
        private ShipEquipmentModalView _shipEquipModal;
        private Canvas _hudCanvas;
        private Font _hudFont;
        private Text _toastText;
        private float _toastTimer;
        private readonly WorldInteractPromptView _worldPrompt = new WorldInteractPromptView();

        private bool IsAnyModalOpen =>
            IsShipEquipmentModalOpen ||
            (GetComponent<GameplayUiRuntime>() != null && GetComponent<GameplayUiRuntime>().IsBlockingWorld()) ||
            HudShortcutsMenu.IsAnyBlockingInput;

        /// <summary>Entra no Hangar Espacial 360° preservando a sessão ativa e a cena de retorno.</summary>
        public static bool EnterHangar360(GameSession session, string returnScene = "PlanetDiscover")
        {
            if (session != null)
                KharDunSceneRuntimeController.SharedPhase1Session = session;
            ReturnSceneName = string.IsNullOrEmpty(returnScene) ? "PlanetDiscover" : returnScene;

            if (!Application.isPlaying)
                return false;

            if (Application.CanStreamedLevelBeLoaded(HangarInteriorGridData.SceneName))
            {
                if (!MapTransitionLoadingController.TransitionToScene(
                    HangarInteriorGridData.SceneName,
                    HangarInteriorGridData.LoadingMapId,
                    session))
                {
                    SceneManager.LoadScene(HangarInteriorGridData.SceneName, LoadSceneMode.Single);
                }
                return true;
            }
            return false;
        }

        private void OnEnable()
        {
            SplitCharacterModalPanel.OnUnitEquipmentChanged += OnModalUnitEquipmentChanged;
            EquipmentVisualSyncWatcher.Attach(gameObject,
                () => _session != null && _session.PlayerSquad != null && _session.PlayerSquad.Count > 0 ? _session.PlayerSquad[0] : null,
                OnModalUnitEquipmentChanged);
        }

        private void OnDisable()
        {
            SplitCharacterModalPanel.OnUnitEquipmentChanged -= OnModalUnitEquipmentChanged;
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            GameCursorTheme.SetUiPointerRequired(HangarCursorOwner, false);
            if (Application.isPlaying)
                GameCursorTheme.SetSoftwareCursorDesired(false);
        }

        private void OnDestroy()
        {
            UIInputBlocker.SetModalOpen(ModalGateOwner, false);
            _worldPrompt.Dispose();
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] == null) continue;
                if (Application.isPlaying) Destroy(_runtimeMaterials[i]);
                else DestroyImmediate(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();
            if (_softParticleTex != null)
            {
                if (Application.isPlaying) Destroy(_softParticleTex);
                else DestroyImmediate(_softParticleTex);
                _softParticleTex = null;
            }
        }

        private void OnModalUnitEquipmentChanged(CombatUnitState unit)
        {
            if (unit == null || _session == null || _session.PlayerSquad == null || _session.PlayerSquad.Count == 0)
                return;
            var leader = _session.PlayerSquad[0];
            if (!ReferenceEquals(leader, unit) && !string.Equals(leader?.UnitId, unit.UnitId, StringComparison.OrdinalIgnoreCase))
                return;
            if (_heroActor != null)
                HeroRuntimeSpawnAndLocomotion.SyncModularAvatarEquipment(_heroActor.gameObject, leader, _session.Avatar);
            _heroRig?.WeaponController?.ApplyLoadoutForUnit(leader, _heroRig.ProfileId, _session.WeaponEnchants);
            if (_heroActor != null && _heroRig != null && _heroJumpOffsetY <= 0.02f)
            {
                _heroRig.FootOffsetY = HeroRuntimeSpawnAndLocomotion.RefineFootOffsetForCurrentPose(
                    _heroActor, _heroRig.AnimatorController, _heroRig.FootOffsetY, _currentFloorY, 0f);
            }
        }

        private void Start()
        {
            if (LoadingPreloadDirector.SuppressSceneInitialization) { enabled = false; return; }
            InitializeHangarRuntime(KharDunSceneRuntimeController.SharedPhase1Session, createHud: true);
        }

        /// <summary>Inicialização determinística do Hangar 360° (runtime real + EditMode tests).</summary>
        public void InitializeHangarRuntime(GameSession session = null, bool createHud = true)
        {
            if (IsInitialized) return;
            IsInitialized = true;
            Time.timeScale = 1f;

            _session = session ?? KharDunSceneRuntimeController.SharedPhase1Session ?? new GameSession();
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            if (LocalAccountDatabaseService.ActiveLoggedInAccount != null)
                _session.ActiveAccountId = LocalAccountDatabaseService.ActiveLoggedInAccount.AccountId;
            GameInputBindings.LoadForAccount(_session.ActiveAccountId);

            EnsureCamera();
            if (createHud)
                UguiEventSystemBootstrap.Ensure();

            EnsureHangar360ModelBootstrapped();
            EnsureLightsAndAtmosphereVfx();
            BuildInteractableStations();
            EnsureAnimatedHeroActor();

            if (createHud)
            {
                EnsureUiAndModals();
                GameplayUiRuntime.Ensure(gameObject, _session);
                BuildMinimalHangarHud();
            }

            HD2DEnvironmentController.HarmonizeActiveSceneVolumes(false);
            OrbitYawDegrees = 180f;
            OrbitPitchDegrees = 15f;
            OrbitDistanceMeters = 7.4f;
            UpdateOrbit360Camera(0f, instant: true);

            if (Application.isPlaying)
            {
                GameCursorTheme.SetSoftwareCursorDesired(true);
                CelestialManaCursorOverlay.Ensure();

                var bgm = GameAudioManager.EnsureGlobal();
                GameAudioManager.EnsureAudioListener(HangarCamera);
                bgm?.SetBgmSuspended(false);
                bgm?.PlayBgm(GameBgmTrack.TerraNovaBase);
                if (bgm != null)
                {
                    var radio = BgmMusicPlayerOverlay.Ensure(bgm);
                    radio?.SetDiscreetModalMode(false);
                    radio?.SetExternalSuppressed(false);
                }

                InteractableVisualGuard.VerifyRuntimeScene(gameObject.scene, "HangarInteriorRuntimeController.Start");
                ShowToast(LocalizationCatalog.T(
                    "Hangar Espacial 360° — segure o Botão Direito ou use [Q]/[E] para girar a câmera 360° e inspecionar o teto.",
                    "360° Space Hangar — hold Right-Click or press [Q]/[E] to orbit 360° and inspect the vaulted ceiling."));
            }
        }

        // =========================================================================
        // 1. BOOTSTRAP DO MODELO 3D 360° + MATERIAIS PBR URP
        // =========================================================================
        private void EnsureCamera()
        {
            if (HangarCamera == null) HangarCamera = Camera.main;
            if (HangarCamera == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                HangarCamera = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
                var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
                urpCam.renderPostProcessing = true;
            }
            HangarCamera.clearFlags = CameraClearFlags.SolidColor;
            HangarCamera.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
            HangarCamera.fieldOfView = 52f;
            HangarCamera.nearClipPlane = 0.08f;
            HangarCamera.farClipPlane = 120f;
        }

        private void EnsureHangar360ModelBootstrapped()
        {
            _roomRoot = GameObject.Find("hangar_360_interior_Room3D");
            if (_roomRoot == null)
            {
                var prefab = Resources.Load<GameObject>(HangarInteriorGridData.ModelResourcePath);
                if (prefab != null)
                {
                    _roomRoot = Instantiate(prefab, Vector3.zero, Quaternion.identity);
                    _roomRoot.name = "hangar_360_interior_Room3D";
                }
                else
                {
                    Debug.LogWarning($"[HangarInteriorRuntimeController] Modelo 3D não encontrado em Resources/{HangarInteriorGridData.ModelResourcePath}");
                    _roomRoot = new GameObject("hangar_360_interior_Room3D");
                }
            }

            ApplyHangarPbrMaterialsFromManifest(_roomRoot);

            foreach (var mf in _roomRoot.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                {
                    var mc = mf.gameObject.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                }
            }
        }

        private void ApplyHangarPbrMaterialsFromManifest(GameObject roomRoot)
        {
            if (roomRoot == null) return;
            var manifestAsset = Resources.Load<TextAsset>(HangarInteriorGridData.MaterialsManifestResourcePath);
            if (manifestAsset == null || string.IsNullOrEmpty(manifestAsset.text))
                return;

            var doc = JsonUtility.FromJson<HangarMatManifest>(manifestAsset.text);
            if (doc?.items == null || doc.items.Length == 0)
                return;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var matMap = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);

            foreach (var e in doc.items)
            {
                string key = !string.IsNullOrEmpty(e.materialName) ? e.materialName : e.name;
                if (string.IsNullOrEmpty(key)) continue;

                var mat = new Material(urpLit) { name = key, enableInstancing = true };
                _runtimeMaterials.Add(mat);

                float alpha = e.alpha > 0.001f ? Mathf.Clamp01(e.alpha) : 1f;
                Texture2D alb = !string.IsNullOrEmpty(e.albedo) ? Resources.Load<Texture2D>(e.albedo) : null;
                Texture2D nrm = !string.IsNullOrEmpty(e.normal) ? Resources.Load<Texture2D>(e.normal) : null;
                Texture2D met = !string.IsNullOrEmpty(e.metallicMap) ? Resources.Load<Texture2D>(e.metallicMap) : null;
                Texture2D emi = !string.IsNullOrEmpty(e.emissive) ? Resources.Load<Texture2D>(e.emissive) : null;

                Color baseCol = (e.baseColor != null && e.baseColor.Length >= 3)
                    ? new Color(e.baseColor[0], e.baseColor[1], e.baseColor[2], alpha)
                    : new Color(0.55f, 0.58f, 0.62f, alpha);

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
                    if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 0.90f);
                }

                if (met != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", met);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness > 0.05f ? e.smoothness : 0.65f));
                }
                else
                {
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(e.metallic));
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness));
                }

                if (emi != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emi);
                    float emiScale = Mathf.Clamp(e.emissionStrength > 0.05f ? e.emissionStrength * 0.55f : 1.15f, 0.55f, 2.8f);
                    mat.SetColor("_EmissionColor", Color.white * emiScale);
                }
                else if (e.emissionStrength > 0.01f && e.emissionColor != null && e.emissionColor.Length >= 3 && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    float emiScale = Mathf.Clamp(e.emissionStrength * 0.48f, 0.40f, 2.6f);
                    mat.SetColor("_EmissionColor", new Color(e.emissionColor[0], e.emissionColor[1], e.emissionColor[2]) * emiScale);
                }

                matMap[key] = mat;
            }

            foreach (var r in roomRoot.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string clean = shared[i].name.Replace(" (Instance)", "").Trim();
                    int dot = clean.IndexOf('.');
                    string baseClean = dot > 0 ? clean.Substring(0, dot) : clean;
                    if ((matMap.TryGetValue(clean, out var m) || matMap.TryGetValue(baseClean, out m)) && m != null)
                    {
                        shared[i] = m;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
                r.shadowCastingMode = ShadowCastingMode.On;
                r.receiveShadows = true;
            }
        }

        // =========================================================================
        // 2. ILUMINAÇÃO ATMOSFÉRICA + VFX VIVO (FORJA FUNDIDA & CLARABOIA)
        // =========================================================================
        private void EnsureLightsAndAtmosphereVfx()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.23f, 0.28f);
            RenderSettings.fog = false;

            _lightsAndFxRoot = GameObject.Find("Hangar360_LightsAndVfx");
            if (_lightsAndFxRoot != null) return;
            _lightsAndFxRoot = new GameObject("Hangar360_LightsAndVfx");

            // Rebote suave superior da claraboia central (sem estourar o ambiente subterrâneo)
            var dirGo = new GameObject("Hangar_SkylightBounceDir");
            dirGo.transform.SetParent(_lightsAndFxRoot.transform, false);
            dirGo.transform.rotation = Quaternion.Euler(74f, -18f, 0f);
            var dl = dirGo.AddComponent<Light>();
            dl.type = LightType.Directional;
            dl.color = new Color(0.80f, 0.90f, 1.00f);
            dl.intensity = 0.42f;
            dl.shadows = LightShadows.Soft;

            // Luzes pontuais calibradas com o rig Cycles (Unity = (-Xb, +Zb, -Yb))
            AddPointLight("L_SkylightCenter",  new Vector3( 0.0f, 10.6f,  0.5f), new Color(0.76f, 0.88f, 1.00f), 16.0f, 26f);
            AddPointLight("L_SkylightNorth",   new Vector3(-0.5f,  9.6f, -8.5f), new Color(0.78f, 0.88f, 1.00f), 12.0f, 24f);
            AddPointLight("L_SkylightSouth",   new Vector3( 0.0f,  9.4f,  9.5f), new Color(0.78f, 0.88f, 1.00f), 13.0f, 24f);
            _forgeGlowLight = AddPointLight("L_ForgeMoltenGlow", new Vector3(8.5f, 2.8f, -0.8f), new Color(1.00f, 0.48f, 0.12f), 18.0f, 18f);
            _forgeLightBaseIntensity = 18.0f;
            AddPointLight("L_ForgeUpperFill",  new Vector3( 8.2f,  6.2f, -0.8f), new Color(1.00f, 0.56f, 0.20f),  9.0f, 16f);
            AddPointLight("L_TacticalCyan",    new Vector3(-6.8f,  2.8f,  1.5f), new Color(0.18f, 0.82f, 1.00f),  9.0f, 14f);
            AddPointLight("L_SouthAirlock",    new Vector3( 0.0f,  3.2f, 12.6f), new Color(0.52f, 0.88f, 1.00f), 10.0f, 15f);
            AddPointLight("L_SouthMezzanine",  new Vector3( 0.0f,  6.8f, 12.8f), new Color(0.70f, 0.86f, 1.00f),  9.5f, 16f);
            AddPointLight("L_NorthBlastDoor",  new Vector3(-1.8f,  5.5f,-13.0f), new Color(0.95f, 0.82f, 0.62f), 11.0f, 18f);

            BuildForgeSteamAndEmbersParticles();
        }

        private Light AddPointLight(string lightName, Vector3 pos, Color col, float intensity, float range)
        {
            var go = new GameObject(lightName);
            go.transform.SetParent(_lightsAndFxRoot.transform, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = col;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            return l;
        }

        private void BuildForgeSteamAndEmbersParticles()
        {
            // Gera textura procedural macia de círculo radial para vapor & faíscas
            const int N = 64;
            _softParticleTex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[N * N];
            float half = (N - 1) * 0.5f;
            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float d = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    byte a = (byte)Mathf.RoundToInt(d * d * 255f);
                    px[y * N + x] = new Color32(255, 255, 255, a);
                }
            }
            _softParticleTex.SetPixels32(px);
            _softParticleTex.Apply(false, true);

            Shader partShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                             ?? Shader.Find("Particles/Standard Unlit")
                             ?? Shader.Find("Sprites/Default");

            // 1. Vapor quente subindo suavemente do cadinho da Forja (8.94, 1.15, -0.88)
            var steamGo = new GameObject("VFX_ForgeRisingSteam");
            steamGo.transform.SetParent(_lightsAndFxRoot.transform, false);
            steamGo.transform.position = new Vector3(8.94f, 1.15f, -0.88f);
            var steamPs = steamGo.AddComponent<ParticleSystem>();
            var sm = steamPs.main;
            sm.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            sm.startSpeed = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
            sm.startSize = new ParticleSystem.MinMaxCurve(0.85f, 1.75f);
            sm.startColor = new Color(1.00f, 0.78f, 0.55f, 0.22f);
            sm.maxParticles = 48;
            var se = steamPs.emission;
            se.rateOverTime = 11f;
            var ss = steamPs.shape;
            ss.shapeType = ParticleSystemShapeType.Circle;
            ss.radius = 0.85f;
            ss.rotation = new Vector3(-90f, 0f, 0f);
            var sr = steamGo.GetComponent<ParticleSystemRenderer>();
            if (partShader != null)
            {
                var steamMat = new Material(partShader) { name = "Hangar_ForgeSteam_Mat" };
                steamMat.mainTexture = _softParticleTex;
                if (steamMat.HasProperty("_BaseMap")) steamMat.SetTexture("_BaseMap", _softParticleTex);
                if (steamMat.HasProperty("_Surface")) steamMat.SetFloat("_Surface", 1f);
                _runtimeMaterials.Add(steamMat);
                sr.sharedMaterial = steamMat;
            }

            // 2. Faíscas incandescentes da Forja Espacial
            var sparkGo = new GameObject("VFX_ForgeEmberSparks");
            sparkGo.transform.SetParent(_lightsAndFxRoot.transform, false);
            sparkGo.transform.position = new Vector3(8.94f, 1.10f, -0.88f);
            var sparkPs = sparkGo.AddComponent<ParticleSystem>();
            var pm = sparkPs.main;
            pm.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.8f);
            pm.startSpeed = new ParticleSystem.MinMaxCurve(1.4f, 3.2f);
            pm.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            pm.startColor = new Color(1.00f, 0.62f, 0.14f, 0.95f);
            pm.maxParticles = 70;
            var pe = sparkPs.emission;
            pe.rateOverTime = 24f;
            var psShape = sparkPs.shape;
            psShape.shapeType = ParticleSystemShapeType.Cone;
            psShape.angle = 26f;
            psShape.radius = 0.65f;
            psShape.rotation = new Vector3(-90f, 0f, 0f);
            var pr = sparkGo.GetComponent<ParticleSystemRenderer>();
            if (partShader != null)
            {
                var sparkMat = new Material(partShader) { name = "Hangar_ForgeSparks_Mat" };
                sparkMat.mainTexture = _softParticleTex;
                if (sparkMat.HasProperty("_BaseMap")) sparkMat.SetTexture("_BaseMap", _softParticleTex);
                if (sparkMat.HasProperty("_Surface")) sparkMat.SetFloat("_Surface", 1f);
                _runtimeMaterials.Add(sparkMat);
                pr.sharedMaterial = sparkMat;
            }
        }

        // =========================================================================
        // 3. ESTAÇÕES INTERATIVAS [F] (100% COMPATÍVEIS COM INTERACTABLE VISUAL GUARD)
        // =========================================================================
        private void BuildInteractableStations()
        {
            _spots.Clear();
            _stationsRoot = GameObject.Find("Hangar360_InteractableStations") ?? new GameObject("Hangar360_InteractableStations");

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var beaconMat = new Material(urpLit) { name = "Hangar_StationBeacon_Mat" };
            beaconMat.color = new Color(0.18f, 0.88f, 1.00f, 1f);
            if (beaconMat.HasProperty("_BaseColor")) beaconMat.SetColor("_BaseColor", new Color(0.18f, 0.88f, 1.00f, 1f));
            if (beaconMat.HasProperty("_EmissionColor"))
            {
                beaconMat.EnableKeyword("_EMISSION");
                beaconMat.SetColor("_EmissionColor", new Color(0.22f, 0.92f, 1.00f) * 1.4f);
            }
            _runtimeMaterials.Add(beaconMat);

            foreach (var def in HangarInteriorGridData.GetAllSockets())
            {
                if (def.Kind == HangarStationKind.Spawn) continue;

                Vector3 worldPos = ResolveAnchorOrDefaultPos(def);
                var stationGo = new GameObject(def.SocketId);
                stationGo.transform.SetParent(_stationsRoot.transform, false);
                stationGo.transform.position = worldPos;
                stationGo.transform.rotation = Quaternion.Euler(0f, def.YawDegrees, 0f);

                var comp = stationGo.AddComponent<HangarInteractableStation>();
                comp.SocketId = def.SocketId;
                comp.Kind = def.Kind;
                comp.SearchRadiusMeters = def.VisualSearchRadiusMeters;

                // Plinto holográfico sutil (0,22 m altura) garantindo visual 3D próprio além do prop principal
                var beacon = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                beacon.name = $"{def.SocketId}_BeaconVisual";
                beacon.transform.SetParent(stationGo.transform, false);
                beacon.transform.localPosition = new Vector3(0f, 0.11f, 0f);
                beacon.transform.localScale = new Vector3(0.42f, 0.11f, 0.42f);
                var bc = beacon.GetComponent<Collider>();
                if (bc != null)
                {
                    if (Application.isPlaying) Destroy(bc);
                    else DestroyImmediate(bc);
                }
                beacon.GetComponent<Renderer>().sharedMaterial = beaconMat;

                HangarStationKind capturedKind = def.Kind;
                _spots.Add(new RuntimeSpot
                {
                    Def = def,
                    WorldPos = worldPos,
                    StationComponent = comp,
                    OnInteract = () => ExecuteStationInteraction(capturedKind)
                });
            }
        }

        private Vector3 ResolveAnchorOrDefaultPos(HangarSocketDefinition def)
        {
            if (_roomRoot != null && !string.IsNullOrEmpty(def.AnchorName))
            {
                foreach (Transform t in _roomRoot.GetComponentsInChildren<Transform>(true))
                {
                    if (string.Equals(t.name, def.AnchorName, StringComparison.OrdinalIgnoreCase))
                        return t.position;
                }
            }
            return new Vector3(def.X, def.Y, def.Z);
        }

        private void ExecuteStationInteraction(HangarStationKind kind)
        {
            _hasClickTarget = false;
            _pendingInteractSpot = null;

            switch (kind)
            {
                case HangarStationKind.TacticalDesk:
                    OpenShipEquipmentModal(startOnArsenalTab: false);
                    break;

                case HangarStationKind.ShipForge:
                    OpenShipEquipmentModal(startOnArsenalTab: true);
                    break;

                case HangarStationKind.Starfighter:
                case HangarStationKind.BlastDoor:
                    LaunchSpaceFlight3DFromHangar();
                    break;

                case HangarStationKind.ExitAirlock:
                    ExitHangarToReturnScene();
                    break;
            }
        }

        public void OpenShipEquipmentModal(bool startOnArsenalTab)
        {
            if (_session == null) return;
            EnsureUiAndModals();
            if (_shipEquipModal == null) return;
            _shipEquipModal.Open(_session, allowArsenalCatalog: true, startOnArsenalTab: startOnArsenalTab);
            if (_shipEquipModal.IsOpen)
            {
                _worldPrompt.Hide(1f);
                UIInputBlocker.SetModalOpen(ModalGateOwner, true);
                GameCursorTheme.SetUiPointerRequired(HangarCursorOwner, true);
            }
        }

        public void CloseShipEquipmentModal()
        {
            _shipEquipModal?.Hide();
            bool any = IsAnyModalOpen;
            UIInputBlocker.SetModalOpen(ModalGateOwner, any);
            GameCursorTheme.SetUiPointerRequired(HangarCursorOwner, any);
        }

        public void LaunchSpaceFlight3DFromHangar()
        {
            if (_session == null) return;
            var res = _session.LaunchIntoSpaceFlight3D();
            if (!res.Ok)
            {
                ShowToast(res.Message);
                return;
            }
            KharDunSceneRuntimeController.SharedPhase1Session = _session;
            GameBootstrapController.PendingCrossScenePlanetResume = true;
            GameBootstrapController.PendingCrossSceneSpaceFlightLaunch = true;
            ShowToast(res.Message);
            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded("PlanetDiscover"))
            {
                if (!MapTransitionLoadingController.TransitionToScene("PlanetDiscover", "cosmic_universe_map", _session))
                    SceneManager.LoadScene("PlanetDiscover", LoadSceneMode.Single);
            }
        }

        public void ExitHangarToReturnScene()
        {
            if (_session != null)
                KharDunSceneRuntimeController.SharedPhase1Session = _session;

            string target = string.IsNullOrEmpty(ReturnSceneName) ? "PlanetDiscover" : ReturnSceneName;
            if (string.Equals(target, "PlanetDiscover", StringComparison.OrdinalIgnoreCase))
                GameBootstrapController.PendingCrossScenePlanetResume = true;

            if (Application.isPlaying && Application.CanStreamedLevelBeLoaded(target))
            {
                string mapId = string.Equals(target, "Scene_MotherShip_Base", StringComparison.OrdinalIgnoreCase)
                    ? "mothership_hub"
                    : "planet_terra_verde";
                if (!MapTransitionLoadingController.TransitionToScene(target, mapId, _session))
                    SceneManager.LoadScene(target, LoadSceneMode.Single);
            }
        }

        // =========================================================================
        // 4. HERÓI ANIMADO + PET COMPANHEIRO
        // =========================================================================
        private void EnsureAnimatedHeroActor()
        {
            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                return;
            }

            var spawnDef = HangarInteriorGridData.GetAllSockets().Find(s => s.Kind == HangarStationKind.Spawn);
            Vector3 spawnPos = spawnDef != null ? ResolveAnchorOrDefaultPos(spawnDef) : new Vector3(0f, 0f, 11.80f);
            float floorY = HangarInteriorGridData.ResolveFloorY(spawnPos.x, spawnPos.z);
            spawnPos.y = floorY;

            _heroRig = HeroRuntimeSpawnAndLocomotion.SpawnOrReplaceRuntimeHero(
                existingPlaceholder: GameObject.Find("Hangar360_HeroActor"),
                fallbackSpawnPos: spawnPos,
                fallbackYawDegrees: 180f,
                session: _session,
                parent: null,
                combatStance: false,
                equipWeapon: true);

            if (_heroRig != null && _heroRig.Transform != null)
            {
                _heroActor = _heroRig.Transform;
                _heroActor.name = "Hangar360_HeroActor";
                _currentFloorY = floorY;
                _heroActor.position = new Vector3(spawnPos.x, floorY + _heroRig.FootOffsetY, spawnPos.z);
                _heroActor.rotation = Quaternion.Euler(0f, 180f, 0f);
            }

            EnsurePetController();
            UpdatePetCompanion(0f);
        }

        private void EnsurePetController()
        {
            if (_petController != null) return;
            _petController = GetComponent<PetCompanionController>() ?? gameObject.AddComponent<PetCompanionController>();
            _petController.EnsureRoot(transform);
            _petController.WalkableConstraint = pos => HangarInteriorGridData.IsPointWalkable(pos.x, pos.z, out _, 0.34f);
        }

        private void UpdatePetCompanion(float dt)
        {
            if (_session == null || _heroActor == null) return;
            EnsurePetController();
            _petController.UpdateLiveForActor(_session, _heroActor, pos => HangarInteriorGridData.ResolveFloorY(pos.x, pos.z), dt, visible: true, isNight: false);
        }

        // =========================================================================
        // 5. UI MINIMALISTA + MODAIS
        // =========================================================================
        private void EnsureUiAndModals()
        {
            if (_uiTheme == null)
            {
                _uiTheme = GetComponent<UIThemeAndPanelManager>() ?? FindFirstObjectByType<UIThemeAndPanelManager>();
                if (_uiTheme == null)
                    _uiTheme = gameObject.AddComponent<UIThemeAndPanelManager>();
                _uiTheme.EnsureInitialized();
            }

            if (_shipEquipModal == null)
            {
                _shipEquipModal = GetComponent<ShipEquipmentModalView>() ?? gameObject.AddComponent<ShipEquipmentModalView>();
                _shipEquipModal.Initialize(_uiTheme, CloseShipEquipmentModal, onLoadoutChanged: () =>
                {
                    ShowToast(LocalizationCatalog.T("Configuração da nave atualizada no Hangar.", "Ship loadout updated in Hangar."));
                });
            }
        }

        private void BuildMinimalHangarHud()
        {
            if (_hudCanvas != null) return;
            _hudFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("Hangar360_HudCanvas");
            canvasGo.transform.SetParent(transform, false);
            _hudCanvas = canvasGo.AddComponent<Canvas>();
            _hudCanvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _hudCanvas.sortingOrder = 120;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Faixa discreta no topo indicando o Hangar 360° e controles de órbita
            var bannerGo = new GameObject("HangarBanner");
            bannerGo.transform.SetParent(canvasGo.transform, false);
            var brt = bannerGo.AddComponent<RectTransform>();
            brt.anchorMin = new Vector2(0.5f, 1f);
            brt.anchorMax = new Vector2(0.5f, 1f);
            brt.pivot = new Vector2(0.5f, 1f);
            brt.anchoredPosition = new Vector2(0f, -14f);
            brt.sizeDelta = new Vector2(720f, 38f);
            var bImg = bannerGo.AddComponent<Image>();
            bImg.color = new Color(0.03f, 0.06f, 0.11f, 0.78f);
            bImg.raycastTarget = false;

            var txtGo = new GameObject("BannerLabel");
            txtGo.transform.SetParent(bannerGo.transform, false);
            var trt = txtGo.AddComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = Vector2.zero;
            trt.offsetMax = Vector2.zero;
            var bTxt = txtGo.AddComponent<Text>();
            bTxt.font = _hudFont;
            bTxt.fontSize = 15;
            bTxt.alignment = TextAnchor.MiddleCenter;
            bTxt.color = new Color(0.72f, 0.94f, 1.00f, 0.96f);
            bTxt.raycastTarget = false;
            bTxt.text = LocalizationCatalog.T(
                "HANGAR ESPACIAL 360°  ·  [Botão Direito / Q·E] Girar 360°  ·  [F] Interagir  ·  Comporta Sul: Sair",
                "360° SPACE HANGAR  ·  [Right-Drag / Q·E] Orbit 360°  ·  [F] Interact  ·  South Airlock: Exit");

            // Toast inferior discreto
            var toastGo = new GameObject("HangarToast");
            toastGo.transform.SetParent(canvasGo.transform, false);
            var tsrt = toastGo.AddComponent<RectTransform>();
            tsrt.anchorMin = new Vector2(0.5f, 0f);
            tsrt.anchorMax = new Vector2(0.5f, 0f);
            tsrt.pivot = new Vector2(0.5f, 0f);
            tsrt.anchoredPosition = new Vector2(0f, 28f);
            tsrt.sizeDelta = new Vector2(960f, 34f);
            _toastText = toastGo.AddComponent<Text>();
            _toastText.font = _hudFont;
            _toastText.fontSize = 16;
            _toastText.alignment = TextAnchor.MiddleCenter;
            _toastText.color = new Color(0.96f, 0.88f, 0.56f, 1f);
            _toastText.raycastTarget = false;

            _worldPrompt.Ensure(_hudCanvas.transform, _hudFont, () => _activePromptClick?.Invoke());
        }

        public void ShowToast(string message, float seconds = 4.5f)
        {
            if (_toastText != null)
                _toastText.text = message ?? "";
            _toastTimer = seconds;
        }

        // =========================================================================
        // 6. LOOP PRINCIPAL — ÓRBITA 360°, LOCOMOÇÃO, INTERAÇÃO E FORJA VIVA
        // =========================================================================
        private void Update()
        {
            if (!IsInitialized) return;
            float dt = Time.deltaTime;
            DesktopInputRouter.PollActiveDeviceAndRumble();

            // Flicker orgânico da luz da Forja Fundida
            if (_forgeGlowLight != null)
            {
                float pulse = Mathf.Sin(Time.time * 5.2f) * 0.65f + Mathf.Sin(Time.time * 11.7f) * 0.35f;
                _forgeGlowLight.intensity = _forgeLightBaseIntensity + pulse * 2.1f;
            }

            if (_toastTimer > 0f)
            {
                _toastTimer -= dt;
                if (_toastTimer <= 0f && _toastText != null)
                    _toastText.text = "";
            }

            if (IsShipEquipmentModalOpen)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                if (DesktopInputRouter.WasCloseModalPressed())
                    CloseShipEquipmentModal();
                return;
            }

            if (IsAnyModalOpen)
            {
                _worldPrompt.Hide(Time.unscaledDeltaTime);
                HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                    _heroRig?.AnimatorController, Vector3.zero, _currentFloorY, dt, false, HeroMoveSpeed);
                return;
            }

            PollOrbit360CameraInput(dt);
            StepHeroLocomotion(dt);
            UpdatePetCompanion(dt);
            UpdateOrbit360Camera(dt, instant: false);
            UpdateNearestStationAndPrompt();
        }

        private void PollOrbit360CameraInput(float dt)
        {
            var mouse = Mouse.current;
            var kb = Keyboard.current;

            if (mouse != null && !UIInputBlocker.IsPointerOverUi())
            {
                bool dragBtn = mouse.rightButton.isPressed || mouse.middleButton.isPressed;
                Vector2 curPos = mouse.position.ReadValue();
                if (dragBtn)
                {
                    if (!_orbitDragging)
                    {
                        _orbitDragging = true;
                        _lastPointerPos = curPos;
                    }
                    else
                    {
                        Vector2 delta = curPos - _lastPointerPos;
                        _lastPointerPos = curPos;
                        OrbitYawDegrees = (OrbitYawDegrees + delta.x * 0.28f) % 360f;
                        OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - delta.y * 0.22f, MinOrbitPitch, MaxOrbitPitch);
                    }
                }
                else
                {
                    _orbitDragging = false;
                }

                float scroll = mouse.scroll.ReadValue().y;
                if (Mathf.Abs(scroll) > 0.01f)
                    OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters - scroll * 0.008f, MinOrbitDistance, MaxOrbitDistance);
            }
            else
            {
                _orbitDragging = false;
            }

            if (!UIInputBlocker.AreGameplayKeysBlocked && kb != null)
            {
                if (kb.qKey.isPressed) OrbitYawDegrees = (OrbitYawDegrees - 105f * dt) % 360f;
                if (kb.eKey.isPressed) OrbitYawDegrees = (OrbitYawDegrees + 105f * dt) % 360f;
            }

            Vector2 rs = DesktopInputRouter.GetRightStickVector();
            if (rs.sqrMagnitude > 0.01f)
            {
                OrbitYawDegrees = (OrbitYawDegrees + rs.x * 135f * dt) % 360f;
                OrbitPitchDegrees = Mathf.Clamp(OrbitPitchDegrees - rs.y * 85f * dt, MinOrbitPitch, MaxOrbitPitch);
            }

            float zoomDelta = DesktopInputRouter.GetCameraZoomDelta(dt);
            if (Mathf.Abs(zoomDelta) > 0.001f)
                OrbitDistanceMeters = Mathf.Clamp(OrbitDistanceMeters + zoomDelta * 4.5f, MinOrbitDistance, MaxOrbitDistance);
        }

        private void StepHeroLocomotion(float dt)
        {
            if (_heroActor == null || HangarCamera == null) return;

            Vector2 move = UIInputBlocker.AreGameplayKeysBlocked ? Vector2.zero : DesktopInputRouter.GetMoveVector();
            bool sprint = DesktopInputRouter.IsSprintHeld();
            bool walk = Keyboard.current != null && (Keyboard.current.leftAltKey.isPressed || Keyboard.current.rightAltKey.isPressed);

            // Clique esquerdo para andar até o ponto ou estação
            if (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame && !UIInputBlocker.IsPointerOverUi())
            {
                Ray ray = HangarCamera.ScreenPointToRay(Mouse.current.position.ReadValue());
                if (Physics.Raycast(ray, out RaycastHit hit, 90f))
                {
                    RuntimeSpot picked = FindSpotNearPoint(hit.point, 2.4f);
                    if (HangarInteriorGridData.ResolveNearestWalkable(hit.point.x, hit.point.z, out float rx, out float rz, out float ry))
                    {
                        _hasClickTarget = true;
                        _clickTarget = new Vector3(rx, ry, rz);
                        _pendingInteractSpot = picked;
                    }
                }
            }

            Vector3 worldDir = Vector3.zero;
            float maxStep = float.MaxValue;

            if (move.sqrMagnitude > 0.005f)
            {
                _hasClickTarget = false;
                _pendingInteractSpot = null;
                Vector3 fwd = HangarCamera.transform.forward;
                fwd.y = 0f;
                if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.back;
                fwd.Normalize();
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                worldDir = (fwd * move.y + right * move.x).normalized;
            }
            else if (_hasClickTarget)
            {
                Vector3 toTarget = _clickTarget - _heroActor.position;
                toTarget.y = 0f;
                float dist = toTarget.magnitude;
                if (_pendingInteractSpot != null)
                {
                    float dSpot = Vector2.Distance(
                        new Vector2(_heroActor.position.x, _heroActor.position.z),
                        new Vector2(_pendingInteractSpot.WorldPos.x, _pendingInteractSpot.WorldPos.z));
                    if (dSpot <= _pendingInteractSpot.Def.InteractionRadiusMeters)
                    {
                        var sp = _pendingInteractSpot;
                        _hasClickTarget = false;
                        _pendingInteractSpot = null;
                        sp.OnInteract?.Invoke();
                        return;
                    }
                }
                if (dist <= 0.32f)
                {
                    _hasClickTarget = false;
                    _pendingInteractSpot = null;
                }
                else
                {
                    worldDir = toTarget / dist;
                    maxStep = dist;
                }
            }

            float footOffset = _heroRig != null ? _heroRig.FootOffsetY : 0f;
            Vector3 actualVelocity = Vector3.zero;

            if (worldDir.sqrMagnitude > 0.001f)
            {
                float mult = sprint ? SprintSpeedMultiplier : (walk ? WalkSpeedMultiplier : 1f);
                float step = Mathf.Min(EffectiveHeroMoveSpeed * mult * dt, maxStep);
                float targetX = _heroActor.position.x + worldDir.x * step;
                float targetZ = _heroActor.position.z + worldDir.z * step;

                if (HangarInteriorGridData.TryMoveWithSlide(
                        _heroActor.position.x, _heroActor.position.z, targetX, targetZ,
                        out float nx, out float nz, out float fy))
                {
                    Vector3 delta = new Vector3(nx - _heroActor.position.x, 0f, nz - _heroActor.position.z);
                    if (dt > 0.0001f) actualVelocity = delta / dt;
                    _currentFloorY = Mathf.Lerp(_currentFloorY, fy, Mathf.Clamp01(dt * 18f));
                    _heroActor.position = new Vector3(nx, _currentFloorY + _heroJumpOffsetY + footOffset, nz);

                    Vector3 look = delta.sqrMagnitude > 0.0001f ? delta.normalized : worldDir;
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(look, Vector3.up), Mathf.Clamp01(dt * 15f));
                }
            }

            // Pulo com Espaço
            if (!UIInputBlocker.AreGameplayKeysBlocked && _heroJumpOffsetY <= 0.02f && _heroJumpVelocityY <= 0f && DesktopInputRouter.WasJumpPressed())
            {
                _heroJumpVelocityY = HeroJumpVelocity;
                _heroRig?.AnimatorController?.TriggerJump(actualVelocity.magnitude > 1.5f);
            }
            if (_heroJumpOffsetY > 0f || _heroJumpVelocityY > 0f)
            {
                _heroJumpOffsetY += _heroJumpVelocityY * dt;
                _heroJumpVelocityY -= HeroJumpGravity * dt;
                if (_heroJumpOffsetY <= 0f) { _heroJumpOffsetY = 0f; _heroJumpVelocityY = 0f; }
                _heroActor.position = new Vector3(_heroActor.position.x, _currentFloorY + _heroJumpOffsetY + footOffset, _heroActor.position.z);
            }

            HeroRuntimeSpawnAndLocomotion.DriveExplorationAnimation(
                _heroRig?.AnimatorController,
                actualVelocity,
                _currentFloorY,
                dt,
                sprint,
                EffectiveHeroMoveSpeed);
        }

        /// <summary>Posiciona a câmera orbital livre 360° garantindo 0% de clipping contra paredes ou teto abobadado.</summary>
        public void UpdateOrbit360Camera(float dt, bool instant)
        {
            if (HangarCamera == null) return;
            Vector3 pivot = _heroActor != null
                ? new Vector3(_heroActor.position.x, _currentFloorY + 1.55f, _heroActor.position.z)
                : new Vector3(0f, 1.55f, 11.80f);

            Quaternion rot = Quaternion.Euler(OrbitPitchDegrees, OrbitYawDegrees, 0f);
            Vector3 desiredOffset = rot * new Vector3(0f, 0f, -OrbitDistanceMeters);
            Vector3 desiredPos = pivot + desiredOffset;

            HangarInteriorGridData.ClampCameraInsideEnclosure(
                desiredPos.x, desiredPos.y, desiredPos.z,
                out float cx, out float cy, out float cz,
                wallMargin: 0.72f);
            Vector3 clampedPos = new Vector3(cx, cy, cz);

            if (instant || dt <= 0f)
                HangarCamera.transform.position = clampedPos;
            else
                HangarCamera.transform.position = Vector3.Lerp(HangarCamera.transform.position, clampedPos, Mathf.Clamp01(dt * 14f));

            // Olha ligeiramente acima do pivô quando olhando para cima no teto
            Vector3 lookTarget = pivot + Vector3.up * Mathf.Clamp(-OrbitPitchDegrees * 0.06f, 0f, 1.8f);
            HangarCamera.transform.LookAt(lookTarget, Vector3.up);
        }

        private RuntimeSpot FindSpotNearPoint(Vector3 point, float maxDist)
        {
            RuntimeSpot best = null;
            float bestD = maxDist;
            for (int i = 0; i < _spots.Count; i++)
            {
                float d = Vector2.Distance(new Vector2(point.x, point.z), new Vector2(_spots[i].WorldPos.x, _spots[i].WorldPos.z));
                if (d < bestD) { bestD = d; best = _spots[i]; }
            }
            return best;
        }

        private void UpdateNearestStationAndPrompt()
        {
            if (_heroActor == null) return;
            RuntimeSpot best = null;
            float bestD = float.MaxValue;
            Vector2 hxz = new Vector2(_heroActor.position.x, _heroActor.position.z);

            for (int i = 0; i < _spots.Count; i++)
            {
                var sp = _spots[i];
                float d = Vector2.Distance(hxz, new Vector2(sp.WorldPos.x, sp.WorldPos.z));
                if (d <= sp.Def.InteractionRadiusMeters && d < bestD)
                {
                    bestD = d;
                    best = sp;
                }
            }

            _nearestSpot = best;
            if (_nearestSpot != null)
            {
                string label = LocalizationCatalog.T(_nearestSpot.Def.LabelPt, _nearestSpot.Def.LabelEn);
                string promptStr = $"[F] {label}";
                _activePromptClick = _nearestSpot.OnInteract;
                _worldPrompt.Tick(HangarCamera, _nearestSpot.WorldPos + Vector3.up * 0.45f, promptStr, true, Time.unscaledDeltaTime);

                if (!UIInputBlocker.AreGameplayKeysBlocked && DesktopInputRouter.WasInteractOrConfirmPressed())
                    _nearestSpot.OnInteract?.Invoke();
            }
            else
            {
                _activePromptClick = null;
                _worldPrompt.Hide(Time.unscaledDeltaTime);
            }
        }
    }
}
