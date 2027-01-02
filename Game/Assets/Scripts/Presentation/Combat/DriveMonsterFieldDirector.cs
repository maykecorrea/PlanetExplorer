using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Diretor leve de campo (Presentation, C# 9.0, Unity 6000.7) que gerencia os monstros
    /// do pacote Google Drive (<see cref="DriveMonsterPackCatalog"/>) por fase.
    /// - Limita a carga ativa (<see cref="DefaultMaxActivePerPhase"/> = 20, clamp [1, 32]) distribuida
    ///   em multi-ancoras por setor (3 a 5 ancoras: primaria + offsets cardinais/externos validados no piso).
    /// - Rotaciona suavemente todo o pool da fase nos respawns (ex.: 41 especies em MarDeNevoa, 21 em SelvaVyr).
    /// - Conecta <see cref="DriveBossAnimationDriver"/> para os 8 clipes Generic (Spawn/Idle/Walk/Attack/Defend/CastMagic/Skill/Death),
    ///   upgrade PBR URP/Lit e fallback procedural opaco sem shaders Built-In nem miniaturas de skill.
    /// - Ciclo completo: Spawn -> Idle/Walk patrulha -> Aggro/Leash estrito -> Attack/SignatureSkill telegrafado ->
    ///   Death linger (2.15 s visivel + fade + colisor off) -> RespawnSeconds -> ResetAfterRespawn().
    /// </summary>
    public sealed class DriveMonsterFieldDirector : MonoBehaviour
    {
        public const int DefaultMaxActivePerPhase = 20;

        private const int MinAllowedActiveSlots = 1;
        private const int MaxAllowedActiveSlots = 32;
        private const float RingMinRadiusMeters = 14.0f;
        private const float RingMaxRadiusMeters = 42.0f;
        private const float OuterSectorRingMinRadiusMeters = 10.0f;
        private const float OuterSectorRingMaxRadiusMeters = 28.0f;
        private const float MinSlotSpacingMeters = 6.0f;
        private const int MaxSectorAnchors = 5;
        private const float MinSectorAnchorSeparationMeters = 28.0f;
        private const float SectorAnchorEdgeMarginMeters = 6.0f;
        private const float SlotWalkableEdgeMarginMeters = 2.5f;
        private const float SectorAnchorMaxHeightDeltaMeters = 2.0f;
        private const float SlotMaxHeightDeltaMeters = 1.25f;
        private const float SectorWorldLimitMeters = 992.0f;
        private const float BossArenaKeepOutRadiusMeters = 90.0f;
        private const float NoZeroBarrierKeepOutRadiusMeters = 110.0f;
        private const float MonsterMaxStepUpMeters = 0.70f;
        private const float MonsterMaxStepFloorDeltaMeters = 2.8f;
        private const float SeparationVerticalBandMeters = 2.2f;
        private const int SpawnNudgeMaxAttempts = 6;
        private const float SpawnNudgeStepMeters = 0.55f;
        private static readonly float[] SpawnNudgeAnglesDeg = { 0f, 35f, -35f, 70f, -70f };
        private static readonly float[] SpawnNudgeRingRadii = { 1.2f, 2.4f, 3.6f };

        private static readonly Vector2[] SectorOffsetDirections =
        {
            new Vector2(0f, 1f),
            new Vector2(1f, 0f),
            new Vector2(0f, -1f),
            new Vector2(-1f, 0f),
            new Vector2(0.70710678f, 0.70710678f),
            new Vector2(0.70710678f, -0.70710678f),
            new Vector2(-0.70710678f, -0.70710678f),
            new Vector2(-0.70710678f, 0.70710678f)
        };

        private static readonly float[] SectorOffsetDistancesMeters =
        {
            180f, 130f, 92f, 64f, 44f, 34f
        };

        private const float DeathLingerSeconds = 2.15f;
        private const float DeathFadeStartFraction = 0.62f; // Fica 100% visivel por ~1.33s e esmaece nos ultimos ~0.82s
        private const float DeathMinScaleFactor = 0.06f;
        private const float DeathSinkHeightRatio = 0.34f;
        private const float SpawnLockoutSeconds = 1.05f;
        private const float HitFlashCooldownSec = 0.14f;

        private const float MaxGameplayDeltaSec = 0.10f;
        private const float FarCullDistanceMeters = 180.0f;
        private const float GlobalSkillGapSec = 0.75f;
        private const float PostSkillPauseSec = 1.15f;
        private const float MaxWardFractionOfMaxHp = 0.35f;

        private const float BasicAttackCooldownBaseSec = 2.45f;
        private const float BasicAttackWindupSec = 0.32f;
        private const float BasicAttackDurationSec = 0.68f;
        private const float SignatureSkillCooldownMinSec = 9.5f;
        private const float SignatureSkillCooldownMaxSec = 14.0f;
        private const float SignatureSkillCastSec = 1.18f;
        private const float SignatureSkillDefendSec = 1.32f;
        private const float SignatureSkillDamageMult = 1.48f;
        private const float SignatureSkillWardPct = 0.22f;
        private const float EmergenceVfxDurationSec = 1.15f;
        private const int EmergencePoolSize = 6;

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

        private static readonly Dictionary<DriveBossPhaseId, DriveMonsterFieldDirector> ActiveDirectors =
            new Dictionary<DriveBossPhaseId, DriveMonsterFieldDirector>(8);

        private enum SignatureFlavor
        {
            StrikeSkill = 0,
            CastMagic = 1,
            DefendWard = 2
        }

        private sealed class MonsterSlotRuntime
        {
            public int SlotIndex;
            public Vector3 AnchorPos;
            public float PatrolRadius;
            public float PhaseSeed;

            public DriveMonsterDef Def;
            public string MonsterId;
            public int EffectiveLevel;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public float ScaleMeters;
            public float HitRadius;
            public float BaseMoveSpeed;
            public float PreferredRange;
            public float BaseHoverMeters;
            public float HoverAmpMeters;
            public float HoverFreqHz;
            public float BaseGroundY;
            public bool HasBaseGroundY;
            public SignatureFlavor SkillFlavor;

            public GameObject RootGo;
            public Transform Root;
            public Transform VisualRoot;
            public CapsuleCollider HitCollider;
            public DriveBossAnimationDriver AnimDriver;

            public bool Alive;
            public bool IsDying;
            public bool IsRespawning;
            public bool InCombat;
            public bool ReturningToAnchor;
            public float SpawnLockoutTimer;

            public float CurrentHp;
            public float MaxHp;
            public float WardHp;
            public float DeathTimer;
            public float RespawnTimer;

            public Vector3 PatrolTarget;
            public float PatrolWaitTimer;
            public float BasicAttackCooldown;
            public float BasicAttackWindupTimer;
            public bool BasicAttackPendingHit;
            public float HitFlashCooldown;

            public float SkillCooldown;
            public float PostActionPauseTimer;
            public bool SkillCastActive;
            public float SkillCastElapsed;
            public float SkillCastDuration;
            public Vector3 SkillCastOrigin;
            public float SkillCastRadius;
            public GameObject TelegraphGo;
            public MeshRenderer TelegraphRenderer;
            public Color TelegraphColor;

            public readonly List<Material> OwnedFallbackMaterials = new List<Material>(2);
        }

        private sealed class EmergenceVfxSlot
        {
            public GameObject Root;
            public MeshRenderer OuterRing;
            public MeshRenderer InnerDisc;
            public bool Active;
            public float Elapsed;
            public float Duration;
            public float TargetRadius;
            public Color Primary;
            public Color Secondary;
        }

        private DriveBossPhaseId _phaseId;
        private Vector3 _anchorCenter;
        private int _maxActivePerPhase = DefaultMaxActivePerPhase;
        private Func<Vector3, Vector3> _groundSampler;
        private Func<Vector3> _getHeroPos;
        private Action<float, string> _applyHeroDamage;
        private Func<float> _getHeroHp01;

        private readonly List<DriveMonsterDef> _phasePool = new List<DriveMonsterDef>(64);
        private readonly List<Vector3> _sectorAnchors = new List<Vector3>(MaxSectorAnchors);
        private readonly List<MonsterSlotRuntime> _slots = new List<MonsterSlotRuntime>(DefaultMaxActivePerPhase);
        private readonly Dictionary<string, MonsterSlotRuntime> _slotByMonsterId =
            new Dictionary<string, MonsterSlotRuntime>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _activeMonsterIds =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<EmergenceVfxSlot> _emergencePool = new List<EmergenceVfxSlot>(EmergencePoolSize);
        private readonly Dictionary<Transform, int> _slotDetourSides =
            new Dictionary<Transform, int>(DefaultMaxActivePerPhase);
        private readonly Transform[] _ignoreScratch = new Transform[MaxAllowedActiveSlots + 2];
        private int _ignoreScratchUsed;
        private Func<float, float, bool> _cachedIsWalkableXZ;
        private Func<float, float, float> _cachedSampleFloorY;
        private Vector3 _activeMoveFromPos;
        private float _activeMoveFromY;
        private bool _activeMoveSampleValid;
        private float _activeMoveSampleX;
        private float _activeMoveSampleZ;
        private float _activeMoveSampleY;

        private readonly List<Material> _ownedMaterials = new List<Material>(16);
        private readonly List<Mesh> _ownedMeshes = new List<Mesh>(4);
        private readonly List<Texture2D> _ownedTextures = new List<Texture2D>(4);

        private Material _ringAdditiveMat;
        private Material _glowAdditiveMat;
        private Material _telegraphFillMat;
        private Mesh _ringMesh;
        private Mesh _discMesh;
        private Texture2D _softRingTex;
        private Texture2D _softGlowTex;
        private MaterialPropertyBlock _mpb;

        private Transform _monstersRoot;
        private Transform _vfxRoot;
        private int _nextPoolCursor;
        private uint _rngState;
        private float _animClock;
        private float _globalSkillGapTimer;
        private bool _useCoreWalkableCheck;
        private bool _initialized;
        private bool _disposed;

        public DriveBossPhaseId PhaseId => _phaseId;
        public int ActiveSlotCount => _slots.Count;
        public int SectorAnchorCount => _sectorAnchors.Count;
        public int TotalPoolCount => _phasePool.Count;
        public int MaxActivePerPhase => _maxActivePerPhase;
        public bool IsInitialized => _initialized && !_disposed;

        public Vector3 GetSectorAnchor(int index)
        {
            if (index < 0 || index >= _sectorAnchors.Count)
                return _anchorCenter;
            return _sectorAnchors[index];
        }

        /// <summary>
        /// Disparado uma unica vez ao entrar em estado de morte para um monstro em campo
        /// (apos marcar estado morto, desativar colisor e iniciar animacao de morte).
        /// </summary>
        public event Action<string, DriveMonsterDef, Vector3> OnMonsterDefeated;

        public int AliveCount
        {
            get
            {
                int alive = 0;
                for (int i = 0; i < _slots.Count; i++)
                {
                    if (_slots[i] != null && _slots[i].Alive && !_slots[i].IsDying && !_slots[i].IsRespawning)
                        alive++;
                }
                return alive;
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStaticsOnDomainReload()
        {
            ActiveDirectors.Clear();
        }

        /// <summary>
        /// Garante um <see cref="DriveMonsterFieldDirector"/> para a fase informada.
        /// Retorna null com seguranca caso a fase nao possua monstros no catalogo (ex.: NoZero).
        /// </summary>
        public static DriveMonsterFieldDirector EnsureForPhase(
            DriveBossPhaseId phase,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            int maxActivePerPhase = DefaultMaxActivePerPhase)
        {
            IReadOnlyList<DriveMonsterDef> pool = DriveMonsterPackCatalog.GetMonstersForPhase(phase);
            if (pool == null || pool.Count == 0)
                return null;

            if (ActiveDirectors.TryGetValue(phase, out DriveMonsterFieldDirector existing))
            {
                if (existing != null && existing.gameObject != null && !existing._disposed)
                {
                    existing.RebindCallbacks(anchorCenter, groundSampler, getHeroPos, applyHeroDamage, getHeroHp01, maxActivePerPhase);
                    return existing;
                }
                ActiveDirectors.Remove(phase);
            }

            var hostGo = new GameObject($"DriveMonsterFieldDirector_{phase}");
            if (parent != null)
                hostGo.transform.SetParent(parent, worldPositionStays: false);

            var director = hostGo.AddComponent<DriveMonsterFieldDirector>();
            director.Initialize(
                phase,
                pool,
                anchorCenter,
                groundSampler,
                getHeroPos,
                applyHeroDamage,
                getHeroHp01,
                Mathf.Clamp(maxActivePerPhase, MinAllowedActiveSlots, MaxAllowedActiveSlots));
            ActiveDirectors[phase] = director;
            return director;
        }

        /// <summary>
        /// Sobrecarga por identificador textual canonico (ex.: "planet_mar_nevoa", "SelvaVyr").
        /// </summary>
        public static DriveMonsterFieldDirector EnsureForPhase(
            string phasePlanetId,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            int maxActivePerPhase = DefaultMaxActivePerPhase)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(phasePlanetId, out DriveBossPhaseId phase))
                return null;

            return EnsureForPhase(
                phase,
                parent,
                anchorCenter,
                groundSampler,
                getHeroPos,
                applyHeroDamage,
                getHeroHp01,
                maxActivePerPhase);
        }

        /// <summary>
        /// Sobrecarga por <see cref="PlanetaryMonsterMapId"/> (Fases 3 a 9).
        /// </summary>
        public static DriveMonsterFieldDirector EnsureForPhase(
            PlanetaryMonsterMapId mapId,
            Transform parent,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            int maxActivePerPhase = DefaultMaxActivePerPhase)
        {
            if (!DriveBossPackCatalog.TryMapPhaseId(mapId.ToString(), out DriveBossPhaseId phase))
                return null;

            return EnsureForPhase(
                phase,
                parent,
                anchorCenter,
                groundSampler,
                getHeroPos,
                applyHeroDamage,
                getHeroHp01,
                maxActivePerPhase);
        }

        /// <summary>
        /// Localiza o monstro vivo mais proximo dentro de <paramref name="maxDist"/> para mira/combate.
        /// </summary>
        public bool TryGetNearestAliveMonster(
            Vector3 pos,
            float maxDist,
            out string monsterId,
            out Vector3 worldPos,
            out float hitRadius)
        {
            monsterId = string.Empty;
            worldPos = Vector3.zero;
            hitRadius = 0f;

            if (!_initialized || _disposed || maxDist <= 0f || float.IsNaN(maxDist) || float.IsInfinity(maxDist))
                return false;

            float bestDistSq = maxDist * maxDist;
            MonsterSlotRuntime best = null;

            for (int i = 0; i < _slots.Count; i++)
            {
                MonsterSlotRuntime slot = _slots[i];
                if (slot == null || !slot.Alive || slot.IsDying || slot.IsRespawning || slot.Root == null)
                    continue;

                Vector3 mp = slot.Root.position;
                float dx = mp.x - pos.x;
                float dz = mp.z - pos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq <= bestDistSq)
                {
                    bestDistSq = distSq;
                    best = slot;
                }
            }

            if (best == null)
                return false;

            monsterId = best.MonsterId;
            worldPos = best.Root.position;
            hitRadius = best.HitRadius;
            return true;
        }

        /// <summary>
        /// Aplica dano externo vindo do combate do heroi. Ward absorve antes do HP;
        /// dispara hit flash, aggro e morte (linger 2.15s + fade + respawn com rotacao).
        /// </summary>
        public void RegisterExternalDamage(string monsterId, float dmg)
        {
            if (!_initialized || _disposed || string.IsNullOrWhiteSpace(monsterId))
                return;
            if (dmg <= 0f || float.IsNaN(dmg) || float.IsInfinity(dmg))
                return;
            if (!_slotByMonsterId.TryGetValue(monsterId.Trim(), out MonsterSlotRuntime slot) || slot == null)
                return;
            if (!slot.Alive || slot.IsDying || slot.IsRespawning)
                return;

            bool heroBeyondLeash = false;
            if (slot.Def != null && TryReadHeroPosition(out Vector3 heroPos))
            {
                float leashRange = ComputeLeashRange(slot.Def);
                heroBeyondLeash = HorizontalDistance(heroPos, slot.AnchorPos) > leashRange * 1.15f;
            }

            if (!slot.ReturningToAnchor && !heroBeyondLeash)
            {
                slot.InCombat = true;
                slot.ReturningToAnchor = false;
                slot.SpawnLockoutTimer = 0f;
            }

            if (slot.HitFlashCooldown <= 0f)
            {
                slot.HitFlashCooldown = HitFlashCooldownSec;
                slot.AnimDriver?.TriggerHitFlash();
            }

            float remaining = dmg;
            if (slot.WardHp > 0f)
            {
                float absorbed = Mathf.Min(slot.WardHp, remaining);
                slot.WardHp = Mathf.Max(0f, slot.WardHp - absorbed);
                remaining -= absorbed;
            }

            if (remaining > 0f)
            {
                slot.CurrentHp = Mathf.Max(0f, slot.CurrentHp - remaining);
            }

            if (slot.CurrentHp <= 0f)
            {
                BeginMonsterDeath(slot);
            }
        }

        public bool IsMonsterAlive(string monsterId)
        {
            if (string.IsNullOrWhiteSpace(monsterId))
                return false;
            return _slotByMonsterId.TryGetValue(monsterId.Trim(), out MonsterSlotRuntime slot)
                && slot != null
                && slot.Alive
                && !slot.IsDying
                && !slot.IsRespawning;
        }

        /// <summary>
        /// Consulta o HP atual e maximo do monstro no slot ativo. Retorna true com hp=0
        /// quando o monstro esta morto, morrendo ou em respawn; false se desconhecido ou inativo.
        /// </summary>
        public bool TryGetMonsterHp(string monsterId, out float hp, out float maxHp)
        {
            hp = 0f;
            maxHp = 0f;
            if (!_initialized || _disposed || string.IsNullOrWhiteSpace(monsterId))
                return false;
            if (!_slotByMonsterId.TryGetValue(monsterId.Trim(), out MonsterSlotRuntime slot) || slot == null)
                return false;

            hp = (slot.Alive && !slot.IsDying && !slot.IsRespawning) ? Mathf.Max(0f, slot.CurrentHp) : 0f;
            maxHp = Mathf.Max(0f, slot.MaxHp);
            return true;
        }

        /// <summary>
        /// Consulta o nivel efetivo (escalado por profundidade no mapa) do monstro no slot ativo.
        /// Retorna false se desconhecido, nao inicializado ou sem nivel valido.
        /// </summary>
        public bool TryGetMonsterLevel(string monsterId, out int level)
        {
            level = 0;
            if (!_initialized || _disposed || string.IsNullOrWhiteSpace(monsterId))
                return false;
            if (!_slotByMonsterId.TryGetValue(monsterId.Trim(), out MonsterSlotRuntime slot) || slot == null)
                return false;

            if (slot.EffectiveLevel > 0)
            {
                level = slot.EffectiveLevel;
                return true;
            }

            if (slot.Def != null && slot.Def.Level > 0)
            {
                level = slot.Def.Level;
                return true;
            }

            return false;
        }

        /// <summary>
        /// Retorna a faixa de niveis [minLv, maxLv] de DriveMonsters por fase,
        /// alinhada a hierarquia de MapDepthLevelRules.
        /// </summary>
        public static void GetPhaseDepthBand(DriveBossPhaseId phase, out int minLv, out int maxLv)
        {
            switch (phase)
            {
                case DriveBossPhaseId.FerrumIX:
                    minLv = 24;
                    maxLv = 29;
                    break;
                case DriveBossPhaseId.NoZero:
                    minLv = 30;
                    maxLv = 38;
                    break;
                case DriveBossPhaseId.MiragemDeVidro:
                    minLv = 56;
                    maxLv = 61;
                    break;
                case DriveBossPhaseId.SelvaVyr:
                    minLv = 67;
                    maxLv = 71;
                    break;
                case DriveBossPhaseId.FendaDestrocos:
                    minLv = 76;
                    maxLv = 78;
                    break;
                case DriveBossPhaseId.EclipsePerpetuo:
                    minLv = 83;
                    maxLv = 84;
                    break;
                case DriveBossPhaseId.MarDeNevoa:
                    minLv = 86;
                    maxLv = 88;
                    break;
                case DriveBossPhaseId.CoracaoAnu:
                    minLv = 94;
                    maxLv = 95;
                    break;
                default:
                    minLv = 1;
                    maxLv = 100;
                    break;
            }
        }

        /// <summary>
        /// Calcula o nivel efetivo de um slot de DriveMonster pela profundidade espacial
        /// da ancora dentro da faixa da fase usando <see cref="MapDepthLevelRules"/>.
        /// </summary>
        public static int ResolveSlotDepthLevel(DriveBossPhaseId phase, Vector3 anchorPos, int fallbackDefLevel)
        {
            GetPhaseDepthBand(phase, out int minLv, out int maxLv);
            if (!IsFiniteVector3(anchorPos))
                return Mathf.Clamp(fallbackDefLevel > 0 ? fallbackDefLevel : minLv, minLv, maxLv);

            float spawnX;
            float spawnZ;
            float arenaX;
            float arenaZ;

            switch (phase)
            {
                case DriveBossPhaseId.NoZero:
                    return Mathf.Clamp(
                        MapDepthLevelRules.ComputeRadialDepthLevel(anchorPos.x, anchorPos.z, 0f, 0f, 420f, 140f, minLv, maxLv),
                        minLv,
                        maxLv);
                case DriveBossPhaseId.FerrumIX:
                    spawnX = FerrumIXWorldData.DefaultSpawnX;
                    spawnZ = FerrumIXWorldData.DefaultSpawnZ;
                    arenaX = FerrumIXWorldData.ArenaCenterX;
                    arenaZ = FerrumIXWorldData.ArenaCenterZ;
                    break;
                case DriveBossPhaseId.MiragemDeVidro:
                    spawnX = MiragemWorldData.DefaultSpawnX;
                    spawnZ = MiragemWorldData.DefaultSpawnZ;
                    arenaX = MiragemWorldData.ArenaCenterX;
                    arenaZ = MiragemWorldData.ArenaCenterZ;
                    break;
                case DriveBossPhaseId.SelvaVyr:
                    spawnX = SelvaVyrWorldData.DefaultSpawnX;
                    spawnZ = SelvaVyrWorldData.DefaultSpawnZ;
                    arenaX = SelvaVyrWorldData.ArenaCenterX;
                    arenaZ = SelvaVyrWorldData.ArenaCenterZ;
                    break;
                case DriveBossPhaseId.FendaDestrocos:
                    spawnX = FendaDestrocosWorldData.DefaultSpawnX;
                    spawnZ = FendaDestrocosWorldData.DefaultSpawnZ;
                    arenaX = FendaDestrocosWorldData.ArenaCenterX;
                    arenaZ = FendaDestrocosWorldData.ArenaCenterZ;
                    break;
                case DriveBossPhaseId.EclipsePerpetuo:
                    spawnX = EclipsePerpetuoWorldData.DefaultSpawnX;
                    spawnZ = EclipsePerpetuoWorldData.DefaultSpawnZ;
                    arenaX = EclipsePerpetuoWorldData.ArenaCenterX;
                    arenaZ = EclipsePerpetuoWorldData.ArenaCenterZ;
                    break;
                case DriveBossPhaseId.MarDeNevoa:
                    spawnX = MarDeNevoaWorldData.DefaultSpawnX;
                    spawnZ = MarDeNevoaWorldData.DefaultSpawnZ;
                    arenaX = MarDeNevoaWorldData.ArenaCenterX;
                    arenaZ = MarDeNevoaWorldData.ArenaCenterZ;
                    break;
                case DriveBossPhaseId.CoracaoAnu:
                    spawnX = CoracaoAnuWorldData.DefaultSpawnX;
                    spawnZ = CoracaoAnuWorldData.DefaultSpawnZ;
                    arenaX = CoracaoAnuWorldData.ArenaCenterX;
                    arenaZ = CoracaoAnuWorldData.ArenaCenterZ;
                    break;
                default:
                    return Mathf.Clamp(fallbackDefLevel > 0 ? fallbackDefLevel : minLv, minLv, maxLv);
            }

            float maxDist = Mathf.Max(100f, HorizontalDistanceXZ(spawnX, spawnZ, arenaX, arenaZ));
            int lv = MapDepthLevelRules.ComputeLinearDepthLevel(anchorPos.x, anchorPos.z, spawnX, spawnZ, 50f, maxDist, minLv, maxLv);
            return Mathf.Clamp(lv, minLv, maxLv);
        }

        /// <summary>
        /// Cancela telegrafos ativos e devolve monstros engajados para suas ancoras na morte do heroi.
        /// Timers de morte/respawn ja em andamento sao preservados.
        /// </summary>
        public void ResetActiveOnHeroDeath()
        {
            if (!_initialized || _disposed)
                return;

            for (int i = 0; i < _slots.Count; i++)
            {
                MonsterSlotRuntime slot = _slots[i];
                if (slot == null) continue;

                CancelSkillCast(slot);
                slot.BasicAttackPendingHit = false;
                slot.BasicAttackWindupTimer = 0f;

                if (!slot.Alive || slot.IsDying || slot.IsRespawning)
                    continue;

                slot.InCombat = false;
                slot.ReturningToAnchor = true;
                slot.WardHp = 0f;
            }

            _globalSkillGapTimer = 0f;
        }

        private void RebindCallbacks(
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            int maxActivePerPhase = -1)
        {
            Vector3 previousAnchor = _anchorCenter;
            Func<Vector3, Vector3> previousSampler = _groundSampler;
            _anchorCenter = anchorCenter;
            if (groundSampler != null) _groundSampler = groundSampler;
            if (getHeroPos != null) _getHeroPos = getHeroPos;
            if (applyHeroDamage != null) _applyHeroDamage = applyHeroDamage;
            if (getHeroHp01 != null) _getHeroHp01 = getHeroHp01;

            if (_sectorAnchors.Count == 0
                || HorizontalDistance(previousAnchor, _anchorCenter) > 1.0f
                || (groundSampler != null && !ReferenceEquals(previousSampler, groundSampler)))
            {
                BuildSectorAnchors(_phaseId, _anchorCenter);
            }

            if (maxActivePerPhase > 0)
            {
                int clampedMax = Mathf.Clamp(maxActivePerPhase, MinAllowedActiveSlots, MaxAllowedActiveSlots);
                if (clampedMax != _maxActivePerPhase)
                {
                    ApplyMaxActivePerPhase(clampedMax);
                }
            }
        }

        private void ApplyMaxActivePerPhase(int clampedMax)
        {
            _maxActivePerPhase = clampedMax;
            if (!_initialized || _disposed)
                return;

            int targetSlotCount = Mathf.Min(_maxActivePerPhase, _phasePool.Count);

            if (_slots.Count > targetSlotCount)
            {
                for (int i = _slots.Count - 1; i >= targetSlotCount; i--)
                {
                    ReleaseSlotSpeciesObject(_slots[i]);
                    _slots.RemoveAt(i);
                }
                return;
            }

            if (_slots.Count >= targetSlotCount || _monstersRoot == null)
                return;

            if (_sectorAnchors.Count == 0)
                BuildSectorAnchors(_phaseId, _anchorCenter);

            var placedAnchors = new List<Vector3>(targetSlotCount);
            for (int i = 0; i < _slots.Count; i++)
            {
                if (_slots[i] != null)
                    placedAnchors.Add(_slots[i].AnchorPos);
            }

            for (int i = _slots.Count; i < targetSlotCount; i++)
            {
                DriveMonsterDef def = PickNextPoolSpecies(null);
                if (def == null)
                    break;

                Vector3 anchorPos = ComputeMultiAnchorSlotPosition(_phaseId, i, targetSlotCount, placedAnchors);
                placedAnchors.Add(anchorPos);

                var slot = new MonsterSlotRuntime
                {
                    SlotIndex = i,
                    AnchorPos = anchorPos,
                    PatrolRadius = ComputePatrolRadius(def),
                    PhaseSeed = (i * 1.6180339f + (int)_phaseId * 0.73f) * Mathf.PI
                };

                _slots.Add(slot);
                PopulateSlotWithSpecies(slot, def, playSpawnVfx: true, useRespawnReset: false);
            }
        }

        private void Initialize(
            DriveBossPhaseId phase,
            IReadOnlyList<DriveMonsterDef> pool,
            Vector3 anchorCenter,
            Func<Vector3, Vector3> groundSampler,
            Func<Vector3> getHeroPos,
            Action<float, string> applyHeroDamage,
            Func<float> getHeroHp01,
            int maxActivePerPhase)
        {
            _phaseId = phase;
            _anchorCenter = anchorCenter;
            _groundSampler = groundSampler;
            _getHeroPos = getHeroPos;
            _applyHeroDamage = applyHeroDamage;
            _getHeroHp01 = getHeroHp01;
            _maxActivePerPhase = maxActivePerPhase;
            _rngState = unchecked(0x9E3779B9u ^ ((uint)phase * 0x85EBCA6Bu) ^ 0xC2B2AE35u);
            if (_rngState == 0u) _rngState = 0x9E3779B9u;

            _mpb = new MaterialPropertyBlock();
            _cachedIsWalkableXZ = IsCandidateWalkableXZ;
            _cachedSampleFloorY = SampleMoveFloorY;

            _monstersRoot = new GameObject("DriveMonsters_Roster").transform;
            _monstersRoot.SetParent(transform, worldPositionStays: false);

            _vfxRoot = new GameObject("DriveMonsters_VfxPool").transform;
            _vfxRoot.SetParent(transform, worldPositionStays: false);

            BuildSharedProceduralAssets();
            PrewarmEmergencePool();
            BuildSectorAnchors(phase, anchorCenter);

            _phasePool.Clear();
            for (int i = 0; i < pool.Count; i++)
            {
                DriveMonsterDef def = pool[i];
                if (def != null && !string.IsNullOrWhiteSpace(def.MonsterId))
                    _phasePool.Add(def);
            }

            int slotCount = Mathf.Min(_maxActivePerPhase, _phasePool.Count);
            _nextPoolCursor = slotCount < _phasePool.Count ? slotCount : 0;

            var placedAnchors = new List<Vector3>(slotCount);
            for (int i = 0; i < slotCount; i++)
            {
                DriveMonsterDef def = _phasePool[i];
                Vector3 anchorPos = ComputeMultiAnchorSlotPosition(phase, i, slotCount, placedAnchors);
                placedAnchors.Add(anchorPos);

                var slot = new MonsterSlotRuntime
                {
                    SlotIndex = i,
                    AnchorPos = anchorPos,
                    PatrolRadius = ComputePatrolRadius(def),
                    PhaseSeed = (i * 1.6180339f + (int)phase * 0.73f) * Mathf.PI
                };

                _slots.Add(slot);
                PopulateSlotWithSpecies(slot, def, playSpawnVfx: true, useRespawnReset: false);
            }

            _initialized = true;
            _disposed = false;
        }

        private void BuildSectorAnchors(DriveBossPhaseId phase, Vector3 anchorCenter)
        {
            _sectorAnchors.Clear();
            Vector3 primaryGrounded = SampleGroundSafe(anchorCenter);
            _sectorAnchors.Add(primaryGrounded);

            if (_groundSampler == null)
            {
                _useCoreWalkableCheck = false;
                return;
            }

            bool samplerSupportsNanSentinel = ProbeSamplerSupportsNanSentinel(primaryGrounded);
            _useCoreWalkableCheck = ShouldUseCoreWalkableCheck(phase, primaryGrounded);

            for (int dirIdx = 0; dirIdx < SectorOffsetDirections.Length && _sectorAnchors.Count < MaxSectorAnchors; dirIdx++)
            {
                Vector2 dir = SectorOffsetDirections[dirIdx];
                for (int distIdx = 0; distIdx < SectorOffsetDistancesMeters.Length; distIdx++)
                {
                    float dist = SectorOffsetDistancesMeters[distIdx];
                    Vector3 rawCandidate = new Vector3(
                        primaryGrounded.x + dir.x * dist,
                        primaryGrounded.y,
                        primaryGrounded.z + dir.y * dist);

                    if (Mathf.Abs(rawCandidate.x) > SectorWorldLimitMeters
                        || Mathf.Abs(rawCandidate.z) > SectorWorldLimitMeters)
                        continue;

                    if (_useCoreWalkableCheck && IsNearBossArenaOrGate(phase, primaryGrounded, rawCandidate))
                        continue;

                    bool tooClose = false;
                    for (int a = 0; a < _sectorAnchors.Count; a++)
                    {
                        if (HorizontalDistance(rawCandidate, _sectorAnchors[a]) < MinSectorAnchorSeparationMeters)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                    if (tooClose)
                        continue;

                    if (!TrySampleWalkableSpot(phase, rawCandidate, primaryGrounded.y, samplerSupportsNanSentinel, _useCoreWalkableCheck, out Vector3 grounded))
                        continue;

                    if (!IsWalkableAreaWithMargin(
                        phase,
                        rawCandidate.x,
                        rawCandidate.z,
                        grounded.y,
                        SectorAnchorEdgeMarginMeters,
                        SectorAnchorMaxHeightDeltaMeters,
                        samplerSupportsNanSentinel,
                        _useCoreWalkableCheck))
                        continue;

                    _sectorAnchors.Add(grounded);
                    break;
                }
            }
        }

        private Vector3 ComputeMultiAnchorSlotPosition(
            DriveBossPhaseId phase,
            int slotIndex,
            int totalSlots,
            List<Vector3> existingAnchors)
        {
            Vector3 primaryGrounded = _sectorAnchors.Count > 0 ? _sectorAnchors[0] : SampleGroundSafe(_anchorCenter);
            if (totalSlots <= 0)
                return primaryGrounded;

            int anchorCount = _sectorAnchors.Count > 0 ? _sectorAnchors.Count : 1;
            int sectorIndex = slotIndex % anchorCount;
            Vector3 sectorCenter = _sectorAnchors[sectorIndex];
            int localIndex = slotIndex / anchorCount;
            int localTotal = Mathf.Max(1, (totalSlots + anchorCount - 1 - sectorIndex) / anchorCount);
            bool samplerSupportsNanSentinel = _groundSampler != null && ProbeSamplerSupportsNanSentinel(primaryGrounded);

            float minR = sectorIndex == 0 ? RingMinRadiusMeters : OuterSectorRingMinRadiusMeters;
            float maxR = sectorIndex == 0 ? RingMaxRadiusMeters : OuterSectorRingMaxRadiusMeters;

            if (TryPickWalkableRingSlot(
                phase,
                slotIndex,
                localIndex,
                localTotal,
                sectorCenter,
                primaryGrounded,
                minR,
                maxR,
                samplerSupportsNanSentinel,
                existingAnchors,
                out Vector3 chosen))
            {
                return chosen;
            }

            // Fallback limpo para o anel primario se o setor externo nao comportar o slot com piso valido.
            if (sectorIndex != 0 && TryPickWalkableRingSlot(
                phase,
                slotIndex,
                slotIndex,
                totalSlots,
                primaryGrounded,
                primaryGrounded,
                RingMinRadiusMeters,
                RingMaxRadiusMeters,
                samplerSupportsNanSentinel,
                existingAnchors,
                out Vector3 primaryChosen))
            {
                return primaryChosen;
            }

            if (TryPickWalkableRingSlot(
                phase,
                slotIndex,
                slotIndex,
                totalSlots,
                primaryGrounded,
                primaryGrounded,
                6.0f,
                18.0f,
                samplerSupportsNanSentinel,
                existingAnchors,
                out Vector3 tightChosen))
            {
                return tightChosen;
            }

            return primaryGrounded;
        }

        private bool TryPickWalkableRingSlot(
            DriveBossPhaseId phase,
            int slotIndex,
            int localIndex,
            int localTotal,
            Vector3 center,
            Vector3 primaryGrounded,
            float minRadius,
            float maxRadius,
            bool samplerSupportsNanSentinel,
            List<Vector3> existingAnchors,
            out Vector3 resolvedPos)
        {
            resolvedPos = center;
            uint h = HashSlot(phase, slotIndex);
            float fracA = (h & 0xFFFFu) / 65535f;
            float fracR = ((h >> 16) & 0xFFFFu) / 65535f;

            float span = Mathf.Max(2.0f, maxRadius - minRadius);
            int band = slotIndex % 3;
            float bandMin = minRadius + span * (band / 3f);
            float bandMax = minRadius + span * ((band + 1) / 3f);

            float radius = Mathf.Clamp(Mathf.Lerp(bandMin, bandMax, fracR), minRadius, maxRadius);
            float baseAngle = (localIndex / (float)Mathf.Max(1, localTotal)) * Mathf.PI * 2f;
            float phaseOffset = ((int)phase * 0.618034f) * Mathf.PI;
            float angleJitter = (fracA * 2f - 1f) * 0.14f;
            float angle = baseAngle + phaseOffset + angleJitter;

            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 candidate = center + new Vector3(Mathf.Sin(angle) * radius, 0f, Mathf.Cos(angle) * radius);

                bool blockedOrInvalid =
                    Mathf.Abs(candidate.x) > SectorWorldLimitMeters
                    || Mathf.Abs(candidate.z) > SectorWorldLimitMeters
                    || (_useCoreWalkableCheck && IsNearBossArenaOrGate(phase, primaryGrounded, candidate));

                bool tooClose = false;
                if (!blockedOrInvalid)
                {
                    for (int j = 0; j < existingAnchors.Count; j++)
                    {
                        if (HorizontalDistance(candidate, existingAnchors[j]) < MinSlotSpacingMeters)
                        {
                            tooClose = true;
                            break;
                        }
                    }
                }

                if (!blockedOrInvalid && !tooClose)
                {
                    if (_groundSampler == null)
                    {
                        resolvedPos = candidate;
                        return true;
                    }

                    if (TrySampleWalkableSpot(phase, candidate, center.y, samplerSupportsNanSentinel, _useCoreWalkableCheck, out Vector3 grounded)
                        && (!_useCoreWalkableCheck || IsWalkableAreaWithMargin(
                            phase,
                            candidate.x,
                            candidate.z,
                            grounded.y,
                            SlotWalkableEdgeMarginMeters,
                            SlotMaxHeightDeltaMeters,
                            samplerSupportsNanSentinel,
                            useCoreWalkableCheck: true)))
                    {
                        resolvedPos = grounded;
                        return true;
                    }
                }

                angle += 0.42f;
                radius = attempt < 4
                    ? Mathf.Clamp(radius + 3.0f, minRadius, maxRadius)
                    : Mathf.Clamp(radius - 4.0f, minRadius, maxRadius);
            }

            return false;
        }

        private bool ProbeSamplerSupportsNanSentinel(Vector3 primaryGrounded)
        {
            if (_groundSampler == null)
                return false;
            Vector3 probe = _groundSampler(new Vector3(primaryGrounded.x, float.NaN, primaryGrounded.z));
            return IsFiniteVector3(probe);
        }

        private bool ShouldUseCoreWalkableCheck(DriveBossPhaseId phase, Vector3 primaryGrounded)
        {
            if (!TryQueryCoreFloorWalkable(phase, primaryGrounded.x, primaryGrounded.z, out bool coreOk, out float coreY))
                return false;
            return coreOk && IsFinite(coreY) && Mathf.Abs(primaryGrounded.y - coreY) <= 1.5f;
        }

        private bool TrySampleWalkableSpot(
            DriveBossPhaseId phase,
            Vector3 rawCandidate,
            float fallbackY,
            bool samplerSupportsNanSentinel,
            bool useCoreWalkableCheck,
            out Vector3 grounded)
        {
            grounded = rawCandidate;
            if (!IsFinite(rawCandidate.x) || !IsFinite(rawCandidate.z))
                return false;

            float probeY = samplerSupportsNanSentinel ? float.NaN : fallbackY;
            if (_groundSampler != null)
            {
                Vector3 sampled = _groundSampler(new Vector3(rawCandidate.x, probeY, rawCandidate.z));
                if (!IsFiniteVector3(sampled))
                    return false;
                grounded = sampled;
            }

            if (useCoreWalkableCheck)
            {
                if (!TryQueryCoreFloorWalkable(phase, rawCandidate.x, rawCandidate.z, out bool coreOk, out float coreY))
                    return false;
                if (!coreOk || !IsFinite(coreY) || Mathf.Abs(grounded.y - coreY) > 1.5f)
                    return false;
                grounded.y = coreY;
            }

            return true;
        }

        private bool IsWalkableAreaWithMargin(
            DriveBossPhaseId phase,
            float x,
            float z,
            float centerY,
            float marginMeters,
            float maxHeightDeltaMeters,
            bool samplerSupportsNanSentinel,
            bool useCoreWalkableCheck)
        {
            float[] ox = { marginMeters, -marginMeters, 0f, 0f };
            float[] oz = { 0f, 0f, marginMeters, -marginMeters };
            for (int i = 0; i < 4; i++)
            {
                float sx = x + ox[i];
                float sz = z + oz[i];
                if (Mathf.Abs(sx) > SectorWorldLimitMeters || Mathf.Abs(sz) > SectorWorldLimitMeters)
                    return false;
                if (!TrySampleWalkableSpot(
                    phase,
                    new Vector3(sx, centerY, sz),
                    centerY,
                    samplerSupportsNanSentinel,
                    useCoreWalkableCheck,
                    out Vector3 edgeGrounded))
                    return false;
                if (Mathf.Abs(edgeGrounded.y - centerY) > maxHeightDeltaMeters)
                    return false;
            }
            return true;
        }

        private static bool TryQueryCoreFloorWalkable(
            DriveBossPhaseId phase,
            float x,
            float z,
            out bool walkable,
            out float floorY)
        {
            switch (phase)
            {
                case DriveBossPhaseId.FerrumIX:
                    floorY = FerrumIXWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.NoZero:
                    floorY = NoZeroWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.MiragemDeVidro:
                    floorY = MiragemWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.SelvaVyr:
                    floorY = SelvaVyrWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.FendaDestrocos:
                    floorY = FendaDestrocosWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.EclipsePerpetuo:
                    floorY = EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.MarDeNevoa:
                    floorY = MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                case DriveBossPhaseId.CoracaoAnu:
                    floorY = CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out walkable);
                    return true;
                default:
                    floorY = 0f;
                    walkable = false;
                    return false;
            }
        }

        private static bool IsNearBossArenaOrGate(DriveBossPhaseId phase, Vector3 primaryPos, Vector3 candidatePos)
        {
            float cx = candidatePos.x;
            float cz = candidatePos.z;
            switch (phase)
            {
                case DriveBossPhaseId.FerrumIX:
                    if (HorizontalDistanceXZ(cx, cz, FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters)
                        return true;
                    return FerrumIXWorldData.IsCrossingBlastGate(primaryPos.x, primaryPos.z, cx, cz);
                case DriveBossPhaseId.NoZero:
                    if (HorizontalDistanceXZ(cx, cz, 0f, 0f) < NoZeroBarrierKeepOutRadiusMeters)
                        return true;
                    return NoZeroWorldData.IsCrossingPhaseBarrier(primaryPos.x, primaryPos.z, cx, cz);
                case DriveBossPhaseId.MiragemDeVidro:
                    if (HorizontalDistanceXZ(cx, cz, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters)
                        return true;
                    return MiragemWorldData.IsBlockedByBlindSpotSeal(false, primaryPos.x, primaryPos.z, cx, cz);
                case DriveBossPhaseId.SelvaVyr:
                    return HorizontalDistanceXZ(cx, cz, SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters;
                case DriveBossPhaseId.FendaDestrocos:
                    return HorizontalDistanceXZ(cx, cz, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters;
                case DriveBossPhaseId.EclipsePerpetuo:
                    return HorizontalDistanceXZ(cx, cz, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters;
                case DriveBossPhaseId.MarDeNevoa:
                    return HorizontalDistanceXZ(cx, cz, MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters;
                case DriveBossPhaseId.CoracaoAnu:
                    return HorizontalDistanceXZ(cx, cz, CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ) < BossArenaKeepOutRadiusMeters;
                default:
                    return false;
            }
        }

        private static float HorizontalDistanceXZ(float ax, float az, float bx, float bz)
        {
            float dx = ax - bx;
            float dz = az - bz;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static bool IsFinite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVector3(Vector3 v) => IsFinite(v.x) && IsFinite(v.y) && IsFinite(v.z);

        private void PopulateSlotWithSpecies(
            MonsterSlotRuntime slot,
            DriveMonsterDef def,
            bool playSpawnVfx,
            bool useRespawnReset)
        {
            ReleaseSlotSpeciesObject(slot);

            Color primary = ParseHexColor(def.PrimaryHex, new Color(0.45f, 0.78f, 0.88f));
            Color secondary = ParseHexColor(def.SecondaryHex, new Color(0.88f, 0.62f, 0.28f));
            float scaleMeters = Mathf.Clamp(def.ScaleMeters > 0.4f ? def.ScaleMeters : 2.1f, 0.85f, 12.0f);
            float hitRadius = Mathf.Clamp(scaleMeters * 0.44f, 0.65f, 3.0f);

            ResolveHoverParameters(def.LocomotionMode, scaleMeters, out float baseHover, out float hoverAmp, out float hoverFreq);

            float bodyR = Mathf.Clamp(hitRadius, 0.40f, 1.85f);
            float bodyH = Mathf.Clamp(Mathf.Max(scaleMeters, bodyR * 2f + 0.1f), 1.55f, 3.2f);
            Vector3 groundedAnchor = ResolveClearGroundedSpot(
                SampleGroundSafe(slot.AnchorPos), slot, bodyR, bodyH);
            slot.AnchorPos = groundedAnchor;
            slot.BaseGroundY = groundedAnchor.y;
            slot.HasBaseGroundY = true;

            var rootGo = new GameObject($"DM_Slot{slot.SlotIndex:00}_{def.MonsterId}");
            rootGo.transform.SetParent(_monstersRoot, worldPositionStays: false);
            rootGo.transform.position = groundedAnchor + Vector3.up * baseHover;
            rootGo.transform.rotation = Quaternion.Euler(0f, NextRange(0f, 360f), 0f);
            rootGo.transform.localScale = Vector3.one;

            Transform visualTransform = InstantiateMonsterVisual(
                def,
                rootGo.transform,
                scaleMeters,
                primary,
                secondary,
                slot.OwnedFallbackMaterials);

            var collider = rootGo.AddComponent<CapsuleCollider>();
            collider.radius = hitRadius;
            collider.height = Mathf.Max(hitRadius * 2f, scaleMeters);
            collider.center = new Vector3(0f, collider.height * 0.5f, 0f);
            collider.isTrigger = false;
            collider.enabled = true;

            var driver = rootGo.AddComponent<DriveBossAnimationDriver>();
            driver.Initialize(
                def.MonsterId,
                def.ModelResourcePath,
                def.TexturePrefix,
                primary,
                secondary,
                scaleMeters,
                MapRigArchetypeToDriverInt(def.RigArchetype));

            slot.Def = def;
            slot.MonsterId = def.MonsterId;
            slot.EffectiveLevel = ResolveSlotDepthLevel(_phaseId, groundedAnchor, def.Level);
            slot.PatrolRadius = ComputePatrolRadius(def);
            slot.PrimaryColor = primary;
            slot.SecondaryColor = secondary;
            slot.ScaleMeters = scaleMeters;
            slot.HitRadius = hitRadius;
            slot.BaseMoveSpeed = ResolveMoveSpeed(def.RigArchetype, def.LocomotionMode);
            slot.PreferredRange = Mathf.Clamp(scaleMeters * 0.95f + 1.65f, 2.2f, 5.2f);
            slot.BaseHoverMeters = baseHover;
            slot.HoverAmpMeters = hoverAmp;
            slot.HoverFreqHz = hoverFreq;
            slot.SkillFlavor = ResolveSignatureFlavor(def.RigArchetype, slot.SlotIndex);

            slot.RootGo = rootGo;
            slot.Root = rootGo.transform;
            slot.VisualRoot = visualTransform;
            slot.HitCollider = collider;
            slot.AnimDriver = driver;

            ResetSlotCombatState(slot);
            _slotByMonsterId[slot.MonsterId] = slot;
            _activeMonsterIds.Add(slot.MonsterId);

            if (useRespawnReset)
                driver.ResetAfterRespawn();
            else
                driver.TriggerSpawn();

            if (playSpawnVfx)
            {
                PlayEmergenceVfx(
                    groundedAnchor,
                    Mathf.Clamp(scaleMeters * 1.25f, 2.2f, 5.8f),
                    primary,
                    secondary);
            }
        }

        private static float ComputeDepthStatScale(MonsterSlotRuntime slot)
        {
            if (slot == null || slot.Def == null || slot.EffectiveLevel <= 0 || slot.Def.Level <= 0)
                return 1f;
            return 1f + Mathf.Clamp((slot.EffectiveLevel - slot.Def.Level) * 0.03f, -0.15f, 0.15f);
        }

        private void ResetSlotCombatState(MonsterSlotRuntime slot)
        {
            float statScale = ComputeDepthStatScale(slot);
            float maxHp = slot.Def != null ? Mathf.Max(40f, slot.Def.MaxHp * statScale) : 200f;
            slot.MaxHp = maxHp;
            slot.CurrentHp = maxHp;
            slot.WardHp = 0f;
            slot.Alive = true;
            slot.IsDying = false;
            slot.IsRespawning = false;
            slot.InCombat = false;
            slot.ReturningToAnchor = false;
            slot.SpawnLockoutTimer = SpawnLockoutSeconds;
            slot.DeathTimer = -1f;
            slot.RespawnTimer = -1f;
            slot.PatrolTarget = slot.AnchorPos;
            slot.PatrolWaitTimer = NextRange(1.2f, 4.2f);
            slot.BasicAttackCooldown = NextRange(0.4f, 1.2f);
            slot.BasicAttackWindupTimer = 0f;
            slot.BasicAttackPendingHit = false;
            slot.HitFlashCooldown = 0f;
            slot.SkillCooldown = NextRange(4.0f, 8.5f);
            slot.PostActionPauseTimer = 0f;
            slot.SkillCastActive = false;
            slot.SkillCastElapsed = 0f;
            slot.SkillCastDuration = 0f;
            slot.SkillCastRadius = 0f;
            DestroyGroundTelegraph(slot);
            if (slot.Root != null)
                _slotDetourSides.Remove(slot.Root);
        }

        private void ReleaseSlotSpeciesObject(MonsterSlotRuntime slot)
        {
            if (slot == null) return;

            CancelSkillCast(slot);

            if (slot.Root != null)
                _slotDetourSides.Remove(slot.Root);

            if (!string.IsNullOrEmpty(slot.MonsterId))
            {
                _slotByMonsterId.Remove(slot.MonsterId);
                _activeMonsterIds.Remove(slot.MonsterId);
            }

            if (slot.RootGo != null)
            {
                DestroySafe(slot.RootGo);
                slot.RootGo = null;
            }

            slot.Root = null;
            slot.VisualRoot = null;
            slot.HitCollider = null;
            slot.AnimDriver = null;
            slot.MonsterId = string.Empty;
            slot.EffectiveLevel = 0;
            slot.BaseGroundY = 0f;
            slot.HasBaseGroundY = false;

            if (slot.OwnedFallbackMaterials != null)
            {
                for (int i = 0; i < slot.OwnedFallbackMaterials.Count; i++)
                {
                    Material mat = slot.OwnedFallbackMaterials[i];
                    if (mat != null)
                        DestroySafe(mat);
                }
                slot.OwnedFallbackMaterials.Clear();
            }
        }

        private DriveMonsterDef PickNextPoolSpecies(DriveMonsterDef currentFallback)
        {
            int poolCount = _phasePool.Count;
            if (poolCount == 0)
                return currentFallback;
            if (poolCount <= _slots.Count)
                return currentFallback;

            for (int tries = 0; tries < poolCount; tries++)
            {
                int idx = _nextPoolCursor % poolCount;
                _nextPoolCursor = (_nextPoolCursor + 1) % poolCount;

                DriveMonsterDef candidate = _phasePool[idx];
                if (candidate == null || string.IsNullOrWhiteSpace(candidate.MonsterId))
                    continue;
                if (_activeMonsterIds.Contains(candidate.MonsterId))
                    continue;

                return candidate;
            }

            return currentFallback;
        }

        private Transform InstantiateMonsterVisual(
            DriveMonsterDef def,
            Transform parent,
            float targetHeightMeters,
            Color primary,
            Color secondary,
            List<Material> ownedFallbackMaterials)
        {
            GameObject visualGo = null;
            if (!string.IsNullOrEmpty(def.ModelResourcePath))
            {
                GameObject prefab = Resources.Load<GameObject>(def.ModelResourcePath);
                if (prefab != null)
                {
                    visualGo = Instantiate(prefab, parent);
                    visualGo.name = $"Visual_{def.MonsterId}";
                    visualGo.transform.localPosition = Vector3.zero;
                    visualGo.transform.localRotation = Quaternion.identity;
                    visualGo.transform.localScale = Vector3.one;
                    NormalizeVisualScaleAndGround(visualGo.transform, targetHeightMeters);
                }
            }

            if (visualGo == null)
            {
                visualGo = CreateProceduralFallbackVisual(
                    def,
                    parent,
                    targetHeightMeters,
                    primary,
                    secondary,
                    ownedFallbackMaterials);
            }

            return visualGo.transform;
        }

        private static void NormalizeVisualScaleAndGround(Transform visual, float targetHeightMeters)
        {
            if (visual == null) return;

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>(true);
            Bounds combined = default;
            bool hasBounds = false;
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

            float scaleFactor = Mathf.Clamp(targetHeightMeters / combined.size.y, 0.05f, 30f);
            visual.localScale *= scaleFactor;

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
                visual.localPosition = new Vector3(0f, visual.localPosition.y + (parentY - scaledBounds.min.y), 0f);
            }
        }

        private GameObject CreateProceduralFallbackVisual(
            DriveMonsterDef def,
            Transform parent,
            float heightMeters,
            Color primary,
            Color secondary,
            List<Material> ownedFallbackMaterials)
        {
            var visualGo = new GameObject($"VisualFallback_{def.MonsterId}");
            visualGo.transform.SetParent(parent, worldPositionStays: false);

            Shader litShader = FindUrpLitShader();
            Material bodyMat = CreateUrpOpaqueMaterial(
                $"DM_FallbackBody_{def.MonsterId}",
                litShader,
                Color.Lerp(new Color(0.14f, 0.15f, 0.18f), primary, 0.42f),
                primary * 0.42f,
                metallic: 0.35f,
                smoothness: 0.48f,
                ownerList: ownedFallbackMaterials);
            Material accentMat = CreateUrpOpaqueMaterial(
                $"DM_FallbackAccent_{def.MonsterId}",
                litShader,
                Color.Lerp(primary, secondary, 0.55f),
                secondary * 1.15f,
                metallic: 0.58f,
                smoothness: 0.65f,
                ownerList: ownedFallbackMaterials);

            float r = Mathf.Max(0.28f, heightMeters * 0.24f);

            switch (def.RigArchetype)
            {
                case DriveMonsterRigArchetype.Quadruped:
                    AddFallbackPart(visualGo.transform, "Body", PrimitiveType.Capsule,
                        new Vector3(0f, heightMeters * 0.42f, 0f),
                        Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(r * 1.85f, heightMeters * 0.42f, r * 1.65f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "Head", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.62f, heightMeters * 0.36f),
                        Quaternion.identity,
                        Vector3.one * (r * 1.25f),
                        accentMat);
                    break;

                case DriveMonsterRigArchetype.Crustacean:
                    AddFallbackPart(visualGo.transform, "Carapace", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.36f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 3.1f, heightMeters * 0.55f, r * 2.5f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "ClawL", PrimitiveType.Cube,
                        new Vector3(-r * 1.75f, heightMeters * 0.38f, r * 1.25f),
                        Quaternion.Euler(0f, 24f, 0f),
                        new Vector3(r * 0.85f, r * 0.65f, r * 1.35f),
                        accentMat);
                    AddFallbackPart(visualGo.transform, "ClawR", PrimitiveType.Cube,
                        new Vector3(r * 1.75f, heightMeters * 0.38f, r * 1.25f),
                        Quaternion.Euler(0f, -24f, 0f),
                        new Vector3(r * 0.85f, r * 0.65f, r * 1.35f),
                        accentMat);
                    break;

                case DriveMonsterRigArchetype.Winged:
                    AddFallbackPart(visualGo.transform, "Torso", PrimitiveType.Capsule,
                        new Vector3(0f, heightMeters * 0.50f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 1.55f, heightMeters * 0.36f, r * 1.35f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "WingL", PrimitiveType.Cube,
                        new Vector3(-r * 2.1f, heightMeters * 0.66f, -r * 0.25f),
                        Quaternion.Euler(10f, -18f, 22f),
                        new Vector3(r * 3.0f, r * 0.16f, r * 1.25f),
                        accentMat);
                    AddFallbackPart(visualGo.transform, "WingR", PrimitiveType.Cube,
                        new Vector3(r * 2.1f, heightMeters * 0.66f, -r * 0.25f),
                        Quaternion.Euler(10f, 18f, -22f),
                        new Vector3(r * 3.0f, r * 0.16f, r * 1.25f),
                        accentMat);
                    break;

                case DriveMonsterRigArchetype.Serpent:
                    AddFallbackPart(visualGo.transform, "Coil", PrimitiveType.Cylinder,
                        new Vector3(0f, heightMeters * 0.16f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 2.4f, heightMeters * 0.16f, r * 2.4f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "Spire", PrimitiveType.Capsule,
                        new Vector3(0f, heightMeters * 0.56f, 0f),
                        Quaternion.Euler(12f, 0f, 0f),
                        new Vector3(r * 1.25f, heightMeters * 0.40f, r * 1.25f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "Crest", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.88f, r * 0.35f),
                        Quaternion.identity,
                        Vector3.one * (r * 1.05f),
                        accentMat);
                    break;

                case DriveMonsterRigArchetype.JellyHover:
                    AddFallbackPart(visualGo.transform, "Bell", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.72f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 2.5f, heightMeters * 0.45f, r * 2.5f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "Core", PrimitiveType.Cylinder,
                        new Vector3(0f, heightMeters * 0.34f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 1.05f, heightMeters * 0.28f, r * 1.05f),
                        accentMat);
                    break;

                case DriveMonsterRigArchetype.Blob:
                    AddFallbackPart(visualGo.transform, "Mass", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.38f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 2.8f, heightMeters * 0.72f, r * 2.6f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "Nucleus", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.52f, r * 0.35f),
                        Quaternion.identity,
                        Vector3.one * (r * 0.95f),
                        accentMat);
                    break;

                default:
                    AddFallbackPart(visualGo.transform, "Torso", PrimitiveType.Capsule,
                        new Vector3(0f, heightMeters * 0.48f, 0f),
                        Quaternion.identity,
                        new Vector3(r * 1.85f, heightMeters * 0.40f, r * 1.55f),
                        bodyMat);
                    AddFallbackPart(visualGo.transform, "Head", PrimitiveType.Sphere,
                        new Vector3(0f, heightMeters * 0.86f, 0f),
                        Quaternion.identity,
                        Vector3.one * (r * 1.05f),
                        accentMat);
                    if (def.RigArchetype == DriveMonsterRigArchetype.BipedTail)
                    {
                        AddFallbackPart(visualGo.transform, "Tail", PrimitiveType.Cube,
                            new Vector3(0f, heightMeters * 0.28f, -r * 1.25f),
                            Quaternion.Euler(28f, 0f, 0f),
                            new Vector3(r * 0.55f, r * 0.45f, r * 1.85f),
                            accentMat);
                    }
                    break;
            }

            return visualGo;
        }

        private static void AddFallbackPart(
            Transform parent,
            string partName,
            PrimitiveType type,
            Vector3 localPos,
            Quaternion localRot,
            Vector3 localScale,
            Material mat)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = partName;
            go.transform.SetParent(parent, worldPositionStays: false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            DestroySafe(go.GetComponent<Collider>());
            var mr = go.GetComponent<MeshRenderer>();
            if (mr != null && mat != null)
                mr.sharedMaterial = mat;
        }

        private void Update()
        {
            if (!_initialized || _disposed)
                return;

            if (BossBuffWarningModalOverlay.IsAnyOpen || MenuOpenState.BigMapOpen || UIInputBlocker.IsModalOpen)
                return;

            float dt = Mathf.Clamp(Time.deltaTime, 0f, MaxGameplayDeltaSec);
            if (dt <= 0f)
                return;

            _animClock += dt;
            if (_globalSkillGapTimer > 0f)
                _globalSkillGapTimer = Mathf.Max(0f, _globalSkillGapTimer - dt);

            TickEmergencePool(dt);

            bool hasHero = TryReadHeroPosition(out Vector3 heroPos);
            float heroHp01 = SafeReadHeroHp01();
            bool heroAlive = hasHero && heroHp01 > 0.0001f;
            bool isPt = LocalizationCatalog.IsPortuguese(GameSettingsManager.CurrentLanguage);

            bool anyTelegraphActive = HasAnyActiveOffensiveTelegraph();

            for (int i = 0; i < _slots.Count; i++)
            {
                MonsterSlotRuntime slot = _slots[i];
                if (slot == null) continue;

                if (slot.IsDying)
                {
                    TickDyingSlot(slot, dt);
                    continue;
                }

                if (slot.IsRespawning)
                {
                    TickRespawningSlot(slot, dt);
                    continue;
                }

                if (!slot.Alive || slot.Root == null || slot.Def == null)
                    continue;

                if (slot.HitFlashCooldown > 0f)
                    slot.HitFlashCooldown = Mathf.Max(0f, slot.HitFlashCooldown - dt);
                if (slot.SpawnLockoutTimer > 0f)
                    slot.SpawnLockoutTimer = Mathf.Max(0f, slot.SpawnLockoutTimer - dt);
                if (slot.PostActionPauseTimer > 0f)
                    slot.PostActionPauseTimer = Mathf.Max(0f, slot.PostActionPauseTimer - dt);
                if (slot.BasicAttackCooldown > 0f)
                    slot.BasicAttackCooldown = Mathf.Max(0f, slot.BasicAttackCooldown - dt);
                if (slot.SkillCooldown > 0f)
                    slot.SkillCooldown = Mathf.Max(0f, slot.SkillCooldown - dt);

                float distToHero = hasHero ? HorizontalDistance(slot.Root.position, heroPos) : 999f;
                if (hasHero && distToHero > FarCullDistanceMeters && !slot.InCombat && !slot.ReturningToAnchor)
                {
                    slot.AnimDriver?.SetMoving(false);
                    ApplyHoverHeight(slot);
                    continue;
                }

                if (slot.BasicAttackPendingHit)
                {
                    TickBasicAttackHit(slot, heroAlive, heroPos, dt, isPt);
                }

                if (slot.SkillCastActive)
                {
                    slot.AnimDriver?.SetMoving(false);
                    bool finished = TickActiveSkillCast(slot, heroAlive, heroPos, dt, isPt);
                    if (finished) anyTelegraphActive = HasAnyActiveOffensiveTelegraph();
                    ApplyHoverHeight(slot);
                    continue;
                }

                if (!heroAlive || slot.SpawnLockoutTimer > 0f)
                {
                    TickPatrolOrReturn(slot, dt);
                    ApplyHoverHeight(slot);
                    continue;
                }

                float aggroRange = Mathf.Max(5.5f, slot.Def.AggroRangeMeters);
                float leashRange = ComputeLeashRange(slot.Def);
                float distFromAnchor = HorizontalDistance(slot.Root.position, slot.AnchorPos);

                if (!slot.InCombat)
                {
                    if (!slot.ReturningToAnchor && distToHero <= aggroRange)
                    {
                        slot.InCombat = true;
                        slot.ReturningToAnchor = false;
                    }
                    else
                    {
                        TickPatrolOrReturn(slot, dt);
                        ApplyHoverHeight(slot);
                        continue;
                    }
                }

                // Leash estrito: nunca persegue infinitamente pelo mapa.
                float heroDistFromAnchor = HorizontalDistance(heroPos, slot.AnchorPos);
                if (distFromAnchor > leashRange || heroDistFromAnchor > leashRange * 1.15f)
                {
                    DisengageToAnchor(slot);
                    ApplyHoverHeight(slot);
                    continue;
                }

                if (distToHero > slot.PreferredRange)
                {
                    bool moved = MoveSlotTowards(slot, heroPos, slot.BaseMoveSpeed, dt);
                    if (!moved)
                        FaceTowardsHorizontal(slot.Root, heroPos, dt * 6.5f);
                    slot.AnimDriver?.SetMoving(moved);
                }
                else
                {
                    FaceTowardsHorizontal(slot.Root, heroPos, dt * 6.5f);
                    slot.AnimDriver?.SetMoving(false);
                }

                bool canUseSignature = slot.SkillCooldown <= 0f
                    && slot.PostActionPauseTimer <= 0f
                    && !slot.BasicAttackPendingHit
                    && distToHero <= Mathf.Max(slot.PreferredRange + 4.5f, 8.0f)
                    && (slot.SkillFlavor == SignatureFlavor.DefendWard
                        || (!anyTelegraphActive && _globalSkillGapTimer <= 0f));

                if (canUseSignature)
                {
                    bool occupiedTelegraph = StartSignatureSkill(slot);
                    if (occupiedTelegraph) anyTelegraphActive = true;
                }
                else if (slot.BasicAttackCooldown <= 0f
                    && slot.PostActionPauseTimer <= 0f
                    && !slot.BasicAttackPendingHit
                    && distToHero <= slot.PreferredRange + 1.15f)
                {
                    StartBasicAttack(slot);
                }

                ApplyHoverHeight(slot);
            }

            if (hasHero && heroAlive)
            {
                ApplyLightweightSeparation(dt);
            }
        }

        private void TickPatrolOrReturn(MonsterSlotRuntime slot, float dt)
        {
            if (slot.ReturningToAnchor)
            {
                float distToAnchor = HorizontalDistance(slot.Root.position, slot.AnchorPos);
                if (distToAnchor <= 0.9f)
                {
                    float bodyR = ResolveCollisionRadius(slot);
                    float bodyH = ResolveCollisionHeight(slot, bodyR);
                    Vector3 grounded = ResolveClearGroundedSpot(
                        SampleGroundSafe(slot.AnchorPos), slot, bodyR, bodyH);
                    slot.BaseGroundY = grounded.y;
                    slot.HasBaseGroundY = true;
                    slot.Root.position = new Vector3(grounded.x, grounded.y + ComputeHoverOffset(slot), grounded.z);
                    slot.ReturningToAnchor = false;
                    _slotDetourSides.Remove(slot.Root);
                    slot.AnimDriver?.SetMoving(false);
                    slot.CurrentHp = slot.MaxHp;
                    slot.WardHp = 0f;
                    slot.PatrolWaitTimer = NextRange(1.5f, 3.8f);
                }
                else
                {
                    bool moved = MoveSlotTowards(slot, slot.AnchorPos, slot.BaseMoveSpeed * 1.25f, dt);
                    slot.AnimDriver?.SetMoving(moved);
                }
                return;
            }

            float distToPatrol = HorizontalDistance(slot.Root.position, slot.PatrolTarget);
            if (distToPatrol <= 0.85f)
            {
                slot.AnimDriver?.SetMoving(false);
                slot.PatrolWaitTimer -= dt;
                if (slot.PatrolWaitTimer <= 0f)
                {
                    float ang = NextRange(0f, Mathf.PI * 2f);
                    float rad = NextRange(1.4f, slot.PatrolRadius);
                    Vector3 raw = slot.AnchorPos + new Vector3(Mathf.Sin(ang) * rad, 0f, Mathf.Cos(ang) * rad);
                    slot.PatrolTarget = SampleGroundSafe(raw);
                    slot.PatrolWaitTimer = NextRange(2.2f, 5.2f);
                }
            }
            else
            {
                bool moved = MoveSlotTowards(slot, slot.PatrolTarget, slot.BaseMoveSpeed * 0.44f, dt);
                slot.AnimDriver?.SetMoving(moved);
                if (!moved)
                {
                    float curY = ResolveSlotGroundY(slot, slot.Root.position);
                    slot.PatrolTarget = new Vector3(slot.Root.position.x, curY, slot.Root.position.z);
                    slot.PatrolWaitTimer = NextRange(0.6f, 1.4f);
                }
            }
        }

        private void DisengageToAnchor(MonsterSlotRuntime slot)
        {
            CancelSkillCast(slot);
            slot.BasicAttackPendingHit = false;
            slot.BasicAttackWindupTimer = 0f;
            slot.InCombat = false;
            slot.ReturningToAnchor = true;
            slot.WardHp = 0f;
            if (slot.Root != null)
                _slotDetourSides.Remove(slot.Root);
        }

        private void StartBasicAttack(MonsterSlotRuntime slot)
        {
            slot.BasicAttackCooldown = BasicAttackCooldownBaseSec + NextRange(0f, 0.75f);
            slot.BasicAttackWindupTimer = BasicAttackWindupSec;
            slot.BasicAttackPendingHit = true;
            slot.PostActionPauseTimer = 0.55f;
            slot.AnimDriver?.SetMoving(false);
            slot.AnimDriver?.TriggerAttack(BasicAttackDurationSec);
        }

        private void TickBasicAttackHit(MonsterSlotRuntime slot, bool heroAlive, Vector3 heroPos, float dt, bool isPt)
        {
            slot.BasicAttackWindupTimer -= dt;
            if (slot.BasicAttackWindupTimer > 0f)
                return;

            slot.BasicAttackPendingHit = false;
            if (!heroAlive || !slot.Alive || slot.Root == null || slot.Def == null)
                return;

            float dist = HorizontalDistance(slot.Root.position, heroPos);
            if (dist <= slot.PreferredRange + 1.45f)
            {
                float dmg = Mathf.Max(1f, slot.Def.Attack * ComputeDepthStatScale(slot));
                string source = isPt ? slot.Def.NameBr : slot.Def.NameEn;
                if (string.IsNullOrWhiteSpace(source)) source = slot.MonsterId;
                _applyHeroDamage?.Invoke(dmg, source);
            }
        }

        private bool StartSignatureSkill(MonsterSlotRuntime slot)
        {
            slot.SkillCooldown = NextRange(SignatureSkillCooldownMinSec, SignatureSkillCooldownMaxSec);
            slot.AnimDriver?.SetMoving(false);

            if (slot.SkillFlavor == SignatureFlavor.DefendWard)
            {
                slot.SkillCastActive = true;
                slot.SkillCastElapsed = 0f;
                slot.SkillCastDuration = SignatureSkillDefendSec;
                slot.SkillCastOrigin = SampleGroundSafe(slot.Root.position);
                slot.SkillCastRadius = Mathf.Clamp(slot.ScaleMeters * 1.4f, 2.8f, 5.8f);
                slot.AnimDriver?.TriggerDefend(SignatureSkillDefendSec);
                PlayEmergenceVfx(
                    slot.SkillCastOrigin,
                    slot.SkillCastRadius,
                    new Color(0.28f, 0.90f, 1.0f),
                    new Color(1.0f, 0.84f, 0.40f));
                return false;
            }

            float castDur = SignatureSkillCastSec;
            slot.SkillCastActive = true;
            slot.SkillCastElapsed = 0f;
            slot.SkillCastDuration = castDur;
            slot.SkillCastOrigin = SampleGroundSafe(slot.Root.position);
            slot.SkillCastRadius = Mathf.Clamp(slot.ScaleMeters * 1.35f + 2.6f, 4.4f, 6.8f);
            slot.TelegraphColor = slot.PrimaryColor;

            if (slot.SkillFlavor == SignatureFlavor.CastMagic)
                slot.AnimDriver?.TriggerCastMagic(castDur);
            else
                slot.AnimDriver?.TriggerSkill(castDur);

            SpawnGroundTelegraph(slot, slot.PrimaryColor);
            return true;
        }

        private bool TickActiveSkillCast(MonsterSlotRuntime slot, bool heroAlive, Vector3 heroPos, float dt, bool isPt)
        {
            slot.SkillCastElapsed += dt;
            float progress01 = slot.SkillCastDuration > 0.01f
                ? Mathf.Clamp01(slot.SkillCastElapsed / slot.SkillCastDuration)
                : 1f;

            UpdateGroundTelegraphVisual(slot, progress01);

            if (slot.SkillCastElapsed < slot.SkillCastDuration)
                return false;

            DestroyGroundTelegraph(slot);
            slot.SkillCastActive = false;
            slot.PostActionPauseTimer = PostSkillPauseSec;

            if (!slot.Alive || slot.Root == null || slot.Def == null)
                return true;

            if (slot.SkillFlavor == SignatureFlavor.DefendWard)
            {
                float maxWard = slot.MaxHp * MaxWardFractionOfMaxHp;
                slot.WardHp = Mathf.Min(maxWard, slot.WardHp + slot.MaxHp * SignatureSkillWardPct);
                return true;
            }

            _globalSkillGapTimer = GlobalSkillGapSec;
            PlayEmergenceVfx(
                slot.SkillCastOrigin,
                Mathf.Clamp(slot.SkillCastRadius * 1.05f, 3.6f, 7.6f),
                slot.PrimaryColor,
                slot.SecondaryColor);

            if (heroAlive && HorizontalDistance(heroPos, slot.SkillCastOrigin) <= slot.SkillCastRadius + 0.55f)
            {
                float dmg = Mathf.Max(1f, slot.Def.Attack * SignatureSkillDamageMult * ComputeDepthStatScale(slot));
                string skillName = isPt ? slot.Def.SignatureSkillNameBr : slot.Def.SignatureSkillNameEn;
                if (string.IsNullOrWhiteSpace(skillName))
                    skillName = isPt ? slot.Def.NameBr : slot.Def.NameEn;
                _applyHeroDamage?.Invoke(dmg, skillName);
            }

            return true;
        }

        private void CancelSkillCast(MonsterSlotRuntime slot)
        {
            if (slot == null) return;
            DestroyGroundTelegraph(slot);
            slot.SkillCastActive = false;
            slot.SkillCastElapsed = 0f;
            slot.SkillCastDuration = 0f;
        }

        private void BeginMonsterDeath(MonsterSlotRuntime slot)
        {
            if (slot == null || slot.IsDying)
                return;

            CancelSkillCast(slot);
            slot.BasicAttackPendingHit = false;
            slot.BasicAttackWindupTimer = 0f;
            slot.Alive = false;
            slot.IsDying = true;
            slot.IsRespawning = false;
            slot.InCombat = false;
            slot.ReturningToAnchor = false;
            slot.WardHp = 0f;
            slot.CurrentHp = 0f;
            slot.DeathTimer = DeathLingerSeconds;

            if (slot.HitCollider != null)
                slot.HitCollider.enabled = false;

            slot.AnimDriver?.SetMoving(false);
            slot.AnimDriver?.TriggerDeath(DeathLingerSeconds);

            OnMonsterDefeated?.Invoke(
                slot.MonsterId,
                slot.Def,
                slot.Root != null ? slot.Root.position : slot.AnchorPos);
        }

        private void TickDyingSlot(MonsterSlotRuntime slot, float dt)
        {
            slot.DeathTimer -= dt;
            float elapsed01 = Mathf.Clamp01(1f - Mathf.Max(0f, slot.DeathTimer) / DeathLingerSeconds);

            if (slot.Root != null && elapsed01 > DeathFadeStartFraction)
            {
                float fadeT = Mathf.Clamp01((elapsed01 - DeathFadeStartFraction) / (1f - DeathFadeStartFraction));
                float smoothFade = fadeT * fadeT;
                float scaleFactor = Mathf.Lerp(1.0f, DeathMinScaleFactor, smoothFade);
                slot.Root.localScale = new Vector3(scaleFactor, scaleFactor, scaleFactor);

                Vector3 ground = SampleGroundSafe(slot.Root.position);
                float baseY = ground.y + slot.BaseHoverMeters;
                float sinkY = -DeathSinkHeightRatio * slot.ScaleMeters * smoothFade;
                slot.Root.position = new Vector3(slot.Root.position.x, baseY + sinkY, slot.Root.position.z);
            }

            if (slot.DeathTimer > 0f)
                return;

            slot.IsDying = false;
            slot.DeathTimer = -1f;

            if (slot.RootGo != null)
                slot.RootGo.SetActive(false);

            float respawnSec = slot.Def != null ? slot.Def.RespawnSeconds : 54f;
            slot.IsRespawning = true;
            slot.RespawnTimer = Mathf.Max(1.0f, respawnSec);
        }

        private void TickRespawningSlot(MonsterSlotRuntime slot, float dt)
        {
            slot.RespawnTimer -= dt;
            if (slot.RespawnTimer > 0f)
                return;

            RespawnSlot(slot);
        }

        private void RespawnSlot(MonsterSlotRuntime slot)
        {
            if (slot == null)
                return;

            DriveMonsterDef nextDef = PickNextPoolSpecies(slot.Def);
            bool switchingSpecies = nextDef != null
                && !string.Equals(nextDef.MonsterId, slot.MonsterId, StringComparison.OrdinalIgnoreCase);

            if (switchingSpecies)
            {
                PopulateSlotWithSpecies(slot, nextDef, playSpawnVfx: true, useRespawnReset: true);
                return;
            }

            // Mesma especie: reutiliza o objeto existente com ResetAfterRespawn() (ja dispara TriggerSpawn()).
            float bodyR = ResolveCollisionRadius(slot);
            float bodyH = ResolveCollisionHeight(slot, bodyR);
            Vector3 groundedAnchor = ResolveClearGroundedSpot(
                SampleGroundSafe(slot.AnchorPos), slot, bodyR, bodyH);
            slot.AnchorPos = groundedAnchor;
            slot.BaseGroundY = groundedAnchor.y;
            slot.HasBaseGroundY = true;
            slot.EffectiveLevel = ResolveSlotDepthLevel(_phaseId, groundedAnchor, slot.Def != null ? slot.Def.Level : 1);

            if (slot.RootGo != null)
            {
                slot.Root.position = groundedAnchor + Vector3.up * slot.BaseHoverMeters;
                slot.Root.rotation = Quaternion.Euler(0f, NextRange(0f, 360f), 0f);
                slot.Root.localScale = Vector3.one;
                slot.RootGo.SetActive(true);
            }

            if (slot.HitCollider != null)
                slot.HitCollider.enabled = true;

            ResetSlotCombatState(slot);
            slot.AnimDriver?.ResetAfterRespawn();

            PlayEmergenceVfx(
                groundedAnchor,
                Mathf.Clamp(slot.ScaleMeters * 1.25f, 2.2f, 5.8f),
                slot.PrimaryColor,
                slot.SecondaryColor);
        }

        private bool MoveSlotTowards(MonsterSlotRuntime slot, Vector3 destination, float speed, float dt)
        {
            if (slot == null || slot.Root == null || !IsFinite(speed) || !IsFinite(dt) || dt <= 0f)
                return false;

            Vector3 current = slot.Root.position;
            if (!IsFiniteVector3(current) || !IsFiniteVector3(destination))
                return false;

            Vector3 delta = destination - current;
            delta.y = 0f;
            float dist = delta.magnitude;
            if (dist < 0.001f)
                return false;

            float step = Mathf.Min(dist, Mathf.Max(0f, speed) * dt);
            if (step <= 0.0001f)
                return false;

            float fromGroundRefY = ResolveSlotGroundY(slot, current);
            Vector3 currentGround = SampleGroundSafe(new Vector3(current.x, fromGroundRefY, current.z));
            if (!IsFiniteVector3(currentGround))
                return false;

            Vector3 fromFeet = new Vector3(current.x, currentGround.y, current.z);
            Vector3 desiredDirXZ = delta / dist;
            float bodyR = ResolveCollisionRadius(slot);
            float bodyH = ResolveCollisionHeight(slot, bodyR);

            if (!_slotDetourSides.TryGetValue(slot.Root, out int preferredSide))
                preferredSide = (slot.SlotIndex & 1) == 0 ? 1 : -1;

            if (_cachedIsWalkableXZ == null)
                _cachedIsWalkableXZ = IsCandidateWalkableXZ;
            if (_cachedSampleFloorY == null)
                _cachedSampleFloorY = SampleMoveFloorY;

            _activeMoveFromPos = fromFeet;
            _activeMoveFromY = fromFeet.y;
            _activeMoveSampleValid = false;

            Transform[] ignore = BuildIgnoreScratch(slot);
            bool moved;
            Vector3 outFeet;
            Vector3 outDirXZ;
            try
            {
                moved = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                    fromFeet,
                    desiredDirXZ,
                    step,
                    bodyR,
                    bodyH,
                    MonsterMaxStepUpMeters,
                    ref preferredSide,
                    _cachedIsWalkableXZ,
                    _cachedSampleFloorY,
                    out outFeet,
                    out outDirXZ,
                    ignore);
            }
            finally
            {
                ClearIgnoreScratch();
            }

            if (!moved || !IsFiniteVector3(outFeet))
                return false;

            _slotDetourSides[slot.Root] = preferredSide >= 0 ? 1 : -1;
            slot.BaseGroundY = outFeet.y;
            slot.HasBaseGroundY = true;
            slot.Root.position = new Vector3(outFeet.x, outFeet.y + ComputeHoverOffset(slot), outFeet.z);

            if (IsFiniteVector3(outDirXZ) && (outDirXZ.x * outDirXZ.x + outDirXZ.z * outDirXZ.z) > 0.0004f)
                FaceHorizontalDirection(slot.Root, outDirXZ, dt * 8.0f);
            else
                FaceTowardsHorizontal(slot.Root, destination, dt * 8.0f);

            return true;
        }

        private void ApplyLightweightSeparation(float dt)
        {
            if (!IsFinite(dt) || dt <= 0f)
                return;

            int count = _slots.Count;
            for (int i = 0; i < count; i++)
            {
                MonsterSlotRuntime a = _slots[i];
                if (a == null || !a.Alive || a.IsDying || a.IsRespawning || a.Root == null || a.SkillCastActive)
                    continue;

                Vector3 pa = a.Root.position;
                if (!IsFiniteVector3(pa))
                    continue;

                float aGroundY = ResolveSlotGroundY(a, pa);
                if (!IsFinite(aGroundY))
                    continue;

                Vector3 push = Vector3.zero;
                for (int j = 0; j < count; j++)
                {
                    if (i == j) continue;
                    MonsterSlotRuntime b = _slots[j];
                    if (b == null || !b.Alive || b.IsDying || b.IsRespawning || b.Root == null)
                        continue;

                    Vector3 pb = b.Root.position;
                    if (!IsFiniteVector3(pb))
                        continue;

                    float bGroundY = ResolveSlotGroundY(b, pb);
                    if (!IsFinite(bGroundY) || Mathf.Abs(aGroundY - bGroundY) > SeparationVerticalBandMeters)
                        continue;

                    float dx = pa.x - pb.x;
                    float dz = pa.z - pb.z;
                    float minDist = (a.HitRadius + b.HitRadius) * 1.15f + 0.65f;
                    float distSq = dx * dx + dz * dz;
                    if (distSq > 0.0001f && distSq < minDist * minDist)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        float overlap = (minDist - dist) / minDist;
                        push.x += (dx / dist) * overlap;
                        push.z += (dz / dist) * overlap;
                    }
                }

                float pushMagSq = push.sqrMagnitude;
                if (!IsFinite(pushMagSq) || pushMagSq <= 0.0001f)
                    continue;

                float pushMag = Mathf.Sqrt(pushMagSq);
                float pushStep = Mathf.Min(2.4f * dt, pushMag * 1.8f * dt);
                if (pushStep <= 0.0001f)
                    continue;

                Vector3 pushDir = push / pushMag;
                float candX = pa.x + pushDir.x * pushStep;
                float candZ = pa.z + pushDir.z * pushStep;
                if (!IsFinite(candX) || !IsFinite(candZ)
                    || Mathf.Abs(candX) > SectorWorldLimitMeters
                    || Mathf.Abs(candZ) > SectorWorldLimitMeters)
                {
                    continue;
                }

                Vector3 fromFeet = new Vector3(pa.x, aGroundY, pa.z);
                Vector3 candGround = SampleGroundSafe(new Vector3(candX, aGroundY, candZ));
                if (!IsFiniteVector3(candGround))
                    continue;

                if (_useCoreWalkableCheck)
                {
                    if (!TryQueryCoreFloorWalkable(_phaseId, candGround.x, candGround.z, out bool sepOk, out float sepCoreY)
                        || !sepOk || !IsFinite(sepCoreY))
                    {
                        continue;
                    }
                    if (_groundSampler != null && Mathf.Abs(candGround.y - sepCoreY) > 1.5f)
                        continue;
                    candGround.y = sepCoreY;

                    if (IsBlockedByArenaKeepOutOrGate(_phaseId, fromFeet, candGround.x, candGround.z))
                        continue;
                }

                float dy = candGround.y - aGroundY;
                if (Mathf.Abs(dy) > MonsterMaxStepFloorDeltaMeters)
                    continue;

                float bodyR = ResolveCollisionRadius(a);
                float bodyH = ResolveCollisionHeight(a, bodyR);
                float sweepGroundY = Mathf.Abs(dy) <= 0.08f
                    ? candGround.y
                    : (dy > 0f ? aGroundY : (aGroundY + candGround.y) * 0.5f);

                Transform[] ignore = BuildIgnoreScratch(a);
                bool canPush;
                try
                {
                    canPush =
                        !CharacterCollisionSweep.IsBlockedAt(candGround, candGround.y, bodyR, bodyH, MonsterMaxStepUpMeters, ignore)
                        && !CharacterCollisionSweep.IsMoveBlockedBySolid(fromFeet, candGround, sweepGroundY, bodyR, bodyH, MonsterMaxStepUpMeters, ignore);
                }
                finally
                {
                    ClearIgnoreScratch();
                }

                if (!canPush)
                    continue;

                a.BaseGroundY = candGround.y;
                a.HasBaseGroundY = true;
                a.Root.position = new Vector3(candGround.x, candGround.y + ComputeHoverOffset(a), candGround.z);
            }
        }

        private void ApplyHoverHeight(MonsterSlotRuntime slot)
        {
            if (slot.Root == null || slot.BaseHoverMeters <= 0.001f)
                return;

            Vector3 p = slot.Root.position;
            if (!IsFiniteVector3(p))
                return;

            float refY = ResolveSlotGroundY(slot, p);
            Vector3 grounded = SampleGroundSafe(new Vector3(p.x, refY, p.z));
            if (!IsFiniteVector3(grounded))
                return;

            slot.BaseGroundY = grounded.y;
            slot.HasBaseGroundY = true;
            float targetY = grounded.y + ComputeHoverOffset(slot);
            if (Mathf.Abs(p.y - targetY) > 0.005f)
            {
                slot.Root.position = new Vector3(p.x, targetY, p.z);
            }
        }

        private static float ResolveCollisionRadius(MonsterSlotRuntime slot)
        {
            float raw = slot != null && IsFinite(slot.HitRadius) && slot.HitRadius > 0f ? slot.HitRadius : 0.65f;
            return Mathf.Clamp(raw, 0.40f, 1.85f);
        }

        private static float ResolveCollisionHeight(MonsterSlotRuntime slot, float bodyRadius)
        {
            float raw = slot != null && IsFinite(slot.ScaleMeters) && slot.ScaleMeters > 0f ? slot.ScaleMeters : 2.0f;
            return Mathf.Clamp(Mathf.Max(raw, bodyRadius * 2f + 0.1f), 1.55f, 3.2f);
        }

        private static float ResolveSlotGroundY(MonsterSlotRuntime slot, Vector3 currentPos)
        {
            if (slot != null && slot.HasBaseGroundY && IsFinite(slot.BaseGroundY))
                return slot.BaseGroundY;
            float hover = slot != null && IsFinite(slot.BaseHoverMeters) ? slot.BaseHoverMeters : 0f;
            return currentPos.y - hover;
        }

        private Transform[] BuildIgnoreScratch(MonsterSlotRuntime selfSlot)
        {
            int used = 0;
            int cap = _ignoreScratch.Length;

            if (selfSlot != null && selfSlot.Root != null && used < cap)
                _ignoreScratch[used++] = selfSlot.Root;

            for (int i = 0; i < _slots.Count && used < cap; i++)
            {
                MonsterSlotRuntime other = _slots[i];
                if (other == null || ReferenceEquals(other, selfSlot))
                    continue;
                if (!other.Alive || other.IsDying || other.IsRespawning || other.Root == null)
                    continue;
                _ignoreScratch[used++] = other.Root;
            }

            for (int i = used; i < _ignoreScratchUsed; i++)
                _ignoreScratch[i] = null;
            _ignoreScratchUsed = used;
            return _ignoreScratch;
        }

        private void ClearIgnoreScratch()
        {
            for (int i = 0; i < _ignoreScratchUsed; i++)
                _ignoreScratch[i] = null;
            _ignoreScratchUsed = 0;
        }

        private bool IsCandidateWalkableXZ(float x, float z)
        {
            _activeMoveSampleValid = false;
            if (!IsFinite(x) || !IsFinite(z))
                return false;
            if (Mathf.Abs(x) > SectorWorldLimitMeters || Mathf.Abs(z) > SectorWorldLimitMeters)
                return false;

            if (_useCoreWalkableCheck && IsBlockedByArenaKeepOutOrGate(_phaseId, _activeMoveFromPos, x, z))
                return false;

            float y = _activeMoveFromY;
            if (_groundSampler != null)
            {
                Vector3 sampled = _groundSampler(new Vector3(x, _activeMoveFromY, z));
                if (!IsFiniteVector3(sampled))
                    return false;
                y = sampled.y;
            }

            if (_useCoreWalkableCheck)
            {
                if (!TryQueryCoreFloorWalkable(_phaseId, x, z, out bool coreOk, out float coreY)
                    || !coreOk || !IsFinite(coreY))
                {
                    return false;
                }
                if (_groundSampler != null && Mathf.Abs(y - coreY) > 1.5f)
                    return false;
                y = coreY;
            }

            if (Mathf.Abs(y - _activeMoveFromY) > MonsterMaxStepFloorDeltaMeters)
                return false;

            _activeMoveSampleValid = true;
            _activeMoveSampleX = x;
            _activeMoveSampleZ = z;
            _activeMoveSampleY = y;
            return true;
        }

        private float SampleMoveFloorY(float x, float z)
        {
            if (_activeMoveSampleValid
                && Mathf.Abs(x - _activeMoveSampleX) <= 0.0001f
                && Mathf.Abs(z - _activeMoveSampleZ) <= 0.0001f)
            {
                return _activeMoveSampleY;
            }

            if (!IsFinite(x) || !IsFinite(z))
                return float.NaN;

            float y = _activeMoveFromY;
            if (_groundSampler != null)
            {
                Vector3 sampled = _groundSampler(new Vector3(x, _activeMoveFromY, z));
                if (!IsFiniteVector3(sampled))
                    return float.NaN;
                y = sampled.y;
            }

            if (_useCoreWalkableCheck)
            {
                if (!TryQueryCoreFloorWalkable(_phaseId, x, z, out bool coreOk, out float coreY)
                    || !coreOk || !IsFinite(coreY))
                {
                    return float.NaN;
                }
                if (_groundSampler != null && Mathf.Abs(y - coreY) > 1.5f)
                    return float.NaN;
                y = coreY;
            }

            return y;
        }

        private Vector3 ResolveClearGroundedSpot(
            Vector3 initialGroundPos,
            MonsterSlotRuntime slot,
            float bodyRadius,
            float bodyHeight)
        {
            if (!IsFiniteVector3(initialGroundPos))
                return _anchorCenter;

            Transform[] ignore = BuildIgnoreScratch(slot);
            try
            {
                Vector3 current = initialGroundPos;
                if (!CharacterCollisionSweep.IsBlockedAt(current, current.y, bodyRadius, bodyHeight, MonsterMaxStepUpMeters, ignore))
                    return current;

                float originY = current.y;
                for (int stepIdx = 0; stepIdx < SpawnNudgeMaxAttempts; stepIdx++)
                {
                    if (!CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                            current, current.y, out Vector3 escapeDir, bodyRadius, bodyHeight, MonsterMaxStepUpMeters, ignore)
                        || !IsFiniteVector3(escapeDir))
                    {
                        break;
                    }

                    escapeDir.y = 0f;
                    float escSq = escapeDir.sqrMagnitude;
                    if (escSq <= 1e-6f)
                        break;
                    escapeDir /= Mathf.Sqrt(escSq);

                    Vector3 bestCand = current;
                    bool foundValidStep = false;
                    for (int a = 0; a < SpawnNudgeAnglesDeg.Length; a++)
                    {
                        Vector3 dir = a == 0 ? escapeDir : RotateXZ(escapeDir, SpawnNudgeAnglesDeg[a]);
                        Vector3 raw = new Vector3(
                            current.x + dir.x * SpawnNudgeStepMeters,
                            current.y,
                            current.z + dir.z * SpawnNudgeStepMeters);
                        if (!TryValidateNudgeCandidate(raw, originY, current, out Vector3 grounded))
                            continue;

                        if (!CharacterCollisionSweep.IsBlockedAt(grounded, grounded.y, bodyRadius, bodyHeight, MonsterMaxStepUpMeters, ignore))
                            return grounded;

                        if (!foundValidStep)
                        {
                            bestCand = grounded;
                            foundValidStep = true;
                        }
                    }

                    if (!foundValidStep)
                        break;

                    current = bestCand;
                }

                for (int ring = 0; ring < SpawnNudgeRingRadii.Length; ring++)
                {
                    float rad = SpawnNudgeRingRadii[ring];
                    for (int i = 0; i < 8; i++)
                    {
                        float angRad = (i * 45f) * Mathf.Deg2Rad;
                        Vector3 raw = new Vector3(
                            initialGroundPos.x + Mathf.Sin(angRad) * rad,
                            initialGroundPos.y,
                            initialGroundPos.z + Mathf.Cos(angRad) * rad);
                        if (!TryValidateNudgeCandidate(raw, originY, initialGroundPos, out Vector3 grounded))
                            continue;
                        if (!CharacterCollisionSweep.IsBlockedAt(grounded, grounded.y, bodyRadius, bodyHeight, MonsterMaxStepUpMeters, ignore))
                            return grounded;
                    }
                }

                return current;
            }
            finally
            {
                ClearIgnoreScratch();
            }
        }

        private bool TryValidateNudgeCandidate(
            Vector3 rawCandidate,
            float originY,
            Vector3 fromPos,
            out Vector3 grounded)
        {
            grounded = rawCandidate;
            if (!IsFinite(rawCandidate.x) || !IsFinite(rawCandidate.z))
                return false;
            if (Mathf.Abs(rawCandidate.x) > SectorWorldLimitMeters || Mathf.Abs(rawCandidate.z) > SectorWorldLimitMeters)
                return false;

            if (_groundSampler != null)
            {
                Vector3 sampled = _groundSampler(new Vector3(rawCandidate.x, fromPos.y, rawCandidate.z));
                if (!IsFiniteVector3(sampled))
                    return false;
                grounded = sampled;
            }

            if (_useCoreWalkableCheck)
            {
                if (!TryQueryCoreFloorWalkable(_phaseId, rawCandidate.x, rawCandidate.z, out bool coreOk, out float coreY)
                    || !coreOk || !IsFinite(coreY))
                {
                    return false;
                }
                if (_groundSampler != null && Mathf.Abs(grounded.y - coreY) > 1.5f)
                    return false;
                grounded.y = coreY;

                if (IsBlockedByArenaKeepOutOrGate(_phaseId, fromPos, grounded.x, grounded.z))
                    return false;
            }

            return Mathf.Abs(grounded.y - originY) <= MonsterMaxStepFloorDeltaMeters;
        }

        private static bool IsBlockedByArenaKeepOutOrGate(
            DriveBossPhaseId phase,
            Vector3 fromPos,
            float cx,
            float cz)
        {
            switch (phase)
            {
                case DriveBossPhaseId.FerrumIX:
                    if (IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, FerrumIXWorldData.ArenaCenterX, FerrumIXWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters))
                        return true;
                    return FerrumIXWorldData.IsCrossingBlastGate(fromPos.x, fromPos.z, cx, cz);
                case DriveBossPhaseId.NoZero:
                    if (IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, 0f, 0f, NoZeroBarrierKeepOutRadiusMeters))
                        return true;
                    return NoZeroWorldData.IsCrossingPhaseBarrier(fromPos.x, fromPos.z, cx, cz);
                case DriveBossPhaseId.MiragemDeVidro:
                    if (IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, MiragemWorldData.ArenaCenterX, MiragemWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters))
                        return true;
                    return MiragemWorldData.IsBlockedByBlindSpotSeal(false, fromPos.x, fromPos.z, cx, cz);
                case DriveBossPhaseId.SelvaVyr:
                    return IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, SelvaVyrWorldData.ArenaCenterX, SelvaVyrWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters);
                case DriveBossPhaseId.FendaDestrocos:
                    return IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, FendaDestrocosWorldData.ArenaCenterX, FendaDestrocosWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters);
                case DriveBossPhaseId.EclipsePerpetuo:
                    return IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, EclipsePerpetuoWorldData.ArenaCenterX, EclipsePerpetuoWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters);
                case DriveBossPhaseId.MarDeNevoa:
                    return IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, MarDeNevoaWorldData.ArenaCenterX, MarDeNevoaWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters);
                case DriveBossPhaseId.CoracaoAnu:
                    return IsEnteringKeepOut(fromPos.x, fromPos.z, cx, cz, CoracaoAnuWorldData.ArenaCenterX, CoracaoAnuWorldData.ArenaCenterZ, BossArenaKeepOutRadiusMeters);
                default:
                    return false;
            }
        }

        private static bool IsEnteringKeepOut(
            float fromX, float fromZ,
            float toX, float toZ,
            float centerX, float centerZ,
            float keepOutRadius)
        {
            float toDist = HorizontalDistanceXZ(toX, toZ, centerX, centerZ);
            if (toDist >= keepOutRadius)
                return false;
            float fromDist = HorizontalDistanceXZ(fromX, fromZ, centerX, centerZ);
            return fromDist >= keepOutRadius || toDist <= fromDist;
        }

        private static Vector3 RotateXZ(Vector3 dirXZ, float angleDeg)
        {
            float rad = angleDeg * Mathf.Deg2Rad;
            float cos = Mathf.Cos(rad);
            float sin = Mathf.Sin(rad);
            Vector3 rotated = new Vector3(
                dirXZ.x * cos + dirXZ.z * sin,
                0f,
                -dirXZ.x * sin + dirXZ.z * cos);
            float magSq = rotated.sqrMagnitude;
            return magSq > 1e-8f ? rotated / Mathf.Sqrt(magSq) : dirXZ;
        }

        private float ComputeHoverOffset(MonsterSlotRuntime slot)
        {
            if (slot.BaseHoverMeters <= 0.001f)
                return 0f;
            return slot.BaseHoverMeters + Mathf.Sin(_animClock * slot.HoverFreqHz + slot.PhaseSeed) * slot.HoverAmpMeters;
        }

        private bool HasAnyActiveOffensiveTelegraph()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                MonsterSlotRuntime s = _slots[i];
                if (s != null && s.Alive && s.SkillCastActive && s.SkillFlavor != SignatureFlavor.DefendWard)
                    return true;
            }
            return false;
        }

        private void SpawnGroundTelegraph(MonsterSlotRuntime slot, Color tint)
        {
            DestroyGroundTelegraph(slot);

            var go = new GameObject($"DM_Telegraph_{slot.MonsterId}");
            go.transform.SetParent(_vfxRoot, worldPositionStays: false);
            go.transform.position = slot.SkillCastOrigin + Vector3.up * 0.07f;
            go.transform.rotation = Quaternion.identity;
            float diam = slot.SkillCastRadius * 2f;
            go.transform.localScale = new Vector3(diam, 1f, diam);

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = _ringMesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            mr.sharedMaterial = _ringAdditiveMat != null ? _ringAdditiveMat : _telegraphFillMat;

            slot.TelegraphGo = go;
            slot.TelegraphRenderer = mr;
            slot.TelegraphColor = tint;
            UpdateGroundTelegraphVisual(slot, 0f);
        }

        private void UpdateGroundTelegraphVisual(MonsterSlotRuntime slot, float progress01)
        {
            if (slot.TelegraphRenderer == null || _mpb == null)
                return;

            float pulse = 0.65f + 0.35f * Mathf.Sin(progress01 * Mathf.PI * 6f);
            float alpha = Mathf.Lerp(0.32f, 0.92f, progress01) * pulse;
            Color c = slot.TelegraphColor;
            c.a = alpha;

            slot.TelegraphRenderer.GetPropertyBlock(_mpb);
            _mpb.SetColor(BaseColorId, c);
            _mpb.SetColor(ColorId, c);
            slot.TelegraphRenderer.SetPropertyBlock(_mpb);
        }

        private static void DestroyGroundTelegraph(MonsterSlotRuntime slot)
        {
            if (slot == null) return;
            if (slot.TelegraphGo != null)
            {
                DestroySafe(slot.TelegraphGo);
                slot.TelegraphGo = null;
            }
            slot.TelegraphRenderer = null;
        }

        private void PrewarmEmergencePool()
        {
            for (int i = 0; i < EmergencePoolSize; i++)
            {
                var root = new GameObject($"DM_EmergenceVfx_{i}");
                root.transform.SetParent(_vfxRoot, worldPositionStays: false);
                root.SetActive(false);

                var outer = CreateVfxQuad("OuterRing", root.transform, _ringMesh, _ringAdditiveMat);
                var inner = CreateVfxQuad("InnerDisc", root.transform, _discMesh, _glowAdditiveMat);

                _emergencePool.Add(new EmergenceVfxSlot
                {
                    Root = root,
                    OuterRing = outer,
                    InnerDisc = inner,
                    Active = false
                });
            }
        }

        private static MeshRenderer CreateVfxQuad(string quadName, Transform parent, Mesh mesh, Material mat)
        {
            var go = new GameObject(quadName);
            go.transform.SetParent(parent, worldPositionStays: false);
            go.transform.localPosition = Vector3.up * 0.06f;

            var mf = go.AddComponent<MeshFilter>();
            mf.sharedMesh = mesh;

            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            mr.lightProbeUsage = LightProbeUsage.Off;
            mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            if (mat != null) mr.sharedMaterial = mat;
            return mr;
        }

        private void PlayEmergenceVfx(Vector3 worldPos, float targetRadius, Color primary, Color secondary)
        {
            if (_emergencePool.Count == 0)
                return;

            EmergenceVfxSlot chosen = null;
            float oldest = -1f;
            for (int i = 0; i < _emergencePool.Count; i++)
            {
                EmergenceVfxSlot candidate = _emergencePool[i];
                if (candidate == null || candidate.Root == null)
                    continue;
                if (!candidate.Active)
                {
                    chosen = candidate;
                    break;
                }
                if (candidate.Elapsed > oldest)
                {
                    oldest = candidate.Elapsed;
                    chosen = candidate;
                }
            }

            if (chosen == null || chosen.Root == null)
                return;

            Vector3 grounded = SampleGroundSafe(worldPos);
            chosen.Root.transform.position = grounded;
            chosen.Root.SetActive(true);
            chosen.Active = true;
            chosen.Elapsed = 0f;
            chosen.Duration = EmergenceVfxDurationSec;
            chosen.TargetRadius = Mathf.Max(1.6f, targetRadius);
            chosen.Primary = primary;
            chosen.Secondary = secondary;
            ApplyEmergenceVisual(chosen, 0f);
        }

        private void TickEmergencePool(float dt)
        {
            for (int i = 0; i < _emergencePool.Count; i++)
            {
                EmergenceVfxSlot v = _emergencePool[i];
                if (v == null || !v.Active) continue;

                v.Elapsed += dt;
                float u = Mathf.Clamp01(v.Elapsed / Mathf.Max(0.1f, v.Duration));
                if (u >= 1f)
                {
                    v.Active = false;
                    if (v.Root != null) v.Root.SetActive(false);
                    continue;
                }
                ApplyEmergenceVisual(v, u);
            }
        }

        private void ApplyEmergenceVisual(EmergenceVfxSlot v, float u)
        {
            if (_mpb == null) return;
            float ease = 1f - (1f - u) * (1f - u);
            float diam = v.TargetRadius * 2f * Mathf.Lerp(0.28f, 1.15f, ease);
            float fade = Mathf.Clamp01(1f - u);

            if (v.OuterRing != null)
            {
                v.OuterRing.transform.localScale = new Vector3(diam, 1f, diam);
                Color c = v.Primary;
                c.a = fade * 0.85f;
                v.OuterRing.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(ColorId, c);
                v.OuterRing.SetPropertyBlock(_mpb);
            }

            if (v.InnerDisc != null)
            {
                float innerDiam = diam * 0.65f;
                v.InnerDisc.transform.localScale = new Vector3(innerDiam, 1f, innerDiam);
                Color c = v.Secondary;
                c.a = fade * 0.48f;
                v.InnerDisc.GetPropertyBlock(_mpb);
                _mpb.SetColor(BaseColorId, c);
                _mpb.SetColor(ColorId, c);
                v.InnerDisc.SetPropertyBlock(_mpb);
            }
        }

        private void BuildSharedProceduralAssets()
        {
            _softRingTex = BuildSoftRingTexture();
            _softGlowTex = BuildSoftGlowTexture();
            _ownedTextures.Add(_softRingTex);
            _ownedTextures.Add(_softGlowTex);

            Shader additiveShader = FindUrpVfxShader(preferParticles: true);
            Shader fillShader = FindUrpVfxShader(preferParticles: false);

            _ringAdditiveMat = CreateUrpTransparentMaterial("DM_RingAdditive", additiveShader, _softRingTex);
            _glowAdditiveMat = CreateUrpTransparentMaterial("DM_GlowAdditive", additiveShader, _softGlowTex);
            _telegraphFillMat = CreateUrpTransparentMaterial("DM_TelegraphFill", fillShader, _softGlowTex);

            _ringMesh = BuildQuadMesh("DM_Mesh_Ring");
            _discMesh = BuildQuadMesh("DM_Mesh_Disc");
        }

        private Texture2D BuildSoftRingTexture()
        {
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "DM_Tex_SoftRing",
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
                    float outerRing = Mathf.Exp(-Mathf.Pow((r - 0.80f) / 0.10f, 2f));
                    float innerFill = r < 0.78f ? Mathf.Lerp(0.06f, 0.20f, r / 0.78f) : 0f;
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
                name = "DM_Tex_SoftGlow",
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

        private Material CreateUrpTransparentMaterial(string matName, Shader shader, Texture2D tex)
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
            if (m.HasProperty(BlendId)) m.SetFloat(BlendId, 2f);
            if (m.HasProperty(AlphaClipId)) m.SetFloat(AlphaClipId, 0f);
            if (m.HasProperty(ZWriteId)) m.SetFloat(ZWriteId, 0f);
            if (m.HasProperty(CullId)) m.SetInt(CullId, (int)CullMode.Off);
            if (m.HasProperty(SrcBlendId)) m.SetInt(SrcBlendId, (int)BlendMode.SrcAlpha);
            if (m.HasProperty(DstBlendId)) m.SetInt(DstBlendId, (int)BlendMode.One);
            if (m.HasProperty(SrcBlendAlphaId)) m.SetInt(SrcBlendAlphaId, (int)BlendMode.One);
            if (m.HasProperty(DstBlendAlphaId)) m.SetInt(DstBlendAlphaId, (int)BlendMode.One);

            m.SetOverrideTag("RenderType", "Transparent");
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            m.DisableKeyword("_ALPHATEST_ON");
            m.DisableKeyword("_BLENDMODE_ADD");
            m.DisableKeyword("_BLENDMODE_MULTIPLY");
            m.SetShaderPassEnabled("DepthOnly", false);
            m.SetShaderPassEnabled("SHADOWCASTER", false);
            m.renderQueue = (int)RenderQueue.Transparent + 10;

            _ownedMaterials.Add(m);
            return m;
        }

        private Material CreateUrpOpaqueMaterial(
            string matName,
            Shader shader,
            Color baseColor,
            Color emissionColor,
            float metallic,
            float smoothness,
            List<Material> ownerList = null)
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

            if (ownerList != null)
                ownerList.Add(m);
            else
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

            return Shader.Find("Universal Render Pipeline/Lit");
        }

        private static Shader FindUrpLitShader()
        {
            Shader s = Shader.Find("Universal Render Pipeline/Lit");
            if (s != null) return s;
            s = Shader.Find("Universal Render Pipeline/Simple Lit");
            if (s != null) return s;
            return Shader.Find("Universal Render Pipeline/Unlit");
        }

        private static int MapRigArchetypeToDriverInt(DriveMonsterRigArchetype rig)
        {
            switch (rig)
            {
                case DriveMonsterRigArchetype.Biped: return 0;
                case DriveMonsterRigArchetype.BipedTail: return 1;
                case DriveMonsterRigArchetype.Winged: return 2;
                case DriveMonsterRigArchetype.JellyHover: return 3;
                case DriveMonsterRigArchetype.Quadruped: return 4;
                case DriveMonsterRigArchetype.Crustacean: return 5;
                case DriveMonsterRigArchetype.Serpent: return 1;
                case DriveMonsterRigArchetype.Blob: return 5;
                default: return 0;
            }
        }

        private static float ComputePatrolRadius(DriveMonsterDef def)
        {
            float leash = def != null ? def.LeashRangeMeters : 0f;
            return Mathf.Clamp(Mathf.Min(7.0f, Mathf.Max(4.0f, leash * 0.25f)), 3.2f, 7.5f);
        }

        private static float ComputeLeashRange(DriveMonsterDef def)
        {
            float aggroRange = Mathf.Max(5.5f, def != null ? def.AggroRangeMeters : 5.5f);
            float rawLeash = def != null ? def.LeashRangeMeters : 0f;
            return Mathf.Max(aggroRange + 6.0f, rawLeash);
        }

        private static void ResolveHoverParameters(
            DriveMonsterLocomotionMode mode,
            float scaleMeters,
            out float baseHover,
            out float amp,
            out float freq)
        {
            switch (mode)
            {
                case DriveMonsterLocomotionMode.Hovering:
                    baseHover = Mathf.Clamp(0.68f + scaleMeters * 0.14f, 0.65f, 1.85f);
                    amp = 0.24f;
                    freq = 2.05f;
                    break;
                case DriveMonsterLocomotionMode.Floating3D:
                    baseHover = Mathf.Clamp(1.55f + scaleMeters * 0.22f, 1.40f, 3.40f);
                    amp = 0.52f;
                    freq = 1.55f;
                    break;
                default:
                    baseHover = 0f;
                    amp = 0f;
                    freq = 0f;
                    break;
            }
        }

        private static float ResolveMoveSpeed(DriveMonsterRigArchetype rig, DriveMonsterLocomotionMode mode)
        {
            if (mode == DriveMonsterLocomotionMode.Floating3D) return 4.6f;
            if (mode == DriveMonsterLocomotionMode.Hovering) return 4.9f;
            switch (rig)
            {
                case DriveMonsterRigArchetype.Quadruped: return 5.6f;
                case DriveMonsterRigArchetype.Winged: return 5.4f;
                case DriveMonsterRigArchetype.Crustacean: return 3.9f;
                case DriveMonsterRigArchetype.Blob: return 3.2f;
                case DriveMonsterRigArchetype.Serpent: return 4.4f;
                default: return 4.5f;
            }
        }

        private static SignatureFlavor ResolveSignatureFlavor(DriveMonsterRigArchetype rig, int slotIndex)
        {
            switch (rig)
            {
                case DriveMonsterRigArchetype.Crustacean:
                    return (slotIndex % 2 == 0) ? SignatureFlavor.DefendWard : SignatureFlavor.StrikeSkill;
                case DriveMonsterRigArchetype.Blob:
                    return (slotIndex % 2 == 0) ? SignatureFlavor.DefendWard : SignatureFlavor.CastMagic;
                case DriveMonsterRigArchetype.JellyHover:
                case DriveMonsterRigArchetype.Winged:
                case DriveMonsterRigArchetype.Serpent:
                    return SignatureFlavor.CastMagic;
                default:
                    return (slotIndex % 3 == 0) ? SignatureFlavor.CastMagic : SignatureFlavor.StrikeSkill;
            }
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

        private static uint HashSlot(DriveBossPhaseId phase, int slotIndex)
        {
            unchecked
            {
                uint x = (uint)phase * 73856093u ^ (uint)(slotIndex + 1) * 19349663u ^ 0x9E3779B9u;
                x ^= x >> 16;
                x *= 0x7FEB352Du;
                x ^= x >> 15;
                x *= 0x846CA68Bu;
                x ^= x >> 16;
                return x;
            }
        }

        private float NextRange(float minVal, float maxVal)
        {
            unchecked
            {
                uint x = _rngState;
                x ^= x << 13;
                x ^= x >> 17;
                x ^= x << 5;
                _rngState = x != 0u ? x : 0x9E3779B9u;
                float t = (_rngState & 0x00FFFFFFu) / 16777215f;
                return Mathf.Lerp(minVal, maxVal, t);
            }
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static void FaceTowardsHorizontal(Transform t, Vector3 targetPos, float slerpFactor)
        {
            if (t == null || !IsFiniteVector3(targetPos)) return;
            Vector3 pos = t.position;
            if (!IsFiniteVector3(pos)) return;
            Vector3 dir = targetPos - pos;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.0004f) return;
            Quaternion goal = Quaternion.LookRotation(dir.normalized, Vector3.up);
            t.rotation = Quaternion.Slerp(t.rotation, goal, Mathf.Clamp01(slerpFactor));
        }

        private static void FaceHorizontalDirection(Transform t, Vector3 dirXZ, float slerpFactor)
        {
            if (t == null || !IsFiniteVector3(dirXZ)) return;
            Vector3 dir = new Vector3(dirXZ.x, 0f, dirXZ.z);
            float magSq = dir.sqrMagnitude;
            if (magSq < 0.0004f) return;
            Quaternion goal = Quaternion.LookRotation(dir / Mathf.Sqrt(magSq), Vector3.up);
            t.rotation = Quaternion.Slerp(t.rotation, goal, Mathf.Clamp01(slerpFactor));
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrWhiteSpace(hex) && ColorUtility.TryParseHtmlString(hex.Trim(), out Color parsed))
                return parsed;
            return fallback;
        }

        private static void DestroySafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private void OnDestroy()
        {
            if (_disposed) return;
            _disposed = true;
            OnMonsterDefeated = null;

            if (ActiveDirectors.TryGetValue(_phaseId, out DriveMonsterFieldDirector current)
                && ReferenceEquals(current, this))
            {
                ActiveDirectors.Remove(_phaseId);
            }

            for (int i = 0; i < _slots.Count; i++)
            {
                ReleaseSlotSpeciesObject(_slots[i]);
            }
            _slots.Clear();
            _slotByMonsterId.Clear();
            _activeMonsterIds.Clear();
            _slotDetourSides.Clear();
            Array.Clear(_ignoreScratch, 0, _ignoreScratch.Length);
            _ignoreScratchUsed = 0;
            _cachedIsWalkableXZ = null;
            _cachedSampleFloorY = null;
            _activeMoveSampleValid = false;
            _phasePool.Clear();
            _sectorAnchors.Clear();
            _useCoreWalkableCheck = false;

            for (int i = 0; i < _emergencePool.Count; i++)
            {
                if (_emergencePool[i] != null && _emergencePool[i].Root != null)
                    DestroySafe(_emergencePool[i].Root);
            }
            _emergencePool.Clear();

            if (_monstersRoot != null)
            {
                DestroySafe(_monstersRoot.gameObject);
                _monstersRoot = null;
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

            _ringAdditiveMat = null;
            _glowAdditiveMat = null;
            _telegraphFillMat = null;
            _ringMesh = null;
            _discMesh = null;
            _softRingTex = null;
            _softGlowTex = null;
        }
    }
}
