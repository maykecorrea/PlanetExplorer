using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Monsters
{
    /// <summary>
    /// Ator 3D do Monstro Jackpot ("Coletor Dourado", modelo 4.zip -> <c>monster_jackpot_goblin</c>):
    /// - Abre um portal dourado, pula de dentro dele para o mundo e fecha o portal;
    /// - Fica parado até levar dano ou o jogador chegar perto;
    /// - Nunca ataca: apenas apanha e foge inteligentemente desviando de paredes;
    /// - Timer visível de 1 minuto (HUD discreto padrão AAA, sem poluir a tela);
    /// - Solta loot proporcional ao dano no chão enquanto apanha (via <see cref="WorldLootDropManager"/>);
    /// - Se morrer dentro de 1 minuto: explosão de Jackpot (muito SOB, minerais, poções e itens raros);
    /// - Se o minuto acabar: abre novo portal dourado, pula para dentro e escapa.
    /// Implementa <see cref="IWorldCombatTarget"/> para funcionar em todos os mapas jogáveis.
    /// </summary>
    public sealed class JackpotGoblinRuntimeActor : MonoBehaviour, IWorldCombatTarget
    {
        // Chave = Scene (struct comparável por handle em 6.3 e 6.7); não usa scene.handle (SceneHandle no 6.7 não converte para int).
        private static readonly Dictionary<Scene, JackpotGoblinRuntimeActor> ActiveByScene =
            new Dictionary<Scene, JackpotGoblinRuntimeActor>(4);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticRegistry()
        {
            ActiveByScene.Clear();
        }

        public static JackpotGoblinRuntimeActor ActiveInScene(Scene scene)
        {
            if (!scene.IsValid()) return null;
            return ActiveByScene.TryGetValue(scene, out var a) && a != null ? a : null;
        }

        public static JackpotGoblinRuntimeActor ActiveAny()
        {
            foreach (var kv in ActiveByScene)
                if (kv.Value != null && kv.Value.Alive)
                    return kv.Value;
            return null;
        }

        // ===== IWorldCombatTarget =====
        public string SpawnId { get; private set; }
        public string SpeciesId => JackpotGoblinRules.SpeciesId;
        public string DisplayName => _isEnglish ? JackpotGoblinRules.DisplayNameEn : JackpotGoblinRules.DisplayNamePt;
        public int Level { get; private set; } = 1;
        public bool IsMiniBoss => false;
        public bool IsFinalBoss => false;
        public bool IsBoss => false;
        public MonsterCombatRank Rank => MonsterCombatRank.General;
        public bool Alive { get; set; } = true;
        public float Hp { get; set; }
        public float MaxHp { get; private set; }
        public float Defense => 4f;
        public float VisualHeightMeters => JackpotGoblinRules.TargetHeightMeters;
        public int BossPhase { get; set; }
        public Vector3 WorldPosition => transform.position;
        public Vector3 HomePosition => _landingPos;
        public Transform Transform => transform;
        public List<ActiveStatusEffect> Statuses { get; } = new List<ActiveStatusEffect>(4);

        // ===== Estado do Jackpot =====
        public JackpotGoblinPhase Phase { get; private set; } = JackpotGoblinPhase.Emerging;
        public float RemainingSeconds { get; private set; } = JackpotGoblinRules.DurationSeconds;
        public bool IsTargetable => Alive && Phase != JackpotGoblinPhase.Escaping && Phase != JackpotGoblinPhase.Escaped && Phase != JackpotGoblinPhase.Dead;

        public event Action<JackpotGoblinRuntimeActor, int> OnDamaged;
        public event Action<JackpotGoblinRuntimeActor> OnKilled;
        public event Action<JackpotGoblinRuntimeActor> OnEscaped;

        private Transform _visualPivot;
        private Transform _heroTransform;
        private Func<Vector3, float, float> _groundYSampler;
        private Func<Vector3, bool> _walkableCheck;
        private Action<string, float> _toastCallback;
        private bool _isEnglish;
        private Scene _registeredScene;
        private bool _registered;
        private int _lootSeed;
        private int _milestonesDropped;

        private Vector3 _portalOriginPos;
        private Vector3 _landingPos;
        private Vector3 _escapePortalPos;
        private Vector3 _fleeDir = Vector3.forward;
        private float _phaseClock;
        private float _animClock;
        private float _hitFlashTimer;
        private float _stumbleTimer;
        private float _trailSparkTimer;
        private bool _urgentNotified;
        private Light _beaconLight;
        private ParticleSystem _fleeTrail;

        // Estilos leves em cache para o indicador AAA de 1 minuto
        private static GUIStyle _titleStyle;
        private static GUIStyle _timerStyle;
        private static GUIStyle _subStyle;
        private static Texture2D _whiteTex;

        public static JackpotGoblinRuntimeActor SpawnInScene(
            Scene scene,
            Vector3 landingPos,
            Transform heroTransform,
            int mapLevel,
            Func<Vector3, float, float> groundYSampler,
            Func<Vector3, bool> walkableCheck,
            Action<string, float> toastCallback,
            bool isEnglish)
        {
            if (!scene.IsValid()) return null;
            var existing = ActiveInScene(scene);
            if (existing != null && existing.Alive) return existing;

            var root = new GameObject("JackpotGoblin_ColetorDourado");
            SceneManager.MoveGameObjectToScene(root, scene);

            var actor = root.AddComponent<JackpotGoblinRuntimeActor>();
            actor.Initialize(scene, landingPos, heroTransform, mapLevel, groundYSampler, walkableCheck, toastCallback, isEnglish);
            return actor;
        }

        private void Initialize(
            Scene scene,
            Vector3 landingPos,
            Transform heroTransform,
            int mapLevel,
            Func<Vector3, float, float> groundYSampler,
            Func<Vector3, bool> walkableCheck,
            Action<string, float> toastCallback,
            bool isEnglish)
        {
            _registeredScene = scene;
            _registered = true;
            ActiveByScene[scene] = this;

            Level = Mathf.Max(1, mapLevel);
            MaxHp = JackpotGoblinRules.ComputeMaxHpForLevel(Level);
            Hp = MaxHp;
            Alive = true;
            SpawnId = "jackpot_" + System.Environment.TickCount;
            _lootSeed = unchecked(System.Environment.TickCount ^ Mathf.RoundToInt(landingPos.x * 37f) ^ Mathf.RoundToInt(landingPos.z * 71f));
            _heroTransform = heroTransform;
            _groundYSampler = groundYSampler;
            _walkableCheck = walkableCheck;
            _toastCallback = toastCallback;
            _isEnglish = isEnglish;
            RemainingSeconds = JackpotGoblinRules.DurationSeconds;

            float groundY = SampleGround(landingPos, landingPos.y);
            _landingPos = new Vector3(landingPos.x, groundY, landingPos.z);

            Vector3 toHero = heroTransform != null ? (heroTransform.position - _landingPos) : Vector3.forward;
            toHero.y = 0f;
            if (toHero.sqrMagnitude < 0.01f) toHero = Vector3.forward;
            toHero.Normalize();

            // Portal abre 2,6 m atrás do ponto de pouso e o monstro salta para fora dele
            _portalOriginPos = _landingPos - toHero * 2.6f;
            _portalOriginPos.y = SampleGround(_portalOriginPos, groundY);
            transform.position = _portalOriginPos;
            transform.rotation = Quaternion.LookRotation(toHero, Vector3.up);
            _fleeDir = -toHero;

            BuildModelAndAura();

            // Abre o Portal Dourado de entrada!
            GoldenJackpotPortalVfx.Spawn(_portalOriginPos, Quaternion.LookRotation(toHero, Vector3.up), holdSeconds: 1.05f, scale: 1.05f);
            SfxBus.RaiseChestOpened(_landingPos, super: true);

            string msg = _isEnglish
                ? "✦ GOLDEN PORTAL OPENED! Gilded Collector appeared — 60s to hunt it for JACKPOT loot!"
                : "✦ PORTAL DOURADO ABERTO! Coletor Dourado apareceu — 60s para caçá-lo e levar o JACKPOT!";
            _toastCallback?.Invoke(msg, 4.5f);
            SfxBus.RaiseCheckpointBanner(msg);

            Phase = JackpotGoblinPhase.Emerging;
            _phaseClock = 0f;
        }

        private void BuildModelAndAura()
        {
            var pivotGo = new GameObject("VisualPivot");
            pivotGo.transform.SetParent(transform, false);
            _visualPivot = pivotGo.transform;

            var prefab = Resources.Load<GameObject>(JackpotGoblinRules.ModelResourcePath);
            if (prefab != null)
            {
                var inst = Instantiate(prefab, _visualPivot);
                inst.name = JackpotGoblinRules.AssetId;
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                ApplyJackpotPbrTextures(inst);
                HeroRuntimeSpawnAndLocomotion.ScaleUprightToTargetHeight(inst.transform, JackpotGoblinRules.TargetHeightMeters);
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    if (col != null) col.isTrigger = true;
            }
            else
            {
                // Fallback seguro caso Resources não esteja empacotado em teste unitário
                var fallback = GameObject.CreatePrimitive(PrimitiveType.Capsule);
                fallback.transform.SetParent(_visualPivot, false);
                fallback.transform.localPosition = Vector3.up * 0.8f;
                Destroy(fallback.GetComponent<Collider>());
                var rend = fallback.GetComponent<MeshRenderer>();
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                if (sh != null && rend != null)
                {
                    var m = new Material(sh);
                    if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(0.85f, 0.72f, 0.95f));
                    rend.sharedMaterial = m;
                }
            }

            // Collider trigger para clique/seleção de alvo
            var hitCol = gameObject.AddComponent<CapsuleCollider>();
            hitCol.isTrigger = true;
            hitCol.center = new Vector3(0f, JackpotGoblinRules.TargetHeightMeters * 0.5f, 0f);
            hitCol.radius = JackpotGoblinRules.CollisionRadiusMeters;
            hitCol.height = JackpotGoblinRules.TargetHeightMeters;

            // Luz dourada discreta para leitura rápida no cenário
            var lightGo = new GameObject("JackpotGoldenBeacon");
            lightGo.transform.SetParent(transform, false);
            lightGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            _beaconLight = lightGo.AddComponent<Light>();
            _beaconLight.type = LightType.Point;
            _beaconLight.color = new Color(1.0f, 0.82f, 0.25f);
            _beaconLight.intensity = 3.2f;
            _beaconLight.range = 7.5f;
            _beaconLight.shadows = LightShadows.None;

            // Partículas douradas de rastro durante a fuga
            var psGo = new GameObject("JackpotCoinTrailVfx");
            psGo.transform.SetParent(transform, false);
            psGo.transform.localPosition = new Vector3(0f, 0.75f, 0f);
            _fleeTrail = psGo.AddComponent<ParticleSystem>();
            var main = _fleeTrail.main;
            main.loop = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 1.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.88f, 0.26f, 1f),
                new Color(1.00f, 0.68f, 0.10f, 0.9f));
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            var em = _fleeTrail.emission;
            em.rateOverTime = 10f;
            var psr = psGo.GetComponent<ParticleSystemRenderer>();
            var unlit = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default");
            if (unlit != null)
            {
                psr.material = new Material(unlit);
                if (psr.material.HasProperty("_BaseColor")) psr.material.SetColor("_BaseColor", new Color(1f, 0.86f, 0.28f, 1f));
            }
        }

        private static void ApplyJackpotPbrTextures(GameObject go)
        {
            var alb = Resources.Load<Texture2D>(JackpotGoblinRules.TexturePrefix + "_albedo");
            var nrm = Resources.Load<Texture2D>(JackpotGoblinRules.TexturePrefix + "_normal");
            var ms = Resources.Load<Texture2D>(JackpotGoblinRules.TexturePrefix + "_metallic_smoothness");
            if (alb == null && nrm == null) return;

            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return;

            var mat = new Material(sh) { name = "Mat_JackpotGoblin_PBR", enableInstancing = true };
            if (alb != null && mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
            if (alb != null && mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", alb);
            if (nrm != null && mat.HasProperty("_BumpMap"))
            {
                mat.SetTexture("_BumpMap", nrm);
                if (mat.HasProperty("_BumpScale")) mat.SetFloat("_BumpScale", 1.1f);
                mat.EnableKeyword("_NORMALMAP");
            }
            if (ms != null && mat.HasProperty("_MetallicGlossMap"))
            {
                mat.SetTexture("_MetallicGlossMap", ms);
                mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1.0f);
                if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
            }
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);

            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                r.sharedMaterial = mat;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _animClock += dt;
            if (_hitFlashTimer > 0f) _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
            if (_stumbleTimer > 0f) _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);

            switch (Phase)
            {
                case JackpotGoblinPhase.Emerging:
                    TickEmerging(dt);
                    break;
                case JackpotGoblinPhase.IdleWaiting:
                    TickCountdown(dt);
                    TickIdleWaiting(dt);
                    break;
                case JackpotGoblinPhase.Fleeing:
                    TickCountdown(dt);
                    TickFleeing(dt);
                    break;
                case JackpotGoblinPhase.Escaping:
                    TickEscaping(dt);
                    break;
                case JackpotGoblinPhase.Dead:
                    TickDeath(dt);
                    break;
            }
        }

        private void TickEmerging(float dt)
        {
            _phaseClock += dt;
            float t = Mathf.Clamp01(_phaseClock / JackpotGoblinRules.PortalJumpSeconds);
            Vector3 p = Vector3.Lerp(_portalOriginPos, _landingPos, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 1.45f; // salto parabólico saindo do portal!
            transform.position = p;

            if (_visualPivot != null)
            {
                float s = Mathf.Lerp(0.35f, 1.0f, Mathf.Min(1f, t * 2.2f));
                _visualPivot.localScale = Vector3.one * s;
                _visualPivot.localRotation = Quaternion.Euler(Mathf.Lerp(20f, 0f, t), 0f, 0f);
            }

            if (t >= 1f)
            {
                transform.position = _landingPos;
                if (_visualPivot != null)
                {
                    _visualPivot.localScale = Vector3.one;
                    _visualPivot.localRotation = Quaternion.identity;
                }
                Phase = JackpotGoblinPhase.IdleWaiting;
                _phaseClock = 0f;
            }
        }

        private void TickCountdown(float dt)
        {
            if (!Alive) return;
            RemainingSeconds = Mathf.Max(0f, RemainingSeconds - dt);

            if (!_urgentNotified && RemainingSeconds <= JackpotGoblinRules.UrgentWarningSeconds)
            {
                _urgentNotified = true;
                string warn = _isEnglish
                    ? "✦ 10 seconds left! The Gilded Collector is preparing its escape portal!"
                    : "✦ Faltam 10 segundos! O Coletor Dourado vai abrir o portal de fuga!";
                _toastCallback?.Invoke(warn, 2.8f);
            }

            if (RemainingSeconds <= 0f)
            {
                BeginEscapePortal();
            }
        }

        private void TickIdleWaiting(float dt)
        {
            // Fica parado respirando / sacudindo a mochila até apanhar ou o herói chegar perto
            if (_visualPivot != null)
            {
                float bob = Mathf.Sin(_animClock * 3.4f) * 0.045f;
                float sway = Mathf.Sin(_animClock * 1.9f) * 4.5f;
                _visualPivot.localPosition = new Vector3(0f, bob, 0f);
                _visualPivot.localRotation = Quaternion.Euler(0f, sway, Mathf.Sin(_animClock * 3.4f) * 2.0f);
            }

            if (_heroTransform != null)
            {
                Vector3 d = _heroTransform.position - transform.position;
                d.y = 0f;
                if (d.magnitude <= JackpotGoblinRules.AlertProximityRadiusMeters)
                {
                    TriggerFlee();
                }
            }
        }

        private void TriggerFlee()
        {
            if (Phase == JackpotGoblinPhase.IdleWaiting)
            {
                Phase = JackpotGoblinPhase.Fleeing;
                _phaseClock = 0f;
                if (_fleeTrail != null)
                {
                    var em = _fleeTrail.emission;
                    em.rateOverTime = 28f;
                }
                string msg = _isEnglish
                    ? "✦ The Gilded Collector spotted you and started running! Chase it!"
                    : "✦ O Coletor Dourado saiu em disparada! Corra atrás dele!";
                _toastCallback?.Invoke(msg, 2.6f);
            }
        }

        private void TickFleeing(float dt)
        {
            Vector3 pos = transform.position;
            Vector3 heroPos = _heroTransform != null ? _heroTransform.position : (pos - _fleeDir * 8f);

            var best = JackpotGoblinRules.ChooseBestFleeDirection(
                pos.x, pos.z,
                heroPos.x, heroPos.z,
                _fleeDir.x, _fleeDir.z,
                IsWalkableXZ);

            Vector3 desired = new Vector3(best.dx, 0f, best.dz);
            if (desired.sqrMagnitude > 0.001f)
            {
                desired.Normalize();
                _fleeDir = Vector3.Slerp(_fleeDir, desired, Mathf.Clamp01(dt * 7.5f));
                _fleeDir.y = 0f;
                if (_fleeDir.sqrMagnitude > 0.001f) _fleeDir.Normalize();
            }

            float speed = JackpotGoblinRules.FleeSpeedMetersPerSecond * (_stumbleTimer > 0f ? 0.55f : 1.0f);
            Vector3 next = pos + _fleeDir * (speed * dt);
            if (IsWalkableXZ(next.x, next.z))
            {
                next.y = SampleGround(next, pos.y);
                transform.position = next;
            }
            else
            {
                // Fallback lateral caso encoste em quina estreita
                Vector3 side = new Vector3(-_fleeDir.z, 0f, _fleeDir.x);
                Vector3 alt1 = pos + side * (speed * dt * 0.8f);
                Vector3 alt2 = pos - side * (speed * dt * 0.8f);
                if (IsWalkableXZ(alt1.x, alt1.z))
                {
                    alt1.y = SampleGround(alt1, pos.y);
                    transform.position = alt1;
                    _fleeDir = side;
                }
                else if (IsWalkableXZ(alt2.x, alt2.z))
                {
                    alt2.y = SampleGround(alt2, pos.y);
                    transform.position = alt2;
                    _fleeDir = -side;
                }
            }

            if (_fleeDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_fleeDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 12f));
            }

            // Animação procedural viva de corrida saltitante + recuo de dano
            if (_visualPivot != null)
            {
                float hop = Mathf.Abs(Mathf.Sin(_animClock * 11.5f)) * 0.19f;
                float roll = Mathf.Sin(_animClock * 11.5f) * 8.5f;
                float pitch = 11f + (_hitFlashTimer > 0f ? -16f : 0f);
                _visualPivot.localPosition = new Vector3(0f, hop, 0f);
                _visualPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);
            }

            // Pulso da luz dourada
            if (_beaconLight != null)
            {
                _beaconLight.intensity = 3.0f + Mathf.Sin(_animClock * 8f) * 0.6f + (_hitFlashTimer > 0f ? 2.5f : 0f);
            }

            _trailSparkTimer += dt;
            if (_trailSparkTimer >= 0.45f)
            {
                _trailSparkTimer = 0f;
            }
        }

        private void BeginEscapePortal()
        {
            if (Phase == JackpotGoblinPhase.Escaping || Phase == JackpotGoblinPhase.Dead) return;
            Phase = JackpotGoblinPhase.Escaping;
            _phaseClock = 0f;
            _landingPos = transform.position;
            Vector3 fwd = transform.forward;
            fwd.y = 0f;
            if (fwd.sqrMagnitude < 0.01f) fwd = Vector3.forward;
            fwd.Normalize();
            _escapePortalPos = _landingPos + fwd * 2.5f;
            _escapePortalPos.y = SampleGround(_escapePortalPos, _landingPos.y);

            GoldenJackpotPortalVfx.Spawn(_escapePortalPos, Quaternion.LookRotation(-fwd, Vector3.up), holdSeconds: 1.0f, scale: 1.05f);
            SfxBus.RaiseChestOpened(_escapePortalPos, super: false);
        }

        private void TickEscaping(float dt)
        {
            _phaseClock += dt;
            float t = Mathf.Clamp01(_phaseClock / JackpotGoblinRules.PortalJumpSeconds);
            Vector3 p = Vector3.Lerp(_landingPos, _escapePortalPos, t);
            p.y += Mathf.Sin(t * Mathf.PI) * 1.35f;
            transform.position = p;

            if (_visualPivot != null)
            {
                float s = Mathf.Lerp(1.0f, 0.1f, Mathf.Pow(t, 1.8f));
                _visualPivot.localScale = Vector3.one * s;
            }

            if (t >= 1f)
            {
                Alive = false;
                Phase = JackpotGoblinPhase.Escaped;
                string msg = _isEnglish
                    ? "✦ The Gilded Collector escaped through the golden portal!"
                    : "✦ O Coletor Dourado escapou pelo portal dourado!";
                _toastCallback?.Invoke(msg, 3.5f);
                OnEscaped?.Invoke(this);
                Destroy(gameObject, 0.2f);
            }
        }

        private void TickDeath(float dt)
        {
            _phaseClock += dt;
            float t = Mathf.Clamp01(_phaseClock / 1.15f);
            if (_visualPivot != null)
            {
                _visualPivot.localPosition = new Vector3(0f, -0.35f * t, 0f);
                _visualPivot.localRotation = Quaternion.Euler(82f * t, 0f, 18f * t);
                _visualPivot.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, Mathf.Max(0f, (t - 0.55f) / 0.45f));
            }
            if (_beaconLight != null) _beaconLight.intensity = Mathf.Lerp(7f, 0f, t);
            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }

        public void ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc = null)
        {
            ApplyDamage(rawDamage, isCrit);
        }

        public void ResetBossEncounterState() { }

        public int ApplyDamage(int rawDamage, bool isCrit = false)
        {
            if (!IsTargetable) return 0;
            int dealt = Mathf.Max(1, rawDamage);
            float hpBefore = Hp;
            Hp = Mathf.Max(0f, Hp - dealt);
            _hitFlashTimer = 0.22f;
            if (isCrit) _stumbleTimer = 0.35f;

            // Se ainda estava parado, começa a correr imediatamente!
            if (Phase == JackpotGoblinPhase.IdleWaiting)
                TriggerFlee();

            // Loot proporcional ao dano enquanto apanha (a cada 10% de HP perdido)
            int crossed = JackpotGoblinRules.CountCrossedHitLootMilestones(MaxHp, hpBefore, Hp);
            for (int i = 0; i < crossed; i++)
            {
                _milestonesDropped++;
                var partial = JackpotGoblinRules.ComputeIncrementalHitLoot(Level, _milestonesDropped, _lootSeed);
                DropLootBundle(partial);
            }

            OnDamaged?.Invoke(this, dealt);

            if (Hp <= 0.01f)
            {
                KillWithJackpot();
            }

            return dealt;
        }

        private void KillWithJackpot()
        {
            if (!Alive) return;
            Alive = false;
            Phase = JackpotGoblinPhase.Dead;
            _phaseClock = 0f;

            var jackpot = JackpotGoblinRules.ComputeJackpotKillLoot(Level, _lootSeed);
            DropLootBundle(jackpot);

            SfxBus.RaiseChestOpened(transform.position, super: true);
            string msg = _isEnglish
                ? $"✦ JACKPOT! Gilded Collector defeated — {jackpot.SobAmount} SOB, minerals, potions & rare gear dropped!"
                : $"✦ JACKPOT! Coletor Dourado derrotado — {jackpot.SobAmount} SOB, minerais, poções e itens raros no chão!";
            _toastCallback?.Invoke(msg, 5.0f);
            SfxBus.RaiseCheckpointBanner(msg);
            OnKilled?.Invoke(this);
        }

        private void DropLootBundle(JackpotLootBundle bundle)
        {
            if (bundle == null) return;
            var mgr = WorldLootDropManager.EnsureForScene(gameObject.scene);
            if (mgr == null) return;
            mgr.SpawnMonsterLootDrops(
                transform.position,
                bundle.SobAmount,
                bundle.Items,
                _groundYSampler,
                _walkableCheck);
        }

        private bool IsWalkableXZ(float x, float z)
        {
            if (_walkableCheck == null) return true;
            return _walkableCheck(new Vector3(x, transform.position.y, z));
        }

        private float SampleGround(Vector3 pos, float fallbackY)
        {
            if (_groundYSampler != null)
                return _groundYSampler(pos, fallbackY);
            return fallbackY;
        }

        private void OnDestroy()
        {
            if (_registered && ActiveByScene.TryGetValue(_registeredScene, out var cur) && cur == this)
                ActiveByScene.Remove(_registeredScene);
            _registered = false;
        }

        // ===== Indicador discreto e legível AAA (Timer 1 minuto + Barra de HP Dourada) =====
        private void OnGUI()
        {
            if (!Alive || Phase == JackpotGoblinPhase.Escaped || Phase == JackpotGoblinPhase.Dead) return;
            EnsureGuiStyles();

            float w = Mathf.Min(360f, Screen.width * 0.42f);
            float h = 58f;
            float x = (Screen.width - w) * 0.5f;
            float y = 74f; // abaixo da barra superior, sem sobrepor header

            bool urgent = RemainingSeconds <= JackpotGoblinRules.UrgentWarningSeconds;
            float pulse = urgent ? (0.72f + 0.28f * Mathf.Sin(Time.unscaledTime * 10f)) : 1f;

            // Fundo escuro translúcido + borda dourada
            GUI.color = new Color(0.06f, 0.05f, 0.04f, 0.84f);
            GUI.DrawTexture(new Rect(x, y, w, h), _whiteTex);

            Color borderCol = urgent
                ? new Color(1.0f, 0.36f, 0.16f, 0.95f * pulse)
                : new Color(0.98f, 0.78f, 0.22f, 0.92f);
            GUI.color = borderCol;
            GUI.DrawTexture(new Rect(x, y, w, 2f), _whiteTex);
            GUI.DrawTexture(new Rect(x, y + h - 2f, w, 2f), _whiteTex);
            GUI.DrawTexture(new Rect(x, y, 2f, h), _whiteTex);
            GUI.DrawTexture(new Rect(x + w - 2f, y, 2f, h), _whiteTex);
            GUI.color = Color.white;

            // Título + Cronômetro regressivo
            string title = _isEnglish ? "✦ GILDED COLLECTOR (JACKPOT)" : "✦ COLETOR DOURADO (JACKPOT)";
            GUI.Label(new Rect(x + 12f, y + 6f, w - 92f, 22f), title, _titleStyle);

            _timerStyle.normal.textColor = urgent
                ? new Color(1.0f, 0.42f, 0.22f, pulse)
                : new Color(1.0f, 0.88f, 0.38f, 1f);
            GUI.Label(new Rect(x + w - 82f, y + 5f, 70f, 24f), JackpotGoblinRules.FormatCountdown(RemainingSeconds), _timerStyle);

            // Barra de HP dourada
            float barX = x + 12f;
            float barY = y + 30f;
            float barW = w - 24f;
            float barH = 10f;
            GUI.color = new Color(0.18f, 0.14f, 0.08f, 0.95f);
            GUI.DrawTexture(new Rect(barX, barY, barW, barH), _whiteTex);

            float fill = MaxHp > 0.01f ? Mathf.Clamp01(Hp / MaxHp) : 0f;
            GUI.color = new Color(1.0f, 0.78f, 0.16f, 1f);
            GUI.DrawTexture(new Rect(barX, barY, barW * fill, barH), _whiteTex);
            GUI.color = Color.white;

            // Subtítulo contextual discreto
            string sub = urgent
                ? (_isEnglish ? "Opening escape portal soon!" : "Abrindo portal de fuga em breve!")
                : (Phase == JackpotGoblinPhase.IdleWaiting
                    ? (_isEnglish ? "Hit it before it escapes — drops loot on hit!" : "Ataque antes que fuja — solta loot a cada golpe!")
                    : (_isEnglish ? "Chasing! Defeat before 00:00 for massive Jackpot!" : "Em fuga! Derrote antes de 00:00 para o Jackpot!"));
            GUI.Label(new Rect(x + 12f, y + 41f, w - 24f, 16f), sub, _subStyle);
        }

        private static void EnsureGuiStyles()
        {
            if (_whiteTex == null)
            {
                _whiteTex = new Texture2D(1, 1);
                _whiteTex.SetPixel(0, 0, Color.white);
                _whiteTex.Apply();
            }
            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 12,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleLeft
                };
                _titleStyle.normal.textColor = new Color(1.0f, 0.90f, 0.45f, 1f);
            }
            if (_timerStyle == null)
            {
                _timerStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 14,
                    fontStyle = FontStyle.Bold,
                    alignment = TextAnchor.MiddleRight
                };
            }
            if (_subStyle == null)
            {
                _subStyle = new GUIStyle(GUI.skin.label)
                {
                    fontSize = 10,
                    fontStyle = FontStyle.Normal,
                    alignment = TextAnchor.MiddleLeft
                };
                _subStyle.normal.textColor = new Color(0.90f, 0.86f, 0.76f, 0.92f);
            }
        }
    }
}
