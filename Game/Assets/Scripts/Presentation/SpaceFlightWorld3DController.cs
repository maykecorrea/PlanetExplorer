using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.Input;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Mapa Cósmico 3D Jogável com Física Espacial Real (`SpaceFlightPhysicsWorld`):
    /// - Nave-Mãe (`mothership_droplet_flight.fbx`) pilotável em 6-DOF (Newtoniano Puro ou Assistido RCS)
    /// - Sol Central com iluminação dinâmica + 11 Planetas PBR 2K em órbitas Keplerianas reais
    /// - Cinturão de 84 Asteroides físicos com colisão elástica 3D
    /// - Poeira espacial de velocidade, rastro iônico, turbina dinâmica e câmera 3ª pessoa com FOV adaptativo.
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController : MonoBehaviour
    {
        public SpaceFlightPhysicsWorld PhysicsWorld { get; private set; }
        public bool IsActive { get; private set; }
        public GameObject PlayerShipObject => _shipRoot;
        public int SpawnedPlanetCount => _planetRoots.Count;
        public int SpawnedAsteroidCount => _asteroidTransforms.Count;

        public event Action<string> OnToastMessage;
        public event Action<string> OnRequestLandOrConquerPlanet;
        public event Action OnRequestReturnToMotherShip;

        private GameSession _session;
        private PixelArtGenerator _art;
        private Transform _worldRoot;
        private GameObject _shipRoot;
        private Transform _shipVisualPivot;
        private TrailRenderer _shipTrail;
        private Light _shipEngineLight;
        private ShipThrusterVfxRig _shipThruster;
        private ParticleSystem _spaceDustVfx;
        private GameObject _progradeMarker;
        private Transform _sunCorona;
        private Transform _spaceSkyDome;

        // Estado anterior de iluminação/céu para restaurar ao sair do Espaço 3D
        private bool _savedRenderEnv;
        private Material _prevSkybox;
        private bool _prevFog;
        private AmbientMode _prevAmbientMode;
        private Color _prevAmbientLight;
        private CameraClearFlags _prevCamClearFlags;
        private Color _prevCamBgColor;
        private float _prevCamFarClip;

        private readonly Dictionary<string, Transform> _planetRoots = new Dictionary<string, Transform>();
        private readonly Dictionary<string, Transform> _planetSpinTargets = new Dictionary<string, Transform>();
        private readonly Dictionary<string, GameObject> _planetDockRings = new Dictionary<string, GameObject>();
        private readonly List<Transform> _asteroidTransforms = new List<Transform>();

        private Material _litTemplate;
        private Material _transparentTemplate;
        private Material _lineMat;
        private Shader _realisticPlanetShader;
        private Shader _atmosphereShader;
        private Texture2D _cloudsTex;

        private Camera _flightCamera;
        private Vector3 _cameraVel;
        private float _cameraShakeTimer;
        private float _cameraShakePower;
        private float _visualBankAngle;
        private bool _built;

        // Isola o Mapa Espacial 3D longe do terreno planetário (Y = 0) para zero conflito visual
        private static readonly Vector3 SpaceOriginOffset = new Vector3(0f, 1800f, 0f);

        public void Initialize(GameSession session, PixelArtGenerator art)
        {
            _session = session;
            _art = art;

            _litTemplate = Resources.Load<Material>("HD2D_PBRNormalTemplate")
                        ?? Resources.Load<Material>("HD2D_LitTemplate");
            _transparentTemplate = Resources.Load<Material>("HD2D_TransparentTemplate");
            if (_litTemplate == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                _litTemplate = new Material(sh);
            }
            if (_transparentTemplate == null) _transparentTemplate = _litTemplate;

            _lineMat = new Material(Shader.Find("Sprites/Default") ?? Shader.Find("Universal Render Pipeline/Unlit"));
            _realisticPlanetShader = Resources.Load<Shader>("Shaders/Environment/PD_RealisticPlanet")
                                  ?? Shader.Find("PlanetDiscover/Environment/RealisticPlanet");
            _atmosphereShader = Resources.Load<Shader>("Shaders/Environment/PD_PlanetAtmosphere")
                             ?? Shader.Find("PlanetDiscover/Environment/PlanetAtmosphere");
            _cloudsTex = Resources.Load<Texture2D>("Textures/Planets/planet_clouds_realistic");

            PhysicsWorld = new SpaceFlightPhysicsWorld(session?.Galaxy, 7742);
            PhysicsWorld.OnEnteredDockingOrbit += body =>
            {
                OnToastMessage?.Invoke($"Órbita de {body.Name} alcançada! Pressione [F] para descer/conquistar ou [O] para sincronizar órbita.");
            };
            PhysicsWorld.OnCollisionImpact += impulse =>
            {
                _cameraShakeTimer = 0.28f;
                _cameraShakePower = Mathf.Clamp(impulse * 0.045f, 0.12f, 0.95f);
                OnToastMessage?.Invoke($"Escudo Repulsor ativado! Impacto físico: {impulse:0.0} m/s");
            };
            PhysicsWorld.OnWarpArrived += body =>
            {
                OnToastMessage?.Invoke($"Saída de Dobra Quântica concluída — Órbita estável em {body.Name}!");
            };
        }

        public void SetActive(bool active, string spawnNearPlanetId = null)
        {
            if (active && !_built)
                BuildSpaceWorld3D();

            IsActive = active;
            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(active);

            if (active)
            {
                if (!_savedRenderEnv)
                {
                    _prevSkybox = RenderSettings.skybox;
                    _prevFog = RenderSettings.fog;
                    _prevAmbientMode = RenderSettings.ambientMode;
                    _prevAmbientLight = RenderSettings.ambientLight;
                    _savedRenderEnv = true;
                }

                // Espaço profundo real: desliga fog/skybox padrão azul-marrom do Unity!
                RenderSettings.skybox = null;
                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.24f, 0.28f, 0.42f);

                _flightCamera = Camera.main;
                if (_flightCamera != null)
                {
                    _prevCamClearFlags = _flightCamera.clearFlags;
                    _prevCamBgColor = _flightCamera.backgroundColor;
                    _prevCamFarClip = _flightCamera.farClipPlane;
                    EnforceSpaceCameraSettings();
                }

                _spawnGraceTimer = 6.0f;
                _playerShieldHp = PlayerShieldMaxHp;

                if (!string.IsNullOrWhiteSpace(spawnNearPlanetId))
                    PhysicsWorld.SpawnShipNearPlanet(spawnNearPlanetId);
                else if (_session?.ActivePlanet != null)
                    PhysicsWorld.SpawnShipNearPlanet(_session.ActivePlanet.PlanetId);

                SyncAllVisuals(0f);
                SnapCameraBehindShip();
                RefreshConquestRings();
            }
            else
            {
                if (_savedRenderEnv)
                {
                    RenderSettings.skybox = _prevSkybox;
                    RenderSettings.fog = _prevFog;
                    RenderSettings.ambientMode = _prevAmbientMode;
                    RenderSettings.ambientLight = _prevAmbientLight;
                    _savedRenderEnv = false;
                }
                if (_flightCamera != null)
                {
                    _flightCamera.clearFlags = _prevCamClearFlags;
                    _flightCamera.backgroundColor = _prevCamBgColor;
                    _flightCamera.farClipPlane = Mathf.Max(200f, _prevCamFarClip);
                    _flightCamera.fieldOfView = 60f;
                }
            }
        }

        public void BuildSpaceWorld3D()
        {
            if (PhysicsWorld == null)
                PhysicsWorld = new SpaceFlightPhysicsWorld(_session?.Galaxy, 7742);

            if (_worldRoot != null)
                SafeDestroy(_worldRoot.gameObject);

            _planetRoots.Clear();
            _planetSpinTargets.Clear();
            _planetDockRings.Clear();
            _asteroidTransforms.Clear();

            var rootGo = new GameObject("SpaceFlight3DWorldRoot");
            _worldRoot = rootGo.transform;
            _worldRoot.SetParent(transform, false);
            _worldRoot.position = SpaceOriginOffset;

            BuildSpaceSkyDome();
            BuildSpaceLighting();
            BuildDeepStarfield();
            BuildCentralSun();
            BuildAllPlanets();
            BuildEnemyPlanetGuards();
            BuildAsteroidBelt();
            BuildPlayerMothership();

            _built = true;
            SyncAllVisuals(0f);
            _worldRoot.gameObject.SetActive(IsActive);
        }

        public void StepAndSync(float deltaTime, bool readLiveInput)
        {
            if (IsInsideMockPlanet)
            {
                TickMockPlanetInterior(deltaTime);
                return;
            }
            if (!IsActive || PhysicsWorld == null) return;

            SpaceFlightControlInput input = default;
            if (readLiveInput)
                input = ReadPilotControls();

            PhysicsWorld.Step(input, deltaTime);
            SyncAllVisuals(deltaTime);
            TickEnemyPlanetGuardsAndCombat(deltaTime, readLiveInput);
            UpdateChaseCamera(deltaTime);
        }

        private SpaceFlightControlInput ReadPilotControls()
        {
            var input = new SpaceFlightControlInput();
            var kb = Keyboard.current;
            var mouse = Mouse.current;
            var gp = Gamepad.current;

            if (kb != null)
            {
                if (kb.wKey.isPressed) input.ThrottleForward += 1f;
                if (kb.sKey.isPressed) input.ThrottleForward -= 1f;
                if (kb.dKey.isPressed) input.StrafeRight += 1f;
                if (kb.aKey.isPressed) input.StrafeRight -= 1f;
                if (kb.spaceKey.isPressed) input.StrafeUp += 1f;
                if (kb.leftCtrlKey.isPressed || kb.cKey.isPressed) input.StrafeUp -= 1f;
                if (kb.qKey.isPressed) input.Roll += 1f;
                if (kb.eKey.isPressed) input.Roll -= 1f;

                if (kb.upArrowKey.isPressed) input.Pitch -= 1f;
                if (kb.downArrowKey.isPressed) input.Pitch += 1f;
                if (kb.leftArrowKey.isPressed) input.Yaw -= 1f;
                if (kb.rightArrowKey.isPressed) input.Yaw += 1f;

                input.Afterburner = kb.leftShiftKey.isPressed;
                input.Brake = kb.xKey.isPressed;

                if (kb.zKey.wasPressedThisFrame)
                {
                    PhysicsWorld.ToggleFlightAssist();
                    OnToastMessage?.Invoke(PhysicsWorld.Ship.FlightAssistEnabled
                        ? "Controle de Voo: ASSISTIDO (RCS Estabilizado)"
                        : "Controle de Voo: NEWTONIANO PURO (Inércia Livre no Vácuo!)");
                }
                if (kb.oKey.wasPressedThisFrame)
                {
                    PhysicsWorld.ToggleOrbitMatch(out string msg);
                    OnToastMessage?.Invoke(msg);
                }
                if (kb.tabKey.wasPressedThisFrame)
                {
                    if (PhysicsWorld.Ship.WarpActive)
                    {
                        PhysicsWorld.DisengageWarp();
                        OnToastMessage?.Invoke("Dobra Quântica cancelada — controle manual retomado.");
                    }
                    else
                    {
                        PhysicsWorld.TryEngageWarpToTarget(out string msg);
                        OnToastMessage?.Invoke(msg);
                    }
                }
                if (kb.fKey.wasPressedThisFrame)
                {
                    TryRequestDockOrConquer();
                }
                if (kb.escapeKey.wasPressedThisFrame)
                {
                    OnRequestReturnToMotherShip?.Invoke();
                }
            }

            // Direção de Pitch/Yaw livre em qualquer direção segurando o botão direito do mouse (padrão global)
            Vector2 spaceOrbit = CameraOrbitInput.Poll().OrbitDelta;
            if (spaceOrbit.sqrMagnitude > 0f)
            {
                input.Yaw = Mathf.Clamp(input.Yaw + spaceOrbit.x * 0.09f, -1f, 1f);
                input.Pitch = Mathf.Clamp(input.Pitch - spaceOrbit.y * 0.09f, -1f, 1f);
            }

            if (gp != null)
            {
                Vector2 ls = gp.leftStick.ReadValue();
                Vector2 rs = gp.rightStick.ReadValue();
                if (ls.sqrMagnitude > 0.04f)
                {
                    input.ThrottleForward = Mathf.Clamp(input.ThrottleForward + ls.y, -1f, 1f);
                    input.StrafeRight = Mathf.Clamp(input.StrafeRight + ls.x, -1f, 1f);
                }
                if (rs.sqrMagnitude > 0.04f)
                {
                    input.Yaw = Mathf.Clamp(input.Yaw + rs.x, -1f, 1f);
                    input.Pitch = Mathf.Clamp(input.Pitch - rs.y, -1f, 1f);
                }
                if (gp.rightTrigger.ReadValue() > 0.3f) input.Afterburner = true;
                if (gp.leftTrigger.ReadValue() > 0.3f) input.Brake = true;
            }

            return input;
        }

        public void TryRequestDockOrConquer()
        {
            if (PhysicsWorld == null) return;
            var tel = PhysicsWorld.Telemetry;
            if (tel.IsInDockingOrbit && !string.IsNullOrEmpty(tel.DominantBodyId) &&
                !string.Equals(tel.DominantBodyId, SpaceFlightPhysicsWorld.CentralSunId, StringComparison.OrdinalIgnoreCase))
            {
                var body = PhysicsWorld.GetBody(tel.DominantBodyId);
                HandlePlanetEntryRequest(body);
                return;
            }

            OnToastMessage?.Invoke("Aproxime-se de um planeta (ou use [TAB] Dobra Quântica) até aparecer [F] para entrar!");
        }

        public void RefreshConquestRings()
        {
            var conquest = _session?.PlanetConquest;
            if (conquest == null) return;
            bool hasFirst = conquest.HasFirstBase;

            foreach (var kv in _planetDockRings)
            {
                string pid = kv.Key;
                var ringGo = kv.Value;
                if (ringGo == null) continue;
                var lr = ringGo.GetComponent<LineRenderer>();
                if (lr == null) continue;

                var rec = conquest.GetRecord(pid);
                bool isConquered = rec != null && rec.IsConquered;
                bool isFirstTarget = !hasFirst && string.Equals(pid, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);

                Color c = isConquered
                    ? new Color(0.18f, 0.96f, 0.88f, 0.65f)
                    : isFirstTarget
                        ? new Color(1.00f, 0.82f, 0.22f, 0.90f)
                        : new Color(0.45f, 0.68f, 0.96f, 0.32f);
                lr.startColor = c;
                lr.endColor = c;
            }
        }

        private void BuildCentralSun()
        {
            var sunBody = PhysicsWorld.Bodies.Count > 0 ? PhysicsWorld.Bodies[0] : null;
            float r = sunBody != null ? sunBody.SurfaceRadius : 18f;

            var sunGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sunGo.name = "CentralSolarStar";
            SafeDestroy(sunGo.GetComponent<Collider>());
            sunGo.transform.SetParent(_worldRoot, false);
            sunGo.transform.localPosition = Vector3.zero;
            sunGo.transform.localScale = Vector3.one * (r * 2f);

            var sunMat = new Material(_litTemplate);
            sunMat.SetColor("_BaseColor", new Color(1.00f, 0.86f, 0.42f));
            sunMat.EnableKeyword("_EMISSION");
            sunMat.SetColor("_EmissionColor", new Color(2.20f, 1.48f, 0.48f));
            sunGo.GetComponent<MeshRenderer>().sharedMaterial = sunMat;

            var coronaGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            coronaGo.name = "SunPlasmaCorona";
            SafeDestroy(coronaGo.GetComponent<Collider>());
            coronaGo.transform.SetParent(sunGo.transform, false);
            coronaGo.transform.localScale = Vector3.one * 1.18f;
            var corMat = new Material(_transparentTemplate);
            corMat.SetColor("_BaseColor", new Color(1.00f, 0.58f, 0.14f, 0.22f));
            corMat.EnableKeyword("_EMISSION");
            corMat.SetColor("_EmissionColor", new Color(1.40f, 0.65f, 0.15f));
            coronaGo.GetComponent<MeshRenderer>().sharedMaterial = corMat;
            _sunCorona = coronaGo.transform;

            var lightGo = new GameObject("SolarPointLight");
            lightGo.transform.SetParent(sunGo.transform, false);
            var pt = lightGo.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.color = new Color(1.00f, 0.94f, 0.82f);
            pt.intensity = 4.2f;
            pt.range = 820f;
            pt.shadows = LightShadows.None;
        }

        private void BuildAllPlanets()
        {
            for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
            {
                var body = PhysicsWorld.Bodies[i];
                if (body == null || body.IsStar) continue;

                // Linha orbital elíptica sutil
                BuildOrbitPathLine(body);

                var pivot = new GameObject($"SpacePlanet_{body.BodyId}");
                pivot.transform.SetParent(_worldRoot, false);
                pivot.transform.localPosition = ToV3(body.Position);
                _planetRoots[body.BodyId] = pivot.transform;

                int idx = Mathf.Clamp(body.VisualPlanetIndex, 1, 26);
                string cosmosModelPath = idx == 26
                    ? "Models/Planets/Cosmos/planet_cosmos_jupiter"
                    : $"Models/Planets/Cosmos/planet_cosmos_{idx:00}";
                var cosmosPrefab = Resources.Load<GameObject>(cosmosModelPath);
                var prefab = cosmosPrefab
                          ?? Resources.Load<GameObject>($"Models/Planets/planet_{((idx - 1) % 11) + 1}");
                bool isCosmosGlb = cosmosPrefab != null;
                GameObject meshObj;
                if (prefab != null)
                {
                    meshObj = Instantiate(prefab, pivot.transform);
                    meshObj.transform.localPosition = Vector3.zero;
                    meshObj.transform.localRotation = prefab.transform.localRotation;
                    FitAndCenterVisualModel(meshObj, body.SurfaceRadius);
                    foreach (var c in meshObj.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
                }
                else
                {
                    meshObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    SafeDestroy(meshObj.GetComponent<Collider>());
                    meshObj.transform.SetParent(pivot.transform, false);
                    meshObj.transform.localScale = Vector3.one * (body.SurfaceRadius * 2f);
                }

                ApplyPlanetPbr2KMaterial(meshObj, idx, isCosmosGlb);
                _planetSpinTargets[body.BodyId] = meshObj.transform;

                // Anel de órbita de acoplagem / conquista
                var dockRing = BuildRingLine(pivot.transform, "DockingOrbitRing", body.DockingOrbitRadius,
                    new Color(0.32f, 0.84f, 1.00f, 0.42f), 0.16f);
                _planetDockRings[body.BodyId] = dockRing;
            }
        }

        private void ApplyPlanetPbr2KMaterial(GameObject planetObj, int idx, bool isCosmosGlb)
        {
            string cosmosTexPrefix = idx == 26
                ? "Textures/Planets/Cosmos/planet_cosmos_jupiter"
                : $"Textures/Planets/Cosmos/planet_cosmos_{idx:00}";
            int legacyIdx = ((idx - 1) % 11) + 1;

            var albedo = Resources.Load<Texture2D>($"{cosmosTexPrefix}_albedo")
                      ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_albedo")
                      ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_tex");
            var normal = Resources.Load<Texture2D>($"{cosmosTexPrefix}_normal")
                      ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_normal");
            var emissive = Resources.Load<Texture2D>($"{cosmosTexPrefix}_emissive")
                        ?? Resources.Load<Texture2D>($"Textures/Planets/planet_{legacyIdx}_emissive");

            Material mat;
            // Modelos planet_cosmos_* possuem UVs próprias do GLB original -> usar URP/Lit para exibir 100% das texturas reais!
            // Modelos legados/esferas podem usar PD_RealisticPlanet com _SunWorldPos corrigido para SpaceOriginOffset (Y=1800)!
            if (!isCosmosGlb && _realisticPlanetShader != null && albedo != null)
            {
                mat = new Material(_realisticPlanetShader);
                mat.SetTexture("_BaseMap", albedo);
                if (normal != null) mat.SetTexture("_BumpMap", normal);
                if (emissive != null) mat.SetTexture("_EmissionMap", emissive);
                if (_cloudsTex != null) mat.SetTexture("_CloudMap", _cloudsTex);
                mat.SetColor("_BaseColor", Color.white);
                mat.SetFloat("_BumpScale", 0.9f);
                mat.SetFloat("_CloudOpacity", 0.22f);
                mat.SetFloat("_AmbientSpace", 0.32f);
                mat.SetFloat("_AtmosphereIntensity", 0.45f);
                mat.SetVector("_SunWorldPos", new Vector4(SpaceOriginOffset.x, SpaceOriginOffset.y, SpaceOriginOffset.z, 1f));
            }
            else
            {
                var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? _litTemplate?.shader ?? Shader.Find("Standard");
                mat = litShader != null ? new Material(litShader) : new Material(_litTemplate);
                if (albedo != null)
                {
                    mat.SetTexture("_BaseMap", albedo);
                    mat.SetTexture("_MainTex", albedo);
                    mat.SetColor("_BaseColor", Color.white);
                }
                else
                {
                    mat.SetColor("_BaseColor", Color.HSVToRGB((idx * 0.137f) % 1f, 0.48f, 0.78f));
                }
                if (normal != null)
                {
                    mat.SetTexture("_BumpMap", normal);
                    mat.EnableKeyword("_NORMALMAP");
                }
                if (emissive != null)
                {
                    mat.SetTexture("_EmissionMap", emissive);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", Color.white * 1.15f);
                }
                mat.SetFloat("_Smoothness", 0.24f);
                mat.SetFloat("_Metallic", 0.05f);
            }

            foreach (var r in planetObj.GetComponentsInChildren<Renderer>(true))
                r.sharedMaterial = mat;
        }

        private void BuildOrbitPathLine(CelestialBodyPhysicsState body)
        {
            var lineGo = new GameObject($"OrbitPath_{body.BodyId}");
            lineGo.transform.SetParent(_worldRoot, false);
            var lr = lineGo.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = 0.22f;
            lr.material = _lineMat;

            bool isFirstBase = string.Equals(body.BodyId, PlanetConquestManager.RecommendedFirstBasePlanetId, StringComparison.OrdinalIgnoreCase);
            Color c = isFirstBase
                ? new Color(1.00f, 0.82f, 0.26f, 0.34f)
                : new Color(0.28f, 0.62f, 0.94f, 0.16f);
            lr.startColor = c;
            lr.endColor = c;

            const int segs = 96;
            lr.positionCount = segs;
            var probe = new CelestialBodyPhysicsState
            {
                SemiMajorAxis = body.SemiMajorAxis,
                Eccentricity = body.Eccentricity,
                InclinationDeg = body.InclinationDeg,
                AngularSpeedRadPerSec = body.AngularSpeedRadPerSec
            };
            for (int i = 0; i < segs; i++)
            {
                probe.OrbitalAngleRad = (i / (float)segs) * Mathf.PI * 2f;
                SpaceFlightPhysicsWorld.EvaluateKeplerPositionAndVelocity(probe);
                lr.SetPosition(i, ToV3(probe.Position));
            }
        }

        private void BuildAsteroidBelt()
        {
            var beltRoot = new GameObject("AsteroidBelt3D").transform;
            beltRoot.SetParent(_worldRoot, false);

            var astMat = new Material(_litTemplate);
            astMat.SetColor("_BaseColor", new Color(0.36f, 0.33f, 0.31f));
            astMat.SetFloat("_Smoothness", 0.18f);

            var rng = new System.Random(91337);
            for (int i = 0; i < PhysicsWorld.Asteroids.Count; i++)
            {
                var ast = PhysicsWorld.Asteroids[i];
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = $"Asteroid_{ast.AsteroidId}";
                SafeDestroy(go.GetComponent<Collider>());
                go.transform.SetParent(beltRoot, false);
                go.transform.localPosition = ToV3(ast.Position);
                // Forma irregular rochosa não-esférica
                go.transform.localScale = new Vector3(
                    ast.Radius * (1.5f + (float)rng.NextDouble() * 0.65f),
                    ast.Radius * (1.2f + (float)rng.NextDouble() * 0.55f),
                    ast.Radius * (1.4f + (float)rng.NextDouble() * 0.65f));
                go.transform.localRotation = Quaternion.Euler(
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 360f,
                    (float)rng.NextDouble() * 360f);
                go.GetComponent<MeshRenderer>().sharedMaterial = astMat;
                _asteroidTransforms.Add(go.transform);
            }
        }

        private void BuildSpaceSkyDome()
        {
            var dome = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            dome.name = "DeepSpaceSkyDome3D";
            SafeDestroy(dome.GetComponent<Collider>());
            dome.transform.SetParent(_worldRoot, false);
            dome.transform.localPosition = Vector3.zero;
            dome.transform.localScale = Vector3.one * 3200f;

            var skyShader = Resources.Load<Shader>("Shaders/Environment/PD_DeepSpaceSkyDome")
                         ?? Shader.Find("PlanetDiscover/Environment/DeepSpaceSkyDome");
            var skyTex = Resources.Load<Texture2D>("Textures/PBR/sky_cosmic_night");

            Material domeMat;
            if (skyShader != null)
            {
                domeMat = new Material(skyShader);
                if (skyTex != null) domeMat.SetTexture("_BaseMap", skyTex);
                domeMat.SetColor("_Tint", new Color(0.76f, 0.84f, 1.0f, 1f));
                domeMat.SetFloat("_Exposure", 1.18f);
                domeMat.SetFloat("_StarIntensity", 1.55f);
            }
            else
            {
                var unlit = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture");
                domeMat = new Material(unlit);
                if (skyTex != null) domeMat.SetTexture("_BaseMap", skyTex);
                domeMat.SetColor("_BaseColor", new Color(0.06f, 0.08f, 0.16f, 1f));
                domeMat.SetInt("_Cull", (int)CullMode.Front);
            }

            var mr = dome.GetComponent<MeshRenderer>();
            mr.sharedMaterial = domeMat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            _spaceSkyDome = dome.transform;
        }

        private void BuildSpaceLighting()
        {
            // Luz direcional solar principal para destacar relevo PBR 3D nos 26 planetas e nas naves
            var keyGo = new GameObject("SpaceDirectionalKeyLight");
            keyGo.transform.SetParent(_worldRoot, false);
            keyGo.transform.localRotation = Quaternion.Euler(28f, -35f, 0f);
            var key = keyGo.AddComponent<Light>();
            key.type = LightType.Directional;
            key.color = new Color(1.00f, 0.96f, 0.88f);
            key.intensity = 1.65f;
            key.shadows = LightShadows.None;

            // Luz de contorno fria cósmica no lado oposto para silhuetas nítidas das naves e planetas
            var rimGo = new GameObject("SpaceDirectionalRimLight");
            rimGo.transform.SetParent(_worldRoot, false);
            rimGo.transform.localRotation = Quaternion.Euler(-22f, 145f, 0f);
            var rim = rimGo.AddComponent<Light>();
            rim.type = LightType.Directional;
            rim.color = new Color(0.42f, 0.68f, 1.00f);
            rim.intensity = 0.65f;
            rim.shadows = LightShadows.None;
        }

        private void BuildDeepStarfield()
        {
            var starsRoot = new GameObject("DeepStarfield3D").transform;
            starsRoot.SetParent(_worldRoot, false);

            var unlitShader = Shader.Find("Universal Render Pipeline/Unlit") ?? _litTemplate?.shader;
            Material MakeStarMat(Color col)
            {
                var m = unlitShader != null ? new Material(unlitShader) : new Material(_litTemplate);
                m.SetColor("_BaseColor", col);
                m.SetColor("_Color", col);
                return m;
            }

            Material[] starMats =
            {
                MakeStarMat(new Color(0.92f, 0.96f, 1.00f)),
                MakeStarMat(new Color(0.55f, 0.85f, 1.00f)),
                MakeStarMat(new Color(1.00f, 0.88f, 0.64f))
            };

            var rng = new System.Random(42069);
            for (int i = 0; i < 420; i++)
            {
                double u = rng.NextDouble() * 2.0 - 1.0;
                double theta = rng.NextDouble() * Math.PI * 2.0;
                double s = Math.Sqrt(Math.Max(0.0, 1.0 - u * u));
                float radius = 620f + (float)rng.NextDouble() * 480f;
                Vector3 pos = new Vector3((float)(s * Math.Cos(theta)), (float)u, (float)(s * Math.Sin(theta))) * radius;

                // Sphere nunca some por backface culling (diferente de Quad com LookAt!)
                var star = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                SafeDestroy(star.GetComponent<Collider>());
                star.transform.SetParent(starsRoot, false);
                star.transform.localPosition = pos;
                float sz = 0.9f + (float)rng.NextDouble() * 2.2f;
                star.transform.localScale = Vector3.one * sz;
                var mr = star.GetComponent<MeshRenderer>();
                mr.sharedMaterial = starMats[i % starMats.Length];
                mr.shadowCastingMode = ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
        }

        private void BuildPlayerMothership()
        {
            _shipRoot = new GameObject("PlayerMothership_SpaceFlight3D");
            _shipRoot.transform.SetParent(_worldRoot, false);
            _shipRoot.transform.localPosition = ToV3(PhysicsWorld.Ship.Position);

            var pivotGo = new GameObject("ShipVisualPivot");
            pivotGo.transform.SetParent(_shipRoot.transform, false);
            _shipVisualPivot = pivotGo.transform;

            // Nave Base de Voo Cósmico (NAVE PRINCIPAL/nave -> ship_cosmic_base).
            // A nave em forma de gota (mothership_droplet_flight) é reservada EXCLUSIVAMENTE para colonização de planetas!
            var prefab = Resources.Load<GameObject>("Models/Ships/ship_cosmic_base");
            GameObject model;
            if (prefab != null)
            {
                model = Instantiate(prefab, _shipVisualPivot);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = prefab.transform.localRotation;
                FitAndCenterVisualModel(model, 3.25f);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
                ApplyShipPbrTextures(model, "ship_cosmic_base");
            }
            else
            {
                model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                SafeDestroy(model.GetComponent<Collider>());
                model.transform.SetParent(_shipVisualPivot, false);
                model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                model.transform.localScale = new Vector3(1.5f, 2.4f, 1.5f);
                ApplyShipPbrTextures(model, "ship_cosmic_base");
            }

            // Luz suave dedicada na Nave Base para garantir leitura nítida da fuselagem mesmo em sombras planetárias
            var shipFillGo = new GameObject("ShipHullKeyLight");
            shipFillGo.transform.SetParent(_shipVisualPivot, false);
            shipFillGo.transform.localPosition = new Vector3(2.5f, 4.0f, -3.5f);
            var shipFill = shipFillGo.AddComponent<Light>();
            shipFill.type = LightType.Point;
            shipFill.color = new Color(0.82f, 0.92f, 1.00f);
            shipFill.intensity = 2.6f;
            shipFill.range = 18f;
            shipFill.shadows = LightShadows.None;

            // Rastro de plasma iônico atrás da Nave-Mãe (alinhado aos propulsores traseiros em -Z)
            var trailGo = new GameObject("IonPlasmaTrail");
            trailGo.transform.SetParent(_shipVisualPivot, false);
            trailGo.transform.localPosition = new Vector3(0f, -0.08f, -3.20f);
            _shipTrail = trailGo.AddComponent<TrailRenderer>();
            _shipTrail.time = 0.95f;
            _shipTrail.startWidth = 0.65f;
            _shipTrail.endWidth = 0.04f;
            _shipTrail.material = _lineMat;
            _shipTrail.startColor = new Color(0.18f, 0.88f, 1.00f, 0.85f);
            _shipTrail.endColor = new Color(0.10f, 0.42f, 0.95f, 0.0f);

            // Luz traseira do motor iônico
            var engLightGo = new GameObject("IonEngineLight");
            engLightGo.transform.SetParent(_shipVisualPivot, false);
            engLightGo.transform.localPosition = new Vector3(0f, -0.08f, -3.55f);
            _shipEngineLight = engLightGo.AddComponent<Light>();
            _shipEngineLight.type = LightType.Point;
            _shipEngineLight.color = new Color(0.22f, 0.86f, 1.00f);
            _shipEngineLight.intensity = 3.2f;
            _shipEngineLight.range = 14f;

            // Turbina VFX acoplada na cauda
            _shipThruster = ShipThrusterVfxRig.AttachTo(
                _shipVisualPivot,
                CombatShipRole.InfantryFighter,
                localNozzleOffset: new Vector3(0f, -0.08f, -3.25f),
                localExhaustDirection: Vector3.back,
                scale: 1.35f,
                enableGroundWash: false);

            // Marcador do vetor prógrado (direção real de deslocamento no vácuo)
            _progradeMarker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            _progradeMarker.name = "ProgradeVelocityMarker";
            SafeDestroy(_progradeMarker.GetComponent<Collider>());
            _progradeMarker.transform.SetParent(_worldRoot, false);
            _progradeMarker.transform.localScale = Vector3.one * 0.24f;
            var pgMat = new Material(_litTemplate);
            pgMat.SetColor("_BaseColor", new Color(0.20f, 0.98f, 0.88f));
            pgMat.EnableKeyword("_EMISSION");
            pgMat.SetColor("_EmissionColor", new Color(0.35f, 1.4f, 1.25f));
            _progradeMarker.GetComponent<MeshRenderer>().sharedMaterial = pgMat;

            // Poeira espacial ao redor da nave para sensação visceral de velocidade e inércia
            var dustGo = new GameObject("SpaceVelocityDust");
            dustGo.transform.SetParent(_shipRoot.transform, false);
            _spaceDustVfx = dustGo.AddComponent<ParticleSystem>();
            var main = _spaceDustVfx.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1.6f;
            main.startSpeed = 0f;
            main.startSize = 0.08f;
            main.maxParticles = 180;
            main.startColor = new Color(0.75f, 0.92f, 1.00f, 0.65f);
            var em = _spaceDustVfx.emission;
            em.rateOverTime = 75f;
            var sh = _spaceDustVfx.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 22f;
            var pr = dustGo.GetComponent<ParticleSystemRenderer>();
            if (pr != null) pr.sharedMaterial = _lineMat;
        }

        private void SyncAllVisuals(float dt)
        {
            if (PhysicsWorld == null) return;

            if (_sunCorona != null)
                _sunCorona.Rotate(Vector3.up, 7f * dt, Space.Self);

            for (int i = 0; i < PhysicsWorld.Bodies.Count; i++)
            {
                var b = PhysicsWorld.Bodies[i];
                if (b == null || b.IsStar) continue;
                if (_planetRoots.TryGetValue(b.BodyId, out var pTr) && pTr != null)
                    pTr.localPosition = ToV3(b.Position);
                if (_planetSpinTargets.TryGetValue(b.BodyId, out var spin) && spin != null)
                    spin.Rotate(Vector3.up, 9f * dt, Space.Self);
            }

            for (int i = 0; i < PhysicsWorld.Asteroids.Count && i < _asteroidTransforms.Count; i++)
            {
                var tr = _asteroidTransforms[i];
                if (tr == null) continue;
                tr.localPosition = ToV3(PhysicsWorld.Asteroids[i].Position);
                tr.Rotate(new Vector3(0.4f, 0.7f, 0.3f), 14f * dt, Space.Self);
            }

            if (_shipRoot != null)
            {
                var ship = PhysicsWorld.Ship;
                _shipRoot.transform.localPosition = ToV3(ship.Position);
                _shipRoot.transform.localRotation = ToQ(ship.Orientation);

                // Micro banking visual orgânico durante curvas de yaw
                float targetBank = Mathf.Clamp(-ship.LocalAngularVelocity.Y * 14f, -24f, 24f);
                _visualBankAngle = Mathf.Lerp(_visualBankAngle, targetBank, Mathf.Clamp01(dt * 8f));
                if (_shipVisualPivot != null)
                    _shipVisualPivot.localRotation = Quaternion.Euler(0f, 0f, _visualBankAngle);

                float throttle = ship.CurrentThrottleNormalized;
                bool highEnergy = ship.WarpActive || throttle > 1.05f;
                if (_shipEngineLight != null)
                {
                    _shipEngineLight.intensity = 2.4f + throttle * 3.8f;
                    _shipEngineLight.color = highEnergy
                        ? new Color(1.00f, 0.80f, 0.28f)
                        : new Color(0.20f, 0.88f, 1.00f);
                }
                if (_shipTrail != null)
                {
                    _shipTrail.startColor = highEnergy
                        ? new Color(1.00f, 0.82f, 0.32f, 0.92f)
                        : new Color(0.18f, 0.88f, 1.00f, 0.82f);
                }
                if (_shipThruster != null)
                    _shipThruster.ApplyState(Mathf.Clamp(0.35f + throttle, 0.2f, 1.4f), 0f, _shipRoot.transform.position, Time.time);

                if (_progradeMarker != null)
                {
                    Vector3 vel = ToV3(ship.Velocity);
                    bool showPrograde = vel.sqrMagnitude > 4f;
                    _progradeMarker.SetActive(showPrograde);
                    if (showPrograde)
                        _progradeMarker.transform.localPosition = ToV3(ship.Position) + vel.normalized * 9.5f;
                }
            }
        }

        private void EnforceSpaceCameraSettings()
        {
            if (_flightCamera == null) return;
            _flightCamera.clearFlags = CameraClearFlags.SolidColor;
            _flightCamera.backgroundColor = new Color(0.004f, 0.007f, 0.018f, 1f);
            _flightCamera.farClipPlane = Mathf.Max(_flightCamera.farClipPlane, 4000f);
            if (RenderSettings.skybox != null) RenderSettings.skybox = null;
            if (RenderSettings.fog) RenderSettings.fog = false;
        }

        private void SnapCameraBehindShip()
        {
            if (_flightCamera == null || _shipRoot == null) return;
            EnforceSpaceCameraSettings();
            Transform st = _shipRoot.transform;
            _flightCamera.transform.position = st.position - st.forward * 12.5f + st.up * 3.8f;
            _flightCamera.transform.LookAt(st.position + st.forward * 22f, st.up);
            if (_spaceSkyDome != null) _spaceSkyDome.position = _flightCamera.transform.position;
            _cameraVel = Vector3.zero;
        }

        private void UpdateChaseCamera(float dt)
        {
            if (_flightCamera == null) _flightCamera = Camera.main;
            if (_flightCamera == null || _shipRoot == null || PhysicsWorld == null) return;
            EnforceSpaceCameraSettings();

            Transform st = _shipRoot.transform;
            float speedRatio = Mathf.Clamp01(PhysicsWorld.Telemetry.SpeedMetersPerSec / PhysicsWorld.Ship.MaxBoostSpeed);
            float followDist = Mathf.Lerp(11.8f, 16.0f, speedRatio) + (PhysicsWorld.Ship.WarpActive ? 3.2f : 0f);
            Vector3 desiredPos = st.position - st.forward * followDist + st.up * 3.8f;

            if (_cameraShakeTimer > 0f)
            {
                _cameraShakeTimer -= dt;
                if (GameSettingsManager.ScreenShakeEnabled)
                    desiredPos += UnityEngine.Random.insideUnitSphere * (_cameraShakePower * Mathf.Clamp01(_cameraShakeTimer * 3.5f));
            }

            _flightCamera.transform.position = Vector3.SmoothDamp(_flightCamera.transform.position, desiredPos, ref _cameraVel, 0.08f, float.PositiveInfinity, dt);

            Vector3 lookTarget = st.position + st.forward * 24f;
            Quaternion desiredRot = Quaternion.LookRotation((lookTarget - _flightCamera.transform.position).normalized, st.up);
            _flightCamera.transform.rotation = Quaternion.Slerp(_flightCamera.transform.rotation, desiredRot, Mathf.Clamp01(dt * 8.5f));

            float targetFov = PhysicsWorld.Ship.WarpActive ? 78f : Mathf.Lerp(60f, 72f, speedRatio);
            _flightCamera.fieldOfView = Mathf.Lerp(_flightCamera.fieldOfView, targetFov, Mathf.Clamp01(dt * 5.0f));

            if (_spaceSkyDome != null)
                _spaceSkyDome.position = _flightCamera.transform.position;
        }

        private GameObject BuildRingLine(Transform parent, string objName, float radius, Color color, float width)
        {
            var go = new GameObject(objName);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.widthMultiplier = width;
            lr.material = _lineMat;
            lr.startColor = color;
            lr.endColor = color;
            const int segs = 48;
            lr.positionCount = segs;
            for (int i = 0; i < segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                lr.SetPosition(i, new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
            }
            return go;
        }

        /// <summary>
        /// Normaliza escala e centraliza o centro geométrico de qualquer FBX/GLB usando sharedMesh.bounds
        /// (funciona 100% mesmo quando a hierarquia ainda está inativa durante BuildSpaceWorld3D!).
        /// </summary>
        private static void FitAndCenterVisualModel(GameObject root, float targetRadius)
        {
            if (root == null) return;
            root.transform.localPosition = Vector3.zero;
            root.transform.localScale = Vector3.one;

            bool hasBounds = false;
            Bounds localBounds = default;
            Matrix4x4 rotBasis = Matrix4x4.Rotate(root.transform.localRotation);
            Matrix4x4 rootWorldToRotated = rotBasis * root.transform.worldToLocalMatrix;

            var meshFilters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < meshFilters.Length; i++)
            {
                var mf = meshFilters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, mf.sharedMesh.bounds, rootWorldToRotated * mf.transform.localToWorldMatrix);
            }

            var skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                var smr = skinned[i];
                if (smr == null || smr.sharedMesh == null) continue;
                EncapsulateMeshBounds(ref hasBounds, ref localBounds, smr.sharedMesh.bounds, rootWorldToRotated * smr.transform.localToWorldMatrix);
            }

            if (!hasBounds)
            {
                NormalizeVisualRadius(root, targetRadius);
                return;
            }

            float maxExtent = Mathf.Max(localBounds.extents.x, Mathf.Max(localBounds.extents.y, localBounds.extents.z));
            if (maxExtent > 0.0001f)
            {
                float scale = targetRadius / maxExtent;
                root.transform.localScale = Vector3.one * scale;
                root.transform.localPosition = -localBounds.center * scale;
            }
        }

        private static void EncapsulateMeshBounds(ref bool hasBounds, ref Bounds target, Bounds meshBounds, Matrix4x4 toRootLocal)
        {
            Vector3 c = meshBounds.center;
            Vector3 e = meshBounds.extents;
            for (int sx = -1; sx <= 1; sx += 2)
            for (int sy = -1; sy <= 1; sy += 2)
            for (int sz = -1; sz <= 1; sz += 2)
            {
                Vector3 corner = toRootLocal.MultiplyPoint3x4(new Vector3(c.x + e.x * sx, c.y + e.y * sy, c.z + e.z * sz));
                if (!hasBounds)
                {
                    target = new Bounds(corner, Vector3.zero);
                    hasBounds = true;
                }
                else
                {
                    target.Encapsulate(corner);
                }
            }
        }

        private static void NormalizeVisualRadius(GameObject root, float targetRadius)
        {
            var renderers = root.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;
            Bounds b = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++) b.Encapsulate(renderers[i].bounds);
            float maxExtent = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z));
            if (maxExtent > 0.001f)
            {
                float scale = targetRadius / maxExtent;
                root.transform.localScale = Vector3.one * scale;
            }
        }

        private static Vector3 ToV3(CosmicVec3 v) => new Vector3(v.X, v.Y, v.Z);
        private static Quaternion ToQ(CosmicQuat q) => new Quaternion(q.X, q.Y, q.Z, q.W);

        private static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }
    }
}
