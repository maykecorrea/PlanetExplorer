using System;
using System.Collections;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    public enum ElementalMagicSchool
    {
        Fire = 0,
        Ice = 1,
        Poison = 2,
        Aether = 3,
        Lightning = 4
    }

    /// <summary>
    /// Coreógrafo de Art Effects 3D AAA Exclusivos (93 padrões 100% únicos + 6 Eventos Cinemáticos da Arena 360°).
    /// Pipeline Profissional WebGL2-Safe:
    /// - 22 Meshes Modulares Blender + 9 Master Shaders HLSL URP + 15 Texturas Flow 512x512 + ACES Bloom HDR
    /// - Object Pooling via VfxObjectPoolAndLibrary (zero GC em Hordas Brutais 3.0x)
    /// - Game Feel AAA: Hit-Stop + Micro Camera Shake integrados ao HD2DCameraRig!
    /// </summary>
    public static class AetherMagicArtEffect3DController
    {
        private static Shader _unlitShader;
        private static Material _sharedLineMat;
        private static Texture2D _softGlowTex;

        private const int MaxSimultaneousCastDistortions = 4;
        private const float CastDistortionWindowSeconds = 0.38f;
        private static readonly float[] _recentCastDistortionTimes =
        {
            float.NegativeInfinity,
            float.NegativeInfinity,
            float.NegativeInfinity,
            float.NegativeInfinity
        };

        private static bool TryReserveCastDistortionSlot()
        {
            if (VisceralCombatImpactController.ActiveDistortionWaveCount >= MaxSimultaneousCastDistortions)
                return false;

            float now = Time.unscaledTime;
            int activeInWindow = 0;
            int freeIndex = -1;
            for (int i = 0; i < _recentCastDistortionTimes.Length; i++)
            {
                float ts = _recentCastDistortionTimes[i];
                float age = now - ts;
                bool inWindow = !float.IsInfinity(ts) && age >= 0f && age < CastDistortionWindowSeconds;
                if (inWindow)
                    activeInWindow++;
                else if (freeIndex < 0)
                    freeIndex = i;
            }

            if (activeInWindow >= MaxSimultaneousCastDistortions || freeIndex < 0)
                return false;

            _recentCastDistortionTimes[freeIndex] = now;
            return true;
        }

        public static void PlaySkillEffect(string skillId, Vector3 casterPos, Vector3 targetPos, MonoBehaviour coroutineHost = null, Transform follow = null)
        {
            var spec = CharacterActionProfileCatalog.GetSkillChoreography(skillId);
            if (spec == null) return;
            PlaySkillEffect(spec, casterPos, targetPos, coroutineHost, follow);
        }

        private static int _lastMultiStageFrame = -1;
        private static string _lastMultiStageSkillId;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticCaches()
        {
            SafeDestroy(_sharedLineMat);
            _sharedLineMat = null;
            // Clear ref without destroying: SkillWorldVfx and LeapOfFaithController may retain _softGlowTex in material caches without SubsystemRegistration resets.
            _softGlowTex = null;
            _unlitShader = null;
            _lastMultiStageFrame = -1;
            _lastMultiStageSkillId = null;
            for (int i = 0; i < _recentCastDistortionTimes.Length; i++)
                _recentCastDistortionTimes[i] = float.NegativeInfinity;
        }

        private static void TriggerMultiStageOncePerFrame(string skillId, Vector3 casterPos, Vector3 targetPos)
        {
            if (string.IsNullOrEmpty(skillId)) return;
            int f = Time.frameCount;
            if (_lastMultiStageFrame == f && string.Equals(_lastMultiStageSkillId, skillId, StringComparison.OrdinalIgnoreCase))
                return;
            _lastMultiStageFrame = f;
            _lastMultiStageSkillId = skillId;
            PlanetDiscover.Presentation.Vfx.SkillMultiStageChoreographyDirector.TriggerSkillChoreography(skillId, casterPos, targetPos);
        }

        public static void PlaySkillEffect(SkillChoreographySpec spec, Vector3 casterPos, Vector3 targetPos, MonoBehaviour coroutineHost = null, Transform follow = null)
        {
            if (spec == null) return;
            // As 3 habilidades temporais (Lâmina de Cronos, Estase e Aceleração) usam o controlador AAA exclusivo em 4 fases (24 sprites + HUD)!
            if (PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.IsTemporalChoreographySkill(spec.SkillId))
            {
                PlanetDiscover.Presentation.Vfx.TemporalSkillsChoreographyController.Trigger(spec.SkillId, casterPos, targetPos, null, follow);
                return;
            }
            if (PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.IsVanguardChoreographySkill(spec.SkillId))
            {
                PlanetDiscover.Presentation.Vfx.VanguardSkillsChoreographyController.Trigger(spec.SkillId, casterPos, targetPos, null, follow);
                return;
            }
            if (PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.IsVoidPathChoreographySkill(spec.SkillId))
            {
                PlanetDiscover.Presentation.Vfx.VoidPathSkillsChoreographyController.Trigger(spec.SkillId, casterPos, targetPos, null, follow);
                return;
            }
            // Dispara a Coreografia AAA em 5..7 Estágios (Solo + Clima + Ambiente + Distorção Temporal/Gravidade + UI-UX)!
            TriggerMultiStageOncePerFrame(spec.SkillId, casterPos, targetPos);

            // Onda de Distorção da Realidade no início (T=0) do cast, limitada a 4 simultâneas por janela para proteger fillrate de opaque-copy!
            if (TryReserveCastDistortionSlot())
            {
                VisceralCombatImpactController.SpawnRealityDistortionCastStart(
                    casterPos,
                    spec.PrimaryColor,
                    maxRadius: Mathf.Clamp(3.6f * spec.Scale, 2.8f, 6.2f),
                    duration: CastDistortionWindowSeconds,
                    distortionStrength: 0.068f);
            }

            if (coroutineHost != null && coroutineHost.isActiveAndEnabled && spec.ImpactDelay > 0.02f)
            {
                coroutineHost.StartCoroutine(DelayedSpawn(spec, casterPos, targetPos, spec.ImpactDelay, follow));
            }
            else
            {
                SpawnNow(spec, casterPos, targetPos, follow);
            }
        }

        private static IEnumerator DelayedSpawn(SkillChoreographySpec spec, Vector3 casterPos, Vector3 targetPos, float delay, Transform follow)
        {
            yield return new WaitForSeconds(delay);
            SpawnNow(spec, casterPos, targetPos, follow);
        }

        public static GameObject SpawnNow(SkillChoreographySpec spec, Vector3 casterPos, Vector3 targetPos, Transform follow = null)
        {
            if (spec == null) return null;

            Vector3 dest = targetPos;
            if (follow != null) dest = follow.position;
            else if (VfxMeshBasis.IsCasterAnchoredPattern(spec.VfxPattern)) dest = casterPos;

            TriggerMultiStageOncePerFrame(spec.SkillId, casterPos, dest);

            // t804u: Coroa de Fogo / Sobrecarga têm VFX assinatura próprio (texturas exclusivas) preso ao herói
            if (follow != null && PlanetDiscover.Presentation.Vfx.HeroSignatureSkillVfx.Handles(spec.SkillId))
                return PlanetDiscover.Presentation.Vfx.HeroSignatureSkillVfx.TryPlay(spec.SkillId, follow);

            var root = new GameObject($"ArtEffect_{spec.VfxPattern}");
            root.transform.position = dest;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildAndPlay(spec, casterPos, dest);
            runner.BindFollow(follow);
            VfxElementalPresetBuilder.ApplyDesktopPresetEnhancement(spec, casterPos + Vector3.up * 1.05f, dest);
            return root;
        }

        // ==================== 6 EFEITOS CINEMÁTICOS AAA DEDICADOS (ARENA 360° + COMBATE) ====================

        /// <summary>
        /// 1. Crítico + Arremesso (1.5m padrão | 3.5m+ Cibermonge/Monk com Chi dourado, cratera e shockwave massivo!).
        /// </summary>
        public static GameObject PlayCriticalKnockbackEffect(Vector3 targetPos, Vector3 pushDir, bool isMonk)
        {
            var root = new GameObject(isMonk ? "AAA_VFX_MonkCritKnockback" : "AAA_VFX_CritKnockback");
            root.transform.position = targetPos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildCriticalKnockback(targetPos, pushDir, isMonk);
            HD2DCameraRig.TriggerGlobalHitStop(isMonk ? 0.052f : 0.036f);
            HD2DCameraRig.TriggerGlobalMicroShake(isMonk ? 0.48f : 0.28f, isMonk ? 0.26f : 0.16f);
            return root;
        }

        /// <summary>
        /// 2. Dano na Cabeça (Headshot 🎯): flash cirúrgico branco-dourado + anel de concussão (-100 TP)!
        /// </summary>
        public static GameObject PlayHeadshotEffect(Vector3 headWorldPos)
        {
            var root = new GameObject("AAA_VFX_Headshot");
            root.transform.position = headWorldPos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildHeadshot(headWorldPos);
            HD2DCameraRig.TriggerGlobalHitStop(0.038f);
            HD2DCameraRig.TriggerGlobalMicroShake(0.30f, 0.18f);
            return root;
        }

        /// <summary>
        /// 3. Queda de Platô (>= 1.5m) ou Impacto na Barreira (Wall Slam): Cratera rachada + estilhaços + shockwave!
        /// </summary>
        public static GameObject PlayCliffFallOrWallSlamEffect(Vector3 impactPos, bool isCliffFall)
        {
            var root = new GameObject(isCliffFall ? "AAA_VFX_CliffFallImpact" : "AAA_VFX_WallSlamImpact");
            root.transform.position = impactPos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildCliffFallOrWallSlam(impactPos, isCliffFall);
            HD2DCameraRig.TriggerGlobalHitStop(0.042f);
            HD2DCameraRig.TriggerGlobalMicroShake(isCliffFall ? 0.44f : 0.34f, 0.24f);
            return root;
        }

        /// <summary>
        /// 4. Explosão de Skillchain (Lv. 1–4 Light/Darkness/Radiance/Umbra): Círculo de ANU + Dupla Hélice + Cúpula Fresnel!
        /// </summary>
        public static GameObject PlaySkillchainExplosionEffect(Vector3 targetPos, int skillchainLevel, ElementType element)
        {
            var root = new GameObject($"AAA_VFX_Skillchain_Lv{skillchainLevel}");
            root.transform.position = targetPos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildSkillchainExplosion(targetPos, Mathf.Clamp(skillchainLevel, 1, 4), element);
            HD2DCameraRig.TriggerGlobalHitStop(0.035f + skillchainLevel * 0.008f);
            HD2DCameraRig.TriggerGlobalMicroShake(0.24f + skillchainLevel * 0.09f, 0.22f + skillchainLevel * 0.04f);
            return root;
        }

        /// <summary>
        /// 5. Magic Burst (Elemental + Sinergia Especial Água+Raio +30% com raios pesados ramificados!).
        /// </summary>
        public static GameObject PlayMagicBurstEffect(Vector3 targetPos, ElementType element, bool isWaterLightningSynergy)
        {
            var root = new GameObject($"AAA_VFX_MagicBurst_{element}");
            root.transform.position = targetPos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildMagicBurst(targetPos, element, isWaterLightningSynergy);
            HD2DCameraRig.TriggerGlobalMicroShake(isWaterLightningSynergy ? 0.42f : 0.28f, 0.22f);
            return root;
        }

        /// <summary>
        /// 6. Oráculo Quântico (Relógio Quântico gigante + Anéis Astrolábicos 3D — Slow->Stop ou Rebobinagem Rollback Quântico!).
        /// </summary>
        public static GameObject PlayQuantumOracleEffect(Vector3 pos, bool isRollback)
        {
            var root = new GameObject(isRollback ? "AAA_VFX_QuantumRollback" : "AAA_VFX_QuantumStop");
            root.transform.position = pos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildQuantumOracle(pos, isRollback);
            HD2DCameraRig.TriggerGlobalMicroShake(0.22f, 0.20f);
            return root;
        }

        /// <summary>
        /// F15 — Efeitos Visuais Reais de Magia Elemental 3D (Fogo, Gelo, Veneno, Éter e Raio):
        /// Combina Meshes 3D Blender em Pool + Shaders HLSL HDR + Texturas Flow + Partículas + Camera Shake.
        /// </summary>
        public static GameObject PlayElementalRealMagicEffect(ElementalMagicSchool school, Vector3 casterPos, Vector3 targetPos)
        {
            var root = new GameObject($"AAA_RealMagic_{school}");
            root.transform.position = targetPos;
            var runner = root.AddComponent<MagicArtEffectRunner>();
            runner.BuildElementalRealMagic(school, casterPos, targetPos);
            HD2DCameraRig.TriggerGlobalMicroShake(school == ElementalMagicSchool.Fire || school == ElementalMagicSchool.Lightning ? 0.32f : 0.20f, 0.20f);
            return root;
        }

        public static ElementalMagicSchool ResolveMagicSchool(ElementType element, string skillId = null)
        {
            if (!string.IsNullOrEmpty(skillId))
            {
                string low = skillId.ToLowerInvariant();
                if (low.Contains("poison") || low.Contains("bio") || low.Contains("toxin") || low.Contains("acid") || low.Contains("venom"))
                    return ElementalMagicSchool.Poison;
                if (low.Contains("ice") || low.Contains("frost") || low.Contains("blizz") || low.Contains("cryo"))
                    return ElementalMagicSchool.Ice;
                if (low.Contains("fire") || low.Contains("flame") || low.Contains("pyro") || low.Contains("burn") || low.Contains("inferno"))
                    return ElementalMagicSchool.Fire;
                if (low.Contains("thunder") || low.Contains("bolt") || low.Contains("shock") || low.Contains("volt") || low.Contains("lightning"))
                    return ElementalMagicSchool.Lightning;
            }

            switch (element)
            {
                case ElementType.Fire: return ElementalMagicSchool.Fire;
                case ElementType.Ice: return ElementalMagicSchool.Ice;
                case ElementType.Earth:
                case ElementType.Water: return ElementalMagicSchool.Poison;
                case ElementType.Lightning: return ElementalMagicSchool.Lightning;
                default: return ElementalMagicSchool.Aether;
            }
        }

        internal static Shader GetUnlitShader()
        {
            if (_unlitShader == null)
            {
                _unlitShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Universal Render Pipeline/Unlit")
                    ?? Shader.Find("Unlit/Color");
            }
            return _unlitShader;
        }

        internal static Material GetSharedLineMaterial()
        {
            if (_sharedLineMat != null) return _sharedLineMat;
            Shader sh = GetUnlitShader();
            if (sh == null) return null;

            var m = new Material(sh) { name = "AetherSharedLineMat", hideFlags = HideFlags.HideAndDontSave };
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", Color.white);
            if (m.HasProperty("_Color")) m.SetColor("_Color", Color.white);
            if (m.HasProperty("_Surface")) m.SetFloat("_Surface", 1f);
            if (m.HasProperty("_Blend")) m.SetFloat("_Blend", 0f);
            if (m.HasProperty("_SrcBlend")) m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            if (m.HasProperty("_DstBlend")) m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            if (m.HasProperty("_ZWrite")) m.SetInt("_ZWrite", 0);
            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            _sharedLineMat = m;
            return _sharedLineMat;
        }

        public static Texture2D GetSoftGlowTexture()
        {
            if (_softGlowTex != null) return _softGlowTex;
            const int sz = 64;
            _softGlowTex = new Texture2D(sz, sz, TextureFormat.RGBA32, false)
            {
                name = "AetherSoftGlowPremult",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var px = new Color[sz * sz];
            for (int y = 0; y < sz; y++)
            {
                float ny = ((y + 0.5f) / sz) * 2f - 1f;
                for (int x = 0; x < sz; x++)
                {
                    float nx = ((x + 0.5f) / sz) * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float t = Mathf.Clamp01(1f - r);
                    // RGB pré-multiplicado pelo falloff radial (cantos = 0,0,0,0): imune a quadrados mesmo em Blend One One!
                    float v = r >= 0.96f ? 0f : (t * t * 0.45f + t * t * t * t * 0.55f);
                    px[y * sz + x] = new Color(v, v, v, v);
                }
            }
            _softGlowTex.SetPixels(px);
            _softGlowTex.Apply(false, false);
            return _softGlowTex;
        }

        internal static void SafeDestroy(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) UnityEngine.Object.Destroy(obj);
            else UnityEngine.Object.DestroyImmediate(obj);
        }
    }

    public sealed partial class MagicArtEffectRunner : MonoBehaviour
    {
        private struct RingAnim
        {
            public LineRenderer Lr;
            public Material Mat;
            public Color BaseColor;
            public Vector3 Center;
            public Quaternion Rot;
            public int Segments;
            public float StartRadius;
            public float EndRadius;
            public float StartY;
            public float EndY;
            public float Width;
            public float SpinDegPerSec;
            public float Delay;
            public float Duration;
        }

        private struct BeamAnim
        {
            public LineRenderer Lr;
            public Material Mat;
            public Color BaseColor;
            public Vector3 PointA;
            public Vector3 PointB;
            public int Segments;
            public float ArcHeight;
            public float Jitter;
            public float StartWidth;
            public float EndWidth;
            public bool AnimateTravel;
            public float Delay;
            public float Duration;
        }

        private struct SlashAnim
        {
            public LineRenderer Lr;
            public Material Mat;
            public Color BaseColor;
            public Vector3 Center;
            public Quaternion Rot;
            public float Radius;
            public float StartDeg;
            public float SweepDeg;
            public float Width;
            public float Delay;
            public float Duration;
        }

        private struct HelixAnim
        {
            public LineRenderer Lr;
            public Material Mat;
            public Color BaseColor;
            public Vector3 Center;
            public float RadiusBottom;
            public float RadiusTop;
            public float Height;
            public float Turns;
            public float PhaseOffset;
            public float SpinSpeed;
            public float Width;
            public bool Descend;
            public float Delay;
            public float Duration;
        }

        private struct PooledMeshAnim
        {
            public VfxObjectPoolAndLibrary.PooledVfxNode Node;
            public VfxShaderKind ShaderKind;
            public Texture2D MainTex;
            public Texture2D NoiseTex;
            public Color Color;
            public Color CoreColor;
            public float EmissionPower;
            public float SpinSpeedShader;
            public Vector3 StartPos;
            public Vector3 EndPos;
            public float ArcHeight;
            public Quaternion BaseRot;
            public Vector3 SpinDeg;
            public Vector3 StartScale;
            public Vector3 MidScale;
            public Vector3 EndScale;
            public bool AnimateDissolve;
            public float Delay;
            public float Duration;
            // Escudo hexagonal (VFX-20): rolagem lenta da trama e fresnel mais fechado (props do EnergyFresnel)
            public bool HasUvScroll;
            public Vector4 UvScroll;
            public Vector4 UvTiling;
            public float FresnelPower;
        }

        private readonly List<RingAnim> _rings = new List<RingAnim>(8);
        private readonly List<BeamAnim> _beams = new List<BeamAnim>(8);
        private readonly List<SlashAnim> _slashes = new List<SlashAnim>(8);
        private readonly List<HelixAnim> _helices = new List<HelixAnim>(4);
        private readonly List<PooledMeshAnim> _pooledMeshes = new List<PooledMeshAnim>(16);

        private float _elapsed;
        private float _totalDuration = 1.4f;
        private Vector3 _caster;
        private Vector3 _target;
        private Vector3 _dirFlat;
        private Vector3 _rightFlat;
        private Vector3 _tGroundBase, _cGroundBase;
        private Vector3 _tGroundNormal = Vector3.up, _cGroundNormal = Vector3.up;
        private float _scale = 1f;
        private bool _isQuantumSpec;
        private Transform _follow;
        private Vector3 _followOrigin;

        public void BindFollow(Transform follow)
        {
            _follow = follow;
            _followOrigin = follow != null ? follow.position : Vector3.zero;
        }

        private static Vector3 SnapToGround(Vector3 pos, out Vector3 normal)
        {
            normal = Vector3.up;
            if (VfxGroundAlign.TrySampleGround(pos, out var p, out var n, null, null, 0.6f, 1.5f))
            {
                normal = n;
                return p + n * 0.06f;
            }
            return pos + Vector3.up * 0.06f;
        }

        private Vector3 GroundNormalNear(Vector3 center)
        {
            if (VfxMeshBasis.XzDistance(center, _tGroundBase) < 0.6f && Mathf.Abs(center.y - _tGroundBase.y) < 0.35f) return _tGroundNormal;
            if (VfxMeshBasis.XzDistance(center, _cGroundBase) < 0.6f && Mathf.Abs(center.y - _cGroundBase.y) < 0.35f) return _cGroundNormal;
            return Vector3.up;
        }

        public Vector3 TargetGroundNormalForTests => _tGroundNormal;

        private Vector3 Followed(Vector3 world)
            => _follow == null ? world : world + (_follow.position - _followOrigin);

        /// <summary>Avança o coreógrafo (testes EditMode; no jogo o Update chama isto).</summary>
        public void TickForTests(float dt)
        {
            if (dt < 0f) dt = 0f;
            _elapsed += dt;
            UpdateRings();
            UpdateBeams();
            UpdateSlashes();
            UpdateHelices();
            UpdatePooledMeshes();
        }

        private static readonly int PropMainTex = Shader.PropertyToID("_MainTex");
        private static readonly int PropNoiseTex = Shader.PropertyToID("_NoiseTex");
        private static readonly int PropColor = Shader.PropertyToID("_Color");
        private static readonly int PropCoreColor = Shader.PropertyToID("_CoreColor");
        private static readonly int PropRimColor = Shader.PropertyToID("_RimColor");
        private static readonly int PropAccentColor = Shader.PropertyToID("_AccentColor");
        private static readonly int PropEmissionPower = Shader.PropertyToID("_EmissionPower");
        private static readonly int PropDissolve = Shader.PropertyToID("_Dissolve");
        private static readonly int PropAlpha = Shader.PropertyToID("_Alpha");
        private static readonly int PropSpinSpeed = Shader.PropertyToID("_SpinSpeed");
        private static readonly int PropScrollSpeed = Shader.PropertyToID("_ScrollSpeed");
        private static readonly int PropTiling = Shader.PropertyToID("_Tiling");
        private static readonly int PropFresnelPower = Shader.PropertyToID("_FresnelPower");

        public void BuildAndPlay(SkillChoreographySpec spec, Vector3 casterPos, Vector3 targetPos)
        {
            _caster = casterPos + Vector3.up * 0.95f;
            _target = targetPos + Vector3.up * 0.95f;
            Vector3 diff = targetPos - casterPos;
            diff.y = 0f;
            _dirFlat = diff.sqrMagnitude > 0.001f ? diff.normalized : Vector3.forward;
            _rightFlat = Vector3.Cross(Vector3.up, _dirFlat).normalized;
            _scale = Mathf.Clamp(spec.Scale, 0.55f, 2.2f);
            string patName = spec.VfxPattern.ToString();
            _isQuantumSpec = patName.IndexOf("Chrono", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             patName.IndexOf("Quantum", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             patName.IndexOf("Time", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             patName.IndexOf("Stasis", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             patName.IndexOf("Rollback", StringComparison.OrdinalIgnoreCase) >= 0;

            if (_scale >= 1.35f)
                HD2DCameraRig.TriggerGlobalMicroShake(0.18f * _scale, 0.16f);

            Color c1 = spec.PrimaryColor;
            Color c2 = spec.SecondaryColor;
            // Chão de verdade sob o alvo e o conjurador (normal da rampa para anéis/decais; VfxGroundAlign)
            Vector3 tGround = SnapToGround(targetPos, out _tGroundNormal);
            Vector3 cGround = SnapToGround(casterPos, out _cGroundNormal);
            _tGroundBase = tGround;
            _cGroundBase = cGround;
            Quaternion lookRot = VfxGroundAlign.SwingFrame(_dirFlat);

            switch (spec.VfxPattern)
            {
                // ==================== FÍSICAS & CINÉTICAS ====================
                case MagicArtEffectPattern.BasicAetherSlash:
                    AddSlash(_target, lookRot * Quaternion.Euler(8f, 0f, -12f), 1.05f * _scale, -70f, 150f, 0.14f, c1, 0f, 0.36f);
                    AddSlash(_target, lookRot * Quaternion.Euler(8f, 0f, -12f), 0.96f * _scale, -60f, 140f, 0.06f, c2, 0.03f, 0.34f);
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar, VfxTextureKind.VoronoiEnergy,
                        c2, new Color(2.6f, 2.5f, 2.2f, 1f), 2.4f, _target, _target, 0f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 180f),
                        Vector3.one * 0.2f, Vector3.one * (0.95f * _scale), Vector3.one * (1.15f * _scale), 0.02f, 0.26f);
                    AddBurst(_target, c2, 14, 0.14f, 3.6f, 0.4f);
                    break;

                case MagicArtEffectPattern.KineticDustRush:
                {
                    // Investida Cinética AAA (5 camadas volumétricas: Cone Mach + Duplo Anel Sônico + Corte Cinético + Cratera de Frenagem + Estrela & Faíscas)
                    float rushLen = Mathf.Max(2.5f, VfxMeshBasis.XzDistance(_caster, _target));
                    Vector3 rushStart = _target - _dirFlat * rushLen;
                    Vector3 rushMid = Vector3.Lerp(rushStart, _target, 0.58f);
                    Color rushGold = Color.Lerp(c2, new Color(1.0f, 0.72f, 0.28f, 1f), 0.55f);
                    Color rushCore = new Color(2.6f, 2.5f, 2.2f, 1f);
                    Quaternion groundTilt = VfxGroundAlign.Tilt(_tGroundNormal);

                    // 1. Onda Aerodinâmica Mach 3D esculpida rompendo o ar ao longo da arrancada até o alvo (ZERO cone/funil!)
                    AddAaaAccent(VfxMeshKind.CrescentWave3D, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        rushGold, rushStart, _target + _dirFlat * 0.35f, lookRot, new Vector3(0f, 0f, 280f),
                        new Vector3(0.45f, 0.45f, 0.55f) * _scale,
                        new Vector3(0.95f, 0.85f, 1.15f) * _scale,
                        new Vector3(1.15f, 0.45f, 0.65f) * _scale,
                        0f, 0.36f, 2.6f);

                    // 2. Dois Anéis Sônicos de ruptura da barreira cinética (meio da corrida + ponto de impacto)
                    AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                        c1, rushCore, 2.4f, rushMid, rushMid + _dirFlat * 0.35f, 0f,
                        lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 180f),
                        Vector3.one * (0.28f * _scale), Vector3.one * (1.25f * _scale), Vector3.one * (1.70f * _scale),
                        0f, 0.32f);
                    AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.VoronoiEnergy,
                        rushGold, rushCore, 2.8f, _target, _target + _dirFlat * 0.25f, 0f,
                        lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, -210f),
                        Vector3.one * (0.22f * _scale), Vector3.one * (1.55f * _scale), Vector3.one * (2.15f * _scale),
                        0.06f, 0.38f);

                    // 3. Arco de corte cinético frontal atravessando o impacto
                    AddPooledMeshFx(VfxMeshKind.SlashArc, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush, VfxTextureKind.SmokeDissolve,
                        c1, rushCore, 2.9f, _target - _dirFlat * 0.15f, _target + _dirFlat * 0.25f, 0f,
                        lookRot * Quaternion.Euler(14f, 0f, -18f), new Vector3(0f, 240f, 0f),
                        Vector3.one * (0.75f * _scale), Vector3.one * (1.30f * _scale), Vector3.one * (1.52f * _scale),
                        0.04f, 0.32f, animateDissolve: true);

                    // 4. Cratera / derrapagem no solo + onda de impacto alinhada à normal do terreno
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack, VfxTextureKind.SmokeDissolve,
                        rushGold, rushCore, 2.2f, tGround + Vector3.up * 0.03f, tGround + Vector3.up * 0.03f, 0f,
                        groundTilt, Vector3.zero,
                        Vector3.one * (0.65f * _scale), Vector3.one * (1.85f * _scale), Vector3.one * (2.05f * _scale),
                        0.06f, 0.85f, animateDissolve: true, shaderSpinSpeed: 0f);
                    AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.SmokeDissolve,
                        c1, rushCore, 2.5f, tGround + Vector3.up * 0.05f, tGround + Vector3.up * 0.08f, 0f,
                        groundTilt, new Vector3(0f, 110f, 0f),
                        Vector3.one * (0.25f * _scale), Vector3.one * (1.65f * _scale), Vector3.one * (2.45f * _scale),
                        0.06f, 0.44f);

                    // 5. Clarão de contato cirúrgico + rajada de agulhas/faíscas metálicas AAA (sem quadrados!)
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar, VfxTextureKind.VoronoiEnergy,
                        rushGold, rushCore, 2.8f, _target, _target, 0f, lookRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 220f),
                        Vector3.one * 0.25f, Vector3.one * (1.15f * _scale), Vector3.one * (1.45f * _scale), 0.05f, 0.24f);
                    AddBurst(_target, rushGold, 24, 0.16f, 5.4f, 0.52f);
                    break;
                }

                case MagicArtEffectPattern.ScrapArcProjectile:
                    AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.ErosionSlash, VfxTextureKind.GroundCrack,
                        c1, _caster, _target, Quaternion.identity, new Vector3(540f, 720f, 360f),
                        Vector3.one * 0.24f, Vector3.one * 0.32f, Vector3.one * 0.05f, 0f, 0.42f, 2.6f, 1.35f);
                    AddBeam(_caster, _target, 16, 1.35f, 0f, 0.07f, 0.02f, true, c2, 0f, 0.42f);
                    AddRing(_target, Quaternion.Euler(90f, 0f, 0f), 12, 0.1f, 0.95f * _scale, 0f, 0f, 0.08f, 200f, c2, 0.38f, 0.35f);
                    AddBurst(_target, c2, 18, 0.12f, 3.8f, 0.45f);
                    break;

                case MagicArtEffectPattern.SteamOverdriveAura:
                    AddHelix(cGround, 0.65f, 0.95f, 2.2f, 2.5f, 0f, 240f, 0.10f, false, c1, 0f, 0.95f);
                    AddHelix(cGround, 0.45f, 0.75f, 2.0f, 2.0f, Mathf.PI, -220f, 0.07f, false, c2, 0.08f, 0.88f);
                    AddRing(cGround, Quaternion.identity, 24, 0.3f, 1.25f * _scale, 0f, 1.9f, 0.09f, 180f, c2, 0.05f, 0.85f);
                    AddBurst(_caster, c1, 26, 0.22f, 2.4f, 0.85f);
                    break;

                case MagicArtEffectPattern.MedicMistBurst:
                    AddHelix(tGround, 0.9f, 0.35f, 1.85f, 3.0f, 0f, 190f, 0.11f, false, c2, 0f, 0.95f);
                    AddRing(tGround, Quaternion.identity, 28, 0.2f, 1.15f, 0.1f, 0.9f, 0.08f, -120f, c1, 0.1f, 0.8f);
                    AddBurst(_target, c2, 24, 0.28f, 1.8f, 0.9f);
                    break;

                case MagicArtEffectPattern.ArmorShatterCleave:
                    AddSlash(_target, lookRot * Quaternion.Euler(85f, 0f, 0f), 1.45f * _scale, -110f, 210f, 0.22f, c1, 0f, 0.42f);
                    for (int i = 0; i < 6; i++)
                    {
                        float ang = i * 60f * Mathf.Deg2Rad;
                        Vector3 shardEnd = _target + new Vector3(Mathf.Cos(ang), 0.35f + (i % 2) * 0.4f, Mathf.Sin(ang)) * (1.25f * _scale);
                        AddAaaAccent(VfxMeshKind.HexBarrierPanel, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                            i % 2 == 0 ? c1 : c2, _target, shardEnd, Quaternion.Euler(35f, i * 60f, 0f), new Vector3(420f, 600f, 310f),
                            new Vector3(0.18f, 0.18f, 0.40f), new Vector3(0.26f, 0.20f, 0.52f), Vector3.zero, 0.12f, 0.65f, 2.7f, 0.3f);
                    }
                    AddRing(tGround, Quaternion.identity, 6, 0.25f, 1.65f * _scale, 0f, 0f, 0.12f, 120f, c2, 0.12f, 0.55f);
                    break;

                case MagicArtEffectPattern.IronSealDrain:
                    AddRing(tGround, Quaternion.identity, 8, 1.2f * _scale, 0.9f * _scale, 0.1f, 0.1f, 0.12f, -140f, c1, 0f, 0.8f);
                    AddRing(tGround, Quaternion.identity, 4, 1.0f * _scale, 0.3f, 0.15f, 0.15f, 0.09f, 260f, c2, 0.15f, 0.65f);
                    AddBeam(_target, _caster, 14, 0.55f, 0.06f, 0.14f, 0.06f, true, c2, 0.22f, 0.72f);
                    AddBeam(_target + Vector3.up * 0.3f, _caster, 14, -0.2f, 0.08f, 0.08f, 0.03f, true, c1, 0.28f, 0.65f);
                    break;

                case MagicArtEffectPattern.SolarChargeOpticalBeam:
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = Vector3.Lerp(_caster, _target, 0.15f + i * 0.15f);
                        AddRing(p, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.85f - i * 0.12f, 0.12f, 0f, 0f, 0.07f, 240f, c2, i * 0.05f, 0.42f);
                    }
                    AddBeam(_caster, _target + _dirFlat * 1.4f, 6, 0f, 0f, 0.34f * _scale, 0.04f, false, c1, 0.18f, 0.55f);
                    AddBeam(_caster, _target + _dirFlat * 1.4f, 6, 0f, 0.03f, 0.16f * _scale, 0.02f, false, c2, 0.18f, 0.58f);
                    AddBurst(_target, c2, 28, 0.16f, 4.8f, 0.6f);
                    break;

                case MagicArtEffectPattern.WhirlwindChiRing:
                    AddRing(cGround, Quaternion.identity, 32, 0.4f, 2.3f * _scale, 0.55f, 0.85f, 0.18f, 540f, c1, 0f, 0.62f);
                    AddRing(cGround, Quaternion.Euler(14f, 0f, 0f), 32, 0.5f, 2.1f * _scale, 0.9f, 1.15f, 0.11f, -480f, c2, 0.06f, 0.58f);
                    AddSlash(_caster, Quaternion.identity, 1.9f * _scale, 0f, 355f, 0.22f, c1, 0.02f, 0.52f);
                    AddBurst(_caster, c2, 26, 0.18f, 5.2f, 0.55f);
                    break;

                case MagicArtEffectPattern.HydraulicFlurryStrikes:
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 off = new Vector3(Mathf.Sin(i * 1.9f) * 0.45f, Mathf.Cos(i * 2.3f) * 0.35f, Mathf.Cos(i * 1.3f) * 0.35f);
                        AddRing(_target + off, lookRot * Quaternion.Euler(90f, 0f, 0f), 14, 0.06f, 0.72f * _scale, 0f, 0f, 0.10f, 320f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.28f);
                        AddAaaAccent(VfxMeshKind.CrescentWave3D, VfxShaderKind.ErosionSlash, VfxTextureKind.ImpactStar,
                            c1, _target + off, _target + off + _dirFlat * 0.25f, lookRot * Quaternion.Euler(0f, 0f, i * 36f), Vector3.zero,
                            Vector3.one * 0.14f, new Vector3(0.26f, 0.26f, 0.32f), Vector3.zero, i * 0.08f, 0.24f, 2.7f);
                    }
                    AddBurst(_target, c1, 24, 0.15f, 4.5f, 0.5f);
                    break;

                case MagicArtEffectPattern.CompressedAuraSphere:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, _caster, _target, Quaternion.identity, new Vector3(180f, 360f, 180f),
                        Vector3.one * 0.22f, Vector3.one * (0.48f * _scale), Vector3.one * Mathf.Min(1.55f, 0.92f * _scale), 0f, 0.62f, 2.8f, 0.15f);
                    AddRing(_target, Quaternion.Euler(90f, 0f, 0f), 24, 0.15f, 1.55f * _scale, 0f, 0f, 0.12f, 300f, c2, 0.34f, 0.42f);
                    AddBurst(_target, c2, 22, 0.16f, 4.0f, 0.5f);
                    break;

                case MagicArtEffectPattern.TectonicLineShockwave:
                    AddBeam(cGround + Vector3.up * 0.08f, tGround + _dirFlat * (1.2f * _scale) + Vector3.up * 0.08f, 14, 0f, 0.14f, 0.26f, 0.06f, true, c1, 0f, 0.68f);
                    for (int i = 0; i < 6; i++)
                    {
                        Vector3 p = Vector3.Lerp(cGround, tGround + _dirFlat * 0.9f, (i + 1) / 6f);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.45f, p, Quaternion.Euler(8f, i * 35f, 8f), new Vector3(0f, 20f * i, 0f),
                            new Vector3(0.24f, 0.22f, 0.24f), new Vector3(0.36f, 0.65f * _scale, 0.36f), new Vector3(0.20f, 0.12f, 0.20f), i * 0.07f, 0.62f, 2.6f, 0.18f);
                    }
                    break;

                case MagicArtEffectPattern.CollapseDoomPalm:
                    AddAaaAccent(VfxMeshKind.CrescentWave3D, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                        c2, _caster, _target + _dirFlat * 0.8f, lookRot, new Vector3(0f, 0f, 180f),
                        Vector3.one * 0.28f, new Vector3(0.68f * _scale, 0.65f * _scale, 0.80f * _scale), Vector3.one * 0.12f, 0f, 0.65f, 2.8f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 28, 0.1f, 1.85f * _scale, 0f, 0f, 0.18f, -260f, c1, 0.22f, 0.58f);
                    AddRing(_target + _dirFlat * 0.55f, lookRot * Quaternion.Euler(90f, 0f, 0f), 28, 0.1f, 1.25f * _scale, 0f, 0f, 0.10f, 340f, c1, 0.30f, 0.50f);
                    break;

                case MagicArtEffectPattern.PureWhiteDetoxWave:
                    AddRing(cGround, Quaternion.identity, 36, 0.2f, 2.4f * _scale, 0.2f, 1.4f, 0.16f, 90f, c1, 0f, 0.78f);
                    AddRing(cGround, Quaternion.identity, 36, 0.2f, 2.0f * _scale, 0.05f, 0.55f, 0.10f, -90f, c2, 0.14f, 0.72f);
                    AddBurst(_caster, c1, 24, 0.20f, 3.2f, 0.75f);
                    break;

                case MagicArtEffectPattern.ChakraLotusRise:
                    AddAaaAccent(VfxMeshKind.PetalLotusBloom, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, cGround, cGround + Vector3.up * 1.15f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                        Vector3.one * 0.35f, Vector3.one * (0.78f * _scale), Vector3.one * 0.15f, 0f, 0.88f, 2.5f);
                    AddAaaAccent(VfxMeshKind.PetalLotusBloom, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c2, cGround + Vector3.up * 0.05f, cGround + Vector3.up * 0.45f, Quaternion.Euler(0f, 22.5f, 0f), new Vector3(0f, -110f, 0f),
                        Vector3.one * 0.45f, Vector3.one * (1.05f * _scale), Vector3.one * 0.25f, 0.06f, 0.84f, 2.5f);
                    AddRing(cGround, Quaternion.identity, 24, 0.15f, 1.55f * _scale, 0.1f, 1.6f, 0.10f, 140f, c1, 0.05f, 0.90f);
                    break;

                case MagicArtEffectPattern.VitalSparkDefib:
                    for (int i = 0; i < 3; i++)
                        AddBeam(_target + Vector3.up * 1.4f + _rightFlat * ((i - 1) * 0.4f), tGround, 10, 0f, 0.18f, 0.11f, 0.03f, false, i == 1 ? c2 : c1, i * 0.12f, 0.45f);
                    AddRing(tGround, Quaternion.identity, 24, 0.2f, 1.5f * _scale, 0.1f, 1.5f, 0.12f, 220f, c1, 0.18f, 0.65f);
                    AddBurst(_target, c1, 28, 0.16f, 3.6f, 0.65f);
                    break;

                case MagicArtEffectPattern.ChiVitalityRevive:
                    for (int i = 0; i < 3; i++)
                        AddRing(tGround, Quaternion.identity, 32, 0.35f, (1.45f + i * 0.35f) * _scale, i * 0.2f, 2.0f + i * 0.2f, 0.11f, (i % 2 == 0 ? 1 : -1) * 200f, i == 1 ? c2 : c1, i * 0.14f, 0.85f);
                    AddHelix(tGround, 0.7f, 0.35f, 2.4f, 3.5f, 0f, 260f, 0.09f, false, c2, 0.06f, 0.95f);
                    break;

                case MagicArtEffectPattern.MagneticGrappleSiphon:
                    AddBeam(_caster, _target, 10, 0.08f, 0.02f, 0.08f, 0.08f, true, c1, 0f, 0.35f);
                    AddBeam(_target, _caster, 12, 0.25f, 0.09f, 0.12f, 0.04f, true, c2, 0.30f, 0.55f);
                    AddBurst(_target, c2, 20, 0.12f, 4.2f, 0.45f);
                    break;

                case MagicArtEffectPattern.RoseStardustCharm:
                    AddHelix(tGround, 1.05f * _scale, 0.45f * _scale, 2.1f, 3.5f, 0f, 180f, 0.10f, false, c1, 0f, 1.05f);
                    AddHelix(tGround, 0.85f * _scale, 0.25f * _scale, 2.2f, 3.0f, Mathf.PI, -160f, 0.07f, false, c2, 0.1f, 1.0f);
                    AddBurst(_target, c1, 32, 0.18f, 2.2f, 1.0f);
                    break;

                // ==================== BIO-ALQUIMIA & LUZ ====================
                case MagicArtEffectPattern.EmeraldCapsuleSplash:
                    AddAaaAccent(VfxMeshKind.AlchemicalVial, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _caster, _target, lookRot, new Vector3(480f, 240f, 360f),
                        Vector3.one * 0.38f, Vector3.one * 0.50f, Vector3.zero, 0f, 0.45f, 2.6f, 1.6f);
                    AddRing(tGround, Quaternion.identity, 24, 0.15f, 1.45f * _scale, 0.05f, 0.25f, 0.12f, 140f, c1, 0.42f, 0.55f);
                    AddBurst(_target, c2, 30, 0.20f, 3.6f, 0.7f);
                    break;

                case MagicArtEffectPattern.AetherAmpouleMist:
                    AddAaaAccent(VfxMeshKind.AlchemicalVial, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c1, _caster, _target + Vector3.up * 0.6f, lookRot, new Vector3(360f, 480f, 0f),
                        new Vector3(0.30f, 0.46f, 0.30f), new Vector3(0.40f, 0.58f, 0.40f), Vector3.zero, 0f, 0.42f, 2.6f, 1.2f);
                    AddHelix(tGround, 0.9f, 0.55f, 2.3f, 2.5f, 0f, 220f, 0.12f, false, c1, 0.36f, 0.85f);
                    AddHelix(tGround, 0.5f, 0.85f, 2.1f, 2.5f, Mathf.PI, -220f, 0.08f, false, c2, 0.40f, 0.82f);
                    break;

                case MagicArtEffectPattern.PanaceaCleanseHalo:
                    AddRing(tGround, Quaternion.identity, 36, 1.35f * _scale, 0.25f, 2.2f, 0.1f, 0.14f, 280f, c2, 0f, 0.85f);
                    AddRing(tGround, Quaternion.identity, 36, 0.25f, 1.5f * _scale, 0.1f, 2.1f, 0.10f, -240f, c1, 0.12f, 0.82f);
                    AddBurst(_target, c1, 24, 0.18f, 2.6f, 0.8f);
                    break;

                case MagicArtEffectPattern.LuminarPrismEsuna:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 top = tGround + new Vector3(Mathf.Cos(a) * 0.9f, 2.7f, Mathf.Sin(a) * 0.9f);
                        Vector3 bot = tGround + new Vector3(Mathf.Cos(a) * 0.55f, 0.2f, Mathf.Sin(a) * 0.55f);
                        AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, top, bot, Quaternion.Euler(0f, i * 60f, 12f), new Vector3(0f, 360f, 45f),
                            new Vector3(0.20f, 0.34f, 0.20f), new Vector3(0.30f, 0.42f, 0.30f), Vector3.zero, i * 0.05f, 0.72f, 2.6f);
                    }
                    AddRing(tGround, Quaternion.identity, 28, 0.2f, 1.6f * _scale, 0.08f, 0.08f, 0.12f, 120f, c1, 0.25f, 0.65f);
                    break;

                case MagicArtEffectPattern.SparkCoreReanimate:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.LightningArc,
                        c2, _target + Vector3.up * 0.2f, _target + Vector3.up * 0.2f, Quaternion.identity, new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.12f, Vector3.one * 0.54f, Vector3.zero, 0f, 0.85f, 2.8f);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        AddBeam(tGround + new Vector3(Mathf.Cos(a) * 1.4f, 0.1f, Mathf.Sin(a) * 1.4f), _target, 8, 0.35f, 0.14f, 0.09f, 0.03f, true, c1, i * 0.06f, 0.65f);
                    }
                    break;

                case MagicArtEffectPattern.SolarEclipseCureColumn:
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 3.2f, tGround + Vector3.up * 3.2f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 120f),
                        new Vector3(0.35f, 0.35f, 3.2f), new Vector3(0.78f * _scale, 0.78f * _scale, 3.2f), new Vector3(0.12f, 0.12f, 3.2f), 0f, 0.95f, 2.6f);
                    AddRing(tGround, Quaternion.identity, 32, 0.3f, 1.8f * _scale, 0.1f, 0.2f, 0.12f, 90f, c2, 0.1f, 0.85f);
                    AddBeam(tGround - _rightFlat * 1.4f, tGround + _rightFlat * 1.4f, 4, 0f, 0f, 0.14f, 0.04f, false, c1, 0.12f, 0.75f);
                    AddBeam(tGround - _dirFlat * 1.4f, tGround + _dirFlat * 1.4f, 4, 0f, 0f, 0.14f, 0.04f, false, c1, 0.12f, 0.75f);
                    break;

                case MagicArtEffectPattern.AuroraWingsResurrect:
                    AddAaaAccent(VfxMeshKind.SpectralWingPair, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c1, tGround + Vector3.up * 0.85f, tGround + Vector3.up * 1.35f, lookRot, new Vector3(0f, 35f, 0f),
                        Vector3.one * 0.42f, Vector3.one * Mathf.Min(1.35f, 0.92f * _scale), Vector3.one * 0.15f, 0f, 1.15f, 2.8f);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int f = 0; f < 3; f++)
                        {
                            Vector3 pStart = _target + _rightFlat * (side * 0.25f) + Vector3.up * (0.2f + f * 0.2f);
                            Vector3 pEnd = _target + _rightFlat * (side * (1.25f + f * 0.35f) * _scale) + Vector3.up * (0.85f + f * 0.38f);
                            AddBeam(pStart, pEnd, 8, 0.35f, 0.02f, 0.18f, 0.03f, true, c2, 0.12f + f * 0.07f, 0.95f);
                        }
                    }
                    AddBurst(_target, c2, 32, 0.22f, 3.0f, 1.0f);
                    break;

                case MagicArtEffectPattern.PhoenixEmberReraise:
                    Vector3 shoulder = _target + _rightFlat * 0.45f + Vector3.up * 0.55f;
                    AddAaaAccent(VfxMeshKind.PetalLotusBloom, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, shoulder, shoulder + Vector3.up * 0.45f, Quaternion.Euler(18f, 0f, 0f), new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.14f, Vector3.one * 0.34f, Vector3.one * 0.10f, 0f, 1.05f, 2.7f);
                    AddHelix(shoulder - Vector3.up * 0.4f, 0.42f, 0.18f, 1.35f, 3.0f, 0f, 320f, 0.09f, false, c2, 0.05f, 1.0f);
                    AddBurst(shoulder, c2, 26, 0.16f, 2.6f, 0.95f);
                    break;

                case MagicArtEffectPattern.JadePollenCross:
                    // 4 aglomerados cristalinos bio-esmeralda brotando ao redor + giroscópio orbital inclinado + pulso verde-limão (ZERO feixe/lótus/espiral!)
                    for (int k = 0; k < 4; k++)
                    {
                        float a = (k * 90f + 45f) * Mathf.Deg2Rad;
                        Vector3 off = new Vector3(Mathf.Cos(a) * (1.35f * _scale), 0f, Mathf.Sin(a) * (1.35f * _scale));
                        Quaternion outRot = Quaternion.Euler(14f, -a * Mathf.Rad2Deg + 90f, 0f);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            k % 2 == 0 ? c1 : c2, tGround + off - Vector3.up * 0.18f, tGround + off + Vector3.up * 0.10f,
                            outRot, new Vector3(0f, 38f, 0f),
                            new Vector3(0.32f, 0.14f, 0.32f), new Vector3(0.46f * _scale, 0.64f, 0.46f * _scale), new Vector3(0.38f, 0.48f, 0.38f),
                            k * 0.05f, 0.98f, 2.5f);
                    }
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, tGround + Vector3.up * 0.92f, tGround + Vector3.up * 1.04f, Quaternion.Euler(32f, 0f, -24f),
                        new Vector3(0f, 185f, 65f),
                        Vector3.one * 0.44f, Vector3.one * (1.30f * _scale), Vector3.one * (1.46f * _scale), 0.04f, 1.05f, 2.6f);
                    AddRing(tGround, Quaternion.Euler(-34f, 45f, 22f), 32, 0.62f, 1.44f * _scale, 0.72f, 1.24f, 0.09f, -190f, c2, 0.08f, 0.96f);
                    AddAaaAccent(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing,
                        c1, tGround + Vector3.up * 0.08f, tGround + Vector3.up * 0.10f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                        Vector3.one * 0.34f, Vector3.one * (1.72f * _scale), Vector3.one * (2.15f * _scale), 0f, 0.82f, 2.5f);
                    AddBurst(tGround + Vector3.up * 0.55f, c2, 30, 0.13f, 2.3f, 1.05f);
                    break;

                case MagicArtEffectPattern.ConcentricAegisDome:
                    AddRing(tGround, Quaternion.identity, 36, 0.4f, 1.45f * _scale, 0.35f, 0.35f, 0.12f, 160f, c1, 0f, 1.0f);
                    AddRing(tGround, Quaternion.Euler(60f, 0f, 0f), 36, 0.4f, 1.30f * _scale, 0.95f, 0.95f, 0.10f, -200f, c2, 0.08f, 0.95f);
                    AddRing(tGround, Quaternion.Euler(-60f, 45f, 0f), 36, 0.4f, 1.30f * _scale, 0.95f, 0.95f, 0.10f, 200f, c1, 0.14f, 0.92f);
                    AddHexShieldDome(tGround, c1, c2);
                    break;

                case MagicArtEffectPattern.SolarOrbsHolyPillar:
                    for (int i = 0; i < 5; i++)
                    {
                        float a = i * 72f * Mathf.Deg2Rad;
                        Vector3 orbStart = _target + new Vector3(Mathf.Cos(a) * 1.9f * _scale, 1.85f, Mathf.Sin(a) * 1.9f * _scale);
                        AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                            c2, orbStart, _target + Vector3.up * 0.3f, Quaternion.identity, new Vector3(0f, 360f, 0f),
                            Vector3.one * 0.20f, Vector3.one * 0.32f, Vector3.one * 0.08f, i * 0.06f, 0.56f, 2.8f, 0.4f);
                    }
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.CausticsFine,
                        c1, tGround + Vector3.up * 3.4f, tGround + Vector3.up * 3.4f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 220f),
                        new Vector3(0.35f, 0.35f, 3.4f), new Vector3(1.15f * _scale, 1.15f * _scale, 3.4f), new Vector3(0.12f, 0.12f, 3.4f), 0.48f, 0.82f, 2.9f);
                    AddRing(tGround, Quaternion.identity, 40, 0.2f, 2.8f * _scale, 0.1f, 0.15f, 0.22f, 180f, c2, 0.50f, 0.75f);
                    AddBurst(_target, c1, 40, 0.24f, 6.2f, 0.8f);
                    break;

                // ==================== PLASMA, PSIÔNICA & CRONOMANCIA ====================
                case MagicArtEffectPattern.MiniStarThermobaric:
                    AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, _caster + Vector3.up * 0.6f, _target, Quaternion.identity, new Vector3(240f, 420f, 180f),
                        Vector3.one * 0.32f, Vector3.one * (0.78f * _scale), Vector3.one * Mathf.Min(2.2f, 1.65f * _scale), 0f, 0.72f, 2.9f, 0.85f);
                    AddRing(tGround, Quaternion.identity, 36, 0.2f, 2.65f * _scale, 0.15f, 0.25f, 0.22f, 260f, c2, 0.38f, 0.58f);
                    AddRing(tGround, Quaternion.Euler(22f, 0f, 0f), 32, 0.2f, 2.15f * _scale, 0.6f, 1.2f, 0.14f, -240f, c1, 0.42f, 0.55f);
                    AddBurst(_target, c1, 38, 0.24f, 6.0f, 0.75f);
                    break;

                case MagicArtEffectPattern.ForkedIonicLightning:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 sky = _target + new Vector3(Mathf.Cos(a) * 0.65f, 4.6f, Mathf.Sin(a) * 0.65f);
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * 0.35f, 0.05f, Mathf.Sin(a) * 0.35f);
                        AddBeam(sky, hit, 14, 0f, 0.32f, 0.18f * _scale, 0.05f, false, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.42f);
                    }
                    AddRing(tGround, Quaternion.identity, 24, 0.2f, 2.0f * _scale, 0.08f, 0.08f, 0.14f, 360f, c1, 0.10f, 0.58f);
                    AddBurst(_target, c2, 30, 0.14f, 5.5f, 0.55f);
                    break;

                case MagicArtEffectPattern.CryoGlacierStalagmites:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * (360f / 7f) * Mathf.Deg2Rad;
                        float rad = (i == 0 ? 0f : 0.85f * _scale);
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                        float h = (i == 0 ? 1.85f : 1.15f + (i % 2) * 0.35f) * _scale;
                        float sy = Mathf.Min(1.60f, h / 1.70f);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.40f, p, Quaternion.Euler(6f, i * 51f, 8f), Vector3.zero,
                            new Vector3(0.24f, 0.15f, 0.24f), new Vector3(0.40f, sy, 0.40f), new Vector3(0.12f, sy * 0.75f, 0.12f), i * 0.04f, 0.88f, 2.7f);
                    }
                    AddRing(tGround, Quaternion.identity, 8, 0.2f, 1.95f * _scale, 0.06f, 0.06f, 0.12f, 45f, c2, 0.08f, 0.78f);
                    break;

                case MagicArtEffectPattern.ToxicVortexMutagen:
                    AddHelix(tGround, 1.35f * _scale, 0.55f * _scale, 2.2f, 4.0f, 0f, 320f, 0.14f, false, c1, 0f, 1.05f);
                    AddHelix(tGround, 0.95f * _scale, 1.45f * _scale, 1.8f, 3.0f, Mathf.PI, -260f, 0.10f, false, c2, 0.12f, 0.95f);
                    AddRing(tGround, Quaternion.identity, 28, 0.3f, 1.85f * _scale, 0.1f, 0.2f, 0.14f, 180f, c2, 0.1f, 0.90f);
                    AddBurst(_target, c1, 30, 0.26f, 2.6f, 0.95f);
                    break;

                case MagicArtEffectPattern.CrimsonReaperVortex:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c2, _target, _target, Quaternion.identity, new Vector3(0f, 300f, 0f),
                        Vector3.one * 0.18f, Vector3.one * Mathf.Min(1.55f, 0.78f * _scale), Vector3.zero, 0f, 0.95f, 2.8f);
                    AddSlash(_target + Vector3.up * 0.25f, lookRot * Quaternion.Euler(22f, 0f, -20f), 1.85f * _scale, -120f, 250f, 0.26f, c1, 0.20f, 0.52f);
                    AddHelix(tGround, 1.6f * _scale, 0.2f, 2.3f, 3.5f, 0f, -380f, 0.12f, true, c1, 0f, 0.90f);
                    break;

                case MagicArtEffectPattern.StellarFlareSupernova:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, _target + Vector3.up * 0.4f, _target + Vector3.up * 0.4f, Quaternion.identity, new Vector3(180f, 540f, 180f),
                        Vector3.one * Mathf.Min(1.65f, 1.30f * _scale), Vector3.one * 0.16f, Vector3.one * Mathf.Min(1.85f, 1.55f * _scale), 0f, 1.05f, 3.0f);
                    AddRing(_target + Vector3.up * 0.3f, Quaternion.identity, 48, 0.1f, 3.3f * _scale, 0f, 0f, 0.26f, 240f, c2, 0.46f, 0.65f);
                    AddRing(_target + Vector3.up * 0.3f, Quaternion.Euler(75f, 30f, 0f), 48, 0.1f, 2.9f * _scale, 0f, 0f, 0.20f, -280f, c1, 0.50f, 0.65f);
                    AddBurst(_target + Vector3.up * 0.4f, c2, 50, 0.26f, 7.5f, 0.9f);
                    break;

                case MagicArtEffectPattern.PsychicEyeMindWave:
                    Vector3 eyePos = _target + Vector3.up * 1.35f;
                    AddAaaAccent(VfxMeshKind.WormholePortalRing, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, eyePos, eyePos, lookRot, new Vector3(0f, 0f, 60f),
                        new Vector3(0.42f, 0.24f, 0.30f), new Vector3(0.64f * _scale, 0.36f * _scale, 0.36f), Vector3.zero, 0f, 0.92f, 2.7f);
                    for (int i = 0; i < 3; i++)
                        AddRing(eyePos, Quaternion.Euler(90f, 0f, 0f), 28, 0.2f, (1.25f + i * 0.45f) * _scale, 0f, -0.9f, 0.08f, (i % 2 == 0 ? 1 : -1) * 180f, i % 2 == 0 ? c1 : c2, i * 0.14f, 0.72f);
                    break;

                case MagicArtEffectPattern.SiphonTendrilStreams:
                    for (int i = 0; i < 3; i++)
                        AddBeam(_target + Vector3.up * (i * 0.25f - 0.2f), _caster, 18, 0.45f + i * 0.35f, 0.08f, 0.13f, 0.04f, true, i % 2 == 0 ? c1 : c2, i * 0.10f, 0.78f);
                    AddRing(cGround, Quaternion.identity, 24, 0.2f, 1.3f * _scale, 0.1f, 1.2f, 0.10f, 200f, c1, 0.35f, 0.60f);
                    break;

                case MagicArtEffectPattern.AstralSignalSeal:
                    AddRing(_target + Vector3.up * 1.4f, Quaternion.identity, 6, 0.2f, 1.25f * _scale, 0f, 0f, 0.10f, 220f, c1, 0f, 0.95f);
                    AddRing(_target + Vector3.up * 1.4f, Quaternion.identity, 3, 0.2f, 1.15f * _scale, 0f, 0f, 0.08f, -260f, c2, 0.08f, 0.90f);
                    AddBeam(_target + Vector3.up * 3.0f, tGround, 4, 0f, 0f, 0.16f, 0.06f, false, c2, 0.15f, 0.75f);
                    break;

                case MagicArtEffectPattern.QuartzPetrifySpikes:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.55f, 0f, Mathf.Sin(a) * 0.55f);
                        float sy = Mathf.Min(1.45f, 0.85f * _scale);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.35f, p, Quaternion.Euler(14f, i * 60f, -12f), Vector3.zero,
                            new Vector3(0.24f, 0.20f, 0.24f), new Vector3(0.38f, sy, 0.38f), new Vector3(0.32f, sy * 0.82f, 0.32f), i * 0.05f, 1.0f, 2.6f);
                    }
                    AddRing(tGround, Quaternion.identity, 6, 0.9f, 0.35f, 0.1f, 1.2f, 0.11f, 60f, c1, 0.1f, 0.85f);
                    break;

                case MagicArtEffectPattern.AstrolabeTimeShift:
                    AddRing(tGround, Quaternion.identity, 36, 0.3f, 1.75f * _scale, 0.12f, 0.12f, 0.12f, 360f, c1, 0f, 0.95f);
                    AddRing(tGround, Quaternion.Euler(45f, 0f, 0f), 32, 0.3f, 1.35f * _scale, 0.95f, 0.95f, 0.09f, -420f, c2, 0.06f, 0.90f);
                    AddRing(tGround, Quaternion.Euler(-45f, 60f, 0f), 32, 0.3f, 1.10f * _scale, 0.95f, 0.95f, 0.08f, 480f, c1, 0.12f, 0.86f);
                    break;

                case MagicArtEffectPattern.ChronoHourglassFreeze:
                    AddAaaAccent(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c2, _target + Vector3.up * 0.75f, _target + Vector3.up * 0.75f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                        new Vector3(0.48f, 0.45f, 0.48f), new Vector3(0.22f, 0.75f, 0.22f), new Vector3(0.44f, 0.45f, 0.44f), 0f, 1.05f, 2.7f);
                    float stasisY = Mathf.Min(1.75f, 1.25f * _scale);
                    AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                        c1, _target, _target, Quaternion.identity, new Vector3(0f, 45f, 0f),
                        Vector3.one * 0.22f, new Vector3(1.05f * _scale, stasisY, 1.05f * _scale), new Vector3(0.95f * _scale, stasisY * 0.92f, 0.95f * _scale), 0.16f, 0.92f, 2.6f);
                    AddRing(tGround, Quaternion.identity, 12, 1.5f * _scale, 0.65f * _scale, 0.1f, 0.1f, 0.12f, -120f, c2, 0.05f, 0.95f);
                    break;

                case MagicArtEffectPattern.GravityPrismShift:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 90f * Mathf.Deg2Rad;
                        Vector3 p0 = tGround + new Vector3(Mathf.Cos(a) * 1.1f, 0.2f, Mathf.Sin(a) * 1.1f);
                        AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p0, p0 + Vector3.up * 1.75f, Quaternion.Euler(0f, i * 90f, 15f), new Vector3(120f, 240f, 120f),
                            Vector3.one * 0.20f, Vector3.one * 0.30f, Vector3.zero, i * 0.07f, 0.88f, 2.6f);
                    }
                    AddRing(tGround, Quaternion.identity, 28, 1.6f * _scale, 0.3f, 0.15f, 1.85f, 0.11f, 220f, c1, 0f, 0.90f);
                    break;

                case MagicArtEffectPattern.GoldenRiftQuickJump:
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 32, 0.15f, 1.55f * _scale, 0f, 0f, 0.16f, 380f, c1, 0f, 0.68f);
                    AddRing(_target + _dirFlat * 0.45f, lookRot * Quaternion.Euler(90f, 0f, 0f), 32, 0.10f, 1.15f * _scale, 0f, 0f, 0.10f, -380f, c2, 0.10f, 0.60f);
                    AddBurst(_target, c1, 24, 0.16f, 4.5f, 0.55f);
                    break;

                case MagicArtEffectPattern.BlackHoleImplosion:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, _target + Vector3.up * 0.4f, _target + Vector3.up * 0.4f, Quaternion.Euler(18f, 0f, 0f), new Vector3(0f, 480f, 0f),
                        Vector3.one * Mathf.Min(1.65f, 1.25f * _scale), Vector3.one * (0.72f * _scale), Vector3.one * 0.06f, 0f, 1.05f, 2.9f);
                    AddRing(_target + Vector3.up * 0.4f, Quaternion.Euler(18f, 0f, 0f), 40, 2.4f * _scale, 0.25f, 0f, 0f, 0.20f, 520f, c1, 0f, 0.95f);
                    AddRing(_target + Vector3.up * 0.4f, Quaternion.Euler(-24f, 45f, 0f), 40, 2.0f * _scale, 0.15f, 0f, 0f, 0.12f, -460f, c1, 0.12f, 0.88f);
                    AddBurst(_target + Vector3.up * 0.4f, c1, 36, 0.22f, 5.5f, 0.9f);
                    break;

                case MagicArtEffectPattern.DiagonalMeteorShower:
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 hit = tGround + new Vector3(Mathf.Sin(i * 1.4f) * 1.15f * _scale, 0.06f, Mathf.Cos(i * 1.7f) * 1.15f * _scale);
                        Vector3 sky = hit + new Vector3(-2.0f, 3.4f, -1.4f);
                        float d = i * 0.11f;
                        AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                            i % 2 == 0 ? c1 : c2, sky, hit, Quaternion.identity, new Vector3(360f, 480f, 240f),
                            Vector3.one * 0.40f, Vector3.one * 0.52f, Vector3.one * 0.06f, d, 0.44f, 2.8f);
                        AddBeam(sky, hit, 10, 0f, 0.08f, 0.22f, 0.04f, true, c2, d, 0.46f);
                        AddRing(hit, Quaternion.identity, 24, 0.15f, 1.55f * _scale, 0.05f, 0.05f, 0.16f, 220f, c1, d + 0.36f, 0.48f);
                    }
                    AddBurst(_target, c1, 45, 0.28f, 6.8f, 0.95f);
                    break;

                // ==================== BIOMAS, DRAGOON, ORADOR, INVOCADOR, RONIN, NINJA, ORÁCULO, BARDO, DANÇARINA, VAZIO ====================
                case MagicArtEffectPattern.BiomeElementalEruption:
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 1.05f * _scale, 0f, Mathf.Sin(a) * 1.05f * _scale);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.GroundCrack,
                            i % 2 == 0 ? c1 : c2, p - Vector3.up * 0.35f, p + Vector3.up * 0.15f, Quaternion.Euler(-14f, i * 45f, 0f), Vector3.zero,
                            new Vector3(0.26f, 0.22f, 0.26f), new Vector3(0.40f, 0.88f, 0.40f), Vector3.zero, i * 0.04f, 0.85f, 2.6f, 0.3f);
                    }
                    AddRing(tGround, Quaternion.identity, 24, 0.3f, 2.3f * _scale, 0.08f, 0.15f, 0.16f, 160f, c1, 0.08f, 0.72f);
                    break;

                case MagicArtEffectPattern.OrbitalMachConeDrop:
                    Vector3 apex = tGround + Vector3.up * 3.4f;
                    AddAaaAccent(VfxMeshKind.CrescentWave3D, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, apex, tGround + Vector3.up * 0.4f, Quaternion.LookRotation(Vector3.down, _dirFlat), new Vector3(0f, 0f, 480f),
                        new Vector3(0.28f, 0.32f, 0.50f), new Vector3(0.60f * _scale, 0.50f, 0.88f), new Vector3(0.14f, 0.14f, 0.22f), 0f, 0.42f, 2.8f);
                    AddRing(tGround + Vector3.up * 1.8f, Quaternion.identity, 32, 0.2f, 1.4f * _scale, 0f, -1.6f, 0.16f, 320f, c2, 0.08f, 0.38f);
                    AddRing(tGround, Quaternion.identity, 36, 0.25f, 2.8f * _scale, 0.06f, 0.12f, 0.24f, -220f, c1, 0.34f, 0.62f);
                    AddBurst(tGround, c1, 36, 0.22f, 6.5f, 0.68f);
                    break;

                case MagicArtEffectPattern.AcousticResonanceRings:
                    for (int i = 0; i < 4; i++)
                    {
                        Vector3 p = Vector3.Lerp(_caster, _target, (i + 1) / 4f);
                        AddRing(p, lookRot * Quaternion.Euler(90f, 0f, 0f), 28, 0.18f, (0.75f + i * 0.22f) * _scale, 0f, 0f, 0.09f, 140f, i % 2 == 0 ? c1 : c2, i * 0.09f, 0.55f);
                    }
                    break;

                case MagicArtEffectPattern.NeuralFrequencyDistort:
                    Vector3 head = _target + Vector3.up * 0.65f;
                    for (int i = 0; i < 3; i++)
                        AddRing(head, Quaternion.Euler(i * 45f, i * 60f, 0f), 20, 0.2f, (1.1f + i * 0.25f) * _scale, 0f, 0f, 0.09f, (i % 2 == 0 ? 1 : -1) * 420f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.72f);
                    AddBeam(_caster + Vector3.up * 0.4f, head, 18, 0.15f, 0.20f, 0.08f, 0.04f, true, c1, 0f, 0.55f);
                    break;

                case MagicArtEffectPattern.CelestialPortalColossus:
                    Vector3 skyPortal = tGround + Vector3.up * 3.35f;
                    AddRing(skyPortal, Quaternion.identity, 40, 0.2f, 2.2f * _scale, 0f, 0f, 0.22f, 220f, c2, 0f, 1.15f);
                    AddRing(skyPortal, Quaternion.identity, 8, 0.2f, 1.85f * _scale, 0f, 0f, 0.14f, -260f, c1, 0.08f, 1.10f);
                    AddAaaAccent(VfxMeshKind.WormholePortalRing, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                        c2, skyPortal, skyPortal, Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 180f),
                        Vector3.one * 0.35f, Vector3.one * Mathf.Min(1.55f, 1.05f * _scale), Vector3.one * 0.20f, 0.08f, 1.05f, 2.8f);
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.AnuCircle,
                        c1, skyPortal, skyPortal, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 180f),
                        new Vector3(0.30f, 0.30f, 3.35f), new Vector3(1.05f * _scale, 1.05f * _scale, 3.35f), new Vector3(0.12f, 0.12f, 3.35f), 0.24f, 0.85f, 2.8f);
                    AddRing(tGround, Quaternion.identity, 40, 0.3f, 3.0f * _scale, 0.08f, 0.08f, 0.24f, 180f, c1, 0.32f, 0.78f);
                    break;

                case MagicArtEffectPattern.LuminousAegisBlessing:
                    AddRing(tGround, Quaternion.identity, 40, 0.4f, 2.4f * _scale, 2.4f, 0.18f, 0.16f, 160f, c1, 0f, 1.05f);
                    AddRing(tGround, Quaternion.identity, 40, 0.2f, 2.0f * _scale, 0.15f, 1.85f, 0.10f, -140f, c2, 0.14f, 0.95f);
                    AddBurst(_target + Vector3.up * 0.8f, c1, 30, 0.20f, 2.4f, 1.0f);
                    break;

                case MagicArtEffectPattern.NebulaDragonEclipse:
                    Vector3 gSky = tGround + Vector3.up * 3.4f;
                    AddRing(gSky, Quaternion.identity, 48, 0.3f, 3.2f * _scale, 0f, 0f, 0.26f, 200f, c2, 0f, 1.35f);
                    AddRing(gSky, Quaternion.Euler(20f, 0f, 0f), 48, 0.3f, 2.6f * _scale, 0f, 0f, 0.18f, -260f, c1, 0.1f, 1.25f);
                    AddHelix(tGround, 2.2f * _scale, 0.6f * _scale, 3.2f, 4.0f, 0f, 360f, 0.18f, true, c1, 0.15f, 1.1f);
                    AddHelix(tGround, 1.8f * _scale, 0.4f * _scale, 3.2f, 4.0f, Mathf.PI, -360f, 0.14f, true, c2, 0.20f, 1.05f);
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c1, _target + Vector3.up * 0.4f, _target + Vector3.up * 0.4f, Quaternion.identity, new Vector3(120f, 480f, 120f),
                        Vector3.one * 0.20f, Vector3.one * Mathf.Min(1.85f, 1.48f * _scale), Vector3.zero, 0.55f, 0.82f, 2.9f);
                    AddBurst(_target, c1, 55, 0.30f, 8.0f, 1.1f);
                    break;

                case MagicArtEffectPattern.CrystalIaidoCrescent:
                    AddSlash(_target, lookRot * Quaternion.Euler(4f, 0f, 0f), 2.15f * _scale, -100f, 220f, 0.28f, c1, 0f, 0.45f);
                    AddSlash(_target + Vector3.up * 0.12f, lookRot * Quaternion.Euler(-8f, 0f, 0f), 1.95f * _scale, -95f, 210f, 0.12f, c2, 0.04f, 0.44f);
                    AddBurst(_target, c2, 30, 0.16f, 5.2f, 0.65f);
                    break;

                case MagicArtEffectPattern.TurquoisePetalSanctuary:
                    AddHelix(cGround, 1.45f * _scale, 0.85f * _scale, 2.3f, 3.0f, 0f, 220f, 0.11f, true, c1, 0f, 1.05f);
                    AddRing(cGround, Quaternion.identity, 36, 0.3f, 1.75f * _scale, 0.15f, 1.35f, 0.12f, -180f, c2, 0.12f, 0.95f);
                    AddBurst(_caster + Vector3.up * 0.8f, c1, 34, 0.18f, 2.4f, 1.0f);
                    break;

                case MagicArtEffectPattern.ShadowSmokePlasmaThrow:
                    AddBurst(_caster, c1, 18, 0.32f, 2.2f, 0.45f);
                    AddAaaAccent(VfxMeshKind.RuneCastCircle3D, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                        c2, _caster, _target, Quaternion.identity, new Vector3(0f, 1440f, 0f),
                        new Vector3(0.24f, 0.45f, 0.24f), new Vector3(0.38f * _scale, 0.55f, 0.38f * _scale), new Vector3(0.08f, 0.25f, 0.08f), 0.04f, 0.42f, 2.8f, 0.25f);
                    AddBeam(_caster, _target, 10, 0.25f, 0.03f, 0.12f, 0.03f, true, c2, 0.04f, 0.40f);
                    AddRing(_target, Quaternion.identity, 20, 0.15f, 1.35f * _scale, 0f, 0f, 0.12f, 420f, c2, 0.38f, 0.36f);
                    break;

                case MagicArtEffectPattern.ChronoDartShardBeam:
                    AddBeam(_caster + Vector3.up * 0.25f, _target, 8, 0.08f, 0.02f, 0.14f, 0.04f, true, c1, 0f, 0.45f);
                    AddAaaAccent(VfxMeshKind.ChainLightningRibbon, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak,
                        c2, _caster + Vector3.up * 0.25f, _target, lookRot, new Vector3(0f, 0f, 540f),
                        new Vector3(0.32f, 0.32f, 0.65f), new Vector3(0.45f, 0.45f, 0.90f), Vector3.zero, 0f, 0.36f, 2.8f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 12, 0.15f, 1.35f * _scale, 0f, 0f, 0.10f, -180f, c1, 0.26f, 0.52f);
                    break;

                case MagicArtEffectPattern.TimeDilationBubbleCross:
                    AddAaaAccent(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, tGround, tGround, Quaternion.identity, new Vector3(0f, -90f, 0f),
                        Vector3.one * 0.25f, Vector3.one * Mathf.Min(1.55f, 1.15f * _scale), Vector3.one * 0.20f, 0f, 0.92f, 2.5f);
                    AddRing(tGround, Quaternion.identity, 28, 1.9f * _scale, 0.45f * _scale, 0.2f, 0.2f, 0.12f, -120f, c2, 0.06f, 0.85f);
                    AddBeam(tGround - _rightFlat * 1.6f, tGround + _rightFlat * 1.6f, 6, 0f, 0f, 0.12f, 0.03f, false, c2, 0.10f, 0.72f);
                    AddBeam(tGround - _dirFlat * 1.6f, tGround + _dirFlat * 1.6f, 6, 0f, 0f, 0.12f, 0.03f, false, c2, 0.10f, 0.72f);
                    break;

                case MagicArtEffectPattern.StasisPrisonCrystalCage:
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * (0.92f * _scale), 1.15f, Mathf.Sin(a) * (0.92f * _scale));
                        AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine,
                            i % 2 == 0 ? c1 : c2, p + Vector3.up * 1.2f, p, Quaternion.Euler(0f, i * 60f, 0f), Vector3.zero,
                            new Vector3(0.18f, 0.14f, 0.18f), new Vector3(0.22f, 1.42f, 0.22f), new Vector3(0.18f, 1.42f, 0.18f), i * 0.04f, 0.96f, 2.6f);
                    }
                    AddRing(tGround, Quaternion.identity, 6, 1.05f * _scale, 1.05f * _scale, 0.12f, 0.12f, 0.10f, 0f, c1, 0.18f, 0.85f);
                    AddRing(tGround, Quaternion.identity, 6, 1.05f * _scale, 1.05f * _scale, 2.15f, 2.15f, 0.10f, 0f, c2, 0.22f, 0.85f);
                    break;

                case MagicArtEffectPattern.QuantumRollbackRewindSpiral:
                    // Dupla hélice girando em sentido ANTI-HORÁRIO (rebobinando o relógio no aliado!)
                    AddHelix(tGround, 1.25f * _scale, 0.45f * _scale, 2.4f, 3.5f, 0f, -340f, 0.12f, true, c1, 0f, 1.05f);
                    AddHelix(tGround, 1.10f * _scale, 0.35f * _scale, 2.2f, 3.5f, Mathf.PI, -280f, 0.09f, true, c2, 0.08f, 1.0f);
                    AddRing(tGround, Quaternion.identity, 12, 1.55f * _scale, 0.35f * _scale, 1.6f, 0.15f, 0.11f, -420f, c1, 0.12f, 0.88f);
                    AddBurst(_target, c2, 26, 0.16f, 2.8f, 0.85f);
                    break;

                case MagicArtEffectPattern.TemporalEchoTwinAfterimage:
                    AddBeam(_caster, _target, 8, 0.22f, 0.03f, 0.13f, 0.03f, true, c1, 0f, 0.40f);
                    AddBeam(_caster + _rightFlat * 0.45f, _target, 8, -0.22f, 0.03f, 0.13f, 0.03f, true, c2, 0.22f, 0.45f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.15f, 1.25f * _scale, 0f, 0f, 0.10f, 260f, c1, 0.20f, 0.42f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.15f, 1.65f * _scale, 0f, 0f, 0.11f, -260f, c2, 0.42f, 0.46f);
                    break;

                case MagicArtEffectPattern.ClockworkAccelerateRings:
                    for (int i = 0; i < 3; i++)
                        AddRing(tGround, Quaternion.identity, 12, (0.55f + i * 0.28f) * _scale, (1.15f + i * 0.22f) * _scale, 0.15f + i * 0.25f, 2.25f, 0.11f, 360f + i * 90f, i % 2 == 0 ? c1 : c2, i * 0.09f, 0.78f);
                    AddAaaAccent(VfxMeshKind.RuneCastCircle3D, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, tGround + Vector3.up * 0.3f, tGround + Vector3.up * 2.1f, Quaternion.identity, new Vector3(0f, 480f, 0f),
                        new Vector3(0.22f, 0.60f, 0.22f), new Vector3(0.36f, 0.90f, 0.36f), Vector3.zero, 0.04f, 0.75f, 2.6f);
                    break;

                case MagicArtEffectPattern.HourglassCollapseNova:
                    Vector3 hgTop = _target + Vector3.up * 2.2f;
                    AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c1, hgTop + Vector3.up * 0.45f, hgTop, Quaternion.Euler(180f, 0f, 0f), new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.18f, Vector3.one * (0.65f * _scale), Vector3.zero, 0f, 0.95f, 2.7f);
                    AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.QuantumClock,
                        c2, hgTop - Vector3.up * 0.45f, hgTop, Quaternion.identity, new Vector3(0f, -260f, 0f),
                        Vector3.one * 0.18f, Vector3.one * (0.65f * _scale), Vector3.zero, 0.04f, 0.95f, 2.7f);
                    AddRing(tGround, Quaternion.identity, 36, 0.2f, 2.85f * _scale, 0.1f, 0.1f, 0.18f, -240f, c2, 0.34f, 0.75f);
                    AddRing(tGround, Quaternion.identity, 24, 2.6f * _scale, 0.25f, 1.8f, 0.1f, 0.14f, 320f, c1, 0.28f, 0.70f);
                    AddBurst(_target, c1, 36, 0.22f, 4.8f, 0.85f);
                    break;

                case MagicArtEffectPattern.HarmonicLaserRibbons:
                    for (int i = 0; i < 3; i++)
                        AddHelix(cGround, (0.8f + i * 0.4f) * _scale, (1.4f + i * 0.3f) * _scale, 2.5f, 2.5f, i * 2.1f, 220f, 0.11f, false, i % 2 == 0 ? c1 : c2, i * 0.10f, 1.1f);
                    break;

                case MagicArtEffectPattern.NeonVeilEntropyRings:
                    for (int i = 0; i < 4; i++)
                        AddRing(tGround, Quaternion.Euler(12f * (i - 1.5f), 0f, 0f), 32, 1.85f * _scale, 0.45f * _scale, 2.4f - i * 0.3f, 0.15f, 0.12f, (i % 2 == 0 ? 1 : -1) * 280f, i % 2 == 0 ? c1 : c2, i * 0.10f, 0.92f);
                    AddHelix(tGround, 1.4f * _scale, 0.5f * _scale, 2.3f, 3.0f, 0f, -260f, 0.10f, true, c1, 0.05f, 1.0f);
                    break;

                case MagicArtEffectPattern.HologramScanlineMimic:
                    for (int i = 0; i < 5; i++)
                        AddRing(cGround, Quaternion.identity, 24, 0.75f * _scale, 0.75f * _scale, i * 0.38f, (i + 1) * 0.42f, 0.06f, 0f, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.72f);
                    AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.EnergyFresnel, VfxTextureKind.PierceStreak,
                        c1, _caster + _rightFlat * 0.7f, _caster + _rightFlat * 0.7f, lookRot, new Vector3(0f, 90f, 0f),
                        new Vector3(0.55f, 1.02f, 0.48f), new Vector3(0.72f, 1.18f, 0.60f), Vector3.zero, 0.08f, 0.85f, 2.5f);
                    break;

                case MagicArtEffectPattern.SanguineVoidPillars:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 p = tGround + new Vector3(Mathf.Cos(a) * 0.65f, 0f, Mathf.Sin(a) * 0.65f);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                            i == 0 ? c1 : c2, p - Vector3.up * 0.25f, p, Quaternion.Euler(0f, i * 120f, 0f), new Vector3(0f, 180f, 0f),
                            new Vector3(0.26f, 0.42f, 0.26f), new Vector3(0.50f * _scale, 1.35f, 0.50f * _scale), Vector3.zero, i * 0.08f, 0.78f, 2.8f);
                    }
                    AddBeam(_target, _caster, 14, 0.45f, 0.08f, 0.15f, 0.05f, true, c1, 0.30f, 0.68f);
                    break;

                case MagicArtEffectPattern.AbyssalManaSlash:
                    AddSlash(_target, lookRot * Quaternion.Euler(18f, 0f, 26f), 1.75f * _scale, -100f, 210f, 0.24f, c1, 0f, 0.45f);
                    AddBeam(_target, _caster, 12, 0.35f, 0.14f, 0.10f, 0.04f, true, c2, 0.18f, 0.58f);
                    AddBurst(_target, c2, 26, 0.16f, 4.8f, 0.6f);
                    break;

                case MagicArtEffectPattern.RuptureShadowCross:
                    AddSlash(_target, lookRot * Quaternion.Euler(0f, 0f, 45f), 1.85f * _scale, -95f, 190f, 0.24f, c1, 0f, 0.45f);
                    AddSlash(_target, lookRot * Quaternion.Euler(0f, 0f, -45f), 1.85f * _scale, -95f, 190f, 0.24f, c2, 0.06f, 0.45f);
                    AddBeam(_target + Vector3.up * 2.8f, tGround, 12, 0f, 0.28f, 0.16f, 0.04f, false, c1, 0.16f, 0.48f);
                    break;

                case MagicArtEffectPattern.DarkMatterGroundRift:
                    AddBeam(cGround + Vector3.up * 0.08f, tGround + _dirFlat * (1.8f * _scale) + Vector3.up * 0.08f, 18, 0f, 0.20f, 0.36f * _scale, 0.10f, true, c1, 0f, 0.78f);
                    AddBeam(cGround + Vector3.up * 0.14f, tGround + _dirFlat * (1.8f * _scale) + Vector3.up * 0.14f, 18, 0f, 0.14f, 0.14f * _scale, 0.04f, true, c2, 0.06f, 0.76f);
                    AddBurst(tGround, c2, 34, 0.24f, 5.4f, 0.75f);
                    break;

                case MagicArtEffectPattern.GravitationalVoidSphere:
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                        c2, _target + Vector3.up * 0.45f, _target + Vector3.up * 0.45f, Quaternion.identity, new Vector3(120f, 420f, 60f),
                        Vector3.one * 0.20f, Vector3.one * Mathf.Min(1.65f, 1.10f * _scale), Vector3.one * 0.05f, 0f, 1.1f, 2.9f);
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * 60f * Mathf.Deg2Rad;
                        Vector3 outer = _target + new Vector3(Mathf.Cos(a) * 2.2f * _scale, 0.45f + (i % 2) * 0.8f, Mathf.Sin(a) * 2.2f * _scale);
                        AddBeam(outer, _target + Vector3.up * 0.45f, 10, 0.4f, 0.18f, 0.12f, 0.04f, false, c1, i * 0.06f, 0.85f);
                    }
                    break;

                // ==================== 9 HERÓIS LENDÁRIOS — ASSINATURAS EXCLUSIVAS ====================
                case MagicArtEffectPattern.SolarStasisFivePillars:
                    Vector3[] crossOffsets = { Vector3.zero, _dirFlat, -_dirFlat, _rightFlat, -_rightFlat };
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 p = tGround + crossOffsets[i] * (1.05f * _scale);
                        float sy = Mathf.Min(1.80f, 1.32f * _scale);
                        AddAaaAccent(VfxMeshKind.CrystalPillarCluster, VfxShaderKind.EnergyFresnel, VfxTextureKind.AnuCircle,
                            i == 0 ? c1 : c2, p - Vector3.up * 0.40f, p, Quaternion.Euler(0f, 45f + i * 72f, 0f), Vector3.zero,
                            new Vector3(0.28f, 0.20f, 0.28f), new Vector3(0.44f * _scale, sy, 0.44f * _scale), new Vector3(0.18f, sy * 0.8f, 0.18f), i * 0.06f, 0.95f, 2.8f);
                    }
                    AddRing(tGround, Quaternion.identity, 36, 0.3f, 2.3f * _scale, 0.08f, 0.08f, 0.16f, 140f, c1, 0.15f, 0.85f);
                    break;

                case MagicArtEffectPattern.SeismicGoldFissure:
                    AddBeam(tGround - _dirFlat * 1.6f, tGround + _dirFlat * 1.6f, 14, 0f, 0.24f, 0.30f * _scale, 0.06f, true, c2, 0f, 0.72f);
                    AddBeam(tGround - _rightFlat * 1.4f, tGround + _rightFlat * 1.4f, 14, 0f, 0.24f, 0.24f * _scale, 0.06f, true, c1, 0.06f, 0.70f);
                    AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.GroundCrack,
                        c2, tGround, tGround, Quaternion.LookRotation(Vector3.up, Vector3.forward), new Vector3(0f, 0f, 220f),
                        new Vector3(0.35f, 0.35f, 1.6f), new Vector3(1.15f * _scale, 1.15f * _scale, 3.1f), new Vector3(0.12f, 0.12f, 3.2f), 0.18f, 0.68f, 2.8f);
                    AddBurst(tGround, c1, 34, 0.22f, 5.6f, 0.75f);
                    break;

                case MagicArtEffectPattern.AnnihilatorSolarCross:
                    AddSlash(_target, lookRot * Quaternion.Euler(0f, 0f, 40f), 2.05f * _scale, -105f, 210f, 0.28f, c1, 0f, 0.48f);
                    AddSlash(_target, lookRot * Quaternion.Euler(0f, 0f, -40f), 2.05f * _scale, -105f, 210f, 0.28f, c2, 0.05f, 0.48f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 36, 0.2f, 2.35f * _scale, 0f, 0f, 0.18f, 260f, c1, 0.16f, 0.65f);
                    AddBurst(_target, c2, 36, 0.22f, 6.0f, 0.7f);
                    break;

                case MagicArtEffectPattern.HeavenlyLightningBlade:
                    Vector3 bladeSky = tGround + Vector3.up * 3.4f;
                    AddAaaAccent(VfxMeshKind.RefractivePrismMonolith, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy,
                        c1, bladeSky, tGround + Vector3.up * 1.45f, lookRot, Vector3.zero,
                        new Vector3(0.38f, 1.65f, 0.18f), new Vector3(0.56f * _scale, 2.05f, 0.24f), new Vector3(0.12f, 1.95f, 0.08f), 0f, 0.85f, 3.0f);
                    AddAaaAccent(VfxMeshKind.ChainLightningRibbon, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningArc,
                        c2, bladeSky - _rightFlat * 0.75f, tGround + Vector3.up * 2.35f - _rightFlat * 0.85f, Quaternion.LookRotation(_rightFlat, Vector3.up), Vector3.zero,
                        new Vector3(0.42f, 0.42f, 1.5f), new Vector3(0.60f, 0.60f, 1.7f * _scale), Vector3.zero, 0f, 0.85f, 2.9f);
                    AddBeam(bladeSky, tGround, 14, 0f, 0.30f, 0.20f, 0.06f, false, c2, 0.08f, 0.55f);
                    AddRing(tGround, Quaternion.identity, 36, 0.2f, 2.65f * _scale, 0.08f, 0.12f, 0.24f, 220f, c1, 0.28f, 0.68f);
                    break;

                case MagicArtEffectPattern.HolySupernovaLine:
                    for (int i = 0; i < 5; i++)
                    {
                        Vector3 p = tGround + _dirFlat * ((i - 2) * 0.72f * _scale);
                        float d = i * 0.10f;
                        AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                            i % 2 == 0 ? c1 : c2, p + Vector3.up * 0.5f, p + Vector3.up * 0.9f, Quaternion.identity, new Vector3(0f, 240f, 0f),
                            Vector3.one * 0.18f, Vector3.one * Mathf.Min(1.35f, 0.88f * _scale), Vector3.zero, d, 0.52f, 2.9f);
                        AddRing(p, Quaternion.identity, 24, 0.15f, 1.45f * _scale, 0.06f, 0.2f, 0.16f, 200f, c1, d + 0.06f, 0.50f);
                    }
                    break;

                case MagicArtEffectPattern.ArchonSilverStormSlash:
                    for (int i = 0; i < 4; i++)
                        AddSlash(_target + Vector3.up * (i * 0.22f - 0.3f), lookRot * Quaternion.Euler(12f * (i - 1.5f), i * 35f, (i % 2 == 0 ? 28f : -28f)), (1.65f + i * 0.22f) * _scale, -115f, 230f, 0.22f, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.44f);
                    AddRing(tGround, Quaternion.identity, 36, 0.3f, 2.75f * _scale, 0.12f, 0.18f, 0.22f, -320f, c2, 0.18f, 0.68f);
                    AddBurst(_target, c1, 40, 0.20f, 6.4f, 0.7f);
                    break;

                case MagicArtEffectPattern.LaserLockGravityClamp:
                    AddBeam(_caster, tGround + Vector3.up * 0.2f, 4, 0f, 0f, 0.05f, 0.02f, false, c1, 0f, 0.55f);
                    AddRing(tGround, Quaternion.identity, 6, 1.35f * _scale, 0.52f, 0.15f, 0.08f, 0.14f, 180f, c2, 0.16f, 0.78f);
                    AddRing(tGround, Quaternion.identity, 6, 0.95f * _scale, 0.48f, 0.55f, 0.14f, 0.10f, -180f, c1, 0.22f, 0.72f);
                    break;

                case MagicArtEffectPattern.ActuatorShockSnipe:
                    AddBeam(_caster, _target + Vector3.up * 0.35f, 6, 0f, 0.02f, 0.16f, 0.03f, true, c1, 0f, 0.32f);
                    AddBeam(_target + Vector3.up * 0.35f - _rightFlat * 0.4f, _target + Vector3.up * 0.35f + _rightFlat * 0.4f, 10, 0f, 0.22f, 0.12f, 0.04f, false, c2, 0.18f, 0.42f);
                    AddRing(_target + Vector3.up * 0.35f, lookRot * Quaternion.Euler(90f, 0f, 0f), 18, 0.1f, 1.15f * _scale, 0f, 0f, 0.10f, 360f, c1, 0.18f, 0.40f);
                    break;

                case MagicArtEffectPattern.PurifierSilverRuneShot:
                    AddBeam(_caster, _target, 8, 0f, 0f, 0.14f, 0.03f, true, c1, 0f, 0.36f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 8, 0.15f, 1.55f * _scale, 0f, 0f, 0.12f, 240f, c2, 0.20f, 0.65f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 4, 0.15f, 1.35f * _scale, 0f, 0f, 0.08f, -240f, c1, 0.24f, 0.62f);
                    break;

                case MagicArtEffectPattern.IndigoMistScytheCut:
                    AddSlash(_target + Vector3.up * 0.2f, lookRot * Quaternion.Euler(14f, 0f, -28f), 2.0f * _scale, -125f, 240f, 0.20f, c1, 0f, 0.50f);
                    AddAaaAccent(VfxMeshKind.WormholePortalRing, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        c1, _target + Vector3.up * 1.4f, _target + Vector3.up * 1.4f, lookRot, new Vector3(0f, 0f, 120f),
                        new Vector3(0.32f, 0.18f, 0.24f), new Vector3(0.52f, 0.26f, 0.30f), Vector3.zero, 0.08f, 0.78f, 2.6f);
                    AddHelix(tGround, 1.25f * _scale, 0.45f, 2.0f, 2.5f, 0f, -220f, 0.10f, false, c2, 0.05f, 0.85f);
                    break;

                case MagicArtEffectPattern.CrimsonVengeanceBeam:
                    AddBeam(_caster, _target, 14, 0f, 0.12f, 0.34f * _scale, 0.08f, false, c1, 0.08f, 0.64f);
                    AddBeam(_caster, _target, 14, 0f, 0.22f, 0.14f * _scale, 0.04f, false, c2, 0.10f, 0.62f);
                    AddRing(_caster, lookRot * Quaternion.Euler(90f, 0f, 0f), 24, 0.2f, 1.35f * _scale, 0f, 0f, 0.14f, 280f, c1, 0f, 0.55f);
                    AddBurst(_target, c1, 34, 0.22f, 5.8f, 0.65f);
                    break;

                case MagicArtEffectPattern.SilverDispelShatter:
                    AddBeam(_caster, _target, 6, 0f, 0f, 0.16f, 0.02f, true, c1, 0f, 0.34f);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * 45f * Mathf.Deg2Rad;
                        Vector3 p1 = _target + new Vector3(Mathf.Cos(a), Mathf.Sin(a * 2f) * 0.45f, Mathf.Sin(a)) * (1.45f * _scale);
                        AddAaaAccent(VfxMeshKind.HexBarrierPanel, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                            i % 2 == 0 ? c1 : c2, _target, p1, Quaternion.Euler(i * 30f, i * 45f, 0f), new Vector3(420f, 540f, 360f),
                            new Vector3(0.20f, 0.20f, 0.30f), new Vector3(0.28f, 0.28f, 0.40f), Vector3.zero, 0.20f, 0.58f, 2.7f, 0.15f);
                    }
                    break;

                case MagicArtEffectPattern.DraconicWingsBreathCone:
                    for (int side = -1; side <= 1; side += 2)
                    {
                        for (int w = 0; w < 3; w++)
                        {
                            Vector3 wingTip = _caster - _dirFlat * 0.35f + _rightFlat * (side * (1.35f + w * 0.35f) * _scale) + Vector3.up * (0.65f + w * 0.35f);
                            AddBeam(_caster + Vector3.up * 0.2f, wingTip, 8, 0.32f, 0.03f, 0.20f, 0.04f, false, c2, 0f, 0.85f);
                        }
                    }
                    for (int r = -2; r <= 2; r++)
                    {
                        Vector3 fanEnd = _target + _rightFlat * (r * 0.55f * _scale) + _dirFlat * (0.45f * _scale);
                        AddBeam(_caster + Vector3.up * 0.35f, fanEnd, 12, 0.15f, 0.14f, 0.22f, 0.05f, true, r % 2 == 0 ? c1 : c2, 0.14f + Mathf.Abs(r) * 0.04f, 0.65f);
                    }
                    AddBurst(_target, c1, 36, 0.24f, 5.4f, 0.75f);
                    break;

                case MagicArtEffectPattern.AncestralDragonRoarPillar:
                    AddAaaAccent(VfxMeshKind.SpectralWingPair, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        c1, cGround + Vector3.up * 0.9f, cGround + Vector3.up * 1.3f, lookRot, new Vector3(0f, 30f, 0f),
                        Vector3.one * 0.42f, Vector3.one * Mathf.Min(1.45f, 1.05f * _scale), Vector3.one * 0.15f, 0f, 0.92f, 2.8f);
                    AddRing(cGround, Quaternion.identity, 36, 0.3f, 2.95f * _scale, 0.4f, 0.6f, 0.22f, 260f, c2, 0.12f, 0.75f);
                    AddHelix(cGround, 1.3f * _scale, 0.6f * _scale, 2.8f, 3.0f, 0f, 300f, 0.12f, false, c1, 0.06f, 0.90f);
                    break;

                case MagicArtEffectPattern.FallingStarsJudgement:
                    for (int i = 0; i < 7; i++)
                    {
                        float a = i * (360f / 7f) * Mathf.Deg2Rad;
                        Vector3 hit = tGround + new Vector3(Mathf.Cos(a) * 1.25f * _scale, 0.08f, Mathf.Sin(a) * 1.25f * _scale);
                        Vector3 sky = hit + new Vector3(0.7f, 3.4f, -0.7f);
                        float d = i * 0.08f;
                        AddAaaAccent(VfxMeshKind.MeteorRockFaceted, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                            i % 2 == 0 ? c1 : c2, sky, hit, Quaternion.identity, new Vector3(240f, 360f, 180f),
                            Vector3.one * 0.25f, Vector3.one * 0.36f, Vector3.zero, d, 0.42f, 2.8f);
                        AddBeam(sky, hit, 8, 0f, 0.04f, 0.14f, 0.02f, true, c1, d, 0.42f);
                        AddRing(hit, Quaternion.identity, 20, 0.1f, 1.05f * _scale, 0.04f, 0.04f, 0.10f, 240f, c2, d + 0.34f, 0.42f);
                    }
                    break;

                case MagicArtEffectPattern.HarmonicArmorDemolish:
                    for (int i = 0; i < 4; i++)
                        AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 28, 0.2f, (1.1f + i * 0.35f) * _scale, 0f, 0f, 0.14f, (i % 2 == 0 ? 1 : -1) * 300f, i % 2 == 0 ? c1 : c2, i * 0.08f, 0.56f);
                    for (int j = 0; j < 6; j++)
                    {
                        float a = j * 60f * Mathf.Deg2Rad;
                        Vector3 end = _target + new Vector3(Mathf.Cos(a), 0.3f, Mathf.Sin(a)) * (1.5f * _scale);
                        AddAaaAccent(VfxMeshKind.HexBarrierPanel, VfxShaderKind.ErosionSlash, VfxTextureKind.ShatterRing,
                            c2, _target, end, Quaternion.Euler(20f, j * 60f, 0f), new Vector3(360f, 480f, 540f),
                            new Vector3(0.22f, 0.16f, 0.45f), new Vector3(0.30f, 0.20f, 0.58f), Vector3.zero, 0.16f, 0.62f, 2.7f, 0.25f);
                    }
                    break;

                case MagicArtEffectPattern.TurquoiseRiftSlashWave:
                    AddSlash(_target, lookRot * Quaternion.Euler(88f, 0f, 0f), 2.1f * _scale, -100f, 210f, 0.26f, c1, 0f, 0.45f);
                    AddBeam(cGround + Vector3.up * 0.12f, tGround + _dirFlat * (1.8f * _scale) + Vector3.up * 0.12f, 14, 0f, 0.16f, 0.28f * _scale, 0.05f, true, c2, 0.08f, 0.62f);
                    AddBurst(tGround, c1, 32, 0.20f, 5.5f, 0.65f);
                    break;

                case MagicArtEffectPattern.DimensionalOmnislash:
                    for (int i = 0; i < 7; i++)
                    {
                        Quaternion q = Quaternion.Euler(i * 38f - 80f, i * 52f, i * 47f - 90f);
                        AddSlash(_target + Vector3.up * ((i % 3) * 0.22f - 0.2f), q, (1.75f + (i % 2) * 0.35f) * _scale, -110f, 230f, 0.22f, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.36f);
                    }
                    AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.ImpactStar,
                        c2, _target, _target, Quaternion.identity, new Vector3(0f, 360f, 0f),
                        Vector3.one * 0.20f, Vector3.one * Mathf.Min(1.85f, 1.45f * _scale), Vector3.zero, 0.52f, 0.58f, 3.0f);
                    AddRing(tGround, Quaternion.identity, 44, 0.3f, 3.2f * _scale, 0.1f, 0.1f, 0.26f, 320f, c1, 0.52f, 0.62f);
                    AddBurst(_target, c1, 52, 0.24f, 7.6f, 0.85f);
                    break;

                case MagicArtEffectPattern.TwinPolarityAnomalyStorm:
                    for (int i = 0; i < 3; i++)
                    {
                        float a = i * 120f * Mathf.Deg2Rad;
                        Vector3 pGold = tGround + new Vector3(Mathf.Cos(a) * 1.1f * _scale, 0f, Mathf.Sin(a) * 1.1f * _scale);
                        Vector3 pVoid = tGround + new Vector3(Mathf.Cos(a + 1.05f) * 1.1f * _scale, 0f, Mathf.Sin(a + 1.05f) * 1.1f * _scale);
                        AddAaaAccent(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.CausticsFine,
                            c1, pGold + Vector3.up * 3.3f, pGold + Vector3.up * 3.3f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 180f),
                            new Vector3(0.28f, 0.28f, 3.3f), new Vector3(0.62f * _scale, 0.62f * _scale, 3.3f), Vector3.zero, i * 0.08f, 0.88f, 2.8f);
                        AddAaaAccent(VfxMeshKind.VoidSingularityOrb, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy,
                            c2, pVoid + Vector3.up * 0.8f, pVoid + Vector3.up * 0.8f, Quaternion.identity, new Vector3(0f, -260f, 0f),
                            Vector3.one * 0.18f, Vector3.one * (0.70f * _scale), Vector3.zero, i * 0.08f + 0.14f, 0.78f, 2.8f);
                    }
                    AddRing(tGround, Quaternion.identity, 40, 0.2f, 2.8f * _scale, 0.1f, 0.2f, 0.20f, 220f, c1, 0.18f, 0.85f);
                    AddRing(tGround, Quaternion.identity, 40, 2.6f * _scale, 0.3f, 0.25f, 0.1f, 0.16f, -260f, c2, 0.22f, 0.82f);
                    break;

                case MagicArtEffectPattern.GoldenHookPlunder:
                    AddBeam(_caster, _target, 12, 0.2f, 0.03f, 0.12f, 0.06f, true, c1, 0f, 0.34f);
                    AddSlash(_target, Quaternion.identity, 1.35f * _scale, 0f, 340f, 0.18f, c1, 0.24f, 0.44f);
                    AddBeam(_target, _caster, 12, 0.35f, 0.08f, 0.10f, 0.04f, true, c2, 0.32f, 0.48f);
                    AddBurst(_target, c1, 24, 0.16f, 4.2f, 0.55f);
                    break;

                case MagicArtEffectPattern.CorsairTwinRailSnipe:
                    AddBeam(_caster + _rightFlat * 0.18f, _target + _rightFlat * 0.12f, 6, 0f, 0f, 0.13f, 0.03f, true, c1, 0f, 0.34f);
                    AddBeam(_caster - _rightFlat * 0.18f, _target - _rightFlat * 0.12f, 6, 0f, 0f, 0.13f, 0.03f, true, c2, 0.12f, 0.34f);
                    AddRing(_target, lookRot * Quaternion.Euler(90f, 0f, 0f), 20, 0.15f, 1.25f * _scale, 0f, 0f, 0.11f, 300f, c2, 0.16f, 0.44f);
                    AddBurst(_target, c1, 24, 0.16f, 4.8f, 0.5f);
                    break;

                case MagicArtEffectPattern.OrbitalStarBarrage:
                    for (int i = 0; i < 4; i++)
                    {
                        float off = (i - 1.5f) * 0.42f * _scale;
                        AddBeam(_caster + _rightFlat * off, _target + _rightFlat * off + _dirFlat * 0.6f, 8, 0.08f, 0.03f, 0.14f, 0.03f, true, i % 2 == 0 ? c1 : c2, i * 0.07f, 0.40f);
                    }
                    AddRing(tGround, Quaternion.identity, 5, 0.25f, 2.15f * _scale, 0.12f, 0.12f, 0.18f, 180f, c2, 0.24f, 0.68f);
                    AddRing(tGround, Quaternion.identity, 5, 0.20f, 1.75f * _scale, 0.15f, 0.15f, 0.12f, -180f, c1, 0.28f, 0.65f);
                    AddBurst(_target, c2, 38, 0.20f, 6.2f, 0.7f);
                    break;

                default:
                    TryBuildExpandedSkillPattern(spec, cGround, tGround, lookRot, c1, c2);
                    break;
            }

            if (!_antiTornadoSanitized)
                SanitizeAntiTornadoAndScaleLimits(spec != null ? spec.SkillId : null);

            _totalDuration = Mathf.Max(0.75f, _totalDuration);
        }

        private const float MaxCoreColorPeak = 2.6f;

        private static Color ClampCoreColorPeak(Color col)
        {
            float peak = Mathf.Max(col.r, Mathf.Max(col.g, col.b));
            if (peak <= MaxCoreColorPeak || peak <= 0.0001f) return col;
            float scale = MaxCoreColorPeak / peak;
            return new Color(col.r * scale, col.g * scale, col.b * scale, col.a);
        }

        private LineRenderer CreateLine(string name, Color col, float width)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.numCapVertices = 4;
            lr.numCornerVertices = 4;
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = AetherMagicArtEffect3DController.GetSharedLineMaterial();
            lr.startColor = col;
            lr.endColor = col;
            return lr;
        }

        private void RegisterDuration(float delay, float dur)
        {
            _totalDuration = Mathf.Max(_totalDuration, delay + dur + 0.18f);
        }

        private void AddPooledMeshFx(
            VfxMeshKind meshKind,
            VfxShaderKind shaderKind,
            VfxTextureKind mainTexKind,
            VfxTextureKind noiseTexKind,
            Color col,
            Color coreCol,
            float emissionPower,
            Vector3 p0,
            Vector3 p1,
            float arcH,
            Quaternion baseRot,
            Vector3 spinDeg,
            Vector3 s0,
            Vector3 sMid,
            Vector3 s1,
            float delay,
            float dur,
            bool animateDissolve = true,
            float shaderSpinSpeed = 0.7f)
        {
            var node = VfxObjectPoolAndLibrary.AcquireMeshNode(meshKind, shaderKind, transform);
            if (node == null || node.Mf.sharedMesh == null)
            {
                if (node != null) VfxObjectPoolAndLibrary.ReleaseMeshNode(node);
                return;
            }
            node.Go.SetActive(false);
            _pooledMeshes.Add(new PooledMeshAnim
            {
                Node = node,
                ShaderKind = shaderKind,
                MainTex = VfxObjectPoolAndLibrary.GetTexture(mainTexKind),
                NoiseTex = VfxObjectPoolAndLibrary.GetTexture(noiseTexKind),
                Color = col,
                CoreColor = ClampCoreColorPeak(coreCol),
                EmissionPower = Mathf.Min(emissionPower, SkillVfxArchetypeCatalog.MaxControlledEmissionPower),
                SpinSpeedShader = shaderSpinSpeed,
                StartPos = p0,
                EndPos = p1,
                ArcHeight = arcH,
                BaseRot = baseRot,
                SpinDeg = spinDeg,
                StartScale = s0,
                MidScale = sMid,
                EndScale = s1,
                AnimateDissolve = animateDissolve,
                Delay = delay,
                Duration = Mathf.Max(0.05f, dur)
            });
            RegisterDuration(delay, dur);
        }

        private void AddRing(Vector3 center, Quaternion rot, int segs, float r0, float r1, float y0, float y1, float width, float spin, Color col, float delay, float dur)
        {
            // Anel de chão (sem rotação da coreografia, rente ao solo): deita na normal do terreno sob ele.
            if (Quaternion.Angle(rot, Quaternion.identity) < 0.5f && Mathf.Max(y0, y1) <= 0.3f)
                rot = VfxGroundAlign.Tilt(GroundNormalNear(center));
            // Upgrade AAA: projeta Selo Rúnico de ANU ou Relógio Quântico (GroundRuneDecal) + Anel Shockwave em pool!
            VfxTextureKind decalTex = _isQuantumSpec ? VfxTextureKind.QuantumClock : VfxTextureKind.AnuCircle;
            bool isExpandingShock = r1 > r0 * 1.45f && r0 < 0.6f;
            float maxR = Mathf.Max(0.4f, Mathf.Max(r0, r1));
            AddPooledMeshFx(
                isExpandingShock ? VfxMeshKind.ShockwaveTorus : VfxMeshKind.GroundDisc,
                isExpandingShock ? VfxShaderKind.ShockwaveRing : VfxShaderKind.GroundRuneDecal,
                isExpandingShock ? VfxTextureKind.ShockwaveRing : decalTex,
                VfxTextureKind.VoronoiEnergy,
                col,
                ClampCoreColorPeak(new Color(col.r * 2.4f + 0.6f, col.g * 2.4f + 0.6f, col.b * 2.4f + 0.6f, 1f)),
                isExpandingShock ? SkillVfxArchetypeCatalog.MaxControlledEmissionPower : 2.5f,
                center + Vector3.up * (y0 + 0.03f),
                center + Vector3.up * (y1 + 0.03f),
                0f,
                rot,
                new Vector3(0f, spin * 0.45f, 0f),
                Vector3.one * Mathf.Max(0.15f, r0),
                Vector3.one * (maxR * 0.92f),
                Vector3.one * maxR,
                delay,
                dur,
                animateDissolve: true,
                shaderSpinSpeed: spin * 0.015f);

            var lr = CreateLine("Ring", col, width);
            lr.loop = true;
            lr.positionCount = segs;
            lr.enabled = false;
            _rings.Add(new RingAnim
            {
                Lr = lr, Mat = lr.sharedMaterial, BaseColor = col, Center = center, Rot = rot,
                Segments = segs, StartRadius = r0, EndRadius = r1, StartY = y0, EndY = y1,
                Width = width, SpinDegPerSec = spin, Delay = delay, Duration = dur
            });
            RegisterDuration(delay, dur);
        }

        private void AddBeam(Vector3 a, Vector3 b, int segs, float arcH, float jitter, float w0, float w1, bool travel, Color col, float delay, float dur)
        {
            // Upgrade AAA: Feixe volumétrico 3D (vfx_beam_tube.fbx) com Raio Ramificado ou Traço Fotônico + ErosionSlash HDR!
            Vector3 diff = b - a;
            float len = Mathf.Max(0.2f, diff.magnitude);
            Quaternion beamRot = diff.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(diff.normalized, Vector3.up) : Quaternion.identity;
            float radScale = Mathf.Max(0.35f, w0 * 3.8f);
            AddPooledMeshFx(
                VfxMeshKind.BeamTube,
                VfxShaderKind.ErosionSlash,
                jitter > 0.05f ? VfxTextureKind.LightningArc : VfxTextureKind.PierceStreak,
                VfxTextureKind.VoronoiEnergy,
                col,
                ClampCoreColorPeak(new Color(3.0f, 3.0f, 3.2f, 1f)),
                SkillVfxArchetypeCatalog.MaxControlledEmissionPower,
                a,
                a,
                0f,
                beamRot,
                new Vector3(0f, 0f, 120f),
                new Vector3(radScale * 0.5f, radScale * 0.5f, len * (travel ? 0.35f : 1f)),
                new Vector3(radScale, radScale, len),
                new Vector3(Mathf.Max(0.12f, w1 * 2.2f), Mathf.Max(0.12f, w1 * 2.2f), len),
                delay,
                dur,
                animateDissolve: true);

            var lr = CreateLine("Beam", col, w0);
            lr.loop = false;
            lr.positionCount = Mathf.Max(2, segs);
            lr.enabled = false;
            _beams.Add(new BeamAnim
            {
                Lr = lr, Mat = lr.sharedMaterial, BaseColor = col, PointA = a, PointB = b,
                Segments = Mathf.Max(2, segs), ArcHeight = arcH, Jitter = jitter,
                StartWidth = w0, EndWidth = w1, AnimateTravel = travel, Delay = delay, Duration = dur
            });
            RegisterDuration(delay, dur);
        }

        /// <summary>Raio da meia-lua do vfx_slash_arc.fbx (vértices em ±1,35).</summary>
        public const float SlashArcMeshRadius = 1.35f;

        /// <summary>
        /// Slash centrado no alvo, mas alvo ao alcance da arma: recentra no peito do atacante (_caster),
        /// abre o raio até o alvo e deixa o giro simétrico à direção do ataque. Planos muito inclinados
        /// (corte vertical/cruzado) continuam no alvo — girar em volta do herói cortaria o corpo dele.
        /// </summary>
        private void ResolveSwingArc(ref Vector3 center, Quaternion rot, ref float radius, ref float startDeg, float sweepDeg)
        {
            if (Mathf.Abs(sweepDeg) > 300f) return; // giro 360° já é em volta de quem gira
            if ((center - _target).sqrMagnitude > 0.35f * 0.35f) return;
            float reach = VfxMeshBasis.XzDistance(_caster, _target);
            if (reach > VfxGroundAlign.MeleeSwingMaxReach) return;
            if (!VfxGroundAlign.IsNearHorizontalPlane(rot)) return;
            center = _caster;
            radius = Mathf.Max(radius, Mathf.Min(reach + 0.3f, VfxGroundAlign.MeleeSwingMaxReach)); // o arco sempre alcança o alvo
            float fwd = VfxGroundAlign.ArcAngleOf(rot, _dirFlat);
            startDeg = fwd - sweepDeg * 0.5f;
        }

        /// <summary>Último arco montado (centro, referencial, raio, ângulos) — auditoria em testes.</summary>
        public bool TryGetSlashForTests(int index, out Vector3 center, out Quaternion frame, out float radius, out float startDeg, out float sweepDeg)
        {
            center = default; frame = Quaternion.identity; radius = 0f; startDeg = 0f; sweepDeg = 0f;
            if (index < 0 || index >= _slashes.Count) return false;
            var sl = _slashes[index];
            center = sl.Center; frame = sl.Rot; radius = sl.Radius; startDeg = sl.StartDeg; sweepDeg = sl.SweepDeg;
            return true;
        }

        public int SlashCountForTests => _slashes.Count;

        private void AddSlash(Vector3 center, Quaternion rot, float radius, float startDeg, float sweepDeg, float width, Color col, float delay, float dur)
        {
            // Arco de golpe no plano do swing (XZ de rot), sem herdar bone nem câmera (VfxGroundAlign, t418u).
            // Corpo a corpo: o arco gira em volta do PEITO do atacante, simétrico à direção do ataque, e passa pelo alvo.
            ResolveSwingArc(ref center, rot, ref radius, ref startDeg, sweepDeg);

            // Meia-lua 3D (vfx_slash_arc.fbx) com ErosionSlash: após a correção de eixo (VfxMeshBasis) a barriga fica em +Z
            // e o plano no XZ. A malha acompanha a linha do arco: nasce a 1/4 do giro e termina a 3/4, no mesmo raio.
            float theta0 = startDeg + sweepDeg * 0.25f;
            float theta1 = startDeg + sweepDeg * 0.75f;
            float k = radius / SlashArcMeshRadius;
            AddPooledMeshFx(
                Mathf.Abs(sweepDeg) > 200f ? VfxMeshKind.SlashDoubleCross : VfxMeshKind.SlashArc,
                VfxShaderKind.ErosionSlash,
                VfxTextureKind.SlashBrush,
                VfxTextureKind.SmokeDissolve,
                col,
                ClampCoreColorPeak(new Color(3.2f, 3.2f, 3.4f, 1f)),
                SkillVfxArchetypeCatalog.MaxControlledEmissionPower,
                center,
                center,
                0f,
                VfxGroundAlign.ArcMeshRotation(rot, theta0),
                new Vector3(0f, VfxGroundAlign.ArcMeshSpinDegPerSec(theta0, theta1, dur), 0f),
                Vector3.one * (k * 0.86f),
                Vector3.one * k,
                Vector3.one * (k * 1.06f),
                delay,
                dur,
                animateDissolve: true);

            var lr = CreateLine("Slash", col, width);
            lr.loop = false;
            lr.positionCount = 18;
            lr.enabled = false;
            _slashes.Add(new SlashAnim
            {
                Lr = lr, Mat = lr.sharedMaterial, BaseColor = col, Center = center, Rot = rot,
                Radius = radius, StartDeg = startDeg, SweepDeg = sweepDeg, Width = width,
                Delay = delay, Duration = dur
            });
            RegisterDuration(delay, dur);
        }

        private void AddHelix(Vector3 center, float rBot, float rTop, float h, float turns, float phase, float spin, float width, bool descend, Color col, float delay, float dur)
        {
            // Upgrade AAA: Fita Espiral 3D translúcida controlada (ZERO VortexFunnel / cone invertido!)
            float avgR = Mathf.Clamp((rBot + rTop) * 0.55f, 0.35f, 1.28f);
            float hScale = Mathf.Clamp(h * 0.45f, 0.25f, 0.72f);
            Color softCol = new Color(col.r, col.g, col.b, Mathf.Min(col.a <= 0f ? 0.48f : col.a, 0.48f));
            AddPooledMeshFx(
                VfxMeshKind.RibbonSpiral,
                VfxShaderKind.EnergyFresnel,
                VfxTextureKind.FluidWisps,
                VfxTextureKind.FluidWisps,
                softCol,
                ClampCoreColorPeak(new Color(2.2f, 2.4f, 2.8f, 1f)),
                2.5f,
                center + Vector3.up * (descend ? h * 0.35f : 0.05f),
                center + Vector3.up * (descend ? 0.05f : h * 0.15f),
                0f,
                Quaternion.Euler(0f, phase * Mathf.Rad2Deg, 0f),
                new Vector3(0f, spin * 0.85f, 0f),
                new Vector3(avgR * 0.6f, hScale * 0.35f, avgR * 0.6f),
                new Vector3(avgR, hScale, avgR),
                new Vector3(avgR * 1.10f, hScale * 1.05f, avgR * 1.10f),
                delay,
                dur,
                animateDissolve: false);

            var lr = CreateLine("Helix", col, width);
            lr.loop = false;
            lr.positionCount = 32;
            lr.enabled = false;
            _helices.Add(new HelixAnim
            {
                Lr = lr, Mat = lr.sharedMaterial, BaseColor = col, Center = center,
                RadiusBottom = rBot, RadiusTop = Mathf.Min(rTop, Mathf.Max(0.15f, rBot * 1.10f)), Height = Mathf.Min(h, 3.4f), Turns = turns,
                PhaseOffset = phase, SpinSpeed = spin, Width = width, Descend = descend,
                Delay = delay, Duration = dur
            });
            RegisterDuration(delay, dur);
        }

        private void AddBurst(Vector3 worldPos, Color col, int count, float size, float speed, float life)
        {
            var ps = VfxObjectPoolAndLibrary.SpawnHdrSparkBurst(transform, worldPos - transform.position, col, count, speed, Mathf.Max(0.14f, size * 1.15f));
            if (ps != null)
            {
                var main = ps.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.useUnscaledTime = true;
            }
            RegisterDuration(0f, life);
        }

        // ==================== CONSTRUTORES DOS 6 EFEITOS CINEMÁTICOS DA ARENA 360° ====================

        public void BuildCriticalKnockback(Vector3 pos, Vector3 pushDir, bool isMonk)
        {
            _scale = isMonk ? 1.55f : 1.05f;
            Vector3 flatDir = new Vector3(pushDir.x, 0f, pushDir.z);
            Quaternion dirRot = flatDir.sqrMagnitude > 0.001f ? Quaternion.LookRotation(flatDir.normalized, Vector3.up) : Quaternion.identity;
            Color primary = isMonk ? new Color(1.0f, 0.72f, 0.14f, 1f) : new Color(1.0f, 0.90f, 0.45f, 1f);
            Color core = ClampCoreColorPeak(new Color(3.8f, 3.4f, 2.2f, 1f));
            Vector3 hitPos = pos + Vector3.up * 0.95f;
            Vector3 ground = pos + Vector3.up * 0.05f;

            // 1. Flash Estrela de Impacto HDR instantâneo
            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar, VfxTextureKind.VoronoiEnergy,
                primary, core, Mathf.Min(isMonk ? 4.2f : 3.4f, SkillVfxArchetypeCatalog.MaxControlledEmissionPower), hitPos, hitPos, 0f, dirRot * Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 180f),
                Vector3.one * 0.35f, Vector3.one * (1.75f * _scale), Vector3.one * (2.2f * _scale), 0f, 0.34f);

            // 2. Onda de choque expansiva no solo
            AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.FluidWisps,
                primary, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 140f, 0f),
                Vector3.one * 0.3f, Vector3.one * (1.8f * _scale), Vector3.one * (2.8f * _scale), 0.02f, 0.46f);

            // 3. Monk / Cibermonge: Cratera no solo + Funil de Chi Dourado direcional + corte duplo em X!
            if (isMonk)
            {
                AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack, VfxTextureKind.SmokeDissolve,
                    new Color(1.0f, 0.56f, 0.12f, 1f), core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, Vector3.zero,
                    Vector3.one * 1.8f, Vector3.one * 2.5f, Vector3.one * 2.6f, 0.03f, 1.15f, animateDissolve: true, shaderSpinSpeed: 0f);
                AddAaaAccent(VfxMeshKind.CrescentWave3D, VfxShaderKind.ErosionSlash, VfxTextureKind.FluidWisps,
                    primary, hitPos, hitPos + flatDir.normalized * 2.6f, dirRot, new Vector3(0f, 0f, 240f),
                    Vector3.one * 0.50f, Vector3.one * 1.15f, Vector3.one * 1.45f, 0.02f, 0.52f, 2.9f);
            }
            else
            {
                AddPooledMeshFx(VfxMeshKind.SlashDoubleCross, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush, VfxTextureKind.SmokeDissolve,
                    primary, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, hitPos, hitPos, 0f, dirRot, new Vector3(0f, 110f, 0f),
                    Vector3.one * 0.7f, Vector3.one * 1.35f, Vector3.one * 1.5f, 0f, 0.34f);
            }

            AddBurst(hitPos, primary, isMonk ? 34 : 20, 0.22f, isMonk ? 8.5f : 5.8f, 0.65f);
            SanitizeAntiTornadoAndScaleLimits();
        }

        public void BuildHeadshot(Vector3 headPos)
        {
            Color gold = new Color(1.0f, 0.94f, 0.45f, 1f);
            Color core = ClampCoreColorPeak(new Color(4.2f, 4.0f, 3.2f, 1f));

            // Flash perfurante cirúrgico + Estrela de impacto + Anel de concussão (-100 TP!)
            AddPooledMeshFx(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.PierceStreak, VfxTextureKind.VoronoiEnergy,
                gold, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, headPos - Vector3.right * 1.2f, headPos - Vector3.right * 1.2f, 0f, Quaternion.LookRotation(Vector3.right, Vector3.up), Vector3.zero,
                new Vector3(0.45f, 0.45f, 2.4f), new Vector3(0.65f, 0.65f, 2.8f), new Vector3(0.10f, 0.10f, 3.0f), 0f, 0.26f);
            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.ShockwaveRing, VfxTextureKind.ImpactStar, VfxTextureKind.VoronoiEnergy,
                gold, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, headPos, headPos, 0f, Quaternion.Euler(90f, 0f, 0f), new Vector3(0f, 0f, 220f),
                Vector3.one * 0.25f, Vector3.one * 1.35f, Vector3.one * 1.65f, 0f, 0.32f);
            AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.LightningArc,
                new Color(0.45f, 0.92f, 1.0f, 1f), core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, headPos, headPos, 0f, Quaternion.identity, new Vector3(0f, 180f, 0f),
                Vector3.one * 0.2f, Vector3.one * 1.25f, Vector3.one * 1.9f, 0.03f, 0.44f);
            AddBurst(headPos, gold, 24, 0.20f, 6.4f, 0.52f);
            SanitizeAntiTornadoAndScaleLimits();
        }

        public void BuildCliffFallOrWallSlam(Vector3 impactPos, bool isCliffFall)
        {
            Vector3 ground = impactPos + Vector3.up * 0.05f;
            Color col = isCliffFall ? new Color(1.0f, 0.52f, 0.16f, 1f) : new Color(0.26f, 0.90f, 1.0f, 1f);
            Color core = ClampCoreColorPeak(new Color(3.4f, 2.8f, 1.8f, 1f));

            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack, VfxTextureKind.SmokeDissolve,
                col, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, Vector3.zero,
                Vector3.one * 1.6f, Vector3.one * 2.6f, Vector3.one * 2.8f, 0f, 1.35f, animateDissolve: true, shaderSpinSpeed: 0f);
            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.ShatterRing, VfxTextureKind.VoronoiEnergy,
                col, core, 2.8f, ground + Vector3.up * 0.02f, ground + Vector3.up * 0.02f, 0f, Quaternion.identity, Vector3.zero,
                Vector3.one * 0.8f, Vector3.one * 2.9f, Vector3.one * 3.3f, 0.03f, 0.72f, animateDissolve: true, shaderSpinSpeed: 0.4f);
            AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.SmokeDissolve,
                col, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 95f, 0f),
                Vector3.one * 0.4f, Vector3.one * 2.2f, Vector3.one * 3.4f, 0f, 0.48f);

            for (int i = 0; i < 6; i++)
            {
                float a = (i / 6f) * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                AddPooledMeshFx(VfxMeshKind.ShardSpike, VfxShaderKind.ErosionSlash, VfxTextureKind.SlashBrush, VfxTextureKind.SmokeDissolve,
                    col, core, 2.5f, ground, ground + dir * 2.1f, 1.15f, Quaternion.Euler(35f, a * Mathf.Rad2Deg, 0f), new Vector3(180f, 240f, 90f),
                    Vector3.one * 0.5f, Vector3.one * 0.65f, Vector3.one * 0.15f, 0.02f, 0.62f);
            }
            AddBurst(ground + Vector3.up * 0.4f, col, 28, 0.24f, 6.8f, 0.72f);
            SanitizeAntiTornadoAndScaleLimits();
        }

        public void BuildSkillchainExplosion(Vector3 targetPos, int scLevel, ElementType element)
        {
            var pal = VfxObjectPoolAndLibrary.GetElementVfxPalette(element);
            Color hotCore = ClampCoreColorPeak(pal.HotCore);
            float scScale = 1.0f + (scLevel - 1) * 0.35f;
            Vector3 ground = targetPos + Vector3.up * 0.06f;
            Vector3 mid = targetPos + Vector3.up * 1.0f;

            // 1. Círculo Rúnico Cósmico de ANU girando no solo!
            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle, VfxTextureKind.VoronoiEnergy,
                pal.Primary, hotCore, Mathf.Min(2.8f + scLevel * 0.4f, SkillVfxArchetypeCatalog.MaxControlledEmissionPower), ground, ground, 0f, Quaternion.identity, new Vector3(0f, 55f, 0f),
                Vector3.one * (0.6f * scScale), Vector3.one * (2.4f * scScale), Vector3.one * (2.8f * scScale), 0f, 1.35f, animateDissolve: true, shaderSpinSpeed: 0.9f);

            // 2. Dupla Hélice Espiral subindo
            AddPooledMeshFx(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps, VfxTextureKind.VoronoiEnergy,
                pal.Secondary, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground + Vector3.up * 0.5f, 0f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                Vector3.one * (0.5f * scScale), Vector3.one * (1.25f * scScale), Vector3.one * (1.6f * scScale), 0.05f, 0.95f, animateDissolve: false);

            // 3. Cúpula Fresnel + Onda de Choque no clímax
            AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, pal.NoiseTex, pal.NoiseTex,
                pal.Primary, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, -90f, 0f),
                Vector3.one * 0.3f, Vector3.one * (1.9f * scScale), Vector3.one * (2.5f * scScale), 0.12f, 0.72f, animateDissolve: false);
            AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.VoronoiEnergy,
                pal.Secondary, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                Vector3.one * 0.4f, Vector3.one * (2.5f * scScale), Vector3.one * (3.6f * scScale), 0.14f, 0.58f);

            AddBurst(mid, pal.Primary, 22 + scLevel * 10, 0.24f, 6.2f + scLevel, 0.85f);
            SanitizeAntiTornadoAndScaleLimits();
        }

        public void BuildMagicBurst(Vector3 targetPos, ElementType element, bool isWaterLightning)
        {
            var pal = VfxObjectPoolAndLibrary.GetElementVfxPalette(element);
            Color hotCore = ClampCoreColorPeak(pal.HotCore);
            Vector3 ground = targetPos + Vector3.up * 0.06f;
            Vector3 mid = targetPos + Vector3.up * 1.1f;

            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle, pal.NoiseTex,
                pal.Primary, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, -85f, 0f),
                Vector3.one * 0.8f, Vector3.one * 2.5f, Vector3.one * 2.9f, 0f, 1.15f, animateDissolve: true, shaderSpinSpeed: -1.1f);
            AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, pal.NoiseTex, pal.NoiseTex,
                pal.Primary, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 120f, 0f),
                Vector3.one * 0.4f, Vector3.one * 2.2f, Vector3.one * 2.8f, 0.05f, 0.78f, animateDissolve: false);

            // Sinergia especial Água + Raio (+30%): 3 pilares elétricos pesados descendo do céu!
            if (isWaterLightning || element == ElementType.Lightning)
            {
                Color boltCol = isWaterLightning ? new Color(0.28f, 0.96f, 1.0f, 1f) : pal.Primary;
                Color boltCore = ClampCoreColorPeak(new Color(3.8f, 3.9f, 4.2f, 1f));
                int bolts = isWaterLightning ? 3 : 1;
                for (int i = 0; i < bolts; i++)
                {
                    Vector3 off = i == 0 ? Vector3.zero : new Vector3(Mathf.Cos(i * 2.2f) * 1.1f, 0f, Mathf.Sin(i * 2.2f) * 1.1f);
                    Vector3 top = targetPos + off + Vector3.up * 6.5f;
                    AddPooledMeshFx(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy, VfxTextureKind.VoronoiEnergy,
                        boltCol, boltCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, top, top, 0f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 240f),
                        new Vector3(1.1f, 1.1f, 6.6f), new Vector3(1.5f, 1.5f, 6.6f), new Vector3(0.15f, 0.15f, 6.6f), i * 0.06f, 0.42f);
                }
            }
            AddBurst(mid, pal.Secondary, isWaterLightning ? 40 : 26, 0.24f, 7.2f, 0.80f);
            SanitizeAntiTornadoAndScaleLimits();
        }

        public void BuildQuantumOracle(Vector3 pos, bool isRollback)
        {
            Vector3 ground = pos + Vector3.up * 0.06f;
            Vector3 mid = pos + Vector3.up * 1.15f;
            Color primary = isRollback ? new Color(0.22f, 0.96f, 0.88f, 1f) : new Color(0.54f, 0.72f, 1.0f, 1f);
            Color gold = new Color(1.0f, 0.86f, 0.36f, 1f);
            Color core = ClampCoreColorPeak(new Color(3.2f, 3.4f, 3.8f, 1f));

            // Relógio Quântico gigante girando para trás no Rollback ou desacelerando no Stop!
            AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.QuantumClock, VfxTextureKind.VoronoiEnergy,
                gold, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, isRollback ? -160f : 18f, 0f),
                Vector3.one * 0.5f, Vector3.one * 2.6f, Vector3.one * 2.8f, 0f, 1.45f, animateDissolve: true, shaderSpinSpeed: isRollback ? -2.2f : 0.15f);
            // 3 Anéis Astrolábicos 3D orbitando o alvo
            AddPooledMeshFx(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine, VfxTextureKind.VoronoiEnergy,
                primary, core, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, mid, mid, 0f, Quaternion.identity, new Vector3(38f, isRollback ? -220f : 45f, 24f),
                Vector3.one * 0.4f, Vector3.one * 1.35f, Vector3.one * 1.55f, 0.04f, 1.25f, animateDissolve: false);
            AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine, VfxTextureKind.CausticsFine,
                primary, core, 2.6f, ground, ground, 0f, Quaternion.identity, Vector3.zero,
                Vector3.one * 0.3f, Vector3.one * 1.75f, Vector3.one * 2.0f, 0.06f, 1.1f, animateDissolve: false);
            AddBurst(mid, primary, 28, 0.20f, 5.2f, 0.85f);
            SanitizeAntiTornadoAndScaleLimits();
        }

        public int PooledMeshFxCount => _pooledMeshes.Count;
        public float TotalDuration => _totalDuration;

        /// <summary>
        /// F15 — Construtor dedicado dos 5 efeitos reais de magia 3D: Fogo, Gelo, Veneno, Éter e Raio.
        /// </summary>
        public void BuildElementalRealMagic(ElementalMagicSchool school, Vector3 casterPos, Vector3 targetPos)
        {
            Vector3 ground = targetPos + Vector3.up * 0.06f;
            Vector3 mid = targetPos + Vector3.up * 0.95f;
            Vector3 castOrigin = casterPos + Vector3.up * 1.1f;
            Vector3 travelDir = (mid - castOrigin);
            float travelDist = travelDir.magnitude;
            Quaternion castRot = travelDist > 0.1f ? Quaternion.LookRotation(travelDir.normalized, Vector3.up) : Quaternion.identity;

            switch (school)
            {
                case ElementalMagicSchool.Fire:
                {
                    Color flameOrange = new Color(1.0f, 0.42f, 0.06f, 1f);
                    Color flameGold = new Color(1.0f, 0.78f, 0.18f, 1f);
                    Color hotCore = ClampCoreColorPeak(new Color(4.2f, 2.8f, 0.9f, 1f));

                    // Trilha flamejante do conjurador até o alvo
                    if (travelDist > 0.8f)
                    {
                        AddPooledMeshFx(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.SmokeDissolve, VfxTextureKind.FluidWisps,
                            flameOrange, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, castOrigin, castOrigin, 0f, castRot, new Vector3(0f, 0f, 240f),
                            new Vector3(0.45f, 0.45f, travelDist), new Vector3(0.75f, 0.75f, travelDist), new Vector3(0.12f, 0.12f, travelDist), 0f, 0.35f);
                    }

                    // Espiral de Fogo controlada + coroa de chamas esculpida na base (ZERO VortexFunnel!)
                    AddAaaAccent(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve,
                        new Color(flameOrange.r, flameOrange.g, flameOrange.b, 0.58f), ground, ground + Vector3.up * 0.45f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.45f, new Vector3(1.15f, 0.72f, 1.15f), new Vector3(1.28f, 0.72f, 1.28f), 0.03f, 0.95f, 2.9f);
                    AddAaaAccent(VfxMeshKind.PetalLotusBloom, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        flameGold, ground, ground + Vector3.up * 0.18f, Quaternion.identity, new Vector3(0f, -180f, 0f),
                        Vector3.one * 0.40f, Vector3.one * 1.20f, Vector3.one * 1.45f, 0.04f, 0.85f, 2.8f);

                    // Bola de fogo central + onda térmica no chão
                    AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.VoronoiEnergy, VfxTextureKind.SmokeDissolve,
                        flameGold, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, -140f, 0f),
                        Vector3.one * 0.35f, Vector3.one * 1.75f, Vector3.one * 2.25f, 0.02f, 0.68f, animateDissolve: false);
                    AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.SmokeDissolve,
                        flameOrange, hotCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 110f, 0f),
                        Vector3.one * 0.3f, Vector3.one * 2.1f, Vector3.one * 3.1f, 0.04f, 0.55f);
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.GroundCrack, VfxTextureKind.SmokeDissolve,
                        flameOrange, hotCore, 2.6f, ground, ground, 0f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 1.1f, Vector3.one * 2.2f, Vector3.one * 2.4f, 0.06f, 1.15f, animateDissolve: true, shaderSpinSpeed: 0f);

                    AddBurst(mid, flameGold, 36, 0.24f, 6.8f, 0.85f);
                    break;
                }

                case ElementalMagicSchool.Ice:
                {
                    Color iceCyan = new Color(0.32f, 0.88f, 1.0f, 1f);
                    Color frostCore = ClampCoreColorPeak(new Color(3.4f, 4.0f, 4.6f, 1f));

                    // Coroa de 6 cristais/espinhos de gelo 3D emergindo do chão
                    for (int i = 0; i < 6; i++)
                    {
                        float a = (i / 6f) * Mathf.PI * 2f;
                        Vector3 off = new Vector3(Mathf.Cos(a) * 0.95f, 0f, Mathf.Sin(a) * 0.95f);
                        Quaternion tilt = Quaternion.Euler(20f, -a * Mathf.Rad2Deg + 90f, 0f);
                        AddPooledMeshFx(VfxMeshKind.ShardSpike, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine, VfxTextureKind.VoronoiEnergy,
                            iceCyan, frostCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground + off - Vector3.up * 0.45f, ground + off + Vector3.up * 0.25f, 0f,
                            tilt, new Vector3(0f, 25f, 0f),
                            new Vector3(0.45f, 0.2f, 0.45f), new Vector3(0.62f, 1.65f, 0.62f), new Vector3(0.50f, 1.45f, 0.50f),
                            i * 0.03f, 1.15f, animateDissolve: false);
                    }

                    // Cúpula criogênica + runa de gelo trincado no solo
                    AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine, VfxTextureKind.VoronoiEnergy,
                        iceCyan, frostCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 45f, 0f),
                        Vector3.one * 0.4f, Vector3.one * 1.85f, Vector3.one * 2.15f, 0.04f, 0.95f, animateDissolve: false);
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.ShatterRing, VfxTextureKind.CausticsFine,
                        iceCyan, frostCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, Vector3.zero,
                        Vector3.one * 0.9f, Vector3.one * 2.6f, Vector3.one * 2.9f, 0f, 1.25f, animateDissolve: true, shaderSpinSpeed: 0.35f);

                    AddBurst(mid, iceCyan, 30, 0.20f, 5.4f, 0.90f);
                    break;
                }

                case ElementalMagicSchool.Poison:
                {
                    Color toxicGreen = new Color(0.24f, 0.96f, 0.34f, 1f);
                    Color acidLime = new Color(0.68f, 1.0f, 0.22f, 1f);
                    Color venomCore = ClampCoreColorPeak(new Color(1.8f, 3.6f, 1.1f, 1f));

                    // Poça ácida corrosiva no solo
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.FluidWisps, VfxTextureKind.SmokeDissolve,
                        toxicGreen, venomCore, 2.8f, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 35f, 0f),
                        Vector3.one * 0.7f, Vector3.one * 2.5f, Vector3.one * 2.9f, 0f, 1.45f, animateDissolve: true, shaderSpinSpeed: 0.55f);

                    // Nuvem tóxica ascendente + vórtice de miasma venenoso
                    AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.SmokeDissolve, VfxTextureKind.FluidWisps,
                        toxicGreen, venomCore, 2.6f, ground, ground + Vector3.up * 0.35f, 0f, Quaternion.identity, new Vector3(0f, -55f, 0f),
                        Vector3.one * 0.5f, Vector3.one * 1.95f, Vector3.one * 2.45f, 0.04f, 1.25f, animateDissolve: false);
                    AddAaaAccent(VfxMeshKind.PetalLotusBloom, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps,
                        new Color(acidLime.r, acidLime.g, acidLime.b, 0.42f), ground, ground + Vector3.up * 0.25f, Quaternion.identity, new Vector3(0f, 130f, 0f),
                        Vector3.one * 0.45f, new Vector3(1.15f, 0.70f, 1.15f), new Vector3(1.40f, 0.80f, 1.40f), 0.06f, 1.15f, 2.2f);

                    AddBurst(mid, acidLime, 32, 0.22f, 4.2f, 1.05f);
                    break;
                }

                case ElementalMagicSchool.Lightning:
                {
                    Color boltBlue = new Color(0.36f, 0.86f, 1.0f, 1f);
                    Color boltCore = ClampCoreColorPeak(new Color(3.8f, 4.0f, 4.5f, 1f));

                    // Pilar elétrico principal descendo do céu
                    Vector3 skyPos = targetPos + Vector3.up * 7.0f;
                    AddPooledMeshFx(VfxMeshKind.BeamTube, VfxShaderKind.ErosionSlash, VfxTextureKind.LightningHeavy, VfxTextureKind.LightningArc,
                        boltBlue, boltCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, skyPos, skyPos, 0f, Quaternion.LookRotation(Vector3.down, Vector3.forward), new Vector3(0f, 0f, 320f),
                        new Vector3(1.0f, 1.0f, 7.2f), new Vector3(1.45f, 1.45f, 7.2f), new Vector3(0.15f, 0.15f, 7.2f), 0f, 0.45f);

                    // 4 arcos ramificados elétricos
                    for (int i = 0; i < 4; i++)
                    {
                        float a = (i / 4f) * Mathf.PI * 2f;
                        Vector3 arcEnd = ground + new Vector3(Mathf.Cos(a) * 2.2f, 0.2f, Mathf.Sin(a) * 2.2f);
                        AddBeam(mid, arcEnd, 10, 0.35f, 0.22f, 0.04f, 0.35f, false, boltBlue, 0.02f * i, 0.42f);
                    }

                    AddPooledMeshFx(VfxMeshKind.ShockwaveTorus, VfxShaderKind.ShockwaveRing, VfxTextureKind.ShockwaveRing, VfxTextureKind.LightningArc,
                        boltBlue, boltCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 200f, 0f),
                        Vector3.one * 0.3f, Vector3.one * 2.3f, Vector3.one * 3.4f, 0.03f, 0.50f);
                    AddBurst(mid, boltBlue, 34, 0.20f, 7.5f, 0.70f);
                    break;
                }

                default: // ElementalMagicSchool.Aether
                {
                    Color aetherCyan = new Color(0.38f, 0.90f, 1.0f, 1f);
                    Color aetherViolet = new Color(0.72f, 0.42f, 1.0f, 1f);
                    Color aetherCore = ClampCoreColorPeak(new Color(3.6f, 3.4f, 4.4f, 1f));

                    // Círculo Cósmico de ANU + Dupla Espiral + Anéis Astrolábicos
                    AddPooledMeshFx(VfxMeshKind.GroundDisc, VfxShaderKind.GroundRuneDecal, VfxTextureKind.AnuCircle, VfxTextureKind.VoronoiEnergy,
                        aetherCyan, aetherCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 75f, 0f),
                        Vector3.one * 0.6f, Vector3.one * 2.6f, Vector3.one * 3.0f, 0f, 1.40f, animateDissolve: true, shaderSpinSpeed: 1.15f);
                    AddPooledMeshFx(VfxMeshKind.RibbonSpiral, VfxShaderKind.EnergyFresnel, VfxTextureKind.FluidWisps, VfxTextureKind.VoronoiEnergy,
                        aetherViolet, aetherCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, ground, ground + Vector3.up * 0.7f, 0f, Quaternion.identity, new Vector3(0f, 260f, 0f),
                        Vector3.one * 0.45f, Vector3.one * 1.45f, Vector3.one * 1.85f, 0.04f, 1.05f, animateDissolve: false);
                    AddPooledMeshFx(VfxMeshKind.ChronoRings, VfxShaderKind.EnergyFresnel, VfxTextureKind.CausticsFine, VfxTextureKind.VoronoiEnergy,
                        aetherCyan, aetherCore, SkillVfxArchetypeCatalog.MaxControlledEmissionPower, mid, mid, 0f, Quaternion.identity, new Vector3(42f, -180f, 28f),
                        Vector3.one * 0.35f, Vector3.one * 1.45f, Vector3.one * 1.75f, 0.05f, 1.15f, animateDissolve: false);

                    AddBurst(mid, aetherViolet, 34, 0.22f, 6.0f, 0.90f);
                    break;
                }
            }

            SanitizeAntiTornadoAndScaleLimits();
        }

        private void Update()
        {
            _elapsed += Mathf.Min(0.05f, Time.unscaledDeltaTime);
            if (_elapsed >= _totalDuration)
            {
                AetherMagicArtEffect3DController.SafeDestroy(gameObject);
                return;
            }

            UpdateRings();
            UpdateBeams();
            UpdateSlashes();
            UpdateHelices();
            UpdatePooledMeshes();
        }

        private void UpdatePooledMeshes()
        {
            for (int i = 0; i < _pooledMeshes.Count; i++)
            {
                var pm = _pooledMeshes[i];
                if (pm.Node == null || pm.Node.Go == null) continue;
                float t = _elapsed - pm.Delay;
                if (t < 0f || t > pm.Duration)
                {
                    if (pm.Node.Go.activeSelf) pm.Node.Go.SetActive(false);
                    continue;
                }

                if (!pm.Node.Go.activeSelf) pm.Node.Go.SetActive(true);
                float u = Mathf.Clamp01(t / Mathf.Max(0.01f, pm.Duration));
                Vector3 pos = Vector3.Lerp(pm.StartPos, pm.EndPos, u);
                pos.y += Mathf.Sin(u * Mathf.PI) * pm.ArcHeight;
                pm.Node.Tr.position = Followed(pos);
                pm.Node.Tr.rotation = pm.BaseRot * Quaternion.Euler(pm.SpinDeg * t);
                pm.Node.Tr.localScale = u < 0.5f
                    ? Vector3.Lerp(pm.StartScale, pm.MidScale, u * 2f)
                    : Vector3.Lerp(pm.MidScale, pm.EndScale, (u - 0.5f) * 2f);

                float alpha = SmoothAlpha(u);
                float dissolve = pm.AnimateDissolve ? Mathf.SmoothStep(0f, 0.95f, Mathf.Max(0f, (u - 0.35f) / 0.65f)) : 0f;

                var mpb = pm.Node.Mpb;
                mpb.Clear();
                if (pm.MainTex != null) mpb.SetTexture(PropMainTex, pm.MainTex);
                if (pm.NoiseTex != null) mpb.SetTexture(PropNoiseTex, pm.NoiseTex);
                mpb.SetColor(PropColor, pm.Color);
                float clampedEmission = Mathf.Min(
                    EnchantedLookRules.MagicEmissionPower(pm.Color, pm.EmissionPower),
                    SkillVfxArchetypeCatalog.MaxControlledEmissionPower);
                mpb.SetFloat(PropEmissionPower, clampedEmission); // magia sempre acima do limiar do Bloom, sem estourar HDR
                mpb.SetFloat(PropAlpha, alpha);
                Color safeCoreColor = ClampCoreColorPeak(pm.CoreColor);
                if (pm.ShaderKind == VfxShaderKind.ErosionSlash || pm.ShaderKind == VfxShaderKind.ShockwaveRing)
                {
                    mpb.SetColor(PropCoreColor, safeCoreColor);
                    mpb.SetFloat(PropDissolve, dissolve);
                }
                else if (pm.ShaderKind == VfxShaderKind.EnergyFresnel)
                {
                    mpb.SetColor(PropRimColor, safeCoreColor);
                    if (pm.FresnelPower > 0f) mpb.SetFloat(PropFresnelPower, pm.FresnelPower);
                    if (pm.HasUvScroll)
                    {
                        mpb.SetVector(PropScrollSpeed, pm.UvScroll);
                        mpb.SetVector(PropTiling, pm.UvTiling);
                    }
                }
                else if (pm.ShaderKind == VfxShaderKind.GroundRuneDecal)
                {
                    mpb.SetColor(PropAccentColor, safeCoreColor);
                    mpb.SetFloat(PropDissolve, dissolve);
                    mpb.SetFloat(PropSpinSpeed, pm.SpinSpeedShader);
                }
                pm.Node.Mr.SetPropertyBlock(mpb);
            }
        }

        /// <summary>
        /// VFX-20: cúpula com a trama hexagonal (vfx_hex_shield_alpha como máscara no _NoiseTex do EnergyFresnel),
        /// rolagem lenta de UV e fresnel na borda. Sem a textura, não monta nada (sem fallback).
        /// </summary>
        private void AddHexShieldDome(Vector3 ground, Color c1, Color c2)
        {
            if (VfxObjectPoolAndLibrary.GetTexture(VfxTextureKind.HexShieldMask) == null) return;
            int before = _pooledMeshes.Count;
            Color rim = ClampCoreColorPeak(new Color(c2.r * 2.2f + 0.4f, c2.g * 2.2f + 0.4f, c2.b * 2.2f + 0.4f, 1f));
            AddPooledMeshFx(VfxMeshKind.DomeHemi, VfxShaderKind.EnergyFresnel, VfxTextureKind.HexShieldMask, VfxTextureKind.HexShieldMask,
                new Color(c1.r, c1.g, c1.b, 0.28f), rim, 1.5f, ground, ground, 0f, Quaternion.identity, new Vector3(0f, 14f, 0f),
                Vector3.one * (0.55f * _scale), Vector3.one * (1.40f * _scale), Vector3.one * (1.48f * _scale), 0.08f, 1.1f, animateDissolve: false);
            if (_pooledMeshes.Count == before) return; // sem malha/nó no pool
            var pm = _pooledMeshes[before];
            pm.HasUvScroll = true;
            pm.UvScroll = new Vector4(0.015f, 0.035f, -0.012f, 0.025f);
            pm.UvTiling = new Vector4(3f, 2f, 0f, 0f);
            pm.FresnelPower = 3.6f;
            _pooledMeshes[before] = pm;
        }

        private static float SmoothAlpha(float u)
        {
            float fadeIn = Mathf.Clamp01(u / 0.14f);
            float fadeOut = Mathf.Clamp01((1f - u) / 0.30f);
            return fadeIn * fadeOut;
        }

        private void UpdateRings()
        {
            for (int i = 0; i < _rings.Count; i++)
            {
                var r = _rings[i];
                if (r.Lr == null) continue;
                float t = _elapsed - r.Delay;
                if (t < 0f || t > r.Duration) { r.Lr.enabled = false; continue; }

                r.Lr.enabled = true;
                float u = Mathf.Clamp01(t / Mathf.Max(0.01f, r.Duration));
                float ease = 1f - (1f - u) * (1f - u);
                float rad = Mathf.Lerp(r.StartRadius, r.EndRadius, ease);
                float y = Mathf.Lerp(r.StartY, r.EndY, ease);
                float spinRad = r.SpinDegPerSec * t * Mathf.Deg2Rad;
                float alpha = SmoothAlpha(u);

                Color c = r.BaseColor;
                c.a *= alpha;
                r.Lr.startColor = c;
                r.Lr.endColor = c;
                r.Lr.startWidth = r.Width * (1f - u * 0.45f);
                r.Lr.endWidth = r.Lr.startWidth;

                Vector3 basePos = Followed(r.Center + Vector3.up * y);
                for (int s = 0; s < r.Segments; s++)
                {
                    float a = spinRad + (s / (float)r.Segments) * Mathf.PI * 2f;
                    Vector3 local = new Vector3(Mathf.Cos(a) * rad, 0f, Mathf.Sin(a) * rad);
                    r.Lr.SetPosition(s, basePos + r.Rot * local);
                }
            }
        }

        private void UpdateBeams()
        {
            for (int i = 0; i < _beams.Count; i++)
            {
                var b = _beams[i];
                if (b.Lr == null) continue;
                float t = _elapsed - b.Delay;
                if (t < 0f || t > b.Duration) { b.Lr.enabled = false; continue; }

                b.Lr.enabled = true;
                float u = Mathf.Clamp01(t / Mathf.Max(0.01f, b.Duration));
                float alpha = SmoothAlpha(u);
                Color c = b.BaseColor;
                c.a *= alpha;
                b.Lr.startColor = c;
                b.Lr.endColor = c;
                b.Lr.startWidth = Mathf.Lerp(b.StartWidth, b.EndWidth, u);
                b.Lr.endWidth = b.Lr.startWidth * 0.7f;

                float headFrac = b.AnimateTravel ? Mathf.Clamp01(u * 2.4f) : 1f;
                float tailFrac = b.AnimateTravel ? Mathf.Clamp01((u - 0.35f) * 1.6f) : 0f;

                for (int s = 0; s < b.Segments; s++)
                {
                    float frac = Mathf.Lerp(tailFrac, headFrac, s / (float)(b.Segments - 1));
                    Vector3 p = Vector3.Lerp(b.PointA, b.PointB, frac);
                    p.y += Mathf.Sin(frac * Mathf.PI) * b.ArcHeight;
                    if (b.Jitter > 0.001f && s > 0 && s < b.Segments - 1)
                    {
                        float seed = i * 37.1f + s * 13.7f + Mathf.Floor(_elapsed * 24f) * 5.3f;
                        p.x += Mathf.Sin(seed) * b.Jitter;
                        p.y += Mathf.Cos(seed * 1.3f) * b.Jitter * 0.6f;
                        p.z += Mathf.Sin(seed * 0.7f) * b.Jitter;
                    }
                    b.Lr.SetPosition(s, Followed(p));
                }
            }
        }

        private void UpdateSlashes()
        {
            for (int i = 0; i < _slashes.Count; i++)
            {
                var sl = _slashes[i];
                if (sl.Lr == null) continue;
                float t = _elapsed - sl.Delay;
                if (t < 0f || t > sl.Duration) { sl.Lr.enabled = false; continue; }

                sl.Lr.enabled = true;
                float u = Mathf.Clamp01(t / Mathf.Max(0.01f, sl.Duration));
                float alpha = SmoothAlpha(u);
                Color c = sl.BaseColor;
                c.a *= alpha;
                sl.Lr.startColor = c;
                sl.Lr.endColor = new Color(c.r, c.g, c.b, c.a * 0.25f);
                sl.Lr.startWidth = sl.Width * (1f - u * 0.55f);
                sl.Lr.endWidth = sl.Width * 0.15f;

                int n = sl.Lr.positionCount;
                float lead = Mathf.Clamp01(u * 1.9f);
                float trail = Mathf.Clamp01((u - 0.22f) * 1.35f);
                for (int s = 0; s < n; s++)
                {
                    float f = Mathf.Lerp(trail, lead, s / (float)(n - 1));
                    float deg = sl.StartDeg + sl.SweepDeg * f;
                    float rad = deg * Mathf.Deg2Rad;
                    Vector3 local = new Vector3(Mathf.Cos(rad) * sl.Radius, 0f, Mathf.Sin(rad) * sl.Radius);
                    sl.Lr.SetPosition(s, Followed(sl.Center) + sl.Rot * local);
                }
            }
        }

        private void UpdateHelices()
        {
            for (int i = 0; i < _helices.Count; i++)
            {
                var h = _helices[i];
                if (h.Lr == null) continue;
                float t = _elapsed - h.Delay;
                if (t < 0f || t > h.Duration) { h.Lr.enabled = false; continue; }

                h.Lr.enabled = true;
                float u = Mathf.Clamp01(t / Mathf.Max(0.01f, h.Duration));
                float alpha = SmoothAlpha(u);
                Color c = h.BaseColor;
                c.a *= alpha;
                h.Lr.startColor = c;
                h.Lr.endColor = c;
                h.Lr.startWidth = h.Width * (1f - u * 0.4f);
                h.Lr.endWidth = h.Lr.startWidth * 0.4f;

                int n = h.Lr.positionCount;
                float spin = h.SpinSpeed * t * Mathf.Deg2Rad;
                for (int s = 0; s < n; s++)
                {
                    float f = s / (float)(n - 1);
                    float yFrac = h.Descend ? (1f - f) : f;
                    float rad = Mathf.Lerp(h.RadiusBottom, h.RadiusTop, f);
                    float ang = h.PhaseOffset + spin + f * h.Turns * Mathf.PI * 2f;
                    Vector3 p = Followed(h.Center) + new Vector3(Mathf.Cos(ang) * rad, yFrac * h.Height * Mathf.Clamp01(u * 2.2f), Mathf.Sin(ang) * rad);
                    h.Lr.SetPosition(s, p);
                }
            }
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _pooledMeshes.Count; i++)
                VfxObjectPoolAndLibrary.ReleaseMeshNode(_pooledMeshes[i].Node);
            _pooledMeshes.Clear();
        }
    }
}
