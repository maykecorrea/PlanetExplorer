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
        private static MonsterSkillVfxChoreographyController _instance;

        private readonly Dictionary<string, Texture2D[]> _frameCache = new Dictionary<string, Texture2D[]>();
        private readonly Dictionary<Texture2D, Material> _matCache = new Dictionary<Texture2D, Material>();
        private readonly List<ActiveSkillFx> _active = new List<ActiveSkillFx>();
        private Mesh _quadMesh;
        private Shader _unlitShader;

        private sealed class ActiveSkillFx
        {
            public GameObject Root;
            public MeshRenderer MainMr;
            public MeshRenderer GroundMr;
            public MaterialPropertyBlock MainMpb;
            public MaterialPropertyBlock GroundMpb;
            public Texture2D[] Frames;
            public Color Tint;
            public float Radius;
            public float TelegraphSeconds;
            public float ActiveSeconds;
            public float Elapsed;
            public bool ImpactFired;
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
            _unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                           ?? Shader.Find("Sprites/Default")
                           ?? Shader.Find("Unlit/Transparent");
            _quadMesh = BuildQuadMesh();
        }

        public static void Trigger(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos)
        {
            if (spec == null || string.IsNullOrEmpty(spec.VfxSpriteKey)) return;
            EnsureInstance().SpawnSkillFx(spec, casterPos, targetPos);
        }

        private void SpawnSkillFx(MonsterSkillSpec spec, Vector3 casterPos, Vector3 targetPos)
        {
            var frames = LoadFrames(spec.VfxSpriteKey);
            if (frames == null || frames.Length == 0) return;

            var root = new GameObject("Vfx_" + spec.VfxSpriteKey);
            float groundY = Mathf.Min(casterPos.y, targetPos.y) + 0.08f;
            Vector3 center = new Vector3(targetPos.x, groundY, targetPos.z);
            root.transform.position = center;

            float radius = Mathf.Max(1.6f, spec.AoeRadiusMeters);
            Color tint = new Color(spec.ColorR, spec.ColorG, spec.ColorB, 1f);

            // Camada 0: Ground Telegraph / Decal no chão (rotateX 90°)
            var groundGo = new GameObject("GroundLayer");
            groundGo.transform.SetParent(root.transform, false);
            groundGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            groundGo.transform.localScale = Vector3.one * (radius * 2.05f);
            var gMf = groundGo.AddComponent<MeshFilter>();
            gMf.sharedMesh = _quadMesh;
            var gMr = groundGo.AddComponent<MeshRenderer>();
            gMr.sharedMaterial = GetMaterialForTexture(frames[0]);
            var gMpb = new MaterialPropertyBlock();

            // Camada 1: Billboard / Slash vertical compacto sobre o impacto
            var mainGo = new GameObject("MainFlipbookLayer");
            mainGo.transform.SetParent(root.transform, false);
            mainGo.transform.localPosition = new Vector3(0f, radius * 0.42f, 0f);
            mainGo.transform.localScale = Vector3.one * (radius * 1.75f);
            var mMf = mainGo.AddComponent<MeshFilter>();
            mMf.sharedMesh = _quadMesh;
            var mMr = mainGo.AddComponent<MeshRenderer>();
            mMr.sharedMaterial = GetMaterialForTexture(frames[0]);
            var mMpb = new MaterialPropertyBlock();

            _active.Add(new ActiveSkillFx
            {
                Root = root,
                MainMr = mMr,
                GroundMr = gMr,
                MainMpb = mMpb,
                GroundMpb = gMpb,
                Frames = frames,
                Tint = tint,
                Radius = radius,
                TelegraphSeconds = Mathf.Max(0.25f, spec.TelegraphSeconds),
                ActiveSeconds = 0.85f,
                Elapsed = 0f,
                ImpactFired = false
            });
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
                {
                    fx.MainMr.transform.rotation = cam.transform.rotation;
                }

                if (fx.Elapsed < fx.TelegraphSeconds)
                {
                    // FASE 1 — Antecipação / Telegrafia convergente (quadros 0..1)
                    float t = Mathf.Clamp01(fx.Elapsed / fx.TelegraphSeconds);
                    int idx = t < 0.55f ? 0 : Mathf.Min(1, fx.Frames.Length - 1);
                    var tex = fx.Frames[idx];
                    ApplyLayer(fx.GroundMr, fx.GroundMpb, tex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.35f + 0.45f * t));
                    ApplyLayer(fx.MainMr, fx.MainMpb, tex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, 0.18f + 0.35f * t));
                    float pulse = Mathf.Lerp(0.75f, 1.02f, t);
                    fx.GroundMr.transform.localScale = Vector3.one * (fx.Radius * 2.0f * pulse);
                    fx.GroundMr.transform.Rotate(0f, 0f, 65f * dt, Space.Self);
                }
                else
                {
                    // FASES 2, 3 e 4 — Ápice/Impacto (quadros 2..3), Ancoragem (4..5) e Dissipação (6..7)
                    float u = Mathf.Clamp01((fx.Elapsed - fx.TelegraphSeconds) / fx.ActiveSeconds);
                    int idx = Mathf.Clamp(2 + Mathf.FloorToInt(u * (fx.Frames.Length - 2)), 0, fx.Frames.Length - 1);
                    var tex = fx.Frames[idx];
                    float alpha = u < 0.25f ? 1f : Mathf.Clamp01(1f - (u - 0.25f) / 0.75f);
                    float scaleBoost = u < 0.15f ? Mathf.Lerp(1.05f, 1.25f, u / 0.15f) : Mathf.Lerp(1.25f, 0.92f, (u - 0.15f) / 0.85f);
                    ApplyLayer(fx.GroundMr, fx.GroundMpb, tex, new Color(fx.Tint.r, fx.Tint.g, fx.Tint.b, alpha * 0.88f));
                    ApplyLayer(fx.MainMr, fx.MainMpb, tex, new Color(1f, 1f, 1f, alpha));
                    fx.MainMr.transform.localScale = Vector3.one * (fx.Radius * 1.65f * scaleBoost);
                    fx.GroundMr.transform.Rotate(0f, 0f, -95f * dt, Space.Self);
                }
            }
        }

        private void ApplyLayer(MeshRenderer mr, MaterialPropertyBlock mpb, Texture2D tex, Color col)
        {
            if (mr == null || tex == null) return;
            mr.sharedMaterial = GetMaterialForTexture(tex);
            mr.GetPropertyBlock(mpb);
            mpb.SetColor("_BaseColor", col);
            mpb.SetColor("_Color", col);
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
            m = new Material(_unlitShader) { name = "Mat_MonsterSkillVfx_" + tex.name };
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", tex);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f); // Transparent
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 1f);     // Additive
            if (m.HasProperty("_ZWrite")) m.SetFloat("_ZWrite", 0f);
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
