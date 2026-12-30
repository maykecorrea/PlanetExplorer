using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador modular, zero-leak e re-trigger safe da coreografia AAA em 4 fases para as
    /// 3 habilidades temporais do Caminho do Eterno:
    /// 1) Lâmina de Cronos (ete_lamina_cronos) — Corte Cirúrgico Dimensional (0.95s)
    /// 2) Desaceleração / Estase (ete_campo_estase) — Domo Geodésico de Estase (3.20s)
    /// 3) Aceleração (ete_pulso_aceleracao) — Pulso Giroscópico de Táquions (2.60s)
    ///
    /// Usa exclusivamente os 24 sprites 512×512 RGBA em Resources/VFX/TemporalSkills/ com
    /// MaterialPropertyBlock + materiais cacheados por textura (zero vazamento de materiais/meshes).
    /// </summary>
    public sealed class TemporalSkillsChoreographyController : MonoBehaviour
    {
        public enum TemporalSkillKind
        {
            None = 0,
            ChronosBlade = 1,
            StasisDome = 2,
            HastePulse = 3,
            RealityFold = 4,
            SpacetimeFracture = 5,
            QuantumReversion = 6,
            EternalCollapse = 7
        }

        public readonly struct CollapseAffectedEnemy
        {
            public readonly Transform Target;
            public readonly Vector3 FallbackPos;
            public readonly bool WasInStasis;
            public readonly float StopDuration;

            public CollapseAffectedEnemy(Transform target, Vector3 fallbackPos, bool wasInStasis, float stopDuration)
            {
                Target = target;
                FallbackPos = fallbackPos;
                WasInStasis = wasInStasis;
                StopDuration = stopDuration;
            }
        }

        private sealed class CollapseEnemyBind
        {
            public Transform Target;
            public Vector3 Pos;
            public float GroundY;
            public bool WasInStasis;
            public float StopDuration;
            public SpriteLayer ChainsLayer;
            public SpriteLayer StopEmblemLayer;
        }

        private sealed class StasisShatterInstance
        {
            public GameObject Root;
            public Vector3 Pos;
            public float Elapsed;
            public float Duration;
            public SpriteLayer Ring;
            public SpriteLayer Star;
            public SpriteLayer Shards;
        }

        private sealed class SpriteLayer
        {
            public GameObject Go;
            public Transform T;
            public MeshRenderer Mr;
            public MaterialPropertyBlock Mpb;
            public Vector3 BasePos;
            public float BaseYaw;
            public float ExtraFloat;
        }

        private sealed class ActiveTemporalCast
        {
            public TemporalSkillKind Kind;
            public GameObject Root;
            public Vector3 CasterPos;
            public Vector3 TargetPos;
            public float OriginGroundY;
            public float GroundY;
            public Vector3 AttackDir;
            public float AttackYaw;
            public Transform FollowTarget;
            public Vector3 LastFollowPos;
            public Vector3 SmoothedMoveDir;
            public float Elapsed;
            public float Duration;
            public float TriggerUnscaledTime;
            public readonly List<SpriteLayer> Layers = new List<SpriteLayer>(16);
            // Estado exclusivo da Ultimate Colapso Eterno da Realidade (ete_juizo_eternidade)
            public float ArenaRadius = 7.5f;
            public int LastCollapseWaveTriggered = -1;
            public bool CollapseClosingSweepTriggered;
            public readonly List<CollapseEnemyBind> CollapseEnemies = new List<CollapseEnemyBind>(12);
        }

        private const string ResPrefix = "VFX/TemporalSkills/";
        private const float GroundOffsetBase = 0.035f;
        private const float DedupeWindowSeconds = 0.14f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapStId = Shader.PropertyToID("_BaseMap_ST");
        private static readonly int MainTexStId = Shader.PropertyToID("_MainTex_ST");

        private static TemporalSkillsChoreographyController _instance;
        private static Mesh _sharedQuadMesh;
        private static Shader _urpParticleShader;
        private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(32, StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(48, StringComparer.Ordinal);

        private readonly List<ActiveTemporalCast> _active = new List<ActiveTemporalCast>(5);
        private readonly List<StasisShatterInstance> _shatters = new List<StasisShatterInstance>(8);

        public static bool AllowEditModeForTests;
        public static int ActiveCastCount => _instance != null ? _instance._active.Count : 0;

        public static TemporalSkillKind ResolveKind(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return TemporalSkillKind.None;
            string s = skillId.Trim();
            if (string.Equals(s, ClonePathCatalog.EteLaminaCronos, StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.ChronosBlade;
            if (string.Equals(s, ClonePathCatalog.EteCampoEstase, StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.StasisDome;
            if (string.Equals(s, ClonePathCatalog.EtePulsoAceleracao, StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.HastePulse;
            if (string.Equals(s, ClonePathCatalog.EteDobraRealidade, StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.RealityFold;
            if (string.Equals(s, ClonePathCatalog.EteFraturaEspaco, StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.SpacetimeFracture;
            if (string.Equals(s, ClonePathCatalog.EteReversaoQuantica, StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.QuantumReversion;
            if (string.Equals(s, ClonePathCatalog.EteJuizoEternidade, StringComparison.OrdinalIgnoreCase)
                || string.Equals(s, "ora_temporal_collapse", StringComparison.OrdinalIgnoreCase))
                return TemporalSkillKind.EternalCollapse;
            return TemporalSkillKind.None;
        }

        public static bool IsTemporalChoreographySkill(string skillId)
            => ResolveKind(skillId) != TemporalSkillKind.None;

        public static TemporalSkillsChoreographyController EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("TemporalSkillsChoreographyController");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            _instance = go.AddComponent<TemporalSkillsChoreographyController>();
            return _instance;
        }

        public static bool Trigger(
            string skillId,
            Vector3 casterPos,
            Vector3 targetPos,
            float? explicitGroundY = null,
            Transform followTarget = null)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var kind = ResolveKind(skillId);
            if (kind == TemporalSkillKind.None) return false;

            var inst = EnsureInstance();
            inst.StartOrReplace(kind, skillId.Trim(), casterPos, targetPos, explicitGroundY, followTarget);
            return true;
        }

        /// <summary>
        /// Sinergia de Estase (2× Dano da Fratura Espaço-Temporal): instancia o anel safira fatiado
        /// (fracture_b3_stasis_shatter_ring) + estrela dicróica + prismas exatamente sobre o inimigo em Slow/Stop!
        /// </summary>
        public static void PlayStasisShatterSynergy(Vector3 enemyPos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            var inst = EnsureInstance();
            inst.SpawnStasisShatter(enemyPos);
        }

        /// <summary>
        /// Dispara a Ultimate Colapso Eterno da Realidade (ete_juizo_eternidade) com raio real,
        /// Transform do herói (para acoplar as asas táquions durante 5s de Haste) e lista de inimigos afetados
        /// (correntes safira no solo + emblema de Stop sobre a cabeça + quebra 2× de Estase nas ondas!).
        /// </summary>
        public static bool TriggerEternalCollapse(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            Transform heroFollow,
            IList<CollapseAffectedEnemy> affectedEnemies)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(TemporalSkillKind.EternalCollapse, ClonePathCatalog.EteJuizoEternidade,
                casterPos, centerPos, explicitGroundY, heroFollow, radiusMeters, affectedEnemies);
            return true;
        }

        /// <summary>
        /// Ato III da Ultimate — Sinergia de Estase (2× Dano + +1.5s Stop):
        /// explode o anel safira congelado (collapse_b3_stasis_shatter) + estilhaços espelhados (collapse_b8_mirror_shards).
        /// </summary>
        public static void PlayCollapseStasisSupernova(Vector3 enemyPos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            var inst = EnsureInstance();
            inst.SpawnCollapseStasisSupernova(enemyPos);
        }

        public static void ResetAll()
        {
            if (_instance != null)
                _instance.ClearAllCasts();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnDomainReload()
        {
            if (_instance != null)
            {
                SceneManager.sceneUnloaded -= _instance.HandleSceneUnloaded;
                _instance.ClearAllCasts();
            }
            _instance = null;
            AllowEditModeForTests = false;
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
            ClearAllCasts();
        }

        private void OnDestroy()
        {
            SceneManager.sceneUnloaded -= HandleSceneUnloaded;
            ClearAllCasts();
            if (_instance == this)
                _instance = null;
        }

        private void ClearAllCasts()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                DestroyCast(_active[i]);
            _active.Clear();

            for (int i = _shatters.Count - 1; i >= 0; i--)
            {
                var sh = _shatters[i];
                if (sh != null && sh.Root != null)
                {
                    if (Application.isPlaying) Destroy(sh.Root);
                    else DestroyImmediate(sh.Root);
                }
            }
            _shatters.Clear();
        }

        private void SpawnStasisShatter(Vector3 enemyPos)
        {
            EnsureSharedAssets();
            // Limita teto leve de 8 shatters simultâneos
            while (_shatters.Count >= 8)
            {
                var old = _shatters[0];
                if (old?.Root != null) Destroy(old.Root);
                _shatters.RemoveAt(0);
            }
            Vector3 p = enemyPos + Vector3.up * 1.05f;
            var root = new GameObject("AAA_StasisShatterSynergy");
            var inst = new StasisShatterInstance
            {
                Root = root,
                Pos = p,
                Elapsed = 0f,
                Duration = 0.44f,
                Ring = CreateLayer(root.transform, "Shatter_B3_Ring", "fracture_b3_stasis_shatter_ring", additive: true, p),
                Star = CreateLayer(root.transform, "Shatter_B7_Star", "fracture_b7_dichroic_star", additive: true, p),
                Shards = CreateLayer(root.transform, "Shatter_B8_Shards", "fracture_b8_prism_shards", additive: false, p)
            };
            _shatters.Add(inst);
            UpdateStasisShatter(inst);
        }

        private void SpawnCollapseStasisSupernova(Vector3 enemyPos)
        {
            EnsureSharedAssets();
            while (_shatters.Count >= 10)
            {
                var old = _shatters[0];
                if (old?.Root != null) Destroy(old.Root);
                _shatters.RemoveAt(0);
            }
            Vector3 p = enemyPos + Vector3.up * 1.15f;
            var root = new GameObject("AAA_CollapseStasisSupernova");
            var inst = new StasisShatterInstance
            {
                Root = root,
                Pos = p,
                Elapsed = 0f,
                Duration = 0.48f,
                Ring = CreateLayer(root.transform, "CollapseShatter_B3", "collapse_b3_stasis_shatter", additive: true, p),
                Star = CreateLayer(root.transform, "CollapseShatter_B7", "collapse_b7_supernova_8pt", additive: true, p),
                Shards = CreateLayer(root.transform, "CollapseShatter_B8", "collapse_b8_mirror_shards", additive: false, p)
            };
            _shatters.Add(inst);
            UpdateStasisShatter(inst);
        }

        private void UpdateStasisShatter(StasisShatterInstance sh)
        {
            float t = sh.Elapsed;
            float u = Mathf.Clamp01(t / sh.Duration);
            Quaternion camRot = GetBillboardRotation(sh.Pos);

            // Anel congelado fatiado ao meio com micro hit-stop (24% -> 46%)
            float ringSc, ringRot, ringA;
            if (u < 0.24f)
            {
                float k = EaseOutExpo(u / 0.24f);
                ringSc = Mathf.Lerp(1.15f, 2.05f, k);
                ringRot = Mathf.Lerp(-8f, 3f, k);
                ringA = k;
            }
            else if (u < 0.46f)
            {
                float k = (u - 0.24f) / 0.22f;
                ringSc = Mathf.Lerp(2.05f, 2.15f, k);
                ringRot = Mathf.Lerp(3f, 4f, k);
                ringA = 1f;
            }
            else
            {
                float k = (u - 0.46f) / 0.54f;
                ringSc = Mathf.Lerp(2.15f, 2.55f, EaseOutQuad(k));
                ringRot = Mathf.Lerp(4f, 9f, k);
                ringA = 1f - k * k;
            }
            sh.Ring.T.position = sh.Pos;
            sh.Ring.T.rotation = camRot * Quaternion.Euler(0f, 0f, ringRot);
            sh.Ring.T.localScale = new Vector3(ringSc, ringSc, 1f);
            SetLayerColor(sh.Ring, new Color(1.25f, 1.15f, 1.32f, ringA));

            // Estrela dicróica anamórfica curta no impacto (0 -> 0.18s)
            if (t <= 0.19f)
            {
                float su = t / 0.19f;
                float bell = Mathf.Sin(su * Mathf.PI);
                float sc = Mathf.Lerp(1.0f, 2.35f, EaseOutExpo(su));
                sh.Star.T.position = sh.Pos;
                sh.Star.T.rotation = camRot * Quaternion.Euler(0f, 0f, su * 15f);
                sh.Star.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(sh.Star, new Color(1.38f, 1.25f, 1.35f, bell));
            }
            else HideLayer(sh.Star);

            // Ejeção curta de prismas refrativos
            float shardSc = Mathf.Lerp(0.95f, 2.15f, EaseOutExpo(u));
            float shardA = u < 0.15f ? (u / 0.15f) : (1f - (u - 0.15f) / 0.85f);
            sh.Shards.T.position = sh.Pos + Vector3.up * (0.28f * EaseOutQuad(u));
            sh.Shards.T.rotation = camRot * Quaternion.Euler(0f, 0f, -14f * u);
            sh.Shards.T.localScale = new Vector3(shardSc, shardSc, 1f);
            SetLayerColor(sh.Shards, new Color(1.08f, 1.05f, 1.16f, shardA * 0.94f));
        }

        private static void DestroyCast(ActiveTemporalCast c)
        {
            if (c == null) return;
            if (c.Root != null)
            {
                if (Application.isPlaying) Destroy(c.Root);
                else DestroyImmediate(c.Root);
                c.Root = null;
            }
            c.Layers.Clear();
            c.CollapseEnemies.Clear();
        }

        private void StartOrReplace(
            TemporalSkillKind kind,
            string skillId,
            Vector3 casterPos,
            Vector3 targetPos,
            float? explicitGroundY,
            Transform followTarget,
            float radiusOverride = 0f,
            IList<CollapseAffectedEnemy> collapseEnemies = null)
        {
            float now = Application.isPlaying ? Time.unscaledTime : 0f;

            // Deduplicação contra chamadas duplas no mesmo cast (KharDun + AetherMagicArtEffect)
            // mantendo re-trigger seguro para cliques repetidos (> 0.14s)!
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var existing = _active[i];
                if (existing.Kind != kind) continue;

                if (Application.isPlaying && (now - existing.TriggerUnscaledTime) < DedupeWindowSeconds)
                {
                    if (followTarget != null && existing.FollowTarget == null)
                    {
                        existing.FollowTarget = followTarget;
                        existing.LastFollowPos = followTarget.position;
                    }
                    if (kind == TemporalSkillKind.EternalCollapse)
                    {
                        if (radiusOverride > 0.5f) existing.ArenaRadius = radiusOverride;
                        if (collapseEnemies != null && collapseEnemies.Count > 0 && existing.CollapseEnemies.Count == 0)
                            AttachCollapseEnemies(existing, collapseEnemies);
                    }
                    return;
                }

                // Re-trigger safe: limpa instância anterior da mesma skill antes de disparar nova
                DestroyCast(existing);
                _active.RemoveAt(i);
            }

            EnsureSharedAssets();

            Vector3 anchor = (kind == TemporalSkillKind.HastePulse || kind == TemporalSkillKind.QuantumReversion)
                ? (followTarget != null ? followTarget.position : casterPos)
                : targetPos;

            float groundY = explicitGroundY.HasValue ? explicitGroundY.Value : anchor.y;
            if (!explicitGroundY.HasValue && VfxGroundAlign.TrySampleGround(anchor + Vector3.up * 1.4f, out Vector3 hitPt, out _))
                groundY = hitPt.y;

            float originGroundY = casterPos.y;
            if (VfxGroundAlign.TrySampleGround(casterPos + Vector3.up * 1.4f, out Vector3 originHit, out _))
                originGroundY = originHit.y;

            Vector3 flatDir = targetPos - casterPos;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0004f)
                flatDir = followTarget != null ? followTarget.forward : Vector3.forward;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0004f)
                flatDir = Vector3.forward;
            flatDir.Normalize();

            var cast = new ActiveTemporalCast
            {
                Kind = kind,
                Root = new GameObject($"AAA_TemporalVfx_{kind}"),
                CasterPos = new Vector3(casterPos.x, originGroundY, casterPos.z),
                TargetPos = new Vector3(anchor.x, groundY, anchor.z),
                OriginGroundY = originGroundY,
                GroundY = groundY,
                AttackDir = flatDir,
                AttackYaw = Mathf.Atan2(flatDir.x, flatDir.z) * Mathf.Rad2Deg,
                FollowTarget = followTarget,
                LastFollowPos = followTarget != null ? followTarget.position : anchor,
                SmoothedMoveDir = flatDir,
                Elapsed = 0f,
                TriggerUnscaledTime = now
            };

            switch (kind)
            {
                case TemporalSkillKind.ChronosBlade:
                    cast.Duration = 0.95f;
                    BuildChronosBladeLayers(cast);
                    break;
                case TemporalSkillKind.StasisDome:
                    cast.Duration = 3.20f;
                    BuildStasisDomeLayers(cast);
                    break;
                case TemporalSkillKind.HastePulse:
                    cast.Duration = 2.60f;
                    BuildHastePulseLayers(cast);
                    break;
                case TemporalSkillKind.RealityFold:
                    cast.Duration = 0.80f;
                    BuildRealityFoldLayers(cast);
                    break;
                case TemporalSkillKind.SpacetimeFracture:
                    cast.Duration = 1.15f;
                    BuildSpacetimeFractureLayers(cast);
                    break;
                case TemporalSkillKind.QuantumReversion:
                    cast.Duration = 4.36f;
                    BuildQuantumReversionLayers(cast);
                    break;
                case TemporalSkillKind.EternalCollapse:
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 7.5f;
                    cast.Duration = 8.50f; // 3.50s Stop + 5 ondas + 5.00s Haste com asas táquions no herói
                    BuildEternalCollapseLayers(cast, collapseEnemies);
                    CompactSceneVitalsAndClassBarHud.TriggerEternalCollapseHudSequence(3.5f);
                    break;
            }

            _active.Add(cast);
            UpdateCast(cast, 0f);

            // Dispara o feedback tátil-visual na HUD nativa (slot da skill + slots em recarga no Acelerar)
            CompactSceneVitalsAndClassBarHud.TriggerTemporalSlotFeedback(skillId);
        }

        private void Update()
        {
            if (_active.Count == 0 && _shatters.Count == 0) return;
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var cast = _active[i];
                cast.Elapsed += dt;
                if (cast.Elapsed >= cast.Duration)
                {
                    DestroyCast(cast);
                    _active.RemoveAt(i);
                    continue;
                }
                UpdateCast(cast, dt);
            }
            for (int i = _shatters.Count - 1; i >= 0; i--)
            {
                var sh = _shatters[i];
                sh.Elapsed += dt;
                if (sh.Elapsed >= sh.Duration)
                {
                    if (sh.Root != null) Destroy(sh.Root);
                    _shatters.RemoveAt(i);
                    continue;
                }
                UpdateStasisShatter(sh);
            }
        }

        // =========================================================================
        // 1. LÂMINA DE CRONOS (ete_lamina_cronos) — Corte Cirúrgico Dimensional
        // =========================================================================
        private void BuildChronosBladeLayers(ActiveTemporalCast c)
        {
            // Indices:
            // 0: chronos_1_reticle        (Antecipação diagonal)
            // 1: chronos_2_blade_arc      (Lâmina crescente com engrenagens — chicote)
            // 2: chronos_3_void_rift      (Fenda estrelada cósmica + micro-hold + zíper)
            // 3: chronos_7_impact_flash   (Clarão especular prismático curto)
            // 4: chronos_4_sparks         (Rajada radial de faíscas turquesa/ouro)
            // 5: chronos_5_ground_fissure (Decalque horizontal de fissura ciano-ouro)
            // 6: chronos_6_clock_ring     (Anel horológico girando sob o golpe)
            // 7: chronos_8_shards         (Estilhaços de vidro flutuando imóveis acima do solo)
            Vector3 airCenter = c.TargetPos + Vector3.up * 1.05f;
            Vector3 groundCenter = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);

            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_1_Reticle",      "chronos_1_reticle",      additive: true,  airCenter));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_2_BladeArc",     "chronos_2_blade_arc",    additive: true,  airCenter));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_3_VoidRift",     "chronos_3_void_rift",    additive: false, airCenter));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_7_ImpactFlash",  "chronos_7_impact_flash", additive: true,  airCenter));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_4_Sparks",       "chronos_4_sparks",       additive: true,  airCenter));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_5_GroundFissure","chronos_5_ground_fissure", additive: true, groundCenter + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_6_ClockRing",    "chronos_6_clock_ring",   additive: true,  groundCenter + Vector3.up * (GroundOffsetBase + 0.008f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Chronos_8_Shards",       "chronos_8_shards",       additive: false, groundCenter + Vector3.up * 0.28f));
        }

        private void UpdateChronosBlade(ActiveTemporalCast c)
        {
            float t = c.Elapsed;
            Quaternion camRot = GetBillboardRotation(c.TargetPos + Vector3.up * 1.05f);

            // --- FASE 1: Antecipação (0.00 - 0.13s) ---
            // (1) Retículo dourado diagonal surge esticado sobre o alvo
            var lReticle = c.Layers[0];
            if (t < 0.22f)
            {
                float pIn = EaseOutExpo(Mathf.Clamp01(t / 0.13f));
                float pOut = t > 0.13f ? 1f - Mathf.Clamp01((t - 0.13f) / 0.09f) : 1f;
                float sx = Mathf.Lerp(0.32f, 1.85f, pIn);
                float sy = Mathf.Lerp(0.85f, 1.45f, pIn);
                lReticle.T.position = lReticle.BasePos;
                lReticle.T.rotation = camRot * Quaternion.Euler(0f, 0f, -12f * (1f - pIn));
                lReticle.T.localScale = new Vector3(sx, sy, 1f);
                SetLayerColor(lReticle, new Color(1.15f, 1.04f, 0.85f, pOut * (0.25f + 0.75f * pIn)));
            }
            else HideLayer(lReticle);

            // --- FASE 2: Impacto + Micro-Hold (0.13 - 0.24s) + Recolhimento ---
            // (2) Lâmina crescente varre em chicote (-62° -> +12°), segura micro-hold ~60ms e fecha
            var lBlade = c.Layers[1];
            if (t >= 0.12f && t <= 0.56f)
            {
                float bt = t - 0.12f;
                float angle;
                float scale;
                float alpha;
                if (bt < 0.09f) // Chicote rápido até o impacto
                {
                    float u = EaseOutExpo(bt / 0.09f);
                    angle = Mathf.Lerp(-62f, 8f, u);
                    scale = Mathf.Lerp(1.35f, 2.25f, u);
                    alpha = Mathf.Lerp(0.2f, 1f, u);
                }
                else if (bt < 0.15f) // Micro-hold nítido (~60ms)
                {
                    float u = (bt - 0.09f) / 0.06f;
                    angle = Mathf.Lerp(8f, 12f, u);
                    scale = 2.25f;
                    alpha = 1f;
                }
                else // Shape hold & shrink limpo
                {
                    float u = Mathf.Clamp01((bt - 0.15f) / 0.29f);
                    angle = Mathf.Lerp(12f, 34f, EaseOutQuad(u));
                    scale = Mathf.Lerp(2.25f, 1.65f, u);
                    alpha = 1f - u * u;
                }
                lBlade.T.position = lBlade.BasePos;
                lBlade.T.rotation = camRot * Quaternion.Euler(0f, 0f, angle);
                lBlade.T.localScale = new Vector3(scale, scale, 1f);
                SetLayerColor(lBlade, new Color(1.1f, 1.15f, 1.18f, alpha));
            }
            else HideLayer(lBlade);

            // (3) Fenda cósmica estrelada abre no impacto, segura e fecha como zíper (scaleY -> 0) na Fase 4
            var lRift = c.Layers[2];
            if (t >= 0.14f && t <= 0.92f)
            {
                float rx = 2.15f;
                float ry;
                float alpha;
                if (t < 0.24f)
                {
                    float u = EaseOutExpo((t - 0.14f) / 0.10f);
                    ry = Mathf.Lerp(0.25f, 2.15f, u);
                    alpha = u;
                }
                else if (t < 0.62f)
                {
                    float u = (t - 0.24f) / 0.38f;
                    ry = 2.15f * (1f + 0.04f * Mathf.Sin(u * Mathf.PI));
                    alpha = 0.96f;
                }
                else
                {
                    // Fase 4: zíper dimensional fechando das pontas para o centro
                    float u = Mathf.Clamp01((t - 0.62f) / 0.30f);
                    float e = EaseInQuad(u);
                    rx = Mathf.Lerp(2.15f, 1.75f, e);
                    ry = Mathf.Lerp(2.15f, 0.04f, e);
                    alpha = 0.96f * (1f - u);
                }
                lRift.T.position = lRift.BasePos;
                lRift.T.rotation = camRot * Quaternion.Euler(0f, 0f, 0f);
                lRift.T.localScale = new Vector3(rx, ry, 1f);
                SetLayerColor(lRift, new Color(1f, 1f, 1f, alpha));
            }
            else HideLayer(lRift);

            // (7) Clarão especular curto no pico do impacto (0.13 - 0.24s)
            var lFlash = c.Layers[3];
            if (t >= 0.13f && t <= 0.25f)
            {
                float u = (t - 0.13f) / 0.12f;
                float bell = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(0.95f, 1.95f, EaseOutExpo(u));
                lFlash.T.position = lFlash.BasePos;
                lFlash.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 18f);
                lFlash.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lFlash, new Color(1.35f, 1.32f, 1.25f, bell));
            }
            else HideLayer(lFlash);

            // (4) Rajada radial de faíscas turquesa/ouro com drag forte (0.14 - 0.48s)
            var lSparks = c.Layers[4];
            if (t >= 0.14f && t <= 0.48f)
            {
                float u = (t - 0.14f) / 0.34f;
                float sc = Mathf.Lerp(0.75f, 2.55f, EaseOutExpo(u));
                float a = (1f - u) * (1f - u * 0.35f);
                lSparks.T.position = lSparks.BasePos;
                lSparks.T.rotation = camRot * Quaternion.Euler(0f, 0f, 12f * u);
                lSparks.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSparks, new Color(1.05f, 1.12f, 1.12f, a));
            }
            else HideLayer(lSparks);

            // --- FASE 3 & 4: Mudança no Chão (0.20 - 0.95s) + Resfriamento Térmico ---
            // (5) Fissura ciano-ouro no chão -> esfria de ciano vivo para ouro escuro na Fase 4
            var lFissure = c.Layers[5];
            if (t >= 0.18f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.18f) / 0.08f));
                float coolU = Mathf.Clamp01((t - 0.62f) / 0.33f);
                Color hotCyan = new Color(0.95f, 1.15f, 1.20f, 1f);
                Color cooledGold = new Color(0.85f, 0.56f, 0.18f, 1f);
                Color col = Color.Lerp(hotCyan, cooledGold, coolU);
                col.a = inU * (1f - coolU * coolU) * 0.95f;
                float sc = Mathf.Lerp(1.25f, 2.20f, inU);
                lFissure.T.position = lFissure.BasePos;
                lFissure.T.rotation = Quaternion.Euler(90f, c.AttackYaw + 45f, 0f);
                lFissure.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lFissure, col);
            }
            else HideLayer(lFissure);

            // (6) Anel horológico girando devagar sob o golpe
            var lRing = c.Layers[6];
            if (t >= 0.18f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.18f) / 0.10f));
                float outU = Mathf.Clamp01((t - 0.62f) / 0.33f);
                float sc = Mathf.Lerp(1.65f, 2.45f, inU) * Mathf.Lerp(1f, 0.88f, outU);
                lRing.T.position = lRing.BasePos;
                lRing.T.rotation = Quaternion.Euler(90f, c.AttackYaw + t * 34f, 0f);
                lRing.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lRing, new Color(1.08f, 0.96f, 0.72f, inU * (1f - outU) * 0.86f));
            }
            else HideLayer(lRing);

            // (8) Estilhaços de vidro flutuando imóveis levemente acima do solo e subindo suave ao final
            var lShards = c.Layers[7];
            if (t >= 0.22f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.22f) / 0.08f));
                float outU = Mathf.Clamp01((t - 0.64f) / 0.31f);
                float hoverY = 0.24f + 0.08f * inU + 0.22f * EaseInQuad(outU);
                float sc = Mathf.Lerp(1.45f, 1.85f, inU) * Mathf.Lerp(1f, 0.72f, outU);
                lShards.T.position = new Vector3(c.TargetPos.x, c.GroundY + hoverY, c.TargetPos.z);
                lShards.T.rotation = camRot;
                lShards.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShards, new Color(0.95f, 1.05f, 1.12f, inU * (1f - outU) * 0.92f));
            }
            else HideLayer(lShards);
        }

        // =========================================================================
        // 2. DESACELERAÇÃO / ESTASE (ete_campo_estase) — Domo Geodésico de Estase
        // =========================================================================
        private void BuildStasisDomeLayers(ActiveTemporalCast c)
        {
            // Indices:
            // 0: stasis_1_hourglass         (Ampulheta alada no núcleo — Fase 1)
            // 1: stasis_2_calipers          (4 garras mecânicas travando centrípeto — Fase 2 & destrava Fase 4)
            // 2: stasis_3_geodesic_dome     (Domo geodésico translúcido, centro suave ~0.36)
            // 3: stasis_4_evap_filaments    (Filamentos ascendentes azul-ouro — Fase 4)
            // 4: stasis_5_octagonal_sundial (Relógio de sol octogonal no piso — Fase 3)
            // 5: stasis_6_degree_ring       (Anel graduado dourado — stepped lock Fase 1 + contra-rotação Fase 3)
            // 6: stasis_7_shadow_hand       (Ponteiro de sombra girando no chão — Fase 3)
            // 7..10: 4x stasis_8_crystals   (Cristais azuis nos 4 vértices externos do octógono)
            Vector3 g = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);

            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_1_Hourglass",        "stasis_1_hourglass",         additive: false, g + Vector3.up * 1.45f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_2_Calipers",         "stasis_2_calipers",          additive: false, g + Vector3.up * 0.72f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_3_GeodesicDome",     "stasis_3_geodesic_dome",     additive: true,  g + Vector3.up * 0.92f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_4_EvapFilaments",    "stasis_4_evap_filaments",    additive: true,  g + Vector3.up * 0.65f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_5_OctagonalSundial", "stasis_5_octagonal_sundial", additive: true,  g + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_6_DegreeRing",       "stasis_6_degree_ring",       additive: true,  g + Vector3.up * (GroundOffsetBase + 0.009f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Stasis_7_ShadowHand",       "stasis_7_shadow_hand",       additive: false, g + Vector3.up * (GroundOffsetBase + 0.016f)));

            for (int i = 0; i < 4; i++)
            {
                float ang = (45f + i * 90f) * Mathf.Deg2Rad;
                Vector3 cPos = g + new Vector3(Mathf.Cos(ang) * 1.92f, 0.42f, Mathf.Sin(ang) * 1.92f);
                var cry = CreateLayer(c.Root.transform, $"Stasis_8_Crystal_{i}", "stasis_8_crystals", additive: false, cPos);
                cry.BaseYaw = 45f + i * 90f;
                c.Layers.Add(cry);
            }
        }

        private void UpdateStasisDome(ActiveTemporalCast c)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 3.20s
            float dissStart = dur - 0.42f; // 2.78s (últimos 420ms)
            float dissU = Mathf.Clamp01((t - dissStart) / 0.42f);
            Quaternion camRot = GetBillboardRotation(c.TargetPos + Vector3.up * 1.0f);

            // --- FASE 1: Antecipação (0.00 - 0.20s) ---
            // (1) Ampulheta alada compacta acima do ponto de impacto
            var lHour = c.Layers[0];
            if (t < 0.72f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.18f));
                float outU = t > 0.40f ? Mathf.Clamp01((t - 0.40f) / 0.32f) : 0f;
                float sc = Mathf.Lerp(0.55f, 1.32f, inU) * Mathf.Lerp(1f, 0.75f, outU);
                lHour.T.position = lHour.BasePos + Vector3.up * (0.35f * (1f - inU) + 0.08f * Mathf.Sin(t * 5f));
                lHour.T.rotation = camRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, 0f, inU));
                lHour.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lHour, new Color(1.05f, 1.05f, 1.08f, inU * (1f - outU) * 0.96f));
            }
            else HideLayer(lHour);

            // (6) Anel graduado dourado: gira rápido e freia em 3 solavancos discretos (stepped lock), depois contra-rotaciona lento
            var lRing = c.Layers[5];
            {
                float yaw;
                float sc;
                float alpha;
                if (t < 0.20f)
                {
                    float u = t / 0.20f;
                    // 3 solavancos discretos (steps(3)) com micro-recuo mecânico
                    float stepped = Mathf.Floor(u * 3f) / 3f;
                    float frac = (u * 3f) - Mathf.Floor(u * 3f);
                    float recoil = frac > 0.72f ? -3.2f * Mathf.Sin((frac - 0.72f) / 0.28f * Mathf.PI) : 0f;
                    yaw = stepped * 138f + Mathf.Min(frac * 1.4f, 1f) * 46f + recoil;
                    sc = Mathf.Lerp(4.45f, 3.65f, EaseOutQuad(u));
                    alpha = Mathf.Clamp01(u * 2.5f) * 0.92f;
                }
                else
                {
                    yaw = 138f - (t - 0.20f) * 11f; // contra-rotação calma em câmera lenta
                    sc = 3.65f * Mathf.Lerp(1f, 1.08f, dissU);
                    alpha = 0.88f * (1f - dissU);
                }
                lRing.T.position = lRing.BasePos;
                lRing.T.rotation = Quaternion.Euler(90f, yaw, 0f);
                lRing.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lRing, new Color(1.06f, 0.95f, 0.68f, alpha));
            }

            // --- FASE 2: Impacto / Trava (0.20 - 0.34s) ---
            // (2) 4 garras mecânicas fecham centrípeto de fora para dentro (e destravam para fora na Fase 4)
            var lCalipers = c.Layers[1];
            if (t >= 0.18f)
            {
                float clampU = EaseOutExpo(Mathf.Clamp01((t - 0.18f) / 0.14f));
                float sc;
                float alpha;
                if (t < dissStart)
                {
                    sc = Mathf.Lerp(3.35f, 2.25f, clampU);
                    // Após travar (0.34s+), reduz opacidade para não poluir o centro do domo
                    float settle = t > 0.38f ? Mathf.Clamp01((t - 0.38f) / 0.30f) : 0f;
                    alpha = Mathf.Lerp(0.95f, 0.30f, settle) * Mathf.Clamp01((t - 0.18f) / 0.06f);
                }
                else
                {
                    // Fase 4: destravam para fora
                    sc = Mathf.Lerp(2.25f, 3.15f, EaseOutQuad(dissU));
                    alpha = Mathf.Lerp(0.55f, 0f, dissU);
                }
                lCalipers.T.position = lCalipers.BasePos;
                lCalipers.T.rotation = Quaternion.Euler(90f, 0f, 0f);
                lCalipers.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lCalipers, new Color(1.05f, 0.96f, 0.76f, alpha));
            }
            else HideLayer(lCalipers);

            // (3) Domo geodésico translúcido (altura contida ~cintura/peito, centro suave ~0.35 para manter leitura)
            var lDome = c.Layers[2];
            if (t >= 0.22f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.22f) / 0.14f));
                float pulse = 0.34f + 0.05f * Mathf.Sin((t - 0.34f) * 3.2f);
                float alpha = inU * pulse * (1f - dissU);
                float sx = Mathf.Lerp(2.4f, 3.85f, inU) * Mathf.Lerp(1f, 0.94f, dissU);
                float sy = Mathf.Lerp(1.1f, 2.05f, inU) * Mathf.Lerp(1f, 1.12f, dissU);
                lDome.T.position = lDome.BasePos + Vector3.up * (0.12f * dissU);
                lDome.T.rotation = camRot;
                lDome.T.localScale = new Vector3(sx, sy, 1f);
                SetLayerColor(lDome, new Color(0.75f, 0.98f, 1.20f, alpha));
            }
            else HideLayer(lDome);

            // --- FASE 3: Chão durante duração ativa ---
            // (5) Relógio de sol octogonal rúnico ancorado no piso
            var lSundial = c.Layers[4];
            if (t >= 0.22f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.22f) / 0.16f));
                float slowPulse = 0.80f + 0.12f * Mathf.Sin(t * 1.8f);
                float sc = Mathf.Lerp(3.1f, 4.35f, inU);
                lSundial.T.position = lSundial.BasePos;
                lSundial.T.rotation = Quaternion.Euler(90f, t * 4.5f, 0f);
                lSundial.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSundial, new Color(0.72f, 0.95f, 1.18f, inU * slowPulse * (1f - dissU)));
            }
            else HideLayer(lSundial);

            // (7) Ponteiro de sombra girando no chão
            var lHand = c.Layers[6];
            if (t >= 0.28f)
            {
                float inU = EaseOutQuad(Mathf.Clamp01((t - 0.28f) / 0.14f));
                // Tique-taque desacelerado no piso
                float tickYaw = (t - 0.28f) * 32f + 4f * Mathf.Sin((t - 0.28f) * 4.5f);
                lHand.T.position = lHand.BasePos;
                lHand.T.rotation = Quaternion.Euler(90f, tickYaw, 0f);
                lHand.T.localScale = new Vector3(2.85f * inU, 2.85f * inU, 1f);
                SetLayerColor(lHand, new Color(0.92f, 0.98f, 1.12f, inU * 0.88f * (1f - dissU)));
            }
            else HideLayer(lHand);

            // (8) 4 grupos de cristais azuis apenas nos vértices externos do octógono
            for (int i = 0; i < 4; i++)
            {
                var cry = c.Layers[7 + i];
                float delay = 0.26f + i * 0.045f;
                if (t >= delay)
                {
                    float inU = EaseOutBack(Mathf.Clamp01((t - delay) / 0.18f));
                    float sc = Mathf.Lerp(0.15f, 0.92f, inU) * (1f - 0.35f * dissU);
                    cry.T.position = cry.BasePos + Vector3.down * (0.22f * (1f - Mathf.Clamp01((t - delay) / 0.18f)));
                    cry.T.rotation = camRot;
                    cry.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(cry, new Color(0.88f, 0.98f, 1.15f, Mathf.Clamp01(inU) * 0.92f * (1f - dissU)));
                }
                else HideLayer(cry);
            }

            // --- FASE 4: Dissipação (últimos 420ms) ---
            // (4) Filamentos azul-ouro evaporam subindo suavemente
            var lEvap = c.Layers[3];
            if (t >= dissStart - 0.04f)
            {
                float eu = Mathf.Clamp01((t - (dissStart - 0.04f)) / 0.46f);
                float bell = Mathf.Sin(eu * Mathf.PI);
                lEvap.T.position = lEvap.BasePos + Vector3.up * (1.15f * EaseOutQuad(eu));
                lEvap.T.rotation = camRot;
                lEvap.T.localScale = new Vector3(Mathf.Lerp(3.35f, 3.05f, eu), Mathf.Lerp(1.65f, 2.35f, eu), 1f);
                SetLayerColor(lEvap, new Color(0.88f, 1.02f, 1.18f, bell * 0.92f));
            }
            else HideLayer(lEvap);
        }

        // =========================================================================
        // 3. ACELERAÇÃO (ete_pulso_aceleracao) — Pulso Giroscópico de Táquions
        // =========================================================================
        private void BuildHastePulseLayers(ActiveTemporalCast c)
        {
            // Indices:
            // 0: haste_5_astrolabe      (Bússola Anunnaki dourado/menta rente ao chão nos pés do herói)
            // 1: haste_1_clock_hands    (Ponteiros acelerados 720° na antecipação)
            // 2: haste_7_solar_burst    (Estouro especular dourado no impacto)
            // 3: haste_2_double_wave    (Onda dupla fina colada ao piso expandindo 0.4 -> 1.35)
            // 4: haste_3_helix_ribbons  (Fitas helicoidais dourado-menta até joelho/cintura)
            // 5..7: 3x haste_6_chevrons (3 chevrons escalonados deslizando no piso na direção do avanço!)
            // 8: haste_4_rising_sparks  (Fagulhas douradas ascendentes na dissipação)
            Vector3 g = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);

            c.Layers.Add(CreateLayer(c.Root.transform, "Haste_5_Astrolabe",     "haste_5_astrolabe",     additive: true, g + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Haste_1_ClockHands",    "haste_1_clock_hands",   additive: true, g + Vector3.up * 0.55f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Haste_7_SolarBurst",    "haste_7_solar_burst",   additive: true, g + Vector3.up * 0.42f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Haste_2_DoubleWave",    "haste_2_double_wave",   additive: true, g + Vector3.up * (GroundOffsetBase + 0.009f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Haste_3_HelixRibbons",  "haste_3_helix_ribbons", additive: true, g + Vector3.up * 0.62f));
            for (int i = 0; i < 3; i++)
            {
                var ch = CreateLayer(c.Root.transform, $"Haste_6_Chevron_{i}", "haste_6_chevrons", additive: true, g + Vector3.up * (GroundOffsetBase + 0.014f));
                ch.ExtraFloat = i * 0.09f; // 0ms, 90ms, 180ms de fase escalonada
                c.Layers.Add(ch);
            }
            c.Layers.Add(CreateLayer(c.Root.transform, "Haste_4_RisingSparks",  "haste_4_rising_sparks", additive: true, g + Vector3.up * 0.45f));
        }

        private void UpdateHastePulse(ActiveTemporalCast c, float dt)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 2.60s
            float dissStart = dur - 0.35f; // 2.25s (últimos 350ms)
            float dissU = Mathf.Clamp01((t - dissStart) / 0.35f);

            // Acompanha os pés do herói e calcula direção real de movimento para os chevrons!
            Vector3 heroPos = c.FollowTarget != null ? c.FollowTarget.position : c.TargetPos;
            float groundY = c.GroundY;
            if (c.FollowTarget != null)
            {
                Vector3 delta = heroPos - c.LastFollowPos;
                delta.y = 0f;
                if (delta.sqrMagnitude > 0.0001f)
                {
                    Vector3 moveDir = delta.normalized;
                    c.SmoothedMoveDir = Vector3.Slerp(c.SmoothedMoveDir, moveDir, Mathf.Clamp01(dt * 14f));
                    c.SmoothedMoveDir.y = 0f;
                    if (c.SmoothedMoveDir.sqrMagnitude > 0.0001f) c.SmoothedMoveDir.Normalize();
                }
                else
                {
                    Vector3 fwd = c.FollowTarget.forward;
                    fwd.y = 0f;
                    if (fwd.sqrMagnitude > 0.0001f)
                        c.SmoothedMoveDir = Vector3.Slerp(c.SmoothedMoveDir, fwd.normalized, Mathf.Clamp01(dt * 6f));
                }
                c.LastFollowPos = heroPos;
                groundY = heroPos.y;
                if (VfxGroundAlign.TrySampleGround(heroPos + Vector3.up * 1.1f, out Vector3 hitPt, out _))
                    groundY = hitPt.y;
            }

            Vector3 feet = new Vector3(heroPos.x, groundY, heroPos.z);
            float moveYaw = Mathf.Atan2(c.SmoothedMoveDir.x, c.SmoothedMoveDir.z) * Mathf.Rad2Deg;
            Quaternion camRot = GetBillboardRotation(feet + Vector3.up * 0.65f);

            // --- FASE 1, 3 & 4: (5) Bússola / Astrolábio Anunnaki dourado-menta nos pés ---
            var lAstro = c.Layers[0];
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.14f));
                float sc = Mathf.Lerp(1.65f, 2.55f, inU);
                float yaw = t * 58f;
                float alpha = inU * 0.90f;
                if (t >= dissStart)
                {
                    // Fase 4: recolhimento espiral rápido
                    float e = EaseInQuad(dissU);
                    sc = Mathf.Lerp(2.55f, 0.72f, e);
                    yaw += e * 320f;
                    alpha = 0.90f * (1f - dissU);
                }
                lAstro.T.position = feet + Vector3.up * GroundOffsetBase;
                lAstro.T.rotation = Quaternion.Euler(90f, yaw, 0f);
                lAstro.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lAstro, new Color(1.10f, 1.06f, 0.84f, alpha));
            }

            // --- FASE 1: (1) Ponteiros acelerados girando 720° para frente (0.00 - 0.34s) ---
            var lHands = c.Layers[1];
            if (t <= 0.36f)
            {
                float u = t / 0.36f;
                float spin = EaseOutBack(Mathf.Clamp01(u)) * 720f;
                float sc = Mathf.Lerp(1.25f, 2.10f, u);
                float a = u < 0.28f ? (u / 0.28f) : 1f - ((u - 0.28f) / 0.72f);
                lHands.T.position = feet + Vector3.up * 0.45f;
                lHands.T.rotation = Quaternion.Euler(90f, spin, 0f);
                lHands.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lHands, new Color(1.18f, 1.08f, 0.80f, a));
            }
            else HideLayer(lHands);

            // --- FASE 2: Impacto / Ignição (0.14 - 0.28s) ---
            // (7) Estouro especular solar ao bater 12h
            var lBurst = c.Layers[2];
            if (t >= 0.12f && t <= 0.30f)
            {
                float u = (t - 0.12f) / 0.18f;
                float bell = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(0.85f, 2.25f, EaseOutExpo(u));
                lBurst.T.position = feet + Vector3.up * 0.48f;
                lBurst.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 24f);
                lBurst.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lBurst, new Color(1.30f, 1.20f, 0.88f, bell));
            }
            else HideLayer(lBurst);

            // (2) Onda dupla fina rente ao solo expandindo 0.4 -> 1.35
            var lWave = c.Layers[3];
            if (t >= 0.14f && t <= 0.42f)
            {
                float u = (t - 0.14f) / 0.28f;
                float sc = Mathf.Lerp(1.05f, 3.65f, EaseOutExpo(u));
                float a = (1f - u) * (1f - u * 0.25f);
                lWave.T.position = feet + Vector3.up * (GroundOffsetBase + 0.009f);
                lWave.T.rotation = Quaternion.Euler(90f, u * 35f, 0f);
                lWave.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lWave, new Color(1.22f, 1.15f, 0.88f, a));
            }
            else HideLayer(lWave);

            // (3) Fitas helicoidais dourado-menta subindo apenas até joelho/cintura (sem cobrir rosto!)
            var lHelix = c.Layers[4];
            if (t >= 0.14f && t <= 0.82f)
            {
                float u = (t - 0.14f) / 0.68f;
                float a = u < 0.20f ? (u / 0.20f) : 1f - ((u - 0.20f) / 0.80f);
                float yPos = Mathf.Lerp(0.32f, 0.88f, EaseOutQuad(u)); // altura contida (joelho -> cintura)
                lHelix.T.position = feet + Vector3.up * yPos;
                lHelix.T.rotation = camRot * Quaternion.Euler(0f, 0f, Mathf.Sin(u * Mathf.PI * 2f) * 8f);
                lHelix.T.localScale = new Vector3(1.18f, 1.12f, 1f);
                SetLayerColor(lHelix, new Color(1.02f, 1.14f, 1.05f, a * 0.88f));
            }
            else HideLayer(lHelix);

            // --- FASE 3: (6) 3 Chevrons verde-menta/ouro deslizando no piso na direção do avanço ---
            // Sprite dos chevrons aponta para +X na textura, então rotacionamos +90° em torno de Y para alinhar com +Z (forward)
            for (int i = 0; i < 3; i++)
            {
                var lChev = c.Layers[5 + i];
                if (t >= 0.22f && t < dissStart + 0.10f)
                {
                    float cycle = ((t - 0.22f + lChev.ExtraFloat) % 0.54f) / 0.54f; // esteira contínua escalonada (0ms, 90ms, 180ms)
                    float dist = Mathf.Lerp(-0.35f, 1.45f, EaseOutQuad(cycle));
                    float env = Mathf.Sin(cycle * Mathf.PI);
                    float fadeOut = t >= dissStart ? 1f - Mathf.Clamp01((t - dissStart) / 0.10f) : 1f;
                    Vector3 pos = feet + c.SmoothedMoveDir * dist + Vector3.up * (GroundOffsetBase + 0.014f + i * 0.002f);
                    lChev.T.position = pos;
                    lChev.T.rotation = Quaternion.Euler(90f, moveYaw - 90f, 0f);
                    float sc = Mathf.Lerp(0.85f, 1.25f, cycle);
                    lChev.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(lChev, new Color(0.95f, 1.18f, 1.05f, env * 0.85f * fadeOut));
                }
                else HideLayer(lChev);
            }

            // --- FASE 4: (4) Fagulhas douradas ascendentes nos últimos 350ms ---
            var lSparks = c.Layers[8];
            if (t >= dissStart - 0.12f)
            {
                float su = Mathf.Clamp01((t - (dissStart - 0.12f)) / 0.47f);
                float bell = Mathf.Sin(su * Mathf.PI);
                lSparks.T.position = feet + Vector3.up * Mathf.Lerp(0.32f, 1.38f, EaseOutQuad(su));
                lSparks.T.rotation = camRot;
                lSparks.T.localScale = new Vector3(1.55f, 1.75f, 1f);
                SetLayerColor(lSparks, new Color(1.18f, 1.06f, 0.72f, bell * 0.92f));
            }
            else HideLayer(lSparks);
        }

        // =========================================================================
        // 4. DOBRA DA REALIDADE (ete_dobra_realidade) — Ponto A Origem + Costura + Ponto B Costas
        // =========================================================================
        private void BuildRealityFoldLayers(ActiveTemporalCast c)
        {
            // Ponto A — Origem (onde o herói estava antes do teleporte):
            // 0: fold_a1_echo_clone        (Clone facetado na origem 0-110ms)
            // 1: fold_a5_tesseract_sigil   (Sigilo Tesseract no chão da origem)
            // 2: fold_a2_echo_overload     (Sobrecarga do losango no peito 110-240ms)
            // 3: fold_a3_mirror_shatter    (Explosão seca de fragmentos espelhados 240-480ms)
            // 4: fold_a6_octagonal_wave    (Onda octogonal rente ao chão 240-480ms)
            // 5: fold_a4_diamond_dust      (Poeira de diamantes subindo 420-780ms)
            //
            // Travessia — Costura Espacial (90-200ms):
            // 6: fold_a7_warp_seam         (Fio horizontal esticado ligando Origem -> Chegada)
            // 7: fold_b8_warp_streaks      (Feixes paralelos de velocidade na direção do salto)
            //
            // Ponto B — Chegada / Costas do Alvo:
            // 8:  fold_b1_vertical_rift    (Fenda vertical em origami 95-180ms)
            // 9:  fold_b5_flank_reticle    (Retículo semicircular de flanqueamento no chão atrás do alvo)
            // 10: fold_b2_backstab_x       (Golpe cruzado letal em X + micro-hold 50ms)
            // 11: fold_b3_star_flash       (Clarão estelar anamórfico no micro-hold)
            // 12: fold_b6_ground_x_fissure (Fissura laser em X gravada no chão)
            // 13: fold_b7_prism_shards     (Prismas triangulares refrativos no impacto)
            // 14: fold_b4_rift_close       (Fechamento vertical rápido da fenda 340-780ms)
            Vector3 gA = new Vector3(c.CasterPos.x, c.OriginGroundY, c.CasterPos.z);
            Vector3 gB = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);
            Vector3 midAir = (gA + gB) * 0.5f + Vector3.up * 0.95f;

            // Ponto A
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A1_EchoClone",       "fold_a1_echo_clone",       additive: false, gA + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A5_TesseractSigil",  "fold_a5_tesseract_sigil",  additive: true,  gA + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A2_EchoOverload",    "fold_a2_echo_overload",    additive: false, gA + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A3_MirrorShatter",   "fold_a3_mirror_shatter",   additive: true,  gA + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A6_OctagonalWave",   "fold_a6_octagonal_wave",   additive: true,  gA + Vector3.up * (GroundOffsetBase + 0.009f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A4_DiamondDust",     "fold_a4_diamond_dust",     additive: true,  gA + Vector3.up * 0.85f));
            // Travessia
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_A7_WarpSeam",        "fold_a7_warp_seam",        additive: true,  midAir));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B8_WarpStreaks",     "fold_b8_warp_streaks",     additive: true,  midAir));
            // Ponto B
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B1_VerticalRift",    "fold_b1_vertical_rift",    additive: false, gB + Vector3.up * 1.08f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B5_FlankReticle",    "fold_b5_flank_reticle",    additive: true,  gB + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B2_BackstabX",       "fold_b2_backstab_x",       additive: true,  gB + Vector3.up * 1.08f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B3_StarFlash",       "fold_b3_star_flash",       additive: true,  gB + Vector3.up * 1.08f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B6_GroundXFissure",  "fold_b6_ground_x_fissure", additive: true,  gB + Vector3.up * (GroundOffsetBase + 0.009f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B7_PrismShards",     "fold_b7_prism_shards",     additive: false, gB + Vector3.up * 0.85f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fold_B4_RiftClose",       "fold_b4_rift_close",       additive: false, gB + Vector3.up * 1.08f));
        }

        private void UpdateRealityFold(ActiveTemporalCast c)
        {
            float t = c.Elapsed;
            Vector3 gA = new Vector3(c.CasterPos.x, c.OriginGroundY, c.CasterPos.z);
            Vector3 gB = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);
            Quaternion camRotA = GetBillboardRotation(gA + Vector3.up * 1.05f);
            Quaternion camRotB = GetBillboardRotation(gB + Vector3.up * 1.08f);

            // ==================== PONTO A — ORIGEM ====================
            // (A1) Clone holográfico facetado (0 - 125ms)
            var lClone = c.Layers[0];
            if (t < 0.135f)
            {
                float u = Mathf.Clamp01(t / 0.11f);
                float fadeOut = t > 0.105f ? 1f - Mathf.Clamp01((t - 0.105f) / 0.03f) : 1f;
                float sc = Mathf.Lerp(1.85f, 1.72f, u);
                lClone.T.position = lClone.BasePos;
                lClone.T.rotation = camRotA;
                lClone.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lClone, new Color(1.05f, 0.98f, 1.15f, 0.94f * fadeOut));
            }
            else HideLayer(lClone);

            // (A5) Sigilo Tesseract no chão da origem (0 - 520ms)
            var lSigil = c.Layers[1];
            if (t < 0.54f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.09f));
                float outU = t > 0.32f ? Mathf.Clamp01((t - 0.32f) / 0.22f) : 0f;
                float sc = Mathf.Lerp(1.55f, 2.55f, inU) * Mathf.Lerp(1f, 0.85f, outU);
                lSigil.T.position = lSigil.BasePos;
                lSigil.T.rotation = Quaternion.Euler(90f, t * 38f, 0f);
                lSigil.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSigil, new Color(1.08f, 0.92f, 1.20f, inU * (1f - outU) * 0.92f));
            }
            else HideLayer(lSigil);

            // (A2) Sobrecarga implosiva no peito do eco (110 - 245ms)
            var lOver = c.Layers[2];
            if (t >= 0.105f && t <= 0.255f)
            {
                float u = Mathf.Clamp01((t - 0.105f) / 0.135f);
                float sc = Mathf.Lerp(1.76f, 1.54f, EaseInQuad(u)); // contração antes de detonar
                float bright = Mathf.Lerp(1.1f, 1.65f, u);
                float fadeOut = t > 0.235f ? 1f - Mathf.Clamp01((t - 0.235f) / 0.02f) : 1f;
                lOver.T.position = lOver.BasePos;
                lOver.T.rotation = camRotA;
                lOver.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lOver, new Color(bright, bright * 0.94f, bright * 1.12f, fadeOut));
            }
            else HideLayer(lOver);

            // (A3) Detonação seca em fragmentos espelhados (240 - 480ms)
            var lShatter = c.Layers[3];
            if (t >= 0.235f && t <= 0.49f)
            {
                float u = Mathf.Clamp01((t - 0.235f) / 0.245f);
                float sc = Mathf.Lerp(0.95f, 2.75f, EaseOutExpo(u));
                float a = u < 0.15f ? (u / 0.15f) : (1f - ((u - 0.15f) / 0.85f));
                lShatter.T.position = lShatter.BasePos;
                lShatter.T.rotation = camRotA * Quaternion.Euler(0f, 0f, u * 16f);
                lShatter.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShatter, new Color(1.15f, 1.05f, 1.28f, a));
            }
            else HideLayer(lShatter);

            // (A6) Onda octogonal rente ao chão (240 - 490ms, 0.4 -> 1.35)
            var lOct = c.Layers[4];
            if (t >= 0.24f && t <= 0.50f)
            {
                float u = Mathf.Clamp01((t - 0.24f) / 0.26f);
                float sc = Mathf.Lerp(1.12f, 3.78f, EaseOutExpo(u));
                float a = (1f - u) * (1f - u * 0.3f);
                lOct.T.position = lOct.BasePos;
                lOct.T.rotation = Quaternion.Euler(90f, c.AttackYaw + u * 22f, 0f);
                lOct.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lOct, new Color(1.12f, 0.96f, 1.25f, a));
            }
            else HideLayer(lOct);

            // (A4) Poeira fina de diamantes subindo devagar (400 - 780ms)
            var lDust = c.Layers[5];
            if (t >= 0.40f && t <= 0.78f)
            {
                float u = Mathf.Clamp01((t - 0.40f) / 0.38f);
                float bell = Mathf.Sin(u * Mathf.PI);
                lDust.T.position = gA + Vector3.up * Mathf.Lerp(0.65f, 1.65f, EaseOutQuad(u));
                lDust.T.rotation = camRotA;
                lDust.T.localScale = new Vector3(2.15f, 2.15f, 1f);
                SetLayerColor(lDust, new Color(1.08f, 1.02f, 1.18f, bell * 0.92f));
            }
            else HideLayer(lDust);

            // ==================== TRAVESSIA — COSTURA ESPACIAL (90 - 210ms) ====================
            Vector3 span = (gB - gA);
            span.y = 0f;
            float dist = Mathf.Clamp(span.magnitude, 1.2f, 9.5f);
            Vector3 mid = (gA + gB) * 0.5f + Vector3.up * 0.95f;

            // (A7) Costura horizontal esticada ligando Origem -> Chegada (scaleX 0.15 -> 1.0, depois scaleY -> 0.05)
            var lSeam = c.Layers[6];
            if (t >= 0.085f && t <= 0.215f)
            {
                float u = Mathf.Clamp01((t - 0.085f) / 0.125f);
                float sx = Mathf.Lerp(0.15f, 1.0f, EaseOutExpo(Mathf.Min(u * 2.1f, 1f))) * dist;
                float sy = u < 0.45f ? Mathf.Lerp(1.35f, 0.85f, u / 0.45f) : Mathf.Lerp(0.85f, 0.05f, (u - 0.45f) / 0.55f);
                float a = u < 0.45f ? Mathf.Lerp(0.35f, 1.0f, u / 0.45f) : 1f - ((u - 0.45f) / 0.55f);
                lSeam.T.position = mid;
                // Textura do fio é horizontal (+X): gira para alinhar +X ao longo do vetor Origem -> Chegada
                lSeam.T.rotation = Quaternion.Euler(90f, c.AttackYaw - 90f, 0f);
                lSeam.T.localScale = new Vector3(sx, sy, 1f);
                SetLayerColor(lSeam, new Color(1.28f, 1.12f, 1.32f, a));
            }
            else HideLayer(lSeam);

            // (B8) Feixes paralelos de velocidade orientados na direção do salto (90 - 220ms)
            var lStreaks = c.Layers[7];
            if (t >= 0.09f && t <= 0.23f)
            {
                float u = Mathf.Clamp01((t - 0.09f) / 0.14f);
                float a = Mathf.Sin(u * Mathf.PI);
                Vector3 pos = Vector3.Lerp(gA, gB, Mathf.Lerp(0.25f, 0.85f, EaseOutExpo(u))) + Vector3.up * 0.98f;
                lStreaks.T.position = pos;
                lStreaks.T.rotation = Quaternion.Euler(90f, c.AttackYaw - 90f, 0f);
                lStreaks.T.localScale = new Vector3(Mathf.Min(dist * 0.85f, 3.2f), 1.45f, 1f);
                SetLayerColor(lStreaks, new Color(1.20f, 1.06f, 1.30f, a * 0.92f));
            }
            else HideLayer(lStreaks);

            // ==================== PONTO B — CHEGADA / COSTAS DO ALVO ====================
            // (B1) Rasgo vertical em losango com interior estrelado (95 - 240ms)
            var lRift = c.Layers[8];
            if (t >= 0.095f && t <= 0.35f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.095f) / 0.085f));
                float outU = t > 0.28f ? Mathf.Clamp01((t - 0.28f) / 0.07f) : 0f;
                float sx = Mathf.Lerp(0.35f, 1.75f, inU) * Mathf.Lerp(1f, 0.65f, outU);
                float sy = Mathf.Lerp(1.15f, 2.25f, inU);
                lRift.T.position = lRift.BasePos;
                lRift.T.rotation = camRotB;
                lRift.T.localScale = new Vector3(sx, sy, 1f);
                SetLayerColor(lRift, new Color(1.06f, 0.98f, 1.16f, inU * (1f - outU) * 0.96f));
            }
            else HideLayer(lRift);

            // (B5) Retículo semicircular dourado de flanqueamento atrás dos calcanhares do alvo (95 - 520ms)
            var lFlank = c.Layers[9];
            if (t >= 0.095f && t <= 0.56f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.095f) / 0.085f));
                float outU = t > 0.34f ? Mathf.Clamp01((t - 0.34f) / 0.22f) : 0f;
                float sc = Mathf.Lerp(1.55f, 2.35f, inU);
                lFlank.T.position = lFlank.BasePos;
                lFlank.T.rotation = Quaternion.Euler(90f, c.AttackYaw, 0f);
                lFlank.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lFlank, new Color(1.15f, 1.00f, 0.72f, inU * (1f - outU) * 0.90f));
            }
            else HideLayer(lFlank);

            // (B2) Golpe cruzado letal em X nas costas com micro-hold de 50ms (150 - 350ms)
            var lBackX = c.Layers[10];
            if (t >= 0.15f && t <= 0.36f)
            {
                float bt = t - 0.15f;
                float sx, sy, a;
                if (bt < 0.045f) // Impacto instantâneo
                {
                    float u = EaseOutExpo(bt / 0.045f);
                    sx = Mathf.Lerp(0.65f, 2.35f, u);
                    sy = Mathf.Lerp(2.15f, 2.35f, u);
                    a = u;
                }
                else if (bt < 0.095f) // Micro-hold nítido de 50ms
                {
                    sx = 2.35f;
                    sy = 2.35f;
                    a = 1f;
                }
                else // Recolhimento vertical seco
                {
                    float u = Mathf.Clamp01((bt - 0.095f) / 0.115f);
                    sx = Mathf.Lerp(2.35f, 1.95f, u);
                    sy = Mathf.Lerp(2.35f, 0.35f, EaseInQuad(u));
                    a = 1f - u;
                }
                lBackX.T.position = lBackX.BasePos;
                lBackX.T.rotation = camRotB;
                lBackX.T.localScale = new Vector3(sx, sy, 1f);
                SetLayerColor(lBackX, new Color(1.22f, 1.12f, 1.28f, a));
            }
            else HideLayer(lBackX);

            // (B3) Clarão estelar anamórfico no micro-hold do impacto (150 - 255ms)
            var lStar = c.Layers[11];
            if (t >= 0.15f && t <= 0.26f)
            {
                float u = Mathf.Clamp01((t - 0.15f) / 0.11f);
                float bell = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(1.15f, 2.45f, EaseOutExpo(u));
                lStar.T.position = lStar.BasePos;
                lStar.T.rotation = camRotB * Quaternion.Euler(0f, 0f, u * 14f);
                lStar.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lStar, new Color(1.38f, 1.28f, 1.15f, bell));
            }
            else HideLayer(lStar);

            // (B6) Fissura luminosa vazada em X gravada no chão sob o impacto (160 - 780ms com resfriamento térmico)
            var lGroundX = c.Layers[12];
            if (t >= 0.16f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.16f) / 0.07f));
                float coolU = Mathf.Clamp01((t - 0.36f) / 0.42f);
                Color hotAmethyst = new Color(1.18f, 0.96f, 1.32f, 1f);
                Color cooledGold = new Color(0.88f, 0.60f, 0.24f, 1f);
                Color col = Color.Lerp(hotAmethyst, cooledGold, coolU);
                col.a = inU * (1f - coolU * coolU) * 0.95f;
                float sc = Mathf.Lerp(1.35f, 2.35f, inU);
                lGroundX.T.position = lGroundX.BasePos;
                lGroundX.T.rotation = Quaternion.Euler(90f, c.AttackYaw, 0f);
                lGroundX.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lGroundX, col);
            }
            else HideLayer(lGroundX);

            // (B7) Prismas triangulares refrativos emitidos no impacto (165 - 460ms)
            var lPrisms = c.Layers[13];
            if (t >= 0.165f && t <= 0.47f)
            {
                float u = Mathf.Clamp01((t - 0.165f) / 0.305f);
                float sc = Mathf.Lerp(0.95f, 2.05f, EaseOutExpo(u));
                float a = u < 0.18f ? (u / 0.18f) : (1f - ((u - 0.18f) / 0.82f));
                lPrisms.T.position = gB + Vector3.up * Mathf.Lerp(0.82f, 1.18f, EaseOutQuad(u));
                lPrisms.T.rotation = camRotB * Quaternion.Euler(0f, 0f, -18f * u);
                lPrisms.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lPrisms, new Color(1.06f, 1.04f, 1.15f, a * 0.94f));
            }
            else HideLayer(lPrisms);

            // (B4) Fechamento vertical rápido da fenda (330 - 760ms, scaleY -> 0.10)
            var lClose = c.Layers[14];
            if (t >= 0.33f && t <= 0.76f)
            {
                float u = Mathf.Clamp01((t - 0.33f) / 0.43f);
                float sx = Mathf.Lerp(1.35f, 0.28f, EaseInQuad(u));
                float sy = Mathf.Lerp(1.85f, 0.10f, EaseInQuad(u));
                float a = (u < 0.12f ? (u / 0.12f) : (1f - (u - 0.12f) / 0.88f)) * 0.94f;
                lClose.T.position = lClose.BasePos;
                lClose.T.rotation = camRotB;
                lClose.T.localScale = new Vector3(sx, sy, 1f);
                SetLayerColor(lClose, new Color(1.08f, 0.96f, 1.18f, a));
            }
            else HideLayer(lClose);
        }

        // =========================================================================
        // 5. FRATURA ESPAÇO-TEMPORAL (ete_fratura_espaco) — Corredor Linear + Eco 0.65s
        // =========================================================================
        private void BuildSpacetimeFractureLayers(ActiveTemporalCast c)
        {
            // Indices:
            // 0:  fracture_a1_collimator         (Diapasão Anunnaki 1:1 na frente do conjurador)
            // 1:  fracture_a7_recoil_v_wave      (Onda V de recuo nos pés do conjurador)
            // 2:  fracture_a2_primary_beam       (Feixe linear branco-ouro/ciano 0-180ms)
            // 3:  fracture_a3_star_rift          (Fenda estrelada horizontal atrás do raio)
            // 4:  fracture_a5_horological_rail   (Carril horológico ciano no solo)
            // 5:  fracture_a6_electric_scar      (Cicatriz elétrica linear no solo)
            // 6:  fracture_a4_harmonic_filament  (Filamento harmônico vibrando 180-650ms)
            // 7:  fracture_b5_magenta_rail       (Trilho magenta-ouro substituindo o ciano)
            // 8:  fracture_b6_countdown_runes    (4 runas losangulares em steps(4) ao longo de 650ms!)
            // 9:  fracture_b1_chromatic_echo     (Eco cromático magenta-ciano colapsando aos 650ms)
            // 10: fracture_b2_prism_spikes (A)   (Crista prismática 1/2 ao longo do corredor)
            // 11: fracture_b2_prism_spikes (B)   (Crista prismática 2/2 ao longo do corredor)
            // 12: fracture_b7_dichroic_star      (Estrela dicróica anamórfica no eco)
            // 13: fracture_b8_prism_shards       (Estilhaços prismáticos no eco)
            // 14: fracture_b4_diamond_evap       (Evaporação vertical fina 880-1150ms)
            Vector3 gStart = new Vector3(c.CasterPos.x, c.OriginGroundY, c.CasterPos.z);
            float dist = Vector3.Distance(new Vector3(c.CasterPos.x, 0f, c.CasterPos.z), new Vector3(c.TargetPos.x, 0f, c.TargetPos.z));
            float len = dist > 1.2f ? Mathf.Clamp(dist, 3.6f, 11.5f) : 7.0f;
            Vector3 gMid = gStart + c.AttackDir * (0.65f + len * 0.5f);

            var lCol = CreateLayer(c.Root.transform, "Fracture_A1_Collimator", "fracture_a1_collimator", additive: true, gStart + c.AttackDir * 0.62f + Vector3.up * 1.05f);
            lCol.ExtraFloat = len; // guarda o comprimento real do corredor em metros!
            c.Layers.Add(lCol);
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_A7_RecoilV",      "fracture_a7_recoil_v_wave",     additive: true,  gStart + Vector3.up * (GroundOffsetBase + 0.008f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_A2_PrimaryBeam",  "fracture_a2_primary_beam",      additive: true,  gMid + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_A3_StarRift",     "fracture_a3_star_rift",         additive: false, gMid + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_A5_HoroRail",     "fracture_a5_horological_rail",  additive: true,  gMid + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_A6_ElectricScar", "fracture_a6_electric_scar",     additive: true,  gMid + Vector3.up * (GroundOffsetBase + 0.006f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_A4_Filament",     "fracture_a4_harmonic_filament", additive: true,  gMid + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B5_MagentaRail",  "fracture_b5_magenta_rail",      additive: true,  gMid + Vector3.up * (GroundOffsetBase + 0.003f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B6_Countdown",    "fracture_b6_countdown_runes",   additive: true,  gMid + Vector3.up * (GroundOffsetBase + 0.014f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B1_ChromaticEcho","fracture_b1_chromatic_echo",    additive: true,  gMid + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B2_SpikesA",      "fracture_b2_prism_spikes",      additive: true,  gStart + c.AttackDir * (0.65f + len * 0.34f) + Vector3.up * 0.72f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B2_SpikesB",      "fracture_b2_prism_spikes",      additive: true,  gStart + c.AttackDir * (0.65f + len * 0.74f) + Vector3.up * 0.72f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B7_DichroicStar", "fracture_b7_dichroic_star",     additive: true,  gMid + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B8_PrismShards",  "fracture_b8_prism_shards",      additive: false, gMid + Vector3.up * 0.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Fracture_B4_DiamondEvap",  "fracture_b4_diamond_evap",      additive: true,  gMid + Vector3.up * 0.95f));
        }

        private void UpdateSpacetimeFracture(ActiveTemporalCast c)
        {
            float t = c.Elapsed;
            Vector3 gStart = new Vector3(c.CasterPos.x, c.OriginGroundY, c.CasterPos.z);
            float len = c.Layers[0].ExtraFloat;
            Vector3 beamStart = gStart + c.AttackDir * 0.65f;
            Quaternion groundAlign = Quaternion.Euler(90f, c.AttackYaw - 90f, 0f);
            Quaternion camMid = GetBillboardRotation(beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * 1.05f);

            // --- FASE 1: Disparo Primário (0 - 180ms) ---
            // (A1) Colimador Anunnaki em escala 1:1 (NUNCA deformado!)
            var lCol = c.Layers[0];
            if (t <= 0.34f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.06f));
                float outU = t > 0.18f ? Mathf.Clamp01((t - 0.18f) / 0.16f) : 0f;
                float sc = Mathf.Lerp(1.18f, 1.48f, inU) * Mathf.Lerp(1f, 0.85f, outU);
                lCol.T.position = gStart + c.AttackDir * (0.62f - 0.12f * inU) + Vector3.up * 1.05f;
                lCol.T.rotation = groundAlign;
                lCol.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lCol, new Color(1.18f, 1.12f, 1.02f, inU * (1f - outU)));
            }
            else HideLayer(lCol);

            // (A7) Onda V de recuo nos pés do conjurador
            var lRecoil = c.Layers[1];
            if (t <= 0.28f)
            {
                float u = t / 0.28f;
                float sc = Mathf.Lerp(1.05f, 2.35f, EaseOutExpo(u));
                lRecoil.T.position = gStart + c.AttackDir * Mathf.Lerp(0.15f, -0.35f, u) + Vector3.up * (GroundOffsetBase + 0.008f);
                lRecoil.T.rotation = groundAlign;
                lRecoil.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lRecoil, new Color(1.12f, 1.08f, 0.92f, (1f - u) * 0.92f));
            }
            else HideLayer(lRecoil);

            // (A2) Feixe primário esticando de 0.08 -> 1.0 ao longo do corredor com micro-hold nítido
            var lBeam = c.Layers[2];
            if (t <= 0.24f)
            {
                float sxFrac, sy, a;
                if (t < 0.055f)
                {
                    float u = EaseOutExpo(t / 0.055f);
                    sxFrac = Mathf.Lerp(0.08f, 1.0f, u);
                    sy = Mathf.Lerp(0.65f, 1.65f, u);
                    a = u;
                }
                else if (t < 0.12f) // Micro-hold nítido
                {
                    sxFrac = 1.0f;
                    sy = 1.48f;
                    a = 1f;
                }
                else // Afina para dar lugar ao filamento harmônico
                {
                    float u = (t - 0.12f) / 0.12f;
                    sxFrac = 1.02f;
                    sy = Mathf.Lerp(1.48f, 0.12f, EaseInQuad(u));
                    a = 1f - u;
                }
                float curLen = len * sxFrac;
                lBeam.T.position = beamStart + c.AttackDir * (curLen * 0.5f) + Vector3.up * 1.05f;
                lBeam.T.rotation = groundAlign;
                lBeam.T.localScale = new Vector3(curLen, sy, 1f);
                SetLayerColor(lBeam, new Color(1.28f, 1.24f, 1.15f, a));
            }
            else HideLayer(lBeam);

            // (A3) Fenda estrelada horizontal revelada atrás do raio (0.04 - 0.72s)
            var lRift = c.Layers[3];
            if (t >= 0.04f && t <= 0.76f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.04f) / 0.09f));
                float outU = t > 0.65f ? Mathf.Clamp01((t - 0.65f) / 0.11f) : 0f;
                lRift.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * 1.05f;
                lRift.T.rotation = groundAlign;
                lRift.T.localScale = new Vector3(len * inU, Mathf.Lerp(0.45f, 1.35f, inU) * (1f - 0.7f * outU), 1f);
                SetLayerColor(lRift, new Color(1.04f, 1.08f, 1.18f, inU * (1f - outU) * 0.90f));
            }
            else HideLayer(lRift);

            // (A5) Carril horológico ciano no solo (0 - 0.32s, depois substituído pelo trilho magenta!)
            var lHoro = c.Layers[4];
            if (t <= 0.34f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.08f));
                float swapOut = t > 0.18f ? Mathf.Clamp01((t - 0.18f) / 0.16f) : 0f;
                lHoro.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * GroundOffsetBase;
                lHoro.T.rotation = groundAlign;
                lHoro.T.localScale = new Vector3(len * inU, 1.85f, 1f);
                SetLayerColor(lHoro, new Color(0.95f, 1.12f, 1.18f, inU * (1f - swapOut) * 0.85f));
            }
            else HideLayer(lHoro);

            // (A6) Cicatriz elétrica linear no solo (0.04 - 1.15s; reaquece em tom dicróico na Fase 4!)
            var lScar = c.Layers[5];
            if (t >= 0.04f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.04f) / 0.08f));
                float echoHeat = Mathf.Clamp01((t - 0.65f) / 0.12f);
                float dissU = Mathf.Clamp01((t - 0.88f) / 0.27f);
                Color cyanCol = new Color(0.90f, 1.16f, 1.24f, 1f);
                Color dichroicCol = new Color(1.26f, 0.78f, 1.18f, 1f);
                Color col = Color.Lerp(cyanCol, dichroicCol, echoHeat);
                col.a = inU * (1f - dissU * dissU) * 0.92f;
                lScar.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * (GroundOffsetBase + 0.006f);
                lScar.T.rotation = groundAlign;
                lScar.T.localScale = new Vector3(len * inU, 1.65f, 1f);
                SetLayerColor(lScar, col);
            }
            else HideLayer(lScar);

            // --- FASE 2: Tensão Temporal / Metrônomo Visual (180 - 650ms) ---
            // (A4) Filamento harmônico vibrando em onda estacionária ao longo do corredor
            var lFil = c.Layers[6];
            if (t >= 0.15f && t <= 0.67f)
            {
                float inU = Mathf.Clamp01((t - 0.15f) / 0.06f);
                float outU = t > 0.63f ? Mathf.Clamp01((t - 0.63f) / 0.04f) : 0f;
                float tension = Mathf.Clamp01((t - 0.18f) / 0.47f);
                float vib = 1f + (0.28f + 0.35f * tension) * Mathf.Sin(t * (48f + tension * 34f));
                lFil.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * 1.05f;
                lFil.T.rotation = groundAlign;
                lFil.T.localScale = new Vector3(len, 1.05f * vib, 1f);
                SetLayerColor(lFil, new Color(1.18f + 0.25f * tension, 1.08f, 0.85f + 0.25f * tension, inU * (1f - outU) * 0.95f));
            }
            else HideLayer(lFil);

            // (B5) Trilho magenta-ouro substituindo o carril ciano durante a carga do eco (0.18 - 0.88s)
            var lMag = c.Layers[7];
            if (t >= 0.18f && t <= 0.90f)
            {
                float inU = Mathf.Clamp01((t - 0.18f) / 0.14f);
                float outU = t > 0.72f ? Mathf.Clamp01((t - 0.72f) / 0.18f) : 0f;
                lMag.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * (GroundOffsetBase + 0.003f);
                lMag.T.rotation = groundAlign;
                lMag.T.localScale = new Vector3(len, 1.85f, 1f);
                SetLayerColor(lMag, new Color(1.20f, 0.88f, 1.12f, inU * (1f - outU) * 0.90f));
            }
            else HideLayer(lMag);

            // (B6) Metrônomo visual: revela as 4 runas losangulares em 4 passos discretos (steps(4)) ao longo de 650ms!
            var lRunes = c.Layers[8];
            if (t >= 0.02f && t <= 0.72f)
            {
                int step = Mathf.Clamp(Mathf.FloorToInt((t / 0.65f) * 4f) + 1, 1, 4);
                float frac = step * 0.25f;
                float outU = t > 0.65f ? Mathf.Clamp01((t - 0.65f) / 0.07f) : 0f;
                float curW = len * frac;
                lRunes.T.position = beamStart + c.AttackDir * (curW * 0.5f) + Vector3.up * (GroundOffsetBase + 0.014f);
                lRunes.T.rotation = groundAlign;
                lRunes.T.localScale = new Vector3(curW, 1.45f, 1f);
                lRunes.Mpb.SetVector(BaseMapStId, new Vector4(frac, 1f, 0f, 0f));
                lRunes.Mpb.SetVector(MainTexStId, new Vector4(frac, 1f, 0f, 0f));
                float pulse = 0.82f + 0.18f * (step / 4f);
                SetLayerColor(lRunes, new Color(1.25f, 0.96f, 0.78f, pulse * (1f - outU)));
            }
            else HideLayer(lRunes);

            // --- FASE 3: Eco Temporal (+0.65s -> 0.88s) ---
            // (B1) Feixe cromático duplo magenta-ciano colapsando verticalmente (scaleY 1.65 -> 0.92 -> 0.18)
            var lEcho = c.Layers[9];
            if (t >= 0.65f && t <= 0.96f)
            {
                float eu = (t - 0.65f) / 0.31f;
                float sy, a;
                if (eu < 0.28f)
                {
                    float k = EaseOutExpo(eu / 0.28f);
                    sy = Mathf.Lerp(2.65f, 1.45f, k);
                    a = k;
                }
                else if (eu < 0.52f)
                {
                    sy = 1.55f;
                    a = 1f;
                }
                else
                {
                    float k = (eu - 0.52f) / 0.48f;
                    sy = Mathf.Lerp(1.55f, 0.25f, EaseInQuad(k));
                    a = 1f - k;
                }
                lEcho.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * 1.05f;
                lEcho.T.rotation = groundAlign;
                lEcho.T.localScale = new Vector3(len, sy, 1f);
                SetLayerColor(lEcho, new Color(1.32f, 1.12f, 1.35f, a));
            }
            else HideLayer(lEcho);

            // (B2) Cristas de espigões prismáticos irrompendo ao longo da linha (2 segmentos sem distorção)
            for (int si = 0; si < 2; si++)
            {
                var lSpike = c.Layers[10 + si];
                float st = 0.66f + si * 0.025f;
                if (t >= st && t <= 0.98f)
                {
                    float su = (t - st) / (0.98f - st);
                    float inK = EaseOutExpo(Mathf.Clamp01(su / 0.22f));
                    float outK = su > 0.45f ? Mathf.Clamp01((su - 0.45f) / 0.55f) : 0f;
                    Vector3 spPos = beamStart + c.AttackDir * (len * (si == 0 ? 0.34f : 0.72f)) + Vector3.up * (0.45f + 0.38f * inK);
                    lSpike.T.position = spPos;
                    lSpike.T.rotation = GetBillboardRotation(spPos);
                    lSpike.T.localScale = new Vector3(2.35f, Mathf.Lerp(0.35f, 1.85f, inK) * (1f - 0.45f * outK), 1f);
                    SetLayerColor(lSpike, new Color(1.12f, 1.06f, 1.25f, inK * (1f - outK)));
                }
                else HideLayer(lSpike);
            }

            // (B7) Estrela anamórfica dicróica no centro do eco (0.65 - 0.84s)
            var lStar = c.Layers[12];
            if (t >= 0.65f && t <= 0.84f)
            {
                float su = (t - 0.65f) / 0.19f;
                float bell = Mathf.Sin(su * Mathf.PI);
                float sc = Mathf.Lerp(1.1f, 2.55f, EaseOutExpo(su));
                lStar.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * 1.05f;
                lStar.T.rotation = camMid * Quaternion.Euler(0f, 0f, su * 18f);
                lStar.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lStar, new Color(1.36f, 1.24f, 1.38f, bell));
            }
            else HideLayer(lStar);

            // (B8) Estilhaços prismáticos no eco (0.66 - 0.96s)
            var lShards = c.Layers[13];
            if (t >= 0.66f && t <= 0.96f)
            {
                float su = (t - 0.66f) / 0.30f;
                float sc = Mathf.Lerp(1.05f, 2.25f, EaseOutExpo(su));
                float a = su < 0.18f ? (su / 0.18f) : (1f - (su - 0.18f) / 0.82f);
                lShards.T.position = beamStart + c.AttackDir * (len * 0.55f) + Vector3.up * Mathf.Lerp(0.85f, 1.32f, EaseOutQuad(su));
                lShards.T.rotation = camMid * Quaternion.Euler(0f, 0f, -14f * su);
                lShards.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShards, new Color(1.08f, 1.06f, 1.18f, a * 0.92f));
            }
            else HideLayer(lShards);

            // --- FASE 4: Dissipação (880 - 1150ms) ---
            // (B4) Poeira de diamantes e filamentos verticais evaporando limpo
            var lEvap = c.Layers[14];
            if (t >= 0.84f)
            {
                float eu = Mathf.Clamp01((t - 0.84f) / 0.31f);
                float bell = Mathf.Sin(eu * Mathf.PI);
                lEvap.T.position = beamStart + c.AttackDir * (len * 0.5f) + Vector3.up * Mathf.Lerp(0.65f, 1.55f, EaseOutQuad(eu));
                lEvap.T.rotation = camMid;
                lEvap.T.localScale = new Vector3(Mathf.Min(len * 0.72f, 4.2f), 1.85f, 1f);
                SetLayerColor(lEvap, new Color(1.16f, 1.04f, 1.24f, bell * 0.92f));
            }
            else HideLayer(lEvap);
        }

        // =========================================================================
        // 6. REVERSÃO QUÂNTICA (ete_reversao_quantica) — Rollback -3s + Purify + Cura + Protect/Haste 4s
        // =========================================================================
        private void BuildQuantumReversionLayers(ActiveTemporalCast c)
        {
            // Indices:
            // 0:  reversion_b1_rewind_dial     (Ponteiros recuando anti-horário 0-220ms)
            // 1:  reversion_a1_rewind_vortex   (Vórtice contraindo 1.45 -> 0.55, -300° anti-horário)
            // 2:  reversion_a5_ouroboros_sigil (Sigilo Ouroboros no solo 0-420ms)
            // 3:  reversion_a6_ccw_spiral      (Espiral anti-horária no solo 0-340ms)
            // 4:  reversion_a7_star_flash      (Clarão especular da purificação 220-360ms)
            // 5:  reversion_a3_purify_shatter  (Estilhaçar de fragmentos escuros -2 Debuffs)
            // 6:  reversion_a2_dual_helix      (Dupla hélice jade/cerúleo HP+MP 260-680ms)
            // 7:  reversion_a4_vital_dust      (Poeira vital subindo 260-720ms)
            // 8:  reversion_b8_vital_drops     (Gotas vitais HP+MP subindo 280-720ms)
            // 9:  reversion_b2_hex_cocoon      (Casulo hexagonal Protect nítido nos primeiros 350ms)
            // 10: reversion_b7_wing_crest      (Brasão alado discreto ao lado do ombro durante os 4s)
            // 11: reversion_b3_haste_fins      (Aletas Haste orbitando horizontalmente na cintura 4s)
            // 12: reversion_b5_lotus_ward      (Lótus estacionária Protect no solo 4s)
            // 13: reversion_b6_haste_ring      (Anel externo Haste girando contínuo no solo 4s)
            // 14: reversion_b4_quantum_evap    (Evaporação quântica limpa no encerramento)
            Vector3 g = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);

            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B1_RewindDial",     "reversion_b1_rewind_dial",     additive: true,  g + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A1_RewindVortex",   "reversion_a1_rewind_vortex",   additive: true,  g + Vector3.up * 0.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A5_OuroborosSigil", "reversion_a5_ouroboros_sigil", additive: true,  g + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A6_CcwSpiral",      "reversion_a6_ccw_spiral",      additive: true,  g + Vector3.up * (GroundOffsetBase + 0.008f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A7_StarFlash",      "reversion_a7_star_flash",      additive: true,  g + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A3_PurifyShatter",  "reversion_a3_purify_shatter",  additive: false, g + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A2_DualHelix",      "reversion_a2_dual_helix",      additive: true,  g + Vector3.up * 0.85f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_A4_VitalDust",      "reversion_a4_vital_dust",      additive: true,  g + Vector3.up * 0.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B8_VitalDrops",     "reversion_b8_vital_drops",     additive: false, g + Vector3.up * 0.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B2_HexCocoon",      "reversion_b2_hex_cocoon",      additive: true,  g + Vector3.up * 1.02f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B7_WingCrest",      "reversion_b7_wing_crest",      additive: false, g + Vector3.up * 1.42f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B3_HasteFins",      "reversion_b3_haste_fins",      additive: true,  g + Vector3.up * 0.88f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B5_LotusWard",      "reversion_b5_lotus_ward",      additive: true,  g + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B6_HasteRing",      "reversion_b6_haste_ring",      additive: true,  g + Vector3.up * (GroundOffsetBase + 0.009f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Reversion_B4_QuantumEvap",    "reversion_b4_quantum_evap",    additive: true,  g + Vector3.up * 0.95f));
        }

        private void UpdateQuantumReversion(ActiveTemporalCast c)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 4.36s

            // Acompanha continuamente o Transform do alvo curado/herói
            Vector3 hostPos = c.FollowTarget != null ? c.FollowTarget.position : c.TargetPos;
            float groundY = c.GroundY;
            if (c.FollowTarget != null)
            {
                groundY = hostPos.y;
                if (VfxGroundAlign.TrySampleGround(hostPos + Vector3.up * 1.1f, out Vector3 hitPt, out _))
                    groundY = hitPt.y;
            }
            Vector3 feet = new Vector3(hostPos.x, groundY, hostPos.z);
            Quaternion camRot = GetBillboardRotation(feet + Vector3.up * 1.0f);

            // --- FASE 1: Rollback Temporal -3s (0 - 220ms) ---
            // (B1) Mostrador de ponteiros recuando em sentido anti-horário
            var lDial = c.Layers[0];
            if (t <= 0.28f)
            {
                float u = t / 0.28f;
                float a = u < 0.78f ? Mathf.Clamp01(u / 0.18f) : (1f - (u - 0.78f) / 0.22f);
                float sc = Mathf.Lerp(2.15f, 1.35f, EaseOutQuad(u));
                lDial.T.position = feet + Vector3.up * 1.05f;
                lDial.T.rotation = camRot * Quaternion.Euler(0f, 0f, 360f * u); // anti-horário na tela!
                lDial.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lDial, new Color(1.12f, 1.18f, 1.05f, a * 0.94f));
            }
            else HideLayer(lDial);

            // (A1) Vórtice contraindo para dentro (1.45 -> 0.55, rotação anti-horária -300°)
            var lVortex = c.Layers[1];
            if (t <= 0.25f)
            {
                float u = t / 0.25f;
                float sc = Mathf.Lerp(2.65f, 1.00f, EaseInQuad(u)); // 1.45 -> 0.55 relativo
                float a = u < 0.75f ? Mathf.Clamp01(u / 0.15f) : (1f - (u - 0.75f) / 0.25f);
                lVortex.T.position = feet + Vector3.up * 0.95f;
                lVortex.T.rotation = Quaternion.Euler(90f, -300f * u, 0f);
                lVortex.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lVortex, new Color(0.88f, 1.22f, 1.18f, a));
            }
            else HideLayer(lVortex);

            // (A5) Sigilo Ouroboros no solo (0 - 460ms)
            var lOuro = c.Layers[2];
            if (t <= 0.48f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.10f));
                float outU = t > 0.30f ? Mathf.Clamp01((t - 0.30f) / 0.18f) : 0f;
                float sc = Mathf.Lerp(2.65f, 2.25f, inU);
                lOuro.T.position = feet + Vector3.up * GroundOffsetBase;
                lOuro.T.rotation = Quaternion.Euler(90f, -t * 110f, 0f); // anti-horário
                lOuro.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lOuro, new Color(1.12f, 1.08f, 0.85f, inU * (1f - outU) * 0.92f));
            }
            else HideLayer(lOuro);

            // (A6) Espiral anti-horária no solo (0 - 340ms)
            var lSpiral = c.Layers[3];
            if (t <= 0.34f)
            {
                float u = t / 0.34f;
                float sc = Mathf.Lerp(2.85f, 1.45f, EaseOutQuad(u));
                float a = Mathf.Sin(u * Mathf.PI);
                lSpiral.T.position = feet + Vector3.up * (GroundOffsetBase + 0.008f);
                lSpiral.T.rotation = Quaternion.Euler(90f, -260f * u, 0f);
                lSpiral.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSpiral, new Color(0.78f, 1.24f, 1.12f, a * 0.92f));
            }
            else HideLayer(lSpiral);

            // --- FASE 2: Purificação -2 Debuffs (220 - 360ms) ---
            // (A7) Clarão especular de purificação
            var lFlash = c.Layers[4];
            if (t >= 0.21f && t <= 0.37f)
            {
                float u = (t - 0.21f) / 0.16f;
                float bell = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(0.95f, 2.35f, EaseOutExpo(u));
                lFlash.T.position = feet + Vector3.up * 1.05f;
                lFlash.T.rotation = camRot * Quaternion.Euler(0f, 0f, -u * 20f);
                lFlash.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lFlash, new Color(1.22f, 1.38f, 1.24f, bell));
            }
            else HideLayer(lFlash);

            // (A3) Estilhaçar de fragmentos escuros para fora (-2 Debuffs)
            var lPurify = c.Layers[5];
            if (t >= 0.22f && t <= 0.44f)
            {
                float u = (t - 0.22f) / 0.22f;
                float sc = Mathf.Lerp(0.85f, 2.55f, EaseOutExpo(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lPurify.T.position = feet + Vector3.up * 1.05f;
                lPurify.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 16f);
                lPurify.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lPurify, new Color(1.05f, 1.10f, 1.08f, a));
            }
            else HideLayer(lPurify);

            // --- FASE 3: Cura Quântica HP + MP (260 - 680ms) ---
            // (A2) Dupla hélice jade/cerúleo subindo em torno do tronco sem cobrir silhueta
            var lHelix = c.Layers[6];
            if (t >= 0.26f && t <= 0.70f)
            {
                float u = (t - 0.26f) / 0.44f;
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lHelix.T.position = feet + Vector3.up * Mathf.Lerp(0.55f, 1.28f, EaseOutQuad(u));
                lHelix.T.rotation = camRot;
                lHelix.T.localScale = new Vector3(1.18f, 1.42f, 1f);
                SetLayerColor(lHelix, new Color(0.90f, 1.20f, 1.15f, a * 0.88f));
            }
            else HideLayer(lHelix);

            // (A4) Poeira vital ascendente
            var lDust = c.Layers[7];
            if (t >= 0.26f && t <= 0.76f)
            {
                float u = (t - 0.26f) / 0.50f;
                float bell = Mathf.Sin(u * Mathf.PI);
                lDust.T.position = feet + Vector3.up * Mathf.Lerp(0.55f, 1.65f, EaseOutQuad(u));
                lDust.T.rotation = camRot;
                lDust.T.localScale = new Vector3(1.65f, 1.75f, 1f);
                SetLayerColor(lDust, new Color(0.95f, 1.22f, 1.16f, bell * 0.90f));
            }
            else HideLayer(lDust);

            // (B8) Gotas vitais HP+MP subindo
            var lDrops = c.Layers[8];
            if (t >= 0.28f && t <= 0.74f)
            {
                float u = (t - 0.28f) / 0.46f;
                float bell = Mathf.Sin(u * Mathf.PI);
                lDrops.T.position = feet + Vector3.up * Mathf.Lerp(0.45f, 1.52f, EaseOutQuad(u));
                lDrops.T.rotation = camRot;
                lDrops.T.localScale = new Vector3(1.45f, 1.55f, 1f);
                SetLayerColor(lDrops, new Color(1.02f, 1.12f, 1.08f, bell * 0.94f));
            }
            else HideLayer(lDrops);

            // --- FASE 4: Protect + Haste (360 - 4360ms, 4.0s) ---
            float buffStart = 0.36f;
            float buffEnd = dur; // 4.36s
            // Aviso sutil de piscada nos últimos 0.6s (3.76s -> 4.36s)
            float warnBlink = 1f;
            if (t >= buffEnd - 0.60f)
            {
                float wu = Mathf.Clamp01((t - (buffEnd - 0.60f)) / 0.60f);
                warnBlink = (0.52f + 0.48f * Mathf.Abs(Mathf.Cos(wu * Mathf.PI * 3.5f))) * (1f - wu * 0.85f);
            }

            // (B2) Casulo hexagonal Protect nítido nos primeiros 350ms (0.36 - 0.76s), depois recolhe
            var lCocoon = c.Layers[9];
            if (t >= buffStart && t <= buffStart + 0.44f)
            {
                float u = (t - buffStart) / 0.44f;
                float inK = EaseOutExpo(Mathf.Clamp01(u / 0.22f));
                float outK = u > 0.72f ? Mathf.Clamp01((u - 0.72f) / 0.28f) : 0f;
                float sc = Mathf.Lerp(1.25f, 2.05f, inK) * Mathf.Lerp(1f, 0.52f, EaseInQuad(outK));
                lCocoon.T.position = feet + Vector3.up * 1.02f;
                lCocoon.T.rotation = camRot;
                lCocoon.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lCocoon, new Color(1.06f, 1.18f, 1.05f, inK * (1f - outK) * 0.76f));
            }
            else HideLayer(lCocoon);

            // (B7) Brasão alado discreto ao lado do ombro durante os 4s (surge quando o casulo recolhe!)
            var lCrest = c.Layers[10];
            if (t >= buffStart + 0.28f && t <= buffEnd)
            {
                float inK = EaseOutBack(Mathf.Clamp01((t - (buffStart + 0.28f)) / 0.18f));
                Vector3 rightVec = camRot * Vector3.right;
                float bob = 0.05f * Mathf.Sin((t - buffStart) * 3.8f);
                lCrest.T.position = feet + rightVec * 0.68f + Vector3.up * (1.44f + bob);
                lCrest.T.rotation = camRot;
                float sc = 0.54f * Mathf.Clamp(inK, 0f, 1.15f);
                lCrest.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lCrest, new Color(1.04f, 1.10f, 1.02f, Mathf.Clamp01(inK) * 0.92f * warnBlink));
            }
            else HideLayer(lCrest);

            // (B3) Aletas Haste orbitando horizontalmente na cintura durante os 4s
            var lFins = c.Layers[11];
            if (t >= buffStart && t <= buffEnd)
            {
                float inK = EaseOutExpo(Mathf.Clamp01((t - buffStart) / 0.18f));
                lFins.T.position = feet + Vector3.up * 0.88f;
                lFins.T.rotation = Quaternion.Euler(90f, (t - buffStart) * 190f, 0f);
                lFins.T.localScale = new Vector3(1.68f * inK, 1.68f * inK, 1f);
                SetLayerColor(lFins, new Color(0.95f, 1.22f, 1.12f, inK * 0.86f * warnBlink));
            }
            else HideLayer(lFins);

            // (B5) Lótus estacionária Protect no solo durante os 4s
            var lLotus = c.Layers[12];
            if (t >= buffStart && t <= buffEnd)
            {
                float inK = EaseOutExpo(Mathf.Clamp01((t - buffStart) / 0.20f));
                lLotus.T.position = feet + Vector3.up * GroundOffsetBase;
                lLotus.T.rotation = Quaternion.Euler(90f, 0f, 0f); // estacionária (Protect)
                lLotus.T.localScale = new Vector3(2.25f * inK, 2.25f * inK, 1f);
                SetLayerColor(lLotus, new Color(1.08f, 1.04f, 0.86f, inK * 0.84f * warnBlink));
            }
            else HideLayer(lLotus);

            // (B6) Anel externo Haste girando contínuo no solo durante os 4s
            var lRing = c.Layers[13];
            if (t >= buffStart && t <= buffEnd)
            {
                float inK = EaseOutExpo(Mathf.Clamp01((t - buffStart) / 0.20f));
                lRing.T.position = feet + Vector3.up * (GroundOffsetBase + 0.009f);
                lRing.T.rotation = Quaternion.Euler(90f, (t - buffStart) * 72f, 0f); // giro contínuo (Haste)
                lRing.T.localScale = new Vector3(2.72f * inK, 2.72f * inK, 1f);
                SetLayerColor(lRing, new Color(1.04f, 1.18f, 0.94f, inK * 0.88f * warnBlink));
            }
            else HideLayer(lRing);

            // (B4) Evaporação quântica limpa nos últimos 420ms
            var lEvap = c.Layers[14];
            if (t >= buffEnd - 0.42f)
            {
                float eu = Mathf.Clamp01((t - (buffEnd - 0.42f)) / 0.42f);
                float bell = Mathf.Sin(eu * Mathf.PI);
                lEvap.T.position = feet + Vector3.up * Mathf.Lerp(0.55f, 1.45f, EaseOutQuad(eu));
                lEvap.T.rotation = camRot;
                lEvap.T.localScale = new Vector3(1.95f, 1.95f, 1f);
                SetLayerColor(lEvap, new Color(0.92f, 1.22f, 1.08f, bell * 0.92f));
            }
            else HideLayer(lEvap);
        }

        // =========================================================================
        // 7. ULTIMATE: COLAPSO ETERNO DA REALIDADE (ete_juizo_eternidade)
        //    Ato I: Eclipse & Parada Global (0-320ms, Stop 3.5s)
        //    Ato II: 5 Ondas Cósmicas (450ms -> 2850ms, 1 onda a cada ~520ms)
        //    Ato III: Sinergia de Estase (2x Dano + +1.5s Stop = 5.0s + emblema overhead)
        //    Ato IV: Implosão Final (2850ms -> 3500ms) + -30% CD na HUD + Asas Táquions Haste 5s
        // =========================================================================
        private void BuildEternalCollapseLayers(ActiveTemporalCast c, IList<CollapseAffectedEnemy> enemies)
        {
            // Indices fixos da arena:
            // 0:  collapse_a5_horologium_seal   (Grande Horológio Astral no chão marcando raio real)
            // 1:  collapse_a6_pentagram_circuit (Circuito pentagonal de 5 vértices no chão)
            // 2:  collapse_b6_abyssal_fissure   (Fenda abissal radial estrelada no chão)
            // 3:  collapse_b5_harmonic_rings    (5 anéis harmônicos concêntricos expandindo a cada onda)
            // 4:  collapse_a3_stained_dome      (Cúpula octogonal de vitral cósmico vazada no centro)
            // 5:  collapse_a1_eclipse_core      (Singularidade negra com anel ouro 24k — alpha-blend p/ contraste negativo!)
            // 6:  collapse_a2_twelve_hands      (12 ponteiros imperiais convergindo e travando em 2 passos)
            // 7:  collapse_b1_void_lance        (Lança vertical de vazio estrelado rasgando a cada onda)
            // 8:  collapse_a4_implosion_flash   (Clarão implosivo branco-ouro/ultravioleta na 5ª onda)
            // 9:  collapse_b2_prism_explosion   (Explosão cataclísmica em espelhos prismáticos na 5ª onda)
            // 10: collapse_b7_supernova_8pt     (Supernova anamórfica de 8 pontas no hit-stop da 5ª onda)
            // 11: collapse_b8_mirror_shards     (Estilhaços de espelho cósmico da implosão final)
            // 12: collapse_b4_tachyon_wings     (Asas táquions ouro-menta acopladas ao herói por 5.0s de Haste)
            Vector3 g = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);

            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_A5_HorologiumSeal",  "collapse_a5_horologium_seal",   additive: true,  g + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_A6_Pentagram",       "collapse_a6_pentagram_circuit", additive: true,  g + Vector3.up * (GroundOffsetBase + 0.008f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B6_AbyssalFissure",  "collapse_b6_abyssal_fissure",   additive: true,  g + Vector3.up * (GroundOffsetBase + 0.014f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B5_HarmonicRings",   "collapse_b5_harmonic_rings",    additive: true,  g + Vector3.up * (GroundOffsetBase + 0.020f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_A3_StainedDome",     "collapse_a3_stained_dome",      additive: false, g + Vector3.up * 2.25f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_A1_EclipseCore",     "collapse_a1_eclipse_core",      additive: false, g + Vector3.up * 1.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_A2_TwelveHands",     "collapse_a2_twelve_hands",      additive: true,  g + Vector3.up * 1.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B1_VoidLance",       "collapse_b1_void_lance",        additive: true,  g + Vector3.up * 3.10f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_A4_ImplosionFlash",  "collapse_a4_implosion_flash",   additive: true,  g + Vector3.up * 1.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B2_PrismExplosion",  "collapse_b2_prism_explosion",   additive: true,  g + Vector3.up * 1.85f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B7_Supernova8Pt",    "collapse_b7_supernova_8pt",     additive: true,  g + Vector3.up * 1.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B8_MirrorShards",    "collapse_b8_mirror_shards",     additive: false, g + Vector3.up * 1.85f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Collapse_B4_TachyonWings",    "collapse_b4_tachyon_wings",     additive: false, c.CasterPos + Vector3.up * 1.15f));

            if (enemies != null && enemies.Count > 0)
                AttachCollapseEnemies(c, enemies);
        }

        private void AttachCollapseEnemies(ActiveTemporalCast c, IList<CollapseAffectedEnemy> enemies)
        {
            if (c == null || c.Root == null || enemies == null) return;
            int cap = Mathf.Min(enemies.Count, 12);
            for (int i = 0; i < cap; i++)
            {
                var info = enemies[i];
                Vector3 pos = info.Target != null ? info.Target.position : info.FallbackPos;
                float gy = c.GroundY;
                if (VfxGroundAlign.TrySampleGround(pos + Vector3.up * 1.2f, out Vector3 hitPt, out _))
                    gy = hitPt.y;

                var bind = new CollapseEnemyBind
                {
                    Target = info.Target,
                    Pos = pos,
                    GroundY = gy,
                    WasInStasis = info.WasInStasis,
                    StopDuration = info.StopDuration > 0.5f ? info.StopDuration : (info.WasInStasis ? 5.0f : 3.5f),
                    ChainsLayer = CreateLayer(c.Root.transform, $"Collapse_A7_StopChains_{i}", "collapse_a7_stop_chains", additive: true, new Vector3(pos.x, gy + GroundOffsetBase + 0.012f, pos.z)),
                    StopEmblemLayer = CreateLayer(c.Root.transform, $"Collapse_UI7_StopEmblem_{i}", "collapse_ui7_stop_emblem", additive: false, new Vector3(pos.x, gy + 2.45f, pos.z))
                };
                c.CollapseEnemies.Add(bind);
            }
        }

        private void UpdateEternalCollapse(ActiveTemporalCast c)
        {
            float t = c.Elapsed;
            float radius = Mathf.Max(3.5f, c.ArenaRadius);
            float diameter = radius * 2.0f;
            Vector3 centerG = new Vector3(c.TargetPos.x, c.GroundY, c.TargetPos.z);
            Vector3 airCenter = centerG + Vector3.up * 1.95f;
            Quaternion camRot = GetBillboardRotation(airCenter);

            // Cronograma exato das 5 Ondas: 0.45s, 0.97s, 1.49s, 2.01s, 2.53s (intervalo 0.52s)
            const float firstWaveTime = 0.45f;
            const float waveInterval = 0.52f;
            const float stopEndTime = 3.50f;

            // Dispara eventos discretos de cada onda (HUD metrônomo 1/5 -> 5/5 + quebra de Estase 2x nos inimigos)
            int currentWave = t >= firstWaveTime ? Mathf.Min(4, Mathf.FloorToInt((t - firstWaveTime) / waveInterval)) : -1;
            if (currentWave > c.LastCollapseWaveTriggered)
            {
                for (int w = c.LastCollapseWaveTriggered + 1; w <= currentWave; w++)
                {
                    CompactSceneVitalsAndClassBarHud.NotifyEternalCollapseWave(w);
                    // Ato III: Sinergia de Estase em cada onda sobre inimigos que já estavam em Slow/Stop
                    for (int ei = 0; ei < c.CollapseEnemies.Count; ei++)
                    {
                        var eb = c.CollapseEnemies[ei];
                        if (!eb.WasInStasis) continue;
                        Vector3 ep = eb.Target != null ? eb.Target.position : eb.Pos;
                        SpawnCollapseStasisSupernova(ep);
                    }
                }
                c.LastCollapseWaveTriggered = currentWave;
            }

            // Ato IV: gatilho de fechamento aos 3.45s (-30% CD varrendo todos os slots + Emblema Haste 5s na HUD)
            if (!c.CollapseClosingSweepTriggered && t >= 3.45f)
            {
                c.CollapseClosingSweepTriggered = true;
                CompactSceneVitalsAndClassBarHud.TriggerEternalCollapseClosingSweep(5.0f);
            }

            // --- ATO I & II: DECALQUES DE SOLO (0.00s -> 3.55s) ---
            // (0) Grande Horológio Astral (collapse_a5_horologium_seal) dimensionado ao raio real da Ultimate
            var lHoro = c.Layers[0];
            if (t <= 3.55f)
            {
                float u = t / 3.55f;
                float sc, rotY, a;
                if (u < 0.08f)
                {
                    float k = EaseOutExpo(u / 0.08f);
                    sc = Mathf.Lerp(1.18f, 1.00f, k);
                    rotY = Mathf.Lerp(-24f, 0f, k);
                    a = k;
                }
                else if (u < 0.86f)
                {
                    sc = 1.00f;
                    rotY = 0f; // Trava seca horológica!
                    a = 0.94f;
                }
                else if (u < 0.94f)
                {
                    float k = (u - 0.86f) / 0.08f;
                    sc = Mathf.Lerp(1.00f, 0.92f, k);
                    rotY = Mathf.Lerp(0f, 6f, k);
                    a = 1.0f;
                }
                else
                {
                    float k = (u - 0.94f) / 0.06f;
                    sc = Mathf.Lerp(0.92f, 1.24f, k);
                    rotY = Mathf.Lerp(6f, 12f, k);
                    a = 1f - k;
                }
                lHoro.T.position = centerG + Vector3.up * GroundOffsetBase;
                lHoro.T.rotation = Quaternion.Euler(90f, rotY, 0f);
                lHoro.T.localScale = new Vector3(diameter * sc, diameter * sc, 1f);
                SetLayerColor(lHoro, new Color(1.05f, 1.02f, 1.16f, a * 0.90f));
            }
            else HideLayer(lHoro);

            // (1) Circuito Pentagonal de 5 Pontas (collapse_a6_pentagram_circuit) acendendo progressivamente nas 5 ondas
            var lPenta = c.Layers[1];
            if (t <= 3.45f)
            {
                float inK = EaseOutExpo(Mathf.Clamp01(t / 0.24f));
                float outK = t > 3.10f ? Mathf.Clamp01((t - 3.10f) / 0.35f) : 0f;
                float waveBoost = currentWave >= 0 ? (0.65f + 0.09f * (currentWave + 1)) : 0.45f;
                float pentaDiam = diameter * 0.86f;
                lPenta.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.008f);
                lPenta.T.rotation = Quaternion.Euler(90f, t * 8f, 0f);
                lPenta.T.localScale = new Vector3(pentaDiam * inK, pentaDiam * inK, 1f);
                SetLayerColor(lPenta, new Color(1.22f, 1.08f, 0.72f, inK * (1f - outK) * waveBoost));
            }
            else HideLayer(lPenta);

            // (2) Fenda Radial Abissal Estrelada no chão (collapse_b6_abyssal_fissure) abrindo nas 5 ondas e fechando após 3.25s
            var lFiss = c.Layers[2];
            if (t >= firstWaveTime && t <= 3.45f)
            {
                float openK = EaseOutExpo(Mathf.Clamp01((t - firstWaveTime) / 0.30f));
                float closeK = t > 3.05f ? Mathf.Clamp01((t - 3.05f) / 0.40f) : 0f;
                float waveScale = Mathf.Lerp(0.45f, 0.78f, Mathf.Clamp01((currentWave + 1) / 5f));
                float fDiam = diameter * waveScale * (1f - closeK * 0.35f);
                lFiss.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.014f);
                lFiss.T.rotation = Quaternion.Euler(90f, -t * 5f, 0f);
                lFiss.T.localScale = new Vector3(fDiam, fDiam, 1f);
                SetLayerColor(lFiss, new Color(1.14f, 0.96f, 1.24f, openK * (1f - closeK) * 0.92f));
            }
            else HideLayer(lFiss);

            // (3) 5 Anéis Harmônicos Concêntricos (collapse_b5_harmonic_rings): 1 pulso rápido a cada onda de 220% ATK
            var lRings = c.Layers[3];
            if (currentWave >= 0 && t <= firstWaveTime + 5 * waveInterval)
            {
                float wt = t - (firstWaveTime + currentWave * waveInterval);
                if (wt >= 0f && wt <= 0.46f)
                {
                    float wu = wt / 0.46f;
                    float sc = Mathf.Lerp(diameter * 0.22f, diameter * 1.04f, EaseOutExpo(wu));
                    float a = wu < 0.18f ? (wu / 0.18f) : (1f - (wu - 0.18f) / 0.82f);
                    lRings.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.020f);
                    lRings.T.rotation = Quaternion.Euler(90f, currentWave * 36f + wu * 28f, 0f);
                    lRings.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(lRings, new Color(1.18f, 1.12f, 1.32f, a * 0.95f));
                }
                else HideLayer(lRings);
            }
            else HideLayer(lRings);

            // --- ATO I: CÚPULA OCTOGONAL DE VITRAL CÓSMICO VAZADA (0.06s -> 3.05s) ---
            var lDome = c.Layers[4];
            if (t >= 0.06f && t <= 3.05f)
            {
                float inK = EaseOutExpo(Mathf.Clamp01((t - 0.06f) / 0.26f));
                float collapseK = t > 2.60f ? EaseInQuad(Mathf.Clamp01((t - 2.60f) / 0.45f)) : 0f;
                float domeSc = Mathf.Lerp(radius * 1.45f, 0.55f, collapseK) * inK; // Colapsa no núcleo na 5ª onda!
                float a = inK * (1f - collapseK) * 0.78f;
                lDome.T.position = centerG + Vector3.up * Mathf.Lerp(2.35f, 1.95f, collapseK);
                lDome.T.rotation = camRot * Quaternion.Euler(0f, 0f, t * 7f);
                lDome.T.localScale = new Vector3(domeSc, domeSc, 1f);
                SetLayerColor(lDome, new Color(1.0f, 1.0f, 1.05f, a));
            }
            else HideLayer(lDome);

            // --- ATO I & II: SINGULARIDADE ECLIPSE NEGRO (contraste negativo AAA + 5 batimentos) ---
            var lEclipse = c.Layers[5];
            if (t <= 3.18f)
            {
                float inK = EaseOutExpo(Mathf.Clamp01(t / 0.16f));
                float outK = t > 2.85f ? EaseInQuad(Mathf.Clamp01((t - 2.85f) / 0.33f)) : 0f;
                float pulse = 1.0f;
                if (currentWave >= 0)
                {
                    float wt = t - (firstWaveTime + currentWave * waveInterval);
                    if (wt >= 0f && wt < 0.36f)
                    {
                        float pu = wt / 0.36f;
                        pulse = pu < 0.25f ? Mathf.Lerp(0.84f, 1.16f, pu / 0.25f) : Mathf.Lerp(1.16f, 0.96f, (pu - 0.25f) / 0.75f);
                    }
                }
                float sc = 3.25f * inK * pulse * (1f - outK * 0.68f);
                lEclipse.T.position = airCenter;
                lEclipse.T.rotation = camRot * Quaternion.Euler(0f, 0f, -t * 14f);
                lEclipse.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lEclipse, new Color(1.0f, 1.0f, 1.0f, inK * (1f - outK) * 0.98f));
            }
            else HideLayer(lEclipse);

            // (6) 12 Ponteiros Imperiais convergindo e travando mecanicamente em 2 passos (steps(2))
            var lHands = c.Layers[6];
            if (t <= 3.05f)
            {
                float inU = Mathf.Clamp01(t / 0.32f);
                float outK = t > 2.70f ? Mathf.Clamp01((t - 2.70f) / 0.35f) : 0f;
                // Trava mecânica em 2 passos pesados nos primeiros 320ms
                float steppedRot = inU < 0.5f ? -24f : (inU < 0.92f ? -12f : 0f);
                float sc = Mathf.Lerp(5.4f, 3.35f, EaseOutExpo(inU)) * (1f - outK * 0.55f);
                lHands.T.position = airCenter;
                lHands.T.rotation = camRot * Quaternion.Euler(0f, 0f, steppedRot);
                lHands.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lHands, new Color(1.22f, 1.12f, 0.80f, Mathf.Clamp01(t / 0.08f) * (1f - outK) * 0.94f));
            }
            else HideLayer(lHands);

            // --- ATO II: LANÇA VERTICAL DE VAZIO ESTRELADO (collapse_b1_void_lance) A CADA ONDA ---
            var lLance = c.Layers[7];
            if (currentWave >= 0 && t <= firstWaveTime + 5 * waveInterval)
            {
                float wt = t - (firstWaveTime + currentWave * waveInterval);
                if (wt >= 0f && wt <= 0.36f)
                {
                    float wu = wt / 0.36f;
                    // Ondas 0..3 caem nos vértices orbitais do pentagrama; Onda 4 (5ª onda) cai exatamente no centro!
                    Vector3 strikeG = centerG;
                    if (currentWave < 4)
                    {
                        float ang = (currentWave * 90f + 18f) * Mathf.Deg2Rad;
                        float rOff = radius * 0.42f;
                        strikeG = centerG + new Vector3(Mathf.Cos(ang) * rOff, 0f, Mathf.Sin(ang) * rOff);
                    }
                    float dropY = Mathf.Lerp(4.8f, 2.35f, EaseOutExpo(Mathf.Clamp01(wu / 0.25f)));
                    float a = wu < 0.22f ? (wu / 0.22f) : (1f - (wu - 0.22f) / 0.78f);
                    float wSc = (currentWave == 4 ? 3.4f : 2.5f) * Mathf.Lerp(1.18f, 0.52f, wu);
                    lLance.T.position = strikeG + Vector3.up * dropY;
                    lLance.T.rotation = GetBillboardRotation(strikeG + Vector3.up * dropY);
                    lLance.T.localScale = new Vector3(wSc, 5.2f, 1f);
                    SetLayerColor(lLance, new Color(1.25f, 1.16f, 1.32f, a));
                }
                else HideLayer(lLance);
            }
            else HideLayer(lLance);

            // --- ATO IV: IMPLOSÃO FINAL NA 5ª ONDA (2.53s -> 3.45s) ---
            float wave5Start = firstWaveTime + 4 * waveInterval; // 2.53s
            var lImplode = c.Layers[8];
            if (t >= wave5Start && t <= wave5Start + 0.55f)
            {
                float u = (t - wave5Start) / 0.55f;
                float bell = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(1.6f, 7.2f, EaseOutExpo(u));
                lImplode.T.position = airCenter;
                lImplode.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 45f);
                lImplode.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lImplode, new Color(1.38f, 1.24f, 1.45f, bell));
            }
            else HideLayer(lImplode);

            var lPrism = c.Layers[9];
            if (t >= wave5Start + 0.06f && t <= wave5Start + 0.78f)
            {
                float u = (t - (wave5Start + 0.06f)) / 0.72f;
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                float sc = Mathf.Lerp(1.4f, 7.8f, EaseOutExpo(u));
                lPrism.T.position = airCenter;
                lPrism.T.rotation = camRot * Quaternion.Euler(0f, 0f, -u * 26f);
                lPrism.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lPrism, new Color(1.22f, 1.18f, 1.32f, a * 0.96f));
            }
            else HideLayer(lPrism);

            var lSupernova = c.Layers[10];
            if (t >= wave5Start && t <= wave5Start + 0.42f)
            {
                float u = (t - wave5Start) / 0.42f;
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                float sc = Mathf.Lerp(2.0f, 8.6f, EaseOutExpo(u));
                lSupernova.T.position = airCenter;
                lSupernova.T.rotation = camRot;
                lSupernova.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSupernova, new Color(1.45f, 1.32f, 1.12f, a));
            }
            else HideLayer(lSupernova);

            var lShards = c.Layers[11];
            if (t >= wave5Start + 0.08f && t <= wave5Start + 0.92f)
            {
                float u = (t - (wave5Start + 0.08f)) / 0.84f;
                float a = u < 0.16f ? (u / 0.16f) : (1f - (u - 0.16f) / 0.84f);
                float sc = Mathf.Lerp(1.8f, 7.4f, EaseOutExpo(u));
                lShards.T.position = airCenter + Vector3.up * (0.65f * EaseOutQuad(u));
                lShards.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 18f);
                lShards.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShards, new Color(1.08f, 1.08f, 1.18f, a * 0.94f));
            }
            else HideLayer(lShards);

            // --- ATO IV: ASAS TÁQUIONS OURO-MENTA NO HERÓI DURANTE OS 5.0s DE HASTE (3.30s -> 8.50s) ---
            var lWings = c.Layers[12];
            if (t >= 3.30f && t <= c.Duration)
            {
                Vector3 heroPos = c.FollowTarget != null ? c.FollowTarget.position : c.CasterPos;
                float hy = heroPos.y;
                if (c.FollowTarget != null && VfxGroundAlign.TrySampleGround(heroPos + Vector3.up * 1.1f, out Vector3 hHit, out _))
                    hy = hHit.y;

                float ht = t - 3.30f;
                float hDur = c.Duration - 3.30f;
                float inA = EaseOutExpo(Mathf.Clamp01(ht / 0.25f));
                float outA = ht > (hDur - 0.45f) ? Mathf.Clamp01((hDur - ht) / 0.45f) : 1f;
                float flutter = 1.0f + 0.06f * Mathf.Sin(ht * 7.5f);
                float bob = 0.07f * Mathf.Sin(ht * 4.2f);
                Vector3 backOff = c.FollowTarget != null ? (-c.FollowTarget.forward * 0.26f) : Vector3.zero;
                Vector3 wingPos = new Vector3(heroPos.x, hy + 1.14f + bob, heroPos.z) + backOff;

                lWings.T.position = wingPos;
                lWings.T.rotation = GetBillboardRotation(wingPos);
                lWings.T.localScale = new Vector3(2.25f * inA * flutter, 1.95f * inA, 1f);
                SetLayerColor(lWings, new Color(1.06f, 1.14f, 1.06f, inA * outA * 0.94f));
            }
            else HideLayer(lWings);

            // --- POR INIMIGO AFETADO: CORRENTES SAFIRA (A7) NO SOLO + EMBLEMA STOP (UI7) ACIMA DA CABEÇA ---
            for (int i = 0; i < c.CollapseEnemies.Count; i++)
            {
                var eb = c.CollapseEnemies[i];
                if (eb.Target != null) eb.Pos = eb.Target.position;
                float endT = Mathf.Max(stopEndTime, eb.StopDuration);

                if (t <= endT)
                {
                    float inK = EaseOutExpo(Mathf.Clamp01(t / 0.18f));
                    float outK = t > (endT - 0.30f) ? Mathf.Clamp01((t - (endT - 0.30f)) / 0.30f) : 0f;
                    float vis = inK * (1f - outK);

                    // Correntes de safira no chão (collapse_a7_stop_chains)
                    eb.ChainsLayer.T.position = new Vector3(eb.Pos.x, eb.GroundY + GroundOffsetBase + 0.012f, eb.Pos.z);
                    eb.ChainsLayer.T.rotation = Quaternion.Euler(90f, eb.WasInStasis ? t * 18f : 0f, 0f);
                    float chSc = Mathf.Lerp(2.35f, 1.85f, inK);
                    eb.ChainsLayer.T.localScale = new Vector3(chSc, chSc, 1f);
                    SetLayerColor(eb.ChainsLayer, eb.WasInStasis
                        ? new Color(1.24f, 1.16f, 1.38f, vis * 0.95f)
                        : new Color(0.86f, 1.14f, 1.32f, vis * 0.90f));

                    // Emblema Cronômetro Congelado (collapse_ui7_stop_emblem) acima da cabeça
                    Vector3 headPos = new Vector3(eb.Pos.x, eb.GroundY + 2.45f + 0.06f * Mathf.Sin(t * 5f + i), eb.Pos.z);
                    float pulseSc = eb.WasInStasis ? (0.82f + 0.10f * Mathf.Abs(Mathf.Sin(t * 6.5f))) : 0.76f;
                    eb.StopEmblemLayer.T.position = headPos;
                    eb.StopEmblemLayer.T.rotation = GetBillboardRotation(headPos);
                    eb.StopEmblemLayer.T.localScale = new Vector3(pulseSc * inK, pulseSc * inK, 1f);
                    SetLayerColor(eb.StopEmblemLayer, eb.WasInStasis
                        ? new Color(1.18f, 1.06f, 0.84f, vis * 0.98f)
                        : new Color(0.95f, 1.04f, 1.12f, vis * 0.94f));
                }
                else
                {
                    HideLayer(eb.ChainsLayer);
                    HideLayer(eb.StopEmblemLayer);
                }
            }
        }

        private void UpdateCast(ActiveTemporalCast c, float dt)
        {
            switch (c.Kind)
            {
                case TemporalSkillKind.ChronosBlade:      UpdateChronosBlade(c); break;
                case TemporalSkillKind.StasisDome:        UpdateStasisDome(c); break;
                case TemporalSkillKind.HastePulse:        UpdateHastePulse(c, dt); break;
                case TemporalSkillKind.RealityFold:       UpdateRealityFold(c); break;
                case TemporalSkillKind.SpacetimeFracture: UpdateSpacetimeFracture(c); break;
                case TemporalSkillKind.QuantumReversion:  UpdateQuantumReversion(c); break;
                case TemporalSkillKind.EternalCollapse:   UpdateEternalCollapse(c); break;
            }
        }

        // =========================================================================
        // HELPERS DE RENDERIZAÇÃO URP (ZERO-LEAK, CACHED QUAD + MATERIALS + MPB)
        // =========================================================================
        private static void EnsureSharedAssets()
        {
            if (_sharedQuadMesh == null)
            {
                var tmp = GameObject.CreatePrimitive(PrimitiveType.Quad);
                var mf = tmp.GetComponent<MeshFilter>();
                _sharedQuadMesh = mf != null ? mf.sharedMesh : null;
                if (Application.isPlaying) Destroy(tmp);
                else DestroyImmediate(tmp);
            }

            if (_urpParticleShader == null)
            {
                _urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Transparent");
            }
        }

        private static Texture2D LoadTexture(string fileName)
        {
            if (_texCache.TryGetValue(fileName, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(ResPrefix + fileName);
            _texCache[fileName] = tex;
            return tex;
        }

        private static Material GetCachedMaterial(string fileName, bool additive)
        {
            string key = additive ? fileName + "|add" : fileName + "|alpha";
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var tex = LoadTexture(fileName);
            var mat = new Material(_urpParticleShader ?? Shader.Find("Sprites/Default"))
            {
                name = "Mat_TemporalVfx_" + key,
                hideFlags = HideFlags.HideAndDontSave
            };

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f); // Transparent
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f); // Double-sided

            if (additive)
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f); // URP Particles Additive
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
            }
            else
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f); // Alpha Blend
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_BLENDMODE_ADDITIVE");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = additive ? 3120 : 3080;
            _matCache[key] = mat;
            return mat;
        }

        private static SpriteLayer CreateLayer(Transform parent, string name, string textureName, bool additive, Vector3 basePos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedQuadMesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetCachedMaterial(textureName, additive);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            mr.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;

            var layer = new SpriteLayer
            {
                Go = go,
                T = go.transform,
                Mr = mr,
                Mpb = new MaterialPropertyBlock(),
                BasePos = basePos
            };
            HideLayer(layer);
            return layer;
        }

        private static void SetLayerColor(SpriteLayer l, Color c)
        {
            if (l == null || l.Mr == null) return;
            if (c.a <= 0.004f)
            {
                HideLayer(l);
                return;
            }
            if (!l.Mr.enabled) l.Mr.enabled = true;
            l.Mpb.SetColor(BaseColorId, c);
            l.Mpb.SetColor(ColorId, c);
            l.Mr.SetPropertyBlock(l.Mpb);
        }

        private static void HideLayer(SpriteLayer l)
        {
            if (l != null && l.Mr != null && l.Mr.enabled)
                l.Mr.enabled = false;
        }

        private static Quaternion GetBillboardRotation(Vector3 worldPos)
        {
            var cam = Camera.main;
            if (cam == null) return Quaternion.identity;
            Vector3 toCam = cam.transform.position - worldPos;
            if (toCam.sqrMagnitude < 0.0001f) return cam.transform.rotation;
            return Quaternion.LookRotation(-toCam.normalized, cam.transform.up);
        }

        // Curvas de Easing AAA (cubic-bezier equivalentes, zero alocação)
        private static float EaseOutExpo(float x) => x >= 1f ? 1f : 1f - Mathf.Pow(2f, -10f * x);
        private static float EaseOutQuad(float x) => 1f - (1f - x) * (1f - x);
        private static float EaseInQuad(float x) => x * x;
        private static float EaseOutBack(float x)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float t = x - 1f;
            return 1f + c3 * t * t * t + c1 * t * t;
        }
    }
}
