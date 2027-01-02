using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.MarDeNevoa;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.MarDeNevoa
{
    public sealed partial class MarDeNevoaRuntimeController : IWorldCombatHost
    {
        internal sealed class MarDeNevoaEnemyRuntime : IWorldCombatTarget
        {
            public MarDeNevoaRuntimeController Owner;
            public MarDeNevoaEnemySpawnSpec Spec;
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
            public DamagePopupKind ActiveSkillDamageKind = DamagePopupKind.Lightning;
            public GameObject TelegraphRingGo;
            public int BossPhase = 1;
            public bool Enraged;
            public bool IsEngaged;
            public bool Alive = true;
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
                IsEngaged = false;
                TelegraphTimer = 0f;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = 5.4f;
                Statuses.Clear();
                if (TelegraphRingGo != null) { Destroy(TelegraphRingGo); TelegraphRingGo = null; }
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

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private readonly List<MarDeNevoaEnemyRuntime> _enemies = new List<MarDeNevoaEnemyRuntime>();
        private MarDeNevoaEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private DriveBossRuntimeDirector _driveBossDirector;
        private readonly List<DriveBossCombatProxy> _driveBossProxies = new List<DriveBossCombatProxy>(2);
        private string _selectedDriveBossId = "";
        private DriveMonsterFieldDirector _driveMonsterDirector;
        private readonly List<DriveMonsterCombatProxy> _driveMonsterProxies = new List<DriveMonsterCombatProxy>(12);
        private string _selectedDriveMonsterId = "";
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private bool _hordeSpawned;
        private readonly System.Random _combatRng = new System.Random(9099);
        private const float EnemyMaxStepUpMeters = 0.75f;
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private readonly Transform[] _enemyIgnoreScratch = new Transform[2];
        private Transform[] _enemySepIgnoreBuf = new Transform[8];
        private Vector3 _enemyMoveHomePos;
        private float _enemyMoveMaxLeashSq;
        private float _enemyMoveCurHomeDistSq;
        private float _enemyMoveFromY;
        private Func<float, float, bool> _enemyIsWalkableXZDelegate;
        private Func<float, float, float> _enemySampleFloorYDelegate;

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 9099));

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
            => MarDeNevoaWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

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

        public void ResetAliveBossesAndTelegraphs()
        {
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                e.IsEngaged = false;
                e.TelegraphTimer = 0f;
                e.ActiveSkillName = "";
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
                    e.DeathHideTimer = -1f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = 5.4f;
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
            ClearDriveProxyStatuses();
            _heroUnit?.Statuses?.Clear();
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            target = null;
            if (_heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;

            if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null
                && Vector3.Distance(heroPos, _selectedPlanetaryEnemy.Transform.position) <= maxRange)
            {
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
                target = _selectedPlanetaryEnemy;
                return true;
            }
            if (TryGetSelectedDriveBossTarget(maxRange, out var selectedDbProxy))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = "";
                target = selectedDbProxy;
                return true;
            }
            if (TryGetSelectedDriveMonsterTarget(maxRange, out var selectedDmProxy))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                target = selectedDmProxy;
                return true;
            }
            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null
                && Vector3.Distance(heroPos, _selectedEnemy.Root.position) <= maxRange)
            {
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
                target = _selectedEnemy;
                return true;
            }

            bool hasExplicitAlive = (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null)
                || HasAliveSelectedDriveBoss()
                || HasAliveSelectedDriveMonster()
                || (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null);

            IWorldCombatTarget bestTarget = FindNearestAliveEnemy(heroPos, maxRange);
            IWorldCombatTarget pNear = _planetaryDirector != null ? _planetaryDirector.FindNearestAlive(heroPos, maxRange) : null;
            if (pNear != null && (bestTarget == null || MeasureTargetSurfaceDistance(heroPos, pNear) < MeasureTargetSurfaceDistance(heroPos, bestTarget)))
                bestTarget = pNear;
            if (TryGetDriveBossTargetIfPreferred(heroPos, maxRange, bestTarget, out var dbProxy, out _))
                bestTarget = dbProxy;
            if (TryGetDriveMonsterTargetIfPreferred(heroPos, maxRange, bestTarget, out var dmProxy, out _))
                bestTarget = dmProxy;

            if (bestTarget != null && !hasExplicitAlive)
            {
                if (bestTarget is MarDeNevoaEnemyRuntime leg)
                {
                    _selectedEnemy = leg;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
                else if (bestTarget is DriveBossCombatProxy dbp)
                {
                    _selectedDriveBossId = dbp.BossId;
                    _selectedDriveMonsterId = "";
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                }
                else if (bestTarget is DriveMonsterCombatProxy dmp)
                {
                    _selectedDriveMonsterId = dmp.MonsterId;
                    _selectedDriveBossId = "";
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                }
                else
                {
                    _selectedPlanetaryEnemy = bestTarget;
                    _selectedEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
            }

            target = bestTarget;
            return bestTarget != null;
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
            AppendAliveDriveMonsterTargets(output);
        }

        private void SpawnAllMarDeNevoaEnemies()
        {
            var specs = MarDeNevoaWorldData.GetEnemySpawns();
            var host = new GameObject("MarDeNevoa_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new MarDeNevoaAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            if (_progress != null && _progress.DilemmaChoice != MarDeNevoaDilemmaChoice.None)
                SpawnDilemmaHordeReinforcementsIfNeeded();

            InitializeDriveBossDirector();
            InitializeDriveMonsterDirector();
        }

        private void SpawnSingleEnemy(MarDeNevoaEnemySpawnSpec spec, Transform parent, MarDeNevoaAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsFinalBoss && _progress != null && _progress.DreadnoughtBossDefeated) return;

            float fy = MarDeNevoaWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                var dummySpec = new MarDeNevoaAssetSlotSpec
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
                var mat = loader.GetOrCreateMaterial("EnemyHull", new Color(0.28f, 0.34f, 0.44f), 0.5f, 0.5f, new Color(0.22f, 0.72f, 1.00f));
                var fallbackGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    spec.SpawnId + "_Fallback", root.transform,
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
            bool enraged = spec.IsFinalBoss && _progress != null && _progress.DilemmaChoice == MarDeNevoaDilemmaChoice.CompassionFullTide;
            float baseHp = curveSnap.MaxHp * (spec.IsFinalBoss && _progress != null ? _progress.BossHpMultiplier : 1f);
            float baseAtk = curveSnap.Atk * (enraged ? 1.28f : 1.0f);

            var enemy = new MarDeNevoaEnemyRuntime
            {
                Owner = this,
                Spec = spec,
                Root = root.transform,
                HomePos = root.transform.position,
                MaxHp = baseHp,
                Hp = baseHp,
                Attack = baseAtk,
                Defense = curveSnap.Def,
                Enraged = enraged,
                AttackCooldown = 1.4f,
                SkillCooldown = spec.IsFinalBoss ? 5.0f : 7.4f,
                HitCollider = cap,
                Animator = enemyAnim
            };
            _enemies.Add(enemy);
        }

        private void ApplyDilemmaStateToBossAndHorde()
        {
            bool enraged = _progress != null && _progress.DilemmaChoice == MarDeNevoaDilemmaChoice.CompassionFullTide;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.Alive && e.Spec.IsFinalBoss)
                {
                    float mult = _progress != null ? _progress.BossHpMultiplier : 1f;
                    e.MaxHp = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(e.Spec.Level, MonsterCombatRank.UniqueBoss).MaxHp * mult;
                    e.Hp = e.MaxHp;
                    e.Enraged = enraged;
                    if (enraged) e.Attack *= 1.28f;
                }
            }
            SpawnDilemmaHordeReinforcementsIfNeeded();
        }

        private void SpawnDilemmaHordeReinforcementsIfNeeded()
        {
            if (_hordeSpawned || _world?.WorldRoot == null || _progress == null) return;
            // Horda Brutal real (9 inimigos na Provacao da Mare Inteira, 2 na Terceira Via, 0 no Atalho)
            int extra = _progress.DilemmaChoice == MarDeNevoaDilemmaChoice.CompassionFullTide
                ? 9
                : (_progress.DilemmaChoice == MarDeNevoaDilemmaChoice.ThirdWayGravitySextant ? 2 : 0);
            if (extra <= 0) return;

            _hordeSpawned = true;
            var host = _world.WorldRoot.transform.Find("MarDeNevoa_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new MarDeNevoaAssetSlotLoader();
            for (int i = 0; i < extra; i++)
            {
                float angle = (i / (float)extra) * Mathf.PI * 2f;
                bool heavy = (i % 3) == 0;
                var sp = new MarDeNevoaEnemySpawnSpec
                {
                    SpawnId = $"nevoa_horde_{i + 1:00}",
                    SpeciesId = heavy ? "anu_omega_sentinel" : "eclipse_hollow_knight",
                    DisplayNamePt = heavy ? "Artilheiro de Furia Imperial" : "Abordador da Horda Brutal",
                    DisplayNameEn = heavy ? "Imperial Fury Gunner" : "Brutal Horde Boarder",
                    Zone = MarDeNevoaZoneId.Zone09d_ConvesEncouracadoImperial,
                    Level = heavy ? 91 : 90,
                    IsHordeReinforcement = true,
                    PosX = MarDeNevoaWorldData.ArenaCenterX + Mathf.Cos(angle) * 26f,
                    PosZ = MarDeNevoaWorldData.ArenaCenterZ - 8f + Mathf.Sin(angle) * 20f,
                    PatrolRadius = 8f,
                    DropInModelPath = $"{MarDeNevoaWorldData.DropInModelsRoot}/Monsters/monster_horde",
                    FallbackModelPath = heavy ? "Models/Monsters/monster_abyssal_paladin" : "Models/Monsters/monster_eclipse_hollow_knight",
                    VisualHeightMeters = heavy ? 2.55f : 2.25f
                };
                SpawnSingleEnemy(sp, host, loader);
            }
        }

        private void HandleWorldLeftClick(Vector2 screenPos)
        {
            if (MainCamera == null) return;
            Ray ray = MainCamera.ScreenPointToRay(screenPos);
            if (EnsureCombatService().TryHandleJackpotClick(ray)) return;
            if (Physics.Raycast(ray, out var hit, 220f))
            {
                if (TryHandlePlanetaryMonsterClick(hit.transform))
                {
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                    return;
                }
                var clicked = FindEnemyByTransform(hit.transform);
                if (clicked != null && clicked.Alive)
                {
                    _selectedEnemy = clicked;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clicked.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clicked.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return;
                }
                if (TryHandleDriveBossClick(hit.transform))
                    return;
                if (TryHandleDriveMonsterClick(hit.transform))
                    return;

                float y = MarDeNevoaWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok)
                {
                    _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z);
                    _hasMoveTarget = true;
                    EnsureCombatService().CancelJackpotChase();
                }
            }
        }

        private float ResolveHeroBasicAttackRange()
        {
            const float fallback = 3.5f;
            if (_heroUnit == null) return fallback;
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, null);
            float reach = (profile != null && profile.IsRanged) ? profile.ReachMeters : fallback;
            return Mathf.Clamp(reach, fallback, 7.5f);
        }

        private static float MeasureTargetSurfaceDistance(Vector3 fromPos, IWorldCombatTarget target)
        {
            if (target == null) return float.MaxValue;
            Vector3 tp = target.WorldPosition;
            float bodyR = Mathf.Max(0.45f, target.VisualHeightMeters * 0.25f);
            return AutoCombatRules.SurfaceDistance(
                new Vector2(fromPos.x, fromPos.z),
                new Vector2(tp.x, tp.z),
                bodyR);
        }

        private bool TryAcquireBestAutoAttackTarget(
            UnifiedWorldCombatService svc,
            float maxDist,
            out MarDeNevoaEnemyRuntime legacyPick,
            out IWorldCombatTarget planetaryPick)
        {
            legacyPick = null;
            planetaryPick = null;
            if (_heroActor == null || svc == null) return false;

            Vector3 heroPos = _heroActor.position;
            var legacyCand = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            var planetCand = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    t => svc.IsPlanetTargetValidForAutoAttack(t, maxDist))
                : null;

            float dLegacy = legacyCand != null ? MeasureTargetSurfaceDistance(heroPos, legacyCand) : float.MaxValue;
            float dPlanet = planetCand != null ? MeasureTargetSurfaceDistance(heroPos, planetCand) : float.MaxValue;
            if (legacyCand != null && dLegacy <= dPlanet)
            {
                legacyPick = legacyCand;
                return true;
            }
            if (planetCand != null)
            {
                planetaryPick = planetCand;
                return true;
            }
            return false;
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
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive)
                    && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive)
                    && !HasAliveSelectedDriveBoss()
                    && !HasAliveSelectedDriveMonster())
                {
                    if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nearLegacy, out var nearPlanetary))
                    {
                        _selectedEnemy = nearLegacy;
                        _selectedPlanetaryEnemy = nearPlanetary;
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
                }
            }

            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, ResolveSelectedCombatTargetForJackpot(), attackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                bool hasExplicitDriveBoss = HasAliveSelectedDriveBoss();
                bool hasExplicitDriveMonster = !hasExplicitDriveBoss && HasAliveSelectedDriveMonster();
                bool hasExplicitPlanetary = !hasExplicitDriveBoss && !hasExplicitDriveMonster
                    && _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive;

                bool handled = false;
                if (hasExplicitDriveBoss)
                    handled = TryForwardAutoAttackToDriveBoss(svc, dt, attackRange, null, ref _moveTargetPos, ref _hasMoveTarget);
                else if (hasExplicitDriveMonster)
                    handled = TryForwardAutoAttackToDriveMonster(svc, dt, attackRange, null, ref _moveTargetPos, ref _hasMoveTarget);
                else if (hasExplicitPlanetary)
                    handled = TryTickPlanetaryAutoAttack(svc, dt, attackRange);

                if (!handled)
                {
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    bool hasAliveAfterCheck = HasAliveSelectedDriveBoss()
                        || HasAliveSelectedDriveMonster()
                        || (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                        || (_selectedEnemy != null && _selectedEnemy.Alive);

                    if (!hasAliveAfterCheck)
                    {
                        MarDeNevoaEnemyRuntime legacyCand = null;
                        IWorldCombatTarget planetCand = null;
                        TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out legacyCand, out planetCand);
                        IWorldCombatTarget baseCand = (IWorldCombatTarget)legacyCand ?? planetCand;

                        DriveBossCombatProxy dbCand = null;
                        DriveMonsterCombatProxy dmCand = null;
                        if (_heroActor != null)
                        {
                            IWorldCombatTarget curBest = baseCand;
                            if (TryGetDriveBossTargetIfPreferred(_heroActor.position, attackRange, curBest, out var tryDb, out _))
                            {
                                dbCand = tryDb;
                                curBest = tryDb;
                            }
                            if (TryGetDriveMonsterTargetIfPreferred(_heroActor.position, attackRange, curBest, out var tryDm, out _))
                            {
                                dmCand = tryDm;
                                dbCand = null;
                            }
                        }

                        if (dmCand != null)
                        {
                            _selectedDriveMonsterId = dmCand.MonsterId;
                            _selectedDriveBossId = "";
                            _selectedEnemy = null;
                            _selectedPlanetaryEnemy = null;
                            handled = TryForwardAutoAttackToDriveMonster(svc, dt, attackRange, null, ref _moveTargetPos, ref _hasMoveTarget);
                        }
                        else if (dbCand != null)
                        {
                            _selectedDriveBossId = dbCand.BossId;
                            _selectedDriveMonsterId = "";
                            _selectedEnemy = null;
                            _selectedPlanetaryEnemy = null;
                            handled = TryForwardAutoAttackToDriveBoss(svc, dt, attackRange, null, ref _moveTargetPos, ref _hasMoveTarget);
                        }
                        else if (legacyCand != null || planetCand != null)
                        {
                            _selectedEnemy = legacyCand;
                            _selectedPlanetaryEnemy = planetCand;
                            _selectedDriveBossId = "";
                            _selectedDriveMonsterId = "";
                        }
                    }

                    if (!handled)
                    {
                        if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                        {
                            TryTickPlanetaryAutoAttack(svc, dt, attackRange);
                        }
                        else if (_heroActor != null && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                        {
                            Vector3 heroPos = _heroActor.position;
                            Vector3 targetPos = _selectedEnemy.Root.position;
                            Vector3 toE = targetPos - heroPos;
                            toE.y = 0f;
                            float bodyR = Mathf.Max(0.45f, _selectedEnemy.Spec != null ? _selectedEnemy.Spec.VisualHeightMeters * 0.25f : 0.45f);
                            float dist = AutoCombatRules.SurfaceDistance(
                                new Vector2(heroPos.x, heroPos.z),
                                new Vector2(targetPos.x, targetPos.z),
                                bodyR);
                            if (dist > attackRange)
                            {
                                if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                                    _selectedEnemy = null;
                                else
                                    svc.SetPlanetAutoMoveGoal(ResolveAutoChaseGoal(heroPos, targetPos, _selectedEnemy.Root), ref _moveTargetPos, ref _hasMoveTarget);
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
                    }
                }
            }
            else if (manualAutoPaused)
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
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
                    {
                        paused.IsEngaged = false;
                        paused.Animator?.SetMoving(false, 0f);
                    }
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

                Vector3 ePos = e.Root.position;
                Vector3 toHero = heroPos - ePos;
                toHero.y = 0f;
                float dist = toHero.magnitude;
                float aggro = e.Spec.IsFinalBoss ? 34f : 18f;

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
                    e.IsEngaged = false;
                    e.Animator?.SetMoving(false, 0f);
                    return;
                }

                if (e.Spec.IsFinalBoss && e.BossPhase == 1 && (e.Hp / Mathf.Max(1f, e.MaxHp)) <= 0.50f)
                {
                    e.BossPhase = 2;
                    e.Attack *= 1.18f;
                    ShowToast(IsEnglish
                        ? "DREADNOUGHT CAPTAIN: FULL BROADSIDE! ALL HANDS TO BATTLE STATIONS!"
                        : "CAPITAO DO ENCOURACADO: FOGO MAXIMO! PROTEJAM A PONTE!", 4.2f);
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
                        if (dist <= e.TelegraphRadius)
                        {
                            int dmg = Mathf.RoundToInt(e.Attack * (e.Spec.IsFinalBoss ? (e.Enraged ? 2.1f : 1.75f) : 1.4f));
                            ApplyDamageToHero(dmg, e.ActiveSkillName, e.ActiveSkillDamageKind);
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (dist <= aggro)
                {
                    e.IsEngaged = true;
                    Vector3 faceDir = toHero.sqrMagnitude > 0.01f ? toHero.normalized : Vector3.zero;
                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    float range = e.Spec.IsFinalBoss ? 8.5f : 3.4f;
                    if (dist > range)
                    {
                        if (dt > 0f && dist > 0.01f)
                        {
                            float spd = e.Spec.IsFinalBoss ? (e.Enraged ? 5.2f : 4.3f) : 4.9f;
                            Vector3 desiredDir = toHero / dist;
                            float stepDist = spd * dt;
                            float bodyR = ResolveEnemyBodyRadius(e);
                            float bodyH = ResolveEnemyBodyHeight(e);
                            if (!_enemyDetourSides.TryGetValue(e.Root, out int preferredSide) || preferredSide == 0)
                                preferredSide = (i & 1) == 0 ? 1 : -1;

                            float maxLeash = aggro + 18f;
                            _enemyMoveHomePos = e.HomePos;
                            _enemyMoveMaxLeashSq = maxLeash * maxLeash;
                            _enemyMoveFromY = ePos.y;
                            float hdx = ePos.x - e.HomePos.x;
                            float hdz = ePos.z - e.HomePos.z;
                            _enemyMoveCurHomeDistSq = hdx * hdx + hdz * hdz;

                            if (_enemyIsWalkableXZDelegate == null)
                                _enemyIsWalkableXZDelegate = IsEnemyCandidateWalkableXZ;
                            if (_enemySampleFloorYDelegate == null)
                                _enemySampleFloorYDelegate = SampleEnemyFloorY;

                            _enemyIgnoreScratch[0] = e.Root;
                            _enemyIgnoreScratch[1] = _heroActor;

                            if (CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                    ePos,
                                    desiredDir,
                                    stepDist,
                                    bodyR,
                                    bodyH,
                                    EnemyMaxStepUpMeters,
                                    ref preferredSide,
                                    _enemyIsWalkableXZDelegate,
                                    _enemySampleFloorYDelegate,
                                    out Vector3 outFeet,
                                    out Vector3 outDirXZ,
                                    _enemyIgnoreScratch))
                            {
                                if (IsFiniteVec3(outFeet))
                                {
                                    float movedX = outFeet.x - ePos.x;
                                    float movedZ = outFeet.z - ePos.z;
                                    float movedDistXZ = Mathf.Sqrt(movedX * movedX + movedZ * movedZ);
                                    if (movedDistXZ > 0.0001f)
                                    {
                                        e.Root.position = outFeet;
                                        moved = true;
                                        moveSpd = Mathf.Min(spd, movedDistXZ / dt);
                                    }
                                }
                                if (outDirXZ.sqrMagnitude > 0.01f && IsFiniteVec3(outDirXZ))
                                    faceDir = outDirXZ.normalized;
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
                            e.SkillCooldown = e.Spec.IsFinalBoss ? (e.BossPhase >= 2 ? 5.2f : 6.6f) : 8.5f;
                            e.ActiveSkillName = e.Spec.IsFinalBoss
                                ? (e.Enraged ? "CANHAO EMP EM FURIA" : "BOMBARDIO IONICO IMPERIAL")
                                : "PULSO EMP";
                            e.TelegraphDuration = e.Spec.IsFinalBoss ? 1.15f : 0.90f;
                            e.TelegraphRadius = e.Spec.IsFinalBoss ? 8.2f : 5.0f;
                            e.TelegraphTimer = e.TelegraphDuration;
                            e.Animator?.PlaySkill(e.BossPhase >= 2);
                            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(
                                e.Root.position, e.TelegraphRadius, new Color(0.26f, 0.84f, 1.00f, 0.48f));
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.45f : 1.75f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null, DamagePopupKind.Lightning);
                        }
                    }

                    if (faceDir.sqrMagnitude > 0.01f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(faceDir, Vector3.up), 8f * dt);

                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.IsEngaged = false;
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }

            _enemyIgnoreScratch[0] = null;
            _enemyIgnoreScratch[1] = null;

            ResolveEnemyToEnemySeparation(dt);
        }

        private static float ResolveEnemyBodyRadius(MarDeNevoaEnemyRuntime e)
        {
            float h = e != null && e.Spec != null ? e.Spec.VisualHeightMeters : 2.0f;
            return Mathf.Clamp(h * 0.25f, 0.45f, 1.15f);
        }

        private static float ResolveEnemyBodyHeight(MarDeNevoaEnemyRuntime e)
        {
            float h = e != null && e.Spec != null ? e.Spec.VisualHeightMeters : 1.8f;
            return Mathf.Clamp(h, 1.6f, 2.8f);
        }

        private static bool IsFiniteVec3(Vector3 v)
        {
            return !float.IsNaN(v.x) && !float.IsInfinity(v.x)
                && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
                && !float.IsNaN(v.z) && !float.IsInfinity(v.z);
        }

        private bool IsEnemyCandidateWalkableXZ(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return false;
            float dx = x - _enemyMoveHomePos.x;
            float dz = z - _enemyMoveHomePos.z;
            float distSq = dx * dx + dz * dz;
            if (distSq > _enemyMoveMaxLeashSq && distSq >= _enemyMoveCurHomeDistSq)
                return false;
            float ny = MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool ok);
            return ok && Mathf.Abs(ny - _enemyMoveFromY) <= 2.8f;
        }

        private float SampleEnemyFloorY(float x, float z)
        {
            float ny = MarDeNevoaWorldData.SampleWalkableFloorY(x, z, out bool ok);
            return ok ? ny : _enemyMoveFromY;
        }

        private void ResolveEnemyToEnemySeparation(float dt)
        {
            if (dt <= 0f || _enemies.Count < 2) return;
            const float maxSepSpeed = 2.6f;
            float maxPush = maxSepSpeed * dt;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var a = _enemies[i];
                if (a == null || !a.Alive || a.Root == null || a.TelegraphTimer > 0f) continue;

                Vector3 posA = a.Root.position;
                if (!IsFiniteVec3(posA)) continue;

                float rA = ResolveEnemyBodyRadius(a);
                float pushX = 0f;
                float pushZ = 0f;

                for (int j = 0; j < _enemies.Count; j++)
                {
                    if (i == j) continue;
                    var b = _enemies[j];
                    if (b == null || !b.Alive || b.Root == null) continue;

                    Vector3 posB = b.Root.position;
                    if (!IsFiniteVec3(posB)) continue;
                    if (Mathf.Abs(posA.y - posB.y) > 2.2f) continue;

                    float rB = ResolveEnemyBodyRadius(b);
                    float cA = (a.HitCollider != null && a.HitCollider.enabled) ? Mathf.Min(a.HitCollider.radius, 1.45f) : rA;
                    float cB = (b.HitCollider != null && b.HitCollider.enabled) ? Mathf.Min(b.HitCollider.radius, 1.45f) : rB;
                    float minDist = Mathf.Max(0.95f, Mathf.Max(rA + rB, Mathf.Max(cA + rB, rA + cB) + 0.05f));
                    float dx = posA.x - posB.x;
                    float dz = posA.z - posB.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq >= minDist * minDist) continue;

                    float dist = Mathf.Sqrt(distSq);
                    float overlap = minDist - dist;
                    float dirX;
                    float dirZ;
                    if (dist > 0.001f)
                    {
                        dirX = dx / dist;
                        dirZ = dz / dist;
                    }
                    else
                    {
                        float angle = ((i * 73 + j * 19) & 15) * (Mathf.PI * 2f / 16f);
                        dirX = Mathf.Cos(angle);
                        dirZ = Mathf.Sin(angle);
                    }

                    float share = b.TelegraphTimer > 0f ? 1.0f : 0.5f;
                    pushX += dirX * (overlap * share);
                    pushZ += dirZ * (overlap * share);
                }

                float pushMag = Mathf.Sqrt(pushX * pushX + pushZ * pushZ);
                if (pushMag < 0.002f) continue;
                if (pushMag > maxPush)
                {
                    float scale = maxPush / pushMag;
                    pushX *= scale;
                    pushZ *= scale;
                }

                float candX = posA.x + pushX;
                float candZ = posA.z + pushZ;
                if (float.IsNaN(candX) || float.IsInfinity(candX) || float.IsNaN(candZ) || float.IsInfinity(candZ))
                    continue;

                float aggro = a.Spec != null && a.Spec.IsFinalBoss ? 34f : 18f;
                float maxLeash = aggro + 18f;
                float hdxA = posA.x - a.HomePos.x;
                float hdzA = posA.z - a.HomePos.z;
                float curHomeSq = hdxA * hdxA + hdzA * hdzA;
                float hdxC = candX - a.HomePos.x;
                float hdzC = candZ - a.HomePos.z;
                float candHomeSq = hdxC * hdxC + hdzC * hdzC;
                if (candHomeSq > maxLeash * maxLeash && candHomeSq >= curHomeSq)
                    continue;

                float ny = MarDeNevoaWorldData.SampleWalkableFloorY(candX, candZ, out bool walkable);
                if (!walkable || Mathf.Abs(ny - posA.y) > 2.2f)
                    continue;

                int neededIgnore = _enemies.Count + 1;
                if (_enemySepIgnoreBuf.Length < neededIgnore)
                    _enemySepIgnoreBuf = new Transform[neededIgnore];

                int ignoreCount = 0;
                _enemySepIgnoreBuf[ignoreCount++] = a.Root;
                if (_heroActor != null) _enemySepIgnoreBuf[ignoreCount++] = _heroActor;
                for (int k = 0; k < _enemies.Count; k++)
                {
                    if (k == i) continue;
                    var other = _enemies[k];
                    if (other != null && other.Alive && other.Root != null)
                        _enemySepIgnoreBuf[ignoreCount++] = other.Root;
                }
                for (int k = ignoreCount; k < _enemySepIgnoreBuf.Length; k++)
                    _enemySepIgnoreBuf[k] = null;

                Vector3 candFeet = new Vector3(candX, ny, candZ);
                float hA = ResolveEnemyBodyHeight(a);
                bool blocked = CharacterCollisionSweep.IsBlockedAt(
                    candFeet, ny, rA, hA, EnemyMaxStepUpMeters, _enemySepIgnoreBuf);

                for (int k = 0; k < ignoreCount; k++)
                    _enemySepIgnoreBuf[k] = null;

                if (blocked) continue;

                a.Root.position = candFeet;
            }
        }

        private void DealDamageToEnemy(MarDeNevoaEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            int finalDmg = Mathf.Max(1, rawDmg);
            e.Hp = Mathf.Max(0f, e.Hp - finalDmg);
            Vector3 popPos = (e.Root != null ? e.Root.position : _heroActor.position) + Vector3.up * (e.Spec.VisualHeightMeters + 0.35f);
            FloatingDamageNumberSystem.Spawn(popPos, finalDmg, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
            if (!string.IsNullOrEmpty(skillTag))
                FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            if (e.Hp <= 0f) OnEnemyDefeated(e);
            else e.Animator?.PlayHit();
        }

        private void OnEnemyDefeated(MarDeNevoaEnemyRuntime e)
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
            if (e.Root != null)
            {
                _enemyDetourSides.Remove(e.Root);
                e.DeathHideTimer = DeathAnimHideDelaySeconds;
            }

            float respawn = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);
            e.RespawnTimer = e.Spec.IsHordeReinforcement ? -1f : respawn;

            if (e.Spec.IsHordeReinforcement && !HasAliveDilemmaWaveEnemies())
            {
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "✦ Horda do dilema derrotada! Altar do Sextante Vivo e extracao liberados.",
                    "✦ Dilemma horde cleared! Living Sextant altar and extraction unlocked."), 4.6f);
            }

            if (e.Spec.IsFinalBoss)
            {
                _progress.DreadnoughtBossDefeated = true;
                string bossUniqueId = PlanetDiscover.Core.Items.BossUniqueItemRules.GetCanonicalBossUniqueItemIdForSpecies(MarDeNevoaIds.DreadnoughtCaptainBossId);
                if (!string.IsNullOrEmpty(bossUniqueId) && _session?.Inventory != null && _session.Inventory.GetCount(bossUniqueId) <= 0)
                {
                    if (!_session.Inventory.TryAddItemWithReason(bossUniqueId, 1, out _))
                    {
                        WorldLootDropManager.EnsureForScene(gameObject.scene)?.SpawnMonsterLootDrops(
                            deathPos, 0,
                            new[] { new RolledDropResult { ItemId = bossUniqueId, Quantity = 1, RarityTier = PlanetDiscover.Core.Items.EquipmentRarityTier.BossUnique } },
                            (p, unused) => MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out _),
                            p => { MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok); return ok; });
                        ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                            "Inventario cheio! Reliquia do Capitao caiu no chao — colete com [F]!",
                            "Inventory full! Captain's unique relic dropped on the ground — press [F]!"), 5.5f);
                    }
                }
                if (_progress.AreRefugeesSaved) _progress.FreightersEscortedSafe = 3;
                if (_world?.LivingSextantAltarRoot != null)
                    _world.LivingSextantAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(PlanetDiscover.Core.LocalizationCatalog.T(
                    "✦ CAPITAO DO ENCOURACADO IMPERIAL DERROTADO! Reivindique o Sextante Vivo [F] no altar!",
                    "✦ IMPERIAL DREADNOUGHT CAPTAIN DEFEATED! Claim the Living Sextant [F] on the stern altar!"), 5.5f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                if (AutoAttackToggleState.Enabled && _heroActor != null && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster())
                {
                    var svc = EnsureCombatService();
                    if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nextLegacy, out var nextPlanetary))
                    {
                        _selectedEnemy = nextLegacy;
                        _selectedPlanetaryEnemy = nextPlanetary;
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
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
            if (AutoAttackToggleState.Enabled && !hasPlanetaryTarget && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster() && (_selectedEnemy == null || !_selectedEnemy.Alive) && _heroActor != null)
            {
                var svc = EnsureCombatService();
                if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.LeashMeters, out var nearLegacy, out var nearPlanetary))
                {
                    _selectedEnemy = nearLegacy;
                    _selectedPlanetaryEnemy = nearPlanetary;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerMarDeNevoaDeathRewind();
        }

        private void TriggerMarDeNevoaDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = "";
            _selectedDriveMonsterId = "";
            _heroUnit?.Statuses?.Clear();
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearDriveProxyStatuses();
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out _, out _);

            TimeLoopRewindOverlay.Play(PlanetDiscover.Core.LocalizationCatalog.T(
                "Derrotado no Mar de Nevoa Omega — Retornando ao ultimo Checkpoint...",
                "Defeated in the Omega Mist Sea — Returning to the last Checkpoint..."), midRestore: () =>
            {
                _isRewindingDeath = false;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
                _heroUnit?.Statuses?.Clear();
                ResetAliveBossesAndTelegraphs();
                if (_session?.PlayerSquad != null)
                {
                    foreach (var u in _session.PlayerSquad)
                    {
                        if (u == null) continue;
                        u.CurrentHp = u.MaxHp;
                        u.CurrentMp = u.MaxMp;
                        u.Statuses?.Clear();
                    }
                }
                float rx = MarDeNevoaWorldData.DefaultSpawnX;
                float rz = MarDeNevoaWorldData.DefaultSpawnZ;
                if (_progress.ActivatedCheckpoints.Contains(MarDeNevoaIds.Checkpoint02StormEye))
                {
                    bool foundCp02 = false;
                    if (_world != null)
                    {
                        for (int i = 0; i < _world.Interactables.Count; i++)
                        {
                            var st = _world.Interactables[i];
                            if (st != null && string.Equals(st.InteractRefId, MarDeNevoaIds.Checkpoint02StormEye, StringComparison.OrdinalIgnoreCase))
                            {
                                rx = st.transform.position.x;
                                rz = st.transform.position.z;
                                foundCp02 = true;
                                break;
                            }
                        }
                    }
                    if (!foundCp02) { rx = -18f; rz = -12f; }
                }
                _floorY = MarDeNevoaWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                _hasMoveTarget = false;
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(MarDeNevoaEnemyRuntime e)
        {
            if (e == null) return;
            if (e.OverheadStyled != null)
                e.OverheadStyled.SetVisible(false);
            if (e.OverheadRoot != null && e.OverheadRoot.gameObject.activeSelf)
                e.OverheadRoot.gameObject.SetActive(false);
        }

        private static bool IsEnemyInCombatOrDamaged(MarDeNevoaEnemyRuntime e)
        {
            if (e == null) return false;
            return e.IsEngaged
                || e.Hp < e.MaxHp
                || e.TelegraphTimer > 0f
                || (e.Statuses != null && e.Statuses.Count > 0);
        }

        private MarDeNevoaEnemyRuntime FindNearestEngagedOrDamagedEnemy(Vector3 pos, float maxDist)
        {
            MarDeNevoaEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || e.Spec == null || !e.Root.gameObject.activeInHierarchy) continue;
                if (!IsEnemyInCombatOrDamaged(e)) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, e.Root.position.y)) continue;
                float d = Vector3.Distance(pos, e.Root.position);
                if (d < bestD) { bestD = d; best = e; }
            }
            return best;
        }

        private void HideLegacyTargetAndOverheadUi()
        {
            _targetHeader?.Hide();
            WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            if (_overheadBarsParent != null)
                _overheadBarsParent.gameObject.SetActive(false);
            for (int i = 0; i < _enemies.Count; i++)
                HideEnemyOverheadBar(_enemies[i]);
        }

        private void UpdateTargetHeaderAndOverheadBars()
        {
            bool heroUnavailable = _heroActor == null
                || _isRewindingDeath
                || (_heroUnit != null && _heroUnit.CurrentHp <= 0)
                || IsUiBlockingMovement
                || MenuOpenState.BigMapOpen
                || MenuOpenState.IsAnyFullMenuOpen;

            if (heroUnavailable)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            MarDeNevoaEnemyRuntime selectedAlive =
                _selectedEnemy != null
                && _selectedEnemy.Alive
                && _selectedEnemy.Root != null
                && _selectedEnemy.Spec != null
                && _selectedEnemy.Root.gameObject.activeInHierarchy
                    ? _selectedEnemy
                    : null;

            bool planetaryOwnsHeader = _planetaryDirector != null
                && _planetaryDirector.ShouldSuppressLegacyTargetHeader(_selectedPlanetaryEnemy, _heroActor.position);

            if (_targetHeader != null)
            {
                var shown = planetaryOwnsHeader
                    ? null
                    : (selectedAlive ?? FindNearestEngagedOrDamagedEnemy(_heroActor.position, 14f));
                if (shown == null || !shown.Alive || shown.Root == null || shown.Spec == null || !shown.Root.gameObject.activeInHierarchy)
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
                        _heroUnit != null ? _heroUnit.Level : 90,
                        heroPct, shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null, showCast ? (Color?)new Color(0.28f, 0.86f, 1.00f) : null, IsEnglish);
                }
            }

            if (!planetaryOwnsHeader && selectedAlive != null)
            {
                float sDist = Vector3.Distance(_heroActor.position, selectedAlive.Root.position);
                string sName = IsEnglish ? selectedAlive.Spec.DisplayNameEn : selectedAlive.Spec.DisplayNamePt;
                WorldOverheadVitalsAndTargetOverlay.SetActiveSelectedTarget(
                    selectedAlive.Root, sName, selectedAlive.Spec.Level,
                    Mathf.Clamp01(selectedAlive.Hp / Mathf.Max(1f, selectedAlive.MaxHp)),
                    selectedAlive.Spec.VisualHeightMeters, sDist,
                    selectedAlive.Spec.IsMiniBoss || selectedAlive.Spec.IsFinalBoss);
            }
            else
            {
                WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            }

            if (planetaryOwnsHeader || _hudCanvas == null || MainCamera == null)
            {
                if (_overheadBarsParent != null)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                    HideEnemyOverheadBar(_enemies[i]);
                return;
            }
            if (_overheadBarsParent == null)
            {
                var g = new GameObject("MarDeNevoa_OverheadEnemyBars", typeof(RectTransform));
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

            float canvasScale = _hudCanvas.scaleFactor > 0.01f ? _hudCanvas.scaleFactor : 1f;
            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<MarDeNevoaEnemyRuntime>(_enemies.Count);
            var barInCombatFlags = new List<bool>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                if (!e.Alive || e.Root == null || e.Spec == null || !e.Root.gameObject.activeInHierarchy)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isSelected = ReferenceEquals(e, selectedAlive) && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                bool isTargeted = ReferenceEquals(e, selectedAlive);
                bool isInCombat = IsEnemyInCombatOrDamaged(e);
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = !isSelected && EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    e.Alive,
                    e.Root.gameObject.activeInHierarchy,
                    heroUnavailable,
                    isInCombat,
                    Mathf.Max(0f, e.TelegraphTimer),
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
                float rawHalfWidth = rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f);
                barEnemies.Add(e);
                barInCombatFlags.Add(isInCombat);
                layoutList.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = rawHalfWidth * canvasScale,
                    ExtentUp = 27f * canvasScale,
                    ExtentDown = 7f * canvasScale,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(isTargeted, rank, isInCombat || e.Hp < e.MaxHp, dist),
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
                    e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, barInCombatFlags[i], false, item.ShowNameplate);
                }
            }
        }

        private MarDeNevoaEnemyRuntime FindEnemyByTransform(Transform hit)
        {
            if (hit == null) return null;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e.Root != null && (hit == e.Root || hit.IsChildOf(e.Root))) return e;
            }
            return null;
        }

        private MarDeNevoaEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            if (svc == null) return null;
            MarDeNevoaEnemyRuntime best = null;
            float bestDist = float.MaxValue;
            Vector2 fromXz = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var cand = _enemies[i];
                if (cand == null || !cand.Alive || cand.Root == null || !cand.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 tp = cand.Root.position;
                float bodyR = Mathf.Max(0.45f, cand.Spec != null ? cand.Spec.VisualHeightMeters * 0.25f : 0.45f);
                float surfDist = AutoCombatRules.SurfaceDistance(fromXz, new Vector2(tp.x, tp.z), bodyR);
                if (surfDist > maxDist || surfDist >= bestDist) continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, tp.y)) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, tp, _heroActor, cand.Root)) continue;
                if (!svc.IsPlanetTargetValidForAutoAttack(cand, maxDist)) continue;
                bestDist = surfDist;
                best = cand;
            }
            return best;
        }

        private MarDeNevoaEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            MarDeNevoaEnemyRuntime best = null;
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
            int IWorldCombatTarget.Level => Def != null ? Def.Level : 91;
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
            Vector3 IWorldCombatTarget.WorldPosition => BossRoot != null ? BossRoot.position : Pos;
            Vector3 IWorldCombatTarget.HomePosition => BossRoot != null ? BossRoot.position : Pos;
            Transform IWorldCombatTarget.Transform => BossRoot;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => StatusList;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (Director == null || string.IsNullOrEmpty(BossId) || rawDamage <= 0) return;
                if (!Director.IsBossAlive(BossId)) return;
                Director.RegisterExternalDamage(BossId, rawDamage);
                float height = Def != null ? Def.ScaleMeters : 3.2f;
                Vector3 popPos = (BossRoot != null ? BossRoot.position : Pos) + Vector3.up * (height + 0.35f);
                FloatingDamageNumberSystem.Spawn(popPos, rawDamage, FloatingDamageNumberSystem.ResolveKindFromHit(null, element), isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            }

            void IWorldCombatTarget.ResetBossEncounterState()
            {
                StatusList.Clear();
            }
        }

        private void ClearDriveProxyStatuses()
        {
            for (int i = 0; i < _driveBossProxies.Count; i++)
                _driveBossProxies[i]?.StatusList.Clear();
            for (int i = 0; i < _driveMonsterProxies.Count; i++)
                _driveMonsterProxies[i]?.StatusList.Clear();
        }

        private void InitializeDriveBossDirector()
        {
            float ax = MarDeNevoaWorldData.ArenaCenterX - 24f;
            float az = MarDeNevoaWorldData.ArenaCenterZ - 14f;
            float ay = MarDeNevoaWorldData.SampleWalkableFloorY(ax, az, out _);
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.MarDeNevoa,
                transform,
                new Vector3(ax, ay, az),
                p =>
                {
                    float y = MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    return new Vector3(p.x, ok ? y : p.y, p.z);
                },
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private void ApplyDriveBossDamageToHero(float rawDamage, string label)
        {
            if (rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage)) return;
            if (_heroUnit == null || _heroActor == null || _isRewindingDeath) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(rawDamage)), label, DamagePopupKind.IncomingEnemyDamage);
        }

        private static float ComputeDriveBossHitRadius(DriveBossDef def)
        {
            float scaleMeters = Mathf.Clamp((def != null && def.ScaleMeters > 0.5f) ? def.ScaleMeters : 3.2f, 1.2f, 20f);
            return Mathf.Clamp(scaleMeters * 0.42f, 0.9f, 4.0f);
        }

        private Transform FindDriveBossTransform(string bossId)
        {
            if (_driveBossDirector == null || string.IsNullOrEmpty(bossId)) return null;
            Transform bossTf = _driveBossDirector.transform.Find("DriveBosses_Roster/DB_Boss_" + bossId);
            if (bossTf == null || !bossTf.gameObject.activeInHierarchy) return null;
            return bossTf;
        }

        private DriveBossCombatProxy GetOrCreateDriveBossProxy(string bossId, Vector3 worldPos, float hitRadius, Transform bossRoot)
        {
            for (int i = 0; i < _driveBossProxies.Count; i++)
            {
                var existing = _driveBossProxies[i];
                if (existing != null && string.Equals(existing.BossId, bossId, StringComparison.OrdinalIgnoreCase))
                {
                    existing.Director = _driveBossDirector;
                    if (existing.Def == null) existing.Def = DriveBossPackCatalog.FindById(bossId);
                    existing.Pos = bossRoot != null ? bossRoot.position : worldPos;
                    existing.HitRadius = hitRadius > 0f ? hitRadius : ComputeDriveBossHitRadius(existing.Def);
                    existing.BossRoot = bossRoot;
                    existing.IsEnglish = IsEnglish;
                    return existing;
                }
            }
            var def = DriveBossPackCatalog.FindById(bossId);
            var proxy = new DriveBossCombatProxy
            {
                Director = _driveBossDirector,
                BossId = bossId,
                Def = def,
                Pos = bossRoot != null ? bossRoot.position : worldPos,
                HitRadius = hitRadius > 0f ? hitRadius : ComputeDriveBossHitRadius(def),
                BossRoot = bossRoot,
                IsEnglish = IsEnglish
            };
            _driveBossProxies.Add(proxy);
            return proxy;
        }

        private void AppendAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (_driveBossDirector == null || output == null) return;
            var pool = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.MarDeNevoa);
            for (int i = 0; i < pool.Count; i++)
            {
                var def = pool[i];
                if (def == null || string.IsNullOrEmpty(def.BossId)) continue;
                if (!_driveBossDirector.IsBossAlive(def.BossId)) continue;
                Transform bossTf = FindDriveBossTransform(def.BossId);
                if (bossTf == null) continue;
                output.Add(GetOrCreateDriveBossProxy(def.BossId, bossTf.position, ComputeDriveBossHitRadius(def), bossTf));
            }
        }

        private bool HasAliveSelectedDriveBoss()
        {
            if (_driveBossDirector == null || string.IsNullOrEmpty(_selectedDriveBossId)) return false;
            if (_driveBossDirector.IsBossAlive(_selectedDriveBossId)) return true;
            _selectedDriveBossId = "";
            return false;
        }

        private bool TryGetSelectedDriveBossTarget(float maxRange, out DriveBossCombatProxy proxy)
        {
            proxy = null;
            if (!HasAliveSelectedDriveBoss() || maxRange <= 0f || _heroActor == null) return false;
            Transform bossTf = FindDriveBossTransform(_selectedDriveBossId);
            if (bossTf == null)
            {
                _selectedDriveBossId = "";
                return false;
            }
            Vector3 heroPos = _heroActor.position;
            Vector3 dbPos = bossTf.position;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dbPos.y))
                return false;
            var def = DriveBossPackCatalog.FindById(_selectedDriveBossId);
            float hitRadius = ComputeDriveBossHitRadius(def);
            float dx = dbPos.x - heroPos.x;
            float dz = dbPos.z - heroPos.z;
            float surfDist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - hitRadius);
            if (surfDist > maxRange)
                return false;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dbPos, _heroActor, bossTf))
                return false;
            proxy = GetOrCreateDriveBossProxy(_selectedDriveBossId, dbPos, hitRadius, bossTf);
            return true;
        }

        private bool TryHandleDriveBossClick(Transform hit)
        {
            if (_driveBossDirector == null || hit == null) return false;
            if (!hit.IsChildOf(_driveBossDirector.transform)) return false;
            Transform roster = _driveBossDirector.transform.Find("DriveBosses_Roster");
            if (roster == null) return false;
            const string prefix = "DB_Boss_";
            Transform cur = hit;
            while (cur != null && cur != _driveBossDirector.transform)
            {
                if (cur.parent == roster
                    && cur.gameObject.activeInHierarchy
                    && cur.name.StartsWith(prefix, StringComparison.Ordinal)
                    && cur.name.Length > prefix.Length)
                {
                    string bossId = cur.name.Substring(prefix.Length);
                    if (!_driveBossDirector.IsBossAlive(bossId))
                        return false;
                    _selectedDriveBossId = bossId;
                    _selectedDriveMonsterId = "";
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, bossId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = bossId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return true;
                }
                cur = cur.parent;
            }
            return false;
        }

        private IWorldCombatTarget ResolveSelectedCombatTargetForJackpot()
        {
            if (HasAliveSelectedDriveBoss())
            {
                Transform bossTf = FindDriveBossTransform(_selectedDriveBossId);
                if (bossTf != null)
                {
                    var def = DriveBossPackCatalog.FindById(_selectedDriveBossId);
                    return GetOrCreateDriveBossProxy(_selectedDriveBossId, bossTf.position, ComputeDriveBossHitRadius(def), bossTf);
                }
                _selectedDriveBossId = "";
            }
            if (HasAliveSelectedDriveMonster())
            {
                Transform monsterTf = FindDriveMonsterTransform(_selectedDriveMonsterId);
                if (monsterTf != null)
                {
                    var def = DriveMonsterPackCatalog.FindById(_selectedDriveMonsterId);
                    return GetOrCreateDriveMonsterProxy(_selectedDriveMonsterId, monsterTf.position, ComputeDriveMonsterHitRadius(def), monsterTf);
                }
                _selectedDriveMonsterId = "";
            }
            if (_selectedEnemy != null && _selectedEnemy.Alive)
                return _selectedEnemy;
            if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                return _selectedPlanetaryEnemy;
            return null;
        }

        private bool TryGetDriveBossTargetIfPreferred(
            Vector3 heroPos,
            float maxRange,
            IWorldCombatTarget currentTarget,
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

            float dx = dbPos.x - heroPos.x;
            float dz = dbPos.z - heroPos.z;
            float dbSurfDist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - hitRadius);
            if (dbSurfDist > maxRange)
                return false;

            if (currentTarget != null && currentTarget.Alive)
            {
                float curSurfDist = MeasureTargetSurfaceDistance(heroPos, currentTarget);
                if (dbSurfDist >= curSurfDist)
                    return false;
            }

            Transform bossTf = FindDriveBossTransform(bossId);
            if (bossTf == null)
                return false;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dbPos, _heroActor, bossTf))
                return false;

            proxy = GetOrCreateDriveBossProxy(bossId, dbPos, hitRadius, bossTf);
            worldPos = dbPos;
            return true;
        }

        private bool TryForwardAutoAttackToDriveBoss(
            UnifiedWorldCombatService svc,
            float dt,
            float attackRange,
            IWorldCombatTarget currentTarget,
            ref Vector3 moveTargetPos,
            ref bool hasMoveTarget)
        {
            if (svc == null || _heroActor == null || _driveBossDirector == null) return false;

            if (HasAliveSelectedDriveBoss())
            {
                Transform bossTf = FindDriveBossTransform(_selectedDriveBossId);
                if (bossTf == null)
                {
                    _selectedDriveBossId = "";
                }
                else
                {
                    var def = DriveBossPackCatalog.FindById(_selectedDriveBossId);
                    float hitRadius = ComputeDriveBossHitRadius(def);
                    Vector3 selPos = bossTf.position;
                    var selProxy = GetOrCreateDriveBossProxy(_selectedDriveBossId, selPos, hitRadius, bossTf);
                    if (!svc.IsPlanetTargetValidForAutoAttack(selProxy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedDriveBossId = "";
                        svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                        return false;
                    }

                    Vector3 toSel = selPos - _heroActor.position;
                    toSel.y = 0f;
                    float dist = Mathf.Max(0f, toSel.magnitude - hitRadius);
                    if (dist > attackRange)
                    {
                        if (svc.CheckPlanetAutoChaseStuck(selProxy, dt, ref moveTargetPos, ref hasMoveTarget))
                        {
                            _selectedDriveBossId = "";
                            return false;
                        }
                        svc.SetPlanetAutoMoveGoal(ResolveAutoChaseGoal(_heroActor.position, selPos, bossTf), ref moveTargetPos, ref hasMoveTarget);
                    }
                    else
                    {
                        svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                        if (toSel.sqrMagnitude > 0.01f)
                            _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toSel.normalized, Vector3.up), 14f * dt);
                        if (svc.BasicAttackCooldown <= 0f)
                            svc.ExecuteBasicAttack(selProxy);
                    }
                    return true;
                }
            }

            if (currentTarget != null && currentTarget.Alive)
                return false;

            if (!TryGetDriveBossTargetIfPreferred(_heroActor.position, attackRange, null, out var dbProxy, out Vector3 dbPos))
                return false;

            svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
            Vector3 toBoss = dbPos - _heroActor.position;
            toBoss.y = 0f;
            if (toBoss.sqrMagnitude > 0.01f)
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toBoss.normalized, Vector3.up), 14f * dt);
            if (svc.BasicAttackCooldown <= 0f)
                svc.ExecuteBasicAttack(dbProxy);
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
            int IWorldCombatTarget.Level => (Director != null && !string.IsNullOrEmpty(MonsterId) && Director.TryGetMonsterLevel(MonsterId, out int dLv))
                ? dLv
                : (Def != null ? Def.Level : 89);
            bool IWorldCombatTarget.IsMiniBoss => false;
            bool IWorldCombatTarget.IsFinalBoss => false;
            bool IWorldCombatTarget.IsBoss => false;
            MonsterCombatRank IWorldCombatTarget.Rank => MonsterCombatRank.Soldier;
            bool IWorldCombatTarget.Alive { get => Director != null && Director.IsMonsterAlive(MonsterId); set { } }
            float IWorldCombatTarget.Hp { get => Director != null && Director.IsMonsterAlive(MonsterId) ? 1f : 0f; set { } }
            float IWorldCombatTarget.MaxHp => Def != null ? Mathf.Max(1f, Def.MaxHp) : 1f;
            float IWorldCombatTarget.Defense => Def != null ? Def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => Def != null ? Def.ScaleMeters : 2.2f;
            int IWorldCombatTarget.BossPhase { get => 1; set { } }
            Vector3 IWorldCombatTarget.WorldPosition => MonsterRoot != null ? MonsterRoot.position : Pos;
            Vector3 IWorldCombatTarget.HomePosition => MonsterRoot != null ? MonsterRoot.position : Pos;
            Transform IWorldCombatTarget.Transform => MonsterRoot;
            List<ActiveStatusEffect> IWorldCombatTarget.Statuses => StatusList;

            void IWorldCombatTarget.ApplyDamageFromService(int rawDamage, bool isCrit, string skillTag, ElementType element, RelativeArc? attackArc)
            {
                if (Director == null || string.IsNullOrEmpty(MonsterId) || rawDamage <= 0) return;
                if (!Director.IsMonsterAlive(MonsterId)) return;
                Director.RegisterExternalDamage(MonsterId, rawDamage);
                float height = Def != null ? Def.ScaleMeters : 2.2f;
                Vector3 popPos = (MonsterRoot != null ? MonsterRoot.position : Pos) + Vector3.up * (height + 0.35f);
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
            // Ancora no conves amplo do Encouracado Imperial (X [30..114], Z [284..368] para anel 14..42 m),
            // inteiramente dentro da placa caminhavel X [-10..260], Z [225..390] (Y = 5.0 m) e livre da arena do boss.
            float mx = MarDeNevoaWorldData.ArenaCenterX - 108f;
            float mz = MarDeNevoaWorldData.ArenaCenterZ - 14f;
            float my = MarDeNevoaWorldData.SampleWalkableFloorY(mx, mz, out _);
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.MarDeNevoa,
                transform,
                new Vector3(mx, my, mz),
                p =>
                {
                    float y = MarDeNevoaWorldData.SampleWalkableFloorY(p.x, p.z, out bool ok);
                    return new Vector3(p.x, ok ? y : p.y, p.z);
                },
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveMonsterDamageToHero,
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private void ApplyDriveMonsterDamageToHero(float rawDamage, string label)
        {
            if (rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage)) return;
            if (_heroUnit == null || _heroActor == null || _isRewindingDeath) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(rawDamage)), label, DamagePopupKind.IncomingEnemyDamage);
        }

        private static float ComputeDriveMonsterHitRadius(DriveMonsterDef def)
        {
            float scaleMeters = (def != null && def.ScaleMeters > 0.4f) ? def.ScaleMeters : 2.1f;
            return Mathf.Clamp(scaleMeters * 0.44f, 0.65f, 3.0f);
        }

        private static bool TryExtractDriveMonsterIdFromName(string objectName, out string monsterId)
        {
            monsterId = "";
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
            return true;
        }

        private Transform FindDriveMonsterTransform(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId)) return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return null;
            for (int i = 0; i < roster.childCount; i++)
            {
                Transform child = roster.GetChild(i);
                if (child != null
                    && child.gameObject.activeInHierarchy
                    && TryExtractDriveMonsterIdFromName(child.name, out string candidate)
                    && string.Equals(candidate, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }

        private DriveMonsterCombatProxy GetOrCreateDriveMonsterProxy(string monsterId, Vector3 worldPos, float hitRadius, Transform monsterRoot)
        {
            for (int i = 0; i < _driveMonsterProxies.Count; i++)
            {
                var existing = _driveMonsterProxies[i];
                if (existing != null && string.Equals(existing.MonsterId, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    existing.Director = _driveMonsterDirector;
                    if (existing.Def == null) existing.Def = DriveMonsterPackCatalog.FindById(monsterId);
                    existing.Pos = monsterRoot != null ? monsterRoot.position : worldPos;
                    existing.HitRadius = hitRadius;
                    existing.MonsterRoot = monsterRoot;
                    existing.IsEnglish = IsEnglish;
                    return existing;
                }
            }
            var def = DriveMonsterPackCatalog.FindById(monsterId);
            var proxy = new DriveMonsterCombatProxy
            {
                Director = _driveMonsterDirector,
                MonsterId = monsterId,
                Def = def,
                Pos = monsterRoot != null ? monsterRoot.position : worldPos,
                HitRadius = hitRadius > 0f ? hitRadius : ComputeDriveMonsterHitRadius(def),
                MonsterRoot = monsterRoot,
                IsEnglish = IsEnglish
            };
            _driveMonsterProxies.Add(proxy);
            return proxy;
        }

        private void AppendAliveDriveMonsterTargets(List<IWorldCombatTarget> output)
        {
            if (_driveMonsterDirector == null || output == null) return;
            var pool = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.MarDeNevoa);
            for (int i = 0; i < pool.Count; i++)
            {
                var def = pool[i];
                if (def == null || string.IsNullOrEmpty(def.MonsterId)) continue;
                if (!_driveMonsterDirector.IsMonsterAlive(def.MonsterId)) continue;
                Transform monsterTf = FindDriveMonsterTransform(def.MonsterId);
                if (monsterTf == null) continue;
                output.Add(GetOrCreateDriveMonsterProxy(def.MonsterId, monsterTf.position, ComputeDriveMonsterHitRadius(def), monsterTf));
            }
        }

        private bool HasAliveSelectedDriveMonster()
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(_selectedDriveMonsterId)) return false;
            if (_driveMonsterDirector.IsMonsterAlive(_selectedDriveMonsterId)) return true;
            _selectedDriveMonsterId = "";
            return false;
        }

        private bool TryGetSelectedDriveMonsterTarget(float maxRange, out DriveMonsterCombatProxy proxy)
        {
            proxy = null;
            if (!HasAliveSelectedDriveMonster() || maxRange <= 0f || _heroActor == null) return false;
            Transform monsterTf = FindDriveMonsterTransform(_selectedDriveMonsterId);
            if (monsterTf == null)
            {
                _selectedDriveMonsterId = "";
                return false;
            }
            Vector3 heroPos = _heroActor.position;
            Vector3 dmPos = monsterTf.position;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(heroPos.y, dmPos.y))
                return false;
            var def = DriveMonsterPackCatalog.FindById(_selectedDriveMonsterId);
            float hitRadius = ComputeDriveMonsterHitRadius(def);
            float dx = dmPos.x - heroPos.x;
            float dz = dmPos.z - heroPos.z;
            float surfDist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - hitRadius);
            if (surfDist > maxRange)
                return false;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dmPos, _heroActor, monsterTf))
                return false;
            proxy = GetOrCreateDriveMonsterProxy(_selectedDriveMonsterId, dmPos, hitRadius, monsterTf);
            return true;
        }

        private bool TryHandleDriveMonsterClick(Transform hit)
        {
            if (_driveMonsterDirector == null || hit == null) return false;
            if (!hit.IsChildOf(_driveMonsterDirector.transform)) return false;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return false;
            Transform cur = hit;
            while (cur != null && cur != _driveMonsterDirector.transform)
            {
                if (cur.parent == roster
                    && cur.gameObject.activeInHierarchy
                    && TryExtractDriveMonsterIdFromName(cur.name, out string monsterId))
                {
                    if (!_driveMonsterDirector.IsMonsterAlive(monsterId))
                        return false;
                    _selectedDriveMonsterId = monsterId;
                    _selectedDriveBossId = "";
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, monsterId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = monsterId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return true;
                }
                cur = cur.parent;
            }
            return false;
        }

        private bool TryGetDriveMonsterTargetIfPreferred(
            Vector3 heroPos,
            float maxRange,
            IWorldCombatTarget currentTarget,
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

            float dx = dmPos.x - heroPos.x;
            float dz = dmPos.z - heroPos.z;
            float dmSurfDist = Mathf.Max(0f, Mathf.Sqrt(dx * dx + dz * dz) - hitRadius);
            if (dmSurfDist > maxRange)
                return false;

            if (currentTarget != null && currentTarget.Alive)
            {
                float curSurfDist = MeasureTargetSurfaceDistance(heroPos, currentTarget);
                if (dmSurfDist >= curSurfDist)
                    return false;
            }

            Transform monsterTf = FindDriveMonsterTransform(monsterId);
            if (monsterTf == null)
                return false;
            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, dmPos, _heroActor, monsterTf))
                return false;

            proxy = GetOrCreateDriveMonsterProxy(monsterId, dmPos, hitRadius, monsterTf);
            worldPos = dmPos;
            return true;
        }

        private bool TryForwardAutoAttackToDriveMonster(
            UnifiedWorldCombatService svc,
            float dt,
            float attackRange,
            IWorldCombatTarget currentTarget,
            ref Vector3 moveTargetPos,
            ref bool hasMoveTarget)
        {
            if (svc == null || _heroActor == null || _driveMonsterDirector == null) return false;

            if (HasAliveSelectedDriveMonster())
            {
                Transform monsterTf = FindDriveMonsterTransform(_selectedDriveMonsterId);
                if (monsterTf == null)
                {
                    _selectedDriveMonsterId = "";
                }
                else
                {
                    var def = DriveMonsterPackCatalog.FindById(_selectedDriveMonsterId);
                    float hitRadius = ComputeDriveMonsterHitRadius(def);
                    Vector3 selPos = monsterTf.position;
                    var selProxy = GetOrCreateDriveMonsterProxy(_selectedDriveMonsterId, selPos, hitRadius, monsterTf);
                    if (!svc.IsPlanetTargetValidForAutoAttack(selProxy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedDriveMonsterId = "";
                        svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                        return false;
                    }

                    Vector3 toSel = selPos - _heroActor.position;
                    toSel.y = 0f;
                    float dist = Mathf.Max(0f, toSel.magnitude - hitRadius);
                    if (dist > attackRange)
                    {
                        if (svc.CheckPlanetAutoChaseStuck(selProxy, dt, ref moveTargetPos, ref hasMoveTarget))
                        {
                            _selectedDriveMonsterId = "";
                            return false;
                        }
                        svc.SetPlanetAutoMoveGoal(ResolveAutoChaseGoal(_heroActor.position, selPos, monsterTf), ref moveTargetPos, ref hasMoveTarget);
                    }
                    else
                    {
                        svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
                        if (toSel.sqrMagnitude > 0.01f)
                            _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toSel.normalized, Vector3.up), 14f * dt);
                        if (svc.BasicAttackCooldown <= 0f)
                            svc.ExecuteBasicAttack(selProxy);
                    }
                    return true;
                }
            }

            if (currentTarget != null && currentTarget.Alive)
                return false;

            if (!TryGetDriveMonsterTargetIfPreferred(_heroActor.position, attackRange, null, out var dmProxy, out Vector3 dmPos))
                return false;

            svc.ClearPlanetAutoMoveIfOwned(ref moveTargetPos, ref hasMoveTarget);
            Vector3 toMonster = dmPos - _heroActor.position;
            toMonster.y = 0f;
            if (toMonster.sqrMagnitude > 0.01f)
                _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toMonster.normalized, Vector3.up), 14f * dt);
            if (svc.BasicAttackCooldown <= 0f)
                svc.ExecuteBasicAttack(dmProxy);
            return true;
        }
    }
}
