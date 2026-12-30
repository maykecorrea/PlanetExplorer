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
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = 5.0f;
                Statuses.Clear();
                if (TelegraphRingGo != null) { Destroy(TelegraphRingGo); TelegraphRingGo = null; }
                if (HitCollider != null) HitCollider.enabled = true;
                if (Root != null) Root.position = HomePos;
                Animator?.ResetAlive();
            }
        }

        private const float DeathAnimHideDelaySeconds = 1.05f;
        private readonly List<CoracaoAnuEnemyRuntime> _enemies = new List<CoracaoAnuEnemyRuntime>();
        private CoracaoAnuEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private bool _hordeSpawned;
        private int _autoChaseDetourSide = 1;
        private readonly System.Random _combatRng = new System.Random(1010);

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 1010));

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
            _selectedEnemy = null;
            ClearHeroAndSquadStatuses();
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
                    e.StasisShieldActive = false;
                    e.StasisShieldTimer = 0f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = 5.0f;
                    e.Statuses.Clear();
                    if (e.Root != null) e.Root.position = e.HomePos;
                    e.Animator?.ResetAlive();
                }
            }
        }

        bool IWorldCombatHost.TryGetCurrentCombatTarget(float maxRange, out IWorldCombatTarget target)
        {
            CoracaoAnuEnemyRuntime chosen = null;
            if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                if (Vector3.Distance(_heroActor.position, _selectedEnemy.Root.position) <= maxRange)
                    chosen = _selectedEnemy;
            if (chosen == null && _heroActor != null)
            {
                chosen = FindNearestAliveEnemy(_heroActor.position, maxRange);
                if (chosen != null) _selectedEnemy = chosen;
            }
            target = chosen;
            return chosen != null;
        }

        void IWorldCombatHost.CollectAliveCombatTargets(List<IWorldCombatTarget> output)
        {
            if (output == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i] != null && _enemies[i].Alive && _enemies[i].Root != null) output.Add(_enemies[i]);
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
            if (EnsureCombatService().TryHandleJackpotClick(ray)) return;
            if (Physics.Raycast(ray, out var hit, 220f))
            {
                var clicked = FindEnemyByTransform(hit.transform);
                if (clicked != null && clicked.Alive)
                {
                    _selectedEnemy = clicked;
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clicked.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clicked.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble) AutoAttackToggleState.Enabled = true;
                    return;
                }
                float y = CoracaoAnuWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok) { _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z); _hasMoveTarget = true; EnsureCombatService().CancelJackpotChase(); }
            }
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            var kb = Keyboard.current;
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && _heroActor != null)
                {
                    _selectedEnemy = FindBestAutoAttackLegacyEnemy(svc, _heroActor.position, AutoAttackToggleRules.AggroRadiusMeters);
                }
            }
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, _selectedEnemy, 3.5f, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt); UpdateTargetHeaderAndOverheadBars(); return;
            }
            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                {
                    _selectedEnemy = null;
                    svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                }
                if ((_selectedEnemy == null || !_selectedEnemy.Alive) && _heroActor != null)
                {
                    _selectedEnemy = FindBestAutoAttackLegacyEnemy(svc, _heroActor.position, AutoAttackToggleRules.AggroRadiusMeters);
                }
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                {
                    Vector3 heroPos = _heroActor.position;
                    Vector3 targetPos = _selectedEnemy.Root.position;
                    Vector3 toE = targetPos - heroPos; toE.y = 0f;
                    float heroBasicRange = ResolveHeroBasicAttackRange();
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
            else if (manualAutoPaused)
            {
                _selectedEnemy = null;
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
                if (e.StasisShieldActive)
                {
                    e.StasisShieldTimer -= dt;
                    if (e.StasisShieldTimer <= 0f) e.StasisShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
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
                    if (toHero.sqrMagnitude > 0.01f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    float range = e.Spec.IsFinalBoss ? 9.5f : 3.5f;
                    if (dist > range)
                    {
                        float spd = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 5.2f : 4.2f) : 4.8f;
                        Vector3 next = ePos + toHero.normalized * (spd * dt);
                        float ny = CoracaoAnuWorldData.SampleWalkableFloorY(next.x, next.z, out bool ok);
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
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }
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
            else e.Animator?.PlayHit();
        }

        private void OnEnemyDefeated(CoracaoAnuEnemyRuntime e)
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
                _selectedEnemy = (AutoAttackToggleState.Enabled && _heroActor != null)
                    ? FindBestAutoAttackLegacyEnemy(EnsureCombatService(), _heroActor.position, AutoAttackToggleRules.AggroRadiusMeters)
                    : null;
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
            if (_heroActor != null)
            {
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, mit, DamagePopupKind.IncomingEnemyDamage);
                if (!string.IsNullOrEmpty(label))
                    FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, label);
            }

            if (_heroUnit.CurrentHp > 0
                && AutoAttackToggleState.Enabled
                && _heroActor != null
                && (_selectedEnemy == null || !_selectedEnemy.Alive))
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
                if (retaliate == null)
                    retaliate = FindBestAutoAttackLegacyEnemy(svc, heroPos, AutoAttackToggleRules.LeashMeters);
                if (retaliate != null)
                    _selectedEnemy = retaliate;
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0) TriggerCoracaoAnuDeathRewind();
        }

        private void TriggerCoracaoAnuDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            ClearHeroAndSquadStatuses();
            EnsureCombatService().HandleHeroDeathRewind();
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out _, out _);

            TimeLoopRewindOverlay.Play(PlanetDiscover.Core.LocalizationCatalog.T(
                "Derrotado no Coracao de ANU — Retornando ao ultimo Checkpoint...",
                "Defeated in the Heart of ANU — Returning to the last Checkpoint..."), midRestore: () =>
            {
                _isRewindingDeath = false;
                _selectedEnemy = null;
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

        private void UpdateTargetHeaderAndOverheadBars()
        {
            if (_targetHeader != null)
            {
                var shown = (_selectedEnemy != null && _selectedEnemy.Alive) ? _selectedEnemy : FindNearestAliveEnemy(_heroActor.position, 18f);
                if (shown == null || !shown.Alive || shown.Root == null) _targetHeader.Hide();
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

            if (_hudCanvas == null || MainCamera == null) return;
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
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (!e.Alive || e.Root == null) { if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false); continue; }
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = dist <= 28f && (e.Hp < e.MaxHp || e.Spec.IsMiniBoss || e.Spec.IsFinalBoss);
                Vector3 sp = MainCamera.WorldToScreenPoint(e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f));
                if (!showBar || sp.z <= 0.1f) { if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false); continue; }
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                if (e.OverheadRoot == null)
                {
                    var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank);
                    e.OverheadStyled = styled; e.OverheadRoot = styled.RootRt;
                }
                e.OverheadRoot.gameObject.SetActive(true);
                e.OverheadRoot.position = new Vector3(sp.x, sp.y, 0f);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, e.Hp < e.MaxHp, false, true);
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
    }
}
