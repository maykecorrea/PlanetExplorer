using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador modular, zero-leak e re-trigger safe da coreografia multi-fase para as
    /// 7 habilidades do Caminho do Vazio (Void Path):
    /// 1) Toque da Entropia (vaz_toque_entropia) - 1.05s
    /// 2) Nevoa Pestilenta do Abismo (vaz_nevoa_venenosa) - 4.50s
    /// 3) Invocar Espectro do Vazio (vaz_invocar_espectro) - 1.40s
    /// 4) Maldicao do Abismo (vaz_maldicao_abissal) - 2.20s
    /// 5) Chuva de Meteoros Sombrios (vaz_chuva_meteoros) - 2.15s
    /// 6) Singularidade: Buraco Negro (vaz_buraco_negro) - 4.20s
    /// 7) Eclipse do Buraco Negro Supremo (vaz_colapso_apocalipse) - 5.80s (4 Atos)
    ///
    /// Usa exclusivamente os 76 sprites 512x512 RGBA em Resources/VFX/VoidPathSkills/ com
    /// quad procedural compartilhado (zero PrimitiveType), MaterialPropertyBlock e cache de
    /// texturas/materiais (zero vazamento).
    /// </summary>
    public sealed class VoidPathSkillsChoreographyController : MonoBehaviour
    {
        public const string ResourcePrefix = "VFX/VoidPathSkills/";

        public static readonly string[] AllRequiredSpriteNames =
        {
            // 1. EntropyTouch (8)
            "entropy_1_claw_reticle",
            "entropy_2_void_claws",
            "entropy_3_venom_burst",
            "entropy_4_decay_spores",
            "entropy_5_ground_scar",
            "entropy_6_entropy_ring",
            "entropy_7_poison_emblem",
            "entropy_8_hud_frame",

            // 2. PlagueMist (8)
            "plague_1_vial_rupture",
            "plague_2_miasma_vortex",
            "plague_3_skull_wisps",
            "plague_4_acid_droplets",
            "plague_5_ground_mandala",
            "plague_6_omen_ring",
            "plague_7_omen_emblem",
            "plague_8_hud_frame",

            // 3. SummonSpecter (12)
            "specter_a1_summon_gate",
            "specter_a2_portal_rift",
            "specter_a3_wraith_body",
            "specter_a4_wraith_aura",
            "specter_a5_scythe_arc",
            "specter_a6_shadow_chains",
            "specter_a7_venom_sparks",
            "specter_a8_hud_frame",
            "specter_b1_ground_halo",
            "specter_b2_strike_cross",
            "specter_b3_hud_badge",
            "specter_b4_dismiss_dissolve",

            // 4. AbyssalCurse (8)
            "curse_a1_abyss_iris",
            "curse_a2_triad_seal",
            "curse_a3_siphon_beam",
            "curse_a4_siphon_heart",
            "curse_a5_mind_fracture",
            "curse_a6_blind_veil",
            "curse_a7_triad_emblem",
            "curse_a8_hud_frame",

            // 5. DarkMeteorRain (8)
            "meteor_a1_target_reticle",
            "meteor_a2_obsidian_comet",
            "meteor_a3_sky_rift",
            "meteor_a4_impact_flash",
            "meteor_a5_crater_decal",
            "meteor_a6_shockwave_ring",
            "meteor_a7_debris_shards",
            "meteor_a8_hud_frame",

            // 6. BlackHoleSingularity (8)
            "singularity_a1_event_horizon",
            "singularity_a2_accretion_disk",
            "singularity_a3_lensing_halo",
            "singularity_a4_infall_spirals",
            "singularity_a5_ground_well",
            "singularity_a6_pulse_wave",
            "singularity_a7_slow_tether",
            "singularity_a8_hud_frame",

            // 7. SupremeEclipse (24)
            "eclipse_a1_supreme_core",
            "eclipse_a2_corona_rays",
            "eclipse_a3_accretion_vortex",
            "eclipse_a4_relativistic_jet",
            "eclipse_a5_apocalypse_seal",
            "eclipse_a6_rift_lightning",
            "eclipse_a7_implosion_flash",
            "eclipse_a8_hud_ult_flash",
            "eclipse_b1_apoc_meteor",
            "eclipse_b2_meteor_pillar",
            "eclipse_b3_specter_portal",
            "eclipse_b4_gravity_crush",
            "eclipse_b5_abyss_fissure",
            "eclipse_b6_plague_surge",
            "eclipse_b7_stun_sigil",
            "eclipse_b8_void_shards",
            "eclipse_ui1_left_bracket",
            "eclipse_ui2_right_bracket",
            "eclipse_ui3_meteor_bar",
            "eclipse_ui4_meteor_orb",
            "eclipse_ui5_cutin_banner",
            "eclipse_ui6_gravity_pulse",
            "eclipse_ui7_stun_emblem",
            "eclipse_ui8_specter_emblem"
        };

        public enum VoidPathSkillKind
        {
            None = 0,
            EntropyTouch = 1,
            PlagueMist = 2,
            SummonSpecter = 3,
            AbyssalCurse = 4,
            DarkMeteorRain = 5,
            BlackHoleSingularity = 6,
            SupremeEclipse = 7
        }

        public readonly struct VoidAffectedEnemy
        {
            public readonly Transform Target;
            public readonly Vector3 FallbackPos;

            public VoidAffectedEnemy(Transform target, Vector3 fallbackPos)
            {
                Target = target;
                FallbackPos = fallbackPos;
            }
        }

        private enum TransientBurstKind
        {
            SpecterStrike = 1,
            SpecterDismiss = 2,
            PlagueMistTickPulse = 3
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
            public bool Additive;
            public float PeakColorCap;
            public float AlphaCap;
        }

        private sealed class EnemyBind
        {
            public Transform Target;
            public Vector3 LastPos;
            public float GroundY;
            public Vector3 LastGroundSamplePos;
            public float LastGroundSampleTime;
            public SpriteLayer EmblemLayer;
            public SpriteLayer BeamLayer;
        }

        private sealed class MeteorSlot
        {
            public Vector3 ImpactGroundPos;
            public Vector3 SkyStartPos;
            public float WaveTime;
            public float Scale;
            public SpriteLayer Reticle;
            public SpriteLayer Comet;
            public SpriteLayer ImpactFlash;
            public SpriteLayer CraterOrPillar;
            public SpriteLayer ShockRing;
            public SpriteLayer Shards;
        }

        private sealed class TransientBurst
        {
            public TransientBurstKind Kind;
            public GameObject Root;
            public Vector3 Pos;
            public float GroundY;
            public float Radius;
            public float Elapsed;
            public float Duration;
            public SpriteLayer LayerA;
            public SpriteLayer LayerB;
            public SpriteLayer LayerC;
        }

        private sealed class ActiveVoidCast
        {
            public VoidPathSkillKind Kind;
            public GameObject Root;
            public Vector3 CasterPos;
            public Vector3 CenterPos;
            public float OriginGroundY;
            public float GroundY;
            public Vector3 AttackDir;
            public float AttackYaw;
            public float ArenaRadius = 4.8f;
            public Transform FollowTarget;
            public float Elapsed;
            public float Duration;
            public float TriggerUnscaledTime;
            public int LastEclipseMeteorTriggered = -1;
            public bool EclipseClosingSweepTriggered;
            public float SpecterDurationSeconds;
            public readonly List<SpriteLayer> Layers = new List<SpriteLayer>(20);
            public readonly List<EnemyBind> EnemyBinds = new List<EnemyBind>(12);
            public readonly List<MeteorSlot> Meteors = new List<MeteorSlot>(5);
        }

        private const float GroundOffsetBase = 0.035f;
        private const float DedupeWindowSeconds = 0.14f;
        private const int MaxAffectedEnemies = 12;
        private const int MaxTransientBursts = 12;
        private const float GroundSampleIntervalSeconds = 0.12f;
        private const float GroundSampleMoveThresholdSqr = 0.35f * 0.35f;

        private const int QueueAlphaGroundDecal = 3050;
        private const int QueueAlphaDefault = 3080;
        private const int QueueAddGroundDecal = 3060;
        private const int QueueAddGroundRing = 3080;
        private const int QueueAddAura = 3100;
        private const int QueueAddSlashOrJet = 3120;
        private const int QueueAddImpactFlash = 3140;

        private const float MaxAdditivePeakRgb = 0.90f;
        private const float MaxEclipseBaseAdditivePeakRgb = 0.82f;
        private const float MaxEclipseEnergyAdditivePeakRgb = 0.86f;
        private const float MaxEclipseFlashAdditivePeakRgb = 0.88f;
        private const float MaxEclipseAdditiveAlpha = 0.78f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static VoidPathSkillsChoreographyController _instance;
        private static Mesh _sharedQuadMesh;
        private static Shader _urpParticleShader;
        private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(80, StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(96, StringComparer.Ordinal);

        private readonly List<ActiveVoidCast> _active = new List<ActiveVoidCast>(7);
        private readonly List<TransientBurst> _bursts = new List<TransientBurst>(MaxTransientBursts);

        public static bool AllowEditModeForTests;
        public static int ActiveCastCount => _instance != null ? _instance._active.Count : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnDomainReload()
        {
            if (_instance != null)
                _instance.ClearAllCasts();
            _instance = null;
            AllowEditModeForTests = false;
            ClearCachedMaterialsAndMesh();
            _texCache.Clear();
            _urpParticleShader = null;
        }

        public static VoidPathSkillKind ResolveKind(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return VoidPathSkillKind.None;
            string s = skillId.Trim();
            if (string.Equals(s, ClonePathCatalog.VazToqueEntropia, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.EntropyTouch;
            if (string.Equals(s, ClonePathCatalog.VazNevoaVenenosa, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.PlagueMist;
            if (string.Equals(s, ClonePathCatalog.VazInvocarEspectro, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.SummonSpecter;
            if (string.Equals(s, ClonePathCatalog.VazMaldicaoAbissal, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.AbyssalCurse;
            if (string.Equals(s, ClonePathCatalog.VazChuvaMeteoros, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.DarkMeteorRain;
            if (string.Equals(s, ClonePathCatalog.VazBuracoNegro, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.BlackHoleSingularity;
            if (string.Equals(s, ClonePathCatalog.VazColapsoApocalipse, StringComparison.OrdinalIgnoreCase))
                return VoidPathSkillKind.SupremeEclipse;
            return VoidPathSkillKind.None;
        }

        public static bool IsVoidPathChoreographySkill(string skillId)
            => ResolveKind(skillId) != VoidPathSkillKind.None;

        public static VoidPathSkillsChoreographyController EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("VoidPathSkillsChoreographyController");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            _instance = go.AddComponent<VoidPathSkillsChoreographyController>();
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
            if (kind == VoidPathSkillKind.None) return false;

            var inst = EnsureInstance();
            inst.StartOrReplace(kind, skillId.Trim(), casterPos, targetPos, explicitGroundY, followTarget, 0f, null);
            return true;
        }

        public static bool TriggerPlagueMist(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            IList<VoidAffectedEnemy> affectedEnemies)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(
                VoidPathSkillKind.PlagueMist,
                ClonePathCatalog.VazNevoaVenenosa,
                casterPos,
                centerPos,
                explicitGroundY,
                null,
                radiusMeters,
                affectedEnemies);
            return true;
        }

        public static bool TriggerAbyssalCurse(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            Transform heroFollow,
            IList<VoidAffectedEnemy> cursedEnemies)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(
                VoidPathSkillKind.AbyssalCurse,
                ClonePathCatalog.VazMaldicaoAbissal,
                casterPos,
                centerPos,
                explicitGroundY,
                heroFollow,
                radiusMeters,
                cursedEnemies);
            return true;
        }

        public static bool TriggerDarkMeteorRain(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(
                VoidPathSkillKind.DarkMeteorRain,
                ClonePathCatalog.VazChuvaMeteoros,
                casterPos,
                centerPos,
                explicitGroundY,
                null,
                radiusMeters,
                null);
            return true;
        }

        public static bool TriggerSupremeEclipse(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            Transform heroFollow,
            IList<VoidAffectedEnemy> affectedEnemies)
        {
            return TriggerSupremeEclipse(casterPos, centerPos, radiusMeters, explicitGroundY, heroFollow, affectedEnemies, -1f);
        }

        public static bool TriggerSupremeEclipse(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            Transform heroFollow,
            IList<VoidAffectedEnemy> affectedEnemies,
            float specterDurationSeconds)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(
                VoidPathSkillKind.SupremeEclipse,
                ClonePathCatalog.VazColapsoApocalipse,
                casterPos,
                centerPos,
                explicitGroundY,
                heroFollow,
                radiusMeters,
                affectedEnemies,
                specterDurationSeconds);
            return true;
        }

        public static void PlaySpecterStrike(Vector3 enemyPos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            var inst = EnsureInstance();
            inst.SpawnSpecterStrikeBurst(enemyPos);
        }

        public static void PlaySpecterDismiss(Vector3 pos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            var inst = EnsureInstance();
            inst.SpawnSpecterDismissBurst(pos);
        }

        public static void PlayPlagueMistTickPulse(Vector3 centerPos, float radiusMeters)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            var inst = EnsureInstance();
            inst.SpawnPlagueMistTickBurst(centerPos, radiusMeters);
        }

        public static void ResetAll()
        {
            if (_instance != null)
                _instance.ClearAllCasts();
            ClearCachedMaterialsAndMesh();
        }

        private void OnDestroy()
        {
            ClearAllCasts();
            if (_instance == this)
            {
                _instance = null;
                ClearCachedMaterialsAndMesh();
            }
        }

        private void ClearAllCasts()
        {
            for (int i = _active.Count - 1; i >= 0; i--)
                DestroyCast(_active[i]);
            _active.Clear();

            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                if (b != null && b.Root != null)
                    SafeDestroyObject(b.Root);
            }
            _bursts.Clear();
        }

        private static void ClearCachedMaterialsAndMesh()
        {
            if (_matCache.Count > 0)
            {
                foreach (var kv in _matCache)
                {
                    if (kv.Value != null)
                        SafeDestroyObject(kv.Value);
                }
                _matCache.Clear();
            }
            if (_sharedQuadMesh != null)
            {
                SafeDestroyObject(_sharedQuadMesh);
                _sharedQuadMesh = null;
            }
        }

        private static void DestroyCast(ActiveVoidCast c)
        {
            if (c == null) return;
            if (c.Root != null)
            {
                SafeDestroyObject(c.Root);
                c.Root = null;
            }
            c.Layers.Clear();
            c.EnemyBinds.Clear();
            c.Meteors.Clear();
        }

        private void StartOrReplace(
            VoidPathSkillKind kind,
            string skillId,
            Vector3 casterPos,
            Vector3 targetPos,
            float? explicitGroundY,
            Transform followTarget,
            float radiusOverride,
            IList<VoidAffectedEnemy> affectedEnemies,
            float specterDurationSeconds = -1f)
        {
            float now = Application.isPlaying ? Time.unscaledTime : 0f;

            // Deduplicacao contra disparos duplos no mesmo cast (janela 0.14s), mantendo re-trigger safe
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var existing = _active[i];
                if (existing.Kind != kind) continue;

                if (Application.isPlaying && (now - existing.TriggerUnscaledTime) < DedupeWindowSeconds)
                {
                    if (followTarget != null && existing.FollowTarget == null)
                        existing.FollowTarget = followTarget;
                    if (radiusOverride > 0.5f)
                        existing.ArenaRadius = radiusOverride;
                    if (affectedEnemies != null && affectedEnemies.Count > 0 && existing.EnemyBinds.Count == 0)
                        AttachEnemiesForKind(existing, affectedEnemies);
                    return;
                }

                DestroyCast(existing);
                _active.RemoveAt(i);
            }

            EnsureSharedAssets();

            Vector3 anchor = targetPos;
            float groundY = SampleGroundY(anchor, explicitGroundY);
            float originGroundY = SampleGroundY(casterPos, explicitGroundY.HasValue ? explicitGroundY : casterPos.y);

            Vector3 flatDir = targetPos - casterPos;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0004f)
                flatDir = followTarget != null ? followTarget.forward : Vector3.forward;
            flatDir.y = 0f;
            if (flatDir.sqrMagnitude < 0.0004f)
                flatDir = Vector3.forward;
            flatDir.Normalize();

            var cast = new ActiveVoidCast
            {
                Kind = kind,
                Root = new GameObject($"AAA_VoidPathVfx_{kind}"),
                CasterPos = new Vector3(casterPos.x, originGroundY, casterPos.z),
                CenterPos = new Vector3(anchor.x, groundY, anchor.z),
                OriginGroundY = originGroundY,
                GroundY = groundY,
                AttackDir = flatDir,
                AttackYaw = Mathf.Atan2(flatDir.x, flatDir.z) * Mathf.Rad2Deg,
                FollowTarget = followTarget,
                Elapsed = 0f,
                TriggerUnscaledTime = now
            };

            switch (kind)
            {
                case VoidPathSkillKind.EntropyTouch:
                    cast.Duration = 1.05f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 2.2f;
                    BuildEntropyTouchLayers(cast);
                    break;
                case VoidPathSkillKind.PlagueMist:
                    cast.Duration = 4.50f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 4.6f;
                    BuildPlagueMistLayers(cast, affectedEnemies);
                    break;
                case VoidPathSkillKind.SummonSpecter:
                    cast.Duration = 1.40f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 2.4f;
                    BuildSummonSpecterLayers(cast);
                    break;
                case VoidPathSkillKind.AbyssalCurse:
                    cast.Duration = 2.20f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 5.2f;
                    BuildAbyssalCurseLayers(cast, affectedEnemies);
                    break;
                case VoidPathSkillKind.DarkMeteorRain:
                    cast.Duration = 2.15f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 5.0f;
                    BuildDarkMeteorRainLayers(cast);
                    break;
                case VoidPathSkillKind.BlackHoleSingularity:
                    cast.Duration = 4.20f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 5.8f;
                    BuildBlackHoleSingularityLayers(cast);
                    break;
                case VoidPathSkillKind.SupremeEclipse:
                    cast.Duration = 5.80f;
                    cast.ArenaRadius = radiusOverride > 0.5f ? radiusOverride : 8.0f;
                    cast.SpecterDurationSeconds = specterDurationSeconds > 0f
                        ? specterDurationSeconds
                        : VoidSpecterSummonRules.ResolveDurationSeconds(false);
                    BuildSupremeEclipseLayers(cast, affectedEnemies);
                    CompactSceneVitalsAndClassBarHud.TriggerVoidEclipseHudSequence(5.0f);
                    break;
            }

            _active.Add(cast);
            UpdateCast(cast);

            CompactSceneVitalsAndClassBarHud.TriggerVoidPathSlotFeedback(skillId);
        }

        private void AttachEnemiesForKind(ActiveVoidCast c, IList<VoidAffectedEnemy> enemies)
        {
            switch (c.Kind)
            {
                case VoidPathSkillKind.PlagueMist:
                    AttachEnemyEmblems(c, enemies, "Plague_7_OmenEmblem", "plague_7_omen_emblem", 2.40f);
                    break;
                case VoidPathSkillKind.AbyssalCurse:
                    AttachCurseEnemies(c, enemies);
                    break;
                case VoidPathSkillKind.SupremeEclipse:
                    AttachEnemyEmblems(c, enemies, "Eclipse_UI7_StunEmblem", "eclipse_ui7_stun_emblem", 2.65f);
                    break;
            }
        }

        private void Update()
        {
            if (_active.Count == 0 && _bursts.Count == 0) return;
            if (Application.isPlaying && MenuOpenState.IsAnyFullMenuOpen) return;
            float dt = Mathf.Min(0.05f, Time.unscaledDeltaTime);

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
                UpdateCast(cast);
            }

            for (int i = _bursts.Count - 1; i >= 0; i--)
            {
                var b = _bursts[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    if (b.Root != null)
                        SafeDestroyObject(b.Root);
                    _bursts.RemoveAt(i);
                    continue;
                }
                UpdateTransientBurst(b);
            }
        }

        private void UpdateCast(ActiveVoidCast c)
        {
            switch (c.Kind)
            {
                case VoidPathSkillKind.EntropyTouch:         UpdateEntropyTouch(c); break;
                case VoidPathSkillKind.PlagueMist:           UpdatePlagueMist(c); break;
                case VoidPathSkillKind.SummonSpecter:        UpdateSummonSpecter(c); break;
                case VoidPathSkillKind.AbyssalCurse:         UpdateAbyssalCurse(c); break;
                case VoidPathSkillKind.DarkMeteorRain:       UpdateDarkMeteorRain(c); break;
                case VoidPathSkillKind.BlackHoleSingularity: UpdateBlackHoleSingularity(c); break;
                case VoidPathSkillKind.SupremeEclipse:       UpdateSupremeEclipse(c); break;
            }
        }

        // =========================================================================
        // 1. TOQUE DA ENTROPIA (vaz_toque_entropia) - 1.05s
        // =========================================================================
        private void BuildEntropyTouchLayers(ActiveVoidCast c)
        {
            // 0: entropy_1_claw_reticle
            // 1: entropy_2_void_claws
            // 2: entropy_3_venom_burst
            // 3: entropy_4_decay_spores
            // 4: entropy_5_ground_scar
            // 5: entropy_6_entropy_ring
            // 6: entropy_7_poison_emblem
            Vector3 g = c.CenterPos;
            Vector3 air = g + Vector3.up * 1.10f;

            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_1_ClawReticle",  "entropy_1_claw_reticle",  additive: true,  air, QueueAddAura));
            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_2_VoidClaws",    "entropy_2_void_claws",    additive: true,  air, QueueAddSlashOrJet));
            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_3_VenomBurst",   "entropy_3_venom_burst",   additive: true,  air, QueueAddImpactFlash));
            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_4_DecaySpores",  "entropy_4_decay_spores",  additive: false, air, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_5_GroundScar",   "entropy_5_ground_scar",   additive: false, g + Vector3.up * GroundOffsetBase, QueueAlphaGroundDecal));
            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_6_EntropyRing",  "entropy_6_entropy_ring",  additive: true,  g + Vector3.up * (GroundOffsetBase + 0.010f), QueueAddGroundRing));
            c.Layers.Add(CreateLayer(c.Root.transform, "Entropy_7_PoisonEmblem", "entropy_7_poison_emblem", additive: false, g + Vector3.up * 2.35f, QueueAlphaDefault));
        }

        private void UpdateEntropyTouch(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            Vector3 anchor = c.FollowTarget != null ? c.FollowTarget.position : c.CenterPos;
            float gy = c.FollowTarget != null ? SampleGroundY(anchor, c.GroundY) : c.GroundY;
            Vector3 g = new Vector3(anchor.x, gy, anchor.z);
            Vector3 air = g + Vector3.up * 1.10f;
            Quaternion camRot = GetBillboardRotation(air);

            // (0) Reticulo de garra (antecipacao 0.00 - 0.24s)
            var lReticle = c.Layers[0];
            if (t <= 0.24f)
            {
                float pIn = EaseOutExpo(Mathf.Clamp01(t / 0.13f));
                float pOut = t > 0.14f ? 1f - Mathf.Clamp01((t - 0.14f) / 0.10f) : 1f;
                float sc = Mathf.Lerp(2.35f, 1.55f, pIn);
                lReticle.T.position = air;
                lReticle.T.rotation = camRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(22f, -4f, pIn));
                lReticle.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lReticle, new Color(1.12f, 0.90f, 1.25f, pOut * (0.30f + 0.70f * pIn)));
            }
            else HideLayer(lReticle);

            // (1) Garras do vazio em chicote diagonal com micro-hold (0.12 - 0.56s)
            var lClaws = c.Layers[1];
            if (t >= 0.12f && t <= 0.56f)
            {
                float bt = t - 0.12f;
                float angle, sc, a;
                if (bt < 0.09f)
                {
                    float u = EaseOutExpo(bt / 0.09f);
                    angle = Mathf.Lerp(-55f, 8f, u);
                    sc = Mathf.Lerp(1.30f, 2.35f, u);
                    a = Mathf.Lerp(0.25f, 1f, u);
                }
                else if (bt < 0.15f)
                {
                    float u = (bt - 0.09f) / 0.06f;
                    angle = Mathf.Lerp(8f, 14f, u);
                    sc = 2.35f;
                    a = 1f;
                }
                else
                {
                    float u = Mathf.Clamp01((bt - 0.15f) / 0.29f);
                    angle = Mathf.Lerp(14f, 30f, EaseOutQuad(u));
                    sc = Mathf.Lerp(2.35f, 1.72f, u);
                    a = 1f - u * u;
                }
                lClaws.T.position = air;
                lClaws.T.rotation = camRot * Quaternion.Euler(0f, 0f, angle);
                lClaws.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lClaws, new Color(1.18f, 0.95f, 1.28f, a));
            }
            else HideLayer(lClaws);

            // (2) Explosao venenosa no impacto (0.16 - 0.54s)
            var lBurst = c.Layers[2];
            if (t >= 0.16f && t <= 0.54f)
            {
                float u = (t - 0.16f) / 0.38f;
                float sc = Mathf.Lerp(0.80f, 2.45f, EaseOutExpo(u));
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                lBurst.T.position = air;
                lBurst.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 18f);
                lBurst.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lBurst, new Color(0.92f, 1.26f, 0.96f, a));
            }
            else HideLayer(lBurst);

            // (3) Esporos de decadencia subindo (0.18 - 0.92s)
            var lSpores = c.Layers[3];
            if (t >= 0.18f && t <= 0.92f)
            {
                float u = (t - 0.18f) / 0.74f;
                float sc = Mathf.Lerp(1.15f, 2.10f, EaseOutQuad(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lSpores.T.position = g + Vector3.up * Mathf.Lerp(0.60f, 1.95f, EaseOutQuad(u));
                lSpores.T.rotation = camRot * Quaternion.Euler(0f, 0f, -12f * u);
                lSpores.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSpores, new Color(0.96f, 1.12f, 0.98f, a * 0.92f));
            }
            else HideLayer(lSpores);

            // (4) Cicatriz no solo esfriando do veneno para o vazio (0.18 - 1.05s)
            var lScar = c.Layers[4];
            if (t >= 0.18f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.18f) / 0.08f));
                float outU = Mathf.Clamp01((t - 0.62f) / 0.43f);
                Color col = Color.Lerp(new Color(0.82f, 1.18f, 0.92f, 1f), new Color(0.46f, 0.28f, 0.64f, 1f), outU);
                col.a = inU * (1f - outU * outU) * 0.95f;
                float sc = Mathf.Lerp(1.35f, 2.45f, inU);
                lScar.T.position = g + Vector3.up * GroundOffsetBase;
                lScar.T.rotation = Quaternion.Euler(90f, c.AttackYaw + 32f, 0f);
                lScar.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lScar, col);
            }
            else HideLayer(lScar);

            // (5) Anel de entropia girando no solo (0.16 - 1.00s)
            var lRing = c.Layers[5];
            if (t >= 0.16f && t <= 1.00f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01((t - 0.16f) / 0.10f));
                float outU = Mathf.Clamp01((t - 0.62f) / 0.38f);
                float sc = Mathf.Lerp(1.65f, 2.85f, inU) * Mathf.Lerp(1f, 0.90f, outU);
                lRing.T.position = g + Vector3.up * (GroundOffsetBase + 0.010f);
                lRing.T.rotation = Quaternion.Euler(90f, c.AttackYaw + t * 52f, 0f);
                lRing.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lRing, new Color(1.06f, 0.88f, 1.24f, inU * (1f - outU) * 0.88f));
            }
            else HideLayer(lRing);

            // (6) Emblema flutuante de veneno overhead (0.20 - 1.05s)
            var lEmblem = c.Layers[6];
            if (t >= 0.20f)
            {
                float inU = EaseOutBack(Mathf.Clamp01((t - 0.20f) / 0.16f));
                float outU = t > 0.72f ? Mathf.Clamp01((t - 0.72f) / 0.33f) : 0f;
                Vector3 headPos = g + Vector3.up * (2.35f + 0.08f * Mathf.Sin(t * 7f));
                float sc = 0.82f * Mathf.Clamp(inU, 0f, 1.15f) * Mathf.Lerp(1f, 0.80f, outU);
                lEmblem.T.position = headPos;
                lEmblem.T.rotation = GetBillboardRotation(headPos);
                lEmblem.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lEmblem, new Color(1.05f, 1.16f, 0.98f, Mathf.Clamp01(inU) * (1f - outU) * 0.96f));
            }
            else HideLayer(lEmblem);
        }

        // =========================================================================
        // 2. NEVOA PESTILENTA DO ABISMO (vaz_nevoa_venenosa) - 4.50s
        // =========================================================================
        private void BuildPlagueMistLayers(ActiveVoidCast c, IList<VoidAffectedEnemy> enemies)
        {
            // 0: plague_1_vial_rupture
            // 1: plague_2_miasma_vortex
            // 2: plague_5_ground_mandala
            // 3: plague_6_omen_ring
            // 4..6: 3x plague_3_skull_wisps
            // 7: plague_4_acid_droplets
            // 8: plague_7_omen_emblem (fallback central caso nao haja lista de inimigos)
            Vector3 g = c.CenterPos;

            c.Layers.Add(CreateLayer(c.Root.transform, "Plague_1_VialRupture",   "plague_1_vial_rupture",   additive: true,  g + Vector3.up * 1.15f, QueueAddImpactFlash));
            c.Layers.Add(CreateLayer(c.Root.transform, "Plague_2_MiasmaVortex",  "plague_2_miasma_vortex",  additive: false, g + Vector3.up * (GroundOffsetBase + 0.025f), QueueAlphaGroundDecal));
            c.Layers.Add(CreateLayer(c.Root.transform, "Plague_5_GroundMandala", "plague_5_ground_mandala", additive: true,  g + Vector3.up * (GroundOffsetBase + 0.008f), QueueAddGroundDecal));
            c.Layers.Add(CreateLayer(c.Root.transform, "Plague_6_OmenRing",      "plague_6_omen_ring",      additive: true,  g + Vector3.up * (GroundOffsetBase + 0.016f), QueueAddGroundRing));

            for (int i = 0; i < 3; i++)
            {
                var wisp = CreateLayer(c.Root.transform, $"Plague_3_SkullWisp_{i}", "plague_3_skull_wisps", additive: false, g + Vector3.up * 0.8f, QueueAlphaDefault);
                wisp.ExtraFloat = i * 1.35f;
                wisp.BaseYaw = i * 120f;
                c.Layers.Add(wisp);
            }

            c.Layers.Add(CreateLayer(c.Root.transform, "Plague_4_AcidDroplets",  "plague_4_acid_droplets",  additive: true,  g + Vector3.up * 1.0f, QueueAddAura));
            c.Layers.Add(CreateLayer(c.Root.transform, "Plague_7_OmenFallback",  "plague_7_omen_emblem",    additive: false, g + Vector3.up * 2.45f, QueueAlphaDefault));

            if (enemies != null && enemies.Count > 0)
                AttachEnemyEmblems(c, enemies, "Plague_7_OmenEmblem", "plague_7_omen_emblem", 2.40f);
        }

        private void UpdatePlagueMist(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 4.50s
            float radius = Mathf.Max(2.2f, c.ArenaRadius);
            float diameter = radius * 2.0f;
            Vector3 g = c.CenterPos;
            Quaternion camRot = GetBillboardRotation(g + Vector3.up * 1.15f);

            float fadeIn = EaseOutExpo(Mathf.Clamp01(t / 0.24f));
            float fadeOut = t > (dur - 0.55f) ? Mathf.Clamp01((dur - t) / 0.55f) : 1f;
            float areaVis = fadeIn * fadeOut;

            // (0) Estilhaco do frasco (0.00 - 0.36s)
            var lVial = c.Layers[0];
            if (t <= 0.36f)
            {
                float u = t / 0.36f;
                float sc = Mathf.Lerp(0.85f, 2.75f, EaseOutExpo(u));
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lVial.T.position = g + Vector3.up * 1.15f;
                lVial.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 28f);
                lVial.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lVial, new Color(0.95f, 1.28f, 0.92f, a));
            }
            else HideLayer(lVial);

            // (1) Vortice de miasma girando no solo por 4.5s
            var lMiasma = c.Layers[1];
            float breathe = 1.0f + 0.04f * Mathf.Sin(t * 2.8f);
            lMiasma.T.position = g + Vector3.up * (GroundOffsetBase + 0.025f);
            lMiasma.T.rotation = Quaternion.Euler(90f, t * 24f, 0f);
            lMiasma.T.localScale = new Vector3(diameter * 1.04f * fadeIn * breathe, diameter * 1.04f * fadeIn * breathe, 1f);
            SetLayerColor(lMiasma, new Color(0.88f, 1.12f, 0.88f, areaVis * 0.78f));

            // (2) Mandala de solo contra-rotacionando
            var lMandala = c.Layers[2];
            lMandala.T.position = g + Vector3.up * (GroundOffsetBase + 0.008f);
            lMandala.T.rotation = Quaternion.Euler(90f, -t * 14f, 0f);
            lMandala.T.localScale = new Vector3(diameter * 0.92f * fadeIn, diameter * 0.92f * fadeIn, 1f);
            SetLayerColor(lMandala, new Color(0.96f, 0.78f, 1.18f, areaVis * 0.84f));

            // (3) Anel de pressagio pulsando
            var lOmen = c.Layers[3];
            float omenPulse = 0.96f + 0.08f * Mathf.Sin(t * 4.2f);
            lOmen.T.position = g + Vector3.up * (GroundOffsetBase + 0.016f);
            lOmen.T.rotation = Quaternion.Euler(90f, t * 32f, 0f);
            lOmen.T.localScale = new Vector3(diameter * omenPulse * fadeIn, diameter * omenPulse * fadeIn, 1f);
            SetLayerColor(lOmen, new Color(0.82f, 1.24f, 0.86f, areaVis * 0.86f));

            // (4..6) 3 wisps de caveira subindo ciclicamente dentro do raio
            for (int i = 0; i < 3; i++)
            {
                var w = c.Layers[4 + i];
                if (t >= 0.22f)
                {
                    float phase = Mathf.Repeat((t - 0.22f + w.ExtraFloat) / 1.95f, 1f);
                    float ang = (w.BaseYaw + t * 22f) * Mathf.Deg2Rad;
                    float dist = radius * 0.38f * (0.65f + 0.35f * Mathf.Sin(phase * Mathf.PI));
                    Vector3 pos = g + new Vector3(Mathf.Cos(ang) * dist, Mathf.Lerp(0.45f, 2.35f, phase), Mathf.Sin(ang) * dist);
                    float bell = Mathf.Sin(phase * Mathf.PI);
                    float sc = Mathf.Lerp(1.05f, 1.65f, phase);
                    w.T.position = pos;
                    w.T.rotation = GetBillboardRotation(pos);
                    w.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(w, new Color(0.92f, 1.15f, 0.96f, bell * areaVis * 0.72f));
                }
                else HideLayer(w);
            }

            // (7) Gotas acidas pulsando sobre o miasma
            var lAcid = c.Layers[7];
            if (t >= 0.16f)
            {
                float dropPhase = Mathf.Repeat((t - 0.16f) / 1.10f, 1f);
                float bell = Mathf.Sin(dropPhase * Mathf.PI);
                float sc = diameter * Mathf.Lerp(0.55f, 0.88f, dropPhase);
                lAcid.T.position = g + Vector3.up * Mathf.Lerp(0.45f, 1.35f, dropPhase);
                lAcid.T.rotation = GetBillboardRotation(lAcid.T.position);
                lAcid.T.localScale = new Vector3(sc * 0.55f, 1.85f, 1f);
                SetLayerColor(lAcid, new Color(0.84f, 1.28f, 0.78f, bell * areaVis * 0.82f));
            }
            else HideLayer(lAcid);

            // (8) Emblema overhead nos inimigos afetados ou fallback central
            var lFallback = c.Layers[8];
            if (c.EnemyBinds.Count > 0)
            {
                HideLayer(lFallback);
                UpdateEnemyEmblems(c, 2.40f, t, areaVis, new Color(0.94f, 1.22f, 0.88f, 1f), 0.78f);
            }
            else if (t >= 0.28f)
            {
                float inU = EaseOutBack(Mathf.Clamp01((t - 0.28f) / 0.18f));
                Vector3 headPos = g + Vector3.up * (2.45f + 0.08f * Mathf.Sin(t * 4.5f));
                float sc = 0.86f * Mathf.Clamp(inU, 0f, 1.12f);
                lFallback.T.position = headPos;
                lFallback.T.rotation = GetBillboardRotation(headPos);
                lFallback.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lFallback, new Color(0.94f, 1.22f, 0.88f, areaVis * Mathf.Clamp01(inU) * 0.92f));
            }
            else HideLayer(lFallback);
        }

        // =========================================================================
        // 3. INVOCAR ESPECTRO DO VAZIO (vaz_invocar_espectro) - 1.40s
        // =========================================================================
        private void BuildSummonSpecterLayers(ActiveVoidCast c)
        {
            // 0: specter_a1_summon_gate
            // 1: specter_b1_ground_halo
            // 2: specter_a2_portal_rift
            // 3: specter_a6_shadow_chains
            // 4: specter_a4_wraith_aura
            // 5: specter_a7_venom_sparks
            Vector3 g = c.CenterPos;
            Vector3 air = g + Vector3.up * 1.35f;

            c.Layers.Add(CreateLayer(c.Root.transform, "Specter_A1_SummonGate",   "specter_a1_summon_gate",   additive: true,  g + Vector3.up * GroundOffsetBase, QueueAddGroundDecal));
            c.Layers.Add(CreateLayer(c.Root.transform, "Specter_B1_GroundHalo",   "specter_b1_ground_halo",   additive: true,  g + Vector3.up * (GroundOffsetBase + 0.010f), QueueAddGroundRing));
            c.Layers.Add(CreateLayer(c.Root.transform, "Specter_A2_PortalRift",   "specter_a2_portal_rift",   additive: false, air, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Specter_A6_ShadowChains", "specter_a6_shadow_chains", additive: false, g + Vector3.up * 1.05f, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Specter_A4_WraithAura",   "specter_a4_wraith_aura",   additive: true,  air, QueueAddAura));
            c.Layers.Add(CreateLayer(c.Root.transform, "Specter_A7_VenomSparks",  "specter_a7_venom_sparks",  additive: true,  air, QueueAddAura));
        }

        private void UpdateSummonSpecter(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 1.40s
            Vector3 g = c.CenterPos;
            Vector3 air = g + Vector3.up * 1.35f;
            Quaternion camRot = GetBillboardRotation(air);

            // (0) Portao de invocacao no solo (0.00 - 1.40s)
            var lGate = c.Layers[0];
            float gateIn = EaseOutExpo(Mathf.Clamp01(t / 0.22f));
            float gateOut = t > (dur - 0.36f) ? Mathf.Clamp01((dur - t) / 0.36f) : 1f;
            float gateSc = Mathf.Lerp(1.6f, 3.6f, gateIn) * Mathf.Lerp(0.88f, 1f, gateOut);
            lGate.T.position = g + Vector3.up * GroundOffsetBase;
            lGate.T.rotation = Quaternion.Euler(90f, t * 48f, 0f);
            lGate.T.localScale = new Vector3(gateSc, gateSc, 1f);
            SetLayerColor(lGate, new Color(1.08f, 0.85f, 1.30f, gateIn * gateOut * 0.94f));

            // (1) Halo secundario no solo (0.06 - 1.34s)
            var lHalo = c.Layers[1];
            if (t >= 0.06f && t <= 1.34f)
            {
                float u = (t - 0.06f) / 1.28f;
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                float sc = Mathf.Lerp(1.2f, 2.85f, EaseOutQuad(Mathf.Clamp01(u * 1.6f)));
                lHalo.T.position = g + Vector3.up * (GroundOffsetBase + 0.010f);
                lHalo.T.rotation = Quaternion.Euler(90f, -t * 34f, 0f);
                lHalo.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lHalo, new Color(0.75f, 1.18f, 1.28f, a * 0.80f));
            }
            else HideLayer(lHalo);

            // (2) Fenda vertical abrindo e fechando (0.08 - 1.18s)
            var lRift = c.Layers[2];
            if (t >= 0.08f && t <= 1.18f)
            {
                float rx, ry, ra;
                if (t < 0.30f)
                {
                    float u = EaseOutExpo((t - 0.08f) / 0.22f);
                    rx = Mathf.Lerp(0.18f, 2.35f, u);
                    ry = Mathf.Lerp(1.15f, 3.15f, u);
                    ra = u;
                }
                else if (t < 0.88f)
                {
                    float u = (t - 0.30f) / 0.58f;
                    rx = 2.35f * (1f + 0.05f * Mathf.Sin(u * Mathf.PI * 2f));
                    ry = 3.15f;
                    ra = 0.96f;
                }
                else
                {
                    float u = Mathf.Clamp01((t - 0.88f) / 0.30f);
                    rx = Mathf.Lerp(2.35f, 0.06f, EaseInQuad(u));
                    ry = Mathf.Lerp(3.15f, 1.20f, EaseInQuad(u));
                    ra = 1f - u;
                }
                lRift.T.position = air;
                lRift.T.rotation = camRot;
                lRift.T.localScale = new Vector3(rx, ry, 1f);
                SetLayerColor(lRift, new Color(1.0f, 1.0f, 1.05f, ra));
            }
            else HideLayer(lRift);

            // (3) Correntes sombrias puxando o espectro para fora (0.22 - 1.08s)
            var lChains = c.Layers[3];
            if (t >= 0.22f && t <= 1.08f)
            {
                float u = (t - 0.22f) / 0.86f;
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                float sc = Mathf.Lerp(1.35f, 2.65f, EaseOutExpo(u));
                lChains.T.position = g + Vector3.up * Mathf.Lerp(0.75f, 1.35f, EaseOutQuad(u));
                lChains.T.rotation = camRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-18f, 12f, u));
                lChains.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lChains, new Color(1.0f, 0.94f, 1.12f, a * 0.92f));
            }
            else HideLayer(lChains);

            // (4) Aura espectral desabrochando (0.30 - 1.40s)
            var lAura = c.Layers[4];
            if (t >= 0.30f)
            {
                float u = (t - 0.30f) / (dur - 0.30f);
                float a = u < 0.24f ? (u / 0.24f) : (1f - (u - 0.24f) / 0.76f);
                float sc = Mathf.Lerp(1.25f, 2.95f, EaseOutExpo(u));
                lAura.T.position = air + Vector3.up * (0.22f * u);
                lAura.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 16f);
                lAura.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lAura, new Color(0.96f, 0.92f, 1.30f, a * 0.92f));
            }
            else HideLayer(lAura);

            // (5) Faiscas venenosas ascendentes (0.28 - 1.24s)
            var lSparks = c.Layers[5];
            if (t >= 0.28f && t <= 1.24f)
            {
                float u = (t - 0.28f) / 0.96f;
                float a = u < 0.16f ? (u / 0.16f) : (1f - (u - 0.16f) / 0.84f);
                float sc = Mathf.Lerp(0.95f, 2.75f, EaseOutExpo(u));
                lSparks.T.position = air + Vector3.up * (0.55f * EaseOutQuad(u));
                lSparks.T.rotation = camRot * Quaternion.Euler(0f, 0f, -20f * u);
                lSparks.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSparks, new Color(0.84f, 1.26f, 0.95f, a));
            }
            else HideLayer(lSparks);
        }

        // =========================================================================
        // 4. MALDICAO DO ABISMO (vaz_maldicao_abissal) - 2.20s
        // =========================================================================
        private void BuildAbyssalCurseLayers(ActiveVoidCast c, IList<VoidAffectedEnemy> cursedEnemies)
        {
            // 0: curse_a1_abyss_iris
            // 1: curse_a2_triad_seal
            // 2: curse_a5_mind_fracture
            // 3: curse_a6_blind_veil
            // 4: curse_a4_siphon_heart (no heroi)
            // 5: curse_a3_siphon_beam (fallback se cursedEnemies vazio)
            // 6: curse_a7_triad_emblem (fallback se cursedEnemies vazio)
            Vector3 g = c.CenterPos;
            Vector3 heroChest = (c.FollowTarget != null ? c.FollowTarget.position : c.CasterPos) + Vector3.up * 1.15f;

            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A1_AbyssIris",    "curse_a1_abyss_iris",    additive: false, g + Vector3.up * 2.85f, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A2_TriadSeal",    "curse_a2_triad_seal",    additive: true,  g + Vector3.up * GroundOffsetBase, QueueAddGroundDecal));
            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A5_MindFracture", "curse_a5_mind_fracture", additive: true,  g + Vector3.up * 1.25f, QueueAddSlashOrJet));
            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A6_BlindVeil",    "curse_a6_blind_veil",    additive: false, g + Vector3.up * 1.15f, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A4_SiphonHeart",  "curse_a4_siphon_heart",  additive: true,  heroChest, QueueAddAura));
            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A3_BeamFallback", "curse_a3_siphon_beam",   additive: true,  (g + heroChest) * 0.5f, QueueAddSlashOrJet));
            c.Layers.Add(CreateLayer(c.Root.transform, "Curse_A7_EmblemFallback","curse_a7_triad_emblem", additive: false, g + Vector3.up * 2.45f, QueueAlphaDefault));

            if (cursedEnemies != null && cursedEnemies.Count > 0)
                AttachCurseEnemies(c, cursedEnemies);
        }

        private void AttachCurseEnemies(ActiveVoidCast c, IList<VoidAffectedEnemy> enemies)
        {
            if (c == null || c.Root == null || enemies == null) return;
            int cap = Mathf.Min(enemies.Count, MaxAffectedEnemies);
            for (int i = 0; i < cap; i++)
            {
                var info = enemies[i];
                Vector3 pos = info.Target != null ? info.Target.position : info.FallbackPos;
                float gy = SampleGroundY(pos, c.GroundY);
                c.EnemyBinds.Add(new EnemyBind
                {
                    Target = info.Target,
                    LastPos = pos,
                    GroundY = gy,
                    LastGroundSamplePos = pos,
                    LastGroundSampleTime = c.Elapsed,
                    BeamLayer = CreateLayer(c.Root.transform, $"Curse_A3_SiphonBeam_{i}", "curse_a3_siphon_beam", additive: true, pos + Vector3.up * 1.10f, QueueAddSlashOrJet),
                    EmblemLayer = CreateLayer(c.Root.transform, $"Curse_A7_TriadEmblem_{i}", "curse_a7_triad_emblem", additive: false, new Vector3(pos.x, gy + 2.45f, pos.z), QueueAlphaDefault)
                });
            }
        }

        private void UpdateAbyssalCurse(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 2.20s
            float radius = Mathf.Max(2.5f, c.ArenaRadius);
            float diameter = radius * 2.0f;
            Vector3 g = c.CenterPos;
            Vector3 heroPos = c.FollowTarget != null ? c.FollowTarget.position : c.CasterPos;
            Vector3 heroChest = heroPos + Vector3.up * 1.15f;

            float fadeIn = EaseOutExpo(Mathf.Clamp01(t / 0.22f));
            float fadeOut = t > (dur - 0.42f) ? Mathf.Clamp01((dur - t) / 0.42f) : 1f;
            float vis = fadeIn * fadeOut;

            // (0) Iris do abismo abrindo sobre a area (0.00 - 1.98s)
            var lIris = c.Layers[0];
            if (t <= 1.98f)
            {
                float openX = EaseOutExpo(Mathf.Clamp01(t / 0.22f));
                float openY = t < 0.22f ? EaseOutExpo(t / 0.22f) : (t > 1.62f ? 1f - EaseInQuad(Mathf.Clamp01((t - 1.62f) / 0.36f)) : 1f);
                Vector3 irisPos = g + Vector3.up * (2.85f + 0.08f * Mathf.Sin(t * 3.5f));
                lIris.T.position = irisPos;
                lIris.T.rotation = GetBillboardRotation(irisPos);
                lIris.T.localScale = new Vector3(Mathf.Lerp(0.8f, 3.35f, openX), Mathf.Lerp(0.10f, 2.25f, openY), 1f);
                SetLayerColor(lIris, new Color(1.08f, 0.88f, 1.18f, Mathf.Clamp01(openY) * 0.96f));
            }
            else HideLayer(lIris);

            // (1) Selo da triade no solo (0.00 - 2.20s)
            var lSeal = c.Layers[1];
            lSeal.T.position = g + Vector3.up * GroundOffsetBase;
            lSeal.T.rotation = Quaternion.Euler(90f, t * 26f, 0f);
            lSeal.T.localScale = new Vector3(diameter * fadeIn, diameter * fadeIn, 1f);
            SetLayerColor(lSeal, new Color(1.16f, 0.72f, 1.24f, vis * 0.90f));

            // (2) Fratura mental irradiando (0.14 - 0.96s)
            var lMind = c.Layers[2];
            if (t >= 0.14f && t <= 0.96f)
            {
                float u = (t - 0.14f) / 0.82f;
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                float sc = Mathf.Lerp(1.1f, 3.6f, EaseOutExpo(u));
                Vector3 mp = g + Vector3.up * 1.25f;
                lMind.T.position = mp;
                lMind.T.rotation = GetBillboardRotation(mp) * Quaternion.Euler(0f, 0f, u * 22f);
                lMind.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lMind, new Color(1.24f, 0.80f, 1.28f, a));
            }
            else HideLayer(lMind);

            // (3) Veu da cegueira envolvendo os alvos (0.18 - 1.90s)
            var lVeil = c.Layers[3];
            if (t >= 0.18f && t <= 1.90f)
            {
                float u = (t - 0.18f) / 1.72f;
                float a = u < 0.18f ? (u / 0.18f) : (1f - Mathf.Clamp01((u - 0.72f) / 0.28f));
                float sc = Mathf.Lerp(radius * 0.95f, radius * 1.48f, EaseOutQuad(u));
                Vector3 vp = g + Vector3.up * (1.15f + 0.12f * Mathf.Sin(t * 3.1f));
                lVeil.T.position = vp;
                lVeil.T.rotation = GetBillboardRotation(vp) * Quaternion.Euler(0f, 0f, -10f * u);
                lVeil.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lVeil, new Color(0.88f, 0.72f, 1.05f, a * 0.72f));
            }
            else HideLayer(lVeil);

            // (4) Coracao de sifao no heroi (0.20 - 2.15s)
            var lHeart = c.Layers[4];
            if (t >= 0.20f && t <= 2.15f)
            {
                float u = (t - 0.20f) / 1.95f;
                float a = u < 0.14f ? (u / 0.14f) : (1f - Mathf.Clamp01((u - 0.78f) / 0.22f));
                float beat = 1.0f + 0.18f * Mathf.Abs(Mathf.Sin(t * 9.5f));
                lHeart.T.position = heroChest;
                lHeart.T.rotation = GetBillboardRotation(heroChest);
                lHeart.T.localScale = new Vector3(1.55f * beat, 1.55f * beat, 1f);
                SetLayerColor(lHeart, new Color(1.32f, 0.65f, 1.12f, a * 0.95f));
            }
            else HideLayer(lHeart);

            // (5/6 ou lista de inimigos) Filamentos curse_a3_siphon_beam ligando cada inimigo ao heroi + emblema overhead
            var lBeamFb = c.Layers[5];
            var lEmblemFb = c.Layers[6];
            if (c.EnemyBinds.Count > 0)
            {
                HideLayer(lBeamFb);
                HideLayer(lEmblemFb);

                float beamPulse = 0.62f + 0.18f * Mathf.Sin(t * 14f);
                float beamIn = EaseOutExpo(Mathf.Clamp01((t - 0.18f) / 0.14f));
                float beamAlpha = t >= 0.18f ? beamIn * fadeOut * 0.94f : 0f;

                for (int i = 0; i < c.EnemyBinds.Count; i++)
                {
                    var eb = c.EnemyBinds[i];
                    if (eb.Target != null) eb.LastPos = eb.Target.position;
                    Vector3 enemyChest = eb.LastPos + Vector3.up * 1.10f;

                    if (beamAlpha > 0.004f)
                    {
                        PositionHorizontalBeam(eb.BeamLayer, enemyChest, heroChest, beamPulse);
                        SetLayerColor(eb.BeamLayer, new Color(1.28f, 0.62f, 1.14f, beamAlpha));
                    }
                    else HideLayer(eb.BeamLayer);

                    float gy = SampleEnemyGroundYThrottled(eb, t);
                    Vector3 headPos = new Vector3(eb.LastPos.x, gy + 2.45f + 0.06f * Mathf.Sin(t * 5f + i), eb.LastPos.z);
                    float eSc = 0.80f * Mathf.Clamp(fadeIn, 0f, 1f);
                    eb.EmblemLayer.T.position = headPos;
                    eb.EmblemLayer.T.rotation = GetBillboardRotation(headPos);
                    eb.EmblemLayer.T.localScale = new Vector3(eSc, eSc, 1f);
                    SetLayerColor(eb.EmblemLayer, new Color(1.22f, 0.78f, 1.24f, vis * 0.96f));
                }
            }
            else
            {
                if (t >= 0.18f)
                {
                    float beamIn = EaseOutExpo(Mathf.Clamp01((t - 0.18f) / 0.14f));
                    PositionHorizontalBeam(lBeamFb, g + Vector3.up * 1.10f, heroChest, 0.68f);
                    SetLayerColor(lBeamFb, new Color(1.28f, 0.62f, 1.14f, beamIn * fadeOut * 0.90f));
                }
                else HideLayer(lBeamFb);

                Vector3 headPos = g + Vector3.up * (2.45f + 0.06f * Mathf.Sin(t * 5f));
                lEmblemFb.T.position = headPos;
                lEmblemFb.T.rotation = GetBillboardRotation(headPos);
                lEmblemFb.T.localScale = new Vector3(0.86f * fadeIn, 0.86f * fadeIn, 1f);
                SetLayerColor(lEmblemFb, new Color(1.22f, 0.78f, 1.24f, vis * 0.94f));
            }
        }

        // =========================================================================
        // 5. CHUVA DE METEOROS SOMBRIOS (vaz_chuva_meteoros) - 2.15s
        //    4 ondas escalonadas: 0.18s, 0.50s, 0.82s, 1.14s
        // =========================================================================
        private void BuildDarkMeteorRainLayers(ActiveVoidCast c)
        {
            // 0: meteor_a3_sky_rift
            Vector3 g = c.CenterPos;
            float radius = Mathf.Max(2.5f, c.ArenaRadius);

            c.Layers.Add(CreateLayer(c.Root.transform, "Meteor_A3_SkyRift", "meteor_a3_sky_rift", additive: false, g + Vector3.up * 6.8f, QueueAlphaDefault));

            float[] waveTimes = { 0.18f, 0.50f, 0.82f, 1.14f };
            for (int w = 0; w < 4; w++)
            {
                Vector3 offset;
                float scale;
                if (w < 3)
                {
                    float ang = (w * 120f + 22f) * Mathf.Deg2Rad;
                    float dist = radius * 0.48f;
                    offset = new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                    scale = 1.0f;
                }
                else
                {
                    offset = new Vector3(radius * 0.06f, 0f, -radius * 0.04f);
                    scale = 1.25f;
                }

                Vector3 impactPos = g + offset;
                impactPos.y = SampleGroundY(impactPos, c.GroundY);
                Vector3 skyStart = impactPos + new Vector3(-3.4f, 8.2f, 1.6f);

                c.Meteors.Add(new MeteorSlot
                {
                    ImpactGroundPos = impactPos,
                    SkyStartPos = skyStart,
                    WaveTime = waveTimes[w],
                    Scale = scale,
                    Reticle = CreateLayer(c.Root.transform, $"Meteor_{w}_A1_Reticle", "meteor_a1_target_reticle", additive: true, impactPos + Vector3.up * GroundOffsetBase, QueueAddGroundDecal),
                    Comet = CreateLayer(c.Root.transform, $"Meteor_{w}_A2_Comet", "meteor_a2_obsidian_comet", additive: false, skyStart, QueueAlphaDefault),
                    ImpactFlash = CreateLayer(c.Root.transform, $"Meteor_{w}_A4_Flash", "meteor_a4_impact_flash", additive: true, impactPos + Vector3.up * 1.15f, QueueAddImpactFlash),
                    CraterOrPillar = CreateLayer(c.Root.transform, $"Meteor_{w}_A5_Crater", "meteor_a5_crater_decal", additive: false, impactPos + Vector3.up * (GroundOffsetBase + 0.006f * (w + 1)), QueueAlphaGroundDecal),
                    ShockRing = CreateLayer(c.Root.transform, $"Meteor_{w}_A6_ShockRing", "meteor_a6_shockwave_ring", additive: true, impactPos + Vector3.up * (GroundOffsetBase + 0.022f), QueueAddGroundRing),
                    Shards = CreateLayer(c.Root.transform, $"Meteor_{w}_A7_Shards", "meteor_a7_debris_shards", additive: false, impactPos + Vector3.up * 1.10f, QueueAlphaDefault)
                });
            }
        }

        private void UpdateDarkMeteorRain(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            Vector3 g = c.CenterPos;

            // (0) Fenda celeste acima da area (0.00 - 1.92s)
            var lSky = c.Layers[0];
            if (t <= 1.92f)
            {
                float inU = EaseOutExpo(Mathf.Clamp01(t / 0.22f));
                float outU = t > 1.48f ? Mathf.Clamp01((t - 1.48f) / 0.44f) : 0f;
                Vector3 skyPos = g + new Vector3(-1.4f, 6.8f, 0.8f);
                lSky.T.position = skyPos;
                lSky.T.rotation = GetBillboardRotation(skyPos);
                lSky.T.localScale = new Vector3(Mathf.Lerp(1.6f, 5.4f, inU), Mathf.Lerp(0.6f, 2.8f, inU) * (1f - outU * 0.65f), 1f);
                SetLayerColor(lSky, new Color(1.06f, 0.82f, 1.18f, inU * (1f - outU) * 0.94f));
            }
            else HideLayer(lSky);

            // 4 ondas escalonadas de meteoros
            for (int w = 0; w < c.Meteors.Count; w++)
            {
                var m = c.Meteors[w];
                float impactT = m.WaveTime + 0.14f;
                float reticleStart = Mathf.Max(0f, m.WaveTime - 0.18f);
                float fallStart = Mathf.Max(0f, m.WaveTime - 0.08f);

                // Reticulo de mira no solo (antes do impacto)
                if (t >= reticleStart && t <= impactT + 0.06f)
                {
                    float u = Mathf.Clamp01((t - reticleStart) / Mathf.Max(0.08f, impactT - reticleStart));
                    float sc = Mathf.Lerp(3.2f, 1.95f, EaseOutQuad(u)) * m.Scale;
                    float a = t <= impactT ? (0.35f + 0.65f * u) : (1f - (t - impactT) / 0.06f);
                    m.Reticle.T.position = m.ImpactGroundPos + Vector3.up * GroundOffsetBase;
                    m.Reticle.T.rotation = Quaternion.Euler(90f, t * 75f + w * 45f, 0f);
                    m.Reticle.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.Reticle, new Color(1.25f, 0.62f, 1.28f, a * 0.92f));
                }
                else HideLayer(m.Reticle);

                // Cometa de obsidiana descendo diagonal
                if (t >= fallStart && t <= impactT + 0.04f)
                {
                    float u = Mathf.Clamp01((t - fallStart) / Mathf.Max(0.06f, impactT - fallStart));
                    Vector3 pos = Vector3.Lerp(m.SkyStartPos, m.ImpactGroundPos + Vector3.up * 0.45f, EaseInQuad(u));
                    float sc = Mathf.Lerp(1.65f, 2.35f, u) * m.Scale;
                    float a = t <= impactT ? Mathf.Clamp01(u * 4f) : (1f - (t - impactT) / 0.04f);
                    m.Comet.T.position = pos;
                    m.Comet.T.rotation = GetBillboardRotation(pos) * Quaternion.Euler(0f, 0f, -12f);
                    m.Comet.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.Comet, new Color(1.12f, 0.92f, 1.20f, a));
                }
                else HideLayer(m.Comet);

                // Flash de impacto
                float it = t - impactT;
                if (it >= 0f && it <= 0.24f)
                {
                    float u = it / 0.24f;
                    float bell = Mathf.Sin(u * Mathf.PI);
                    float sc = Mathf.Lerp(1.1f, 3.6f, EaseOutExpo(u)) * m.Scale;
                    Vector3 fp = m.ImpactGroundPos + Vector3.up * 1.15f;
                    m.ImpactFlash.T.position = fp;
                    m.ImpactFlash.T.rotation = GetBillboardRotation(fp) * Quaternion.Euler(0f, 0f, w * 24f + u * 18f);
                    m.ImpactFlash.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.ImpactFlash, new Color(1.38f, 0.92f, 1.35f, bell));
                }
                else HideLayer(m.ImpactFlash);

                // Cratera no solo
                if (it >= 0f && it <= 0.95f)
                {
                    float inU = EaseOutExpo(Mathf.Clamp01(it / 0.08f));
                    float outU = it > 0.45f ? Mathf.Clamp01((it - 0.45f) / 0.50f) : 0f;
                    float sc = Mathf.Lerp(1.6f, 3.1f, inU) * m.Scale;
                    m.CraterOrPillar.T.position = m.ImpactGroundPos + Vector3.up * (GroundOffsetBase + 0.006f * (w + 1));
                    m.CraterOrPillar.T.rotation = Quaternion.Euler(90f, w * 71f, 0f);
                    m.CraterOrPillar.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.CraterOrPillar, new Color(1.0f, 0.88f, 1.06f, inU * (1f - outU) * 0.94f));
                }
                else HideLayer(m.CraterOrPillar);

                // Onda de choque no solo
                if (it >= 0f && it <= 0.48f)
                {
                    float u = it / 0.48f;
                    float sc = Mathf.Lerp(1.2f, 4.6f, EaseOutExpo(u)) * m.Scale;
                    float a = u < 0.16f ? (u / 0.16f) : (1f - (u - 0.16f) / 0.84f);
                    m.ShockRing.T.position = m.ImpactGroundPos + Vector3.up * (GroundOffsetBase + 0.022f);
                    m.ShockRing.T.rotation = Quaternion.Euler(90f, w * 40f + u * 25f, 0f);
                    m.ShockRing.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.ShockRing, new Color(1.22f, 0.72f, 1.32f, a * 0.95f));
                }
                else HideLayer(m.ShockRing);

                // Estilhacos de detritos
                if (it >= 0f && it <= 0.62f)
                {
                    float u = it / 0.62f;
                    float a = u < 0.15f ? (u / 0.15f) : (1f - (u - 0.15f) / 0.85f);
                    float sc = Mathf.Lerp(1.0f, 3.0f, EaseOutExpo(u)) * m.Scale;
                    Vector3 sp = m.ImpactGroundPos + Vector3.up * Mathf.Lerp(0.55f, 2.05f, EaseOutQuad(u));
                    m.Shards.T.position = sp;
                    m.Shards.T.rotation = GetBillboardRotation(sp) * Quaternion.Euler(0f, 0f, u * 16f - w * 14f);
                    m.Shards.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.Shards, new Color(1.02f, 0.90f, 1.12f, a * 0.92f));
                }
                else HideLayer(m.Shards);
            }
        }

        // =========================================================================
        // 6. SINGULARIDADE: BURACO NEGRO (vaz_buraco_negro) - 4.20s
        // =========================================================================
        private void BuildBlackHoleSingularityLayers(ActiveVoidCast c)
        {
            // 0: singularity_a5_ground_well
            // 1: singularity_a1_event_horizon
            // 2: singularity_a2_accretion_disk
            // 3: singularity_a3_lensing_halo
            // 4: singularity_a4_infall_spirals
            // 5: singularity_a6_pulse_wave
            // 6: singularity_a7_slow_tether
            Vector3 g = c.CenterPos;
            Vector3 core = g + Vector3.up * 1.65f;

            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A5_GroundWell",    "singularity_a5_ground_well",    additive: true,  g + Vector3.up * GroundOffsetBase, QueueAddGroundDecal));
            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A1_EventHorizon",  "singularity_a1_event_horizon",  additive: false, core, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A2_AccretionDisk", "singularity_a2_accretion_disk", additive: true,  core, QueueAddAura));
            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A3_LensingHalo",   "singularity_a3_lensing_halo",   additive: true,  core, QueueAddAura));
            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A4_InfallSpirals", "singularity_a4_infall_spirals", additive: true,  g + Vector3.up * (GroundOffsetBase + 0.014f), QueueAddGroundRing));
            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A6_PulseWave",     "singularity_a6_pulse_wave",     additive: true,  g + Vector3.up * (GroundOffsetBase + 0.022f), QueueAddGroundRing));
            c.Layers.Add(CreateLayer(c.Root.transform, "Singularity_A7_SlowTether",    "singularity_a7_slow_tether",    additive: true,  g + Vector3.up * (GroundOffsetBase + 0.018f), QueueAddGroundRing));
        }

        private void UpdateBlackHoleSingularity(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            float dur = c.Duration; // 4.20s
            float radius = Mathf.Max(3.0f, c.ArenaRadius);
            float diameter = radius * 2.0f;
            Vector3 g = c.CenterPos;
            Vector3 core = g + Vector3.up * 1.65f;
            Quaternion camRot = GetBillboardRotation(core);

            float fadeIn = EaseOutExpo(Mathf.Clamp01(t / 0.28f));
            float fadeOut = t > (dur - 0.50f) ? Mathf.Clamp01((dur - t) / 0.50f) : 1f;
            float vis = fadeIn * fadeOut;
            float collapseSc = t > (dur - 0.50f) ? Mathf.Lerp(1f, 0.15f, EaseInQuad(1f - fadeOut)) : 1f;

            // (0) Poco gravitacional no solo
            var lWell = c.Layers[0];
            lWell.T.position = g + Vector3.up * GroundOffsetBase;
            lWell.T.rotation = Quaternion.Euler(90f, -t * 36f, 0f);
            lWell.T.localScale = new Vector3(diameter * fadeIn * collapseSc, diameter * fadeIn * collapseSc, 1f);
            SetLayerColor(lWell, new Color(1.06f, 0.72f, 1.32f, vis * 0.90f));

            // (1) Horizonte de eventos negro (alpha-blend para contraste negativo)
            var lCore = c.Layers[1];
            float breathe = 1.0f + 0.05f * Mathf.Sin(t * 5.2f);
            float coreSc = 2.85f * fadeIn * collapseSc * breathe;
            lCore.T.position = core;
            lCore.T.rotation = camRot * Quaternion.Euler(0f, 0f, -t * 18f);
            lCore.T.localScale = new Vector3(coreSc, coreSc, 1f);
            SetLayerColor(lCore, new Color(1f, 1f, 1f, vis * 0.98f));

            // (2) Disco de acrecao girando rapido
            var lDisk = c.Layers[2];
            lDisk.T.position = core;
            lDisk.T.rotation = camRot * Quaternion.Euler(18f, 0f, t * 92f);
            float diskSc = 4.35f * fadeIn * collapseSc;
            lDisk.T.localScale = new Vector3(diskSc, diskSc * 0.62f, 1f);
            SetLayerColor(lDisk, new Color(1.25f, 0.78f, 1.38f, vis * 0.94f));

            // (3) Halo de lente gravitacional
            var lHalo = c.Layers[3];
            float haloSc = 3.85f * fadeIn * collapseSc * (1f + 0.06f * Mathf.Sin(t * 3.8f));
            lHalo.T.position = core;
            lHalo.T.rotation = camRot * Quaternion.Euler(0f, 0f, -t * 28f);
            lHalo.T.localScale = new Vector3(haloSc, haloSc, 1f);
            SetLayerColor(lHalo, new Color(1.12f, 0.85f, 1.34f, vis * 0.86f));

            // (4) Espirais de queda ciclicas puxando para o centro
            var lSpirals = c.Layers[4];
            float spPhase = Mathf.Repeat(t / 0.84f, 1f);
            float spBell = Mathf.Sin(spPhase * Mathf.PI);
            float spSc = diameter * Mathf.Lerp(1.02f, 0.24f, EaseInQuad(spPhase)) * collapseSc;
            lSpirals.T.position = g + Vector3.up * (GroundOffsetBase + 0.014f);
            lSpirals.T.rotation = Quaternion.Euler(90f, -t * 95f, 0f);
            lSpirals.T.localScale = new Vector3(spSc, spSc, 1f);
            SetLayerColor(lSpirals, new Color(1.08f, 0.68f, 1.34f, spBell * vis * 0.88f));

            // (5) Pulsos periodicos a cada 0.70s
            var lPulse = c.Layers[5];
            float pPhase = Mathf.Repeat(t / 0.70f, 1f);
            if (pPhase <= 0.65f)
            {
                float pu = pPhase / 0.65f;
                float pSc = diameter * Mathf.Lerp(0.18f, 1.05f, EaseOutExpo(pu));
                float pA = pu < 0.16f ? (pu / 0.16f) : (1f - (pu - 0.16f) / 0.84f);
                lPulse.T.position = g + Vector3.up * (GroundOffsetBase + 0.022f);
                lPulse.T.rotation = Quaternion.Euler(90f, t * 24f, 0f);
                lPulse.T.localScale = new Vector3(pSc, pSc, 1f);
                SetLayerColor(lPulse, new Color(1.24f, 0.72f, 1.36f, pA * vis * 0.90f));
            }
            else HideLayer(lPulse);

            // (6) Filamentos de lentidao no raio
            var lTether = c.Layers[6];
            lTether.T.position = g + Vector3.up * (GroundOffsetBase + 0.018f);
            lTether.T.rotation = Quaternion.Euler(90f, t * 22f, 0f);
            lTether.T.localScale = new Vector3(diameter * 0.94f * fadeIn * collapseSc, diameter * 0.94f * fadeIn * collapseSc, 1f);
            SetLayerColor(lTether, new Color(0.95f, 0.72f, 1.28f, vis * 0.78f));
        }

        // =========================================================================
        // 7. ECLIPSE DO BURACO NEGRO SUPREMO (vaz_colapso_apocalipse) - 5.80s (4 Atos)
        // =========================================================================
        private void BuildSupremeEclipseLayers(ActiveVoidCast c, IList<VoidAffectedEnemy> enemies)
        {
            // Indices fixos da arena:
            // 0:  eclipse_a5_apocalypse_seal
            // 1:  eclipse_b5_abyss_fissure
            // 2:  eclipse_b7_stun_sigil
            // 3:  eclipse_a1_supreme_core
            // 4:  eclipse_a2_corona_rays
            // 5:  eclipse_a3_accretion_vortex
            // 6:  eclipse_a4_relativistic_jet
            // 7:  eclipse_a6_rift_lightning
            // 8:  eclipse_b3_specter_portal (esq)
            // 9:  eclipse_b3_specter_portal (dir)
            // 10: eclipse_b6_plague_surge
            // 11: eclipse_a7_implosion_flash
            Vector3 g = c.CenterPos;
            float radius = Mathf.Max(4.0f, c.ArenaRadius);
            Vector3 core = g + Vector3.up * 2.35f;

            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A5_ApocalypseSeal",  "eclipse_a5_apocalypse_seal",  additive: true,  g + Vector3.up * GroundOffsetBase, QueueAddGroundDecal, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_B5_AbyssFissure",    "eclipse_b5_abyss_fissure",    additive: true,  g + Vector3.up * (GroundOffsetBase + 0.010f), QueueAddGroundDecal, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_B7_StunSigil",       "eclipse_b7_stun_sigil",       additive: true,  g + Vector3.up * (GroundOffsetBase + 0.018f), QueueAddGroundRing, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A1_SupremeCore",     "eclipse_a1_supreme_core",     additive: false, core, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A2_CoronaRays",      "eclipse_a2_corona_rays",      additive: true,  core, QueueAddAura, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A3_AccretionVortex", "eclipse_a3_accretion_vortex", additive: true,  core, QueueAddAura, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A4_RelativisticJet", "eclipse_a4_relativistic_jet", additive: true,  g + Vector3.up * 3.85f, QueueAddSlashOrJet, MaxEclipseEnergyAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A6_RiftLightning",   "eclipse_a6_rift_lightning",   additive: true,  core, QueueAddSlashOrJet, MaxEclipseEnergyAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_B3_PortalLeft",      "eclipse_b3_specter_portal",   additive: false, g + Vector3.left * (radius * 0.42f) + Vector3.up * 1.45f, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_B3_PortalRight",     "eclipse_b3_specter_portal",   additive: false, g + Vector3.right * (radius * 0.42f) + Vector3.up * 1.45f, QueueAlphaDefault));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_B6_PlagueSurge",     "eclipse_b6_plague_surge",     additive: true,  g + Vector3.up * (GroundOffsetBase + 0.026f), QueueAddGroundRing, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha));
            c.Layers.Add(CreateLayer(c.Root.transform, "Eclipse_A7_ImplosionFlash",  "eclipse_a7_implosion_flash",  additive: true,  core, QueueAddImpactFlash, MaxEclipseFlashAdditivePeakRgb, MaxEclipseAdditiveAlpha));

            // Ato II: 5 meteoros apocalipticos (0.65s, 1.35s, 2.05s, 2.75s, 3.45s)
            float[] waveTimes = { 0.65f, 1.35f, 2.05f, 2.75f, 3.45f };
            for (int w = 0; w < 5; w++)
            {
                Vector3 strikePos = g;
                if (w < 4)
                {
                    float ang = (w * 90f + 30f) * Mathf.Deg2Rad;
                    float dist = radius * 0.46f;
                    strikePos = g + new Vector3(Mathf.Cos(ang) * dist, 0f, Mathf.Sin(ang) * dist);
                }
                strikePos.y = SampleGroundY(strikePos, c.GroundY);
                Vector3 skyStart = strikePos + new Vector3(-3.8f, 9.6f, 1.8f);

                c.Meteors.Add(new MeteorSlot
                {
                    ImpactGroundPos = strikePos,
                    SkyStartPos = skyStart,
                    WaveTime = waveTimes[w],
                    Scale = w == 4 ? 1.45f : 1.05f,
                    Comet = CreateLayer(c.Root.transform, $"Eclipse_B1_Meteor_{w}", "eclipse_b1_apoc_meteor", additive: false, skyStart, QueueAlphaDefault),
                    CraterOrPillar = CreateLayer(c.Root.transform, $"Eclipse_B2_Pillar_{w}", "eclipse_b2_meteor_pillar", additive: true, strikePos + Vector3.up * 2.8f, QueueAddSlashOrJet, MaxEclipseEnergyAdditivePeakRgb, MaxEclipseAdditiveAlpha),
                    ShockRing = CreateLayer(c.Root.transform, $"Eclipse_B4_GravityCrush_{w}", "eclipse_b4_gravity_crush", additive: true, strikePos + Vector3.up * (GroundOffsetBase + 0.030f), QueueAddGroundRing, MaxEclipseBaseAdditivePeakRgb, MaxEclipseAdditiveAlpha),
                    Shards = CreateLayer(c.Root.transform, $"Eclipse_B8_VoidShards_{w}", "eclipse_b8_void_shards", additive: false, strikePos + Vector3.up * 1.45f, QueueAlphaDefault)
                });
            }

            if (enemies != null && enemies.Count > 0)
                AttachEnemyEmblems(c, enemies, "Eclipse_UI7_StunEmblem", "eclipse_ui7_stun_emblem", 2.65f);
        }

        private void UpdateSupremeEclipse(ActiveVoidCast c)
        {
            float t = c.Elapsed;
            float radius = Mathf.Max(4.0f, c.ArenaRadius);
            float diameter = radius * 2.0f;
            Vector3 g = c.CenterPos;
            Vector3 core = g + Vector3.up * 2.35f;
            Quaternion camRot = GetBillboardRotation(core);

            // Ato II: notifica os 5 meteoros apocalipticos na HUD (0..4)
            for (int w = 0; w < c.Meteors.Count; w++)
            {
                if (t >= c.Meteors[w].WaveTime && w > c.LastEclipseMeteorTriggered)
                {
                    for (int n = c.LastEclipseMeteorTriggered + 1; n <= w; n++)
                        CompactSceneVitalsAndClassBarHud.NotifyVoidEclipseMeteor(n);
                    c.LastEclipseMeteorTriggered = w;
                }
            }

            // Ato IV: sweep de fechamento na HUD com duracao resolvida dos espectros
            if (!c.EclipseClosingSweepTriggered && t >= 4.95f)
            {
                c.EclipseClosingSweepTriggered = true;
                float resolvedSpecterDur = c.SpecterDurationSeconds > 0f
                    ? c.SpecterDurationSeconds
                    : VoidSpecterSummonRules.ResolveDurationSeconds(false);
                CompactSceneVitalsAndClassBarHud.TriggerVoidEclipseClosingSweep(resolvedSpecterDur);
            }

            // --- ATO I (0.00s - 5.20s) ---
            float act1In = EaseOutExpo(Mathf.Clamp01(t / 0.24f));
            float act1Out = t > 4.45f ? Mathf.Clamp01((5.20f - t) / 0.75f) : 1f;
            float act1Vis = act1In * Mathf.Clamp01(act1Out);

            // (0) Selo do apocalipse
            var lSeal = c.Layers[0];
            if (act1Vis > 0.004f)
            {
                lSeal.T.position = g + Vector3.up * GroundOffsetBase;
                lSeal.T.rotation = Quaternion.Euler(90f, t * 10f, 0f);
                lSeal.T.localScale = new Vector3(diameter * act1In, diameter * act1In, 1f);
                SetLayerColor(lSeal, new Color(0.73f, 0.45f, 0.82f, act1Vis * 0.74f));
            }
            else HideLayer(lSeal);

            // (1) Fissura abissal no solo
            var lFiss = c.Layers[1];
            if (t >= 0.12f && act1Vis > 0.004f)
            {
                float fIn = EaseOutExpo(Mathf.Clamp01((t - 0.12f) / 0.35f));
                lFiss.T.position = g + Vector3.up * (GroundOffsetBase + 0.010f);
                lFiss.T.rotation = Quaternion.Euler(90f, -t * 7f, 0f);
                lFiss.T.localScale = new Vector3(diameter * 0.84f * fIn, diameter * 0.84f * fIn, 1f);
                SetLayerColor(lFiss, new Color(0.79f, 0.42f, 0.82f, act1Vis * fIn * 0.74f));
            }
            else HideLayer(lFiss);

            // (2) Sigilo de atordoamento no solo
            var lStunSigil = c.Layers[2];
            if (t >= 0.08f && act1Vis > 0.004f)
            {
                float sIn = EaseOutExpo(Mathf.Clamp01((t - 0.08f) / 0.25f));
                float pulse = 1.0f + 0.05f * Mathf.Sin(t * 6.5f);
                lStunSigil.T.position = g + Vector3.up * (GroundOffsetBase + 0.018f);
                lStunSigil.T.rotation = Quaternion.Euler(90f, t * 24f, 0f);
                lStunSigil.T.localScale = new Vector3(diameter * 0.64f * sIn * pulse, diameter * 0.64f * sIn * pulse, 1f);
                SetLayerColor(lStunSigil, new Color(0.82f, 0.54f, 0.78f, act1Vis * sIn * 0.74f));
            }
            else HideLayer(lStunSigil);

            // (3) Nucleo negro supremo (billboard alpha-blend)
            var lCore = c.Layers[3];
            if (act1Vis > 0.004f)
            {
                float coreBeat = 1.0f + 0.08f * Mathf.Sin(t * 5.8f);
                float cSc = 4.10f * act1In * coreBeat * Mathf.Lerp(0.32f, 1f, Mathf.Clamp01(act1Out));
                lCore.T.position = core;
                lCore.T.rotation = camRot * Quaternion.Euler(0f, 0f, -t * 16f);
                lCore.T.localScale = new Vector3(cSc, cSc, 1f);
                SetLayerColor(lCore, new Color(1f, 1f, 1f, act1Vis * 0.99f));
            }
            else HideLayer(lCore);

            // (4) Raios da corona
            var lCorona = c.Layers[4];
            if (act1Vis > 0.004f)
            {
                float rSc = 6.20f * act1In * (1f + 0.06f * Mathf.Sin(t * 3.4f));
                lCorona.T.position = core;
                lCorona.T.rotation = camRot * Quaternion.Euler(0f, 0f, t * 18f);
                lCorona.T.localScale = new Vector3(rSc, rSc, 1f);
                SetLayerColor(lCorona, new Color(0.72f, 0.43f, 0.82f, act1Vis * 0.74f));
            }
            else HideLayer(lCorona);

            // (5) Vortice de acrecao
            var lVortex = c.Layers[5];
            if (act1Vis > 0.004f)
            {
                float vSc = 5.45f * act1In;
                lVortex.T.position = core;
                lVortex.T.rotation = camRot * Quaternion.Euler(0f, 0f, -t * 72f);
                lVortex.T.localScale = new Vector3(vSc, vSc * 0.68f, 1f);
                SetLayerColor(lVortex, new Color(0.79f, 0.50f, 0.82f, act1Vis * 0.74f));
            }
            else HideLayer(lVortex);

            // (6) Jato relativistico vertical
            var lJet = c.Layers[6];
            if (t >= 0.06f && t <= 4.70f)
            {
                float jIn = EaseOutExpo(Mathf.Clamp01((t - 0.06f) / 0.20f));
                float jOut = t > 4.20f ? Mathf.Clamp01((4.70f - t) / 0.50f) : 1f;
                float jWidth = 2.85f * jIn * (0.90f + 0.14f * Mathf.Sin(t * 14f));
                Vector3 jp = g + Vector3.up * 3.85f;
                lJet.T.position = jp;
                lJet.T.rotation = GetBillboardRotation(jp);
                lJet.T.localScale = new Vector3(jWidth, 8.8f * jIn, 1f);
                SetLayerColor(lJet, new Color(0.79f, 0.50f, 0.86f, jIn * jOut * 0.74f));
            }
            else HideLayer(lJet);

            // (7) Relampagos da fenda
            var lBolt = c.Layers[7];
            if (t >= 0.10f && t <= 4.85f)
            {
                float flicker = 0.55f + 0.45f * Mathf.Abs(Mathf.Sin(t * 19f));
                lBolt.T.position = core;
                lBolt.T.rotation = camRot * Quaternion.Euler(0f, 0f, Mathf.Floor(t * 10f) * 37f);
                lBolt.T.localScale = new Vector3(5.6f * act1In, 5.6f * act1In, 1f);
                SetLayerColor(lBolt, new Color(0.78f, 0.46f, 0.86f, act1Vis * flicker * 0.72f));
            }
            else HideLayer(lBolt);

            // Emblemas stun overhead nos inimigos afetados
            UpdateEnemyEmblems(c, 2.65f, t, act1Vis, new Color(1.22f, 0.88f, 1.32f, 1f), 0.88f);

            // --- ATO II: 5 METEOROS APOCALIPTICOS ---
            for (int w = 0; w < c.Meteors.Count; w++)
            {
                var m = c.Meteors[w];
                float impactT = m.WaveTime + 0.16f;
                float fallStart = Mathf.Max(0f, m.WaveTime - 0.18f);

                // Meteoro apocaliptico descendo
                if (t >= fallStart && t <= impactT + 0.04f)
                {
                    float u = Mathf.Clamp01((t - fallStart) / Mathf.Max(0.08f, impactT - fallStart));
                    Vector3 pos = Vector3.Lerp(m.SkyStartPos, m.ImpactGroundPos + Vector3.up * 0.55f, EaseInQuad(u));
                    float sc = Mathf.Lerp(2.1f, 3.0f, u) * m.Scale;
                    float a = t <= impactT ? Mathf.Clamp01(u * 3.5f) : (1f - (t - impactT) / 0.04f);
                    m.Comet.T.position = pos;
                    m.Comet.T.rotation = GetBillboardRotation(pos) * Quaternion.Euler(0f, 0f, -10f);
                    m.Comet.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.Comet, new Color(1.18f, 0.82f, 1.28f, a));
                }
                else HideLayer(m.Comet);

                float it = t - impactT;
                // Pilar de impacto
                if (it >= 0f && it <= 0.58f)
                {
                    float u = it / 0.58f;
                    float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                    float width = Mathf.Lerp(2.8f, 1.2f, u) * m.Scale;
                    Vector3 pp = m.ImpactGroundPos + Vector3.up * 3.0f;
                    m.CraterOrPillar.T.position = pp;
                    m.CraterOrPillar.T.rotation = GetBillboardRotation(pp);
                    m.CraterOrPillar.T.localScale = new Vector3(width, 6.2f * m.Scale, 1f);
                    SetLayerColor(m.CraterOrPillar, new Color(0.84f, 0.50f, 0.86f, a * 0.78f));
                }
                else HideLayer(m.CraterOrPillar);

                // Compressao gravitacional no solo
                if (it >= 0f && it <= 0.68f)
                {
                    float u = it / 0.68f;
                    float sc = Mathf.Lerp(1.8f, 6.4f, EaseOutExpo(u)) * m.Scale;
                    float a = u < 0.15f ? (u / 0.15f) : (1f - (u - 0.15f) / 0.85f);
                    m.ShockRing.T.position = m.ImpactGroundPos + Vector3.up * (GroundOffsetBase + 0.030f);
                    m.ShockRing.T.rotation = Quaternion.Euler(90f, w * 54f + u * 28f, 0f);
                    m.ShockRing.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.ShockRing, new Color(0.76f, 0.43f, 0.82f, a * 0.76f));
                }
                else HideLayer(m.ShockRing);

                // Estilhacos do vazio
                if (it >= 0f && it <= 0.72f)
                {
                    float u = it / 0.72f;
                    float a = u < 0.15f ? (u / 0.15f) : (1f - (u - 0.15f) / 0.85f);
                    float sc = Mathf.Lerp(1.3f, 4.1f, EaseOutExpo(u)) * m.Scale;
                    Vector3 sp = m.ImpactGroundPos + Vector3.up * Mathf.Lerp(0.65f, 2.55f, EaseOutQuad(u));
                    m.Shards.T.position = sp;
                    m.Shards.T.rotation = GetBillboardRotation(sp) * Quaternion.Euler(0f, 0f, u * 22f - w * 18f);
                    m.Shards.T.localScale = new Vector3(sc, sc, 1f);
                    SetLayerColor(m.Shards, new Color(1.08f, 0.88f, 1.22f, a * 0.94f));
                }
                else HideLayer(m.Shards);
            }

            // --- ATO III (3.85s - 5.80s): Portais gemeos + Surto de Praga + Implosao ---
            var lPortL = c.Layers[8];
            var lPortR = c.Layers[9];
            if (t >= 3.85f)
            {
                float pu = Mathf.Clamp01((t - 3.85f) / 1.95f);
                float pIn = EaseOutExpo(Mathf.Clamp01((t - 3.85f) / 0.25f));
                float pOut = t > 5.30f ? Mathf.Clamp01((5.80f - t) / 0.50f) : 1f;
                float pA = pIn * pOut;
                float side = radius * 0.42f;
                Vector3 posL = g + Vector3.left * side + Vector3.up * 1.45f;
                Vector3 posR = g + Vector3.right * side + Vector3.up * 1.45f;
                float sc = Mathf.Lerp(1.0f, 3.15f, pIn) * Mathf.Lerp(0.85f, 1f, pOut);

                lPortL.T.position = posL;
                lPortL.T.rotation = GetBillboardRotation(posL) * Quaternion.Euler(0f, 0f, pu * 24f);
                lPortL.T.localScale = new Vector3(sc, sc * 1.18f, 1f);
                SetLayerColor(lPortL, new Color(1.05f, 0.92f, 1.18f, pA * 0.96f));

                lPortR.T.position = posR;
                lPortR.T.rotation = GetBillboardRotation(posR) * Quaternion.Euler(0f, 0f, -pu * 24f);
                lPortR.T.localScale = new Vector3(sc, sc * 1.18f, 1f);
                SetLayerColor(lPortR, new Color(1.05f, 0.92f, 1.18f, pA * 0.96f));
            }
            else
            {
                HideLayer(lPortL);
                HideLayer(lPortR);
            }

            // (10) Surto de praga varrendo o solo (3.95s - 5.65s)
            var lPlague = c.Layers[10];
            if (t >= 3.95f && t <= 5.65f)
            {
                float u = (t - 3.95f) / 1.70f;
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                float sc = diameter * Mathf.Lerp(0.45f, 1.12f, EaseOutExpo(u));
                lPlague.T.position = g + Vector3.up * (GroundOffsetBase + 0.026f);
                lPlague.T.rotation = Quaternion.Euler(90f, t * 38f, 0f);
                lPlague.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lPlague, new Color(0.59f, 0.82f, 0.62f, a * 0.74f));
            }
            else HideLayer(lPlague);

            // (11) Clarao implosivo final (4.15s - 4.95s)
            var lImplode = c.Layers[11];
            if (t >= 4.15f && t <= 4.95f)
            {
                float u = (t - 4.15f) / 0.80f;
                float bell = Mathf.Sin(u * Mathf.PI);
                float sc = Mathf.Lerp(1.9f, 8.8f, EaseOutExpo(u));
                lImplode.T.position = core;
                lImplode.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 42f);
                lImplode.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lImplode, new Color(0.84f, 0.69f, 0.88f, bell * 0.76f));
            }
            else HideLayer(lImplode);
        }

        // =========================================================================
        // BURSTS TRANSIENTES (Espectro Strike / Dismiss / Pulse Nevoa)
        // =========================================================================
        private void TrimBurstCapacity()
        {
            while (_bursts.Count >= MaxTransientBursts)
            {
                var old = _bursts[0];
                if (old != null && old.Root != null)
                    SafeDestroyObject(old.Root);
                _bursts.RemoveAt(0);
            }
        }

        private void SpawnSpecterStrikeBurst(Vector3 enemyPos)
        {
            EnsureSharedAssets();
            TrimBurstCapacity();

            Vector3 p = enemyPos + Vector3.up * 1.10f;
            var root = new GameObject("AAA_VoidSpecterStrike");
            var b = new TransientBurst
            {
                Kind = TransientBurstKind.SpecterStrike,
                Root = root,
                Pos = p,
                GroundY = enemyPos.y,
                Radius = 1.6f,
                Elapsed = 0f,
                Duration = 0.42f,
                LayerA = CreateLayer(root.transform, "Specter_A5_ScytheArc",   "specter_a5_scythe_arc",   additive: true, p, QueueAddSlashOrJet),
                LayerB = CreateLayer(root.transform, "Specter_B2_StrikeCross", "specter_b2_strike_cross", additive: true, p, QueueAddImpactFlash),
                LayerC = CreateLayer(root.transform, "Specter_A7_VenomSparks", "specter_a7_venom_sparks", additive: true, p, QueueAddAura)
            };
            _bursts.Add(b);
            UpdateTransientBurst(b);
        }

        private void SpawnSpecterDismissBurst(Vector3 pos)
        {
            EnsureSharedAssets();
            TrimBurstCapacity();

            float gy = SampleGroundY(pos, pos.y);
            Vector3 p = new Vector3(pos.x, gy + 1.15f, pos.z);
            var root = new GameObject("AAA_VoidSpecterDismiss");
            var b = new TransientBurst
            {
                Kind = TransientBurstKind.SpecterDismiss,
                Root = root,
                Pos = p,
                GroundY = gy,
                Radius = 1.8f,
                Elapsed = 0f,
                Duration = 0.68f,
                LayerA = CreateLayer(root.transform, "Specter_B4_DismissDissolve", "specter_b4_dismiss_dissolve", additive: false, p, QueueAlphaDefault),
                LayerB = CreateLayer(root.transform, "Specter_B1_GroundHalo",      "specter_b1_ground_halo",      additive: true,  new Vector3(pos.x, gy + GroundOffsetBase, pos.z), QueueAddGroundRing),
                LayerC = CreateLayer(root.transform, "Specter_A7_VenomSparks",     "specter_a7_venom_sparks",     additive: true,  p, QueueAddAura)
            };
            _bursts.Add(b);
            UpdateTransientBurst(b);
        }

        private void SpawnPlagueMistTickBurst(Vector3 centerPos, float radiusMeters)
        {
            EnsureSharedAssets();
            TrimBurstCapacity();

            float gy = SampleGroundY(centerPos, centerPos.y);
            float r = Mathf.Max(1.8f, radiusMeters);
            Vector3 g = new Vector3(centerPos.x, gy, centerPos.z);
            var root = new GameObject("AAA_VoidPlagueTickPulse");
            var b = new TransientBurst
            {
                Kind = TransientBurstKind.PlagueMistTickPulse,
                Root = root,
                Pos = g + Vector3.up * 0.90f,
                GroundY = gy,
                Radius = r,
                Elapsed = 0f,
                Duration = 0.55f,
                LayerA = CreateLayer(root.transform, "PlagueTick_6_OmenRing",     "plague_6_omen_ring",     additive: true,  g + Vector3.up * (GroundOffsetBase + 0.020f), QueueAddGroundRing),
                LayerB = CreateLayer(root.transform, "PlagueTick_4_AcidDroplets", "plague_4_acid_droplets", additive: true,  g + Vector3.up * 0.90f, QueueAddAura),
                LayerC = CreateLayer(root.transform, "PlagueTick_3_SkullWisps",   "plague_3_skull_wisps",   additive: false, g + Vector3.up * 1.10f, QueueAlphaDefault)
            };
            _bursts.Add(b);
            UpdateTransientBurst(b);
        }

        private void UpdateTransientBurst(TransientBurst b)
        {
            float u = Mathf.Clamp01(b.Elapsed / b.Duration);
            Quaternion camRot = GetBillboardRotation(b.Pos);

            switch (b.Kind)
            {
                case TransientBurstKind.SpecterStrike:
                {
                    float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                    float scytheSc = Mathf.Lerp(1.25f, 2.35f, EaseOutExpo(u));
                    b.LayerA.T.position = b.Pos;
                    b.LayerA.T.rotation = camRot * Quaternion.Euler(0f, 0f, Mathf.Lerp(-58f, 18f, EaseOutQuad(u)));
                    b.LayerA.T.localScale = new Vector3(scytheSc, scytheSc, 1f);
                    SetLayerColor(b.LayerA, new Color(1.16f, 0.88f, 1.32f, a));

                    float crossBell = u < 0.52f ? Mathf.Sin((u / 0.52f) * Mathf.PI) : 0f;
                    float crossSc = Mathf.Lerp(0.85f, 2.05f, EaseOutExpo(Mathf.Clamp01(u * 1.9f)));
                    b.LayerB.T.position = b.Pos;
                    b.LayerB.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 16f);
                    b.LayerB.T.localScale = new Vector3(crossSc, crossSc, 1f);
                    SetLayerColor(b.LayerB, new Color(1.30f, 1.12f, 1.38f, crossBell));

                    float sparkSc = Mathf.Lerp(0.8f, 2.4f, EaseOutExpo(u));
                    b.LayerC.T.position = b.Pos;
                    b.LayerC.T.rotation = camRot * Quaternion.Euler(0f, 0f, -15f * u);
                    b.LayerC.T.localScale = new Vector3(sparkSc, sparkSc, 1f);
                    SetLayerColor(b.LayerC, new Color(0.82f, 1.28f, 0.94f, a * 0.92f));
                    break;
                }
                case TransientBurstKind.SpecterDismiss:
                {
                    float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                    float dSc = Mathf.Lerp(1.3f, 2.6f, EaseOutQuad(u));
                    b.LayerA.T.position = b.Pos + Vector3.up * (0.65f * EaseOutQuad(u));
                    b.LayerA.T.rotation = camRot * Quaternion.Euler(0f, 0f, u * 18f);
                    b.LayerA.T.localScale = new Vector3(dSc, dSc, 1f);
                    SetLayerColor(b.LayerA, new Color(0.96f, 0.92f, 1.18f, a * 0.94f));

                    float hSc = Mathf.Lerp(2.4f, 0.65f, EaseInQuad(u));
                    b.LayerB.T.position = new Vector3(b.Pos.x, b.GroundY + GroundOffsetBase, b.Pos.z);
                    b.LayerB.T.rotation = Quaternion.Euler(90f, u * 65f, 0f);
                    b.LayerB.T.localScale = new Vector3(hSc, hSc, 1f);
                    SetLayerColor(b.LayerB, new Color(0.78f, 1.18f, 1.28f, (1f - u) * 0.90f));

                    float sSc = Mathf.Lerp(0.9f, 2.5f, EaseOutExpo(u));
                    b.LayerC.T.position = b.Pos + Vector3.up * (0.85f * u);
                    b.LayerC.T.rotation = camRot * Quaternion.Euler(0f, 0f, -20f * u);
                    b.LayerC.T.localScale = new Vector3(sSc, sSc, 1f);
                    SetLayerColor(b.LayerC, new Color(0.84f, 1.26f, 0.92f, a * 0.88f));
                    break;
                }
                case TransientBurstKind.PlagueMistTickPulse:
                {
                    float d = b.Radius * 2.0f;
                    float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                    float rSc = Mathf.Lerp(d * 0.35f, d * 1.06f, EaseOutExpo(u));
                    b.LayerA.T.position = new Vector3(b.Pos.x, b.GroundY + GroundOffsetBase + 0.020f, b.Pos.z);
                    b.LayerA.T.rotation = Quaternion.Euler(90f, u * 28f, 0f);
                    b.LayerA.T.localScale = new Vector3(rSc, rSc, 1f);
                    SetLayerColor(b.LayerA, new Color(0.82f, 1.30f, 0.86f, a * 0.92f));

                    float dropSc = Mathf.Lerp(1.1f, 2.2f, EaseOutExpo(u));
                    b.LayerB.T.position = b.Pos + Vector3.up * (0.55f * u);
                    b.LayerB.T.rotation = camRot;
                    b.LayerB.T.localScale = new Vector3(dropSc, dropSc, 1f);
                    SetLayerColor(b.LayerB, new Color(0.86f, 1.32f, 0.80f, a * 0.86f));

                    float wSc = Mathf.Lerp(0.95f, 1.55f, u);
                    b.LayerC.T.position = b.Pos + Vector3.up * (0.35f + 0.70f * u);
                    b.LayerC.T.rotation = camRot;
                    b.LayerC.T.localScale = new Vector3(wSc, wSc, 1f);
                    SetLayerColor(b.LayerC, new Color(0.94f, 1.18f, 0.96f, a * 0.72f));
                    break;
                }
            }
        }

        // =========================================================================
        // HELPERS DE INIMIGOS / FEIXES / TERRENO
        // =========================================================================
        private void AttachEnemyEmblems(ActiveVoidCast c, IList<VoidAffectedEnemy> enemies, string namePrefix, string spriteName, float yOffset)
        {
            if (c == null || c.Root == null || enemies == null) return;
            int cap = Mathf.Min(enemies.Count, MaxAffectedEnemies);
            for (int i = 0; i < cap; i++)
            {
                var info = enemies[i];
                Vector3 pos = info.Target != null ? info.Target.position : info.FallbackPos;
                float gy = SampleGroundY(pos, c.GroundY);
                c.EnemyBinds.Add(new EnemyBind
                {
                    Target = info.Target,
                    LastPos = pos,
                    GroundY = gy,
                    LastGroundSamplePos = pos,
                    LastGroundSampleTime = c.Elapsed,
                    EmblemLayer = CreateLayer(c.Root.transform, $"{namePrefix}_{i}", spriteName, additive: false, new Vector3(pos.x, gy + yOffset, pos.z), QueueAlphaDefault)
                });
            }
        }

        private static void UpdateEnemyEmblems(ActiveVoidCast c, float yOffset, float t, float vis, Color tint, float baseScale)
        {
            for (int i = 0; i < c.EnemyBinds.Count; i++)
            {
                var eb = c.EnemyBinds[i];
                if (eb.EmblemLayer == null) continue;
                if (eb.Target != null) eb.LastPos = eb.Target.position;
                if (vis <= 0.004f)
                {
                    HideLayer(eb.EmblemLayer);
                    continue;
                }
                float gy = SampleEnemyGroundYThrottled(eb, t);
                Vector3 headPos = new Vector3(eb.LastPos.x, gy + yOffset + 0.06f * Mathf.Sin(t * 5.2f + i), eb.LastPos.z);
                float pulse = 1.0f + 0.07f * Mathf.Sin(t * 6.0f + i);
                eb.EmblemLayer.T.position = headPos;
                eb.EmblemLayer.T.rotation = GetBillboardRotation(headPos);
                eb.EmblemLayer.T.localScale = new Vector3(baseScale * pulse, baseScale * pulse, 1f);
                Color col = tint;
                col.a = vis * 0.96f;
                SetLayerColor(eb.EmblemLayer, col);
            }
        }

        private static float SampleEnemyGroundYThrottled(EnemyBind eb, float castElapsed)
        {
            if (eb.Target == null)
                return eb.GroundY;

            float dx = eb.LastPos.x - eb.LastGroundSamplePos.x;
            float dz = eb.LastPos.z - eb.LastGroundSamplePos.z;
            float horizDistSqr = dx * dx + dz * dz;
            if ((castElapsed - eb.LastGroundSampleTime) >= GroundSampleIntervalSeconds || horizDistSqr > GroundSampleMoveThresholdSqr)
            {
                eb.GroundY = SampleGroundY(eb.LastPos, eb.GroundY);
                eb.LastGroundSamplePos = eb.LastPos;
                eb.LastGroundSampleTime = castElapsed;
            }
            return eb.GroundY;
        }

        /// <summary>
        /// Orienta um quad horizontal (curse_a3_siphon_beam, eixo longo no +X local)
        /// ligando exatamente os dois pontos no espaco 3D enquanto permanece voltado para a camera.
        /// </summary>
        private static void PositionHorizontalBeam(SpriteLayer l, Vector3 startPos, Vector3 endPos, float thickness)
        {
            Vector3 delta = endPos - startPos;
            float len = delta.magnitude;
            if (len < 0.05f)
            {
                HideLayer(l);
                return;
            }
            Vector3 mid = (startPos + endPos) * 0.5f;
            Vector3 right = delta / len;
            var cam = Camera.main;
            Vector3 toCam = cam != null ? (cam.transform.position - mid) : Vector3.back;
            if (toCam.sqrMagnitude < 0.0001f) toCam = Vector3.back;
            else toCam.Normalize();

            Vector3 up = Vector3.Cross(right, toCam);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.Cross(right, Vector3.forward);
            if (up.sqrMagnitude < 0.0001f) up = Vector3.up;
            else up.Normalize();

            Vector3 forward = Vector3.Cross(right, up);
            l.T.position = mid;
            l.T.rotation = Quaternion.LookRotation(forward, up);
            l.T.localScale = new Vector3(len, thickness, 1f);
        }

        private static float SampleGroundY(Vector3 pos, float? fallbackY)
        {
            float y = fallbackY.HasValue ? fallbackY.Value : pos.y;
            if (VfxGroundAlign.TrySampleGround(pos + Vector3.up * 1.4f, out Vector3 hitPt, out _))
                y = hitPt.y;
            return y;
        }

        // =========================================================================
        // HELPERS DE RENDERIZACAO URP (ZERO CreatePrimitive, ZERO-LEAK)
        // =========================================================================
        private static void EnsureSharedAssets()
        {
            if (_sharedQuadMesh == null)
            {
                _sharedQuadMesh = BuildProceduralQuadMesh();
            }

            if (_urpParticleShader == null)
            {
                _urpParticleShader = Shader.Find("Universal Render Pipeline/Particles/Unlit")
                    ?? Shader.Find("Particles/Standard Unlit")
                    ?? Shader.Find("Sprites/Default")
                    ?? Shader.Find("Unlit/Transparent");
            }
        }

        private static Mesh BuildProceduralQuadMesh()
        {
            var mesh = new Mesh
            {
                name = "VoidPathVfx_SharedQuad",
                hideFlags = HideFlags.HideAndDontSave
            };
            mesh.SetVertices(new List<Vector3>(4)
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f)
            });
            mesh.SetNormals(new List<Vector3>(4)
            {
                Vector3.back,
                Vector3.back,
                Vector3.back,
                Vector3.back
            });
            mesh.SetUVs(0, new List<Vector2>(4)
            {
                new Vector2(0f, 0f),
                new Vector2(1f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f)
            });
            mesh.SetTriangles(new[] { 0, 2, 1, 2, 3, 1 }, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Texture2D LoadTexture(string fileName)
        {
            if (_texCache.TryGetValue(fileName, out var cached) && cached != null)
                return cached;
            var tex = Resources.Load<Texture2D>(ResourcePrefix + fileName);
            _texCache[fileName] = tex;
            return tex;
        }

        private static Material GetCachedMaterial(string fileName, bool additive, int renderQueue)
        {
            string key = additive ? $"{fileName}|add|{renderQueue}" : $"{fileName}|alpha|{renderQueue}";
            if (_matCache.TryGetValue(key, out var cached) && cached != null)
                return cached;

            var tex = LoadTexture(fileName);
            var mat = new Material(_urpParticleShader ?? Shader.Find("Sprites/Default"))
            {
                name = "Mat_VoidPathVfx_" + key,
                hideFlags = HideFlags.HideAndDontSave
            };

            if (tex != null)
            {
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", tex);
                if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
            }

            if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
            if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
            if (mat.HasProperty("_Cull")) mat.SetFloat("_Cull", 0f);

            if (additive)
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 2f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.One);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.EnableKeyword("_BLENDMODE_ADD");
            }
            else
            {
                if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
                if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.DisableKeyword("_BLENDMODE_ADD");
                mat.DisableKeyword("_BLENDMODE_ADDITIVE");
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }

            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = renderQueue;
            _matCache[key] = mat;
            return mat;
        }

        private static SpriteLayer CreateLayer(
            Transform parent,
            string name,
            string textureName,
            bool additive,
            Vector3 basePos,
            int renderQueue = 0,
            float peakColorCap = 0f,
            float alphaCap = 0f)
        {
            int resolvedQueue = renderQueue > 0
                ? renderQueue
                : (additive ? QueueAddSlashOrJet : QueueAlphaDefault);

            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = basePos;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _sharedQuadMesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = GetCachedMaterial(textureName, additive, resolvedQueue);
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
                BasePos = basePos,
                Additive = additive,
                PeakColorCap = additive ? (peakColorCap > 0f ? peakColorCap : MaxAdditivePeakRgb) : 0f,
                AlphaCap = additive ? alphaCap : 0f
            };
            HideLayer(layer);
            return layer;
        }

        private static void SetLayerColor(SpriteLayer l, Color c)
        {
            if (l == null || l.Mr == null) return;
            if (l.Additive)
            {
                float peakCap = l.PeakColorCap > 0f ? l.PeakColorCap : MaxAdditivePeakRgb;
                float peak = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                if (peak > peakCap && peak > 0.0001f)
                {
                    float scale = peakCap / peak;
                    c.r *= scale;
                    c.g *= scale;
                    c.b *= scale;
                }
                if (l.AlphaCap > 0f && c.a > l.AlphaCap)
                    c.a = l.AlphaCap;
            }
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

        private static void SafeDestroyObject(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying) Destroy(obj);
            else DestroyImmediate(obj);
        }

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
