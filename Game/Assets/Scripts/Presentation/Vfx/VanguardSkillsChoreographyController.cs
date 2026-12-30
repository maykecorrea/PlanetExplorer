using System;
using System.Collections.Generic;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Presentation.Vfx
{
    /// <summary>
    /// Controlador modular, zero-leak e re-trigger safe da coreografia AAA em 4 fases para as
    /// 6 habilidades da árvore Vanguarda (Vanguard):
    /// 1) Cataclismo Sísmico    (van_seismic_cataclysm) — Compressão Gravimétrica + Magma + Knockback (~1.02s)
    /// 2) Quebra de Arma        (van_break_weapon)      — Morsa + Bigorna + Espada Partindo (-30% ATK) (~1.15s)
    /// 3) Ruptura de Couraça    (van_break_armor)       — Cunha Espiral + Jato Perfurante + Couraça Abrindo (-35% DEF) (~1.18s)
    /// 4) Freio Cinético        (van_kinetic_brake)     — Pinças + Engrenagens Engripadas 2-passos + Cúpula Slow (~1.35s)
    /// 5) Fortaleza Égide       (van_aegis_fortress)    — Escudo-Torre + Muralha Hexagonal + Elo Grupo + Agro Rubi (~2.40s)
    /// 6) Golpe de Interferência(van_ether_drain)       — Lâminas X + Drenagem 35% MP (Alvo->Tanque) + Jaula Silence (~1.65s)
    ///
    /// Usa exclusivamente sprites 512×512 RGBA em Resources/VFX/VanguardSkills/ com
    /// MaterialPropertyBlock + materiais cacheados por textura (zero vazamento de materiais/meshes).
    /// </summary>
    public sealed class VanguardSkillsChoreographyController : MonoBehaviour
    {
        public const string SeismicCataclysmId   = "van_seismic_cataclysm";
        public const string WeaponBreakId        = "van_break_weapon";
        public const string CuirassRuptureId     = "van_break_armor";
        public const string KineticBrakeId       = "van_kinetic_brake";
        public const string AegisFortressId      = "van_aegis_fortress";
        public const string InterferenceStrikeId = "van_ether_drain";

        public enum VanguardSkillKind
        {
            None = 0,
            SeismicCataclysm = 1,
            WeaponBreak = 2,
            CuirassRupture = 3,
            KineticBrake = 4,
            AegisFortress = 5,
            InterferenceStrike = 6
        }

        public readonly struct SeismicKnockbackEnemy
        {
            public readonly Transform Target;
            public readonly Vector3 StartPos;
            public readonly Vector3 PushDir;
            public readonly float PushDistance;

            public SeismicKnockbackEnemy(Transform target, Vector3 startPos, Vector3 pushDir, float pushDistance)
            {
                Target = target;
                StartPos = startPos;
                PushDir = pushDir;
                PushDistance = pushDistance;
            }
        }

        public readonly struct AegisUnitBindInfo
        {
            public readonly Transform Target;
            public readonly Vector3 FallbackPos;

            public AegisUnitBindInfo(Transform target, Vector3 fallbackPos)
            {
                Target = target;
                FallbackPos = fallbackPos;
            }
        }

        private sealed class KnockbackEnemyBind
        {
            public Transform Target;
            public Vector3 StartPos;
            public Vector3 PushDir;
            public float PushYaw;
            public float PushDistance;
            public float GroundY;
            public SpriteLayer TrailLayer;
            public SpriteLayer ArcLayer;
            public SpriteLayer StaggerEmblemLayer;
        }

        private sealed class AegisAllyBind
        {
            public Transform Target;
            public Vector3 FallbackPos;
            public SpriteLayer ConduitLayer;
            public SpriteLayer GroundSealLayer;
            public SpriteLayer WaistHaloLayer;
        }

        private sealed class AegisEnemyBind
        {
            public Transform Target;
            public Vector3 FallbackPos;
            public SpriteLayer PullWaveLayer;
            public SpriteLayer AgroArrowsLayer;
        }

        private sealed class ReactiveBlockInstance
        {
            public GameObject Root;
            public Vector3 DefenderPos;
            public Vector3 DirToAttacker;
            public float Yaw;
            public bool IsArcane;
            public float Elapsed;
            public float Duration;
            public SpriteLayer MainLayer;
            public SpriteLayer FlashLayer;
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

        private sealed class ActiveVanguardCast
        {
            public VanguardSkillKind Kind;
            public GameObject Root;
            public Vector3 CasterPos;
            public Vector3 CenterPos;
            public Vector3 AttackDir;
            public float AttackYaw;
            public float GroundY;
            public float ArenaRadius = 5.2f;
            public Transform FollowTarget;
            public float Elapsed;
            public float Duration;
            public float TriggerUnscaledTime;
            public bool HasRichData;
            public readonly List<SpriteLayer> Layers = new List<SpriteLayer>(22);
            public readonly List<KnockbackEnemyBind> KnockbackEnemies = new List<KnockbackEnemyBind>(12);
            public readonly List<AegisAllyBind> AegisAllies = new List<AegisAllyBind>(6);
            public readonly List<AegisEnemyBind> AegisEnemies = new List<AegisEnemyBind>(12);
        }

        private const string ResPrefix = "VFX/VanguardSkills/";
        private const float GroundOffsetBase = 0.035f;
        private const float DedupeWindowSeconds = 0.14f;
        private const int PerimeterSpikeCount = 6;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private static VanguardSkillsChoreographyController _instance;
        private static Mesh _sharedQuadMesh;
        private static Shader _urpParticleShader;
        private static readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(112, StringComparer.Ordinal);
        private static readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>(128, StringComparer.Ordinal);

        private readonly List<ActiveVanguardCast> _active = new List<ActiveVanguardCast>(6);
        private readonly List<ReactiveBlockInstance> _blocks = new List<ReactiveBlockInstance>(8);

        public static bool AllowEditModeForTests;
        public static int ActiveCastCount => _instance != null ? _instance._active.Count : 0;

        public static VanguardSkillKind ResolveKind(string skillId)
        {
            if (string.IsNullOrWhiteSpace(skillId)) return VanguardSkillKind.None;
            string s = skillId.Trim();
            if (string.Equals(s, SeismicCataclysmId, StringComparison.OrdinalIgnoreCase))
                return VanguardSkillKind.SeismicCataclysm;
            if (string.Equals(s, WeaponBreakId, StringComparison.OrdinalIgnoreCase))
                return VanguardSkillKind.WeaponBreak;
            if (string.Equals(s, CuirassRuptureId, StringComparison.OrdinalIgnoreCase))
                return VanguardSkillKind.CuirassRupture;
            if (string.Equals(s, KineticBrakeId, StringComparison.OrdinalIgnoreCase))
                return VanguardSkillKind.KineticBrake;
            if (string.Equals(s, AegisFortressId, StringComparison.OrdinalIgnoreCase))
                return VanguardSkillKind.AegisFortress;
            if (string.Equals(s, InterferenceStrikeId, StringComparison.OrdinalIgnoreCase))
                return VanguardSkillKind.InterferenceStrike;
            return VanguardSkillKind.None;
        }

        public static bool IsVanguardChoreographySkill(string skillId)
            => ResolveKind(skillId) != VanguardSkillKind.None;

        public static VanguardSkillsChoreographyController EnsureInstance()
        {
            if (_instance != null) return _instance;
            var go = new GameObject("VanguardSkillsChoreographyController");
            if (Application.isPlaying)
                DontDestroyOnLoad(go);
            _instance = go.AddComponent<VanguardSkillsChoreographyController>();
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
            if (kind == VanguardSkillKind.None) return false;

            var inst = EnsureInstance();
            inst.StartOrReplace(kind, skillId.Trim(), casterPos, targetPos, explicitGroundY, followTarget, 5.2f, null, null, null, isRichCall: false);
            return true;
        }

        public static bool TriggerSeismicCataclysm(
            Vector3 casterPos,
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            Transform heroFollow,
            IList<SeismicKnockbackEnemy> knockedEnemies)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(
                VanguardSkillKind.SeismicCataclysm,
                SeismicCataclysmId,
                casterPos,
                centerPos,
                explicitGroundY,
                heroFollow,
                radiusMeters,
                knockedEnemies,
                null,
                null,
                isRichCall: true);
            return true;
        }

        /// <summary>
        /// Dispara a Fortaleza Égide (van_aegis_fortress) com raio real, Transform do Vanguard,
        /// aliados protegidos (conduíte trançado + selo hexagonal + halo duplo na cintura)
        /// e inimigos provocados (onda magnética rubi + fio de setas rubi de agro).
        /// </summary>
        public static bool TriggerAegisFortress(
            Vector3 centerPos,
            float radiusMeters,
            float? explicitGroundY,
            Transform heroFollow,
            IList<AegisUnitBindInfo> protectedAllies,
            IList<AegisUnitBindInfo> tauntedEnemies)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return false;
            var inst = EnsureInstance();
            inst.StartOrReplace(
                VanguardSkillKind.AegisFortress,
                AegisFortressId,
                centerPos,
                centerPos,
                explicitGroundY,
                heroFollow,
                radiusMeters,
                null,
                protectedAllies,
                tauntedEnemies,
                isRichCall: true);
            return true;
        }

        /// <summary>
        /// Feedback reativo de Bloqueio Físico da Fortaleza Égide (aegis_b1: ondulação de favo ouro físico).
        /// </summary>
        public static void PlayAegisPhysicalBlock(Vector3 defenderPos, Vector3 attackerPos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            EnsureInstance().SpawnReactiveBlock(defenderPos, attackerPos, isArcane: false);
        }

        /// <summary>
        /// Feedback reativo de Bloqueio Arcano da Fortaleza Égide (aegis_b2: prisma turquesa-violeta arcano).
        /// </summary>
        public static void PlayAegisArcaneBlock(Vector3 defenderPos, Vector3 attackerPos)
        {
            if (!Application.isPlaying && !AllowEditModeForTests) return;
            EnsureInstance().SpawnReactiveBlock(defenderPos, attackerPos, isArcane: true);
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

            for (int i = _blocks.Count - 1; i >= 0; i--)
            {
                var b = _blocks[i];
                if (b != null && b.Root != null)
                {
                    if (Application.isPlaying) Destroy(b.Root);
                    else DestroyImmediate(b.Root);
                }
            }
            _blocks.Clear();
        }

        private void DestroyCast(ActiveVanguardCast c)
        {
            if (c != null && c.Root != null)
            {
                if (Application.isPlaying) Destroy(c.Root);
                else DestroyImmediate(c.Root);
            }
        }

        private void SpawnReactiveBlock(Vector3 defenderPos, Vector3 attackerPos, bool isArcane)
        {
            EnsureSharedAssets();
            while (_blocks.Count >= 8)
            {
                var old = _blocks[0];
                if (old?.Root != null) Destroy(old.Root);
                _blocks.RemoveAt(0);
            }
            Vector3 dir = attackerPos - defenderPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            Vector3 p = defenderPos + Vector3.up * 1.12f + dir * 0.62f;
            var root = new GameObject(isArcane ? "AAA_AegisArcaneBlock" : "AAA_AegisPhysicalBlock");
            var inst = new ReactiveBlockInstance
            {
                Root = root,
                DefenderPos = defenderPos,
                DirToAttacker = dir,
                Yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg,
                IsArcane = isArcane,
                Elapsed = 0f,
                Duration = isArcane ? 0.38f : 0.36f,
                MainLayer = CreateLayer(root.transform, isArcane ? "Aegis_B2_Arcane" : "Aegis_B1_Phys",
                    isArcane ? "aegis_b2" : "aegis_b1", additive: true, p),
                FlashLayer = CreateLayer(root.transform, "Aegis_B8_Star", "aegis_b8", additive: true, p)
            };
            _blocks.Add(inst);
            UpdateReactiveBlock(inst);
        }

        private void UpdateReactiveBlock(ReactiveBlockInstance b)
        {
            float u = Mathf.Clamp01(b.Elapsed / b.Duration);
            Vector3 p = b.DefenderPos + Vector3.up * 1.12f + b.DirToAttacker * Mathf.Lerp(0.55f, 0.78f, EaseOutQuad(u));
            float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
            float sc = b.IsArcane
                ? Mathf.Lerp(0.85f, 1.85f, EaseOutExpo(u))
                : Mathf.Lerp(0.95f, 2.05f, EaseOutExpo(u));

            b.MainLayer.T.position = p;
            b.MainLayer.T.rotation = GetBillboardRotation(p);
            b.MainLayer.T.localScale = new Vector3(sc, sc, 1f);
            SetLayerColor(b.MainLayer, b.IsArcane
                ? new Color(1.05f, 1.18f, 1.42f, a * 0.96f)
                : new Color(1.38f, 1.20f, 0.85f, a * 0.96f));

            if (u < 0.45f)
            {
                float fu = u / 0.45f;
                float fa = Mathf.Sin(fu * Mathf.PI);
                float fsc = Mathf.Lerp(0.55f, 1.35f, EaseOutExpo(fu));
                b.FlashLayer.T.position = p;
                b.FlashLayer.T.rotation = GetBillboardRotation(p) * Quaternion.Euler(0f, 0f, fu * 28f);
                b.FlashLayer.T.localScale = new Vector3(fsc, fsc, 1f);
                SetLayerColor(b.FlashLayer, new Color(1.30f, 1.26f, 1.15f, fa * 0.85f));
            }
            else HideLayer(b.FlashLayer);
        }

        private void StartOrReplace(
            VanguardSkillKind kind,
            string skillId,
            Vector3 casterPos,
            Vector3 centerPos,
            float? explicitGroundY,
            Transform followTarget,
            float radiusMeters,
            IList<SeismicKnockbackEnemy> knockedEnemies,
            IList<AegisUnitBindInfo> aegisAllies,
            IList<AegisUnitBindInfo> aegisEnemies,
            bool isRichCall)
        {
            EnsureSharedAssets();

            float now = Application.isPlaying ? Time.unscaledTime : 0f;
            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var ex = _active[i];
                if (ex.Kind != kind) continue;

                if (Application.isPlaying && (now - ex.TriggerUnscaledTime) < DedupeWindowSeconds)
                {
                    if (!isRichCall || ex.HasRichData)
                        return;
                }

                DestroyCast(ex);
                _active.RemoveAt(i);
            }

            float groundY = explicitGroundY.HasValue ? explicitGroundY.Value : Mathf.Min(casterPos.y, centerPos.y);
            if (!explicitGroundY.HasValue && VfxGroundAlign.TrySampleGround(centerPos + Vector3.up * 1.4f, out Vector3 hitPt, out _))
                groundY = hitPt.y;
            Vector3 dir = centerPos - casterPos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0001f)
                dir = followTarget != null ? new Vector3(followTarget.forward.x, 0f, followTarget.forward.z) : Vector3.forward;
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            dir.Normalize();

            var root = new GameObject("AAA_VanguardSkill_" + kind);

            var cast = new ActiveVanguardCast
            {
                Kind = kind,
                Root = root,
                CasterPos = casterPos,
                CenterPos = centerPos,
                AttackDir = dir,
                AttackYaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg,
                GroundY = groundY,
                ArenaRadius = Mathf.Clamp(radiusMeters > 0.5f ? radiusMeters : 5.2f, 2.8f, 12.0f),
                FollowTarget = followTarget,
                Elapsed = 0f,
                Duration = ResolveDuration(kind),
                TriggerUnscaledTime = now,
                HasRichData = isRichCall
            };

            switch (kind)
            {
                case VanguardSkillKind.SeismicCataclysm:   BuildSeismicCataclysmLayers(cast, knockedEnemies); break;
                case VanguardSkillKind.WeaponBreak:        BuildWeaponBreakLayers(cast); break;
                case VanguardSkillKind.CuirassRupture:     BuildCuirassRuptureLayers(cast); break;
                case VanguardSkillKind.KineticBrake:       BuildKineticBrakeLayers(cast); break;
                case VanguardSkillKind.AegisFortress:      BuildAegisFortressLayers(cast, aegisAllies, aegisEnemies); break;
                case VanguardSkillKind.InterferenceStrike: BuildInterferenceStrikeLayers(cast); break;
            }

            _active.Add(cast);

            // Dispara o flash quadrado dedicado (~280ms) sobre o slot da skill na HUD nativa
            CompactSceneVitalsAndClassBarHud.TriggerVanguardSlotFeedback(skillId);

            UpdateCast(cast);
        }

        private static float ResolveDuration(VanguardSkillKind kind)
        {
            switch (kind)
            {
                case VanguardSkillKind.SeismicCataclysm:   return 1.02f;
                case VanguardSkillKind.WeaponBreak:        return 1.15f;
                case VanguardSkillKind.CuirassRupture:     return 1.18f;
                case VanguardSkillKind.KineticBrake:       return 1.35f;
                case VanguardSkillKind.AegisFortress:      return 2.40f;
                case VanguardSkillKind.InterferenceStrike: return 1.65f;
                default: return 1.0f;
            }
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;

            for (int i = _active.Count - 1; i >= 0; i--)
            {
                var c = _active[i];
                c.Elapsed += dt;
                if (c.Elapsed >= c.Duration)
                {
                    DestroyCast(c);
                    _active.RemoveAt(i);
                    continue;
                }
                UpdateCast(c);
            }

            for (int i = _blocks.Count - 1; i >= 0; i--)
            {
                var b = _blocks[i];
                b.Elapsed += dt;
                if (b.Elapsed >= b.Duration)
                {
                    if (b.Root != null) Destroy(b.Root);
                    _blocks.RemoveAt(i);
                    continue;
                }
                UpdateReactiveBlock(b);
            }
        }

        private void UpdateCast(ActiveVanguardCast c)
        {
            switch (c.Kind)
            {
                case VanguardSkillKind.SeismicCataclysm:   UpdateSeismicCataclysm(c); break;
                case VanguardSkillKind.WeaponBreak:        UpdateWeaponBreak(c); break;
                case VanguardSkillKind.CuirassRupture:     UpdateCuirassRupture(c); break;
                case VanguardSkillKind.KineticBrake:       UpdateKineticBrake(c); break;
                case VanguardSkillKind.AegisFortress:      UpdateAegisFortress(c); break;
                case VanguardSkillKind.InterferenceStrike: UpdateInterferenceStrike(c); break;
            }
        }

        // =========================================================================
        // 1. CATACLISMO SÍSMICO (van_seismic_cataclysm) — 4 Fases (~1.02s)
        // =========================================================================
        private void BuildSeismicCataclysmLayers(ActiveVanguardCast c, IList<SeismicKnockbackEnemy> knockedEnemies)
        {
            Vector3 centerG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 airCenter = centerG + Vector3.up * 1.35f;

            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A6_GravitySigil",   "seismic_a6_gravity_sigil",   additive: true,  centerG + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A1_GravityVortex",  "seismic_a1_gravity_vortex",  additive: true,  airCenter));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A2_MagmaPillar",    "seismic_a2_magma_pillar",    additive: true,  centerG + Vector3.up * 1.9f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A3_EruptionCrown",  "seismic_a3_eruption_crown",  additive: false, centerG + Vector3.up * 1.18f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A7_ImpactStar",     "seismic_a7_impact_star",     additive: true,  centerG + Vector3.up * 0.92f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A5_MagmaFissures",  "seismic_a5_magma_fissures",  additive: true,  centerG + Vector3.up * (GroundOffsetBase + 0.006f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_B1_HexShockwave",   "seismic_b1_hex_shockwave",   additive: true,  centerG + Vector3.up * (GroundOffsetBase + 0.11f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_B5_HexPerimeter",   "seismic_b5_hex_perimeter",   additive: true,  centerG + Vector3.up * (GroundOffsetBase + 0.013f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_B8_ObsidianShards", "seismic_b8_obsidian_shards", additive: false, centerG + Vector3.up * 1.05f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_A4_CoolingEmbers",  "seismic_a4_cooling_embers",  additive: true,  centerG + Vector3.up * 0.85f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Seismic_B4_HeatFilaments",  "seismic_b4_heat_filaments",  additive: true,  centerG + Vector3.up * 0.95f));

            for (int k = 0; k < PerimeterSpikeCount; k++)
            {
                float angleDeg = k * (360f / PerimeterSpikeCount) + 15f;
                float rad = angleDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Cos(rad), 0f, Mathf.Sin(rad));
                Vector3 spikePos = centerG + dir * (c.ArenaRadius * 0.86f);
                var sp = CreateLayer(c.Root.transform, "Seismic_B3_Spike_" + k, "seismic_b3_obsidian_spikes", additive: false, spikePos);
                sp.BaseYaw = angleDeg;
                sp.ExtraFloat = 0.012f * (k % 3);
                c.Layers.Add(sp);
            }

            if (knockedEnemies != null && knockedEnemies.Count > 0)
            {
                int count = Mathf.Min(knockedEnemies.Count, 12);
                for (int i = 0; i < count; i++)
                {
                    var ke = knockedEnemies[i];
                    Vector3 pushDir = ke.PushDir;
                    pushDir.y = 0f;
                    if (pushDir.sqrMagnitude < 0.0001f) { pushDir = ke.StartPos - c.CenterPos; pushDir.y = 0f; }
                    if (pushDir.sqrMagnitude < 0.0001f) pushDir = Vector3.forward;
                    pushDir.Normalize();

                    float pushYaw = Mathf.Atan2(-pushDir.z, pushDir.x) * Mathf.Rad2Deg;
                    float eGroundY = ke.Target != null ? ke.Target.position.y : c.GroundY;
                    Vector3 startG = new Vector3(ke.StartPos.x, eGroundY, ke.StartPos.z);

                    c.KnockbackEnemies.Add(new KnockbackEnemyBind
                    {
                        Target = ke.Target,
                        StartPos = ke.StartPos,
                        PushDir = pushDir,
                        PushYaw = pushYaw,
                        PushDistance = Mathf.Clamp(ke.PushDistance > 0.25f ? ke.PushDistance : 2.1f, 0.8f, 4.5f),
                        GroundY = eGroundY,
                        TrailLayer = CreateLayer(c.Root.transform, "Seismic_B6_Trail_" + i, "seismic_b6_knockback_trail", additive: true, startG + Vector3.up * (GroundOffsetBase + 0.020f)),
                        ArcLayer = CreateLayer(c.Root.transform, "Seismic_B2_Arc_" + i, "seismic_b2_knockback_arc", additive: true, startG + Vector3.up * 0.95f),
                        StaggerEmblemLayer = CreateLayer(c.Root.transform, "Seismic_B7_Stagger_" + i, "seismic_b7_stagger_emblem", additive: false, startG + Vector3.up * 2.35f)
                    });
                }
            }
        }

        private void UpdateSeismicCataclysm(ActiveVanguardCast c)
        {
            float t = c.Elapsed;
            float radius = c.ArenaRadius;
            float diameter = radius * 2.0f;

            Vector3 centerG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 handAnchor = c.FollowTarget != null
                ? new Vector3(c.FollowTarget.position.x, c.GroundY + 1.32f, c.FollowTarget.position.z)
                : centerG + Vector3.up * 1.32f;

            var lSigil = c.Layers[0];
            if (t <= 0.23f)
            {
                float u = Mathf.Clamp01(t / 0.185f);
                float ease = EaseInQuad(u);
                float sc = Mathf.Lerp(diameter * 0.62f, diameter * 0.30f, ease);
                float a = t < 0.045f ? (t / 0.045f) : (t > 0.175f ? 1f - (t - 0.175f) / 0.055f : 1f);
                lSigil.T.position = centerG + Vector3.up * GroundOffsetBase;
                lSigil.T.rotation = Quaternion.Euler(90f, -u * 55f, 0f);
                lSigil.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSigil, new Color(0.96f, 0.94f, 1.18f, a * 0.92f));
            }
            else HideLayer(lSigil);

            var lVortex = c.Layers[1];
            if (t <= 0.19f)
            {
                float u = Mathf.Clamp01(t / 0.18f);
                float crush = EaseInQuad(u);
                float sc = Mathf.Lerp(1.45f, 0.32f, crush) * 1.95f;
                float a = u < 0.32f ? (u / 0.32f) : (u > 0.82f ? 1f - (u - 0.82f) / 0.18f : 1f);
                float bright = Mathf.Lerp(1.0f, 1.85f, crush);
                lVortex.T.position = handAnchor;
                lVortex.T.rotation = GetBillboardRotation(handAnchor) * Quaternion.Euler(0f, 0f, -140f * crush);
                lVortex.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lVortex, new Color(1.02f * bright, 0.95f * bright, 1.18f * bright, a * 0.96f));
            }
            else HideLayer(lVortex);

            var lPillar = c.Layers[2];
            if (t >= 0.165f && t <= 0.325f)
            {
                float u = (t - 0.165f) / 0.16f;
                float slam = EaseOutExpo(Mathf.Clamp01(u / 0.38f));
                float a = u < 0.18f ? (u / 0.18f) : (u < 0.56f ? 1f : 1f - (u - 0.56f) / 0.44f);
                Vector3 p = centerG + Vector3.up * Mathf.Lerp(2.95f, 1.38f, slam);
                lPillar.T.position = p;
                lPillar.T.rotation = GetVerticalBillboardRotation(p);
                lPillar.T.localScale = new Vector3(Mathf.Lerp(1.45f, 2.55f, slam), Mathf.Lerp(3.45f, 2.75f, slam), 1f);
                SetLayerColor(lPillar, new Color(1.38f, 1.18f, 1.05f, a * 0.98f));
            }
            else HideLayer(lPillar);

            var lCrown = c.Layers[3];
            if (t >= 0.172f && t <= 0.42f)
            {
                float dtCrown = t - 0.172f;
                float sc, a;
                if (dtCrown < 0.042f) { float k = EaseOutExpo(dtCrown / 0.042f); sc = Mathf.Lerp(0.45f, 1.04f, k); a = k; }
                else if (dtCrown < 0.105f) { sc = 1.04f; a = 1f; }
                else { float k = (dtCrown - 0.105f) / 0.143f; sc = Mathf.Lerp(1.04f, 1.24f, EaseOutQuad(k)); a = 1f - k; }
                float baseSz = Mathf.Clamp(radius * 0.72f, 2.8f, 4.6f);
                Vector3 p = centerG + Vector3.up * (baseSz * 0.34f);
                lCrown.T.position = p;
                lCrown.T.rotation = GetVerticalBillboardRotation(p);
                lCrown.T.localScale = new Vector3(baseSz * sc, baseSz * 0.88f * sc, 1f);
                SetLayerColor(lCrown, new Color(1.18f, 1.08f, 1.02f, a * 0.96f));
            }
            else HideLayer(lCrown);

            var lStar = c.Layers[4];
            if (t >= 0.170f && t <= 0.315f)
            {
                float u = (t - 0.170f) / 0.145f;
                float sc = u < 0.28f ? Mathf.Lerp(0.40f, 1.25f, EaseOutExpo(u / 0.28f)) : Mathf.Lerp(1.25f, 0.92f, (u - 0.28f) / 0.72f);
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                Vector3 p = centerG + Vector3.up * 0.95f;
                lStar.T.position = p;
                lStar.T.rotation = GetBillboardRotation(p) * Quaternion.Euler(0f, 0f, u * 18f);
                lStar.T.localScale = new Vector3(2.85f * sc, 2.85f * sc, 1f);
                SetLayerColor(lStar, new Color(1.45f, 1.22f, 1.15f, a));
            }
            else HideLayer(lStar);

            var lFissures = c.Layers[5];
            if (t >= 0.165f && t <= 0.985f)
            {
                float u = (t - 0.165f) / 0.82f;
                float sc, a;
                Color tint;
                if (u < 0.14f) { float k = EaseOutExpo(u / 0.14f); sc = Mathf.Lerp(0.28f, 1.02f, k); a = k; tint = Color.Lerp(new Color(1.65f, 1.42f, 1.15f, 1f), new Color(1.38f, 1.12f, 0.86f, 1f), k); }
                else if (u < 0.26f) { float k = (u - 0.14f) / 0.12f; sc = Mathf.Lerp(1.02f, 1.00f, k); a = 1f; tint = new Color(1.30f, 1.02f, 0.78f, 1f); }
                else { float k = (u - 0.26f) / 0.74f; sc = Mathf.Lerp(1.00f, 1.03f, k); a = 1f - EaseInQuad(k); tint = Color.Lerp(new Color(1.22f, 0.90f, 0.65f, 1f), new Color(0.88f, 0.34f, 0.16f, 1f), k); }
                float fDiam = diameter * 0.92f * sc;
                lFissures.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.006f);
                lFissures.T.rotation = Quaternion.Euler(90f, 0f, 0f);
                lFissures.T.localScale = new Vector3(fDiam, fDiam, 1f);
                SetLayerColor(lFissures, new Color(tint.r, tint.g, tint.b, a * 0.96f));
            }
            else HideLayer(lFissures);

            var lHexWave = c.Layers[6];
            if (t >= 0.195f && t <= 0.545f)
            {
                float u = (t - 0.195f) / 0.35f;
                float sc = Mathf.Lerp(0.30f, 1.10f, EaseOutExpo(u)) * diameter;
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lHexWave.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.12f);
                lHexWave.T.rotation = Quaternion.Euler(90f, u * 16f, 0f);
                lHexWave.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lHexWave, new Color(1.36f, 1.12f, 0.88f, a * 0.94f));
            }
            else HideLayer(lHexWave);

            var lPerim = c.Layers[7];
            if (t >= 0.195f && t <= 0.575f)
            {
                float u = (t - 0.195f) / 0.38f;
                float sc, a, bright;
                if (u < 0.28f) { float k = EaseOutExpo(u / 0.28f); sc = Mathf.Lerp(0.35f, 1.04f, k); a = k; bright = 1.42f; }
                else if (u < 0.48f) { float k = (u - 0.28f) / 0.20f; sc = Mathf.Lerp(1.04f, 1.06f, k); a = 1f; bright = 1.24f; }
                else { float k = (u - 0.48f) / 0.52f; sc = Mathf.Lerp(1.06f, 1.22f, EaseOutQuad(k)); a = 1f - k; bright = 1.05f; }
                float pDiam = diameter * sc;
                lPerim.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.013f);
                lPerim.T.rotation = Quaternion.Euler(90f, 0f, 0f);
                lPerim.T.localScale = new Vector3(pDiam, pDiam, 1f);
                SetLayerColor(lPerim, new Color(1.12f * bright, 0.96f * bright, 0.78f * bright, a * 0.95f));
            }
            else HideLayer(lPerim);

            var lShards = c.Layers[8];
            if (t >= 0.205f && t <= 0.55f)
            {
                float u = (t - 0.205f) / 0.345f;
                float sc = Mathf.Lerp(0.45f, 1.32f, EaseOutExpo(u)) * Mathf.Clamp(radius * 0.92f, 3.2f, 5.8f);
                float a = u < 0.16f ? (u / 0.16f) : (1f - (u - 0.16f) / 0.84f);
                Vector3 p = centerG + Vector3.up * Mathf.Lerp(0.85f, 1.55f, EaseOutQuad(u));
                lShards.T.position = p;
                lShards.T.rotation = GetBillboardRotation(p) * Quaternion.Euler(0f, 0f, -12f * u);
                lShards.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShards, new Color(1.08f, 1.02f, 0.98f, a * 0.94f));
            }
            else HideLayer(lShards);

            for (int k = 0; k < PerimeterSpikeCount; k++)
            {
                var lSpike = c.Layers[11 + k];
                float startAt = 0.215f + lSpike.ExtraFloat;
                const float dur = 0.40f;
                if (t >= startAt && t <= startAt + dur)
                {
                    float u = (t - startAt) / dur;
                    float pop = u < 0.24f ? EaseOutBack(u / 0.24f) : (u < 0.62f ? 1f : 1f - EaseInQuad((u - 0.62f) / 0.38f));
                    float a = u < 0.15f ? (u / 0.15f) : (u < 0.64f ? 1f : 1f - (u - 0.64f) / 0.36f);
                    float sz = Mathf.Clamp(radius * 0.34f, 1.35f, 2.25f) * Mathf.Max(0.05f, pop);
                    Vector3 p = lSpike.BasePos + Vector3.up * (sz * 0.36f);
                    lSpike.T.position = p;
                    lSpike.T.rotation = GetVerticalBillboardRotation(p) * Quaternion.Euler(0f, 0f, (k % 2 == 0) ? -8f : 8f);
                    lSpike.T.localScale = new Vector3((k % 2 == 0 ? 1f : -1f) * sz, sz, 1f);
                    SetLayerColor(lSpike, new Color(1.06f, 1.02f, 0.98f, a * 0.95f));
                }
                else HideLayer(lSpike);
            }

            for (int i = 0; i < c.KnockbackEnemies.Count; i++)
            {
                var kb = c.KnockbackEnemies[i];
                Vector3 livePos = kb.Target != null ? kb.Target.position : (kb.StartPos + kb.PushDir * (kb.PushDistance * Mathf.Clamp01((t - 0.185f) / 0.32f)));
                float gY = kb.Target != null ? kb.Target.position.y : kb.GroundY;

                if (t >= 0.185f && t <= 0.525f)
                {
                    float u = (t - 0.185f) / 0.34f;
                    float lenK = u < 0.30f ? Mathf.Lerp(0.25f, 1.0f, EaseOutQuad(u / 0.30f)) : Mathf.Lerp(1.0f, 0.85f, (u - 0.30f) / 0.70f);
                    float a = u < 0.28f ? (u / 0.28f) : (1f - (u - 0.28f) / 0.72f);
                    float slide = u > 0.30f ? Mathf.Lerp(0f, kb.PushDistance * 0.32f, (u - 0.30f) / 0.70f) : 0f;
                    float trailLen = Mathf.Max(1.35f, kb.PushDistance * 1.08f) * lenK;
                    kb.TrailLayer.T.position = new Vector3(kb.StartPos.x, gY + GroundOffsetBase + 0.020f, kb.StartPos.z) + kb.PushDir * (trailLen * 0.48f + slide);
                    kb.TrailLayer.T.rotation = Quaternion.Euler(90f, kb.PushYaw, 0f);
                    kb.TrailLayer.T.localScale = new Vector3(trailLen, 0.92f, 1f);
                    SetLayerColor(kb.TrailLayer, new Color(1.36f, 1.12f, 0.82f, a * 0.94f));
                }
                else HideLayer(kb.TrailLayer);

                if (t >= 0.185f && t <= 0.465f)
                {
                    float u = (t - 0.185f) / 0.28f;
                    float exp = EaseOutExpo(u);
                    float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                    float sc = Mathf.Lerp(0.85f, 1.85f, exp);
                    kb.ArcLayer.T.position = new Vector3(livePos.x, gY + 0.95f, livePos.z) + kb.PushDir * Mathf.Lerp(0.15f, 0.75f, exp);
                    kb.ArcLayer.T.rotation = Quaternion.Euler(58f, kb.PushYaw, 0f);
                    kb.ArcLayer.T.localScale = new Vector3(sc, sc * 0.88f, 1f);
                    SetLayerColor(kb.ArcLayer, new Color(1.38f, 1.10f, 0.82f, a * 0.92f));
                }
                else HideLayer(kb.ArcLayer);

                if (t >= 0.190f && t <= 0.610f)
                {
                    float u = (t - 0.190f) / 0.42f;
                    float pop = u < 0.22f ? EaseOutBack(u / 0.22f) : (u < 0.72f ? 1.0f : 1.0f - (u - 0.72f) / 0.28f * 0.22f);
                    float a = u < 0.16f ? (u / 0.16f) : (u < 0.72f ? 1.0f : 1.0f - (u - 0.72f) / 0.28f);
                    Vector3 headPos = new Vector3(livePos.x, gY + 2.38f + 0.08f * Mathf.Sin(u * Mathf.PI), livePos.z);
                    float sz = 0.82f * Mathf.Max(0.1f, pop);
                    kb.StaggerEmblemLayer.T.position = headPos;
                    kb.StaggerEmblemLayer.T.rotation = GetBillboardRotation(headPos);
                    kb.StaggerEmblemLayer.T.localScale = new Vector3(sz, sz, 1f);
                    SetLayerColor(kb.StaggerEmblemLayer, new Color(1.12f, 1.04f, 0.92f, a * 0.96f));
                }
                else HideLayer(kb.StaggerEmblemLayer);
            }

            var lEmbers = c.Layers[9];
            if (t >= 0.50f && t <= 0.99f)
            {
                float u = (t - 0.50f) / 0.49f;
                Vector3 p = centerG + Vector3.up * Mathf.Lerp(0.60f, 2.25f, EaseOutQuad(u));
                lEmbers.T.position = p;
                lEmbers.T.rotation = GetVerticalBillboardRotation(p);
                lEmbers.T.localScale = new Vector3(Mathf.Clamp(radius * 0.92f, 3.0f, 5.4f), 2.25f, 1f);
                SetLayerColor(lEmbers, new Color(1.25f, 1.02f, 0.78f, Mathf.Sin(u * Mathf.PI) * 0.88f));
            }
            else HideLayer(lEmbers);

            var lHeat = c.Layers[10];
            if (t >= 0.52f && t <= 1.00f)
            {
                float u = (t - 0.52f) / 0.48f;
                Vector3 p = centerG + Vector3.up * Mathf.Lerp(0.75f, 2.40f, EaseOutQuad(u));
                lHeat.T.position = p;
                lHeat.T.rotation = GetVerticalBillboardRotation(p);
                lHeat.T.localScale = new Vector3(Mathf.Clamp(radius * 0.86f, 2.8f, 4.8f), 2.15f, 1f);
                SetLayerColor(lHeat, new Color(1.18f, 0.96f, 0.74f, Mathf.Sin(u * Mathf.PI) * 0.76f));
            }
            else HideLayer(lHeat);
        }

        // =========================================================================
        // 2. QUEBRA DE ARMA (van_break_weapon) — -30% ATK (~1.15s)
        // =========================================================================
        private void BuildWeaponBreakLayers(ActiveVanguardCast c)
        {
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 air = tgtG + Vector3.up * 1.15f;

            // 0: wbreak_a5 (Mira morsa no solo)
            // 1: wbreak_b5 (Selo octogonal de forja no solo)
            // 2: wbreak_b6 (Onda dupla de choque no solo)
            // 3: wbreak_a6 (Linhas V no solo orientadas no golpe)
            // 4: wbreak_a1 (Morsa mecânica fechando)
            // 5: wbreak_b1 (Prensa bigorna cravando)
            // 6: wbreak_a2 (Corte diagonal incandescente)
            // 7: wbreak_b2 (Arcos duplos de cisalhamento)
            // 8: wbreak_a3 (Espada partindo ao meio com hit-stop 50ms)
            // 9: wbreak_b3 (Espada acorrentada)
            // 10: wbreak_a4 (Estilhaços caindo)
            // 11: wbreak_b8 (Lascas metálicas ejetando)
            // 12: wbreak_b4 (Fagulhas de forja)
            // 13: wbreak_a7 (Emblema grampo na espada)
            // 14: wbreak_b7 (Triplo chevron -30% ATK acima da cabeça)
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A5_Sight",   "wbreak_a5", additive: true,  tgtG + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B5_Forge",   "wbreak_b5", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.006f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B6_Wave",    "wbreak_b6", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.012f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A6_VLines",  "wbreak_a6", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.018f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A1_Vise",    "wbreak_a1", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B1_Anvil",   "wbreak_b1", additive: false, tgtG + Vector3.up * 0.65f));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A2_Slash",   "wbreak_a2", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B2_Shear",   "wbreak_b2", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A3_Snap",    "wbreak_a3", additive: false, air + Vector3.up * 0.15f));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B3_Chained", "wbreak_b3", additive: false, air + Vector3.up * 0.25f));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A4_Debris",  "wbreak_a4", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B8_Shards",  "wbreak_b8", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B4_Sparks",  "wbreak_b4", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_A7_Clamp",   "wbreak_a7", additive: false, tgtG + Vector3.up * 2.15f));
            c.Layers.Add(CreateLayer(c.Root.transform, "WBreak_B7_AtkDown", "wbreak_b7", additive: false, tgtG + Vector3.up * 2.65f));
        }

        private void UpdateWeaponBreak(ActiveVanguardCast c)
        {
            float t = c.Elapsed;
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 air = tgtG + Vector3.up * 1.15f;
            Quaternion cam = GetBillboardRotation(air);

            // Fase 1: Mira morsa (0..260ms) + Morsa fechando (0..220ms) + Prensa bigorna (40..300ms)
            var lSight = c.Layers[0];
            if (t <= 0.26f)
            {
                float u = t / 0.26f;
                float sc = Mathf.Lerp(2.85f, 1.85f, EaseOutExpo(u));
                float a = u < 0.25f ? (u / 0.25f) : (1f - (u - 0.25f) / 0.75f);
                lSight.T.position = tgtG + Vector3.up * GroundOffsetBase;
                lSight.T.rotation = Quaternion.Euler(90f, u * 35f, 0f);
                lSight.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSight, new Color(1.22f, 0.98f, 0.76f, a * 0.92f));
            }
            else HideLayer(lSight);

            var lVise = c.Layers[4];
            if (t <= 0.22f)
            {
                float u = t / 0.22f;
                float clamp = EaseInQuad(Mathf.Clamp01(u / 0.72f));
                float sc = Mathf.Lerp(2.45f, 1.55f, clamp);
                float a = u < 0.22f ? (u / 0.22f) : (u > 0.78f ? 1f - (u - 0.78f) / 0.22f : 1f);
                lVise.T.position = air;
                lVise.T.rotation = cam * Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, 4f, clamp));
                lVise.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lVise, new Color(1.12f, 1.04f, 0.94f, a * 0.96f));
            }
            else HideLayer(lVise);

            var lAnvil = c.Layers[5];
            if (t >= 0.04f && t <= 0.30f)
            {
                float u = (t - 0.04f) / 0.26f;
                float drop = EaseOutExpo(Mathf.Clamp01(u / 0.45f));
                float a = u < 0.20f ? (u / 0.20f) : (u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f);
                Vector3 p = tgtG + Vector3.up * Mathf.Lerp(1.65f, 0.68f, drop);
                lAnvil.T.position = p;
                lAnvil.T.rotation = GetVerticalBillboardRotation(p);
                lAnvil.T.localScale = new Vector3(1.55f, 1.55f, 1f);
                SetLayerColor(lAnvil, new Color(1.08f, 1.02f, 0.95f, a * 0.92f));
            }
            else HideLayer(lAnvil);

            // Fase 2: Corte diagonal + Arcos de cisalhamento + Espada partindo (hit-stop 50ms!) + Onda dupla + Linhas V
            var lSlash = c.Layers[6];
            if (t >= 0.16f && t <= 0.34f)
            {
                float u = (t - 0.16f) / 0.18f;
                float sc = Mathf.Lerp(1.35f, 2.65f, EaseOutExpo(u));
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lSlash.T.position = air + c.AttackDir * Mathf.Lerp(-0.35f, 0.35f, u);
                lSlash.T.rotation = cam * Quaternion.Euler(0f, 0f, Mathf.Lerp(-24f, 16f, u));
                lSlash.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSlash, new Color(1.42f, 1.18f, 0.88f, a));
            }
            else HideLayer(lSlash);

            var lShear = c.Layers[7];
            if (t >= 0.165f && t <= 0.38f)
            {
                float u = (t - 0.165f) / 0.215f;
                float sc = Mathf.Lerp(2.35f, 1.35f, EaseOutExpo(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lShear.T.position = air;
                lShear.T.rotation = cam;
                lShear.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShear, new Color(1.32f, 1.15f, 0.96f, a * 0.96f));
            }
            else HideLayer(lShear);

            var lSnap = c.Layers[8];
            if (t >= 0.18f && t <= 0.46f)
            {
                float dtS = t - 0.18f;
                float sc, a;
                if (dtS < 0.042f) { float k = EaseOutExpo(dtS / 0.042f); sc = Mathf.Lerp(0.85f, 2.25f, k); a = k; }
                else if (dtS < 0.095f) { sc = 2.25f; a = 1f; } // ~53ms hit-stop visual na lâmina partida!
                else { float k = (dtS - 0.095f) / 0.185f; sc = Mathf.Lerp(2.25f, 2.55f, EaseOutQuad(k)); a = 1f - k; }
                lSnap.T.position = air + Vector3.up * 0.14f;
                lSnap.T.rotation = cam;
                lSnap.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSnap, new Color(1.18f, 1.08f, 0.96f, a * 0.98f));
            }
            else HideLayer(lSnap);

            var lWave = c.Layers[2];
            if (t >= 0.18f && t <= 0.52f)
            {
                float u = (t - 0.18f) / 0.34f;
                float sc = Mathf.Lerp(0.85f, 3.25f, EaseOutExpo(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lWave.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.012f);
                lWave.T.rotation = Quaternion.Euler(90f, u * 22f, 0f);
                lWave.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lWave, new Color(1.18f, 1.12f, 1.15f, a * 0.90f));
            }
            else HideLayer(lWave);

            var lVLines = c.Layers[3];
            if (t >= 0.18f && t <= 0.48f)
            {
                float u = (t - 0.18f) / 0.30f;
                float sc = Mathf.Lerp(1.10f, 2.45f, EaseOutExpo(u));
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lVLines.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.018f) + c.AttackDir * Mathf.Lerp(0f, 0.45f, u);
                lVLines.T.rotation = Quaternion.Euler(90f, c.AttackYaw, 0f);
                lVLines.T.localScale = new Vector3(sc, sc * 0.85f, 1f);
                SetLayerColor(lVLines, new Color(1.30f, 1.05f, 0.78f, a * 0.92f));
            }
            else HideLayer(lVLines);

            // Fase 3: Selo octogonal de forja + Espada acorrentada + Emblema grampo + Triplo chevron -30% ATK
            var lForge = c.Layers[1];
            if (t >= 0.22f && t <= 1.05f)
            {
                float u = (t - 0.22f) / 0.83f;
                float a = u < 0.16f ? (u / 0.16f) : (u < 0.70f ? 1f : 1f - (u - 0.70f) / 0.30f);
                float sc = Mathf.Lerp(2.25f, 2.65f, EaseOutQuad(Mathf.Clamp01(u * 2.5f)));
                lForge.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.006f);
                lForge.T.rotation = Quaternion.Euler(90f, -t * 18f, 0f);
                lForge.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lForge, new Color(1.18f, 0.94f, 0.72f, a * 0.86f));
            }
            else HideLayer(lForge);

            var lChained = c.Layers[9];
            if (t >= 0.34f && t <= 1.08f)
            {
                float u = (t - 0.34f) / 0.74f;
                float pop = u < 0.20f ? EaseOutBack(u / 0.20f) : 1f;
                float a = u < 0.16f ? (u / 0.16f) : (u < 0.72f ? 1f : 1f - (u - 0.72f) / 0.28f);
                Vector3 p = air + Vector3.up * (0.25f + 0.06f * Mathf.Sin(t * 7f));
                lChained.T.position = p;
                lChained.T.rotation = GetBillboardRotation(p);
                lChained.T.localScale = new Vector3(1.55f * pop, 1.55f * pop, 1f);
                SetLayerColor(lChained, new Color(1.05f, 1.02f, 0.98f, a * 0.92f));
            }
            else HideLayer(lChained);

            var lClamp = c.Layers[13];
            if (t >= 0.28f && t <= 0.74f)
            {
                float u = (t - 0.28f) / 0.46f;
                float pop = u < 0.24f ? EaseOutBack(u / 0.24f) : 1f;
                float a = u < 0.18f ? (u / 0.18f) : (u < 0.68f ? 1f : 1f - (u - 0.68f) / 0.32f);
                Vector3 p = tgtG + Vector3.up * 2.15f;
                lClamp.T.position = p;
                lClamp.T.rotation = GetBillboardRotation(p);
                lClamp.T.localScale = new Vector3(0.92f * pop, 0.92f * pop, 1f);
                SetLayerColor(lClamp, new Color(1.12f, 1.04f, 0.92f, a * 0.95f));
            }
            else HideLayer(lClamp);

            var lAtkDown = c.Layers[14];
            if (t >= 0.42f && t <= 1.12f)
            {
                float u = (t - 0.42f) / 0.70f;
                float a = u < 0.18f ? (u / 0.18f) : (u < 0.72f ? 1f : 1f - (u - 0.72f) / 0.28f);
                Vector3 p = tgtG + Vector3.up * Mathf.Lerp(2.68f, 2.38f, EaseOutQuad(u));
                lAtkDown.T.position = p;
                lAtkDown.T.rotation = GetBillboardRotation(p);
                lAtkDown.T.localScale = new Vector3(0.86f, 0.86f, 1f);
                SetLayerColor(lAtkDown, new Color(1.16f, 1.00f, 0.86f, a * 0.96f));
            }
            else HideLayer(lAtkDown);

            // Fase 4: Estilhaços + Lascas + Fagulhas
            var lDebris = c.Layers[10];
            if (t >= 0.24f && t <= 0.86f)
            {
                float u = (t - 0.24f) / 0.62f;
                float a = u < 0.15f ? (u / 0.15f) : (1f - (u - 0.15f) / 0.85f);
                Vector3 p = air + Vector3.up * Mathf.Lerp(0.45f, -0.45f, EaseInQuad(u));
                lDebris.T.position = p;
                lDebris.T.rotation = GetBillboardRotation(p);
                lDebris.T.localScale = new Vector3(1.85f, 1.85f, 1f);
                SetLayerColor(lDebris, new Color(1.06f, 1.02f, 0.98f, a * 0.90f));
            }
            else HideLayer(lDebris);

            var lShards = c.Layers[11];
            if (t >= 0.20f && t <= 0.62f)
            {
                float u = (t - 0.20f) / 0.42f;
                float sc = Mathf.Lerp(0.95f, 2.65f, EaseOutExpo(u));
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                lShards.T.position = air;
                lShards.T.rotation = cam * Quaternion.Euler(0f, 0f, u * 18f);
                lShards.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShards, new Color(1.08f, 1.04f, 1.00f, a * 0.94f));
            }
            else HideLayer(lShards);

            var lSparks = c.Layers[12];
            if (t >= 0.22f && t <= 1.05f)
            {
                float u = (t - 0.22f) / 0.83f;
                float sc = Mathf.Lerp(1.25f, 2.75f, EaseOutQuad(u));
                lSparks.T.position = air + Vector3.up * (0.25f * u);
                lSparks.T.rotation = cam;
                lSparks.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSparks, new Color(1.32f, 1.08f, 0.80f, Mathf.Sin(u * Mathf.PI) * 0.92f));
            }
            else HideLayer(lSparks);
        }

        // =========================================================================
        // 3. RUPTURA DE COURAÇA (van_break_armor) — -35% DEF 3 turnos (~1.18s)
        // =========================================================================
        private void BuildCuirassRuptureLayers(ActiveVanguardCast c)
        {
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 air = tgtG + Vector3.up * 1.15f;

            // 0: cuirass_b5 (Trilho de carga no solo)
            // 1: cuirass_b7 (Retículo 6 pontas)
            // 2: cuirass_a1 (Cunha espiral)
            // 3: cuirass_a2 (Jato perfurante horizontal com rebites)
            // 4: cuirass_b1 (Clarão X)
            // 5: cuirass_a6 (Anel de espinhos)
            // 6: cuirass_a3 (Peitoral rachando)
            // 7: cuirass_b2 (Couraça abrindo em 2 metades)
            // 8: cuirass_b3 (Malha de fissuras no torso)
            // 9: cuirass_a5 (Hexágono partido no solo)
            // 10: cuirass_b6 (Hexágono rachado no solo)
            // 11: cuirass_b8 (Parafusos e porcas voando)
            // 12: cuirass_a4 (Núcleo com 3 losangos)
            // 13: cuirass_b4 (Arco 3 cristais - 3 turnos)
            // 14: cuirass_a7 (Emblema couraça partida)
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B5_Rail",    "cuirass_b5", additive: true,  tgtG + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B7_Reticle", "cuirass_b7", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A1_Drill",   "cuirass_a1", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A2_Jet",     "cuirass_a2", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B1_XFlash",  "cuirass_b1", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A6_Spikes",  "cuirass_a6", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A3_Chest",   "cuirass_a3", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B2_Split",   "cuirass_b2", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B3_Mesh",    "cuirass_b3", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A5_HexCut",  "cuirass_a5", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.008f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B6_HexCrk",  "cuirass_b6", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.014f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B8_Bolts",   "cuirass_b8", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A4_Core",    "cuirass_a4", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_B4_3Cryst",  "cuirass_b4", additive: true,  tgtG + Vector3.up * 2.55f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Cuirass_A7_Emblem",  "cuirass_a7", additive: false, tgtG + Vector3.up * 2.18f));
        }

        private void UpdateCuirassRupture(ActiveVanguardCast c)
        {
            float t = c.Elapsed;
            Vector3 casterG = new Vector3(c.CasterPos.x, c.GroundY, c.CasterPos.z);
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 air = tgtG + Vector3.up * 1.15f;
            Quaternion cam = GetBillboardRotation(air);

            // Fase 1: Trilho de carga no solo (0..380ms) + Retículo 6 pontas (0..220ms) + Cunha espiral (0..200ms)
            var lRail = c.Layers[0];
            if (t <= 0.40f)
            {
                float u = t / 0.40f;
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                float dist = Mathf.Clamp(Vector3.Distance(casterG, tgtG), 1.8f, 5.2f);
                lRail.T.position = (casterG + tgtG) * 0.5f + Vector3.up * GroundOffsetBase;
                // No sprite cuirass_b5, a seta do trilho aponta em diagonal +45° no quad -> compensar -45°
                lRail.T.rotation = Quaternion.Euler(90f, c.AttackYaw - 45f, 0f);
                lRail.T.localScale = new Vector3(dist * 1.12f, dist * 1.12f, 1f);
                SetLayerColor(lRail, new Color(1.30f, 1.02f, 0.72f, a * 0.90f));
            }
            else HideLayer(lRail);

            var lRet = c.Layers[1];
            if (t <= 0.22f)
            {
                float u = t / 0.22f;
                float sc = Mathf.Lerp(2.35f, 1.25f, EaseOutExpo(u));
                float a = u < 0.25f ? (u / 0.25f) : (1f - (u - 0.25f) / 0.75f);
                lRet.T.position = air;
                lRet.T.rotation = cam * Quaternion.Euler(0f, 0f, u * 45f);
                lRet.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lRet, new Color(1.32f, 1.06f, 0.74f, a * 0.95f));
            }
            else HideLayer(lRet);

            var lDrill = c.Layers[2];
            if (t <= 0.21f)
            {
                float u = t / 0.21f;
                Vector3 pos = Vector3.Lerp(casterG + Vector3.up * 1.15f, air - c.AttackDir * 0.35f, EaseInQuad(u));
                float a = u < 0.25f ? (u / 0.25f) : (1f - (u - 0.25f) / 0.75f);
                lDrill.T.position = pos;
                lDrill.T.rotation = Quaternion.Euler(52f, c.AttackYaw, 0f);
                lDrill.T.localScale = new Vector3(1.85f, 1.85f, 1f);
                SetLayerColor(lDrill, new Color(1.35f, 1.14f, 0.80f, a * 0.96f));
            }
            else HideLayer(lDrill);

            // Fase 2: Jato perfurante horizontal + Clarão X + Anel espinhos + Parafusos/porcas
            var lJet = c.Layers[3];
            if (t >= 0.16f && t <= 0.38f)
            {
                float u = (t - 0.16f) / 0.22f;
                Vector3 pos = Vector3.Lerp(casterG + Vector3.up * 1.15f, air + c.AttackDir * 0.55f, EaseOutExpo(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lJet.T.position = pos;
                lJet.T.rotation = Quaternion.Euler(54f, c.AttackYaw, 0f);
                lJet.T.localScale = new Vector3(2.45f, 1.65f, 1f);
                SetLayerColor(lJet, new Color(1.45f, 1.18f, 0.84f, a));
            }
            else HideLayer(lJet);

            var lXFlash = c.Layers[4];
            if (t >= 0.18f && t <= 0.34f)
            {
                float u = (t - 0.18f) / 0.16f;
                float sc = u < 0.28f ? Mathf.Lerp(0.55f, 2.55f, EaseOutExpo(u / 0.28f)) : Mathf.Lerp(2.55f, 1.95f, (u - 0.28f) / 0.72f);
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lXFlash.T.position = air;
                lXFlash.T.rotation = cam * Quaternion.Euler(0f, 0f, u * 16f);
                lXFlash.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lXFlash, new Color(1.50f, 1.24f, 0.92f, a));
            }
            else HideLayer(lXFlash);

            var lSpikes = c.Layers[5];
            if (t >= 0.185f && t <= 0.44f)
            {
                float u = (t - 0.185f) / 0.255f;
                float sc = Mathf.Lerp(0.85f, 2.75f, EaseOutExpo(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lSpikes.T.position = air;
                lSpikes.T.rotation = cam * Quaternion.Euler(0f, 0f, -u * 20f);
                lSpikes.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSpikes, new Color(1.38f, 1.12f, 0.78f, a * 0.94f));
            }
            else HideLayer(lSpikes);

            var lBolts = c.Layers[11];
            if (t >= 0.20f && t <= 0.72f)
            {
                float u = (t - 0.20f) / 0.52f;
                float sc = Mathf.Lerp(0.90f, 2.70f, EaseOutExpo(u));
                float a = u < 0.16f ? (u / 0.16f) : (1f - (u - 0.16f) / 0.84f);
                lBolts.T.position = air + Vector3.up * Mathf.Lerp(0.15f, -0.35f, EaseInQuad(u));
                lBolts.T.rotation = cam * Quaternion.Euler(0f, 0f, u * 26f);
                lBolts.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lBolts, new Color(1.08f, 1.02f, 0.96f, a * 0.94f));
            }
            else HideLayer(lBolts);

            // Fase 3: Peitoral rachando (hit-stop) -> Couraça abrindo em 2 metades + Malha no torso + Hexágonos no solo
            var lChest = c.Layers[6];
            if (t >= 0.19f && t <= 0.45f)
            {
                float dtC = t - 0.19f;
                float sc = dtC < 0.05f ? Mathf.Lerp(1.25f, 1.95f, EaseOutExpo(dtC / 0.05f)) : 1.95f;
                float a = dtC < 0.04f ? (dtC / 0.04f) : (dtC < 0.11f ? 1f : 1f - (dtC - 0.11f) / 0.15f);
                lChest.T.position = air;
                lChest.T.rotation = cam;
                lChest.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lChest, new Color(1.12f, 1.04f, 0.96f, a * 0.96f));
            }
            else HideLayer(lChest);

            var lSplit = c.Layers[7];
            if (t >= 0.34f && t <= 0.78f)
            {
                float u = (t - 0.34f) / 0.44f;
                float sc = Mathf.Lerp(1.85f, 2.35f, EaseOutQuad(u));
                float a = u < 0.18f ? (u / 0.18f) : (u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f);
                lSplit.T.position = air;
                lSplit.T.rotation = cam;
                lSplit.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lSplit, new Color(1.10f, 1.04f, 0.98f, a * 0.94f));
            }
            else HideLayer(lSplit);

            var lMesh = c.Layers[8];
            if (t >= 0.28f && t <= 1.05f)
            {
                float u = (t - 0.28f) / 0.77f;
                float a = u < 0.15f ? (u / 0.15f) : (u < 0.68f ? 1f : 1f - (u - 0.68f) / 0.32f);
                float pulse = 1f + 0.06f * Mathf.Sin(t * 14f);
                lMesh.T.position = air;
                lMesh.T.rotation = cam;
                lMesh.T.localScale = new Vector3(1.65f * pulse, 1.65f * pulse, 1f);
                SetLayerColor(lMesh, new Color(1.36f, 1.04f, 0.72f, a * 0.92f));
            }
            else HideLayer(lMesh);

            var lHexCut = c.Layers[9];
            var lHexCrk = c.Layers[10];
            if (t >= 0.19f && t <= 1.08f)
            {
                float u = (t - 0.19f) / 0.89f;
                float a = u < 0.14f ? (u / 0.14f) : (u < 0.72f ? 1f : 1f - (u - 0.72f) / 0.28f);
                float sc = Mathf.Lerp(1.35f, 2.75f, EaseOutExpo(Mathf.Clamp01(u * 3.2f)));
                lHexCut.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.008f);
                lHexCut.T.rotation = Quaternion.Euler(90f, 0f, 0f);
                lHexCut.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lHexCut, new Color(1.26f, 1.02f, 0.74f, a * 0.86f));

                lHexCrk.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.014f);
                lHexCrk.T.rotation = Quaternion.Euler(90f, 15f, 0f);
                lHexCrk.T.localScale = new Vector3(sc * 0.88f, sc * 0.88f, 1f);
                SetLayerColor(lHexCrk, new Color(1.34f, 0.96f, 0.64f, a * 0.90f));
            }
            else { HideLayer(lHexCut); HideLayer(lHexCrk); }

            // Fase 4: Núcleo 3 losangos + Arco 3 cristais (3 turnos) + Emblema couraça
            var lCore = c.Layers[12];
            if (t >= 0.42f && t <= 1.12f)
            {
                float u = (t - 0.42f) / 0.70f;
                lCore.T.position = air;
                lCore.T.rotation = cam * Quaternion.Euler(0f, 0f, t * 48f);
                lCore.T.localScale = new Vector3(1.65f, 1.65f, 1f);
                SetLayerColor(lCore, new Color(1.32f, 1.10f, 0.76f, Mathf.Sin(u * Mathf.PI) * 0.82f));
            }
            else HideLayer(lCore);

            var lEmb = c.Layers[14];
            var lCryst = c.Layers[13];
            if (t >= 0.36f && t <= 1.15f)
            {
                float u = (t - 0.36f) / 0.79f;
                float pop = u < 0.18f ? EaseOutBack(u / 0.18f) : 1f;
                float a = u < 0.15f ? (u / 0.15f) : (u < 0.74f ? 1f : 1f - (u - 0.74f) / 0.26f);
                Vector3 pEmb = tgtG + Vector3.up * 2.15f;
                lEmb.T.position = pEmb;
                lEmb.T.rotation = GetBillboardRotation(pEmb);
                lEmb.T.localScale = new Vector3(0.86f * pop, 0.86f * pop, 1f);
                SetLayerColor(lEmb, new Color(1.12f, 1.04f, 0.94f, a * 0.96f));

                Vector3 pCry = tgtG + Vector3.up * (2.62f + 0.06f * Mathf.Sin(t * 7f));
                lCryst.T.position = pCry;
                lCryst.T.rotation = GetBillboardRotation(pCry);
                lCryst.T.localScale = new Vector3(1.15f * pop, 1.15f * pop, 1f);
                SetLayerColor(lCryst, new Color(1.35f, 1.16f, 0.78f, a * 0.94f));
            }
            else { HideLayer(lEmb); HideLayer(lCryst); }
        }

        // =========================================================================
        // 4. FREIO CINÉTICO (van_kinetic_brake) — -50% CT / Slow (~1.35s)
        // =========================================================================
        private void BuildKineticBrakeLayers(ActiveVanguardCast c)
        {
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 air = tgtG + Vector3.up * 1.10f;

            // 0: kbrake_a6 (Anéis índigo no solo)
            // 1: kbrake_a5 (Decalque engrenagens no solo)
            // 2: kbrake_b5 (Âncora + balança no solo)
            // 3: kbrake_b6 (Rastro de frenagem no solo)
            // 4: kbrake_a1 (Pinças bronze fechando)
            // 5: kbrake_b1 (Braçadeiras bronze + arco ciano)
            // 6: kbrake_a2 (Engrenagens engripadas - trava seca 2 passos!)
            // 7: kbrake_a3 (Feixes verticais descendentes)
            // 8: kbrake_b2 (Cúpula gravidade esmagando)
            // 9: kbrake_b3 (Descarga ciano)
            // 10: kbrake_a4 (Anel estático)
            // 11: kbrake_b8 (Engrenagens/pinos soltando)
            // 12: kbrake_b4 (Fitas índigo residuais)
            // 13: kbrake_a7 (Emblema Slow)
            // 14: kbrake_b7 (Grampo barra CT)
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A6_Rings",   "kbrake_a6", additive: true,  tgtG + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A5_GearsG",  "kbrake_a5", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.006f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B5_Anchor",  "kbrake_b5", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.012f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B6_Skid",    "kbrake_b6", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.018f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A1_Clamps",  "kbrake_a1", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B1_Braces",  "kbrake_b1", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A2_JamGear", "kbrake_a2", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A3_VBeams",  "kbrake_a3", additive: true,  tgtG + Vector3.up * 1.45f));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B2_Dome",    "kbrake_b2", additive: true,  tgtG + Vector3.up * 1.15f));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B3_Zap",     "kbrake_b3", additive: true,  tgtG + Vector3.up * 0.95f));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A4_StatRng", "kbrake_a4", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B8_Pins",    "kbrake_b8", additive: false, air));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B4_Ribbons", "kbrake_b4", additive: true,  air));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_A7_Slow",    "kbrake_a7", additive: false, tgtG + Vector3.up * 2.20f));
            c.Layers.Add(CreateLayer(c.Root.transform, "KBrake_B7_CTClamp", "kbrake_b7", additive: false, tgtG + Vector3.up * 2.72f));
        }

        private void UpdateKineticBrake(ActiveVanguardCast c)
        {
            float t = c.Elapsed;
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 air = tgtG + Vector3.up * 1.10f;
            Quaternion cam = GetBillboardRotation(air);

            // Fase 1: Pinças + Braçadeiras + Anéis índigo fechando (0..220ms)
            var lRings = c.Layers[0];
            if (t <= 0.34f)
            {
                float u = t / 0.34f;
                float sc = Mathf.Lerp(3.15f, 1.95f, EaseOutExpo(u));
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lRings.T.position = tgtG + Vector3.up * GroundOffsetBase;
                lRings.T.rotation = Quaternion.Euler(90f, -u * 40f, 0f);
                lRings.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lRings, new Color(0.92f, 1.05f, 1.32f, a * 0.92f));
            }
            else HideLayer(lRings);

            var lClamps = c.Layers[4];
            if (t <= 0.24f)
            {
                float u = t / 0.24f;
                float clamp = EaseInQuad(Mathf.Clamp01(u / 0.72f));
                float sc = Mathf.Lerp(2.55f, 1.60f, clamp);
                float a = u < 0.20f ? (u / 0.20f) : (u > 0.76f ? 1f - (u - 0.76f) / 0.24f : 1f);
                lClamps.T.position = air;
                lClamps.T.rotation = cam;
                lClamps.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lClamps, new Color(1.06f, 1.08f, 1.14f, a * 0.96f));
            }
            else HideLayer(lClamps);

            var lBraces = c.Layers[5];
            if (t >= 0.06f && t <= 0.32f)
            {
                float u = (t - 0.06f) / 0.26f;
                float snap = EaseOutExpo(Mathf.Clamp01(u / 0.45f));
                float a = u < 0.20f ? (u / 0.20f) : (u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f);
                lBraces.T.position = air;
                lBraces.T.rotation = cam;
                lBraces.T.localScale = new Vector3(Mathf.Lerp(2.35f, 1.72f, snap), 1.72f, 1f);
                SetLayerColor(lBraces, new Color(1.08f, 1.12f, 1.22f, a * 0.96f));
            }
            else HideLayer(lBraces);

            // Fase 2: Engrenagens engripadas (trava seca em 2 passos!) + Feixes verticais + Cúpula gravidade + Descarga
            var lJam = c.Layers[6];
            if (t >= 0.17f && t <= 0.56f)
            {
                float u = (t - 0.17f) / 0.39f;
                // Trava mecânica pesada em 2 passos discretos (steps(2))!
                float stepRot = u < 0.45f ? (Mathf.Floor((u / 0.45f) * 2f) / 2f) * 28f : 28f;
                float a = u < 0.14f ? (u / 0.14f) : (u < 0.72f ? 1f : 1f - (u - 0.72f) / 0.28f);
                lJam.T.position = air;
                lJam.T.rotation = cam * Quaternion.Euler(0f, 0f, -stepRot);
                lJam.T.localScale = new Vector3(1.92f, 1.92f, 1f);
                SetLayerColor(lJam, new Color(1.12f, 1.14f, 1.22f, a * 0.98f));
            }
            else HideLayer(lJam);

            var lVBeams = c.Layers[7];
            if (t >= 0.175f && t <= 0.46f)
            {
                float u = (t - 0.175f) / 0.285f;
                float drop = EaseOutExpo(Mathf.Clamp01(u / 0.40f));
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                Vector3 p = tgtG + Vector3.up * Mathf.Lerp(2.35f, 1.20f, drop);
                lVBeams.T.position = p;
                lVBeams.T.rotation = GetVerticalBillboardRotation(p);
                lVBeams.T.localScale = new Vector3(2.25f, 2.55f, 1f);
                SetLayerColor(lVBeams, new Color(0.92f, 1.28f, 1.48f, a * 0.94f));
            }
            else HideLayer(lVBeams);

            var lDome = c.Layers[8];
            if (t >= 0.20f && t <= 0.82f)
            {
                float u = (t - 0.20f) / 0.62f;
                float crush = EaseOutExpo(Mathf.Clamp01(u / 0.35f));
                float a = u < 0.18f ? (u / 0.18f) : (u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f);
                Vector3 p = tgtG + Vector3.up * Mathf.Lerp(1.55f, 1.05f, crush);
                lDome.T.position = p;
                lDome.T.rotation = GetVerticalBillboardRotation(p);
                lDome.T.localScale = new Vector3(2.65f, Mathf.Lerp(2.95f, 2.15f, crush), 1f);
                SetLayerColor(lDome, new Color(0.90f, 1.08f, 1.38f, a * 0.82f));
            }
            else HideLayer(lDome);

            var lZap = c.Layers[9];
            if (t >= 0.19f && t <= 0.48f)
            {
                float u = (t - 0.19f) / 0.29f;
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                Vector3 p = tgtG + Vector3.up * 0.95f;
                lZap.T.position = p;
                lZap.T.rotation = GetVerticalBillboardRotation(p);
                lZap.T.localScale = new Vector3(2.20f, 2.15f, 1f);
                SetLayerColor(lZap, new Color(0.96f, 1.34f, 1.52f, a * 0.95f));
            }
            else HideLayer(lZap);

            var lPins = c.Layers[11];
            if (t >= 0.22f && t <= 0.66f)
            {
                float u = (t - 0.22f) / 0.44f;
                float sc = Mathf.Lerp(0.85f, 2.45f, EaseOutExpo(u));
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                lPins.T.position = air;
                lPins.T.rotation = cam * Quaternion.Euler(0f, 0f, u * 35f);
                lPins.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lPins, new Color(1.08f, 1.12f, 1.18f, a * 0.92f));
            }
            else HideLayer(lPins);

            // Fase 3: Engrenagens solo + Âncora/balança + Rastro frenagem + Anel estático + Emblema Slow + Grampo CT
            var lGearsG = c.Layers[1];
            var lAnchor = c.Layers[2];
            if (t >= 0.22f && t <= 1.24f)
            {
                float u = (t - 0.22f) / 1.02f;
                float a = u < 0.14f ? (u / 0.14f) : (u < 0.72f ? 1f : 1f - (u - 0.72f) / 0.28f);
                float rotLock = u < 0.22f ? (u / 0.22f) * 32f : 32f;
                lGearsG.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.006f);
                lGearsG.T.rotation = Quaternion.Euler(90f, rotLock, 0f);
                lGearsG.T.localScale = new Vector3(2.85f, 2.85f, 1f);
                SetLayerColor(lGearsG, new Color(0.94f, 1.16f, 1.32f, a * 0.88f));

                lAnchor.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.012f);
                lAnchor.T.rotation = Quaternion.Euler(90f, 0f, 0f);
                lAnchor.T.localScale = new Vector3(2.45f, 2.45f, 1f);
                SetLayerColor(lAnchor, new Color(0.98f, 1.08f, 1.30f, a * 0.90f));
            }
            else { HideLayer(lGearsG); HideLayer(lAnchor); }

            var lSkid = c.Layers[3];
            if (t >= 0.19f && t <= 0.68f)
            {
                float u = (t - 0.19f) / 0.49f;
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lSkid.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.018f) - c.AttackDir * 0.35f;
                lSkid.T.rotation = Quaternion.Euler(90f, c.AttackYaw, 0f);
                lSkid.T.localScale = new Vector3(2.35f, 1.10f, 1f);
                SetLayerColor(lSkid, new Color(0.95f, 1.24f, 1.40f, a * 0.90f));
            }
            else HideLayer(lSkid);

            var lStat = c.Layers[10];
            if (t >= 0.36f && t <= 1.20f)
            {
                float u = (t - 0.36f) / 0.84f;
                float a = u < 0.16f ? (u / 0.16f) : (u < 0.72f ? 1f : 1f - (u - 0.72f) / 0.28f);
                lStat.T.position = air;
                lStat.T.rotation = cam * Quaternion.Euler(0f, 0f, -t * 14f);
                lStat.T.localScale = new Vector3(1.68f, 1.68f, 1f);
                SetLayerColor(lStat, new Color(1.06f, 1.14f, 1.24f, a * 0.88f));
            }
            else HideLayer(lStat);

            var lSlow = c.Layers[13];
            var lCt = c.Layers[14];
            if (t >= 0.32f && t <= 1.28f)
            {
                float u = (t - 0.32f) / 0.96f;
                float pop = u < 0.16f ? EaseOutBack(u / 0.16f) : 1f;
                float a = u < 0.14f ? (u / 0.14f) : (u < 0.75f ? 1f : 1f - (u - 0.75f) / 0.25f);
                Vector3 pS = tgtG + Vector3.up * 2.18f;
                lSlow.T.position = pS;
                lSlow.T.rotation = GetBillboardRotation(pS);
                lSlow.T.localScale = new Vector3(0.84f * pop, 0.84f * pop, 1f);
                SetLayerColor(lSlow, new Color(1.05f, 1.16f, 1.26f, a * 0.96f));

                Vector3 pC = tgtG + Vector3.up * 2.72f;
                lCt.T.position = pC;
                lCt.T.rotation = GetBillboardRotation(pC);
                lCt.T.localScale = new Vector3(1.25f * pop, 1.25f * pop, 1f);
                SetLayerColor(lCt, new Color(1.08f, 1.14f, 1.22f, a * 0.96f));
            }
            else { HideLayer(lSlow); HideLayer(lCt); }

            // Fase 4: Fitas índigo residuais
            var lRib = c.Layers[12];
            if (t >= 0.72f && t <= 1.33f)
            {
                float u = (t - 0.72f) / 0.61f;
                Vector3 p = air + Vector3.up * Mathf.Lerp(0.0f, 1.15f, EaseOutQuad(u));
                lRib.T.position = p;
                lRib.T.rotation = GetVerticalBillboardRotation(p);
                lRib.T.localScale = new Vector3(2.15f, 2.15f, 1f);
                SetLayerColor(lRib, new Color(0.92f, 1.08f, 1.38f, Mathf.Sin(u * Mathf.PI) * 0.86f));
            }
            else HideLayer(lRib);
        }

        // =========================================================================
        // 5. FORTALEZA ÉGIDE (van_aegis_fortress) — Muralha + Elo Grupo + Agro (~2.40s)
        // =========================================================================
        private void BuildAegisFortressLayers(
            ActiveVanguardCast c,
            IList<AegisUnitBindInfo> protectedAllies,
            IList<AegisUnitBindInfo> tauntedEnemies)
        {
            Vector3 centerG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);

            // 0: aegis_a5 (Selo cidadela monumental no solo)
            // 1: aegis_a6 (Pulso hexagonal bicolor ouro-ciano)
            // 2: aegis_a1 (Escudo-torre cravando)
            // 3: aegis_b8 (Estrela 12 pontas na cravada)
            // 4: aegis_a2 (Muralha hexagonal dupla)
            // 5: aegis_a3 (Par de escudos orbitais no Vanguard)
            // 6: aegis_a7 (Emblema bipartido físico/arcano)
            // 7: aegis_a4 (Favos de dissipação)
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A5_Citadel",  "aegis_a5", additive: true,  centerG + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A6_BiPulse",  "aegis_a6", additive: true,  centerG + Vector3.up * (GroundOffsetBase + 0.010f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A1_TowerShd", "aegis_a1", additive: false, centerG + Vector3.up * 1.40f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_B8_Star12",   "aegis_b8", additive: true,  centerG + Vector3.up * 1.10f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A2_HexWall",  "aegis_a2", additive: false, centerG + Vector3.up * 1.25f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A3_OrbitShd", "aegis_a3", additive: false, centerG + Vector3.up * 1.18f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A7_BiEmblem", "aegis_a7", additive: false, centerG + Vector3.up * 2.52f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Aegis_A4_Honeycmb", "aegis_a4", additive: true,  centerG + Vector3.up * 1.25f));

            if (protectedAllies != null)
            {
                int count = Mathf.Min(protectedAllies.Count, 6);
                for (int i = 0; i < count; i++)
                {
                    var al = protectedAllies[i];
                    Vector3 p = al.Target != null ? al.Target.position : al.FallbackPos;
                    c.AegisAllies.Add(new AegisAllyBind
                    {
                        Target = al.Target,
                        FallbackPos = p,
                        ConduitLayer = CreateLayer(c.Root.transform, "Aegis_B6_Conduit_" + i, "aegis_b6", additive: true, centerG + Vector3.up * (GroundOffsetBase + 0.020f)),
                        GroundSealLayer = CreateLayer(c.Root.transform, "Aegis_B5_AllySeal_" + i, "aegis_b5", additive: true, p + Vector3.up * (GroundOffsetBase + 0.015f)),
                        WaistHaloLayer = CreateLayer(c.Root.transform, "Aegis_B3_WaistHalo_" + i, "aegis_b3", additive: true, p + Vector3.up * 1.05f)
                    });
                }
            }

            if (tauntedEnemies != null)
            {
                int count = Mathf.Min(tauntedEnemies.Count, 12);
                for (int i = 0; i < count; i++)
                {
                    var en = tauntedEnemies[i];
                    Vector3 p = en.Target != null ? en.Target.position : en.FallbackPos;
                    c.AegisEnemies.Add(new AegisEnemyBind
                    {
                        Target = en.Target,
                        FallbackPos = p,
                        PullWaveLayer = CreateLayer(c.Root.transform, "Aegis_B4_PullWave_" + i, "aegis_b4", additive: true, p + Vector3.up * 1.05f),
                        AgroArrowsLayer = CreateLayer(c.Root.transform, "Aegis_B7_AgroArrows_" + i, "aegis_b7", additive: true, p + Vector3.up * (GroundOffsetBase + 0.024f))
                    });
                }
            }
        }

        private void UpdateAegisFortress(ActiveVanguardCast c)
        {
            float t = c.Elapsed;
            float radius = c.ArenaRadius;
            float diameter = radius * 2.0f;
            Vector3 heroPos = c.FollowTarget != null ? c.FollowTarget.position : c.CenterPos;
            Vector3 centerG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 heroG = new Vector3(heroPos.x, c.GroundY, heroPos.z);

            // Fase 1: Escudo-torre cravando (0..420ms) + Estrela 12 pontas (140..440ms)
            var lTower = c.Layers[2];
            if (t <= 0.44f)
            {
                float u = t / 0.44f;
                float slam = EaseOutExpo(Mathf.Clamp01(u / 0.36f));
                float a = u < 0.14f ? (u / 0.14f) : (u < 0.65f ? 1f : 1f - (u - 0.65f) / 0.35f);
                Vector3 p = centerG + Vector3.up * Mathf.Lerp(2.85f, 1.18f, slam);
                lTower.T.position = p;
                lTower.T.rotation = GetVerticalBillboardRotation(p);
                lTower.T.localScale = new Vector3(2.25f, 2.55f, 1f);
                SetLayerColor(lTower, new Color(1.18f, 1.12f, 1.02f, a * 0.98f));
            }
            else HideLayer(lTower);

            var lStar = c.Layers[3];
            if (t >= 0.13f && t <= 0.45f)
            {
                float u = (t - 0.13f) / 0.32f;
                float sc = Mathf.Lerp(0.75f, 3.25f, EaseOutExpo(u));
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                Vector3 p = centerG + Vector3.up * 1.15f;
                lStar.T.position = p;
                lStar.T.rotation = GetBillboardRotation(p) * Quaternion.Euler(0f, 0f, u * 30f);
                lStar.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lStar, new Color(1.36f, 1.28f, 1.12f, a * 0.96f));
            }
            else HideLayer(lStar);

            // Fase 2: Selo Cidadela + Pulso bicolor + Muralha Hexagonal Dupla
            var lCitadel = c.Layers[0];
            if (t >= 0.14f && t <= 2.25f)
            {
                float inK = EaseOutExpo(Mathf.Clamp01((t - 0.14f) / 0.26f));
                float outK = t > 1.85f ? Mathf.Clamp01((t - 1.85f) / 0.40f) : 0f;
                lCitadel.T.position = centerG + Vector3.up * GroundOffsetBase;
                lCitadel.T.rotation = Quaternion.Euler(90f, t * 7f, 0f);
                lCitadel.T.localScale = new Vector3(diameter * inK, diameter * inK, 1f);
                SetLayerColor(lCitadel, new Color(1.18f, 1.14f, 1.22f, inK * (1f - outK) * 0.90f));
            }
            else HideLayer(lCitadel);

            var lBiPulse = c.Layers[1];
            if (t >= 0.16f && t <= 0.72f)
            {
                float u = (t - 0.16f) / 0.56f;
                float sc = Mathf.Lerp(0.35f, 1.14f, EaseOutExpo(u)) * diameter;
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lBiPulse.T.position = centerG + Vector3.up * (GroundOffsetBase + 0.010f);
                lBiPulse.T.rotation = Quaternion.Euler(90f, -u * 14f, 0f);
                lBiPulse.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lBiPulse, new Color(1.26f, 1.22f, 1.20f, a * 0.94f));
            }
            else HideLayer(lBiPulse);

            var lWall = c.Layers[4];
            if (t >= 0.18f && t <= 2.18f)
            {
                float inK = EaseOutBack(Mathf.Clamp01((t - 0.18f) / 0.24f));
                float outK = t > 1.80f ? Mathf.Clamp01((t - 1.80f) / 0.38f) : 0f;
                float wSz = Mathf.Clamp(diameter * 0.72f, 4.8f, 8.6f);
                Vector3 p = centerG + Vector3.up * (1.28f * Mathf.Clamp01(inK));
                lWall.T.position = p;
                lWall.T.rotation = GetVerticalBillboardRotation(p);
                lWall.T.localScale = new Vector3(wSz, wSz * 0.62f * Mathf.Max(0.1f, inK), 1f);
                SetLayerColor(lWall, new Color(1.06f, 1.08f, 1.12f, Mathf.Clamp01(inK) * (1f - outK) * 0.84f));
            }
            else HideLayer(lWall);

            // Fase 3: Par de Escudos Orbitais no Vanguard + Emblema Bipartido
            var lOrbit = c.Layers[5];
            var lBiEmb = c.Layers[6];
            if (t >= 0.24f && t <= 2.30f)
            {
                float inK = EaseOutExpo(Mathf.Clamp01((t - 0.24f) / 0.22f));
                float outK = t > 1.92f ? Mathf.Clamp01((t - 1.92f) / 0.38f) : 0f;
                float vis = inK * (1f - outK);
                Vector3 op = heroG + Vector3.up * (1.18f + 0.08f * Mathf.Sin(t * 4.5f));
                lOrbit.T.position = op;
                lOrbit.T.rotation = GetBillboardRotation(op) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 3.5f) * 8f);
                lOrbit.T.localScale = new Vector3(2.35f * inK, 2.35f * inK, 1f);
                SetLayerColor(lOrbit, new Color(1.08f, 1.10f, 1.16f, vis * 0.94f));

                Vector3 ep = heroG + Vector3.up * (2.52f + 0.05f * Mathf.Sin(t * 5f));
                lBiEmb.T.position = ep;
                lBiEmb.T.rotation = GetBillboardRotation(ep);
                lBiEmb.T.localScale = new Vector3(0.88f * inK, 0.88f * inK, 1f);
                SetLayerColor(lBiEmb, new Color(1.10f, 1.10f, 1.16f, vis * 0.96f));
            }
            else { HideLayer(lOrbit); HideLayer(lBiEmb); }

            // Elo de Grupo nos aliados protegidos (conduíte + selo hexagonal + halo na cintura)
            for (int i = 0; i < c.AegisAllies.Count; i++)
            {
                var al = c.AegisAllies[i];
                Vector3 ap = al.Target != null ? al.Target.position : al.FallbackPos;
                float agY = al.Target != null ? al.Target.position.y : c.GroundY;
                if (t >= 0.22f && t <= 2.24f)
                {
                    float inK = EaseOutExpo(Mathf.Clamp01((t - 0.22f) / 0.22f));
                    float outK = t > 1.84f ? Mathf.Clamp01((t - 1.84f) / 0.40f) : 0f;
                    float vis = inK * (1f - outK);

                    Vector3 diff = ap - heroPos; diff.y = 0f;
                    float dist = diff.magnitude;
                    if (dist > 0.35f)
                    {
                        Vector3 dir = diff / dist;
                        float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg;
                        al.ConduitLayer.T.position = new Vector3((heroPos.x + ap.x) * 0.5f, Mathf.Min(c.GroundY, agY) + GroundOffsetBase + 0.020f, (heroPos.z + ap.z) * 0.5f);
                        al.ConduitLayer.T.rotation = Quaternion.Euler(90f, yaw, 0f);
                        al.ConduitLayer.T.localScale = new Vector3(dist * inK, 0.95f, 1f);
                        SetLayerColor(al.ConduitLayer, new Color(1.25f, 1.24f, 1.12f, vis * 0.90f));
                    }
                    else HideLayer(al.ConduitLayer);

                    al.GroundSealLayer.T.position = new Vector3(ap.x, agY + GroundOffsetBase + 0.015f, ap.z);
                    al.GroundSealLayer.T.rotation = Quaternion.Euler(90f, -t * 14f, 0f);
                    al.GroundSealLayer.T.localScale = new Vector3(2.05f * inK, 2.05f * inK, 1f);
                    SetLayerColor(al.GroundSealLayer, new Color(1.16f, 1.20f, 1.24f, vis * 0.88f));

                    Vector3 wp = new Vector3(ap.x, agY + 1.05f, ap.z);
                    al.WaistHaloLayer.T.position = wp;
                    al.WaistHaloLayer.T.rotation = GetBillboardRotation(wp);
                    al.WaistHaloLayer.T.localScale = new Vector3(1.55f * inK, 1.55f * inK, 1f);
                    SetLayerColor(al.WaistHaloLayer, new Color(1.22f, 1.24f, 1.15f, vis * 0.92f));
                }
                else { HideLayer(al.ConduitLayer); HideLayer(al.GroundSealLayer); HideLayer(al.WaistHaloLayer); }
            }

            // Onda magnética rubi + Fio de setas rubi de agro puxando cada inimigo para o Vanguard
            for (int i = 0; i < c.AegisEnemies.Count; i++)
            {
                var en = c.AegisEnemies[i];
                Vector3 ep = en.Target != null ? en.Target.position : en.FallbackPos;
                float egY = en.Target != null ? en.Target.position.y : c.GroundY;
                if (t >= 0.22f && t <= 1.05f)
                {
                    float u = (t - 0.22f) / 0.83f;
                    float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                    Vector3 toHero = heroPos - ep; toHero.y = 0f;
                    float dist = toHero.magnitude;
                    if (dist > 0.35f)
                    {
                        Vector3 dir = toHero / dist;
                        // Nos sprites aegis_b4 e aegis_b7 as setas apontam para -X local -> yaw = Atan2(z, -x)
                        float yaw = Mathf.Atan2(dir.z, -dir.x) * Mathf.Rad2Deg;
                        en.AgroArrowsLayer.T.position = new Vector3((ep.x + heroPos.x) * 0.5f, Mathf.Min(c.GroundY, egY) + GroundOffsetBase + 0.024f, (ep.z + heroPos.z) * 0.5f);
                        en.AgroArrowsLayer.T.rotation = Quaternion.Euler(90f, yaw, 0f);
                        en.AgroArrowsLayer.T.localScale = new Vector3(Mathf.Min(dist, 5.5f), 0.95f, 1f);
                        SetLayerColor(en.AgroArrowsLayer, new Color(1.38f, 0.84f, 0.78f, a * 0.92f));

                        en.PullWaveLayer.T.position = new Vector3(ep.x, egY + 1.05f, ep.z) + dir * (0.45f * u);
                        en.PullWaveLayer.T.rotation = Quaternion.Euler(58f, yaw, 0f);
                        en.PullWaveLayer.T.localScale = new Vector3(1.55f, 1.35f, 1f);
                        SetLayerColor(en.PullWaveLayer, new Color(1.40f, 0.82f, 0.76f, a * 0.90f));
                    }
                    else { HideLayer(en.AgroArrowsLayer); HideLayer(en.PullWaveLayer); }
                }
                else { HideLayer(en.AgroArrowsLayer); HideLayer(en.PullWaveLayer); }
            }

            // Fase 4: Favos de dissipação
            var lHoney = c.Layers[7];
            if (t >= 1.72f && t <= 2.38f)
            {
                float u = (t - 1.72f) / 0.66f;
                Vector3 p = centerG + Vector3.up * Mathf.Lerp(0.85f, 2.65f, EaseOutQuad(u));
                lHoney.T.position = p;
                lHoney.T.rotation = GetVerticalBillboardRotation(p);
                lHoney.T.localScale = new Vector3(Mathf.Clamp(diameter * 0.65f, 3.6f, 6.2f), 2.55f, 1f);
                SetLayerColor(lHoney, new Color(1.22f, 1.24f, 1.15f, Mathf.Sin(u * Mathf.PI) * 0.88f));
            }
            else HideLayer(lHoney);
        }

        // =========================================================================
        // 6. GOLPE DE INTERFERÊNCIA (van_ether_drain) — 35% MP + Silence (~1.65s)
        // =========================================================================
        private void BuildInterferenceStrikeLayers(ActiveVanguardCast c)
        {
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 heroG = new Vector3(c.CasterPos.x, c.GroundY, c.CasterPos.z);
            Vector3 tgtAir = tgtG + Vector3.up * 1.15f;
            Vector3 heroChest = heroG + Vector3.up * 1.22f;

            // 0: interf_a5 (Círculo partido no solo sob alvo)
            // 1: interf_a6 (Anel extrator safira no solo sob alvo)
            // 2: interf_b6 (Anel duplo ondas senoidais Silence sob alvo)
            // 3: interf_a1 (Lâminas X)
            // 4: interf_a2 (Mandala quebrando)
            // 5: interf_b2 (Esfera anulada onda senoidal)
            // 6: interf_b8 (Lascas roxas + pérolas safira)
            // 7: interf_a3 (Corrente de orbes safira viajando Alvo -> Peito do Vanguard!)
            // 8: interf_b1 (Vórtice safira+ouro no peito do tanque)
            // 9: interf_b5 (Selo hexagonal safira sob os pés do tanque)
            // 10: interf_b4 (Gotas de mana subindo no tanque)
            // 11: interf_a4 (Jaula Silence no alvo)
            // 12: interf_b3 (Colar orbital Silence no alvo)
            // 13: interf_a7 (Máscara acorrentada)
            // 14: interf_b7 (Emblema orbe rachado)
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A5_SplitCirc", "interf_a5", additive: true,  tgtG + Vector3.up * GroundOffsetBase));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A6_Extractor", "interf_a6", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.008f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B6_SineRing",  "interf_b6", additive: true,  tgtG + Vector3.up * (GroundOffsetBase + 0.014f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A1_XBlades",   "interf_a1", additive: true,  tgtAir));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A2_Mandala",   "interf_a2", additive: true,  tgtAir));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B2_NullSph",   "interf_b2", additive: true,  tgtAir));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B8_Shards",    "interf_b8", additive: false, tgtAir));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A3_OrbStream", "interf_a3", additive: true,  tgtAir));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B1_MpVortex",  "interf_b1", additive: true,  heroChest));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B5_TankSeal",  "interf_b5", additive: true,  heroG + Vector3.up * (GroundOffsetBase + 0.010f)));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B4_ManaDrops", "interf_b4", additive: true,  heroChest));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A4_Cage",      "interf_a4", additive: false, tgtG + Vector3.up * 1.12f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B3_Collar",    "interf_b3", additive: false, tgtG + Vector3.up * 1.45f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_A7_Mask",      "interf_a7", additive: false, tgtG + Vector3.up * 2.30f));
            c.Layers.Add(CreateLayer(c.Root.transform, "Interf_B7_CrkOrb",    "interf_b7", additive: false, tgtG + Vector3.up * 2.82f));
        }

        private void UpdateInterferenceStrike(ActiveVanguardCast c)
        {
            float t = c.Elapsed;
            Vector3 tgtG = new Vector3(c.CenterPos.x, c.GroundY, c.CenterPos.z);
            Vector3 heroPos = c.FollowTarget != null ? c.FollowTarget.position : c.CasterPos;
            Vector3 heroG = new Vector3(heroPos.x, c.GroundY, heroPos.z);
            Vector3 tgtAir = tgtG + Vector3.up * 1.15f;
            Vector3 heroChest = heroG + Vector3.up * 1.22f;
            Quaternion camTgt = GetBillboardRotation(tgtAir);

            // Fase 1: Lâminas X + Mandala quebrando + Esfera anulada + Círculo partido + Lascas
            var lBlades = c.Layers[3];
            if (t <= 0.28f)
            {
                float u = t / 0.28f;
                float sc = Mathf.Lerp(2.45f, 1.75f, EaseOutExpo(u));
                float a = u < 0.20f ? (u / 0.20f) : (1f - (u - 0.20f) / 0.80f);
                lBlades.T.position = tgtAir;
                lBlades.T.rotation = camTgt * Quaternion.Euler(0f, 0f, Mathf.Lerp(-18f, 6f, u));
                lBlades.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lBlades, new Color(1.28f, 1.12f, 1.48f, a));
            }
            else HideLayer(lBlades);

            var lMandala = c.Layers[4];
            if (t >= 0.08f && t <= 0.44f)
            {
                float u = (t - 0.08f) / 0.36f;
                float sc = Mathf.Lerp(1.15f, 2.55f, EaseOutExpo(u));
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                lMandala.T.position = tgtAir;
                lMandala.T.rotation = camTgt * Quaternion.Euler(0f, 0f, u * 24f);
                lMandala.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lMandala, new Color(1.22f, 1.00f, 1.46f, a * 0.94f));
            }
            else HideLayer(lMandala);

            var lNull = c.Layers[5];
            if (t >= 0.12f && t <= 0.52f)
            {
                float u = (t - 0.12f) / 0.40f;
                float sc = Mathf.Lerp(0.85f, 2.25f, EaseOutExpo(u));
                float a = u < 0.22f ? (u / 0.22f) : (1f - (u - 0.22f) / 0.78f);
                lNull.T.position = tgtAir;
                lNull.T.rotation = camTgt;
                lNull.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lNull, new Color(1.24f, 1.06f, 1.48f, a * 0.96f));
            }
            else HideLayer(lNull);

            var lSplitC = c.Layers[0];
            if (t >= 0.10f && t <= 0.78f)
            {
                float u = (t - 0.10f) / 0.68f;
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                lSplitC.T.position = tgtG + Vector3.up * GroundOffsetBase;
                lSplitC.T.rotation = Quaternion.Euler(90f, 0f, 0f);
                lSplitC.T.localScale = new Vector3(2.65f, 2.65f, 1f);
                SetLayerColor(lSplitC, new Color(1.18f, 1.02f, 1.38f, a * 0.88f));
            }
            else HideLayer(lSplitC);

            var lShards = c.Layers[6];
            if (t >= 0.16f && t <= 0.60f)
            {
                float u = (t - 0.16f) / 0.44f;
                float sc = Mathf.Lerp(0.85f, 2.45f, EaseOutExpo(u));
                float a = u < 0.16f ? (u / 0.16f) : (1f - (u - 0.16f) / 0.84f);
                lShards.T.position = tgtAir;
                lShards.T.rotation = camTgt * Quaternion.Euler(0f, 0f, -u * 22f);
                lShards.T.localScale = new Vector3(sc, sc, 1f);
                SetLayerColor(lShards, new Color(1.10f, 1.06f, 1.24f, a * 0.94f));
            }
            else HideLayer(lShards);

            // Fase 2: Drenagem 35% MP (Anel extrator no alvo -> Corrente de orbes viajando -> Vórtice + Selo + Gotas no tanque)
            var lExtr = c.Layers[1];
            if (t >= 0.20f && t <= 0.86f)
            {
                float u = (t - 0.20f) / 0.66f;
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                lExtr.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.008f);
                lExtr.T.rotation = Quaternion.Euler(90f, -t * 95f, 0f);
                lExtr.T.localScale = new Vector3(Mathf.Lerp(2.75f, 1.95f, u), Mathf.Lerp(2.75f, 1.95f, u), 1f);
                SetLayerColor(lExtr, new Color(0.88f, 1.24f, 1.50f, a * 0.92f));
            }
            else HideLayer(lExtr);

            var lStream = c.Layers[7];
            if (t >= 0.22f && t <= 0.72f)
            {
                float u = (t - 0.22f) / 0.50f;
                float arcY = Mathf.Sin(u * Mathf.PI) * 0.75f;
                Vector3 pos = Vector3.Lerp(tgtAir, heroChest, EaseOutQuad(u)) + Vector3.up * arcY;
                Vector3 travel = heroChest - tgtAir;
                travel.y = 0f;
                if (travel.sqrMagnitude < 0.0001f) travel = -c.AttackDir;
                travel.Normalize();
                float yaw = Mathf.Atan2(-travel.z, travel.x) * Mathf.Rad2Deg;
                float a = u < 0.16f ? (u / 0.16f) : (u < 0.78f ? 1f : 1f - (u - 0.78f) / 0.22f);
                lStream.T.position = pos;
                lStream.T.rotation = Quaternion.Euler(55f, yaw, 0f);
                lStream.T.localScale = new Vector3(2.25f, 1.25f, 1f);
                SetLayerColor(lStream, new Color(0.92f, 1.30f, 1.55f, a * 0.96f));
            }
            else HideLayer(lStream);

            var lVort = c.Layers[8];
            var lTSeal = c.Layers[9];
            var lDrops = c.Layers[10];
            if (t >= 0.54f && t <= 1.26f)
            {
                float u = (t - 0.54f) / 0.72f;
                float a = u < 0.18f ? (u / 0.18f) : (1f - (u - 0.18f) / 0.82f);
                float vsc = Mathf.Lerp(0.95f, 1.95f, EaseOutExpo(Mathf.Clamp01(u * 2.2f)));
                lVort.T.position = heroChest;
                lVort.T.rotation = GetBillboardRotation(heroChest) * Quaternion.Euler(0f, 0f, -t * 145f);
                lVort.T.localScale = new Vector3(vsc, vsc, 1f);
                SetLayerColor(lVort, new Color(1.02f, 1.24f, 1.48f, a * 0.96f));

                lTSeal.T.position = heroG + Vector3.up * (GroundOffsetBase + 0.010f);
                lTSeal.T.rotation = Quaternion.Euler(90f, t * 28f, 0f);
                lTSeal.T.localScale = new Vector3(2.35f, 2.35f, 1f);
                SetLayerColor(lTSeal, new Color(0.96f, 1.20f, 1.44f, a * 0.88f));

                Vector3 dp = heroChest + Vector3.up * Mathf.Lerp(-0.20f, 0.95f, EaseOutQuad(u));
                lDrops.T.position = dp;
                lDrops.T.rotation = GetVerticalBillboardRotation(dp);
                lDrops.T.localScale = new Vector3(1.55f, 1.85f, 1f);
                SetLayerColor(lDrops, new Color(0.92f, 1.26f, 1.52f, Mathf.Sin(u * Mathf.PI) * 0.94f));
            }
            else { HideLayer(lVort); HideLayer(lTSeal); HideLayer(lDrops); }

            // Fase 3: Jaula + Colar orbital + Anel senoidal de Silence + Máscara + Orbe rachado
            var lSine = c.Layers[2];
            var lCage = c.Layers[11];
            var lCollar = c.Layers[12];
            var lMask = c.Layers[13];
            var lOrb = c.Layers[14];
            if (t >= 0.34f && t <= 1.60f)
            {
                float u = (t - 0.34f) / 1.26f;
                float inK = EaseOutExpo(Mathf.Clamp01(u / 0.16f));
                float a = u < 0.14f ? (u / 0.14f) : (u < 0.76f ? 1f : 1f - (u - 0.76f) / 0.24f);

                lSine.T.position = tgtG + Vector3.up * (GroundOffsetBase + 0.014f);
                lSine.T.rotation = Quaternion.Euler(90f, t * 24f, 0f);
                lSine.T.localScale = new Vector3(2.45f * inK, 2.45f * inK, 1f);
                SetLayerColor(lSine, new Color(1.20f, 0.98f, 1.46f, a * 0.90f));

                Vector3 cp = tgtG + Vector3.up * Mathf.Lerp(2.10f, 1.12f, inK);
                lCage.T.position = cp;
                lCage.T.rotation = GetVerticalBillboardRotation(cp);
                lCage.T.localScale = new Vector3(1.88f, 2.15f, 1f);
                SetLayerColor(lCage, new Color(1.06f, 1.02f, 1.14f, a * 0.86f));

                Vector3 colP = tgtG + Vector3.up * (1.42f + 0.05f * Mathf.Sin(t * 6f));
                lCollar.T.position = colP;
                lCollar.T.rotation = GetBillboardRotation(colP) * Quaternion.Euler(0f, 0f, Mathf.Sin(t * 4f) * 8f);
                lCollar.T.localScale = new Vector3(1.52f * inK, 1.52f * inK, 1f);
                SetLayerColor(lCollar, new Color(1.12f, 1.08f, 1.22f, a * 0.94f));

                Vector3 mp = tgtG + Vector3.up * 2.28f;
                lMask.T.position = mp;
                lMask.T.rotation = GetBillboardRotation(mp);
                lMask.T.localScale = new Vector3(0.86f * inK, 0.86f * inK, 1f);
                SetLayerColor(lMask, new Color(1.12f, 1.06f, 1.02f, a * 0.96f));

                Vector3 op = tgtG + Vector3.up * 2.86f;
                lOrb.T.position = op;
                lOrb.T.rotation = GetBillboardRotation(op);
                lOrb.T.localScale = new Vector3(0.72f * inK, 0.72f * inK, 1f);
                SetLayerColor(lOrb, new Color(1.14f, 1.04f, 1.24f, a * 0.94f));
            }
            else { HideLayer(lSine); HideLayer(lCage); HideLayer(lCollar); HideLayer(lMask); HideLayer(lOrb); }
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
                name = "Mat_VanguardVfx_" + key,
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

        private static Quaternion GetVerticalBillboardRotation(Vector3 worldPos)
        {
            var cam = Camera.main;
            if (cam == null) return Quaternion.identity;
            Vector3 toCam = cam.transform.position - worldPos;
            toCam.y = 0f;
            if (toCam.sqrMagnitude < 0.0001f) return Quaternion.identity;
            return Quaternion.LookRotation(-toCam.normalized, Vector3.up);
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
