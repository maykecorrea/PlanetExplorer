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
        private const float CardIdleVisibleMinMeters = 34.0f;
        private const float CardRespawnVisibleMeters = 28.0f;
        private const float MultiBossCircleRadiusTwo = 16.0f;
        private const float MultiBossCircleRadiusMany = 24.0f;
        private const int MaxDebuffPills = 6;
        private const int MaxEmergencePoolSize = 4;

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
        private static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");

        private static readonly Dictionary<DriveBossPhaseId, DriveBossRuntimeDirector> ActiveDirectors =
            new Dictionary<DriveBossPhaseId, DriveBossRuntimeDirector>(8);

        private sealed class BossRuntime
        {
            public DriveBossDef Def;
            public string BossId;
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

            public readonly float[] SkillCooldowns = new float[DriveBossPackCatalog.SkillsPerBoss];
            public readonly bool[] SkillJustReady = new bool[DriveBossPackCatalog.SkillsPerBoss];
            public readonly DriveBossSkillSlotState[] SkillSlotStates =
                new DriveBossSkillSlotState[DriveBossPackCatalog.SkillsPerBoss];

            public int ActiveCastSlot = -1;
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
        private readonly List<EmergenceVfxSlot> _emergencePool = new List<EmergenceVfxSlot>(MaxEmergencePoolSize);
        private readonly List<ActiveDebuffEntry> _activeDebuffs = new List<ActiveDebuffEntry>(MaxDebuffPills);
        private readonly List<DriveBossDebuffState> _debuffSnapshot = new List<DriveBossDebuffState>(MaxDebuffPills);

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
        /// Caso a fase possua 0 Drive Bosses no catálogo (ex.: SelvaVyr), não cria nada e retorna null.
        /// </summary>
        public static DriveBossRuntimeDirector EnsureForPhase(
            DriveBossPhaseId phase,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01)
        {
            IReadOnlyList<DriveBossDef> defs = DriveBossPackCatalog.GetBossesForPhase(phase);
            if (defs == null || defs.Count == 0)
                return null;

            if (ActiveDirectors.TryGetValue(phase, out DriveBossRuntimeDirector existing))
            {
                if (existing != null && existing.gameObject != null && !existing._disposed)
                {
                    existing.RebindCallbacks(anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01);
                    return existing;
                }
                ActiveDirectors.Remove(phase);
            }

            var hostGo = new GameObject($"DriveBossRuntimeDirector_{phase}");
            if (parent != null)
                hostGo.transform.SetParent(parent, worldPositionStays: false);

            var director = hostGo.AddComponent<DriveBossRuntimeDirector>();
            director.Initialize(phase, defs, anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01);
            ActiveDirectors[phase] = director;
            return director;
        }

        /// <summary>
        /// Sobrecarga por identificador textual canônico (ex.: "planet_ferrum", "CoracaoAnu").
        /// Retorna null com segurança caso o identificador não corresponda a fase com Drive Bosses.
        /// </summary>
        public static DriveBossRuntimeDirector EnsureForPhase(
            string phasePlanetId,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(phasePlanetId, out DriveBossPhaseId phase))
                return null;

            return EnsureForPhase(phase, parent, anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01);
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
            Func<float> getHeroHp01)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(mapId.ToString(), out DriveBossPhaseId phase))
                return null;

            return EnsureForPhase(phase, parent, anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01);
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

        private void RebindCallbacks(
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01)
        {
            _anchorCenter = anchorCenter;
            if (groundSampler != null) _groundSampler = groundSampler;
            if (getHeroPos != null) _getHeroPos = getHeroPos;
            if (applyHeroDamage != null) _applyHeroDamage = applyHeroDamage;
            if (getHeroHp01 != null) _getHeroHp01 = getHeroHp01;
        }

        private void Initialize(
            DriveBossPhaseId phase,
            IReadOnlyList<DriveBossDef> defs,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01)
        {
            _phaseId = phase;
            _anchorCenter = anchorCenter;
            _groundSampler = groundSampler;
            _getHeroPos = getHeroPos;
            _applyHeroDamage = applyHeroDamage;
            _getHeroHp01 = getHeroHp01;
            _mpb = new MaterialPropertyBlock();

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
            int nonFinalOrdinal = 0;
            for (int i = 0; i < count; i++)
            {
                DriveBossDef def = validDefs[i];
                int slotIndex = (reserveNorthForFinalBoss && !def.IsPhaseFinalBoss) ? nonFinalOrdinal++ : i;

                Vector3 spawnPos = ComputeAnchorPositionForIndex(def, slotIndex, count, reserveNorthForFinalBoss, anchorCenter);
                BossRuntime runtime = SpawnBossInstance(def, spawnPos);
                if (runtime != null)
                {
                    _bosses.Add(runtime);
                    _bossById[runtime.BossId] = runtime;
                }
            }

            _initialized = true;
            _disposed = false;
        }

        private Vector3 ComputeAnchorPositionForIndex(
            DriveBossDef def,
            int index,
            int totalCount,
            bool reserveNorthForFinalBoss,
            Vector3 center)
        {
            Vector3 rawPos;
            if (totalCount <= 1)
            {
                rawPos = center;
            }
            else if (totalCount == 2)
            {
                float sign = index == 0 ? -1f : 1f;
                rawPos = center + new Vector3(sign * MultiBossCircleRadiusTwo, 0f, 0f);
            }
            else
            {
                float radius = MultiBossCircleRadiusMany;
                if (reserveNorthForFinalBoss && def != null && def.IsPhaseFinalBoss)
                {
                    rawPos = center + new Vector3(0f, 0f, radius);
                }
                else
                {
                    // Quando um boss ocupa o trono norte (angulo 0), distribui os demais
                    // nos slots 1..totalCount-1 para evitar colisao em (0, 0, +radius).
                    int angularSlot = reserveNorthForFinalBoss ? (index + 1) : index;
                    float angleRad = (angularSlot / (float)totalCount) * Mathf.PI * 2f;
                    rawPos = center + new Vector3(Mathf.Sin(angleRad) * radius, 0f, Mathf.Cos(angleRad) * radius);
                }
            }

            return SampleGroundSafe(rawPos);
        }

        private BossRuntime SpawnBossInstance(DriveBossDef def, Vector3 anchorPos)
        {
            Color primary = ParseHexColor(def.PrimaryHex, new Color(0.88f, 0.62f, 0.24f));
            Color secondary = ParseHexColor(def.SecondaryHex, new Color(0.36f, 0.78f, 0.96f));
            float scaleMeters = Mathf.Clamp(def.ScaleMeters > 0.5f ? def.ScaleMeters : 3.2f, 1.2f, 20f);
            float hitRadius = Mathf.Clamp(scaleMeters * 0.42f, 0.9f, 4.0f);

            var rootGo = new GameObject($"DB_Boss_{def.BossId}");
            rootGo.transform.SetParent(_bossesRoot, worldPositionStays: false);
            rootGo.transform.position = anchorPos;
            rootGo.transform.rotation = Quaternion.identity;

            Transform visualTransform = InstantiateBossVisual(def, rootGo.transform, scaleMeters, primary, secondary);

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

            var runtime = new BossRuntime
            {
                Def = def,
                BossId = def.BossId,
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
                ActiveCastSlot = -1
            };

            InitializeSkillSlotStates(runtime);
            driver.TriggerSpawn();
            PlayEmergenceVfx(anchorPos, Mathf.Clamp(scaleMeters * 1.35f, 3.0f, 8.5f), primary, secondary);
            return runtime;
        }

        private Transform InstantiateBossVisual(
            DriveBossDef def,
            Transform parent,
            float targetHeightMeters,
            Color primary,
            Color secondary)
        {
            GameObject visualGo = null;
            if (!string.IsNullOrEmpty(def.ModelResourcePath))
            {
                GameObject prefab = Resources.Load<GameObject>(def.ModelResourcePath);
                if (prefab != null)
                {
                    visualGo = Instantiate(prefab, parent);
                    visualGo.name = $"Visual_{def.BossId}";
                    visualGo.transform.localPosition = Vector3.zero;
                    visualGo.transform.localRotation = Quaternion.identity;
                    visualGo.transform.localScale = Vector3.one;
                    NormalizeVisualScaleAndGround(visualGo.transform, targetHeightMeters);
                }
            }

            if (visualGo == null)
            {
                visualGo = CreateProceduralFallbackVisual(def, parent, targetHeightMeters, primary, secondary);
            }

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

        private GameObject CreateProceduralFallbackVisual(
            DriveBossDef def,
            Transform parent,
            float heightMeters,
            Color primary,
            Color secondary)
        {
            var visualGo = new GameObject($"VisualFallback_{def.BossId}");
            visualGo.transform.SetParent(parent, worldPositionStays: false);

            Shader litShader = FindUrpLitShader();
            var bodyMat = CreateUrpOpaqueMaterial(
                $"DB_FallbackBody_{def.BossId}",
                litShader,
                Color.Lerp(new Color(0.14f, 0.14f, 0.16f), primary, 0.35f),
                primary * 0.65f,
                metallic: 0.45f,
                smoothness: 0.52f);
            var crestMat = CreateUrpOpaqueMaterial(
                $"DB_FallbackCrest_{def.BossId}",
                litShader,
                Color.Lerp(primary, secondary, 0.5f),
                secondary * 1.45f,
                metallic: 0.68f,
                smoothness: 0.72f);

            float bodyRadius = Mathf.Max(0.45f, heightMeters * 0.24f);

            var torso = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            torso.name = "Torso";
            torso.transform.SetParent(visualGo.transform, worldPositionStays: false);
            torso.transform.localPosition = new Vector3(0f, heightMeters * 0.48f, 0f);
            torso.transform.localScale = new Vector3(bodyRadius * 2f, heightMeters * 0.42f, bodyRadius * 1.75f);
            DestroyImmediateSafe(torso.GetComponent<Collider>());
            var torsoMr = torso.GetComponent<MeshRenderer>();
            if (torsoMr != null && bodyMat != null) torsoMr.sharedMaterial = bodyMat;

            var core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            core.name = "CoreCrest";
            core.transform.SetParent(visualGo.transform, worldPositionStays: false);
            core.transform.localPosition = new Vector3(0f, heightMeters * 0.84f, 0f);
            core.transform.localScale = Vector3.one * (bodyRadius * 1.15f);
            DestroyImmediateSafe(core.GetComponent<Collider>());
            var coreMr = core.GetComponent<MeshRenderer>();
            if (coreMr != null && crestMat != null) coreMr.sharedMaterial = crestMat;

            var shoulderBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            shoulderBar.name = "Mantle";
            shoulderBar.transform.SetParent(visualGo.transform, worldPositionStays: false);
            shoulderBar.transform.localPosition = new Vector3(0f, heightMeters * 0.68f, 0f);
            shoulderBar.transform.localScale = new Vector3(bodyRadius * 3.1f, heightMeters * 0.14f, bodyRadius * 0.9f);
            DestroyImmediateSafe(shoulderBar.GetComponent<Collider>());
            var shMr = shoulderBar.GetComponent<MeshRenderer>();
            if (shMr != null && crestMat != null) shMr.sharedMaterial = crestMat;

            return visualGo;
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
                FaceTowardsHorizontal(boss.Root, heroPos, dt * 6.5f);
                if (distToHero > boss.PreferredRange)
                {
                    float speedMult = boss.IsEnraged ? 1.28f : (boss.PhaseNumber >= 3 ? 1.14f : 1.0f);
                    MoveBossTowards(boss, heroPos, boss.BaseMoveSpeed * speedMult, dt);
                    boss.AnimDriver?.SetMoving(true);
                }
                else
                {
                    boss.AnimDriver?.SetMoving(false);
                }

                // IA justa de 4 skills: apenas 1 telegrafo ofensivo ativo por vez no diretor.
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
                    boss.Root.position = SampleGroundSafe(boss.AnchorPos);
                    boss.ReturningToAnchor = false;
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
                    MoveBossTowards(boss, boss.AnchorPos, boss.BaseMoveSpeed * 1.25f, dt);
                    boss.AnimDriver?.SetMoving(true);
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
                    boss.CastTargetPos = SampleGroundSafe(dashEnd);
                    boss.CastRadius = GapCloseRadiusMeters;
                    boss.CastLength = HorizontalDistance(bossPos, dashEnd);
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

            if (isOffensiveTelegraph)
            {
                SpawnGroundTelegraph(boss, skill, pri);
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

            DestroyGroundTelegraph(boss);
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
                Vector3 clampedLanding = ClampToLeashRadius(castTargetPos, boss.AnchorPos, leashRange * 0.95f);
                castTargetPos = SampleGroundSafe(clampedLanding);
                boss.Root.position = castTargetPos;
                castOriginPos = boss.Root.position;
            }

            float scaleMeters = boss.Def != null ? boss.Def.ScaleMeters : 3.2f;
            Vector3 burstPos = skill.DeliveryKind == DriveBossDeliveryKind.LineBeam
                ? SampleGroundSafe(castOriginPos + castForward * Mathf.Min(castLength * 0.5f, MaxBeamLengthMeters * 0.5f))
                : castTargetPos;
            float burstRadius = skill.DeliveryKind == DriveBossDeliveryKind.WardBarrier
                ? Mathf.Clamp(scaleMeters * 1.3f, 3.0f, 7.5f)
                : Mathf.Clamp(castRadius * 1.05f, 3.0f, MaxAoeRadiusMeters + 1.0f);
            PlayEmergenceVfx(burstPos, burstRadius, pri, sec);

            if (skill.DamageMultiplier <= 0.01f || boss.Def == null)
                return;

            bool heroHit = IsHeroInsideDelivery(skill.DeliveryKind, heroPos, castOriginPos, castTargetPos, castForward, castRadius, castLength);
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
                boss.Root.gameObject.SetActive(false);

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
            boss.AnchorPos = groundedAnchor;
            boss.Root.position = groundedAnchor;
            boss.Root.rotation = Quaternion.identity;
            boss.Root.gameObject.SetActive(true);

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
            DestroyGroundTelegraph(boss);
            boss.ActiveCastSlot = -1;
            boss.CastElapsed = 0f;
            boss.CastDuration = 0f;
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
                    IsPhaseAnnouncement = false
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
                    IsPhaseAnnouncement = true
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
            if (boss == null || boss.Def == null || boss.Def.Skills == null)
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
            for (int s = 0; s < boss.SkillSlotStates.Length; s++)
            {
                DriveBossSkillDef sk = (boss.Def.Skills != null && s < boss.Def.Skills.Count)
                    ? boss.Def.Skills[s]
                    : null;
                int minPhase = sk != null ? Mathf.Max(1, sk.MinPhase) : 1;
                boss.SkillSlotStates[s] = new DriveBossSkillSlotState
                {
                    SlotIndex = s,
                    CooldownRemaining = Mathf.Max(0f, boss.SkillCooldowns[s]),
                    CooldownTotal = sk != null ? Mathf.Max(0.1f, sk.CooldownSec) : 1f,
                    IsCasting = boss.Alive && boss.ActiveCastSlot == s,
                    IsUnlocked = boss.PhaseNumber >= minPhase,
                    JustBecameReady = boss.SkillJustReady[s]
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

        private void MoveBossTowards(BossRuntime boss, Vector3 destination, float speed, float dt)
        {
            if (boss.Root == null) return;
            Vector3 current = boss.Root.position;
            Vector3 delta = destination - current;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.001f) return;

            float step = Mathf.Min(dist, Mathf.Max(0f, speed) * dt);
            Vector3 next = current + (delta / dist) * step;
            boss.Root.position = SampleGroundSafe(next);
            FaceTowardsHorizontal(boss.Root, destination, dt * 8.0f);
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

        private Material CreateUrpOpaqueMaterial(
            string matName,
            Shader shader,
            Color baseColor,
            Color emissionColor,
            float metallic,
            float smoothness)
        {
            if (shader == null) return null;

            var m = new Material(shader)
            {
                name = matName,
                hideFlags = HideFlags.DontSave
            };

            if (m.HasProperty(BaseColorId)) m.SetColor(BaseColorId, baseColor);
            if (m.HasProperty(ColorId)) m.SetColor(ColorId, baseColor);
            if (m.HasProperty(MetallicId)) m.SetFloat(MetallicId, metallic);
            if (m.HasProperty(SmoothnessId)) m.SetFloat(SmoothnessId, smoothness);
            if (m.HasProperty(EmissionColorId))
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor(EmissionColorId, emissionColor);
            }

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

        private static Shader FindUrpLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s != null) return s;
            return Shader.Find("Universal Render Pipeline/Unlit");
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

        private static void DestroyImmediateSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private void OnDisable()
        {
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
