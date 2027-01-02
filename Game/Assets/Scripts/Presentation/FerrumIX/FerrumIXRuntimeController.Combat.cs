using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.FerrumIX;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.FerrumIX
{
    public sealed partial class FerrumIXRuntimeController : IWorldCombatHost
    {
        internal sealed class FerrumEnemyRuntime : IWorldCombatTarget
        {
            public FerrumIXRuntimeController Owner;
            public FerrumIXEnemySpawnSpec Spec;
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
            public bool SteelShieldActive;
            public float SteelShieldTimer;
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
                IsEngaged = false;
                SteelShieldActive = false;
                SteelShieldTimer = 0f;
                TelegraphTimer = 0f;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = Spec.IsFinalBoss ? 5.5f : 7.5f;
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
        private readonly List<FerrumEnemyRuntime> _enemies = new List<FerrumEnemyRuntime>();
        private FerrumEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private DriveBossRuntimeDirector _driveBossDirector;
        private string _selectedDriveBossId = "";
        private float _lastDriveBossClickTime;
        private string _lastDriveBossClickId = "";
        private readonly Dictionary<string, DriveBossCombatTargetAdapter> _driveBossTargets =
            new Dictionary<string, DriveBossCombatTargetAdapter>(StringComparer.OrdinalIgnoreCase);
        private DriveMonsterFieldDirector _driveMonsterDirector;
        private string _selectedDriveMonsterId = "";
        private float _lastDriveMonsterClickTime;
        private string _lastDriveMonsterClickId = "";
        private readonly Dictionary<string, DriveMonsterCombatTargetAdapter> _driveMonsterTargets =
            new Dictionary<string, DriveMonsterCombatTargetAdapter>(StringComparer.OrdinalIgnoreCase);
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private readonly System.Random _combatRng = new System.Random(3009);
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private readonly List<Transform> _staleDetourKeysScratch = new List<Transform>();
        private readonly Transform[] _enemyMoveIgnoreScratch = new Transform[3];
        private readonly Transform[] _enemySeparationIgnoreScratch = new Transform[16];
        private Vector3 _activeEnemyFromPos;
        private Vector3 _activeEnemyHomePos;
        private float _activeEnemyMaxLeashSq;
        private Func<float, float, bool> _enemyIsWalkableFn;
        private Func<float, float, float> _enemySampleFloorFn;

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 3009));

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
            => FerrumIXWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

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
            _selectedDriveMonsterId = "";
            _enemyDetourSides.Clear();
            ClearHeroAndSquadStatuses();
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null) continue;
                e.TelegraphTimer = 0f;
                e.ActiveSkillName = "";
                e.IsEngaged = false;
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
                    e.SteelShieldActive = false;
                    e.SteelShieldTimer = 0f;
                    e.DeathHideTimer = -1f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = e.Spec.IsFinalBoss ? 5.5f : 7.5f;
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
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            foreach (var kv in _driveMonsterTargets)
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
                _selectedDriveMonsterId = "";
                target = _selectedPlanetaryEnemy;
                return true;
            }
            if (_selectedEnemy == null && _heroActor != null
                && TryGetSelectedDriveBossTarget(maxRange, out var selectedDriveBoss))
            {
                _selectedDriveMonsterId = "";
                target = selectedDriveBoss;
                return true;
            }
            if (_selectedEnemy == null && _heroActor != null
                && TryGetSelectedDriveMonsterTarget(maxRange, out var selectedDriveMonster))
            {
                target = selectedDriveMonster;
                return true;
            }
            FerrumEnemyRuntime chosen = null;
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
                    _selectedDriveMonsterId = "";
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
                    _selectedDriveMonsterId = "";
                    target = pNear;
                    return true;
                }
            }
            if (chosen == null && _heroActor != null
                && TryGetNearestDriveBossTarget(_heroActor.position, maxRange, out var dbNear))
            {
                _selectedDriveMonsterId = "";
                target = dbNear;
                return true;
            }
            if (chosen == null && _heroActor != null
                && TryGetNearestDriveMonsterTarget(_heroActor.position, maxRange, out var dmNear))
            {
                target = dmNear;
                return true;
            }
            if (chosen != null)
            {
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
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
            AppendAliveDriveMonsterTargets(output);
        }

        private void SpawnAllFerrumEnemies()
        {
            var specs = FerrumIXWorldData.GetEnemySpawns();
            var host = new GameObject("FerrumIX_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new FerrumIXAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            InitializeDriveBosses();
            InitializeDriveMonsters();
        }

        private void SpawnSingleEnemy(FerrumIXEnemySpawnSpec spec, Transform parent, FerrumIXAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsMiniBoss && _progress != null && _progress.SiegeWalkerDefeated) return;
            if (spec.IsFinalBoss && _progress != null && _progress.KargosDefeated) return;

            float fy = FerrumIXWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                var dummySpec = new FerrumIXAssetSlotSpec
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
                var mat = loader.GetOrCreateIndustrialMaterial(
                    "EnemyArmor", new Color(0.55f, 0.22f, 0.12f), 0.7f, 0.35f, new Color(0.8f, 0.25f, 0.08f));
                var fallbackGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    spec.SpawnId + "_SculptFallback",
                    root.transform,
                    new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f),
                    new Vector3(spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f),
                    mat,
                    addCollider: false);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(fallbackGo, null, spec.VisualHeightMeters);
            }

            // Colisor de seleção/clique limpo
            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f);
            cap.radius = Mathf.Max(0.75f, spec.VisualHeightMeters * 0.36f);
            cap.height = Mathf.Max(1.6f, spec.VisualHeightMeters);

            // Escala unificada via ProgressionBalanceCurve + multiplicador de Dilema
            MonsterCombatRank rank = spec.IsFinalBoss ? MonsterCombatRank.UniqueBoss
                : (spec.IsMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            var curveSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(spec.Level, rank);
            float baseHp = curveSnap.MaxHp * (spec.IsFinalBoss && _progress != null ? _progress.BossHpMultiplier : 1f);

            var enemy = new FerrumEnemyRuntime
            {
                Owner = this,
                Spec = spec,
                Root = root.transform,
                HomePos = root.transform.position,
                MaxHp = baseHp,
                Hp = baseHp,
                Attack = curveSnap.Atk,
                Defense = curveSnap.Def,
                AttackCooldown = 1.4f,
                SkillCooldown = spec.IsFinalBoss ? 5.5f : 7.5f,
                HitCollider = cap,
                Animator = enemyAnim
            };
            _enemies.Add(enemy);
        }

        private bool _dilemmaHordeSpawned;

        private void SpawnDilemmaHordeReinforcementsIfNeeded()
        {
            if (_dilemmaHordeSpawned || _progress == null || _progress.KargosDefeated || _progress.Chapter03Completed) return;
            int extra = _progress.ExtraHordeCount;
            if (extra <= 0 || _world?.WorldRoot == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i]?.Spec != null && _enemies[i].Spec.IsHordeReinforcement) { _dilemmaHordeSpawned = true; return; }
            _dilemmaHordeSpawned = true;
            var host = _world.WorldRoot.transform.Find("FerrumIX_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new FerrumIXAssetSlotLoader();
            for (int i = 0; i < extra; i++)
            {
                float angle = (i / (float)extra) * Mathf.PI * 2f;
                float posX = FerrumIXWorldData.AntechamberCenterX + Mathf.Cos(angle) * 18f;
                float posZ = FerrumIXWorldData.AntechamberCenterZ + Mathf.Sin(angle) * 16f;
                var sp = new FerrumIXEnemySpawnSpec
                {
                    SpawnId = $"ferrum_horde_{i + 1:00}",
                    SpeciesId = i % 2 == 0 ? FerrumIXIds.SlagHoundSpeciesId : FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = i % 2 == 0 ? "Cão de Escória da Horda" : "Soldado Balístico da Horda",
                    DisplayNameEn = i % 2 == 0 ? "Horde Slag Hound" : "Horde Rail Trooper",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria,
                    Level = MapDepthLevelRules.ComputeLinearDepthLevel(
                        posX, posZ,
                        FerrumIXWorldData.DefaultSpawnX, FerrumIXWorldData.DefaultSpawnZ,
                        50f, 825f, 22, 31),
                    IsHordeReinforcement = true,
                    PosX = posX,
                    PosZ = posZ,
                    PatrolRadius = 8f,
                    DropInModelPath = i % 2 == 0
                        ? "Models/Monsters/monster_slag_hound"
                        : $"{FerrumIXIds.DropInModelsRoot}/Monsters/monster_ferrum_rail_trooper",
                    FallbackModelPath = i % 2 == 0
                        ? "Models/Monsters/monster_slag_hound"
                        : "Models/Characters/Classes/Class_07_LancadorOrbital",
                    VisualHeightMeters = 1.9f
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
                // 1. Clicou em um inimigo do roster planetário ou legado?
                if (TryHandlePlanetaryMonsterClick(hit.transform))
                {
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                    return;
                }
                if (TryResolveClickedDriveBoss(hit.transform, hit.point, out string clickedDbId, out Vector3 clickedDbPos))
                {
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = clickedDbId;
                    _selectedDriveMonsterId = "";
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
                if (TryResolveClickedDriveMonster(hit.transform, hit.point, out string clickedDmId, out Vector3 clickedDmPos))
                {
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = clickedDmId;
                    GetOrCreateDriveMonsterTarget(clickedDmId, clickedDmPos);
                    EnsureCombatService().CancelJackpotChase();
                    bool isDoubleDm = string.Equals(_lastDriveMonsterClickId, clickedDmId, StringComparison.Ordinal)
                                   && (Time.unscaledTime - _lastDriveMonsterClickTime) <= 0.45f;
                    _lastDriveMonsterClickId = clickedDmId;
                    _lastDriveMonsterClickTime = Time.unscaledTime;
                    if (isDoubleDm)
                        AutoAttackToggleState.Enabled = true;
                    return;
                }
                var clickedEnemy = FindEnemyByTransform(hit.transform);
                if (clickedEnemy != null && clickedEnemy.Alive)
                {
                    _selectedEnemy = clickedEnemy;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                    EnsureCombatService().CancelJackpotChase();
                    bool isDouble = string.Equals(_lastEnemyClickId, clickedEnemy.Spec.SpawnId, StringComparison.Ordinal)
                                 && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
                    _lastEnemyClickId = clickedEnemy.Spec.SpawnId;
                    _lastEnemyClickTime = Time.unscaledTime;
                    if (isDouble)
                        AutoAttackToggleState.Enabled = true;
                    return;
                }

                // 2. Clicou no solo caminhável? Move até lá
                float y = FerrumIXWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok)
                {
                    _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z);
                    _hasMoveTarget = true;
                    EnsureCombatService().CancelJackpotChase();
                    if (!AutoAttackToggleState.Enabled && _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Transform != null
                        && Vector3.Distance(_moveTargetPos, _selectedPlanetaryEnemy.Transform.position) > SelectedPlanetaryMaxKeepDistanceMeters)
                    {
                        _selectedPlanetaryEnemy = null;
                    }
                    if (!AutoAttackToggleState.Enabled && HasAliveSelectedDriveBoss()
                        && TryGetSelectedDriveBossTarget(float.MaxValue, out var keepDb)
                        && Vector3.Distance(_moveTargetPos, ((IWorldCombatTarget)keepDb).WorldPosition) > SelectedPlanetaryMaxKeepDistanceMeters)
                    {
                        _selectedDriveBossId = "";
                    }
                    if (!AutoAttackToggleState.Enabled && HasAliveSelectedDriveMonster()
                        && TryGetSelectedDriveMonsterTarget(float.MaxValue, out var keepDm)
                        && Vector3.Distance(_moveTargetPos, ((IWorldCombatTarget)keepDm).WorldPosition) > SelectedPlanetaryMaxKeepDistanceMeters)
                    {
                        _selectedDriveMonsterId = "";
                    }
                }
            }
        }

        private float ResolveHeroBasicAttackRange()
        {
            var weaponCtrl = _heroRig != null && _heroRig.WeaponController != null
                ? _heroRig.WeaponController
                : (_heroActor != null ? _heroActor.GetComponentInChildren<CharacterWeaponAttachmentController>(true) : null);
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, weaponCtrl != null ? weaponCtrl.ActiveRightModelPath : null);
            if (profile == null) return 3.4f;
            return Mathf.Clamp(profile.IsRanged ? profile.ReachMeters : 3.4f, 3.4f, 7.5f);
        }

        private static float GetTargetBodyRadius(IWorldCombatTarget target)
            => target != null ? Mathf.Max(0.45f, target.VisualHeightMeters * 0.25f) : 0.45f;

        private FerrumEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            if (_heroActor == null) return null;
            FerrumEnemyRuntime best = null;
            float bestDist = float.MaxValue;
            Vector2 fromFlat = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                Vector3 ep = e.Root.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y)) continue;
                float surf = AutoCombatRules.SurfaceDistance(fromFlat, new Vector2(ep.x, ep.z), GetTargetBodyRadius(e));
                if (surf > maxDist || surf >= bestDist) continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, e.Root)) continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(e, maxDist)) continue;
                bestDist = surf;
                best = e;
            }
            return best;
        }

        private void AcquireNearestAutoAttackTarget(UnifiedWorldCombatService svc, float maxDist, out FerrumEnemyRuntime legacyPick, out IWorldCombatTarget planetaryPick)
        {
            legacyPick = null;
            planetaryPick = null;
            if (_heroActor == null) return;

            Vector3 heroPos = _heroActor.position;
            var legacy = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            var planetary = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    svc != null ? (Func<IWorldCombatTarget, bool>)(t => svc.IsPlanetTargetValidForAutoAttack(t, maxDist)) : null)
                : null;

            if (legacy == null && planetary == null) return;
            if (legacy == null) { planetaryPick = planetary; return; }
            if (planetary == null) { legacyPick = legacy; return; }

            Vector2 hp = new Vector2(heroPos.x, heroPos.z);
            Vector3 lp = legacy.Root.position;
            float dLegacy = AutoCombatRules.SurfaceDistance(hp, new Vector2(lp.x, lp.z), GetTargetBodyRadius(legacy));
            float dPlanetary = planetary.Transform != null
                ? AutoCombatRules.SurfaceDistance(hp, new Vector2(planetary.Transform.position.x, planetary.Transform.position.z), GetTargetBodyRadius(planetary))
                : float.MaxValue;
            if (dPlanetary < dLegacy)
                planetaryPick = planetary;
            else
                legacyPick = legacy;
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            _heroStatusesTickedThisUpdate = dt > 0f && _heroUnit != null && _session?.PlayerSquad != null && _session.PlayerSquad.Contains(_heroUnit);
            float basicAttackRange = ResolveHeroBasicAttackRange();

            var kb = Keyboard.current;
            // [Espaço] liga/desliga Auto-Attack e trava o inimigo mais próximo se não houver alvo!
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive) && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster())
                {
                    AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nearLegacy, out var nearPlanetary);
                    if (nearPlanetary != null)
                    {
                        _selectedPlanetaryEnemy = nearPlanetary;
                        _selectedEnemy = null;
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
                    else if (nearLegacy != null)
                    {
                        _selectedEnemy = nearLegacy;
                        _selectedPlanetaryEnemy = null;
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
                    else if (_heroActor != null && TryGetNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDb))
                    {
                        _selectedDriveBossId = nearDb.BossId;
                        _selectedDriveMonsterId = "";
                    }
                    else if (_heroActor != null && TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDm))
                    {
                        _selectedDriveMonsterId = nearDm.MonsterId;
                    }
                }
            }

            IWorldCombatTarget jackpotTarget = (IWorldCombatTarget)GetSelectedDriveBossTargetOrNull()
                ?? GetSelectedDriveMonsterTargetOrNull();
            if (jackpotTarget == null)
            {
                if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                    jackpotTarget = _selectedEnemy;
                else if (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null)
                    jackpotTarget = _selectedPlanetaryEnemy;
            }
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, jackpotTarget, basicAttackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                bool hasAliveDrive = HasAliveSelectedDriveBoss() || HasAliveSelectedDriveMonster();
                if (!hasAliveDrive && TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange))
                {
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
                else
                {
                    if (hasAliveDrive)
                    {
                        _selectedPlanetaryEnemy = null;
                        _selectedEnemy = null;
                    }
                    else if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (!hasAliveDrive && (_selectedEnemy == null || !_selectedEnemy.Alive))
                    {
                        AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var cand, out var pCand);
                        if (pCand != null)
                        {
                            _selectedPlanetaryEnemy = pCand;
                            _selectedEnemy = null;
                            _selectedDriveBossId = "";
                            _selectedDriveMonsterId = "";
                            TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange);
                        }
                        else if (cand != null)
                        {
                            _selectedEnemy = cand;
                            _selectedPlanetaryEnemy = null;
                            _selectedDriveBossId = "";
                            _selectedDriveMonsterId = "";
                        }
                    }
                    if (_selectedPlanetaryEnemy == null && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                    {
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                        Vector3 heroPos = _heroActor.position;
                        Vector3 enemyPos = _selectedEnemy.Root.position;
                        Vector3 toE = enemyPos - heroPos;
                        toE.y = 0f;
                        float bodyR = GetTargetBodyRadius(_selectedEnemy);
                        float dist = AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(enemyPos.x, enemyPos.z), bodyR);
                        if (dist > basicAttackRange)
                        {
                            if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                                _selectedEnemy = null;
                            else
                                svc.SetPlanetAutoMoveGoal(ResolveAutoChaseGoal(heroPos, enemyPos, bodyR, _selectedEnemy.Root), ref _moveTargetPos, ref _hasMoveTarget);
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
                        if (!TryTickDriveBossAutoAttack(svc, dt, basicAttackRange))
                            TryTickDriveMonsterAutoAttack(svc, dt, basicAttackRange);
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

            // Tick de todos os inimigos, telemetria de skills, fases do General Kargos e barras overhead
            TickAllEnemiesAi(dt);
            UpdateTargetHeaderAndOverheadBars();
        }

        private void TryCastHeroSkillSlot(int slotIndex)
        {
            _combatService = EnsureCombatService();
            _combatService.TryCastHeroSkillSlot(slotIndex);
        }

        private void PerformHeroBasicAttack(FerrumEnemyRuntime target)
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

            Vector3 heroPos = _heroActor.position;
            if (_enemyDetourSides.Count > _enemies.Count + 8)
                PruneStaleEnemyDetourSides();
            if (_enemyIsWalkableFn == null)
                _enemyIsWalkableFn = IsActiveEnemyWalkableXZ;
            if (_enemySampleFloorFn == null)
                _enemySampleFloorFn = SampleActiveEnemyFloorY;

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.Root == null) continue;

                if (!e.Alive)
                {
                    e.IsEngaged = false;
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

                // Debuffs ativos em tempo real
                for (int s = e.Statuses.Count - 1; s >= 0; s--)
                {
                    e.Statuses[s].RemainingSeconds -= dt;
                    if (e.Statuses[s].RemainingSeconds <= 0f)
                        e.Statuses.RemoveAt(s);
                }

                if (e.SteelShieldActive)
                {
                    e.SteelShieldTimer -= dt;
                    if (e.SteelShieldTimer <= 0f) e.SteelShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
                Vector3 toHero = heroPos - ePos;
                toHero.y = 0f;
                float distToHero = toHero.magnitude;
                float aggroRadius = e.Spec.IsFinalBoss ? 34f : (e.Spec.IsMiniBoss ? 22f : 16f);

                if (BossBuffWarningRules.ShouldAutoTriggerForTarget(e.Spec.IsFinalBoss, e.Spec.IsMiniBoss, e.Spec.IsHordeReinforcement)
                    && distToHero <= aggroRadius + 8f
                    && !_isRewindingDeath
                    && !CutsceneVideoOverlayController.AnyPlaying
                    && !BossBuffWarningModalOverlay.IsAnyOpen)
                {
                    bool bossDefeated = _progress != null && (e.Spec.IsFinalBoss ? _progress.KargosDefeated : _progress.SiegeWalkerDefeated);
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

                // Fases do Chefe Final General Blindado Kargos!
                if (e.Spec.IsFinalBoss && distToHero <= 34f)
                {
                    float hpFrac = e.Hp / Mathf.Max(1f, e.MaxHp);
                    if (!e.BattleCryPhase1Played && hpFrac < 0.99f)
                    {
                        e.BattleCryPhase1Played = true;
                        ShowToast(FerrumIXDialogueCatalog.GetKargosBattleCry(1, IsEnglish), 3.6f);
                    }
                    if (e.BossPhase == 1 && hpFrac <= 0.65f)
                    {
                        e.BossPhase = 2;
                        e.SteelShieldActive = true;
                        e.SteelShieldTimer = 10f;
                        e.Hp = Mathf.Min(e.MaxHp, e.Hp + e.MaxHp * 0.08f);
                        ShowToast(FerrumIXDialogueCatalog.GetKargosBattleCry(2, IsEnglish), 4.2f);
                    }
                    else if (e.BossPhase == 2 && hpFrac <= 0.35f)
                    {
                        e.BossPhase = 3;
                        ShowToast(FerrumIXDialogueCatalog.GetKargosBattleCry(3, IsEnglish), 4.2f);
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
                        float aoeRadius = e.Spec.IsFinalBoss ? 7.5f : 5.2f;
                        if (distToHero <= aoeRadius)
                        {
                            int skillDmg = Mathf.RoundToInt(e.Attack * (e.Spec.IsFinalBoss ? 1.85f : 1.45f));
                            ApplyDamageToHero(skillDmg, e.ActiveSkillName);
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (distToHero <= aggroRadius)
                {
                    e.IsEngaged = true;
                    bool isRanged = e.Spec.SpeciesId == FerrumIXIds.SmogDroneSpeciesId || e.Spec.SpeciesId == FerrumIXIds.RailTrooperSpeciesId;
                    float desiredRange = isRanged ? 11.5f : (e.Spec.IsFinalBoss ? 3.8f : 3.0f);
                    float bodyRadius = ResolveEnemyBodyRadius(e);
                    const float bodyHeight = 1.8f;
                    const float maxStepUp = 0.65f;

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    if (distToHero > desiredRange)
                    {
                        float spd = e.Spec.IsFinalBoss ? 4.1f : (e.Spec.IsMiniBoss ? 3.8f : 4.7f);
                        Vector3 desiredDir = distToHero > 0.0001f ? toHero / distToHero : Vector3.zero;
                        int preferredSide = 0;
                        _enemyDetourSides.TryGetValue(e.Root, out preferredSide);

                        _activeEnemyFromPos = ePos;
                        _activeEnemyHomePos = e.HomePos;
                        float maxLeash = aggroRadius + 16f;
                        _activeEnemyMaxLeashSq = maxLeash * maxLeash;

                        _enemyMoveIgnoreScratch[0] = e.Root;
                        _enemyMoveIgnoreScratch[1] = _heroActor;
                        _enemyMoveIgnoreScratch[2] = _danteFollowActor;

                        if (desiredDir.sqrMagnitude > 0.0001f
                            && CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                ePos,
                                desiredDir,
                                spd * dt,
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
                            e.SkillCooldown = e.Spec.IsFinalBoss ? 7.5f : 9.5f;
                            StartEnemyTelegraphedSkill(e);
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.65f : 1.85f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null);
                        }
                    }

                    ApplyEnemySiblingSeparation(e, bodyRadius, bodyHeight, maxStepUp, aggroRadius, dt);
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

        private static bool IsFiniteVec3(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsInfinity(v.x)
            && !float.IsNaN(v.y) && !float.IsInfinity(v.y)
            && !float.IsNaN(v.z) && !float.IsInfinity(v.z);

        private static float ResolveEnemyBodyRadius(FerrumEnemyRuntime e)
        {
            if (e == null || e.Spec == null) return 0.48f;
            float raw = e.Spec.IsFinalBoss ? 1.40f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
            return Mathf.Clamp(raw, 0.38f, 1.4f);
        }

        private bool IsActiveEnemyWalkableXZ(float x, float z)
        {
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return false;
            if (_progress != null && !_progress.RefineryGateOpened && FerrumIXWorldData.IsCrossingBlastGate(_activeEnemyFromPos.x, _activeEnemyFromPos.z, x, z))
                return false;
            float fy = FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool ok);
            if (!ok || float.IsNaN(fy) || float.IsInfinity(fy))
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
            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                return _activeEnemyFromPos.y;
            float fy = FerrumIXWorldData.SampleWalkableFloorY(x, z, out bool ok);
            return ok && !float.IsNaN(fy) && !float.IsInfinity(fy) ? fy : _activeEnemyFromPos.y;
        }

        private void ApplyEnemySiblingSeparation(FerrumEnemyRuntime self, float selfRadius, float bodyHeight, float maxStepUp, float aggroRadius, float dt)
        {
            if (self == null || self.Root == null || dt <= 0f) return;
            Vector3 curPos = self.Root.position;
            float pushX = 0f;
            float pushZ = 0f;
            int overlapCount = 0;

            _enemySeparationIgnoreScratch[0] = self.Root;
            _enemySeparationIgnoreScratch[1] = _heroActor;
            _enemySeparationIgnoreScratch[2] = _danteFollowActor;
            int ignoreIdx = 3;
            for (int k = 3; k < _enemySeparationIgnoreScratch.Length; k++)
                _enemySeparationIgnoreScratch[k] = null;

            for (int j = 0; j < _enemies.Count; j++)
            {
                var other = _enemies[j];
                if (other == null || other == self || !other.Alive || other.Root == null || !other.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 otherPos = other.Root.position;
                if (Mathf.Abs(otherPos.y - curPos.y) > 2.4f)
                    continue;
                float otherRadius = ResolveEnemyBodyRadius(other);
                float minDist = selfRadius + otherRadius;
                float dx = curPos.x - otherPos.x;
                float dz = curPos.z - otherPos.z;
                float distSq = dx * dx + dz * dz;
                if (distSq >= minDist * minDist)
                    continue;

                // Ignora apenas irmãos já sobrepostos para não auto-bloquear a separação pelos seus HitColliders.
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
            if (pushMag <= 0.001f) return;

            float maxPush = Mathf.Min(pushMag * 0.5f, 2.2f * dt);
            float candX = curPos.x + (pushX / pushMag) * maxPush;
            float candZ = curPos.z + (pushZ / pushMag) * maxPush;

            if (_progress != null && !_progress.RefineryGateOpened && FerrumIXWorldData.IsCrossingBlastGate(curPos.x, curPos.z, candX, candZ))
                return;

            float fy = FerrumIXWorldData.SampleWalkableFloorY(candX, candZ, out bool ok);
            if (!ok || float.IsNaN(fy) || float.IsInfinity(fy) || Mathf.Abs(fy - curPos.y) > 2.8f)
                return;

            float maxLeash = aggroRadius + 16f;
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
            _staleDetourKeysScratch.Clear();
            foreach (var kv in _enemyDetourSides)
            {
                if (kv.Key == null)
                    _staleDetourKeysScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleDetourKeysScratch.Count; i++)
                _enemyDetourSides.Remove(_staleDetourKeysScratch[i]);
        }

        private void StartEnemyTelegraphedSkill(FerrumEnemyRuntime e)
        {
            if (e.Spec.IsFinalBoss)
            {
                e.ActiveSkillName = e.BossPhase >= 3 ? "TERREMOTO DA FORNALHA" : "MARTELADA DE FUNDIÇÃO";
                e.TelegraphDuration = 1.25f;
            }
            else if (e.Spec.IsMiniBoss)
            {
                e.ActiveSkillName = "SALVA DE MORTEIROS TÉRMICOS";
                e.TelegraphDuration = 1.15f;
            }
            else if (e.Spec.SpeciesId == FerrumIXIds.SlagHoundSpeciesId)
            {
                e.ActiveSkillName = "ARRANCADA INCANDESCENTE";
                e.TelegraphDuration = 0.95f;
            }
            else if (e.Spec.SpeciesId == FerrumIXIds.SmogDroneSpeciesId)
            {
                e.ActiveSkillName = "NUVEM DE FUMAÇA ÁCIDA";
                e.TelegraphDuration = 0.90f;
            }
            else
            {
                e.ActiveSkillName = "DISPARO BALÍSTICO PERFURANTE";
                e.TelegraphDuration = 0.95f;
            }

            e.TelegraphTimer = e.TelegraphDuration;
            e.Animator?.PlaySkill(e.BossPhase >= 2);
            float radius = e.Spec.IsFinalBoss ? 7.5f : 5.2f;
            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(
                e.Root.position, radius, new Color(1.00f, 0.26f, 0.08f, 0.42f));
        }

        private void DealDamageToEnemy(FerrumEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.SteelShieldActive ? rawDmg * 0.55f : rawDmg;
            int finalDmg = Mathf.Max(1, Mathf.RoundToInt(dmg));
            e.Hp = Mathf.Max(0f, e.Hp - finalDmg);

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

        private void OnEnemyDefeated(FerrumEnemyRuntime e)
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

            // Recompensas unificadas: ProgressionBalanceCurve + LevelGapRewardPolicy + CrystalDust + spillover FFT único + WorldLootDropManager + EnemyRespawnRules!
            e.RespawnTimer = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);

            // Marcos narrativos de Mini-Boss & Chefe Final!
            if (e.Spec.IsMiniBoss)
            {
                _progress.SiegeWalkerDefeated = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ ANDARILHO DE CERCO DESTRUÍDO! Avance a Sudeste até a Caldeira do General Blindado Kargos!",
                    "✦ FERRUM-IX SIEGE WALKER DESTROYED! Advance Southeast into General Kargos's Furnace Arena!"), 4.8f);
            }
            else if (e.Spec.IsFinalBoss)
            {
                _progress.KargosDefeated = true;
                EnsureBossUniqueItemGuaranteed(FerrumIXIds.KargosBossUniqueShieldId, deathPos);
                if (_world?.KineticCrystalAltarRoot != null)
                    _world.KineticCrystalAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(Tr(
                    "✦ GENERAL BLINDADO KARGOS DERROTADO! Recolha o Fragmento 3/7 — Cristal Cinético [F] no pedestal da Caldeira (SE)!",
                    "✦ ARMORED GENERAL KARGOS DEFEATED! Claim Fragment 3/7 — Kinetic Crystal [F] at the Furnace Core pedestal (SE)!"), 5.5f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                if (AutoAttackToggleState.Enabled
                    && _heroActor != null
                    && !HasAliveSelectedDriveBoss()
                    && !HasAliveSelectedDriveMonster())
                {
                    var svc = EnsureCombatService();
                    AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nextLegacy, out var nextPlanetary);
                    if (nextPlanetary != null)
                    {
                        _selectedPlanetaryEnemy = nextPlanetary;
                        _selectedEnemy = null;
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
                    else if (nextLegacy != null)
                    {
                        _selectedEnemy = nextLegacy;
                        _selectedPlanetaryEnemy = null;
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
                }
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

            // Se o jogador estiver com Auto-Attack ativo e sem alvo valido, revida no inimigo mais proximo (legado ou planetario) sem dual-selection!
            if (AutoAttackToggleState.Enabled
                && _heroActor != null
                && (_selectedEnemy == null || !_selectedEnemy.Alive)
                && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive)
                && !HasAliveSelectedDriveBoss()
                && !HasAliveSelectedDriveMonster())
            {
                var svc = EnsureCombatService();
                AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.LeashMeters, out var nearLegacy, out var nearPlanetary);
                if (nearPlanetary != null)
                {
                    _selectedPlanetaryEnemy = nearPlanetary;
                    _selectedEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
                else if (nearLegacy != null)
                {
                    _selectedEnemy = nearLegacy;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerFerrumDeathRewind();
        }

        private void TriggerFerrumDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = "";
            _selectedDriveMonsterId = "";
            ClearHeroAndSquadStatuses();
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            foreach (var kv in _driveBossTargets)
                kv.Value?.ClearStatuses();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            foreach (var kv in _driveMonsterTargets)
                kv.Value?.ClearStatuses();
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();

            // Aplica perda de XP de sessão não consolidado ao morrer (regra oficial!)
            long xpLost = 0L;
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out _);
            string lore = xpLost > 0L
                ? Tr($"Derrotado em Ferrum-IX — {xpLost:N0} XP não consolidado perdido. Retornando ao último Checkpoint...",
                     $"Defeated on Ferrum-IX — {xpLost:N0} unconsolidated XP lost. Returning to last Checkpoint...")
                : Tr("Derrotado em Ferrum-IX — Retornando ao último Checkpoint...",
                     "Defeated on Ferrum-IX — Returning to last Checkpoint...");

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
                _floorY = FerrumIXWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                if (_danteFollowActor != null)
                {
                    float dx = rx - 1.8f;
                    float dz = rz - 1.5f;
                    float dy = FerrumIXWorldData.SampleWalkableFloorY(dx, dz, out bool dOk);
                    _danteFollowActor.position = new Vector3(dx, dOk ? dy : _floorY, dz);
                }
                _hasMoveTarget = false;
                _habitatDirector?.ForceEvaluateNow(snapFog: false);
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(FerrumEnemyRuntime e)
        {
            if (e == null) return;
            if (e.OverheadRoot != null && e.OverheadRoot.gameObject.activeSelf)
                e.OverheadRoot.gameObject.SetActive(false);
            e.OverheadStyled?.ClearBinding();
        }

        private static bool IsEnemyInCombat(FerrumEnemyRuntime e)
            => e != null && (e.IsEngaged || e.Hp < e.MaxHp || e.TelegraphTimer > 0f || e.SteelShieldActive);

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
            bool heroUnavailableOrMenuOpen = ShouldHideCombatTargetOverlays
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

            // 1. Barra de Alvo / Chefe no topo central (CombatTargetHeaderHud)
            if (_targetHeader != null)
            {
                var selectedAlive = (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Hp > 0f
                    && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy)
                    ? _selectedEnemy
                    : null;
                var shown = planetaryOwnsHeader ? null : (selectedAlive ?? FindNearestEngagedOrDamagedEnemy(_heroActor.position, 14f));
                if (shown == null || !shown.Alive || shown.Hp <= 0f || shown.Root == null || !shown.Root.gameObject.activeInHierarchy)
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
                        _heroUnit != null ? _heroUnit.Level : 22,
                        heroPct,
                        shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null,
                        showCast ? (Color?)new Color(1.0f, 0.44f, 0.14f) : null,
                        IsEnglish);
                }
            }

            // Icone AAA de Alvo Selecionado sobre o monstro focado (asas ciano + HP + Nivel + Reticula)
            if (!planetaryOwnsHeader && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Hp > 0f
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

            // 2. Barras compactas de HP acima dos monstros em combate
            if (planetaryOwnsHeader || _hudCanvas == null || MainCamera == null)
            {
                if (_overheadBarsParent != null)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                    HideEnemyOverheadBar(_enemies[i]);
                return;
            }

            float canvasScale = _hudCanvas.scaleFactor > 0.01f ? _hudCanvas.scaleFactor : 1f;
            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<FerrumEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                bool isActive = e != null && e.Root != null && e.Root.gameObject.activeInHierarchy;
                if (e == null || !e.Alive || e.Hp <= 0f || !isActive)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isSelected = ReferenceEquals(e, _selectedEnemy) && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                bool isInCombat = IsEnemyInCombat(e);
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = !isSelected && EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    e.Alive && e.Hp > 0f,
                    isActive,
                    heroUnavailableOrMenuOpen,
                    isInCombat,
                    e.Hp < e.MaxHp ? 1f : 0f,
                    false,
                    isSelected,
                    dist);
                Vector3 wp = e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f);
                Vector3 sp = MainCamera.WorldToScreenPoint(wp);
                bool screenVisible = EnemyCombatBarRules.IsScreenAnchorVisible(
                    sp.x, sp.y, sp.z, Screen.width, Screen.height,
                    marginPx: 0f, minDepth: 0.1f, maxDepth: 75f);
                if (!showBar || !screenVisible)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                float estHalfWidth = rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f);
                float baseHalfWidth = e.OverheadStyled != null && ReferenceEquals(e.OverheadStyled.LastBoundOwner, e) && e.OverheadStyled.MeasuredHalfWidth(true) > 0f
                    ? e.OverheadStyled.MeasuredHalfWidth(true)
                    : estHalfWidth;
                barEnemies.Add(e);
                layoutList.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = baseHalfWidth * canvasScale,
                    ExtentUp = 27f * canvasScale,
                    ExtentDown = 7f * canvasScale,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, isInCombat, dist),
                    ShowNameplate = EnemyCombatBarRules.ShouldShowOverheadNameplate(isInCombat, false, isSelected),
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
                var g = new GameObject("FerrumIX_OverheadEnemyBars", typeof(RectTransform));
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

            Rect safeRect = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(Screen.width, Screen.height);
            bool hasObs = WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect obsRect);
            EnemyOverheadBarStyleAndLayout.ResolveLayout(layoutList, safeRect, hasObs, obsRect, 136f * canvasScale);
            RectTransform parentRt = _overheadBarsParent as RectTransform;
            Camera uiCam = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _hudCanvas.worldCamera;
            for (int i = 0; i < barEnemies.Count; i++)
            {
                var e = barEnemies[i];
                var item = layoutList[i];
                if (!item.Visible)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                if (e.OverheadRoot == null) CreateEnemyOverheadBar(e);
                e.OverheadRoot.gameObject.SetActive(true);
                if (parentRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, item.ResolvedScreenPos, uiCam, out Vector2 localPos))
                    e.OverheadRoot.localPosition = new Vector3(localPos.x, localPos.y, 0f);
                else
                    e.OverheadRoot.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, IsEnemyInCombat(e), false, item.ShowNameplate);
            }
        }

        private void CreateEnemyOverheadBar(FerrumEnemyRuntime e)
        {
            var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
            var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank);
            e.OverheadStyled = styled;
            e.OverheadRoot = styled.RootRt;
            e.OverheadFill = styled.BarFill;
            e.OverheadLabel = styled.NameLabel;
        }

        private static void AddEnemyStatus(FerrumEnemyRuntime e, StatusEffectType status, float durationSec)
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

        private FerrumEnemyRuntime FindEnemyByTransform(Transform hit)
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

        private FerrumEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            FerrumEnemyRuntime best = null;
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

        private FerrumEnemyRuntime FindNearestEngagedOrDamagedEnemy(Vector3 pos, float maxDist)
        {
            FerrumEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Hp <= 0f || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                if (!IsEnemyInCombat(e)) continue;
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
            // Re-assenta pés em Y = 0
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
            private readonly FerrumIXRuntimeController _owner;
            private readonly string _bossId;
            private readonly DriveBossDef _def;
            private Transform _cachedTransform;
            private Vector3 _lastKnownPos;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            public string BossId => _bossId;
            public float HitRadius => Mathf.Clamp((_def != null ? _def.ScaleMeters : 4.6f) * 0.42f, 0.9f, 4.0f);

            public DriveBossCombatTargetAdapter(FerrumIXRuntimeController owner, string bossId, DriveBossDef def)
            {
                _owner = owner;
                _bossId = bossId;
                _def = def;
            }

            public void RefreshTransformAndPos(Transform root, Vector3 worldPos)
            {
                if (root != null && root.gameObject.activeInHierarchy)
                {
                    _cachedTransform = root;
                    _lastKnownPos = root.position;
                }
                else
                {
                    _cachedTransform = null;
                    if (!float.IsNaN(worldPos.x) && !float.IsNaN(worldPos.y) && !float.IsNaN(worldPos.z))
                        _lastKnownPos = worldPos;
                }
            }

            public void ClearStatuses() => _statuses.Clear();

            private Transform ResolveTransform()
            {
                if (_owner == null || _owner._driveBossDirector == null || !_owner._driveBossDirector.IsBossAlive(_bossId))
                {
                    _cachedTransform = null;
                    return null;
                }
                _cachedTransform = _owner.FindDriveBossTransform(_bossId);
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
            float IWorldCombatTarget.VisualHeightMeters => _def != null ? _def.ScaleMeters : 4.6f;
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
                Vector3 popPos = basePos + Vector3.up * ((_def != null ? _def.ScaleMeters : 4.6f) + 0.35f);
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
                FerrumIXWorldData.ArenaCenterX - 30f, 0f, FerrumIXWorldData.ArenaCenterZ + 22f));
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.FerrumIX,
                transform,
                spawnAnchor,
                SampleDriveBossGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : (_heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private static Vector3 SampleDriveBossGround(Vector3 pos)
            => new Vector3(pos.x, FerrumIXWorldData.SampleWalkableFloorY(pos.x, pos.z, out _), pos.z);

        private void ApplyDriveBossDamageToHero(float damage, string skillName)
        {
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(damage)), skillName);
        }

        private Transform FindDriveBossTransform(string bossId)
        {
            if (_driveBossDirector == null || string.IsNullOrEmpty(bossId)) return null;
            Transform roster = _driveBossDirector.transform.Find("DriveBosses_Roster");
            if (roster == null) return null;
            string expectedName = "DB_Boss_" + bossId;
            for (int i = roster.childCount - 1; i >= 0; i--)
            {
                Transform child = roster.GetChild(i);
                if (child != null
                    && child.gameObject.activeInHierarchy
                    && string.Equals(child.name, expectedName, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }

        private DriveBossCombatTargetAdapter GetOrCreateDriveBossTarget(string bossId, Vector3 worldPos)
        {
            if (!_driveBossTargets.TryGetValue(bossId, out var adapter) || adapter == null)
            {
                adapter = new DriveBossCombatTargetAdapter(this, bossId, DriveBossPackCatalog.FindById(bossId));
                _driveBossTargets[bossId] = adapter;
            }
            Transform root = FindDriveBossTransform(bossId);
            adapter.RefreshTransformAndPos(root, worldPos);
            return adapter;
        }

        private void AppendAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (_driveBossDirector == null || output == null) return;
            var defs = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.FerrumIX);
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def == null || !_driveBossDirector.IsBossAlive(def.BossId)) continue;
                var adapter = GetOrCreateDriveBossTarget(def.BossId, new Vector3(float.NaN, float.NaN, float.NaN));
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
            Transform roster = _driveBossDirector.transform.Find("DriveBosses_Roster");
            if (roster == null) return false;
            Transform cur = hitTransform;
            while (cur != null)
            {
                if (cur.parent == roster
                    && cur.gameObject.activeInHierarchy
                    && cur.name.StartsWith("DB_Boss_", StringComparison.Ordinal))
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
                if (cur == roster || cur == _driveBossDirector.transform) break;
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

        private DriveBossCombatTargetAdapter GetSelectedDriveBossTargetOrNull()
        {
            if (!HasAliveSelectedDriveBoss()) return null;
            var adapter = GetOrCreateDriveBossTarget(_selectedDriveBossId, new Vector3(float.NaN, float.NaN, float.NaN));
            return adapter != null && ((IWorldCombatTarget)adapter).Transform != null ? adapter : null;
        }

        private bool TryGetSelectedDriveBossTarget(float maxRange, out DriveBossCombatTargetAdapter adapter)
        {
            adapter = null;
            if (!HasAliveSelectedDriveBoss()) return false;
            var candidate = GetOrCreateDriveBossTarget(_selectedDriveBossId, new Vector3(float.NaN, float.NaN, float.NaN));
            if (((IWorldCombatTarget)candidate).Transform == null) return false;
            Vector3 bossPos = ((IWorldCombatTarget)candidate).WorldPosition;
            if (_heroActor != null)
            {
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(_heroActor.position.y, bossPos.y)) return false;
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
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, worldPos.y))
                return false;
            float dx = worldPos.x - pos.x;
            float dz = worldPos.z - pos.z;
            float reach = maxRange + hitRadius;
            if (dx * dx + dz * dz > reach * reach) return false;
            adapter = GetOrCreateDriveBossTarget(bossId, worldPos);
            if (((IWorldCombatTarget)adapter).Transform == null) { adapter = null; return false; }
            return true;
        }

        private bool TryTickDriveBossAutoAttack(UnifiedWorldCombatService svc, float dt, float basicAttackRange)
        {
            if (_heroActor == null || _driveBossDirector == null || svc == null) return false;
            if (!HasAliveSelectedDriveBoss())
            {
                if (HasAliveSelectedDriveMonster()) return false;
                if (!TryGetNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var autoDb))
                    return false;
                _selectedDriveBossId = autoDb.BossId;
            }
            _selectedDriveMonsterId = "";
            var dbTarget = GetOrCreateDriveBossTarget(_selectedDriveBossId, new Vector3(float.NaN, float.NaN, float.NaN));
            var dbIface = (IWorldCombatTarget)dbTarget;
            if (dbIface.Transform == null || !svc.IsPlanetTargetValidForAutoAttack(dbIface, AutoAttackToggleRules.LeashMeters))
            {
                _selectedDriveBossId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                return false;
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
                {
                    _selectedDriveBossId = "";
                    return false;
                }
                svc.SetPlanetAutoMoveGoal(ResolveAutoChaseGoal(heroPos, dbPos, bodyR, dbIface.Transform), ref _moveTargetPos, ref _hasMoveTarget);
            }
            else
            {
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                if (toB.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toB.normalized, Vector3.up), 14f * dt);
                if (svc.BasicAttackCooldown <= 0f)
                    svc.ExecuteBasicAttack(dbIface);
            }
            return true;
        }

        private sealed class DriveMonsterCombatTargetAdapter : IWorldCombatTarget
        {
            private readonly FerrumIXRuntimeController _owner;
            private readonly string _monsterId;
            private readonly DriveMonsterDef _def;
            private Transform _cachedTransform;
            private Vector3 _lastKnownPos;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            public string MonsterId => _monsterId;
            public float HitRadius => Mathf.Clamp((_def != null ? _def.ScaleMeters : 2.2f) * 0.44f, 0.65f, 3.0f);

            public DriveMonsterCombatTargetAdapter(FerrumIXRuntimeController owner, string monsterId, DriveMonsterDef def)
            {
                _owner = owner;
                _monsterId = monsterId;
                _def = def;
            }

            public void RefreshTransformAndPos(Transform root, Vector3 worldPos)
            {
                if (root != null && root.gameObject.activeInHierarchy)
                {
                    _cachedTransform = root;
                    _lastKnownPos = root.position;
                }
                else
                {
                    _cachedTransform = null;
                    if (!float.IsNaN(worldPos.x) && !float.IsNaN(worldPos.y) && !float.IsNaN(worldPos.z))
                        _lastKnownPos = worldPos;
                }
            }

            public void ClearStatuses() => _statuses.Clear();

            private Transform ResolveTransform()
            {
                if (_owner == null || _owner._driveMonsterDirector == null || !_owner._driveMonsterDirector.IsMonsterAlive(_monsterId))
                {
                    _cachedTransform = null;
                    return null;
                }
                _cachedTransform = _owner.FindDriveMonsterTransform(_monsterId);
                return _cachedTransform;
            }

            string IWorldCombatTarget.SpawnId => _monsterId;
            string IWorldCombatTarget.SpeciesId => _monsterId;
            string IWorldCombatTarget.DisplayName => _def != null ? _def.GetName(_owner != null && _owner.IsEnglish) : _monsterId;
            int IWorldCombatTarget.Level =>
                _owner != null && _owner._driveMonsterDirector != null && _owner._driveMonsterDirector.TryGetMonsterLevel(_monsterId, out int dLv)
                    ? dLv
                    : (_def != null ? _def.Level : 1);
            bool IWorldCombatTarget.IsMiniBoss => false;
            bool IWorldCombatTarget.IsFinalBoss => false;
            bool IWorldCombatTarget.IsBoss => false;
            MonsterCombatRank IWorldCombatTarget.Rank => MonsterCombatRank.Soldier;
            bool IWorldCombatTarget.Alive
            {
                get => _owner != null && _owner._driveMonsterDirector != null && _owner._driveMonsterDirector.IsMonsterAlive(_monsterId);
                set { }
            }
            float IWorldCombatTarget.Hp { get => ((IWorldCombatTarget)this).Alive ? 1f : 0f; set { } }
            float IWorldCombatTarget.MaxHp => _def != null ? Mathf.Max(1f, _def.MaxHp) : 1f;
            float IWorldCombatTarget.Defense => _def != null ? _def.Defense : 0f;
            float IWorldCombatTarget.VisualHeightMeters => _def != null ? _def.ScaleMeters : 2.2f;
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
                if (_owner == null || _owner._driveMonsterDirector == null || !_owner._driveMonsterDirector.IsMonsterAlive(_monsterId)) return;
                int finalDmg = Mathf.Max(1, rawDamage);
                _owner._driveMonsterDirector.RegisterExternalDamage(_monsterId, finalDmg);
                var tf = ResolveTransform();
                Vector3 basePos = tf != null ? tf.position : _lastKnownPos;
                Vector3 popPos = basePos + Vector3.up * ((_def != null ? _def.ScaleMeters : 2.2f) + 0.35f);
                var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, popKind, isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
                if (!_owner._driveMonsterDirector.IsMonsterAlive(_monsterId)
                    && string.Equals(_owner._selectedDriveMonsterId, _monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    _owner._selectedDriveMonsterId = "";
                }
            }

            void IWorldCombatTarget.ResetBossEncounterState() => _statuses.Clear();
        }

        private void InitializeDriveMonsters()
        {
            // H6 Fossas Abissais de Escavacao Sul (60, -360, Y=+6m, R=114x78m, Lv 30-32):
            // comporta o anel de 14..42m dos 11 monstros Drive (Lv 24-29) sem lava, acido ou overlap com bosses.
            Vector3 spawnAnchor = SampleDriveBossGround(new Vector3(60f, 0f, -360f));
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.FerrumIX,
                transform,
                spawnAnchor,
                SampleDriveBossGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveMonsterDamageToHero,
                () => _isRewindingDeath ? 0f : (_heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private void ApplyDriveMonsterDamageToHero(float damage, string skillName)
        {
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(damage)), skillName);
        }

        private Transform FindDriveMonsterTransform(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId)) return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return null;
            for (int i = roster.childCount - 1; i >= 0; i--)
            {
                Transform child = roster.GetChild(i);
                if (child != null
                    && child.gameObject.activeInHierarchy
                    && TryExtractDriveMonsterId(child.name, out string candidate)
                    && string.Equals(candidate, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }

        private static bool TryExtractDriveMonsterId(string objectName, out string monsterId)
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
            return !string.IsNullOrEmpty(monsterId);
        }

        private DriveMonsterCombatTargetAdapter GetOrCreateDriveMonsterTarget(string monsterId, Vector3 worldPos)
        {
            if (!_driveMonsterTargets.TryGetValue(monsterId, out var adapter) || adapter == null)
            {
                adapter = new DriveMonsterCombatTargetAdapter(this, monsterId, DriveMonsterPackCatalog.FindById(monsterId));
                _driveMonsterTargets[monsterId] = adapter;
            }
            Transform root = FindDriveMonsterTransform(monsterId);
            adapter.RefreshTransformAndPos(root, worldPos);
            return adapter;
        }

        private void AppendAliveDriveMonsterTargets(List<IWorldCombatTarget> output)
        {
            if (_driveMonsterDirector == null || output == null) return;
            var defs = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.FerrumIX);
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def == null || !_driveMonsterDirector.IsMonsterAlive(def.MonsterId)) continue;
                var adapter = GetOrCreateDriveMonsterTarget(def.MonsterId, new Vector3(float.NaN, float.NaN, float.NaN));
                var tf = ((IWorldCombatTarget)adapter).Transform;
                if (tf != null) adapter.RefreshTransformAndPos(tf, tf.position);
                output.Add(adapter);
            }
        }

        private bool TryResolveClickedDriveMonster(Transform hitTransform, Vector3 hitPoint, out string monsterId, out Vector3 monsterPos)
        {
            monsterId = "";
            monsterPos = Vector3.zero;
            if (_driveMonsterDirector == null || hitTransform == null) return false;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return false;
            Transform cur = hitTransform;
            while (cur != null)
            {
                if (cur.parent == roster
                    && cur.gameObject.activeInHierarchy
                    && TryExtractDriveMonsterId(cur.name, out string candidate))
                {
                    if (_driveMonsterDirector.IsMonsterAlive(candidate))
                    {
                        monsterId = candidate;
                        monsterPos = cur.position;
                        return true;
                    }
                    return false;
                }
                if (cur == roster || cur == _driveMonsterDirector.transform) break;
                cur = cur.parent;
            }
            return false;
        }

        private bool HasAliveSelectedDriveMonster()
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(_selectedDriveMonsterId)) return false;
            if (_driveMonsterDirector.IsMonsterAlive(_selectedDriveMonsterId)) return true;
            _selectedDriveMonsterId = "";
            return false;
        }

        private DriveMonsterCombatTargetAdapter GetSelectedDriveMonsterTargetOrNull()
        {
            if (!HasAliveSelectedDriveMonster()) return null;
            var adapter = GetOrCreateDriveMonsterTarget(_selectedDriveMonsterId, new Vector3(float.NaN, float.NaN, float.NaN));
            return adapter != null && ((IWorldCombatTarget)adapter).Transform != null ? adapter : null;
        }

        private bool TryGetSelectedDriveMonsterTarget(float maxRange, out DriveMonsterCombatTargetAdapter adapter)
        {
            adapter = null;
            if (!HasAliveSelectedDriveMonster()) return false;
            var candidate = GetOrCreateDriveMonsterTarget(_selectedDriveMonsterId, new Vector3(float.NaN, float.NaN, float.NaN));
            if (((IWorldCombatTarget)candidate).Transform == null) return false;
            Vector3 monsterPos = ((IWorldCombatTarget)candidate).WorldPosition;
            if (_heroActor != null)
            {
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(_heroActor.position.y, monsterPos.y)) return false;
                float dx = monsterPos.x - _heroActor.position.x;
                float dz = monsterPos.z - _heroActor.position.z;
                float reach = maxRange + candidate.HitRadius;
                if (dx * dx + dz * dz > reach * reach) return false;
            }
            adapter = candidate;
            return true;
        }

        private bool TryGetNearestDriveMonsterTarget(Vector3 pos, float maxRange, out DriveMonsterCombatTargetAdapter adapter)
        {
            adapter = null;
            if (_driveMonsterDirector == null) return false;
            if (!_driveMonsterDirector.TryGetNearestAliveMonster(pos, maxRange + 3.0f, out string monsterId, out Vector3 worldPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, worldPos.y))
                return false;
            float dx = worldPos.x - pos.x;
            float dz = worldPos.z - pos.z;
            float reach = maxRange + hitRadius;
            if (dx * dx + dz * dz > reach * reach) return false;
            adapter = GetOrCreateDriveMonsterTarget(monsterId, worldPos);
            if (((IWorldCombatTarget)adapter).Transform == null) { adapter = null; return false; }
            return true;
        }

        private void TryTickDriveMonsterAutoAttack(UnifiedWorldCombatService svc, float dt, float basicAttackRange)
        {
            if (_heroActor == null || _driveMonsterDirector == null || svc == null) return;
            if (!HasAliveSelectedDriveMonster())
            {
                if (!TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var autoDm))
                    return;
                _selectedDriveMonsterId = autoDm.MonsterId;
            }
            var dmTarget = GetOrCreateDriveMonsterTarget(_selectedDriveMonsterId, new Vector3(float.NaN, float.NaN, float.NaN));
            var dmIface = (IWorldCombatTarget)dmTarget;
            if (dmIface.Transform == null || !svc.IsPlanetTargetValidForAutoAttack(dmIface, AutoAttackToggleRules.LeashMeters))
            {
                _selectedDriveMonsterId = "";
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                return;
            }
            Vector3 heroPos = _heroActor.position;
            Vector3 dmPos = dmIface.WorldPosition;
            Vector3 toM = dmPos - heroPos;
            toM.y = 0f;
            float bodyR = dmTarget.HitRadius;
            float dist = AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(dmPos.x, dmPos.z), bodyR);
            if (dist > basicAttackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(dmIface, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveMonsterId = "";
                else
                    svc.SetPlanetAutoMoveGoal(ResolveAutoChaseGoal(heroPos, dmPos, bodyR, dmIface.Transform), ref _moveTargetPos, ref _hasMoveTarget);
            }
            else
            {
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                if (toM.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toM.normalized, Vector3.up), 14f * dt);
                if (svc.BasicAttackCooldown <= 0f)
                    svc.ExecuteBasicAttack(dmIface);
            }
        }
    }
}
