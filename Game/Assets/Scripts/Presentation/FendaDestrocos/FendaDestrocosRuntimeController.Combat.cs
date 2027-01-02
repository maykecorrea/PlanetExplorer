using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.FendaDestrocos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.FendaDestrocos
{
    public sealed partial class FendaDestrocosRuntimeController : IWorldCombatHost
    {
        internal sealed class FendaEnemyRuntime : IWorldCombatTarget
        {
            public FendaDestrocosRuntimeController Owner;
            public FendaDestrocosEnemySpawnSpec Spec;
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
            public bool VoidShieldActive;
            public float VoidShieldTimer;
            public bool Alive = true;
            public bool IsEngaged;
            public float ShowBarTimer;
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
                VoidShieldActive = false;
                VoidShieldTimer = 0f;
                TelegraphTimer = 0f;
                IsEngaged = false;
                ShowBarTimer = 0f;
                DeathHideTimer = -1f;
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
                    Root.position = HomePos;
                    if (Alive) Root.gameObject.SetActive(true);
                }
                Animator?.ResetAlive();
                if (Alive) Animator?.PlaySpawn();
            }
        }

        private sealed class DriveBossCombatTargetProxy : IWorldCombatTarget
        {
            public FendaDestrocosRuntimeController Owner;
            public DriveBossDef Def;
            public string BossId;
            public Vector3 WorldPos;
            public float HitRadius;
            public Transform BossTransform;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            string IWorldCombatTarget.SpawnId => BossId;
            string IWorldCombatTarget.SpeciesId => BossId;
            string IWorldCombatTarget.DisplayName => Def != null ? Def.GetName(Owner != null && Owner.IsEnglish) : BossId;
            int IWorldCombatTarget.Level => Def != null ? Def.Level : 81;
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
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 4.2f;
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
                float visualH = Def != null ? Def.ScaleMeters : 4.2f;
                Vector3 popPos = pos + Vector3.up * (visualH + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
                Owner._driveBossDirector.RegisterExternalDamage(BossId, finalDmg);
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                _statuses.Clear();
            }

            public void ClearStatuses() => _statuses.Clear();
        }

        private sealed class DriveMonsterCombatTargetProxy : IWorldCombatTarget
        {
            public FendaDestrocosRuntimeController Owner;
            public DriveMonsterDef Def;
            public string MonsterId;
            public Vector3 WorldPos;
            public float HitRadius;
            public Transform MonsterTransform;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            string IWorldCombatTarget.SpawnId => MonsterId;
            string IWorldCombatTarget.SpeciesId => MonsterId;
            string IWorldCombatTarget.DisplayName => Def != null ? Def.GetName(Owner != null && Owner.IsEnglish) : MonsterId;
            int IWorldCombatTarget.Level => (Owner != null && Owner._driveMonsterDirector != null && Owner._driveMonsterDirector.TryGetMonsterLevel(MonsterId, out int dLv))
                ? dLv
                : (Def != null ? Def.Level : 78);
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
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 2.2f;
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
                float visualH = Def != null ? Def.ScaleMeters : 2.2f;
                Vector3 popPos = pos + Vector3.up * (visualH + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
                Owner._driveMonsterDirector.RegisterExternalDamage(MonsterId, finalDmg);
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                _statuses.Clear();
            }

            public void ClearStatuses() => _statuses.Clear();
        }

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private const float EnemyMaxStepUpMeters = 0.65f;
        private readonly List<FendaEnemyRuntime> _enemies = new List<FendaEnemyRuntime>();
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private readonly List<Transform> _enemyDetourPruneScratch = new List<Transform>();
        private readonly Transform[] _enemyAvoidIgnoreScratch = new Transform[2];
        private Transform[] _enemySepIgnoreScratch = Array.Empty<Transform>();
        private Func<float, float, bool> _enemyWalkableFn;
        private Func<float, float, float> _enemySampleFloorFn;
        private Vector3 _enemyStepHomePos;
        private float _enemyStepMaxLeashSq;
        private float _enemyStepCurHomeDistSq;
        private bool _enemyStepIsDilemma;
        private FendaEnemyRuntime _selectedEnemy;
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
        private Transform _overheadBarsParent;
        private readonly System.Random _combatRng = new System.Random(7079);

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 7079));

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
            => FendaDestrocosWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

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

        public int CountAliveDilemmaWaveEnemies()
        {
            int c = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec != null && e.Spec.IsDilemmaWave) c++;
            }
            return c;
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
                    e.VoidShieldActive = false;
                    e.VoidShieldTimer = 0f;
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
            foreach (var kv in _driveBossProxies)
                kv.Value?.ClearStatuses();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            foreach (var kv in _driveMonsterProxies)
                kv.Value?.ClearStatuses();
            _heroUnit?.Statuses?.Clear();
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            target = null;
            if (_heroActor == null) return false;

            Vector3 heroPos = _heroActor.position;

            if (!string.IsNullOrEmpty(_selectedDriveBossId))
            {
                if (TryResolveDriveBossProxyById(_selectedDriveBossId, out var explicitDb))
                {
                    float explicitSurf = AutoCombatRules.SurfaceDistance(
                        new Vector2(heroPos.x, heroPos.z),
                        new Vector2(explicitDb.WorldPos.x, explicitDb.WorldPos.z),
                        explicitDb.HitRadius);
                    if (explicitSurf <= maxRange && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, explicitDb.WorldPos.y))
                    {
                        _selectedEnemy = null;
                        _selectedPlanetaryEnemy = null;
                        _selectedDriveMonsterId = null;
                        target = explicitDb;
                        return true;
                    }
                }
                else
                {
                    _selectedDriveBossId = null;
                }
            }

            if (!string.IsNullOrEmpty(_selectedDriveMonsterId))
            {
                if (TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var explicitDm))
                {
                    float explicitSurf = AutoCombatRules.SurfaceDistance(
                        new Vector2(heroPos.x, heroPos.z),
                        new Vector2(explicitDm.WorldPos.x, explicitDm.WorldPos.z),
                        explicitDm.HitRadius);
                    if (explicitSurf <= maxRange && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, explicitDm.WorldPos.y))
                    {
                        _selectedEnemy = null;
                        _selectedPlanetaryEnemy = null;
                        _selectedDriveBossId = null;
                        target = explicitDm;
                        return true;
                    }
                }
                else
                {
                    _selectedDriveMonsterId = null;
                }
            }

            if (_selectedPlanetaryEnemy != null)
            {
                if (!_selectedPlanetaryEnemy.Alive || _selectedPlanetaryEnemy.Transform == null)
                {
                    _selectedPlanetaryEnemy = null;
                }
                else if (Vector3.Distance(heroPos, _selectedPlanetaryEnemy.Transform.position) <= maxRange)
                {
                    _selectedEnemy = null;
                    _selectedDriveBossId = null;
                    _selectedDriveMonsterId = null;
                    target = _selectedPlanetaryEnemy;
                    return true;
                }
            }

            if (_selectedEnemy != null)
            {
                if (!_selectedEnemy.Alive || _selectedEnemy.Root == null)
                {
                    _selectedEnemy = null;
                }
                else if (Vector3.Distance(heroPos, _selectedEnemy.Root.position) <= maxRange)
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

            var nearLegacy = FindNearestAliveEnemy(heroPos, maxRange);
            float nearLegacySurf = nearLegacy != null && nearLegacy.Root != null
                ? ComputeTargetSurfaceDistance(heroPos, nearLegacy.Root.position, nearLegacy.Spec != null ? nearLegacy.Spec.VisualHeightMeters : 2.0f)
                : float.MaxValue;

            var nearPlanetary = _planetaryDirector != null ? _planetaryDirector.FindNearestAlive(heroPos, maxRange) : null;
            float nearPlanetarySurf = nearPlanetary != null
                ? ComputeTargetSurfaceDistance(heroPos, nearPlanetary.Transform != null ? nearPlanetary.Transform.position : nearPlanetary.WorldPosition, nearPlanetary.VisualHeightMeters)
                : float.MaxValue;

            bool hasNearDb = TryResolveNearestDriveBossTarget(heroPos, maxRange, out var dbProxy, out float dbSurfDist);
            bool hasNearDm = TryResolveNearestDriveMonsterTarget(heroPos, maxRange, out var dmProxy, out float dmSurfDist);

            int pick = -1;
            if (nearLegacy != null && nearLegacySurf < resolvedSurfDist) { resolvedSurfDist = nearLegacySurf; pick = 0; }
            if (nearPlanetary != null && nearPlanetarySurf < resolvedSurfDist) { resolvedSurfDist = nearPlanetarySurf; pick = 1; }
            if (hasNearDb && dbSurfDist < resolvedSurfDist) { resolvedSurfDist = dbSurfDist; pick = 2; }
            if (hasNearDm && dmSurfDist < resolvedSurfDist) { resolvedSurfDist = dmSurfDist; pick = 3; }

            if (pick == 0)
            {
                _selectedEnemy = nearLegacy;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = null;
                resolved = nearLegacy;
            }
            else if (pick == 1)
            {
                _selectedPlanetaryEnemy = nearPlanetary;
                _selectedEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = null;
                resolved = nearPlanetary;
            }
            else if (pick == 2)
            {
                _selectedDriveBossId = dbProxy.BossId;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = null;
                resolved = dbProxy;
            }
            else if (pick == 3)
            {
                _selectedDriveMonsterId = dmProxy.MonsterId;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                resolved = dmProxy;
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

        private void SpawnAllFendaEnemies()
        {
            var specs = FendaDestrocosWorldData.GetEnemySpawns();
            var host = new GameObject("FendaDestrocos_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new FendaDestrocosAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            EnsureDriveBossDirector();
            EnsureDriveMonsterDirector();
        }

        private void SpawnSingleEnemy(FendaDestrocosEnemySpawnSpec spec, Transform parent, FendaDestrocosAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsFinalBoss && _progress != null && _progress.CommanderBossDefeated) return;

            float fy = FendaDestrocosWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                var dummySpec = new FendaDestrocosAssetSlotSpec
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
                var mat = loader.GetOrCreateRiftMaterial("EnemyHull", new Color(0.28f, 0.22f, 0.46f), 0.5f, 0.6f, new Color(0.56f, 0.24f, 0.96f));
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

            var enemy = new FendaEnemyRuntime
            {
                Owner = this,
                Spec = spec,
                Root = root.transform,
                HomePos = root.transform.position,
                MaxHp = baseHp,
                Hp = baseHp,
                Attack = curveSnap.Atk,
                Defense = curveSnap.Def,
                EnragedByDilemma = spec.IsFinalBoss && _progress != null && _progress.DilemmaChoice == FendaDestrocosDilemmaChoice.CompassionExtendedHand,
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
                e.Attack *= 1.18f;
            }
        }

        private void SpawnDilemmaWaveForChoice(FendaDestrocosDilemmaChoice choice)
        {
            if (_world?.WorldRoot == null) return;
            var host = _world.WorldRoot.transform.Find("FendaDestrocos_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new FendaDestrocosAssetSlotLoader();

            // Atalho 1.0x = 3 inimigos | Terceira Via 1.6x = 5 guardioes elite | Compaixao 2.8x = 9 inimigos da horda brutal!
            int count = choice == FendaDestrocosDilemmaChoice.CompassionExtendedHand ? 9
                : (choice == FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors ? 5 : 3);
            bool isEliteWave = choice == FendaDestrocosDilemmaChoice.ThirdWayPhaseAnchors;
            bool isBrutal = choice == FendaDestrocosDilemmaChoice.CompassionExtendedHand;

            Vector3 center = _heroActor != null ? _heroActor.position : new Vector3(FendaDestrocosWorldData.VexNpcX, 4f, FendaDestrocosWorldData.VexNpcZ);
            for (int i = 0; i < count; i++)
            {
                float angle = (i / (float)count) * Mathf.PI * 2f;
                float radius = isBrutal ? 12f + (i % 2) * 4f : 11f;
                float px = Mathf.Clamp(center.x + Mathf.Cos(angle) * radius, FendaDestrocosWorldData.VexDilemmaClampMinX, FendaDestrocosWorldData.VexDilemmaClampMaxX);
                float pz = Mathf.Clamp(center.z + Mathf.Sin(angle) * radius, FendaDestrocosWorldData.VexDilemmaClampMinZ, FendaDestrocosWorldData.VexDilemmaClampMaxZ);
                bool isReaper = (i % 2) == 1;

                var sp = new FendaDestrocosEnemySpawnSpec
                {
                    SpawnId = $"fenda_dilemma_{i + 1:00}",
                    SpeciesId = isReaper ? FendaDestrocosIds.RiftHunterSpeciesId : FendaDestrocosIds.HullRaiderSpeciesId,
                    DisplayNamePt = isEliteWave ? "Guardiao Elite da Fenda"
                        : (isBrutal ? "Invasor da Horda Brutal" : "Batedor do Atalho"),
                    DisplayNameEn = isEliteWave ? "Elite Rift Guardian"
                        : (isBrutal ? "Brutal Horde Raider" : "Shortcut Skirmisher"),
                    Zone = FendaDestrocosZoneId.Zone07b_PassarelaSobreAbismo,
                    Level = isEliteWave ? (i == 0 ? 81 : 80) : (isBrutal ? 80 : 78),
                    IsMiniBoss = isEliteWave && i == 0,
                    IsDilemmaWave = true,
                    IsHordeReinforcement = isBrutal || isEliteWave,
                    PosX = px,
                    PosZ = pz,
                    PatrolRadius = 10f,
                    DropInModelPath = isReaper
                        ? $"{FendaDestrocosIds.DropInModelsRoot}/Monsters/monster_fenda_rift_hunter"
                        : $"{FendaDestrocosIds.DropInModelsRoot}/Monsters/monster_fenda_hull_raider",
                    FallbackModelPath = isReaper ? "Models/Monsters/monster_rift_reaper" : "Models/Monsters/monster_void_beetle",
                    VisualHeightMeters = isEliteWave ? 2.55f : 2.15f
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

                float y = FendaDestrocosWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok)
                {
                    _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z);
                    _hasMoveTarget = true;
                    EnsureCombatService().CancelJackpotChase();
                }
            }
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            _heroStatusesTickedThisUpdate = dt > 0f && _heroUnit != null && _session?.PlayerSquad != null && _session.PlayerSquad.Contains(_heroUnit);

            float attackRange = ResolveHeroBasicAttackRange();

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive) && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster() && _heroActor != null)
                {
                    if (!AcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters))
                    {
                        bool hasDb = TryResolveNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDb, out float dbDist);
                        bool hasDm = TryResolveNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDm, out float dmDist);
                        if (hasDb && (!hasDm || dbDist <= dmDist))
                        {
                            _selectedEnemy = null;
                            _selectedPlanetaryEnemy = null;
                            _selectedDriveBossId = nearDb.BossId;
                            _selectedDriveMonsterId = null;
                        }
                        else if (hasDm)
                        {
                            _selectedEnemy = null;
                            _selectedPlanetaryEnemy = null;
                            _selectedDriveBossId = null;
                            _selectedDriveMonsterId = nearDm.MonsterId;
                        }
                    }
                }
            }

            IWorldCombatTarget jackpotSelected = (_selectedEnemy != null && _selectedEnemy.Alive)
                ? (IWorldCombatTarget)_selectedEnemy
                : ((_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                    ? (IWorldCombatTarget)_selectedPlanetaryEnemy
                    : (GetSelectedDriveBossTargetOrNull() ?? GetSelectedDriveMonsterTargetOrNull()));
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, jackpotSelected, attackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                if (!TryTickDriveBossAutoAttack(svc, dt, attackRange)
                    && !TryTickDriveMonsterAutoAttack(svc, dt, attackRange)
                    && !TryTickPlanetaryAutoAttack(svc, dt, attackRange))
                {
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if ((_selectedEnemy == null || !_selectedEnemy.Alive) && _heroActor != null)
                        AcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters);

                    if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                    {
                        TryTickPlanetaryAutoAttack(svc, dt, attackRange);
                    }
                    else if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                    {
                        Vector3 heroPos = _heroActor.position;
                        Vector3 enemyPos = _selectedEnemy.Root.position;
                        float bodyR = Mathf.Max(0.45f, (_selectedEnemy.Spec != null ? _selectedEnemy.Spec.VisualHeightMeters : 2.0f) * 0.25f);
                        float surfDist = AutoCombatRules.SurfaceDistance(
                            new Vector2(heroPos.x, heroPos.z),
                            new Vector2(enemyPos.x, enemyPos.z),
                            bodyR);
                        Vector3 toE = enemyPos - heroPos;
                        toE.y = 0f;
                        if (surfDist > attackRange)
                        {
                            if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                                _selectedEnemy = null;
                            else
                                svc.SetPlanetAutoMoveGoal(ComputeAutoChaseGoal(heroPos, enemyPos, _selectedEnemy.Root), ref _moveTargetPos, ref _hasMoveTarget);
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
                        if (!TryAcquireAndTickDriveBossFallbackAutoAttack(svc, dt, attackRange))
                            TryAcquireAndTickDriveMonsterFallbackAutoAttack(svc, dt, attackRange);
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

            Vector3 heroPos = _heroActor.position;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.Root == null) continue;

                if (!e.Alive)
                {
                    e.IsEngaged = false;
                    e.ShowBarTimer = 0f;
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
                            e.IsEngaged = false;
                            e.ShowBarTimer = 0f;
                            e.DeathHideTimer = -1f;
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

                if (e.ShowBarTimer > 0f)
                    e.ShowBarTimer = Mathf.Max(0f, e.ShowBarTimer - dt);

                for (int s = e.Statuses.Count - 1; s >= 0; s--)
                {
                    e.Statuses[s].RemainingSeconds -= dt;
                    if (e.Statuses[s].RemainingSeconds <= 0f) e.Statuses.RemoveAt(s);
                }

                if (e.VoidShieldActive)
                {
                    e.VoidShieldTimer -= dt;
                    if (e.VoidShieldTimer <= 0f) e.VoidShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
                Vector3 toHero = heroPos - ePos;
                toHero.y = 0f;
                float distToHero = toHero.magnitude;
                float aggroRadius = e.Spec.IsFinalBoss ? 36f : (e.Spec.IsDilemmaWave ? 30f : (e.Spec.IsMiniBoss ? 24f : 16f));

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
                        e.VoidShieldActive = true;
                        e.VoidShieldTimer = 9f;
                        ShowToast(IsEnglish
                            ? "DARK CRUISER COMMANDER: Phase 2 — Void Shield Engaged!"
                            : "COMANDANTE DO CRUZADOR: Fase 2 — Escudo de Singularidade!", 4.2f);
                    }
                    else if (e.BossPhase == 2 && hpFrac <= 0.32f)
                    {
                        e.BossPhase = 3;
                        ShowToast(IsEnglish
                            ? "DARK CRUISER COMMANDER: Phase 3 — Rift Collapse Protocol!"
                            : "COMANDANTE DO CRUZADOR: Fase 3 — Protocolo Colapso da Fenda!", 4.2f);
                    }
                }

                if (e.TelegraphTimer > 0f)
                {
                    e.IsEngaged = true;
                    e.Animator?.SetCombatAlert(true);
                    e.Animator?.SetMoving(false, 0f);
                    e.TelegraphTimer -= dt;
                    if (e.TelegraphTimer <= 0f)
                    {
                        EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
                        e.TelegraphRingGo = null;
                        float aoeR = e.TelegraphRadius > 0.5f ? e.TelegraphRadius : (e.Spec.IsFinalBoss ? 8.0f : 5.2f);
                        if (distToHero <= aoeR)
                        {
                            float mult = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 2.0f : 1.78f) : 1.45f;
                            ApplyDamageToHero(Mathf.RoundToInt(e.Attack * mult), e.ActiveSkillName, e.ActiveSkillDamageKind);
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (distToHero <= aggroRadius)
                {
                    e.IsEngaged = true;
                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    Vector3 faceDir = toHero.sqrMagnitude > 0.01f ? toHero.normalized : Vector3.zero;
                    float faceTurnRate = 8f;
                    float desiredRange = e.Spec.IsFinalBoss ? 8.8f : 3.4f;
                    if (distToHero > desiredRange)
                    {
                        float spd = e.Spec.IsFinalBoss ? 4.4f : (e.Spec.IsDilemmaWave ? 5.2f : 4.8f);
                        float stepDist = spd * dt;
                        Vector3 desiredDir = distToHero > 0.0001f ? (toHero / distToHero) : Vector3.zero;
                        if (stepDist > 1e-4f && desiredDir.sqrMagnitude > 1e-4f)
                        {
                            if (!_enemyDetourSides.TryGetValue(e.Root, out int preferredSide) || preferredSide == 0)
                                preferredSide = (i & 1) == 0 ? 1 : -1;

                            _enemyStepHomePos = e.HomePos;
                            float maxLeash = aggroRadius + 16f;
                            _enemyStepMaxLeashSq = maxLeash * maxLeash;
                            float curHx = ePos.x - e.HomePos.x;
                            float curHy = ePos.y - e.HomePos.y;
                            float curHz = ePos.z - e.HomePos.z;
                            _enemyStepCurHomeDistSq = curHx * curHx + curHy * curHy + curHz * curHz;
                            _enemyStepIsDilemma = e.Spec.IsDilemmaWave;
                            if (_enemyWalkableFn == null) _enemyWalkableFn = IsEnemyChaseWalkableXZ;
                            if (_enemySampleFloorFn == null) _enemySampleFloorFn = SampleEnemyFloorY;

                            _enemyAvoidIgnoreScratch[0] = e.Root;
                            _enemyAvoidIgnoreScratch[1] = _heroActor;

                            float bodyRadius = ResolveEnemyBodyRadius(e);
                            float bodyHeight = ResolveEnemyBodyHeight(e);

                            if (CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                    ePos,
                                    desiredDir,
                                    stepDist,
                                    bodyRadius,
                                    bodyHeight,
                                    EnemyMaxStepUpMeters,
                                    ref preferredSide,
                                    _enemyWalkableFn,
                                    _enemySampleFloorFn,
                                    out Vector3 outFeet,
                                    out Vector3 outDirXZ,
                                    _enemyAvoidIgnoreScratch)
                                && IsFiniteVec3(outFeet))
                            {
                                float moveDx = outFeet.x - ePos.x;
                                float moveDz = outFeet.z - ePos.z;
                                e.Root.position = outFeet;
                                if (moveDx * moveDx + moveDz * moveDz > 1e-6f)
                                {
                                    moved = true;
                                    moveSpd = spd;
                                }

                                Vector3 flatOutDir = new Vector3(outDirXZ.x, 0f, outDirXZ.z);
                                if (IsFiniteVec3(flatOutDir) && flatOutDir.sqrMagnitude > 0.001f)
                                {
                                    faceDir = flatOutDir.normalized;
                                    faceTurnRate = 10f;
                                }
                            }
                            _enemyDetourSides[e.Root] = preferredSide;
                        }
                    }
                    else
                    {
                        e.AttackCooldown -= dt;
                        e.SkillCooldown -= dt;
                        if (e.SkillCooldown <= 0f)
                        {
                            e.SkillCooldown = e.Spec.IsFinalBoss ? 6.6f : 9.0f;
                            e.ActiveSkillName = e.Spec.IsFinalBoss ? "DESCARGA DE SINGULARIDADE" : "CORTE DE FENDA";
                            e.ActiveSkillDamageKind = DamagePopupKind.Dark;
                            e.TelegraphDuration = e.Spec.IsFinalBoss ? 1.2f : 0.95f;
                            e.TelegraphRadius = e.Spec.IsFinalBoss ? 7.8f : 5.0f;
                            e.TelegraphTimer = e.TelegraphDuration;
                            e.Animator?.PlaySkill(e.BossPhase >= 2);
                            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(e.Root.position, e.TelegraphRadius, new Color(0.58f, 0.24f, 0.96f, 0.45f));
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.55f : 1.85f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null, DamagePopupKind.Physical);
                        }
                    }

                    if (faceDir.sqrMagnitude > 0.001f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(faceDir, Vector3.up), faceTurnRate * dt);
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.IsEngaged = false;
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }

            ApplyEnemySeparationPass(dt);
            if (_enemyDetourSides.Count > _enemies.Count + 8)
                PruneEnemyDetourSides();
        }

        private static bool IsFiniteFloat(float v) => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVec3(Vector3 v) =>
            IsFiniteFloat(v.x) && IsFiniteFloat(v.y) && IsFiniteFloat(v.z);

        private static float ResolveEnemyBodyRadius(FendaEnemyRuntime e)
        {
            float visualH = e != null && e.Spec != null ? e.Spec.VisualHeightMeters : 2.0f;
            return Mathf.Clamp(visualH * 0.25f, 0.45f, 1.4f);
        }

        private static float ResolveEnemyBodyHeight(FendaEnemyRuntime e)
        {
            float visualH = e != null && e.Spec != null ? e.Spec.VisualHeightMeters : 1.8f;
            return Mathf.Clamp(visualH, 1.6f, 2.8f);
        }

        private bool IsEnemyChaseWalkableXZ(float wx, float wz)
        {
            if (!IsFiniteFloat(wx) || !IsFiniteFloat(wz)) return false;
            float wy = FendaDestrocosWorldData.SampleWalkableFloorY(wx, wz, out bool ok);
            if (!ok || !IsFiniteFloat(wy)) return false;
            if (_enemyStepIsDilemma) return true;
            float lx = wx - _enemyStepHomePos.x;
            float ly = wy - _enemyStepHomePos.y;
            float lz = wz - _enemyStepHomePos.z;
            float nextHomeDistSq = lx * lx + ly * ly + lz * lz;
            return nextHomeDistSq <= _enemyStepMaxLeashSq || nextHomeDistSq < _enemyStepCurHomeDistSq;
        }

        private float SampleEnemyFloorY(float wx, float wz)
        {
            return FendaDestrocosWorldData.SampleWalkableFloorY(wx, wz, out _);
        }

        private void ApplyEnemySeparationPass(float dt)
        {
            int count = _enemies.Count;
            if (count < 2 || !IsFiniteFloat(dt) || dt <= 0f) return;

            int requiredIgnore = count + 1;
            if (_enemySepIgnoreScratch.Length < requiredIgnore)
                _enemySepIgnoreScratch = new Transform[Mathf.Max(requiredIgnore, 16)];

            int ignoreCount = 0;
            _enemySepIgnoreScratch[ignoreCount++] = _heroActor;
            for (int k = 0; k < count; k++)
            {
                var ek = _enemies[k];
                if (ek != null && ek.Alive && ek.Root != null)
                    _enemySepIgnoreScratch[ignoreCount++] = ek.Root;
            }

            try
            {
                float maxSep = 2.6f * Mathf.Clamp(dt, 0.001f, 0.05f);
                for (int i = 0; i < count; i++)
                {
                    var a = _enemies[i];
                    if (a == null || !a.Alive || a.Root == null || a.TelegraphTimer > 0f) continue;

                    Vector3 posA = a.Root.position;
                    if (!IsFiniteVec3(posA)) continue;

                    float rA = ResolveEnemyBodyRadius(a);
                    float pushX = 0f;
                    float pushZ = 0f;

                    for (int j = 0; j < count; j++)
                    {
                        if (j == i) continue;
                        var b = _enemies[j];
                        if (b == null || !b.Alive || b.Root == null) continue;

                        Vector3 posB = b.Root.position;
                        if (!IsFiniteVec3(posB)) continue;
                        if (Mathf.Abs(posA.y - posB.y) > 2.2f) continue;

                        float rB = ResolveEnemyBodyRadius(b);
                        float minDist = rA + rB + 0.08f;
                        float dx = posA.x - posB.x;
                        float dz = posA.z - posB.z;
                        float distSq = dx * dx + dz * dz;
                        if (distSq >= minDist * minDist) continue;

                        if (distSq < 1e-6f)
                        {
                            float ang = (i * 2.399963f) + (j * 0.618033f);
                            pushX += Mathf.Cos(ang) * minDist * 0.5f;
                            pushZ += Mathf.Sin(ang) * minDist * 0.5f;
                        }
                        else
                        {
                            float dist = Mathf.Sqrt(distSq);
                            float overlap = (minDist - dist) * 0.5f;
                            float inv = 1f / dist;
                            pushX += dx * inv * overlap;
                            pushZ += dz * inv * overlap;
                        }
                    }

                    float pushSq = pushX * pushX + pushZ * pushZ;
                    if (pushSq <= 1e-6f) continue;

                    float pushMag = Mathf.Sqrt(pushSq);
                    if (pushMag > maxSep)
                    {
                        float scale = maxSep / pushMag;
                        pushX *= scale;
                        pushZ *= scale;
                    }

                    Vector3 cand = new Vector3(posA.x + pushX, posA.y, posA.z + pushZ);
                    float cy = FendaDestrocosWorldData.SampleWalkableFloorY(cand.x, cand.z, out bool walkable);
                    if (!walkable || !IsFiniteFloat(cy) || Mathf.Abs(cy - posA.y) > EnemyMaxStepUpMeters) continue;

                    bool isDilemma = a.Spec != null && a.Spec.IsDilemmaWave;
                    if (!isDilemma)
                    {
                        float aggroR = a.Spec != null && a.Spec.IsFinalBoss ? 36f : (a.Spec != null && a.Spec.IsMiniBoss ? 24f : 16f);
                        float maxLeash = aggroR + 16f;
                        float lx = cand.x - a.HomePos.x;
                        float ly = cy - a.HomePos.y;
                        float lz = cand.z - a.HomePos.z;
                        if (lx * lx + ly * ly + lz * lz > maxLeash * maxLeash) continue;
                    }

                    cand.y = cy;
                    float hA = ResolveEnemyBodyHeight(a);
                    if (!CharacterCollisionSweep.IsBlockedAt(cand, cy, rA, hA, EnemyMaxStepUpMeters, _enemySepIgnoreScratch)
                        && !CharacterCollisionSweep.IsMoveBlockedBySolid(posA, cand, cy, rA, hA, EnemyMaxStepUpMeters, _enemySepIgnoreScratch))
                    {
                        a.Root.position = cand;
                    }
                }
            }
            finally
            {
                Array.Clear(_enemySepIgnoreScratch, 0, ignoreCount);
            }
        }

        private void PruneEnemyDetourSides()
        {
            _enemyDetourPruneScratch.Clear();
            foreach (var kv in _enemyDetourSides)
            {
                if (kv.Key == null)
                    _enemyDetourPruneScratch.Add(kv.Key);
            }
            for (int i = 0; i < _enemyDetourPruneScratch.Count; i++)
                _enemyDetourSides.Remove(_enemyDetourPruneScratch[i]);
            _enemyDetourPruneScratch.Clear();
        }

        private void DealDamageToEnemy(FendaEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.VoidShieldActive ? rawDmg * 0.55f : rawDmg;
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
            else
            {
                e.ShowBarTimer = 4f;
                e.Animator?.PlayHit();
            }
        }

        private void OnEnemyDefeated(FendaEnemyRuntime e)
        {
            e.Alive = false;
            e.IsEngaged = false;
            e.ShowBarTimer = 0f;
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

            if (!e.Spec.IsFinalBoss)
            {
                _progress.RiftBattlesWon++;
                if (_progress.RiftBattlesWon >= 2) _progress.RiftEncountersClearedCount_Flag = true;
                PersistProgress();
            }

            if (e.Spec.IsDilemmaWave && !HasAliveDilemmaWaveEnemies())
            {
                ShowToast(IsEnglish
                    ? "✦ Dilemma horde cleared! The Cruiser Airlock and extraction route are unlocked."
                    : "✦ Horda do dilema derrotada! Eclusa do Cruzador e extracao liberadas.", 4.6f);
            }
            else if (e.Spec.IsMiniBoss)
            {
                ShowToast(IsEnglish
                    ? "✦ Warden of the Split Rift defeated!"
                    : "✦ Carcereiro da Fenda Partida derrotado!", 4.2f);
            }
            else if (e.Spec.IsFinalBoss)
            {
                _progress.CommanderBossDefeated = true;
                if (_session?.Inventory != null && _session.Inventory.GetCount(FendaDestrocosIds.BossUniqueItemId) <= 0)
                {
                    if (!_session.Inventory.TryAddItemWithReason(FendaDestrocosIds.BossUniqueItemId, 1, out _))
                    {
                        WorldLootDropManager.EnsureForScene(gameObject.scene)?.SpawnMonsterLootDrops(
                            deathPos, 0,
                            new[] { new RolledDropResult { ItemId = FendaDestrocosIds.BossUniqueItemId, Quantity = 1, RarityTier = EquipmentRarityTier.BossUnique } },
                            (p, unused) => FendaDestrocosWorldData.SampleWalkableFloorY(p.x, p.z, out _),
                            p => { FendaDestrocosWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; });
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "Inventario cheio! Reliquia da Fenda caiu no chao — colete com [F]!",
                            "Inventory full! Rift unique relic dropped on the ground — press [F]!"), 5.5f);
                    }
                }
                if (_world?.EclipseMapConsoleRoot != null)
                    _world.EclipseMapConsoleRoot.SetActive(true);
                PersistProgress();
                ShowToast(IsEnglish
                    ? "✦ DARK CRUISER COMMANDER DEFEATED! Claim the Sanctuary of Eclipse Map [F]!"
                    : "✦ COMANDANTE DO CRUZADOR DERROTADO! Recolha o Mapa do Santuario do Eclipse [F]!", 5.4f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                if (AutoAttackToggleState.Enabled && _heroActor != null)
                    AcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.AggroRadiusMeters);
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
            if (AutoAttackToggleState.Enabled && _heroUnit.CurrentHp > 0 && _heroActor != null && !hasPlanetaryTarget && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster() && (_selectedEnemy == null || !_selectedEnemy.Alive))
            {
                AcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.LeashMeters);
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerFendaDeathRewind();
        }

        private void TriggerFendaDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = null;
            _selectedDriveMonsterId = null;
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            foreach (var kv in _driveBossProxies)
                kv.Value?.ClearStatuses();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            foreach (var kv in _driveMonsterProxies)
                kv.Value?.ClearStatuses();
            _heroUnit?.Statuses?.Clear();
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();

            long xpLost = 0L;
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out _);
            string lore = xpLost > 0L
                ? $"Derrotado na Fenda dos Destrocos — {xpLost:N0} XP perdido. Retornando ao Checkpoint..."
                : "Derrotado na Fenda dos Destrocos — Retornando ao ultimo Checkpoint...";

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
                float rx = FendaDestrocosWorldData.DefaultSpawnX;
                float rz = FendaDestrocosWorldData.DefaultSpawnZ;
                if (_progress.ActivatedCheckpoints.Contains(FendaDestrocosIds.Checkpoint03CruiserLock))
                { rx = FendaDestrocosWorldData.Checkpoint03X; rz = FendaDestrocosWorldData.Checkpoint03Z; }
                else if (_progress.ActivatedCheckpoints.Contains(FendaDestrocosIds.Checkpoint02SplitBridge))
                { rx = FendaDestrocosWorldData.Checkpoint02X; rz = FendaDestrocosWorldData.Checkpoint02Z; }
                else if (_progress.ActivatedCheckpoints.Contains(FendaDestrocosWorldData.Checkpoint05SpineCoreId))
                { rx = FendaDestrocosWorldData.Checkpoint05X; rz = FendaDestrocosWorldData.Checkpoint05Z; }
                else if (_progress.ActivatedCheckpoints.Contains(FendaDestrocosWorldData.Checkpoint04CargoDriftId))
                { rx = FendaDestrocosWorldData.Checkpoint04X; rz = FendaDestrocosWorldData.Checkpoint04Z; }
                _floorY = FendaDestrocosWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                _hasMoveTarget = false;
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(FendaEnemyRuntime e)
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
            bool heroUnavailableOrMenuOpen = IsUiBlockingMovement
                || MenuOpenState.BigMapOpen
                || MenuOpenState.IsAnyFullMenuOpen
                || BossBuffWarningModalOverlay.IsAnyOpen
                || _heroActor == null
                || (_heroUnit != null && _heroUnit.CurrentHp <= 0);
            if (heroUnavailableOrMenuOpen)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            bool planetaryOwnsHeader = _planetaryDirector != null
                && _planetaryDirector.ShouldSuppressLegacyTargetHeader(_selectedPlanetaryEnemy, _heroActor.position);

            if (_targetHeader != null)
            {
                var selectedForHeader = (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy)
                    ? _selectedEnemy
                    : null;
                var shown = planetaryOwnsHeader ? null : (selectedForHeader ?? FindNearestEngagedOrDamagedEnemy(_heroActor.position, 14f));
                if (shown == null || !shown.Alive || shown.Root == null || !shown.Root.gameObject.activeInHierarchy)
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
                        _heroUnit != null ? _heroUnit.Level : 76,
                        heroPct, shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null, showCast ? (Color?)new Color(0.56f, 0.28f, 1.00f) : null, IsEnglish);
                }
            }

            if (!planetaryOwnsHeader && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy)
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

            if (planetaryOwnsHeader || _hudCanvas == null || MainCamera == null)
            {
                if (_overheadBarsParent != null && _overheadBarsParent.gameObject.activeSelf)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                    HideEnemyOverheadBar(_enemies[i]);
                return;
            }
            if (_overheadBarsParent == null)
            {
                var g = new GameObject("FendaDestrocos_OverheadEnemyBars", typeof(RectTransform));
                g.transform.SetParent(_hudCanvas.transform, false);
                g.transform.SetAsFirstSibling();
                var rt = g.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                _overheadBarsParent = g.transform;
            }
            else if (!_overheadBarsParent.gameObject.activeSelf)
            {
                _overheadBarsParent.gameObject.SetActive(true);
            }

            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<FendaEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy || e.Spec == null)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isTargeted = ReferenceEquals(e, _selectedEnemy);
                bool isSelected = isTargeted && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool isInCombat = e.IsEngaged || e.TelegraphTimer > 0.01f;
                float showBarTimer = Mathf.Max(e.ShowBarTimer, e.Hp < e.MaxHp ? 1f : 0f);
                bool showBar = !isSelected && EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    isAlive: e.Alive,
                    isVisibleInHierarchy: e.Root.gameObject.activeInHierarchy,
                    heroUnavailableOrMenuOpen: heroUnavailableOrMenuOpen,
                    isInCombat: isInCombat,
                    showBarTimer: showBarTimer,
                    isHovered: false,
                    isTargeted: isTargeted,
                    distanceMeters: dist,
                    maxCombatDistance: EnemyCombatBarRules.DefaultOverheadMaxDistanceMeters,
                    maxTargetedDistance: EnemyCombatBarRules.DefaultTargetedOverheadMaxDistanceMeters);
                if (!showBar)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                Vector3 sp = MainCamera.WorldToScreenPoint(e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f));
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(
                        sp.x,
                        sp.y,
                        sp.z,
                        Screen.width,
                        Screen.height,
                        marginPx: 0f,
                        minDepth: EnemyCombatBarRules.DefaultOverheadMinDepth,
                        maxDepth: EnemyCombatBarRules.DefaultOverheadMaxDepth))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                barEnemies.Add(e);
                layoutList.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f),
                    ExtentUp = 27f, ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, isInCombat || e.Hp < e.MaxHp, dist),
                    ShowNameplate = EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat, false, isTargeted),
                    Visible = true
                });
            }

            if (layoutList.Count > 0)
            {
                Rect safeRect = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(Screen.width, Screen.height);
                bool hasObs = WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect obsRect);
                EnemyOverheadBarStyleAndLayout.ResolveLayout(layoutList, safeRect, hasObs, obsRect);
                for (int i = 0; i < barEnemies.Count; i++)
                {
                    var e = barEnemies[i];
                    var item = layoutList[i];
                    if (!item.Visible)
                    {
                        HideEnemyOverheadBar(e);
                        continue;
                    }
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
                    bool inCombat = e.IsEngaged || e.TelegraphTimer > 0.01f || e.Hp < e.MaxHp;
                    e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, inCombat, false, item.ShowNameplate);
                }
            }
        }

        private FendaEnemyRuntime FindEnemyByTransform(Transform hit)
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
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit);
            float reach = profile != null ? profile.ReachMeters : 3.5f;
            return Mathf.Clamp(reach, 3.5f, 7.5f);
        }

        private static float ComputeTargetSurfaceDistance(Vector3 fromPos, Vector3 targetPos, float visualHeightMeters)
        {
            float bodyR = Mathf.Max(0.45f, visualHeightMeters * 0.25f);
            return AutoCombatRules.SurfaceDistance(
                new Vector2(fromPos.x, fromPos.z),
                new Vector2(targetPos.x, targetPos.z),
                bodyR);
        }

        private FendaEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            FendaEnemyRuntime best = null;
            float bestDist = float.MaxValue;
            Vector2 pos2 = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float visualH = e.Spec != null ? e.Spec.VisualHeightMeters : 2.0f;
                float bodyR = Mathf.Max(0.45f, visualH * 0.25f);
                float surf = AutoCombatRules.SurfaceDistance(pos2, new Vector2(ep.x, ep.z), bodyR);
                if (surf > maxDist) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, e.Root)) continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(e, maxDist)) continue;
                if (surf < bestDist)
                {
                    bestDist = surf;
                    best = e;
                }
            }
            return best;
        }

        private bool AcquireBestAutoAttackTarget(UnifiedWorldCombatService svc, float maxDist)
        {
            if (_heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;
            var legacy = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            var planetary = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    t => svc == null || svc.IsPlanetTargetValidForAutoAttack(t, maxDist))
                : null;

            float dLegacy = legacy != null && legacy.Root != null
                ? ComputeTargetSurfaceDistance(heroPos, legacy.Root.position, legacy.Spec != null ? legacy.Spec.VisualHeightMeters : 2.0f)
                : float.MaxValue;
            float dPlanetary = planetary != null && planetary.Transform != null
                ? ComputeTargetSurfaceDistance(heroPos, planetary.Transform.position, planetary.VisualHeightMeters)
                : float.MaxValue;

            if (legacy != null && dLegacy <= dPlanetary)
            {
                _selectedEnemy = legacy;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = null;
                return true;
            }
            if (planetary != null)
            {
                _selectedPlanetaryEnemy = planetary;
                _selectedEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = null;
                return true;
            }
            return false;
        }

        private FendaEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            FendaEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null) continue;
                Vector3 ep = e.Root.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                float d = Vector3.Distance(pos, ep);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private FendaEnemyRuntime FindNearestEngagedOrDamagedEnemy(Vector3 pos, float maxDist)
        {
            FendaEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                bool engagedOrDamaged = e.IsEngaged || e.Hp < e.MaxHp || e.TelegraphTimer > 0.01f || e.ShowBarTimer > 0f;
                if (!engagedOrDamaged) continue;
                Vector3 ep = e.Root.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                float d = Vector3.Distance(pos, ep);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private void EnsureDriveBossDirector()
        {
            if (_driveBossDirector != null) return;
            Vector3 anchorRaw = new Vector3(
                FendaDestrocosWorldData.ArenaCenterX - 18f,
                0f,
                FendaDestrocosWorldData.ArenaCenterZ - 16f);
            anchorRaw.y = FendaDestrocosWorldData.SampleWalkableFloorY(anchorRaw.x, anchorRaw.z, out _);
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.FendaDestrocos,
                _world?.WorldRoot != null ? _world.WorldRoot.transform : transform,
                anchorRaw,
                rawPos => new Vector3(rawPos.x, FendaDestrocosWorldData.SampleWalkableFloorY(rawPos.x, rawPos.z, out _), rawPos.z),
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

        private IWorldCombatTarget GetSelectedDriveBossTargetOrNull()
        {
            return !string.IsNullOrEmpty(_selectedDriveBossId)
                && TryResolveDriveBossProxyById(_selectedDriveBossId, out var proxy)
                ? proxy
                : null;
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
            if (proxy.BossTransform == null && _driveBossDirector != null)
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
            var def = DriveBossPackCatalog.FindById(bossId);
            float scale = def != null && def.ScaleMeters > 0.5f ? def.ScaleMeters : 3.2f;
            float hitRadius = Mathf.Clamp(scale * 0.42f, 0.9f, 4.0f);
            Transform tf = _driveBossDirector.transform.Find($"DriveBosses_Roster/DB_Boss_{bossId}");
            Vector3 pos = tf != null ? tf.position : Vector3.zero;
            proxy = ResolveOrCreateDriveBossProxy(bossId, pos, hitRadius);
            return tf != null;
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
            float d = AutoCombatRules.SurfaceDistance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(worldPos.x, worldPos.z),
                hitRadius);
            if (d > maxDist) return false;
            proxy = ResolveOrCreateDriveBossProxy(bossId, worldPos, hitRadius);
            surfDist = d;
            return true;
        }

        private void CollectAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (_driveBossDirector == null || output == null) return;
            var defs = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.FendaDestrocos);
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
                if (cur.name.StartsWith("DB_Boss_", StringComparison.Ordinal))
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
                    || AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(explicitDb.WorldPos.x, explicitDb.WorldPos.z), explicitDb.HitRadius) > AutoAttackToggleRules.LeashMeters)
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

            bool hasAliveLegacy = _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null;
            bool hasAlivePlanetary = _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null;
            if (!hasAliveLegacy && !hasAlivePlanetary && !HasAliveSelectedDriveMonster()
                && TryResolveNearestDriveBossTarget(heroPos, attackRange, out var closeDb, out _))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = null;
                _selectedDriveBossId = closeDb.BossId;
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
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = null;
                _selectedDriveBossId = nearDb.BossId;
                TickDriveBossChaseOrStrike(svc, dt, attackRange, nearDb);
                return true;
            }
            return false;
        }

        private void TickDriveBossChaseOrStrike(UnifiedWorldCombatService svc, float dt, float attackRange, DriveBossCombatTargetProxy target)
        {
            Vector3 heroPos = _heroActor.position;
            Vector3 bossPos = target.BossTransform != null ? target.BossTransform.position : target.WorldPos;
            float surfDist = AutoCombatRules.SurfaceDistance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(bossPos.x, bossPos.z),
                target.HitRadius);
            Vector3 toB = bossPos - heroPos;
            toB.y = 0f;
            if (surfDist > attackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(target, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveBossId = null;
                else
                    svc.SetPlanetAutoMoveGoal(ComputeAutoChaseGoal(heroPos, bossPos, target.BossTransform), ref _moveTargetPos, ref _hasMoveTarget);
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
            // Anchor at Battleship Spine (0, 0), a 118m x 108m flat walkable hub (Y=3.0m),
            // keeping the 14..42m spawn ring (+ patrol) clear of the void and boss arena.
            Vector3 anchorRaw = new Vector3(
                0f,
                FendaDestrocosWorldData.SampleWalkableFloorY(0f, 0f, out _),
                0f);
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.FendaDestrocos,
                _world?.WorldRoot != null ? _world.WorldRoot.transform : transform,
                anchorRaw,
                rawPos => new Vector3(rawPos.x, FendaDestrocosWorldData.SampleWalkableFloorY(rawPos.x, rawPos.z, out _), rawPos.z),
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

        private IWorldCombatTarget GetSelectedDriveMonsterTargetOrNull()
        {
            return !string.IsNullOrEmpty(_selectedDriveMonsterId)
                && TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var proxy)
                ? proxy
                : null;
        }

        private static bool TryParseDriveMonsterIdFromObjectName(string objectName, out string monsterId)
        {
            monsterId = null;
            const string prefix = "DM_Slot";
            if (string.IsNullOrEmpty(objectName) || !objectName.StartsWith(prefix, StringComparison.Ordinal))
                return false;
            int sep = objectName.IndexOf('_', prefix.Length);
            if (sep <= prefix.Length || sep + 1 >= objectName.Length)
                return false;
            for (int i = prefix.Length; i < sep; i++)
            {
                char c = objectName[i];
                if (c < '0' || c > '9')
                    return false;
            }
            monsterId = objectName.Substring(sep + 1);
            return !string.IsNullOrEmpty(monsterId);
        }

        private Transform TryFindDriveMonsterTransform(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId))
                return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null)
                return null;
            for (int i = 0; i < roster.childCount; i++)
            {
                Transform child = roster.GetChild(i);
                if (child != null
                    && child.gameObject.activeInHierarchy
                    && TryParseDriveMonsterIdFromObjectName(child.name, out string candidate)
                    && string.Equals(candidate, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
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
            if (_driveMonsterDirector != null)
            {
                bool needsRefresh = proxy.MonsterTransform == null
                    || !proxy.MonsterTransform.gameObject.activeInHierarchy
                    || !TryParseDriveMonsterIdFromObjectName(proxy.MonsterTransform.name, out string cachedId)
                    || !string.Equals(cachedId, monsterId, StringComparison.OrdinalIgnoreCase);
                if (needsRefresh)
                    proxy.MonsterTransform = TryFindDriveMonsterTransform(monsterId);
            }
            else
            {
                proxy.MonsterTransform = null;
            }
            if (proxy.MonsterTransform != null)
                proxy.WorldPos = proxy.MonsterTransform.position;
            return proxy;
        }

        private bool TryResolveDriveMonsterProxyById(string monsterId, out DriveMonsterCombatTargetProxy proxy)
        {
            proxy = null;
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId) || !_driveMonsterDirector.IsMonsterAlive(monsterId))
                return false;
            var def = DriveMonsterPackCatalog.FindById(monsterId);
            float scale = Mathf.Clamp(def != null && def.ScaleMeters > 0.4f ? def.ScaleMeters : 2.1f, 0.85f, 12.0f);
            float hitRadius = Mathf.Clamp(scale * 0.44f, 0.65f, 3.0f);
            Transform tf = TryFindDriveMonsterTransform(monsterId);
            if (tf == null)
                return false;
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
            if (!_driveMonsterDirector.TryGetNearestAliveMonster(heroPos, maxDist + 3.5f, out string monsterId, out Vector3 worldPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, worldPos.y))
                return false;
            float d = AutoCombatRules.SurfaceDistance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(worldPos.x, worldPos.z),
                hitRadius);
            if (d > maxDist) return false;
            proxy = ResolveOrCreateDriveMonsterProxy(monsterId, worldPos, hitRadius);
            surfDist = d;
            return true;
        }

        private void CollectAliveDriveMonsterTargets(List<IWorldCombatTarget> output)
        {
            if (_driveMonsterDirector == null || output == null) return;
            var defs = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.FendaDestrocos);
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
                if (TryParseDriveMonsterIdFromObjectName(cur.name, out string candidate))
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
                    || AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(explicitDm.WorldPos.x, explicitDm.WorldPos.z), explicitDm.HitRadius) > AutoAttackToggleRules.LeashMeters)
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

            bool hasAliveLegacy = _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null;
            bool hasAlivePlanetary = _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null;
            if (!hasAliveLegacy && !hasAlivePlanetary && !HasAliveSelectedDriveBoss()
                && TryResolveNearestDriveMonsterTarget(heroPos, attackRange, out var closeDm, out _))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = closeDm.MonsterId;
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
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = null;
                _selectedDriveMonsterId = nearDm.MonsterId;
                TickDriveMonsterChaseOrStrike(svc, dt, attackRange, nearDm);
            }
        }

        private void TickDriveMonsterChaseOrStrike(UnifiedWorldCombatService svc, float dt, float attackRange, DriveMonsterCombatTargetProxy target)
        {
            Vector3 heroPos = _heroActor.position;
            Vector3 monsterPos = target.MonsterTransform != null ? target.MonsterTransform.position : target.WorldPos;
            float surfDist = AutoCombatRules.SurfaceDistance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(monsterPos.x, monsterPos.z),
                target.HitRadius);
            Vector3 toM = monsterPos - heroPos;
            toM.y = 0f;
            if (surfDist > attackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(target, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveMonsterId = null;
                else
                    svc.SetPlanetAutoMoveGoal(ComputeAutoChaseGoal(heroPos, monsterPos, target.MonsterTransform), ref _moveTargetPos, ref _hasMoveTarget);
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
