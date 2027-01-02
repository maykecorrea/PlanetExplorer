using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.MiragemDeVidro;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.MiragemDeVidro
{
    public sealed partial class MiragemRuntimeController : IWorldCombatHost
    {
        internal sealed class MiragemEnemyRuntime : IWorldCombatTarget
        {
            public MiragemRuntimeController Owner;
            public MiragemEnemySpawnSpec Spec;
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
            public bool IsEngaged;
            public bool Alive = true;
            public float RespawnTimer = -1f;
            public float DeathHideTimer = -1f;
            public CapsuleCollider HitCollider;
            public bool MirrorWardActive;
            public float MirrorWardTimer;
            public bool BattleCryPlayed;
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
                BattleCryPlayed = false;
                MirrorWardActive = false;
                MirrorWardTimer = 0f;
                TelegraphTimer = 0f;
                DeathHideTimer = -1f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = Spec.IsFinalBoss ? 5.2f : 7.4f;
                Statuses.Clear();
                HideEnemyOverheadBar(this);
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
        private readonly List<MiragemEnemyRuntime> _enemies = new List<MiragemEnemyRuntime>();
        private MiragemEnemyRuntime _selectedEnemy;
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
        private const float EnemyMaxStepUpMeters = 0.75f;
        private readonly Dictionary<Transform, int> _enemyDetourSides = new Dictionary<Transform, int>();
        private Transform[] _enemySweepIgnoreBuffer = new Transform[16];
        private int _enemySweepIgnoreUsedCount;
        private Vector3 _enemyStepFromPos;
        private Vector3 _enemyStepHomePos;
        private float _enemyStepMaxLeashSq;
        private bool _enemyStepSealOpened;
        private Func<float, float, bool> _enemyWalkableFn;
        private Func<float, float, float> _enemySampleFloorFn;
        private readonly System.Random _combatRng = new System.Random(5017);

        private UnifiedWorldCombatService EnsureCombatService()
            => _combatService ?? (_combatService = new UnifiedWorldCombatService(this, 5017));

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
            => MiragemWorldData.SampleWalkableFloorY(worldPos.x, worldPos.z, out walkable);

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
            ClearHeroAndSquadStatuses();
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
                if (e.Alive && (e.Spec.IsMiniBoss || e.Spec.IsFinalBoss))
                {
                    e.Hp = e.MaxHp;
                    e.BossPhase = 1;
                    e.BattleCryPlayed = false;
                    e.MirrorWardActive = false;
                    e.MirrorWardTimer = 0f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = e.Spec.IsFinalBoss ? 5.2f : 7.4f;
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
                _selectedDriveBossId = "";
                target = selectedDriveMonster;
                return true;
            }
            MiragemEnemyRuntime chosen = null;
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

        private void SpawnAllMiragemEnemies()
        {
            var specs = MiragemWorldData.GetEnemySpawns();
            var host = new GameObject("MiragemDeVidro_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new MiragemAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);

            InitializeDriveBosses();
            InitializeDriveMonsters();
        }

        private void SpawnSingleEnemy(MiragemEnemySpawnSpec spec, Transform parent, MiragemAssetSlotLoader loader)
        {
            if (spec == null) return;
            if (spec.IsMiniBoss && _progress != null && _progress.SphinxMiniBossDefeated) return;
            if (spec.IsFinalBoss && _progress != null && _progress.ParasiteBossDefeated) return;

            float fy = MiragemWorldData.SampleWalkableFloorY(spec.PosX, spec.PosZ, out _);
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
                var dummySpec = new MiragemAssetSlotSpec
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
                var mat = loader.GetOrCreateMirageMaterial(
                    "EnemyPrismShell", new Color(0.56f, 0.24f, 0.88f), 0.72f, 0.82f, new Color(0.68f, 0.30f, 1.00f));
                var fallbackGo = WorldSculptedPrimitiveUtility.CreateLocalColumn(
                    spec.SpawnId + "_SculptFallback",
                    root.transform,
                    new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f),
                    new Vector3(spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f, spec.VisualHeightMeters * 0.5f),
                    mat,
                    addCollider: false);
                enemyAnim = UniversalMonsterIdleAndCombatAnimator.Attach(fallbackGo, null, spec.VisualHeightMeters);
            }

            // Colisor limpo para clique e seleção em combate
            var cap = root.AddComponent<CapsuleCollider>();
            cap.center = new Vector3(0f, spec.VisualHeightMeters * 0.5f, 0f);
            cap.radius = Mathf.Max(0.75f, spec.VisualHeightMeters * 0.36f);
            cap.height = Mathf.Max(1.6f, spec.VisualHeightMeters);

            // Escala unificada via ProgressionBalanceCurve + multiplicador de Dilema
            MonsterCombatRank rank = spec.IsFinalBoss ? MonsterCombatRank.UniqueBoss
                : (spec.IsMiniBoss ? MonsterCombatRank.General : MonsterCombatRank.Soldier);
            var curveSnap = ProgressionBalanceCurve.EvaluateEnemyStatsForLevel(spec.Level, rank);
            float baseHp = curveSnap.MaxHp * (spec.IsFinalBoss && _progress != null ? _progress.BossHpMultiplier : 1f);

            var enemy = new MiragemEnemyRuntime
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
            if (_dilemmaHordeSpawned || _progress == null || _progress.ParasiteBossDefeated || _progress.Chapter05Completed) return;
            int extra = _progress.ExtraHordeCount;
            if (extra <= 0 || _world?.WorldRoot == null) return;
            for (int i = 0; i < _enemies.Count; i++)
                if (_enemies[i]?.Spec != null && _enemies[i].Spec.IsHordeReinforcement) { _dilemmaHordeSpawned = true; return; }
            _dilemmaHordeSpawned = true;
            var host = _world.WorldRoot.transform.Find("MiragemDeVidro_Enemies_3D") ?? _world.WorldRoot.transform;
            var loader = new MiragemAssetSlotLoader();
            for (int i = 0; i < extra; i++)
            {
                float angle = (i / (float)extra) * Mathf.PI * 2f;
                bool isEye = i % 2 == 1;
                float posX = MiragemWorldData.AntechamberCenterX + Mathf.Cos(angle) * 20f;
                float posZ = MiragemWorldData.AntechamberCenterZ + Mathf.Sin(angle) * 14f;
                var sp = new MiragemEnemySpawnSpec
                {
                    SpawnId = $"miragem_horde_{i + 1:00}",
                    SpeciesId = isEye ? MiragemIds.AbyssalEyeSpeciesId : MiragemIds.VoidBeetleSpeciesId,
                    DisplayNamePt = isEye ? "Olho Ilusório da Horda" : "Escaravelho Psíquico da Horda",
                    DisplayNameEn = isEye ? "Horde Illusion Eye" : "Horde Psychic Beetle",
                    Zone = MiragemZoneId.Zone05d_LabirintoPsiquico,
                    Level = MapDepthLevelRules.ComputeLinearDepthLevel(posX, posZ, MiragemWorldData.DefaultSpawnX, MiragemWorldData.DefaultSpawnZ, 40f, 920f, 46, 64),
                    IsHordeReinforcement = true,
                    PosX = posX,
                    PosZ = posZ,
                    PatrolRadius = 8f,
                    DropInModelPath = isEye
                        ? $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_abyssal_eye"
                        : $"{MiragemIds.DropInModelsRoot}/Monsters/monster_miragem_void_beetle",
                    FallbackModelPath = isEye
                        ? "Models/Monsters/monster_abyssal_eye"
                        : "Models/Monsters/monster_void_beetle",
                    VisualHeightMeters = isEye ? 2.15f : 1.85f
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

                float y = MiragemWorldData.SampleWalkableFloorY(hit.point.x, hit.point.z, out bool ok);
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
                    if (!AutoAttackToggleState.Enabled && HasAliveSelectedDriveMonster()
                        && TryGetSelectedDriveMonsterTarget(float.MaxValue, out var keepDm)
                        && Vector3.Distance(_moveTargetPos, ((IWorldCombatTarget)keepDm).WorldPosition) > 36f)
                    {
                        _selectedDriveMonsterId = "";
                    }
                }
            }
        }

        private const float DefaultHeroBasicAttackRange = 3.4f;
        private const float MaxHeroBasicAttackRange = 7.5f;
        private int _legacyAutoDetourSide = 1;

        private float ResolveHeroBasicAttackRange()
        {
            string weaponPath = _heroRig != null && _heroRig.WeaponController != null
                ? _heroRig.WeaponController.ActiveRightModelPath
                : null;
            var profile = WeaponBasicAttackDynamics.ResolveForUnit(_heroUnit, weaponPath);
            float rawRange = profile != null && profile.IsRanged ? profile.ReachMeters : DefaultHeroBasicAttackRange;
            return Mathf.Clamp(rawRange, DefaultHeroBasicAttackRange, MaxHeroBasicAttackRange);
        }

        private MiragemEnemyRuntime FindBestAutoAttackLegacyEnemy(UnifiedWorldCombatService svc, Vector3 pos, float maxDist)
        {
            MiragemEnemyRuntime best = null;
            float bestSurf = float.MaxValue;
            Vector2 fromXz = new Vector2(pos.x, pos.z);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var cand = _enemies[i];
                if (cand == null || !cand.Alive || cand.Root == null || !cand.Root.gameObject.activeInHierarchy)
                    continue;
                Vector3 ep = cand.Root.position;
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, ep.y))
                    continue;
                float bodyR = Mathf.Max(0.45f, (cand.Spec != null ? cand.Spec.VisualHeightMeters : 2.0f) * 0.25f);
                float surf = AutoCombatRules.SurfaceDistance(fromXz, new Vector2(ep.x, ep.z), bodyR);
                if (surf > maxDist)
                    continue;
                if (svc != null && !svc.IsPlanetTargetValidForAutoAttack(cand, maxDist))
                    continue;
                if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(pos, ep, _heroActor, cand.Root))
                    continue;
                if (surf < bestSurf)
                {
                    bestSurf = surf;
                    best = cand;
                }
            }
            return best;
        }

        private bool TryAcquireBestAutoAttackTarget(UnifiedWorldCombatService svc, float maxDist, out bool pickedPlanetary)
        {
            pickedPlanetary = false;
            if (_heroActor == null) return false;
            Vector3 heroPos = _heroActor.position;

            var bestLegacy = FindBestAutoAttackLegacyEnemy(svc, heroPos, maxDist);
            IWorldCombatTarget bestPlanetary = _planetaryDirector != null
                ? _planetaryDirector.FindBestAutoAttackTarget(
                    heroPos,
                    maxDist,
                    _heroActor,
                    t => svc == null || svc.IsPlanetTargetValidForAutoAttack(t, maxDist))
                : null;

            float dLegacy = bestLegacy != null ? ComputeTargetSurfaceDistance(heroPos, bestLegacy) : float.MaxValue;
            float dPlanetary = bestPlanetary != null ? ComputeTargetSurfaceDistance(heroPos, bestPlanetary) : float.MaxValue;

            if (bestPlanetary != null && dPlanetary < dLegacy)
            {
                _selectedPlanetaryEnemy = bestPlanetary;
                _selectedEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
                pickedPlanetary = true;
                return true;
            }
            if (bestLegacy != null)
            {
                _selectedEnemy = bestLegacy;
                _selectedPlanetaryEnemy = null;
                _selectedDriveBossId = "";
                _selectedDriveMonsterId = "";
                return true;
            }
            return false;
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
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive)
                    && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive)
                    && !HasAliveSelectedDriveBoss()
                    && !HasAliveSelectedDriveMonster())
                {
                    if (!TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out _) && _heroActor != null)
                    {
                        if (TryGetNearestDriveBossTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDb))
                            _selectedDriveBossId = nearDb.BossId;
                        else if (TryGetNearestDriveMonsterTarget(_heroActor.position, AutoAttackToggleRules.AggroRadiusMeters, out var nearDm))
                            _selectedDriveMonsterId = nearDm.MonsterId;
                    }
                }
            }

            float attackRange = ResolveHeroBasicAttackRange();
            IWorldCombatTarget jackpotTarget =
                (_selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
                    ? (IWorldCombatTarget)_selectedEnemy
                    : (_selectedPlanetaryEnemy != null && _selectedPlanetaryEnemy.Alive && _selectedPlanetaryEnemy.Transform != null)
                        ? _selectedPlanetaryEnemy
                        : (IWorldCombatTarget)GetSelectedDriveBossTargetOrNull()
                          ?? GetSelectedDriveMonsterTargetOrNull();
            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, jackpotTarget, attackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                bool hasAliveDriveTarget = HasAliveSelectedDriveBoss() || HasAliveSelectedDriveMonster();
                if (!hasAliveDriveTarget && TryTickPlanetaryAutoAttack(svc, dt, attackRange))
                {
                    _selectedDriveBossId = "";
                    _selectedDriveMonsterId = "";
                }
                else
                {
                    if (hasAliveDriveTarget)
                        _selectedPlanetaryEnemy = null;
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (!HasAliveSelectedDriveBoss() && !HasAliveSelectedDriveMonster() && (_selectedEnemy == null || !_selectedEnemy.Alive))
                    {
                        if (TryAcquireBestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out bool pickedPlanetary) && pickedPlanetary)
                        {
                            TryTickPlanetaryAutoAttack(svc, dt, attackRange);
                        }
                    }
                    if (_selectedPlanetaryEnemy == null && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                    {
                        _selectedDriveBossId = "";
                        _selectedDriveMonsterId = "";
                        Vector3 heroPos = _heroActor.position;
                        Vector3 targetPos = _selectedEnemy.Root.position;
                        Vector3 toE = targetPos - heroPos;
                        toE.y = 0f;
                        float centerDist = toE.magnitude;
                        float bodyR = Mathf.Max(0.45f, (_selectedEnemy.Spec != null ? _selectedEnemy.Spec.VisualHeightMeters : 2.0f) * 0.25f);
                        float surfDist = AutoCombatRules.SurfaceDistance(
                            new Vector2(heroPos.x, heroPos.z),
                            new Vector2(targetPos.x, targetPos.z),
                            bodyR);
                        if (surfDist > attackRange)
                        {
                            if (svc.CheckPlanetAutoChaseStuck(_selectedEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                                _selectedEnemy = null;
                            else
                            {
                                Vector3 goal = ResolveAutoChaseGoal(heroPos, targetPos, centerDist, _selectedEnemy.Root, ref _legacyAutoDetourSide);
                                svc.SetPlanetAutoMoveGoal(goal, ref _moveTargetPos, ref _hasMoveTarget);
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
                        if (HasAliveSelectedDriveMonster() && !HasAliveSelectedDriveBoss())
                        {
                            TryTickDriveMonsterAutoAttack(svc, dt, attackRange);
                        }
                        else
                        {
                            TryTickDriveBossAutoAttack(svc, dt, attackRange);
                            if (!HasAliveSelectedDriveBoss())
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

        private void PerformHeroBasicAttack(MiragemEnemyRuntime target)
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
                    if (e == null) continue;
                    e.IsEngaged = false;
                    if (e.Alive && e.Root != null && e.Animator != null)
                        e.Animator.SetMoving(false, 0f);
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

                if (e.MirrorWardActive)
                {
                    e.MirrorWardTimer -= dt;
                    if (e.MirrorWardTimer <= 0f) e.MirrorWardActive = false;
                }

                Vector3 ePos = e.Root.position;
                Vector3 toHero = heroPos - ePos;
                toHero.y = 0f;
                float distToHero = toHero.magnitude;
                float aggroRadius = e.Spec.IsFinalBoss ? 34f : (e.Spec.IsMiniBoss ? 24f : 16f);

                if (BossBuffWarningRules.ShouldAutoTriggerForTarget(e.Spec.IsFinalBoss, e.Spec.IsMiniBoss, e.Spec.IsHordeReinforcement)
                    && distToHero <= aggroRadius + 8f
                    && !_isRewindingDeath
                    && !CutsceneVideoOverlayController.AnyPlaying
                    && !BossBuffWarningModalOverlay.IsAnyOpen)
                {
                    bool bossDefeated = _progress != null && (e.Spec.IsFinalBoss ? _progress.ParasiteBossDefeated : _progress.SphinxMiniBossDefeated);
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

                // Grito de entrada do Mini-Boss Esfinge de Vidro da Miragem
                if (e.Spec.IsMiniBoss && !e.BattleCryPlayed && distToHero <= 22f)
                {
                    e.BattleCryPlayed = true;
                    ShowToast(MiragemDialogueCatalog.GetSphinxBattleCry(IsEnglish), 4.0f);
                }

                // 3 Fases do Chefe Final: Parasita Psíquico da Noite Eterna!
                if (e.Spec.IsFinalBoss && distToHero <= 34f)
                {
                    float hpFrac = e.Hp / Mathf.Max(1f, e.MaxHp);
                    if (!e.BattleCryPlayed && hpFrac < 0.99f)
                    {
                        e.BattleCryPlayed = true;
                        ShowToast(MiragemDialogueCatalog.GetParasiteBattleCry(1, IsEnglish), 4.0f);
                    }
                    if (e.BossPhase == 1 && hpFrac <= 0.65f)
                    {
                        e.BossPhase = 2;
                        e.MirrorWardActive = true;
                        e.MirrorWardTimer = 10f;
                        e.Hp = Mathf.Min(e.MaxHp, e.Hp + e.MaxHp * 0.08f);
                        ShowToast(MiragemDialogueCatalog.GetParasiteBattleCry(2, IsEnglish), 4.4f);
                    }
                    else if (e.BossPhase == 2 && hpFrac <= 0.35f)
                    {
                        e.BossPhase = 3;
                        ShowToast(MiragemDialogueCatalog.GetParasiteBattleCry(3, IsEnglish), 4.4f);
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
                        float aoeRadius = e.Spec.IsFinalBoss ? 8.0f : 5.4f;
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
                    bool isRanged = e.Spec.SpeciesId == MiragemIds.AbyssalEyeSpeciesId || e.Spec.IsMiniBoss;
                    float desiredRange = isRanged ? 11.5f : (e.Spec.IsFinalBoss ? 4.2f : 3.2f);

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    Vector3 faceDir = toHero.sqrMagnitude > 0.01f ? toHero.normalized : Vector3.zero;
                    if (distToHero > desiredRange)
                    {
                        float spd = e.Spec.IsFinalBoss ? 4.4f : (e.Spec.IsMiniBoss ? 3.9f : 4.8f);
                        float stepDist = Mathf.Max(0f, spd * dt);
                        Vector3 desiredDirXZ = toHero.sqrMagnitude > 1e-6f ? (toHero / distToHero) : e.Root.forward;
                        desiredDirXZ.y = 0f;
                        if (stepDist > 1e-5f && desiredDirXZ.sqrMagnitude > 1e-6f)
                        {
                            desiredDirXZ.Normalize();
                            float bodyRadius = ResolveEnemyBodyRadius(e);
                            float bodyHeight = ResolveEnemyBodyHeight(e);
                            int preferredSide;
                            if (!_enemyDetourSides.TryGetValue(e.Root, out preferredSide) || preferredSide == 0)
                                preferredSide = (i & 1) == 0 ? 1 : -1;

                            float maxLeash = aggroRadius + 16f;
                            _enemyStepFromPos = ePos;
                            _enemyStepHomePos = e.HomePos;
                            _enemyStepMaxLeashSq = maxLeash * maxLeash;
                            _enemyStepSealOpened = _progress != null && _progress.LabyrinthSealOpened;
                            if (_enemyWalkableFn == null) _enemyWalkableFn = IsEnemyChaseWalkableXZ;
                            if (_enemySampleFloorFn == null) _enemySampleFloorFn = SampleEnemyFloorY;

                            Transform[] ignoreBuf = BuildEnemySweepIgnoreBuffer(e.Root);
                            if (CombatLineOfSightAndDetour.TryComputeObstacleAvoidanceStep(
                                    ePos,
                                    desiredDirXZ,
                                    stepDist,
                                    bodyRadius,
                                    bodyHeight,
                                    EnemyMaxStepUpMeters,
                                    ref preferredSide,
                                    _enemyWalkableFn,
                                    _enemySampleFloorFn,
                                    out Vector3 outFeet,
                                    out Vector3 outDirXZ,
                                    ignoreBuf))
                            {
                                if (IsFiniteVector3(outFeet))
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
                                    if (IsFiniteVector3(flatOutDir) && flatOutDir.sqrMagnitude > 0.001f)
                                        faceDir = flatOutDir.normalized;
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
                            e.SkillCooldown = e.Spec.IsFinalBoss ? 7.0f : 9.2f;
                            StartEnemyTelegraphedSkill(e);
                        }
                        else if (e.AttackCooldown <= 0f)
                        {
                            e.AttackCooldown = e.Spec.IsFinalBoss ? 1.60f : 1.85f;
                            e.Animator?.PlayAttack();
                            int dmg = Mathf.RoundToInt(e.Attack * (0.85f + (float)_combatRng.NextDouble() * 0.25f));
                            ApplyDamageToHero(dmg, null);
                        }
                    }

                    if (faceDir.sqrMagnitude > 0.001f)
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

            ApplyEnemyEnemySeparation(dt);
        }

        private static bool IsFiniteVector3(Vector3 v)
            => !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z)
                && !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);

        private static float ResolveEnemyBodyRadius(MiragemEnemyRuntime e)
        {
            if (e == null || e.Spec == null) return 0.48f;
            return e.Spec.IsFinalBoss ? 1.45f : (e.Spec.IsMiniBoss ? 0.95f : 0.48f);
        }

        private static float ResolveEnemyBodyHeight(MiragemEnemyRuntime e)
        {
            float r = ResolveEnemyBodyRadius(e);
            float specH = e != null && e.Spec != null ? e.Spec.VisualHeightMeters : CharacterCollisionSweep.DefaultHeight;
            return Mathf.Max(r * 2f + 0.05f, specH);
        }

        private static float ResolveEnemyMaxLeash(MiragemEnemyRuntime e)
        {
            if (e == null || e.Spec == null) return 32f;
            float aggroRadius = e.Spec.IsFinalBoss ? 34f : (e.Spec.IsMiniBoss ? 24f : 16f);
            return aggroRadius + 16f;
        }

        private static bool CanEnemyOccupyXZ(
            Vector3 fromPos,
            Vector3 homePos,
            float x,
            float z,
            float maxLeashSq,
            bool sealOpened,
            out float floorY)
        {
            floorY = MiragemWorldData.SampleWalkableFloorY(x, z, out bool ok);
            if (!ok || float.IsNaN(floorY) || float.IsInfinity(floorY))
                return false;
            if (MiragemWorldData.IsBlockedByBlindSpotSeal(sealOpened, fromPos.x, fromPos.z, x, z))
                return false;
            if (Mathf.Abs(floorY - fromPos.y) > 2.8f)
                return false;
            double dxH = (double)x - homePos.x;
            double dyH = (double)floorY - homePos.y;
            double dzH = (double)z - homePos.z;
            double nextHomeDistSq = dxH * dxH + dyH * dyH + dzH * dzH;
            if (nextHomeDistSq <= maxLeashSq)
                return true;

            double cdx = (double)fromPos.x - homePos.x;
            double cdy = (double)fromPos.y - homePos.y;
            double cdz = (double)fromPos.z - homePos.z;
            return nextHomeDistSq < cdx * cdx + cdy * cdy + cdz * cdz;
        }

        private bool IsEnemyChaseWalkableXZ(float x, float z)
            => CanEnemyOccupyXZ(_enemyStepFromPos, _enemyStepHomePos, x, z, _enemyStepMaxLeashSq, _enemyStepSealOpened, out _);

        private static float SampleEnemyFloorY(float x, float z)
            => MiragemWorldData.SampleWalkableFloorY(x, z, out _);

        private Transform[] BuildEnemySweepIgnoreBuffer(Transform selfRoot)
        {
            int needed = 2 + (_lucienFollowActor != null ? 1 : 0) + _enemies.Count;
            if (_enemySweepIgnoreBuffer == null || _enemySweepIgnoreBuffer.Length < needed)
            {
                int nextLen = _enemySweepIgnoreBuffer != null ? _enemySweepIgnoreBuffer.Length * 2 : 16;
                if (nextLen < needed) nextLen = needed;
                _enemySweepIgnoreBuffer = new Transform[nextLen];
                _enemySweepIgnoreUsedCount = 0;
            }

            int idx = 0;
            if (selfRoot != null) _enemySweepIgnoreBuffer[idx++] = selfRoot;
            if (_heroActor != null) _enemySweepIgnoreBuffer[idx++] = _heroActor;
            if (_lucienFollowActor != null) _enemySweepIgnoreBuffer[idx++] = _lucienFollowActor;
            for (int j = 0; j < _enemies.Count; j++)
            {
                var other = _enemies[j];
                if (other == null || !other.Alive || other.Root == null || other.Root == selfRoot) continue;
                _enemySweepIgnoreBuffer[idx++] = other.Root;
            }

            for (int k = idx; k < _enemySweepIgnoreUsedCount && k < _enemySweepIgnoreBuffer.Length; k++)
                _enemySweepIgnoreBuffer[k] = null;
            _enemySweepIgnoreUsedCount = idx;
            return _enemySweepIgnoreBuffer;
        }

        private void ApplyEnemyEnemySeparation(float dt)
        {
            if (dt <= 0f || _enemies.Count < 2) return;
            bool sealOpened = _progress != null && _progress.LabyrinthSealOpened;
            float maxStep = Mathf.Max(0.04f, 3.5f * dt);

            for (int i = 0; i < _enemies.Count; i++)
            {
                var a = _enemies[i];
                if (a == null || !a.Alive || a.Root == null || !a.Root.gameObject.activeInHierarchy) continue;
                float rA = ResolveEnemyBodyRadius(a);
                int rankA = a.Spec != null && a.Spec.IsFinalBoss ? 2 : (a.Spec != null && a.Spec.IsMiniBoss ? 1 : 0);

                for (int j = i + 1; j < _enemies.Count; j++)
                {
                    var b = _enemies[j];
                    if (b == null || !b.Alive || b.Root == null || !b.Root.gameObject.activeInHierarchy) continue;

                    Vector3 posA = a.Root.position;
                    Vector3 posB = b.Root.position;
                    if (Mathf.Abs(posA.y - posB.y) > 2.2f) continue;

                    float rB = ResolveEnemyBodyRadius(b);
                    float minDist = rA + rB;
                    float dx = posB.x - posA.x;
                    float dz = posB.z - posA.z;
                    float distSq = dx * dx + dz * dz;
                    if (distSq >= minDist * minDist) continue;

                    float nx;
                    float nz;
                    float dist;
                    if (distSq > 1e-6f)
                    {
                        dist = Mathf.Sqrt(distSq);
                        nx = dx / dist;
                        nz = dz / dist;
                    }
                    else
                    {
                        dist = 0f;
                        float ang = (i * 2.39996f) + (j * 0.785398f);
                        nx = Mathf.Cos(ang);
                        nz = Mathf.Sin(ang);
                    }

                    float overlap = Mathf.Min(minDist - dist, maxStep);
                    if (overlap <= 1e-4f) continue;

                    int rankB = b.Spec != null && b.Spec.IsFinalBoss ? 2 : (b.Spec != null && b.Spec.IsMiniBoss ? 1 : 0);
                    float weightA = rankA > rankB ? 0f : (rankA < rankB ? 1f : 0.5f);
                    float weightB = 1f - weightA;

                    float pushA = overlap * weightA;
                    float pushB = overlap * weightB;
                    bool movedA = false;
                    if (pushA > 1e-4f)
                        movedA = TryApplyEnemySeparationNudge(a, -nx * pushA, -nz * pushA, sealOpened);

                    float effectivePushB = (!movedA && pushA > 1e-4f && rankB <= rankA) ? overlap : pushB;
                    bool movedB = false;
                    if (effectivePushB > 1e-4f)
                        movedB = TryApplyEnemySeparationNudge(b, nx * effectivePushB, nz * effectivePushB, sealOpened);

                    if (!movedB && effectivePushB > 1e-4f && movedA && rankA <= rankB)
                        TryApplyEnemySeparationNudge(a, -nx * effectivePushB, -nz * effectivePushB, sealOpened);
                }
            }
        }

        private bool TryApplyEnemySeparationNudge(MiragemEnemyRuntime e, float deltaX, float deltaZ, bool sealOpened)
        {
            Vector3 pos = e.Root.position;
            float candX = pos.x + deltaX;
            float candZ = pos.z + deltaZ;
            float maxLeash = ResolveEnemyMaxLeash(e);
            if (!CanEnemyOccupyXZ(pos, e.HomePos, candX, candZ, maxLeash * maxLeash, sealOpened, out float candY))
                return false;

            float r = ResolveEnemyBodyRadius(e);
            float h = ResolveEnemyBodyHeight(e);
            Vector3 cand = new Vector3(candX, candY, candZ);
            Transform[] ignoreBuf = BuildEnemySweepIgnoreBuffer(e.Root);
            if (CharacterCollisionSweep.IsBlockedAt(cand, candY, r, h, EnemyMaxStepUpMeters, ignoreBuf))
                return false;

            e.Root.position = cand;
            return true;
        }

        private void StartEnemyTelegraphedSkill(MiragemEnemyRuntime e)
        {
            if (e.Spec.IsFinalBoss)
            {
                e.ActiveSkillName = e.BossPhase >= 3 ? "COLAPSO PROFÉTICO"
                    : (e.BossPhase == 2 ? "ESPELHOS DE TERROR" : "PULSO PSÍQUICO");
                e.TelegraphDuration = 1.25f;
            }
            else if (e.Spec.IsMiniBoss)
            {
                e.ActiveSkillName = "VEREDITO DOS ESPELHOS";
                e.TelegraphDuration = 1.15f;
            }
            else if (e.Spec.SpeciesId == MiragemIds.VoidBeetleSpeciesId)
            {
                e.ActiveSkillName = "FENDA GRAVITACIONAL";
                e.TelegraphDuration = 0.95f;
            }
            else if (e.Spec.SpeciesId == MiragemIds.PhotonScorpionSpeciesId)
            {
                e.ActiveSkillName = "FERRÃO DE FÓTON SOLAR";
                e.TelegraphDuration = 0.90f;
            }
            else
            {
                e.ActiveSkillName = "RAIO PETRIFICANTE ABISSAL";
                e.TelegraphDuration = 0.95f;
            }

            e.TelegraphTimer = e.TelegraphDuration;
            e.Animator?.PlaySkill(e.BossPhase >= 2);
            float radius = e.Spec.IsFinalBoss ? 8.0f : 5.4f;
            e.TelegraphRingGo = EnsureCombatService().SpawnTelegraphRing(
                e.Root.position, radius, new Color(0.74f, 0.26f, 1.00f, 0.44f));
        }

        private void DealDamageToEnemy(MiragemEnemyRuntime e, int rawDmg, bool isCrit, string skillTag, ElementType element = ElementType.Physical, RelativeArc? attackArc = null)
        {
            if (e == null || !e.Alive) return;
            float dmg = e.MirrorWardActive ? rawDmg * 0.55f : rawDmg;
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
            {
                e.IsEngaged = true;
                e.Animator?.PlayHit();
            }
        }

        private void OnEnemyDefeated(MiragemEnemyRuntime e)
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

            // Recompensas unificadas (BossUniqueItemRules já mapeia mirage_psychic_parasite -> boss_coroa_oraculo_miragem!)
            e.RespawnTimer = EnsureCombatService().AwardEnemyDefeatRewards(e, deathPos, _combatRng);

            if (e.Spec.IsMiniBoss)
            {
                _progress.SphinxMiniBossDefeated = true;
                PersistProgress();
                ShowToast(Tr(
                    "✦ ESFINGE DE VIDRO DA MIRAGEM DERROTADA! Atravesse o Selo do Ponto Cego a Nordeste até o Parasita Psíquico!",
                    "✦ MIRAGE GLASS SPHINX VANQUISHED! Cross the Blind-Spot Seal Northeast to confront the Psychic Parasite!"), 5.0f);
            }
            else if (e.Spec.IsFinalBoss)
            {
                _progress.ParasiteBossDefeated = true;
                EnsureBossUniqueItemGuaranteed(MiragemIds.BossUniqueItemId, deathPos);
                if (_world?.FutureCrystalAltarRoot != null)
                    _world.FutureCrystalAltarRoot.SetActive(true);
                PersistProgress();
                ShowToast(Tr(
                    "✦ PARASITA PSÍQUICO DERROTADO! Recolha o Fragmento 5/7 — Cristal do Futuro [F] no Altar do Oráculo a Nordeste!",
                    "✦ PSYCHIC PARASITE DEFEATED! Claim Fragment 5/7 — Future Crystal [F] at the Northeast Oracle Altar!"), 5.6f);
            }

            if (ReferenceEquals(_selectedEnemy, e))
            {
                _selectedEnemy = null;
                if (AutoAttackToggleState.Enabled
                    && _heroActor != null
                    && !HasAliveSelectedDriveBoss()
                    && !HasAliveSelectedDriveMonster())
                {
                    TryAcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.AggroRadiusMeters, out _);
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

            if (AutoAttackToggleState.Enabled
                && _heroActor != null
                && (_selectedEnemy == null || !_selectedEnemy.Alive)
                && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive)
                && !HasAliveSelectedDriveBoss()
                && !HasAliveSelectedDriveMonster())
            {
                TryAcquireBestAutoAttackTarget(EnsureCombatService(), AutoAttackToggleRules.LeashMeters, out _);
            }

            _unifiedCompactHud?.Refresh(_session);
            if (_heroUnit.CurrentHp <= 0)
                TriggerMiragemDeathRewind();
        }

        private void TriggerMiragemDeathRewind()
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

            long xpLost = 0L;
            _session?.ForfeitSessionUnconsolidatedXpOnDeath(out xpLost, out _);
            string lore = xpLost > 0L
                ? Tr($"Derrotado em Miragem de Vidro — {xpLost:N0} XP não consolidado perdido. Retornando ao último Checkpoint...",
                     $"Defeated in Glass Mirage — {xpLost:N0} unconsolidated XP lost. Returning to last Checkpoint...")
                : Tr("Derrotado em Miragem de Vidro — Retornando ao último Checkpoint...",
                     "Defeated in Glass Mirage — Returning to last Checkpoint...");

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
                _floorY = MiragemWorldData.SampleWalkableFloorY(rx, rz, out _);
                if (_heroActor != null)
                    _heroActor.position = new Vector3(rx, _floorY + (_heroRig != null ? _heroRig.FootOffsetY : 0f), rz);
                if (_lucienFollowActor != null)
                {
                    float lx = rx - 1.8f;
                    float lz = rz - 1.5f;
                    float ly = MiragemWorldData.SampleWalkableFloorY(lx, lz, out bool lOk);
                    _lucienFollowActor.position = new Vector3(lx, lOk ? ly : _floorY, lz);
                }
                _hasMoveTarget = false;
                _world?.HabitatDirector?.ForceEvaluateNow(snapFog: false);
                _unifiedCompactHud?.Refresh(_session);
            });
        }

        private static bool IsEnemyInCombatOrDamaged(MiragemEnemyRuntime e)
        {
            if (e == null) return false;
            bool isDamaged = e.MaxHp > 0f && e.Hp < e.MaxHp - 0.01f;
            return e.IsEngaged || isDamaged || e.TelegraphTimer > 0.01f;
        }

        private static void HideEnemyOverheadBar(MiragemEnemyRuntime e)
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
            if (_overheadBarsParent != null)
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

            bool planetaryOwnsHeader = _planetaryDirector != null
                && _planetaryDirector.ShouldSuppressLegacyTargetHeader(_selectedPlanetaryEnemy, _heroActor.position);

            bool hasActiveSelectedEnemy = _selectedEnemy != null
                && _selectedEnemy.Alive
                && _selectedEnemy.Root != null
                && _selectedEnemy.Root.gameObject.activeInHierarchy;

            if (_targetHeader != null)
            {
                var shown = planetaryOwnsHeader
                    ? null
                    : (hasActiveSelectedEnemy ? _selectedEnemy : FindNearestEngagedOrDamagedEnemy(_heroActor.position, 14f));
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
                        shown.Spec.SpeciesId,
                        name,
                        shown.Spec.Level,
                        Mathf.CeilToInt(shown.Hp),
                        Mathf.CeilToInt(shown.MaxHp),
                        dist,
                        shown.Spec.IsMiniBoss || shown.Spec.IsFinalBoss,
                        _heroUnit != null ? _heroUnit.Name : "Portador",
                        _heroUnit != null ? _heroUnit.Level : 54,
                        heroPct,
                        shown.Statuses,
                        showCast ? shown.ActiveSkillName : null,
                        showCast ? shown.TelegraphTimer : 0f,
                        showCast ? shown.TelegraphDuration : 0f,
                        null,
                        showCast ? (Color?)new Color(0.72f, 0.30f, 1.00f) : null,
                        IsEnglish);
                }
            }

            if (!planetaryOwnsHeader && hasActiveSelectedEnemy)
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
                    HideEnemyOverheadBar(_enemies[i]);
                return;
            }

            float rawCanvasScale = _hudCanvas.scaleFactor;
            float canvasScale = (!float.IsNaN(rawCanvasScale) && !float.IsInfinity(rawCanvasScale) && rawCanvasScale > 0.01f)
                ? rawCanvasScale
                : 1f;

            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<MiragemEnemyRuntime>(_enemies.Count);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy)
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                bool isTargeted = ReferenceEquals(e, _selectedEnemy);
                bool isSelected = isTargeted && WorldOverheadVitalsAndTargetOverlay.IsDisplayingTarget(e.Root);
                bool isInCombat = IsEnemyInCombatOrDamaged(e);
                float dist = Vector3.Distance(_heroActor.position, e.Root.position);
                bool showBar = !isSelected && EnemyCombatBarRules.ShouldShowOverheadBarWithContext(
                    e.Alive,
                    e.Root.gameObject.activeInHierarchy,
                    ShouldHideCombatTargetOverlays,
                    isInCombat,
                    0f,
                    false,
                    isTargeted,
                    dist);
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
                    ShowNameplate = true,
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
                var g = new GameObject("MiragemDeVidro_OverheadEnemyBars", typeof(RectTransform));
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
            EnemyOverheadBarStyleAndLayout.ResolveLayout(layoutList, safeRect, hasObs, obsRect);

            var parentRt = _overheadBarsParent as RectTransform;
            Camera uiCam = _hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay
                ? null
                : (_hudCanvas.worldCamera != null ? _hudCanvas.worldCamera : MainCamera);

            for (int i = 0; i < barEnemies.Count; i++)
            {
                var e = barEnemies[i];
                var item = layoutList[i];
                if (!item.Visible
                    || float.IsNaN(item.ResolvedScreenPos.x) || float.IsInfinity(item.ResolvedScreenPos.x)
                    || float.IsNaN(item.ResolvedScreenPos.y) || float.IsInfinity(item.ResolvedScreenPos.y))
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                if (e.OverheadRoot == null) CreateEnemyOverheadBar(e);
                Vector2 screenPt = new Vector2(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y);
                if (parentRt != null && RectTransformUtility.ScreenPointToLocalPointInRectangle(parentRt, screenPt, uiCam, out Vector2 localPt))
                {
                    if (float.IsNaN(localPt.x) || float.IsInfinity(localPt.x) || float.IsNaN(localPt.y) || float.IsInfinity(localPt.y))
                    {
                        HideEnemyOverheadBar(e);
                        continue;
                    }
                    e.OverheadRoot.localPosition = new Vector3(localPt.x, localPt.y, 0f);
                }
                else if (_hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay)
                {
                    e.OverheadRoot.position = new Vector3(screenPt.x, screenPt.y, 0f);
                }
                else
                {
                    HideEnemyOverheadBar(e);
                    continue;
                }
                if (!e.OverheadRoot.gameObject.activeSelf)
                    e.OverheadRoot.gameObject.SetActive(true);
                var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, IsEnemyInCombatOrDamaged(e), false, item.ShowNameplate);
            }
        }

        private void CreateEnemyOverheadBar(MiragemEnemyRuntime e)
        {
            var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
            var styled = StyledEnemyOverheadBar.Build(_overheadBarsParent, _hudFont, "Bar_" + e.Spec.SpawnId, rank);
            e.OverheadStyled = styled;
            e.OverheadRoot = styled.RootRt;
            e.OverheadFill = styled.BarFill;
            e.OverheadLabel = styled.NameLabel;
        }

        private static void AddEnemyStatus(MiragemEnemyRuntime e, StatusEffectType status, float durationSec)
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

        private MiragemEnemyRuntime FindEnemyByTransform(Transform hit)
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

        private MiragemEnemyRuntime FindNearestAliveEnemy(Vector3 pos, float maxDist)
        {
            MiragemEnemyRuntime best = null;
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

        private MiragemEnemyRuntime FindNearestEngagedOrDamagedEnemy(Vector3 pos, float maxDist)
        {
            MiragemEnemyRuntime best = null;
            float bestD = maxDist;
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || !e.Alive || e.Root == null || !e.Root.gameObject.activeInHierarchy) continue;
                if (!IsEnemyInCombatOrDamaged(e)) continue;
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

        private sealed class DriveBossCombatTargetAdapter : IWorldCombatTarget
        {
            private readonly MiragemRuntimeController _owner;
            private readonly string _bossId;
            private readonly DriveBossDef _def;
            private Transform _cachedTransform;
            private Vector3 _lastKnownPos;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            public string BossId => _bossId;
            public float HitRadius => Mathf.Clamp((_def != null ? _def.ScaleMeters : 4.9f) * 0.42f, 0.9f, 4.0f);

            public DriveBossCombatTargetAdapter(MiragemRuntimeController owner, string bossId, DriveBossDef def)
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
            float IWorldCombatTarget.VisualHeightMeters => _def != null ? _def.ScaleMeters : 4.9f;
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
                Vector3 popPos = basePos + Vector3.up * ((_def != null ? _def.ScaleMeters : 4.9f) + 0.35f);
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
                MiragemWorldData.ArenaCenterX, 0f, MiragemWorldData.ArenaCenterZ + 36f));
            _driveBossDirector = DriveBossRuntimeDirector.EnsureForPhase(
                DriveBossPhaseId.MiragemDeVidro,
                transform,
                spawnAnchor,
                SampleDriveBossGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : (_heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private static Vector3 SampleDriveBossGround(Vector3 pos)
            => new Vector3(pos.x, MiragemWorldData.SampleWalkableFloorY(pos.x, pos.z, out _), pos.z);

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
            var defs = DriveBossPackCatalog.GetBossesForPhase(DriveBossPhaseId.MiragemDeVidro);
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

        private DriveBossCombatTargetAdapter GetSelectedDriveBossTargetOrNull()
        {
            if (!HasAliveSelectedDriveBoss()) return null;
            var adapter = GetOrCreateDriveBossTarget(_selectedDriveBossId, Vector3.zero);
            return adapter != null && ((IWorldCombatTarget)adapter).Transform != null ? adapter : null;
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
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, worldPos.y))
                return false;
            float dx = worldPos.x - pos.x;
            float dz = worldPos.z - pos.z;
            float reach = maxRange + hitRadius;
            if (dx * dx + dz * dz > reach * reach) return false;
            adapter = GetOrCreateDriveBossTarget(bossId, worldPos);
            return adapter != null && ((IWorldCombatTarget)adapter).Transform != null;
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
            float centerDist = toB.magnitude;
            float bodyR = dbTarget.HitRadius;
            float surfDist = AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(dbPos.x, dbPos.z), bodyR);
            if (surfDist > basicAttackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(dbIface, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveBossId = "";
                else
                {
                    Vector3 goal = ResolveAutoChaseGoal(heroPos, dbPos, centerDist, dbIface.Transform, ref _legacyAutoDetourSide);
                    svc.SetPlanetAutoMoveGoal(goal, ref _moveTargetPos, ref _hasMoveTarget);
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

        private sealed class DriveMonsterCombatTargetAdapter : IWorldCombatTarget
        {
            private readonly MiragemRuntimeController _owner;
            private readonly string _monsterId;
            private readonly DriveMonsterDef _def;
            private Transform _cachedTransform;
            private Vector3 _lastKnownPos;
            private readonly List<ActiveStatusEffect> _statuses = new List<ActiveStatusEffect>();

            public string MonsterId => _monsterId;
            private float VisualHeight => _def != null && _def.ScaleMeters > 0.4f ? _def.ScaleMeters : 2.1f;
            public float HitRadius => Mathf.Clamp(VisualHeight * 0.44f, 0.65f, 3.0f);

            public DriveMonsterCombatTargetAdapter(MiragemRuntimeController owner, string monsterId, DriveMonsterDef def)
            {
                _owner = owner;
                _monsterId = monsterId;
                _def = def;
            }

            public void RefreshTransformAndPos(Transform root, Vector3 worldPos)
            {
                _cachedTransform = (root != null && root.gameObject.activeInHierarchy) ? root : null;
                if (_cachedTransform != null && worldPos == Vector3.zero)
                    _lastKnownPos = _cachedTransform.position;
                else if (worldPos != Vector3.zero && !float.IsNaN(worldPos.x) && !float.IsNaN(worldPos.y) && !float.IsNaN(worldPos.z))
                    _lastKnownPos = worldPos;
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
            int IWorldCombatTarget.Level => (_owner != null && _owner._driveMonsterDirector != null && _owner._driveMonsterDirector.TryGetMonsterLevel(_monsterId, out int dLv)) ? dLv : (_def != null ? _def.Level : 1);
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
            float IWorldCombatTarget.VisualHeightMeters => VisualHeight;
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
                var tf = ResolveTransform();
                Vector3 basePos = tf != null ? tf.position : _lastKnownPos;
                _lastKnownPos = basePos;
                int finalDmg = Mathf.Max(1, rawDamage);
                _owner._driveMonsterDirector.RegisterExternalDamage(_monsterId, finalDmg);
                if (!_owner._driveMonsterDirector.IsMonsterAlive(_monsterId))
                    _statuses.Clear();
                Vector3 popPos = basePos + Vector3.up * (VisualHeight + 0.35f);
                var popKind = FloatingDamageNumberSystem.ResolveKindFromHit(null, element);
                FloatingDamageNumberSystem.Spawn(popPos, finalDmg, popKind, isCrit, attackArc: attackArc);
                if (!string.IsNullOrEmpty(skillTag))
                    FloatingDamageNumberSystem.Spawn(popPos + Vector3.up * 0.95f, 0, DamagePopupKind.Status, false, false, skillTag);
            }

            void IWorldCombatTarget.ResetBossEncounterState() => _statuses.Clear();
        }

        private void InitializeDriveMonsters()
        {
            Vector3 spawnAnchor = SampleDriveBossGround(new Vector3(
                MiragemWorldData.ChessboardCenterX, 0f, MiragemWorldData.ChessboardCenterZ));
            _driveMonsterDirector = DriveMonsterFieldDirector.EnsureForPhase(
                DriveBossPhaseId.MiragemDeVidro,
                transform,
                spawnAnchor,
                SampleDriveBossGround,
                () => _heroActor != null ? _heroActor.position : new Vector3(float.NaN, float.NaN, float.NaN),
                ApplyDriveBossDamageToHero,
                () => _isRewindingDeath ? 0f : (_heroUnit != null && _heroUnit.MaxHp > 0 ? Mathf.Clamp01((float)_heroUnit.CurrentHp / _heroUnit.MaxHp) : 1f));
        }

        private static bool TryExtractDriveMonsterIdFromName(string objectName, out string monsterId)
        {
            monsterId = "";
            const string Prefix = "DM_Slot";
            if (string.IsNullOrEmpty(objectName) || !objectName.StartsWith(Prefix, StringComparison.Ordinal))
                return false;
            int start = Prefix.Length;
            int sep = objectName.IndexOf('_', start);
            if (sep <= start || sep + 1 >= objectName.Length)
                return false;
            for (int i = start; i < sep; i++)
            {
                char c = objectName[i];
                if (c < '0' || c > '9')
                    return false;
            }
            monsterId = objectName.Substring(sep + 1);
            return monsterId.Length > 0;
        }

        private Transform FindDriveMonsterTransform(string monsterId)
        {
            if (_driveMonsterDirector == null || string.IsNullOrEmpty(monsterId))
                return null;
            Transform roster = _driveMonsterDirector.transform.Find("DriveMonsters_Roster");
            if (roster == null)
                return null;
            for (int i = roster.childCount - 1; i >= 0; i--)
            {
                Transform child = roster.GetChild(i);
                if (child != null
                    && child.gameObject.activeInHierarchy
                    && TryExtractDriveMonsterIdFromName(child.name, out string parsedId)
                    && string.Equals(parsedId, monsterId, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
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
            var defs = DriveMonsterPackCatalog.GetMonstersForPhase(DriveBossPhaseId.MiragemDeVidro);
            for (int i = 0; i < defs.Count; i++)
            {
                var def = defs[i];
                if (def == null || !_driveMonsterDirector.IsMonsterAlive(def.MonsterId)) continue;
                var adapter = GetOrCreateDriveMonsterTarget(def.MonsterId, Vector3.zero);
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
            if (roster == null || !hitTransform.IsChildOf(roster)) return false;
            Transform cur = hitTransform;
            while (cur != null && cur != roster)
            {
                if (cur.parent == roster
                    && cur.gameObject.activeInHierarchy
                    && TryExtractDriveMonsterIdFromName(cur.name, out string candidate))
                {
                    if (_driveMonsterDirector.IsMonsterAlive(candidate))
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
            Vector3 monsterPos = ((IWorldCombatTarget)candidate).WorldPosition;
            if (_heroActor != null && maxRange < float.MaxValue * 0.5f)
            {
                if (!AutoAttackToggleRules.HasVerticalDeltaOk(_heroActor.position.y, monsterPos.y))
                    return false;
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
            if (!_driveMonsterDirector.TryGetNearestAliveMonster(pos, maxRange + 4.0f, out string monsterId, out Vector3 worldPos, out float hitRadius))
                return false;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(pos.y, worldPos.y))
                return false;
            float dx = worldPos.x - pos.x;
            float dz = worldPos.z - pos.z;
            float reach = maxRange + hitRadius;
            if (dx * dx + dz * dz > reach * reach) return false;
            adapter = GetOrCreateDriveMonsterTarget(monsterId, worldPos);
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
            float centerDist = toM.magnitude;
            float bodyR = dmTarget.HitRadius;
            float surfDist = AutoCombatRules.SurfaceDistance(new Vector2(heroPos.x, heroPos.z), new Vector2(dmPos.x, dmPos.z), bodyR);
            if (surfDist > basicAttackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(dmIface, dt, ref _moveTargetPos, ref _hasMoveTarget))
                    _selectedDriveMonsterId = "";
                else
                {
                    Vector3 goal = ResolveAutoChaseGoal(heroPos, dmPos, centerDist, dmIface.Transform, ref _legacyAutoDetourSide);
                    svc.SetPlanetAutoMoveGoal(goal, ref _moveTargetPos, ref _hasMoveTarget);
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
    }
}
