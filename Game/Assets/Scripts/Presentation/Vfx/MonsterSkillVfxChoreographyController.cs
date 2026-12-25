using System.Collections.Generic;
using PlanetDiscover.Core.Monsters;
using UnityEngine;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador modular, zero-leak e re-trigger safe da coreografia AAA em 4 fases para as
    /// 19 habilidades de monstros (12 da 1ª fase + 7 da 2ª fase).
    /// Usa os sprites 512×512 RGBA em Resources/VFX/MonsterSkills/<key>_a1..a8 com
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

        private readonly Dictionary<string, Texture2D[]> _frameCache = new Dictionary<string, Texture2D[]>();
        private readonly Dictionary<Texture2D, Material> _matCache = new Dictionary<Texture2D, Material>();
        private readonly List<ActiveSkillFx> _active = new List<ActiveSkillFx>();
        private Mesh _quadMesh;
        private Shader _spriteShader;
        private bool _usingVaelSpriteShader;

        private sealed class ActiveSkillFx
        {
            public GameObject Root;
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
            var vaelSh = Resources.Load<Shader>(VaelSpriteShaderResource) ?? Shader.Find("PlanetDiscover/VFX/VaelSprite");
            if (vaelSh != null)
            {
                _spriteShader = vaelSh;
                _usingVaelSpriteShader = true;
            }
            else
            {
                _usingVaelSpriteShader = false;
                _spriteShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                                ?? Shader.Find("Sprites/Default")
                                ?? Shader.Find("Unlit/Transparent");
            }
            _quadMesh = BuildQuadMesh();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                if (_active[i]?.Root != null) Destroy(_active[i].Root);
            }
            _active.Clear();
            foreach (var kv in _matCache)
            {
                if (kv.Value != null) Destroy(kv.Value);
            }
            _matCache.Clear();
            if (_quadMesh != null) Destroy(_quadMesh);
            _quadMesh = null;
        }

        public static void Trigger(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos, float casterHeightMeters = 1.6f)
        {
            if (spec == null || string.IsNullOrEmpty(spec.VfxSpriteKey)) return;
            EnsureInstance().SpawnSkillFx(spec, casterPos, targetPos, casterHeightMeters);
        }

        private MeshRenderer CreateLayerRenderer(Transform parent, string layerName, Texture2D initialTex)
        {
            var go = new GameObject(layerName);
            go.transform.SetParent(parent, false);
            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _quadMesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetMaterialForTexture(initialTex);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            return mr;
        }

        private void SpawnSkillFx(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos, float casterHeightMeters)
        {
            var frames = LoadFrames(spec.VfxSpriteKey);
            if (frames == null || frames.Length == 0) return;

            while (_active.Count >= MaxActiveSkillVfx)
            {
                var oldest = _active[0];
                _active.RemoveAt(0);
                if (oldest?.Root != null) Destroy(oldest.Root);
            }

            var delivery = KharDunCustomMonsterClipRules.ResolveVfxDelivery(spec);
            var root = new GameObject("Vfx_" + spec.VfxSpriteKey);
            float groundY = Mathf.Min(casterPos.y, targetPos.y) + 0.08f;
            Vector3 center = new Vector3(targetPos.x, groundY, targetPos.z);
            root.transform.position = center;

            Vector3 forwardFlat = new Vector3(targetPos.x - casterPos.x, 0f, targetPos.z - casterPos.z);
            if (forwardFlat.sqrMagnitude < 0.01f) forwardFlat = Vector3.forward;
            forwardFlat.Normalize();

            Vector3 casterOrigin = new Vector3(casterPos.x, casterPos.y + Mathf.Max(0.85f, casterHeightMeters * 0.62f), casterPos.z) + forwardFlat * 0.55f;
            Vector3 aimTarget = new Vector3(targetPos.x, groundY + 0.85f, targetPos.z);

            float radius = Mathf.Max(1.45f, spec.AoeRadiusMeters);
            Color tint = new Color(spec.ColorR, spec.ColorG, spec.ColorB, 1f);

            // Camada 0: Telegrafia / anel de impacto no chão (sem girar a poça de sopro)
            var gMr = CreateLayerRenderer(root.transform, "GroundLayer", frames[0]);
            gMr.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            gMr.transform.localScale = Vector3.one * (radius * 1.95f);

            // Camada 1: Explosão / pluma de impacto em billboard
            var mMr = CreateLayerRenderer(root.transform, "MainFlipbookLayer", frames[0]);
            mMr.transform.localPosition = new Vector3(0f, radius * 0.42f, 0f);
            mMr.transform.localScale = Vector3.one * (radius * 1.55f);

            Transform streamPivot = null;
            MeshRenderer streamMr = null;
            MaterialPropertyBlock streamMpb = null;
            MeshRenderer[] boltMrs = null;
            MaterialPropertyBlock[] boltMpbs = null;

            if (delivery == MonsterSkillVfxDelivery.DirectionalBreathJet || delivery == MonsterSkillVfxDelivery.DashSlashTrail)
            {
                Texture2D jetTex = frames.Length > 3 ? frames[3] : (frames.Length > 2 ? frames[2] : frames[0]);
                var pivotGo = new GameObject("DirectionalStreamPivot");
                pivotGo.transform.SetParent(root.transform, false);
                streamPivot = pivotGo.transform;
                streamPivot.position = (casterOrigin + aimTarget) * 0.5f;
                streamMr = CreateLayerRenderer(streamPivot, "DirectionalStreamLayer", jetTex);
                streamMr.transform.localRotation = Quaternion.Euler(0f, 0f, ResolveStreamSpriteRollDeg(spec.VfxSpriteKey));
                streamMpb = new MaterialPropertyBlock();
            }
            else if (delivery == MonsterSkillVfxDelivery.ProjectileVolley)
            {
                boltMrs = new MeshRenderer[3];
                boltMpbs = new MaterialPropertyBlock[3];
                Texture2D bTex = frames.Length > 3 ? frames[3] : frames[0];
                for (int i = 0; i < boltMrs.Length; i++)
                {
                    boltMrs[i] = CreateLayerRenderer(root.transform, "ProjectileBolt_" + i, bTex);
                    boltMrs[i].transform.position = casterOrigin;
                    boltMrs[i].transform.localScale = Vector3.one * 0.95f;
                    boltMpbs[i] = new MaterialPropertyBlock();
                }
            }

            _active.Add(new ActiveSkillFx
            {
                Root = root,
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

        private static float ResolveStreamSpriteRollDeg(string spriteKey)
        {
            if (string.IsNullOrEmpty(spriteKey)) return 0f;
            string k = spriteKey.ToLowerInvariant();
            // Sprites com fluxo pintado na diagonal (origem em baixo-esquerda -> ponta em cima-direita)
            if (k.Contains("dragaozinho_cristal_jade")
                || k.Contains("garca_rasante_relojoeiro")
                || k.Contains("cavaleiro_corte_vazio"))
                return 45f;
            return 0f;
        }

        private void Update()
        {
            if (_active.Count == 0) return;
            float dt = Time.deltaTime;
            var cam = Camera.main;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var fx = _active[i];
                if (fx.Root == null) { _active.RemoveAt(i); continue; }
                fx.Elapsed += dt;
                float total = fx.TelegraphSeconds + fx.ActiveSeconds;
                if (fx.Elapsed >= total)
                {
                    Destroy(fx.Root);
                    _active.RemoveAt(i);
                    continue;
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
            var ringTex = fx.Frames[0];
            var chargeTex = fx.Frames.Length > 1 ? fx.Frames[1] : ringTex;

            // Ground warning ring mais sutil (sem parecer poça verde chapada!)
            float pulse = Mathf.Lerp(0.55f, 1.00f, t);
            float groundAlpha = (fx.Delivery == MonsterSkillVfxDelivery.DirectionalBreathJet ? 0.22f : 0.30f) + 0.34f * t;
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
                float chargeScale = Mathf.Lerp(0.35f, 1.15f, t) * Mathf.Min(1.9f, fx.Radius * 0.55f);
                fx.MainMr.transform.localScale = Vector3.one * chargeScale;
                ApplyLayer(fx.MainMr, fx.MainMpb, chargeTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.35f + 0.55f * t), 1.25f);
            }
            else
            {
                fx.MainMr.transform.localPosition = new Vector3(0f, fx.Radius * 0.35f, 0f);
                fx.MainMr.transform.localScale = Vector3.one * (fx.Radius * Mathf.Lerp(0.55f, 1.10f, t));
                ApplyLayer(fx.MainMr, fx.MainMpb, chargeTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.16f + 0.38f * t), 1.08f);
            }

            if (fx.StreamMr != null && fx.StreamPivot != null)
            {
                float grow = Mathf.Clamp01((t - 0.35f) / 0.65f);
                Vector3 headPos = Vector3.Lerp(fx.CasterOrigin, fx.TargetPos, grow);
                Vector3 mid = (fx.CasterOrigin + headPos) * 0.5f;
                fx.StreamPivot.position = mid;
                Vector3 dir = (fx.TargetPos - fx.CasterOrigin);
                if (dir.sqrMagnitude < 0.01f) dir = fx.ForwardFlat;
                fx.StreamPivot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                float len = Mathf.Max(0.4f, Vector3.Distance(fx.CasterOrigin, headPos));
                fx.StreamPivot.localScale = new Vector3(Mathf.Lerp(0.45f, fx.Radius * 0.85f, grow), len * 1.15f, 1f);
                Texture2D jetTex = fx.Frames.Length > 3 ? fx.Frames[3] : ringTex;
                ApplyLayer(fx.StreamMr, fx.StreamMpb, jetTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, grow * 0.72f), 1.25f);
            }

            if (fx.BoltMrs != null)
            {
                Vector3 side = Vector3.Cross(Vector3.up, fx.ForwardFlat).normalized;
                for (int b = 0; b < fx.BoltMrs.Length; b++)
                {
                    float startFrac = 0.25f + b * 0.14f;
                    float bt = Mathf.Clamp01((t - startFrac) / Mathf.Max(0.15f, 1f - startFrac));
                    float arcLift = Mathf.Sin(bt * Mathf.PI) * (1.25f + b * 0.35f);
                    float lat = (b - 1) * 0.65f * Mathf.Sin(bt * Mathf.PI);
                    Vector3 bPos = Vector3.Lerp(fx.CasterOrigin, fx.TargetPos, bt) + Vector3.up * arcLift + side * lat;
                    fx.BoltMrs[b].transform.position = bPos;
                    if (cam != null) fx.BoltMrs[b].transform.rotation = cam.transform.rotation;
                    fx.BoltMrs[b].transform.localScale = Vector3.one * Mathf.Lerp(0.45f, 1.15f, bt);
                    Texture2D bTex = fx.Frames.Length > 3 ? fx.Frames[3] : ringTex;
                    float bAlpha = t < startFrac ? 0f : Mathf.Clamp01(0.55f + 0.45f * bt);
                    ApplyLayer(fx.BoltMrs[b], fx.BoltMpbs[b], bTex, new Color(1f, 1f, 1f, bAlpha), 1.32f);
                }
            }
        }

        private void UpdateImpactPhase(ActiveSkillFx fx, float u, float dt, Camera cam)
        {
            int idx = Mathf.Clamp(2 + Mathf.FloorToInt(u * (fx.Frames.Length - 2)), 0, fx.Frames.Length - 1);
            var tex = fx.Frames[idx];
            float alpha = u < 0.22f ? 1f : Mathf.Clamp01(1f - (u - 0.22f) / 0.78f);

            // Explosão no alvo (reposiciona caso MainMr estivesse carregando na boca do monstro)
            fx.MainMr.transform.localPosition = new Vector3(0f, fx.Radius * (0.40f + 0.20f * u), 0f);
            float burstScale = u < 0.16f ? Mathf.Lerp(0.85f, 1.35f, u / 0.16f) : Mathf.Lerp(1.35f, 1.05f, (u - 0.16f) / 0.84f);
            fx.MainMr.transform.localScale = Vector3.one * (fx.Radius * 1.48f * burstScale);
            ApplyLayer(fx.MainMr, fx.MainMpb, tex, new Color(1f, 1f, 1f, alpha * 0.90f), 1.30f);

            // Onda expansiva limpa no chão (sem girar sopro em poça!)
            float ringExpand = fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse
                ? Mathf.Lerp(0.95f, 1.45f, u)
                : Mathf.Lerp(0.90f, 1.18f, u);
            fx.GroundMr.transform.localScale = Vector3.one * (fx.Radius * 1.92f * ringExpand);
            Texture2D groundTex = fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse && fx.Frames.Length > 4
                ? fx.Frames[Mathf.Clamp(4 + Mathf.FloorToInt(u * 2f), 0, fx.Frames.Length - 1)]
                : fx.Frames[0];
            ApplyLayer(fx.GroundMr, fx.GroundMpb, groundTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, alpha * 0.56f), 1.12f);
            if (fx.Delivery == MonsterSkillVfxDelivery.ExpandingGroundPulse)
                fx.GroundMr.transform.Rotate(0f, 0f, -65f * dt, Space.Self);

            if (fx.StreamMr != null && fx.StreamPivot != null)
            {
                Vector3 dir = (fx.TargetPos - fx.CasterOrigin);
                if (dir.sqrMagnitude < 0.01f) dir = fx.ForwardFlat;
                float span = Mathf.Max(1.6f, dir.magnitude);
                fx.StreamPivot.position = (fx.CasterOrigin + fx.TargetPos) * 0.5f;
                fx.StreamPivot.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up) * Quaternion.Euler(90f, 0f, 0f);
                float width = fx.Radius * Mathf.Lerp(1.05f, 0.35f, u);
                fx.StreamPivot.localScale = new Vector3(width, span * 1.18f, 1f);
                Texture2D jetTex = fx.Frames.Length > 5 ? fx.Frames[Mathf.Clamp(3 + Mathf.FloorToInt(u * 3f), 0, fx.Frames.Length - 1)] : tex;
                ApplyLayer(fx.StreamMr, fx.StreamMpb, jetTex, new Color(1f, 1f, 1f, alpha * 0.85f), 1.28f);
            }

            if (fx.BoltMrs != null)
            {
                for (int b = 0; b < fx.BoltMrs.Length; b++)
                {
                    float ang = (b / (float)fx.BoltMrs.Length) * Mathf.PI * 2f + u * 2.5f;
                    float spread = u * fx.Radius * 0.85f;
                    fx.BoltMrs[b].transform.position = fx.TargetPos + new Vector3(Mathf.Cos(ang) * spread, u * 0.9f, Mathf.Sin(ang) * spread);
                    if (cam != null) fx.BoltMrs[b].transform.rotation = cam.transform.rotation;
                    fx.BoltMrs[b].transform.localScale = Vector3.one * Mathf.Lerp(1.05f, 0.35f, u);
                    Texture2D shardTex = fx.Frames.Length > 5 ? fx.Frames[5] : tex;
                    ApplyLayer(fx.BoltMrs[b], fx.BoltMpbs[b], shardTex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, alpha * 0.78f), 1.15f);
                }
            }
        }

        private void ApplyLayer(MeshRenderer mr, MaterialPropertyBlock mpb, Texture2D tex, Color col, float intensity)
        {
            if (mr == null || tex == null) return;
            mr.sharedMaterial = GetMaterialForTexture(tex);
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
            if (_matCache.TryGetValue(tex, out var m) && m != null) return m;
            m = new Material(_spriteShader) { name = "Mat_MonsterSkillVfx_" + tex.name };
            if (m.HasProperty(PropMainTex)) m.SetTexture(PropMainTex, tex);
            if (m.HasProperty(PropBaseMap)) m.SetTexture(PropBaseMap, tex);
            if (_usingVaelSpriteShader)
            {
                if (m.HasProperty(PropTintColor)) m.SetColor(PropTintColor, Color.white);
                if (m.HasProperty(PropIntensity)) m.SetFloat(PropIntensity, 1.35f);
                if (m.HasProperty(PropPeak)) m.SetFloat(PropPeak, 1.50f);
                if (m.HasProperty(PropFade)) m.SetFloat(PropFade, 1.0f);
                if (m.HasProperty(PropAdditive)) m.SetFloat(PropAdditive, 1.0f);
            }
            else
            {
                if (m.HasProperty(PropBaseColor)) m.SetColor(PropBaseColor, Color.white);
                if (m.HasProperty(PropColor)) m.SetColor(PropColor, Color.white);
                if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // Transparent
                if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 2f);     // URP Additive
                if (m.HasProperty("_SrcBlend")) m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (m.HasProperty("_DstBlend")) m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
                if (m.HasProperty("_Cull")) m.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
                m.SetOverrideTag("RenderType", "Transparent");
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                m.EnableKeyword("_BLENDMODE_ADD");
            }
            m.renderQueue = 3100;
            _matCache[tex] = m;
            return m;
        }

        private static Mesh BuildQuadMesh()
        {
            var mesh = new Mesh { name = "MonsterSkillVfxQuad" };
            mesh.vertices = new[]
            {
                new Vector3(-0.5f, -0.5f, 0f), new Vector3(0.5f, -0.5f, 0f),
                new Vector3(0.5f, 0.5f, 0f),   new Vector3(-0.5f, 0.5f, 0f)
            };
            mesh.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
            mesh.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            mesh.RecalculateNormals();
            return mesh;
        }
    }
}
