using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Diretor de runtime (Presentation, C# 9.0, Unity 6000.7) que conecta
    /// <see cref="DriveBossPackCatalog"/> + <see cref="DriveBossAnimationDriver"/> +
    /// <see cref="DriveBossSkillUxOverlay"/> em qualquer fase da campanha
    /// (<see cref="DriveBossPhaseId"/>: FerrumIX, NoZero, MiragemDeVidro, SelvaVyr,
    /// FendaDestrocos, EclipsePerpetuo, MarDeNevoa e CoracaoAnu).
    /// Zero shaders Built-In, zero emojis Unicode e descarte completo em OnDestroy.
    /// </summary>
    public sealed class DriveBossRuntimeDirector : MonoBehaviour
    {
        private const float DeathLingerSeconds = 2.25f;
        private const float AnnouncementPhaseDurationSec = 2.65f;
        private const float AnnouncementEnrageDurationSec = 2.95f;
        private const float AnnouncementDeathDurationSec = 2.75f;
        private const float AnnouncementRespawnDurationSec = 2.60f;
        private const float EmergenceVfxDurationSec = 1.65f;
        private const float GhostHpHoldDurationSec = 0.35f;
        private const float GhostHpCatchupRate = 0.52f;
        private const float GlobalCastGapSec = 0.55f;
        private const float BossPostCastPauseNormalSec = 1.05f;
        private const float BossPostCastPauseEnragedSec = 0.65f;
        private const float PhaseTransitionPauseSec = 0.60f;
        private const float MaxWardFractionOfMaxHp = 0.60f;
        private const float ConeHalfAngleDeg = 42f;
        private const float BeamHalfWidthMeters = 1.65f;
        private const float MeteorRadiusMeters = 4.6f;
        private const float GapCloseRadiusMeters = 3.8f;
        private const float MaxConeRadiusMeters = 20.0f;
        private const float MaxBeamLengthMeters = 26.0f;
        private const float MaxAoeRadiusMeters = 17.5f;
        private const float MaxGameplayDeltaSec = 0.10f;
        private const float MaxUnscaledDeltaSec = 0.10f;
        private const float CardIdleVisibleMargin = 1.40f;
        private const float CardIdleVisibleMinMeters = 48.0f;
        private const float CardRespawnVisibleMeters = 40.0f;
        private const float MultiBossCircleRadiusTwo = 16.0f;
        private const float MultiBossCircleRadiusMany = 24.0f;
        private const int MaxDebuffPills = 6;
        private const int MaxEmergencePoolSize = 4;
        private const float BossAvoidanceMinRadius = 0.85f;
        private const float BossAvoidanceMaxRadius = 2.2f;
        private const float BossAvoidanceHeight = 2.8f;
        private const float BossMaxStepUp = 0.70f;
        private const float BossOverlapEscapeStepMeters = 0.55f;
        private const int BossOverlapEscapeMaxIterations = 8;
        private const float BossClearSpawnRingStepMeters = 1.6f;
        private const int BossClearSpawnRingCount = 4;
        private const int BossClearSpawnAnglesPerRing = 8;
        private const float BossMaxPlacementFloorDelta = 2.5f;

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int SurfaceId = Shader.PropertyToID("_Surface");
        private static readonly int BlendId = Shader.PropertyToID("_Blend");
        private static readonly int AlphaClipId = Shader.PropertyToID("_AlphaClip");
        private static readonly int ZWriteId = Shader.PropertyToID("_ZWrite");
        private static readonly int CullId = Shader.PropertyToID("_Cull");
        private static readonly int SrcBlendId = Shader.PropertyToID("_SrcBlend");
        private static readonly int DstBlendId = Shader.PropertyToID("_DstBlend");
        private static readonly int SrcBlendAlphaId = Shader.PropertyToID("_SrcBlendAlpha");
        private static readonly int DstBlendAlphaId = Shader.PropertyToID("_DstBlendAlpha");

        private static readonly Dictionary<DriveBossPhaseId, DriveBossRuntimeDirector> ActiveDirectors =
            new Dictionary<DriveBossPhaseId, DriveBossRuntimeDirector>(8);

        private sealed class BossRuntime
        {
            public DriveBossDef Def;
            public string BossId;
            public bool IsFaltando;
            public bool IsMiniBoss;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public Vector3 AnchorPos;
            public float HitRadius;
            public float BaseMoveSpeed;
            public float PreferredRange;

            public Transform Root;
            public Transform VisualRoot;
            public CapsuleCollider HitCollider;
            public DriveBossAnimationDriver AnimDriver;

            public bool Alive;
            public bool IsDying;
            public bool IsRespawning;
            public bool InCombat;
            public bool ReturningToAnchor;
            public bool IsEnraged;

            public float CurrentHp;
            public float MaxHp;
            public float WardHp;
            public float GhostHp01 = 1f;
            public float GhostHoldTimer;
            public int PhaseNumber = 1;
            public float EnrageElapsed;
            public float DeathTimer = -1f;
            public float RespawnTimer = -1f;
            public float BossCastPauseTimer;

            public float[] SkillCooldowns;
            public bool[] SkillJustReady;
            public DriveBossSkillSlotState[] SkillSlotStates;

            public int ActiveCastSlot = -1;
            public bool ActiveCastUsesPositionalVfx;
            public PositionalUltimatePattern ActivePosUltPattern;
            public PositionalUltimatePattern ActivePosUltBeatPattern;
            public Vector3 ActivePosUltOrigin;
            public float ActivePosUltYawRad;
            public float ActivePosUltArenaRadius;
            public float ActivePosUltInnerRadius;
            public float ActivePosUltSafePocketRadius;
            public float ActivePosUltLineLength;
            public float ActivePosUltLineWidth;
            public int ActivePosUltRayCount;
            public float ActivePosUltRayHalfWidthRad;
            public float ActivePosUltStartPhaseRad;
            public float ActivePosUltSpinRadPerSec;
            public string ActivePosUltPatternKey = string.Empty;
            public float CastElapsed;
            public float CastDuration;
            public Vector3 CastOriginPos;
            public Vector3 CastTargetPos;
            public Vector3 CastForward = Vector3.forward;
            public float CastRadius;
            public float CastLength;
            public GameObject TelegraphGo;
            public MeshRenderer TelegraphRenderer;
            public Color TelegraphColor;

            public string PrimaryHexSafe()
            {
                return Def != null && !string.IsNullOrWhiteSpace(Def.PrimaryHex)
                    ? Def.PrimaryHex
                    : "#F5B841";
            }

            public string SecondaryHexSafe()
            {
                return Def != null && !string.IsNullOrWhiteSpace(Def.SecondaryHex)
                    ? Def.SecondaryHex
                    : "#38C6D9";
            }
        }

        private sealed class EmergenceVfxSlot
        {
            public GameObject Root;
            public MeshRenderer OuterRing;
            public MeshRenderer InnerRing;
            public MeshRenderer Pillar;
            public bool Active;
            public float Elapsed;
            public float Duration;
            public float TargetRadius;
            public Color Primary;
            public Color Secondary;
        }

        private sealed class ActiveDebuffEntry
        {
            public StatusEffectType Effect;
            public string LabelBr;
            public string LabelEn;
            public float RemainingSec;
            public string AccentHex;
        }

        private DriveBossPhaseId _phaseId;
        private Vector3 _anchorCenter;
        private Func<Vector3, Vector3> _groundSampler;
        private Func<Vector3> _getHeroPos;
        private Action<float, string> _applyHeroDamage;
        private Func<float> _getHeroHp01;

        private readonly List<BossRuntime> _bosses = new List<BossRuntime>(4);
        private readonly Dictionary<string, BossRuntime> _bossById =
            new Dictionary<string, BossRuntime>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Vector3> _customAnchorOverrides =
            new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _faltandoBossIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _miniBossIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _loggedMissingPrefabs =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<EmergenceVfxSlot> _emergencePool = new List<EmergenceVfxSlot>(MaxEmergencePoolSize);
        private readonly Dictionary<Transform, int> _bossDetourSides = new Dictionary<Transform, int>();
        private readonly Transform[] _bossIgnoreScratch = new Transform[2];
        private readonly Transform[] _bossSpawnIgnoreScratch = new Transform[1];
        private Func<float, float, float> _sampleFloorYForAvoidanceFn;
        private Func<float, float, bool> _isWalkableForAvoidanceFn;
        private BossRuntime _activeAvoidanceBoss;
        private Vector3 _activeAvoidanceFromPos;
        private float _activeAvoidanceRadius;
        private Transform _cachedHeroRoot;
        private float _nextHeroRootSearchTime;
        private readonly List<ActiveDebuffEntry> _activeDebuffs = new List<ActiveDebuffEntry>(MaxDebuffPills);
        private readonly List<DriveBossDebuffState> _debuffSnapshot = new List<DriveBossDebuffState>(MaxDebuffPills);
        private readonly SafePocketZone[] _singleSafePocketBuffer = new SafePocketZone[1];

        private readonly List<Material> _ownedMaterials = new List<Material>(8);
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>(6);
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>(4);

        private Material _ringAdditiveMat;
        private Material _glowAdditiveMat;
        private Material _telegraphFillMat;
        private Mesh _ringMesh;
        private Mesh _discMesh;
        private Mesh _coneMesh;
        private Mesh _beamMesh;
        private Mesh _pillarMesh;
        private Texture2D _softRingTex;
        private Texture2D _softGlowTex;
        private MaterialPropertyBlock _mpb;

        private BossPositionalUltimateVfxController _posUltVfx;
        private DriveBossSkillUxOverlay _uiOverlay;
        private Transform _bossesRoot;
        private Transform _vfxRoot;

        private float _globalCastGapTimer;
        private string _announcementBossId = string.Empty;
        private string _announcementTitleBr = string.Empty;
        private string _announcementTitleEn = string.Empty;
        private string _announcementPrimaryHex = "#F5B841";
        private string _announcementSecondaryHex = "#FFFFFF";
        private float _announcementRemaining;
        private float _announcementDuration;
        private bool _announcementIsUltStyle;
        private bool _initialized;
        private bool _disposed;

        public DriveBossPhaseId PhaseId => _phaseId;
        public int BossCount => _bosses.Count;
        public bool IsInitialized => _initialized && !_disposed;

        /// <summary>
        /// Disparado uma unica vez ao entrar em estado de morte para um Drive Boss
        /// (apos marcar estado morto, desativar colisor, iniciar animacao e anuncio de derrota).
        /// </summary>
        public event Action<string, DriveBossDef, Vector3> OnBossDefeated;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnDomainReload()
        {
            ActiveDirectors.Clear();
        }

        /// <summary>
        /// Garante um <see cref="DriveBossRuntimeDirector"/> para a fase informada.
        /// Aceita <paramref name="customAnchorOverrides"/> opcional para ancorar chefes/mini-bosses
        /// (incluindo entradas de <see cref="DriveBossFaltandoCatalog"/>) em centros de habitat dinamicos.
        /// </summary>
        public static DriveBossRuntimeDirector EnsureForPhase(
            DriveBossPhaseId phase,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            IReadOnlyDictionary<string, Vector3> customAnchorOverrides = null)
        {
            List<DriveBossDef> defs = CollectPhaseDefs(
                phase,
                customAnchorOverrides,
                out HashSet<string> faltandoIds,
                out HashSet<string> miniBossIds);
            if (defs == null || defs.Count == 0)
                return null;

            if (ActiveDirectors.TryGetValue(phase, out DriveBossRuntimeDirector existing))
            {
                if (existing != null && existing.gameObject != null && !existing._disposed)
                {
                    existing.RebindCallbacks(anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01, customAnchorOverrides);
                    existing.RegisterMissingBossDefs(defs, faltandoIds, miniBossIds);
                    return existing;
                }
                ActiveDirectors.Remove(phase);
            }

            var hostGo = new GameObject($"DriveBossRuntimeDirector_{phase}");
            if (parent != null)
                hostGo.transform.SetParent(parent, worldPositionStays: false);

            var director = hostGo.AddComponent<DriveBossRuntimeDirector>();
            director.Initialize(phase, defs, faltandoIds, miniBossIds, anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01, customAnchorOverrides);
            ActiveDirectors[phase] = director;
            return director;
        }

        /// <summary>
        /// Sobrecarga por identificador textual canonico (ex.: "planet_ferrum", "CoracaoAnu", "SelvaVyr").
        /// Retorna null com seguranca caso o identificador nao corresponda a fase com chefes.
        /// </summary>
        public static DriveBossRuntimeDirector EnsureForPhase(
            string phasePlanetId,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            IReadOnlyDictionary<string, Vector3> customAnchorOverrides = null)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(phasePlanetId, out DriveBossPhaseId phase))
                return null;

            return EnsureForPhase(phase, parent, anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01, customAnchorOverrides);
        }

        /// <summary>
        /// Sobrecarga por <see cref="PlanetaryMonsterMapId"/> (Fases 3 a 9).
        /// </summary>
        public static DriveBossRuntimeDirector EnsureForPhase(
            PlanetaryMonsterMapId mapId,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            IReadOnlyDictionary<string, Vector3> customAnchorOverrides = null)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(mapId.ToString(), out DriveBossPhaseId phase))
                return null;

            return EnsureForPhase(phase, parent, anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01, customAnchorOverrides);
        }

        /// <summary>
        /// Aplica dano externo vindo do sistema de combate do jogador ao Drive Boss indicado.
        /// O escudo (Ward) absorve antes do HP; dispara flash de impacto, aggro, escalada de fase e morte.
        /// </summary>
        public void RegisterExternalDamage(string bossId, float damage)
        {
            if (!_initialized || _disposed || string.IsNullOrWhiteSpace(bossId))
                return;
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage))
                return;
            if (!_bossById.TryGetValue(bossId.Trim(), out BossRuntime boss) || boss == null)
                return;
            if (!boss.Alive || boss.IsDying || boss.IsRespawning)
                return;

            // Evita kite-lock da coleira e loop de reset do EnrageElapsed ao receber dano
            // enquanto o chefe retorna ao ancora ou quando o heroi esta alem da coleira.
            if (boss.ReturningToAnchor)
                return;

            float aggroRange = GetAggroRange(boss);
            float leashRange = GetLeashRange(boss, aggroRange);
            bool heroBeyondLeash = TryReadHeroPosition(out Vector3 heroPos)
                && HorizontalDistance(heroPos, boss.AnchorPos) > leashRange * 1.15f;
            if (heroBeyondLeash)
            {
                if (boss.InCombat)
                    DisengageToAnchor(boss);
                return;
            }

            boss.InCombat = true;
            boss.ReturningToAnchor = false;
            boss.AnimDriver?.TriggerHitFlash();

            float remaining = damage;
            if (boss.WardHp > 0f)
            {
                float absorbed = Mathf.Min(boss.WardHp, remaining);
                boss.WardHp = Mathf.Max(0f, boss.WardHp - absorbed);
                remaining -= absorbed;
            }

            if (remaining > 0f)
            {
                float prevHp = boss.CurrentHp;
                boss.CurrentHp = Mathf.Max(0f, boss.CurrentHp - remaining);
                if (boss.CurrentHp < prevHp)
                    boss.GhostHoldTimer = GhostHpHoldDurationSec;
            }

            if (boss.CurrentHp <= 0f)
            {
                BeginBossDeath(boss);
                return;
            }

            CheckPhaseEscalation(boss);
        }

        /// <summary>
        /// Localiza o Drive Boss vivo mais próximo dentro de <paramref name="maxDist"/> para mira e ataques.
        /// </summary>
        public bool TryGetNearestAliveBoss(
            Vector3 pos,
            float maxDist,
            out string bossId,
            out Vector3 worldPos,
            out float hitRadius)
        {
            bossId = string.Empty;
            worldPos = Vector3.zero;
            hitRadius = 0f;

            if (!_initialized || _disposed || maxDist <= 0f || float.IsNaN(maxDist) || float.IsInfinity(maxDist))
                return false;

            float bestDistSq = maxDist * maxDist;
            BossRuntime best = null;

            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime boss = _bosses[i];
                if (boss == null || !boss.Alive || boss.IsDying || boss.IsRespawning || boss.Root == null)
                    continue;

                Vector3 bp = boss.Root.position;
                float dx = bp.x - pos.x;
                float dz = bp.z - pos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    best = boss;
                }
            }

            if (best == null)
                return false;

            bossId = best.BossId;
            worldPos = best.Root.position;
            hitRadius = best.HitRadius;
            return true;
        }

        public bool IsBossAlive(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId))
                return false;
            return _bossById.TryGetValue(bossId.Trim(), out BossRuntime boss)
                && boss != null
                && boss.Alive
                && !boss.IsDying
                && !boss.IsRespawning;
        }

        /// <summary>
        /// Consulta o HP atual e maximo do Drive Boss indicado. Retorna true com hp=0
        /// quando o chefe esta morto, morrendo ou em respawn; false se desconhecido ou inativo.
        /// </summary>
        public bool TryGetBossHp(string bossId, out float hp, out float maxHp)
        {
            hp = 0f;
            maxHp = 0f;
            if (!_initialized || _disposed || string.IsNullOrWhiteSpace(bossId))
                return false;
            if (!_bossById.TryGetValue(bossId.Trim(), out BossRuntime boss) || boss == null)
                return false;

            hp = (boss.Alive && !boss.IsDying && !boss.IsRespawning) ? Mathf.Max(0f, boss.CurrentHp) : 0f;
            maxHp = Mathf.Max(0f, boss.MaxHp);
            return true;
        }

        /// <summary>
        /// Cancela telegrafos ativos e acalma chefes engajados quando o herói morre ou reinicia checkpoint.
        /// Temporizadores de morte/renascimento já em andamento são preservados.
        /// </summary>
        public void ResetActiveEncountersOnHeroDeath()
        {
            if (!_initialized || _disposed)
                return;

            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime boss = _bosses[i];
                if (boss == null) continue;
                CancelActiveCast(boss);
                if (!boss.Alive) continue;

                boss.InCombat = false;
                boss.ReturningToAnchor = true;
                boss.WardHp = 0f;
                boss.EnrageElapsed = 0f;
                if (boss.IsEnraged)
                {
                    boss.IsEnraged = false;
                    boss.AnimDriver?.SetEnraged(false);
                }
            }

            _activeDebuffs.Clear();
            _globalCastGapTimer = 0f;
        }

        /// <summary>
        /// Resolve a definicao de chefe (tanto <see cref="DriveBossPackCatalog"/> quanto
        /// entradas adaptadas de <see cref="DriveBossFaltandoCatalog"/>).
        /// </summary>
        public bool TryGetBossDef(string bossId, out DriveBossDef def)
        {
            def = null;
            if (string.IsNullOrWhiteSpace(bossId))
                return false;

            string key = bossId.Trim();
            if (_bossById.TryGetValue(key, out BossRuntime runtime) && runtime != null && runtime.Def != null)
            {
                def = runtime.Def;
                return true;
            }

            DriveBossDef baseDef = DriveBossPackCatalog.FindById(key);
            if (baseDef != null)
            {
                def = baseDef;
                return true;
            }

            DriveBossFaltandoDef faltandoDef = DriveBossFaltandoCatalog.FindById(key);
            if (faltandoDef != null)
            {
                def = ConvertFaltandoToRuntimeDef(faltandoDef);
                return def != null;
            }

            return false;
        }

        public bool IsMiniBoss(string bossId)
        {
            if (string.IsNullOrWhiteSpace(bossId))
                return false;

            string key = bossId.Trim();
            if (_miniBossIds.Contains(key))
                return true;

            DriveBossFaltandoDef faltandoDef = DriveBossFaltandoCatalog.FindById(key);
            return faltandoDef != null && faltandoDef.Rank == DriveBossFaltandoRank.MiniBoss;
        }

        private void RebindCallbacks(
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            IReadOnlyDictionary<string, Vector3> customAnchorOverrides = null)
        {
            _anchorCenter = anchorCenter;
            if (groundSampler != null) _groundSampler = groundSampler;
            if (getHeroPos != null) _getHeroPos = getHeroPos;
            if (applyHeroDamage != null) _applyHeroDamage = applyHeroDamage;
            if (getHeroHp01 != null) _getHeroHp01 = getHeroHp01;
            _cachedHeroRoot = null;
            _nextHeroRootSearchTime = 0f;
            ApplyCustomAnchorOverrides(customAnchorOverrides);
        }

        private void ApplyCustomAnchorOverrides(IReadOnlyDictionary<string, Vector3> overrides)
        {
            if (overrides == null)
                return;

            foreach (KeyValuePair<string, Vector3> kv in overrides)
            {
                if (string.IsNullOrWhiteSpace(kv.Key))
                    continue;
                Vector3 v = kv.Value;
                if (float.IsNaN(v.x) || float.IsNaN(v.y) || float.IsNaN(v.z)
                    || float.IsInfinity(v.x) || float.IsInfinity(v.y) || float.IsInfinity(v.z))
                {
                    continue;
                }
                _customAnchorOverrides[kv.Key.Trim()] = v;
            }
        }

        private static bool ContainsKeyIgnoreCase(IReadOnlyDictionary<string, Vector3> dict, string targetKey)
        {
            if (dict == null || string.IsNullOrWhiteSpace(targetKey))
                return false;

            string trimmed = targetKey.Trim();
            if (dict.ContainsKey(trimmed))
                return true;

            foreach (KeyValuePair<string, Vector3> kv in dict)
            {
                if (string.Equals(kv.Key?.Trim(), trimmed, StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }

        private static List<DriveBossDef> CollectPhaseDefs(
            DriveBossPhaseId phase,
            IReadOnlyDictionary<string, Vector3> customAnchorOverrides,
            out HashSet<string> faltandoIds,
            out HashSet<string> miniBossIds)
        {
            var result = new List<DriveBossDef>(8);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            faltandoIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            miniBossIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            IReadOnlyList<DriveBossDef> baseDefs = DriveBossPackCatalog.GetBossesForPhase(phase);
            bool hasBaseDefs = baseDefs != null && baseDefs.Count > 0;
            if (hasBaseDefs)
            {
                for (int i = 0; i < baseDefs.Count; i++)
                {
                    DriveBossDef def = baseDefs[i];
                    if (def == null || string.IsNullOrWhiteSpace(def.BossId))
                        continue;
                    if (seen.Add(def.BossId.Trim()))
                        result.Add(def);
                }
            }

            if (!hasBaseDefs || (customAnchorOverrides != null && customAnchorOverrides.Count > 0))
            {
                IReadOnlyList<DriveBossFaltandoDef> faltandoDefs = DriveBossFaltandoCatalog.GetForPhase(phase);
                if (faltandoDefs != null)
                {
                    for (int i = 0; i < faltandoDefs.Count; i++)
                    {
                        DriveBossFaltandoDef bf = faltandoDefs[i];
                        if (bf == null || string.IsNullOrWhiteSpace(bf.Id))
                            continue;

                        string id = bf.Id.Trim();
                        if (hasBaseDefs && !ContainsKeyIgnoreCase(customAnchorOverrides, id))
                            continue;
                        if (!seen.Add(id))
                            continue;

                        DriveBossDef adapted = ConvertFaltandoToRuntimeDef(bf);
                        if (adapted == null)
                            continue;

                        result.Add(adapted);
                        faltandoIds.Add(id);
                        if (bf.Rank == DriveBossFaltandoRank.MiniBoss)
                            miniBossIds.Add(id);
                    }
                }
            }

            return result;
        }

        private static DriveBossDef ConvertFaltandoToRuntimeDef(DriveBossFaltandoDef bf)
        {
            if (bf == null || string.IsNullOrWhiteSpace(bf.Id))
                return null;

            string id = bf.Id.Trim();
            bool isBossRank = bf.Rank == DriveBossFaltandoRank.Boss;
            int srcCount = bf.Skills != null ? bf.Skills.Count : 0;
            var skills = new List<DriveBossSkillDef>(srcCount);

            if (bf.Skills != null)
            {
                for (int i = 0; i < bf.Skills.Count; i++)
                {
                    DriveBossFaltandoSkillDef sk = bf.Skills[i];
                    if (sk == null)
                        continue;

                    bool isWardOnly = sk.DamageFractionMaxHp <= 0.001f;
                    float dmgFraction = (sk.IsUltimate && isBossRank)
                        ? BossPositionalUltimateRules.ClampUltimateDamageFraction(sk.DamageFractionMaxHp)
                        : Mathf.Max(0f, sk.DamageFractionMaxHp);

                    skills.Add(new DriveBossSkillDef
                    {
                        SkillId = !string.IsNullOrWhiteSpace(sk.SkillId) ? sk.SkillId.Trim() : $"{id}_s{sk.SlotIndex + 1}",
                        SlotIndex = sk.SlotIndex,
                        NameBr = sk.NamePt ?? string.Empty,
                        NameEn = sk.NameEn ?? string.Empty,
                        DescriptionBr = sk.CuePt ?? string.Empty,
                        DescriptionEn = sk.CueEn ?? string.Empty,
                        CounterplayHintBr = sk.CuePt ?? string.Empty,
                        CounterplayHintEn = sk.CueEn ?? string.Empty,
                        IconResourcePath = string.Empty,
                        DeliveryKind = InferDeliveryKindFromFaltandoSkill(sk),
                        AnimKind = sk.IsUltimate
                            ? DriveBossAnimKind.Skill
                            : (isWardOnly
                                ? DriveBossAnimKind.Defend
                                : (sk.CastSec >= 1.3f ? DriveBossAnimKind.CastMagic : DriveBossAnimKind.Attack)),
                        StatusEffect = StatusEffectType.None,
                        StatusDurationSec = 0f,
                        CastTimeSec = Mathf.Max(0.45f, sk.CastSec),
                        CooldownSec = Mathf.Max(2.0f, sk.CooldownSec),
                        RangeMeters = Mathf.Max(3.2f, sk.RangeMeters > 0.1f ? sk.RangeMeters : sk.RadiusMeters),
                        DamageMultiplier = isWardOnly ? 0f : Mathf.Clamp(dmgFraction * 5.0f, 0.85f, 3.80f),
                        DamageFractionMaxHp = dmgFraction,
                        GrantsWardPct = isWardOnly ? 0.18f : 0f,
                        IsUltimate = sk.IsUltimate,
                        UltPatternKey = sk.UltPatternKey ?? string.Empty,
                        PrimaryHex = bf.PalettePrimaryHex ?? string.Empty,
                        SecondaryHex = bf.PaletteAccentHex ?? string.Empty,
                        MinPhase = sk.IsUltimate ? 2 : (sk.SlotIndex >= 3 ? 2 : 1)
                    });
                }
            }

            float scaleMeters = bf.ScaleMeters > 0.5f ? bf.ScaleMeters : 3.2f;
            float aggroMeters = bf.AggroMeters > 4f ? bf.AggroMeters : 22f;
            float leashMeters = bf.LeashMeters > aggroMeters + 8f ? bf.LeashMeters : aggroMeters + 24f;

            return new DriveBossDef
            {
                BossId = id,
                ZipNumber = 0,
                PhaseId = bf.Phase,
                PhasePlanetId = DriveBossPackCatalog.GetPhasePlanetIdString(bf.Phase),
                PhaseLabel = DriveBossPackCatalog.GetPhaseLabel(bf.Phase),
                Level = bf.Level > 0 ? bf.Level : 1,
                IsPhaseFinalBoss = bf.IsPhaseFinalBoss,
                RigArchetype = MapFaltandoRigArchetype(bf.RigArchetype),
                ScaleMeters = scaleMeters,
                MaxHp = Mathf.Max(100f, bf.MaxHp),
                Attack = Mathf.Max(1f, bf.Attack),
                Defense = Mathf.Max(0f, bf.Defense),
                AggroRangeMeters = aggroMeters,
                LeashRangeMeters = leashMeters,
                RespawnSeconds = DriveBossPackCatalog.DefaultRespawnSeconds,
                Phase2HpFraction = DriveBossPackCatalog.DefaultPhase2HpFraction,
                Phase3HpFraction = DriveBossPackCatalog.DefaultPhase3HpFraction,
                EnrageSeconds = bf.EnrageSec > 1f ? bf.EnrageSec : DriveBossPackCatalog.DefaultEnrageSeconds,
                PrimaryHex = !string.IsNullOrWhiteSpace(bf.PalettePrimaryHex) ? bf.PalettePrimaryHex : "#F5B841",
                SecondaryHex = !string.IsNullOrWhiteSpace(bf.PaletteAccentHex) ? bf.PaletteAccentHex : "#38C6D9",
                NameBr = bf.NamePt ?? id,
                NameEn = bf.NameEn ?? id,
                TitleBr = isBossRank ? "Chefe de Campo" : "Mini-Chefe de Campo",
                TitleEn = isBossRank ? "Field Boss" : "Field Mini-Boss",
                ModelResourcePath = DriveBossPackCatalog.GetModelResourcePath(id),
                TexturePrefix = DriveBossPackCatalog.GetTexturePrefix(id),
                PortraitResourcePath = string.Empty,
                SigilResourcePath = string.Empty,
                Skills = skills
            };
        }

        private static DriveBossRigArchetype MapFaltandoRigArchetype(DriveBossFaltandoRigArchetype rig)
        {
            switch (rig)
            {
                case DriveBossFaltandoRigArchetype.BipedTail:
                case DriveBossFaltandoRigArchetype.BloatedBipedTail:
                case DriveBossFaltandoRigArchetype.Serpentine:
                    return DriveBossRigArchetype.BipedTail;
                case DriveBossFaltandoRigArchetype.BipedFourArm:
                    return DriveBossRigArchetype.BipedFourArmRobed;
                case DriveBossFaltandoRigArchetype.BipedFourArmTail:
                    return DriveBossRigArchetype.BipedFourArmTail;
                case DriveBossFaltandoRigArchetype.Quadruped:
                case DriveBossFaltandoRigArchetype.QuadrupedFungalBrute:
                case DriveBossFaltandoRigArchetype.MultiHeaded:
                    return DriveBossRigArchetype.Quadruped;
                case DriveBossFaltandoRigArchetype.Crustacean:
                case DriveBossFaltandoRigArchetype.TentacleBrain:
                    return DriveBossRigArchetype.Crustacean;
                default:
                    return DriveBossRigArchetype.Biped;
            }
        }

        private static DriveBossDeliveryKind InferDeliveryKindFromFaltandoSkill(DriveBossFaltandoSkillDef sk)
        {
            if (sk == null)
                return DriveBossDeliveryKind.SlamRing;

            string pat = sk.UltPatternKey ?? string.Empty;
            if (pat.IndexOf("SweepingStraightLines", StringComparison.OrdinalIgnoreCase) >= 0
                || pat.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return DriveBossDeliveryKind.LineBeam;
            }
            if (pat.IndexOf("ExpandingShockRings", StringComparison.OrdinalIgnoreCase) >= 0
                || pat.IndexOf("ClockRays360", StringComparison.OrdinalIgnoreCase) >= 0
                || pat.IndexOf("MultiBeatSequence", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return DriveBossDeliveryKind.RadialNova;
            }
            if (pat.IndexOf("SafePocketCircles", StringComparison.OrdinalIgnoreCase) >= 0)
                return DriveBossDeliveryKind.SlamRing;

            if (sk.DamageFractionMaxHp <= 0.001f)
                return DriveBossDeliveryKind.WardBarrier;
            if (sk.RangeMeters >= 18f)
                return DriveBossDeliveryKind.MeteorDrop;
            if (sk.RadiusMeters >= 8f)
                return DriveBossDeliveryKind.RadialNova;
            if (sk.RangeMeters >= 12f)
                return DriveBossDeliveryKind.LineBeam;
            if (sk.RangeMeters >= 8f)
                return DriveBossDeliveryKind.FrontalCone;
            return DriveBossDeliveryKind.SlamRing;
        }

        private void RegisterMissingBossDefs(
            IReadOnlyList<DriveBossDef> defs,
            HashSet<string> faltandoIds,
            HashSet<string> miniBossIds)
        {
            if (!_initialized || _disposed || defs == null)
                return;

            var validDefs = new List<DriveBossDef>(defs.Count);
            int finalBossCount = 0;
            for (int i = 0; i < defs.Count; i++)
            {
                DriveBossDef def = defs[i];
                if (def == null || string.IsNullOrWhiteSpace(def.BossId))
                    continue;
                validDefs.Add(def);
                if (def.IsPhaseFinalBoss)
                    finalBossCount++;
            }

            int totalCount = validDefs.Count;
            if (totalCount == 0)
                return;

            bool reserveNorthForFinalBoss = totalCount >= 3 && finalBossCount == 1;
            Dictionary<string, int> nonFinalSlotMap = BuildNonFinalSlotMap(validDefs, reserveNorthForFinalBoss, _anchorCenter);
            for (int i = 0; i < totalCount; i++)
            {
                DriveBossDef def = validDefs[i];
                string bossKey = def.BossId.Trim();
                if (_bossById.ContainsKey(bossKey))
                    continue;
                int slotIndex = (!def.IsPhaseFinalBoss && nonFinalSlotMap.TryGetValue(bossKey, out int mappedSlot))
                    ? mappedSlot
                    : i;

                bool isFaltando = faltandoIds != null && faltandoIds.Contains(bossKey);
                bool isMiniBoss = miniBossIds != null && miniBossIds.Contains(bossKey);

                Vector3 spawnPos = ComputeAnchorPositionForIndex(def, slotIndex, totalCount, reserveNorthForFinalBoss, _anchorCenter);
                BossRuntime runtime = SpawnBossInstance(def, spawnPos, isFaltando, isMiniBoss);
                if (runtime != null)
                {
                    _bosses.Add(runtime);
                    _bossById[runtime.BossId] = runtime;
                    if (isFaltando) _faltandoBossIds.Add(runtime.BossId);
                    if (isMiniBoss) _miniBossIds.Add(runtime.BossId);
                }
            }
        }

        private void Initialize(
            DriveBossPhaseId phase,
            IReadOnlyList<DriveBossDef> defs,
            HashSet<string> faltandoIds,
            HashSet<string> miniBossIds,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            IReadOnlyDictionary<string, Vector3> customAnchorOverrides)
        {
            _phaseId = phase;
            _anchorCenter = anchorCenter;
            _groundSampler = groundSampler;
            _getHeroPos = getHeroPos;
            _applyHeroDamage = applyHeroDamage;
            _getHeroHp01 = getHeroHp01;
            _mpb = new MaterialPropertyBlock();
            _sampleFloorYForAvoidanceFn = SampleFloorYForAvoidance;
            _isWalkableForAvoidanceFn = IsWalkableForAvoidance;

            _customAnchorOverrides.Clear();
            ApplyCustomAnchorOverrides(customAnchorOverrides);
            _faltandoBossIds.Clear();
            _miniBossIds.Clear();

            _bossesRoot = new GameObject("DriveBosses_Roster").transform;
            _bossesRoot.SetParent(transform, worldPositionStays: false);

            _vfxRoot = new GameObject("DriveBosses_VfxPool").transform;
            _vfxRoot.SetParent(transform, worldPositionStays: false);

            BuildSharedProceduralAssets();
            PrewarmEmergencePool();

            var validDefs = new List<DriveBossDef>(defs.Count);
            int finalBossCount = 0;
            for (int i = 0; i < defs.Count; i++)
            {
                DriveBossDef def = defs[i];
                if (def == null || string.IsNullOrWhiteSpace(def.BossId))
                    continue;
                validDefs.Add(def);
                if (def.IsPhaseFinalBoss)
                    finalBossCount++;
            }

            int count = validDefs.Count;
            bool reserveNorthForFinalBoss = count >= 3 && finalBossCount == 1;
            Dictionary<string, int> nonFinalSlotMap = BuildNonFinalSlotMap(validDefs, reserveNorthForFinalBoss, anchorCenter);
            for (int i = 0; i < count; i++)
            {
                DriveBossDef def = validDefs[i];
                string bossKey = def.BossId.Trim();
                int slotIndex = (!def.IsPhaseFinalBoss && nonFinalSlotMap.TryGetValue(bossKey, out int mappedSlot))
                    ? mappedSlot
                    : i;
                bool isFaltando = faltandoIds != null && faltandoIds.Contains(def.BossId);
                bool isMiniBoss = miniBossIds != null && miniBossIds.Contains(def.BossId);

                Vector3 spawnPos = ComputeAnchorPositionForIndex(def, slotIndex, count, reserveNorthForFinalBoss, anchorCenter);
                BossRuntime runtime = SpawnBossInstance(def, spawnPos, isFaltando, isMiniBoss);
                if (runtime != null)
                {
                    _bosses.Add(runtime);
                    _bossById[runtime.BossId] = runtime;
                    if (isFaltando) _faltandoBossIds.Add(runtime.BossId);
                    if (isMiniBoss) _miniBossIds.Add(runtime.BossId);
                }
            }

            _initialized = true;
            _disposed = false;
        }

        private Dictionary<string, int> BuildNonFinalSlotMap(
            IReadOnlyList<DriveBossDef> validDefs,
            bool reserveNorthForFinalBoss,
            Vector3 anchorCenter)
        {
            int count = validDefs.Count;
            var slotMap = new Dictionary<string, int>(count, StringComparer.OrdinalIgnoreCase);
            var nonFinalDefs = new List<DriveBossDef>(count);
            var nonFinalSlots = new List<int>(count);
            int nonFinalOrdinal = 0;

            for (int i = 0; i < count; i++)
            {
                DriveBossDef def = validDefs[i];
                if (def.IsPhaseFinalBoss)
                    continue;
                int slotIndex = reserveNorthForFinalBoss ? nonFinalOrdinal++ : i;
                nonFinalDefs.Add(def);
                nonFinalSlots.Add(slotIndex);
            }

            if (nonFinalDefs.Count >= 2)
            {
                // Keep def.Level untouched (BossBuffWarningCatalog parity) and order ring slots
                // so the highest-level non-final boss occupies the farthest slot from spawn
                // (or smallest radius from (0,0) in NoZero).
                nonFinalDefs.Sort((a, b) =>
                {
                    int cmp = a.Level.CompareTo(b.Level);
                    if (cmp != 0)
                        return cmp;
                    return string.Compare(a.BossId, b.BossId, StringComparison.OrdinalIgnoreCase);
                });

                bool preferSmallestOriginRadius = _phaseId == DriveBossPhaseId.NoZero;
                Vector3 refPos = Vector3.zero;
                if (!preferSmallestOriginRadius && TryReadHeroPosition(out Vector3 heroPos))
                    refPos = heroPos;

                nonFinalSlots.Sort((slotA, slotB) =>
                {
                    Vector3 posA = ComputeRingRawPosition(slotA, count, reserveNorthForFinalBoss, anchorCenter);
                    Vector3 posB = ComputeRingRawPosition(slotB, count, reserveNorthForFinalBoss, anchorCenter);
                    float distSqA = HorizontalDistSq(posA, refPos);
                    float distSqB = HorizontalDistSq(posB, refPos);
                    int cmp = preferSmallestOriginRadius
                        ? distSqB.CompareTo(distSqA)
                        : distSqA.CompareTo(distSqB);
                    if (cmp != 0)
                        return cmp;
                    return slotA.CompareTo(slotB);
                });
            }

            for (int i = 0; i < nonFinalDefs.Count; i++)
                slotMap[nonFinalDefs[i].BossId.Trim()] = nonFinalSlots[i];

            return slotMap;
        }

        private static float HorizontalDistSq(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }

        private static Vector3 ComputeRingRawPosition(
            int index,
            int totalCount,
            bool reserveNorthForFinalBoss,
            Vector3 center)
        {
            if (totalCount <= 1)
                return center;

            if (totalCount == 2)
            {
                float sign = index == 0 ? -1f : 1f;
                return center + new Vector3(sign * MultiBossCircleRadiusTwo, 0f, 0f);
            }

            float radius = MultiBossCircleRadiusMany;
            // Quando um boss ocupa o trono norte (angulo 0), distribui os demais
            // nos slots 1..totalCount-1 para evitar colisao em (0, 0, +radius).
            int angularSlot = reserveNorthForFinalBoss ? (index + 1) : index;
            float angleRad = (angularSlot / (float)totalCount) * Mathf.PI * 2f;
            return center + new Vector3(Mathf.Sin(angleRad) * radius, 0f, Mathf.Cos(angleRad) * radius);
        }

        private Vector3 ComputeAnchorPositionForIndex(
            DriveBossDef def,
            int index,
            int totalCount,
            bool reserveNorthForFinalBoss,
            Vector3 center)
        {
            if (def != null && !string.IsNullOrWhiteSpace(def.BossId)
                && _customAnchorOverrides.TryGetValue(def.BossId.Trim(), out Vector3 customOverride))
            {
                return SampleGroundSafe(customOverride);
            }

            Vector3 rawPos = (totalCount >= 3 && reserveNorthForFinalBoss && def != null && def.IsPhaseFinalBoss)
                ? center + new Vector3(0f, 0f, MultiBossCircleRadiusMany)
                : ComputeRingRawPosition(index, totalCount, reserveNorthForFinalBoss, center);

            return SampleGroundSafe(rawPos);
        }

        private BossRuntime SpawnBossInstance(DriveBossDef def, Vector3 anchorPos, bool isFaltando, bool isMiniBoss)
        {
            if (def == null || string.IsNullOrWhiteSpace(def.BossId))
                return null;

            GameObject prefab = null;
            if (!string.IsNullOrEmpty(def.ModelResourcePath))
                prefab = Resources.Load<GameObject>(def.ModelResourcePath);

            if (prefab == null)
            {
                if (_loggedMissingPrefabs.Add(def.BossId))
                {
                    Debug.LogWarning(
                        $"[DriveBossRuntimeDirector] Skipping boss '{def.BossId}': FBX prefab not found at Resources/{def.ModelResourcePath} (pending GLB->FBX conversion).");
                }
                return null;
            }

            Color primary = ParseHexColor(def.PrimaryHex, new Color(0.88f, 0.62f, 0.24f));
            Color secondary = ParseHexColor(def.SecondaryHex, new Color(0.36f, 0.78f, 0.96f));
            float scaleMeters = Mathf.Clamp(def.ScaleMeters > 0.5f ? def.ScaleMeters : 3.2f, 1.2f, 20f);
            float hitRadius = Mathf.Clamp(scaleMeters * 0.42f, 0.9f, 4.0f);
            float avoidRadius = Mathf.Clamp(hitRadius, BossAvoidanceMinRadius, BossAvoidanceMaxRadius);
            anchorPos = ResolveClearBossPosition(anchorPos, self: null, avoidRadius, selfRoot: null);

            var rootGo = new GameObject($"DB_Boss_{def.BossId}");
            rootGo.transform.SetParent(_bossesRoot, worldPositionStays: false);
            rootGo.transform.position = anchorPos;
            rootGo.transform.rotation = Quaternion.identity;

            Transform visualTransform = InstantiateBossVisualPrefab(def, prefab, rootGo.transform, scaleMeters);

            var collider = rootGo.AddComponent<CapsuleCollider>();
            collider.radius = hitRadius;
            collider.height = Mathf.Max(hitRadius * 2f, scaleMeters);
            collider.center = new Vector3(0f, collider.height * 0.5f, 0f);
            collider.isTrigger = false;

            var driver = rootGo.AddComponent<DriveBossAnimationDriver>();
            driver.Initialize(
                def.BossId,
                def.ModelResourcePath,
                def.TexturePrefix,
                primary,
                secondary,
                scaleMeters,
                (int)def.RigArchetype);

            float maxHp = Mathf.Max(100f, def.MaxHp);
            float baseSpeed = def.RigArchetype == DriveBossRigArchetype.Quadruped ? 6.2f
                : (def.RigArchetype == DriveBossRigArchetype.Crustacean ? 4.4f : 5.0f);
            float preferredRange = Mathf.Clamp(scaleMeters * 1.15f + 2.2f, 3.2f, 7.2f);

            int defSkillsCount = def.Skills != null ? def.Skills.Count : 0;
            int cooldownArraySize = Math.Max(DriveBossPackCatalog.SkillsPerBoss, defSkillsCount);
            int slotStateArraySize = defSkillsCount > 0 ? defSkillsCount : DriveBossPackCatalog.SkillsPerBoss;

            var runtime = new BossRuntime
            {
                Def = def,
                BossId = def.BossId,
                IsFaltando = isFaltando,
                IsMiniBoss = isMiniBoss,
                PrimaryColor = primary,
                SecondaryColor = secondary,
                AnchorPos = anchorPos,
                HitRadius = hitRadius,
                BaseMoveSpeed = baseSpeed,
                PreferredRange = preferredRange,
                Root = rootGo.transform,
                VisualRoot = visualTransform,
                HitCollider = collider,
                AnimDriver = driver,
                Alive = true,
                IsDying = false,
                IsRespawning = false,
                InCombat = false,
                ReturningToAnchor = false,
                IsEnraged = false,
                CurrentHp = maxHp,
                MaxHp = maxHp,
                WardHp = 0f,
                GhostHp01 = 1f,
                GhostHoldTimer = 0f,
                PhaseNumber = 1,
                EnrageElapsed = 0f,
                DeathTimer = -1f,
                RespawnTimer = -1f,
                SkillCooldowns = new float[cooldownArraySize],
                SkillJustReady = new bool[cooldownArraySize],
                SkillSlotStates = new DriveBossSkillSlotState[slotStateArraySize],
                ActiveCastSlot = -1,
                ActiveCastUsesPositionalVfx = false
            };

            InitializeSkillSlotStates(runtime);
            driver.TriggerSpawn();
            PlayEmergenceVfx(anchorPos, Mathf.Clamp(scaleMeters * 1.35f, 3.0f, 8.5f), primary, secondary);
            return runtime;
        }

        private static Transform InstantiateBossVisualPrefab(
            DriveBossDef def,
            GameObject prefab,
            Transform parent,
            float targetHeightMeters)
        {
            GameObject visualGo = Instantiate(prefab, parent);
            visualGo.name = $"Visual_{def.BossId}";
            visualGo.transform.localPosition = Vector3.zero;
            visualGo.transform.localRotation = Quaternion.identity;
            visualGo.transform.localScale = Vector3.one;
            NormalizeVisualScaleAndGround(visualGo.transform, targetHeightMeters);
            return visualGo.transform;
        }

        private static void NormalizeVisualScaleAndGround(Transform visual, float targetHeightMeters)
        {
            if (visual == null) return;

            Bounds combined = default;
            bool hasBounds = false;

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude <= 1e-6f) continue;
                if (!hasBounds)
                {
                    combined = b;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(b);
                }
            }

            if (!hasBounds || combined.size.y <= 0.05f)
                return;

            float scaleFactor = Mathf.Clamp(targetHeightMeters / combined.size.y, 0.05f, 40f);
            visual.localScale = visual.localScale * scaleFactor;

            // Recalcula o piso apos escalar para garantir que os pes toquem y = 0 local.
            Bounds scaledBounds = default;
            bool hasScaledBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                Bounds b = r.bounds;
                if (b.size.sqrMagnitude <= 1e-6f) continue;
                if (!hasScaledBounds)
                {
                    scaledBounds = b;
                    hasScaledBounds = true;
                }
                else
                {
                    scaledBounds.Encapsulate(b);
                }
            }

            if (hasScaledBounds)
            {
                float parentY = visual.parent != null ? visual.parent.position.y : 0f;
                float deltaY = parentY - scaledBounds.min.y;
                visual.localPosition = new Vector3(0f, visual.localPosition.y + deltaY, 0f);
            }
        }

        private void Update()
        {
            if (!_initialized || _disposed)
                return;

            float dt = Mathf.Clamp(Time.deltaTime, 0f, MaxGameplayDeltaSec);
            float unscaledDt = Mathf.Clamp(Time.unscaledDeltaTime, 0f, MaxUnscaledDeltaSec);
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

            TickAnnouncementTimer(unscaledDt);
            TickEmergenceVfxPool(dt);
            TickActiveDebuffs(dt);
            if (_posUltVfx != null)
                _posUltVfx.Tick(dt);

            if (_bosses.Count == 0)
                return;

            if (_globalCastGapTimer > 0f)
                _globalCastGapTimer = Mathf.Max(0f, _globalCastGapTimer - dt);

            bool hasHero = TryReadHeroPosition(out Vector3 heroPos);
            float heroHp01 = SafeReadHeroHp01();
            bool heroAlive = hasHero && heroHp01 > 0.0001f;

            bool overlaySuppressed = MenuOpenState.BigMapOpen || UIInputBlocker.IsModalOpen;
            if (!overlaySuppressed)
            {
                EnsureOverlayMounted();
                _uiOverlay?.SetVisible(true);
            }
            else if (_uiOverlay != null)
            {
                _uiOverlay.HideAll();
                _uiOverlay.SetVisible(false);
            }

            // Descobre se algum chefe ja ocupa o slot unico de telegrafo ofensivo neste frame.
            int activeTelegraphOwnerIndex = FindActiveOffensiveTelegraphOwnerIndex();

            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime boss = _bosses[i];
                if (boss == null) continue;

                TickGhostHp(boss, unscaledDt);

                if (boss.IsDying)
                {
                    TickDyingBoss(boss, dt);
                    continue;
                }

                if (boss.IsRespawning)
                {
                    TickRespawningBoss(boss, dt);
                    continue;
                }

                if (!boss.Alive || boss.Root == null)
                    continue;

                TickCooldowns(boss, dt);

                if (boss.BossCastPauseTimer > 0f)
                    boss.BossCastPauseTimer = Mathf.Max(0f, boss.BossCastPauseTimer - dt);

                CheckPhaseEscalation(boss);

                if (!heroAlive)
                {
                    if (boss.ActiveCastSlot >= 0)
                    {
                        CancelActiveCast(boss);
                        if (activeTelegraphOwnerIndex == i) activeTelegraphOwnerIndex = -1;
                    }
                    TickReturnOrIdle(boss, dt);
                    continue;
                }

                float distToHero = HorizontalDistance(boss.Root.position, heroPos);
                float distFromAnchor = HorizontalDistance(boss.Root.position, boss.AnchorPos);
                float heroDistFromAnchor = HorizontalDistance(heroPos, boss.AnchorPos);
                float aggroRange = GetAggroRange(boss);
                float leashRange = GetLeashRange(boss, aggroRange);

                if (!boss.InCombat)
                {
                    if (!boss.ReturningToAnchor && distToHero <= aggroRange)
                    {
                        boss.InCombat = true;
                        boss.ReturningToAnchor = false;
                    }
                    else
                    {
                        TickReturnOrIdle(boss, dt);
                        continue;
                    }
                }

                // Verifica coleira (leash): impede perseguicao infinita pelo mapa.
                if (distFromAnchor > leashRange || heroDistFromAnchor > leashRange * 1.15f)
                {
                    DisengageToAnchor(boss);
                    if (activeTelegraphOwnerIndex == i) activeTelegraphOwnerIndex = -1;
                    continue;
                }

                // Temporizador de Furia (Enrage) durante combate ativo.
                TickEnrageTimer(boss, dt);

                // Se estiver conjurando uma skill, avanca telegrafo e conclui no fim do cast.
                if (boss.ActiveCastSlot >= 0)
                {
                    boss.AnimDriver?.SetMoving(false);
                    bool finished = TickActiveCast(boss, heroPos, dt, isPt);
                    if (finished && activeTelegraphOwnerIndex == i)
                        activeTelegraphOwnerIndex = -1;
                    continue;
                }

                // Movimento de perseguicao ate a distancia preferida do chefe.
                if (distToHero > boss.PreferredRange)
                {
                    float speedMult = boss.IsEnraged ? 1.28f : (boss.PhaseNumber >= 3 ? 1.14f : 1.0f);
                    bool moved = MoveBossTowards(boss, heroPos, boss.BaseMoveSpeed * speedMult, dt);
                    boss.AnimDriver?.SetMoving(moved);
                }
                else
                {
                    FaceTowardsHorizontal(boss.Root, heroPos, dt * 6.5f);
                    boss.AnimDriver?.SetMoving(false);
                }

                // IA justa de ate 6 skills: apenas 1 telegrafo ofensivo ativo por vez no diretor.
                bool canStartOffensive = activeTelegraphOwnerIndex < 0
                    && _globalCastGapTimer <= 0f
                    && boss.BossCastPauseTimer <= 0f;

                if (canStartOffensive && boss.Def != null)
                {
                    float hp01 = boss.MaxHp > 0.01f ? Mathf.Clamp01(boss.CurrentHp / boss.MaxHp) : 0f;
                    int nextSlot = DriveBossPackCatalog.SelectNextReadySkill(
                        boss.Def,
                        boss.SkillCooldowns,
                        distToHero,
                        hp01,
                        allowUltimate: true);

                    if (nextSlot >= 0 && boss.Def.Skills != null && nextSlot < boss.Def.Skills.Count)
                    {
                        DriveBossSkillDef candidateSkill = boss.Def.Skills[nextSlot];
                        float effectiveReach = ComputeSkillTriggerReach(candidateSkill);
                        if (distToHero <= effectiveReach)
                        {
                            bool occupiedTelegraph = StartSkillCast(boss, nextSlot, heroPos);
                            if (occupiedTelegraph)
                                activeTelegraphOwnerIndex = i;
                        }
                    }
                }
            }

            if (!overlaySuppressed && _uiOverlay != null)
            {
                PushOverlayState(unscaledDt, isPt, hasHero, heroPos);
            }
        }

        private void TickGhostHp(BossRuntime boss, float unscaledDt)
        {
            float targetHp01 = (!boss.Alive || boss.MaxHp <= 0.01f)
                ? 0f
                : Mathf.Clamp01(boss.CurrentHp / boss.MaxHp);

            if (boss.GhostHp01 < targetHp01)
            {
                boss.GhostHp01 = targetHp01;
                boss.GhostHoldTimer = 0f;
                return;
            }

            if (boss.GhostHoldTimer > 0f)
            {
                boss.GhostHoldTimer = Mathf.Max(0f, boss.GhostHoldTimer - unscaledDt);
                return;
            }

            if (boss.GhostHp01 > targetHp01)
            {
                boss.GhostHp01 = Mathf.MoveTowards(boss.GhostHp01, targetHp01, GhostHpCatchupRate * unscaledDt);
            }
        }

        private void TickCooldowns(BossRuntime boss, float dt)
        {
            float cdRate = boss.IsEnraged ? 1.25f : 1.0f;
            for (int s = 0; s < boss.SkillCooldowns.Length; s++)
            {
                boss.SkillJustReady[s] = false;
                if (boss.SkillCooldowns[s] > 0f)
                {
                    boss.SkillCooldowns[s] -= dt * cdRate;
                    if (boss.SkillCooldowns[s] <= 0f)
                    {
                        boss.SkillCooldowns[s] = 0f;
                        boss.SkillJustReady[s] = true;
                    }
                }
            }
        }

        private void TickEnrageTimer(BossRuntime boss, float dt)
        {
            if (boss.IsEnraged) return;

            float enrageLimit = boss.Def.EnrageSeconds > 1f
                ? boss.Def.EnrageSeconds
                : DriveBossPackCatalog.DefaultEnrageSeconds;

            boss.EnrageElapsed += dt;
            if (boss.EnrageElapsed >= enrageLimit)
            {
                boss.IsEnraged = true;
                boss.AnimDriver?.SetEnraged(true);
                _uiOverlay?.TriggerPhaseShockwave(new Color(1.0f, 0.25f, 0.16f, 1.0f));
                PlayEmergenceVfx(
                    boss.Root.position,
                    Mathf.Clamp(boss.Def.ScaleMeters * 1.9f, 4.5f, 11f),
                    new Color(1.0f, 0.26f, 0.16f, 1f),
                    boss.SecondaryColor);
                TriggerAnnouncement(
                    boss,
                    "FÚRIA",
                    "ENRAGED",
                    "#FF4429",
                    boss.SecondaryHexSafe(),
                    AnnouncementEnrageDurationSec,
                    isUltStyle: true);
            }
        }

        private void CheckPhaseEscalation(BossRuntime boss)
        {
            if (!boss.Alive || boss.IsDying || boss.IsRespawning)
                return;

            float hp01 = boss.MaxHp > 0.01f ? Mathf.Clamp01(boss.CurrentHp / boss.MaxHp) : 0f;
            int resolved = DriveBossPackCatalog.ResolvePhaseNumber(boss.Def, hp01);
            if (resolved <= boss.PhaseNumber)
                return;

            boss.PhaseNumber = resolved;
            boss.AnimDriver?.SetPhase(resolved);
            boss.BossCastPauseTimer = Mathf.Max(boss.BossCastPauseTimer, PhaseTransitionPauseSec);

            Color pulseColor = resolved >= 3
                ? new Color(1.0f, 0.34f, 0.22f, 1.0f)
                : new Color(0.96f, 0.78f, 0.28f, 1.0f);
            _uiOverlay?.TriggerPhaseShockwave(pulseColor);

            if (boss.Root != null)
            {
                PlayEmergenceVfx(
                    boss.Root.position,
                    Mathf.Clamp(boss.Def.ScaleMeters * 1.65f, 4.0f, 9.5f),
                    pulseColor,
                    boss.PrimaryColor);
            }

            if (resolved == 2)
            {
                TriggerAnnouncement(
                    boss,
                    "FASE 2",
                    "PHASE 2",
                    "#F5B841",
                    boss.PrimaryHexSafe(),
                    AnnouncementPhaseDurationSec,
                    isUltStyle: false);
            }
            else if (resolved >= 3)
            {
                TriggerAnnouncement(
                    boss,
                    "FASE 3",
                    "PHASE 3",
                    "#FF5733",
                    boss.SecondaryHexSafe(),
                    AnnouncementPhaseDurationSec,
                    isUltStyle: true);
            }
        }

        private void DisengageToAnchor(BossRuntime boss)
        {
            CancelActiveCast(boss);
            boss.InCombat = false;
            boss.ReturningToAnchor = true;
            boss.EnrageElapsed = 0f;
            if (boss.IsEnraged)
            {
                boss.IsEnraged = false;
                boss.AnimDriver?.SetEnraged(false);
            }
        }

        private void TickReturnOrIdle(BossRuntime boss, float dt)
        {
            if (boss.Root == null) return;

            if (boss.ReturningToAnchor)
            {
                float dist = HorizontalDistance(boss.Root.position, boss.AnchorPos);
                if (dist <= 1.0f)
                {
                    float avoidRadius = GetBossAvoidanceRadius(boss);
                    Vector3 clearAnchor = ResolveClearBossPosition(boss.AnchorPos, boss, avoidRadius, boss.Root);
                    boss.AnchorPos = clearAnchor;
                    boss.Root.position = clearAnchor;
                    boss.ReturningToAnchor = false;
                    _bossDetourSides.Remove(boss.Root);
                    boss.AnimDriver?.SetMoving(false);

                    // Restauracao limpa apos retornar ao ancora pela coleira.
                    boss.BossCastPauseTimer = 0f;
                    boss.EnrageElapsed = 0f;
                    for (int s = 0; s < boss.SkillCooldowns.Length; s++)
                    {
                        boss.SkillCooldowns[s] = 0f;
                        boss.SkillJustReady[s] = false;
                    }
                    if (boss.CurrentHp < boss.MaxHp || boss.PhaseNumber > 1 || boss.WardHp > 0f)
                    {
                        boss.CurrentHp = boss.MaxHp;
                        boss.GhostHp01 = 1f;
                        boss.WardHp = 0f;
                        boss.PhaseNumber = 1;
                        boss.AnimDriver?.SetPhase(1);
                    }
                }
                else
                {
                    bool moved = MoveBossTowards(boss, boss.AnchorPos, boss.BaseMoveSpeed * 1.25f, dt);
                    boss.AnimDriver?.SetMoving(moved);
                }
                return;
            }

            boss.AnimDriver?.SetMoving(false);
        }

        private bool StartSkillCast(BossRuntime boss, int slotIndex, Vector3 heroPos)
        {
            if (boss == null || boss.Def == null || boss.Def.Skills == null
                || slotIndex < 0 || slotIndex >= boss.Def.Skills.Count)
            {
                return false;
            }
            DriveBossSkillDef skill = boss.Def.Skills[slotIndex];
            if (skill == null) return false;

            float enrageCastMult = boss.IsEnraged ? 0.85f : 1.0f;
            float castDur = Mathf.Max(0.35f, skill.CastTimeSec * enrageCastMult);
            Vector3 bossPos = SampleGroundSafe(boss.Root.position);
            Vector3 forward = heroPos - bossPos;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = boss.Root.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude < 0.0001f)
                forward = Vector3.forward;
            forward.Normalize();

            boss.Root.rotation = Quaternion.LookRotation(forward, Vector3.up);
            boss.AnimDriver?.SetMoving(false);

            boss.ActiveCastSlot = slotIndex;
            boss.CastElapsed = 0f;
            boss.CastDuration = castDur;
            boss.CastOriginPos = bossPos;
            boss.CastForward = forward;

            bool isOffensiveTelegraph = skill.DeliveryKind != DriveBossDeliveryKind.WardBarrier
                && skill.DamageMultiplier > 0.01f;

            float effectiveReach = ComputeSkillTriggerReach(skill);
            float leashRange = GetLeashRange(boss, GetAggroRange(boss));

            switch (skill.DeliveryKind)
            {
                case DriveBossDeliveryKind.MeteorDrop:
                    boss.CastTargetPos = SampleGroundSafe(heroPos);
                    boss.CastRadius = MeteorRadiusMeters;
                    boss.CastLength = MeteorRadiusMeters;
                    break;
                case DriveBossDeliveryKind.GapCloseStrike:
                    Vector3 dashEnd = heroPos - forward * Mathf.Max(1.6f, boss.HitRadius * 0.9f);
                    dashEnd = ClampToLeashRadius(dashEnd, boss.AnchorPos, leashRange * 0.95f);
                    Vector3 groundedDashEnd = SampleGroundSafe(dashEnd);
                    boss.CastTargetPos = TryResolveClearGapCloseLanding(
                        boss, groundedDashEnd, heroPos, leashRange * 0.95f, out Vector3 clearDashEnd)
                        ? clearDashEnd
                        : bossPos;
                    boss.CastRadius = GapCloseRadiusMeters;
                    boss.CastLength = HorizontalDistance(bossPos, boss.CastTargetPos);
                    break;
                case DriveBossDeliveryKind.FrontalCone:
                    boss.CastTargetPos = bossPos;
                    boss.CastRadius = effectiveReach;
                    boss.CastLength = effectiveReach;
                    break;
                case DriveBossDeliveryKind.LineBeam:
                    boss.CastTargetPos = bossPos;
                    boss.CastRadius = BeamHalfWidthMeters;
                    boss.CastLength = effectiveReach;
                    break;
                default:
                    boss.CastTargetPos = bossPos;
                    boss.CastRadius = effectiveReach;
                    boss.CastLength = effectiveReach;
                    break;
            }

            TriggerSkillAnimation(boss.AnimDriver, skill.AnimKind, castDur);

            Color pri = ParseHexColor(skill.PrimaryHex, boss.PrimaryColor);
            boss.TelegraphColor = pri;

            ResetPositionalUltimateState(boss);
            if (isOffensiveTelegraph)
            {
                if (skill.IsUltimate && TriggerPositionalUltimateVfx(boss, skill, castDur))
                {
                    boss.ActiveCastUsesPositionalVfx = true;
                }
                else
                {
                    SpawnGroundTelegraph(boss, skill, pri);
                }
                return true;
            }

            // Aura defensiva discreta ao conjurar barreira de escudo (WardBarrier).
            PlayEmergenceVfx(
                bossPos,
                Mathf.Clamp(boss.Def.ScaleMeters * 1.1f, 2.8f, 6.5f),
                pri,
                ParseHexColor(skill.SecondaryHex, boss.SecondaryColor));
            return false;
        }

        private bool TickActiveCast(BossRuntime boss, Vector3 heroPos, float dt, bool isPt)
        {
            boss.CastElapsed += dt;
            float progress01 = boss.CastDuration > 0.01f
                ? Mathf.Clamp01(boss.CastElapsed / boss.CastDuration)
                : 1f;

            UpdateGroundTelegraphVisual(boss, progress01);

            if (boss.CastElapsed < boss.CastDuration)
                return false;

            int slotIndex = boss.ActiveCastSlot;
            DriveBossSkillDef skill = (boss.Def.Skills != null && slotIndex >= 0 && slotIndex < boss.Def.Skills.Count)
                ? boss.Def.Skills[slotIndex]
                : null;

            CompleteSkillCast(boss, slotIndex, skill, heroPos, isPt);
            return true;
        }

        private void CompleteSkillCast(BossRuntime boss, int slotIndex, DriveBossSkillDef skill, Vector3 heroPos, bool isPt)
        {
            Vector3 castTargetPos = boss.CastTargetPos;
            Vector3 castOriginPos = boss.CastOriginPos;
            Vector3 castForward = boss.CastForward;
            float castRadius = boss.CastRadius;
            float castLength = boss.CastLength;

            bool usedPositionalVfx = boss.ActiveCastUsesPositionalVfx;
            PositionalUltimatePattern posUltBeatPattern = boss.ActivePosUltBeatPattern;
            Vector3 posUltOrigin = boss.ActivePosUltOrigin;
            float posUltYawRad = boss.ActivePosUltYawRad;
            float posUltArenaRadius = boss.ActivePosUltArenaRadius;
            float posUltInnerRadius = boss.ActivePosUltInnerRadius;
            float posUltSafePocketRadius = boss.ActivePosUltSafePocketRadius;
            float posUltLineLength = boss.ActivePosUltLineLength;
            float posUltLineWidth = boss.ActivePosUltLineWidth;
            int posUltRayCount = boss.ActivePosUltRayCount;
            float posUltRayHalfWidthRad = boss.ActivePosUltRayHalfWidthRad;
            float posUltStartPhaseRad = boss.ActivePosUltStartPhaseRad;
            float posUltSpinRadPerSec = boss.ActivePosUltSpinRadPerSec;
            float posUltElapsedSec = Mathf.Clamp(boss.CastElapsed, 0f, Mathf.Max(0f, boss.CastDuration));

            ResetPositionalUltimateState(boss);
            DestroyGroundTelegraph(boss);
            if (usedPositionalVfx && _posUltVfx != null && boss.Root != null)
                _posUltVfx.CancelForCaster(boss.Root);

            boss.ActiveCastSlot = -1;
            boss.CastElapsed = 0f;
            boss.CastDuration = 0f;

            if (skill == null || !boss.Alive || boss.Root == null)
                return;

            if (slotIndex >= 0 && slotIndex < boss.SkillCooldowns.Length)
                boss.SkillCooldowns[slotIndex] = Mathf.Max(1.0f, skill.CooldownSec);

            boss.BossCastPauseTimer = boss.IsEnraged ? BossPostCastPauseEnragedSec : BossPostCastPauseNormalSec;
            _globalCastGapTimer = GlobalCastGapSec;

            Color pri = ParseHexColor(skill.PrimaryHex, boss.PrimaryColor);
            Color sec = ParseHexColor(skill.SecondaryHex, boss.SecondaryColor);

            if (skill.GrantsWardPct > 0f)
            {
                float maxWard = boss.MaxHp * MaxWardFractionOfMaxHp;
                boss.WardHp = Mathf.Min(maxWard, boss.WardHp + boss.MaxHp * skill.GrantsWardPct);
            }

            if (skill.DeliveryKind == DriveBossDeliveryKind.GapCloseStrike)
            {
                float leashRange = GetLeashRange(boss, GetAggroRange(boss));
                float maxLeashRadius = leashRange * 0.95f;
                Vector3 clampedLanding = ClampToLeashRadius(castTargetPos, boss.AnchorPos, maxLeashRadius);
                Vector3 groundedLanding = SampleGroundSafe(clampedLanding);
                if (TryResolveClearGapCloseLanding(boss, groundedLanding, heroPos, maxLeashRadius, out Vector3 safeLanding))
                {
                    boss.Root.position = safeLanding;
                    castTargetPos = safeLanding;
                }
                else
                {
                    castTargetPos = boss.Root.position;
                }
                castOriginPos = boss.Root.position;
            }

            float scaleMeters = boss.Def != null ? boss.Def.ScaleMeters : 3.2f;
            Vector3 burstPos = skill.DeliveryKind == DriveBossDeliveryKind.LineBeam
                ? SampleGroundSafe(castOriginPos + castForward * Mathf.Min(castLength * 0.5f, MaxBeamLengthMeters * 0.5f))
                : castTargetPos;
            float burstRadius = skill.DeliveryKind == DriveBossDeliveryKind.WardBarrier
                ? Mathf.Clamp(scaleMeters * 1.3f, 3.0f, 7.5f)
                : Mathf.Clamp(castRadius * 1.05f, 3.0f, MaxAoeRadiusMeters + 1.0f);

            if (usedPositionalVfx)
            {
                Vector3 posForward = new Vector3(Mathf.Sin(posUltYawRad), 0f, Mathf.Cos(posUltYawRad));
                burstPos = posUltBeatPattern == PositionalUltimatePattern.SweepingStraightLines
                    ? SampleGroundSafe(posUltOrigin + posForward * Mathf.Min(posUltLineLength * 0.5f, MaxBeamLengthMeters * 0.5f))
                    : posUltOrigin;
                burstRadius = posUltBeatPattern == PositionalUltimatePattern.SweepingStraightLines
                    ? Mathf.Clamp(Mathf.Max(posUltLineWidth * 1.5f, 6f), 6f, 32f)
                    : Mathf.Clamp(posUltArenaRadius, 6f, 32f);
            }

            if (skill.IsUltimate)
            {
                BossPositionalUltimateVfxController posVfx = EnsurePositionalUltVfxController();
                if (posVfx != null)
                {
                    string paletteKey = !string.IsNullOrWhiteSpace(skill.PrimaryHex)
                        ? skill.PrimaryHex
                        : boss.PrimaryHexSafe();
                    posVfx.TriggerDetonationBurst(burstPos, Mathf.Clamp(burstRadius, 6f, 32f), paletteKey);
                }
                else
                {
                    PlayEmergenceVfx(burstPos, burstRadius, pri, sec);
                }
            }
            else
            {
                PlayEmergenceVfx(burstPos, burstRadius, pri, sec);
            }

            if (skill.DamageMultiplier <= 0.01f || boss.Def == null)
                return;

            bool heroHit = usedPositionalVfx
                ? EvaluatePositionalUltimateHit(
                    heroPos,
                    posUltBeatPattern,
                    posUltOrigin,
                    posUltYawRad,
                    posUltArenaRadius,
                    posUltInnerRadius,
                    posUltSafePocketRadius,
                    posUltLineLength,
                    posUltLineWidth,
                    posUltRayCount,
                    posUltRayHalfWidthRad,
                    posUltStartPhaseRad,
                    posUltSpinRadPerSec,
                    posUltElapsedSec)
                : IsHeroInsideDelivery(skill.DeliveryKind, heroPos, castOriginPos, castTargetPos, castForward, castRadius, castLength);
            if (!heroHit)
                return;

            float phaseMult = boss.IsEnraged ? 1.50f : (boss.PhaseNumber >= 3 ? 1.22f : (boss.PhaseNumber == 2 ? 1.10f : 1.0f));
            float damage = Mathf.Max(1f, boss.Def.Attack * skill.DamageMultiplier * phaseMult);
            string skillName = skill.GetName(!isPt);

            _applyHeroDamage?.Invoke(damage, skillName);

            if (skill.StatusEffect != StatusEffectType.None
                && !IsBeneficialStatus(skill.StatusEffect)
                && skill.StatusDurationSec > 0.1f)
            {
                AddOrRefreshDebuff(skill.StatusEffect, skill.StatusDurationSec, skill.PrimaryHex);
            }
        }

        private bool EvaluatePositionalUltimateHit(
            Vector3 heroPos,
            PositionalUltimatePattern beatPattern,
            Vector3 origin,
            float yawRad,
            float arenaRadius,
            float innerRadius,
            float safePocketRadius,
            float lineLength,
            float lineWidth,
            int rayCount,
            float rayHalfWidthRad,
            float startPhaseRad,
            float spinRadPerSec,
            float elapsedSec)
        {
            switch (beatPattern)
            {
                case PositionalUltimatePattern.SafePocketCircles:
                {
                    _singleSafePocketBuffer[0] = new SafePocketZone(origin.x, origin.z, safePocketRadius);
                    return BossPositionalUltimateRules.EvaluateSafePocketHit(
                        heroPos.x,
                        heroPos.z,
                        origin.x,
                        origin.z,
                        arenaRadius,
                        _singleSafePocketBuffer);
                }
                case PositionalUltimatePattern.SweepingStraightLines:
                {
                    float dirX = Mathf.Sin(yawRad);
                    float dirZ = Mathf.Cos(yawRad);
                    var line = new SweepingLineZone(origin.x, origin.z, dirX, dirZ, lineLength, lineWidth * 0.5f);
                    return BossPositionalUltimateRules.EvaluateSweepingLineHit(heroPos.x, heroPos.z, line);
                }
                case PositionalUltimatePattern.ClockRays360:
                {
                    // VFX_EnemyTelegraphSDF measures ClockRay360 angle via atan2(dx, dz),
                    // whereas BossPositionalUltimateRules uses atan2(dz, dx) = PI/2 - atan2(dx, dz).
                    float visualPhaseRad = startPhaseRad + elapsedSec * spinRadPerSec;
                    float rulePhaseRad = Mathf.PI * 0.5f - visualPhaseRad;
                    var cfg = new ClockRayConfig(
                        origin.x,
                        origin.z,
                        arenaRadius,
                        rayCount,
                        rayHalfWidthRad,
                        rulePhaseRad,
                        blinkGapActive: false);
                    return BossPositionalUltimateRules.EvaluateClockRayHit(heroPos.x, heroPos.z, cfg);
                }
                case PositionalUltimatePattern.ExpandingShockRings:
                {
                    var ring = new ShockRingZone(origin.x, origin.z, innerRadius, arenaRadius);
                    return BossPositionalUltimateRules.EvaluateExpandingRingHit(heroPos.x, heroPos.z, ring);
                }
                case PositionalUltimatePattern.MultiBeatSequence:
                {
                    _singleSafePocketBuffer[0] = new SafePocketZone(origin.x, origin.z, safePocketRadius);
                    bool hitOutsidePocket = BossPositionalUltimateRules.EvaluateSafePocketHit(
                        heroPos.x,
                        heroPos.z,
                        origin.x,
                        origin.z,
                        arenaRadius,
                        _singleSafePocketBuffer);
                    if (!hitOutsidePocket)
                        return false;

                    float visualPhaseRad = startPhaseRad + elapsedSec * spinRadPerSec;
                    float rulePhaseRad = Mathf.PI * 0.5f - visualPhaseRad;
                    var cfg = new ClockRayConfig(
                        origin.x,
                        origin.z,
                        arenaRadius,
                        rayCount,
                        rayHalfWidthRad,
                        rulePhaseRad,
                        blinkGapActive: false);
                    return BossPositionalUltimateRules.EvaluateClockRayHit(heroPos.x, heroPos.z, cfg);
                }
                default:
                    return false;
            }
        }

        private static bool IsHeroInsideDelivery(
            DriveBossDeliveryKind kind,
            Vector3 heroPos,
            Vector3 originPos,
            Vector3 targetPos,
            Vector3 forward,
            float radius,
            float length)
        {
            switch (kind)
            {
                case DriveBossDeliveryKind.FrontalCone:
                    Vector3 toHero = heroPos - originPos;
                    toHero.y = 0f;
                    float dist = toHero.magnitude;
                    if (dist > radius + 0.6f) return false;
                    if (dist <= 1.25f) return true;
                    float dot = Vector3.Dot(toHero / dist, forward);
                    float cosLimit = Mathf.Cos(ConeHalfAngleDeg * Mathf.Deg2Rad);
                    return dot >= cosLimit;

                case DriveBossDeliveryKind.LineBeam:
                    Vector3 rel = heroPos - originPos;
                    rel.y = 0f;
                    float along = Vector3.Dot(rel, forward);
                    if (along < -0.5f || along > length + 0.5f) return false;
                    Vector3 perp = rel - forward * along;
                    return perp.magnitude <= radius + 0.45f;

                case DriveBossDeliveryKind.MeteorDrop:
                case DriveBossDeliveryKind.GapCloseStrike:
                    return HorizontalDistance(heroPos, targetPos) <= radius + 0.55f;

                case DriveBossDeliveryKind.WardBarrier:
                    return false;

                default:
                    return HorizontalDistance(heroPos, originPos) <= radius + 0.55f;
            }
        }

        private void BeginBossDeath(BossRuntime boss)
        {
            if (boss == null || boss.IsDying)
                return;

            CancelActiveCast(boss);
            boss.Alive = false;
            boss.IsDying = true;
            boss.IsRespawning = false;
            boss.InCombat = false;
            boss.ReturningToAnchor = false;
            boss.WardHp = 0f;
            boss.CurrentHp = 0f;
            boss.DeathTimer = DeathLingerSeconds;

            if (boss.HitCollider != null)
                boss.HitCollider.enabled = false;

            boss.AnimDriver?.SetMoving(false);
            boss.AnimDriver?.TriggerDeath(DeathLingerSeconds);

            TriggerAnnouncement(
                boss,
                "DERROTADO",
                "DEFEATED",
                "#C9A34E",
                boss.SecondaryHexSafe(),
                AnnouncementDeathDurationSec,
                isUltStyle: true);

            OnBossDefeated?.Invoke(
                boss.BossId,
                boss.Def,
                boss.Root != null ? boss.Root.position : boss.AnchorPos);
        }

        private void TickDyingBoss(BossRuntime boss, float dt)
        {
            boss.DeathTimer -= dt;
            if (boss.DeathTimer > 0f)
                return;

            boss.IsDying = false;
            boss.DeathTimer = -1f;

            if (boss.Root != null)
            {
                if (_posUltVfx != null)
                    _posUltVfx.CancelForCaster(boss.Root);
                boss.Root.gameObject.SetActive(false);
            }

            float respawnSec = boss.Def != null ? boss.Def.RespawnSeconds : DriveBossPackCatalog.DefaultRespawnSeconds;
            if (respawnSec < 0f)
            {
                // Encontro permanente: nao agenda renascimento automatico.
                boss.IsRespawning = false;
                boss.RespawnTimer = -1f;
            }
            else
            {
                boss.IsRespawning = true;
                boss.RespawnTimer = Mathf.Max(1.0f, respawnSec);
            }
        }

        private void TickRespawningBoss(BossRuntime boss, float dt)
        {
            boss.RespawnTimer -= dt;
            if (boss.RespawnTimer > 0f)
                return;

            RespawnBoss(boss);
        }

        private void RespawnBoss(BossRuntime boss)
        {
            if (boss == null || boss.Root == null)
                return;

            CancelActiveCast(boss);

            Vector3 groundedAnchor = SampleGroundSafe(boss.AnchorPos);
            float avoidRadius = GetBossAvoidanceRadius(boss);
            groundedAnchor = ResolveClearBossPosition(groundedAnchor, boss, avoidRadius, boss.Root);
            boss.AnchorPos = groundedAnchor;
            boss.Root.position = groundedAnchor;
            boss.Root.rotation = Quaternion.identity;
            boss.Root.gameObject.SetActive(true);
            _bossDetourSides.Remove(boss.Root);

            boss.Alive = true;
            boss.IsDying = false;
            boss.IsRespawning = false;
            boss.InCombat = false;
            boss.ReturningToAnchor = false;
            boss.IsEnraged = false;
            boss.CurrentHp = boss.MaxHp;
            boss.WardHp = 0f;
            boss.GhostHp01 = 1f;
            boss.GhostHoldTimer = 0f;
            boss.PhaseNumber = 1;
            boss.EnrageElapsed = 0f;
            boss.DeathTimer = -1f;
            boss.RespawnTimer = -1f;
            boss.BossCastPauseTimer = 0.85f;

            for (int s = 0; s < boss.SkillCooldowns.Length; s++)
            {
                boss.SkillCooldowns[s] = 0f;
                boss.SkillJustReady[s] = false;
            }
            InitializeSkillSlotStates(boss);

            if (boss.HitCollider != null)
                boss.HitCollider.enabled = true;

            // ResetAfterRespawn() ja reinicia a pose e dispara TriggerSpawn() internamente.
            boss.AnimDriver?.ResetAfterRespawn();

            float scaleMeters = boss.Def != null ? boss.Def.ScaleMeters : 3.2f;
            PlayEmergenceVfx(
                groundedAnchor,
                Mathf.Clamp(scaleMeters * 1.65f, 3.8f, 9.5f),
                boss.PrimaryColor,
                boss.SecondaryColor);

            TriggerAnnouncement(
                boss,
                "RENASCIDO",
                "RESPAWNED",
                boss.PrimaryHexSafe(),
                boss.SecondaryHexSafe(),
                AnnouncementRespawnDurationSec,
                isUltStyle: false);
        }

        private void CancelActiveCast(BossRuntime boss)
        {
            if (boss == null)
                return;
            DestroyGroundTelegraph(boss);
            if (_posUltVfx != null && boss.Root != null)
                _posUltVfx.CancelForCaster(boss.Root);
            ResetPositionalUltimateState(boss);
            boss.ActiveCastSlot = -1;
            boss.CastElapsed = 0f;
            boss.CastDuration = 0f;
        }

        private static void ResetPositionalUltimateState(BossRuntime boss)
        {
            if (boss == null)
                return;
            boss.ActiveCastUsesPositionalVfx = false;
            boss.ActivePosUltPattern = PositionalUltimatePattern.SafePocketCircles;
            boss.ActivePosUltBeatPattern = PositionalUltimatePattern.SafePocketCircles;
            boss.ActivePosUltOrigin = Vector3.zero;
            boss.ActivePosUltYawRad = 0f;
            boss.ActivePosUltArenaRadius = 0f;
            boss.ActivePosUltInnerRadius = 0f;
            boss.ActivePosUltSafePocketRadius = 0f;
            boss.ActivePosUltLineLength = 0f;
            boss.ActivePosUltLineWidth = 0f;
            boss.ActivePosUltRayCount = 0;
            boss.ActivePosUltRayHalfWidthRad = 0f;
            boss.ActivePosUltStartPhaseRad = 0f;
            boss.ActivePosUltSpinRadPerSec = 0f;
            boss.ActivePosUltPatternKey = string.Empty;
        }

        private BossPositionalUltimateVfxController EnsurePositionalUltVfxController()
        {
            if (_disposed)
                return null;
            if (_posUltVfx != null)
                return _posUltVfx;

            var host = new GameObject("DriveBosses_PositionalUltVfx");
            host.transform.SetParent(transform, worldPositionStays: false);
            _posUltVfx = host.AddComponent<BossPositionalUltimateVfxController>();
            _posUltVfx.SetGroundSampler((x, z) => SampleGroundSafe(new Vector3(x, _anchorCenter.y, z)).y);
            return _posUltVfx;
        }

        private bool TriggerPositionalUltimateVfx(BossRuntime boss, DriveBossSkillDef skill, float castDur)
        {
            if (boss == null || boss.Root == null || skill == null)
                return false;

            BossPositionalUltimateVfxController vfx = EnsurePositionalUltVfxController();
            if (vfx == null)
                return false;

            BossPositionalUltimateRules.TryGetPresetForSkill(skill.SkillId, out BossPositionalUltimateDef preset);
            BossUltimateBeatDef firstBeat = (preset != null && preset.Beats != null && preset.Beats.Count > 0)
                ? preset.Beats[0]
                : null;

            PositionalUltimatePattern pattern = ResolveUltPattern(skill, preset);
            string paletteKey = !string.IsNullOrWhiteSpace(skill.PrimaryHex)
                ? skill.PrimaryHex
                : boss.PrimaryHexSafe();

            float outerRadius = firstBeat != null && firstBeat.OuterRadius > 1.5f
                ? firstBeat.OuterRadius
                : (preset != null && preset.ArenaRadiusMeters > 1.5f
                    ? preset.ArenaRadiusMeters
                    : Mathf.Clamp(boss.CastRadius, 12f, 38f));

            string resolvedPatternKey = preset != null
                ? preset.Pattern.ToString()
                : (!string.IsNullOrWhiteSpace(skill.UltPatternKey) ? skill.UltPatternKey.Trim() : pattern.ToString());

            boss.ActivePosUltPattern = pattern;
            boss.ActivePosUltPatternKey = resolvedPatternKey;

            if (pattern == PositionalUltimatePattern.MultiBeatSequence)
            {
                if (firstBeat != null && firstBeat.Pattern != PositionalUltimatePattern.MultiBeatSequence)
                {
                    if (TriggerSinglePositionalPatternVfx(
                        vfx,
                        boss,
                        skill,
                        firstBeat.Pattern,
                        firstBeat,
                        outerRadius,
                        castDur,
                        paletteKey))
                    {
                        return true;
                    }

                    ResetPositionalUltimateState(boss);
                    return false;
                }

                float safeOuter = Mathf.Clamp(outerRadius, 2.0f, 180f);
                float innerSafe = safeOuter * 0.34f;
                if (firstBeat != null && firstBeat.SafePockets != null && firstBeat.SafePockets.Count > 0
                    && firstBeat.SafePockets[0].Radius > 0.5f)
                {
                    innerSafe = firstBeat.SafePockets[0].Radius;
                }
                innerSafe = Mathf.Clamp(innerSafe, safeOuter * 0.06f, safeOuter * 0.88f);
                int rayCount = Mathf.Clamp(firstBeat != null && firstBeat.RayCount >= 2 ? firstBeat.RayCount : 6, 2, 16);
                float rayWidth = 0.032f;
                float spin = firstBeat != null ? firstBeat.SpinRadPerSec : 0.45f;

                boss.ActivePosUltBeatPattern = PositionalUltimatePattern.MultiBeatSequence;
                boss.ActivePosUltOrigin = boss.CastOriginPos;
                boss.ActivePosUltYawRad = Mathf.Atan2(boss.CastForward.x, boss.CastForward.z);
                boss.ActivePosUltArenaRadius = safeOuter;
                boss.ActivePosUltSafePocketRadius = innerSafe;
                boss.ActivePosUltRayCount = rayCount;
                boss.ActivePosUltRayHalfWidthRad = rayWidth;
                boss.ActivePosUltStartPhaseRad = 0f;
                boss.ActivePosUltSpinRadPerSec = spin;

                vfx.TriggerSafePocketTelegraph(boss.Root, boss.CastOriginPos, safeOuter, innerSafe, castDur, paletteKey);
                vfx.TriggerClockRays360Telegraph(boss.Root, boss.CastOriginPos, safeOuter, rayCount, rayWidth, 0f, spin, castDur, paletteKey);
                return true;
            }

            if (TriggerSinglePositionalPatternVfx(
                vfx,
                boss,
                skill,
                pattern,
                firstBeat,
                outerRadius,
                castDur,
                paletteKey))
            {
                return true;
            }

            ResetPositionalUltimateState(boss);
            return false;
        }

        private static bool TriggerSinglePositionalPatternVfx(
            BossPositionalUltimateVfxController vfx,
            BossRuntime boss,
            DriveBossSkillDef skill,
            PositionalUltimatePattern beatPattern,
            BossUltimateBeatDef beat,
            float outerRadius,
            float castDur,
            string paletteKey)
        {
            boss.ActivePosUltBeatPattern = beatPattern;
            boss.ActivePosUltYawRad = Mathf.Atan2(boss.CastForward.x, boss.CastForward.z);

            switch (beatPattern)
            {
                case PositionalUltimatePattern.SafePocketCircles:
                {
                    float safeOuter = Mathf.Clamp(outerRadius, 1.5f, 180f);
                    float innerSafe = safeOuter * 0.36f;
                    if (beat != null && beat.SafePockets != null && beat.SafePockets.Count > 0
                        && beat.SafePockets[0].Radius > 0.5f)
                    {
                        innerSafe = beat.SafePockets[0].Radius;
                    }
                    innerSafe = Mathf.Clamp(innerSafe, safeOuter * 0.06f, safeOuter * 0.88f);
                    Vector3 center = skill.DeliveryKind == DriveBossDeliveryKind.MeteorDrop
                        ? boss.CastTargetPos
                        : boss.CastOriginPos;

                    boss.ActivePosUltOrigin = center;
                    boss.ActivePosUltArenaRadius = safeOuter;
                    boss.ActivePosUltSafePocketRadius = innerSafe;

                    vfx.TriggerSafePocketTelegraph(boss.Root, center, safeOuter, innerSafe, castDur, paletteKey);
                    return true;
                }
                case PositionalUltimatePattern.SweepingStraightLines:
                {
                    float length = Mathf.Clamp(boss.CastLength > 4f ? boss.CastLength : outerRadius, 12f, 44f);
                    float width = beat != null && beat.LineWidth > 0.5f
                        ? Mathf.Clamp(beat.LineWidth, 1.5f, 12f)
                        : Mathf.Clamp(boss.CastRadius * 2f, 2.8f, 9f);

                    boss.ActivePosUltOrigin = boss.CastOriginPos;
                    boss.ActivePosUltArenaRadius = length;
                    boss.ActivePosUltLineLength = length;
                    boss.ActivePosUltLineWidth = width;

                    vfx.TriggerSweepingLineTelegraph(boss.Root, boss.CastOriginPos, boss.CastForward, length, width, castDur, paletteKey);
                    return true;
                }
                case PositionalUltimatePattern.ClockRays360:
                {
                    float safeOuter = Mathf.Clamp(outerRadius, 2.0f, 180f);
                    int rayCount = Mathf.Clamp(beat != null && beat.RayCount >= 2 ? beat.RayCount : 8, 2, 16);
                    float rayWidth = beat != null && beat.RayHalfWidthRad > 0.008f
                        ? Mathf.Clamp(beat.RayHalfWidthRad, 0.008f, 0.10f)
                        : 0.036f;
                    float spin = beat != null ? beat.SpinRadPerSec : 0.55f;

                    boss.ActivePosUltOrigin = boss.CastOriginPos;
                    boss.ActivePosUltArenaRadius = safeOuter;
                    boss.ActivePosUltRayCount = rayCount;
                    boss.ActivePosUltRayHalfWidthRad = rayWidth;
                    boss.ActivePosUltStartPhaseRad = 0f;
                    boss.ActivePosUltSpinRadPerSec = spin;

                    vfx.TriggerClockRays360Telegraph(boss.Root, boss.CastOriginPos, safeOuter, rayCount, rayWidth, 0f, spin, castDur, paletteKey);
                    return true;
                }
                case PositionalUltimatePattern.ExpandingShockRings:
                {
                    float safeOuter = Mathf.Clamp(outerRadius, 2.0f, 200f);
                    float innerR = beat != null && beat.InnerRadius > 0.25f
                        ? Mathf.Min(beat.InnerRadius, safeOuter * 0.70f)
                        : 1.8f;
                    innerR = Mathf.Clamp(innerR, 0.2f, safeOuter * 0.85f);

                    boss.ActivePosUltOrigin = boss.CastOriginPos;
                    boss.ActivePosUltArenaRadius = safeOuter;
                    boss.ActivePosUltInnerRadius = innerR;

                    vfx.TriggerExpandingShockRingTelegraph(boss.Root, boss.CastOriginPos, innerR, safeOuter, castDur, paletteKey);
                    return true;
                }
                default:
                    return false;
            }
        }

        private static PositionalUltimatePattern ResolveUltPattern(
            DriveBossSkillDef skill,
            BossPositionalUltimateDef preset)
        {
            if (preset != null)
                return preset.Pattern;

            string key = skill != null ? (skill.UltPatternKey ?? string.Empty) : string.Empty;
            if (!string.IsNullOrWhiteSpace(key))
            {
                if (key.IndexOf("MultiBeat", StringComparison.OrdinalIgnoreCase) >= 0)
                    return PositionalUltimatePattern.MultiBeatSequence;
                if (key.IndexOf("SafePocket", StringComparison.OrdinalIgnoreCase) >= 0)
                    return PositionalUltimatePattern.SafePocketCircles;
                if (key.IndexOf("Sweep", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("Line", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return PositionalUltimatePattern.SweepingStraightLines;
                }
                if (key.IndexOf("Clock", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("Ray", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return PositionalUltimatePattern.ClockRays360;
                }
                if (key.IndexOf("Ring", StringComparison.OrdinalIgnoreCase) >= 0
                    || key.IndexOf("Shock", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return PositionalUltimatePattern.ExpandingShockRings;
                }
            }

            if (skill != null)
            {
                if (skill.DeliveryKind == DriveBossDeliveryKind.LineBeam)
                    return PositionalUltimatePattern.SweepingStraightLines;
                if (skill.DeliveryKind == DriveBossDeliveryKind.MeteorDrop)
                    return PositionalUltimatePattern.SafePocketCircles;
                if (skill.DeliveryKind == DriveBossDeliveryKind.SlamRing
                    || skill.DeliveryKind == DriveBossDeliveryKind.RadialNova)
                {
                    return PositionalUltimatePattern.ExpandingShockRings;
                }
            }

            return PositionalUltimatePattern.ClockRays360;
        }

        private void SpawnGroundTelegraph(BossRuntime boss, DriveBossSkillDef skill, Color tint)
        {
            DestroyGroundTelegraph(boss);

            var go = new GameObject($"DB_Telegraph_{boss.BossId}_{skill.SlotIndex}");
            go.transform.SetParent(_vfxRoot, worldPositionStays: false);

            Mesh chosenMesh;
            Vector3 spawnPos;
            Vector3 scale;
            Quaternion rot;

            switch (skill.DeliveryKind)
            {
                case DriveBossDeliveryKind.FrontalCone:
                    chosenMesh = _coneMesh;
                    spawnPos = boss.CastOriginPos + Vector3.up * 0.08f;
                    rot = Quaternion.LookRotation(boss.CastForward, Vector3.up);
                    scale = new Vector3(boss.CastRadius, 1f, boss.CastRadius);
                    break;
                case DriveBossDeliveryKind.LineBeam:
                    chosenMesh = _beamMesh;
                    spawnPos = boss.CastOriginPos + Vector3.up * 0.08f;
                    rot = Quaternion.LookRotation(boss.CastForward, Vector3.up);
                    scale = new Vector3(boss.CastRadius * 2f, 1f, boss.CastLength);
                    break;
                default:
                    chosenMesh = _ringMesh;
                    spawnPos = boss.CastTargetPos + Vector3.up * 0.08f;
                    rot = Quaternion.identity;
                    scale = new Vector3(boss.CastRadius * 2f, 1f, boss.CastRadius * 2f);
                    break;
            }

            go.transform.position = spawnPos;
            go.transform.rotation = rot;
            go.transform.localScale = scale;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = chosenMesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.sharedMaterial = skill.DeliveryKind == DriveBossDeliveryKind.SlamRing
                || skill.DeliveryKind == DriveBossDeliveryKind.RadialNova
                || skill.DeliveryKind == DriveBossDeliveryKind.MeteorDrop
                || skill.DeliveryKind == DriveBossDeliveryKind.GapCloseStrike
                ? _ringAdditiveMat
                : _telegraphFillMat;

            boss.TelegraphGo = go;
            boss.TelegraphRenderer = mr;
            UpdateGroundTelegraphVisual(boss, 0f);
        }

        private void UpdateGroundTelegraphVisual(BossRuntime boss, float progress01)
        {
            if (boss.TelegraphRenderer == null || boss.TelegraphGo == null)
                return;

            float pulse = 0.85f + 0.15f * Mathf.Sin(progress01 * Mathf.PI * 6f);
            float alpha = Mathf.Lerp(0.28f, 0.78f, progress01) * pulse;
            Color c = new Color(boss.TelegraphColor.r, boss.TelegraphColor.g, boss.TelegraphColor.b, alpha);

            _mpb.Clear();
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(ColorId, c);
            boss.TelegraphRenderer.SetPropertyBlock(_mpb);
        }

        private static void DestroyGroundTelegraph(BossRuntime boss)
        {
            if (boss == null) return;
            if (boss.TelegraphGo != null)
            {
                DestroySafe(boss.TelegraphGo);
                boss.TelegraphGo = null;
            }
            boss.TelegraphRenderer = null;
        }

        private void PrewarmEmergencePool()
        {
            for (int i = 0; i < MaxEmergencePoolSize; i++)
            {
                var root = new GameObject($"DB_EmergenceSlot_{i}");
                root.transform.SetParent(_vfxRoot, worldPositionStays: false);
                root.SetActive(false);

                MeshRenderer outer = CreateVfxNode(root.transform, "OuterRing", _ringMesh, _ringAdditiveMat);
                MeshRenderer inner = CreateVfxNode(root.transform, "InnerRing", _discMesh, _glowAdditiveMat);
                MeshRenderer pillar = CreateVfxNode(root.transform, "Pillar", _pillarMesh, _glowAdditiveMat);

                _emergencePool.Add(new EmergenceVfxSlot
                {
                    Root = root,
                    OuterRing = outer,
                    InnerRing = inner,
                    Pillar = pillar,
                    Active = false
                });
            }
        }

        private void PlayEmergenceVfx(Vector3 worldPos, float radius, Color primary, Color secondary)
        {
            if (_emergencePool.Count == 0 || _ringAdditiveMat == null)
                return;

            EmergenceVfxSlot slot = null;
            float oldest = -1f;
            for (int i = 0; i < _emergencePool.Count; i++)
            {
                EmergenceVfxSlot candidate = _emergencePool[i];
                if (!candidate.Active)
                {
                    slot = candidate;
                    break;
                }
                if (candidate.Elapsed > oldest)
                {
                    oldest = candidate.Elapsed;
                    slot = candidate;
                }
            }

            if (slot == null || slot.Root == null)
                return;

            slot.Active = true;
            slot.Elapsed = 0f;
            slot.Duration = EmergenceVfxDurationSec;
            slot.TargetRadius = Mathf.Max(2.0f, radius);
            slot.Primary = primary;
            slot.Secondary = secondary;
            slot.Root.transform.position = worldPos + Vector3.up * 0.12f;
            slot.Root.SetActive(true);
            ApplyEmergenceSlotFrame(slot, 0f);
        }

        private void TickEmergenceVfxPool(float dt)
        {
            for (int i = 0; i < _emergencePool.Count; i++)
            {
                EmergenceVfxSlot slot = _emergencePool[i];
                if (slot == null || !slot.Active || slot.Root == null)
                    continue;

                slot.Elapsed += dt;
                if (slot.Elapsed >= slot.Duration)
                {
                    slot.Active = false;
                    slot.Root.SetActive(false);
                    continue;
                }

                float t = Mathf.Clamp01(slot.Elapsed / slot.Duration);
                ApplyEmergenceSlotFrame(slot, t);
            }
        }

        private void ApplyEmergenceSlotFrame(EmergenceVfxSlot slot, float t)
        {
            float easeOut = 1f - (1f - t) * (1f - t);
            float fade = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);

            if (slot.OuterRing != null)
            {
                float s = Mathf.Lerp(0.45f, slot.TargetRadius * 2.2f, easeOut);
                slot.OuterRing.transform.localScale = new Vector3(s, 1f, s);
                slot.OuterRing.transform.localRotation = Quaternion.Euler(0f, t * 140f, 0f);
                ApplyRendererTint(slot.OuterRing, new Color(slot.Primary.r, slot.Primary.g, slot.Primary.b, fade * 0.90f));
            }

            if (slot.InnerRing != null)
            {
                float s = Mathf.Lerp(0.25f, slot.TargetRadius * 1.45f, easeOut);
                slot.InnerRing.transform.localScale = new Vector3(s, 1f, s);
                ApplyRendererTint(slot.InnerRing, new Color(slot.Secondary.r, slot.Secondary.g, slot.Secondary.b, fade * 0.55f));
            }

            if (slot.Pillar != null)
            {
                float pRadius = Mathf.Lerp(slot.TargetRadius * 0.65f, 0.25f, easeOut);
                float pHeight = Mathf.Lerp(0.8f, 6.2f, Mathf.Clamp01(t * 1.4f));
                slot.Pillar.transform.localPosition = new Vector3(0f, pHeight * 0.5f, 0f);
                slot.Pillar.transform.localScale = new Vector3(pRadius, pHeight, pRadius);
                ApplyRendererTint(slot.Pillar, new Color(slot.Primary.r, slot.Primary.g, slot.Primary.b, (1f - t) * 0.42f));
            }
        }

        private void ApplyRendererTint(MeshRenderer mr, Color c)
        {
            if (mr == null) return;
            _mpb.Clear();
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(ColorId, c);
            mr.SetPropertyBlock(_mpb);
        }

        private static MeshRenderer CreateVfxNode(Transform parent, string name, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, worldPositionStays: false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (mat != null)
                mr.sharedMaterial = mat;
            return mr;
        }

        private void TriggerAnnouncement(
            BossRuntime boss,
            string titleBr,
            string titleEn,
            string primaryHex,
            string secondaryHex,
            float durationSec,
            bool isUltStyle)
        {
            _announcementBossId = boss != null ? boss.BossId : string.Empty;
            _announcementTitleBr = titleBr ?? string.Empty;
            _announcementTitleEn = titleEn ?? string.Empty;
            _announcementPrimaryHex = !string.IsNullOrEmpty(primaryHex) ? primaryHex : "#F5B841";
            _announcementSecondaryHex = !string.IsNullOrEmpty(secondaryHex) ? secondaryHex : "#FFFFFF";
            _announcementDuration = Mathf.Max(0.5f, durationSec);
            _announcementRemaining = _announcementDuration;
            _announcementIsUltStyle = isUltStyle;
        }

        private void TickAnnouncementTimer(float unscaledDt)
        {
            if (_announcementRemaining <= 0f) return;
            _announcementRemaining = Mathf.Max(0f, _announcementRemaining - unscaledDt);
            if (_announcementRemaining <= 0f)
            {
                _announcementBossId = string.Empty;
                _announcementTitleBr = string.Empty;
                _announcementTitleEn = string.Empty;
            }
        }

        private void AddOrRefreshDebuff(StatusEffectType effect, float durationSec, string accentHex)
        {
            for (int i = 0; i < _activeDebuffs.Count; i++)
            {
                if (_activeDebuffs[i].Effect == effect)
                {
                    _activeDebuffs[i].RemainingSec = Mathf.Max(_activeDebuffs[i].RemainingSec, durationSec);
                    if (!string.IsNullOrEmpty(accentHex))
                        _activeDebuffs[i].AccentHex = accentHex;
                    return;
                }
            }

            if (_activeDebuffs.Count >= MaxDebuffPills)
                _activeDebuffs.RemoveAt(0);

            _activeDebuffs.Add(new ActiveDebuffEntry
            {
                Effect = effect,
                LabelBr = FormatStatusLabel(effect, english: false),
                LabelEn = FormatStatusLabel(effect, english: true),
                RemainingSec = durationSec,
                AccentHex = !string.IsNullOrEmpty(accentHex) ? accentHex : "#FF6A3D"
            });
        }

        private void TickActiveDebuffs(float dt)
        {
            for (int i = _activeDebuffs.Count - 1; i >= 0; i--)
            {
                _activeDebuffs[i].RemainingSec -= dt;
                if (_activeDebuffs[i].RemainingSec <= 0f)
                    _activeDebuffs.RemoveAt(i);
            }
        }

        private void PushOverlayState(float unscaledDt, bool isPt, bool hasHero, Vector3 heroPos)
        {
            BossRuntime cardBoss = SelectCardBoss(hasHero, heroPos);
            DriveBossCardState cardState = default;

            if (cardBoss != null && cardBoss.Def != null)
            {
                SyncSkillSlotStates(cardBoss);
                cardState = new DriveBossCardState
                {
                    BossId = cardBoss.BossId,
                    DisplayName = cardBoss.Def.GetName(!isPt),
                    PhaseLabel = cardBoss.Def.PhaseLabel,
                    Level = cardBoss.Def.Level,
                    CurrentHp = cardBoss.CurrentHp,
                    MaxHp = cardBoss.MaxHp,
                    GhostHp01 = cardBoss.GhostHp01,
                    WardPct01 = cardBoss.MaxHp > 0.01f ? Mathf.Clamp01(cardBoss.WardHp / cardBoss.MaxHp) : 0f,
                    PhaseNumber = cardBoss.PhaseNumber,
                    IsEnraged = cardBoss.IsEnraged,
                    IsDying = cardBoss.IsDying,
                    IsRespawning = cardBoss.IsRespawning,
                    RespawnRemainingSec = cardBoss.IsRespawning ? Mathf.Max(0f, cardBoss.RespawnTimer) : 0f,
                    SkillStates = cardBoss.SkillSlotStates
                };
            }

            DriveBossTelegraphState telegraphState = BuildTelegraphState(isPt);

            _debuffSnapshot.Clear();
            for (int i = 0; i < _activeDebuffs.Count; i++)
            {
                ActiveDebuffEntry d = _activeDebuffs[i];
                _debuffSnapshot.Add(new DriveBossDebuffState
                {
                    Label = isPt ? d.LabelBr : d.LabelEn,
                    RemainingSec = Mathf.Max(0f, d.RemainingSec),
                    AccentHex = d.AccentHex,
                    IconPath = string.Empty
                });
            }

            _uiOverlay.UpdateFrame(unscaledDt, isPt, in cardState, in telegraphState, _debuffSnapshot);
        }

        private DriveBossTelegraphState BuildTelegraphState(bool isPt)
        {
            int castOwnerIdx = FindActiveOffensiveTelegraphOwnerIndex();
            bool hasAnnouncement = _announcementRemaining > 0f;
            string annTitle = hasAnnouncement ? (isPt ? _announcementTitleBr : _announcementTitleEn) : string.Empty;

            if (castOwnerIdx >= 0)
            {
                BossRuntime caster = _bosses[castOwnerIdx];
                DriveBossSkillDef skill = caster.Def.Skills[caster.ActiveCastSlot];
                float progress01 = caster.CastDuration > 0.01f
                    ? Mathf.Clamp01(caster.CastElapsed / caster.CastDuration)
                    : 0f;

                string ultPatternKey = skill.UltPatternKey ?? string.Empty;
                if (caster.ActiveCastUsesPositionalVfx && !string.IsNullOrEmpty(caster.ActivePosUltPatternKey))
                {
                    ultPatternKey = caster.ActivePosUltPatternKey;
                }
                else if (skill.IsUltimate
                    && BossPositionalUltimateRules.TryGetPresetForSkill(skill.SkillId, out BossPositionalUltimateDef hudPreset))
                {
                    ultPatternKey = hudPreset.Pattern.ToString();
                }

                return new DriveBossTelegraphState
                {
                    Active = true,
                    BossId = caster.BossId,
                    SkillSlotIndex = caster.ActiveCastSlot,
                    SkillName = skill.GetName(!isPt),
                    SourceTitle = caster.Def.GetName(!isPt),
                    CounterplayHint = skill.GetCounterplayHint(!isPt),
                    Progress01 = progress01,
                    RemainingSec = Mathf.Max(0f, caster.CastDuration - caster.CastElapsed),
                    IsUltimate = skill.IsUltimate,
                    DeliveryKind = skill.DeliveryKind,
                    PrimaryHex = skill.PrimaryHex,
                    SecondaryHex = skill.SecondaryHex,
                    AnnouncementTitle = annTitle,
                    IsPhaseAnnouncement = false,
                    UltPatternKey = ultPatternKey
                };
            }

            if (hasAnnouncement)
            {
                return new DriveBossTelegraphState
                {
                    Active = true,
                    BossId = _announcementBossId,
                    SkillSlotIndex = -1,
                    SkillName = string.Empty,
                    SourceTitle = string.Empty,
                    CounterplayHint = string.Empty,
                    Progress01 = _announcementDuration > 0.01f
                        ? Mathf.Clamp01(1f - _announcementRemaining / _announcementDuration)
                        : 1f,
                    RemainingSec = Mathf.Max(0f, _announcementRemaining),
                    IsUltimate = _announcementIsUltStyle,
                    DeliveryKind = DriveBossDeliveryKind.RadialNova,
                    PrimaryHex = _announcementPrimaryHex,
                    SecondaryHex = _announcementSecondaryHex,
                    AnnouncementTitle = annTitle,
                    IsPhaseAnnouncement = true,
                    UltPatternKey = string.Empty
                };
            }

            return default;
        }

        private BossRuntime SelectCardBoss(bool hasHero, Vector3 heroPos)
        {
            int castIdx = FindActiveOffensiveTelegraphOwnerIndex();
            if (castIdx >= 0)
                return _bosses[castIdx];

            BossRuntime nearestCombat = null;
            float nearestCombatDist = float.MaxValue;
            BossRuntime dyingBoss = null;
            BossRuntime announcedBoss = null;
            BossRuntime nearestVisibleAlive = null;
            float nearestAliveDist = float.MaxValue;
            BossRuntime nearestRespawning = null;
            float nearestRespawnDist = float.MaxValue;

            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime b = _bosses[i];
                if (b == null || b.Def == null) continue;

                float dist = hasHero && b.Root != null
                    ? HorizontalDistance(b.Root.position, heroPos)
                    : (hasHero ? HorizontalDistance(b.AnchorPos, heroPos) : 0f);

                if (b.Alive && b.InCombat && dist < nearestCombatDist)
                {
                    nearestCombatDist = dist;
                    nearestCombat = b;
                }

                if (b.IsDying && dyingBoss == null)
                    dyingBoss = b;

                if (_announcementRemaining > 0f
                    && string.Equals(b.BossId, _announcementBossId, StringComparison.OrdinalIgnoreCase))
                {
                    announcedBoss = b;
                }

                if (b.Alive)
                {
                    float visibleMax = Mathf.Max(CardIdleVisibleMinMeters, b.Def.AggroRangeMeters * CardIdleVisibleMargin);
                    if ((!hasHero || dist <= visibleMax) && dist < nearestAliveDist)
                    {
                        nearestAliveDist = dist;
                        nearestVisibleAlive = b;
                    }
                }
                else if (b.IsRespawning && (!hasHero || dist <= CardRespawnVisibleMeters) && dist < nearestRespawnDist)
                {
                    nearestRespawnDist = dist;
                    nearestRespawning = b;
                }
            }

            if (nearestCombat != null) return nearestCombat;
            if (dyingBoss != null) return dyingBoss;
            if (announcedBoss != null) return announcedBoss;
            if (nearestVisibleAlive != null) return nearestVisibleAlive;
            return nearestRespawning;
        }

        private int FindActiveOffensiveTelegraphOwnerIndex()
        {
            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime b = _bosses[i];
                if (b == null || !b.Alive || b.ActiveCastSlot < 0 || b.Def == null || b.Def.Skills == null)
                    continue;
                if (b.ActiveCastSlot >= b.Def.Skills.Count)
                    continue;

                DriveBossSkillDef sk = b.Def.Skills[b.ActiveCastSlot];
                if (sk != null && sk.DeliveryKind != DriveBossDeliveryKind.WardBarrier && sk.DamageMultiplier > 0.01f)
                    return i;
            }
            return -1;
        }

        private static void InitializeSkillSlotStates(BossRuntime boss)
        {
            if (boss == null || boss.Def == null || boss.Def.Skills == null || boss.SkillSlotStates == null)
                return;

            for (int s = 0; s < boss.SkillSlotStates.Length; s++)
            {
                DriveBossSkillDef sk = s < boss.Def.Skills.Count ? boss.Def.Skills[s] : null;
                int minPhase = sk != null ? Mathf.Max(1, sk.MinPhase) : 1;
                boss.SkillSlotStates[s] = new DriveBossSkillSlotState
                {
                    SlotIndex = s,
                    CooldownRemaining = 0f,
                    CooldownTotal = sk != null ? Mathf.Max(0.1f, sk.CooldownSec) : 1f,
                    IsCasting = false,
                    IsUnlocked = boss.PhaseNumber >= minPhase,
                    JustBecameReady = false
                };
            }
        }

        private static void SyncSkillSlotStates(BossRuntime boss)
        {
            if (boss == null || boss.Def == null || boss.SkillSlotStates == null)
                return;

            for (int s = 0; s < boss.SkillSlotStates.Length; s++)
            {
                DriveBossSkillDef sk = (boss.Def.Skills != null && s < boss.Def.Skills.Count)
                    ? boss.Def.Skills[s]
                    : null;
                int minPhase = sk != null ? Mathf.Max(1, sk.MinPhase) : 1;
                float cdRem = (boss.SkillCooldowns != null && s < boss.SkillCooldowns.Length)
                    ? Mathf.Max(0f, boss.SkillCooldowns[s])
                    : 0f;
                bool justReady = boss.SkillJustReady != null && s < boss.SkillJustReady.Length && boss.SkillJustReady[s];
                boss.SkillSlotStates[s] = new DriveBossSkillSlotState
                {
                    SlotIndex = s,
                    CooldownRemaining = cdRem,
                    CooldownTotal = sk != null ? Mathf.Max(0.1f, sk.CooldownSec) : 1f,
                    IsCasting = boss.Alive && boss.ActiveCastSlot == s,
                    IsUnlocked = boss.PhaseNumber >= minPhase,
                    JustBecameReady = justReady
                };
            }
        }

        private static void TriggerSkillAnimation(DriveBossAnimationDriver driver, DriveBossAnimKind kind, float duration)
        {
            if (driver == null) return;
            switch (kind)
            {
                case DriveBossAnimKind.CastMagic:
                    driver.TriggerCastMagic(duration);
                    break;
                case DriveBossAnimKind.Attack:
                    driver.TriggerAttack(duration);
                    break;
                case DriveBossAnimKind.Defend:
                    driver.TriggerDefend(duration);
                    break;
                case DriveBossAnimKind.Spawn:
                    driver.TriggerSpawn();
                    break;
                default:
                    driver.TriggerSkill(duration);
                    break;
            }
        }

        private void EnsureOverlayMounted()
        {
            if (_uiOverlay == null)
                _uiOverlay = new DriveBossSkillUxOverlay();
            if (!_uiOverlay.IsMounted)
                _uiOverlay.EnsureMounted(null);
        }

        private bool MoveBossTowards(BossRuntime boss, Vector3 destination, float speed, float dt)
        {
            if (boss == null || boss.Root == null) return false;
            if (!IsFiniteVec3(destination) || !IsFiniteFloat(speed) || !IsFiniteFloat(dt) || speed <= 0f || dt <= 0f)
                return false;

            Vector3 current = boss.Root.position;
            if (!IsFiniteVec3(current)) return false;

            Vector3 delta = destination - current;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (!IsFiniteFloat(dist) || dist < 0.001f) return false;

            float step = Mathf.Min(dist, speed * dt);
            if (!IsFiniteFloat(step) || step <= 0.0001f) return false;

            Vector3 desiredDir = delta / dist;
            float bodyRadius = GetBossAvoidanceRadius(boss);
            _bossDetourSides.TryGetValue(boss.Root, out int preferredSide);

            if (_sampleFloorYForAvoidanceFn == null)
                _sampleFloorYForAvoidanceFn = SampleFloorYForAvoidance;
            if (_isWalkableForAvoidanceFn == null)
                _isWalkableForAvoidanceFn = IsWalkableForAvoidance;

            bool ok;
            Vector3 outFeet;
            Vector3 outDirXZ;
            try
            {
                _activeAvoidanceBoss = boss;
                _activeAvoidanceFromPos = current;
                _activeAvoidanceRadius = bodyRadius;
                _bossIgnoreScratch[0] = boss.Root;
                _bossIgnoreScratch[1] = GetHeroRootCached();

                ok = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                    current,
                    desiredDir,
                    step,
                    bodyRadius,
                    BossAvoidanceHeight,
                    BossMaxStepUp,
                    ref preferredSide,
                    _isWalkableForAvoidanceFn,
                    _sampleFloorYForAvoidanceFn,
                    out outFeet,
                    out outDirXZ,
                    _bossIgnoreScratch);
            }
            finally
            {
                _activeAvoidanceBoss = null;
                _activeAvoidanceFromPos = Vector3.zero;
                _activeAvoidanceRadius = 0f;
                _bossIgnoreScratch[0] = null;
                _bossIgnoreScratch[1] = null;
            }

            _bossDetourSides[boss.Root] = preferredSide;

            if (ok && IsFiniteVec3(outFeet))
            {
                float dy = outFeet.y - current.y;
                if (dy <= BossMaxStepUp + 0.05f && dy >= -(BossMaxStepUp + 0.60f))
                {
                    boss.Root.position = outFeet;
                    Vector3 faceDir = new Vector3(outDirXZ.x, 0f, outDirXZ.z);
                    if (faceDir.sqrMagnitude > 0.0004f)
                        FaceDirectionHorizontal(boss.Root, faceDir.normalized, dt * 8.0f);
                    else
                        FaceTowardsHorizontal(boss.Root, destination, dt * 8.0f);

                    float dx = outFeet.x - current.x;
                    float dz = outFeet.z - current.z;
                    return (dx * dx + dz * dz) > 1e-6f;
                }
            }

            FaceTowardsHorizontal(boss.Root, destination, dt * 6.5f);
            return false;
        }

        private static void FaceTowardsHorizontal(Transform t, Vector3 targetPos, float slerpFactor)
        {
            if (t == null) return;
            Vector3 dir = targetPos - t.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) return;
            Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
            t.rotation = Quaternion.Slerp(t.rotation, goal, Mathf.Clamp01(slerpFactor));
        }

        private static void FaceDirectionHorizontal(Transform t, Vector3 dirXZ, float slerpFactor)
        {
            if (t == null) return;
            dirXZ.y = 0f;
            if (dirXZ.sqrMagnitude < 0.0004f) return;
            Quaternion goal = Quaternion.LookRotation(dirXZ.normalized, Vector3.up);
            t.rotation = Quaternion.Slerp(t.rotation, goal, Mathf.Clamp01(slerpFactor));
        }

        private static float GetBossAvoidanceRadius(BossRuntime boss)
        {
            float r = boss != null ? boss.HitRadius : 1.1f;
            return Mathf.Clamp(r, BossAvoidanceMinRadius, BossAvoidanceMaxRadius);
        }

        private Transform GetHeroRootCached()
        {
            if (_cachedHeroRoot != null)
                return _cachedHeroRoot;

            if (Time.unscaledTime >= _nextHeroRootSearchTime)
            {
                _nextHeroRootSearchTime = Time.unscaledTime + 1.0f;
                HeroAnimationController heroAnim = FindFirstObjectByType<HeroAnimationController>();
                if (heroAnim != null)
                {
                    CharacterController cc = heroAnim.GetComponentInParent<CharacterController>();
                    _cachedHeroRoot = cc != null ? cc.transform : heroAnim.transform;
                }
            }

            return _cachedHeroRoot;
        }

        private float SampleFloorYForAvoidance(float x, float z)
        {
            if (!IsFiniteFloat(x) || !IsFiniteFloat(z))
                return float.NaN;
            if (_groundSampler == null)
                return _activeAvoidanceFromPos.y;

            Vector3 sampled = _groundSampler(new Vector3(x, _activeAvoidanceFromPos.y, z));
            return IsFiniteVec3(sampled) ? sampled.y : float.NaN;
        }

        private bool IsWalkableForAvoidance(float x, float z)
        {
            if (!IsFiniteFloat(x) || !IsFiniteFloat(z))
                return false;

            return !WouldStackOnOtherBoss(
                _activeAvoidanceBoss,
                _activeAvoidanceFromPos,
                new Vector3(x, _activeAvoidanceFromPos.y, z),
                _activeAvoidanceRadius);
        }

        private bool WouldStackOnOtherBoss(BossRuntime self, Vector3 fromPos, Vector3 candidatePos, float selfRadius)
        {
            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime other = _bosses[i];
                if (other == null || ReferenceEquals(other, self) || other.Root == null)
                    continue;
                if (!other.Alive || other.IsDying || other.IsRespawning)
                    continue;

                Vector3 otherPos = other.Root.position;
                float minSep = selfRadius + GetBossAvoidanceRadius(other);
                float candDist = HorizontalDistance(candidatePos, otherPos);
                if (candDist >= minSep)
                    continue;

                // Se ja estiver sobreposto a outro chefe, permite apenas passos que aumentem a separacao.
                float curDist = HorizontalDistance(fromPos, otherPos);
                if (curDist < minSep && candDist > curDist + 0.001f)
                    continue;

                return true;
            }
            return false;
        }

        private bool IsOverlappingAnyOtherBoss(BossRuntime self, Vector3 candidatePos, float selfRadius)
        {
            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime other = _bosses[i];
                if (other == null || ReferenceEquals(other, self) || other.Root == null)
                    continue;
                if (!other.Alive || other.IsDying || other.IsRespawning)
                    continue;

                float minSep = selfRadius + GetBossAvoidanceRadius(other);
                if (HorizontalDistance(candidatePos, other.Root.position) < minSep)
                    return true;
            }
            return false;
        }

        private Vector3 ComputeOtherBossEscapeDirXZ(BossRuntime self, Vector3 pos, float selfRadius)
        {
            Vector3 sum = Vector3.zero;
            for (int i = 0; i < _bosses.Count; i++)
            {
                BossRuntime other = _bosses[i];
                if (other == null || ReferenceEquals(other, self) || other.Root == null)
                    continue;
                if (!other.Alive || other.IsDying || other.IsRespawning)
                    continue;

                Vector3 otherPos = other.Root.position;
                float minSep = selfRadius + GetBossAvoidanceRadius(other);
                float dx = pos.x - otherPos.x;
                float dz = pos.z - otherPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq >= minSep * minSep)
                    continue;

                if (distSq > 1e-6f)
                {
                    float dist = Mathf.Sqrt(distSq);
                    float pen = minSep - dist;
                    sum += new Vector3(dx / dist, 0f, dz / dist) * Mathf.Max(0.1f, pen);
                }
                else
                {
                    float ang = (i + 1) * 1.15f;
                    sum += new Vector3(Mathf.Sin(ang), 0f, Mathf.Cos(ang));
                }
            }

            return sum.sqrMagnitude > 1e-6f ? sum.normalized : Vector3.zero;
        }

        private bool IsClearBossPosition(BossRuntime self, Vector3 candidate, float bodyRadius, Transform[] ignore)
        {
            if (!IsFiniteVec3(candidate))
                return false;
            if (CharacterCollisionSweep.IsBlockedAt(candidate, candidate.y, bodyRadius, BossAvoidanceHeight, BossMaxStepUp, ignore))
                return false;
            return !IsOverlappingAnyOtherBoss(self, candidate, bodyRadius);
        }

        private Vector3 ResolveClearBossPosition(Vector3 rawPos, BossRuntime self, float bodyRadius, Transform selfRoot)
        {
            Vector3 grounded = SampleGroundSafe(rawPos);
            if (!IsFiniteVec3(grounded))
                return rawPos;

            try
            {
                _bossSpawnIgnoreScratch[0] = selfRoot;
                if (IsClearBossPosition(self, grounded, bodyRadius, _bossSpawnIgnoreScratch))
                    return grounded;

                Vector3 cur = grounded;
                for (int step = 0; step < BossOverlapEscapeMaxIterations; step++)
                {
                    bool hasEsc = CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                        cur, cur.y, out Vector3 escDir, bodyRadius, BossAvoidanceHeight, BossMaxStepUp, _bossSpawnIgnoreScratch);
                    if (!hasEsc || !IsFiniteVec3(escDir) || escDir.sqrMagnitude <= 1e-6f)
                        escDir = ComputeOtherBossEscapeDirXZ(self, cur, bodyRadius);

                    escDir.y = 0f;
                    if (!IsFiniteVec3(escDir) || escDir.sqrMagnitude <= 1e-6f)
                        break;
                    escDir.Normalize();

                    Vector3 next = SampleGroundSafe(cur + escDir * BossOverlapEscapeStepMeters);
                    if (!IsFiniteVec3(next) || Mathf.Abs(next.y - grounded.y) > BossMaxPlacementFloorDelta)
                        break;
                    if (HorizontalDistance(cur, next) < 0.05f)
                        break;

                    cur = next;
                    if (IsClearBossPosition(self, cur, bodyRadius, _bossSpawnIgnoreScratch))
                        return cur;
                }

                if (TryProbeClearRing(
                        self,
                        grounded,
                        grounded.y,
                        BossClearSpawnRingStepMeters,
                        BossClearSpawnRingCount,
                        BossClearSpawnRingStepMeters,
                        BossClearSpawnAnglesPerRing,
                        baseAngleRad: 0f,
                        maxLeashRadius: -1f,
                        bodyRadius: bodyRadius,
                        ignore: _bossSpawnIgnoreScratch,
                        out Vector3 ringPos))
                {
                    return ringPos;
                }

                return grounded;
            }
            finally
            {
                _bossSpawnIgnoreScratch[0] = null;
            }
        }

        private bool TryResolveClearGapCloseLanding(
            BossRuntime boss,
            Vector3 preferredLanding,
            Vector3 heroPos,
            float maxLeashRadius,
            out Vector3 safeLanding)
        {
            safeLanding = boss != null && boss.Root != null ? boss.Root.position : preferredLanding;
            if (boss == null || boss.Root == null)
                return false;

            float bodyRadius = GetBossAvoidanceRadius(boss);
            try
            {
                _bossIgnoreScratch[0] = boss.Root;
                _bossIgnoreScratch[1] = GetHeroRootCached();

                Vector3 clampedPreferred = SampleGroundSafe(ClampToLeashRadius(preferredLanding, boss.AnchorPos, maxLeashRadius));
                if (IsFiniteVec3(clampedPreferred)
                    && IsClearBossPosition(boss, clampedPreferred, bodyRadius, _bossIgnoreScratch))
                {
                    safeLanding = clampedPreferred;
                    return true;
                }

                if (IsFiniteVec3(clampedPreferred))
                {
                    Vector3 cur = clampedPreferred;
                    for (int step = 0; step < BossOverlapEscapeMaxIterations; step++)
                    {
                        bool hasEsc = CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                            cur, cur.y, out Vector3 escDir, bodyRadius, BossAvoidanceHeight, BossMaxStepUp, _bossIgnoreScratch);
                        if (!hasEsc || !IsFiniteVec3(escDir) || escDir.sqrMagnitude <= 1e-6f)
                            escDir = ComputeOtherBossEscapeDirXZ(boss, cur, bodyRadius);

                        escDir.y = 0f;
                        if (!IsFiniteVec3(escDir) || escDir.sqrMagnitude <= 1e-6f)
                            break;
                        escDir.Normalize();

                        Vector3 nextRaw = ClampToLeashRadius(
                            cur + escDir * BossOverlapEscapeStepMeters,
                            boss.AnchorPos,
                            maxLeashRadius);
                        Vector3 next = SampleGroundSafe(nextRaw);
                        if (!IsFiniteVec3(next) || Mathf.Abs(next.y - clampedPreferred.y) > BossMaxPlacementFloorDelta)
                            break;
                        if (HorizontalDistance(cur, next) < 0.05f)
                            break;

                        cur = next;
                        if (IsClearBossPosition(boss, cur, bodyRadius, _bossIgnoreScratch))
                        {
                            safeLanding = cur;
                            return true;
                        }
                    }
                }

                if (IsFiniteVec3(heroPos))
                {
                    Vector3 baseDir = IsFiniteVec3(clampedPreferred) ? (clampedPreferred - heroPos) : (boss.Root.position - heroPos);
                    baseDir.y = 0f;
                    float baseAngle = baseDir.sqrMagnitude > 1e-4f
                        ? Mathf.Atan2(baseDir.x, baseDir.z)
                        : 0f;
                    float startRing = Mathf.Max(1.6f, bodyRadius + 0.75f);
                    if (TryProbeClearRing(
                            boss,
                            heroPos,
                            heroPos.y,
                            startRing,
                            ringCount: 3,
                            ringStep: 1.4f,
                            anglesPerRing: BossClearSpawnAnglesPerRing,
                            baseAngleRad: baseAngle,
                            maxLeashRadius: maxLeashRadius,
                            bodyRadius: bodyRadius,
                            ignore: _bossIgnoreScratch,
                            out Vector3 heroRingPos))
                    {
                        safeLanding = heroRingPos;
                        return true;
                    }
                }

                if (IsFiniteVec3(clampedPreferred)
                    && TryProbeClearRing(
                        boss,
                        clampedPreferred,
                        clampedPreferred.y,
                        startRadius: 1.2f,
                        ringCount: 2,
                        ringStep: 1.2f,
                        anglesPerRing: BossClearSpawnAnglesPerRing,
                        baseAngleRad: 0f,
                        maxLeashRadius: maxLeashRadius,
                        bodyRadius: bodyRadius,
                        ignore: _bossIgnoreScratch,
                        out Vector3 landingRingPos))
                {
                    safeLanding = landingRingPos;
                    return true;
                }

                return false;
            }
            finally
            {
                _bossIgnoreScratch[0] = null;
                _bossIgnoreScratch[1] = null;
            }
        }

        private bool TryProbeClearRing(
            BossRuntime self,
            Vector3 center,
            float referenceY,
            float startRadius,
            int ringCount,
            float ringStep,
            int anglesPerRing,
            float baseAngleRad,
            float maxLeashRadius,
            float bodyRadius,
            Transform[] ignore,
            out Vector3 clearPos)
        {
            clearPos = center;
            if (anglesPerRing <= 0 || ringCount <= 0)
                return false;

            float angleDelta = (Mathf.PI * 2f) / anglesPerRing;
            for (int ring = 0; ring < ringCount; ring++)
            {
                float r = startRadius + ring * ringStep;
                for (int k = 0; k < anglesPerRing; k++)
                {
                    int signedStep = k == 0 ? 0 : ((k & 1) == 1 ? (k + 1) / 2 : -(k / 2));
                    float ang = baseAngleRad + signedStep * angleDelta;
                    Vector3 rawCand = new Vector3(
                        center.x + Mathf.Sin(ang) * r,
                        referenceY,
                        center.z + Mathf.Cos(ang) * r);
                    if (self != null && maxLeashRadius >= 0f)
                        rawCand = ClampToLeashRadius(rawCand, self.AnchorPos, maxLeashRadius);

                    Vector3 cand = SampleGroundSafe(rawCand);
                    if (!IsFiniteVec3(cand) || Mathf.Abs(cand.y - referenceY) > BossMaxPlacementFloorDelta)
                        continue;

                    if (IsClearBossPosition(self, cand, bodyRadius, ignore))
                    {
                        clearPos = cand;
                        return true;
                    }
                }
            }

            return false;
        }

        private static bool IsFiniteFloat(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static bool IsFiniteVec3(Vector3 value)
        {
            return IsFiniteFloat(value.x) && IsFiniteFloat(value.y) && IsFiniteFloat(value.z);
        }

        private Vector3 SampleGroundSafe(Vector3 rawPos)
        {
            if (_groundSampler == null)
                return rawPos;

            Vector3 sampled = _groundSampler(rawPos);
            if (float.IsNaN(sampled.x) || float.IsNaN(sampled.y) || float.IsNaN(sampled.z)
                || float.IsInfinity(sampled.x) || float.IsInfinity(sampled.y) || float.IsInfinity(sampled.z))
            {
                return rawPos;
            }
            return sampled;
        }

        private bool TryReadHeroPosition(out Vector3 heroPos)
        {
            heroPos = Vector3.zero;
            if (_getHeroPos == null)
                return false;

            Vector3 p = _getHeroPos();
            if (float.IsNaN(p.x) || float.IsNaN(p.y) || float.IsNaN(p.z)
                || float.IsInfinity(p.x) || float.IsInfinity(p.y) || float.IsInfinity(p.z))
            {
                return false;
            }
            heroPos = p;
            return true;
        }

        private float SafeReadHeroHp01()
        {
            if (_getHeroHp01 == null)
                return 1f;
            float hp01 = _getHeroHp01();
            if (float.IsNaN(hp01) || float.IsInfinity(hp01))
                return 1f;
            return Mathf.Clamp01(hp01);
        }

        private void BuildSharedProceduralAssets()
        {
            _softRingTex = BuildSoftRingTexture();
            _softGlowTex = BuildSoftGlowTexture();
            _ownedTextures.Add(_softRingTex);
            _ownedTextures.Add(_softGlowTex);

            Shader additiveShader = FindUrpVfxShader(preferParticles: true);
            Shader fillShader = FindUrpVfxShader(preferParticles: false);

            _ringAdditiveMat = CreateUrpTransparentMaterial("DB_RingAdditive", additiveShader, _softRingTex, additive: true);
            _glowAdditiveMat = CreateUrpTransparentMaterial("DB_GlowAdditive", additiveShader, _softGlowTex, additive: true);
            _telegraphFillMat = CreateUrpTransparentMaterial("DB_TelegraphFill", fillShader, _softGlowTex, additive: true);

            _ringMesh = BuildQuadMesh("DB_Mesh_Ring");
            _discMesh = BuildQuadMesh("DB_Mesh_Disc");
            _coneMesh = BuildConeSectorMesh("DB_Mesh_Cone", ConeHalfAngleDeg);
            _beamMesh = BuildBeamStripMesh("DB_Mesh_Beam");
            _pillarMesh = BuildCylinderPillarMesh("DB_Mesh_Pillar");
        }

        private Texture2D BuildSoftRingTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "DB_Tex_SoftRing",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.80f) / 0.11f, 2f));
                    float innerFill = r < 0.78f ? Mathf.Lerp(0.08f, 0.24f, r / 0.78f) : 0f;
                    float edgeFade = r >= 0.96f ? 0f : 1f;
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt((outerRing + innerFill) * edgeFade * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private Texture2D BuildSoftGlowTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "DB_Tex_SoftGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float ny = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float nx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(nx * nx + ny * ny);
                    float alpha = r >= 1f ? 0f : Mathf.Pow(1f - r, 1.85f);
                    byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(alpha * 255f), 0, 255);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            return tex;
        }

        private Mesh BuildQuadMesh(string meshName)
        {
            var m = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, -0.5f),
                new Vector3(-0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f,  0.5f),
                new Vector3( 0.5f, 0f, -0.5f)
            };
            m.uv = new[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _ownedMeshes.Add(m);
            return m;
        }

        private Mesh BuildConeSectorMesh(string meshName, float halfAngleDeg)
        {
            const int segs = 18;
            float halfRad = halfAngleDeg * Mathf.Deg2Rad;
            var m = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            var verts = new Vector3[segs + 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 3];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float ang = Mathf.Lerp(-halfRad, halfRad, t);
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                verts[i + 1] = new Vector3(sx, 0f, cz);
                uvs[i + 1] = new Vector2(0.5f + sx * 0.45f, 0.5f + cz * 0.45f);
            }

            for (int i = 0; i < segs; i++)
            {
                tris[i * 3] = 0;
                tris[i * 3 + 1] = i + 1;
                tris[i * 3 + 2] = i + 2;
            }

            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            _ownedMeshes.Add(m);
            return m;
        }

        private Mesh BuildBeamStripMesh(string meshName)
        {
            var m = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            m.vertices = new[]
            {
                new Vector3(-0.5f, 0f, 0f),
                new Vector3(-0.5f, 0f, 1f),
                new Vector3( 0.5f, 0f, 1f),
                new Vector3( 0.5f, 0f, 0f)
            };
            m.uv = new[]
            {
                new Vector2(0.15f, 0.5f),
                new Vector2(0.15f, 0.5f),
                new Vector2(0.85f, 0.5f),
                new Vector2(0.85f, 0.5f)
            };
            m.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            m.RecalculateNormals();
            m.RecalculateBounds();
            _ownedMeshes.Add(m);
            return m;
        }

        private Mesh BuildCylinderPillarMesh(string meshName)
        {
            const int sides = 12;
            var m = new Mesh { name = meshName, hideFlags = HideFlags.DontSave };
            var verts = new Vector3[(sides + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[sides * 6];

            for (int i = 0; i <= sides; i++)
            {
                float u = i / (float)sides;
                float a = u * Mathf.PI * 2f;
                float x = Mathf.Cos(a) * 0.5f;
                float z = Mathf.Sin(a) * 0.5f;
                verts[i * 2] = new Vector3(x, -0.5f, z);
                verts[i * 2 + 1] = new Vector3(x, 0.5f, z);
                uvs[i * 2] = new Vector2(u, 0.5f);
                uvs[i * 2 + 1] = new Vector2(u, 0.0f);
            }

            for (int i = 0; i < sides; i++)
            {
                int b = i * 2;
                int ti = i * 6;
                tris[ti] = b;
                tris[ti + 1] = b + 1;
                tris[ti + 2] = b + 2;
                tris[ti + 3] = b + 2;
                tris[ti + 4] = b + 1;
                tris[ti + 5] = b + 3;
            }

            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            _ownedMeshes.Add(m);
            return m;
        }

        private Material CreateUrpTransparentMaterial(string matName, Shader shader, Texture2D tex, bool additive)
        {
            if (shader == null) return null;

            var m = new Material(shader)
            {
                name = matName,
                hideFlags = HideFlags.DontSave
            };

            if (tex != null)
            {
                if (m.HasProperty(BaseMapId)) m.SetTexture(BaseMapId, tex);
                if (m.HasProperty(MainTexId)) m.SetTexture(MainTexId, tex);
            }

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, Color.white);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, Color.white);
            if (m.HasProperty(SurfaceId)) m.SetFloat(SurfaceId, 1f);
            if (m.HasProperty(BlendId)) m.SetFloat(BlendId, additive ? 2f : 0f);
            if (m.HasProperty(AlphaClipId)) m.SetFloat(AlphaClipId, 0f);
            if (m.HasProperty(ZWriteId)) m.SetFloat(ZWriteId, 0f);
            if (m.HasProperty(CullId)) m.SetInt(CullId, (int)CullMode.Off);
            if (m.HasProperty(SrcBlendId)) m.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            if (m.HasProperty(DstBlendId))
                m.SetInt(DstBlendId, (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
            if (m.HasProperty(SrcBlendAlphaId)) m.SetInt(SrcBlendAlphaId, (int)BlendMode.One);
            if (m.HasProperty(DstBlendAlphaId))
                m.SetInt(DstBlendAlphaId, (int)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));

            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_BLENDMODE_MULTIPLY");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("SHADOWCASTER", false);
            m.renderQueue = (int)RenderQueue.Transparent + 12;

            _ownedMaterials.Add(m);
            return m;
        }

        private static Shader FindUrpVfxShader(bool preferParticles)
        {
            Shader s = Shader.Find(preferParticles
                ? "Universal Render Pipeline/Particles/Unlit"
                : "Universal Render Pipeline/Unlit");
            if (s != null) return s;

            s = Shader.Find(preferParticles
                ? "Universal Render Pipeline/Unlit"
                : "Universal Render Pipeline/Particles/Unlit");
            if (s != null) return s;

            s = Shader.Find("Universal Render Pipeline/Lit");
            return s;
        }

        private static float GetAggroRange(BossRuntime boss)
        {
            float raw = boss != null && boss.Def != null ? boss.Def.AggroRangeMeters : 22f;
            return Mathf.Max(6f, raw);
        }

        private static float GetLeashRange(BossRuntime boss, float aggroRange)
        {
            float raw = boss != null && boss.Def != null ? boss.Def.LeashRangeMeters : aggroRange + 24f;
            return Mathf.Max(aggroRange + 8f, raw);
        }

        private static float ComputeSkillTriggerReach(DriveBossSkillDef skill)
        {
            if (skill == null)
                return 0f;

            switch (skill.DeliveryKind)
            {
                case DriveBossDeliveryKind.MeteorDrop:
                case DriveBossDeliveryKind.GapCloseStrike:
                case DriveBossDeliveryKind.WardBarrier:
                    return skill.RangeMeters > 0f ? skill.RangeMeters : 24.0f;
                case DriveBossDeliveryKind.FrontalCone:
                    return Mathf.Clamp(skill.RangeMeters, 5.0f, MaxConeRadiusMeters);
                case DriveBossDeliveryKind.LineBeam:
                    return Mathf.Clamp(skill.RangeMeters, 7.0f, MaxBeamLengthMeters);
                default:
                    return Mathf.Clamp(skill.RangeMeters, 3.2f, MaxAoeRadiusMeters);
            }
        }

        private static Vector3 ClampToLeashRadius(Vector3 candidate, Vector3 anchor, float maxRadius)
        {
            if (maxRadius <= 0f)
                return anchor;

            Vector3 offset = candidate - anchor;
            offset.y = 0f;
            float distSq = offset.sqrMagnitude;
            float maxSq = maxRadius * maxRadius;
            if (distSq <= maxSq || distSq < 0.0001f)
                return candidate;

            Vector3 clampedOffset = offset * (maxRadius / Mathf.Sqrt(distSq));
            return new Vector3(anchor.x + clampedOffset.x, candidate.y, anchor.z + clampedOffset.z);
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorUtility.TryParseHtmlString(hex.Trim(), out Color parsed))
                return parsed;
            return fallback;
        }

        private static bool IsBeneficialStatus(StatusEffectType effect)
        {
            return effect == StatusEffectType.Protect
                || effect == StatusEffectType.Shell
                || effect == StatusEffectType.Regen
                || effect == StatusEffectType.Reflect
                || effect == StatusEffectType.Haste
                || effect == StatusEffectType.Reraise
                || effect == StatusEffectType.Float
                || effect == StatusEffectType.Invisible
                || effect == StatusEffectType.Faith
                || effect == StatusEffectType.Shield;
        }

        private static string FormatStatusLabel(StatusEffectType effect, bool english)
        {
            switch (effect)
            {
                case StatusEffectType.Burn: return english ? "Burn" : "Queimadura";
                case StatusEffectType.Poison: return english ? "Poison" : "Veneno";
                case StatusEffectType.Slow: return english ? "Slow" : "Lentidão";
                case StatusEffectType.Stun: return english ? "Stun" : "Atordoamento";
                case StatusEffectType.Blind: return english ? "Blind" : "Cegueira";
                case StatusEffectType.Silence: return english ? "Silence" : "Silêncio";
                case StatusEffectType.Sleep: return english ? "Sleep" : "Sono";
                case StatusEffectType.Immobilize: return english ? "Immobilize" : "Imobilizado";
                case StatusEffectType.Disable: return english ? "Disable" : "Desativado";
                case StatusEffectType.Stop: return english ? "Stop" : "Estase";
                case StatusEffectType.Petrify: return english ? "Petrify" : "Petrificado";
                case StatusEffectType.Confuse: return english ? "Confuse" : "Confusão";
                case StatusEffectType.Berserk: return english ? "Berserk" : "Fúria";
                case StatusEffectType.Doom: return english ? "Doom" : "Sentença";
                case StatusEffectType.Atheist: return english ? "Signal Cut" : "Corte de Sinal";
                case StatusEffectType.Pressagio: return english ? "Omen" : "Presságio";
                default: return effect.ToString();
            }
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private void OnDisable()
        {
            for (int i = 0; i < _bosses.Count; i++)
            {
                CancelActiveCast(_bosses[i]);
            }

            if (_posUltVfx != null)
                _posUltVfx.CancelAll();

            if (_uiOverlay != null)
            {
                _uiOverlay.HideAll();
                _uiOverlay.SetVisible(false);
            }
        }

        private void OnDestroy()
        {
            if (_disposed) return;
            _disposed = true;
            OnBossDefeated = null;

            if (ActiveDirectors.TryGetValue(_phaseId, out DriveBossRuntimeDirector current)
                && ReferenceEquals(current, this))
            {
                ActiveDirectors.Remove(_phaseId);
            }

            if (_uiOverlay != null)
            {
                _uiOverlay.HideAll();
                _uiOverlay.SetVisible(false);
                _uiOverlay.Dispose();
                _uiOverlay = null;
            }

            for (int i = 0; i < _bosses.Count; i++)
            {
                CancelActiveCast(_bosses[i]);
            }
            _bosses.Clear();
            _bossById.Clear();
            _bossDetourSides.Clear();
            _bossIgnoreScratch[0] = null;
            _bossIgnoreScratch[1] = null;
            _bossSpawnIgnoreScratch[0] = null;
            _activeAvoidanceBoss = null;
            _cachedHeroRoot = null;
            _nextHeroRootSearchTime = 0f;
            _sampleFloorYForAvoidanceFn = null;
            _isWalkableForAvoidanceFn = null;
            _customAnchorOverrides.Clear();
            _faltandoBossIds.Clear();
            _miniBossIds.Clear();
            _loggedMissingPrefabs.Clear();

            if (_posUltVfx != null)
            {
                _posUltVfx.CancelAll();
                _posUltVfx.Dispose();
                DestroySafe(_posUltVfx.gameObject);
                _posUltVfx = null;
            }

            for (int i = 0; i < _emergencePool.Count; i++)
            {
                if (_emergencePool[i] != null && _emergencePool[i].Root != null)
                    DestroySafe(_emergencePool[i].Root);
            }
            _emergencePool.Clear();

            if (_bossesRoot != null)
            {
                DestroySafe(_bossesRoot.gameObject);
                _bossesRoot = null;
            }

            if (_vfxRoot != null)
            {
                DestroySafe(_vfxRoot.gameObject);
                _vfxRoot = null;
            }

            for (int i = 0; i < _ownedMaterials.Count; i++)
            {
                if (_ownedMaterials[i] != null)
                    DestroySafe(_ownedMaterials[i]);
            }
            _ownedMaterials.Clear();

            for (int i = 0; i < _ownedMeshes.Count; i++)
            {
                if (_ownedMeshes[i] != null)
                    DestroySafe(_ownedMeshes[i]);
            }
            _ownedMeshes.Clear();

            for (int i = 0; i < _ownedTextures.Count; i++)
            {
                if (_ownedTextures[i] != null)
                    DestroySafe(_ownedTextures[i]);
            }
            _ownedTextures.Clear();

            _activeDebuffs.Clear();
            _debuffSnapshot.Clear();
            _ringAdditiveMat = null;
            _glowAdditiveMat = null;
            _telegraphFillMat = null;
        }
    }
}
