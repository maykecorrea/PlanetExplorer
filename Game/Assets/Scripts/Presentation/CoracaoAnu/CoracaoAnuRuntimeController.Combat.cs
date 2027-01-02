using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.CoracaoAnu;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.CoracaoAnu
{
    public sealed partial class CoracaoAnuRuntimeController : IWorldCombatHost
    {
        internal sealed class CoracaoAnuEnemyRuntime : IWorldCombatTarget
        {
            public CoracaoAnuRuntimeController Owner;
            public CoracaoAnuEnemySpawnSpec Spec;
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
            public DamagePopupKind ActiveSkillDamageKind = DamagePopupKind.Cosmic;
            public GameObject TelegraphRingGo;
            public int BossPhase = 1;
            public bool StasisShieldActive;
            public float StasisShieldTimer;
            public bool Alive = true;
            public bool IsEngaged;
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
                StasisShieldActive = false;
                StasisShieldTimer = 0f;
                TelegraphTimer = 0f;
                IsEngaged = false;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = 5.0f;
                Statuses.Clear();
                HideEnemyOverheadBar(this);
                if (TelegraphRingGo != null) { Destroy(TelegraphRingGo); TelegraphRingGo = null; }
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

        private const float DeathAnimHideDelaySeconds = 1.05f;
        // Separated from Malakor (0,364) and throne horde:
        // DriveBoss (4 bosses, R=24m) in Crystal Wing of the Future (Y=3.2m, 394.8m from Malakor, 0/216 unwalkable).
        private const float DriveBossAnchorX = 270f;
        private const float DriveBossAnchorZ = 76f;
        // DriveMonster (2 mobs, ring 14..42m + 7.5m patrol) in Golden Wing of the Past (Y=3.2m, 388.9m from Malakor, 0/216 unwalkable).
        private const float DriveMonsterAnchorX = -278f;
        private const float DriveMonsterAnchorZ = 92f;
        private readonly List<CoracaoAnuEnemyRuntime> _enemies = new List<CoracaoAnuEnemyRuntime>();
        private CoracaoAnuEnemyRuntime _selectedEnemy;
        private string _selectedDriveBossId = "";
        private string _selectedDriveMonsterId = "";
        private UnifiedWorldCombatService _combatService;
        private DriveBossRuntimeDirector _driveBossDirector;
        private readonly List<DriveBossCombatProxy> _driveBossProxies = new List<DriveBossCombatProxy>(4);
        private DriveMonsterFieldDirector _driveMonsterDirector;
        private readonly List<DriveMonsterCombatProxy> _driveMonsterProxies = new List<DriveMonsterCombatProxy>(4);
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private readonly List<EnemyOverheadLayoutItem> _overheadLayoutScratch = new List<EnemyOverheadLayoutItem>(24);
        private readonly List<CoracaoAnuEnemyRuntime> _overheadBarEnemiesScratch = new List<CoracaoAnuEnemyRuntime>(24);
        private bool _hordeSpawned;
        private int _autoChaseDetourSide = 1;
        private readonly System.Random _combatRng = new System.Random(1010);
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private readonly List<Transform> _staleDetourKeysScratch = new List<Transform>();
        private readonly Transform[] _enemyMoveIgnoreScratch = new Transform[2];
        private readonly Transform[] _enemySeparationIgnoreScratch = new Transform[16];
        private Vector3 _activeEnemyFromPos;
        private Vector3 _activeEnemyHomePos;
        private float _activeEnemyMaxLeashSq;
        private Func<float, float, bool> _enemyIsWalkableFn;
        private Func<float, float, float> _enemySampleFloorFn;

        private bool ShouldHideCombatTargetOverlays =>
            IsUiBlockingMovement
            || MenuOpenState.BigMapOpen
            || MenuOpenState.IsAnyFullMenuOpen
            || BossBuffWarningModalOverlay.IsAnyOpen
            || CutsceneVideoOverlayController.AnyPlaying
            || (_heroUnit != null && _heroUnit.CurrentHp <= 0);

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 1010));

        private bool HasAliveSelectedDriveBoss()
            => _driveBossDirector != null
                && !string.IsNullOrEmpty(_selectedDriveBossId)
                && _driveBossDirector.IsBossAlive(_selectedDriveBossId);

        private bool HasAliveSelectedDriveMonster()
            => _driveMonsterDirector != null
                && !string.IsNullOrEmpty(_selectedDriveMonsterId)
                && _driveMonsterDirector.IsMonsterAlive(_selectedDriveMonsterId);

        private bool HasAnyAliveSelectedDriveTarget()
            => HasAliveSelectedDriveBoss() || HasAliveSelectedDriveMonster();

        private bool HasAnyAliveSelectedTarget()
            => (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                || HasAnyAliveSelectedDriveTarget();

        private void ClearAllSelectedTargets()
        {
            _selectedEnemy = null;
            _selectedDriveBossId = "";
            _selectedDriveMonsterId = "";
        }

        private void ClearDeadSelectedTargets()
        {
            if (_selectedEnemy != null && (!_selectedEnemy.Alive || _selectedEnemy.Root == null))
                _selectedEnemy = null;
            if (!string.IsNullOrEmpty(_selectedDriveBossId) && !HasAliveSelectedDriveBoss())
                _selectedDriveBossId = "";
            if (!string.IsNullOrEmpty(_selectedDriveMonsterId) && !HasAliveSelectedDriveMonster())
                _selectedDriveMonsterId = "";
        }

        private void ClearDriveProxyStatuses()
        {
            for (int i = 0; i < _driveBossProxies.Count; i++)
                _driveBossProxies[i]?.StatusList.Clear();
            for (int i = 0; i < _driveMonsterProxies.Count; i++)
                _driveMonsterProxies[i]?.StatusList.Clear();
        }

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
            => CoracaoAnuWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

        void IWorldCombatHost.ShowCombatToast(string message, float durationSeconds) => ShowToast(message, durationSeconds);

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
                if (e != null && e.Alive && e.Spec != null && e.Spec.IsHordeReinforcement)
                    return true;
            }
            return false;
        }

        public int CountAliveDilemmaWaveEnemies()
        {
            int count = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec != null && e.Spec.IsHordeReinforcement)
                    count++;
            }
            return count;
        }

        private void ClearHeroAndSquadStatuses()
        {
            _heroUnit?.Statuses?.Clear();
            if (_session?.PlayerSquad != null)
            {
                for (int i = 0; i < _session.PlayerSquad.Count; i++)
                    _session.PlayerSquad[i]?.Statuses?.Clear();
            }
        }

        public void ResetAliveBossesAndTelegraphs()
        {
            ClearAllSelectedTargets();
            HideLegacyTargetAndOverheadUi();
            ClearHeroAndSquadStatuses();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                e.IsEngaged = false;
                e.TelegraphTimer = 0f;
                e.ActiveSkillName = "";
                HideEnemyOverheadBar(e);
                if (e.TelegraphRingGo != null)
                {
                    if (_combatService != null) _combatService.DestroyTelegraphRing(e.TelegraphRingGo);
                    else Destroy(e.TelegraphRingGo);
                    e.TelegraphRingGo = null;
                }
                if (e.Alive && e.Spec.IsFinalBoss)
                {
                    e.Hp = e.MaxHp;
                    e.BossPhase = 1;
                    e.StasisShieldActive = false;
                    e.StasisShieldTimer = 0f;
                    e.DeathHideTimer = -1f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = 5.0f;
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
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearDriveProxyStatuses();
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            target = null;
            if (_heroActor == null || maxRange <= 0f) return false;

            ClearDeadSelectedTargets();
            Vector3 heroPos = _heroActor.position;

            // Preserve explicit selections so closer Drive bosses/monsters never steal focus.
            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
            {
                if (Vector3.Distance(heroPos, _selectedEnemy.Root.position) <= maxRange)
                {
                    target = _selectedEnemy;
                    return true;
                }
                return false;
            }
            if (HasAliveSelectedDriveBoss())
            {
                if (TryResolveDriveBossProxyById(_selectedDriveBossId, out var selDb, out Vector3 selDbPos)
                    && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, selDbPos.y)
                    && ComputeHorizontalSurfaceDistance(heroPos, selDbPos, selDb.HitRadius) <= maxRange)
                {
                    target = selDb;
                    return true;
                }
                return false;
            }
            if (HasAliveSelectedDriveMonster())
            {
                if (TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var selDm, out Vector3 selDmPos)
                    && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, selDmPos.y)
                    && ComputeHorizontalSurfaceDistance(heroPos, selDmPos, selDm.HitRadius) <= maxRange)
                {
                    target = selDm;
                    return true;
                }
                return false;
            }

            IWorldCombatTarget bestTarget = null;
            float bestSurf = float.MaxValue;
            CoracaoAnuEnemyRuntime bestLegacy = null;
            string bestDbId = "";
            string bestDmId = "";

            CoracaoAnuEnemyRuntime nearLegacy = FindNearestAliveEnemy(heroPos, maxRange);
            if (nearLegacy != null && nearLegacy.Root != null)
            {
                bestTarget = nearLegacy;
                bestLegacy = nearLegacy;
                bestSurf = ComputeHorizontalSurfaceDistance(heroPos, nearLegacy.Root.position, ResolveEnemyBodyRadius(nearLegacy));
            }
            if (TryFindBestDriveBossCandidate(null, heroPos, maxRange, checkLos: false, out var dbProxy, out Vector3 dbPos))
            {
                float dbSurf = ComputeHorizontalSurfaceDistance(heroPos, dbPos, dbProxy.HitRadius);
                if (dbSurf < bestSurf)
                {
                    bestTarget = dbProxy;
                    bestLegacy = null;
                    bestDbId = dbProxy.BossId;
                    bestDmId = "";
                    bestSurf = dbSurf;
                }
            }
            if (TryFindBestDriveMonsterCandidate(null, heroPos, maxRange, checkLos: false, out var dmProxy, out Vector3 dmPos))
            {
                float dmSurf = ComputeHorizontalSurfaceDistance(heroPos, dmPos, dmProxy.HitRadius);
                if (dmSurf < bestSurf)
                {
                    bestTarget = dmProxy;
                    bestLegacy = null;
                    bestDbId = "";
                    bestDmId = dmProxy.MonsterId;
                    bestSurf = dmSurf;
                }
            }

            if (bestTarget == null) return false;
            if (bestLegacy != null)
            {
                _selectedEnemy = bestLegacy;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
            }
            else if (!string.IsNullOrEmpty(bestDbId))
            {
                _selectedEnemy = null;
                _selectedDriveBossId = bestDbId;
                _selectedDriveMonsterId = "";
            }
            else if (!string.IsNullOrEmpty(bestDmId))
            {
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = bestDmId;
            }
            target = bestTarget;
            return true;
        }

        void IWorldCombatHost.CollectAliveCombatTargets(List<IWorldCombatTarget> output)
        {
            if (output == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i] != null && _enemies[i].Alive && _enemies[i].Root != null) output.Add(_enemies[i]);
            AppendAliveDriveBossTargets(output);
            AppendAliveDriveMonsterTargets(output);
        }

        private void SpawnAllCoracaoAnuEnemies()
        {
            var specs = CoracaoAnuWorldData.GetEnemySpawns();
            var host = new GameObject("CoracaoAnu_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);
            var loader = new CoracaoAnuAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);
            if (_progress != null && _progress.DilemmaChoice != CoracaoAnuDilemmaChoice.None)
                SpawnDilemmaHordeIfNeeded();
            InitializeDriveBossDirector();
            InitializeDriveMonsterDirector();
        }

        private void SpawnSingleEnemy(CoracaoAnuEnemySpawnSpec spec, Transform parent, CoracaoAnuAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsFinalBoss && _progress != null && _progress.MalakorDefeated) return;

            float fy = CoracaoAnuWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                loader.SanitizeAndFixMaterials(inst, spec.SpawnId);
                NormalizeEnemyVisualHeight(inst, spec.VisualHeightMeters);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(inst, usedModelPath, spec.VisualHeightMeters);
            }
            else
            {
                var mat = loader.GetOrCreateMaterial("EnemyAnu", new Color(0.55f, 0.28f, 0.85f), 0.5f, 0.6f, new Color(0.95f, 0.72f, 0.26f));
                var fallbackGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    spec.SpawnId + "_Fallback", root.transform,
                    new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f),
                    new Vector3(spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f),
                    mat, addCollider: false);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(fallbackGo, null, spec.VisualHeightMeters);
            }

            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f);
            cap.radius = Mathf.Max(0.8f, spec.VisualHeightMeters * 0.36f);
            cap.height = Mathf.Max(1.6f, spec.VisualHeightMeters);

            MonsterCombatRank rank = spec.IsFinalBoss ? MonsterCombatRank.UniqueBoss
                : (spec.IsMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            var curveSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(spec.Level, rank);
            float baseHp = curveSnap.MaxHp * (spec.IsFinalBoss && _progress != null ? _progress.BossHpMultiplier : 1f);
            float baseAtk = curveSnap.Atk + (spec.IsFinalBoss && _progress != null ? _progress.BossAtkBonus : 0);

            _enemies.Add(new CoracaoAnuEnemyRuntime
            {
                Owner = this, Spec = spec, Root = root.transform, HomePos = root.transform.position,
                MaxHp = baseHp, Hp = baseHp, Attack = baseAtk, Defense = curveSnap.Def,
                AttackCooldown = 1.4f, SkillCooldown = spec.IsFinalBoss ? 4.8f : 7.0f,
                HitCollider = cap,
                Animator = enemyAnim
            });
        }

        private void ApplyDilemmaToMalakorAndHorde()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec.IsFinalBoss)
                {
                    var snap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(e.Spec.Level, MonsterCombatRank.UniqueBoss);
                    e.MaxHp = snap.MaxHp * (_progress != null ? _progress.BossHpMultiplier : 1f);
                    e.Hp = e.MaxHp;
                    e.Attack = snap.Atk + (_progress != null ? _progress.BossAtkBonus : 0);
                }
            }
            SpawnDilemmaHordeIfNeeded();
        }

        private void SpawnDilemmaHordeIfNeeded()
        {
            if (_hordeSpawned || _world?.WorldRoot == null || _progress == null) return;
            int extra = _progress.ExtraHordeCount;
            if (extra <= 0) return;

            _hordeSpawned = true;
            var host = _world.WorldRoot.transform.Find("CoracaoAnu_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new CoracaoAnuAssetSlotLoader();
            for (int i = 0; i < extra; i++)
            {
                float angle = (i / (float)extra) * Mathf.PI * 2f;
                bool heavy = (i % 2) == 0;
                SpawnSingleEnemy(new CoracaoAnuEnemySpawnSpec
                {
                    SpawnId = $"anu_horde_{i + 1:00}",
                    SpeciesId = heavy ? "anu_twilight_herald" : "anu_omega_sentinel",
                    DisplayNamePt = heavy ? "Guarda de Estase Suprema" : "Eco da Noite Eterna",
                    DisplayNameEn = heavy ? "Supreme Stasis Guard" : "Eternal Night Echo",
                    Zone = CoracaoAnuZoneId.Zone10d_TronoConvergencia,
                    Level = heavy ? 99 : 98,
                    IsHordeReinforcement = true,
                    PosX = CoracaoAnuWorldData.ArenaCenterX + Mathf.Cos(angle) * 32f,
                    PosZ = CoracaoAnuWorldData.ArenaCenterZ - 4f + Mathf.Sin(angle) * 26f,
                    PatrolRadius = 8f,
                    DropInModelPath = $"{CoracaoAnuWorldData.DropInModelsRoot}/Monsters/monster_horde",
                    FallbackModelPath = heavy ? "Models/Monsters/monster_abyssal_paladin" : "Models/Monsters/monster_shadow_inquisitor",
                    VisualHeightMeters = heavy ? 2.6f : 2.3f
                }, host, loader);
            }
        }

        private void HandleWorldLeftClick(Vector2 screenPos)
        {
            if (MainCamera == null) return;
            Ray ray = MainCamera.ScreenPointToRay(screenPos);
            var svc = EnsureCombatService();
            if (svc.TryHandleJackpotClick(ray)) return;
            if (Physics.Raycast(ray, out var hit, 220f))
            {
                var clicked = FindEnemyByTransform(hit.transform);
                if (clicked != null && clicked.Alive)
                {
                    _selectedEnemy = clicked;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                    svc.CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clicked.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clicked.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    if (isDouble || AutoAttackToggleState.Enabled)
                    {
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                        _hasMoveTarget = false;
                    }
                    return;
                }
                if (TryResolveClickedDriveBoss(hit.transform, out string clickedDbId, out Vector3 clickedDbPos))
                {
                    _selectedEnemy = null;
                    _selectedDriveBossId = clickedDbId;
                    _selectedDriveMonsterId = "";
                    svc.CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clickedDbId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clickedDbId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    if (isDouble || AutoAttackToggleState.Enabled)
                    {
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                        _hasMoveTarget = false;
                    }
                    else
                    {
                        float by = CoracaoAnuWorldData.SampleWalkableFloorY(clickedDbPos.x, clickedDbPos.z, out bool dbOk);
                        if (dbOk) { _moveTargetPos = new Vector3(clickedDbPos.x, by, clickedDbPos.z); _hasMoveTarget = true; }
                    }
                    return;
                }
                if (TryResolveClickedDriveMonster(hit.transform, out string clickedDmId, out Vector3 clickedDmPos))
                {
                    _selectedEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = clickedDmId;
                    svc.CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clickedDmId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clickedDmId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    if (isDouble || AutoAttackToggleState.Enabled)
                    {
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                        _hasMoveTarget = false;
                    }
                    else
                    {
                        float my = CoracaoAnuWorldData.SampleWalkableFloorY(clickedDmPos.x, clickedDmPos.z, out bool dmOk);
                        if (dmOk) { _moveTargetPos = new Vector3(clickedDmPos.x, my, clickedDmPos.z); _hasMoveTarget = true; }
                    }
                    return;
                }
                float y = CoracaoAnuWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok) { _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z); _hasMoveTarget = true; svc.CancelJackpotChase(); }
            }
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            ClearDeadSelectedTargets();
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && !HasAnyAliveSelectedTarget() && _heroActor != null)
                {
                    TryAcquireBestAutoAttackTarget(svc, _heroActor.position, AutoAttackToggleRules.AggroRadiusMeters);
                }
            }
            IWorldCombatTarget jackpotSelected = ResolveActiveSelectedCombatTarget();
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, jackpotSelected, 3.5f, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt); UpdateTargetHeaderAndOverheadBars(); return;
            }
            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                float heroBasicRange = ResolveHeroBasicAttackRange();
                ClearDeadSelectedTargets();
                if (!HasAnyAliveSelectedTarget() && _heroActor != null)
                {
                    TryAcquireBestAutoAttackTarget(svc, _heroActor.position, AutoAttackToggleRules.AggroRadiusMeters);
                }
                if (HasAliveSelectedDriveBoss())
                {
                    TryTickSelectedDriveBossAutoAttack(svc, dt, heroBasicRange, ref _moveTargetPos, ref _hasMoveTarget);
                }
                else if (HasAliveSelectedDriveMonster())
                {
                    TryTickSelectedDriveMonsterAutoAttack(svc, dt, heroBasicRange, ref _moveTargetPos, ref _hasMoveTarget);
                }
                else
                {
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                    {
                        Vector3 heroPos = _heroActor.position;
                        Vector3 targetPos = _selectedEnemy.Root.position;
                        Vector3 toE = targetPos - heroPos; toE.y = 0f;
                        float surfaceDist = AutoCombatRules.SurfaceDistance(
                            new Vector2(heroPos.x, heroPos.z),
                            new Vector2(targetPos.x, targetPos.z),
                            ResolveEnemyBodyRadius(_selectedEnemy));
                        if (surfaceDist > heroBasicRange)
                        {
                            if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                            {
                                _selectedEnemy = null;
                            }
                            else
                            {
                                Vector3 goal = targetPos;
                                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, targetPos, _heroActor, _selectedEnemy.Root))
                                {
                                    Vector3 detourDir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                                        heroPos,
                                        targetPos,
                                        lookaheadMeters: 2.5f,
                                        ref _autoChaseDetourSide,
                                        isPointBlocked: p =>
                                        {
                                            float py = CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                                            return !ok || Mathf.Abs(py - _floorY) > 2.8f;
                                        },
                                        ignoreRootA: _heroActor,
                                        ignoreRootB: _selectedEnemy.Root);
                                    if (detourDir.sqrMagnitude > 0.001f)
                                    {
                                        Vector3 cand = heroPos + detourDir * 2.5f;
                                        cand.y = CoracaoAnuWorldData.SampleWalkableFloorY(cand.x, cand.z, out _);
                                        goal = cand;
                                    }
                                }
                                svc.SetPlanetAutoMoveGoal(goal, ref _moveTargetPos, ref _hasMoveTarget);
                            }
                        }
                        else
                        {
                            svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                            if (toE.sqrMagnitude > 0.01f)
                                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toE.normalized, Vector3.up), 14f * dt);
                            if (svc.BasicAttackCooldown <= 0f) svc.ExecuteBasicAttack(_selectedEnemy);
                        }
                    }
                }
            }
            else if (manualAutoPaused)
            {
                ClearAllSelectedTargets();
            }
            TickAllEnemiesAi(dt);
            UpdateTargetHeaderAndOverheadBars();
        }

        private void TickAllEnemiesAi(float dt)
        {
            if (BossBuffWarningModalOverlay.IsAnyOpen)
            {
                HideLegacyTargetAndOverheadUi();
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var paused = _enemies[i];
                    if (paused != null && paused.Alive)
                        paused.Animator?.SetMoving(false, 0f);
                }
                return;
            }

            if (_heroActor == null) return;
            Vector3 heroPos = _heroActor.position;
            if (!IsFiniteVec3(heroPos)) return;
            if (_enemyIsWalkableFn == null) _enemyIsWalkableFn = IsActiveEnemyWalkableXZ;
            if (_enemySampleFloorFn == null) _enemySampleFloorFn = SampleActiveEnemyFloorY;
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
                    if (!e.Spec.IsHordeReinforcement && e.RespawnTimer > 0f)
                    {
                        e.RespawnTimer -= dt;
                        if (e.RespawnTimer <= 0f)
                        {
                            e.Alive = true;
                            e.IsEngaged = false;
                            e.DeathHideTimer = -1f;
                            e.Hp = e.MaxHp;
                            e.Statuses.Clear();
                            HideEnemyOverheadBar(e);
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
                if (e.StasisShieldActive)
                {
                    e.StasisShieldTimer -= dt;
                    if (e.StasisShieldTimer <= 0f) e.StasisShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
                if (!IsFiniteVec3(ePos)) continue;
                Vector3 toHero = heroPos - ePos; toHero.y = 0f;
                float dist = toHero.magnitude;
                float aggro = e.Spec.IsFinalBoss ? 40f : 20f;

                if (!BossBuffWarningModalOverlay.IsAnyOpen
                    && !_isRewindingDeath
                    && !CutsceneVideoOverlayController.AnyPlaying
                    && e.Spec != null
                    && dist <= aggro + 8f
                    && BossBuffWarningRules.ShouldAutoTriggerForTarget(
                        e.Spec.IsFinalBoss,
                        e.Spec.IsMiniBoss,
                        e.Spec.IsHordeReinforcement)
                    && BossBuffWarningModalOverlay.TryShowForBoss(
                        _session,
                        e.Spec.SpawnId,
                        fallbackDisplayName: IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt,
                        fallbackLevel: e.Spec.Level,
                        isFinalBoss: e.Spec.IsFinalBoss,
                        isBossDefeated: false))
                {
                    HideLegacyTargetAndOverheadUi();
                    e.Animator?.SetMoving(false, 0f);
                    return;
                }

                // Malakor 3 Fases oficiais: 100% -> 65% -> 30% HP!
                if (e.Spec.IsFinalBoss && dist <= 40f)
                {
                    float frac = e.Hp / Mathf.Max(1f, e.MaxHp);
                    if (e.BossPhase == 1 && frac <= 0.65f)
                    {
                        e.BossPhase = 2;
                        e.StasisShieldActive = true;
                        e.StasisShieldTimer = 9f;
                        e.Attack *= 1.15f;
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "MALAKOR — FASE II (65%): NOITE ETERNA! ESCUDO DE ESTASE ATIVADO!",
                            "MALAKOR — PHASE II (65%): ETERNAL NIGHT! STASIS SHIELD ENGAGED!"), 4.8f);
                    }
                    else if (e.BossPhase == 2 && frac <= 0.30f)
                    {
                        e.BossPhase = 3;
                        e.Attack *= 1.22f;
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "MALAKOR — FASE III (30%): COLAPSO DA CONVERGENCIA! GOLPE FINAL!",
                            "MALAKOR — PHASE III (30%): CONVERGENCE COLLAPSE! STRIKE WITH ALL TEN HEROES!"), 5.0f);
                    }
                }

                if (e.TelegraphTimer > 0f)
                {
                    e.IsEngaged = e.Root.gameObject.activeInHierarchy;
                    e.Animator?.SetCombatAlert(true);
                    e.Animator?.SetMoving(false, 0f);
                    e.TelegraphTimer -= dt;
                    if (e.TelegraphTimer <= 0f)
                    {
                        EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
                        e.TelegraphRingGo = null;
                        if (dist <= e.TelegraphRadius)
                        {
                            float mult = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 2.25f : 1.85f) : 1.45f;
                            ApplyDamageToHero(Mathf.RoundToInt(e.Attack * mult), e.ActiveSkillName, e.ActiveSkillDamageKind, e);
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (dist <= aggro)
                {
                    e.IsEngaged = e.Root.gameObject.activeInHierarchy;
                    float bodyRadius = Mathf.Clamp(ResolveEnemyBodyRadius(e), 0.38f, 1.4f);
                    const float bodyHeight = 1.8f;
                    const float maxStepUp = 0.65f;

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    float range = e.Spec.IsFinalBoss ? 9.5f : 3.5f;
                    if (dist > range)
                    {
                        float spd = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 5.2f : 4.2f) : 4.8f;
                        float stepDist = IsFiniteFloat(dt) && dt > 0f ? spd * dt : 0f;
                        Vector3 desiredDir = dist > 0.0001f ? toHero / dist : Vector3.zero;
                        int preferredSide = 0;
                        _enemyDetourSides.TryGetValue(e.Root, out preferredSide);

                        _activeEnemyFromPos = ePos;
                        _activeEnemyHomePos = e.HomePos;
                        float maxLeash = aggro + 18f;
                        _activeEnemyMaxLeashSq = maxLeash * maxLeash;

                        _enemyMoveIgnoreScratch[0] = e.Root;
                        _enemyMoveIgnoreScratch[1] = _heroActor;

                        if (stepDist > 0.0001f
                            && desiredDir.sqrMagnitude > 0.0001f
                            && CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                ePos,
                                desiredDir,
                                stepDist,
                                bodyRadius,
                                bodyHeight,
                                maxStepUp,
                                ref preferredSide,
                                _enemyIsWalkableFn,
                                _enemySampleFloorFn,
                                out Vector3 outFeet,
                                out Vector3 outDirXZ,
                                _enemyMoveIgnoreScratch)
                            && IsFiniteVec3(outFeet))
                        {
                            _enemyDetourSides[e.Root] = preferredSide;
                            float stepDx = outFeet.x - ePos.x;
                            float stepDz = outFeet.z - ePos.z;
                            e.Root.position = outFeet;
                            if (stepDx * stepDx + stepDz * stepDz > 1e-6f)
                            {
                                moved = true;
                                moveSpd = spd;
                            }

                            Vector3 faceDir = new Vector3(outDirXZ.x, 0f, outDirXZ.z);
                            if (faceDir.sqrMagnitude > 0.0001f)
                                e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(faceDir.normalized, Vector3.up), 10f * dt);
                            else if (toHero.sqrMagnitude > 0.01f)
                                e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);
                        }
                        else
                        {
                            _enemyDetourSides[e.Root] = preferredSide;
                            if (toHero.sqrMagnitude > 0.01f)
                                e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);
                        }
                    }
                    else
                    {
                        if (toHero.sqrMagnitude > 0.01f)
                            e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);

                        e.AttackCooldown -= dt;
                        e.SkillCooldown -= dt;
                        if (e.SkillCooldown <= 0f)
                        {
                            e.SkillCooldown = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 4.4f : 5.8f) : 8.5f;
                            if (e.Spec.IsFinalBoss)
                            {
                                e.ActiveSkillName = e.BossPhase == 1 ? "SENTENCA DO SILENCIO"
                                    : (e.BossPhase == 2 ? "MARCA DA NOITE ETERNA" : "COLAPSO DA CONVERGENCIA");
                                e.TelegraphRadius = e.BossPhase >= 3 ? 10.5f : 8.2f;
                                e.TelegraphDuration = e.BossPhase >= 3 ? 1.05f : 1.25f;
                            }
                            else
                            {
                                e.ActiveSkillName = "ONDAS DE ESTASE";
                                e.TelegraphRadius = 5.4f;
                                e.TelegraphDuration = 0.95f;
                            }
                            e.TelegraphTimer = e.TelegraphDuration;
                            e.Animator?.PlaySkill(e.BossPhase >= 2);
                            Color c = e.BossPhase >= 3 ? new Color(1.00f, 0.30f, 0.42f, 0.50f) : new Color(0.84f, 0.48f, 1.00f, 0.48f);
                            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(e.Root.position, e.TelegraphRadius, c);
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.40f : 1.75f;
                            e.Animator?.PlayAttack();
                            ApplyDamageToHero(Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f)), null, DamagePopupKind.Cosmic, e);
                        }
                    }
                    ApplyEnemySiblingSeparation(e, bodyRadius, bodyHeight, maxStepUp, aggro, dt);
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.IsEngaged = false;
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }
        }

        private static bool IsFiniteFloat(float v)
            => !float.IsNaN(v) && !float.IsInfinity(v);

        private static bool IsFiniteVec3(Vector3 v)
            => IsFiniteFloat(v.x) && IsFiniteFloat(v.y) && IsFiniteFloat(v.z);

        private bool IsActiveEnemyWalkableXZ(float x, float z)
        {
            if (!IsFiniteFloat(x) || !IsFiniteFloat(z))
                return false;
            float fy = CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool ok);
            if (!ok || !IsFiniteFloat(fy))
                return false;
            if (Mathf.Abs(fy - _activeEnemyFromPos.y) > 2.8f)
                return false;
            float dx = x - _activeEnemyHomePos.x;
            float dy = fy - _activeEnemyHomePos.y;
            float dz = z - _activeEnemyHomePos.z;
            float nextHomeDistSq = dx * dx + dy * dy + dz * dz;
            if (nextHomeDistSq <= _activeEnemyMaxLeashSq)
                return true;
            float curHomeDistSq = (_activeEnemyFromPos - _activeEnemyHomePos).sqrMagnitude;
            return nextHomeDistSq < curHomeDistSq;
        }

        private float SampleActiveEnemyFloorY(float x, float z)
        {
            if (!IsFiniteFloat(x) || !IsFiniteFloat(z))
                return _activeEnemyFromPos.y;
            float fy = CoracaoAnuWorldData.SampleWalkableFloorY(x, z, out bool ok);
            return ok && IsFiniteFloat(fy) ? fy : _activeEnemyFromPos.y;
        }

        private void ApplyEnemySiblingSeparation(
            CoracaoAnuEnemyRuntime self,
            float selfRadius,
            float bodyHeight,
            float maxStepUp,
            float aggroRadius,
            float dt)
        {
            if (self == null || self.Root == null || !IsFiniteFloat(dt) || dt <= 0f) return;
            Vector3 curPos = self.Root.position;
            if (!IsFiniteVec3(curPos)) return;

            float pushX = 0f;
            float pushZ = 0f;
            int overlapCount = 0;

            _enemySeparationIgnoreScratch[0] = self.Root;
            _enemySeparationIgnoreScratch[1] = _heroActor;
            int ignoreIdx = 2;
            for (int k = 2; k < _enemySeparationIgnoreScratch.Length; k++)
                _enemySeparationIgnoreScratch[k] = null;

            for (int j = 0; j < _enemies.Count; j++)
            {
                var other = _enemies[j];
                if (other == null || other == self || !other.Alive || other.Root == null || !other.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 otherPos = other.Root.position;
                if (!IsFiniteVec3(otherPos))
                    continue;
                if (Mathf.Abs(otherPos.y - curPos.y) > 2.4f)
                    continue;
                float otherRadius = Mathf.Clamp(ResolveEnemyBodyRadius(other), 0.38f, 1.4f);
                float minDist = selfRadius + otherRadius;
                float dx = curPos.x - otherPos.x;
                float dz = curPos.z - otherPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq >= minDist * minDist)
                    continue;

                // Ignora apenas irmaos ja sobrepostos para nao auto-bloquear a separacao pelos seus HitColliders.
                if (ignoreIdx < _enemySeparationIgnoreScratch.Length)
                    _enemySeparationIgnoreScratch[ignoreIdx++] = other.Root;

                float dist = Mathf.Sqrt(distSq);
                float dirX;
                float dirZ;
                if (dist > 0.001f)
                {
                    dirX = dx / dist;
                    dirZ = dz / dist;
                }
                else
                {
                    int selfId = Unity67IdCompat.LegacyInstanceId(self.Root);
                    int otherId = Unity67IdCompat.LegacyInstanceId(other.Root);
                    float angle = ((selfId ^ otherId) & 15) * (Mathf.PI * 2f / 16f);
                    float sign = selfId < otherId ? -1f : 1f;
                    dirX = Mathf.Cos(angle) * sign;
                    dirZ = Mathf.Sin(angle) * sign;
                }

                float overlap = minDist - dist;
                pushX += dirX * overlap;
                pushZ += dirZ * overlap;
                overlapCount++;
            }

            if (overlapCount <= 0) return;

            float pushMag = Mathf.Sqrt(pushX * pushX + pushZ * pushZ);
            if (!IsFiniteFloat(pushMag) || pushMag <= 0.001f) return;

            float clampedDt = Mathf.Min(dt, 0.1f);
            float maxPush = Mathf.Min(pushMag * 0.5f, 2.2f * clampedDt);
            float candX = curPos.x + (pushX / pushMag) * maxPush;
            float candZ = curPos.z + (pushZ / pushMag) * maxPush;
            if (!IsFiniteFloat(candX) || !IsFiniteFloat(candZ)) return;

            float fy = CoracaoAnuWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || !IsFiniteFloat(fy))
                return;
            float dy = fy - curPos.y;
            if (dy > maxStepUp + 0.05f || dy < -(maxStepUp + 0.60f))
                return;

            float maxLeash = aggroRadius + 18f;
            float curHomeDistSq = (curPos - self.HomePos).sqrMagnitude;
            float candDx = candX - self.HomePos.x;
            float candDy = fy - self.HomePos.y;
            float candDz = candZ - self.HomePos.z;
            float candHomeDistSq = candDx * candDx + candDy * candDy + candDz * candDz;
            if (candHomeDistSq > maxLeash * maxLeash && candHomeDistSq > curHomeDistSq)
                return;

            Vector3 candPos = new Vector3(candX, fy, candZ);
            if (CharacterCollisionSweep.IsBlockedAt(candPos, fy, selfRadius, bodyHeight, maxStepUp, _enemySeparationIgnoreScratch))
                return;

            self.Root.position = candPos;
        }

        private void PruneStaleEnemyDetourSides()
        {
            if (_enemyDetourSides.Count == 0) return;
            _staleDetourKeysScratch.Clear();
            foreach (var kv in _enemyDetourSides)
            {
                if (kv.Key == null)
                    _staleDetourKeysScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleDetourKeysScratch.Count; i++)
                _enemyDetourSides.Remove(_staleDetourKeysScratch[i]);
        }

        private void DealDamageToEnemy(CoracaoAnuEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.StasisShieldActive ? rawDmg * 0.55f : rawDmg;
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(dmg));
            e.Hp = Mathf.Max(0f, e.Hp - finalDmg);
            Vector3 popPos = (e.Root != null ? e.Root.position : _heroActor.position) + Vector3.up * (e.Spec.VisualHeightMeters + 0.35f);
            FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
            if (!string.IsNullOrEmpty(skillTag))
                FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            if (e.Hp <= 0f) OnEnemyDefeated(e);
            else
            {
                e.IsEngaged = true;
                e.Animator?.PlayHit();
            }
        }

        private void OnEnemyDefeated(CoracaoAnuEnemyRuntime e)
        {
            e.Alive = false;
            e.IsEngaged = false;
            e.TelegraphTimer = 0f;
            e.ActiveSkillName = "";
            EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
            e.TelegraphRingGo = null;
            HideEnemyOverheadBar(e);

            Vector3 deathPos = e.Root != null ? e.Root.position : _heroActor.position;
            if (e.HitCollider != null) e.HitCollider.enabled = false;
            e.Animator?.PlayDeath();
            if (e.Root != null) e.DeathHideTimer = DeathAnimHideDelaySeconds;

            float respawn = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);
            e.RespawnTimer = e.Spec.IsHordeReinforcement ? -1f : respawn;

            if (e.Spec.IsHordeReinforcement && !HasAliveDilemmaWaveEnemies())
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "✦ Horda do dilema derrotada! Altar da Borboleta e extracao liberados.",
                    "✦ Dilemma horde cleared! Butterfly Altar and extraction unlocked."), 4.6f);
            }

            if (e.Spec.IsFinalBoss)
            {
                _progress.MalakorDefeated = true;
                if (_session?.Inventory != null && _session.Inventory.GetCount(CoracaoAnuIds.BossUniqueItemId) <= 0)
                {
                    if (!_session.Inventory.TryAddItemWithReason(CoracaoAnuIds.BossUniqueItemId, 1, out _))
                    {
                        WorldLootDropManager.EnsureForScene(gameObject.scene)?.SpawnMonsterLootDrops(
                            deathPos, 0,
                            new[] { new RolledDropResult { ItemId = CoracaoAnuIds.BossUniqueItemId, Quantity = 1, RarityTier = EquipmentRarityTier.BossUnique } },
                            (p, unused) => CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out _),
                            p => { CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; });
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "Inventario cheio! Reliquia de Malakor caiu no chao — colete com [F]!",
                            "Inventory full! Malakor's unique relic dropped on the ground — press [F]!"), 5.5f);
                    }
                }
                if (_world?.ButterflyAltarRoot != null) _world.ButterflyAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(CoracaoAnuDialogueCatalog.GetMalakorFinalBreath(IsEnglish), 5.6f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                if (AutoAttackToggleState.Enabled && _heroActor != null && !HasAnyAliveSelectedDriveTarget())
                    TryAcquireBestAutoAttackTarget(EnsureCombatService(), _heroActor.position, AutoAttackToggleRules.AggroRadiusMeters);
            }
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private void ApplyDamageToHero(int rawDmg, string label, DamagePopupKind popupKind = DamagePopupKind.IncomingEnemyDamage, CoracaoAnuEnemyRuntime attacker = null)
        {
            if (InvulnerabilityGuard.IsInvulnerable) return;
            if (_heroUnit == null || _isRewindingDeath) return;
            _combatService?.NotifyHeroDamaged();
            int mit = Mathf.Max(1, rawDmg - Mathf.RoundToInt(_heroUnit.EffectiveDef * 0.25f));
            _heroUnit.CurrentHp = Mathf.Max(0, _heroUnit.CurrentHp - mit);
            if (mit > 0) _session?.NotifyHeroDamagedAndRollMountKnockOff(mit, Mathf.Max(1, _heroUnit.MaxHp), allowKnockOff: _heroUnit.CurrentHp > 0);
            if (_heroActor != null)
            {
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, mit, DamagePopupKind.IncomingEnemyDamage);
                if (!string.IsNullOrEmpty(label))
                    FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, label);
            }

            if (_heroUnit.CurrentHp > 0
                && AutoAttackToggleState.Enabled
                && _heroActor != null
                && (_selectedEnemy == null || !_selectedEnemy.Alive)
                && !HasAnyAliveSelectedDriveTarget())
            {
                var svc = EnsureCombatService();
                Vector3 heroPos = _heroActor.position;
                Vector2 heroXZ = new Vector2(heroPos.x, heroPos.z);
                CoracaoAnuEnemyRuntime retaliate = null;
                if (attacker != null
                    && attacker.Alive
                    && attacker.Root != null
                    && attacker.Root.gameObject.activeInHierarchy)
                {
                    Vector3 ap = attacker.Root.position;
                    float atkSurf = AutoCombatRules.SurfaceDistance(heroXZ, new Vector2(ap.x, ap.z), ResolveEnemyBodyRadius(attacker));
                    if (atkSurf <= AutoAttackToggleRules.LeashMeters
                        && AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, ap.y)
                        && svc.IsPlanetTargetValidForAutoAttack(attacker, AutoAttackToggleRules.LeashMeters)
                        && CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, ap, _heroActor, attacker.Root))
                    {
                        retaliate = attacker;
                    }
                }
                if (retaliate != null)
                {
                    _selectedEnemy = retaliate;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
                else
                {
                    TryAcquireBestAutoAttackTarget(svc, heroPos, AutoAttackToggleRules.LeashMeters);
                }
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0) TriggerCoracaoAnuDeathRewind();
        }

        private void TriggerCoracaoAnuDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            ClearAllSelectedTargets();
            ClearHeroAndSquadStatuses();
            EnsureCombatService().HandleHeroDeathRewind();
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearDriveProxyStatuses();
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out _, out _);

            TimeLoopRewindOverlay.Play(PlanetDiscover.Core.LocalizationCatalog.T(
                "Derrotado no Coracao de ANU — Retornando ao ultimo Checkpoint...",
                "Defeated in the Heart of ANU — Returning to the last Checkpoint..."), midRestore: () =>
            {
                _isRewindingDeath = false;
                ClearAllSelectedTargets();
                ClearHeroAndSquadStatuses();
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
                float rx = CoracaoAnuWorldData.DefaultSpawnX;
                float rz = CoracaoAnuWorldData.DefaultSpawnZ;
                if (_progress.ActivatedCheckpoints.Contains(CoracaoAnuIds.Checkpoint02ConvergenceThrone))
                {
                    bool foundCp02 = false;
                    if (_world != null)
                    {
                        for (int i = 0; i < _world.Interactables.Count; i++)
                        {
                            var st = _world.Interactables[i];
                            if (st != null && string.Equals(st.InteractRefId, CoracaoAnuIds.Checkpoint02ConvergenceThrone, StringComparison.OrdinalIgnoreCase))
                            {
                                rx = st.transform.position.x;
                                rz = st.transform.position.z;
                                foundCp02 = true;
                                break;
                            }
                        }
                    }
                    if (!foundCp02) { rx = -30f; rz = 198f; }
                }
                _floorY = CoracaoAnuWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                _hasMoveTarget = false;
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(CoracaoAnuEnemyRuntime e)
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
            if (ShouldHideCombatTargetOverlays || _heroActor == null)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            // Equivalent of planetaryOwnsHeader when a DriveBoss / DriveMonster owns the target header.
            bool driveOwnsHeader = HasAnyAliveSelectedDriveTarget();
            if (driveOwnsHeader)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            if (_targetHeader != null)
            {
                var shown = (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null
                    && _selectedEnemy.Root.gameObject.activeInHierarchy && _selectedEnemy.Spec != null)
                    ? _selectedEnemy
                    : FindNearestCombatEnemy(_heroActor.position, 18f);
                if (shown == null || !shown.Alive || shown.Root == null
                    || !shown.Root.gameObject.activeInHierarchy || shown.Spec == null)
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
                        _heroUnit != null ? _heroUnit.Level : 100,
                        heroPct, shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null, showCast ? (Color?)new Color(1.00f, 0.80f, 0.30f) : null, IsEnglish);
                }
            }

            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null
                && _selectedEnemy.Root.gameObject.activeInHierarchy && _selectedEnemy.Spec != null)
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
                var g = new GameObject("CoracaoAnu_OverheadEnemyBars", typeof(RectTransform));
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

            _overheadLayoutScratch.Clear();
            _overheadBarEnemiesScratch.Clear();
            float canvasScale = (_hudCanvas != null && _hudCanvas.scaleFactor > 0.01f) ? _hudCanvas.scaleFactor : 1f;
            float viewW = Screen.width;
            float viewH = Screen.height;
            bool heroUnavailableOrMenuOpen = ShouldHideCombatTargetOverlays;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy || e.Spec == null)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isSelected = ReferenceEquals(e, _selectedEnemy) && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                if (isSelected)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool isDamaged = e.Hp < e.MaxHp;
                bool isInCombat = e.IsEngaged || e.TelegraphTimer > 0.01f;
                float showBarTimer = isDamaged ? 1f : 0f;
                bool isTargeted = ReferenceEquals(e, _selectedEnemy);
                bool showBar = EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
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
                Vector3 wp = e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f);
                Vector3 sp = MainCamera.WorldToScreenPoint(wp);
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(
                        sp.x, sp.y, sp.z, viewW, viewH,
                        marginPx: 0f,
                        minDepth: EnemyCombatBarRules.DefaultOverheadMinDepth,
                        maxDepth: EnemyCombatBarRules.DefaultOverheadMaxDepth))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                bool showNameplate = EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat || isDamaged, false, isTargeted);
                float baseHalfW = (e.OverheadStyled != null && e.OverheadStyled.BaseBarWidth > 1f)
                    ? e.OverheadStyled.MeasuredHalfWidth(showNameplate)
                    : (rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f));
                _overheadBarEnemiesScratch.Add(e);
                _overheadLayoutScratch.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = baseHalfW * canvasScale,
                    ExtentUp = (showNameplate ? 27f : 8f) * canvasScale,
                    ExtentDown = 7f * canvasScale,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, isInCombat || isDamaged, dist),
                    ShowNameplate = showNameplate,
                    Visible = true
                });
            }

            if (_overheadLayoutScratch.Count > 0)
            {
                Rect safeRect = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(viewW, viewH);
                bool hasObs = WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect obsRect);
                EnemyOverheadBarStyleAndLayout.ResolveLayout(_overheadLayoutScratch, safeRect, hasObs, obsRect);
                for (int i = 0; i < _overheadBarEnemiesScratch.Count; i++)
                {
                    var e = _overheadBarEnemiesScratch[i];
                    var item = _overheadLayoutScratch[i];
                    if (!item.Visible)
                    {
                        HideEnemyOverheadBar(e);
                        continue;
                    }
                    var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                    if (e.OverheadRoot == null)
                    {
                        var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank);
                        e.OverheadStyled = styled;
                        e.OverheadRoot = styled.RootRt;
                    }
                    if (!e.OverheadRoot.gameObject.activeSelf)
                        e.OverheadRoot.gameObject.SetActive(true);
                    e.OverheadRoot.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                    string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                    bool inCombatOrDamaged = e.IsEngaged || e.TelegraphTimer > 0.01f || e.Hp < e.MaxHp;
                    e.OverheadStyled?.ApplyState(
                        e,
                        dName,
                        e.Spec.Level,
                        false,
                        e.Hp / Mathf.Max(1f, e.MaxHp),
                        Time.deltaTime,
                        rank,
                        inCombatOrDamaged,
                        false,
                        item.ShowNameplate);
                }
            }
        }

        private CoracaoAnuEnemyRuntime FindEnemyByTransform(Transform hit)
        {
            if (hit == null) return null;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i].Root != null && (hit == _enemies[i].Root || hit.IsChildOf(_enemies[i].Root))) return _enemies[i];
            return null;
        }

        private static float ResolveEnemyBodyRadius(CoracaoAnuEnemyRuntime e)
            => (e != null && e.Spec != null) ? Mathf.Max(0.45f, e.Spec.VisualHeightMeters * 0.25f) : 0.45f;

        private float ResolveHeroBasicAttackRange()
        {
            string fallbackWeaponPath = (_heroRig != null && _heroRig.WeaponController != null)
                ? _heroRig.WeaponController.ActiveRightModelPath
                : null;
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, fallbackWeaponPath);
            if (profile == null) return 3.6f;
            return Mathf.Clamp(profile.IsRanged ? profile.ReachMeters : 3.6f, 3.6f, 7.5f);
        }

        private CoracaoAnuEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            CoracaoAnuEnemyRuntime best = null;
            float bestDist = float.MaxValue;
            Vector2 posXZ = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                float surf = AutoCombatRules.SurfaceDistance(posXZ, new Vector2(ep.x, ep.z), ResolveEnemyBodyRadius(e));
                if (surf > maxDist || surf >= bestDist) continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(e, maxDist)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, e.Root)) continue;
                bestDist = surf;
                best = e;
            }
            return best;
        }

        private CoracaoAnuEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            CoracaoAnuEnemyRuntime best = null; float bestD = maxDist;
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

        private CoracaoAnuEnemyRuntime FindNearestCombatEnemy(Vector3 pos, float maxDist)
        {
            CoracaoAnuEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy || e.Spec == null) continue;
                bool engagedOrDamaged = e.IsEngaged || e.TelegraphTimer > 0.01f || e.Hp < e.MaxHp;
                if (!engagedOrDamaged) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, e.Root.position.y)) continue;
                float d = Vector3.Distance(pos, e.Root.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private static void NormalizeEnemyVisualHeight(GameObject inst, float targetHeight)
        {
            Bounds combined = default; bool has = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { combined = r.bounds; has = true; } else combined.Encapsulate(r.bounds);
            }
            if (!has || combined.size.y < 0.05f) return;
            inst.transform.localScale = Vector3.one * Mathf.Clamp(targetHeight / combined.size.y, 0.05f, 25f);
            has = false;
            foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                if (!has) { combined = r.bounds; has = true; } else combined.Encapsulate(r.bounds);
            }
            if (has && inst.transform.parent != null)
                inst.transform.localPosition += new Vector3(0f, inst.transform.parent.position.y - combined.min.y, 0f);
        }

        private sealed class DriveBossCombatProxy : IWorldCombatTarget
        {
            public DriveBossRuntimeDirector Director;
            public string BossId = "";
            public DriveBossDef Def;
            public Vector3 Pos;
            public float HitRadius;
            public Transform BossRoot;
            public bool IsEnglish;
            public readonly List<ActiveStatusEffect> StatusList = new List<ActiveStatusEffect>();

            string IWorldCombatTarget.SpawnId => BossId;
            string IWorldCombatTarget.SpeciesId => BossId;
            string IWorldCombatTarget.DisplayName => Def != null ? Def.GetName(IsEnglish) : BossId;
            int IWorldCombatTarget.Level => Def != null ? Def.Level : 98;
            bool IWorldCombatTarget.IsMiniBoss => Def != null && !Def.IsPhaseFinalBoss;
            bool IWorldCombatTarget.IsFinalBoss => Def != null && Def.IsPhaseFinalBoss;
            bool IWorldCombatTarget.IsBoss => true;
            MonsterCombatRank IWorldCombatTarget.Rank => (Def != null && Def.IsPhaseFinalBoss) ? MonsterCombatRank.UniqueBoss : MonsterCombatRank.General;
            bool IWorldCombatTarget.Alive { get => Director != null && Director.IsBossAlive(BossId); set { } }
            float IWorldCombatTarget.Hp { get => Director != null && Director.IsBossAlive(BossId) ? 1f : 0f; set { } }
            float IWorldCombatTarget.MaxHp => Def != null ? Def.MaxHp : 1f;
            float IWorldCombatTarget.Defense => Def != null ? Def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 3.2f;
            int IWorldCombatTarget.BossPhase { get => 1; set { } }
            Vector3 IWorldCombatTarget.WorldPosition => (BossRoot != null && BossRoot.gameObject.activeInHierarchy) ? BossRoot.position : Pos;
            Vector3 IWorldCombatTarget.HomePosition => (BossRoot != null && BossRoot.gameObject.activeInHierarchy) ? BossRoot.position : Pos;
            Transform IWorldCombatTarget.Transform => (BossRoot != null && BossRoot.gameObject.activeInHierarchy) ? BossRoot : null;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => StatusList;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (Director == null || string.IsNullOrEmpty(BossId) || rawDamage <= 0) return;
                if (!Director.IsBossAlive(BossId)) return;
                Vector3 hitPos = (BossRoot != null && BossRoot.gameObject.activeInHierarchy) ? BossRoot.position : Pos;
                Director.RegisterExternalDamage(BossId, rawDamage);
                float height = Def != null ? Def.ScaleMeters : 3.2f;
                Vector3 popPos = hitPos + Vector3.up * (height + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, rawDamage, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                StatusList.Clear();
            }
        }

        private static float ComputeHorizontalSurfaceDistance(Vector3 fromPos, Vector3 targetPos, float targetRadius)
            => AutoCombatRules.SurfaceDistance(
                new Vector2(fromPos.x, fromPos.z),
                new Vector2(targetPos.x, targetPos.z),
                Mathf.Max(0.45f, targetRadius));

        private static float ComputeDriveBossHitRadius(DriveBossDef def)
        {
            float scaleMeters = (def != null && def.ScaleMeters > 0.5f) ? def.ScaleMeters : 3.2f;
            return Mathf.Clamp(scaleMeters * 0.42f, 0.9f, 4.0f);
        }

        private static float ComputeDriveMonsterHitRadius(DriveMonsterDef def)
        {
            float scaleMeters = (def != null && def.ScaleMeters > 0.4f) ? def.ScaleMeters : 2.1f;
            return Mathf.Clamp(scaleMeters * 0.44f, 0.65f, 3.0f);
        }

        private IWorldCombatTarget ResolveActiveSelectedCombatTarget()
        {
            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                return _selectedEnemy;
            if (HasAliveSelectedDriveBoss()
                && TryResolveDriveBossProxyById(_selectedDriveBossId, out var dbProxy, out _))
                return dbProxy;
            if (HasAliveSelectedDriveMonster()
                && TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var dmProxy, out _))
                return dmProxy;
            return null;
        }

        private bool TryAcquireBestAutoAttackTarget(UnifiedWorldCombatService svc, Vector3 heroPos, float maxDist)
        {
            if (maxDist <= 0f) return false;

            CoracaoAnuEnemyRuntime bestLegacy = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            float bestSurf = float.MaxValue;
            string bestDbId = "";
            string bestDmId = "";

            if (bestLegacy != null && bestLegacy.Root != null)
                bestSurf = ComputeHorizontalSurfaceDistance(heroPos, bestLegacy.Root.position, ResolveEnemyBodyRadius(bestLegacy));

            if (TryFindBestDriveBossCandidate(svc, heroPos, maxDist, checkLos: true, out var dbProxy, out Vector3 dbPos))
            {
                float dbSurf = ComputeHorizontalSurfaceDistance(heroPos, dbPos, dbProxy.HitRadius);
                if (dbSurf < bestSurf)
                {
                    bestLegacy = null;
                    bestDbId = dbProxy.BossId;
                    bestDmId = "";
                    bestSurf = dbSurf;
                }
            }

            if (TryFindBestDriveMonsterCandidate(svc, heroPos, maxDist, checkLos: true, out var dmProxy, out Vector3 dmPos))
            {
                float dmSurf = ComputeHorizontalSurfaceDistance(heroPos, dmPos, dmProxy.HitRadius);
                if (dmSurf < bestSurf)
                {
                    bestLegacy = null;
                    bestDbId = "";
                    bestDmId = dmProxy.MonsterId;
                    bestSurf = dmSurf;
                }
            }

            if (bestLegacy != null)
            {
                _selectedEnemy = bestLegacy;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
                return true;
            }
            if (!string.IsNullOrEmpty(bestDbId))
            {
                _selectedEnemy = null;
                _selectedDriveBossId = bestDbId;
                _selectedDriveMonsterId = "";
                return true;
            }
            if (!string.IsNullOrEmpty(bestDmId))
            {
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = bestDmId;
                return true;
            }
            return false;
        }

        private void InitializeDriveBossDirector()
        {
            float ay = CoracaoAnuWorldData.SampleWalkableFloorY(DriveBossAnchorX, DriveBossAnchorZ, out _);
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.CoracaoAnu,
                transform,
                new Vector3(DriveBossAnchorX, ay, DriveBossAnchorZ),
                p =>
                {
                    float y = CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    return new Vector3(p.x, ok ? y : p.y, p.z);
                },
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private void ApplyDriveBossDamageToHero(float rawDamage, string label)
        {
            if (float.IsNaN(rawDamage) || float.IsInfinity(rawDamage) || rawDamage <= 0f) return;
            if (_heroUnit == null || _heroActor == null || _isRewindingDeath) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(rawDamage)), label, DamagePopupKind.IncomingEnemyDamage);
        }

        private Transform FindDriveBossTransform(string bossId)
        {
            if (_driveBossDirector == null || string.IsNullOrEmpty(bossId)) return null;
            Transform roster = _driveBossDirector.transform.Find("DriveBosses_Roster");
            if (roster == null) return null;
            Transform bossTf = roster.Find("DB_Boss_" + bossId);
            return (bossTf != null && bossTf.gameObject.activeInHierarchy) ? bossTf : null;
        }

        private bool TryResolveClickedDriveBoss(Transform hit, out string bossId, out Vector3 worldPos)
        {
            bossId = string.Empty;
            worldPos = Vector3.zero;
            if (hit == null || _driveBossDirector == null) return false;
            Transform roster = _driveBossDirector.transform.Find("DriveBosses_Roster");
            if (roster == null || !hit.IsChildOf(roster)) return false;

            Transform bossTf = hit;
            while (bossTf != null && bossTf.parent != roster)
                bossTf = bossTf.parent;
            if (bossTf == null || !bossTf.gameObject.activeInHierarchy) return false;

            const string prefix = "DB_Boss_";
            string objName = bossTf.name;
            if (!objName.StartsWith(prefix, StringComparison.Ordinal) || objName.Length <= prefix.Length)
                return false;

            string parsedId = objName.Substring(prefix.Length);
            if (!_driveBossDirector.IsBossAlive(parsedId)) return false;

            bossId = parsedId;
            worldPos = bossTf.position;
            return true;
        }

        private void AppendAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (output == null || _driveBossDirector == null) return;
            IReadOnlyList<DriveBossDef> defs = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.CoracaoAnu);
            if (defs == null) return;
            for (int i = 0; i < defs.Count; i++)
            {
                DriveBossDef def = defs[i];
                if (def == null || string.IsNullOrEmpty(def.BossId)) continue;
                if (!_driveBossDirector.IsBossAlive(def.BossId)) continue;
                Transform bossTf = FindDriveBossTransform(def.BossId);
                if (bossTf == null) continue;
                output.Add(GetOrCreateDriveBossProxy(def.BossId, bossTf.position, ComputeDriveBossHitRadius(def), bossTf));
            }
        }

        private bool TryResolveDriveBossProxyById(string bossId, out DriveBossCombatProxy proxy, out Vector3 worldPos)
        {
            proxy = null;
            worldPos = Vector3.zero;
            if (_driveBossDirector == null || string.IsNullOrEmpty(bossId)) return false;
            if (!_driveBossDirector.IsBossAlive(bossId)) return false;
            Transform bossTf = FindDriveBossTransform(bossId);
            if (bossTf == null) return false;
            DriveBossDef def = DriveBossPackCatalog.FindById(bossId);
            worldPos = bossTf.position;
            proxy = GetOrCreateDriveBossProxy(bossId, worldPos, ComputeDriveBossHitRadius(def), bossTf);
            return true;
        }

        private DriveBossCombatProxy GetOrCreateDriveBossProxy(string bossId, Vector3 worldPos, float hitRadius, Transform bossRoot)
        {
            for (int i = 0; i < _driveBossProxies.Count; i++)
            {
                var existing = _driveBossProxies[i];
                if (existing != null && string.Equals(existing.BossId, bossId, StringComparison.OrdinalIgnoreCase))
                {
                    existing.Director = _driveBossDirector;
                    existing.Pos = worldPos;
                    existing.HitRadius = hitRadius;
                    existing.BossRoot = bossRoot;
                    existing.IsEnglish = IsEnglish;
                    return existing;
                }
            }
            var proxy = new DriveBossCombatProxy
            {
                Director = _driveBossDirector,
                BossId = bossId,
                Def = DriveBossPackCatalog.FindById(bossId),
                Pos = worldPos,
                HitRadius = hitRadius,
                BossRoot = bossRoot,
                IsEnglish = IsEnglish
            };
            _driveBossProxies.Add(proxy);
            return proxy;
        }

        private bool TryFindBestDriveBossCandidate(
            UnifiedWorldCombatService svc,
            Vector3 heroPos,
            float maxRange,
            bool checkLos,
            out DriveBossCombatProxy proxy,
            out Vector3 worldPos)
        {
            proxy = null;
            worldPos = Vector3.zero;
            if (_driveBossDirector == null || maxRange <= 0f) return false;
            if (!_driveBossDirector.TryGetNearestAliveBoss(heroPos, maxRange + 4.0f, out string bossId, out Vector3 dbPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dbPos.y))
                return false;
            if (ComputeHorizontalSurfaceDistance(heroPos, dbPos, hitRadius) > maxRange)
                return false;

            Transform bossTf = FindDriveBossTransform(bossId);
            if (bossTf == null) return false;
            if (checkLos && !CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dbPos, _heroActor, bossTf))
                return false;

            proxy = GetOrCreateDriveBossProxy(bossId, dbPos, hitRadius, bossTf);
            worldPos = dbPos;
            return true;
        }

        private bool TryTickSelectedDriveBossAutoAttack(
            UnifiedWorldCombatService svc,
            float dt,
            float attackRange,
            ref Vector3 moveTargetPos,
            ref bool hasMoveTarget)
        {
            if (svc == null || _heroActor == null || !HasAliveSelectedDriveBoss()) return false;
            if (!TryResolveDriveBossProxyById(_selectedDriveBossId, out var dbProxy, out Vector3 dbPos))
            {
                _selectedDriveBossId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                return false;
            }
            Vector3 heroPos = _heroActor.position;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dbPos.y)
                || ComputeHorizontalSurfaceDistance(heroPos, dbPos, dbProxy.HitRadius) > AutoAttackToggleRules.LeashMeters)
            {
                _selectedDriveBossId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                return false;
            }
            return TickDriveTargetChaseOrAttack(svc, dbProxy, dbPos, dbProxy.HitRadius, dbProxy.BossRoot, dt, attackRange, ref moveTargetPos, ref hasMoveTarget, clearOnStuck: () => _selectedDriveBossId = "");
        }

        private bool TickDriveTargetChaseOrAttack(
            UnifiedWorldCombatService svc,
            IWorldCombatTarget target,
            Vector3 targetPos,
            float targetHitRadius,
            Transform targetTf,
            float dt,
            float attackRange,
            ref Vector3 moveTargetPos,
            ref bool hasMoveTarget,
            Action clearOnStuck)
        {
            Vector3 heroPos = _heroActor.position;
            Vector3 toTarget = targetPos - heroPos;
            toTarget.y = 0f;
            float surfDist = ComputeHorizontalSurfaceDistance(heroPos, targetPos, targetHitRadius);
            if (surfDist > attackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(target, dt, ref moveTargetPos, ref hasMoveTarget))
                {
                    clearOnStuck?.Invoke();
                    return false;
                }
                Vector3 goal = targetPos;
                if (targetTf != null && !CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, targetPos, _heroActor, targetTf))
                {
                    Vector3 detourDir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                        heroPos,
                        targetPos,
                        lookaheadMeters: 2.5f,
                        ref _autoChaseDetourSide,
                        isPointBlocked: p =>
                        {
                            float py = CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                            return !ok || Mathf.Abs(py - _floorY) > 2.8f;
                        },
                        ignoreRootA: _heroActor,
                        ignoreRootB: targetTf);
                    if (detourDir.sqrMagnitude > 0.001f)
                    {
                        Vector3 cand = heroPos + detourDir * 2.5f;
                        cand.y = CoracaoAnuWorldData.SampleWalkableFloorY(cand.x, cand.z, out _);
                        goal = cand;
                    }
                }
                svc.SetPlanetAutoMoveGoal(goal, ref moveTargetPos, ref hasMoveTarget);
                return true;
            }

            svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
            if (toTarget.sqrMagnitude > 0.01f)
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toTarget.normalized, Vector3.up), 14f * dt);
            if (svc.BasicAttackCooldown <= 0f)
                svc.ExecuteBasicAttack(target);
            return true;
        }

        private sealed class DriveMonsterCombatProxy : IWorldCombatTarget
        {
            public DriveMonsterFieldDirector Director;
            public string MonsterId = "";
            public DriveMonsterDef Def;
            public Vector3 Pos;
            public float HitRadius;
            public Transform MonsterRoot;
            public bool IsEnglish;
            public readonly List<ActiveStatusEffect> StatusList = new List<ActiveStatusEffect>();

            string IWorldCombatTarget.SpawnId => MonsterId;
            string IWorldCombatTarget.SpeciesId => MonsterId;
            string IWorldCombatTarget.DisplayName => Def != null ? Def.GetName(IsEnglish) : MonsterId;
            int IWorldCombatTarget.Level => (Director != null && Director.TryGetMonsterLevel(MonsterId, out int dLv)) ? dLv : (Def != null ? Def.Level : 97);
            bool IWorldCombatTarget.IsMiniBoss => false;
            bool IWorldCombatTarget.IsFinalBoss => false;
            bool IWorldCombatTarget.IsBoss => false;
            MonsterCombatRank IWorldCombatTarget.Rank => MonsterCombatRank.Soldier;
            bool IWorldCombatTarget.Alive { get => Director != null && Director.IsMonsterAlive(MonsterId); set { } }
            float IWorldCombatTarget.Hp { get => Director != null && Director.IsMonsterAlive(MonsterId) ? 1f : 0f; set { } }
            float IWorldCombatTarget.MaxHp => Def != null ? Def.MaxHp : 1f;
            float IWorldCombatTarget.Defense => Def != null ? Def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 2.1f;
            int IWorldCombatTarget.BossPhase { get => 1; set { } }
            Vector3 IWorldCombatTarget.WorldPosition => (MonsterRoot != null && MonsterRoot.gameObject.activeInHierarchy) ? MonsterRoot.position : Pos;
            Vector3 IWorldCombatTarget.HomePosition => (MonsterRoot != null && MonsterRoot.gameObject.activeInHierarchy) ? MonsterRoot.position : Pos;
            Transform IWorldCombatTarget.Transform => (MonsterRoot != null && MonsterRoot.gameObject.activeInHierarchy) ? MonsterRoot : null;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => StatusList;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (Director == null || string.IsNullOrEmpty(MonsterId) || rawDamage <= 0) return;
                if (!Director.IsMonsterAlive(MonsterId)) return;
                Vector3 hitPos = (MonsterRoot != null && MonsterRoot.gameObject.activeInHierarchy) ? MonsterRoot.position : Pos;
                Director.RegisterExternalDamage(MonsterId, rawDamage);
                float height = Def != null ? Def.ScaleMeters : 2.1f;
                Vector3 popPos = hitPos + Vector3.up * (height + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, rawDamage, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                StatusList.Clear();
            }
        }

        private void InitializeDriveMonsterDirector()
        {
            float ay = CoracaoAnuWorldData.SampleWalkableFloorY(DriveMonsterAnchorX, DriveMonsterAnchorZ, out _);
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.CoracaoAnu,
                transform,
                new Vector3(DriveMonsterAnchorX, ay, DriveMonsterAnchorZ),
                p =>
                {
                    float y = CoracaoAnuWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    return new Vector3(p.x, ok ? y : p.y, p.z);
                },
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveMonsterDamageToHero,
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private void ApplyDriveMonsterDamageToHero(float rawDamage, string label)
        {
            if (float.IsNaN(rawDamage) || float.IsInfinity(rawDamage) || rawDamage <= 0f) return;
            if (_heroUnit == null || _heroActor == null || _isRewindingDeath) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(rawDamage)), label, DamagePopupKind.IncomingEnemyDamage);
        }

        private static bool TryExtractDriveMonsterIdFromSlotName(string slotName, out string monsterId)
        {
            monsterId = string.Empty;
            const string prefix = "DM_Slot";
            if (string.IsNullOrEmpty(slotName) || !slotName.StartsWith(prefix, StringComparison.Ordinal))
                return false;
            int digitsStart = prefix.Length;
            int underscore = slotName.IndexOf('_', digitsStart);
            if (underscore <= digitsStart || underscore + 1 >= slotName.Length)
                return false;
            for (int i = digitsStart; i < underscore; i++)
            {
                char c = slotName[i];
                if (c < '0' || c > '9')
                    return false;
            }
            monsterId = slotName.Substring(underscore + 1);
            return !string.IsNullOrEmpty(monsterId);
        }

        private Transform FindDriveMonsterTransform(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId)) return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return null;
            for (int i = roster.childCount - 1; i >= 0; i--)
            {
                Transform child = roster.GetChild(i);
                if (child == null || !child.gameObject.activeInHierarchy) continue;
                if (TryExtractDriveMonsterIdFromSlotName(child.name, out string parsedId)
                    && string.Equals(parsedId, monsterId, StringComparison.OrdinalIgnoreCase))
                    return child;
            }
            return null;
        }

        private bool TryResolveClickedDriveMonster(Transform hit, out string monsterId, out Vector3 worldPos)
        {
            monsterId = string.Empty;
            worldPos = Vector3.zero;
            if (hit == null || _driveMonsterDirector == null) return false;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null || !hit.IsChildOf(roster)) return false;

            Transform slotTf = hit;
            while (slotTf != null && slotTf.parent != roster)
                slotTf = slotTf.parent;
            if (slotTf == null || !slotTf.gameObject.activeInHierarchy) return false;

            if (!TryExtractDriveMonsterIdFromSlotName(slotTf.name, out string parsedId)) return false;
            if (!_driveMonsterDirector.IsMonsterAlive(parsedId)) return false;

            monsterId = parsedId;
            worldPos = slotTf.position;
            return true;
        }

        private void AppendAliveDriveMonsterTargets(List<IWorldCombatTarget> output)
        {
            if (output == null || _driveMonsterDirector == null) return;
            IReadOnlyList<DriveMonsterDef> defs = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.CoracaoAnu);
            if (defs == null) return;
            for (int i = 0; i < defs.Count; i++)
            {
                DriveMonsterDef def = defs[i];
                if (def == null || string.IsNullOrEmpty(def.MonsterId)) continue;
                if (!_driveMonsterDirector.IsMonsterAlive(def.MonsterId)) continue;
                Transform monsterTf = FindDriveMonsterTransform(def.MonsterId);
                if (monsterTf == null) continue;
                output.Add(GetOrCreateDriveMonsterProxy(def.MonsterId, monsterTf.position, ComputeDriveMonsterHitRadius(def), monsterTf));
            }
        }

        private bool TryResolveDriveMonsterProxyById(string monsterId, out DriveMonsterCombatProxy proxy, out Vector3 worldPos)
        {
            proxy = null;
            worldPos = Vector3.zero;
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId)) return false;
            if (!_driveMonsterDirector.IsMonsterAlive(monsterId)) return false;
            Transform monsterTf = FindDriveMonsterTransform(monsterId);
            if (monsterTf == null) return false;
            DriveMonsterDef def = DriveMonsterPackCatalog.FindById(monsterId);
            worldPos = monsterTf.position;
            proxy = GetOrCreateDriveMonsterProxy(monsterId, worldPos, ComputeDriveMonsterHitRadius(def), monsterTf);
            return true;
        }

        private DriveMonsterCombatProxy GetOrCreateDriveMonsterProxy(string monsterId, Vector3 worldPos, float hitRadius, Transform monsterRoot)
        {
            for (int i = 0; i < _driveMonsterProxies.Count; i++)
            {
                var existing = _driveMonsterProxies[i];
                if (existing != null && string.Equals(existing.MonsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    existing.Director = _driveMonsterDirector;
                    existing.Pos = worldPos;
                    existing.HitRadius = hitRadius;
                    existing.MonsterRoot = monsterRoot;
                    existing.IsEnglish = IsEnglish;
                    return existing;
                }
            }
            var proxy = new DriveMonsterCombatProxy
            {
                Director = _driveMonsterDirector,
                MonsterId = monsterId,
                Def = DriveMonsterPackCatalog.FindById(monsterId),
                Pos = worldPos,
                HitRadius = hitRadius,
                MonsterRoot = monsterRoot,
                IsEnglish = IsEnglish
            };
            _driveMonsterProxies.Add(proxy);
            return proxy;
        }

        private bool TryFindBestDriveMonsterCandidate(
            UnifiedWorldCombatService svc,
            Vector3 heroPos,
            float maxRange,
            bool checkLos,
            out DriveMonsterCombatProxy proxy,
            out Vector3 worldPos)
        {
            proxy = null;
            worldPos = Vector3.zero;
            if (_driveMonsterDirector == null || maxRange <= 0f) return false;
            if (!_driveMonsterDirector.TryGetNearestAliveMonster(heroPos, maxRange + 4.0f, out string monsterId, out Vector3 dmPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dmPos.y))
                return false;
            if (ComputeHorizontalSurfaceDistance(heroPos, dmPos, hitRadius) > maxRange)
                return false;

            Transform monsterTf = FindDriveMonsterTransform(monsterId);
            if (monsterTf == null) return false;
            if (checkLos && !CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dmPos, _heroActor, monsterTf))
                return false;

            proxy = GetOrCreateDriveMonsterProxy(monsterId, dmPos, hitRadius, monsterTf);
            worldPos = dmPos;
            return true;
        }

        private bool TryTickSelectedDriveMonsterAutoAttack(
            UnifiedWorldCombatService svc,
            float dt,
            float attackRange,
            ref Vector3 moveTargetPos,
            ref bool hasMoveTarget)
        {
            if (svc == null || _heroActor == null || !HasAliveSelectedDriveMonster()) return false;
            if (!TryResolveDriveMonsterProxyById(_selectedDriveMonsterId, out var dmProxy, out Vector3 dmPos))
            {
                _selectedDriveMonsterId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                return false;
            }
            Vector3 heroPos = _heroActor.position;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dmPos.y)
                || ComputeHorizontalSurfaceDistance(heroPos, dmPos, dmProxy.HitRadius) > AutoAttackToggleRules.LeashMeters)
            {
                _selectedDriveMonsterId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                return false;
            }
            return TickDriveTargetChaseOrAttack(svc, dmProxy, dmPos, dmProxy.HitRadius, dmProxy.MonsterRoot, dt, attackRange, ref moveTargetPos, ref hasMoveTarget, clearOnStuck: () => _selectedDriveMonsterId = "");
        }
    }
}
