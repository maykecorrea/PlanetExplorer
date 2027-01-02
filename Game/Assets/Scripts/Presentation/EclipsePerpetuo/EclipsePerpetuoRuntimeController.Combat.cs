using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.EclipsePerpetuo;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.EclipsePerpetuo
{
    public sealed partial class EclipsePerpetuoRuntimeController : IWorldCombatHost
    {
        internal sealed class EclipseEnemyRuntime : IWorldCombatTarget
        {
            public EclipsePerpetuoRuntimeController Owner;
            public EclipsePerpetuoEnemySpawnSpec Spec;
            public Transform Root;
            public Vector3 HomePos;
            public float MaxHp;
            public float Hp;
            public float Attack;
            public float Defense;
            public float AttackCooldown;
            public float SkillCooldown;
            public float TelegraphTimer;
            public float TelegraphDuration;
            public float TelegraphRadius;
            public string ActiveSkillName = "";
            public DamagePopupKind ActiveSkillDamageKind = DamagePopupKind.Dark;
            public GameObject TelegraphRingGo;
            public int BossPhase = 1;
            public bool EnragedByDilemma;
            public bool PolarityShieldActive;
            public float PolarityShieldTimer;
            public bool Alive = true;
            public bool InCombat;
            public float RespawnTimer = -1f;
            public float DeathHideTimer = -1f;
            public CapsuleCollider HitCollider;
            public readonly List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
            public RectTransform OverheadRoot;
            public StyledEnemyOverheadBar OverheadStyled;
            public UniversalMonsterIdleAndCombatAnimator Animator;

            string IWorldCombatTarget.SpawnId => Spec.SpawnId;
            string IWorldCombatTarget.SpeciesId => Spec.SpeciesId;
            string IWorldCombatTarget.DisplayName => Spec.DisplayNamePt;
            int IWorldCombatTarget.Level => Spec.Level;
            bool IWorldCombatTarget.IsMiniBoss => Spec.IsMiniBoss;
            bool IWorldCombatTarget.IsFinalBoss => Spec.IsFinalBoss;
            bool IWorldCombatTarget.IsBoss => Spec.IsMiniBoss || Spec.IsFinalBoss;
            MonsterCombatRank IWorldCombatTarget.Rank => Spec.IsFinalBoss ? MonsterCombatRank.UniqueBoss
                : (Spec.IsMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            bool IWorldCombatTarget.Alive { get => Alive; set => Alive = value; }
            float IWorldCombatTarget.Hp { get => Hp; set => Hp = value; }
            float IWorldCombatTarget.MaxHp => MaxHp;
            float IWorldCombatTarget.Defense => Defense;
            float IWorldCombatTarget.VisualHeightMeters => Spec.VisualHeightMeters;
            int IWorldCombatTarget.BossPhase { get => BossPhase; set => BossPhase = value; }
            Vector3 IWorldCombatTarget.WorldPosition => Root != null ? Root.position : HomePos;
            Vector3 IWorldCombatTarget.HomePosition => HomePos;
            Transform IWorldCombatTarget.Transform => Root;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => Statuses;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
                => Owner?.DealDamageToEnemy(this, rawDamage, isCrit, skillTag, element, attackArc);

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                Hp = MaxHp;
                BossPhase = 1;
                PolarityShieldActive = false;
                PolarityShieldTimer = 0f;
                TelegraphTimer = 0f;
                DeathHideTimer = -1f;
                InCombat = false;
                HideEnemyOverheadBar(this);
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = Spec.IsFinalBoss ? 5.0f : 7.2f;
                Statuses.Clear();
                if (TelegraphRingGo != null)
                {
                    Destroy(TelegraphRingGo);
                    TelegraphRingGo = null;
                }
                if (HitCollider != null) HitCollider.enabled = true;
                if (Root != null)
                {
                    Owner?._enemyDetourSides.Remove(Root);
                    Root.position = HomePos;
                    if (Alive) Root.gameObject.SetActive(true);
                }
                Animator?.ResetAlive();
                if (Alive) Animator?.PlaySpawn();
            }
        }

        private sealed class DriveBossCombatTargetProxy : IWorldCombatTarget
        {
            public EclipsePerpetuoRuntimeController Owner;
            public DriveBossDef Def;
            public string BossId;
            public Vector3 WorldPos;
            public float HitRadius;
            public Transform BossTransform;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            string IWorldCombatTarget.SpawnId => BossId;
            string IWorldCombatTarget.SpeciesId => BossId;
            string IWorldCombatTarget.DisplayName => Def != null ? Def.GetName(Owner != null && Owner.IsEnglish) : BossId;
            int IWorldCombatTarget.Level => Def != null ? Def.Level : 86;
            bool IWorldCombatTarget.IsMiniBoss => false;
            bool IWorldCombatTarget.IsFinalBoss => Def != null && Def.IsPhaseFinalBoss;
            bool IWorldCombatTarget.IsBoss => true;
            MonsterCombatRank IWorldCombatTarget.Rank => MonsterCombatRank.UniqueBoss;
            bool IWorldCombatTarget.Alive
            {
                get => Owner != null && Owner._driveBossDirector != null && Owner._driveBossDirector.IsBossAlive(BossId);
                set { }
            }
            float IWorldCombatTarget.Hp
            {
                get => Def != null ? Def.MaxHp : 1f;
                set { }
            }
            float IWorldCombatTarget.MaxHp => Def != null ? Def.MaxHp : 1f;
            float IWorldCombatTarget.Defense => Def != null ? Def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 4.6f;
            int IWorldCombatTarget.BossPhase { get => 1; set { } }
            Vector3 IWorldCombatTarget.WorldPosition => BossTransform != null ? BossTransform.position : WorldPos;
            Vector3 IWorldCombatTarget.HomePosition => WorldPos;
            Transform IWorldCombatTarget.Transform => BossTransform;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => _statuses;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (Owner == null || Owner._driveBossDirector == null || !Owner._driveBossDirector.IsBossAlive(BossId))
                    return;
                int finalDmg = Mathf.Max(1, rawDamage);
                Vector3 pos = BossTransform != null ? BossTransform.position : WorldPos;
                float visualH = Def != null ? Def.ScaleMeters : 4.6f;
                Vector3 popPos = pos + Vector3.up * (visualH + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
                Owner._driveBossDirector.RegisterExternalDamage(BossId, finalDmg);
            }

            public void ClearStatuses()
            {
                _statuses.Clear();
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                _statuses.Clear();
            }
        }

        private sealed class DriveMonsterCombatTargetProxy : IWorldCombatTarget
        {
            public EclipsePerpetuoRuntimeController Owner;
            public DriveMonsterDef Def;
            public string MonsterId;
            public Vector3 WorldPos;
            public float HitRadius;
            public Transform MonsterTransform;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            string IWorldCombatTarget.SpawnId => MonsterId;
            string IWorldCombatTarget.SpeciesId => MonsterId;
            string IWorldCombatTarget.DisplayName => Def != null ? Def.GetName(Owner != null && Owner.IsEnglish) : MonsterId;
            int IWorldCombatTarget.Level =>
                Owner != null && Owner._driveMonsterDirector != null && Owner._driveMonsterDirector.TryGetMonsterLevel(MonsterId, out int dLv)
                    ? dLv
                    : (Def != null ? Def.Level : 85);
            bool IWorldCombatTarget.IsMiniBoss => false;
            bool IWorldCombatTarget.IsFinalBoss => false;
            bool IWorldCombatTarget.IsBoss => false;
            MonsterCombatRank IWorldCombatTarget.Rank => MonsterCombatRank.Soldier;
            bool IWorldCombatTarget.Alive
            {
                get => Owner != null && Owner._driveMonsterDirector != null && Owner._driveMonsterDirector.IsMonsterAlive(MonsterId);
                set { }
            }
            float IWorldCombatTarget.Hp
            {
                get => Def != null ? Def.MaxHp : 1f;
                set { }
            }
            float IWorldCombatTarget.MaxHp => Def != null ? Def.MaxHp : 1f;
            float IWorldCombatTarget.Defense => Def != null ? Def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 2.3f;
            int IWorldCombatTarget.BossPhase { get => 1; set { } }
            Vector3 IWorldCombatTarget.WorldPosition => MonsterTransform != null ? MonsterTransform.position : WorldPos;
            Vector3 IWorldCombatTarget.HomePosition => WorldPos;
            Transform IWorldCombatTarget.Transform => MonsterTransform;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => _statuses;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (Owner == null || Owner._driveMonsterDirector == null || !Owner._driveMonsterDirector.IsMonsterAlive(MonsterId))
                    return;
                int finalDmg = Mathf.Max(1, rawDamage);
                Vector3 pos = MonsterTransform != null ? MonsterTransform.position : WorldPos;
                float visualH = Def != null ? Def.ScaleMeters : 2.3f;
                Vector3 popPos = pos + Vector3.up * (visualH + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
                Owner._driveMonsterDirector.RegisterExternalDamage(MonsterId, finalDmg);
            }

            public void ClearStatuses()
            {
                _statuses.Clear();
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                _statuses.Clear();
            }
        }

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private readonly List<EclipseEnemyRuntime> _enemies = new List<EclipseEnemyRuntime>();
        private EclipseEnemyRuntime _selectedEnemy;
        private DriveBossRuntimeDirector _driveBossDirector;
        private string _selectedDriveBossId;
        private readonly Dictionary<string, DriveBossCombatTargetProxy> _driveBossProxies =
            new Dictionary<string, DriveBossCombatTargetProxy>(StringComparer.OrdinalIgnoreCase);
        private DriveMonsterFieldDirector _driveMonsterDirector;
        private string _selectedDriveMonsterId;
        private readonly Dictionary<string, DriveMonsterCombatTargetProxy> _driveMonsterProxies =
            new Dictionary<string, DriveMonsterCombatTargetProxy>(StringComparer.OrdinalIgnoreCase);
        private UnifiedWorldCombatService _combatService;
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private int _legacyAutoDetourSide = 1;
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private readonly Transform[] _enemyMoveIgnoreScratch = new Transform[4];
        private readonly Transform[] _enemySeparationIgnoreScratch = new Transform[5];
        private readonly List<Transform> _staleDetourKeyScratch = new List<Transform>();
        private Func<float, float, bool> _enemyIsWalkableFn;
        private static readonly Func<float, float, float> EnemySampleFloorFn = SampleEclipseEnemyFloorY;
        private Vector3 _activeEnemyFromPos;
        private Vector3 _activeEnemyHomePos;
        private bool _activeEnemyIsDilemmaWave;
        private float _activeEnemyMaxLeashSq;
        private float _activeEnemyCurHomeSq;
        private const float EnemyMaxStepUpMeters = 0.75f;
        private Transform _overheadBarsParent;
        private readonly System.Random _combatRng = new System.Random(8089);

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 8089));

        GameSession IWorldCombatHost.Session => _session;
        CombatUnitState IWorldCombatHost.HeroUnit => _heroUnit;
        Transform IWorldCombatHost.HeroTransform => _heroActor;
        HeroAnimationController IWorldCombatHost.HeroAnimator => _heroActor != null ? _heroActor.GetComponentInChildren<HeroAnimationController>(true) : null;
        MonoBehaviour IWorldCombatHost.CoroutineHost => this;
        Scene IWorldCombatHost.ActiveScene => gameObject.scene;
        PlayerCastBarHud IWorldCombatHost.CastBarHud => _unifiedCompactHud != null ? _unifiedCompactHud.CastBarHud : null;
        bool IWorldCombatHost.IsEnglish => IsEnglish;
        bool IWorldCombatHost.IsDeathRewinding => _isRewindingDeath;

        float IWorldCombatHost.SampleGroundY(Vector3 worldPos, out bool walkable)
            => EclipsePerpetuoWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

        void IWorldCombatHost.ShowCombatToast(string message, float durationSeconds)
            => ShowToast(message, durationSeconds);

        void IWorldCombatHost.RefreshCombatHud()
        {
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        public bool HasAliveDilemmaWaveEnemies()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec != null && e.Spec.IsDilemmaWave)
                    return true;
            }
            return false;
        }

        public void ResetAliveBossesAndTelegraphs()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                e.TelegraphTimer = 0f;
                e.ActiveSkillName = "";
                if (e.TelegraphRingGo != null)
                {
                    if (_combatService != null) _combatService.DestroyTelegraphRing(e.TelegraphRingGo);
                    else Destroy(e.TelegraphRingGo);
                    e.TelegraphRingGo = null;
                }
                if (e.Alive && (e.Spec.IsMiniBoss || e.Spec.IsFinalBoss))
                {
                    e.Hp = e.MaxHp;
                    e.BossPhase = 1;
                    e.PolarityShieldActive = false;
                    e.PolarityShieldTimer = 0f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = e.Spec.IsFinalBoss ? 5.0f : 7.2f;
                    e.DeathHideTimer = -1f;
                    e.Statuses.Clear();
                    if (e.HitCollider != null) e.HitCollider.enabled = true;
                    if (e.Root != null)
                    {
                        _enemyDetourSides.Remove(e.Root);
                        e.Root.position = e.HomePos;
                        e.Root.gameObject.SetActive(true);
                    }
                    e.Animator?.ResetAlive();
                    e.Animator?.PlaySpawn();
                }
            }
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearAllDriveProxyStatuses();
            _heroUnit?.Statuses?.Clear();
        }

        private void ClearAllDriveProxyStatuses()
        {
            foreach (var kv in _driveBossProxies)
                kv.Value?.ClearStatuses();
            foreach (var kv in _driveMonsterProxies)
                kv.Value?.ClearStatuses();
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            target = null;
            if (_heroActor == null)
                return false;

            Vector3 heroPos = _heroActor.position;
            bool hasExplicitAlive = false;

            if (!string.IsNullOrEmpty(_selectedDriveBossId)
                && TryResolveDriveBossProxyById(_selectedDriveBossId, out var explicitDb))
            {
                hasExplicitAlive = true;
                float explicitSurf = ComputeSurfaceDistanceXZ(heroPos, explicitDb.WorldPos, explicitDb.HitRadius);
                if (explicitSurf <= maxRange && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, explicitDb.WorldPos.y))
                {
                    target = explicitDb;
                    return true;
                }
            }

            if (!string.IsNullOrEmpty(_selectedDriveMonsterId)
                && TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var explicitDm))
            {
                hasExplicitAlive = true;
                float explicitSurf = ComputeSurfaceDistanceXZ(heroPos, explicitDm.WorldPos, explicitDm.HitRadius);
                if (explicitSurf <= maxRange && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, explicitDm.WorldPos.y))
                {
                    target = explicitDm;
                    return true;
                }
            }

            if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null)
            {
                hasExplicitAlive = true;
                if (Vector3.Distance(heroPos, _selectedPlanetaryEnemy.Transform.position) <= maxRange)
                {
                    _selectedEnemy = null;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                    target = _selectedPlanetaryEnemy;
                    return true;
                }
            }

            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
            {
                hasExplicitAlive = true;
                if (Vector3.Distance(heroPos, _selectedEnemy.Root.position) <= maxRange)
                {
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                    target = _selectedEnemy;
                    return true;
                }
            }

            IWorldCombatTarget resolved = null;
            float resolvedSurfDist = float.MaxValue;
            int resolvedKind = 0;

            EclipseEnemyRuntime nearLegacy = FindNearestAliveEnemy(heroPos, maxRange);
            if (nearLegacy != null)
            {
                resolved = nearLegacy;
                resolvedSurfDist = ComputeSurfaceDistanceXZ(heroPos, nearLegacy.Root.position, ComputeTargetBodyRadius(nearLegacy));
                resolvedKind = 1;
            }

            if (_planetaryDirector != null)
            {
                var nearPlanetary = _planetaryDirector.FindNearestAlive(heroPos, maxRange);
                if (nearPlanetary != null)
                {
                    Vector3 pPos = nearPlanetary.Transform != null ? nearPlanetary.Transform.position : nearPlanetary.WorldPosition;
                    float pSurf = ComputeSurfaceDistanceXZ(heroPos, pPos, ComputeTargetBodyRadius(nearPlanetary));
                    if (resolved == null || pSurf < resolvedSurfDist)
                    {
                        resolved = nearPlanetary;
                        resolvedSurfDist = pSurf;
                        resolvedKind = 2;
                    }
                }
            }

            if (TryResolveNearestDriveBossTarget(heroPos, maxRange, out var dbProxy, out float dbSurfDist))
            {
                if (resolved == null || dbSurfDist < resolvedSurfDist)
                {
                    resolved = dbProxy;
                    resolvedSurfDist = dbSurfDist;
                    resolvedKind = 3;
                }
            }

            if (TryResolveNearestDriveMonsterTarget(heroPos, maxRange, out var dmProxy, out float dmSurfDist))
            {
                if (resolved == null || dmSurfDist < resolvedSurfDist)
                {
                    resolved = dmProxy;
                    resolvedSurfDist = dmSurfDist;
                    resolvedKind = 4;
                }
            }

            if (resolved != null && !hasExplicitAlive)
            {
                _selectedEnemy = resolvedKind == 1 ? (EclipseEnemyRuntime)resolved : null;
                _selectedPlanetaryEnemy = resolvedKind == 2 ? resolved : null;
                _selectedDriveBossId = resolvedKind == 3 ? ((DriveBossCombatTargetProxy)resolved).BossId : null;
                _selectedDriveMonsterId = resolvedKind == 4 ? ((DriveMonsterCombatTargetProxy)resolved).MonsterId : null;
            }

            target = resolved;
            return resolved != null;
        }

        void IWorldCombatHost.CollectAliveCombatTargets(List<IWorldCombatTarget> output)
        {
            if (output == null) return;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Root != null) output.Add(e);
            }
            _planetaryDirector?.CollectAliveTargets(output);
            CollectAliveDriveBossTargets(output);
            CollectAliveDriveMonsterTargets(output);
        }

        private void SpawnAllEclipseEnemies()
        {
            var specs = EclipsePerpetuoWorldData.GetEnemySpawns();
            var host = new GameObject("EclipsePerpetuo_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new EclipsePerpetuoAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            EnsureDriveBossDirector();
            EnsureDriveMonsterDirector();
        }

        private void SpawnSingleEnemy(EclipsePerpetuoEnemySpawnSpec spec, Transform parent, EclipsePerpetuoAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsFinalBoss && _progress != null && _progress.VanguardBossDefeated) return;

            float fy = EclipsePerpetuoWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
            var root = new GameObject($"Enemy_{spec.SpawnId}");
            root.transform.SetParent(parent, false);
            root.transform.position = new Vector3(spec.PosX, fy, spec.PosZ);

            string usedModelPath = null;
            GameObject prefab = !string.IsNullOrEmpty(spec.DropInModelPath) ? Resources.Load<GameObject>(spec.DropInModelPath) : null;
            if (prefab != null) usedModelPath = spec.DropInModelPath;
            if (prefab == null && !string.IsNullOrEmpty(spec.FallbackModelPath))
            {
                prefab = Resources.Load<GameObject>(spec.FallbackModelPath);
                if (prefab != null) usedModelPath = spec.FallbackModelPath;
            }
            UniversalMonsterIdleAndCombatAnimator enemyAnim = null;

            if (prefab != null)
            {
                var inst = Instantiate(prefab, root.transform);
                inst.name = spec.SpawnId + "_Visual";
                foreach (var col in inst.GetComponentsInChildren<Collider>(true)) Destroy(col);
                var dummySpec = new EclipsePerpetuoAssetSlotSpec
                {
                    SlotId = spec.SpawnId,
                    ExpectedSizeX = spec.VisualHeightMeters * 1.2f,
                    ExpectedSizeY = spec.VisualHeightMeters,
                    ExpectedSizeZ = spec.VisualHeightMeters * 1.2f,
                    AutoFitHeight = true
                };
                loader.SanitizeAndFixMaterials(inst, dummySpec);
                NormalizeEnemyVisualHeight(inst, spec.VisualHeightMeters);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(inst, usedModelPath, spec.VisualHeightMeters);
            }
            else
            {
                var mat = loader.GetOrCreateEclipseMaterial("EnemyEclipse", new Color(0.26f, 0.16f, 0.42f), 0.5f, 0.7f, new Color(0.95f, 0.72f, 0.28f));
                var fallbackGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    spec.SpawnId + "_SculptFallback",
                    root.transform,
                    new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f),
                    new Vector3(spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f),
                    mat, addCollider: false);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(fallbackGo, null, spec.VisualHeightMeters);
            }

            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f);
            cap.radius = Mathf.Max(0.75f, spec.VisualHeightMeters * 0.36f);
            cap.height = Mathf.Max(1.6f, spec.VisualHeightMeters);

            MonsterCombatRank rank = spec.IsFinalBoss ? MonsterCombatRank.UniqueBoss
                : (spec.IsMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            var curveSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(spec.Level, rank);
            float hpMult = spec.IsFinalBoss && _progress != null ? _progress.BossHpMultiplier : 1f;
            float baseHp = curveSnap.MaxHp * hpMult;

            var enemy = new EclipseEnemyRuntime
            {
                Owner = this,
                Spec = spec,
                Root = root.transform,
                HomePos = root.transform.position,
                MaxHp = baseHp,
                Hp = baseHp,
                Attack = curveSnap.Atk,
                Defense = curveSnap.Def,
                EnragedByDilemma = spec.IsFinalBoss && _progress != null && _progress.DilemmaChoice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse,
                AttackCooldown = 1.4f,
                SkillCooldown = spec.IsFinalBoss ? 5.0f : 7.2f,
                HitCollider = cap,
                Animator = enemyAnim
            };
            _enemies.Add(enemy);
        }

        private void ApplyBossDilemmaEnrageIfAlive()
        {
            if (_progress == null) return;
            float mult = _progress.BossHpMultiplier;
            if (mult <= 1.01f) return;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || !e.Spec.IsFinalBoss || e.EnragedByDilemma) continue;
                e.EnragedByDilemma = true;
                e.MaxHp *= mult;
                e.Hp = e.MaxHp;
                e.Attack *= 1.22f;
            }
        }

        private void SpawnDilemmaWaveForChoice(EclipsePerpetuoDilemmaChoice choice)
        {
            if (_world?.WorldRoot == null) return;
            var host = _world.WorldRoot.transform.Find("EclipsePerpetuo_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new EclipsePerpetuoAssetSlotLoader();

            // Atalho 1.0x = 3 inimigos | Terceira Via 1.6x = 5 guardioes elite | Compaixao 3.0x = 10 inimigos da horda brutal!
            int count = choice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse ? 10
                : (choice == EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra ? 5 : 3);
            bool isEliteWave = choice == EclipsePerpetuoDilemmaChoice.ThirdWayStablePenumbra;
            bool isBrutal = choice == EclipsePerpetuoDilemmaChoice.CompassionFullEclipse;

            Vector3 center = _heroActor != null ? _heroActor.position : new Vector3(EclipsePerpetuoWorldData.IrmaOrlaNpcX, 3.4f, EclipsePerpetuoWorldData.IrmaOrlaNpcZ);
            const float orlaDeckCenterX = -225f;
            const float orlaDeckCenterZ = 250f;
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                float radius = isBrutal ? 12f + (i % 2) * 4f : 11f;
                float px = Mathf.Clamp(center.x + Mathf.Cos(angle) * radius, -310f, -140f);
                float pz = Mathf.Clamp(center.z + Mathf.Sin(angle) * radius, 182f, 318f);
                EclipsePerpetuoWorldData.SampleWalkableFloorY(px, pz, out bool spawnWalkable);
                if (!spawnWalkable)
                {
                    px = Mathf.Lerp(px, orlaDeckCenterX, 0.55f);
                    pz = Mathf.Lerp(pz, orlaDeckCenterZ, 0.55f);
                    EclipsePerpetuoWorldData.SampleWalkableFloorY(px, pz, out spawnWalkable);
                    if (!spawnWalkable)
                    {
                        px = orlaDeckCenterX + Mathf.Cos(angle) * 8f;
                        pz = orlaDeckCenterZ + Mathf.Sin(angle) * 8f;
                    }
                }
                bool isInq = (i % 2) == 1;

                var sp = new EclipsePerpetuoEnemySpawnSpec
                {
                    SpawnId = $"eclipse_dilemma_{i + 1:00}",
                    SpeciesId = isInq ? EclipsePerpetuoWorldData.UmbralInquisitorSpeciesId : EclipsePerpetuoWorldData.HollowKnightSpeciesId,
                    DisplayNamePt = isEliteWave ? "Guardiao Elite da Penumbra"
                        : (isBrutal ? "Vanguarda da Horda do Eclipse" : "Sentinela da Polaridade"),
                    DisplayNameEn = isEliteWave ? "Elite Penumbra Guardian"
                        : (isBrutal ? "Eclipse Horde Vanguard" : "Polarity Sentinel"),
                    Zone = EclipsePerpetuoZoneId.Zone08b_AlaSolar,
                    Level = isEliteWave ? (i == 0 ? 87 : 86) : (isBrutal ? 86 : 85),
                    IsMiniBoss = isEliteWave && i == 0,
                    IsDilemmaWave = true,
                    IsHordeReinforcement = isBrutal || isEliteWave,
                    PosX = px,
                    PosZ = pz,
                    PatrolRadius = 10f,
                    DropInModelPath = isInq
                        ? "Models/EclipsePerpetuo/Monsters/monster_shadow_inquisitor"
                        : "Models/EclipsePerpetuo/Monsters/monster_eclipse_hollow_knight",
                    FallbackModelPath = isInq
                        ? "Models/Monsters/monster_shadow_inquisitor"
                        : "Models/Monsters/monster_eclipse_hollow_knight",
                    VisualHeightMeters = isEliteWave ? 2.65f : 2.25f
                };
                SpawnSingleEnemy(sp, host, loader);
            }

            if (isBrutal)
                ApplyBossDilemmaEnrageIfAlive();
        }

        private void HandleWorldLeftClick(Vector2 screenPos)
        {
            if (MainCamera == null) return;
            Ray ray = MainCamera.ScreenPointToRay(screenPos);
            if (EnsureCombatService().TryHandleJackpotClick(ray))
                return;
            if (Physics.Raycast(ray, out var hit, 220f))
            {
                if (TryHandlePlanetaryMonsterClick(hit.transform))
                {
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                    return;
                }
                var clicked = FindEnemyByTransform(hit.transform);
                if (clicked != null && clicked.Alive)
                {
                    _selectedEnemy = clicked;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clicked.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clicked.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return;
                }
                if (TryFindDriveBossIdByTransform(hit.transform, out string clickedBossId))
                {
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = clickedBossId;
                    _selectedDriveMonsterId = null;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clickedBossId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clickedBossId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return;
                }
                if (TryFindDriveMonsterIdByTransform(hit.transform, out string clickedMonsterId))
                {
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = clickedMonsterId;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clickedMonsterId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clickedMonsterId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return;
                }

                float y = EclipsePerpetuoWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok)
                {
                    _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z);
                    _hasMoveTarget = true;
                    EnsureCombatService().CancelJackpotChase();
                }
            }
        }

        private IWorldCombatTarget ResolveSelectedCombatTargetForJackpot()
        {
            if (_selectedEnemy != null && _selectedEnemy.Alive)
                return _selectedEnemy;
            if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                return _selectedPlanetaryEnemy;
            if (!string.IsNullOrEmpty(_selectedDriveBossId) && TryResolveDriveBossProxyById(_selectedDriveBossId, out var dbProxy))
                return dbProxy;
            if (!string.IsNullOrEmpty(_selectedDriveMonsterId) && TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var dmProxy))
                return dmProxy;
            return null;
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            _heroStatusesTickedThisUpdate = dt > 0f && _heroUnit != null && _session?.PlayerSquad != null && _session.PlayerSquad.Contains(_heroUnit);
            float basicAttackRange = ResolveHeroBasicAttackRange();

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive) && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster())
                {
                    if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var near, out var pNear))
                    {
                        _selectedEnemy = near;
                        _selectedPlanetaryEnemy = pNear;
                        _selectedDriveBossId = null;
                        _selectedDriveMonsterId = null;
                    }
                    else if (_heroActor != null && TryResolveNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDb, out _))
                    {
                        _selectedDriveBossId = nearDb.BossId;
                        _selectedEnemy = null;
                        _selectedPlanetaryEnemy = null;
                        _selectedDriveMonsterId = null;
                    }
                    else if (_heroActor != null && TryResolveNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDm, out _))
                    {
                        _selectedDriveMonsterId = nearDm.MonsterId;
                        _selectedEnemy = null;
                        _selectedPlanetaryEnemy = null;
                        _selectedDriveBossId = null;
                    }
                }
            }

            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, ResolveSelectedCombatTargetForJackpot(), basicAttackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                if (!TryTickDriveBossAutoAttack(svc, dt, basicAttackRange) && !TryTickDriveMonsterAutoAttack(svc, dt, basicAttackRange) && !TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange))
                {
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (_selectedEnemy == null || !_selectedEnemy.Alive)
                    {
                        if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var cand, out var pCand))
                        {
                            _selectedEnemy = cand;
                            _selectedPlanetaryEnemy = pCand;
                            _selectedDriveBossId = null;
                            _selectedDriveMonsterId = null;
                        }
                    }
                    if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                    {
                        TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange);
                    }
                    else if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                    {
                        Vector3 heroPos = _heroActor.position;
                        Vector3 targetPos = _selectedEnemy.Root.position;
                        Vector3 toE = targetPos - heroPos;
                        toE.y = 0f;
                        float surfDist = ComputeSurfaceDistanceXZ(heroPos, targetPos, ComputeTargetBodyRadius(_selectedEnemy));
                        if (surfDist > basicAttackRange)
                        {
                            if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                                _selectedEnemy = null;
                            else
                            {
                                Vector3 moveGoal = ResolveAutoMoveGoalWithDetour(
                                    heroPos,
                                    targetPos,
                                    _selectedEnemy.Root,
                                    surfDist,
                                    ref _legacyAutoDetourSide);
                                svc.SetPlanetAutoMoveGoal(moveGoal, ref _moveTargetPos, ref _hasMoveTarget);
                            }
                        }
                        else
                        {
                            svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                            if (toE.sqrMagnitude > 0.01f)
                                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toE.normalized, Vector3.up), 14f * dt);
                            if (svc.BasicAttackCooldown <= 0f)
                                svc.ExecuteBasicAttack(_selectedEnemy);
                        }
                    }
                    else if (_heroActor != null)
                    {
                        if (!TryAcquireAndTickDriveBossFallbackAutoAttack(svc, dt, basicAttackRange))
                            TryAcquireAndTickDriveMonsterFallbackAutoAttack(svc, dt, basicAttackRange);
                    }
                }
            }
            else if (manualAutoPaused)
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = null;
            }

            TickAllEnemiesAi(dt);
            UpdateTargetHeaderAndOverheadBars();
        }

        private void TickAllEnemiesAi(float dt)
        {
            if (BossBuffWarningModalOverlay.IsAnyOpen)
            {
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var paused = _enemies[i];
                    if (paused != null && paused.Alive)
                        paused.Animator?.SetMoving(false, 0f);
                }
                return;
            }

            Transform heroRoot = _heroActor;
            if (heroRoot == null) return;
            Vector3 heroPos = heroRoot.position;

            if (_enemyIsWalkableFn == null)
                _enemyIsWalkableFn = EvaluateActiveEnemyWalkableXZ;
            if (_enemyDetourSides.Count > _enemies.Count)
                PruneStaleEnemyDetourSides();

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.Root == null) continue;

                if (!e.Alive)
                {
                    if (e.DeathHideTimer > 0f)
                    {
                        e.DeathHideTimer -= dt;
                        if (e.DeathHideTimer <= 0f)
                        {
                            e.DeathHideTimer = -1f;
                            e.Root.gameObject.SetActive(false);
                        }
                    }
                    if (!e.Spec.IsDilemmaWave && e.RespawnTimer > 0f)
                    {
                        e.RespawnTimer -= dt;
                        if (e.RespawnTimer <= 0f)
                        {
                            e.Alive = true;
                            e.InCombat = false;
                            e.DeathHideTimer = -1f;
                            HideEnemyOverheadBar(e);
                            e.Hp = e.MaxHp;
                            e.Statuses.Clear();
                            _enemyDetourSides.Remove(e.Root);
                            e.Root.position = e.HomePos;
                            if (e.HitCollider != null) e.HitCollider.enabled = true;
                            e.Root.gameObject.SetActive(true);
                            e.Animator?.ResetAlive();
                            e.Animator?.PlaySpawn();
                        }
                    }
                    continue;
                }

                for (int s = e.Statuses.Count - 1; s >= 0; s--)
                {
                    e.Statuses[s].RemainingSeconds -= dt;
                    if (e.Statuses[s].RemainingSeconds <= 0f) e.Statuses.RemoveAt(s);
                }

                if (e.PolarityShieldActive)
                {
                    e.PolarityShieldTimer -= dt;
                    if (e.PolarityShieldTimer <= 0f) e.PolarityShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
                Vector3 toHero = heroPos - ePos;
                toHero.y = 0f;
                float distToHero = toHero.magnitude;
                float aggroRadius = GetEnemyAggroRadius(e);

                if (!BossBuffWarningModalOverlay.IsAnyOpen
                    && !_isRewindingDeath
                    && !CutsceneVideoOverlayController.AnyPlaying
                    && e.Spec != null
                    && distToHero <= aggroRadius + 8f
                    && BossBuffWarningRules.ShouldAutoTriggerForTarget(
                        e.Spec.IsFinalBoss,
                        e.Spec.IsMiniBoss,
                        e.Spec.IsDilemmaWave || e.Spec.IsHordeReinforcement)
                    && BossBuffWarningModalOverlay.TryShowForBoss(
                        _session,
                        e.Spec.SpawnId,
                        fallbackDisplayName: IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt,
                        fallbackLevel: e.Spec.Level,
                        isFinalBoss: e.Spec.IsFinalBoss,
                        isBossDefeated: false))
                {
                    e.Animator?.SetMoving(false, 0f);
                    return;
                }

                if (e.Spec.IsFinalBoss && distToHero <= 36f)
                {
                    float hpFrac = e.Hp / Mathf.Max(1f, e.MaxHp);
                    if (e.BossPhase == 1 && hpFrac <= 0.65f)
                    {
                        e.BossPhase = 2;
                        e.PolarityShieldActive = true;
                        e.PolarityShieldTimer = 10f;
                        ShowToast(IsEnglish
                            ? "BICEPHALOUS VANGUARD: Phase 2 — Solar-Umbral Aegis!"
                            : "VANGUARDA BICEFALA: Fase 2 — Egide Solar e Abissal!", 4.2f);
                    }
                    else if (e.BossPhase == 2 && hpFrac <= 0.32f)
                    {
                        e.BossPhase = 3;
                        ShowToast(IsEnglish
                            ? "BICEPHALOUS VANGUARD: Phase 3 — Total Eclipse Judgment!"
                            : "VANGUARDA BICEFALA: Fase 3 — Julgamento do Eclipse Total!", 4.2f);
                    }
                }

                if (e.TelegraphTimer > 0f)
                {
                    e.InCombat = true;
                    e.Animator?.SetCombatAlert(true);
                    e.Animator?.SetMoving(false, 0f);
                    e.TelegraphTimer -= dt;
                    if (e.TelegraphTimer <= 0f)
                    {
                        EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
                        e.TelegraphRingGo = null;
                        float aoeR = e.TelegraphRadius > 0.5f ? e.TelegraphRadius : (e.Spec.IsFinalBoss ? 8.2f : 5.2f);
                        if (distToHero <= aoeR)
                        {
                            float mult = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 2.1f : 1.82f) : 1.48f;
                            ApplyDamageToHero(Mathf.RoundToInt(e.Attack * mult), e.ActiveSkillName, e.ActiveSkillDamageKind);
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (distToHero <= aggroRadius)
                {
                    e.InCombat = true;
                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    Vector3 faceDir = toHero.sqrMagnitude > 0.01f ? toHero.normalized : Vector3.zero;
                    float turnRate = 8f;
                    float desiredRange = e.Spec.IsFinalBoss ? 9.0f : 3.4f;
                    if (distToHero > desiredRange)
                    {
                        float spd = e.Spec.IsFinalBoss ? 4.5f : (e.Spec.IsDilemmaWave ? 5.2f : 4.8f);
                        Vector3 desiredDir = distToHero > 0.0001f ? toHero / distToHero : Vector3.zero;
                        if (!_enemyDetourSides.TryGetValue(e.Root, out int preferredDetourSide) || preferredDetourSide == 0)
                            preferredDetourSide = (i & 1) == 0 ? 1 : -1;

                        GetEnemyBodyDimensions(e, out float bodyRadius, out float bodyHeight);
                        _activeEnemyFromPos = ePos;
                        _activeEnemyHomePos = e.HomePos;
                        _activeEnemyIsDilemmaWave = e.Spec.IsDilemmaWave;
                        float maxLeash = aggroRadius + 16f;
                        _activeEnemyMaxLeashSq = maxLeash * maxLeash;
                        _activeEnemyCurHomeSq = (ePos - e.HomePos).sqrMagnitude;

                        _enemyMoveIgnoreScratch[0] = e.Root;
                        _enemyMoveIgnoreScratch[1] = heroRoot;
                        _enemyMoveIgnoreScratch[2] = _seleneFollowActor;
                        _enemyMoveIgnoreScratch[3] = _noxianFollowActor;

                        if (desiredDir.sqrMagnitude > 0.0001f
                            && CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                ePos,
                                desiredDir,
                                spd * dt,
                                bodyRadius,
                                bodyHeight,
                                EnemyMaxStepUpMeters,
                                ref preferredDetourSide,
                                _enemyIsWalkableFn,
                                EnemySampleFloorFn,
                                out Vector3 outFeet,
                                out Vector3 outDirXZ,
                                _enemyMoveIgnoreScratch)
                            && IsFiniteVec3(outFeet))
                        {
                            float stepDx = outFeet.x - ePos.x;
                            float stepDz = outFeet.z - ePos.z;
                            e.Root.position = outFeet;
                            if (stepDx * stepDx + stepDz * stepDz > 1e-6f)
                            {
                                moved = true;
                                moveSpd = spd;
                            }

                            Vector3 detourFace = new Vector3(outDirXZ.x, 0f, outDirXZ.z);
                            if (detourFace.sqrMagnitude > 0.0001f)
                            {
                                faceDir = detourFace.normalized;
                                turnRate = 10f;
                            }
                        }

                        _enemyDetourSides[e.Root] = preferredDetourSide;
                    }
                    else
                    {
                        e.AttackCooldown -= dt;
                        e.SkillCooldown -= dt;
                        if (e.SkillCooldown <= 0f)
                        {
                            e.SkillCooldown = e.Spec.IsFinalBoss ? 6.4f : 9.0f;
                            e.ActiveSkillName = e.Spec.IsFinalBoss ? "ONDAS DE LUZ E SOMBRA" : "LAMINA DO CREPUSCULO";
                            e.ActiveSkillDamageKind = e.BossPhase == 2 ? DamagePopupKind.Fire : DamagePopupKind.Dark;
                            e.TelegraphDuration = e.Spec.IsFinalBoss ? 1.2f : 0.95f;
                            e.TelegraphRadius = e.Spec.IsFinalBoss ? 8.0f : 5.0f;
                            e.TelegraphTimer = e.TelegraphDuration;
                            e.Animator?.PlaySkill(e.BossPhase >= 2);
                            Color rc = e.BossPhase == 2 ? new Color(1.00f, 0.78f, 0.24f, 0.46f) : new Color(0.62f, 0.28f, 1.00f, 0.46f);
                            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(e.Root.position, e.TelegraphRadius, rc);
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.50f : 1.85f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null, DamagePopupKind.Dark);
                        }
                    }

                    if (faceDir.sqrMagnitude > 0.0001f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(faceDir, Vector3.up), turnRate * dt);
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.InCombat = false;
                    _enemyDetourSides.Remove(e.Root);
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }

            ApplyEnemyToEnemySeparation(dt, heroRoot);
        }

        private static float GetEnemyAggroRadius(EclipseEnemyRuntime e)
        {
            if (e == null || e.Spec == null) return 16f;
            return e.Spec.IsFinalBoss ? 36f : (e.Spec.IsDilemmaWave ? 30f : (e.Spec.IsMiniBoss ? 24f : 16f));
        }

        private static void GetEnemyBodyDimensions(EclipseEnemyRuntime e, out float bodyRadius, out float bodyHeight)
        {
            float visualH = e != null && e.Spec != null && e.Spec.VisualHeightMeters > 0.5f ? e.Spec.VisualHeightMeters : 2.2f;
            bodyRadius = Mathf.Clamp(ComputeTargetBodyRadius(e), 0.45f, 1.35f);
            bodyHeight = Mathf.Clamp(visualH, CharacterCollisionSweep.DefaultHeight, 2.6f);
        }

        private static float GetEnemySeparationRadius(EclipseEnemyRuntime e)
        {
            if (e != null && e.HitCollider != null)
                return Mathf.Clamp(e.HitCollider.radius, 0.45f, 1.65f);
            return Mathf.Clamp(ComputeTargetBodyRadius(e), 0.45f, 1.35f);
        }

        private static float SampleEclipseEnemyFloorY(float x, float z)
            => EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out _);

        private bool EvaluateActiveEnemyWalkableXZ(float x, float z)
        {
            if (float.IsNaN(x) || float.IsNaN(z) || float.IsInfinity(x) || float.IsInfinity(z))
                return false;
            float ny = EclipsePerpetuoWorldData.SampleWalkableFloorY(x, z, out bool ok);
            if (!ok || float.IsNaN(ny) || float.IsInfinity(ny))
                return false;
            if (Mathf.Abs(ny - _activeEnemyFromPos.y) > 2.8f)
                return false;
            if (IsEclipseObsidianGateBlocked(_activeEnemyFromPos, x, z))
                return false;
            if (!_activeEnemyIsDilemmaWave)
            {
                float dx = x - _activeEnemyHomePos.x;
                float dy = ny - _activeEnemyHomePos.y;
                float dz = z - _activeEnemyHomePos.z;
                float candHomeSq = dx * dx + dy * dy + dz * dz;
                if (candHomeSq > _activeEnemyMaxLeashSq && candHomeSq >= _activeEnemyCurHomeSq)
                    return false;
            }
            return true;
        }

        private static bool IsFiniteVec3(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
               && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private void PruneStaleEnemyDetourSides()
        {
            _staleDetourKeyScratch.Clear();
            foreach (var kv in _enemyDetourSides)
            {
                if (kv.Key == null)
                    _staleDetourKeyScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleDetourKeyScratch.Count; i++)
                _enemyDetourSides.Remove(_staleDetourKeyScratch[i]);
            _staleDetourKeyScratch.Clear();
        }

        private void ApplyEnemyToEnemySeparation(float dt, Transform heroRoot)
        {
            if (dt <= 0f || _enemies.Count < 2) return;

            float maxStep = Mathf.Min(0.25f, 4.5f * dt);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var a = _enemies[i];
                if (a == null || !a.Alive || a.Root == null || a.Spec == null || !a.Root.gameObject.activeInHierarchy)
                    continue;
                float ra = GetEnemySeparationRadius(a);

                for (int j = i + 1; j < _enemies.Count; j++)
                {
                    var b = _enemies[j];
                    if (b == null || !b.Alive || b.Root == null || b.Spec == null || !b.Root.gameObject.activeInHierarchy)
                        continue;

                    Vector3 pa = a.Root.position;
                    Vector3 pb = b.Root.position;
                    if (Mathf.Abs(pa.y - pb.y) > 2.0f) continue;

                    float rb = GetEnemySeparationRadius(b);
                    float minDist = ra + rb;
                    float dx = pb.x - pa.x;
                    float dz = pb.z - pa.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq >= minDist * minDist) continue;

                    float nx;
                    float nz;
                    float overlap;
                    if (distSq > 1e-6f)
                    {
                        float dist = Mathf.Sqrt(distSq);
                        nx = dx / dist;
                        nz = dz / dist;
                        overlap = minDist - dist;
                    }
                    else
                    {
                        float ang = ((i * 7 + j * 13) & 15) * (Mathf.PI * 2f / 16f);
                        nx = Mathf.Cos(ang);
                        nz = Mathf.Sin(ang);
                        overlap = minDist;
                    }

                    bool aCanMove = a.TelegraphTimer <= 0f;
                    bool bCanMove = b.TelegraphTimer <= 0f;
                    if (!aCanMove && !bCanMove) continue;

                    float aWeight;
                    float bWeight;
                    if (!aCanMove) { aWeight = 0f; bWeight = 1f; }
                    else if (!bCanMove) { aWeight = 1f; bWeight = 0f; }
                    else if (a.Spec.IsFinalBoss && !b.Spec.IsFinalBoss) { aWeight = 0.15f; bWeight = 0.85f; }
                    else if (b.Spec.IsFinalBoss && !a.Spec.IsFinalBoss) { aWeight = 0.85f; bWeight = 0.15f; }
                    else if (a.Spec.IsMiniBoss && !b.Spec.IsMiniBoss) { aWeight = 0.25f; bWeight = 0.75f; }
                    else if (b.Spec.IsMiniBoss && !a.Spec.IsMiniBoss) { aWeight = 0.75f; bWeight = 0.25f; }
                    else { aWeight = 0.5f; bWeight = 0.5f; }

                    float pushTotal = Mathf.Min(overlap, maxStep);
                    if (aWeight > 0f)
                        TryApplyEnemySeparationStep(a, b, -nx * (pushTotal * aWeight), -nz * (pushTotal * aWeight), heroRoot);
                    if (bWeight > 0f)
                        TryApplyEnemySeparationStep(b, a, nx * (pushTotal * bWeight), nz * (pushTotal * bWeight), heroRoot);
                }
            }
        }

        private bool TryApplyEnemySeparationStep(
            EclipseEnemyRuntime mover,
            EclipseEnemyRuntime other,
            float dx,
            float dz,
            Transform heroRoot)
        {
            if (mover == null || mover.Root == null) return false;
            if (Mathf.Abs(dx) <= 1e-5f && Mathf.Abs(dz) <= 1e-5f) return false;

            Vector3 cur = mover.Root.position;
            float candX = cur.x + dx;
            float candZ = cur.z + dz;
            float cy = EclipsePerpetuoWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || float.IsNaN(cy) || float.IsInfinity(cy) || Mathf.Abs(cy - cur.y) > EnemyMaxStepUpMeters)
                return false;
            if (IsEclipseObsidianGateBlocked(cur, candX, candZ))
                return false;

            Vector3 cand = new Vector3(candX, cy, candZ);
            if (!mover.Spec.IsDilemmaWave)
            {
                float maxLeash = GetEnemyAggroRadius(mover) + 16f;
                float maxLeashSq = maxLeash * maxLeash;
                float candHomeSq = (cand - mover.HomePos).sqrMagnitude;
                float curHomeSq = (cur - mover.HomePos).sqrMagnitude;
                if (candHomeSq > maxLeashSq && candHomeSq >= curHomeSq)
                    return false;
            }

            GetEnemyBodyDimensions(mover, out float bodyRadius, out float bodyHeight);
            _enemySeparationIgnoreScratch[0] = mover.Root;
            _enemySeparationIgnoreScratch[1] = heroRoot;
            _enemySeparationIgnoreScratch[2] = _seleneFollowActor;
            _enemySeparationIgnoreScratch[3] = _noxianFollowActor;
            _enemySeparationIgnoreScratch[4] = other != null ? other.Root : null;

            if (CharacterCollisionSweep.IsBlockedAt(cand, cy, bodyRadius, bodyHeight, EnemyMaxStepUpMeters, _enemySeparationIgnoreScratch))
                return false;

            mover.Root.position = cand;
            return true;
        }

        private void DealDamageToEnemy(EclipseEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.PolarityShieldActive ? rawDmg * 0.52f : rawDmg;
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(dmg));
            e.Hp = Mathf.Max(0f, e.Hp - finalDmg);

            RelativeArc? resolvedArc = attackArc;
            if (!resolvedArc.HasValue && e.Root != null && _heroActor != null)
                resolvedArc = TacticalTerrainRules.ComputeArc(_heroActor.position.x, _heroActor.position.z, e.Root.position.x, e.Root.position.z, e.Root.eulerAngles.y);

            Vector3 popPos = (e.Root != null ? e.Root.position : _heroActor.position) + Vector3.up * (e.Spec.VisualHeightMeters + 0.35f);
            FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: resolvedArc);
            if (!string.IsNullOrEmpty(skillTag))
                FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);

            if (e.Hp <= 0f) OnEnemyDefeated(e);
            else e.Animator?.PlayHit();
        }

        private void OnEnemyDefeated(EclipseEnemyRuntime e)
        {
            e.Alive = false;
            e.InCombat = false;
            e.TelegraphTimer = 0f;
            e.ActiveSkillName = "";
            EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
            e.TelegraphRingGo = null;
            HideEnemyOverheadBar(e);

            Vector3 deathPos = e.Root != null ? e.Root.position : _heroActor.position;
            if (e.HitCollider != null) e.HitCollider.enabled = false;
            e.Animator?.PlayDeath();
            if (e.Root != null)
            {
                _enemyDetourSides.Remove(e.Root);
                e.DeathHideTimer = DeathAnimHideDelaySeconds;
            }

            float respawn = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);
            e.RespawnTimer = e.Spec.IsDilemmaWave ? -1f : respawn;

            if (e.Spec.IsDilemmaWave && !HasAliveDilemmaWaveEnemies())
            {
                ShowToast(IsEnglish
                    ? "✦ Dilemma horde cleared! The Obsidian Gate and extraction route are unlocked."
                    : "✦ Horda do dilema derrotada! Portao de Obsidiana e extracao liberados.", 4.6f);
            }
            else if (e.Spec.IsMiniBoss)
            {
                ShowToast(IsEnglish
                    ? "✦ Lesser Shadow Sovereign defeated!"
                    : "✦ Soberano Menor das Sombras derrotado!", 4.2f);
            }
            else if (e.Spec.IsFinalBoss)
            {
                _progress.VanguardBossDefeated = true;
                if (_session?.Inventory != null && _session.Inventory.GetCount(EclipsePerpetuoIds.BossUniqueItemId) <= 0)
                {
                    if (!_session.Inventory.TryAddItemWithReason(EclipsePerpetuoIds.BossUniqueItemId, 1, out _))
                    {
                        WorldLootDropManager.EnsureForScene(gameObject.scene)?.SpawnMonsterLootDrops(
                            deathPos, 0,
                            new[] { new RolledDropResult { ItemId = EclipsePerpetuoIds.BossUniqueItemId, Quantity = 1, RarityTier = EquipmentRarityTier.BossUnique } },
                            (p, unused) => EclipsePerpetuoWorldData.SampleWalkableFloorY(p.x, p.z, out _),
                            p => { EclipsePerpetuoWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; });
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "Inventario cheio! Reliquia do Eclipse caiu no chao — colete com [F]!",
                            "Inventory full! Eclipse unique relic dropped on the ground — press [F]!"), 5.5f);
                    }
                }
                if (_world?.PolarityCrystalAltarRoot != null)
                    _world.PolarityCrystalAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(IsEnglish
                    ? "✦ BICEPHALOUS VANGUARD DEFEATED! Fuse Fragments 7A & 7B — Polarity Crystal (7/7) [F]!"
                    : "✦ VANGUARDA BICEFALA DERROTADA! Funda os Fragmentos 7A & 7B — Cristal da Polaridade (7/7) [F]!", 5.6f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                if (AutoAttackToggleState.Enabled && _heroActor != null && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster()
                    && TryAcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.AggroRadiusMeters, out var nextLegacy, out var nextPlanetary))
                {
                    _selectedEnemy = nextLegacy;
                    _selectedPlanetaryEnemy = nextPlanetary;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                }
            }

            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private void ApplyDamageToHero(int rawDmg, string label, DamagePopupKind popupKind = DamagePopupKind.IncomingEnemyDamage)
        {
            if (InvulnerabilityGuard.IsInvulnerable) return;
            if (_heroUnit == null || _isRewindingDeath) return;
            _combatService?.NotifyHeroDamaged();
            int mit = Mathf.Max(1, rawDmg - Mathf.RoundToInt(_heroUnit.EffectiveDef * 0.25f));
            _heroUnit.CurrentHp = Mathf.Max(0, _heroUnit.CurrentHp - mit);
            if (mit > 0)
                _session?.NotifyHeroDamagedAndRollMountKnockOff(mit, Mathf.Max(1, _heroUnit.MaxHp), allowKnockOff: _heroUnit.CurrentHp > 0);
            FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, mit, DamagePopupKind.IncomingEnemyDamage);
            if (!string.IsNullOrEmpty(label))
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, label);

            bool hasPlanetaryTarget = _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive;
            if (AutoAttackToggleState.Enabled && _heroActor != null && !hasPlanetaryTarget && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster() && (_selectedEnemy == null || !_selectedEnemy.Alive))
            {
                if (TryAcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.LeashMeters, out var near, out var pNear))
                {
                    _selectedEnemy = near;
                    _selectedPlanetaryEnemy = pNear;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                }
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerEclipseDeathRewind();
        }

        private void TriggerEclipseDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = null;
            _selectedDriveMonsterId = null;
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearAllDriveProxyStatuses();
            _heroUnit?.Statuses?.Clear();
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();

            long xpLost = 0L;
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out _);
            string lore = xpLost > 0L
                ? $"Derrotado no Santuario do Eclipse — {xpLost:N0} XP perdido. Retornando ao Checkpoint..."
                : "Derrotado no Santuario do Eclipse — Retornando ao ultimo Checkpoint...";

            TimeLoopRewindOverlay.Play(lore, midRestore: () =>
            {
                _isRewindingDeath = false;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = null;
                _heroUnit?.Statuses?.Clear();
                ResetAliveBossesAndTelegraphs();
                if (_session?.PlayerSquad != null)
                {
                    for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    {
                        var u = _session.PlayerSquad[i];
                        if (u == null) continue;
                        u.CurrentHp = u.MaxHp;
                        u.CurrentMp = u.MaxMp;
                        u.Statuses?.Clear();
                    }
                }
                float rx = EclipsePerpetuoWorldData.DefaultSpawnX;
                float rz = EclipsePerpetuoWorldData.DefaultSpawnZ;
                if (_progress.ActivatedCheckpoints.Contains(EclipsePerpetuoIds.Checkpoint03ObsidianGate))
                { rx = EclipsePerpetuoWorldData.Checkpoint03X; rz = EclipsePerpetuoWorldData.Checkpoint03Z; }
                else if (_progress.ActivatedCheckpoints.Contains(EclipsePerpetuoIds.Checkpoint02PenumbraAltar))
                { rx = EclipsePerpetuoWorldData.Checkpoint02X; rz = EclipsePerpetuoWorldData.Checkpoint02Z; }
                else if (_progress.ActivatedCheckpoints.Contains(EclipsePerpetuoWorldData.Checkpoint05NightGroveId))
                { rx = EclipsePerpetuoWorldData.Checkpoint05X; rz = EclipsePerpetuoWorldData.Checkpoint05Z; }
                else if (_progress.ActivatedCheckpoints.Contains(EclipsePerpetuoWorldData.Checkpoint04PenumbraRidgeId))
                { rx = EclipsePerpetuoWorldData.Checkpoint04X; rz = EclipsePerpetuoWorldData.Checkpoint04Z; }
                _floorY = EclipsePerpetuoWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                _hasMoveTarget = false;
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(EclipseEnemyRuntime e)
        {
            if (e == null) return;
            if (e.OverheadRoot != null && e.OverheadRoot.gameObject.activeSelf)
                e.OverheadRoot.gameObject.SetActive(false);
            e.OverheadStyled?.ClearBinding();
        }

        private void HideLegacyTargetAndOverheadUi()
        {
            _targetHeader?.Hide();
            WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            if (_overheadBarsParent != null && _overheadBarsParent.gameObject.activeSelf)
                _overheadBarsParent.gameObject.SetActive(false);
            for (int i = 0; i < _enemies.Count; i++)
                HideEnemyOverheadBar(_enemies[i]);
        }

        private void UpdateTargetHeaderAndOverheadBars()
        {
            bool heroUnavailableOrMenuOpen = _heroActor == null
                || _isRewindingDeath
                || (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                || IsUiBlockingMovement
                || MenuOpenState.BigMapOpen
                || MenuOpenState.IsAnyFullMenuOpen
                || BossBuffWarningModalOverlay.IsAnyOpen;
            if (heroUnavailableOrMenuOpen)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            bool planetaryOwnsHeader = _planetaryDirector != null
                && _planetaryDirector.ShouldSuppressLegacyTargetHeader(_selectedPlanetaryEnemy, _heroActor.position);

            if (_targetHeader != null)
            {
                bool hasValidSelected = _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy;
                var shown = planetaryOwnsHeader ? null : (hasValidSelected ? _selectedEnemy : FindNearestActiveCombatEnemy(_heroActor.position, 14f));
                if (shown == null || !shown.Alive || shown.Root == null || !shown.Root.gameObject.activeInHierarchy || shown.Spec == null)
                {
                    _targetHeader.Hide();
                }
                else
                {
                    float dist = Vector3.Distance(_heroActor.position, shown.Root.position);
                    string name = IsEnglish ? shown.Spec.DisplayNameEn : shown.Spec.DisplayNamePt;
                    bool showCast = shown.TelegraphTimer > 0.01f && !string.IsNullOrEmpty(shown.ActiveSkillName);
                    float heroPct = _heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f;
                    _targetHeader.RefreshForWorldTarget(
                        shown.Spec.SpeciesId, name, shown.Spec.Level,
                        Mathf.CeilToInt(shown.Hp), Mathf.CeilToInt(shown.MaxHp), dist,
                        shown.Spec.IsMiniBoss || shown.Spec.IsFinalBoss,
                        _heroUnit != null ? _heroUnit.Name : "Portador",
                        _heroUnit != null ? _heroUnit.Level : 83,
                        heroPct, shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null, showCast ? (Color?)new Color(1.00f, 0.80f, 0.30f) : null, IsEnglish);
                }
            }

            if (!planetaryOwnsHeader && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy && _selectedEnemy.Spec != null)
            {
                float sDist = Vector3.Distance(_heroActor.position, _selectedEnemy.Root.position);
                string sName = IsEnglish ? _selectedEnemy.Spec.DisplayNameEn : _selectedEnemy.Spec.DisplayNamePt;
                WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                    _selectedEnemy.Root, sName, _selectedEnemy.Spec.Level,
                    Mathf.Clamp01(_selectedEnemy.Hp / Mathf.Max(1f, _selectedEnemy.MaxHp)),
                    _selectedEnemy.Spec.VisualHeightMeters, sDist,
                    _selectedEnemy.Spec.IsMiniBoss || _selectedEnemy.Spec.IsFinalBoss);
            }
            else
            {
                WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            }

            if (planetaryOwnsHeader)
            {
                if (_overheadBarsParent != null && _overheadBarsParent.gameObject.activeSelf)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                    HideEnemyOverheadBar(_enemies[i]);
                return;
            }

            if (_hudCanvas == null || MainCamera == null)
            {
                if (_overheadBarsParent != null && _overheadBarsParent.gameObject.activeSelf)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                    HideEnemyOverheadBar(_enemies[i]);
                return;
            }
            if (_overheadBarsParent == null)
            {
                var g = new GameObject("EclipsePerpetuo_OverheadEnemyBars", typeof(RectTransform));
                g.transform.SetParent(_hudCanvas.transform, false);
                g.transform.SetAsFirstSibling();
                var rt = g.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                _overheadBarsParent = g.transform;
            }

            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<EclipseEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                bool isVisibleInHierarchy = e.Root != null && e.Root.gameObject.activeInHierarchy;
                if (!e.Alive || e.Spec == null || !isVisibleInHierarchy)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isTargeted = ReferenceEquals(e, _selectedEnemy);
                bool isSelected = isTargeted && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                bool isInCombat = e.InCombat || e.TelegraphTimer > 0f;
                float showBarTimer = e.Hp < e.MaxHp ? 1f : 0f;
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = !isSelected && EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    isAlive: e.Alive,
                    isVisibleInHierarchy: isVisibleInHierarchy,
                    heroUnavailableOrMenuOpen: heroUnavailableOrMenuOpen,
                    isInCombat: isInCombat,
                    showBarTimer: showBarTimer,
                    isHovered: false,
                    isTargeted: isTargeted,
                    distanceMeters: dist,
                    maxCombatDistance: 26f,
                    maxTargetedDistance: EnemyCombatBarRules.DefaultTargetedOverheadMaxDistanceMeters);
                if (!showBar)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                Vector3 sp = MainCamera.WorldToScreenPoint(e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f));
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(
                    sp.x, sp.y, sp.z, Screen.width, Screen.height,
                    marginPx: 0f,
                    minDepth: EnemyCombatBarRules.DefaultOverheadMinDepth,
                    maxDepth: EnemyCombatBarRules.DefaultOverheadMaxDepth))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool hasDamagedOrCombat = isInCombat || e.Hp < e.MaxHp;
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                barEnemies.Add(e);
                layoutList.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f),
                    ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, hasDamagedOrCombat, dist),
                    ShowNameplate = EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat, false, isTargeted),
                    Visible = true
                });
            }

            if (layoutList.Count > 0)
            {
                Rect safeRect = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(Screen.width, Screen.height);
                bool hasObs = WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect obsRect);
                EnemyOverheadBarStyleAndLayout.ResolveLayout(layoutList, safeRect, hasObs, obsRect);
                bool anyVisible = false;
                for (int i = 0; i < barEnemies.Count; i++)
                {
                    var e = barEnemies[i];
                    var item = layoutList[i];
                    if (!item.Visible)
                    {
                        HideEnemyOverheadBar(e);
                        continue;
                    }
                    anyVisible = true;
                    if (!_overheadBarsParent.gameObject.activeSelf)
                        _overheadBarsParent.gameObject.SetActive(true);
                    if (e.OverheadRoot == null)
                    {
                        var rank0 = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                        var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank0);
                        e.OverheadStyled = styled;
                        e.OverheadRoot = styled.RootRt;
                    }
                    e.OverheadRoot.gameObject.SetActive(true);
                    e.OverheadRoot.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                    var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                    string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                    bool itemInCombat = e.InCombat || e.TelegraphTimer > 0f || e.Hp < e.MaxHp;
                    e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, itemInCombat, false, item.ShowNameplate);
                }
                if (!anyVisible && _overheadBarsParent.gameObject.activeSelf)
                    _overheadBarsParent.gameObject.SetActive(false);
            }
            else if (_overheadBarsParent.gameObject.activeSelf)
            {
                _overheadBarsParent.gameObject.SetActive(false);
            }
        }

        private EclipseEnemyRuntime FindEnemyByTransform(Transform hit)
        {
            if (hit == null) return null;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e.Root != null && (hit == e.Root || hit.IsChildOf(e.Root))) return e;
            }
            return null;
        }

        private float ResolveHeroBasicAttackRange()
        {
            var profile = _heroUnit != null ? WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, null) : null;
            float raw = (profile != null && profile.IsRanged) ? profile.ReachMeters : 3.5f;
            return Mathf.Clamp(raw, 3.5f, 7.5f);
        }

        private static float ComputeTargetBodyRadius(IWorldCombatTarget target)
            => Mathf.Max(0.45f, target != null ? target.VisualHeightMeters * 0.25f : 0.6f);

        private static float ComputeSurfaceDistanceXZ(Vector3 from, Vector3 to, float bodyRadius)
            => AutoCombatRules.SurfaceDistance(new Vector2(from.x, from.z), new Vector2(to.x, to.z), bodyRadius);

        private Vector3 ResolveAutoMoveGoalWithDetour(
            Vector3 heroPos,
            Vector3 targetPos,
            Transform targetTransform,
            float surfDist,
            ref int preferredSide)
        {
            float probeLen = Mathf.Min(2.8f, Mathf.Max(0.8f, surfDist - 0.2f));
            Vector3 straightDelta = targetPos - heroPos;
            straightDelta.y = 0f;
            float flatDist = straightDelta.magnitude;
            bool straightBlocked = flatDist > 0.1f && (
                IsEclipseObsidianGateBlocked(heroPos, targetPos.x, targetPos.z)
                || !CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, targetPos, _heroActor, targetTransform)
                || !CombatLineOfSightAndDetour.HasClearBodyStep(
                    heroPos,
                    heroPos + (straightDelta / flatDist) * probeLen,
                    _heroActor,
                    bodyRadius: 0.32f,
                    probeHeight: 0.85f));
            if (!straightBlocked)
                return targetPos;

            Vector3 detourDir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                heroPos,
                targetPos,
                lookaheadMeters: 2.8f,
                ref preferredSide,
                isPointBlocked: pt =>
                {
                    if (IsEclipseObsidianGateBlocked(heroPos, pt.x, pt.z)) return true;
                    EclipsePerpetuoWorldData.SampleWalkableFloorY(pt.x, pt.z, out bool ok);
                    return !ok;
                },
                ignoreRootA: _heroActor,
                ignoreRootB: targetTransform);
            if (detourDir.sqrMagnitude > 0.001f)
            {
                Vector3 goal = heroPos + detourDir * 2.8f;
                goal.y = EclipsePerpetuoWorldData.SampleWalkableFloorY(goal.x, goal.z, out _);
                return goal;
            }
            return targetPos;
        }

        private EclipseEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            EclipseEnemyRuntime best = null;
            float bestSurf = float.MaxValue;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var cand = _enemies[i];
                if (cand == null || !cand.Alive || cand.Root == null || !cand.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 ep = cand.Root.position;
                float surf = ComputeSurfaceDistanceXZ(pos, ep, ComputeTargetBodyRadius(cand));
                if (surf > maxDist) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, cand.Root)) continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(cand, maxDist)) continue;
                if (surf < bestSurf)
                {
                    bestSurf = surf;
                    best = cand;
                }
            }
            return best;
        }

        private bool TryAcquireBestAutoAttackTarget(
            UnifiedWorldCombatService svc,
            float maxDist,
            out EclipseEnemyRuntime legacyTarget,
            out IWorldCombatTarget planetaryTarget)
        {
            legacyTarget = null;
            planetaryTarget = null;
            if (_heroActor == null) return false;

            Vector3 heroPos = _heroActor.position;
            var cand = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            IWorldCombatTarget pCand = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    t => svc.IsPlanetTargetValidForAutoAttack(t, maxDist))
                : null;

            float dLegacy = (cand != null && cand.Root != null)
                ? ComputeSurfaceDistanceXZ(heroPos, cand.Root.position, ComputeTargetBodyRadius(cand))
                : float.MaxValue;
            float dPlanetary = (pCand != null && pCand.Transform != null)
                ? ComputeSurfaceDistanceXZ(heroPos, pCand.Transform.position, ComputeTargetBodyRadius(pCand))
                : float.MaxValue;

            if (cand != null && dLegacy <= dPlanetary)
            {
                legacyTarget = cand;
                return true;
            }
            if (pCand != null)
            {
                planetaryTarget = pCand;
                return true;
            }
            return false;
        }

        private EclipseEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            EclipseEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, e.Root.position.y)) continue;
                float d = Vector3.Distance(pos, e.Root.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private EclipseEnemyRuntime FindNearestActiveCombatEnemy(Vector3 pos, float maxDist)
        {
            EclipseEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Spec == null || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                if (!e.InCombat && e.TelegraphTimer <= 0f && e.Hp >= e.MaxHp) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, e.Root.position.y)) continue;
                float d = Vector3.Distance(pos, e.Root.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private void EnsureDriveBossDirector()
        {
            if (_driveBossDirector != null) return;
            // West Solar Colonnades (Y=2.00m): 2 bosses at (-291,40) & (-259,40), 34m walkable margin around both, 0/216 unwalkable to 49.5m, 0 hazards, 417.4m from final boss, 558.2m from DM (280,-20).
            Vector3 anchorRaw = new Vector3(-275f, 0f, 40f);
            anchorRaw.y = EclipsePerpetuoWorldData.SampleWalkableFloorY(anchorRaw.x, anchorRaw.z, out _);
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.EclipsePerpetuo,
                _world?.WorldRoot != null ? _world.WorldRoot.transform : transform,
                anchorRaw,
                rawPos => new Vector3(rawPos.x, EclipsePerpetuoWorldData.SampleWalkableFloorY(rawPos.x, rawPos.z, out _), rawPos.z),
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                (dmg, label) => ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(dmg)), label, DamagePopupKind.Dark),
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private bool HasAliveSelectedDriveBoss()
        {
            return _driveBossDirector != null
                && !string.IsNullOrEmpty(_selectedDriveBossId)
                && _driveBossDirector.IsBossAlive(_selectedDriveBossId);
        }

        private DriveBossCombatTargetProxy ResolveOrCreateDriveBossProxy(string bossId, Vector3 worldPos, float hitRadius)
        {
            if (!_driveBossProxies.TryGetValue(bossId, out var proxy) || proxy == null)
            {
                proxy = new DriveBossCombatTargetProxy
                {
                    Owner = this,
                    BossId = bossId,
                    Def = DriveBossPackCatalog.FindById(bossId)
                };
                _driveBossProxies[bossId] = proxy;
            }
            proxy.Owner = this;
            proxy.WorldPos = worldPos;
            proxy.HitRadius = hitRadius;
            if (_driveBossDirector == null)
                proxy.BossTransform = null;
            else if (proxy.BossTransform == null || !proxy.BossTransform.gameObject.activeInHierarchy)
                proxy.BossTransform = _driveBossDirector.transform.Find($"DriveBosses_Roster/DB_Boss_{bossId}");
            if (proxy.BossTransform != null)
                proxy.WorldPos = proxy.BossTransform.position;
            return proxy;
        }

        private bool TryResolveDriveBossProxyById(string bossId, out DriveBossCombatTargetProxy proxy)
        {
            proxy = null;
            if (_driveBossDirector == null || string.IsNullOrEmpty(bossId) || !_driveBossDirector.IsBossAlive(bossId))
                return false;
            Transform tf = _driveBossDirector.transform.Find($"DriveBosses_Roster/DB_Boss_{bossId}");
            if (tf == null || !tf.gameObject.activeInHierarchy)
                return false;
            var def = DriveBossPackCatalog.FindById(bossId);
            float scale = def != null && def.ScaleMeters > 0.5f ? def.ScaleMeters : 3.6f;
            float hitRadius = Mathf.Clamp(scale * 0.42f, 0.9f, 4.0f);
            proxy = ResolveOrCreateDriveBossProxy(bossId, tf.position, hitRadius);
            proxy.BossTransform = tf;
            proxy.WorldPos = tf.position;
            return true;
        }

        private bool TryResolveNearestDriveBossTarget(Vector3 heroPos, float maxDist, out DriveBossCombatTargetProxy proxy, out float surfDist)
        {
            proxy = null;
            surfDist = float.MaxValue;
            if (_driveBossDirector == null || maxDist <= 0f) return false;
            if (!_driveBossDirector.TryGetNearestAliveBoss(heroPos, maxDist + 4.5f, out string bossId, out Vector3 worldPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, worldPos.y))
                return false;
            float d = ComputeSurfaceDistanceXZ(heroPos, worldPos, hitRadius);
            if (d > maxDist) return false;
            proxy = ResolveOrCreateDriveBossProxy(bossId, worldPos, hitRadius);
            surfDist = d;
            return true;
        }

        private void CollectAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (_driveBossDirector == null || output == null) return;
            var defs = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.EclipsePerpetuo);
            if (defs == null) return;
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def != null && TryResolveDriveBossProxyById(def.BossId, out var proxy))
                    output.Add(proxy);
            }
        }

        private bool TryFindDriveBossIdByTransform(Transform hit, out string bossId)
        {
            bossId = null;
            if (hit == null || _driveBossDirector == null) return false;
            Transform root = _driveBossDirector.transform;
            if (!hit.IsChildOf(root)) return false;
            Transform cur = hit;
            while (cur != null && cur != root)
            {
                if (cur.gameObject.activeInHierarchy && cur.name.StartsWith("DB_Boss_", StringComparison.Ordinal))
                {
                    string candidate = cur.name.Substring("DB_Boss_".Length);
                    if (!string.IsNullOrEmpty(candidate) && _driveBossDirector.IsBossAlive(candidate))
                    {
                        bossId = candidate;
                        return true;
                    }
                    return false;
                }
                cur = cur.parent;
            }
            return false;
        }

        private bool TryTickDriveBossAutoAttack(UnifiedWorldCombatService svc, float dt, float attackRange)
        {
            if (_driveBossDirector == null || _heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;

            if (!string.IsNullOrEmpty(_selectedDriveBossId))
            {
                if (!TryResolveDriveBossProxyById(_selectedDriveBossId, out var explicitDb)
                    || !AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, explicitDb.WorldPos.y)
                    || ComputeSurfaceDistanceXZ(heroPos, explicitDb.WorldPos, explicitDb.HitRadius) > AutoAttackToggleRules.LeashMeters)
                {
                    _selectedDriveBossId = null;
                    svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                }
                else
                {
                    TickDriveBossChaseOrStrike(svc, dt, attackRange, explicitDb);
                    return true;
                }
            }

            bool hasOtherAliveTarget = (_selectedEnemy != null && _selectedEnemy.Alive)
                || (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                || HasAliveSelectedDriveMonster();
            if (!hasOtherAliveTarget && TryResolveNearestDriveBossTarget(heroPos, attackRange, out var closeDb, out _))
            {
                _selectedDriveBossId = closeDb.BossId;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = null;
                TickDriveBossChaseOrStrike(svc, dt, attackRange, closeDb);
                return true;
            }

            return false;
        }

        private bool TryAcquireAndTickDriveBossFallbackAutoAttack(UnifiedWorldCombatService svc, float dt, float attackRange)
        {
            if (_driveBossDirector == null || _heroActor == null) return false;
            if (TryResolveNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDb, out _))
            {
                _selectedDriveBossId = nearDb.BossId;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = null;
                TickDriveBossChaseOrStrike(svc, dt, attackRange, nearDb);
                return true;
            }
            return false;
        }

        private void TickDriveBossChaseOrStrike(UnifiedWorldCombatService svc, float dt, float attackRange, DriveBossCombatTargetProxy target)
        {
            Vector3 heroPos = _heroActor.position;
            Vector3 bossPos = target.BossTransform != null ? target.BossTransform.position : target.WorldPos;
            float surfDist = ComputeSurfaceDistanceXZ(heroPos, bossPos, target.HitRadius);
            Vector3 toB = bossPos - heroPos;
            toB.y = 0f;
            if (surfDist > attackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(target, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveBossId = null;
                else
                {
                    Vector3 moveGoal = ResolveAutoMoveGoalWithDetour(
                        heroPos,
                        bossPos,
                        target.BossTransform,
                        surfDist,
                        ref _legacyAutoDetourSide);
                    svc.SetPlanetAutoMoveGoal(moveGoal, ref _moveTargetPos, ref _hasMoveTarget);
                }
            }
            else
            {
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                if (toB.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toB.normalized, Vector3.up), 14f * dt);
                if (svc.BasicAttackCooldown <= 0f)
                    svc.ExecuteBasicAttack(target);
            }
        }

        private void EnsureDriveMonsterDirector()
        {
            if (_driveMonsterDirector != null) return;
            // East Obsidian Catacombs flat plateau (Y=2.60m): 0/216 unwalkable across 14..49.5m, 0 hazards, 467.2m from final boss, 558.2m from DB (-275,40).
            Vector3 anchorRaw = new Vector3(280f, 0f, -20f);
            anchorRaw.y = EclipsePerpetuoWorldData.SampleWalkableFloorY(anchorRaw.x, anchorRaw.z, out _);
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.EclipsePerpetuo,
                _world?.WorldRoot != null ? _world.WorldRoot.transform : transform,
                anchorRaw,
                rawPos => new Vector3(rawPos.x, EclipsePerpetuoWorldData.SampleWalkableFloorY(rawPos.x, rawPos.z, out _), rawPos.z),
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                (dmg, label) => ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(dmg)), label, DamagePopupKind.Dark),
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private bool HasAliveSelectedDriveMonster()
        {
            return _driveMonsterDirector != null
                && !string.IsNullOrEmpty(_selectedDriveMonsterId)
                && _driveMonsterDirector.IsMonsterAlive(_selectedDriveMonsterId);
        }

        private static bool TryParseDriveMonsterIdFromNodeName(string nodeName, out string monsterId)
        {
            monsterId = null;
            if (string.IsNullOrEmpty(nodeName) || !nodeName.StartsWith("DM_Slot", StringComparison.Ordinal))
                return false;
            int sep = nodeName.IndexOf('_', 7);
            if (sep <= 7 || sep + 1 >= nodeName.Length)
                return false;
            for (int i = 7; i < sep; i++)
            {
                char c = nodeName[i];
                if (c < '0' || c > '9')
                    return false;
            }
            monsterId = nodeName.Substring(sep + 1);
            return !string.IsNullOrEmpty(monsterId);
        }

        private static bool IsDriveMonsterTransformValid(Transform tf, string monsterId)
        {
            if (tf == null || !tf.gameObject.activeInHierarchy)
                return false;
            if (tf.parent == null || !string.Equals(tf.parent.name, "DriveMonsters_Roster", StringComparison.Ordinal))
                return false;
            if (!TryParseDriveMonsterIdFromNodeName(tf.name, out string parsedId)
                || !string.Equals(parsedId, monsterId, StringComparison.OrdinalIgnoreCase))
                return false;
            var cap = tf.GetComponent<CapsuleCollider>();
            return cap == null || cap.enabled;
        }

        private Transform FindDriveMonsterTransformById(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId)) return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return null;
            Transform fallbackActive = null;
            for (int i = roster.childCount - 1; i >= 0; i--)
            {
                Transform child = roster.GetChild(i);
                if (child == null || !child.gameObject.activeInHierarchy)
                    continue;
                if (!TryParseDriveMonsterIdFromNodeName(child.name, out string parsedId)
                    || !string.Equals(parsedId, monsterId, StringComparison.OrdinalIgnoreCase))
                    continue;
                var cap = child.GetComponent<CapsuleCollider>();
                if (cap == null || cap.enabled)
                    return child;
                if (fallbackActive == null)
                    fallbackActive = child;
            }
            return fallbackActive;
        }

        private DriveMonsterCombatTargetProxy ResolveOrCreateDriveMonsterProxy(string monsterId, Vector3 worldPos, float hitRadius)
        {
            if (!_driveMonsterProxies.TryGetValue(monsterId, out var proxy) || proxy == null)
            {
                proxy = new DriveMonsterCombatTargetProxy
                {
                    Owner = this,
                    MonsterId = monsterId,
                    Def = DriveMonsterPackCatalog.FindById(monsterId)
                };
                _driveMonsterProxies[monsterId] = proxy;
            }
            proxy.Owner = this;
            proxy.WorldPos = worldPos;
            proxy.HitRadius = hitRadius;
            if (_driveMonsterDirector == null)
                proxy.MonsterTransform = null;
            else if (!IsDriveMonsterTransformValid(proxy.MonsterTransform, monsterId))
                proxy.MonsterTransform = FindDriveMonsterTransformById(monsterId);
            if (proxy.MonsterTransform != null)
                proxy.WorldPos = proxy.MonsterTransform.position;
            return proxy;
        }

        private bool TryResolveDriveMonsterProxyById(string monsterId, out DriveMonsterCombatTargetProxy proxy)
        {
            proxy = null;
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId) || !_driveMonsterDirector.IsMonsterAlive(monsterId))
                return false;
            Transform tf = FindDriveMonsterTransformById(monsterId);
            if (tf == null)
                return false;
            var def = DriveMonsterPackCatalog.FindById(monsterId);
            float scale = def != null && def.ScaleMeters > 0.5f ? def.ScaleMeters : 2.3f;
            float hitRadius = Mathf.Clamp(scale * 0.44f, 0.65f, 3.0f);
            proxy = ResolveOrCreateDriveMonsterProxy(monsterId, tf.position, hitRadius);
            proxy.MonsterTransform = tf;
            proxy.WorldPos = tf.position;
            return true;
        }

        private bool TryResolveNearestDriveMonsterTarget(Vector3 heroPos, float maxDist, out DriveMonsterCombatTargetProxy proxy, out float surfDist)
        {
            proxy = null;
            surfDist = float.MaxValue;
            if (_driveMonsterDirector == null || maxDist <= 0f) return false;
            if (!_driveMonsterDirector.TryGetNearestAliveMonster(heroPos, maxDist + 4.5f, out string monsterId, out Vector3 worldPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, worldPos.y))
                return false;
            float d = ComputeSurfaceDistanceXZ(heroPos, worldPos, hitRadius);
            if (d > maxDist) return false;
            proxy = ResolveOrCreateDriveMonsterProxy(monsterId, worldPos, hitRadius);
            if (!IsDriveMonsterTransformValid(proxy.MonsterTransform, monsterId))
                proxy.MonsterTransform = FindDriveMonsterTransformById(monsterId);
            proxy.WorldPos = proxy.MonsterTransform != null ? proxy.MonsterTransform.position : worldPos;
            surfDist = d;
            return true;
        }

        private void CollectAliveDriveMonsterTargets(List<IWorldCombatTarget> output)
        {
            if (_driveMonsterDirector == null || output == null) return;
            var defs = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.EclipsePerpetuo);
            if (defs == null) return;
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def != null && TryResolveDriveMonsterProxyById(def.MonsterId, out var proxy))
                    output.Add(proxy);
            }
        }

        private bool TryFindDriveMonsterIdByTransform(Transform hit, out string monsterId)
        {
            monsterId = null;
            if (hit == null || _driveMonsterDirector == null) return false;
            Transform root = _driveMonsterDirector.transform;
            if (!hit.IsChildOf(root)) return false;
            Transform cur = hit;
            while (cur != null && cur != root)
            {
                if (cur.gameObject.activeInHierarchy
                    && cur.parent != null
                    && string.Equals(cur.parent.name, "DriveMonsters_Roster", StringComparison.Ordinal)
                    && TryParseDriveMonsterIdFromNodeName(cur.name, out string candidate))
                {
                    if (_driveMonsterDirector.IsMonsterAlive(candidate))
                    {
                        monsterId = candidate;
                        return true;
                    }
                    return false;
                }
                cur = cur.parent;
            }
            return false;
        }

        private bool TryTickDriveMonsterAutoAttack(UnifiedWorldCombatService svc, float dt, float attackRange)
        {
            if (_driveMonsterDirector == null || _heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;

            if (!string.IsNullOrEmpty(_selectedDriveMonsterId))
            {
                if (!TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var explicitDm)
                    || !AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, explicitDm.WorldPos.y)
                    || ComputeSurfaceDistanceXZ(heroPos, explicitDm.WorldPos, explicitDm.HitRadius) > AutoAttackToggleRules.LeashMeters)
                {
                    _selectedDriveMonsterId = null;
                    svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                }
                else
                {
                    TickDriveMonsterChaseOrStrike(svc, dt, attackRange, explicitDm);
                    return true;
                }
            }

            bool hasOtherAliveTarget = (_selectedEnemy != null && _selectedEnemy.Alive)
                || (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                || HasAliveSelectedDriveBoss();
            if (!hasOtherAliveTarget && TryResolveNearestDriveMonsterTarget(heroPos, attackRange, out var closeDm, out _))
            {
                _selectedDriveMonsterId = closeDm.MonsterId;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                TickDriveMonsterChaseOrStrike(svc, dt, attackRange, closeDm);
                return true;
            }

            return false;
        }

        private void TryAcquireAndTickDriveMonsterFallbackAutoAttack(UnifiedWorldCombatService svc, float dt, float attackRange)
        {
            if (_driveMonsterDirector == null || _heroActor == null) return;
            if (TryResolveNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDm, out _))
            {
                _selectedDriveMonsterId = nearDm.MonsterId;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                TickDriveMonsterChaseOrStrike(svc, dt, attackRange, nearDm);
            }
        }

        private void TickDriveMonsterChaseOrStrike(UnifiedWorldCombatService svc, float dt, float attackRange, DriveMonsterCombatTargetProxy target)
        {
            Vector3 heroPos = _heroActor.position;
            Vector3 monsterPos = target.MonsterTransform != null ? target.MonsterTransform.position : target.WorldPos;
            float surfDist = ComputeSurfaceDistanceXZ(heroPos, monsterPos, target.HitRadius);
            Vector3 toM = monsterPos - heroPos;
            toM.y = 0f;
            if (surfDist > attackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(target, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveMonsterId = null;
                else
                {
                    Vector3 moveGoal = ResolveAutoMoveGoalWithDetour(
                        heroPos,
                        monsterPos,
                        target.MonsterTransform,
                        surfDist,
                        ref _legacyAutoDetourSide);
                    svc.SetPlanetAutoMoveGoal(moveGoal, ref _moveTargetPos, ref _hasMoveTarget);
                }
            }
            else
            {
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                if (toM.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toM.normalized, Vector3.up), 14f * dt);
                if (svc.BasicAttackCooldown <= 0f)
                    svc.ExecuteBasicAttack(target);
            }
        }

        private static void NormalizeEnemyVisualHeight(GameObject inst, float targetHeight)
        {
            Bounds combined = default;
            bool has = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { combined = r.bounds; has = true; }
                else combined.Encapsulate(r.bounds);
            }
            if (!has || combined.size.y < 0.05f) return;
            float s = Mathf.Clamp(targetHeight / combined.size.y, 0.05f, 25f);
            inst.transform.localScale = Vector3.one * s;

            has = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { combined = r.bounds; has = true; }
                else combined.Encapsulate(r.bounds);
            }
            if (has && inst.transform.parent != null)
                inst.transform.localPosition += new Vector3(0f, inst.transform.parent.position.y - combined.min.y, 0f);
        }
    }
}
