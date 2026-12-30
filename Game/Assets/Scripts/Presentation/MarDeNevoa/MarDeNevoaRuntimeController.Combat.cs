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
                TelegraphTimer = 0f;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = 5.4f;
                Statuses.Clear();
                if (TelegraphRingGo != null) { Destroy(TelegraphRingGo); TelegraphRingGo = null; }
                if (HitCollider != null) HitCollider.enabled = true;
                if (Root != null) Root.position = HomePos;
                Animator?.ResetAlive();
            }
        }

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private readonly List<MarDeNevoaEnemyRuntime> _enemies = new List<MarDeNevoaEnemyRuntime>();
        private MarDeNevoaEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private bool _hordeSpawned;
        private readonly System.Random _combatRng = new System.Random(9099);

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
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = 5.4f;
                    e.Statuses.Clear();
                    if (e.Root != null) e.Root.position = e.HomePos;
                    e.Animator?.ResetAlive();
                }
            }
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
            _heroUnit?.Statuses?.Clear();
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null && _heroActor != null
                && Vector3.Distance(_heroActor.position, _selectedPlanetaryEnemy.Transform.position) <= maxRange)
            {
                _selectedEnemy = null;
                target = _selectedPlanetaryEnemy;
                return true;
            }
            MarDeNevoaEnemyRuntime chosen = null;
            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
            {
                if (Vector3.Distance(_heroActor.position, _selectedEnemy.Root.position) <= maxRange)
                    chosen = _selectedEnemy;
            }
            if (chosen == null && _heroActor != null)
            {
                chosen = FindNearestAliveEnemy(_heroActor.position, maxRange);
                if (chosen != null)
                {
                    _selectedEnemy = chosen;
                    _selectedPlanetaryEnemy = null;
                }
            }
            if (chosen == null && _heroActor != null && _planetaryDirector != null)
            {
                var pNear = _planetaryDirector.FindNearestAlive(_heroActor.position, maxRange);
                if (pNear != null)
                {
                    _selectedPlanetaryEnemy = pNear;
                    _selectedEnemy = null;
                    target = pNear;
                    return true;
                }
            }
            if (chosen != null) _selectedPlanetaryEnemy = null;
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
                    Level = heavy ? 92 : 91,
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
                    return;
                var clicked = FindEnemyByTransform(hit.transform);
                if (clicked != null && clicked.Alive)
                {
                    _selectedEnemy = clicked;
                    _selectedPlanetaryEnemy = null;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clicked.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clicked.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return;
                }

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
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive))
                {
                    if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nearLegacy, out var nearPlanetary))
                    {
                        _selectedEnemy = nearLegacy;
                        _selectedPlanetaryEnemy = nearPlanetary;
                    }
                }
            }

            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, (IWorldCombatTarget)_selectedEnemy ?? _selectedPlanetaryEnemy, attackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                if (!TryTickPlanetaryAutoAttack(svc, dt, attackRange))
                {
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (_selectedEnemy == null || !_selectedEnemy.Alive)
                    {
                        if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var legacyCand, out var planetCand))
                        {
                            _selectedEnemy = legacyCand;
                            _selectedPlanetaryEnemy = planetCand;
                        }
                    }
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
            else if (manualAutoPaused)
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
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
                            e.DeathHideTimer = -1f;
                            e.Hp = e.MaxHp;
                            e.Statuses.Clear();
                            e.Root.position = e.HomePos;
                            if (e.HitCollider != null) e.HitCollider.enabled = true;
                            e.Root.gameObject.SetActive(true);
                            e.Animator?.ResetAlive();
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
                    if (toHero.sqrMagnitude > 0.01f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    float range = e.Spec.IsFinalBoss ? 8.5f : 3.4f;
                    if (dist > range)
                    {
                        float spd = e.Spec.IsFinalBoss ? (e.Enraged ? 5.2f : 4.3f) : 4.9f;
                        Vector3 next = ePos + toHero.normalized * (spd * dt);
                        float ny = MarDeNevoaWorldData.SampleWalkableFloorY(next.x, next.z, out bool ok);
                        if (ok && Vector3.Distance(next, e.HomePos) <= aggro + 18f)
                        {
                            e.Root.position = new Vector3(next.x, ny, next.z);
                            moved = true;
                            moveSpd = spd;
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
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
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
            e.TelegraphTimer = 0f;
            e.ActiveSkillName = "";
            EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
            e.TelegraphRingGo = null;
            if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false);

            Vector3 deathPos = e.Root != null ? e.Root.position : _heroActor.position;
            if (e.HitCollider != null) e.HitCollider.enabled = false;
            e.Animator?.PlayDeath();
            if (e.Root != null) e.DeathHideTimer = DeathAnimHideDelaySeconds;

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
                if (AutoAttackToggleState.Enabled && _heroActor != null)
                {
                    var svc = EnsureCombatService();
                    if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nextLegacy, out var nextPlanetary))
                    {
                        _selectedEnemy = nextLegacy;
                        _selectedPlanetaryEnemy = nextPlanetary;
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
            FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, mit, DamagePopupKind.IncomingEnemyDamage);
            if (!string.IsNullOrEmpty(label))
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, label);

            bool hasPlanetaryTarget = _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive;
            if (AutoAttackToggleState.Enabled && !hasPlanetaryTarget && (_selectedEnemy == null || !_selectedEnemy.Alive) && _heroActor != null)
            {
                var svc = EnsureCombatService();
                if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.LeashMeters, out var nearLegacy, out var nearPlanetary))
                {
                    _selectedEnemy = nearLegacy;
                    _selectedPlanetaryEnemy = nearPlanetary;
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
            _heroUnit?.Statuses?.Clear();
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out _, out _);

            TimeLoopRewindOverlay.Play(PlanetDiscover.Core.LocalizationCatalog.T(
                "Derrotado no Mar de Nevoa Omega — Retornando ao ultimo Checkpoint...",
                "Defeated in the Omega Mist Sea — Returning to the last Checkpoint..."), midRestore: () =>
            {
                _isRewindingDeath = false;
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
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

        private void HideLegacyTargetAndOverheadUi()
        {
            _targetHeader?.Hide();
            WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e != null && e.OverheadRoot != null)
                    e.OverheadRoot.gameObject.SetActive(false);
            }
        }

        private void UpdateTargetHeaderAndOverheadBars()
        {
            if (IsUiBlockingMovement || MenuOpenState.BigMapOpen || MenuOpenState.IsAnyFullMenuOpen)
            {
                HideLegacyTargetAndOverheadUi();
                return;
            }

            bool planetaryOwnsHeader = _planetaryDirector != null && _heroActor != null
                && _planetaryDirector.ShouldSuppressLegacyTargetHeader(_selectedPlanetaryEnemy, _heroActor.position);

            if (_targetHeader != null)
            {
                var shown = planetaryOwnsHeader ? null : ((_selectedEnemy != null && _selectedEnemy.Alive) ? _selectedEnemy : FindNearestAliveEnemy(_heroActor.position, 14f));
                if (shown == null || !shown.Alive || shown.Root == null)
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

            if (!planetaryOwnsHeader && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
            {
                float sDist = _heroActor != null ? Vector3.Distance(_heroActor.position, _selectedEnemy.Root.position) : 0f;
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

            if (_hudCanvas == null || MainCamera == null) return;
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

            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<MarDeNevoaEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!e.Alive || e.Root == null)
                {
                    if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false);
                    continue;
                }
                bool isSelected = ReferenceEquals(e, _selectedEnemy) && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = !isSelected && dist <= 26f && (e.Hp < e.MaxHp || e.Spec.IsMiniBoss || e.Spec.IsFinalBoss);
                Vector3 sp = MainCamera.WorldToScreenPoint(e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f));
                if (!showBar || sp.z <= 0.1f)
                {
                    if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false);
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
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, e.Hp < e.MaxHp, dist),
                    ShowNameplate = true, Visible = true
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
                        if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false);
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
                    e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, e.Hp < e.MaxHp, false, item.ShowNameplate);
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
    }
}
