using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using PlanetDiscover.Presentation.Vfx;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Monsters
{
    /// <summary>
    /// Ator 3D do Monstro Jackpot ("Coletor Dourado", modelo 4.zip -> <c>monster_jackpot_goblin</c>):
    /// - Abre um portal dourado, pula de dentro dele para o mundo e fecha o portal;
    /// - Fica parado (agachado, com animação Legacy Idle) até o jogador bater nele;
    /// - Nunca ataca: só começa a correr e inicia o timer de 60s após levar o primeiro golpe, respeitando paredes,
    ///   pedras, props e o corpo do herói com colisão sólida + deslizamento tangencial;
    /// - Solta loot proporcional ao dano no chão enquanto apanha (via <see cref="WorldLootDropManager"/>);
    /// - Se morrer dentro de 1 minuto: explosão de Jackpot (muito SOB, minerais, poções e itens raros);
    /// - Se o minuto acabar: abre novo portal dourado em ponto livre, pula para dentro e escapa.
    /// Implementa <see cref="IWorldCombatTarget"/> para funcionar em todos os mapas jogáveis.
    /// </summary>
    public sealed class JackpotGoblinRuntimeActor : MonoBehaviour, IWorldCombatTarget
    {
        private const float BodyRadius = JackpotGoblinRules.CollisionRadiusMeters;
        private const float BodyHeight = JackpotGoblinRules.TargetHeightMeters;
        private const float MaxStepUp = JackpotGoblinRules.MaxStepUpMeters;
        private const float MaxStepHeightDelta = 1.25f;
        private const float IdleLookAtHeroRangeMeters = 12.0f;
        private const float StuckDetourThresholdSeconds = 0.25f;
        private const float StuckDetourFlipIntervalSeconds = 0.45f;
        private const float StuckEscapePortalThresholdSeconds = 1.6f;
        private const float StuckPortalRepositionCooldownSeconds = 4.0f;

        private static readonly float[] PortalCandidateAnglesDeg =
        {
            0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f
        };

        private static readonly float[] SlideFallbackAnglesDeg =
        {
            55f, -55f, 90f, -90f, 125f, -125f, 155f, -155f, 180f
        };

        private static readonly float[] DepenetrationAnglesDeg =
        {
            0f, 30f, -30f, 60f, -60f, 90f, -90f
        };

        private static readonly RaycastHit[] RayHitsBuffer = new RaycastHit[32];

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
            return ActiveByScene.TryGetValue(scene, out var a) && a != null && a.Alive ? a : null;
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
        public float Defense => JackpotGoblinRules.ComputeDefenseForLevel(Level);
        public float VisualHeightMeters => JackpotGoblinRules.TargetHeightMeters;
        public int BossPhase { get; set; }
        public Vector3 WorldPosition => transform.position;
        public Vector3 HomePosition => _landingPos;
        public Transform Transform => transform;
        public List<ActiveStatusEffect> Statuses { get; } = new List<ActiveStatusEffect>(4);

        // ===== Estado do Jackpot =====
        public JackpotGoblinPhase Phase { get; private set; } = JackpotGoblinPhase.Emerging;
        public float RemainingSeconds { get; private set; } = JackpotGoblinRules.DurationSeconds;
        public float IdleWaitRemainingSeconds => JackpotGoblinRules.ComputeIdleWaitRemainingSeconds(_idleWaitElapsed);
        public bool IsTargetable => Alive && Phase != JackpotGoblinPhase.Escaping && Phase != JackpotGoblinPhase.Escaped && Phase != JackpotGoblinPhase.Dead;

        public event Action<JackpotGoblinRuntimeActor, int> OnDamaged;
        public event Action<JackpotGoblinRuntimeActor> OnKilled;
        public event Action<JackpotGoblinRuntimeActor> OnEscaped;

        private Transform _visualPivot;
        private Transform _heroTransform;
        private Func<Vector3, float, float> _groundYSampler;
        private Func<Vector3, bool> _walkableCheck;
        private Func<Vector3, Vector3, bool> _navCanMove;
        private Action<string, float> _toastCallback;
        private bool _isEnglish;
        private Scene _registeredScene;
        private bool _registered;
        private int _lootSeed;
        private int _milestonesDropped;

        // Animações autorais Legacy (Blender -> FBX)
        private Animation _legacyAnim;
        private string _idleClip;
        private string _runClip;
        private string _hitClip;
        private string _deathClip;
        private bool _hasAuthoredAnim;
        private float _hitAnimTimer;
        private float _deathAnimDuration = 1.15f;

        private Vector3 _portalOriginPos;
        private Vector3 _landingPos;
        private Vector3 _escapePortalPos;
        private Vector3 _fleeDir = Vector3.forward;
        private float _phaseClock;
        private float _animClock;
        private float _idleWaitElapsed;
        private float _hitFlashTimer;
        private float _stumbleTimer;
        private static int _spawnSeq;
        private Func<Vector3, bool> _forbiddenZoneCheck;
        private Transform[] _allyTransforms;
        private Transform[] _ignoreTransforms = Array.Empty<Transform>();
        private float _stuckSeconds;
        private float _nextDetourFlipAt = StuckDetourThresholdSeconds;
        private int _detourSide = 1;
        private float _portalRepositionCooldown;
        private bool _urgentNotified;
        private bool _aggroed;
        private Light _beaconLight;
        private ParticleSystem _fleeTrail;
        private readonly List<Material> _runtimeMaterials = new List<Material>(4);
        private KharDunSceneRuntimeController _cachedKharDun;
        private float _kharDunLookupCooldown;
        private bool _isWorldPaused;

        private JackpotCollectorBannerHud _bannerHud;

        public static JackpotGoblinRuntimeActor SpawnInScene(
            Scene scene,
            Vector3 landingPos,
            Transform heroTransform,
            int mapLevel,
            Func<Vector3, float, float> groundYSampler,
            Func<Vector3, bool> walkableCheck,
            Action<string, float> toastCallback,
            bool isEnglish,
            Func<Vector3, Vector3, bool> navCanMove = null,
            Func<Vector3, bool> forbiddenZoneCheck = null,
            Transform[] allyTransforms = null)
        {
            if (!scene.IsValid()) return null;
            var existing = ActiveInScene(scene);
            if (existing != null && existing.Alive) return existing;

            var root = new GameObject("JackpotGoblin_ColetorDourado");
            SceneManager.MoveGameObjectToScene(root, scene);

            var actor = root.AddComponent<JackpotGoblinRuntimeActor>();
            actor.Initialize(scene, landingPos, heroTransform, mapLevel, groundYSampler, walkableCheck, toastCallback, isEnglish, navCanMove, forbiddenZoneCheck, allyTransforms);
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
            bool isEnglish,
            Func<Vector3, Vector3, bool> navCanMove,
            Func<Vector3, bool> forbiddenZoneCheck,
            Transform[] allyTransforms)
        {
            _registeredScene = scene;
            _registered = true;
            ActiveByScene[scene] = this;

            Level = Mathf.Max(1, mapLevel);
            MaxHp = JackpotGoblinRules.ComputeMaxHpForLevel(Level);
            Hp = MaxHp;
            Alive = true;
            int seq = System.Threading.Interlocked.Increment(ref _spawnSeq);
            SpawnId = $"jackpot_{seq}_{Guid.NewGuid().ToString("N").Substring(0, 6)}";
            _lootSeed = unchecked(Guid.NewGuid().GetHashCode() ^ (seq * 7919) ^ Mathf.RoundToInt(landingPos.x * 37f) ^ Mathf.RoundToInt(landingPos.z * 71f));
            _heroTransform = heroTransform;
            _groundYSampler = groundYSampler;
            _walkableCheck = walkableCheck;
            _navCanMove = navCanMove;
            _forbiddenZoneCheck = forbiddenZoneCheck;
            _allyTransforms = allyTransforms;
            _ignoreTransforms = Array.Empty<Transform>();
            _stuckSeconds = 0f;
            _nextDetourFlipAt = StuckDetourThresholdSeconds;
            _portalRepositionCooldown = 0f;
            _detourSide = (seq & 1) == 0 ? 1 : -1;
            _toastCallback = toastCallback;
            _isEnglish = isEnglish;
            RemainingSeconds = JackpotGoblinRules.DurationSeconds;
            _idleWaitElapsed = 0f;
            _hitAnimTimer = 0f;
            _aggroed = false;

            float groundY = SampleGround(landingPos, landingPos.y);
            _landingPos = new Vector3(landingPos.x, groundY, landingPos.z);
            transform.position = _landingPos;
            if (TryDepenetrateFromSolidOverlap(_landingPos, 0.25f, out Vector3 cleanLanding, out _, out _))
            {
                _landingPos = cleanLanding;
                transform.position = _landingPos;
            }

            Vector3 toHero = heroTransform != null ? (heroTransform.position - _landingPos) : Vector3.forward;
            toHero.y = 0f;
            if (toHero.sqrMagnitude < 0.01f) toHero = Vector3.forward;
            toHero.Normalize();

            BuildModelAndAura();

            // Portal abre 2,6 m atrás do ponto de pouso em posição livre de paredes/pedras
            _portalOriginPos = FindSafePortalPoint(_landingPos, -toHero, 2.6f, out Vector3 portalBackDir);
            Vector3 jumpForward = portalBackDir.sqrMagnitude > 0.001f ? -portalBackDir : toHero;
            jumpForward.y = 0f;
            if (jumpForward.sqrMagnitude < 0.001f) jumpForward = toHero;
            jumpForward.Normalize();

            transform.position = _portalOriginPos;
            transform.rotation = Quaternion.LookRotation(jumpForward, Vector3.up);
            _fleeDir = -toHero;

            if (_hasAuthoredAnim)
                PlayClip(_runClip ?? _idleClip, fadeSeconds: 0f, speed: 1.05f);

            // Abre o Portal Dourado de entrada!
            GoldenJackpotPortalVfx.Spawn(_portalOriginPos, Quaternion.LookRotation(jumpForward, Vector3.up), holdSeconds: 1.15f, scale: 1.12f);
            SfxBus.RaiseChestOpened(_landingPos, super: true);

            string msg = _isEnglish
                ? "✦ GOLDEN PORTAL OPENED! Gilded Collector appeared — hit it to start the 60s JACKPOT chase!"
                : "✦ PORTAL DOURADO ABERTO! Coletor Dourado apareceu — acerte-o para iniciar os 60s do JACKPOT!";
            _toastCallback?.Invoke(msg, 4.5f);
            SfxBus.RaiseCheckpointBanner(msg);

            Phase = JackpotGoblinPhase.Emerging;
            _phaseClock = 0f;

            _bannerHud = JackpotCollectorBannerHud.Create();
            if (_bannerHud != null && _registeredScene.IsValid())
                SceneManager.MoveGameObjectToScene(_bannerHud.gameObject, _registeredScene);
            SyncBannerHud();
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
                foreach (var smr in inst.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                    if (smr != null) smr.updateWhenOffscreen = true;
                foreach (var col in inst.GetComponentsInChildren<Collider>(true))
                    if (col != null) col.isTrigger = true;
                _legacyAnim = inst.GetComponent<Animation>() ?? inst.GetComponentInChildren<Animation>(true);
                ConfigureLegacyClips();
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
                    _runtimeMaterials.Add(m);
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
            var tmpl = Resources.Load<Material>("VFX/SkillVfxAdditive");
            var unlit = (tmpl != null && tmpl.shader != null && tmpl.shader.isSupported)
                ? tmpl.shader
                : (Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Sprites/Default"));
            if (unlit != null)
            {
                var trailMat = new Material(unlit) { name = "Mat_JackpotGoblinTrail" };
                _runtimeMaterials.Add(trailMat);
                var tex = GetOrCreateSoftSparkTexture();
                if (trailMat.HasProperty("_BaseMap")) trailMat.SetTexture("_BaseMap", tex);
                if (trailMat.HasProperty("_MainTex")) trailMat.SetTexture("_MainTex", tex);
                if (trailMat.HasProperty("_BaseColor")) trailMat.SetColor("_BaseColor", new Color(1f, 0.86f, 0.28f, 1f));
                if (trailMat.HasProperty("_Color")) trailMat.SetColor("_Color", new Color(1f, 0.86f, 0.28f, 1f));
                if (trailMat.HasProperty("_Surface")) trailMat.SetFloat("_Surface", 1f);
                if (trailMat.HasProperty("_Blend")) trailMat.SetFloat("_Blend", 2f);
                if (trailMat.HasProperty("_BlendOp")) trailMat.SetFloat("_BlendOp", (float)UnityEngine.Rendering.BlendOp.Add);
                if (trailMat.HasProperty("_AlphaClip")) trailMat.SetFloat("_AlphaClip", 0f);
                if (trailMat.HasProperty("_SrcBlend")) trailMat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (trailMat.HasProperty("_DstBlend")) trailMat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (trailMat.HasProperty("_ZWrite")) trailMat.SetFloat("_ZWrite", 0f);
                trailMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                trailMat.DisableKeyword("_ALPHATEST_ON");
                trailMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                trailMat.SetOverrideTag("RenderType", "Transparent");
                trailMat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 50;
                psr.sharedMaterial = trailMat;
            }
        }

        private static Texture2D s_softSparkTex;
        private static Texture2D GetOrCreateSoftSparkTexture()
        {
            if (s_softSparkTex != null) return s_softSparkTex;
            const int n = 32;
            s_softSparkTex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = ((x + 0.5f) / n) * 2f - 1f;
                float dy = ((y + 0.5f) / n) * 2f - 1f;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(Mathf.Exp(-r * r * 6.5f) * (1f - Mathf.InverseLerp(0.70f, 0.96f, r)));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
            s_softSparkTex.SetPixels(px);
            s_softSparkTex.Apply(false, true);
            return s_softSparkTex;
        }

        private void ApplyJackpotPbrTextures(GameObject go)
        {
            var alb = Resources.Load<Texture2D>(JackpotGoblinRules.TexturePrefix + "_albedo");
            var nrm = Resources.Load<Texture2D>(JackpotGoblinRules.TexturePrefix + "_normal");
            var ms = Resources.Load<Texture2D>(JackpotGoblinRules.TexturePrefix + "_metallic_smoothness");
            if (alb == null && nrm == null) return;

            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (sh == null) return;

            var mat = new Material(sh) { name = "Mat_JackpotGoblin_PBR", enableInstancing = true };
            _runtimeMaterials.Add(mat);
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

        private void ConfigureLegacyClips()
        {
            _idleClip = null;
            _runClip = null;
            _hitClip = null;
            _deathClip = null;
            _hasAuthoredAnim = false;
            _deathAnimDuration = 1.15f;

            if (_legacyAnim == null) return;
            _legacyAnim.playAutomatically = false;
            _legacyAnim.cullingType = AnimationCullingType.AlwaysAnimate;

            foreach (AnimationState st in _legacyAnim)
            {
                if (st == null || st.clip == null) continue;
                string lower = st.name.ToLowerInvariant();
                if (string.IsNullOrEmpty(_idleClip) && lower.Contains("idle"))
                {
                    _idleClip = st.name;
                    st.wrapMode = WrapMode.Loop;
                    st.layer = 0;
                }
                else if (string.IsNullOrEmpty(_runClip) && (lower.Contains("run") || lower.Contains("walk")))
                {
                    _runClip = st.name;
                    st.wrapMode = WrapMode.Loop;
                    st.layer = 0;
                }
                else if (string.IsNullOrEmpty(_hitClip) && lower.Contains("hit"))
                {
                    _hitClip = st.name;
                    st.wrapMode = WrapMode.Once;
                    st.layer = 0;
                }
                else if (string.IsNullOrEmpty(_deathClip) && lower.Contains("death"))
                {
                    _deathClip = st.name;
                    st.wrapMode = WrapMode.ClampForever;
                    st.layer = 0;
                    if (st.length > 0.2f)
                        _deathAnimDuration = Mathf.Max(1.15f, st.length + 0.35f);
                }
            }

            var authoredIdle = Resources.Load<AnimationClip>(
                MonsterAnimationController.AuthoredIdleResourceFolder + "Idle_Authored_" + JackpotGoblinRules.AssetId);
            if (authoredIdle != null && authoredIdle.legacy)
            {
                if (_legacyAnim["Idle_Authored"] == null)
                    _legacyAnim.AddClip(authoredIdle, "Idle_Authored");
                var stAuth = _legacyAnim["Idle_Authored"];
                if (stAuth != null)
                {
                    stAuth.wrapMode = WrapMode.Loop;
                    stAuth.layer = 0;
                }
                _idleClip = "Idle_Authored";
            }

            _hasAuthoredAnim = !string.IsNullOrEmpty(_idleClip) || !string.IsNullOrEmpty(_runClip);
        }

        private void PlayClip(string clipName, float fadeSeconds = 0.14f, float speed = 1f)
        {
            if (_legacyAnim == null || string.IsNullOrEmpty(clipName)) return;
            var st = _legacyAnim[clipName];
            if (st == null) return;
            st.speed = speed;
            if (_legacyAnim.IsPlaying(clipName)) return;
            if (fadeSeconds <= 0.001f)
                _legacyAnim.Play(clipName);
            else
                _legacyAnim.CrossFade(clipName, fadeSeconds);
        }

        internal static bool ShouldPauseJackpotWorld(KharDunSceneRuntimeController kharDun)
        {
            if (SpeechBalloonDialogueOverlay.AnyActive) return true;
            if (BossBuffWarningModalOverlay.IsAnyOpen) return true;
            if (MapTransitionLoadingController.IsAnyTransitioning) return true;
            if (kharDun != null && !MenuWorldRules.ShouldTickWorld(kharDun.MenuWorld)) return true;
            return false;
        }

        private bool IsWorldPausedForActor()
        {
            if (SpeechBalloonDialogueOverlay.AnyActive
                || BossBuffWarningModalOverlay.IsAnyOpen
                || MapTransitionLoadingController.IsAnyTransitioning)
                return true;

            if (_registeredScene.IsValid() && _registeredScene.name != null
                && _registeredScene.name.StartsWith("Scene_KharDun_", StringComparison.OrdinalIgnoreCase))
            {
                if (_cachedKharDun != null && _cachedKharDun.gameObject.scene != _registeredScene)
                    _cachedKharDun = null;
                if (_cachedKharDun == null)
                {
                    _kharDunLookupCooldown -= Time.unscaledDeltaTime;
                    if (_kharDunLookupCooldown <= 0f)
                    {
                        _kharDunLookupCooldown = 0.5f;
                        _cachedKharDun = FindFirstObjectByType<KharDunSceneRuntimeController>();
                    }
                }
                if (_cachedKharDun != null && !MenuWorldRules.ShouldTickWorld(_cachedKharDun.MenuWorld))
                    return true;
            }

            return false;
        }

        private void SetWorldPaused(bool paused)
        {
            if (_isWorldPaused == paused) return;
            _isWorldPaused = paused;
            if (_legacyAnim != null)
                _legacyAnim.enabled = !paused;
            if (_fleeTrail != null)
            {
                if (paused) _fleeTrail.Pause(true);
                else if (Alive && Phase != JackpotGoblinPhase.Dead && Phase != JackpotGoblinPhase.Escaped)
                    _fleeTrail.Play(true);
            }
        }

        private void Update()
        {
            bool paused = IsWorldPausedForActor();
            SetWorldPaused(paused);
            if (paused)
            {
                SyncBannerHud();
                return;
            }

            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            _animClock += dt;
            if (_hitFlashTimer > 0f) _hitFlashTimer = Mathf.Max(0f, _hitFlashTimer - dt);
            if (_stumbleTimer > 0f) _stumbleTimer = Mathf.Max(0f, _stumbleTimer - dt);
            if (_hitAnimTimer > 0f) _hitAnimTimer = Mathf.Max(0f, _hitAnimTimer - dt);
            if (_portalRepositionCooldown > 0f) _portalRepositionCooldown = Mathf.Max(0f, _portalRepositionCooldown - dt);

            switch (Phase)
            {
                case JackpotGoblinPhase.Emerging:
                    TickEmerging(dt);
                    break;
                case JackpotGoblinPhase.IdleWaiting:
                    TickIdleWaiting(dt);
                    break;
                case JackpotGoblinPhase.Fleeing:
                    if (JackpotGoblinRules.ShouldTickEscapeCountdown(Phase))
                        TickCountdown(dt);
                    if (Phase == JackpotGoblinPhase.Fleeing)
                        TickFleeing(dt);
                    break;
                case JackpotGoblinPhase.Escaping:
                    TickEscaping(dt);
                    break;
                case JackpotGoblinPhase.Dead:
                    TickDeath(dt);
                    break;
            }
            SyncBannerHud();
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
                _visualPivot.localRotation = _hasAuthoredAnim
                    ? Quaternion.identity
                    : Quaternion.Euler(Mathf.Lerp(20f, 0f, t), 0f, 0f);
            }

            if (t >= 1f)
            {
                transform.position = _landingPos;
                if (TryDepenetrateFromSolidOverlap(_landingPos, dt, out Vector3 landedPos, out _, out _))
                {
                    _landingPos = landedPos;
                    transform.position = landedPos;
                }
                if (_visualPivot != null)
                {
                    _visualPivot.localPosition = Vector3.zero;
                    _visualPivot.localScale = Vector3.one;
                    _visualPivot.localRotation = Quaternion.identity;
                }
                Phase = JackpotGoblinPhase.IdleWaiting;
                _phaseClock = 0f;
                _idleWaitElapsed = 0f;

                if (_aggroed && Hp > 0.01f)
                    TriggerFlee();
                else if (_hasAuthoredAnim && _hitAnimTimer <= 0f)
                    PlayClip(_idleClip, fadeSeconds: 0.14f, speed: 1.0f);
            }
        }

        private void TickCountdown(float dt)
        {
            if (!Alive || !JackpotGoblinRules.ShouldTickEscapeCountdown(Phase)) return;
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
            // Fica parado (agachado, animação Idle) até o jogador bater nele — nunca foge por proximidade!
            _idleWaitElapsed += dt;
            if (_idleWaitElapsed >= JackpotGoblinRules.IdleUntouchedTimeoutSeconds)
            {
                BeginEscapePortal();
                return;
            }

            if (_visualPivot != null)
            {
                if (_hasAuthoredAnim)
                {
                    _visualPivot.localPosition = Vector3.zero;
                    _visualPivot.localRotation = Quaternion.identity;
                    if (_hitAnimTimer <= 0f)
                        PlayClip(_idleClip, fadeSeconds: 0.14f, speed: 1.0f);
                }
                else
                {
                    float bob = Mathf.Sin(_animClock * 3.4f) * 0.045f;
                    float sway = Mathf.Sin(_animClock * 1.9f) * 4.5f;
                    _visualPivot.localPosition = new Vector3(0f, bob, 0f);
                    _visualPivot.localRotation = Quaternion.Euler(0f, sway, Mathf.Sin(_animClock * 3.4f) * 2.0f);
                }
            }

            // Gira suavemente para encarar o herói quando ele está por perto, mas permanece parado esperando o primeiro golpe
            if (_heroTransform != null)
            {
                Vector3 toHero = _heroTransform.position - transform.position;
                toHero.y = 0f;
                float sqrDist = toHero.sqrMagnitude;
                if (sqrDist > 0.01f && sqrDist <= IdleLookAtHeroRangeMeters * IdleLookAtHeroRangeMeters)
                {
                    Quaternion targetRot = Quaternion.LookRotation(toHero.normalized, Vector3.up);
                    transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 4.5f));
                }
            }

            if (_beaconLight != null)
            {
                _beaconLight.intensity = 2.8f + Mathf.Sin(_animClock * 3.8f) * 0.4f + (_hitFlashTimer > 0f ? 2.5f : 0f);
            }
        }

        private void TriggerFlee()
        {
            if (Phase == JackpotGoblinPhase.IdleWaiting)
            {
                Phase = JackpotGoblinPhase.Fleeing;
                _phaseClock = 0f;
                _aggroed = true;
                _stuckSeconds = 0f;
                _nextDetourFlipAt = StuckDetourThresholdSeconds;
                _portalRepositionCooldown = 0f;
                RemainingSeconds = JackpotGoblinRules.DurationSeconds;
                _urgentNotified = false;

                if (_heroTransform != null)
                {
                    Vector3 away = transform.position - _heroTransform.position;
                    away.y = 0f;
                    if (away.sqrMagnitude > 0.01f)
                        _fleeDir = away.normalized;
                }

                if (_fleeTrail != null)
                {
                    var em = _fleeTrail.emission;
                    em.rateOverTime = 28f;
                }
                if (_hasAuthoredAnim && _hitAnimTimer <= 0f)
                    PlayClip(_runClip, fadeSeconds: 0.10f, speed: 1.05f);

                string msg = _isEnglish
                    ? "✦ The Gilded Collector is fleeing! Defeat it within 60s for JACKPOT loot!"
                    : "✦ O Coletor Dourado saiu em disparada! Derrote em 60s para o JACKPOT!";
                _toastCallback?.Invoke(msg, 2.6f);
            }
        }

        private Vector3 ResolveNearestThreatPosition(Vector3 pos)
        {
            Vector3 threatPos = _heroTransform != null ? _heroTransform.position : (pos - _fleeDir * 8f);
            float bestDistSq = _heroTransform != null
                ? new Vector2(threatPos.x - pos.x, threatPos.z - pos.z).sqrMagnitude
                : float.PositiveInfinity;

            if (_allyTransforms != null)
            {
                for (int i = 0; i < _allyTransforms.Length; i++)
                {
                    var ally = _allyTransforms[i];
                    if (ally == null || !ally.gameObject.activeInHierarchy) continue;
                    Vector3 ap = ally.position;
                    float dSq = new Vector2(ap.x - pos.x, ap.z - pos.z).sqrMagnitude;
                    if (dSq < bestDistSq)
                    {
                        bestDistSq = dSq;
                        threatPos = ap;
                    }
                }
            }
            return threatPos;
        }

        private bool IsBlockedByAllyBody(Vector3 from, Vector3 to, bool checkPointOnly)
        {
            float combinedR = BodyRadius + CharacterBodyConflictRules.HeroBodyRadius;
            if (_heroTransform != null)
            {
                Vector3 hp = _heroTransform.position;
                if (checkPointOnly)
                {
                    float dx = to.x - hp.x, dz = to.z - hp.z;
                    if (dx * dx + dz * dz < combinedR * combinedR) return true;
                }
                else if (CharacterBodyConflictRules.StepPenetratesBody(from.x, from.z, to.x, to.z, hp.x, hp.z, combinedR))
                {
                    return true;
                }
            }
            if (_allyTransforms != null)
            {
                for (int i = 0; i < _allyTransforms.Length; i++)
                {
                    var ally = _allyTransforms[i];
                    if (ally == null || !ally.gameObject.activeInHierarchy) continue;
                    Vector3 ap = ally.position;
                    if (checkPointOnly)
                    {
                        float dx = to.x - ap.x, dz = to.z - ap.z;
                        if (dx * dx + dz * dz < combinedR * combinedR) return true;
                    }
                    else if (CharacterBodyConflictRules.StepPenetratesBody(from.x, from.z, to.x, to.z, ap.x, ap.z, combinedR))
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void TickFleeing(float dt)
        {
            Vector3 pos = transform.position;
            float movedDist = 0f;
            bool stillOverlapping = false;
            bool depenetrated = false;

            if (TryDepenetrateFromSolidOverlap(pos, dt, out Vector3 escapedPos, out float escapedDist, out bool fullyCleared))
            {
                Vector3 escDir = escapedPos - pos;
                escDir.y = 0f;
                pos = escapedPos;
                transform.position = pos;
                movedDist += escapedDist;
                depenetrated = true;
                stillOverlapping = !fullyCleared;
                if (escDir.sqrMagnitude > 1e-6f)
                    _fleeDir = Vector3.Slerp(_fleeDir, escDir.normalized, Mathf.Clamp01(dt * 14f));
            }
            else
            {
                float curGroundY = SampleGround(pos, pos.y);
                if (IsFinite(curGroundY) &&
                    CharacterCollisionSweep.IsBlockedAt(pos, curGroundY, BodyRadius, BodyHeight, MaxStepUp, GetIgnoreTransforms()))
                    stillOverlapping = true;
            }

            Vector3 threatPos = ResolveNearestThreatPosition(pos);

            var best = JackpotGoblinRules.ChooseBestFleeDirection(
                pos.x, pos.z,
                threatPos.x, threatPos.z,
                _fleeDir.x, _fleeDir.z,
                (x, z) => IsFleeProbeClear(pos, x, z));

            Vector3 desired = new Vector3(best.dx, 0f, best.dz);
            if (desired.sqrMagnitude > 0.001f)
            {
                desired.Normalize();
                _fleeDir = Vector3.Slerp(_fleeDir, desired, Mathf.Clamp01(dt * 8.0f));
                _fleeDir.y = 0f;
                if (_fleeDir.sqrMagnitude > 0.001f) _fleeDir.Normalize();
            }

            float targetSpeed = JackpotGoblinRules.FleeSpeedMetersPerSecond * (_stumbleTimer > 0f ? 0.55f : 1.0f);
            float stepDist = targetSpeed * dt;
            float slideMovedDist = 0f;
            bool moved = false;

            if (TryMoveSolidWithSlide(pos, _fleeDir * stepDist, out Vector3 resolved, out slideMovedDist))
            {
                transform.position = resolved;
                movedDist += slideMovedDist;
                moved = true;
                if (slideMovedDist > 0.001f && slideMovedDist < stepDist * 0.6f)
                {
                    Vector3 slideDir = resolved - pos;
                    slideDir.y = 0f;
                    if (slideDir.sqrMagnitude > 1e-6f)
                        _fleeDir = Vector3.Slerp(_fleeDir, slideDir.normalized, Mathf.Clamp01(dt * 14f));
                }
            }

            if (moved && !stillOverlapping && slideMovedDist >= stepDist * 0.25f)
            {
                _stuckSeconds = 0f;
                _nextDetourFlipAt = StuckDetourThresholdSeconds;
            }
            else if (!moved || stillOverlapping || slideMovedDist < stepDist * 0.15f)
            {
                _stuckSeconds += dt;
                if (_stuckSeconds >= StuckDetourThresholdSeconds)
                {
                    if (_stuckSeconds >= _nextDetourFlipAt)
                    {
                        _detourSide = _detourSide >= 0 ? -1 : 1;
                        _nextDetourFlipAt = _stuckSeconds + StuckDetourFlipIntervalSeconds;
                    }

                    if (!moved && TryRecoverStuckDetourStep(pos, _fleeDir, stepDist, out Vector3 detourPos, out float detourDist, out Vector3 detourDir))
                    {
                        transform.position = detourPos;
                        movedDist += detourDist;
                        moved = true;
                        if (detourDir.sqrMagnitude > 1e-6f)
                            _fleeDir = detourDir;
                        if (!stillOverlapping && detourDist >= stepDist * 0.5f)
                            _stuckSeconds = Mathf.Max(0f, _stuckSeconds - dt * 1.2f);
                    }
                }

                if (_stuckSeconds >= StuckEscapePortalThresholdSeconds && _portalRepositionCooldown <= 0f)
                {
                    if (TryTriggerStuckPortalReposition(transform.position, threatPos))
                    {
                        movedDist = Mathf.Max(movedDist, stepDist);
                        _stuckSeconds = 0f;
                        _nextDetourFlipAt = StuckDetourThresholdSeconds;
                        _portalRepositionCooldown = StuckPortalRepositionCooldownSeconds;
                    }
                    else
                    {
                        _portalRepositionCooldown = 2.0f;
                    }
                }
            }
            else if (depenetrated)
            {
                _stuckSeconds = Mathf.Max(0f, _stuckSeconds - dt);
            }

            if (_fleeDir.sqrMagnitude > 0.001f)
            {
                Quaternion targetRot = Quaternion.LookRotation(_fleeDir, Vector3.up);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, Mathf.Clamp01(dt * 12f));
            }

            // Animação autoral Legacy (corrida agachada real do rig Blender) ou fallback procedural se o prefab faltar
            if (_visualPivot != null)
            {
                if (_hasAuthoredAnim)
                {
                    _visualPivot.localPosition = Vector3.zero;
                    _visualPivot.localRotation = Quaternion.identity;
                    if (_hitAnimTimer <= 0f)
                    {
                        float actualSpeed = dt > 1e-5f ? (movedDist / dt) : 0f;
                        if (actualSpeed < 0.25f && !string.IsNullOrEmpty(_idleClip))
                        {
                            PlayClip(_idleClip, fadeSeconds: 0.14f, speed: 1.0f);
                        }
                        else
                        {
                            float animSpeed = Mathf.Clamp(actualSpeed / JackpotGoblinRules.FleeSpeedMetersPerSecond, 0.55f, 1.3f);
                            PlayClip(_runClip ?? _idleClip, fadeSeconds: 0.10f, speed: animSpeed);
                        }
                    }
                }
                else
                {
                    float hop = Mathf.Abs(Mathf.Sin(_animClock * 11.5f)) * 0.19f;
                    float roll = Mathf.Sin(_animClock * 11.5f) * 8.5f;
                    float pitch = 11f + (_hitFlashTimer > 0f ? -16f : 0f);
                    _visualPivot.localPosition = new Vector3(0f, hop, 0f);
                    _visualPivot.localRotation = Quaternion.Euler(pitch, 0f, roll);
                }
            }

            // Pulso da luz dourada
            if (_beaconLight != null)
            {
                _beaconLight.intensity = 3.0f + Mathf.Sin(_animClock * 8f) * 0.6f + (_hitFlashTimer > 0f ? 2.5f : 0f);
            }
        }

        private bool IsFleeProbeClear(Vector3 origin, float x, float z)
        {
            Vector3 probe = new Vector3(x, origin.y, z);
            if (_forbiddenZoneCheck != null && _forbiddenZoneCheck(probe)) return false;
            if (!CanOccupyWorldPoint(probe, origin.y)) return false;
            if (IsBlockedByAllyBody(origin, probe, checkPointOnly: false)) return false;
            if (_navCanMove != null && !_navCanMove(origin, probe)) return false;
            Vector3 rayA = origin + Vector3.up * 0.85f;
            Vector3 rayB = new Vector3(x, origin.y + 0.85f, z);
            if (SegmentHitsWorldObstacle(rayA, rayB, endpointTrim: 0.02f))
                return false;
            return true;
        }

        private bool TryMoveSolidWithSlide(Vector3 from, Vector3 delta, out Vector3 resolved, out float movedDist)
        {
            resolved = from;
            movedDist = 0f;
            delta.y = 0f;
            float desiredDist = delta.magnitude;
            if (desiredDist <= 1e-5f) return false;

            if (TryEvaluateSolidStep(from, delta, out resolved, out movedDist))
                return true;

            // Deslizamento tangencial por eixo (X / Z)
            Vector3 candX = from;
            float distX = 0f;
            Vector3 candZ = from;
            float distZ = 0f;
            bool hasX = Mathf.Abs(delta.x) > 1e-4f && TryEvaluateSolidStep(from, new Vector3(delta.x, 0f, 0f), out candX, out distX);
            bool hasZ = Mathf.Abs(delta.z) > 1e-4f && TryEvaluateSolidStep(from, new Vector3(0f, 0f, delta.z), out candZ, out distZ);
            if (hasX && (!hasZ || distX >= distZ))
            {
                resolved = candX;
                movedDist = distX;
                return true;
            }
            if (hasZ)
            {
                resolved = candZ;
                movedDist = distZ;
                return true;
            }

            // Contorno angular suave ao encostar em pedras/paredes diagonais ou no corpo do herói
            Vector3 dir = delta / desiredDist;
            float altLen = desiredDist * 0.85f;
            for (int i = 0; i < SlideFallbackAnglesDeg.Length; i++)
            {
                Vector3 rotDir = Quaternion.Euler(0f, SlideFallbackAnglesDeg[i] * _detourSide, 0f) * dir;
                if (TryEvaluateSolidStep(from, rotDir * altLen, out resolved, out movedDist))
                    return true;
            }

            return false;
        }

        private bool TryRecoverStuckDetourStep(
            Vector3 from,
            Vector3 forwardDir,
            float desiredDist,
            out Vector3 resolved,
            out float movedDist,
            out Vector3 chosenDir)
        {
            resolved = from;
            movedDist = 0f;
            chosenDir = forwardDir;
            Vector3 baseDir = forwardDir;
            baseDir.y = 0f;
            if (!IsFiniteVec3(baseDir) || baseDir.sqrMagnitude < 1e-5f) baseDir = Vector3.forward;
            baseDir.Normalize();
            if (desiredDist <= 1e-5f) return false;

            float[] stepScales = { 0.85f, 0.50f };
            for (int s = 0; s < stepScales.Length; s++)
            {
                float altLen = Mathf.Max(0.05f, desiredDist * stepScales[s]);
                for (int i = 0; i < SlideFallbackAnglesDeg.Length; i++)
                {
                    Vector3 rotDir = Quaternion.Euler(0f, SlideFallbackAnglesDeg[i] * _detourSide, 0f) * baseDir;
                    rotDir.y = 0f;
                    if (rotDir.sqrMagnitude < 1e-6f) continue;
                    rotDir.Normalize();
                    if (TryEvaluateSolidStep(from, rotDir * altLen, out resolved, out movedDist, useExtendedRay: false))
                    {
                        chosenDir = rotDir;
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryDepenetrateFromSolidOverlap(
            Vector3 pos,
            float dt,
            out Vector3 escapedPos,
            out float escapedDist,
            out bool fullyCleared)
        {
            escapedPos = pos;
            escapedDist = 0f;
            fullyCleared = true;
            if (!IsFiniteVec3(pos)) return false;

            float groundY = SampleGround(pos, pos.y);
            if (!IsFinite(groundY)) return false;

            Transform[] ignore = GetIgnoreTransforms();
            if (!CharacterCollisionSweep.IsBlockedAt(pos, groundY, BodyRadius, BodyHeight, MaxStepUp, ignore))
                return false;

            fullyCleared = false;
            if (!CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                pos, groundY, out Vector3 escapeDir, BodyRadius, BodyHeight, MaxStepUp, ignore))
                return false;

            escapeDir.y = 0f;
            if (!IsFiniteVec3(escapeDir) || escapeDir.sqrMagnitude < 1e-6f) return false;
            escapeDir.Normalize();

            float framePush = Mathf.Clamp(JackpotGoblinRules.FleeSpeedMetersPerSecond * Mathf.Max(0.016f, dt), 0.20f, 0.65f);
            float[] fullExitDists = { framePush, BodyRadius * 0.85f, BodyRadius * 1.25f, BodyRadius * 1.85f };

            // Pass 1: busca saída completa livre de qualquer sobreposição sólida.
            for (int dIdx = 0; dIdx < fullExitDists.Length; dIdx++)
            {
                float dist = fullExitDists[dIdx];
                for (int i = 0; i < DepenetrationAnglesDeg.Length; i++)
                {
                    Vector3 dir = Quaternion.Euler(0f, DepenetrationAnglesDeg[i] * _detourSide, 0f) * escapeDir;
                    Vector3 cand = new Vector3(pos.x + dir.x * dist, pos.y, pos.z + dir.z * dist);
                    if (!IsFiniteVec3(cand)) continue;
                    if (_forbiddenZoneCheck != null && _forbiddenZoneCheck(cand) && !_forbiddenZoneCheck(pos)) continue;
                    if (!IsWalkableXZ(cand.x, pos.y, cand.z)) continue;
                    float cgy = SampleGround(cand, pos.y);
                    if (!IsFinite(cgy) || Mathf.Abs(cgy - pos.y) > MaxStepHeightDelta) continue;
                    cand.y = cgy;
                    if (_navCanMove != null && !_navCanMove(pos, cand)) continue;
                    float sweepGroundY = Mathf.Min(pos.y, cgy);
                    if (CharacterCollisionSweep.IsMoveBlockedBySolid(pos, cand, sweepGroundY, BodyRadius, BodyHeight, MaxStepUp, ignore))
                        continue;
                    if (CharacterCollisionSweep.IsBlockedAt(cand, cgy, BodyRadius, BodyHeight, MaxStepUp, ignore))
                        continue;

                    escapedPos = cand;
                    escapedDist = new Vector2(cand.x - pos.x, cand.z - pos.z).magnitude;
                    fullyCleared = true;
                    return true;
                }
            }

            // Pass 2: se não coube saída total em 1 passo, aceita progresso que reduza a penetração sem entrar em novo sólido.
            float partialDist = Mathf.Clamp(JackpotGoblinRules.FleeSpeedMetersPerSecond * Mathf.Max(0.016f, dt), 0.15f, 0.45f);
            for (int i = 0; i < DepenetrationAnglesDeg.Length; i++)
            {
                Vector3 dir = Quaternion.Euler(0f, DepenetrationAnglesDeg[i] * _detourSide, 0f) * escapeDir;
                Vector3 cand = new Vector3(pos.x + dir.x * partialDist, pos.y, pos.z + dir.z * partialDist);
                if (!IsFiniteVec3(cand)) continue;
                if (_forbiddenZoneCheck != null && _forbiddenZoneCheck(cand) && !_forbiddenZoneCheck(pos)) continue;
                if (!IsWalkableXZ(cand.x, pos.y, cand.z)) continue;
                float cgy = SampleGround(cand, pos.y);
                if (!IsFinite(cgy) || Mathf.Abs(cgy - pos.y) > MaxStepHeightDelta) continue;
                cand.y = cgy;
                if (_navCanMove != null && !_navCanMove(pos, cand)) continue;
                float sweepGroundY = Mathf.Min(pos.y, cgy);
                if (CharacterCollisionSweep.IsMoveBlockedBySolid(pos, cand, sweepGroundY, BodyRadius, BodyHeight, MaxStepUp, ignore))
                    continue;

                escapedPos = cand;
                escapedDist = new Vector2(cand.x - pos.x, cand.z - pos.z).magnitude;
                fullyCleared = false;
                return true;
            }

            return false;
        }

        private bool TryTriggerStuckPortalReposition(Vector3 pos, Vector3 threatPos)
        {
            Vector3 away = pos - threatPos;
            away.y = 0f;
            if (!IsFiniteVec3(away) || away.sqrMagnitude < 0.001f)
                away = _fleeDir.sqrMagnitude > 0.001f ? _fleeDir : Vector3.forward;
            away.y = 0f;
            if (away.sqrMagnitude < 0.001f) away = Vector3.forward;
            away.Normalize();

            Vector3 dest = FindSafePortalPoint(pos, away, 4.6f, out Vector3 portalDir, out bool foundClear, avoidHeroAndAllies: true);
            if (!foundClear) return false;

            float dx = dest.x - pos.x;
            float dz = dest.z - pos.z;
            if (dx * dx + dz * dz < 0.25f) return false;

            Vector3 arrivalDir = dest - threatPos;
            arrivalDir.y = 0f;
            if (!IsFiniteVec3(arrivalDir) || arrivalDir.sqrMagnitude < 0.001f)
                arrivalDir = portalDir.sqrMagnitude > 0.001f ? portalDir : away;
            arrivalDir.Normalize();

            GoldenJackpotPortalVfx.Spawn(pos, Quaternion.LookRotation(away, Vector3.up), holdSeconds: 0.90f, scale: 1.08f);
            GoldenJackpotPortalVfx.Spawn(dest, Quaternion.LookRotation(arrivalDir, Vector3.up), holdSeconds: 0.95f, scale: 1.08f);
            SfxBus.RaiseChestOpened(dest, super: false);

            transform.position = dest;
            _fleeDir = arrivalDir;
            transform.rotation = Quaternion.LookRotation(_fleeDir, Vector3.up);
            return true;
        }

        private bool TryEvaluateSolidStep(Vector3 from, Vector3 stepDelta, out Vector3 resolved, out float movedDist, bool useExtendedRay = true)
        {
            resolved = from;
            movedDist = 0f;
            Vector3 to = new Vector3(from.x + stepDelta.x, from.y, from.z + stepDelta.z);
            if (!CanStepBetween(from, to, checkHeroBody: true, useExtendedRay: useExtendedRay))
                return false;
            float gy = SampleGround(to, from.y);
            if (!IsFinite(gy) || Mathf.Abs(gy - from.y) > MaxStepHeightDelta)
                return false;
            to.y = gy;
            resolved = to;
            movedDist = new Vector2(to.x - from.x, to.z - from.z).magnitude;
            return true;
        }

        private bool CanOccupyWorldPoint(Vector3 pos, float fallbackY)
        {
            if (!IsFiniteVec3(pos) || !IsFinite(fallbackY)) return false;
            if (_forbiddenZoneCheck != null && _forbiddenZoneCheck(pos)) return false;
            if (!IsWalkableXZ(pos.x, fallbackY, pos.z)) return false;
            float gy = SampleGround(pos, fallbackY);
            if (!IsFinite(gy) || Mathf.Abs(gy - fallbackY) > MaxStepHeightDelta) return false;
            return !CharacterCollisionSweep.IsBlockedAt(pos, gy, BodyRadius, BodyHeight, MaxStepUp, GetIgnoreTransforms());
        }

        private bool CanStepBetween(Vector3 from, Vector3 to, bool checkHeroBody, bool useExtendedRay = true)
        {
            if (!IsFiniteVec3(from) || !IsFiniteVec3(to)) return false;
            if (_forbiddenZoneCheck != null && _forbiddenZoneCheck(to) && !_forbiddenZoneCheck(from))
                return false;
            if (_navCanMove != null && !_navCanMove(from, to)) return false;
            if (!IsWalkableXZ(to.x, from.y, to.z)) return false;
            float gy = SampleGround(to, from.y);
            if (!IsFinite(gy) || Mathf.Abs(gy - from.y) > MaxStepHeightDelta) return false;

            float sweepGroundY = Mathf.Min(from.y, gy);
            if (CharacterCollisionSweep.IsMoveBlockedBySolid(from, to, sweepGroundY, BodyRadius, BodyHeight, MaxStepUp, GetIgnoreTransforms()))
                return false;

            Vector3 flat = to - from;
            flat.y = 0f;
            float dist = flat.magnitude;
            if (dist > 0.01f)
            {
                Vector3 dir = flat / dist;
                Vector3 rayA = from + Vector3.up * 0.85f;
                float rayExtra = useExtendedRay ? BodyRadius : 0.08f;
                Vector3 rayB = rayA + dir * (dist + rayExtra);
                if (SegmentHitsWorldObstacle(rayA, rayB, endpointTrim: 0.02f))
                    return false;
            }

            if (checkHeroBody && IsBlockedByAllyBody(from, to, checkPointOnly: false))
                return false;

            return true;
        }

        private Transform[] GetIgnoreTransforms()
        {
            int allyCount = _allyTransforms != null ? _allyTransforms.Length : 0;
            int needed = 2 + allyCount;
            if (_ignoreTransforms == null || _ignoreTransforms.Length != needed)
                _ignoreTransforms = new Transform[needed];
            _ignoreTransforms[0] = transform;
            _ignoreTransforms[1] = _heroTransform;
            for (int i = 0; i < allyCount; i++)
                _ignoreTransforms[2 + i] = _allyTransforms[i];
            return _ignoreTransforms;
        }

        private bool SegmentHitsWorldObstacle(Vector3 startWorld, Vector3 endWorld, float endpointTrim = 0.02f)
        {
            if (!IsFiniteVec3(startWorld) || !IsFiniteVec3(endWorld))
                return true;

            Vector3 delta = endWorld - startWorld;
            float dist = delta.magnitude;
            if (dist <= Mathf.Max(0.05f, endpointTrim * 2f + 0.05f))
                return false;

            Vector3 dir = delta / dist;
            Vector3 rayStart = startWorld + dir * endpointTrim;
            float rayDist = dist - endpointTrim * 2f;
            if (rayDist <= 0.05f)
                return false;

            Transform[] ignore = GetIgnoreTransforms();
            int count = Physics.RaycastNonAlloc(
                rayStart,
                dir,
                RayHitsBuffer,
                rayDist,
                CharacterCollisionSweep.ObstacleLayerMask,
                QueryTriggerInteraction.Ignore);

            int obstacleLayer = SolidWorldPropColliders.ObstacleLayerIndex;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = RayHitsBuffer[i];
                Collider col = hit.collider;
                if (col == null || !col.enabled || col.isTrigger) continue;
                if (col is TerrainCollider) continue;
                if (hit.normal.y > 0.72f) continue;

                Transform tr = col.transform;
                if (CharacterCollisionSweep.ShouldIgnore(tr, ignore)) continue;
                if (tr.GetComponentInParent<HeroAnimationController>() != null) continue;
                if (tr.GetComponentInParent<CharacterController>() != null) continue;

                bool onObstacleLayer = obstacleLayer > 0 && tr.gameObject.layer == obstacleLayer;
                if (!onObstacleLayer)
                {
                    if (SolidWorldPropColliders.IsWalkableGroundCollider(col)) continue;
                    if (IsGroundWaterOrActorName(tr)) continue;
                }
                return true;
            }

            return false;
        }

        private static bool IsGroundWaterOrActorName(Transform tr)
        {
            string n = tr.name;
            if (!string.IsNullOrEmpty(n) && (
                n.IndexOf("Ground", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Terrain", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("FloorCollider", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Acid_River", StringComparison.OrdinalIgnoreCase) >= 0 ||
                n.IndexOf("Water", StringComparison.OrdinalIgnoreCase) >= 0))
                return true;

            for (Transform cur = tr; cur != null; cur = cur.parent)
            {
                string cn = cur.name;
                if (string.IsNullOrEmpty(cn)) continue;
                if (cn.StartsWith("Mob_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Enemy_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Monster_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Boss_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("StrategicMiniBoss_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("PROC_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Serpent_Colossus", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("PH_GuardiaoDoCristal", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("PH_Soldado", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Soldado_Lanceiro_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Soldado_Mago_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Pet_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("FX_", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("WorldLoot", StringComparison.OrdinalIgnoreCase)
                    || cn.StartsWith("Hero", StringComparison.OrdinalIgnoreCase)
                    || (cn.StartsWith("Valerius", StringComparison.OrdinalIgnoreCase)
                        && !cn.StartsWith("ValeriusPeak", StringComparison.OrdinalIgnoreCase))
                    || cn.StartsWith("Aurelia", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private static bool IsFiniteVec3(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private Vector3 FindSafePortalPoint(Vector3 origin, Vector3 preferredDir, float desiredDist, out Vector3 chosenDir)
        {
            return FindSafePortalPoint(origin, preferredDir, desiredDist, out chosenDir, out _, avoidHeroAndAllies: false);
        }

        private Vector3 FindSafePortalPoint(
            Vector3 origin,
            Vector3 preferredDir,
            float desiredDist,
            out Vector3 chosenDir,
            out bool foundClear,
            bool avoidHeroAndAllies)
        {
            foundClear = false;
            Vector3 baseDir = preferredDir;
            baseDir.y = 0f;
            if (!IsFiniteVec3(baseDir) || baseDir.sqrMagnitude < 0.001f) baseDir = Vector3.forward;
            baseDir.Normalize();
            chosenDir = baseDir;

            if (!IsFiniteVec3(origin))
            {
                Debug.LogWarning("[JackpotGoblinRuntimeActor] FindSafePortalPoint received non-finite origin.");
                return Vector3.zero;
            }

            Transform[] ignore = GetIgnoreTransforms();
            float clampedDesired = Mathf.Max(0.8f, desiredDist);
            float shortDist = Mathf.Min(clampedDesired, 1.4f);
            float[] dists =
            {
                clampedDesired,
                shortDist,
                clampedDesired + 1.5f,
                clampedDesired + 3.2f,
                clampedDesired + 5.2f,
                clampedDesired + 7.5f
            };

            // Pass 1 exige varredura de cápsula livre; Pass 2 cobre origem sobreposta mantendo destino 100% livre.
            for (int pass = 0; pass < 2; pass++)
            {
                bool requireSweep = pass == 0;
                for (int dIdx = 0; dIdx < dists.Length; dIdx++)
                {
                    float dist = dists[dIdx];
                    if (dIdx == 1 && Mathf.Abs(dist - dists[0]) < 0.05f) continue;

                    for (int i = 0; i < PortalCandidateAnglesDeg.Length; i++)
                    {
                        Vector3 dir = Quaternion.Euler(0f, PortalCandidateAnglesDeg[i] * _detourSide, 0f) * baseDir;
                        Vector3 cand = origin + dir * dist;
                        if (!IsFiniteVec3(cand)) continue;
                        if (_forbiddenZoneCheck != null && _forbiddenZoneCheck(cand)) continue;
                        if (!IsWalkableXZ(cand.x, origin.y, cand.z)) continue;
                        float py = SampleGround(cand, origin.y);
                        if (!IsFinite(py) || Mathf.Abs(py - origin.y) > 1.8f) continue;
                        cand.y = py;
                        if (_navCanMove != null && !_navCanMove(origin, cand)) continue;
                        if (avoidHeroAndAllies && IsBlockedByAllyBody(cand, cand, checkPointOnly: true)) continue;
                        if (CharacterCollisionSweep.IsBlockedAt(cand, py, BodyRadius, BodyHeight, MaxStepUp, ignore))
                            continue;
                        if (requireSweep && !CharacterCollisionSweep.TrySweep(
                            origin, cand, Mathf.Min(origin.y, py), out _,
                            BodyRadius, BodyHeight, MaxStepUp, CharacterCollisionSweep.DefaultSkinMeters, ignore))
                            continue;

                        chosenDir = dir;
                        foundClear = true;
                        return cand;
                    }
                }
            }

            if (avoidHeroAndAllies)
                return FindSafePortalPoint(origin, preferredDir, desiredDist, out chosenDir, out foundClear, avoidHeroAndAllies: false);

            Debug.LogWarning($"[JackpotGoblinRuntimeActor] FindSafePortalPoint found zero clear spots around {origin} (desiredDist={desiredDist:F2}); falling back to origin.");
            return origin;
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

            _escapePortalPos = FindSafePortalPoint(_landingPos, fwd, 2.4f, out Vector3 portalDir);
            if (portalDir.sqrMagnitude > 0.001f)
                transform.rotation = Quaternion.LookRotation(portalDir, Vector3.up);
            if (_hasAuthoredAnim)
                PlayClip(_runClip ?? _idleClip, fadeSeconds: 0.10f, speed: 1.1f);

            GoldenJackpotPortalVfx.Spawn(_escapePortalPos, Quaternion.LookRotation(-portalDir, Vector3.up), holdSeconds: 1.10f, scale: 1.12f);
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
            float total = _hasAuthoredAnim && !string.IsNullOrEmpty(_deathClip) ? _deathAnimDuration : 1.15f;
            float t = Mathf.Clamp01(_phaseClock / total);
            if (_visualPivot != null)
            {
                if (_hasAuthoredAnim && !string.IsNullOrEmpty(_deathClip))
                {
                    _visualPivot.localPosition = Vector3.zero;
                    _visualPivot.localRotation = Quaternion.identity;
                    _visualPivot.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, Mathf.Max(0f, (t - 0.70f) / 0.30f));
                }
                else
                {
                    _visualPivot.localPosition = new Vector3(0f, -0.35f * t, 0f);
                    _visualPivot.localRotation = Quaternion.Euler(82f * t, 0f, 18f * t);
                    _visualPivot.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, Mathf.Max(0f, (t - 0.55f) / 0.45f));
                }
            }
            if (_beaconLight != null) _beaconLight.intensity = Mathf.Lerp(7f, 0f, t);
            if (t >= 1f)
            {
                Destroy(gameObject);
            }
        }

        public void ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc = null)
        {
            int dealt = ApplyDamage(rawDamage, isCrit);
            if (dealt > 0)
            {
                var kind = FloatingDamageNumberSystem.ResolveKindFromHit(skillTag, element, forceMagicStat: element != ElementType.Physical);
                Vector3 headAnchor = transform.position + Vector3.up * (VisualHeightMeters + 0.25f);
                FloatingDamageNumberSystem.SpawnAtWorldAnchor(
                    headAnchor,
                    dealt,
                    kind,
                    isCrit,
                    isHeadshot: false,
                    customLabel: null,
                    mergeTicks: false,
                    attackArc: attackArc,
                    anchorIsFeet: false);
            }
        }

        /// <summary>
        /// No-op intencional exigido por <see cref="IWorldCombatTarget"/>: o Coletor Dourado não é boss
        /// (<see cref="IsBoss"/> == <c>false</c>, <see cref="Rank"/> == <see cref="MonsterCombatRank.General"/>)
        /// e opera com ciclo de vida próprio via portal dourado (espera, fuga de 60s e escape/despawn).
        /// Resetar HP, fase ou <c>_milestonesDropped</c> quebraria o timer de escape e permitiria repetir
        /// drops proporcionais de loot a cada reset.
        /// </summary>
        public void ResetBossEncounterState() { }

        public int ApplyDamage(int rawDamage, bool isCrit = false)
        {
            if (!IsTargetable) return 0;
            int dealt = Mathf.Max(1, rawDamage);
            float hpBefore = Hp;
            Hp = Mathf.Max(0f, Hp - dealt);
            _hitFlashTimer = 0.22f;
            if (isCrit) _stumbleTimer = 0.35f;
            _bannerHud?.NotifyHit();

            if (Hp > 0.01f)
            {
                _aggroed = true;
                if (_hasAuthoredAnim && !string.IsNullOrEmpty(_hitClip))
                {
                    _hitAnimTimer = 0.30f;
                    PlayClip(_hitClip, fadeSeconds: 0.05f, speed: 1.0f);
                }

                // Só começa a correr e dispara o timer de 60s após levar o primeiro golpe!
                if (Phase == JackpotGoblinPhase.IdleWaiting)
                    TriggerFlee();
            }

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
            else
            {
                SyncBannerHud();
            }

            return dealt;
        }

        private void KillWithJackpot()
        {
            if (!Alive) return;
            Alive = false;
            Phase = JackpotGoblinPhase.Dead;
            _phaseClock = 0f;
            _hitAnimTimer = 0f;
            _bannerHud?.DismissAndDestroy();
            _bannerHud = null;

            if (_fleeTrail != null)
            {
                var em = _fleeTrail.emission;
                em.rateOverTime = 0f;
            }
            if (_hasAuthoredAnim && !string.IsNullOrEmpty(_deathClip))
                PlayClip(_deathClip, fadeSeconds: 0.06f, speed: 1.0f);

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

        private bool IsWalkableXZ(float x, float y, float z)
        {
            if (!IsFinite(x) || !IsFinite(y) || !IsFinite(z)) return false;
            if (_walkableCheck == null) return true;
            return _walkableCheck(new Vector3(x, y, z));
        }

        private float SampleGround(Vector3 pos, float fallbackY)
        {
            if (_groundYSampler != null)
                return _groundYSampler(pos, fallbackY);
            return fallbackY;
        }

        private void OnDestroy()
        {
            if (_bannerHud != null)
            {
                _bannerHud.DismissAndDestroy();
                _bannerHud = null;
            }
            for (int i = 0; i < _runtimeMaterials.Count; i++)
            {
                if (_runtimeMaterials[i] != null)
                    Destroy(_runtimeMaterials[i]);
            }
            _runtimeMaterials.Clear();
            if (_registered && ActiveByScene.TryGetValue(_registeredScene, out var cur) && cur == this)
                ActiveByScene.Remove(_registeredScene);
            _registered = false;
        }

        private void SyncBannerHud()
        {
            if (_bannerHud == null) return;
            bool visible = Alive && Phase != JackpotGoblinPhase.Escaped && Phase != JackpotGoblinPhase.Dead;
            _bannerHud.SetState(visible, _isEnglish, Level, Hp, MaxHp, RemainingSeconds, Phase, IdleWaitRemainingSeconds);
            if (!visible)
            {
                _bannerHud.DismissAndDestroy();
                _bannerHud = null;
            }
        }
    }
}
