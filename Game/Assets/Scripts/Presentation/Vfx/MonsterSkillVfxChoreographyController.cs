using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador modular, zero-leak e re-trigger safe da coreografia AAA em 4 fases para as
    /// 19 habilidades de monstros (12 da 1ª fase + 7 da 2ª fase).
    /// Usa os sprites 512x512 RGBA em Resources/VFX/MonsterSkills/&lt;key&gt;_a1..a8 com
    /// MaterialPropertyBlock + cache de materiais (mesmo padrão do VanguardSkillsChoreographyController).
    /// </summary>
    public sealed class MonsterSkillVfxChoreographyController : MonoBehaviour
    {
        private const string ResPrefix = "VFX/MonsterSkills/";
        private const string VaelSpriteShaderResource = "Shaders/VFX/Vael/PD_VaelSprite";
        private const int MaxActiveSkillVfx = 12;

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropBaseMap = Shader.PropertyToID("_BaseMap");
        private static readonly int PropTintColor = Shader.PropertyToID("_TintColor");
        private static readonly int PropBaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropFade = Shader.PropertyToID("_Fade");
        private static readonly int PropIntensity = Shader.PropertyToID("_Intensity");
        private static readonly int PropPeak = Shader.PropertyToID("_Peak");
        private static readonly int PropAdditive = Shader.PropertyToID("_Additive");

        private static MonsterSkillVfxChoreographyController _instance;
        private static readonly List<MonsterSkillVfxChoreographyController> _instances = new List<MonsterSkillVfxChoreographyController>();

        private readonly Dictionary<string, Texture2D[]> _frameCache = new Dictionary<string, Texture2D[]>();
        private readonly Dictionary<Texture2D, Material> _matCache = new Dictionary<Texture2D, Material>();
        private readonly Dictionary<int, Mesh> _quadCache = new Dictionary<int, Mesh>();
        private readonly List<ActiveSkillFx> _active = new List<ActiveSkillFx>();
        private Shader _spriteShader;
        private bool _usingVaelSpriteShader;
        private Camera _cachedCamera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticState()
        {
            if (_instance != null)
                SceneManager.sceneUnloaded -= _instance.HandleSceneUnloaded;
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                if (_instances[i] != null)
                    SceneManager.sceneUnloaded -= _instances[i].HandleSceneUnloaded;
            }
            _instance = null;
            _instances.Clear();
        }

        private sealed class ActiveSkillFx
        {
            public GameObject Root;
            public Transform Owner;
            public bool HasOwner;
            public string SpriteKey;
            public float CasterHeightOffset;
            public MeshRenderer MainMr;
            public MeshRenderer GroundMr;
            public Transform StreamPivot;
            public MeshRenderer StreamMr;
            public MeshRenderer[] BoltMrs;
            public MaterialPropertyBlock MainMpb;
            public MaterialPropertyBlock GroundMpb;
            public MaterialPropertyBlock StreamMpb;
            public MaterialPropertyBlock[] BoltMpbs;
            public Texture2D[] Frames;
            public Color Tint;
            public Vector3 CasterOrigin;
            public Vector3 TargetPos;
            public Vector3 ForwardFlat;
            public float Radius;
            public float TelegraphSeconds;
            public float ActiveSeconds;
            public float Elapsed;
            public MonsterSkillVfxDelivery Delivery;
        }

        public static MonsterSkillVfxChoreographyController EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("MonsterSkillVfxChoreographyController");
            DontDestroyOnLoad(go);
            _instance = go.AddComponent<MonsterSkillVfxChoreographyController>();
            return _instance;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this) { Destroy(gameObject); return; }
            _instance = this;
            if (!_instances.Contains(this)) _instances.Add(this);
            ResolveSpriteShader();
            GetQuadMeshForRoll(0);
        }

        private void ResolveSpriteShader()
        {
            var vaelSh = Resources.Load<Shader>(VaelSpriteShaderResource) ?? Shader.Find("PlanetDiscover/VFX/VaelSprite");
            if (IsUsableShader(vaelSh))
            {
                _spriteShader = vaelSh;
                _usingVaelSpriteShader = true;
                return;
            }

            _usingVaelSpriteShader = false;
            // Somente fallbacks compatíveis com URP (sem Built-In Unlit/Transparent que vira magenta/ausente no build).
            Shader fallback = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (!IsUsableShader(fallback)) fallback = Shader.Find("Universal Render Pipeline/Unlit");
            if (!IsUsableShader(fallback)) fallback = Shader.Find("Sprites/Default");
            _spriteShader = IsUsableShader(fallback) ? fallback : null;
        }

        private static bool IsUsableShader(Shader sh)
        {
            if (sh == null || !sh.isSupported) return false;
            return !string.Equals(sh.name, "Hidden/InternalErrorShader", StringComparison.Ordinal);
        }

        private void OnEnable()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            SceneManager.sceneUnloaded += HandleSceneUnloaded;
        }

        private void OnDisable()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
        }

        private void HandleSceneUnloaded(Scene unloadedScene)
        {
            CancelAll();
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            if (_instance == this) _instance = null;
            _instances.Remove(this);
            CancelAll();
            foreach (var kv in _matCache)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _matCache.Clear();
            foreach (var kv in _quadCache)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _quadCache.Clear();
        }

        public static void Trigger(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos, float casterHeightMeters = 1.6f)
        {
            if (spec == null || string.IsNullOrEmpty(spec.VfxSpriteKey)) return;
            EnsureInstance().SpawnSkillFx(spec, casterPos, targetPos, casterHeightMeters, null);
        }

        /// <summary>
        /// Overload opcional que associa o VFX ao Transform dono para cancelamento limpo em morte/stun/interrupção.
        /// </summary>
        public static void Trigger(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos, float casterHeightMeters, Transform owner)
        {
            if (spec == null || string.IsNullOrEmpty(spec.VfxSpriteKey)) return;
            EnsureInstance().SpawnSkillFx(spec, casterPos, targetPos, casterHeightMeters, owner);
        }

        /// <summary>
        /// Cancela e destrói com segurança qualquer VFX de coreografia ativo pertencente a <paramref name="owner"/>.
        /// No-op seguro quando não há instância ativa ou quando <paramref name="owner"/> é nulo.
        /// </summary>
        public static void CancelOwnerIfActive(Transform owner)
        {
            if (owner == null) return;
            for (int i = _instances.Count - 1; i >= 0; i--)
            {
                var inst = _instances[i];
                if (inst == null)
                {
                    _instances.RemoveAt(i);
                    continue;
                }
                inst.CancelForOwner(owner);
            }
            if (_instance != null && !_instances.Contains(_instance))
                _instance.CancelForOwner(owner);
        }

        /// <summary>
        /// Cancela e destrói todos os VFX ativos pertencentes ao Transform informado (ou a qualquer filho dele).
        /// </summary>
        public void CancelForOwner(Transform owner)
        {
            if (owner == null) return;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var fx = _active[i];
                if (fx == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }
                if (fx.Root == null)
                {
                    _active.RemoveAt(i);
                    continue;
                }
                if (fx.Owner == owner || (fx.Owner != null && fx.Owner.IsChildOf(owner)))
                {
                    Destroy(fx.Root);
                    _active.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Cancela e destrói todos os VFX ativos preservando os caches de shader/materiais/malhas.
        /// </summary>
        public void CancelAll()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i]?.Root != null) Destroy(_active[i].Root);
            }
            _active.Clear();
        }

        private MeshRenderer CreateLayerRenderer(Transform parent, string layerName, Texture2D initialTex, int quadRollDeg = 0)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = GetQuadMeshForRoll(quadRollDeg);
            var mr = go.AddComponent<MeshRenderer>();
            var mat = GetMaterialForTexture(initialTex);
            if (mat != null) mr.sharedMaterial = mat;
            else mr.enabled = false;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mr;
        }

        private void SpawnSkillFx(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos, float casterHeightMeters, Transform owner)
        {
            if (!IsUsableShader(_spriteShader))
            {
                ResolveSpriteShader();
                if (!IsUsableShader(_spriteShader)) return;
            }

            var frames = LoadFrames(spec.VfxSpriteKey);
            if (frames == null || frames.Length == 0) return;

            while (_active.Count >= MaxActiveSkillVfx)
            {
                var oldest = _active[0];
                _active.RemoveAt(0);
                if (oldest?.Root != null) Destroy(oldest.Root);
            }

            var delivery = KharDunCustomMonsterClipRules.ResolveVfxDelivery(spec);
            bool isSelfShield = delivery == MonsterSkillVfxDelivery.SelfShieldWard;
            var root = new GameObject("Vfx_" + spec.VfxSpriteKey);

            Vector3 anchorPos = isSelfShield ? casterPos : targetPos;
            float groundY = isSelfShield
                ? casterPos.y + 0.08f
                : Mathf.Min(casterPos.y, targetPos.y) + 0.08f;
            if (VfxGroundAlign.TrySampleGround(anchorPos + Vector3.up * 1.4f, out Vector3 hitPt, out _))
                groundY = hitPt.y + 0.08f;
            Vector3 center = new Vector3(anchorPos.x, groundY, anchorPos.z);
            root.transform.position = center;

            Vector3 forwardFlat = new Vector3(targetPos.x - casterPos.x, 0f, targetPos.z - casterPos.z);
            if (forwardFlat.sqrMagnitude < 0.01f) forwardFlat = Vector3.forward;
            forwardFlat.Normalize();

            float casterHeightOffset = isSelfShield
                ? Mathf.Max(0.95f, casterHeightMeters * 0.56f)
                : Mathf.Max(0.85f, casterHeightMeters * 0.62f);
            Vector3 casterOrigin = isSelfShield
                ? new Vector3(casterPos.x, casterPos.y + casterHeightOffset, casterPos.z)
                : new Vector3(casterPos.x, casterPos.y + casterHeightOffset, casterPos.z) + forwardFlat * 0.55f;
            Vector3 aimTarget = isSelfShield
                ? casterOrigin
                : new Vector3(targetPos.x, groundY + 0.85f, targetPos.z);

            float radius = Mathf.Max(1.45f, spec.AoeRadiusMeters);
            Color tint = new Color(spec.ColorR, spec.ColorG, spec.ColorB, 1f);

            // Camada 0: Telegrafia / anel no chão (evita usar sprites a1 alongados/listras como disco plano)
            int groundIdx = ResolveGroundRingFrameIndex(spec.VfxSpriteKey, frames.Length, delivery);
            var gMr = CreateLayerRenderer(root.transform, "GroundLayer", frames[groundIdx]);
            gMr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            gMr.transform.localScale = Vector3.one * (isSelfShield ? radius * 0.85f : radius * 1.80f);

            // Camada 1: Explosão / pluma / escudo em billboard
            int mainInitIdx = isSelfShield ? 0 : Mathf.Min(1, frames.Length - 1);
            var mMr = CreateLayerRenderer(root.transform, "MainFlipbookLayer", frames[mainInitIdx]);
            if (isSelfShield)
                mMr.transform.position = casterOrigin;
            else
                mMr.transform.localPosition = new Vector3(0f, radius * 0.40f, 0f);
            mMr.transform.localScale = Vector3.one * (isSelfShield ? radius * 0.65f : radius * 1.15f);

            Transform streamPivot = null;
            MeshRenderer streamMr = null;
            MaterialPropertyBlock streamMpb = null;
            MeshRenderer[] boltMrs = null;
            MaterialPropertyBlock[] boltMpbs = null;

            if (delivery == MonsterSkillVfxDelivery.DirectionalBreathJet || delivery == MonsterSkillVfxDelivery.DashSlashTrail)
            {
                int jetIdx = ResolveStreamFrameIndex(spec.VfxSpriteKey, frames.Length, isImpact: false, u: 0f);
                Texture2D jetTex = frames[jetIdx];
                int rollDeg = ResolveStreamSpriteRollDeg(spec.VfxSpriteKey);

                // Pivot mantém escala uniforme (1,1,1) e a rotação do sprite fica baked nas UVs/vértices do quad:
                // zero cisalhamento (shear) mesmo em diagonais 45° e eixo Y sempre alinhado ao vetor alvo.
                var pivotGo = new GameObject("DirectionalStreamPivot");
                pivotGo.transform.SetParent(root.transform, false);
                streamPivot = pivotGo.transform;
                streamPivot.position = (casterOrigin + aimTarget) * 0.5f;
                streamPivot.localScale = Vector3.one;

                streamMr = CreateLayerRenderer(streamPivot, "DirectionalStreamLayer", jetTex, rollDeg);
                streamMr.transform.localRotation = Quaternion.identity;
                streamMr.enabled = false;
                streamMpb = new MaterialPropertyBlock();
            }
            else if (delivery == MonsterSkillVfxDelivery.ProjectileVolley)
            {
                boltMrs = new MeshRenderer[3];
                boltMpbs = new MaterialPropertyBlock[3];
                int boltIdx = ResolveProjectileFrameIndex(spec.VfxSpriteKey, frames.Length);
                Texture2D bTex = frames[boltIdx];
                for (int i = 0; i < boltMrs.Length; i++)
                {
                    boltMrs[i] = CreateLayerRenderer(root.transform, "ProjectileBolt_" + i, bTex);
                    boltMrs[i].transform.position = casterOrigin;
                    boltMrs[i].transform.localScale = Vector3.one * 0.90f;
                    boltMpbs[i] = new MaterialPropertyBlock();
                }
            }

            _active.Add(new ActiveSkillFx
            {
                Root = root,
                Owner = owner,
                HasOwner = owner != null,
                SpriteKey = spec.VfxSpriteKey,
                CasterHeightOffset = casterHeightOffset,
                MainMr = mMr,
                GroundMr = gMr,
                StreamPivot = streamPivot,
                StreamMr = streamMr,
                BoltMrs = boltMrs,
                MainMpb = new MaterialPropertyBlock(),
                GroundMpb = new MaterialPropertyBlock(),
                StreamMpb = streamMpb,
                BoltMpbs = boltMpbs,
                Frames = frames,
                Tint = tint,
                CasterOrigin = casterOrigin,
                TargetPos = aimTarget,
                ForwardFlat = forwardFlat,
                Radius = radius,
                TelegraphSeconds = Mathf.Max(0.30f, spec.TelegraphSeconds),
                ActiveSeconds = 0.85f,
                Elapsed = 0f,
                Delivery = delivery
            });
        }

        private static int ResolveStreamSpriteRollDeg(string spriteKey)
        {
            if (string.IsNullOrEmpty(spriteKey)) return 0;
            string k = spriteKey.ToLowerInvariant();
            // Diagonais (origem em baixo-esquerda (0,0) -> ponta em cima-direita (1,1)): gira +45° p/ +Y
            if (k.Contains("dragaozinho_cristal_jade")
                || k.Contains("garca_rasante_relojoeiro")
                || k.Contains("cavaleiro_corte_vazio"))
                return 45;
            // Horizontais (origem à esquerda (0,0.5) -> ponta à direita (1,0.5)): gira +90° p/ +Y
            if (k.Contains("f2_robo_varredura_laser")
                || k.Contains("olho_fenda_solar")
                || k.Contains("escorpiao_cauda_prisma"))
                return 90;
            // Apex no topo (0.5,1) -> leque triplo abrindo para baixo (0.5,0): gira 180° p/ +Y
            if (k.Contains("hidra_sopro_triplo"))
                return 180;
            return 0;
        }

        private static int ResolveGroundRingFrameIndex(string spriteKey, int frameCount, MonsterSkillVfxDelivery delivery)
        {
            if (frameCount <= 1) return 0;
            string k = (spriteKey ?? string.Empty).ToLowerInvariant();
            // a1 é 3 pontos horizontais (elongation ~99); a5 é o vórtice circular de fogo
            if (k.Contains("hidra_sopro_triplo") && frameCount > 4) return 4;
            // a1 é farpa vertical estreita; a5 é explosão radial cristalina
            if (k.Contains("vespa_enxame_cristal") && frameCount > 4) return 4;
            // a1 é cristal diagonal isolado; a4 é starburst prismático circular
            if (k.Contains("escorpiao_cauda_prisma") && frameCount > 3) return 3;
            // a1 é cometa orbital; a2 é mandala circular
            if (k.Contains("f2_mago_orbita_arcana") && frameCount > 1) return 1;
            // a1 é escudo hexagonal vertical; a6 é anel concêntrico no chão
            if ((delivery == MonsterSkillVfxDelivery.SelfShieldWard || k.Contains("f2_carapaca_muralha")) && frameCount > 5) return 5;
            return 0;
        }

        private static int ResolveStreamFrameIndex(string spriteKey, int frameCount, bool isImpact, float u)
        {
            if (frameCount <= 1) return 0;
            string k = (spriteKey ?? string.Empty).ToLowerInvariant();
            if (k.Contains("hidra_sopro_triplo"))
                return Mathf.Clamp(isImpact ? (u < 0.55f ? 2 : 1) : 1, 0, frameCount - 1);
            if (k.Contains("f2_robo_varredura_laser"))
                return Mathf.Clamp(isImpact ? (u < 0.65f ? 1 : 2) : 1, 0, frameCount - 1);
            if (k.Contains("olho_fenda_solar"))
                return Mathf.Clamp(2, 0, frameCount - 1);
            if (k.Contains("escorpiao_cauda_prisma"))
                return Mathf.Clamp(isImpact ? (u < 0.65f ? 2 : 4) : 2, 0, frameCount - 1);
            if (k.Contains("cavaleiro_corte_vazio"))
                return Mathf.Clamp(isImpact ? (u < 0.5f ? 2 : 1) : 1, 0, frameCount - 1);
            if (k.Contains("garca_rasante_relojoeiro"))
                return Mathf.Clamp(isImpact ? (u < 0.5f ? 3 : 2) : 2, 0, frameCount - 1);
            if (k.Contains("dragaozinho_cristal_jade"))
                return Mathf.Clamp(isImpact ? 3 : 2, 0, frameCount - 1);
            return Mathf.Clamp(frameCount > 3 ? 3 : (frameCount > 2 ? 2 : 0), 0, frameCount - 1);
        }

        private static int ResolveProjectileFrameIndex(string spriteKey, int frameCount)
        {
            if (frameCount <= 1) return 0;
            string k = (spriteKey ?? string.Empty).ToLowerInvariant();
            if (k.Contains("f2_mago_orbita_arcana")) return 0; // orbe-cometa
            if (k.Contains("f2_serpente_lanca_veneno") && frameCount > 2) return 2; // lança horizontal
            return frameCount > 3 ? 3 : 0;
        }

        private static Quaternion ComputeStreamBasisRotation(Vector3 dir, Vector3 midPos, Camera cam)
        {
            Vector3 axisY = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            Vector3 toCam = cam != null ? (cam.transform.position - midPos) : Vector3.up;
            if (toCam.sqrMagnitude < 1e-4f) toCam = Vector3.up;

            // Base ortonormal com local +Y = direção real do feixe e normal frontal (-Z) voltada à câmera
            Vector3 axisX = Vector3.Cross(toCam, axisY);
            if (axisX.sqrMagnitude < 1e-4f)
            {
                Vector3 fallbackRef = Mathf.Abs(Vector3.Dot(axisY, Vector3.up)) < 0.9f ? Vector3.up : Vector3.right;
                axisX = Vector3.Cross(fallbackRef, axisY);
            }
            axisX.Normalize();
            Vector3 axisZ = Vector3.Cross(axisX, axisY).normalized;
            return Quaternion.LookRotation(axisZ, axisY);
        }

        private Camera ResolveActiveCamera()
        {
            var cam = Camera.main;
            if (cam != null)
            {
                _cachedCamera = cam;
                return cam;
            }
            return (_cachedCamera != null && _cachedCamera.isActiveAndEnabled) ? _cachedCamera : null;
        }

        private void Update()
        {
            if (_active.Count == 0) return;
            float dt = Time.deltaTime;
            var cam = ResolveActiveCamera();

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var fx = _active[i];
                if (fx == null || fx.Root == null) { _active.RemoveAt(i); continue; }
                if (fx.HasOwner && (fx.Owner == null || !fx.Owner.gameObject.activeInHierarchy))
                {
                    Destroy(fx.Root);
                    _active.RemoveAt(i);
                    continue;
                }

                fx.Elapsed += dt;
                float total = fx.TelegraphSeconds + fx.ActiveSeconds;
                if (fx.Elapsed >= total)
                {
                    Destroy(fx.Root);
                    _active.RemoveAt(i);
                    continue;
                }

                if (fx.Delivery == MonsterSkillVfxDelivery.SelfShieldWard && fx.Owner != null)
                {
                    Vector3 ownerPos = fx.Owner.position;
                    fx.Root.transform.position = new Vector3(ownerPos.x, ownerPos.y + 0.08f, ownerPos.z);
                    fx.CasterOrigin = new Vector3(ownerPos.x, ownerPos.y + fx.CasterHeightOffset, ownerPos.z);
                    fx.TargetPos = fx.CasterOrigin;
                }

                if (cam != null && fx.MainMr != null)
                    fx.MainMr.transform.rotation = cam.transform.rotation;

                if (fx.Elapsed < fx.TelegraphSeconds)
                {
                    float t = Mathf.Clamp01(fx.Elapsed / fx.TelegraphSeconds);
                    UpdateTelegraphPhase(fx, t, dt, cam);
                }
                else
                {
                    float u = Mathf.Clamp01((fx.Elapsed - fx.TelegraphSeconds) / fx.ActiveSeconds);
                    UpdateImpactPhase(fx, u, dt, cam);
                }
            }
        }

        private void UpdateTelegraphPhase(ActiveSkillFx fx, float t, float dt, Camera cam)
        {
            int groundIdx = ResolveGroundRingFrameIndex(fx.SpriteKey, fx.Frames.Length, fx.Delivery);
            var ringTex = fx.Frames[groundIdx];
            var chargeTex = fx.Delivery == MonsterSkillVfxDelivery.SelfShieldWard
                ? fx.Frames[Mathf.Clamp(Mathf.FloorToInt(t * Mathf.Min(2, fx.Frames.Length - 1)), 0, fx.Frames.Length - 1)]
                : (fx.Frames.Length > 1 ? fx.Frames[1] : ringTex);

            if (fx.Delivery == MonsterSkillVfxDelivery.SelfShieldWard)
            {
                float shieldPulse = Mathf.Lerp(0.65f, 1.0f, t);
                ApplyLayer(fx.GroundMr, fx.GroundMpb, ringTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.24f + 0.34f * t), 1.05f);
                fx.GroundMr.transform.localScale = Vector3.one * (fx.Radius * 0.90f * shieldPulse);
                fx.GroundMr.transform.Rotate(0f, 0f, 38f * dt, Space.Self);

                fx.MainMr.transform.position = fx.CasterOrigin;
                fx.MainMr.transform.localScale = Vector3.one * (fx.Radius * Mathf.Lerp(0.45f, 0.85f, t));
                ApplyLayer(fx.MainMr, fx.MainMpb, chargeTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.32f + 0.56f * t), 1.18f);
                return;
            }

            // Ground warning ring mais sutil e alinhado ao raio real
            float pulse = Mathf.Lerp(0.55f, 0.95f, t);
            float groundAlpha = (fx.Delivery == MonsterSkillVfxDelivery.DirectionalBreathJet ? 0.22f : 0.28f) + 0.32f * t;
            ApplyLayer(fx.GroundMr, fx.GroundMpb, ringTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, groundAlpha), 1.02f);
            fx.GroundMr.transform.localScale = Vector3.one * (fx.Radius * 1.92f * pulse);
            if (fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse)
                fx.GroundMr.transform.Rotate(0f, 0f, 45f * dt, Space.Self);

            // Carga na boca/corpo do monstro (ou sobre o alvo no pulso)
            if (fx.Delivery == MonsterSkillVfxDelivery.DirectionalBreathJet
                || fx.Delivery == MonsterSkillVfxDelivery.ProjectileVolley
                || fx.Delivery == MonsterSkillVfxDelivery.DashSlashTrail)
            {
                fx.MainMr.transform.position = fx.CasterOrigin;
                float chargeScale = Mathf.Lerp(0.35f, 1.05f, t) * Mathf.Min(1.75f, fx.Radius * 0.52f);
                fx.MainMr.transform.localScale = Vector3.one * chargeScale;
                ApplyLayer(fx.MainMr, fx.MainMpb, chargeTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.35f + 0.55f * t), 1.22f);
            }
            else
            {
                fx.MainMr.transform.localPosition = new Vector3(0f, fx.Radius * 0.32f, 0f);
                fx.MainMr.transform.localScale = Vector3.one * (fx.Radius * Mathf.Lerp(0.50f, 0.98f, t));
                ApplyLayer(fx.MainMr, fx.MainMpb, chargeTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.16f + 0.38f * t), 1.08f);
            }

            if (fx.StreamMr != null && fx.StreamPivot != null)
            {
                float grow = Mathf.Clamp01((t - 0.35f) / 0.65f);
                if (grow <= 0.01f)
                {
                    fx.StreamMr.enabled = false;
                }
                else
                {
                    fx.StreamMr.enabled = true;
                    Vector3 headPos = Vector3.Lerp(fx.CasterOrigin, fx.TargetPos, grow);
                    Vector3 mid = (fx.CasterOrigin + headPos) * 0.5f;
                    Vector3 fullDir = fx.TargetPos - fx.CasterOrigin;
                    if (fullDir.sqrMagnitude < 0.01f) fullDir = fx.ForwardFlat;

                    fx.StreamPivot.position = mid;
                    fx.StreamPivot.rotation = ComputeStreamBasisRotation(fullDir, mid, cam);
                    fx.StreamPivot.localScale = Vector3.one;

                    float len = Mathf.Max(0.45f, Vector3.Distance(fx.CasterOrigin, headPos));
                    float maxW = Mathf.Min(fx.Radius * 0.72f, 2.8f);
                    fx.StreamMr.transform.localRotation = Quaternion.identity;
                    fx.StreamMr.transform.localScale = new Vector3(Mathf.Lerp(0.40f, maxW, grow), len * 1.08f, 1f);

                    int jetIdx = ResolveStreamFrameIndex(fx.SpriteKey, fx.Frames.Length, isImpact: false, u: grow);
                    ApplyLayer(fx.StreamMr, fx.StreamMpb, fx.Frames[jetIdx], new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, grow * 0.74f), 1.22f);
                }
            }

            if (fx.BoltMrs != null)
            {
                Vector3 side = Vector3.Cross(Vector3.up, fx.ForwardFlat).normalized;
                int boltIdx = ResolveProjectileFrameIndex(fx.SpriteKey, fx.Frames.Length);
                Texture2D bTex = fx.Frames[boltIdx];
                for (int b = 0; b < fx.BoltMrs.Length; b++)
                {
                    float startFrac = 0.25f + b * 0.14f;
                    float bt = Mathf.Clamp01((t - startFrac) / Mathf.Max(0.15f, 1f - startFrac));
                    float arcLift = Mathf.Sin(bt * Mathf.PI) * (1.20f + b * 0.30f);
                    float lat = (b - 1) * 0.65f * Mathf.Sin(bt * Mathf.PI);
                    Vector3 bPos = Vector3.Lerp(fx.CasterOrigin, fx.TargetPos, bt) + Vector3.up * arcLift + side * lat;
                    fx.BoltMrs[b].transform.position = bPos;
                    if (cam != null) fx.BoltMrs[b].transform.rotation = cam.transform.rotation;
                    fx.BoltMrs[b].transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.05f, bt);
                    float bAlpha = t < startFrac ? 0f : Mathf.Clamp01(0.55f + 0.45f * bt);
                    ApplyLayer(fx.BoltMrs[b], fx.BoltMpbs[b], bTex, Color.Lerp(fx.Tint, Color.white, bt * 0.45f) * new Color(1f, 1f, 1f, bAlpha), 1.28f);
                }
            }
        }

        private void UpdateImpactPhase(ActiveSkillFx fx, float u, float dt, Camera cam)
        {
            float alpha = u < 0.22f ? 1f : Mathf.Clamp01(1f - (u - 0.22f) / 0.78f);
            float whiteMix = 0.60f * Mathf.Sin(Mathf.Clamp01(u / 0.32f) * Mathf.PI * 0.5f) * (1f - u * 0.5f);
            Color blendedTint = Color.Lerp(fx.Tint, Color.white, whiteMix);

            if (fx.Delivery == MonsterSkillVfxDelivery.SelfShieldWard)
            {
                int shieldIdx = u < 0.45f
                    ? Mathf.Clamp(2 + Mathf.FloorToInt((u / 0.45f) * 2f), 0, fx.Frames.Length - 1)
                    : Mathf.Clamp(6 + Mathf.FloorToInt(((u - 0.45f) / 0.55f) * 2f), 0, fx.Frames.Length - 1);
                fx.MainMr.transform.position = fx.CasterOrigin;
                float shieldScale = fx.Radius * Mathf.Lerp(0.85f, 1.02f, u);
                fx.MainMr.transform.localScale = Vector3.one * shieldScale;
                ApplyLayer(fx.MainMr, fx.MainMpb, fx.Frames[shieldIdx], new Color(blendedTint.r, blendedTint.g, blendedTint.b, alpha * 0.88f), 1.20f);

                int gIdx = ResolveGroundRingFrameIndex(fx.SpriteKey, fx.Frames.Length, fx.Delivery);
                fx.GroundMr.transform.localScale = Vector3.one * (fx.Radius * Mathf.Lerp(0.90f, 1.08f, u));
                ApplyLayer(fx.GroundMr, fx.GroundMpb, fx.Frames[gIdx], new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, alpha * 0.54f), 1.08f);
                fx.GroundMr.transform.Rotate(0f, 0f, -42f * dt, Space.Self);
                return;
            }

            int idx = Mathf.Clamp(2 + Mathf.FloorToInt(u * (fx.Frames.Length - 2)), 0, fx.Frames.Length - 1);
            var tex = fx.Frames[idx];

            // Explosão no alvo (escala moderada para não bloquear a câmera)
            fx.MainMr.transform.localPosition = new Vector3(0f, fx.Radius * (0.34f + 0.16f * u), 0f);
            float burstScale = u < 0.16f ? Mathf.Lerp(0.82f, 1.20f, u / 0.16f) : Mathf.Lerp(1.20f, 0.95f, (u - 0.16f) / 0.84f);
            fx.MainMr.transform.localScale = Vector3.one * (fx.Radius * 1.15f * burstScale);
            ApplyLayer(fx.MainMr, fx.MainMpb, tex, new Color(blendedTint.r, blendedTint.g, blendedTint.b, alpha * 0.88f), 1.26f);

            // Onda expansiva limpa no chão alinhada ao raio real de dano (1.05x)
            int groundIdx = ResolveGroundRingFrameIndex(fx.SpriteKey, fx.Frames.Length, fx.Delivery);
            float ringExpand = fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse
                ? Mathf.Lerp(0.88f, 1.05f, u)
                : Mathf.Lerp(0.85f, 1.02f, u);
            fx.GroundMr.transform.localScale = Vector3.one * (fx.Radius * 2.0f * ringExpand);
            Texture2D groundTex = fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse && fx.Frames.Length > 4
                ? fx.Frames[Mathf.Clamp(4 + Mathf.FloorToInt(u * 2f), 0, fx.Frames.Length - 1)]
                : fx.Frames[groundIdx];
            ApplyLayer(fx.GroundMr, fx.GroundMpb, groundTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, alpha * 0.54f), 1.10f);
            if (fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse)
                fx.GroundMr.transform.Rotate(0f, 0f, -65f * dt, Space.Self);

            if (fx.StreamMr != null && fx.StreamPivot != null)
            {
                fx.StreamMr.enabled = true;
                Vector3 dir = fx.TargetPos - fx.CasterOrigin;
                if (dir.sqrMagnitude < 0.01f) dir = fx.ForwardFlat;
                float span = Mathf.Max(1.6f, dir.magnitude);
                Vector3 mid = (fx.CasterOrigin + fx.TargetPos) * 0.5f;

                fx.StreamPivot.position = mid;
                fx.StreamPivot.rotation = ComputeStreamBasisRotation(dir, mid, cam);
                fx.StreamPivot.localScale = Vector3.one;

                float width = Mathf.Min(fx.Radius * 0.78f, 3.2f) * Mathf.Lerp(1.0f, 0.35f, u);
                fx.StreamMr.transform.localRotation = Quaternion.identity;
                fx.StreamMr.transform.localScale = new Vector3(width, span * 1.08f, 1f);

                int jetIdx = ResolveStreamFrameIndex(fx.SpriteKey, fx.Frames.Length, isImpact: true, u: u);
                ApplyLayer(fx.StreamMr, fx.StreamMpb, fx.Frames[jetIdx], new Color(blendedTint.r, blendedTint.g, blendedTint.b, alpha * 0.85f), 1.26f);
            }

            if (fx.BoltMrs != null)
            {
                for (int b = 0; b < fx.BoltMrs.Length; b++)
                {
                    float ang = (b / (float)fx.BoltMrs.Length) * Mathf.PI * 2f + u * 2.5f;
                    float spread = u * fx.Radius * 0.85f;
                    fx.BoltMrs[b].transform.position = fx.TargetPos + new Vector3(Mathf.Cos(ang) * spread, u * 0.9f, Mathf.Sin(ang) * spread);
                    if (cam != null) fx.BoltMrs[b].transform.rotation = cam.transform.rotation;
                    fx.BoltMrs[b].transform.localScale = Vector3.one * Mathf.Lerp(1.0f, 0.35f, u);
                    Texture2D shardTex = fx.Frames.Length > 5 ? fx.Frames[5] : tex;
                    ApplyLayer(fx.BoltMrs[b], fx.BoltMpbs[b], shardTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, alpha * 0.78f), 1.15f);
                }
            }
        }

        private void ApplyLayer(MeshRenderer mr, MaterialPropertyBlock mpb, Texture2D tex, Color col, float intensity)
        {
            if (mr == null || tex == null) return;
            var mat = GetMaterialForTexture(tex);
            if (mat == null)
            {
                mr.enabled = false;
                return;
            }
            mr.enabled = true;
            mr.sharedMaterial = mat;
            mr.GetPropertyBlock(mpb);
            if (_usingVaelSpriteShader)
            {
                mpb.SetColor(PropTintColor, new Color(col.r, col.g, col.b, 1f));
                mpb.SetFloat(PropFade, Mathf.Clamp01(col.a));
                mpb.SetFloat(PropIntensity, intensity);
                mpb.SetFloat(PropPeak, 1.50f);
                mpb.SetFloat(PropAdditive, 1.0f);
            }
            else
            {
                mpb.SetColor(PropBaseColor, col);
                mpb.SetColor(PropColor, col);
            }
            mr.SetPropertyBlock(mpb);
        }

        private Texture2D[] LoadFrames(string key)
        {
            if (_frameCache.TryGetValue(key, out var cached)) return cached;
            var list = new List<Texture2D>(8);
            for (int i = 1; i <= 8; i++)
            {
                var tex = Resources.Load<Texture2D>(ResPrefix + key + "_a" + i);
                if (tex != null) list.Add(tex);
            }
            var arr = list.ToArray();
            _frameCache[key] = arr;
            return arr;
        }

        private Material GetMaterialForTexture(Texture2D tex)
        {
            if (tex == null) return null;
            if (!IsUsableShader(_spriteShader))
            {
                ResolveSpriteShader();
                if (!IsUsableShader(_spriteShader)) return null;
            }

            if (_matCache.TryGetValue(tex, out var m) && m != null) return m;
            m = new Material(_spriteShader)
            {
                name = "Mat_MonsterSkillVfx_" + tex.name,
                hideFlags = HideFlags.DontSave
            };

            if (_usingVaelSpriteShader)
            {
                if (m.HasProperty(PropMainTex)) m.SetTexture(PropMainTex, tex);
                if (m.HasProperty(PropTintColor)) m.SetColor(PropTintColor, Color.white);
                if (m.HasProperty(PropIntensity)) m.SetFloat(PropIntensity, 1.35f);
                if (m.HasProperty(PropPeak)) m.SetFloat(PropPeak, 1.50f);
                if (m.HasProperty(PropFade)) m.SetFloat(PropFade, 1.0f);
                if (m.HasProperty(PropAdditive)) m.SetFloat(PropAdditive, 1.0f);
            }
            else
            {
                if (m.HasProperty(PropBaseMap)) m.SetTexture(PropBaseMap, tex);
                if (m.HasProperty(PropMainTex)) m.SetTexture(PropMainTex, tex);
                if (m.HasProperty(PropBaseColor)) m.SetColor(PropBaseColor, Color.white);
                if (m.HasProperty(PropColor)) m.SetColor(PropColor, Color.white);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // Transparent
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);     // URP Additive
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)BlendMode.One);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)CullMode.Off);
                m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                m.DisableKeyword("_ALPHATEST_ON");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            m.SetOverrideTag("RenderType", "Transparent");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("SHADOWCASTER", false);
            m.renderQueue = 3100;
            _matCache[tex] = m;
            return m;
        }

        private Mesh GetQuadMeshForRoll(int rollDeg)
        {
            if (_quadCache.TryGetValue(rollDeg, out var cached) && cached != null)
                return cached;

            var mesh = BuildQuadMesh(rollDeg);
            _quadCache[rollDeg] = mesh;
            return mesh;
        }

        private static Mesh BuildQuadMesh(int rollDeg)
        {
            var mesh = new Mesh
            {
                name = rollDeg == 0 ? "MonsterSkillVfxQuad" : ("MonsterSkillVfxQuad_r" + rollDeg),
                hideFlags = HideFlags.DontSave
            };

            if (rollDeg == 45)
            {
                // Losango ortogonal sem cisalhamento: diagonal (0,0)->(1,1) alinhada a +Y mantendo UVs em [0,1]
                mesh.vertices = new[]
                {
                    new Vector3(0f, -0.5f, 0f), new Vector3(0.5f, 0f, 0f),
                    new Vector3(0f, 0.5f, 0f),  new Vector3(-0.5f, 0f, 0f)
                };
                mesh.uv = new[]
                {
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 1f), new Vector2(0f, 1f)
                };
            }
            else if (rollDeg == 90)
            {
                // Rotaciona textura +90° CCW via UV: esquerda (0,0.5) -> -Y (caster), direita (1,0.5) -> +Y (alvo)
                mesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),   new Vector3(-0.5f, 0.5f, 0f)
                };
                mesh.uv = new[]
                {
                    new Vector2(0f, 1f), new Vector2(0f, 0f),
                    new Vector2(1f, 0f), new Vector2(1f, 1f)
                };
            }
            else if (rollDeg == 180)
            {
                // Inverte textura 180° via UV: topo-centro (0.5,1) -> -Y (caster), leque inferior -> +Y (alvo)
                mesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),   new Vector3(-0.5f, 0.5f, 0f)
                };
                mesh.uv = new[]
                {
                    new Vector2(1f, 1f), new Vector2(0f, 1f),
                    new Vector2(0f, 0f), new Vector2(1f, 0f)
                };
            }
            else
            {
                mesh.vertices = new[]
                {
                    new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                    new Vector3(0.5f, 0.5f, 0f),   new Vector3(-0.5f, 0.5f, 0f)
                };
                mesh.uv = new[]
                {
                    new Vector2(0f, 0f), new Vector2(1f, 0f),
                    new Vector2(1f, 1f), new Vector2(0f, 1f)
                };
            }

            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
