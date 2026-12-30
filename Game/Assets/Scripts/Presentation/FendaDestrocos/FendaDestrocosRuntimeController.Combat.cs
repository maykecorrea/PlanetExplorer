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
                if (Root != null) Root.position = HomePos;
                Animator?.ResetAlive();
            }
        }

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private readonly List<FendaEnemyRuntime> _enemies = new List<FendaEnemyRuntime>();
        private FendaEnemyRuntime _selectedEnemy;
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
            FendaEnemyRuntime chosen = null;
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

        private void SpawnAllFendaEnemies()
        {
            var specs = FendaDestrocosWorldData.GetEnemySpawns();
            var host = new GameObject("FendaDestrocos_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new FendaDestrocosAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);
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
                float px = Mathf.Clamp(center.x + Mathf.Cos(angle) * radius, -168f, -102f);
                float pz = Mathf.Clamp(center.z + Mathf.Sin(angle) * radius, -48f, 52f);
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
                    Level = isEliteWave ? 82 : (isBrutal ? 81 : 79),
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
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive) && _heroActor != null)
                    AcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters);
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
                    if (!e.Spec.IsDilemmaWave && e.RespawnTimer > 0f)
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
                    if (toHero.sqrMagnitude > 0.01f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    float desiredRange = e.Spec.IsFinalBoss ? 8.8f : 3.4f;
                    if (distToHero > desiredRange)
                    {
                        float spd = e.Spec.IsFinalBoss ? 4.4f : (e.Spec.IsDilemmaWave ? 5.2f : 4.8f);
                        Vector3 next = ePos + toHero.normalized * (spd * dt);
                        float ny = FendaDestrocosWorldData.SampleWalkableFloorY(next.x, next.z, out bool ok);
                        if (ok && (e.Spec.IsDilemmaWave || Vector3.Distance(next, e.HomePos) <= aggroRadius + 16f))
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
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }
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
            else e.Animator?.PlayHit();
        }

        private void OnEnemyDefeated(FendaEnemyRuntime e)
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
            FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, mit, DamagePopupKind.IncomingEnemyDamage);
            if (!string.IsNullOrEmpty(label))
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, label);

            bool hasPlanetaryTarget = _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive;
            if (AutoAttackToggleState.Enabled && _heroUnit.CurrentHp > 0 && _heroActor != null && !hasPlanetaryTarget && (_selectedEnemy == null || !_selectedEnemy.Alive))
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
                        _heroUnit != null ? _heroUnit.Level : 76,
                        heroPct, shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null, showCast ? (Color?)new Color(0.56f, 0.28f, 1.00f) : null, IsEnglish);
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
                var g = new GameObject("FendaDestrocos_OverheadEnemyBars", typeof(RectTransform));
                g.transform.SetParent(_hudCanvas.transform, false);
                g.transform.SetAsFirstSibling();
                var rt = g.GetComponent<RectTransform>();
                rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
                rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
                _overheadBarsParent = g.transform;
            }

            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<FendaEnemyRuntime>(_enemies.Count);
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
                bool showBar = !isSelected && dist <= 26f && (e.Hp < e.MaxHp || e.Spec.IsMiniBoss || e.Spec.IsFinalBoss || e.Spec.IsDilemmaWave);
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
                return true;
            }
            if (planetary != null)
            {
                _selectedPlanetaryEnemy = planetary;
                _selectedEnemy = null;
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
