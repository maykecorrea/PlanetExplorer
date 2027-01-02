using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.NoZero;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.NoZero
{
    public sealed partial class NoZeroRuntimeController : IWorldCombatHost
    {
        internal sealed class NoZeroEnemyRuntime : IWorldCombatTarget
        {
            public NoZeroRuntimeController Owner;
            public NoZeroEnemySpawnSpec Spec;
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
            public string ActiveSkillName = "";
            public GameObject TelegraphRingGo;
            public int BossPhase = 1;
            public bool BattleCryPhase1Played;
            public bool Alive = true;
            public bool IsEngaged;
            public float RespawnTimer = -1f;
            public float DeathHideTimer = -1f;
            public CapsuleCollider HitCollider;
            public bool PrismShieldActive;
            public float PrismShieldTimer;
            public readonly List<ActiveStatusEffect> Statuses = new List<ActiveStatusEffect>();
            public RectTransform OverheadRoot;
            public Image OverheadFill;
            public Text OverheadLabel;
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
                BattleCryPhase1Played = false;
                PrismShieldActive = false;
                PrismShieldTimer = 0f;
                TelegraphTimer = 0f;
                IsEngaged = false;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.35f;
                SkillCooldown = Spec.IsFinalBoss ? 5.2f : 7.2f;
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

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private readonly List<NoZeroEnemyRuntime> _enemies = new List<NoZeroEnemyRuntime>();
        private NoZeroEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private DriveBossRuntimeDirector _driveBossDirector;
        private string _selectedDriveBossId = "";
        private float _lastDriveBossClickTime;
        private string _lastDriveBossClickId = "";
        private readonly Dictionary<string, DriveBossCombatTargetAdapter> _driveBossTargets =
            new Dictionary<string, DriveBossCombatTargetAdapter>(StringComparer.OrdinalIgnoreCase);
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private readonly System.Random _combatRng = new System.Random(4011);
        private int _autoChaseDetourSide = 1;
        private const float EnemyMaxStepUpMeters = 0.65f;
        private const float EnemyMaxFloorDeltaMeters = 2.8f;
        private const float EnemySeparationSpeedMetersPerSec = 2.2f;
        private const float EnemySiblingIgnoreRadiusSq = 100f;
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private readonly List<Transform> _staleDetourKeysScratch = new List<Transform>();
        private readonly Transform[] _enemyIgnoreScratch = new Transform[24];
        private int _enemyIgnoreLastCount;
        private Vector3 _activeEnemyFromPos;
        private Vector3 _activeEnemyHomePos;
        private float _activeEnemyMaxLeashSq;
        private Func<float, float, bool> _enemyIsWalkableFn;
        private Func<float, float, float> _enemySampleFloorFn;

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 4011));

        private float ResolveHeroBasicAttackRange()
        {
            if (_heroUnit == null) return 3.5f;
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit);
            if (profile == null) return 3.5f;
            return Mathf.Clamp(profile.IsRanged ? profile.ReachMeters : 3.5f, 3.5f, 7.5f);
        }

        private static float ComputeTargetSurfaceDistanceXZ(Vector3 fromPos, IWorldCombatTarget target)
        {
            if (target == null || target.Transform == null) return float.MaxValue;
            Vector3 p = target.Transform.position;
            float bodyR = Mathf.Max(0.45f, target.VisualHeightMeters * 0.25f);
            return AutoCombatRules.SurfaceDistance(new Vector2(fromPos.x, fromPos.z), new Vector2(p.x, p.z), bodyR);
        }

        private Vector3 ResolveAutoChaseGoal(Vector3 targetPos, Transform targetTransform)
        {
            if (_heroActor == null) return targetPos;
            Vector3 heroPos = _heroActor.position;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, targetPos, _heroActor, targetTransform))
            {
                Vector3 detourDir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                    heroPos,
                    targetPos,
                    lookaheadMeters: 2.6f,
                    ref _autoChaseDetourSide,
                    isPointBlocked: p =>
                    {
                        if (_progress != null && !_progress.MetronomeGateOpened
                            && NoZeroWorldData.IsCrossingPhaseBarrier(heroPos.x, heroPos.z, p.x, p.z))
                            return true;
                        float py = NoZeroWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                        return !ok || Mathf.Abs(py - _floorY) > 2.8f;
                    },
                    ignoreRootA: _heroActor,
                    ignoreRootB: targetTransform);
                if (detourDir.sqrMagnitude > 0.001f)
                {
                    Vector3 candidate = heroPos + detourDir * 2.6f;
                    float cy = NoZeroWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out bool cOk);
                    if (!cOk || Mathf.Abs(cy - _floorY) > 2.8f)
                    {
                        candidate = heroPos + detourDir * 1.4f;
                        cy = NoZeroWorldData.SampleWalkableFloorY(candidate.x, candidate.z, out cOk);
                    }
                    if (cOk && Mathf.Abs(cy - _floorY) <= 2.8f)
                        return new Vector3(candidate.x, cy, candidate.z);
                }
            }
            return targetPos;
        }

        private bool TryAcquireBestAutoAttackTarget(UnifiedWorldCombatService svc, float maxDist)
        {
            if (_heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;
            var nearLegacy = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            var nearPlanetary = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    t => svc == null || svc.IsPlanetTargetValidForAutoAttack(t, maxDist))
                : null;

            float dLegacy = nearLegacy != null ? ComputeTargetSurfaceDistanceXZ(heroPos, nearLegacy) : float.MaxValue;
            float dPlanetary = nearPlanetary != null ? ComputeTargetSurfaceDistanceXZ(heroPos, nearPlanetary) : float.MaxValue;

            if (nearPlanetary != null && (nearLegacy == null || dPlanetary < dLegacy))
            {
                _selectedPlanetaryEnemy = nearPlanetary;
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                return true;
            }
            if (nearLegacy != null)
            {
                _selectedEnemy = nearLegacy;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                return true;
            }
            return false;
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
            => NoZeroWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

        void IWorldCombatHost.ShowCombatToast(string message, float durationSeconds)
            => ShowToast(message, durationSeconds);

        void IWorldCombatHost.RefreshCombatHud()
        {
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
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
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = "";
            _enemyDetourSides.Clear();
            ClearHeroAndSquadStatuses();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                e.TelegraphTimer = 0f;
                e.IsEngaged = false;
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
                    e.BattleCryPhase1Played = false;
                    e.PrismShieldActive = false;
                    e.PrismShieldTimer = 0f;
                    e.DeathHideTimer = -1f;
                    e.AttackCooldown = 1.35f;
                    e.SkillCooldown = e.Spec.IsFinalBoss ? 5.2f : 7.2f;
                    e.Statuses.Clear();
                    if (e.HitCollider != null) e.HitCollider.enabled = true;
                    if (e.Root != null)
                    {
                        e.Root.position = e.HomePos;
                        e.Root.gameObject.SetActive(true);
                    }
                    e.Animator?.ResetAlive();
                    e.Animator?.PlaySpawn();
                }
            }
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            foreach (var kv in _driveBossTargets)
                kv.Value?.ClearStatuses();
            HideLegacyTargetAndOverheadUi();
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            if (_selectedPlanetaryEnemy != null && (!_selectedPlanetaryEnemy.Alive || _selectedPlanetaryEnemy.Transform == null))
                _selectedPlanetaryEnemy = null;
            if (_selectedEnemy != null && (!_selectedEnemy.Alive || _selectedEnemy.Root == null))
                _selectedEnemy = null;

            if (_selectedPlanetaryEnemy != null && _heroActor != null
                && Vector3.Distance(_heroActor.position, _selectedPlanetaryEnemy.Transform.position) <= maxRange)
            {
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                target = _selectedPlanetaryEnemy;
                return true;
            }
            if (_selectedEnemy == null && _heroActor != null
                && TryGetSelectedDriveBossTarget(maxRange, out var selectedDriveBoss))
            {
                target = selectedDriveBoss;
                return true;
            }
            NoZeroEnemyRuntime chosen = null;
            if (_selectedEnemy != null && _heroActor != null)
            {
                float d = Vector3.Distance(_heroActor.position, _selectedEnemy.Root.position);
                if (d <= maxRange) chosen = _selectedEnemy;
            }
            if (chosen == null && _heroActor != null)
            {
                chosen = FindNearestAliveEnemy(_heroActor.position, maxRange);
                if (chosen != null)
                {
                    _selectedEnemy = chosen;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                }
            }
            if (chosen == null && _heroActor != null && _planetaryDirector != null)
            {
                var pNear = _planetaryDirector.FindNearestAlive(_heroActor.position, maxRange);
                if (pNear != null)
                {
                    _selectedPlanetaryEnemy = pNear;
                    _selectedEnemy = null;
                    _selectedDriveBossId = "";
                    target = pNear;
                    return true;
                }
            }
            if (chosen == null && _heroActor != null
                && TryGetNearestDriveBossTarget(_heroActor.position, maxRange, out var dbNear))
            {
                target = dbNear;
                return true;
            }
            if (chosen != null)
            {
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
            }
            target = chosen;
            return chosen != null;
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
            AppendAliveDriveBossTargets(output);
        }

        private void SpawnAllNoZeroEnemies()
        {
            var specs = NoZeroWorldData.GetEnemySpawns();
            var host = new GameObject("NoZero_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new NoZeroAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            InitializeDriveBosses();
        }

        private void SpawnSingleEnemy(NoZeroEnemySpawnSpec spec, Transform parent, NoZeroAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsMiniBoss && _progress != null && _progress.PaladinMiniBossDefeated) return;
            if (spec.IsFinalBoss && _progress != null && _progress.SentinelBossDefeated) return;

            float fy = NoZeroWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
                var dummySpec = new NoZeroAssetSlotSpec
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
                var mat = loader.GetOrCreateCyberMaterial(
                    "EnemyPrismShell", new Color(0.42f, 0.16f, 0.72f), 0.75f, 0.70f, new Color(0.70f, 0.25f, 1.0f));
                var fallbackGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    spec.SpawnId + "_SculptFallback",
                    root.transform,
                    new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f),
                    new Vector3(spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f),
                    mat,
                    addCollider: false);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(fallbackGo, null, spec.VisualHeightMeters);
            }

            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f);
            cap.radius = Mathf.Max(0.75f, spec.VisualHeightMeters * 0.36f);
            cap.height = Mathf.Max(1.6f, spec.VisualHeightMeters);

            // Escala unificada via ProgressionBalanceCurve + multiplicador de Dilema
            MonsterCombatRank rank = spec.IsFinalBoss ? MonsterCombatRank.UniqueBoss
                : (spec.IsMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            var curveSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(spec.Level, rank);
            float baseHp = curveSnap.MaxHp * (spec.IsFinalBoss && _progress != null ? _progress.BossHpMultiplier : 1f);

            var enemy = new NoZeroEnemyRuntime
            {
                Owner = this,
                Spec = spec,
                Root = root.transform,
                HomePos = root.transform.position,
                MaxHp = baseHp,
                Hp = baseHp,
                Attack = curveSnap.Atk,
                Defense = curveSnap.Def,
                AttackCooldown = 1.35f,
                SkillCooldown = spec.IsFinalBoss ? 5.2f : 7.2f,
                HitCollider = cap,
                Animator = enemyAnim
            };
            _enemies.Add(enemy);
        }

        private bool _dilemmaHordeSpawned;

        private void SpawnDilemmaHordeReinforcementsIfNeeded()
        {
            if (_dilemmaHordeSpawned || _progress == null || _progress.SentinelBossDefeated || _progress.Chapter04Completed) return;
            int extra = _progress.ExtraHordeCount;
            if (extra <= 0 || _world?.WorldRoot == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i]?.Spec != null && _enemies[i].Spec.IsHordeReinforcement) { _dilemmaHordeSpawned = true; return; }
            _dilemmaHordeSpawned = true;
            var host = _world.WorldRoot.transform.Find("NoZero_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new NoZeroAssetSlotLoader();
            for (int i = 0; i < extra; i++)
            {
                float angle = (i / (float)extra) * Mathf.PI * 2f;
                float px = Mathf.Cos(angle) * 14f;
                float pz = -238f + Mathf.Sin(angle) * 10f;
                NoZeroWorldData.SampleWalkableFloorY(px, pz, out bool hordeWalkable);
                if (!hordeWalkable)
                {
                    px = 0f;
                    pz = -238f;
                }
                var sp = new NoZeroEnemySpawnSpec
                {
                    SpawnId = $"nozero_horde_{i + 1:00}",
                    SpeciesId = i % 2 == 0 ? NoZeroIds.LoopWraithSpeciesId : NoZeroIds.CrystalCrabSpeciesId,
                    DisplayNamePt = i % 2 == 0 ? "Espectro da Horda do Metrônomo" : "Caranguejo-Cristal da Horda",
                    DisplayNameEn = i % 2 == 0 ? "Metronome Horde Wraith" : "Horde Crystal Crab",
                    Zone = NoZeroZoneId.Zone04b_AvenidaDosReflexos,
                    Level = MapDepthLevelRules.ComputeRadialDepthLevel(px, pz, 0f, 0f, 420f, 140f, 30, 41),
                    IsHordeReinforcement = true,
                    PosX = px,
                    PosZ = pz,
                    PatrolRadius = 8f,
                    DropInModelPath = i % 2 == 0
                        ? $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_loop_wraith"
                        : $"{NoZeroIds.DropInModelsRoot}/Monsters/monster_nozero_crystal_crab",
                    FallbackModelPath = i % 2 == 0
                        ? "Models/Monsters/monster_rift_reaper"
                        : "Models/Monsters/monster_void_beetle",
                    VisualHeightMeters = 2.05f
                };
                SpawnSingleEnemy(sp, host, loader);
            }
        }

        private void HandleWorldLeftClick(Vector2 screenPos)
        {
            if (MainCamera == null) return;
            Ray ray = MainCamera.ScreenPointToRay(screenPos);
            // Coletor Dourado (Jackpot): testa o clique nele mesmo que o Raycast simples não acerte nada.
            if (EnsureCombatService().TryHandleJackpotClick(ray))
                return;
            if (Physics.Raycast(ray, out var hit, 220f))
            {
                if (TryHandlePlanetaryMonsterClick(hit.transform))
                {
                    _selectedDriveBossId = "";
                    return;
                }
                if (TryResolveClickedDriveBoss(hit.transform, hit.point, out string clickedDbId, out Vector3 clickedDbPos))
                {
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = clickedDbId;
                    GetOrCreateDriveBossTarget(clickedDbId, clickedDbPos);
                    EnsureCombatService().CancelJackpotChase();
                    bool isDoubleDb = string.Equals(_lastDriveBossClickId, clickedDbId, StringComparison.Ordinal)
                                   && (Time.unscaledTime - _lastDriveBossClickTime) <= 0.45f;
                    _lastDriveBossClickId = clickedDbId;
                    _lastDriveBossClickTime = Time.unscaledTime;
                    if (isDoubleDb)
                        AutoAttackToggleState.Enabled = true;
                    return;
                }
                var clickedEnemy = FindEnemyByTransform(hit.transform);
                if (clickedEnemy != null && clickedEnemy.Alive)
                {
                    _selectedEnemy = clickedEnemy;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clickedEnemy.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clickedEnemy.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble)
                        AutoAttackToggleState.Enabled = true;
                    return;
                }

                float y = NoZeroWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok)
                {
                    _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z);
                    _hasMoveTarget = true;
                    EnsureCombatService().CancelJackpotChase();
                    if (!AutoAttackToggleState.Enabled && _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Transform != null
                        && Vector3.Distance(_moveTargetPos, _selectedPlanetaryEnemy.Transform.position) > 36f)
                    {
                        _selectedPlanetaryEnemy = null;
                    }
                    if (!AutoAttackToggleState.Enabled && HasAliveSelectedDriveBoss()
                        && TryGetSelectedDriveBossTarget(float.MaxValue, out var keepDb)
                        && Vector3.Distance(_moveTargetPos, ((IWorldCombatTarget)keepDb).WorldPosition) > 36f)
                    {
                        _selectedDriveBossId = "";
                    }
                }
            }
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            _heroStatusesTickedThisUpdate = dt > 0f && _heroUnit != null && _session?.PlayerSquad != null && _session.PlayerSquad.Contains(_heroUnit);

            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive) && !HasAliveSelectedDriveBoss())
                {
                    if (!TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters)
                        && _heroActor != null
                        && TryGetNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDb))
                    {
                        _selectedDriveBossId = nearDb.BossId;
                    }
                }
            }

            float basicAttackRange = ResolveHeroBasicAttackRange();
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, (IWorldCombatTarget)_selectedEnemy ?? _selectedPlanetaryEnemy, basicAttackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                if (TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange))
                {
                    _selectedDriveBossId = "";
                }
                else
                {
                    if (_selectedEnemy != null && (!_selectedEnemy.Alive || _selectedEnemy.Root == null
                        || !AutoAttackToggleRules.HasVerticalDeltaOk(_heroActor.position.y, _selectedEnemy.Root.position.y)
                        || !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters)))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (!HasAliveSelectedDriveBoss() && (_selectedEnemy == null || !_selectedEnemy.Alive))
                    {
                        TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters);
                    }

                    if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                    {
                        _selectedDriveBossId = "";
                        TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange);
                    }
                    else if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                    {
                        _selectedDriveBossId = "";
                        Vector3 heroPos = _heroActor.position;
                        Vector3 targetPos = _selectedEnemy.Root.position;
                        Vector3 toE = targetPos - heroPos;
                        toE.y = 0f;
                        float dist = ComputeTargetSurfaceDistanceXZ(heroPos, _selectedEnemy);
                        float attackRange = basicAttackRange;
                        if (dist > attackRange)
                        {
                            if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                                _selectedEnemy = null;
                            else
                            {
                                Vector3 chaseGoal = ResolveAutoChaseGoal(targetPos, _selectedEnemy.Root);
                                svc.SetPlanetAutoMoveGoal(chaseGoal, ref _moveTargetPos, ref _hasMoveTarget);
                            }
                        }
                        else
                        {
                            svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                            if (toE.sqrMagnitude > 0.01f)
                                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toE.normalized, Vector3.up), 14f * dt);
                            if (svc.BasicAttackCooldown <= 0f)
                                PerformHeroBasicAttack(_selectedEnemy);
                        }
                    }
                    else if (_selectedPlanetaryEnemy == null && (_selectedEnemy == null || !_selectedEnemy.Alive))
                    {
                        TryTickDriveBossAutoAttack(svc, dt, basicAttackRange);
                    }
                }
            }
            else if (manualAutoPaused)
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
            }

            TickAllEnemiesAi(dt);
            UpdateTargetHeaderAndOverheadBars();
        }

        private void TryCastHeroSkillSlot(int slotIndex)
        {
            _combatService = EnsureCombatService();
            _combatService.TryCastHeroSkillSlot(slotIndex);
        }

        private void PerformHeroBasicAttack(NoZeroEnemyRuntime target)
        {
            if (target == null || !target.Alive) return;
            EnsureCombatService().ExecuteBasicAttack(target);
        }

        private void TickAllEnemiesAi(float dt)
        {
            if (BossBuffWarningModalOverlay.IsAnyOpen)
            {
                for (int i = 0; i < _enemies.Count; i++)
                {
                    var e = _enemies[i];
                    if (e != null && e.Alive && e.Root != null && e.Animator != null)
                        e.Animator.SetMoving(false, 0f);
                }
                return;
            }

            if (_heroActor == null) return;
            Vector3 heroPos = _heroActor.position;
            if (!IsFiniteVec3(heroPos)) return;

            if (_enemyIsWalkableFn == null)
                _enemyIsWalkableFn = IsActiveEnemyWalkableXZ;
            if (_enemySampleFloorFn == null)
                _enemySampleFloorFn = SampleActiveEnemyFloorY;
            if (_enemyDetourSides.Count > _enemies.Count + 8)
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
                            _enemyDetourSides.Remove(e.Root);
                            e.Root.gameObject.SetActive(false);
                        }
                    }
                    if (e.RespawnTimer > 0f)
                    {
                        e.RespawnTimer -= dt;
                        if (e.RespawnTimer <= 0f)
                        {
                            e.Alive = true;
                            e.IsEngaged = false;
                            e.TelegraphTimer = 0f;
                            e.ActiveSkillName = "";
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

                for (int s = e.Statuses.Count - 1; s >= 0; s--)
                {
                    e.Statuses[s].RemainingSeconds -= dt;
                    if (e.Statuses[s].RemainingSeconds <= 0f)
                        e.Statuses.RemoveAt(s);
                }

                if (e.PrismShieldActive)
                {
                    e.PrismShieldTimer -= dt;
                    if (e.PrismShieldTimer <= 0f) e.PrismShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
                if (!IsFiniteVec3(ePos)) continue;
                Vector3 toHero = heroPos - ePos;
                toHero.y = 0f;
                float distToHero = toHero.magnitude;
                float aggroRadius = e.Spec.IsFinalBoss ? 36f : (e.Spec.IsMiniBoss ? 24f : 16f);

                if (BossBuffWarningRules.ShouldAutoTriggerForTarget(e.Spec.IsFinalBoss, e.Spec.IsMiniBoss, e.Spec.IsHordeReinforcement)
                    && distToHero <= aggroRadius + 8f
                    && !_isRewindingDeath
                    && !CutsceneVideoOverlayController.AnyPlaying
                    && !BossBuffWarningModalOverlay.IsAnyOpen)
                {
                    bool bossDefeated = _progress != null && (e.Spec.IsFinalBoss ? _progress.SentinelBossDefeated : _progress.PaladinMiniBossDefeated);
                    if (BossBuffWarningModalOverlay.TryShowForBoss(
                        _session,
                        e.Spec.SpawnId,
                        fallbackDisplayName: IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt,
                        fallbackLevel: e.Spec.Level,
                        isFinalBoss: e.Spec.IsFinalBoss,
                        unitId: _heroUnit?.UnitId,
                        isBossDefeated: bossDefeated))
                    {
                        e.Animator?.SetCombatAlert(true);
                        e.Animator?.SetMoving(false, 0f);
                        return;
                    }
                }

                // 3 Fases do Boss Final Sentinela do Ontem (Onda Temporal -> Relógio Gravitacional -> Rajada Prismática)
                if (e.Spec.IsFinalBoss && distToHero <= 36f)
                {
                    float hpFrac = e.Hp / Mathf.Max(1f, e.MaxHp);
                    if (!e.BattleCryPhase1Played && hpFrac < 0.99f)
                    {
                        e.BattleCryPhase1Played = true;
                        ShowToast(NoZeroDialogueCatalog.GetSentinelBattleCry(1, IsEnglish), 3.6f);
                    }
                    if (e.BossPhase == 1 && hpFrac <= 0.65f)
                    {
                        e.BossPhase = 2;
                        e.PrismShieldActive = true;
                        e.PrismShieldTimer = 10f;
                        e.Hp = Mathf.Min(e.MaxHp, e.Hp + e.MaxHp * 0.08f);
                        ShowToast(NoZeroDialogueCatalog.GetSentinelBattleCry(2, IsEnglish), 4.2f);
                    }
                    else if (e.BossPhase == 2 && hpFrac <= 0.35f)
                    {
                        e.BossPhase = 3;
                        e.PrismShieldActive = true;
                        e.PrismShieldTimer = 6f;
                        ShowToast(NoZeroDialogueCatalog.GetSentinelBattleCry(3, IsEnglish), 4.2f);
                    }
                }

                // Telegrafia ativa de habilidade inimiga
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
                        float aoeRadius = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 8.5f : 7.6f) : 5.4f;
                        if (distToHero <= aoeRadius)
                        {
                            int skillDmg = Mathf.RoundToInt(e.Attack * (e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 2.05f : 1.85f) : 1.48f));
                            ApplyDamageToHero(skillDmg, e.ActiveSkillName);

                            // Relógio Gravitacional (Fase 2) puxa levemente o herói para o centro da arena
                            if (e.Spec.IsFinalBoss && e.BossPhase == 2 && distToHero > 2.2f)
                            {
                                Vector3 pullPos = Vector3.Lerp(heroPos, ePos, 0.30f);
                                float pullY = NoZeroWorldData.SampleWalkableFloorY(pullPos.x, pullPos.z, out bool pullOk);
                                if (pullOk)
                                {
                                    _floorY = pullY;
                                    _heroActor.position = new Vector3(pullPos.x, pullY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), pullPos.z);
                                }
                            }
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (distToHero <= aggroRadius)
                {
                    e.IsEngaged = true;
                    bool isRanged = e.Spec.SpeciesId == NoZeroIds.LoopWraithSpeciesId;
                    float desiredRange = isRanged ? 12.0f : (e.Spec.IsFinalBoss ? 4.2f : 3.1f);
                    float bodyRadius = ResolveEnemyBodyRadius(e);
                    float bodyHeight = ResolveEnemyBodyHeight(e);
                    Vector3 faceDir = toHero.sqrMagnitude > 0.01f ? toHero / Mathf.Max(0.0001f, distToHero) : Vector3.zero;

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    if (distToHero > desiredRange)
                    {
                        if (dt > 0f && distToHero > 0.0001f)
                        {
                            float spd = e.Spec.IsFinalBoss ? 4.3f : (e.Spec.IsMiniBoss ? 4.4f : 4.8f);
                            Vector3 desiredDir = toHero / distToHero;
                            float stepDist = spd * dt;
                            if (!_enemyDetourSides.TryGetValue(e.Root, out int preferredSide) || preferredSide == 0)
                                preferredSide = (i & 1) == 0 ? 1 : -1;

                            _activeEnemyFromPos = ePos;
                            _activeEnemyHomePos = e.HomePos;
                            float maxLeash = aggroRadius + 16f;
                            _activeEnemyMaxLeashSq = maxLeash * maxLeash;

                            PopulateEnemyIgnoreScratch(e, ePos);

                            if (CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                    ePos,
                                    desiredDir,
                                    stepDist,
                                    bodyRadius,
                                    bodyHeight,
                                    EnemyMaxStepUpMeters,
                                    ref preferredSide,
                                    _enemyIsWalkableFn,
                                    _enemySampleFloorFn,
                                    out Vector3 outFeet,
                                    out Vector3 outDirXZ,
                                    _enemyIgnoreScratch))
                            {
                                if (IsFiniteVec3(outFeet))
                                {
                                    float stepDx = outFeet.x - ePos.x;
                                    float stepDz = outFeet.z - ePos.z;
                                    float movedDistXZ = Mathf.Sqrt(stepDx * stepDx + stepDz * stepDz);
                                    if (movedDistXZ > 0.0001f)
                                    {
                                        e.Root.position = outFeet;
                                        moved = true;
                                        moveSpd = Mathf.Min(spd, movedDistXZ / dt);
                                    }
                                }
                                if (IsFiniteVec3(outDirXZ))
                                {
                                    Vector3 detourFace = new Vector3(outDirXZ.x, 0f, outDirXZ.z);
                                    if (detourFace.sqrMagnitude > 0.0001f)
                                        faceDir = detourFace.normalized;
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
                            e.SkillCooldown = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 6.2f : 7.4f) : 9.2f;
                            StartEnemyTelegraphedSkill(e);
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.55f : 1.80f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null);
                        }
                    }

                    if (faceDir.sqrMagnitude > 0.01f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(faceDir, Vector3.up), (moved ? 10f : 8f) * dt);

                    ApplyEnemySiblingSeparation(e, bodyRadius, bodyHeight, aggroRadius, dt);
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

        private static float ResolveEnemyBodyRadius(NoZeroEnemyRuntime e)
        {
            if (e == null || e.Spec == null) return 0.48f;
            float raw = e.Spec.IsFinalBoss ? 1.40f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
            return Mathf.Clamp(raw, 0.38f, 1.4f);
        }

        private static float ResolveEnemyBodyHeight(NoZeroEnemyRuntime e)
        {
            float r = ResolveEnemyBodyRadius(e);
            float raw = (e != null && e.Spec != null && e.Spec.IsFinalBoss) ? 2.9f
                : ((e != null && e.Spec != null && e.Spec.IsMiniBoss) ? 2.2f : 1.8f);
            return Mathf.Max(r * 2f + 0.1f, raw);
        }

        private void PopulateEnemyIgnoreScratch(NoZeroEnemyRuntime self, Vector3 refPos)
        {
            int idx = 0;
            if (self != null && self.Root != null && idx < _enemyIgnoreScratch.Length)
                _enemyIgnoreScratch[idx++] = self.Root;
            if (_heroActor != null && idx < _enemyIgnoreScratch.Length)
                _enemyIgnoreScratch[idx++] = _heroActor;
            if (_rheaFollowActor != null && idx < _enemyIgnoreScratch.Length)
                _enemyIgnoreScratch[idx++] = _rheaFollowActor;

            // Ignora HitColliders (>= 0.75m) de inimigos vizinhos para não gerar falso bloqueio/jitter em props reais.
            for (int j = 0; j < _enemies.Count && idx < _enemyIgnoreScratch.Length; j++)
            {
                var other = _enemies[j];
                if (other == null || other == self || !other.Alive || other.Root == null || !other.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 op = other.Root.position;
                if (!IsFiniteVec3(op) || Mathf.Abs(op.y - refPos.y) > 4.0f)
                    continue;
                float dx = op.x - refPos.x;
                float dz = op.z - refPos.z;
                if (dx * dx + dz * dz <= EnemySiblingIgnoreRadiusSq)
                    _enemyIgnoreScratch[idx++] = other.Root;
            }

            for (int k = idx; k < _enemyIgnoreLastCount; k++)
                _enemyIgnoreScratch[k] = null;
            _enemyIgnoreLastCount = idx;
        }

        private bool IsActiveEnemyWalkableXZ(float x, float z)
        {
            if (!IsFiniteFloat(x) || !IsFiniteFloat(z))
                return false;
            if (Mathf.Abs(x) > NoZeroWorldData.HalfExtentMeters || Mathf.Abs(z) > NoZeroWorldData.HalfExtentMeters)
                return false;
            if (_progress != null && !_progress.MetronomeGateOpened
                && NoZeroWorldData.IsCrossingPhaseBarrier(_activeEnemyFromPos.x, _activeEnemyFromPos.z, x, z))
                return false;

            float fy = NoZeroWorldData.SampleWalkableFloorY(x, z, out bool ok);
            if (!ok || !IsFiniteFloat(fy) || Mathf.Abs(fy - _activeEnemyFromPos.y) > EnemyMaxFloorDeltaMeters)
                return false;

            double ndx = (double)x - _activeEnemyHomePos.x;
            double ndy = (double)fy - _activeEnemyHomePos.y;
            double ndz = (double)z - _activeEnemyHomePos.z;
            double nextHomeDistSq = ndx * ndx + ndy * ndy + ndz * ndz;
            if (nextHomeDistSq <= _activeEnemyMaxLeashSq)
                return true;

            double cdx = (double)_activeEnemyFromPos.x - _activeEnemyHomePos.x;
            double cdy = (double)_activeEnemyFromPos.y - _activeEnemyHomePos.y;
            double cdz = (double)_activeEnemyFromPos.z - _activeEnemyHomePos.z;
            return nextHomeDistSq < (cdx * cdx + cdy * cdy + cdz * cdz);
        }

        private float SampleActiveEnemyFloorY(float x, float z)
        {
            if (!IsFiniteFloat(x) || !IsFiniteFloat(z))
                return _activeEnemyFromPos.y;
            float fy = NoZeroWorldData.SampleWalkableFloorY(x, z, out bool ok);
            return ok && IsFiniteFloat(fy) ? fy : _activeEnemyFromPos.y;
        }

        private void ApplyEnemySiblingSeparation(NoZeroEnemyRuntime self, float selfRadius, float bodyHeight, float aggroRadius, float dt)
        {
            if (self == null || self.Root == null || dt <= 0f) return;
            Vector3 curPos = self.Root.position;
            if (!IsFiniteVec3(curPos)) return;

            float pushX = 0f;
            float pushZ = 0f;
            int overlapCount = 0;

            for (int j = 0; j < _enemies.Count; j++)
            {
                var other = _enemies[j];
                if (other == null || other == self || !other.Alive || other.Root == null || !other.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 otherPos = other.Root.position;
                if (!IsFiniteVec3(otherPos) || Mathf.Abs(otherPos.y - curPos.y) > 2.4f)
                    continue;

                float otherRadius = ResolveEnemyBodyRadius(other);
                float minDist = selfRadius + otherRadius;
                float dx = curPos.x - otherPos.x;
                float dz = curPos.z - otherPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq >= minDist * minDist)
                    continue;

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

            float maxPush = Mathf.Min(pushMag * 0.5f, EnemySeparationSpeedMetersPerSec * dt);
            float candX = curPos.x + (pushX / pushMag) * maxPush;
            float candZ = curPos.z + (pushZ / pushMag) * maxPush;
            if (!IsFiniteFloat(candX) || !IsFiniteFloat(candZ)) return;
            if (Mathf.Abs(candX) > NoZeroWorldData.HalfExtentMeters || Mathf.Abs(candZ) > NoZeroWorldData.HalfExtentMeters)
                return;
            if (_progress != null && !_progress.MetronomeGateOpened
                && NoZeroWorldData.IsCrossingPhaseBarrier(curPos.x, curPos.z, candX, candZ))
                return;

            float fy = NoZeroWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || !IsFiniteFloat(fy) || Mathf.Abs(fy - curPos.y) > EnemyMaxFloorDeltaMeters)
                return;

            double maxLeashSq = (double)(aggroRadius + 16f) * (aggroRadius + 16f);
            double cdx = (double)curPos.x - self.HomePos.x;
            double cdy = (double)curPos.y - self.HomePos.y;
            double cdz = (double)curPos.z - self.HomePos.z;
            double curHomeDistSq = cdx * cdx + cdy * cdy + cdz * cdz;
            double ndx = (double)candX - self.HomePos.x;
            double ndy = (double)fy - self.HomePos.y;
            double ndz = (double)candZ - self.HomePos.z;
            double candHomeDistSq = ndx * ndx + ndy * ndy + ndz * ndz;
            if (candHomeDistSq > maxLeashSq && candHomeDistSq > curHomeDistSq)
                return;

            Vector3 candPos = new Vector3(candX, fy, candZ);
            if (!IsFiniteVec3(candPos)) return;

            PopulateEnemyIgnoreScratch(self, curPos);
            if (CharacterCollisionSweep.IsBlockedAt(candPos, fy, selfRadius, bodyHeight, EnemyMaxStepUpMeters, _enemyIgnoreScratch))
                return;

            self.Root.position = candPos;
        }

        private void PruneStaleEnemyDetourSides()
        {
            _staleDetourKeysScratch.Clear();
            foreach (var kv in _enemyDetourSides)
            {
                if (kv.Key == null)
                    _staleDetourKeysScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleDetourKeysScratch.Count; i++)
                _enemyDetourSides.Remove(_staleDetourKeysScratch[i]);
        }

        private void StartEnemyTelegraphedSkill(NoZeroEnemyRuntime e)
        {
            if (e.Spec.IsFinalBoss)
            {
                if (e.BossPhase >= 3) e.ActiveSkillName = "RAJADA PRISMÁTICA";
                else if (e.BossPhase == 2) e.ActiveSkillName = "RELÓGIO GRAVITACIONAL";
                else e.ActiveSkillName = "ONDA TEMPORAL";
                e.TelegraphDuration = 1.25f;
            }
            else if (e.Spec.IsMiniBoss)
            {
                e.ActiveSkillName = "EXECUÇÃO ABISSAL ALADA";
                e.TelegraphDuration = 1.15f;
            }
            else if (e.Spec.SpeciesId == NoZeroIds.LoopWraithSpeciesId)
            {
                e.ActiveSkillName = "PULSO DE LOOP QUÂNTICO";
                e.TelegraphDuration = 0.95f;
            }
            else
            {
                e.ActiveSkillName = "INVESTIDA PRISMÁTICA";
                e.TelegraphDuration = 0.90f;
            }

            e.TelegraphTimer = e.TelegraphDuration;
            e.Animator?.PlaySkill(e.BossPhase >= 2);
            float radius = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 8.5f : 7.6f) : 5.4f;
            Color teleColor = e.Spec.IsFinalBoss && e.BossPhase >= 3
                ? new Color(0.20f, 0.92f, 1.00f, 0.45f)
                : new Color(0.84f, 0.24f, 1.00f, 0.44f);
            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(e.Root.position, radius, teleColor);
        }

        private void DealDamageToEnemy(NoZeroEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.PrismShieldActive ? rawDmg * 0.55f : rawDmg;
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(dmg));
            e.Hp = Mathf.Max(0f, e.Hp - finalDmg);
            if (e.Hp > 0f)
                e.IsEngaged = true;

            RelativeArc? resolvedArc = attackArc;
            if (!resolvedArc.HasValue && e.Root != null && _heroActor != null)
                resolvedArc = TacticalTerrainRules.ComputeArc(_heroActor.position.x, _heroActor.position.z, e.Root.position.x, e.Root.position.z, e.Root.eulerAngles.y);

            Vector3 popPos = (e.Root != null ? e.Root.position : _heroActor.position) + Vector3.up * (e.Spec.VisualHeightMeters + 0.35f);
            var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
            FloatingDamageNumberSystem.Spawn(popPos, finalDmg, popKind, isCrit, attackArc: resolvedArc);
            if (!string.IsNullOrEmpty(skillTag))
                FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);

            if (e.Hp <= 0f)
                OnEnemyDefeated(e);
            else
                e.Animator?.PlayHit();
        }

        private void OnEnemyDefeated(NoZeroEnemyRuntime e)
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
            if (e.Root != null) _enemyDetourSides.Remove(e.Root);
            e.Animator?.PlayDeath();
            if (e.Root != null) e.DeathHideTimer = DeathAnimHideDelaySeconds;

            e.RespawnTimer = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);

            if (e.Spec.IsMiniBoss)
            {
                _progress.PaladinMiniBossDefeated = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ PALADINO ABISSAL ALADO DERROTADO! Sintonize as Torres (Grave SE, Média Oeste, Aguda NE) e avance à Barreira de Fase ao Sul do Disco Central!",
                    "✦ WINGED ABYSSAL PALADIN DEFEATED! Tune the Towers (Low SE, Mid West, High NE) and breach the Phase Barrier South of the Central Disc!"), 4.8f);
            }
            else if (e.Spec.IsFinalBoss)
            {
                _progress.SentinelBossDefeated = true;
                EnsureBossUniqueItemGuaranteed(NoZeroIds.BossUniqueItemId, deathPos);
                if (_world?.PastCrystalAltarRoot != null)
                    _world.PastCrystalAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(Tr(
                    "✦ SENTINELA DO ONTEM ESTILHAÇADA! Recolha o Fragmento 4/7 — Cristal do Passado [F] no Altar ao Norte!",
                    "✦ SENTINEL OF YESTERDAY SHATTERED! Claim Fragment 4/7 — Crystal of the Past [F] at the North Altar!"), 5.5f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                if (AutoAttackToggleState.Enabled && _heroActor != null)
                    TryAcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.AggroRadiusMeters);
            }

            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private void ApplyDamageToHero(int rawDmg, string label)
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

            if (AutoAttackToggleState.Enabled
                && _heroActor != null
                && (_selectedEnemy == null || !_selectedEnemy.Alive)
                && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive)
                && !HasAliveSelectedDriveBoss())
            {
                TryAcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.LeashMeters);
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerNoZeroDeathRewind();
        }

        private void TriggerNoZeroDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = "";
            ClearHeroAndSquadStatuses();
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            foreach (var kv in _driveBossTargets)
                kv.Value?.ClearStatuses();
            for (int i = 0; i < _enemies.Count; i++)
            {
                if (_enemies[i] != null)
                    _enemies[i].IsEngaged = false;
            }
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();

            long xpLost = 0L;
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out _);
            string lore = xpLost > 0L
                ? Tr($"Loop reiniciado em Nó-Zero — {xpLost:N0} XP não consolidado perdido. Retornando ao último Checkpoint...",
                     $"Loop reset on Node-Zero — {xpLost:N0} unconsolidated XP lost. Returning to last Checkpoint...")
                : Tr("Loop reiniciado em Nó-Zero — Retornando ao último Checkpoint...",
                     "Loop reset on Node-Zero — Returning to last Checkpoint...");

            TimeLoopRewindOverlay.Play(lore, midRestore: () =>
            {
                _isRewindingDeath = false;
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
                ResolveLastActivatedCheckpointPosition(out float rx, out float rz);
                _floorY = NoZeroWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                if (_rheaFollowActor != null)
                {
                    float cx = rx - 1.8f;
                    float cz = rz - 1.5f;
                    float cy = NoZeroWorldData.SampleWalkableFloorY(cx, cz, out bool cOk);
                    _rheaFollowActor.position = new Vector3(cx, cOk ? cy : _floorY, cz);
                }
                _hasMoveTarget = false;
                _habitatDirector?.ForceEvaluateNow(snapFog: false);
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(NoZeroEnemyRuntime e)
        {
            if (e == null) return;
            if (e.OverheadRoot != null && e.OverheadRoot.gameObject.activeSelf)
                e.OverheadRoot.gameObject.SetActive(false);
            e.OverheadStyled?.ClearBinding();
        }

        private void HideAllEnemyOverheadBars()
        {
            if (_overheadBarsParent != null && _overheadBarsParent.gameObject.activeSelf)
                _overheadBarsParent.gameObject.SetActive(false);
            for (int i = 0; i < _enemies.Count; i++)
                HideEnemyOverheadBar(_enemies[i]);
        }

        private void HideLegacyTargetAndOverheadUi()
        {
            _targetHeader?.Hide();
            WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            HideAllEnemyOverheadBars();
        }

        private void UpdateTargetHeaderAndOverheadBars()
        {
            bool heroUnavailable = ShouldHideCombatTargetOverlays
                || _heroActor == null
                || (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                || BossBuffWarningModalOverlay.IsAnyOpen;
            if (heroUnavailable)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            bool planetaryOwnsHeader = _planetaryDirector != null
                && _planetaryDirector.ShouldSuppressLegacyTargetHeader(_selectedPlanetaryEnemy, _heroActor.position);

            if (_targetHeader != null)
            {
                NoZeroEnemyRuntime shown = null;
                if (!planetaryOwnsHeader)
                {
                    if (_selectedEnemy != null && _selectedEnemy.Spec != null && _selectedEnemy.Alive
                        && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy)
                    {
                        shown = _selectedEnemy;
                    }
                    else
                    {
                        shown = FindNearestEngagedOrDamagedEnemy(_heroActor.position, 14f);
                    }
                }
                if (shown == null || shown.Spec == null || !shown.Alive || shown.Root == null || !shown.Root.gameObject.activeInHierarchy)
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
                        shown.Spec.SpeciesId,
                        name,
                        shown.Spec.Level,
                        Mathf.CeilToInt(shown.Hp),
                        Mathf.CeilToInt(shown.MaxHp),
                        dist,
                        shown.Spec.IsMiniBoss || shown.Spec.IsFinalBoss,
                        _heroUnit != null ? _heroUnit.Name : "Portador",
                        _heroUnit != null ? _heroUnit.Level : 30,
                        heroPct,
                        shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null,
                        showCast ? (Color?)new Color(0.76f, 0.32f, 1.00f) : null,
                        IsEnglish);
                }
            }

            if (!planetaryOwnsHeader && _selectedEnemy != null && _selectedEnemy.Spec != null && _selectedEnemy.Alive
                && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy)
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
                HideAllEnemyOverheadBars();
                return;
            }

            float canvasScale = Mathf.Max(0.01f, _hudCanvas.scaleFactor);
            Camera uiCam = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _hudCanvas.worldCamera;
            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<NoZeroEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.Spec == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy)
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
                bool isDamaged = e.MaxHp > 0f && e.Hp < e.MaxHp;
                bool isEngaged = e.IsEngaged || e.TelegraphTimer > 0.01f;
                bool isInCombat = isEngaged || isDamaged;
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    isAlive: e.Alive,
                    isVisibleInHierarchy: e.Root.gameObject.activeInHierarchy,
                    heroUnavailableOrMenuOpen: false,
                    isInCombat: isInCombat,
                    showBarTimer: 0f,
                    isHovered: false,
                    isTargeted: false,
                    distanceMeters: dist);
                if (!showBar)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                Vector3 wp = e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f);
                Vector3 sp = MainCamera.WorldToScreenPoint(wp);
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(sp.x, sp.y, sp.z, Screen.width, Screen.height, 0f, 0.1f, 75f))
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
                    HalfWidth = (rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f)) * canvasScale,
                    ExtentUp = 27f * canvasScale,
                    ExtentDown = 7f * canvasScale,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, isInCombat, dist),
                    ShowNameplate = EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat, false, false),
                    Visible = true
                });
            }

            if (layoutList.Count == 0)
            {
                if (_overheadBarsParent != null && _overheadBarsParent.gameObject.activeSelf)
                    _overheadBarsParent.gameObject.SetActive(false);
                return;
            }

            if (_overheadBarsParent == null)
            {
                var g = new GameObject("NoZero_OverheadEnemyBars", typeof(RectTransform));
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

            RectTransform barsParentRt = _overheadBarsParent as RectTransform;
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
                if (barsParentRt == null
                    || !RectTransformUtility.ScreenPointToLocalPointInRectangle(barsParentRt, item.ResolvedScreenPos, uiCam, out Vector2 localPt)
                    || !IsFiniteFloat(localPt.x)
                    || !IsFiniteFloat(localPt.y))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                if (e.OverheadRoot == null) CreateEnemyOverheadBar(e);
                e.OverheadRoot.gameObject.SetActive(true);
                e.OverheadRoot.anchoredPosition = localPt;
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, true, false, item.ShowNameplate);
            }
        }

        private void CreateEnemyOverheadBar(NoZeroEnemyRuntime e)
        {
            var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
            var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank);
            e.OverheadStyled = styled;
            e.OverheadRoot = styled.RootRt;
            e.OverheadFill = styled.BarFill;
            e.OverheadLabel = styled.NameLabel;
        }

        private static void AddEnemyStatus(NoZeroEnemyRuntime e, StatusEffectType status, float durationSec)
        {
            if (e == null || status == StatusEffectType.None) return;
            for (int i = 0; i < e.Statuses.Count; i++)
            {
                if (e.Statuses[i].Type == status)
                {
                    e.Statuses[i].RemainingSeconds = Mathf.Max(e.Statuses[i].RemainingSeconds, durationSec);
                    return;
                }
            }
            e.Statuses.Add(new ActiveStatusEffect { Type = status, RemainingSeconds = durationSec });
        }

        private NoZeroEnemyRuntime FindEnemyByTransform(Transform hit)
        {
            if (hit == null) return null;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Root != null && (hit == e.Root || hit.IsChildOf(e.Root)))
                    return e;
            }
            return null;
        }

        private NoZeroEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            NoZeroEnemyRuntime best = null;
            float bestDist = float.MaxValue;
            Vector2 pos2 = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                float bodyR = Mathf.Max(0.45f, e.Spec.VisualHeightMeters * 0.25f);
                float surf = AutoCombatRules.SurfaceDistance(pos2, new Vector2(ep.x, ep.z), bodyR);
                if (surf > maxDist) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(e, maxDist)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, e.Root)) continue;
                if (best == null || surf < bestDist - 1e-4f)
                {
                    bestDist = surf;
                    best = e;
                }
            }
            return best;
        }

        private NoZeroEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            NoZeroEnemyRuntime best = null;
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

        private NoZeroEnemyRuntime FindNearestEngagedOrDamagedEnemy(Vector3 pos, float maxDist)
        {
            NoZeroEnemyRuntime bestEngaged = null;
            float bestEngagedDist = maxDist;
            NoZeroEnemyRuntime bestDamaged = null;
            float bestDamagedDist = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.Spec == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                bool isEngaged = e.IsEngaged || e.TelegraphTimer > 0.01f;
                bool isDamaged = e.MaxHp > 0f && e.Hp < e.MaxHp;
                if (!isEngaged && !isDamaged) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, e.Root.position.y)) continue;
                float d = Vector3.Distance(pos, e.Root.position);
                if (!IsFiniteFloat(d) || d >= maxDist) continue;
                if (isEngaged)
                {
                    if (d < bestEngagedDist) { bestEngagedDist = d; bestEngaged = e; }
                }
                else if (d < bestDamagedDist)
                {
                    bestDamagedDist = d;
                    bestDamaged = e;
                }
            }
            return bestEngaged != null ? bestEngaged : bestDamaged;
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

        private sealed class DriveBossCombatTargetAdapter : IWorldCombatTarget
        {
            private readonly NoZeroRuntimeController _owner;
            private readonly string _bossId;
            private readonly DriveBossDef _def;
            private Transform _cachedTransform;
            private Vector3 _lastKnownPos;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            public string BossId => _bossId;
            public float HitRadius => Mathf.Clamp((_def != null ? _def.ScaleMeters : 4.8f) * 0.42f, 0.9f, 4.0f);

            public DriveBossCombatTargetAdapter(NoZeroRuntimeController owner, string bossId, DriveBossDef def)
            {
                _owner = owner;
                _bossId = bossId;
                _def = def;
            }

            public void RefreshTransformAndPos(Transform root, Vector3 worldPos)
            {
                if (root != null) _cachedTransform = root;
                _lastKnownPos = worldPos;
            }

            public void ClearStatuses() => _statuses.Clear();

            private Transform ResolveTransform()
            {
                if (_cachedTransform == null && _owner != null && _owner._driveBossDirector != null)
                    _cachedTransform = _owner._driveBossDirector.transform.Find("DriveBosses_Roster/DB_Boss_" + _bossId);
                return _cachedTransform;
            }

            string IWorldCombatTarget.SpawnId => _bossId;
            string IWorldCombatTarget.SpeciesId => _bossId;
            string IWorldCombatTarget.DisplayName => _def != null ? _def.GetName(_owner != null && _owner.IsEnglish) : _bossId;
            int IWorldCombatTarget.Level => _def != null ? _def.Level : 1;
            bool IWorldCombatTarget.IsMiniBoss => _def != null && !_def.IsPhaseFinalBoss;
            bool IWorldCombatTarget.IsFinalBoss => _def != null && _def.IsPhaseFinalBoss;
            bool IWorldCombatTarget.IsBoss => true;
            MonsterCombatRank IWorldCombatTarget.Rank => MonsterCombatRank.UniqueBoss;
            bool IWorldCombatTarget.Alive
            {
                get => _owner != null && _owner._driveBossDirector != null && _owner._driveBossDirector.IsBossAlive(_bossId);
                set { }
            }
            float IWorldCombatTarget.Hp { get => ((IWorldCombatTarget)this).Alive ? 1f : 0f; set { } }
            float IWorldCombatTarget.MaxHp => _def != null ? Mathf.Max(1f, _def.MaxHp) : 1f;
            float IWorldCombatTarget.Defense => _def != null ? _def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => _def != null ? _def.ScaleMeters : 4.8f;
            int IWorldCombatTarget.BossPhase { get => 1; set { } }
            Vector3 IWorldCombatTarget.WorldPosition
            {
                get
                {
                    var tf = ResolveTransform();
                    if (tf != null) _lastKnownPos = tf.position;
                    return _lastKnownPos;
                }
            }
            Vector3 IWorldCombatTarget.HomePosition => ((IWorldCombatTarget)this).WorldPosition;
            Transform IWorldCombatTarget.Transform => ResolveTransform();
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => _statuses;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (_owner == null || _owner._driveBossDirector == null || !_owner._driveBossDirector.IsBossAlive(_bossId)) return;
                int finalDmg = Mathf.Max(1, rawDamage);
                _owner._driveBossDirector.RegisterExternalDamage(_bossId, finalDmg);
                var tf = ResolveTransform();
                Vector3 basePos = tf != null ? tf.position : _lastKnownPos;
                Vector3 popPos = basePos + Vector3.up * ((_def != null ? _def.ScaleMeters : 4.8f) + 0.35f);
                var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, popKind, isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            }

            void IWorldCombatTarget.ResetBossEncounterState() => _statuses.Clear();
        }

        private void InitializeDriveBosses()
        {
            Vector3 spawnAnchor = SampleDriveBossGround(new Vector3(
                NoZeroWorldData.ArenaCenterX + 36f, 0f, NoZeroWorldData.ArenaCenterZ - 28f));
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.NoZero,
                transform,
                spawnAnchor,
                SampleDriveBossGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : (_heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private static Vector3 SampleDriveBossGround(Vector3 pos)
            => new Vector3(pos.x, NoZeroWorldData.SampleWalkableFloorY(pos.x, pos.z, out _), pos.z);

        private void ApplyDriveBossDamageToHero(float damage, string skillName)
        {
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(damage)), skillName);
        }

        private DriveBossCombatTargetAdapter GetOrCreateDriveBossTarget(string bossId, Vector3 worldPos)
        {
            if (!_driveBossTargets.TryGetValue(bossId, out var adapter) || adapter == null)
            {
                adapter = new DriveBossCombatTargetAdapter(this, bossId, DriveBossPackCatalog.FindById(bossId));
                _driveBossTargets[bossId] = adapter;
            }
            Transform root = _driveBossDirector != null ? _driveBossDirector.transform.Find("DriveBosses_Roster/DB_Boss_" + bossId) : null;
            adapter.RefreshTransformAndPos(root, worldPos);
            return adapter;
        }

        private void AppendAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (_driveBossDirector == null || output == null) return;
            var defs = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.NoZero);
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def == null || !_driveBossDirector.IsBossAlive(def.BossId)) continue;
                var adapter = GetOrCreateDriveBossTarget(def.BossId, Vector3.zero);
                var tf = ((IWorldCombatTarget)adapter).Transform;
                if (tf != null) adapter.RefreshTransformAndPos(tf, tf.position);
                output.Add(adapter);
            }
        }

        private bool TryResolveClickedDriveBoss(Transform hitTransform, Vector3 hitPoint, out string bossId, out Vector3 bossPos)
        {
            bossId = "";
            bossPos = Vector3.zero;
            if (_driveBossDirector == null || hitTransform == null) return false;
            Transform cur = hitTransform;
            while (cur != null)
            {
                if (cur.name.StartsWith("DB_Boss_", StringComparison.Ordinal))
                {
                    string candidate = cur.name.Substring("DB_Boss_".Length);
                    if (_driveBossDirector.IsBossAlive(candidate))
                    {
                        bossId = candidate;
                        bossPos = cur.position;
                        return true;
                    }
                    return false;
                }
                if (cur == _driveBossDirector.transform) break;
                cur = cur.parent;
            }
            return false;
        }

        private bool HasAliveSelectedDriveBoss()
        {
            if (_driveBossDirector == null || string.IsNullOrEmpty(_selectedDriveBossId)) return false;
            if (_driveBossDirector.IsBossAlive(_selectedDriveBossId)) return true;
            _selectedDriveBossId = "";
            return false;
        }

        private bool TryGetSelectedDriveBossTarget(float maxRange, out DriveBossCombatTargetAdapter adapter)
        {
            adapter = null;
            if (!HasAliveSelectedDriveBoss()) return false;
            var candidate = GetOrCreateDriveBossTarget(_selectedDriveBossId, Vector3.zero);
            Vector3 bossPos = ((IWorldCombatTarget)candidate).WorldPosition;
            if (_heroActor != null)
            {
                float dx = bossPos.x - _heroActor.position.x;
                float dz = bossPos.z - _heroActor.position.z;
                float reach = maxRange + candidate.HitRadius;
                if (dx * dx + dz * dz > reach * reach) return false;
            }
            adapter = candidate;
            return true;
        }

        private bool TryGetNearestDriveBossTarget(Vector3 pos, float maxRange, out DriveBossCombatTargetAdapter adapter)
        {
            adapter = null;
            if (_driveBossDirector == null) return false;
            if (!_driveBossDirector.TryGetNearestAliveBoss(pos, maxRange + 4.0f, out string bossId, out Vector3 worldPos, out float hitRadius))
                return false;
            float dx = worldPos.x - pos.x;
            float dz = worldPos.z - pos.z;
            float reach = maxRange + hitRadius;
            if (dx * dx + dz * dz > reach * reach) return false;
            adapter = GetOrCreateDriveBossTarget(bossId, worldPos);
            return true;
        }

        private void TryTickDriveBossAutoAttack(UnifiedWorldCombatService svc, float dt, float basicAttackRange)
        {
            if (_heroActor == null || _driveBossDirector == null) return;
            if (!HasAliveSelectedDriveBoss())
            {
                if (!TryGetNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var autoDb))
                    return;
                _selectedDriveBossId = autoDb.BossId;
            }
            var dbTarget = GetOrCreateDriveBossTarget(_selectedDriveBossId, Vector3.zero);
            var dbIface = (IWorldCombatTarget)dbTarget;
            if (dbIface.Transform == null || !svc.IsPlanetTargetValidForAutoAttack(dbIface, AutoAttackToggleRules.LeashMeters))
            {
                _selectedDriveBossId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                return;
            }
            Vector3 heroPos = _heroActor.position;
            Vector3 dbPos = dbIface.WorldPosition;
            Vector3 toB = dbPos - heroPos;
            toB.y = 0f;
            float bodyR = dbTarget.HitRadius;
            float dist = AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(dbPos.x, dbPos.z), bodyR);
            if (dist > basicAttackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(dbIface, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveBossId = "";
                else
                {
                    Vector3 chaseGoal = ResolveAutoChaseGoal(dbPos, dbIface.Transform);
                    svc.SetPlanetAutoMoveGoal(chaseGoal, ref _moveTargetPos, ref _hasMoveTarget);
                }
            }
            else
            {
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                if (toB.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toB.normalized, Vector3.up), 14f * dt);
                if (svc.BasicAttackCooldown <= 0f)
                    svc.ExecuteBasicAttack(dbIface);
            }
        }
    }
}
