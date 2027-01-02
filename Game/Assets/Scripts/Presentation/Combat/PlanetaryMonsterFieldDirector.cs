using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Diretor compartilhado de campo para os Monstros Planetarios AAA articulados
    /// (Mapas 3 a 9).
    /// - Gera spawns estratificados via <see cref="PlanetaryMonsterMovementRules.GenerateInitialMapSpawns"/>.
    /// - Gerencia modelos FBX, escala, CapsuleCollider, animacao 8 clipes (<see cref="PlanetaryMonsterAnimationDriver"/>),
    ///   VFX 3D (<see cref="PlanetaryMonsterVfxFactory"/>) e overlay UI Toolkit (<see cref="PlanetaryMonsterSkillUxOverlay"/>).
    /// - Executa locomocao anti-amontoamento 3 camadas, IA justa (max. 1 telegrafo ofensivo simultaneo),
    ///   postura Defend reativa (-40% dano + domo Ward), persistencia de morte (2.10s) e respawn seguro (36-60s).
    /// </summary>
    public sealed class PlanetaryMonsterFieldDirector : MonoBehaviour
    {
        private const float DeathPersistDurationSec = 2.10f;
        private const float DefendStanceDurationSec = 2.40f;
        private const float DefendStanceCooldownSec = 14.0f;
        private const float DefendMitigationMult = 0.60f;
        private const float SustainedFocusThresholdSec = 14.0f;
        private const float WardRegenDelaySec = 8.0f;
        private const float WardRegenPctPerSec = 0.08f;
        private const float TargetCardSelectedMaxRangeMeters = 68.0f;
        private const float TelegraphBannerMinRangeMeters = 22.0f;
        private const float TelegraphBannerMaxRangeMeters = 32.0f;
        private const float ConeBreathHalfAngleDeg = 22.0f;
        private const float HitFlashCooldownSec = 0.18f;
        private const float MaxCombatLineYDelta = 3.5f;
        private const float ReflectDamageRatio = 0.25f;
        private const int MaxSkillsPerMonster = 6;
        private const float ObstacleCheckMaxRangeMeters = 85.0f;
        private const float ObstacleCheckMaxRangeSq = ObstacleCheckMaxRangeMeters * ObstacleCheckMaxRangeMeters;
        private const float MaxObstacleAvoidStepMeters = 2.5f;
        private const int SpawnOverlapMaxAttempts = 6;

        private static readonly float ConeBreathCosHalfAngle = Mathf.Cos(ConeBreathHalfAngleDeg * Mathf.Deg2Rad);
        private static Mesh _coneTelegraphMesh;

        private sealed class ActiveDebuffEntry
        {
            public StatusEffectType Effect;
            public string SkillIconResourcePath;
            public float RemainingSec;
            public float TotalDurationSec;
            public string PrimaryHex;
        }

        private sealed class PlanetaryMonsterInstance : IWorldCombatTarget
        {
            public PlanetaryMonsterFieldDirector Owner;
            public PlanetaryMonsterSpeciesDef Species;
            public int InstanceIndex;
            public string SpawnId;
            public int Level;
            public float MaxHp;
            public float Hp;
            public float MaxWard;
            public float Ward;
            public float Attack;
            public float SkillPower;
            public float Defense;
            public bool Alive = true;
            public float DeathPersistTimer;
            public float RespawnTimer;
            public float PhaseOffset;
            public float AttackCooldown;
            public readonly float[] SkillCooldowns = new float[MaxSkillsPerMonster];
            public int CastingSkillIndex = -1;
            public float CastElapsed;
            public float CastDuration;
            public Vector3 CastForward = Vector3.forward;
            public GameObject TelegraphRingGo;
            public bool ActiveCastUsesPositionalUltVfx;
            public float ActiveCastUltRadius;
            public string ActiveCastUltPaletteKey;
            public Vector3 ActiveCastUltOrigin;
            public GameObject ActiveWardDomeGo;
            public float DefendTimer;
            public float ReactiveDefendCooldown;
            public float SustainedFocusTimer;
            public float TimeSinceDamaged = 999f;
            public float AggroHoldTimer;
            public float HitSparkCooldown;
            public bool InCombat;
            public Vector3 HomePos;
            public Transform Root;
            public Transform ModelRoot;
            public PlanetaryMonsterAnimationDriver AnimDriver;
            public PlanetaryMotionAgent Agent;
            public float PrevX;
            public float PrevY;
            public float PrevZ;
            public float PrevFloorY;
            public int PreferredDetourSide;
            public Color PrimaryColor;
            public Color SecondaryColor;
            public readonly List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>(4);

            string IWorldCombatTarget.SpawnId => SpawnId;
            string IWorldCombatTarget.SpeciesId => Species != null ? Species.SpeciesId : string.Empty;
            string IWorldCombatTarget.DisplayName => Species != null ? Species.NamePt : string.Empty;
            int IWorldCombatTarget.Level => Level;
            bool IWorldCombatTarget.IsMiniBoss => Species != null && Species.ThreatTier == PlanetaryMonsterThreatTier.Elite;
            bool IWorldCombatTarget.IsFinalBoss => Species != null && Species.ThreatTier == PlanetaryMonsterThreatTier.Apex;
            bool IWorldCombatTarget.IsBoss => Species != null && Species.ThreatTier == PlanetaryMonsterThreatTier.Apex;
            MonsterCombatRank IWorldCombatTarget.Rank => ResolveRank(Species);
            bool IWorldCombatTarget.Alive { get => Alive; set => Alive = value; }
            float IWorldCombatTarget.Hp { get => Hp; set => Hp = Mathf.Clamp(value, 0f, MaxHp); }
            float IWorldCombatTarget.MaxHp => MaxHp;
            float IWorldCombatTarget.Defense => Defense;
            float IWorldCombatTarget.VisualHeightMeters => Species != null ? Species.ScaleMeters : 2.5f;
            int IWorldCombatTarget.BossPhase { get; set; } = 1;
            Vector3 IWorldCombatTarget.WorldPosition => Root != null ? Root.position : HomePos;
            Vector3 IWorldCombatTarget.HomePosition => HomePos;
            Transform IWorldCombatTarget.Transform => Root;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => Statuses;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                Owner?.ApplyDamageToInstance(this, rawDamage, isCrit, skillTag, element, attackArc);
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                Owner?.ResetSingleInstanceState(this);
            }
        }

        private PlanetaryMonsterMapId _mapId;
        private Transform _worldRoot;
        private Transform _rosterRoot;
        private IWorldCombatHost _combatHost;
        private PlanetaryFloorSampler _sampleFloor;
        private PlanetaryBoundaryBlocker _isGateBlocked;
        private IReadOnlyList<PlanetaryKeepOutZone> _keepOuts;
        private Action<int, string, StatusEffectType, float, PlanetaryMonsterSkillDef> _onDamageHero;
        private Action<IWorldCombatTarget, PlanetaryMonsterSpeciesDef, int> _onDefeated;

        private readonly List<PlanetaryMonsterInstance> _instances = new List<PlanetaryMonsterInstance>(36);
        private readonly List<PlanetaryMotionAgent> _motionAgents = new List<PlanetaryMotionAgent>(36);
        private readonly List<ActiveDebuffEntry> _activeDebuffs = new List<ActiveDebuffEntry>(6);
        private readonly List<PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData> _debuffSnapshot = new List<PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData>(6);
        private readonly Transform[] _ignoreScratch = new Transform[2];

        private Func<float, float, bool> _avoidanceWalkableFn;
        private Func<float, float, float> _avoidanceSampleFloorFn;
        private float _activeAvoidFromX;
        private float _activeAvoidFromZ;
        private float _activeAvoidFromFloorY;
        private bool _activeAvoidRespectKeepOuts;

        private PlanetaryMonsterSkillUxOverlay _uiOverlay;
        private BossPositionalUltimateVfxController _positionalUltVfx;
        private GameObject _positionalUltVfxGo;
        private uint _rngState = 0x9E3779B9u;
        private System.Random _managedRng;
        private int _respawnCounter;
        private bool _initialized;
        private bool _disposed;
        private bool _lastIsPortuguese = true;

        public void Initialize(
            PlanetaryMonsterMapId mapId,
            Transform worldRoot,
            IWorldCombatHost combatHost,
            PlanetaryFloorSampler sampleFloor,
            PlanetaryBoundaryBlocker isGateBlocked,
            IReadOnlyList<PlanetaryKeepOutZone> keepOuts,
            Vector3 heroStartPos,
            Action<int, string, StatusEffectType, float, PlanetaryMonsterSkillDef> onDamageHero,
            Action<IWorldCombatTarget, PlanetaryMonsterSpeciesDef, int> onDefeated,
            int seed = 0)
        {
            if (_initialized)
                Dispose();

            _disposed = false;
            _mapId = mapId;
            _worldRoot = worldRoot;
            _combatHost = combatHost;
            _sampleFloor = sampleFloor;
            _isGateBlocked = isGateBlocked;
            _keepOuts = keepOuts;
            _onDamageHero = onDamageHero;
            _onDefeated = onDefeated;

            int resolvedSeed = seed != 0 ? seed : unchecked(System.Environment.TickCount ^ ((int)mapId * 7919) ^ 0x51C3A21);
            if (resolvedSeed == 0) resolvedSeed = 424242;
            _rngState = (uint)(resolvedSeed ^ unchecked((int)0x9E3779B9));
            if (_rngState == 0u) _rngState = 0x6D2B79F5u;
            _managedRng = new System.Random(resolvedSeed);
            _respawnCounter = 0;

            var hostGo = new GameObject($"PlanetaryMonsters_{mapId}");
            if (_worldRoot != null)
                hostGo.transform.SetParent(_worldRoot, false);
            _rosterRoot = hostGo.transform;

            _instances.Clear();
            _motionAgents.Clear();
            _activeDebuffs.Clear();
            _debuffSnapshot.Clear();
            Physics.SyncTransforms();

            var spawnRecords = PlanetaryMonsterMovementRules.GenerateInitialMapSpawns(
                mapId,
                resolvedSeed,
                keepOuts,
                heroStartPos.x,
                heroStartPos.z,
                sampleFloor,
                isGateBlocked);

            for (int i = 0; i < spawnRecords.Count; i++)
            {
                var rec = spawnRecords[i];
                var species = PlanetaryMonsterCatalog.GetSpecies(rec.SpeciesId);
                if (species == null) continue;
                var inst = CreateMonsterInstance(species, rec, i);
                if (inst != null)
                {
                    _instances.Add(inst);
                    _motionAgents.Add(inst.Agent);
                }
            }

            EnsureOverlayMounted();
            _uiOverlay?.HideAll();

            _initialized = true;
        }

        public void Tick(
            float dt,
            Vector3 heroPos,
            bool combatAllowed,
            bool uiBlocked,
            bool isPortuguese,
            IWorldCombatTarget activeSelectedTarget,
            bool isAutoAttacking)
        {
            if (!_initialized || _disposed) return;

            dt = Mathf.Clamp(dt, 0f, 0.1f);
            _lastIsPortuguese = isPortuguese;
            bool overlaySuppressed = uiBlocked || MenuOpenState.BigMapOpen || UIInputBlocker.IsModalOpen;

            if (overlaySuppressed)
            {
                for (int i = 0; i < _instances.Count; i++)
                {
                    var inst = _instances[i];
                    if (inst != null && inst.TelegraphRingGo != null && inst.TelegraphRingGo.activeSelf)
                        inst.TelegraphRingGo.SetActive(false);
                }
                if (_positionalUltVfxGo != null && _positionalUltVfxGo.activeSelf)
                    _positionalUltVfxGo.SetActive(false);
                HideOverlay();
                return;
            }

            if (_positionalUltVfxGo != null && !_positionalUltVfxGo.activeSelf)
                _positionalUltVfxGo.SetActive(true);

            EnsureOverlayMounted();
            _uiOverlay?.SetVisible(true);

            TickActiveDebuffs(dt);

            // Verifica se ha algum outro monstro com telegrafo ofensivo ativo neste frame
            int activeTelegraphIndex = -1;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.CastingSkillIndex < 0) continue;
                var activeSkill = inst.Species != null ? inst.Species.GetSkill(inst.CastingSkillIndex) : null;
                if (IsOffensiveTelegraphSkill(activeSkill))
                {
                    activeTelegraphIndex = i;
                    break;
                }
            }

            Transform heroTransform = _combatHost != null ? _combatHost.HeroTransform : null;

            // 1. Atualiza timers de morte/respawn, status, cooldowns e estado de aggro
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || inst.Root == null) continue;

                if (!inst.Alive)
                {
                    if (inst.DeathPersistTimer > 0f)
                    {
                        inst.DeathPersistTimer -= dt;
                        inst.AnimDriver?.TickAnimation(dt, 0f, 0f, false, inst.PhaseOffset);
                        if (inst.DeathPersistTimer <= 0f)
                            inst.Root.gameObject.SetActive(false);
                    }

                    if (inst.RespawnTimer > 0f)
                    {
                        inst.RespawnTimer -= dt;
                        if (inst.RespawnTimer <= 0f)
                            RespawnInstance(inst, heroPos);
                    }
                    continue;
                }

                TickStatuses(inst, dt);
                inst.TimeSinceDamaged += dt;
                inst.HitSparkCooldown = Mathf.Max(0f, inst.HitSparkCooldown - dt);
                inst.ReactiveDefendCooldown = Mathf.Max(0f, inst.ReactiveDefendCooldown - dt);
                inst.AttackCooldown = Mathf.Max(0f, inst.AttackCooldown - dt);
                int skillCount = GetSkillCount(inst.Species);
                for (int s = 0; s < skillCount; s++)
                {
                    // Cooldown real comeca apos concluir/cancelar a conjuracao daquele slot.
                    if (inst.CastingSkillIndex != s)
                        inst.SkillCooldowns[s] = Mathf.Max(0f, inst.SkillCooldowns[s] - dt);
                }

                if (inst.DefendTimer > 0f)
                {
                    inst.DefendTimer -= dt;
                    if (inst.DefendTimer <= 0f)
                    {
                        inst.DefendTimer = 0f;
                        CleanupWardDome(inst);
                    }
                }

                if (inst.TimeSinceDamaged >= WardRegenDelaySec && !inst.InCombat && inst.Ward < inst.MaxWard)
                    inst.Ward = Mathf.Min(inst.MaxWard, inst.Ward + inst.MaxWard * WardRegenPctPerSec * dt);

                if (inst.TimeSinceDamaged > 4.5f)
                    inst.SustainedFocusTimer = Mathf.Max(0f, inst.SustainedFocusTimer - dt * 1.5f);

                if (inst.AggroHoldTimer > 0f)
                    inst.AggroHoldTimer -= dt;

                float distToHero = HorizontalDistance(heroPos, inst.Root.position);
                bool isSelected = ReferenceEquals(activeSelectedTarget, inst);

                if (combatAllowed)
                {
                    bool withinAggroCandidate = distToHero <= inst.Species.AggroRangeMeters || (isAutoAttacking && isSelected);
                    if (withinAggroCandidate && HasClearLineAndHeight(GetGroundAnchoredPosition(inst), heroPos, inst.Root, heroTransform))
                    {
                        inst.InCombat = true;
                        inst.AggroHoldTimer = Mathf.Max(inst.AggroHoldTimer, 6.0f);
                    }
                    else if (inst.InCombat && distToHero > inst.Species.AggroRangeMeters * 1.85f && inst.AggroHoldTimer <= 0f)
                    {
                        inst.InCombat = false;
                        inst.SustainedFocusTimer = 0f;
                        inst.AggroHoldTimer = 0f;
                        CancelActiveCast(inst);
                        ClearDefendState(inst);
                        if (activeTelegraphIndex == i)
                            activeTelegraphIndex = -1;
                    }
                }
                else
                {
                    inst.InCombat = false;
                    inst.SustainedFocusTimer = 0f;
                    inst.AggroHoldTimer = 0f;
                    CancelActiveCast(inst);
                    ClearDefendState(inst);
                    if (activeTelegraphIndex == i)
                        activeTelegraphIndex = -1;
                }

                if (inst.CastingSkillIndex >= 0 && IsCastBlockedByStatus(inst))
                {
                    CancelActiveCast(inst);
                    if (activeTelegraphIndex == i)
                        activeTelegraphIndex = -1;
                }
                else if (inst.CastingSkillIndex >= 0 && inst.TelegraphRingGo != null && !inst.TelegraphRingGo.activeSelf)
                {
                    inst.TelegraphRingGo.SetActive(true);
                }

                inst.Agent.Defending = inst.DefendTimer > 0f;
                inst.Agent.Casting = inst.CastingSkillIndex >= 0;
            }

            // 2. Locomocao 3 camadas + relaxamento par-a-par anti-amontoamento
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Agent == null) continue;

                var a = inst.Agent;
                bool isGroundedPrev = inst.Species != null && inst.Species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
                float fallbackX = IsFinite(inst.HomePos.x) ? inst.HomePos.x : (inst.Root != null && IsFinite(inst.Root.position.x) ? inst.Root.position.x : 0f);
                float fallbackY = IsFinite(inst.HomePos.y) ? inst.HomePos.y : (inst.Root != null && IsFinite(inst.Root.position.y) ? inst.Root.position.y : 0f);
                float fallbackZ = IsFinite(inst.HomePos.z) ? inst.HomePos.z : (inst.Root != null && IsFinite(inst.Root.position.z) ? inst.Root.position.z : 0f);

                if (!IsFinite(a.X) || !IsFinite(a.Z) || !IsFinite(a.FloorY))
                {
                    a.X = fallbackX;
                    a.Z = fallbackZ;
                    a.FloorY = fallbackY;
                    a.Y = isGroundedPrev ? fallbackY : fallbackY + Mathf.Max(0f, a.HoverHeight);
                    a.Vx = 0f;
                    a.Vz = 0f;
                }
                else if (!IsFinite(a.Y))
                {
                    a.Y = isGroundedPrev ? a.FloorY : a.FloorY + Mathf.Max(0f, a.HoverHeight);
                }

                inst.PrevX = a.X;
                inst.PrevY = a.Y;
                inst.PrevZ = a.Z;
                inst.PrevFloorY = a.FloorY;

                PlanetaryMonsterMovementRules.StepPlanetaryLocomotion(
                    _motionAgents,
                    i,
                    dt,
                    heroPos.x,
                    heroPos.z,
                    combatAllowed,
                    inst.InCombat,
                    _keepOuts,
                    _sampleFloor,
                    _isGateBlocked,
                    _mapId,
                    ref _rngState);
            }

            PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                _motionAgents,
                _keepOuts,
                _sampleFloor,
                _isGateBlocked,
                iterations: 6);

            // Impede que um segundo monstro inicie telegrafo no mesmo frame em que outro encerrou/cancelou.
            bool telegraphSlotOccupiedThisFrame = activeTelegraphIndex >= 0;

            // 3. Colisao fisica contra props 3D, sincroniza Transform, executa IA de ataque/skills e anima clipes
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null || inst.Agent == null) continue;

                var a = inst.Agent;
                bool isGrounded = inst.Species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
                EnforcePhysicsObstacleCollision(inst, i, dt, heroPos, heroTransform, isGrounded);

                if (!IsFinite(a.YawRad)) a.YawRad = 0f;
                if (!IsFinite(a.RollDeg)) a.RollDeg = 0f;
                if (!IsFinite(a.Vx) || !IsFinite(a.Vz)) { a.Vx = 0f; a.Vz = 0f; }

                float worldY = isGrounded ? a.FloorY : a.Y;
                if (IsFinite(a.X) && IsFinite(worldY) && IsFinite(a.Z))
                    inst.Root.position = new Vector3(a.X, worldY, a.Z);

                if (inst.CastingSkillIndex >= 0)
                {
                    var castSkill = inst.Species.GetSkill(inst.CastingSkillIndex);
                    if (castSkill != null && castSkill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath && inst.CastForward.sqrMagnitude > 0.001f)
                    {
                        a.YawRad = Mathf.Atan2(inst.CastForward.x, inst.CastForward.z);
                        inst.Root.rotation = Quaternion.LookRotation(inst.CastForward, Vector3.up);
                    }
                    else
                    {
                        inst.Root.rotation = Quaternion.Euler(0f, a.YawRad * Mathf.Rad2Deg, 0f);
                    }
                }
                else
                {
                    inst.Root.rotation = Quaternion.Euler(0f, a.YawRad * Mathf.Rad2Deg, 0f);
                }

                float speedSq = a.Vx * a.Vx + a.Vz * a.Vz;
                float speed01 = Mathf.Clamp01(Mathf.Sqrt(speedSq) / Mathf.Max(0.5f, a.MoveSpeed));

                if (combatAllowed)
                {
                    float distToHero = HorizontalDistance(heroPos, inst.Root.position);
                    bool canCastNew = !telegraphSlotOccupiedThisFrame;
                    bool startedOffensiveTelegraph = TickInstanceCombatAi(inst, heroPos, distToHero, dt, canCastNew);
                    if (startedOffensiveTelegraph)
                    {
                        activeTelegraphIndex = i;
                        telegraphSlotOccupiedThisFrame = true;
                    }
                    else if (activeTelegraphIndex == i && inst.CastingSkillIndex < 0)
                    {
                        activeTelegraphIndex = -1;
                    }
                }
                else if (inst.CastingSkillIndex >= 0)
                {
                    CancelActiveCast(inst);
                    if (activeTelegraphIndex == i)
                        activeTelegraphIndex = -1;
                }

                inst.Agent.Defending = inst.DefendTimer > 0f;
                inst.Agent.Casting = inst.CastingSkillIndex >= 0;

                float rollDeg = isGrounded ? 0f : a.RollDeg;
                inst.AnimDriver?.TickAnimation(dt, speed01, rollDeg, inst.DefendTimer > 0f, inst.PhaseOffset);
            }

            _positionalUltVfx?.Tick(dt);

            // 4. Atualiza Overlay UI Toolkit (Cartao Tatico + Banner de Telegrafia + Pilulas de Debuff)
            if (!overlaySuppressed)
                UpdateUiOverlay(dt, heroPos, isPortuguese, activeSelectedTarget);
        }

        public bool OwnsTarget(IWorldCombatTarget target)
        {
            if (target == null) return false;
            for (int i = 0; i < _instances.Count; i++)
            {
                if (ReferenceEquals(_instances[i], target))
                    return true;
            }
            return false;
        }

        public IWorldCombatTarget FindByTransform(Transform hit)
        {
            if (hit == null) return null;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null) continue;
                if (hit == inst.Root || hit.IsChildOf(inst.Root))
                    return inst;
            }
            return null;
        }

        public IWorldCombatTarget FindNearestAlive(Vector3 pos, float maxDist)
        {
            PlanetaryMonsterInstance best = null;
            float bestDistSq = maxDist * maxDist;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null) continue;
                Vector3 p = inst.Root.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, p.y)) continue;
                float dx = p.x - pos.x;
                float dz = p.z - pos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq < bestDistSq)
                {
                    bestDistSq = dSq;
                    best = inst;
                }
            }
            return best;
        }

        public IWorldCombatTarget FindBestAutoAttackTarget(
            Vector3 pos,
            float maxDist,
            Transform heroTransform,
            Func<IWorldCombatTarget, bool> isValid = null)
        {
            PlanetaryMonsterInstance best = null;
            float bestScore = float.MaxValue;
            Vector2 pos2 = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null || !inst.Root.gameObject.activeInHierarchy) continue;
                Vector3 p = inst.Root.position;
                float bodyR = Mathf.Max(0.45f, ((IWorldCombatTarget)inst).VisualHeightMeters * 0.25f);
                float surf = AutoCombatRules.SurfaceDistance(pos2, new Vector2(p.x, p.z), bodyR);
                if (surf > maxDist) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, p.y)) continue;
                if (isValid != null && !isValid(inst)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, p, heroTransform, inst.Root)) continue;

                float score = surf;
                if (inst.InCombat)
                    score -= AutoAttackToggleRules.EngagedPriorityBonusMeters;
                if (best == null || score < bestScore - 1e-4f)
                {
                    bestScore = score;
                    best = inst;
                }
            }
            return best;
        }

        public void CollectAliveTargets(List<IWorldCombatTarget> output)
        {
            if (output == null) return;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst != null && inst.Alive && inst.Root != null)
                    output.Add(inst);
            }
        }

        public void CollectMinimapMarkers(List<KharDunHudMinimap.Marker> into)
        {
            if (into == null) return;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null) continue;
                bool isApex = inst.Species.ThreatTier == PlanetaryMonsterThreatTier.Apex;
                into.Add(new KharDunHudMinimap.Marker
                {
                    Kind = isApex ? KharDunHudMinimap.MarkerKind.Boss : KharDunHudMinimap.MarkerKind.Enemy,
                    WorldX = inst.Root.position.x,
                    WorldZ = inst.Root.position.z,
                    Label = isApex ? inst.Species.NamePt : string.Empty,
                    Level = inst.Level,
                    AlwaysVisible = isApex
                });
            }
        }

        public void CollectSolidBodies(Vector3 nearPos, float maxDistSq, List<SolidBodyCircle> outBodies)
        {
            if (outBodies == null) return;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null || !inst.Root.gameObject.activeInHierarchy) continue;
                Vector3 p = inst.Root.position;
                float dx = p.x - nearPos.x;
                float dz = p.z - nearPos.z;
                if (dx * dx + dz * dz > maxDistSq) continue;
                float r = Mathf.Max(0.55f, inst.Species.HitRadiusMeters * 0.72f);
                outBodies.Add(new SolidBodyCircle(p.x, p.z, r, movable: false, weight: 0f));
            }
        }

        public bool ShouldSuppressLegacyTargetHeader(IWorldCombatTarget selected, Vector3 heroPos)
        {
            // So suprime o cabecalho legado quando o jogador tem um monstro planetario vivo explicitamente selecionado.
            return FindOwnedSelectedTarget(heroPos, selected) != null;
        }

        public void ResetTelegraphsOnHeroDeath()
        {
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null) continue;
                CancelActiveCast(inst);
                ClearDefendState(inst);
                inst.InCombat = false;
                inst.AggroHoldTimer = 0f;
                inst.SustainedFocusTimer = 0f;
                if (inst.Alive)
                {
                    inst.Ward = inst.MaxWard;
                    int skillCount = GetSkillCount(inst.Species);
                    for (int s = 0; s < skillCount; s++)
                        inst.SkillCooldowns[s] = Mathf.Max(inst.SkillCooldowns[s], 2.0f + s * 1.2f);
                }
            }
            _activeDebuffs.Clear();
            _debuffSnapshot.Clear();
            _positionalUltVfx?.CancelAll();
            HideOverlay();
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _initialized = false;

            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null) continue;
                CancelActiveCast(inst);
                ClearDefendState(inst);
            }
            _instances.Clear();
            _motionAgents.Clear();
            _activeDebuffs.Clear();
            _debuffSnapshot.Clear();
            _ignoreScratch[0] = null;
            _ignoreScratch[1] = null;
            _activeAvoidFromX = 0f;
            _activeAvoidFromZ = 0f;
            _activeAvoidFromFloorY = 0f;
            _activeAvoidRespectKeepOuts = false;

            HideAndDisposeOverlay();
            DisposePositionalUltVfx();

            if (_rosterRoot != null)
            {
                Destroy(_rosterRoot.gameObject);
                _rosterRoot = null;
            }
        }

        private void OnDisable()
        {
            // Libera o UIDoc destacado (evita card/banner preso em trocas de cena ou desativacao) e domos/telegrafos ativos.
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null) continue;
                CancelActiveCast(inst);
                ClearDefendState(inst);
            }
            HideAndDisposeOverlay();
            DisposePositionalUltVfx();
        }

        private void OnDestroy()
        {
            Dispose();
        }

        private BossPositionalUltimateVfxController EnsurePositionalUltVfxController()
        {
            if (_disposed) return null;
            if (_positionalUltVfx != null) return _positionalUltVfx;

            var host = new GameObject($"PM_PositionalUltVfx_{_mapId}");
            host.transform.SetParent(_rosterRoot != null ? _rosterRoot : transform, false);
            _positionalUltVfxGo = host;
            _positionalUltVfx = host.AddComponent<BossPositionalUltimateVfxController>();
            _positionalUltVfx.SetGroundSampler(SampleFloorForUltVfx);
            return _positionalUltVfx;
        }

        private void DisposePositionalUltVfx()
        {
            if (_positionalUltVfx != null)
            {
                _positionalUltVfx.CancelAll();
                _positionalUltVfx.Dispose();
                _positionalUltVfx = null;
            }
            if (_positionalUltVfxGo != null)
            {
                Destroy(_positionalUltVfxGo);
                _positionalUltVfxGo = null;
            }
        }

        private float SampleFloorForUltVfx(float x, float z)
        {
            if (_sampleFloor == null) return float.NaN;
            float y = _sampleFloor(x, z, out bool walkable);
            return walkable && !float.IsNaN(y) && !float.IsInfinity(y) ? y : float.NaN;
        }

        private void EnsureOverlayMounted()
        {
            if (_uiOverlay == null)
                _uiOverlay = new PlanetaryMonsterSkillUxOverlay();
            if (!_uiOverlay.IsMounted)
                _uiOverlay.EnsureMounted(null);
        }

        private void HideOverlay()
        {
            if (_uiOverlay != null)
            {
                _uiOverlay.HideAll();
                _uiOverlay.SetVisible(false);
            }
        }

        private void HideAndDisposeOverlay()
        {
            if (_uiOverlay != null)
            {
                _uiOverlay.HideAll();
                _uiOverlay.SetVisible(false);
                _uiOverlay.Dispose();
                _uiOverlay = null;
            }
        }

        private PlanetaryMonsterInstance CreateMonsterInstance(
            PlanetaryMonsterSpeciesDef species,
            PlanetarySpawnRecord rec,
            int globalIndex)
        {
            Color primary = ParseHexColor(species.PrimaryHex, new Color(1.0f, 0.48f, 0.18f));
            Color secondary = ParseHexColor(species.SecondaryHex, new Color(1.0f, 0.85f, 0.45f));

            var rootGo = new GameObject($"PM_{species.SpeciesId}_{rec.InstanceIndex:00}");
            rootGo.transform.SetParent(_rosterRoot, false);
            bool isGrounded = species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
            float spawnX = IsFinite(rec.X) ? rec.X : 0f;
            float spawnZ = IsFinite(rec.Z) ? rec.Z : 0f;
            float spawnFloorY = IsFinite(rec.FloorY) ? rec.FloorY : 0f;
            float origRecFloorY = spawnFloorY;
            float rawRecY = IsFinite(rec.Y) ? rec.Y : spawnFloorY;
            ResolveSpawnOverlap(
                species,
                isGrounded,
                heroTransform: _combatHost != null ? _combatHost.HeroTransform : null,
                ignoreSelf: rootGo.transform,
                ref spawnX,
                ref spawnFloorY,
                ref spawnZ,
                respectKeepOuts: true);
            float spawnY = isGrounded ? spawnFloorY : rawRecY + (spawnFloorY - origRecFloorY);
            if (!IsFinite(spawnY)) spawnY = spawnFloorY;
            float spawnYawRad = IsFinite(rec.YawRad) ? rec.YawRad : 0f;
            Quaternion spawnRot = Quaternion.Euler(0f, spawnYawRad * Mathf.Rad2Deg, 0f);
            rootGo.transform.position = new Vector3(spawnX, spawnY, spawnZ);
            rootGo.transform.rotation = Quaternion.identity;

            Transform modelRoot = BuildVisualModel(species, rootGo.transform, primary, secondary, normalize: false);

            var smrs = modelRoot.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            Bounds[] origSmrBounds = new Bounds[smrs.Length];
            for (int i = 0; i < smrs.Length; i++)
                origSmrBounds[i] = smrs[i] != null ? smrs[i].localBounds : default;

            var driver = rootGo.AddComponent<PlanetaryMonsterAnimationDriver>();
            driver.Initialize(species, modelRoot);

            Bounds[] postDriverSmrBounds = new Bounds[smrs.Length];
            for (int i = 0; i < smrs.Length; i++)
                postDriverSmrBounds[i] = smrs[i] != null ? smrs[i].localBounds : default;

            NormalizeVisualScaleAndGround(
                modelRoot.gameObject,
                species.ScaleMeters,
                isGrounded,
                smrs,
                origSmrBounds,
                postDriverSmrBounds);
            driver.RefreshBaseTransform();
            driver.TriggerSpawn();
            rootGo.transform.rotation = spawnRot;

            // Colisor generoso para clique esquerdo preciso em combate
            var cap = rootGo.AddComponent<CapsuleCollider>();
            float colHeight = Mathf.Max(1.9f, species.ScaleMeters);
            float colRadius = Mathf.Max(0.85f, species.HitRadiusMeters * 1.05f);
            cap.radius = colRadius;
            cap.height = colHeight;
            cap.center = new Vector3(0f, colHeight * 0.5f, 0f);

            PlanetaryMonsterVfxFactory.SpawnEmergenceRing(
                _rosterRoot,
                new Vector3(spawnX, spawnFloorY, spawnZ),
                Mathf.Max(1.8f, species.HitRadiusMeters * 1.55f),
                primary);

            int levelDelta = Mathf.Max(0, rec.Level - species.MinLevel);
            float levelScale = 1f + levelDelta * 0.045f;
            float maxHp = Mathf.Max(120f, species.MaxHp * levelScale);
            float maxWard = Mathf.Max(0f, species.MaxWard * levelScale);

            var agent = new PlanetaryMotionAgent
            {
                X = spawnX,
                Y = spawnY,
                Z = spawnZ,
                FloorY = spawnFloorY,
                YawRad = spawnYawRad,
                RollDeg = 0f,
                AnchorX = IsFinite(rec.AnchorX) ? rec.AnchorX : spawnX,
                AnchorZ = IsFinite(rec.AnchorZ) ? rec.AnchorZ : spawnZ,
                WanderTargetX = spawnX,
                WanderTargetZ = spawnZ,
                WanderTimerSec = 1.5f + NextFloat01() * 4.0f,
                IdlePauseSec = NextFloat01() * 1.8f,
                SeparationRadius = Mathf.Max(2.0f, species.SeparationRadiusMeters),
                MoveSpeed = Mathf.Max(2.0f, species.MoveSpeed),
                HoverHeight = species.HoverHeightMeters,
                BobPhase = NextFloat01() * Mathf.PI * 2f,
                LocomotionMode = species.LocomotionMode,
                PreferredRange = Mathf.Max(2.8f, species.PreferredCombatRangeMeters),
                Alive = true
            };

            var inst = new PlanetaryMonsterInstance
            {
                Owner = this,
                Species = species,
                InstanceIndex = rec.InstanceIndex,
                SpawnId = $"{species.SpeciesId}_{rec.InstanceIndex:00}",
                Level = rec.Level,
                MaxHp = maxHp,
                Hp = maxHp,
                MaxWard = maxWard,
                Ward = maxWard,
                Attack = species.Attack * levelScale,
                SkillPower = species.SkillPower * levelScale,
                Defense = species.Defense * levelScale,
                Alive = true,
                PhaseOffset = globalIndex * 0.73f,
                AttackCooldown = 0.8f + NextFloat01() * 0.9f,
                HomePos = new Vector3(spawnX, spawnY, spawnZ),
                Root = rootGo.transform,
                ModelRoot = modelRoot,
                AnimDriver = driver,
                Agent = agent,
                PrevX = spawnX,
                PrevY = spawnY,
                PrevZ = spawnZ,
                PrevFloorY = spawnFloorY,
                PreferredDetourSide = (globalIndex & 1) == 0 ? 1 : -1,
                PrimaryColor = primary,
                SecondaryColor = secondary
            };

            int skillCount = GetSkillCount(species);
            for (int s = 0; s < skillCount; s++)
                inst.SkillCooldowns[s] = 1.5f + s * 2.2f + NextFloat01() * 1.5f;

            return inst;
        }

        private static Transform BuildVisualModel(
            PlanetaryMonsterSpeciesDef species,
            Transform parent,
            Color primary,
            Color secondary,
            bool normalize = true)
        {
            GameObject prefab = !string.IsNullOrEmpty(species.ModelResourcePath)
                ? Resources.Load<GameObject>(species.ModelResourcePath)
                : null;

            GameObject visualGo;
            if (prefab != null)
            {
                visualGo = Instantiate(prefab, parent);
                visualGo.name = species.SpeciesId + "_Model";
                var existingColliders = visualGo.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < existingColliders.Length; i++)
                {
                    if (existingColliders[i] != null)
                        Destroy(existingColliders[i]);
                }
            }
            else
            {
                // Fallback seguro para EditMode / ambientes sem asset importado
                visualGo = WorldSculptedPrimitiveUtility.CreateSculptedUnit(PrimitiveType.Capsule);
                visualGo.name = species.SpeciesId + "_FallbackModel";
                visualGo.transform.SetParent(parent, false);
                var col = visualGo.GetComponent<Collider>();
                if (col != null) Destroy(col);
                var mr = visualGo.GetComponentInChildren<Renderer>(true);
                if (mr != null && mr.material != null)
                {
                    if (mr.material.HasProperty("_BaseColor")) mr.material.SetColor("_BaseColor", primary);
                    if (mr.material.HasProperty("_Color")) mr.material.SetColor("_Color", primary);
                    if (mr.material.HasProperty("_EmissionColor"))
                    {
                        mr.material.EnableKeyword("_EMISSION");
                        mr.material.SetColor("_EmissionColor", secondary * 0.6f);
                    }
                }
            }

            visualGo.transform.localPosition = Vector3.zero;
            visualGo.transform.localRotation = Quaternion.identity;
            visualGo.transform.localScale = Vector3.one;

            if (normalize)
                NormalizeVisualScaleAndGround(visualGo, species.ScaleMeters, species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded);
            return visualGo.transform;
        }

        private static void NormalizeVisualScaleAndGround(
            GameObject visualGo,
            float targetScaleMeters,
            bool plantFeetAtZero,
            SkinnedMeshRenderer[] smrs = null,
            Bounds[] origSmrBounds = null,
            Bounds[] postDriverSmrBounds = null)
        {
            var renderers = visualGo.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Transform parent = visualGo.transform.parent;
            Quaternion prevParentRot = parent != null ? parent.rotation : Quaternion.identity;
            if (parent != null)
                parent.rotation = Quaternion.identity;

            try
            {
                if (!TryMeasureVisualWorldBounds(renderers, smrs, origSmrBounds, postDriverSmrBounds, out Bounds combined))
                    return;

                float refExtent = Mathf.Max(combined.size.y, Mathf.Max(combined.size.x, combined.size.z) * 0.55f);
                if (refExtent < 0.05f) return;

                float scale = Mathf.Clamp(targetScaleMeters / refExtent, 0.05f, 40f);
                visualGo.transform.localScale = Vector3.one * scale;

                if (TryMeasureVisualWorldBounds(renderers, smrs, origSmrBounds, postDriverSmrBounds, out combined) && parent != null)
                {
                    float parentY = parent.position.y;
                    float deltaY = plantFeetAtZero
                        ? (parentY - combined.min.y)
                        : ((parentY + targetScaleMeters * 0.5f) - combined.center.y);
                    visualGo.transform.localPosition += new Vector3(0f, deltaY, 0f);
                }
            }
            finally
            {
                if (parent != null)
                    parent.rotation = prevParentRot;
            }
        }

        private static bool TryMeasureVisualWorldBounds(
            Renderer[] renderers,
            SkinnedMeshRenderer[] smrs,
            Bounds[] origSmrBounds,
            Bounds[] postDriverSmrBounds,
            out Bounds combined)
        {
            combined = default;
            bool hasBounds = false;
            Mesh baked = null;
            try
            {
                for (int i = 0; i < renderers.Length; i++)
                {
                    var r = renderers[i];
                    if (r == null) continue;

                    Bounds b = default;
                    bool gotBounds = false;
                    var smr = r as SkinnedMeshRenderer;
                    if (smr != null)
                    {
                        if (smr.sharedMesh != null && smr.sharedMesh.isReadable)
                        {
                            try
                            {
                                if (baked == null) baked = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                                else baked.Clear();
                                smr.BakeMesh(baked, true);
                                Vector3[] verts = baked.vertices;
                                if (verts != null && verts.Length > 0)
                                {
                                    Matrix4x4 l2w = smr.transform.localToWorldMatrix;
                                    int stride = Mathf.Max(1, verts.Length / 2000);
                                    for (int v = 0; v < verts.Length; v += stride)
                                    {
                                        Vector3 w = l2w.MultiplyPoint3x4(verts[v]);
                                        if (!gotBounds) { b = new Bounds(w, Vector3.zero); gotBounds = true; }
                                        else b.Encapsulate(w);
                                    }
                                    Vector3 lastW = l2w.MultiplyPoint3x4(verts[verts.Length - 1]);
                                    if (!gotBounds) { b = new Bounds(lastW, Vector3.zero); gotBounds = true; }
                                    else b.Encapsulate(lastW);
                                }
                            }
                            catch
                            {
                                gotBounds = false;
                            }
                        }

                        if (!gotBounds)
                        {
                            int smrIdx = smrs != null ? Array.IndexOf(smrs, smr) : -1;
                            if (smrIdx >= 0 && origSmrBounds != null && smrIdx < origSmrBounds.Length)
                            {
                                smr.localBounds = origSmrBounds[smrIdx];
                                b = smr.bounds;
                                if (postDriverSmrBounds != null && smrIdx < postDriverSmrBounds.Length)
                                    smr.localBounds = postDriverSmrBounds[smrIdx];
                            }
                            else
                            {
                                b = smr.bounds;
                            }
                            gotBounds = b.size.sqrMagnitude > 1e-6f;
                        }
                    }
                    else
                    {
                        b = r.bounds;
                        gotBounds = b.size.sqrMagnitude > 1e-6f;
                    }

                    if (!gotBounds) continue;
                    if (!hasBounds) { combined = b; hasBounds = true; }
                    else combined.Encapsulate(b);
                }
            }
            finally
            {
                if (baked != null)
                {
                    if (Application.isPlaying) Destroy(baked);
                    else DestroyImmediate(baked);
                }
            }
            return hasBounds;
        }

        private bool TickInstanceCombatAi(
            PlanetaryMonsterInstance inst,
            Vector3 heroPos,
            float distToHero,
            float dt,
            bool canStartNewTelegraph)
        {
            if (!inst.InCombat)
            {
                if (inst.CastingSkillIndex >= 0)
                    CancelActiveCast(inst);
                return false;
            }

            // 1. Atualiza conjuracao / telegrafo ativo
            if (inst.CastingSkillIndex >= 0)
            {
                if (IsCastBlockedByStatus(inst))
                {
                    CancelActiveCast(inst);
                    return false;
                }

                var skill = inst.Species.GetSkill(inst.CastingSkillIndex);
                inst.CastElapsed += dt;
                if (inst.TelegraphRingGo != null && skill != null && IsCasterAnchoredDelivery(skill.DeliveryKind))
                {
                    inst.TelegraphRingGo.transform.position = new Vector3(
                        inst.Root.position.x,
                        inst.Agent.FloorY + 0.08f,
                        inst.Root.position.z);
                    if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath && inst.CastForward.sqrMagnitude > 0.001f)
                        inst.TelegraphRingGo.transform.rotation = Quaternion.LookRotation(inst.CastForward, Vector3.up);
                }

                if (inst.CastElapsed >= inst.CastDuration)
                {
                    ResolveCompletedSkill(inst, skill, heroPos);
                    return false;
                }
                return false;
            }

            if (inst.DefendTimer > 0f || IsActionBlockedByStatus(inst))
                return false;

            // 2. Rotacao de ate 6 skills com portao estrito de max. 1 telegrafo ofensivo simultaneo
            if (canStartNewTelegraph && !IsCastBlockedByStatus(inst))
            {
                float hpPct = inst.Hp / Mathf.Max(1f, inst.MaxHp);
                int nextSkillIdx = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                    inst.Species,
                    inst.SkillCooldowns,
                    distToHero,
                    anyOtherMonsterTelegraphing: false,
                    hpPct);

                if (nextSkillIdx >= 0)
                    return StartSkillCast(inst, nextSkillIdx, heroPos);
            }

            // 3. Ataque basico quando em alcance e sem skills em execucao
            float basicRange = Mathf.Max(inst.Species.PreferredCombatRangeMeters + 1.4f, 4.8f);
            if (inst.AttackCooldown <= 0f && distToHero <= basicRange)
            {
                inst.AttackCooldown = inst.Species.ThreatTier == PlanetaryMonsterThreatTier.Apex ? 1.85f : 2.15f;
                inst.AnimDriver?.TriggerAttack(1.07f);
                if (inst.Root != null)
                    MysticAudioRuntimeService.PlayMonster(inst.Species.SpeciesId, MysticMonsterAction.Attack, inst.Root.position, 0.85f);
                float variance = 0.88f + NextFloat01() * 0.24f;
                int dmg = Mathf.Max(1, Mathf.RoundToInt(inst.Attack * variance));
                if (!InvulnerabilityGuard.IsInvulnerable)
                    _onDamageHero?.Invoke(dmg, null, StatusEffectType.None, 0f, null);
            }

            return false;
        }

        private bool StartSkillCast(PlanetaryMonsterInstance inst, int slotIndex, Vector3 heroPos)
        {
            if (inst == null || inst.Species == null || slotIndex < 0 || slotIndex >= MaxSkillsPerMonster) return false;
            var skill = inst.Species.GetSkill(slotIndex);
            if (skill == null || inst.Root == null) return false;

            bool isOffensiveTelegraph = IsOffensiveTelegraphSkill(skill);
            Vector3 ringPos = Vector3.zero;
            if (isOffensiveTelegraph)
            {
                Transform heroTransform = _combatHost != null ? _combatHost.HeroTransform : null;
                Vector3 casterPos = GetGroundAnchoredPosition(inst);
                if (!HasClearLineAndHeight(casterPos, heroPos, inst.Root, heroTransform))
                    return false;

                if (IsCasterAnchoredDelivery(skill.DeliveryKind))
                {
                    ringPos = new Vector3(inst.Root.position.x, inst.Agent.FloorY + 0.08f, inst.Root.position.z);
                }
                else
                {
                    float ringFloorY = SampleFloorOrFallback(heroPos.x, heroPos.z, inst.Agent.FloorY);
                    if (Mathf.Abs(ringFloorY - casterPos.y) > MaxCombatLineYDelta)
                        return false;
                    if (Mathf.Abs(ringFloorY - heroPos.y) > 0.15f)
                    {
                        Vector3 sampledTargetPos = new Vector3(heroPos.x, ringFloorY, heroPos.z);
                        if (!HasClearLineAndHeight(casterPos, sampledTargetPos, inst.Root, heroTransform))
                            return false;
                    }
                    ringPos = new Vector3(heroPos.x, ringFloorY + 0.08f, heroPos.z);
                }
            }

            float castDur = Mathf.Max(0.65f, skill.CastTimeSec);
            inst.CastingSkillIndex = slotIndex;
            inst.CastElapsed = 0f;
            inst.CastDuration = castDur;
            inst.SkillCooldowns[slotIndex] = Mathf.Max(4.0f, skill.CooldownSec);
            inst.Agent.Casting = true;

            Vector3 castDir = heroPos - inst.Root.position;
            castDir.y = 0f;
            if (castDir.sqrMagnitude < 0.0001f)
            {
                castDir = inst.Root.forward;
                castDir.y = 0f;
            }
            if (castDir.sqrMagnitude < 0.0001f)
                castDir = Vector3.forward;
            inst.CastForward = castDir.normalized;

            MysticAudioRuntimeService.PlayMonster(inst.Species.SpeciesId, MysticMonsterAction.Skill, inst.Root.position, skill.IsUltimate ? 1.0f : 0.88f);

            Color pri = ParseHexColor(skill.PrimaryHex, inst.PrimaryColor);
            Color sec = ParseHexColor(skill.SecondaryHex, inst.SecondaryColor);

            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion
                || skill.AnimState == PlanetaryMonsterAnimState.Defend)
            {
                float defendDur = Mathf.Max(DefendStanceDurationSec, castDur);
                inst.AnimDriver?.TriggerDefend(defendDur);
                float wardBoost = inst.MaxWard * Mathf.Max(0.20f, skill.GrantsWardPct);
                inst.Ward = Mathf.Min(inst.MaxWard, inst.Ward + wardBoost);
                if (skill.StatusEffect != StatusEffectType.None
                    && skill.StatusDurationSec > 0.05f
                    && !EnemyCombatBarRules.IsDebuffStatus(skill.StatusEffect))
                {
                    MapStatusRules.ApplyOrRefresh(inst.Statuses, skill.StatusEffect, skill.StatusDurationSec);
                }
                inst.DefendTimer = Mathf.Max(inst.DefendTimer, defendDur);
                inst.Agent.Defending = true;
                CleanupWardDome(inst);
                float scaleMeters = inst.Species != null ? inst.Species.ScaleMeters : 2.5f;
                float hitRadius = inst.Species != null ? inst.Species.HitRadiusMeters : 1.5f;
                float domeRadius = Mathf.Max(1.8f, hitRadius * 1.25f, scaleMeters * 0.62f);
                inst.ActiveWardDomeGo = PlanetaryMonsterVfxFactory.SpawnWardDome(
                    inst.Root,
                    domeRadius,
                    sec,
                    defendDur,
                    domeCenterYOverride: scaleMeters * 0.50f);
            }
            else if (skill.AnimState == PlanetaryMonsterAnimState.CastMagic)
            {
                inst.AnimDriver?.TriggerCastMagic(castDur);
            }
            else
            {
                inst.AnimDriver?.TriggerSkill(castDur);
            }

            // Self-buffs (ex.: WardBastion / 0 dano) nao geram disco de perigo nem banner vermelho ofensivo.
            if (!isOffensiveTelegraph)
                return false;

            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath)
            {
                inst.Agent.YawRad = Mathf.Atan2(inst.CastForward.x, inst.CastForward.z);
                inst.Root.rotation = Quaternion.LookRotation(inst.CastForward, Vector3.up);
            }

            float ringRadius = ResolveTelegraphRadius(inst.Species, skill);
            bool isApexPositionalUlt = inst.Species.ThreatTier == PlanetaryMonsterThreatTier.Apex
                                       && GetSkillCount(inst.Species) == MaxSkillsPerMonster
                                       && slotIndex == MaxSkillsPerMonster - 1
                                       && skill.IsUltimate;
            if (isApexPositionalUlt)
            {
                var ultVfx = EnsurePositionalUltVfxController();
                if (ultVfx != null)
                {
                    Vector3 ultOrigin = new Vector3(inst.Root.position.x, inst.Agent.FloorY, inst.Root.position.z);
                    float ultRadius = TriggerApexPositionalUltimateVfx(
                        ultVfx,
                        inst,
                        skill,
                        ultOrigin,
                        inst.CastForward,
                        castDur,
                        ringRadius,
                        out string paletteKey);
                    inst.ActiveCastUsesPositionalUltVfx = true;
                    inst.ActiveCastUltRadius = ultRadius;
                    inst.ActiveCastUltPaletteKey = paletteKey;
                    inst.ActiveCastUltOrigin = ultOrigin;
                    return true;
                }
            }

            inst.TelegraphRingGo = WorldSculptedPrimitiveUtility.CreateTelegraphDisc(
                $"PM_Telegraph_{inst.SpawnId}",
                _rosterRoot,
                ringPos,
                ringRadius,
                new Color(pri.r, pri.g, pri.b, 0.44f));

            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath && inst.TelegraphRingGo != null)
            {
                var mf = inst.TelegraphRingGo.GetComponent<MeshFilter>();
                if (mf != null)
                    mf.sharedMesh = GetConeTelegraphMesh();
                inst.TelegraphRingGo.transform.rotation = Quaternion.LookRotation(inst.CastForward, Vector3.up);
            }

            return true;
        }

        private void ResolveCompletedSkill(PlanetaryMonsterInstance inst, PlanetaryMonsterSkillDef skill, Vector3 heroPos)
        {
            Vector3 castForward = inst.CastForward;
            castForward.y = 0f;
            if (castForward.sqrMagnitude < 0.0001f)
            {
                castForward = inst.Root != null ? inst.Root.forward : Vector3.forward;
                castForward.y = 0f;
            }
            if (castForward.sqrMagnitude < 0.0001f)
                castForward = Vector3.forward;
            castForward.Normalize();

            bool wasPositionalUlt = inst.ActiveCastUsesPositionalUltVfx;
            float ultBurstRadius = inst.ActiveCastUltRadius;
            string ultPaletteKey = inst.ActiveCastUltPaletteKey;
            Vector3 ultOrigin = inst.ActiveCastUltOrigin;

            Vector3 ringPos = inst.TelegraphRingGo != null
                ? inst.TelegraphRingGo.transform.position
                : (wasPositionalUlt ? ultOrigin : (inst.Root != null ? inst.Root.position : heroPos));
            CancelActiveCast(inst);
            if (skill == null || inst.Root == null) return;

            // WardBastion ja criou o unico domo rastreado em StartSkillCast; nao dispara payload ofensivo nem segundo domo.
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion || skill.DamageMultiplier <= 0.01f)
                return;

            if (wasPositionalUlt && _positionalUltVfx != null)
                _positionalUltVfx.TriggerDetonationBurst(ultOrigin, Mathf.Max(6f, ultBurstRadius * 0.55f), ultPaletteKey);

            float hitRadius = ResolveTelegraphRadius(inst.Species, skill);
            Color pri = ParseHexColor(skill.PrimaryHex, inst.PrimaryColor);
            Color sec = ParseHexColor(skill.SecondaryHex, inst.SecondaryColor);
            Vector3 origin = new Vector3(inst.Root.position.x, inst.Agent.FloorY, inst.Root.position.z);
            Vector3 targetPos;
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath)
            {
                targetPos = origin + castForward * hitRadius;
            }
            else if (IsSelfCenteredDelivery(skill.DeliveryKind))
            {
                targetPos = origin;
            }
            else
            {
                float targetFloorY = SampleFloorOrFallback(ringPos.x, ringPos.z, inst.Agent.FloorY);
                targetPos = new Vector3(ringPos.x, targetFloorY, ringPos.z);
            }

            PlanetaryMonsterVfxFactory.SpawnSkillPayload(
                _rosterRoot,
                skill.DeliveryKind,
                origin,
                targetPos,
                skill.RangeMeters,
                pri,
                sec,
                skill.IsUltimate ? 1.65f : 1.15f,
                inst.Species != null ? inst.Species.ThreatTier : PlanetaryMonsterThreatTier.Normal);

            bool inHitZone;
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ConeBreath)
            {
                Vector3 toHero = heroPos - inst.Root.position;
                toHero.y = 0f;
                float distCheck = toHero.magnitude;
                inHitZone = distCheck <= hitRadius
                            && (distCheck <= 0.6f || Vector3.Dot(castForward, toHero / distCheck) >= ConeBreathCosHalfAngle);
            }
            else if (IsSelfCenteredDelivery(skill.DeliveryKind))
            {
                inHitZone = HorizontalDistance(heroPos, inst.Root.position) <= hitRadius;
            }
            else
            {
                inHitZone = HorizontalDistance(heroPos, ringPos) <= hitRadius;
            }

            if (!inHitZone) return;

            Transform heroTransform = _combatHost != null ? _combatHost.HeroTransform : null;
            // AoEs nao ancorados no conjurador (StartSkillCast ja validou caster->target) testam LOS do centro do telegrafo ate o heroi.
            Vector3 losOrigin = IsCasterAnchoredDelivery(skill.DeliveryKind) ? origin : targetPos;
            if (!HasClearLineAndHeight(losOrigin, heroPos, inst.Root, heroTransform))
                return;

            float rawSkillDmg = (inst.Attack * 0.35f + inst.SkillPower * 0.65f) * skill.DamageMultiplier;
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(rawSkillDmg));
            string label = skill.NamePt != null ? skill.NamePt.ToUpperInvariant() : string.Empty;

            bool harmfulStatus = skill.StatusEffect != StatusEffectType.None
                                 && skill.StatusDurationSec > 0.05f
                                 && !IsBeneficialStatus(skill.StatusEffect);

            if (!InvulnerabilityGuard.IsInvulnerable)
            {
                _onDamageHero?.Invoke(
                    finalDmg,
                    label,
                    harmfulStatus ? skill.StatusEffect : StatusEffectType.None,
                    harmfulStatus ? skill.StatusDurationSec : 0f,
                    skill);

                if (harmfulStatus)
                    RegisterPlayerDebuff(skill);
            }
        }

        private void ApplyDamageToInstance(
            PlanetaryMonsterInstance inst,
            int rawDamage,
            bool isCrit,
            string skillTag,
            ElementType element,
            RelativeArc? attackArc)
        {
            if (inst == null || !inst.Alive) return;

            inst.InCombat = true;
            inst.AggroHoldTimer = 14.0f;
            inst.TimeSinceDamaged = 0f;
            inst.SustainedFocusTimer += 1.0f;

            // 1. Mitigacao defensiva reativa (-40%) e buffs de WardBastion (Protect/Shell)
            bool defended = inst.DefendTimer > 0f;
            float dmg = defended ? rawDamage * DefendMitigationMult : rawDamage;
            bool isPhysicalHit = element == ElementType.Physical;
            dmg *= MapStatusRules.IncomingDamageMultiplier(inst.Statuses, isPhysicalHit);
            bool hasReflect = MapStatusRules.Has(inst.Statuses, StatusEffectType.Reflect);
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(dmg));

            // 2. Absorcao pela barra de Ward antes do HP
            int wardAbsorbed = 0;
            int hpDmg = finalDmg;
            if (inst.Ward > 0f)
            {
                wardAbsorbed = Mathf.Min(Mathf.CeilToInt(inst.Ward), finalDmg);
                inst.Ward = Mathf.Max(0f, inst.Ward - wardAbsorbed);
                hpDmg = Mathf.Max(0, finalDmg - wardAbsorbed);
            }

            if (hpDmg > 0)
                inst.Hp = Mathf.Max(0f, inst.Hp - hpDmg);

            if (hasReflect && inst.Alive && inst.Hp > 0f && finalDmg > 0 && !InvulnerabilityGuard.IsInvulnerable)
            {
                int reflectDmg = Mathf.Max(1, Mathf.RoundToInt(finalDmg * ReflectDamageRatio));
                _onDamageHero?.Invoke(reflectDmg, _lastIsPortuguese ? "REFLEXO" : "REFLECT", StatusEffectType.None, 0f, null);
            }

            // 3. Feedback visual (HitFlash + HitSpark + FloatingDamageNumber)
            inst.AnimDriver?.TriggerHitFlash();
            if (inst.Hp > 0f && inst.Root != null)
                MysticAudioRuntimeService.PlayMonster(inst.Species.SpeciesId, MysticMonsterAction.Hurt, inst.Root.position, 0.72f);
            if (inst.HitSparkCooldown <= 0f && inst.Root != null)
            {
                inst.HitSparkCooldown = HitFlashCooldownSec;
                PlanetaryMonsterVfxFactory.SpawnHitSpark(
                    _rosterRoot,
                    inst.Root.position + Vector3.up * (inst.Species.ScaleMeters * 0.55f),
                    defended ? new Color(0.45f, 0.92f, 1.0f) : inst.PrimaryColor);
            }

            if (inst.Root != null)
            {
                Vector3 popPos = inst.Root.position + Vector3.up * (inst.Species.ScaleMeters + 0.4f);
                var kind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, defended ? DamagePopupKind.Block : kind, isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.9f, 0, DamagePopupKind.Status, false, false, skillTag);
                else if (defended)
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.85f, 0, DamagePopupKind.Block, false, false, "DEFEND -40%");
            }

            // 4. Gatilho de postura Defend reativa em critico pesado ou foco sustentado (~14s)
            bool heavyCrit = isCrit && rawDamage >= inst.MaxHp * 0.08f;
            bool sustained = inst.SustainedFocusTimer >= SustainedFocusThresholdSec;
            if (inst.Hp > 0f && inst.ReactiveDefendCooldown <= 0f && inst.CastingSkillIndex < 0 && !IsActionBlockedByStatus(inst) && (heavyCrit || sustained))
            {
                inst.ReactiveDefendCooldown = DefendStanceCooldownSec;
                inst.SustainedFocusTimer = 0f;
                inst.DefendTimer = DefendStanceDurationSec;
                inst.Agent.Defending = true;
                if (inst.Ward < inst.MaxWard * 0.6f)
                    inst.Ward = Mathf.Min(inst.MaxWard, inst.Ward + inst.MaxWard * 0.25f);
                inst.AnimDriver?.TriggerDefend(DefendStanceDurationSec);
                CleanupWardDome(inst);
                if (inst.Root != null)
                {
                    float scaleMeters = inst.Species != null ? inst.Species.ScaleMeters : 2.5f;
                    float hitRadius = inst.Species != null ? inst.Species.HitRadiusMeters : 1.5f;
                    float domeRadius = Mathf.Max(1.8f, hitRadius * 1.25f, scaleMeters * 0.62f);
                    inst.ActiveWardDomeGo = PlanetaryMonsterVfxFactory.SpawnWardDome(
                        inst.Root,
                        domeRadius,
                        new Color(0.32f, 0.92f, 1.0f),
                        DefendStanceDurationSec,
                        domeCenterYOverride: scaleMeters * 0.50f);
                }
            }

            // 5. Checa derrota com persistencia de morte (2.10s)
            if (inst.Hp <= 0f)
                HandleInstanceDefeated(inst);
        }

        private void HandleInstanceDefeated(PlanetaryMonsterInstance inst)
        {
            inst.Alive = false;
            inst.InCombat = false;
            inst.Agent.Alive = false;
            inst.DeathPersistTimer = DeathPersistDurationSec;
            inst.RespawnTimer = ComputeRespawnSeconds(inst.Species.ThreatTier);
            CancelActiveCast(inst);
            ClearDefendState(inst);
            inst.Statuses.Clear();

            inst.AnimDriver?.TriggerDeath();
            if (inst.Root != null)
            {
                MysticAudioRuntimeService.PlayMonster(inst.Species.SpeciesId, MysticMonsterAction.Death, inst.Root.position, 0.95f);
                PlanetaryMonsterVfxFactory.SpawnDeathDissolveBurst(
                    _rosterRoot,
                    new Vector3(inst.Root.position.x, inst.Agent.FloorY, inst.Root.position.z),
                    Mathf.Max(1.8f, inst.Species.HitRadiusMeters * 1.35f),
                    inst.PrimaryColor,
                    inst.SecondaryColor);
            }

            _onDefeated?.Invoke(inst, inst.Species, inst.Level);
        }

        private void RespawnInstance(PlanetaryMonsterInstance inst, Vector3 heroPos)
        {
            _respawnCounter++;
            float outX = inst.HomePos.x;
            float outY = inst.HomePos.y;
            float outZ = inst.HomePos.z;
            float outFloorY = inst.Agent.FloorY;

            int respawnSeed = unchecked(_respawnCounter * 92821 ^ (int)_rngState ^ inst.InstanceIndex * 4099);
            bool found = PlanetaryMonsterMovementRules.FindRespawnSpot(
                _mapId,
                respawnSeed,
                inst.Species,
                _keepOuts,
                heroPos.x,
                heroPos.z,
                _motionAgents,
                _sampleFloor,
                _isGateBlocked,
                out float fx,
                out float fy,
                out float fz,
                out float fFloorY);

            if (found)
            {
                outX = fx;
                outY = fy;
                outZ = fz;
                outFloorY = fFloorY;
            }

            inst.Alive = true;
            inst.Hp = inst.MaxHp;
            inst.Ward = inst.MaxWard;
            inst.DeathPersistTimer = 0f;
            inst.RespawnTimer = 0f;
            inst.InCombat = false;
            inst.AggroHoldTimer = 0f;
            inst.SustainedFocusTimer = 0f;
            inst.DefendTimer = 0f;
            inst.ReactiveDefendCooldown = 0f;
            inst.AttackCooldown = 0.8f + NextFloat01() * 0.9f;
            inst.HitSparkCooldown = 0f;
            inst.TimeSinceDamaged = 999f;
            inst.Statuses.Clear();
            CancelActiveCast(inst);
            CleanupWardDome(inst);
            int skillCount = GetSkillCount(inst.Species);
            for (int s = 0; s < skillCount; s++)
                inst.SkillCooldowns[s] = 1.5f + s * 2.0f;

            bool isGrounded = inst.Species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
            if (!IsFinite(outX)) outX = IsFinite(inst.HomePos.x) ? inst.HomePos.x : 0f;
            if (!IsFinite(outZ)) outZ = IsFinite(inst.HomePos.z) ? inst.HomePos.z : 0f;
            if (!IsFinite(outFloorY)) outFloorY = IsFinite(inst.HomePos.y) ? inst.HomePos.y : 0f;
            if (!IsFinite(outY)) outY = isGrounded ? outFloorY : outFloorY + Mathf.Max(0f, inst.Species.HoverHeightMeters);
            float origOutFloorY = outFloorY;
            ResolveSpawnOverlap(
                inst.Species,
                isGrounded,
                heroTransform: _combatHost != null ? _combatHost.HeroTransform : null,
                ignoreSelf: inst.Root,
                ref outX,
                ref outFloorY,
                ref outZ,
                respectKeepOuts: true);
            float spawnY = isGrounded ? outFloorY : outY + (outFloorY - origOutFloorY);
            if (!IsFinite(spawnY)) spawnY = outFloorY;
            float spawnYawRad = NextFloat01() * Mathf.PI * 2f;
            inst.HomePos = new Vector3(outX, spawnY, outZ);
            inst.Agent.X = outX;
            inst.Agent.Y = spawnY;
            inst.Agent.Z = outZ;
            inst.Agent.FloorY = outFloorY;
            inst.Agent.YawRad = spawnYawRad;
            inst.Agent.RollDeg = 0f;
            inst.Agent.Vx = 0f;
            inst.Agent.Vz = 0f;
            inst.Agent.AnchorX = outX;
            inst.Agent.AnchorZ = outZ;
            inst.Agent.WanderTargetX = outX;
            inst.Agent.WanderTargetZ = outZ;
            inst.Agent.Alive = true;
            inst.Agent.Casting = false;
            inst.Agent.Defending = false;
            inst.PrevX = outX;
            inst.PrevY = spawnY;
            inst.PrevZ = outZ;
            inst.PrevFloorY = outFloorY;
            inst.PreferredDetourSide = (inst.InstanceIndex & 1) == 0 ? 1 : -1;

            if (inst.Root != null)
            {
                if (IsFinite(inst.HomePos.x) && IsFinite(inst.HomePos.y) && IsFinite(inst.HomePos.z))
                    inst.Root.position = inst.HomePos;
                inst.Root.rotation = Quaternion.Euler(0f, spawnYawRad * Mathf.Rad2Deg, 0f);
                inst.Root.gameObject.SetActive(true);
            }

            inst.AnimDriver?.ResetAfterRespawn();
            PlanetaryMonsterVfxFactory.SpawnEmergenceRing(
                _rosterRoot,
                new Vector3(outX, outFloorY, outZ),
                Mathf.Max(1.8f, inst.Species.HitRadiusMeters * 1.55f),
                inst.PrimaryColor);
        }

        private void ResetSingleInstanceState(PlanetaryMonsterInstance inst)
        {
            if (inst == null) return;
            CancelActiveCast(inst);
            ClearDefendState(inst);
            inst.Hp = inst.MaxHp;
            inst.Ward = inst.MaxWard;
            inst.ReactiveDefendCooldown = 0f;
            inst.SustainedFocusTimer = 0f;
            inst.AggroHoldTimer = 0f;
            inst.InCombat = false;
            inst.Statuses.Clear();
            int skillCount = GetSkillCount(inst.Species);
            for (int s = 0; s < skillCount; s++)
                inst.SkillCooldowns[s] = 1.5f + s * 1.8f;

            bool isGrounded = inst.Species == null || inst.Species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
            float resetX = IsFinite(inst.HomePos.x) ? inst.HomePos.x : 0f;
            float resetY = IsFinite(inst.HomePos.y) ? inst.HomePos.y : 0f;
            float resetZ = IsFinite(inst.HomePos.z) ? inst.HomePos.z : 0f;
            float resetFloorY = isGrounded
                ? resetY
                : resetY - (inst.Species != null ? Mathf.Max(0f, inst.Species.HoverHeightMeters) : 0f);
            if (_sampleFloor != null)
            {
                float sampledY = _sampleFloor(resetX, resetZ, out bool floorOk);
                if (floorOk && IsFinite(sampledY))
                    resetFloorY = sampledY;
            }
            float origResetFloorY = resetFloorY;
            ResolveSpawnOverlap(
                inst.Species,
                isGrounded,
                heroTransform: _combatHost != null ? _combatHost.HeroTransform : null,
                ignoreSelf: inst.Root,
                ref resetX,
                ref resetFloorY,
                ref resetZ,
                respectKeepOuts: true);
            if (isGrounded)
                resetY = resetFloorY;
            else
                resetY += resetFloorY - origResetFloorY;
            if (!IsFinite(resetY)) resetY = resetFloorY;

            inst.HomePos = new Vector3(resetX, resetY, resetZ);
            if (inst.Agent != null)
            {
                inst.Agent.X = resetX;
                inst.Agent.Y = resetY;
                inst.Agent.Z = resetZ;
                inst.Agent.FloorY = resetFloorY;
                inst.Agent.Vx = 0f;
                inst.Agent.Vz = 0f;
                inst.Agent.Casting = false;
                inst.Agent.Defending = false;
            }
            inst.PrevX = resetX;
            inst.PrevY = resetY;
            inst.PrevZ = resetZ;
            inst.PrevFloorY = resetFloorY;
            if (inst.Root != null && IsFinite(resetX) && IsFinite(resetY) && IsFinite(resetZ))
                inst.Root.position = inst.HomePos;
            inst.AnimDriver?.ResetAfterRespawn();
        }

        private void CancelActiveCast(PlanetaryMonsterInstance inst)
        {
            if (inst.Root != null && _positionalUltVfx != null)
                _positionalUltVfx.CancelForCaster(inst.Root);
            inst.ActiveCastUsesPositionalUltVfx = false;
            inst.ActiveCastUltRadius = 0f;
            inst.ActiveCastUltPaletteKey = null;
            inst.ActiveCastUltOrigin = Vector3.zero;
            inst.CastingSkillIndex = -1;
            inst.CastElapsed = 0f;
            inst.CastDuration = 0f;
            inst.CastForward = Vector3.forward;
            if (inst.Agent != null)
                inst.Agent.Casting = false;
            if (inst.TelegraphRingGo != null)
            {
                Destroy(inst.TelegraphRingGo);
                inst.TelegraphRingGo = null;
            }
        }

        private static void ClearDefendState(PlanetaryMonsterInstance inst)
        {
            inst.DefendTimer = 0f;
            if (inst.Agent != null)
                inst.Agent.Defending = false;
            CleanupWardDome(inst);
        }

        private static void CleanupWardDome(PlanetaryMonsterInstance inst)
        {
            if (inst.ActiveWardDomeGo != null)
            {
                Destroy(inst.ActiveWardDomeGo);
                inst.ActiveWardDomeGo = null;
            }
        }

        private void TickStatuses(PlanetaryMonsterInstance inst, float dt)
        {
            bool regenTicked = false;
            bool alive = inst.Alive && inst.Hp > 0f;
            for (int i = inst.Statuses.Count - 1; i >= 0; i--)
            {
                var st = inst.Statuses[i];
                if (st == null) { inst.Statuses.RemoveAt(i); continue; }
                st.RemainingSeconds -= dt;
                if (alive && st.Type == StatusEffectType.Regen)
                {
                    st.TickTimer += dt;
                    if (st.TickTimer >= MapStatusRules.StatusTickSeconds)
                    {
                        st.TickTimer -= MapStatusRules.StatusTickSeconds;
                        regenTicked = true;
                    }
                }
                if (st.RemainingSeconds <= 0f)
                    inst.Statuses.RemoveAt(i);
            }

            if (regenTicked && alive && inst.Hp < inst.MaxHp)
            {
                int heal = Mathf.Max(1, Mathf.RoundToInt(inst.MaxHp * MapStatusRules.RegenMaxHpFractionPerTick));
                inst.Hp = Mathf.Min(inst.MaxHp, inst.Hp + heal);
                if (inst.Root != null)
                {
                    float scaleMeters = inst.Species != null ? inst.Species.ScaleMeters : 2.5f;
                    Vector3 popPos = inst.Root.position + Vector3.up * (scaleMeters + 0.4f);
                    FloatingDamageNumberSystem.Spawn(popPos, heal, DamagePopupKind.Heal, false, false, "REGEN");
                }
            }
        }

        private void RegisterPlayerDebuff(PlanetaryMonsterSkillDef skill)
        {
            if (skill == null || skill.StatusEffect == StatusEffectType.None || skill.StatusDurationSec <= 0f || IsBeneficialStatus(skill.StatusEffect))
                return;

            for (int i = 0; i < _activeDebuffs.Count; i++)
            {
                if (_activeDebuffs[i].Effect == skill.StatusEffect)
                {
                    _activeDebuffs[i].RemainingSec = Mathf.Max(_activeDebuffs[i].RemainingSec, skill.StatusDurationSec);
                    _activeDebuffs[i].TotalDurationSec = Mathf.Max(_activeDebuffs[i].TotalDurationSec, skill.StatusDurationSec);
                    _activeDebuffs[i].SkillIconResourcePath = skill.IconResourcePath;
                    _activeDebuffs[i].PrimaryHex = skill.PrimaryHex;
                    return;
                }
            }

            if (_activeDebuffs.Count >= 6)
                _activeDebuffs.RemoveAt(0);

            _activeDebuffs.Add(new ActiveDebuffEntry
            {
                Effect = skill.StatusEffect,
                SkillIconResourcePath = skill.IconResourcePath,
                RemainingSec = skill.StatusDurationSec,
                TotalDurationSec = skill.StatusDurationSec,
                PrimaryHex = skill.PrimaryHex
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

        private PlanetaryMonsterInstance FindOwnedSelectedTarget(Vector3 heroPos, IWorldCombatTarget activeSelectedTarget)
        {
            if (activeSelectedTarget == null || !activeSelectedTarget.Alive)
                return null;

            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null) continue;
                if (!ReferenceEquals(inst, activeSelectedTarget)) continue;
                return Vector3.Distance(heroPos, inst.Root.position) <= TargetCardSelectedMaxRangeMeters
                    ? inst
                    : null;
            }
            return null;
        }

        private void UpdateUiOverlay(float dt, Vector3 heroPos, bool isPortuguese, IWorldCombatTarget activeSelectedTarget)
        {
            if (_uiOverlay == null) return;

            var cardTarget = FindOwnedSelectedTarget(heroPos, activeSelectedTarget);
            PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData targetData = default;
            if (cardTarget != null && cardTarget.Root != null)
            {
                int skillCount = GetSkillCount(cardTarget.Species);
                var sk0 = skillCount > 0 ? cardTarget.Species.GetSkill(0) : null;
                var sk1 = skillCount > 1 ? cardTarget.Species.GetSkill(1) : null;
                var sk2 = skillCount > 2 ? cardTarget.Species.GetSkill(2) : null;
                var sk3 = skillCount > 3 ? cardTarget.Species.GetSkill(3) : null;
                var sk4 = skillCount > 4 ? cardTarget.Species.GetSkill(4) : null;
                var sk5 = skillCount > 5 ? cardTarget.Species.GetSkill(5) : null;

                float cd0 = ComputeSkillCooldown01(sk0, cardTarget.SkillCooldowns[0]);
                float cd1 = ComputeSkillCooldown01(sk1, cardTarget.SkillCooldowns[1]);
                float cd2 = ComputeSkillCooldown01(sk2, cardTarget.SkillCooldowns[2]);
                float cd3 = ComputeSkillCooldown01(sk3, cardTarget.SkillCooldowns[3]);
                float cd4 = ComputeSkillCooldown01(sk4, cardTarget.SkillCooldowns[4]);
                float cd5 = ComputeSkillCooldown01(sk5, cardTarget.SkillCooldowns[5]);

                targetData = new PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData
                {
                    Visible = true,
                    Species = cardTarget.Species,
                    Level = cardTarget.Level,
                    DistanceMeters = Vector3.Distance(heroPos, cardTarget.Root.position),
                    Hp = cardTarget.Hp,
                    MaxHp = cardTarget.MaxHp,
                    Ward = cardTarget.Ward,
                    MaxWard = cardTarget.MaxWard,
                    IsDefendingStance = cardTarget.DefendTimer > 0f,
                    ActiveCastSlotIndex = cardTarget.CastingSkillIndex,
                    ActiveCastProgress01 = cardTarget.CastingSkillIndex >= 0 && cardTarget.CastDuration > 0.01f
                        ? Mathf.Clamp01(cardTarget.CastElapsed / cardTarget.CastDuration)
                        : 0f,
                    SkillCount = skillCount,
                    Skill0Cooldown01 = cd0,
                    Skill1Cooldown01 = cd1,
                    Skill2Cooldown01 = cd2,
                    Skill3Cooldown01 = cd3,
                    Skill4Cooldown01 = cd4,
                    Skill5Cooldown01 = cd5,
                    Skill0Ready = skillCount > 0 && cardTarget.SkillCooldowns[0] <= 0.01f,
                    Skill1Ready = skillCount > 1 && cardTarget.SkillCooldowns[1] <= 0.01f,
                    Skill2Ready = skillCount > 2 && cardTarget.SkillCooldowns[2] <= 0.01f,
                    Skill3Ready = skillCount > 3 && cardTarget.SkillCooldowns[3] <= 0.01f,
                    Skill4Ready = skillCount > 4 && cardTarget.SkillCooldowns[4] <= 0.01f,
                    Skill5Ready = skillCount > 5 && cardTarget.SkillCooldowns[5] <= 0.01f
                };
            }

            PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData telegraphData = default;
            float bestTelegraphDist = float.MaxValue;
            bool bestIsCardTarget = false;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || !inst.InCombat || inst.CastingSkillIndex < 0 || inst.Root == null) continue;
                var activeSkill = inst.Species != null ? inst.Species.GetSkill(inst.CastingSkillIndex) : null;
                if (!IsOffensiveTelegraphSkill(activeSkill)) continue;

                float dist = Vector3.Distance(heroPos, inst.Root.position);
                float maxBannerDist = Mathf.Clamp(activeSkill.RangeMeters + 6.0f, TelegraphBannerMinRangeMeters, TelegraphBannerMaxRangeMeters);
                if (dist > maxBannerDist) continue;

                bool isCardTarget = ReferenceEquals(inst, cardTarget);
                if (bestIsCardTarget && !isCardTarget) continue;
                if (isCardTarget || dist < bestTelegraphDist)
                {
                    bestIsCardTarget = isCardTarget;
                    bestTelegraphDist = dist;
                    telegraphData = new PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData
                    {
                        Active = true,
                        Species = inst.Species,
                        Skill = activeSkill,
                        CastProgress01 = inst.CastDuration > 0.01f ? Mathf.Clamp01(inst.CastElapsed / inst.CastDuration) : 0f,
                        DistanceMeters = dist
                    };
                }
            }

            _debuffSnapshot.Clear();
            for (int i = 0; i < _activeDebuffs.Count; i++)
            {
                var d = _activeDebuffs[i];
                _debuffSnapshot.Add(new PlanetaryMonsterSkillUxOverlay.PlanetaryDebuffPillData
                {
                    SkillIconResourcePath = d.SkillIconResourcePath,
                    Effect = d.Effect,
                    RemainingSec = d.RemainingSec,
                    TotalDurationSec = d.TotalDurationSec,
                    PrimaryHex = d.PrimaryHex
                });
            }

            _uiOverlay.UpdateFrame(dt, isPortuguese, in targetData, in telegraphData, _debuffSnapshot);
        }

        private float ComputeRespawnSeconds(PlanetaryMonsterThreatTier tier)
        {
            float t = NextFloat01();
            switch (tier)
            {
                case PlanetaryMonsterThreatTier.Apex:
                    return Mathf.Lerp(52f, 60f, t);
                case PlanetaryMonsterThreatTier.Elite:
                    return Mathf.Lerp(45f, 54f, t);
                default:
                    return Mathf.Lerp(36f, 46f, t);
            }
        }

        private float SampleFloorOrFallback(float x, float z, float fallbackY)
        {
            if (_sampleFloor == null) return fallbackY;
            float y = _sampleFloor(x, z, out bool walkable);
            if (!walkable || float.IsNaN(y) || float.IsInfinity(y))
                return fallbackY;
            return y;
        }

        private static float ResolveTelegraphRadius(PlanetaryMonsterSpeciesDef species, PlanetaryMonsterSkillDef skill)
        {
            if (skill == null) return 3.6f;
            switch (skill.DeliveryKind)
            {
                case PlanetaryMonsterSkillDelivery.GroundNova:
                case PlanetaryMonsterSkillDelivery.VortexPull:
                    return Mathf.Clamp(skill.RangeMeters * 0.72f, 2.2f, 9.5f);
                case PlanetaryMonsterSkillDelivery.HazardZone:
                    return Mathf.Clamp(skill.RangeMeters * 0.72f, 2.0f, 9.5f);
                case PlanetaryMonsterSkillDelivery.ConeBreath:
                    return Mathf.Clamp(skill.RangeMeters * 0.88f, 2.4f, 10.5f);
                case PlanetaryMonsterSkillDelivery.ProjectileVolley:
                    return Mathf.Clamp(skill.RangeMeters * 0.30f, 1.8f, 4.5f);
                case PlanetaryMonsterSkillDelivery.MultiBeam:
                    return Mathf.Clamp(skill.RangeMeters * 0.32f, 2.0f, 4.8f);
                case PlanetaryMonsterSkillDelivery.LungeRush:
                {
                    float baseR = species != null && species.ThreatTier == PlanetaryMonsterThreatTier.Apex ? 3.8f
                        : (species != null && species.ThreatTier == PlanetaryMonsterThreatTier.Elite ? 3.2f : 2.6f);
                    return Mathf.Clamp(baseR, 2.4f, 4.2f);
                }
                default:
                    return 3.6f;
            }
        }

        private static bool IsOffensiveTelegraphSkill(PlanetaryMonsterSkillDef skill)
        {
            return skill != null
                   && skill.DeliveryKind != PlanetaryMonsterSkillDelivery.WardBastion
                   && skill.DamageMultiplier > 0.01f;
        }

        private static bool IsSelfCenteredDelivery(PlanetaryMonsterSkillDelivery delivery)
        {
            return delivery == PlanetaryMonsterSkillDelivery.GroundNova
                   || delivery == PlanetaryMonsterSkillDelivery.WardBastion
                   || delivery == PlanetaryMonsterSkillDelivery.VortexPull;
        }

        private static bool IsCasterAnchoredDelivery(PlanetaryMonsterSkillDelivery delivery)
        {
            return IsSelfCenteredDelivery(delivery)
                   || delivery == PlanetaryMonsterSkillDelivery.ConeBreath;
        }

        private static bool IsActionBlockedByStatus(PlanetaryMonsterInstance inst)
        {
            if (inst == null || inst.Statuses == null) return false;
            for (int i = 0; i < inst.Statuses.Count; i++)
            {
                var st = inst.Statuses[i];
                if (st == null || st.RemainingSeconds <= 0f) continue;
                switch (st.Type)
                {
                    case StatusEffectType.Stun:
                    case StatusEffectType.Sleep:
                    case StatusEffectType.Disable:
                    case StatusEffectType.Stop:
                    case StatusEffectType.Petrify:
                    case StatusEffectType.Confuse:
                    case StatusEffectType.Charm:
                        return true;
                }
            }
            return false;
        }

        private static bool IsCastBlockedByStatus(PlanetaryMonsterInstance inst)
        {
            if (IsActionBlockedByStatus(inst)) return true;
            if (inst == null || inst.Statuses == null) return false;
            for (int i = 0; i < inst.Statuses.Count; i++)
            {
                var st = inst.Statuses[i];
                if (st == null || st.RemainingSeconds <= 0f) continue;
                if (st.Type == StatusEffectType.Silence || st.Type == StatusEffectType.Toad)
                    return true;
            }
            return false;
        }

        private static Mesh GetConeTelegraphMesh()
        {
            if (_coneTelegraphMesh != null) return _coneTelegraphMesh;
            const int segs = 16;
            float halfRad = ConeBreathHalfAngleDeg * Mathf.Deg2Rad;
            var m = new Mesh
            {
                name = "PM_Telegraph_ConeSector",
                hideFlags = HideFlags.DontSave
            };

            var verts = new Vector3[1 + (segs + 1) * 2];
            var uvs = new Vector2[verts.Length];
            var tris = new int[segs * 9];

            verts[0] = Vector3.zero;
            uvs[0] = new Vector2(0.5f, 0.5f);

            for (int i = 0; i <= segs; i++)
            {
                float t = i / (float)segs;
                float ang = Mathf.Lerp(-halfRad, halfRad, t);
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);
                int inIdx = 1 + i * 2;
                int outIdx = inIdx + 1;
                verts[inIdx] = new Vector3(sx * 0.86f, 0.01f, cz * 0.86f);
                uvs[inIdx] = new Vector2(0.5f + sx * 0.43f, 0.5f + cz * 0.43f);
                verts[outIdx] = new Vector3(sx, 0.02f, cz);
                uvs[outIdx] = new Vector2(0.5f + sx * 0.5f, 0.5f + cz * 0.5f);
            }

            // Winding horario visto de +Y => normal aponta para cima (+Y) em coordenadas esquerdas Unity.
            for (int i = 0; i < segs; i++)
            {
                int in0 = 1 + i * 2;
                int out0 = in0 + 1;
                int in1 = in0 + 2;
                int out1 = out0 + 2;
                int ti = i * 9;
                tris[ti] = 0; tris[ti + 1] = in0; tris[ti + 2] = in1;
                tris[ti + 3] = in0; tris[ti + 4] = out0; tris[ti + 5] = in1;
                tris[ti + 6] = out0; tris[ti + 7] = out1; tris[ti + 8] = in1;
            }

            m.vertices = verts;
            m.uv = uvs;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            _coneTelegraphMesh = m;
            return m;
        }

        private static bool IsBeneficialStatus(StatusEffectType effect)
        {
            return effect != StatusEffectType.None && !EnemyCombatBarRules.IsDebuffStatus(effect);
        }

        private static int GetSkillCount(PlanetaryMonsterSpeciesDef species)
        {
            if (species == null || species.Skills == null) return 0;
            return Mathf.Clamp(species.Skills.Count, 0, MaxSkillsPerMonster);
        }

        private static float ComputeSkillCooldown01(PlanetaryMonsterSkillDef skill, float remainingSec)
        {
            if (skill == null || skill.CooldownSec <= 0.01f) return 0f;
            return Mathf.Clamp01(remainingSec / skill.CooldownSec);
        }

        private static float TriggerApexPositionalUltimateVfx(
            BossPositionalUltimateVfxController ultVfx,
            PlanetaryMonsterInstance inst,
            PlanetaryMonsterSkillDef skill,
            Vector3 origin,
            Vector3 castForward,
            float castDur,
            float fallbackRadius,
            out string paletteKey)
        {
            paletteKey = !string.IsNullOrEmpty(skill.PrimaryHex)
                ? skill.PrimaryHex
                : (inst.Species != null && !string.IsNullOrEmpty(inst.Species.PrimaryHex) ? inst.Species.PrimaryHex : "thermal");

            BossPositionalUltimateDef preset = null;
            if (!string.IsNullOrEmpty(skill.SkillId))
                BossPositionalUltimateRules.TryGetPresetForSkill(skill.SkillId, out preset);
            if (preset == null && inst.Species != null && !string.IsNullOrEmpty(inst.Species.SpeciesId))
                BossPositionalUltimateRules.TryGetPresetForSkill(inst.Species.SpeciesId + "_s6", out preset);

            BossUltimateBeatDef beat0 = preset != null && preset.Beats != null && preset.Beats.Count > 0
                ? preset.Beats[0]
                : null;

            float outerRadius = preset != null && preset.ArenaRadiusMeters > 1f
                ? preset.ArenaRadiusMeters
                : Mathf.Max(14f, fallbackRadius * 2.2f);
            if (beat0 != null && beat0.OuterRadius > 1f)
                outerRadius = beat0.OuterRadius;

            PositionalUltimatePattern pattern = beat0 != null
                ? beat0.Pattern
                : (preset != null ? preset.Pattern : MapDeliveryToUltimatePattern(skill.DeliveryKind));

            switch (pattern)
            {
                case PositionalUltimatePattern.SweepingStraightLines:
                {
                    float lineWidth = beat0 != null && beat0.LineWidth > 0.2f ? beat0.LineWidth : 2.8f;
                    ultVfx.TriggerSweepingLineTelegraph(inst.Root, origin, castForward, outerRadius, lineWidth, castDur, paletteKey);
                    break;
                }
                case PositionalUltimatePattern.ClockRays360:
                {
                    int rayCount = beat0 != null && beat0.RayCount >= 2 ? beat0.RayCount : 8;
                    float rayHalfRad = beat0 != null && beat0.RayHalfWidthRad > 0.005f ? beat0.RayHalfWidthRad : 0.08f;
                    float rayWidthNorm = Mathf.Clamp(rayHalfRad * 0.5f, 0.016f, 0.08f);
                    float spin = beat0 != null ? beat0.SpinRadPerSec : 0.65f;
                    float startPhase = Mathf.Atan2(castForward.x, castForward.z);
                    ultVfx.TriggerClockRays360Telegraph(inst.Root, origin, outerRadius, rayCount, rayWidthNorm, startPhase, spin, castDur, paletteKey);
                    break;
                }
                case PositionalUltimatePattern.ExpandingShockRings:
                {
                    float innerRadius = beat0 != null && beat0.InnerRadius > 0.2f
                        ? beat0.InnerRadius
                        : Mathf.Max(2.0f, outerRadius * 0.16f);
                    ultVfx.TriggerExpandingShockRingTelegraph(inst.Root, origin, innerRadius, outerRadius, castDur, paletteKey);
                    break;
                }
                default:
                {
                    float innerSafeRadius = (beat0 != null && beat0.SafePockets != null && beat0.SafePockets.Count > 0 && beat0.SafePockets[0].Radius > 0.2f)
                        ? beat0.SafePockets[0].Radius
                        : Mathf.Clamp(outerRadius * 0.36f, 3.0f, 8.5f);
                    ultVfx.TriggerSafePocketTelegraph(inst.Root, origin, outerRadius, innerSafeRadius, castDur, paletteKey);
                    break;
                }
            }

            return outerRadius;
        }

        private static PositionalUltimatePattern MapDeliveryToUltimatePattern(PlanetaryMonsterSkillDelivery delivery)
        {
            switch (delivery)
            {
                case PlanetaryMonsterSkillDelivery.MultiBeam:
                    return PositionalUltimatePattern.ClockRays360;
                case PlanetaryMonsterSkillDelivery.ConeBreath:
                case PlanetaryMonsterSkillDelivery.LungeRush:
                    return PositionalUltimatePattern.SweepingStraightLines;
                case PlanetaryMonsterSkillDelivery.GroundNova:
                    return PositionalUltimatePattern.ExpandingShockRings;
                default:
                    return PositionalUltimatePattern.SafePocketCircles;
            }
        }

        private static MonsterCombatRank ResolveRank(PlanetaryMonsterSpeciesDef species)
        {
            if (species == null) return MonsterCombatRank.Soldier;
            switch (species.ThreatTier)
            {
                case PlanetaryMonsterThreatTier.Apex: return MonsterCombatRank.UniqueBoss;
                case PlanetaryMonsterThreatTier.Elite: return MonsterCombatRank.General;
                default: return MonsterCombatRank.Soldier;
            }
        }

        private static Vector3 GetGroundAnchoredPosition(PlanetaryMonsterInstance inst)
        {
            if (inst == null || inst.Root == null) return Vector3.zero;
            float y = inst.Agent != null ? inst.Agent.FloorY : inst.Root.position.y;
            return new Vector3(inst.Root.position.x, y, inst.Root.position.z);
        }

        private static bool HasClearLineAndHeight(
            Vector3 fromPos,
            Vector3 toPos,
            Transform ignoreA,
            Transform ignoreB,
            float maxYDelta = MaxCombatLineYDelta)
        {
            if (Mathf.Abs(fromPos.y - toPos.y) > maxYDelta)
                return false;

            return CombatLineOfSightAndDetour.HasCombatLineOfSight(fromPos, toPos, ignoreA, ignoreB);
        }

        private void EnforcePhysicsObstacleCollision(
            PlanetaryMonsterInstance inst,
            int instanceIndex,
            float dt,
            Vector3 heroPos,
            Transform heroTransform,
            bool isGrounded)
        {
            var a = inst.Agent;
            if (a == null) return;

            float prevX = IsFinite(inst.PrevX) ? inst.PrevX : (IsFinite(inst.HomePos.x) ? inst.HomePos.x : 0f);
            float prevZ = IsFinite(inst.PrevZ) ? inst.PrevZ : (IsFinite(inst.HomePos.z) ? inst.HomePos.z : 0f);
            float prevFloorY = IsFinite(inst.PrevFloorY) ? inst.PrevFloorY : (IsFinite(inst.HomePos.y) ? inst.HomePos.y : 0f);
            float hoverOffset = isGrounded
                ? 0f
                : (IsFinite(a.Y) && IsFinite(a.FloorY)
                    ? a.Y - a.FloorY
                    : (IsFinite(inst.PrevY) ? inst.PrevY - prevFloorY : Mathf.Max(0f, a.HoverHeight)));
            if (!IsFinite(hoverOffset))
                hoverOffset = Mathf.Max(0f, a.HoverHeight);

            if (!IsFinite(a.X) || !IsFinite(a.Z) || !IsFinite(a.FloorY))
            {
                a.X = prevX;
                a.Z = prevZ;
                a.FloorY = prevFloorY;
                a.Y = isGrounded ? prevFloorY : prevFloorY + hoverOffset;
                a.Vx = 0f;
                a.Vz = 0f;
                return;
            }

            if (!IsFinite(a.Y))
                a.Y = isGrounded ? a.FloorY : a.FloorY + hoverOffset;

            if (!IsFinite(a.Vx) || !IsFinite(a.Vz))
            {
                a.Vx = 0f;
                a.Vz = 0f;
            }

            // Throttling por distancia: monstros muito longe do heroi pulam sweeps caros de Fisica.
            float heroDx = a.X - heroPos.x;
            float heroDz = a.Z - heroPos.z;
            if (heroDx * heroDx + heroDz * heroDz > ObstacleCheckMaxRangeSq)
                return;

            if (_avoidanceWalkableFn == null) _avoidanceWalkableFn = IsWalkableAvoidanceCandidate;
            if (_avoidanceSampleFloorFn == null) _avoidanceSampleFloorFn = SampleAvoidanceFloorY;

            float bodyRadius = ResolveBodyRadius(inst.Species);
            float bodyHeight = ResolveBodyHeight(inst.Species);
            float maxStepUp = ResolveMaxStepUp(inst.Species, isGrounded);

            Vector3 prevFeet = new Vector3(prevX, prevFloorY, prevZ);
            Vector3 desiredFeet = new Vector3(a.X, a.FloorY, a.Z);
            float dx = a.X - prevX;
            float dz = a.Z - prevZ;
            float stepDist = Mathf.Sqrt(dx * dx + dz * dz);

            // Ignora _rosterRoot inteiro para nao colidir com CapsuleColliders de clique de outros monstros nem VFX.
            _ignoreScratch[0] = _rosterRoot != null ? _rosterRoot : inst.Root;
            _ignoreScratch[1] = heroTransform;
            try
            {
                if (stepDist <= 1e-4f)
                {
                    if (CharacterCollisionSweep.IsBlockedAt(prevFeet, prevFloorY, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch))
                    {
                        TryResolveStationaryOverlap(
                            inst, instanceIndex, prevFeet, dt, bodyRadius, bodyHeight, maxStepUp, isGrounded, hoverOffset);
                    }
                    return;
                }

                float sweepGroundY = Mathf.Abs(a.FloorY - prevFloorY) <= 0.08f
                    ? a.FloorY
                    : (a.FloorY > prevFloorY ? prevFloorY : (prevFloorY + a.FloorY) * 0.5f);

                bool blocked = CharacterCollisionSweep.IsMoveBlockedBySolid(
                    prevFeet, desiredFeet, sweepGroundY, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch);

                if (!blocked && CharacterCollisionSweep.IsBlockedAt(
                        desiredFeet, a.FloorY, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch))
                {
                    // Se a origem ja estava sobreposta e IsMoveBlockedBySolid liberou o passo, permite o escape.
                    if (!CharacterCollisionSweep.IsBlockedAt(
                            prevFeet, prevFloorY, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch))
                    {
                        blocked = true;
                    }
                }

                if (!blocked)
                    return;

                int prefSide = inst.PreferredDetourSide != 0
                    ? inst.PreferredDetourSide
                    : ((instanceIndex & 1) == 0 ? 1 : -1);
                Vector3 desiredDirXZ = new Vector3(dx / stepDist, 0f, dz / stepDist);
                float clampedStep = Mathf.Min(stepDist, MaxObstacleAvoidStepMeters);

                _activeAvoidFromX = prevX;
                _activeAvoidFromZ = prevZ;
                _activeAvoidFromFloorY = prevFloorY;
                _activeAvoidRespectKeepOuts = !inst.InCombat;

                bool avoided = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                    prevFeet,
                    desiredDirXZ,
                    clampedStep,
                    bodyRadius,
                    bodyHeight,
                    maxStepUp,
                    ref prefSide,
                    _avoidanceWalkableFn,
                    _avoidanceSampleFloorFn,
                    out Vector3 outFeet,
                    out Vector3 outDirXZ,
                    _ignoreScratch);

                inst.PreferredDetourSide = prefSide >= 0 ? 1 : -1;

                if (avoided && IsFinite(outFeet.x) && IsFinite(outFeet.y) && IsFinite(outFeet.z))
                {
                    a.X = outFeet.x;
                    a.Z = outFeet.z;
                    a.FloorY = outFeet.y;
                    a.Y = isGrounded ? outFeet.y : outFeet.y + hoverOffset;

                    float speed = Mathf.Sqrt(a.Vx * a.Vx + a.Vz * a.Vz);
                    if (speed > 0.05f && outDirXZ.sqrMagnitude > 1e-4f
                        && IsFinite(outDirXZ.x) && IsFinite(outDirXZ.z))
                    {
                        Vector3 dirNorm = new Vector3(outDirXZ.x, 0f, outDirXZ.z).normalized;
                        float steerSpeed = Mathf.Min(speed * 0.85f, Mathf.Max(0.5f, a.MoveSpeed));
                        a.Vx = dirNorm.x * steerSpeed;
                        a.Vz = dirNorm.z * steerSpeed;
                        if (!a.Casting && inst.CastingSkillIndex < 0 && !a.Defending)
                            a.YawRad = Mathf.Atan2(dirNorm.x, dirNorm.z);
                    }
                }
                else
                {
                    a.X = prevX;
                    a.Z = prevZ;
                    a.FloorY = prevFloorY;
                    a.Y = isGrounded ? prevFloorY : prevFloorY + hoverOffset;
                    a.Vx *= 0.25f;
                    a.Vz *= 0.25f;
                    if (a.Vx * a.Vx + a.Vz * a.Vz < 0.0025f)
                    {
                        a.Vx = 0f;
                        a.Vz = 0f;
                    }
                }

                if (instanceIndex >= 0 && instanceIndex < _motionAgents.Count && !ReferenceEquals(_motionAgents[instanceIndex], a))
                    _motionAgents[instanceIndex] = a;
            }
            finally
            {
                _ignoreScratch[0] = null;
                _ignoreScratch[1] = null;
                _activeAvoidFromX = 0f;
                _activeAvoidFromZ = 0f;
                _activeAvoidFromFloorY = 0f;
                _activeAvoidRespectKeepOuts = false;
            }
        }

        private void TryResolveStationaryOverlap(
            PlanetaryMonsterInstance inst,
            int instanceIndex,
            Vector3 prevFeet,
            float dt,
            float bodyRadius,
            float bodyHeight,
            float maxStepUp,
            bool isGrounded,
            float hoverOffset)
        {
            if (dt <= 0f) return;
            var a = inst.Agent;
            if (!CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                    prevFeet, prevFeet.y, out Vector3 escDir, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch))
                return;

            if (!IsFinite(escDir.x) || !IsFinite(escDir.z)) return;
            escDir.y = 0f;
            float escSq = escDir.sqrMagnitude;
            if (escSq <= 1e-6f) return;
            escDir /= Mathf.Sqrt(escSq);

            float escapeDist = Mathf.Clamp(Mathf.Max(0.15f, a.MoveSpeed * dt), 0.15f, 0.85f);
            int prefSide = inst.PreferredDetourSide != 0
                ? inst.PreferredDetourSide
                : ((instanceIndex & 1) == 0 ? 1 : -1);

            _activeAvoidFromX = prevFeet.x;
            _activeAvoidFromZ = prevFeet.z;
            _activeAvoidFromFloorY = prevFeet.y;
            _activeAvoidRespectKeepOuts = !inst.InCombat;

            bool escaped = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                prevFeet,
                escDir,
                escapeDist,
                bodyRadius,
                bodyHeight,
                maxStepUp,
                ref prefSide,
                _avoidanceWalkableFn,
                _avoidanceSampleFloorFn,
                out Vector3 outFeet,
                out _,
                _ignoreScratch);

            inst.PreferredDetourSide = prefSide >= 0 ? 1 : -1;
            if (escaped && IsFinite(outFeet.x) && IsFinite(outFeet.y) && IsFinite(outFeet.z))
            {
                a.X = outFeet.x;
                a.Z = outFeet.z;
                a.FloorY = outFeet.y;
                a.Y = isGrounded ? outFeet.y : outFeet.y + hoverOffset;
                if (instanceIndex >= 0 && instanceIndex < _motionAgents.Count && !ReferenceEquals(_motionAgents[instanceIndex], a))
                    _motionAgents[instanceIndex] = a;
            }
        }

        private void ResolveSpawnOverlap(
            PlanetaryMonsterSpeciesDef species,
            bool isGrounded,
            Transform heroTransform,
            Transform ignoreSelf,
            ref float x,
            ref float floorY,
            ref float z,
            bool respectKeepOuts)
        {
            if (species == null || !IsFinite(x) || !IsFinite(floorY) || !IsFinite(z))
                return;

            if (_avoidanceWalkableFn == null) _avoidanceWalkableFn = IsWalkableAvoidanceCandidate;
            if (_avoidanceSampleFloorFn == null) _avoidanceSampleFloorFn = SampleAvoidanceFloorY;

            float bodyRadius = ResolveBodyRadius(species);
            float bodyHeight = ResolveBodyHeight(species);
            float maxStepUp = ResolveMaxStepUp(species, isGrounded);
            float stepDist = Mathf.Clamp(bodyRadius * 1.15f, 0.65f, 1.35f);
            int prefSide = (species.SpeciesId != null && (species.SpeciesId.Length & 1) == 0) ? 1 : -1;

            _ignoreScratch[0] = _rosterRoot != null ? _rosterRoot : ignoreSelf;
            _ignoreScratch[1] = heroTransform;
            try
            {
                for (int attempt = 0; attempt < SpawnOverlapMaxAttempts; attempt++)
                {
                    Vector3 curFeet = new Vector3(x, floorY, z);
                    if (!CharacterCollisionSweep.IsBlockedAt(curFeet, floorY, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch))
                        break;

                    if (!CharacterCollisionSweep.TryGetOverlapEscapeDirectionXZ(
                            curFeet, floorY, out Vector3 escDir, bodyRadius, bodyHeight, maxStepUp, _ignoreScratch))
                        break;

                    if (!IsFinite(escDir.x) || !IsFinite(escDir.z))
                        break;
                    escDir.y = 0f;
                    float escSq = escDir.sqrMagnitude;
                    if (escSq <= 1e-6f)
                        break;
                    escDir /= Mathf.Sqrt(escSq);

                    _activeAvoidFromX = x;
                    _activeAvoidFromZ = z;
                    _activeAvoidFromFloorY = floorY;
                    _activeAvoidRespectKeepOuts = respectKeepOuts;

                    bool nudged = CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                        curFeet,
                        escDir,
                        stepDist,
                        bodyRadius,
                        bodyHeight,
                        maxStepUp,
                        ref prefSide,
                        _avoidanceWalkableFn,
                        _avoidanceSampleFloorFn,
                        out Vector3 outFeet,
                        out _,
                        _ignoreScratch);

                    if (!nudged || !IsFinite(outFeet.x) || !IsFinite(outFeet.y) || !IsFinite(outFeet.z))
                        break;

                    x = outFeet.x;
                    floorY = outFeet.y;
                    z = outFeet.z;
                }
            }
            finally
            {
                _ignoreScratch[0] = null;
                _ignoreScratch[1] = null;
                _activeAvoidFromX = 0f;
                _activeAvoidFromZ = 0f;
                _activeAvoidFromFloorY = 0f;
                _activeAvoidRespectKeepOuts = false;
            }
        }

        private bool IsWalkableAvoidanceCandidate(float x, float z)
        {
            if (!IsFinite(x) || !IsFinite(z))
                return false;

            if (_isGateBlocked != null && _isGateBlocked(_activeAvoidFromX, _activeAvoidFromZ, x, z))
                return false;

            if (_activeAvoidRespectKeepOuts && _keepOuts != null)
            {
                for (int k = 0; k < _keepOuts.Count; k++)
                {
                    var zone = _keepOuts[k];
                    if (!IsFinite(zone.X) || !IsFinite(zone.Z) || !IsFinite(zone.Radius) || zone.Radius < 0f)
                        continue;

                    float coreR = zone.Radius + PlanetaryMonsterMovementRules.KeepOutClearanceMargin;
                    float coreRSq = coreR * coreR;
                    float ndx = x - zone.X;
                    float ndz = z - zone.Z;
                    float nSq = ndx * ndx + ndz * ndz;
                    if (nSq < coreRSq)
                    {
                        float odx = _activeAvoidFromX - zone.X;
                        float odz = _activeAvoidFromZ - zone.Z;
                        float oSq = odx * odx + odz * odz;
                        if (oSq >= coreRSq || nSq < oSq)
                            return false;
                    }
                }
            }

            if (_sampleFloor == null)
                return true;

            float fy = _sampleFloor(x, z, out bool walkable);
            return walkable && IsFinite(fy);
        }

        private float SampleAvoidanceFloorY(float x, float z)
        {
            if (_sampleFloor == null)
                return _activeAvoidFromFloorY;

            float fy = _sampleFloor(x, z, out bool walkable);
            return walkable && IsFinite(fy) ? fy : float.NaN;
        }

        private static float ResolveBodyRadius(PlanetaryMonsterSpeciesDef species)
        {
            float scale = species != null ? species.ScaleMeters : 2.4f;
            return Mathf.Clamp(scale * 0.25f, 0.45f, 1.15f);
        }

        private static float ResolveBodyHeight(PlanetaryMonsterSpeciesDef species)
        {
            float scale = species != null ? species.ScaleMeters : 2.4f;
            return Mathf.Clamp(scale, 1.6f, 2.8f);
        }

        private static float ResolveMaxStepUp(PlanetaryMonsterSpeciesDef species, bool isGrounded)
        {
            if (isGrounded || species == null)
                return CharacterCollisionSweep.DefaultMaxStepUpMeters;
            return CharacterCollisionSweep.DefaultMaxStepUpMeters + Mathf.Clamp(species.HoverHeightMeters, 0f, 1.0f);
        }

        private static bool IsFinite(float value)
        {
            return !float.IsNaN(value) && !float.IsInfinity(value);
        }

        private static float HorizontalDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static Color ParseHexColor(string hex, Color fallback)
        {
            if (!string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c))
                return c;
            return fallback;
        }

        private float NextFloat01()
        {
            if (_managedRng != null)
                return (float)_managedRng.NextDouble();
            _rngState ^= _rngState << 13;
            _rngState ^= _rngState >> 17;
            _rngState ^= _rngState << 5;
            return (_rngState & 0x00FFFFFFu) / 16777216f;
        }
    }
}
