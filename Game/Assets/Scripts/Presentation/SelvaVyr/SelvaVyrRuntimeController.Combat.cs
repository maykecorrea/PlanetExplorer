using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SelvaVyr
{
    public sealed partial class SelvaVyrRuntimeController : IWorldCombatHost
    {
        internal sealed class SelvaVyrEnemyRuntime : IWorldCombatTarget
        {
            public SelvaVyrRuntimeController Owner;
            public SelvaVyrEnemySpawnSpec Spec;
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
            public DamagePopupKind ActiveSkillDamageKind = DamagePopupKind.Poison;
            public GameObject TelegraphRingGo;
            public int BossPhase = 1;
            public bool BattleCryPhase1Played;
            public bool Alive = true;
            public bool IsEngaged;
            public float RespawnTimer = -1f;
            public float DeathHideTimer = -1f;
            public CapsuleCollider HitCollider;
            public bool AlchemicalShieldActive;
            public float AlchemicalShieldTimer;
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
                IsEngaged = false;
                BattleCryPhase1Played = false;
                AlchemicalShieldActive = false;
                AlchemicalShieldTimer = 0f;
                TelegraphTimer = 0f;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = Spec.IsFinalBoss ? 5.2f : 7.4f;
                Statuses.Clear();
                if (OverheadRoot != null && OverheadRoot.gameObject.activeSelf)
                    OverheadRoot.gameObject.SetActive(false);
                OverheadStyled?.ClearBinding();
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
        private readonly List<SelvaVyrEnemyRuntime> _enemies = new List<SelvaVyrEnemyRuntime>();
        private SelvaVyrEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private int _legacyDetourSide = 1;
        private Transform _overheadBarsParent;
        private readonly System.Random _combatRng = new System.Random(6069);
        private DriveBossRuntimeDirector _driveBossDirector;
        private readonly List<DriveBossCombatProxy> _driveBossProxies = new List<DriveBossCombatProxy>(5);
        private string _selectedDriveBossId = "";
        private int _driveBossDetourSide = 1;
        private DriveBossCleanupRelay _driveBossCleanupRelay;
        private bool _isDisposingDriveBoss;
        private DriveMonsterFieldDirector _driveMonsterDirector;
        private string _selectedDriveMonsterId = "";
        private float _lastDriveMonsterClickTime;
        private string _lastDriveMonsterClickId = "";
        private int _driveMonsterDetourSide = 1;
        private readonly Dictionary<string, DriveMonsterCombatTargetAdapter> _driveMonsterTargets =
            new Dictionary<string, DriveMonsterCombatTargetAdapter>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private Transform[] _enemyIgnoreScratch = new Transform[8];
        private float _activeEnemyLeashHomeX;
        private float _activeEnemyLeashHomeZ;
        private float _activeEnemyLeashMaxSq;
        private float _activeEnemyCurHomeDistSq;
        private Func<float, float, bool> _cachedEnemyWalkableCheck;
        private Func<float, float, float> _cachedEnemyFloorSampler;

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 6069));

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
            => SelvaVyrWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

        void IWorldCombatHost.ShowCombatToast(string message, float durationSeconds)
            => ShowToast(message, durationSeconds);

        void IWorldCombatHost.RefreshCombatHud()
        {
            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        public void ResetAliveBossesAndTelegraphs()
        {
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = "";
            _selectedDriveMonsterId = "";
            _enemyDetourSides.Clear();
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
                    e.BattleCryPhase1Played = false;
                    e.AlchemicalShieldActive = false;
                    e.AlchemicalShieldTimer = 0f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = e.Spec.IsFinalBoss ? 5.2f : 7.4f;
                    e.DeathHideTimer = -1f;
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
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearDriveBossProxyStatuses();
            foreach (var kv in _driveMonsterTargets)
                kv.Value?.ClearStatuses();
            _heroUnit?.Statuses?.Clear();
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
                _selectedPlanetaryEnemy = null;
                _selectedDriveMonsterId = "";
                target = selectedDriveBoss;
                return true;
            }
            if (_selectedEnemy == null && _heroActor != null
                && TryGetSelectedDriveMonsterTarget(maxRange, out var selectedDriveMonster))
            {
                _selectedDriveBossId = "";
                target = selectedDriveMonster;
                return true;
            }
            SelvaVyrEnemyRuntime chosen = null;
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
                && TryGetDriveBossTargetIfPreferred(_heroActor.position, maxRange, null, out var dbNear, out _))
            {
                _selectedDriveBossId = dbNear.BossId;
                _selectedDriveMonsterId = "";
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                target = dbNear;
                return true;
            }
            if (chosen == null && _heroActor != null
                && TryGetNearestDriveMonsterTarget(_heroActor.position, maxRange, out var dmNear))
            {
                _selectedDriveBossId = "";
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

        private void SpawnAllSelvaVyrEnemies()
        {
            var specs = SelvaVyrWorldData.GetEnemySpawns();
            var host = new GameObject("SelvaVyr_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new SelvaVyrAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            InitializeDriveMonsters();
            InitializeDriveBossDirector();
        }

        private void SpawnSingleEnemy(SelvaVyrEnemySpawnSpec spec, Transform parent, SelvaVyrAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsMiniBoss && _progress != null && _progress.SovereignMiniBossDefeated) return;
            if (spec.IsFinalBoss && _progress != null && _progress.AlchemistBossDefeated) return;

            float fy = SelvaVyrWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                var dummySpec = new SelvaVyrAssetSlotSpec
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
                var mat = loader.GetOrCreateOrganicMaterial(
                    "EnemyCarapace", new Color(0.24f, 0.54f, 0.34f), 0.35f, 0.55f, new Color(0.56f, 0.22f, 0.88f));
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

            var enemy = new SelvaVyrEnemyRuntime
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
                SkillCooldown = spec.IsFinalBoss ? 5.2f : 7.4f,
                HitCollider = cap,
                Animator = enemyAnim
            };
            _enemies.Add(enemy);
        }

        private bool _dilemmaHordeSpawned;

        private void SpawnDilemmaHordeReinforcementsIfNeeded()
        {
            if (_dilemmaHordeSpawned || _progress == null || _progress.AlchemistBossDefeated || _progress.Chapter06Completed) return;
            int extra = _progress.ExtraHordeCount;
            if (extra <= 0 || _world?.WorldRoot == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i]?.Spec != null && _enemies[i].Spec.IsHordeReinforcement) { _dilemmaHordeSpawned = true; return; }
            _dilemmaHordeSpawned = true;
            var host = _world.WorldRoot.transform.Find("SelvaVyr_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new SelvaVyrAssetSlotLoader();
            for (int i = 0; i < extra; i++)
            {
                float angle = (i / (float)extra) * Mathf.PI * 2f;
                bool isWyvern = (i % 2) == 1;
                float posX = SelvaVyrWorldData.AntechamberCenterX + Mathf.Cos(angle) * 24f;
                float posZ = SelvaVyrWorldData.AntechamberCenterZ + Mathf.Sin(angle) * 14f;
                var sp = new SelvaVyrEnemySpawnSpec
                {
                    SpawnId = $"vyr_horde_{i + 1:00}",
                    SpeciesId = isWyvern ? SelvaVyrIds.CrystalWyvernSpeciesId : SelvaVyrIds.VenomStalkerSpeciesId,
                    DisplayNamePt = isWyvern ? "Serpe-Cristal da Horda Tóxica" : "Predador de Esporos da Horda",
                    DisplayNameEn = isWyvern ? "Toxic Horde Crystal Wyvern" : "Horde Acid Spore Stalker",
                    Zone = SelvaVyrZoneId.Zone06d_SantuarioDragaAlquimica,
                    Level = MapDepthLevelRules.ComputeLinearDepthLevel(
                        posX, posZ,
                        SelvaVyrWorldData.DefaultSpawnX, SelvaVyrWorldData.DefaultSpawnZ,
                        45f, 825f, 64, 74),
                    IsHordeReinforcement = true,
                    PosX = posX,
                    PosZ = posZ,
                    PatrolRadius = 8f,
                    DropInModelPath = isWyvern
                        ? $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_crystal_wyvern"
                        : $"{SelvaVyrIds.DropInModelsRoot}/Monsters/monster_vyr_venom_stalker",
                    FallbackModelPath = isWyvern
                        ? "Models/Monsters/monster_crystal_wyvern"
                        : "Models/Monsters/monster_venom_stalker",
                    VisualHeightMeters = isWyvern ? 2.55f : 2.05f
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
                    _selectedDriveMonsterId = "";
                    return;
                }
                if (TryHandleDriveBossClick(hit.transform))
                    return;
                if (TryResolveClickedDriveMonster(hit.transform, out string clickedDmId, out Vector3 clickedDmPos))
                {
                    _selectedEnemy = null;
                    _selectedPlanetaryEnemy = null;
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = clickedDmId;
                    GetOrCreateDriveMonsterTarget(clickedDmId, clickedDmPos);
                    EnsureCombatService().CancelJackpotChase();
                    bool isDoubleDm = string.Equals(_lastDriveMonsterClickId, clickedDmId, StringComparison.OrdinalIgnoreCase)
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

                float y = SelvaVyrWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
                if (ok)
                {
                    _moveTargetPos = new Vector3(hit.point.x, y, hit.point.z);
                    _hasMoveTarget = true;
                    EnsureCombatService().CancelJackpotChase();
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
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, null);
            float reach = profile != null ? profile.ReachMeters : 3.5f;
            return Mathf.Clamp(reach, 3.5f, 7.5f);
        }

        private static float SurfaceDistanceToTarget(Vector3 fromPos, IWorldCombatTarget target)
        {
            if (target == null || target.Transform == null) return float.MaxValue;
            Vector3 tp = target.Transform.position;
            float bodyR = Mathf.Max(0.45f, target.VisualHeightMeters * 0.25f);
            return AutoCombatRules.SurfaceDistance(new Vector2(fromPos.x, fromPos.z), new Vector2(tp.x, tp.z), bodyR);
        }

        private SelvaVyrEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            SelvaVyrEnemyRuntime best = null;
            float bestDist = float.MaxValue;
            Vector2 fromXz = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var cand = _enemies[i];
                if (cand == null || !cand.Alive || cand.Root == null || !cand.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 ep = cand.Root.position;
                float bodyR = Mathf.Max(0.45f, cand.Spec.VisualHeightMeters * 0.25f);
                float surf = AutoCombatRules.SurfaceDistance(fromXz, new Vector2(ep.x, ep.z), bodyR);
                if (surf > maxDist)
                    continue;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y))
                    continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, cand.Root))
                    continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(cand, maxDist))
                    continue;
                if (surf < bestDist)
                {
                    bestDist = surf;
                    best = cand;
                }
            }
            return best;
        }

        private bool TryAcquireBestAutoAttackTarget(UnifiedWorldCombatService svc, float maxDist)
        {
            if (_heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;
            var legacyCand = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            IWorldCombatTarget planetCand = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    t => svc == null || svc.IsPlanetTargetValidForAutoAttack(t, maxDist))
                : null;

            if (legacyCand == null && planetCand == null)
                return false;

            float dLegacy = legacyCand != null ? SurfaceDistanceToTarget(heroPos, legacyCand) : float.MaxValue;
            float dPlanet = planetCand != null ? SurfaceDistanceToTarget(heroPos, planetCand) : float.MaxValue;
            if (legacyCand != null && dLegacy <= dPlanet)
            {
                _selectedEnemy = legacyCand;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
            }
            else
            {
                _selectedPlanetaryEnemy = planetCand;
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
            }
            return true;
        }

        private void TickCombatAndEnemies(float dt)
        {
            var svc = EnsureCombatService();
            svc.Tick(dt, allowHotbarInput: true);
            _heroStatusesTickedThisUpdate = dt > 0f && _heroUnit != null && _session?.PlayerSquad != null && _session.PlayerSquad.Contains(_heroUnit);
            float attackRange = ResolveHeroBasicAttackRange();

            var kb = Keyboard.current;
            // [Espaço] liga/desliga Auto-Attack e trava o inimigo válido mais próximo se não houver alvo!
            if (kb != null && kb.spaceKey.wasPressedThisFrame)
            {
                bool on = AutoAttackToggleState.Toggle();
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive)
                    && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive)
                    && !HasAliveSelectedDriveBoss()
                    && !HasAliveSelectedDriveMonster())
                {
                    if (!TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters) && _heroActor != null)
                    {
                        if (TryGetDriveBossTargetIfPreferred(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, null, out var nearDb, out _))
                            _selectedDriveBossId = nearDb.BossId;
                        else if (TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDm))
                            _selectedDriveMonsterId = nearDm.MonsterId;
                    }
                }
            }

            IWorldCombatTarget jackpotTarget = (IWorldCombatTarget)_selectedEnemy
                ?? _selectedPlanetaryEnemy
                ?? (IWorldCombatTarget)GetSelectedDriveBossTargetOrNull()
                ?? (IWorldCombatTarget)GetSelectedDriveMonsterTargetOrNull();
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, jackpotTarget, attackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                bool hasAliveDriveBoss = HasAliveSelectedDriveBoss();
                bool forwardedDriveBoss = hasAliveDriveBoss && TryForwardAutoAttackToDriveBoss(svc, dt, attackRange, null, ref _moveTargetPos, ref _hasMoveTarget);
                if (forwardedDriveBoss)
                {
                    _selectedDriveMonsterId = "";
                }
                else
                {
                    hasAliveDriveBoss = HasAliveSelectedDriveBoss();
                    bool hasAliveDriveMonster = !hasAliveDriveBoss && HasAliveSelectedDriveMonster();
                    if (!hasAliveDriveBoss && !hasAliveDriveMonster && TryTickPlanetaryAutoAttack(svc, dt, attackRange))
                    {
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                    }
                    else
                    {
                        if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                        {
                            _selectedEnemy = null;
                            svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                        }
                        bool acquiredThisFrame = false;
                        bool acquiredDriveBossThisFrame = false;
                        if (!hasAliveDriveBoss && !hasAliveDriveMonster && (_selectedEnemy == null || !_selectedEnemy.Alive))
                        {
                            acquiredThisFrame = TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters);
                            IWorldCombatTarget curBest = (IWorldCombatTarget)_selectedEnemy ?? _selectedPlanetaryEnemy;
                            if (_heroActor != null
                                && TryGetDriveBossTargetIfPreferred(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, curBest, out var autoDb, out _))
                            {
                                _selectedDriveBossId = autoDb.BossId;
                                _selectedDriveMonsterId = "";
                                _selectedEnemy = null;
                                _selectedPlanetaryEnemy = null;
                                acquiredDriveBossThisFrame = true;
                            }
                        }
                        if (acquiredDriveBossThisFrame)
                        {
                            TryForwardAutoAttackToDriveBoss(svc, dt, attackRange, null, ref _moveTargetPos, ref _hasMoveTarget);
                        }
                        else if (!hasAliveDriveMonster && _selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive)
                        {
                            _selectedDriveBossId = "";
                            _selectedDriveMonsterId = "";
                            if (acquiredThisFrame)
                                TryTickPlanetaryAutoAttack(svc, dt, attackRange);
                        }
                        else if (!hasAliveDriveMonster && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                        {
                            _selectedDriveBossId = "";
                            _selectedDriveMonsterId = "";
                            Vector3 heroPos = _heroActor.position;
                            Vector3 enemyPos = _selectedEnemy.Root.position;
                            float bodyR = Mathf.Max(0.45f, _selectedEnemy.Spec.VisualHeightMeters * 0.25f);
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
                                {
                                    Vector3 moveGoal = ResolveCombatChaseGoal(heroPos, enemyPos, _selectedEnemy.Root, ref _legacyDetourSide);
                                    svc.SetPlanetAutoMoveGoal(moveGoal, ref _moveTargetPos, ref _hasMoveTarget);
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
                        else
                        {
                            TryTickDriveMonsterAutoAttack(svc, dt, attackRange);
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

        private void TryCastHeroSkillSlot(int slotIndex)
        {
            _combatService = EnsureCombatService();
            _combatService.TryCastHeroSkillSlot(slotIndex);
        }

        private void PerformHeroBasicAttack(SelvaVyrEnemyRuntime target)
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
                    if (e != null)
                    {
                        e.IsEngaged = false;
                        if (e.Alive && e.Root != null && e.Animator != null)
                            e.Animator.SetMoving(false, 0f);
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
                    e.IsEngaged = false;
                    if (e.DeathHideTimer > 0f)
                    {
                        e.DeathHideTimer -= dt;
                        if (e.DeathHideTimer <= 0f)
                        {
                            e.DeathHideTimer = -1f;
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
                    if (e.Statuses[s].RemainingSeconds <= 0f)
                        e.Statuses.RemoveAt(s);
                }

                if (e.AlchemicalShieldActive)
                {
                    e.AlchemicalShieldTimer -= dt;
                    if (e.AlchemicalShieldTimer <= 0f) e.AlchemicalShieldActive = false;
                }

                Vector3 ePos = e.Root.position;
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
                    bool bossDefeated = _progress != null && (e.Spec.IsFinalBoss ? _progress.AlchemistBossDefeated : _progress.SovereignMiniBossDefeated);
                    if (BossBuffWarningModalOverlay.TryShowForBoss(
                        _session,
                        e.Spec.SpawnId,
                        fallbackDisplayName: IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt,
                        fallbackLevel: e.Spec.Level,
                        isFinalBoss: e.Spec.IsFinalBoss,
                        unitId: _heroUnit?.UnitId,
                        isBossDefeated: bossDefeated))
                    {
                        e.IsEngaged = false;
                        e.Animator?.SetCombatAlert(true);
                        e.Animator?.SetMoving(false, 0f);
                        return;
                    }
                }

                // 3 Fases do Boss Final: Alquimista Corrompido da Ordem (Lv. 78)!
                if (e.Spec.IsFinalBoss && distToHero <= 36f)
                {
                    float hpFrac = e.Hp / Mathf.Max(1f, e.MaxHp);
                    if (!e.BattleCryPhase1Played && hpFrac < 0.99f)
                    {
                        e.BattleCryPhase1Played = true;
                        ShowToast(SelvaVyrDialogueCatalog.GetAlchemistBattleCry(1, IsEnglish), 3.8f);
                    }
                    if (e.BossPhase == 1 && hpFrac <= 0.65f)
                    {
                        e.BossPhase = 2;
                        e.AlchemicalShieldActive = true;
                        e.AlchemicalShieldTimer = 10f;
                        e.Hp = Mathf.Min(e.MaxHp, e.Hp + e.MaxHp * 0.08f);
                        ShowToast(SelvaVyrDialogueCatalog.GetAlchemistBattleCry(2, IsEnglish), 4.4f);
                    }
                    else if (e.BossPhase == 2 && hpFrac <= 0.35f)
                    {
                        e.BossPhase = 3;
                        ShowToast(SelvaVyrDialogueCatalog.GetAlchemistBattleCry(3, IsEnglish), 4.4f);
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
                        float aoeRadius = e.TelegraphRadius > 0.5f ? e.TelegraphRadius : (e.Spec.IsFinalBoss ? 7.8f : 5.4f);
                        if (distToHero <= aoeRadius)
                        {
                            float mult = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 2.05f : 1.85f) : (e.Spec.IsMiniBoss ? 1.65f : 1.42f);
                            int skillDmg = Mathf.RoundToInt(e.Attack * mult);
                            ApplyDamageToHero(skillDmg, e.ActiveSkillName, e.ActiveSkillDamageKind);
                        }
                        e.ActiveSkillName = "";
                    }
                    continue;
                }

                if (distToHero <= aggroRadius)
                {
                    e.IsEngaged = true;
                    bool isRanged = e.Spec.IsFinalBoss
                                 || e.Spec.SpeciesId == SelvaVyrIds.CarnivoreBloomSpeciesId
                                 || e.Spec.SpeciesId == SelvaVyrIds.CrystalWyvernSpeciesId;
                    float desiredRange = e.Spec.IsFinalBoss ? 9.5f : (isRanged ? 10.5f : 3.2f);
                    float spd = e.Spec.IsFinalBoss ? 4.3f : (e.Spec.IsMiniBoss ? 3.9f : 4.9f);
                    float bodyRadius = GetEnemyBodyRadius(e);
                    float bodyHeight = Mathf.Max(bodyRadius * 2f + 0.1f, Mathf.Max(1.6f, e.Spec.VisualHeightMeters));
                    const float maxStepUp = 0.65f;
                    float maxLeash = aggroRadius + 16f;
                    float maxLeashSq = maxLeash * maxLeash;
                    Vector3 desiredDir = distToHero > 1e-4f ? (toHero / distToHero) : Vector3.forward;
                    Vector3 facingDir = desiredDir;
                    Transform[] ignoreArr = BuildEnemyIgnoreScratch(e.Root);

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    if (distToHero > desiredRange)
                    {
                        if (!_enemyDetourSides.TryGetValue(e.Root, out int preferredSide) || preferredSide == 0)
                            preferredSide = (i % 2 == 0) ? 1 : -1;

                        _activeEnemyLeashHomeX = e.HomePos.x;
                        _activeEnemyLeashHomeZ = e.HomePos.z;
                        _activeEnemyLeashMaxSq = maxLeashSq;
                        float hdx = ePos.x - _activeEnemyLeashHomeX;
                        float hdz = ePos.z - _activeEnemyLeashHomeZ;
                        _activeEnemyCurHomeDistSq = hdx * hdx + hdz * hdz;
                        if (_cachedEnemyWalkableCheck == null)
                            _cachedEnemyWalkableCheck = IsActiveEnemyStepWalkableXZ;
                        if (_cachedEnemyFloorSampler == null)
                            _cachedEnemyFloorSampler = SampleEnemyFloorY;

                        float stepDist = dt > 0f ? spd * dt : 0f;
                        if (stepDist > 1e-4f && CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                            ePos, desiredDir, stepDist, bodyRadius, bodyHeight, maxStepUp,
                            ref preferredSide, _cachedEnemyWalkableCheck, _cachedEnemyFloorSampler,
                            out Vector3 outFeet, out Vector3 outDirXZ, ignoreArr))
                        {
                            if (IsFiniteVec3(outFeet))
                            {
                                float mdx = outFeet.x - ePos.x;
                                float mdz = outFeet.z - ePos.z;
                                float movedDist = Mathf.Sqrt(mdx * mdx + mdz * mdz);
                                if (movedDist > 0.001f)
                                {
                                    e.Root.position = outFeet;
                                    moved = true;
                                    moveSpd = dt > 1e-4f ? Mathf.Min(spd, movedDist / dt) : spd;
                                    Vector3 flatDir = new Vector3(outDirXZ.x, 0f, outDirXZ.z);
                                    if (IsFiniteVec3(flatDir) && flatDir.sqrMagnitude > 0.001f)
                                        facingDir = flatDir.normalized;
                                }
                            }
                        }
                        _enemyDetourSides[e.Root] = preferredSide;
                    }
                    else
                    {
                        e.AttackCooldown -= dt;
                        e.SkillCooldown -= dt;

                        if (e.SkillCooldown <= 0f)
                        {
                            e.SkillCooldown = e.Spec.IsFinalBoss ? (e.BossPhase >= 3 ? 6.0f : 7.2f) : 9.0f;
                            StartEnemyTelegraphedSkill(e);
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.55f : 1.80f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null, e.Spec.IsFinalBoss ? DamagePopupKind.Fire : DamagePopupKind.Poison);
                        }
                    }

                    if (toHero.sqrMagnitude > 0.01f || moved)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(facingDir, Vector3.up), 8f * dt);

                    if (e.TelegraphTimer <= 0f)
                        TryApplyEnemySeparation(i, e, bodyRadius, bodyHeight, maxStepUp, maxLeashSq, spd, dt, ignoreArr);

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

        private static float GetEnemyBodyRadius(SelvaVyrEnemyRuntime e)
            => e != null && e.Spec != null
                ? (e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f))
                : 0.48f;

        private static bool IsFiniteVec3(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
               && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private bool IsActiveEnemyStepWalkableXZ(float x, float z)
        {
            SelvaVyrWorldData.SampleWalkableFloorY(x, z, out bool ok);
            if (!ok) return false;
            float dx = x - _activeEnemyLeashHomeX;
            float dz = z - _activeEnemyLeashHomeZ;
            float distSq = dx * dx + dz * dz;
            return distSq <= _activeEnemyLeashMaxSq || distSq < _activeEnemyCurHomeDistSq;
        }

        private static float SampleEnemyFloorY(float x, float z)
            => SelvaVyrWorldData.SampleWalkableFloorY(x, z, out _);

        private Transform[] BuildEnemyIgnoreScratch(Transform selfRoot)
        {
            int needed = 2 + _enemies.Count;
            if (_enemyIgnoreScratch.Length < needed)
                _enemyIgnoreScratch = new Transform[needed];
            int idx = 0;
            _enemyIgnoreScratch[idx++] = selfRoot;
            _enemyIgnoreScratch[idx++] = _heroActor;
            // Ignore sibling enemies' oversized click-selection CapsuleColliders so real Physics checks only block on world props/walls.
            for (int j = 0; j < _enemies.Count; j++)
            {
                var other = _enemies[j];
                if (other == null || !other.Alive || other.Root == null || other.Root == selfRoot) continue;
                _enemyIgnoreScratch[idx++] = other.Root;
            }
            for (int j = idx; j < _enemyIgnoreScratch.Length; j++)
                _enemyIgnoreScratch[j] = null;
            return _enemyIgnoreScratch;
        }

        private void TryApplyEnemySeparation(
            int selfIndex,
            SelvaVyrEnemyRuntime e,
            float bodyRadius,
            float bodyHeight,
            float maxStepUp,
            float maxLeashSq,
            float moveSpeed,
            float dt,
            Transform[] ignoreArr)
        {
            if (dt <= 0f || e == null || e.Root == null) return;
            Vector3 curPos = e.Root.position;
            float pushX = 0f;
            float pushZ = 0f;
            int pushCount = 0;

            for (int j = 0; j < _enemies.Count; j++)
            {
                var other = _enemies[j];
                if (other == null || other == e || !other.Alive || other.Root == null) continue;
                Vector3 oPos = other.Root.position;
                if (Mathf.Abs(curPos.y - oPos.y) > 2.5f) continue;

                float dx = curPos.x - oPos.x;
                float dz = curPos.z - oPos.z;
                float minDist = bodyRadius + GetEnemyBodyRadius(other) + 0.12f;
                float distSq = dx * dx + dz * dz;
                if (distSq >= minDist * minDist) continue;

                if (distSq < 1e-6f)
                {
                    float angle = selfIndex * 1.6180339f + j * 2.3999632f;
                    pushX += Mathf.Cos(angle) * minDist;
                    pushZ += Mathf.Sin(angle) * minDist;
                }
                else
                {
                    float d = Mathf.Sqrt(distSq);
                    float overlap = minDist - d;
                    pushX += (dx / d) * overlap;
                    pushZ += (dz / d) * overlap;
                }
                pushCount++;
            }

            if (pushCount == 0) return;
            float pushMag = Mathf.Sqrt(pushX * pushX + pushZ * pushZ);
            if (pushMag <= 0.005f) return;

            float maxSepStep = Mathf.Max(0.05f, moveSpeed * dt * 0.65f);
            float scale = pushMag > maxSepStep ? (maxSepStep / pushMag) : 1f;
            float candX = curPos.x + pushX * scale;
            float candZ = curPos.z + pushZ * scale;
            float candY = SelvaVyrWorldData.SampleWalkableFloorY(candX, candZ, out bool sepOk);
            float ldx = candX - e.HomePos.x;
            float ldz = candZ - e.HomePos.z;
            if (!sepOk || ldx * ldx + ldz * ldz > maxLeashSq || Mathf.Abs(candY - curPos.y) > maxStepUp + 0.35f)
                return;

            Vector3 sepPos = new Vector3(candX, candY, candZ);
            if (IsFiniteVec3(sepPos) && !CharacterCollisionSweep.IsBlockedAt(sepPos, candY, bodyRadius, bodyHeight, maxStepUp, ignoreArr))
                e.Root.position = sepPos;
        }

        private void StartEnemyTelegraphedSkill(SelvaVyrEnemyRuntime e)
        {
            Color ringColor = new Color(0.58f, 0.20f, 0.96f, 0.44f);
            e.ActiveSkillDamageKind = DamagePopupKind.Poison;

            if (e.Spec.IsFinalBoss)
            {
                if (e.BossPhase == 1)
                {
                    e.ActiveSkillName = "BOMBAS INCENDIÁRIAS QUÍMICAS";
                    e.ActiveSkillDamageKind = DamagePopupKind.Fire;
                    e.TelegraphDuration = 1.25f;
                    e.TelegraphRadius = 7.4f;
                    ringColor = new Color(1.00f, 0.42f, 0.10f, 0.46f);
                }
                else if (e.BossPhase == 2)
                {
                    e.ActiveSkillName = "NUVEM CORROSIVA DA ORDEM";
                    e.ActiveSkillDamageKind = DamagePopupKind.Poison;
                    e.TelegraphDuration = 1.20f;
                    e.TelegraphRadius = 7.8f;
                    ringColor = new Color(0.58f, 0.18f, 0.96f, 0.48f);
                }
                else
                {
                    e.ActiveSkillName = "COLHEITA DE ESPOROS DA DRAGA";
                    e.ActiveSkillDamageKind = DamagePopupKind.Poison;
                    e.TelegraphDuration = 1.15f;
                    e.TelegraphRadius = 8.4f;
                    ringColor = new Color(0.22f, 0.96f, 0.56f, 0.48f);
                }
            }
            else if (e.Spec.IsMiniBoss)
            {
                e.ActiveSkillName = "PULSO BIOLUMINESCENTE DE ESPOROS";
                e.TelegraphDuration = 1.15f;
                e.TelegraphRadius = 6.5f;
                ringColor = new Color(0.18f, 0.94f, 0.72f, 0.46f);
            }
            else if (e.Spec.SpeciesId == SelvaVyrIds.CarnivoreBloomSpeciesId)
            {
                e.ActiveSkillName = "CHUVA DE NÉCTAR ÁCIDO";
                e.TelegraphDuration = 0.95f;
                e.TelegraphRadius = 5.2f;
            }
            else if (e.Spec.SpeciesId == SelvaVyrIds.CrystalWyvernSpeciesId)
            {
                e.ActiveSkillName = "SOPRO DE CRISTAL VENENOSO";
                e.TelegraphDuration = 0.95f;
                e.TelegraphRadius = 5.6f;
                ringColor = new Color(0.18f, 0.92f, 0.80f, 0.44f);
            }
            else
            {
                e.ActiveSkillName = "BOTES DE ESPOROS ÁCIDOS";
                e.TelegraphDuration = 0.90f;
                e.TelegraphRadius = 4.8f;
            }

            e.TelegraphTimer = e.TelegraphDuration;
            e.Animator?.PlaySkill(e.BossPhase >= 2);
            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(e.Root.position, e.TelegraphRadius, ringColor);
        }

        private void DealDamageToEnemy(SelvaVyrEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.AlchemicalShieldActive ? rawDmg * 0.55f : rawDmg;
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

        private void OnEnemyDefeated(SelvaVyrEnemyRuntime e)
        {
            e.Alive = false;
            e.IsEngaged = false;
            EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
            e.TelegraphRingGo = null;
            HideEnemyOverheadBar(e);

            Vector3 deathPos = e.Root != null ? e.Root.position : _heroActor.position;
            if (e.HitCollider != null) e.HitCollider.enabled = false;
            if (e.Root != null) _enemyDetourSides.Remove(e.Root);
            e.Animator?.PlayDeath();
            if (e.Root != null) e.DeathHideTimer = DeathAnimHideDelaySeconds;

            // Recompensas unificadas (BossUniqueItemRules já mapeia vyr_corrupted_alchemist -> boss_manoplas_soberana_vyr!)
            e.RespawnTimer = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);

            if (e.Spec.IsMiniBoss)
            {
                _progress.SovereignMiniBossDefeated = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ SOBERANA BIOLUMINESCENTE DE VYR DERROTADA! Avance ao Norte para abrir a Barreira de Esporos!",
                    "✦ BIOLUMINESCENT SOVEREIGN OF VYR DEFEATED! Advance North to open the Alchemical Spore Barrier!"), 5.0f);
            }
            else if (e.Spec.IsFinalBoss)
            {
                _progress.AlchemistBossDefeated = true;
                EnsureBossUniqueItemGuaranteed(SelvaVyrIds.BossUniqueItemId, deathPos);
                if (_world?.LifeCrystalAltarRoot != null)
                    _world.LifeCrystalAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(Tr(
                    "✦ ALQUIMISTA CORROMPIDO DERROTADO! Recolha as Manoplas da Soberana e o Fragmento 6/7 — Cristal da Vida [F]!",
                    "✦ CORRUPTED ORDER ALCHEMIST DEFEATED! Collect the Sovereign Gauntlets & claim Fragment 6/7 — Crystal of Life [F]!"), 5.6f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
                if (AutoAttackToggleState.Enabled && _heroActor != null)
                {
                    var svc = EnsureCombatService();
                    if (!TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters))
                    {
                        if (TryGetDriveBossTargetIfPreferred(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, null, out var nextDb, out _))
                            _selectedDriveBossId = nextDb.BossId;
                        else if (TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nextDm))
                            _selectedDriveMonsterId = nextDm.MonsterId;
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
            if (AutoAttackToggleState.Enabled && _heroActor != null && !hasPlanetaryTarget && !HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster() && (_selectedEnemy == null || !_selectedEnemy.Alive))
            {
                var svc = EnsureCombatService();
                if (!TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.LeashMeters))
                {
                    if (TryGetDriveBossTargetIfPreferred(_heroActor.position, AutoAttackToggleRules.LeashMeters, null, out var retalDb, out _))
                        _selectedDriveBossId = retalDb.BossId;
                    else if (TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.LeashMeters, out var retalDm))
                        _selectedDriveMonsterId = retalDm.MonsterId;
                }
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerSelvaVyrDeathRewind();
        }

        private void TriggerSelvaVyrDeathRewind()
        {
            if (_isRewindingDeath) return;
            _isRewindingDeath = true;
            AutoAttackToggleState.Enabled = false;
            _selectedEnemy = null;
            _selectedPlanetaryEnemy = null;
            _selectedDriveBossId = "";
            _selectedDriveMonsterId = "";
            _driveBossDirector?.ResetActiveEncountersOnHeroDeath();
            _driveMonsterDirector?.ResetActiveOnHeroDeath();
            ClearDriveBossProxyStatuses();
            foreach (var kv in _driveMonsterTargets)
                kv.Value?.ClearStatuses();
            _heroUnit?.Statuses?.Clear();
            HideLegacyTargetAndOverheadUi();
            EnsureCombatService().HandleHeroDeathRewind();

            long xpLost = 0L;
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out _);
            string lore = xpLost > 0L
                ? Tr($"Derrotado na Selva Venenosa de Vyr — {xpLost:N0} XP não consolidado perdido. Retornando ao último Checkpoint...",
                     $"Defeated in the Poisonous Jungle of Vyr — {xpLost:N0} unconsolidated XP lost. Returning to last Checkpoint...")
                : Tr("Derrotado na Selva Venenosa de Vyr — Retornando ao último Checkpoint...",
                     "Defeated in the Poisonous Jungle of Vyr — Returning to last Checkpoint...");

            TimeLoopRewindOverlay.Play(lore, midRestore: () =>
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
                    for (int uIdx = 0; uIdx < _session.PlayerSquad.Count; uIdx++)
                    {
                        var u = _session.PlayerSquad[uIdx];
                        if (u == null) continue;
                        u.CurrentHp = u.MaxHp;
                        u.CurrentMp = u.MaxMp;
                        u.Statuses?.Clear();
                    }
                }
                ResolveLastActivatedCheckpointPosition(out float rx, out float rz);
                _floorY = SelvaVyrWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                if (_nyraFollowActor != null)
                {
                    float nx = rx - 1.8f;
                    float nz = rz - 1.5f;
                    float ny = SelvaVyrWorldData.SampleWalkableFloorY(nx, nz, out bool nOk);
                    _nyraFollowActor.position = new Vector3(nx, nOk ? ny : _floorY, nz);
                }
                _hasMoveTarget = false;
                _world?.HabitatDirector?.ForceEvaluateNow(snapFog: false);
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static void HideEnemyOverheadBar(SelvaVyrEnemyRuntime e)
        {
            if (e == null) return;
            if (e.OverheadRoot != null && e.OverheadRoot.gameObject.activeSelf)
                e.OverheadRoot.gameObject.SetActive(false);
            e.OverheadStyled?.ClearBinding();
        }

        private static bool IsEnemyInCombat(SelvaVyrEnemyRuntime e)
            => e != null
            && e.Alive
            && e.Hp > 0f
            && (e.IsEngaged || e.TelegraphTimer > 0.01f || e.AlchemicalShieldActive);

        private void HideLegacyTargetAndOverheadUi()
        {
            _targetHeader?.Hide();
            WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            if (_overheadBarsParent != null)
                _overheadBarsParent.gameObject.SetActive(false);
            for (int i = 0; i < _enemies.Count; i++)
            {
                HideEnemyOverheadBar(_enemies[i]);
            }
        }

        private void UpdateTargetHeaderAndOverheadBars()
        {
            bool heroUnavailableOrMenuOpen = _heroActor == null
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
                SelvaVyrEnemyRuntime shown = null;
                if (!planetaryOwnsHeader)
                {
                    if (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Hp > 0f
                        && _selectedEnemy.Root != null && _selectedEnemy.Root.gameObject.activeInHierarchy)
                    {
                        shown = _selectedEnemy;
                    }
                    else
                    {
                        shown = FindNearestEngagedOrDamagedEnemy(_heroActor.position, 14f);
                    }
                }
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
                        shown.Spec.SpeciesId,
                        name,
                        shown.Spec.Level,
                        Mathf.CeilToInt(shown.Hp),
                        Mathf.CeilToInt(shown.MaxHp),
                        dist,
                        shown.Spec.IsMiniBoss || shown.Spec.IsFinalBoss,
                        _heroUnit != null ? _heroUnit.Name : "Portador",
                        _heroUnit != null ? _heroUnit.Level : 65,
                        heroPct,
                        shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null,
                        showCast ? (Color?)new Color(0.28f, 0.96f, 0.64f) : null,
                        IsEnglish);
                }
            }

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

            if (planetaryOwnsHeader || _hudCanvas == null || MainCamera == null)
            {
                if (_overheadBarsParent != null)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                {
                    HideEnemyOverheadBar(_enemies[i]);
                }
                return;
            }
            if (_overheadBarsParent == null)
            {
                var g = new GameObject("SelvaVyr_OverheadEnemyBars", typeof(RectTransform));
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

            float canvasScale = _hudCanvas.scaleFactor > 0f ? _hudCanvas.scaleFactor : 1f;
            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<SelvaVyrEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Hp <= 0f || e.Root == null || !e.Root.gameObject.activeInHierarchy)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isTargeted = ReferenceEquals(e, _selectedEnemy);
                bool isSelectedOverlay = isTargeted && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                bool isInCombat = IsEnemyInCombat(e);
                bool isDamaged = e.Hp < e.MaxHp - 0.01f;
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = !isSelectedOverlay && EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    e.Alive && e.Hp > 0f,
                    e.Root.gameObject.activeInHierarchy,
                    heroUnavailableOrMenuOpen,
                    isInCombat,
                    isDamaged ? 1f : 0f,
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
                Vector3 wp = e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f);
                if (!IsFiniteVec3(wp))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                Vector3 sp = MainCamera.WorldToScreenPoint(wp);
                if (!EnemyCombatBarRules.IsScreenAnchorVisible(
                        sp.x, sp.y, sp.z, Screen.width, Screen.height,
                        marginPx: 0f,
                        minDepth: EnemyCombatBarRules.DefaultOverheadMinDepth,
                        maxDepth: EnemyCombatBarRules.DefaultOverheadMaxDepth))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                float halfWidth = e.OverheadStyled != null
                    ? e.OverheadStyled.MeasuredHalfWidth(true)
                    : (rank == EnemyBarRank.Boss ? 102f : Mathf.Clamp((dName != null ? dName.Length : 6) * 3.8f + 16f, 68f, 118f));
                barEnemies.Add(e);
                layoutList.Add(new EnemyOverheadLayoutItem
                {
                    AnchorScreenPos = new Vector2(sp.x, sp.y),
                    HalfWidth = halfWidth * canvasScale,
                    ExtentUp = 27f * canvasScale,
                    ExtentDown = 7f * canvasScale,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, isInCombat || isDamaged, dist),
                    ShowNameplate = true,
                    Visible = true
                });
            }

            if (layoutList.Count > 0)
            {
                Rect safeRect = EnemyOverheadBarStyleAndLayout.ComputeSafeViewportRect(Screen.width, Screen.height);
                bool hasObs = WorldOverheadVitalsAndTargetOverlay.TryGetActiveTargetScreenRect(out Rect obsRect);
                EnemyOverheadBarStyleAndLayout.ResolveLayout(layoutList, safeRect, hasObs, obsRect);
                var parentRt = _overheadBarsParent as RectTransform;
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
                    if (parentRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, item.ResolvedScreenPos, uiCam, out Vector2 localPt))
                        e.OverheadRoot.localPosition = new Vector3(localPt.x, localPt.y, 0f);
                    else
                        e.OverheadRoot.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                    var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                    string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                    bool inCombat = IsEnemyInCombat(e) || e.Hp < e.MaxHp - 0.01f;
                    e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, inCombat, false, item.ShowNameplate);
                }
            }
        }

        private void CreateEnemyOverheadBar(SelvaVyrEnemyRuntime e)
        {
            var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
            var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank);
            e.OverheadStyled = styled;
            e.OverheadRoot = styled.RootRt;
            e.OverheadFill = styled.BarFill;
            e.OverheadLabel = styled.NameLabel;
        }

        private static void AddEnemyStatus(SelvaVyrEnemyRuntime e, StatusEffectType status, float durationSec)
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

        private SelvaVyrEnemyRuntime FindEnemyByTransform(Transform hit)
        {
            if (hit == null) return null;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e.Root != null && (hit == e.Root || hit.IsChildOf(e.Root)))
                    return e;
            }
            return null;
        }

        private SelvaVyrEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            SelvaVyrEnemyRuntime best = null;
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

        private SelvaVyrEnemyRuntime FindNearestEngagedOrDamagedEnemy(Vector3 pos, float maxDist)
        {
            SelvaVyrEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Hp <= 0f || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                if (!IsEnemyInCombat(e) && e.Hp >= e.MaxHp - 0.01f) continue;
                if (!IsFiniteVec3(e.Root.position)) continue;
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

        private sealed class DriveMonsterCombatTargetAdapter : IWorldCombatTarget
        {
            private readonly SelvaVyrRuntimeController _owner;
            private readonly string _monsterId;
            private readonly DriveMonsterDef _def;
            private Transform _cachedTransform;
            private Vector3 _lastKnownPos;
            private float _lastKnownHitRadius;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            public string MonsterId => _monsterId;
            public float HitRadius => _lastKnownHitRadius > 0.1f
                ? _lastKnownHitRadius
                : Mathf.Clamp((_def != null && _def.ScaleMeters > 0.4f ? _def.ScaleMeters : 2.1f) * 0.44f, 0.65f, 3.0f);

            public DriveMonsterCombatTargetAdapter(SelvaVyrRuntimeController owner, string monsterId, DriveMonsterDef def)
            {
                _owner = owner;
                _monsterId = monsterId;
                _def = def;
            }

            public void RefreshTransformAndPos(Transform root, Vector3 worldPos, float hitRadius = 0f)
            {
                if (root != null) _cachedTransform = root;
                if (!float.IsNaN(worldPos.x) && !float.IsNaN(worldPos.y) && !float.IsNaN(worldPos.z))
                    _lastKnownPos = worldPos;
                if (hitRadius > 0.1f) _lastKnownHitRadius = hitRadius;
            }

            public void ClearStatuses() => _statuses.Clear();

            private Transform ResolveTransform()
            {
                if (_owner == null || _owner._driveMonsterDirector == null || !_owner._driveMonsterDirector.IsMonsterAlive(_monsterId))
                {
                    _cachedTransform = null;
                    return null;
                }
                if (_cachedTransform == null || !_cachedTransform.gameObject.activeInHierarchy)
                    _cachedTransform = _owner.FindDriveMonsterTransform(_monsterId);
                return _cachedTransform;
            }

            string IWorldCombatTarget.SpawnId => _monsterId;
            string IWorldCombatTarget.SpeciesId => _monsterId;
            string IWorldCombatTarget.DisplayName => _def != null ? _def.GetName(_owner != null && _owner.IsEnglish) : _monsterId;
            int IWorldCombatTarget.Level => _owner != null && _owner._driveMonsterDirector != null
                && _owner._driveMonsterDirector.TryGetMonsterLevel(_monsterId, out int dLv)
                ? dLv
                : (_def != null ? _def.Level : 70);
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
            float IWorldCombatTarget.VisualHeightMeters => _def != null && _def.ScaleMeters > 0.4f ? _def.ScaleMeters : 2.1f;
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
                if (_owner == null || _owner._driveMonsterDirector == null || !_owner._driveMonsterDirector.IsMonsterAlive(_monsterId))
                    return;

                int finalDmg = Mathf.Max(1, rawDamage);
                var tf = ResolveTransform();
                Vector3 basePos = tf != null ? tf.position : _lastKnownPos;
                float visualH = ((IWorldCombatTarget)this).VisualHeightMeters;
                RelativeArc? resolvedArc = attackArc;
                if (!resolvedArc.HasValue && tf != null && _owner._heroActor != null)
                    resolvedArc = TacticalTerrainRules.ComputeArc(_owner._heroActor.position.x, _owner._heroActor.position.z, tf.position.x, tf.position.z, tf.eulerAngles.y);

                _owner._driveMonsterDirector.RegisterExternalDamage(_monsterId, finalDmg);

                Vector3 popPos = basePos + Vector3.up * (visualH + 0.35f);
                var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, popKind, isCrit, attackArc: resolvedArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);

                if (!_owner._driveMonsterDirector.IsMonsterAlive(_monsterId))
                {
                    _statuses.Clear();
                    _cachedTransform = null;
                    if (string.Equals(_owner._selectedDriveMonsterId, _monsterId, StringComparison.OrdinalIgnoreCase))
                        _owner._selectedDriveMonsterId = "";
                }
            }

            void IWorldCombatTarget.ResetBossEncounterState() => _statuses.Clear();
        }

        private void InitializeDriveMonsters()
        {
            Vector3 spawnAnchor = SampleDriveMonsterGround(new Vector3(
                SelvaVyrWorldData.MangroveCenterX + 18f, 0f, SelvaVyrWorldData.MangroveCenterZ - 14f));
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.SelvaVyr,
                _world?.WorldRoot != null ? _world.WorldRoot.transform : transform,
                spawnAnchor,
                SampleDriveMonsterGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveMonsterDamageToHero,
                () => _isRewindingDeath ? 0f : (_heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private static Vector3 SampleDriveMonsterGround(Vector3 pos)
            => new Vector3(pos.x, SelvaVyrWorldData.SampleWalkableFloorY(pos.x, pos.z, out _), pos.z);

        private void ApplyDriveMonsterDamageToHero(float damage, string skillName)
        {
            if (_isRewindingDeath || _heroActor == null || _heroUnit == null) return;
            if (damage <= 0f || float.IsNaN(damage) || float.IsInfinity(damage)) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(damage)), skillName, DamagePopupKind.Poison);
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

        private Transform FindDriveMonsterTransform(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId)) return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null) return null;
            for (int i = 0; i < roster.childCount; i++)
            {
                Transform child = roster.GetChild(i);
                if (child == null || !child.gameObject.activeInHierarchy) continue;
                if (TryParseDriveMonsterIdFromObjectName(child.name, out string candidate)
                    && string.Equals(candidate, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }

        private DriveMonsterCombatTargetAdapter GetOrCreateDriveMonsterTarget(string monsterId, Vector3 worldPos, float hitRadius = 0f)
        {
            if (string.IsNullOrWhiteSpace(monsterId)) return null;
            if (!_driveMonsterTargets.TryGetValue(monsterId, out var adapter) || adapter == null)
            {
                adapter = new DriveMonsterCombatTargetAdapter(this, monsterId, DriveMonsterPackCatalog.FindById(monsterId));
                _driveMonsterTargets[monsterId] = adapter;
            }
            Transform root = FindDriveMonsterTransform(monsterId);
            Vector3 resolvedPos = root != null ? root.position : worldPos;
            adapter.RefreshTransformAndPos(root, resolvedPos, hitRadius);
            return adapter;
        }

        private void AppendAliveDriveMonsterTargets(List<IWorldCombatTarget> output)
        {
            if (_driveMonsterDirector == null || output == null) return;
            var defs = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.SelvaVyr);
            if (defs == null) return;
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def == null || !_driveMonsterDirector.IsMonsterAlive(def.MonsterId)) continue;
                var adapter = GetOrCreateDriveMonsterTarget(def.MonsterId, Vector3.zero);
                if (adapter == null) continue;
                var tf = ((IWorldCombatTarget)adapter).Transform;
                if (tf != null)
                {
                    adapter.RefreshTransformAndPos(tf, tf.position);
                    output.Add(adapter);
                }
            }
        }

        private bool TryResolveClickedDriveMonster(Transform hitTransform, out string monsterId, out Vector3 monsterPos)
        {
            monsterId = "";
            monsterPos = Vector3.zero;
            if (_driveMonsterDirector == null || hitTransform == null) return false;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null || !hitTransform.IsChildOf(roster)) return false;
            Transform cur = hitTransform;
            while (cur != null && cur != roster)
            {
                if (cur.parent == roster)
                {
                    if (TryParseDriveMonsterIdFromObjectName(cur.name, out string candidate)
                        && _driveMonsterDirector.IsMonsterAlive(candidate))
                    {
                        monsterId = candidate;
                        monsterPos = cur.position;
                        return true;
                    }
                    return false;
                }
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
            var adapter = GetOrCreateDriveMonsterTarget(_selectedDriveMonsterId, Vector3.zero);
            return adapter != null && ((IWorldCombatTarget)adapter).Transform != null ? adapter : null;
        }

        private bool TryGetSelectedDriveMonsterTarget(float maxRange, out DriveMonsterCombatTargetAdapter adapter)
        {
            adapter = null;
            if (!HasAliveSelectedDriveMonster()) return false;
            var candidate = GetOrCreateDriveMonsterTarget(_selectedDriveMonsterId, Vector3.zero);
            if (candidate == null || ((IWorldCombatTarget)candidate).Transform == null) return false;
            Vector3 dmPos = ((IWorldCombatTarget)candidate).WorldPosition;
            if (_heroActor != null && maxRange < float.MaxValue * 0.5f)
            {
                float dx = dmPos.x - _heroActor.position.x;
                float dz = dmPos.z - _heroActor.position.z;
                float reach = maxRange + candidate.HitRadius;
                if (dx * dx + dz * dz > reach * reach) return false;
            }
            adapter = candidate;
            return true;
        }

        private bool TryGetNearestDriveMonsterTarget(Vector3 pos, float maxRange, out DriveMonsterCombatTargetAdapter adapter)
        {
            adapter = null;
            if (_driveMonsterDirector == null || maxRange <= 0f) return false;
            if (!_driveMonsterDirector.TryGetNearestAliveMonster(pos, maxRange + 3.0f, out string monsterId, out Vector3 worldPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, worldPos.y))
                return false;
            float dx = worldPos.x - pos.x;
            float dz = worldPos.z - pos.z;
            float reach = maxRange + hitRadius;
            if (dx * dx + dz * dz > reach * reach) return false;
            adapter = GetOrCreateDriveMonsterTarget(monsterId, worldPos, hitRadius);
            return adapter != null && ((IWorldCombatTarget)adapter).Transform != null;
        }

        private void TryTickDriveMonsterAutoAttack(UnifiedWorldCombatService svc, float dt, float basicAttackRange)
        {
            if (_heroActor == null || _driveMonsterDirector == null) return;
            if (!HasAliveSelectedDriveMonster())
            {
                if (!TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var autoDm))
                    return;
                _selectedDriveMonsterId = autoDm.MonsterId;
            }
            var dmTarget = GetOrCreateDriveMonsterTarget(_selectedDriveMonsterId, Vector3.zero);
            if (dmTarget == null)
            {
                _selectedDriveMonsterId = "";
                return;
            }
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
                {
                    Vector3 moveGoal = ResolveCombatChaseGoal(heroPos, dmPos, dmIface.Transform, ref _driveMonsterDetourSide);
                    svc.SetPlanetAutoMoveGoal(moveGoal, ref _moveTargetPos, ref _hasMoveTarget);
                }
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

        private sealed class DriveBossCleanupRelay : MonoBehaviour
        {
            public SelvaVyrRuntimeController Owner;

            private void OnDestroy()
            {
                SelvaVyrRuntimeController owner = Owner;
                Owner = null;
                if (owner != null)
                    owner.DisposeDriveBossDirector();
            }
        }

        private sealed class DriveBossCombatProxy : IWorldCombatTarget
        {
            public DriveBossRuntimeDirector Director;
            public string BossId = "";
            public DriveBossDef Def;
            public DriveBossFaltandoDef FaltandoDef;
            public Vector3 Pos;
            public float HitRadius;
            public Transform BossRoot;
            public bool IsEnglish;
            public readonly List<ActiveStatusEffect> StatusList = new List<ActiveStatusEffect>();

            private bool IsAnyFinalBoss => Def != null
                ? Def.IsPhaseFinalBoss
                : (FaltandoDef != null && FaltandoDef.IsPhaseFinalBoss);

            private float ResolvedScaleMeters => Def != null
                ? Def.ScaleMeters
                : (FaltandoDef != null ? FaltandoDef.ScaleMeters : 3.2f);

            string IWorldCombatTarget.SpawnId => BossId;
            string IWorldCombatTarget.SpeciesId => BossId;
            string IWorldCombatTarget.DisplayName => Def != null
                ? Def.GetName(IsEnglish)
                : (FaltandoDef != null ? FaltandoDef.GetName(IsEnglish) : BossId);
            int IWorldCombatTarget.Level => Def != null
                ? Def.Level
                : (FaltandoDef != null ? FaltandoDef.Level : 1);
            bool IWorldCombatTarget.IsMiniBoss => !IsAnyFinalBoss;
            bool IWorldCombatTarget.IsFinalBoss => IsAnyFinalBoss;
            bool IWorldCombatTarget.IsBoss => true;
            MonsterCombatRank IWorldCombatTarget.Rank => IsAnyFinalBoss
                ? MonsterCombatRank.UniqueBoss
                : MonsterCombatRank.General;
            bool IWorldCombatTarget.Alive { get => Director != null && Director.IsBossAlive(BossId); set { } }
            float IWorldCombatTarget.Hp
            {
                get
                {
                    if (Director == null) return 0f;
                    if (Director.TryGetBossHp(BossId, out float hp, out _)) return hp;
                    return Director.IsBossAlive(BossId) ? 1f : 0f;
                }
                set { }
            }
            float IWorldCombatTarget.MaxHp => Def != null
                ? Def.MaxHp
                : (FaltandoDef != null ? FaltandoDef.MaxHp : 1f);
            float IWorldCombatTarget.Defense => Def != null
                ? Def.Defense
                : (FaltandoDef != null ? FaltandoDef.Defense : 0f);
            float IWorldCombatTarget.VisualHeightMeters => ResolvedScaleMeters;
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
                float height = ResolvedScaleMeters;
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

        private void ClearDriveBossProxyStatuses()
        {
            for (int i = 0; i < _driveBossProxies.Count; i++)
                _driveBossProxies[i]?.StatusList.Clear();
        }

        private static Dictionary<string, Vector3> BuildDriveBossCustomAnchorOverrides()
        {
            return new Dictionary<string, Vector3>(StringComparer.OrdinalIgnoreCase)
            {
                { "bf_38", SampleDriveMonsterGround(new Vector3(SelvaVyrWorldData.NurseryCenterX, 0f, SelvaVyrWorldData.NurseryCenterZ)) },
                { "bf_27", SampleDriveMonsterGround(new Vector3(SelvaVyrWorldData.ArenaCenterX, 0f, SelvaVyrWorldData.ArenaCenterZ)) },
                { "bf_32", SampleDriveMonsterGround(new Vector3(SelvaVyrWorldData.MangroveCenterX, 0f, SelvaVyrWorldData.MangroveCenterZ)) },
                { "bf_37", SampleDriveMonsterGround(new Vector3(SelvaVyrWorldData.MushroomCenterX, 0f, SelvaVyrWorldData.MushroomCenterZ)) },
                { "bf_24", SampleDriveMonsterGround(new Vector3(SelvaVyrWorldData.MangroveCenterX - 28f, 0f, SelvaVyrWorldData.MangroveCenterZ - 24f)) }
            };
        }

        private void InitializeDriveBossDirector()
        {
            DisposeDriveBossDirector();
            var customAnchors = BuildDriveBossCustomAnchorOverrides();
            Vector3 arenaAnchor = customAnchors["bf_27"];
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.SelvaVyr,
                _world?.WorldRoot != null ? _world.WorldRoot.transform : transform,
                arenaAnchor,
                SampleDriveMonsterGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : ((_heroUnit != null && _heroUnit.MaxHp > 0) ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f),
                customAnchors);

            if (_driveBossDirector != null)
            {
                if (_driveBossCleanupRelay == null)
                    _driveBossCleanupRelay = gameObject.GetComponent<DriveBossCleanupRelay>() ?? gameObject.AddComponent<DriveBossCleanupRelay>();
                _driveBossCleanupRelay.hideFlags = HideFlags.HideInInspector | HideFlags.DontSave;
                _driveBossCleanupRelay.Owner = this;
            }
        }

        private void DisposeDriveBossDirector()
        {
            if (_isDisposingDriveBoss) return;
            _isDisposingDriveBoss = true;
            try
            {
                _selectedDriveBossId = "";
                ClearDriveBossProxyStatuses();
                _driveBossProxies.Clear();

                if (_driveBossCleanupRelay != null)
                {
                    _driveBossCleanupRelay.Owner = null;
                    _driveBossCleanupRelay = null;
                }

                if (_driveBossDirector != null)
                {
                    GameObject directorGo = _driveBossDirector.gameObject;
                    _driveBossDirector = null;
                    if (directorGo != null)
                    {
                        if (Application.isPlaying)
                            Destroy(directorGo);
                        else
                            DestroyImmediate(directorGo);
                    }
                }
            }
            finally
            {
                _isDisposingDriveBoss = false;
            }
        }

        private void ApplyDriveBossDamageToHero(float rawDamage, string label)
        {
            if (rawDamage <= 0f || float.IsNaN(rawDamage) || float.IsInfinity(rawDamage)) return;
            if (_heroUnit == null || _heroActor == null || _isRewindingDeath) return;
            ApplyDamageToHero(Mathf.Max(1, Mathf.RoundToInt(rawDamage)), label, DamagePopupKind.IncomingEnemyDamage);
        }

        private static float ComputeDriveBossHitRadius(DriveBossDef def, DriveBossFaltandoDef faltandoDef)
        {
            float raw = def != null ? def.ScaleMeters : (faltandoDef != null ? faltandoDef.ScaleMeters : 3.2f);
            float scaleMeters = Mathf.Clamp(raw > 0.5f ? raw : 3.2f, 1.2f, 20f);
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
                    if (existing.FaltandoDef == null) existing.FaltandoDef = DriveBossFaltandoCatalog.FindById(bossId);
                    existing.Pos = bossRoot != null ? bossRoot.position : worldPos;
                    existing.HitRadius = hitRadius > 0f ? hitRadius : ComputeDriveBossHitRadius(existing.Def, existing.FaltandoDef);
                    existing.BossRoot = bossRoot;
                    existing.IsEnglish = IsEnglish;
                    return existing;
                }
            }
            var def = DriveBossPackCatalog.FindById(bossId);
            var faltandoDef = DriveBossFaltandoCatalog.FindById(bossId);
            var proxy = new DriveBossCombatProxy
            {
                Director = _driveBossDirector,
                BossId = bossId,
                Def = def,
                FaltandoDef = faltandoDef,
                Pos = bossRoot != null ? bossRoot.position : worldPos,
                HitRadius = hitRadius > 0f ? hitRadius : ComputeDriveBossHitRadius(def, faltandoDef),
                BossRoot = bossRoot,
                IsEnglish = IsEnglish
            };
            _driveBossProxies.Add(proxy);
            return proxy;
        }

        private void AppendAliveDriveBossTargets(List<IWorldCombatTarget> output)
        {
            if (_driveBossDirector == null || output == null) return;
            var packPool = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.SelvaVyr);
            if (packPool != null)
            {
                for (int i = 0; i < packPool.Count; i++)
                {
                    var def = packPool[i];
                    if (def == null || string.IsNullOrEmpty(def.BossId)) continue;
                    if (!_driveBossDirector.IsBossAlive(def.BossId)) continue;
                    Transform bossTf = FindDriveBossTransform(def.BossId);
                    if (bossTf == null) continue;
                    output.Add(GetOrCreateDriveBossProxy(def.BossId, bossTf.position, ComputeDriveBossHitRadius(def, null), bossTf));
                }
            }
            var faltandoPool = DriveBossFaltandoCatalog.GetForPhase(DriveBossPhaseId.SelvaVyr);
            if (faltandoPool != null)
            {
                for (int i = 0; i < faltandoPool.Count; i++)
                {
                    var fDef = faltandoPool[i];
                    if (fDef == null || string.IsNullOrEmpty(fDef.Id)) continue;
                    if (!_driveBossDirector.IsBossAlive(fDef.Id)) continue;
                    Transform bossTf = FindDriveBossTransform(fDef.Id);
                    if (bossTf == null) continue;
                    output.Add(GetOrCreateDriveBossProxy(fDef.Id, bossTf.position, ComputeDriveBossHitRadius(null, fDef), bossTf));
                }
            }
        }

        private bool HasAliveSelectedDriveBoss()
        {
            if (_driveBossDirector == null || string.IsNullOrEmpty(_selectedDriveBossId)) return false;
            if (_driveBossDirector.IsBossAlive(_selectedDriveBossId)) return true;
            _selectedDriveBossId = "";
            return false;
        }

        private DriveBossCombatProxy GetSelectedDriveBossTargetOrNull()
        {
            if (!HasAliveSelectedDriveBoss()) return null;
            Transform bossTf = FindDriveBossTransform(_selectedDriveBossId);
            if (bossTf == null)
            {
                _selectedDriveBossId = "";
                return null;
            }
            var def = DriveBossPackCatalog.FindById(_selectedDriveBossId);
            var fDef = DriveBossFaltandoCatalog.FindById(_selectedDriveBossId);
            return GetOrCreateDriveBossProxy(_selectedDriveBossId, bossTf.position, ComputeDriveBossHitRadius(def, fDef), bossTf);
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
            var fDef = DriveBossFaltandoCatalog.FindById(_selectedDriveBossId);
            float hitRadius = ComputeDriveBossHitRadius(def, fDef);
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
                float curSurfDist = SurfaceDistanceToTarget(heroPos, currentTarget);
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
                    var fDef = DriveBossFaltandoCatalog.FindById(_selectedDriveBossId);
                    float hitRadius = ComputeDriveBossHitRadius(def, fDef);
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
                        Vector3 moveGoal = ResolveCombatChaseGoal(_heroActor.position, selPos, bossTf, ref _driveBossDetourSide);
                        svc.SetPlanetAutoMoveGoal(moveGoal, ref moveTargetPos, ref hasMoveTarget);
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
    }
}
