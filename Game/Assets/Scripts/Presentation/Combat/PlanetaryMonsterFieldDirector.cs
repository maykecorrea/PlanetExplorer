using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.Combat
{
    /// <summary>
    /// Diretor compartilhado de campo para os 35 Monstros Planetarios AAA articulados
    /// (Mapas 3 e 4: Ferrum-IX e No-Zero).
    /// - Gera spawns estratificados via <see cref="PlanetaryMonsterMovementRules.GenerateInitialMapSpawns"/>.
    /// - Gerencia modelos FBX, escala, CapsuleCollider, animacao 8 clipes (<see cref="PlanetaryMonsterAnimationDriver"/>),
    ///   VFX 3D (<see cref="PlanetaryMonsterVfxFactory"/>) e overlay UI Toolkit (<see cref="PlanetaryMonsterSkillUxOverlay"/>).
    /// - Executa locomocao anti-amontoamento 3 camadas, IA justa (max. 1 telegrafo simultaneo),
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
        private const float TargetCardAutoShowRangeMeters = 16.0f;
        private const float HitFlashCooldownSec = 0.18f;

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
            public readonly float[] SkillCooldowns = new float[3];
            public int CastingSkillIndex = -1;
            public float CastElapsed;
            public float CastDuration;
            public GameObject TelegraphRingGo;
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

        private PlanetaryMonsterSkillUxOverlay _uiOverlay;
        private uint _rngState = 0x9E3779B9u;
        private System.Random _managedRng;
        private int _respawnCounter;
        private bool _initialized;
        private bool _disposed;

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

            _uiOverlay = new PlanetaryMonsterSkillUxOverlay();
            _uiOverlay.EnsureMounted(null);
            _uiOverlay.HideAll();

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

            if (uiBlocked)
            {
                if (_uiOverlay != null)
                {
                    _uiOverlay.HideAll();
                    _uiOverlay.SetVisible(false);
                }
                return;
            }

            _uiOverlay?.SetVisible(true);

            TickActiveDebuffs(dt);

            // Verifica se ha algum outro monstro telegrafando neste frame
            int activeTelegraphIndex = -1;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst != null && inst.Alive && inst.CastingSkillIndex >= 0)
                {
                    activeTelegraphIndex = i;
                    break;
                }
            }

            // 1. Atualiza timers de morte/respawn, status e estado de aggro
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
                for (int s = 0; s < 3; s++)
                    inst.SkillCooldowns[s] = Mathf.Max(0f, inst.SkillCooldowns[s] - dt);

                if (inst.DefendTimer > 0f)
                {
                    inst.DefendTimer -= dt;
                    if (inst.DefendTimer <= 0f)
                        CleanupWardDome(inst);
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
                    if (distToHero <= inst.Species.AggroRangeMeters || (isAutoAttacking && isSelected))
                    {
                        inst.InCombat = true;
                        inst.AggroHoldTimer = Mathf.Max(inst.AggroHoldTimer, 6.0f);
                    }
                    else if (inst.InCombat && distToHero > inst.Species.AggroRangeMeters * 1.85f && inst.AggroHoldTimer <= 0f)
                    {
                        inst.InCombat = false;
                        inst.SustainedFocusTimer = 0f;
                    }
                }
                else
                {
                    inst.InCombat = false;
                }

                inst.Agent.Defending = inst.DefendTimer > 0f;
                inst.Agent.Casting = inst.CastingSkillIndex >= 0;
            }

            // 2. Locomocao 3 camadas + relaxamento par-a-par anti-amontoamento
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive) continue;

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
                    ref _rngState);
            }

            PlanetaryMonsterMovementRules.EnforcePlanetaryPairwiseSeparation(
                _motionAgents,
                _sampleFloor,
                _isGateBlocked,
                iterations: 6);

            // 3. Sincroniza Transform, executa IA de ataque/skills e anima clipes
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null) continue;

                var a = inst.Agent;
                bool isGrounded = inst.Species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
                float worldY = isGrounded ? a.FloorY : a.Y;
                inst.Root.position = new Vector3(a.X, worldY, a.Z);
                inst.Root.rotation = Quaternion.Euler(0f, a.YawRad * Mathf.Rad2Deg, 0f);

                float speedSq = a.Vx * a.Vx + a.Vz * a.Vz;
                float speed01 = Mathf.Clamp01(Mathf.Sqrt(speedSq) / Mathf.Max(0.5f, a.MoveSpeed));

                if (combatAllowed)
                {
                    float distToHero = HorizontalDistance(heroPos, inst.Root.position);
                    bool canCastNew = activeTelegraphIndex < 0;
                    bool startedCast = TickInstanceCombatAi(inst, heroPos, distToHero, dt, canCastNew);
                    if (startedCast)
                        activeTelegraphIndex = i;
                    else if (activeTelegraphIndex == i && inst.CastingSkillIndex < 0)
                        activeTelegraphIndex = -1;
                }

                float rollDeg = isGrounded ? 0f : a.RollDeg;
                inst.AnimDriver?.TickAnimation(dt, speed01, rollDeg, inst.DefendTimer > 0f, inst.PhaseOffset);
            }

            // 4. Atualiza Overlay UI Toolkit (Cartao Tatico + Banner de Telegrafia + Pilulas de Debuff)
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
            if (selected != null && selected.Alive && OwnsTarget(selected))
                return true;

            var near = ResolveAutoDisplayedTarget(heroPos, selected);
            return near != null;
        }

        public void ResetTelegraphsOnHeroDeath()
        {
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null) continue;
                CancelActiveCast(inst);
                CleanupWardDome(inst);
                inst.DefendTimer = 0f;
                inst.InCombat = false;
                inst.AggroHoldTimer = 0f;
                inst.SustainedFocusTimer = 0f;
                if (inst.Alive)
                {
                    inst.Ward = inst.MaxWard;
                    for (int s = 0; s < 3; s++)
                        inst.SkillCooldowns[s] = Mathf.Max(inst.SkillCooldowns[s], 2.0f + s * 1.2f);
                }
            }
            _activeDebuffs.Clear();
            _debuffSnapshot.Clear();
            _uiOverlay?.HideAll();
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
                CleanupWardDome(inst);
            }
            _instances.Clear();
            _motionAgents.Clear();
            _activeDebuffs.Clear();
            _debuffSnapshot.Clear();

            if (_uiOverlay != null)
            {
                _uiOverlay.HideAll();
                _uiOverlay.Dispose();
                _uiOverlay = null;
            }

            if (_rosterRoot != null)
            {
                Destroy(_rosterRoot.gameObject);
                _rosterRoot = null;
            }
        }

        private void OnDestroy()
        {
            Dispose();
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
            float spawnY = isGrounded ? rec.FloorY : rec.Y;
            rootGo.transform.position = new Vector3(rec.X, spawnY, rec.Z);
            rootGo.transform.rotation = Quaternion.Euler(0f, rec.YawRad * Mathf.Rad2Deg, 0f);

            Transform modelRoot = BuildVisualModel(species, rootGo.transform, primary, secondary);

            // Colisor generoso para clique esquerdo preciso em combate
            var cap = rootGo.AddComponent<CapsuleCollider>();
            float colHeight = Mathf.Max(1.9f, species.ScaleMeters);
            float colRadius = Mathf.Max(0.85f, species.HitRadiusMeters * 1.05f);
            cap.radius = colRadius;
            cap.height = colHeight;
            cap.center = new Vector3(0f, colHeight * 0.5f, 0f);

            var driver = rootGo.AddComponent<PlanetaryMonsterAnimationDriver>();
            driver.Initialize(species, modelRoot);
            driver.TriggerSpawn();

            PlanetaryMonsterVfxFactory.SpawnEmergenceRing(
                _rosterRoot,
                new Vector3(rec.X, rec.FloorY + 0.08f, rec.Z),
                Mathf.Max(1.8f, species.HitRadiusMeters * 1.55f),
                primary);

            int levelDelta = Mathf.Max(0, rec.Level - species.MinLevel);
            float levelScale = 1f + levelDelta * 0.045f;
            float maxHp = Mathf.Max(120f, species.MaxHp * levelScale);
            float maxWard = Mathf.Max(0f, species.MaxWard * levelScale);

            var agent = new PlanetaryMotionAgent
            {
                X = rec.X,
                Y = spawnY,
                Z = rec.Z,
                FloorY = rec.FloorY,
                YawRad = rec.YawRad,
                RollDeg = 0f,
                AnchorX = rec.AnchorX,
                AnchorZ = rec.AnchorZ,
                WanderTargetX = rec.X,
                WanderTargetZ = rec.Z,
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
                HomePos = new Vector3(rec.X, spawnY, rec.Z),
                Root = rootGo.transform,
                ModelRoot = modelRoot,
                AnimDriver = driver,
                Agent = agent,
                PrimaryColor = primary,
                SecondaryColor = secondary
            };

            for (int s = 0; s < 3; s++)
                inst.SkillCooldowns[s] = 1.5f + s * 2.2f + NextFloat01() * 1.5f;

            return inst;
        }

        private static Transform BuildVisualModel(
            PlanetaryMonsterSpeciesDef species,
            Transform parent,
            Color primary,
            Color secondary)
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

            NormalizeVisualScaleAndGround(visualGo, species.ScaleMeters, species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded);
            return visualGo.transform;
        }

        private static void NormalizeVisualScaleAndGround(GameObject visualGo, float targetScaleMeters, bool plantFeetAtZero)
        {
            var renderers = visualGo.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            Bounds combined = default;
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }

            if (!hasBounds) return;
            float refExtent = Mathf.Max(combined.size.y, Mathf.Max(combined.size.x, combined.size.z) * 0.55f);
            if (refExtent < 0.05f) return;

            float scale = Mathf.Clamp(targetScaleMeters / refExtent, 0.05f, 40f);
            visualGo.transform.localScale = Vector3.one * scale;

            hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                var r = renderers[i];
                if (r == null) continue;
                if (!hasBounds) { combined = r.bounds; hasBounds = true; }
                else combined.Encapsulate(r.bounds);
            }

            if (hasBounds && visualGo.transform.parent != null)
            {
                float parentY = visualGo.transform.parent.position.y;
                float deltaY = plantFeetAtZero
                    ? (parentY - combined.min.y)
                    : ((parentY + targetScaleMeters * 0.5f) - combined.center.y);
                visualGo.transform.localPosition += new Vector3(0f, deltaY, 0f);
            }
        }

        private bool TickInstanceCombatAi(
            PlanetaryMonsterInstance inst,
            Vector3 heroPos,
            float distToHero,
            float dt,
            bool canStartNewTelegraph)
        {
            // 1. Atualiza conjuracao / telegrafo ativo
            if (inst.CastingSkillIndex >= 0)
            {
                var skill = inst.Species.GetSkill(inst.CastingSkillIndex);
                inst.CastElapsed += dt;
                if (inst.TelegraphRingGo != null && skill != null && IsSelfCenteredDelivery(skill.DeliveryKind))
                {
                    inst.TelegraphRingGo.transform.position = new Vector3(
                        inst.Root.position.x,
                        inst.Agent.FloorY + 0.08f,
                        inst.Root.position.z);
                }

                if (inst.CastElapsed >= inst.CastDuration)
                {
                    ResolveCompletedSkill(inst, skill, heroPos);
                    return false;
                }
                return false;
            }

            if (!inst.InCombat || inst.DefendTimer > 0f)
                return false;

            // 2. Rotacao de 3 skills com portao estrito de max. 1 telegrafo simultaneo
            if (canStartNewTelegraph)
            {
                float hpPct = inst.Hp / Mathf.Max(1f, inst.MaxHp);
                int nextSkillIdx = PlanetaryMonsterMovementRules.SelectNextReadySkill(
                    inst.Species,
                    inst.SkillCooldowns,
                    distToHero,
                    anyOtherMonsterTelegraphing: false,
                    hpPct);

                if (nextSkillIdx >= 0)
                {
                    StartSkillCast(inst, nextSkillIdx, heroPos);
                    return true;
                }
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
                _onDamageHero?.Invoke(dmg, null, StatusEffectType.None, 0f, null);
            }

            return false;
        }

        private void StartSkillCast(PlanetaryMonsterInstance inst, int slotIndex, Vector3 heroPos)
        {
            var skill = inst.Species.GetSkill(slotIndex);
            if (skill == null) return;

            float castDur = Mathf.Max(0.65f, skill.CastTimeSec);
            inst.CastingSkillIndex = slotIndex;
            inst.CastElapsed = 0f;
            inst.CastDuration = castDur;
            inst.SkillCooldowns[slotIndex] = Mathf.Max(4.0f, skill.CooldownSec);
            if (inst.Root != null)
                MysticAudioRuntimeService.PlayMonster(inst.Species.SpeciesId, MysticMonsterAction.Skill, inst.Root.position, skill.IsUltimate ? 1.0f : 0.88f);

            Color pri = ParseHexColor(skill.PrimaryHex, inst.PrimaryColor);
            Color sec = ParseHexColor(skill.SecondaryHex, inst.SecondaryColor);

            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion
                || skill.AnimState == PlanetaryMonsterAnimState.Defend)
            {
                inst.AnimDriver?.TriggerDefend(castDur);
                float wardBoost = inst.MaxWard * Mathf.Max(0.20f, skill.GrantsWardPct);
                inst.Ward = Mathf.Min(inst.MaxWard, inst.Ward + wardBoost);
                inst.DefendTimer = Mathf.Max(inst.DefendTimer, DefendStanceDurationSec);
                CleanupWardDome(inst);
                inst.ActiveWardDomeGo = PlanetaryMonsterVfxFactory.SpawnWardDome(
                    inst.Root,
                    Mathf.Max(1.8f, inst.Species.HitRadiusMeters * 1.25f),
                    sec,
                    DefendStanceDurationSec);
            }
            else if (skill.AnimState == PlanetaryMonsterAnimState.CastMagic)
            {
                inst.AnimDriver?.TriggerCastMagic(castDur);
            }
            else
            {
                inst.AnimDriver?.TriggerSkill(castDur);
            }

            Vector3 ringPos = IsSelfCenteredDelivery(skill.DeliveryKind)
                ? new Vector3(inst.Root.position.x, inst.Agent.FloorY + 0.08f, inst.Root.position.z)
                : new Vector3(heroPos.x, inst.Agent.FloorY + 0.08f, heroPos.z);

            float ringRadius = ResolveTelegraphRadius(inst.Species, skill);
            inst.TelegraphRingGo = WorldSculptedPrimitiveUtility.CreateTelegraphDisc(
                $"PM_Telegraph_{inst.SpawnId}",
                _rosterRoot,
                ringPos,
                ringRadius,
                new Color(pri.r, pri.g, pri.b, 0.44f));
        }

        private void ResolveCompletedSkill(PlanetaryMonsterInstance inst, PlanetaryMonsterSkillDef skill, Vector3 heroPos)
        {
            Vector3 ringPos = inst.TelegraphRingGo != null ? inst.TelegraphRingGo.transform.position : inst.Root.position;
            CancelActiveCast(inst);
            if (skill == null) return;

            Color pri = ParseHexColor(skill.PrimaryHex, inst.PrimaryColor);
            Color sec = ParseHexColor(skill.SecondaryHex, inst.SecondaryColor);
            Vector3 origin = inst.Root.position + Vector3.up * Mathf.Max(0.9f, inst.Species.ScaleMeters * 0.48f);
            Vector3 targetPos = IsSelfCenteredDelivery(skill.DeliveryKind) ? heroPos : new Vector3(ringPos.x, heroPos.y, ringPos.z);

            PlanetaryMonsterVfxFactory.SpawnSkillPayload(
                _rosterRoot,
                skill.DeliveryKind,
                origin,
                targetPos + Vector3.up * 0.9f,
                skill.RangeMeters,
                pri,
                sec,
                skill.IsUltimate ? 1.65f : 1.15f);

            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.WardBastion || skill.DamageMultiplier <= 0.01f)
                return;

            float hitRadius = ResolveTelegraphRadius(inst.Species, skill);
            float distCheck = IsSelfCenteredDelivery(skill.DeliveryKind)
                ? HorizontalDistance(heroPos, inst.Root.position)
                : HorizontalDistance(heroPos, ringPos);

            bool inHitZone = distCheck <= (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.ProjectileVolley
                || skill.DeliveryKind == PlanetaryMonsterSkillDelivery.MultiBeam
                ? Mathf.Max(hitRadius, skill.RangeMeters * 0.95f)
                : hitRadius + 1.0f);

            if (!inHitZone) return;

            float rawSkillDmg = (inst.Attack * 0.35f + inst.SkillPower * 0.65f) * skill.DamageMultiplier;
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(rawSkillDmg));
            string label = skill.NamePt != null ? skill.NamePt.ToUpperInvariant() : string.Empty;

            bool harmfulStatus = skill.StatusEffect != StatusEffectType.None
                                 && skill.StatusDurationSec > 0.05f
                                 && !IsBeneficialStatus(skill.StatusEffect);

            _onDamageHero?.Invoke(
                finalDmg,
                label,
                harmfulStatus ? skill.StatusEffect : StatusEffectType.None,
                harmfulStatus ? skill.StatusDurationSec : 0f,
                skill);

            if (harmfulStatus)
                RegisterPlayerDebuff(skill);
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

            // 1. Mitigacao defensiva reativa (-40%)
            bool defended = inst.DefendTimer > 0f;
            float dmg = defended ? rawDamage * DefendMitigationMult : rawDamage;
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
            if (inst.Hp > 0f && inst.ReactiveDefendCooldown <= 0f && inst.CastingSkillIndex < 0 && (heavyCrit || sustained))
            {
                inst.ReactiveDefendCooldown = DefendStanceCooldownSec;
                inst.SustainedFocusTimer = 0f;
                inst.DefendTimer = DefendStanceDurationSec;
                if (inst.Ward < inst.MaxWard * 0.6f)
                    inst.Ward = Mathf.Min(inst.MaxWard, inst.Ward + inst.MaxWard * 0.25f);
                inst.AnimDriver?.TriggerDefend(DefendStanceDurationSec);
                CleanupWardDome(inst);
                if (inst.Root != null)
                {
                    inst.ActiveWardDomeGo = PlanetaryMonsterVfxFactory.SpawnWardDome(
                        inst.Root,
                        Mathf.Max(1.8f, inst.Species.HitRadiusMeters * 1.25f),
                        new Color(0.32f, 0.92f, 1.0f),
                        DefendStanceDurationSec);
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
            CleanupWardDome(inst);
            inst.DefendTimer = 0f;
            inst.Statuses.Clear();

            inst.AnimDriver?.TriggerDeath();
            if (inst.Root != null)
                MysticAudioRuntimeService.PlayMonster(inst.Species.SpeciesId, MysticMonsterAction.Death, inst.Root.position, 0.95f);
            if (inst.Root != null)
            {
                PlanetaryMonsterVfxFactory.SpawnDeathDissolveBurst(
                    _rosterRoot,
                    inst.Root.position + Vector3.up * (inst.Species.ScaleMeters * 0.45f),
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
            inst.TimeSinceDamaged = 999f;
            inst.Statuses.Clear();
            CancelActiveCast(inst);
            CleanupWardDome(inst);
            for (int s = 0; s < 3; s++)
                inst.SkillCooldowns[s] = 1.5f + s * 2.0f;

            bool isGrounded = inst.Species.LocomotionMode == PlanetaryMonsterLocomotionMode.Grounded;
            float spawnY = isGrounded ? outFloorY : outY;
            inst.HomePos = new Vector3(outX, spawnY, outZ);
            inst.Agent.X = outX;
            inst.Agent.Y = spawnY;
            inst.Agent.Z = outZ;
            inst.Agent.FloorY = outFloorY;
            inst.Agent.Vx = 0f;
            inst.Agent.Vz = 0f;
            inst.Agent.AnchorX = outX;
            inst.Agent.AnchorZ = outZ;
            inst.Agent.WanderTargetX = outX;
            inst.Agent.WanderTargetZ = outZ;
            inst.Agent.Alive = true;
            inst.Agent.Casting = false;
            inst.Agent.Defending = false;

            if (inst.Root != null)
            {
                inst.Root.position = inst.HomePos;
                inst.Root.gameObject.SetActive(true);
            }

            inst.AnimDriver?.ResetAfterRespawn();
            PlanetaryMonsterVfxFactory.SpawnEmergenceRing(
                _rosterRoot,
                new Vector3(outX, outFloorY + 0.08f, outZ),
                Mathf.Max(1.8f, inst.Species.HitRadiusMeters * 1.55f),
                inst.PrimaryColor);
        }

        private void ResetSingleInstanceState(PlanetaryMonsterInstance inst)
        {
            if (inst == null) return;
            CancelActiveCast(inst);
            CleanupWardDome(inst);
            inst.Hp = inst.MaxHp;
            inst.Ward = inst.MaxWard;
            inst.DefendTimer = 0f;
            inst.ReactiveDefendCooldown = 0f;
            inst.SustainedFocusTimer = 0f;
            inst.AggroHoldTimer = 0f;
            inst.InCombat = false;
            inst.Statuses.Clear();
            for (int s = 0; s < 3; s++)
                inst.SkillCooldowns[s] = 1.5f + s * 1.8f;
            if (inst.Root != null)
                inst.Root.position = inst.HomePos;
            inst.AnimDriver?.ResetAfterRespawn();
        }

        private void CancelActiveCast(PlanetaryMonsterInstance inst)
        {
            inst.CastingSkillIndex = -1;
            inst.CastElapsed = 0f;
            inst.CastDuration = 0f;
            if (inst.TelegraphRingGo != null)
            {
                Destroy(inst.TelegraphRingGo);
                inst.TelegraphRingGo = null;
            }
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
            for (int i = inst.Statuses.Count - 1; i >= 0; i--)
            {
                var st = inst.Statuses[i];
                if (st == null) { inst.Statuses.RemoveAt(i); continue; }
                st.RemainingSeconds -= dt;
                if (st.RemainingSeconds <= 0f)
                    inst.Statuses.RemoveAt(i);
            }
        }

        private void RegisterPlayerDebuff(PlanetaryMonsterSkillDef skill)
        {
            if (skill == null || skill.StatusEffect == StatusEffectType.None || skill.StatusDurationSec <= 0f)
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

        private PlanetaryMonsterInstance ResolveAutoDisplayedTarget(Vector3 heroPos, IWorldCombatTarget activeSelectedTarget)
        {
            if (activeSelectedTarget != null && activeSelectedTarget.Alive)
            {
                for (int i = 0; i < _instances.Count; i++)
                {
                    if (ReferenceEquals(_instances[i], activeSelectedTarget))
                        return _instances[i];
                }
            }

            PlanetaryMonsterInstance nearestEngaged = null;
            float bestDistSq = TargetCardAutoShowRangeMeters * TargetCardAutoShowRangeMeters;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.Root == null || !inst.InCombat) continue;
                Vector3 p = inst.Root.position;
                float dx = p.x - heroPos.x;
                float dz = p.z - heroPos.z;
                float dSq = dx * dx + dz * dz;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    nearestEngaged = inst;
                }
            }
            return nearestEngaged;
        }

        private void UpdateUiOverlay(float dt, Vector3 heroPos, bool isPortuguese, IWorldCombatTarget activeSelectedTarget)
        {
            if (_uiOverlay == null) return;

            var cardTarget = ResolveAutoDisplayedTarget(heroPos, activeSelectedTarget);
            PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData targetData = default;
            if (cardTarget != null && cardTarget.Root != null)
            {
                var sk0 = cardTarget.Species.GetSkill(0);
                var sk1 = cardTarget.Species.GetSkill(1);
                var sk2 = cardTarget.Species.GetSkill(2);

                float cd0 = sk0 != null && sk0.CooldownSec > 0.01f ? Mathf.Clamp01(cardTarget.SkillCooldowns[0] / sk0.CooldownSec) : 0f;
                float cd1 = sk1 != null && sk1.CooldownSec > 0.01f ? Mathf.Clamp01(cardTarget.SkillCooldowns[1] / sk1.CooldownSec) : 0f;
                float cd2 = sk2 != null && sk2.CooldownSec > 0.01f ? Mathf.Clamp01(cardTarget.SkillCooldowns[2] / sk2.CooldownSec) : 0f;

                targetData = new PlanetaryMonsterSkillUxOverlay.PlanetaryTargetCardData
                {
                    Visible = true,
                    Species = cardTarget.Species,
                    Level = cardTarget.Level,
                    DistanceMeters = HorizontalDistance(heroPos, cardTarget.Root.position),
                    Hp = cardTarget.Hp,
                    MaxHp = cardTarget.MaxHp,
                    Ward = cardTarget.Ward,
                    MaxWard = cardTarget.MaxWard,
                    IsDefendingStance = cardTarget.DefendTimer > 0f,
                    ActiveCastSlotIndex = cardTarget.CastingSkillIndex,
                    ActiveCastProgress01 = cardTarget.CastingSkillIndex >= 0 && cardTarget.CastDuration > 0.01f
                        ? Mathf.Clamp01(cardTarget.CastElapsed / cardTarget.CastDuration)
                        : 0f,
                    Skill0Cooldown01 = cd0,
                    Skill1Cooldown01 = cd1,
                    Skill2Cooldown01 = cd2,
                    Skill0Ready = cardTarget.SkillCooldowns[0] <= 0.01f,
                    Skill1Ready = cardTarget.SkillCooldowns[1] <= 0.01f,
                    Skill2Ready = cardTarget.SkillCooldowns[2] <= 0.01f
                };
            }

            PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData telegraphData = default;
            for (int i = 0; i < _instances.Count; i++)
            {
                var inst = _instances[i];
                if (inst == null || !inst.Alive || inst.CastingSkillIndex < 0 || inst.Root == null) continue;
                var activeSkill = inst.Species.GetSkill(inst.CastingSkillIndex);
                if (activeSkill == null) continue;
                telegraphData = new PlanetaryMonsterSkillUxOverlay.PlanetaryTelegraphData
                {
                    Active = true,
                    Species = inst.Species,
                    Skill = activeSkill,
                    CastProgress01 = inst.CastDuration > 0.01f ? Mathf.Clamp01(inst.CastElapsed / inst.CastDuration) : 0f,
                    DistanceMeters = HorizontalDistance(heroPos, inst.Root.position)
                };
                break;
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

        private static float ResolveTelegraphRadius(PlanetaryMonsterSpeciesDef species, PlanetaryMonsterSkillDef skill)
        {
            float baseR = species.ThreatTier == PlanetaryMonsterThreatTier.Apex ? 7.8f
                : (species.ThreatTier == PlanetaryMonsterThreatTier.Elite ? 6.0f : 4.8f);
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.GroundNova
                || skill.DeliveryKind == PlanetaryMonsterSkillDelivery.VortexPull)
                return Mathf.Max(baseR, Mathf.Min(9.5f, skill.RangeMeters * 0.72f));
            if (skill.DeliveryKind == PlanetaryMonsterSkillDelivery.HazardZone)
                return Mathf.Max(baseR * 0.9f, 5.2f);
            return Mathf.Max(3.6f, baseR * 0.75f);
        }

        private static bool IsSelfCenteredDelivery(PlanetaryMonsterSkillDelivery delivery)
        {
            return delivery == PlanetaryMonsterSkillDelivery.GroundNova
                   || delivery == PlanetaryMonsterSkillDelivery.WardBastion
                   || delivery == PlanetaryMonsterSkillDelivery.ConeBreath
                   || delivery == PlanetaryMonsterSkillDelivery.VortexPull;
        }

        private static bool IsBeneficialStatus(StatusEffectType effect)
        {
            return effect == StatusEffectType.Protect
                   || effect == StatusEffectType.Shell
                   || effect == StatusEffectType.Regen
                   || effect == StatusEffectType.Reflect
                   || effect == StatusEffectType.Berserk;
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
