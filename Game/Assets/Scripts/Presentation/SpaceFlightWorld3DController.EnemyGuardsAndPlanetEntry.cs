using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Parte 2 do Mapa Cósmico 3D:
    /// - Esquadrões de naves inimigas (`enemy_space_fighter`, `enemy_space_heavy`, `enemy_space_sniper`)
    ///   orbitando e protegendo cada planeta do cosmos, perseguindo e atacando quem se aproximar.
    /// - Combate espacial com lasers (Mouse0 ou G).
    /// - Lógica completa de entrada nos planetas ao pressionar [F]:
    ///   planetas com mapa jogável entram no fluxo de descida/conquista;
    ///   planetas ainda sem mapa construído abrem o Interior Mock 3D com selo "Em breve" nos 7 idiomas
    ///   e opção de Colonização utilizando exclusivamente a Nave Gota (`mothership_droplet_flight`).
    /// </summary>
    public sealed partial class SpaceFlightWorld3DController
    {
        private sealed class EnemyGuardShip
        {
            public string PlanetId;
            public string ShipRole;
            public Transform Root;
            public float OrbitRadius;
            public float OrbitAngle;
            public float OrbitSpeed;
            public float OrbitElevation;
            public float Hp;
            public float MaxHp;
            public float FireCooldown;
            public bool IsChasing;
            public bool IsAlive = true;
        }

        private sealed class SpaceLaserBolt
        {
            public GameObject Go;
            public Vector3 Velocity;
            public float LifeRemaining;
            public bool FromPlayer;
            public float Damage;
        }

        private static readonly string[] EnemyShipResources =
        {
            "Models/Ships/Enemies/enemy_space_fighter",
            "Models/Ships/Enemies/enemy_space_heavy",
            "Models/Ships/Enemies/enemy_space_sniper"
        };

        private static readonly string[] EnemyShipTexturePrefixes =
        {
            "enemy_space_fighter",
            "enemy_space_heavy",
            "enemy_space_sniper"
        };

        private readonly List<EnemyGuardShip> _enemyGuards = new List<EnemyGuardShip>();
        private readonly List<SpaceLaserBolt> _activeLasers = new List<SpaceLaserBolt>();
        private readonly HashSet<string> _colonizedMockPlanets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private float _playerFireCooldown;
        private float _playerShieldHp = 100f;
        private float _spawnGraceTimer = 6.0f;
        private float _shieldAlertCooldown;
        private const float PlayerShieldMaxHp = 100f;

        public bool IsPlanetColonized(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            if (_colonizedMockPlanets.Contains(planetId)) return true;
            return _session?.PlanetConquest?.GetRecord(planetId)?.IsConquered ?? false;
        }

        public int CountAliveEnemiesNearPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return 0;
            int count = 0;
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g.IsAlive && string.Equals(g.PlanetId, planetId, StringComparison.OrdinalIgnoreCase))
                    count++;
            }
            return count;
        }

        private void ApplyShipPbrTextures(GameObject model, string texturePrefix)
        {
            if (model == null || string.IsNullOrEmpty(texturePrefix)) return;

            Texture2D albedo = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_albedo")
                            ?? Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_basecolor");
            Texture2D normal = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_normal");
            Texture2D emissive = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_emissive");
            Texture2D metallic = Resources.Load<Texture2D>($"Textures/Ships/{texturePrefix}_metallic");

            var litShader = Shader.Find("Universal Render Pipeline/Lit") ?? _litTemplate?.shader ?? Shader.Find("Standard");
            if (litShader == null) return;

            var mat = new Material(litShader) { name = $"Mat_Ship_{texturePrefix}" };
            if (albedo != null)
            {
                mat.SetTexture("_BaseMap", albedo);
                mat.SetTexture("_MainTex", albedo);
                mat.SetColor("_BaseColor", Color.white);
            }
            else
            {
                mat.SetColor("_BaseColor", new Color(0.76f, 0.82f, 0.90f, 1f));
            }
            if (normal != null)
            {
                mat.SetTexture("_BumpMap", normal);
                mat.SetFloat("_BumpScale", 1.0f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (metallic != null)
            {
                mat.SetTexture("_MetallicGlossMap", metallic);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 1.0f);
                mat.SetFloat("_Smoothness", 0.92f);
            }
            else
            {
                mat.SetFloat("_Metallic", 0.32f);
                mat.SetFloat("_Smoothness", 0.56f);
            }
            if (emissive != null)
            {
                mat.SetTexture("_EmissionMap", emissive);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", Color.white * 1.65f);
            }

            var renderers = model.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                    renderers[i].sharedMaterial = mat;
            }
        }

        // Estado do interior mock de planeta (para planetas ainda sem mapa construído)
        public bool IsInsideMockPlanet { get; private set; }
        public string ActiveMockPlanetId { get; private set; }
        public string ActiveMockPlanetName { get; private set; }

        private GameObject _mockPlanetRoot;
        private GameObject _dropletColonizerObj;
        private float _dropletColonizeAnimTime = -1f;
        private bool _mockColonizedThisVisit;
        private UIDocument _mockOverlayDoc;
        private VisualElement _mockOverlayRoot;
        private Label _mockComingSoonBadge;
        private Label _mockTitleLabel;
        private Label _mockSubtitleLabel;
        private Button _mockColonizeBtn;
        private Button _mockReturnBtn;

        private static readonly Vector3 MockPlanetOriginOffset = new Vector3(0f, 3400f, 0f);

        private void BuildEnemyPlanetGuards()
        {
            _enemyGuards.Clear();
            ClearActiveLasers();

            if (PhysicsWorld == null || _worldRoot == null) return;

            var guardsContainer = new GameObject("EnemyPlanetGuards");
            guardsContainer.transform.SetParent(_worldRoot, false);

            var rng = new System.Random(90421);

            foreach (var body in PhysicsWorld.Bodies)
            {
                if (body == null || body.IsStar) continue;
                if (!_planetRoots.TryGetValue(body.BodyId, out var planetTf) || planetTf == null) continue;

                bool isConquered = _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false;
                // Não spawna guardas hostis em planetas já conquistados ou no planeta seguro de origem (khar-dun)
                bool isSafeHome = string.Equals(body.BodyId, "khar-dun", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(body.BodyId, "khardun", StringComparison.OrdinalIgnoreCase)
                               || string.Equals(body.BodyId, _session?.ActivePlanet?.PlanetId, StringComparison.OrdinalIgnoreCase);
                if (isConquered || isSafeHome) continue;

                int guardCount = body.SurfaceRadius >= 10f ? 3 : 2;
                for (int i = 0; i < guardCount; i++)
                {
                    int variant = (i + Math.Abs(body.BodyId.GetHashCode())) % EnemyShipResources.Length;
                    string resPath = EnemyShipResources[variant];
                    string texPrefix = EnemyShipTexturePrefixes[variant];

                    var shipRoot = new GameObject($"EnemyGuard_{body.BodyId}_{i}");
                    shipRoot.transform.SetParent(guardsContainer.transform, false);

                    var prefab = Resources.Load<GameObject>(resPath);
                    GameObject model;
                    if (prefab != null)
                    {
                        model = Instantiate(prefab, shipRoot.transform);
                        model.transform.localPosition = Vector3.zero;
                        model.transform.localRotation = prefab.transform.localRotation;
                        FitAndCenterVisualModel(model, variant == 1 ? 2.85f : 2.15f);
                        foreach (var col in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(col);
                        ApplyShipPbrTextures(model, texPrefix);
                    }
                    else
                    {
                        model = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                        SafeDestroy(model.GetComponent<Collider>());
                        model.transform.SetParent(shipRoot.transform, false);
                        model.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                        model.transform.localScale = new Vector3(1.4f, 2.2f, 1.4f);
                        var mr = model.GetComponent<MeshRenderer>();
                        if (mr != null && _litTemplate != null)
                        {
                            var mat = new Material(_litTemplate);
                            mat.SetColor("_BaseColor", new Color(0.86f, 0.22f, 0.24f));
                            mat.EnableKeyword("_EMISSION");
                            mat.SetColor("_EmissionColor", new Color(0.95f, 0.18f, 0.14f) * 1.1f);
                            mr.sharedMaterial = mat;
                        }
                    }

                    // Luz de propulsor hostil vermelha para leitura espacial imediata
                    var engLightGo = new GameObject("EnemyEngineGlow");
                    engLightGo.transform.SetParent(shipRoot.transform, false);
                    engLightGo.transform.localPosition = new Vector3(0f, 0f, -1.6f);
                    var light = engLightGo.AddComponent<Light>();
                    light.type = LightType.Point;
                    light.color = new Color(1.0f, 0.24f, 0.18f);
                    light.intensity = 2.4f;
                    light.range = 12f;

                    float orbitRadius = body.SurfaceRadius * 1.75f + 12f + i * 7f;
                    float orbitAngle = (float)(rng.NextDouble() * Math.PI * 2.0);
                    float orbitSpeed = (0.28f + (float)rng.NextDouble() * 0.22f) * (i % 2 == 0 ? 1f : -1f);
                    float elevation = ((float)rng.NextDouble() - 0.5f) * (body.SurfaceRadius * 0.65f);

                    Vector3 initialOffset = new Vector3(
                        Mathf.Cos(orbitAngle) * orbitRadius,
                        elevation,
                        Mathf.Sin(orbitAngle) * orbitRadius);
                    shipRoot.transform.position = planetTf.position + initialOffset;

                    _enemyGuards.Add(new EnemyGuardShip
                    {
                        PlanetId = body.BodyId,
                        ShipRole = texPrefix,
                        Root = shipRoot.transform,
                        OrbitRadius = orbitRadius,
                        OrbitAngle = orbitAngle,
                        OrbitSpeed = orbitSpeed,
                        OrbitElevation = elevation,
                        Hp = variant == 1 ? 85f : 50f,
                        MaxHp = variant == 1 ? 85f : 50f,
                        FireCooldown = 1.2f + (float)rng.NextDouble() * 1.2f
                    });
                }
            }
        }

        private void TickEnemyPlanetGuardsAndCombat(float dt, bool readLiveInput)
        {
            if (_shipRoot == null || PhysicsWorld == null) return;

            if (_playerFireCooldown > 0f) _playerFireCooldown -= dt;
            if (_spawnGraceTimer > 0f) _spawnGraceTimer -= dt;
            if (_shieldAlertCooldown > 0f) _shieldAlertCooldown -= dt;
            if (_playerShieldHp < PlayerShieldMaxHp)
                _playerShieldHp = Mathf.Min(PlayerShieldMaxHp, _playerShieldHp + dt * 5.0f);

            // Disparo laser da Nave Base do jogador (Mouse esquerdo ou tecla G)
            if (readLiveInput && _playerFireCooldown <= 0f)
            {
                var mouse = Mouse.current;
                var kb = Keyboard.current;
                bool wantsFire = (mouse != null && mouse.leftButton.isPressed)
                              || (kb != null && kb.gKey.isPressed);
                if (wantsFire)
                {
                    FirePlayerLaser();
                    _playerFireCooldown = 0.20f;
                }
            }

            Vector3 playerPos = _shipRoot.transform.position;
            const float aggroRange = 130f;
            const float leashRange = 210f;
            const float fireRange = 95f;

            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var guard = _enemyGuards[i];
                if (!guard.IsAlive || guard.Root == null) continue;
                if (!_planetRoots.TryGetValue(guard.PlanetId, out var planetTf) || planetTf == null) continue;

                Vector3 planetPos = planetTf.position;
                float distToPlayer = Vector3.Distance(guard.Root.position, playerPos);
                float distPlayerToPlanet = Vector3.Distance(playerPos, planetPos);

                if (_spawnGraceTimer <= 0f && distToPlayer <= aggroRange && distPlayerToPlanet <= leashRange)
                    guard.IsChasing = true;
                else if (distPlayerToPlanet > leashRange * 1.15f)
                    guard.IsChasing = false;

                if (guard.IsChasing)
                {
                    Vector3 toPlayer = playerPos - guard.Root.position;
                    Vector3 dir = toPlayer.sqrMagnitude > 0.01f ? toPlayer.normalized : guard.Root.forward;
                    Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
                    guard.Root.rotation = Quaternion.Slerp(guard.Root.rotation, targetRot, Mathf.Clamp01(dt * 4.5f));

                    float desiredStandOff = 24f;
                    if (distToPlayer > desiredStandOff)
                        guard.Root.position += guard.Root.forward * (34f * dt);
                    else
                        guard.Root.position += guard.Root.right * (16f * dt);

                    guard.FireCooldown -= dt;
                    if (guard.FireCooldown <= 0f && distToPlayer <= fireRange)
                    {
                        FireEnemyLaser(guard.Root.position + guard.Root.forward * 2.2f, dir);
                        guard.FireCooldown = 1.35f;
                    }
                }
                else
                {
                    guard.OrbitAngle += guard.OrbitSpeed * dt;
                    Vector3 desiredPos = planetPos + new Vector3(
                        Mathf.Cos(guard.OrbitAngle) * guard.OrbitRadius,
                        guard.OrbitElevation,
                        Mathf.Sin(guard.OrbitAngle) * guard.OrbitRadius);
                    Vector3 moveDir = desiredPos - guard.Root.position;
                    if (moveDir.sqrMagnitude > 0.04f)
                    {
                        guard.Root.position = Vector3.MoveTowards(guard.Root.position, desiredPos, 28f * dt);
                        Quaternion rot = Quaternion.LookRotation(moveDir.normalized, Vector3.up);
                        guard.Root.rotation = Quaternion.Slerp(guard.Root.rotation, rot, Mathf.Clamp01(dt * 3.5f));
                    }
                }
            }

            TickActiveLasers(dt);
        }

        private void FirePlayerLaser()
        {
            if (_shipRoot == null || _worldRoot == null) return;
            Transform st = _shipRoot.transform;
            Vector3 forward = st.forward;

            // Dois canhões laterais simétricos na Nave Base
            SpawnLaserBolt(st.position + st.forward * 3.35f + st.right * 1.35f, forward * 210f, true, 26f);
            SpawnLaserBolt(st.position + st.forward * 3.35f - st.right * 1.35f, forward * 210f, true, 26f);
        }

        private void FireEnemyLaser(Vector3 origin, Vector3 direction)
        {
            SpawnLaserBolt(origin, direction.normalized * 135f, false, 9f);
        }

        private void SpawnLaserBolt(Vector3 worldPos, Vector3 velocity, bool fromPlayer, float damage)
        {
            if (_worldRoot == null) return;
            var bolt = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            bolt.name = fromPlayer ? "PlayerLaserBolt" : "EnemyLaserBolt";
            SafeDestroy(bolt.GetComponent<Collider>());
            bolt.transform.SetParent(_worldRoot, true);
            bolt.transform.position = worldPos;
            bolt.transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
            bolt.transform.localScale = fromPlayer
                ? new Vector3(0.22f, 1.85f, 0.22f)
                : new Vector3(0.26f, 1.55f, 0.26f);

            var mr = bolt.GetComponent<MeshRenderer>();
            if (mr != null && _litTemplate != null)
            {
                var mat = new Material(_litTemplate);
                Color c = fromPlayer
                    ? new Color(0.18f, 0.96f, 1.00f)
                    : new Color(1.00f, 0.22f, 0.16f);
                mat.SetColor("_BaseColor", c);
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor", c * 2.6f);
                mr.sharedMaterial = mat;
            }

            _activeLasers.Add(new SpaceLaserBolt
            {
                Go = bolt,
                Velocity = velocity,
                LifeRemaining = 1.75f,
                FromPlayer = fromPlayer,
                Damage = damage
            });
        }

        private void TickActiveLasers(float dt)
        {
            Vector3 playerPos = _shipRoot != null ? _shipRoot.transform.position : Vector3.zero;

            for (int i = _activeLasers.Count - 1; i >= 0; i--)
            {
                var bolt = _activeLasers[i];
                bolt.LifeRemaining -= dt;
                if (bolt.Go == null || bolt.LifeRemaining <= 0f)
                {
                    if (bolt.Go != null) SafeDestroy(bolt.Go);
                    _activeLasers.RemoveAt(i);
                    continue;
                }

                bolt.Go.transform.position += bolt.Velocity * dt;
                Vector3 pos = bolt.Go.transform.position;

                if (bolt.FromPlayer)
                {
                    bool hit = false;
                    for (int g = 0; g < _enemyGuards.Count; g++)
                    {
                        var guard = _enemyGuards[g];
                        if (!guard.IsAlive || guard.Root == null) continue;
                        if ((guard.Root.position - pos).sqrMagnitude <= 14.5f)
                        {
                            guard.Hp -= bolt.Damage;
                            guard.IsChasing = true;
                            hit = true;
                            if (guard.Hp <= 0f)
                            {
                                guard.IsAlive = false;
                                SafeDestroy(guard.Root.gameObject);
                                guard.Root = null;
                                OnToastMessage?.Invoke(TLocal("Nave inimiga destruída! Órbita mais segura.", "Enemy guard destroyed! Orbit cleared."));
                            }
                            break;
                        }
                    }

                    if (hit)
                    {
                        SafeDestroy(bolt.Go);
                        _activeLasers.RemoveAt(i);
                    }
                }
                else
                {
                    if ((playerPos - pos).sqrMagnitude <= 11.5f)
                    {
                        if (_spawnGraceTimer <= 0f)
                        {
                            _playerShieldHp = Mathf.Max(0f, _playerShieldHp - bolt.Damage);
                            _cameraShakeTimer = 0.16f;
                            _cameraShakePower = 0.25f;
                            if (_playerShieldHp <= 0f)
                            {
                                _playerShieldHp = PlayerShieldMaxHp;
                                if (_shieldAlertCooldown <= 0f)
                                {
                                    _shieldAlertCooldown = 8.0f;
                                    OnToastMessage?.Invoke(TLocal("Escudos recarregados em emergência! Afaste-se ou destrua os guardas!", "Emergency shield recharge! Evade or destroy enemy guards!"));
                                }
                            }
                        }
                        SafeDestroy(bolt.Go);
                        _activeLasers.RemoveAt(i);
                    }
                }
            }
        }

        private void ClearActiveLasers()
        {
            for (int i = 0; i < _activeLasers.Count; i++)
            {
                if (_activeLasers[i].Go != null) SafeDestroy(_activeLasers[i].Go);
            }
            _activeLasers.Clear();
        }

        // =====================================================================
        // ENTRADA NOS PLANETAS ([F]) + INTERIOR MOCK ("EM BREVE" EM 7 IDIOMAS)
        // + COLONIZAÇÃO EXCLUSIVA COM A NAVE GOTA (mothership_droplet_flight)
        // =====================================================================

        private void HandlePlanetEntryRequest(CelestialBodyPhysicsState body)
        {
            if (body == null) return;

            // Planetas com mapa jogável já implementado entram no fluxo padrão
            if (IsPlayableMappedPlanet(body.BodyId))
            {
                OnRequestLandOrConquerPlanet?.Invoke(body.BodyId);
                return;
            }

            // Demais planetas do cosmos abrem o Interior Mock 3D ("Em breve" em todos os 7 idiomas)
            OpenMockPlanetInterior(body);
        }

        private static bool IsPlayableMappedPlanet(string planetId)
        {
            if (string.IsNullOrEmpty(planetId)) return false;
            return string.Equals(planetId, "khar-dun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planetId, "khardun", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planetId, "vael-mora", StringComparison.OrdinalIgnoreCase)
                || string.Equals(planetId, "vaelmora", StringComparison.OrdinalIgnoreCase);
        }

        private void OpenMockPlanetInterior(CelestialBodyPhysicsState body)
        {
            IsInsideMockPlanet = true;
            ActiveMockPlanetId = body.BodyId;
            ActiveMockPlanetName = body.Name;
            _dropletColonizeAnimTime = -1f;
            _mockColonizedThisVisit = _session?.PlanetConquest?.GetRecord(body.BodyId)?.IsConquered ?? false;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(false);

            BuildMockPlanetScene(body);
            EnsureMockOverlayUi();
            RefreshMockOverlayTexts();

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.Flex;

            if (_flightCamera != null)
            {
                _flightCamera.transform.position = MockPlanetOriginOffset + new Vector3(0f, 11f, -24f);
                _flightCamera.transform.LookAt(MockPlanetOriginOffset + new Vector3(0f, 3.2f, 0f), Vector3.up);
                _flightCamera.fieldOfView = 62f;
            }

            OnToastMessage?.Invoke($"{body.Name} — {GetComingSoonText()}");
        }

        public void ExitMockPlanetInterior()
        {
            if (!IsInsideMockPlanet) return;
            IsInsideMockPlanet = false;
            ActiveMockPlanetId = null;
            ActiveMockPlanetName = null;
            _dropletColonizeAnimTime = -1f;

            if (_mockPlanetRoot != null)
            {
                SafeDestroy(_mockPlanetRoot);
                _mockPlanetRoot = null;
                _dropletColonizerObj = null;
            }

            if (_mockOverlayRoot != null)
                _mockOverlayRoot.style.display = DisplayStyle.None;

            if (_worldRoot != null)
                _worldRoot.gameObject.SetActive(IsActive);

            SnapCameraBehindShip();
            RefreshConquestRings();
            OnToastMessage?.Invoke(TLocal("Retornou ao Espaço 3D na Nave Base.", "Returned to 3D Space in the Base Ship."));
        }

        private void BuildMockPlanetScene(CelestialBodyPhysicsState body)
        {
            if (_mockPlanetRoot != null)
                SafeDestroy(_mockPlanetRoot);

            _mockPlanetRoot = new GameObject($"MockPlanetInterior_{body.BodyId}");
            _mockPlanetRoot.transform.SetParent(transform, false);
            _mockPlanetRoot.transform.position = MockPlanetOriginOffset;

            Color themeTint = Color.HSVToRGB((Mathf.Abs(body.VisualPlanetIndex) * 0.137f) % 1f, 0.36f, 0.42f);

            // Plataforma circular planetária mock
            var ground = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ground.name = "MockPlanetSurfacePad";
            SafeDestroy(ground.GetComponent<Collider>());
            ground.transform.SetParent(_mockPlanetRoot.transform, false);
            ground.transform.localPosition = new Vector3(0f, -0.5f, 0f);
            ground.transform.localScale = new Vector3(44f, 0.5f, 44f);
            var gMr = ground.GetComponent<MeshRenderer>();
            if (gMr != null && _litTemplate != null)
            {
                var mat = new Material(_litTemplate);
                mat.SetColor("_BaseColor", themeTint);
                gMr.sharedMaterial = mat;
            }

            // Anel holográfico de pouso / setor em construção
            BuildRingLine(_mockPlanetRoot.transform, "MockLandingRing", 11.5f, new Color(0.22f, 0.90f, 1.00f, 0.80f), 0.22f);

            // Luz direcional dedicada do ambiente mock
            var lightGo = new GameObject("MockPlanetSunLight");
            lightGo.transform.SetParent(_mockPlanetRoot.transform, false);
            lightGo.transform.localRotation = Quaternion.Euler(42f, -35f, 0f);
            var dirLight = lightGo.AddComponent<Light>();
            dirLight.type = LightType.Directional;
            dirLight.color = Color.Lerp(Color.white, themeTint, 0.30f);
            dirLight.intensity = 1.65f;

            // Se já colonizado, já exibe a Nave Gota pousada no setor
            if (_mockColonizedThisVisit)
                SpawnDropletColonizerShip(landedImmediately: true);
        }

        private void SpawnDropletColonizerShip(bool landedImmediately)
        {
            if (_mockPlanetRoot == null) return;
            if (_dropletColonizerObj != null) SafeDestroy(_dropletColonizerObj);

            // A nave em forma de gota (mothership_droplet_flight) é usada EXCLUSIVAMENTE na colonização de planetas!
            var prefab = Resources.Load<GameObject>("Models/Ships/mothership_droplet_flight");
            _dropletColonizerObj = new GameObject("DropletColonizationShip");
            _dropletColonizerObj.transform.SetParent(_mockPlanetRoot.transform, false);
            _dropletColonizerObj.transform.localPosition = landedImmediately
                ? new Vector3(0f, 3.2f, 0f)
                : new Vector3(0f, 38f, 0f);

            if (prefab != null)
            {
                var model = Instantiate(prefab, _dropletColonizerObj.transform);
                model.transform.localPosition = Vector3.zero;
                model.transform.localRotation = prefab.transform.localRotation;
                FitAndCenterVisualModel(model, 4.2f);
                foreach (var c in model.GetComponentsInChildren<Collider>(true)) SafeDestroy(c);
            }
            else
            {
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                SafeDestroy(fallback.GetComponent<Collider>());
                fallback.transform.SetParent(_dropletColonizerObj.transform, false);
                fallback.transform.localScale = new Vector3(3.0f, 5.2f, 3.0f);
                var mr = fallback.GetComponent<MeshRenderer>();
                if (mr != null && _litTemplate != null)
                {
                    var mat = new Material(_litTemplate);
                    mat.SetColor("_BaseColor", new Color(0.84f, 0.92f, 1.00f));
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", new Color(0.24f, 0.85f, 1.00f) * 0.9f);
                    mr.sharedMaterial = mat;
                }
            }
        }

        private void TriggerDropletColonization()
        {
            if (!IsInsideMockPlanet || _mockColonizedThisVisit) return;
            _mockColonizedThisVisit = true;
            if (!string.IsNullOrEmpty(ActiveMockPlanetId))
                _colonizedMockPlanets.Add(ActiveMockPlanetId);
            _dropletColonizeAnimTime = 0f;

            SpawnDropletColonizerShip(landedImmediately: false);

            // Remove guardas inimigos remanescentes deste planeta no mapa espacial
            for (int i = 0; i < _enemyGuards.Count; i++)
            {
                var g = _enemyGuards[i];
                if (g.IsAlive && string.Equals(g.PlanetId, ActiveMockPlanetId, StringComparison.OrdinalIgnoreCase))
                {
                    g.IsAlive = false;
                    if (g.Root != null)
                    {
                        SafeDestroy(g.Root.gameObject);
                        g.Root = null;
                    }
                }
            }

            RefreshMockOverlayTexts();
            OnToastMessage?.Invoke(TLocal(
                $"Nave Gota descendo para colonizar {ActiveMockPlanetName}!",
                $"Droplet Ship descending to colonize {ActiveMockPlanetName}!"));
        }

        private void TickMockPlanetInterior(float dt)
        {
            // Animação de descida da Nave Gota de colonização
            if (_dropletColonizerObj != null)
            {
                if (_dropletColonizeAnimTime >= 0f && _dropletColonizeAnimTime < 2.2f)
                {
                    _dropletColonizeAnimTime += dt;
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_dropletColonizeAnimTime / 2.2f));
                    _dropletColonizerObj.transform.localPosition = Vector3.Lerp(
                        new Vector3(0f, 38f, 0f),
                        new Vector3(0f, 3.2f, 0f),
                        t);
                }
                _dropletColonizerObj.transform.Rotate(Vector3.up, dt * 16f, Space.Self);
            }

            // Câmera orbital suave ao redor do setor mock do planeta
            if (_flightCamera != null)
            {
                float angle = Time.unscaledTime * 0.22f;
                Vector3 camPos = MockPlanetOriginOffset + new Vector3(
                    Mathf.Sin(angle) * 24f,
                    10.5f,
                    -Mathf.Cos(angle) * 24f);
                _flightCamera.transform.position = camPos;
                _flightCamera.transform.LookAt(MockPlanetOriginOffset + new Vector3(0f, 3.2f, 0f), Vector3.up);
            }

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.fKey.wasPressedThisFrame || kb.escapeKey.wasPressedThisFrame)
                    ExitMockPlanetInterior();
                else if (kb.cKey.wasPressedThisFrame && !_mockColonizedThisVisit)
                    TriggerDropletColonization();
            }
        }

        private void EnsureMockOverlayUi()
        {
            if (_mockOverlayRoot != null) return;

            var docGo = new GameObject("MockPlanetInteriorOverlay");
            docGo.transform.SetParent(transform, false);
            _mockOverlayDoc = docGo.AddComponent<UIDocument>();
            _mockOverlayDoc.sortingOrder = 140;

            var panelSettings = Resources.Load<PanelSettings>("UI/RuntimePanelSettings")
                             ?? ScriptableObject.CreateInstance<PanelSettings>();
            _mockOverlayDoc.panelSettings = panelSettings;

            var root = _mockOverlayDoc.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;

            _mockOverlayRoot = new VisualElement();
            _mockOverlayRoot.style.position = Position.Absolute;
            _mockOverlayRoot.style.left = 0;
            _mockOverlayRoot.style.right = 0;
            _mockOverlayRoot.style.top = 0;
            _mockOverlayRoot.style.bottom = 0;
            _mockOverlayRoot.style.justifyContent = Justify.FlexEnd;
            _mockOverlayRoot.style.alignItems = Align.Center;
            _mockOverlayRoot.style.paddingBottom = 42;
            _mockOverlayRoot.pickingMode = PickingMode.Ignore;
            root.Add(_mockOverlayRoot);

            var card = new VisualElement();
            card.style.width = 580;
            card.style.paddingLeft = 26;
            card.style.paddingRight = 26;
            card.style.paddingTop = 20;
            card.style.paddingBottom = 20;
            card.style.backgroundColor = new Color(0.04f, 0.07f, 0.14f, 0.92f);
            card.style.borderTopWidth = 2;
            card.style.borderBottomWidth = 2;
            card.style.borderLeftWidth = 2;
            card.style.borderRightWidth = 2;
            Color border = new Color(0.22f, 0.88f, 1.00f, 0.85f);
            card.style.borderTopColor = border;
            card.style.borderBottomColor = border;
            card.style.borderLeftColor = border;
            card.style.borderRightColor = border;
            card.style.borderTopLeftRadius = 10;
            card.style.borderTopRightRadius = 10;
            card.style.borderBottomLeftRadius = 10;
            card.style.borderBottomRightRadius = 10;
            card.style.alignItems = Align.Center;
            _mockOverlayRoot.Add(card);

            _mockComingSoonBadge = new Label();
            _mockComingSoonBadge.style.fontSize = 18;
            _mockComingSoonBadge.style.unityFontStyleAndWeight = FontStyle.Bold;
            _mockComingSoonBadge.style.color = new Color(1.00f, 0.84f, 0.28f);
            _mockComingSoonBadge.style.backgroundColor = new Color(0.28f, 0.19f, 0.04f, 0.90f);
            _mockComingSoonBadge.style.paddingLeft = 18;
            _mockComingSoonBadge.style.paddingRight = 18;
            _mockComingSoonBadge.style.paddingTop = 5;
            _mockComingSoonBadge.style.paddingBottom = 5;
            _mockComingSoonBadge.style.borderTopLeftRadius = 6;
            _mockComingSoonBadge.style.borderTopRightRadius = 6;
            _mockComingSoonBadge.style.borderBottomLeftRadius = 6;
            _mockComingSoonBadge.style.borderBottomRightRadius = 6;
            _mockComingSoonBadge.style.marginBottom = 10;
            card.Add(_mockComingSoonBadge);

            _mockTitleLabel = new Label();
            _mockTitleLabel.style.fontSize = 24;
            _mockTitleLabel.style.unityFontStyleAndWeight = FontStyle.Bold;
            _mockTitleLabel.style.color = Color.white;
            _mockTitleLabel.style.marginBottom = 6;
            card.Add(_mockTitleLabel);

            _mockSubtitleLabel = new Label();
            _mockSubtitleLabel.style.fontSize = 14;
            _mockSubtitleLabel.style.color = new Color(0.78f, 0.88f, 0.96f);
            _mockSubtitleLabel.style.whiteSpace = WhiteSpace.Normal;
            _mockSubtitleLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            _mockSubtitleLabel.style.marginBottom = 16;
            card.Add(_mockSubtitleLabel);

            var btnRow = new VisualElement();
            btnRow.style.flexDirection = FlexDirection.Row;
            btnRow.style.justifyContent = Justify.Center;
            card.Add(btnRow);

            _mockColonizeBtn = new Button(TriggerDropletColonization);
            _mockColonizeBtn.style.height = 38;
            _mockColonizeBtn.style.paddingLeft = 18;
            _mockColonizeBtn.style.paddingRight = 18;
            _mockColonizeBtn.style.marginRight = 12;
            _mockColonizeBtn.style.backgroundColor = new Color(0.14f, 0.56f, 0.44f, 0.96f);
            _mockColonizeBtn.style.color = Color.white;
            _mockColonizeBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btnRow.Add(_mockColonizeBtn);

            _mockReturnBtn = new Button(ExitMockPlanetInterior);
            _mockReturnBtn.style.height = 38;
            _mockReturnBtn.style.paddingLeft = 18;
            _mockReturnBtn.style.paddingRight = 18;
            _mockReturnBtn.style.backgroundColor = new Color(0.16f, 0.30f, 0.52f, 0.96f);
            _mockReturnBtn.style.color = Color.white;
            _mockReturnBtn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btnRow.Add(_mockReturnBtn);

            _mockOverlayRoot.style.display = DisplayStyle.None;
        }

        private void RefreshMockOverlayTexts()
        {
            if (_mockOverlayRoot == null) return;

            string comingSoon = GetComingSoonText();
            _mockComingSoonBadge.text = $"✦  {comingSoon.ToUpperInvariant()}  ✦";
            _mockTitleLabel.text = ActiveMockPlanetName ?? "PLANETA";
            _mockSubtitleLabel.text = _mockColonizedThisVisit
                ? TLocal(
                    $"{comingSoon} — Cenário interno em desenvolvimento. Nave Gota de colonização estabelecida em órbita.",
                    $"{comingSoon} — Planet interior map under construction. Droplet colonization ship deployed.")
                : TLocal(
                    $"{comingSoon} — O mapa interno deste planeta ainda não foi criado. Você já pode testar a colonização com a Nave Gota!",
                    $"{comingSoon} — This planet's interior map has not been built yet. You can already deploy the Droplet Ship to colonize!");

            _mockColonizeBtn.text = _mockColonizedThisVisit
                ? TLocal("✓ PLANETA COLONIZADO (NAVE GOTA)", "✓ PLANET COLONIZED (DROPLET SHIP)")
                : TLocal("[C] COLONIZAR (NAVE GOTA)", "[C] COLONIZE (DROPLET SHIP)");
            _mockColonizeBtn.SetEnabled(!_mockColonizedThisVisit);

            _mockReturnBtn.text = TLocal("[F / ESC] VOLTAR AO ESPAÇO", "[F / ESC] RETURN TO SPACE");
        }

        private static string GetComingSoonText()
        {
            return LocalizationCatalog.T("Em breve", "Coming soon", GameSettingsManager.CurrentLanguage);
        }

        private static string TLocal(string ptBr, string en)
        {
            return LocalizationCatalog.T(ptBr, en, GameSettingsManager.CurrentLanguage);
        }
    }
}
