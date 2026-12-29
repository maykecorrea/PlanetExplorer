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
            public float RespawnTimer = -1f;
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
                SteelShieldActive = false;
                SteelShieldTimer = 0f;
                TelegraphTimer = 0f;
                ActiveSkillName = "";
                AttackCooldown = 1.4f;
                SkillCooldown = Spec.IsFinalBoss ? 5.5f : 7.5f;
                Statuses.Clear();
                if (TelegraphRingGo != null)
                {
                    Destroy(TelegraphRingGo);
                    TelegraphRingGo = null;
                }
                if (Root != null) Root.position = HomePos;
                Animator?.ResetAlive();
            }
        }

        private readonly List<FerrumEnemyRuntime> _enemies = new List<FerrumEnemyRuntime>();
        private FerrumEnemyRuntime _selectedEnemy;
        private UnifiedWorldCombatService _combatService;
        private float _lastEnemyClickTime;
        private string _lastEnemyClickId = "";
        private Transform _overheadBarsParent;
        private readonly System.Random _combatRng = new System.Random(3009);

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
                if (e.Alive && (e.Spec.IsMiniBoss || e.Spec.IsFinalBoss))
                {
                    e.Hp = e.MaxHp;
                    e.BossPhase = 1;
                    e.BattleCryPhase1Played = false;
                    e.SteelShieldActive = false;
                    e.SteelShieldTimer = 0f;
                    e.AttackCooldown = 1.4f;
                    e.SkillCooldown = e.Spec.IsFinalBoss ? 5.5f : 7.5f;
                    e.Statuses.Clear();
                    if (e.Root != null) e.Root.position = e.HomePos;
                    e.Animator?.ResetAlive();
                }
            }
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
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
                target = _selectedPlanetaryEnemy;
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
            if (chosen != null)
                _selectedPlanetaryEnemy = null;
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

        private void SpawnAllFerrumEnemies()
        {
            var specs = FerrumIXWorldData.GetEnemySpawns();
            var host = new GameObject("FerrumIX_Enemies_3D");
            if (_world?.WorldRoot != null) host.transform.SetParent(_world.WorldRoot.transform, false);

            var loader = new FerrumIXAssetSlotLoader();
            for (int i = 0; i < specs.Count; i++)
                SpawnSingleEnemy(specs[i], host.transform, loader);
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
                var sp = new FerrumIXEnemySpawnSpec
                {
                    SpawnId = $"ferrum_horde_{i + 1:00}",
                    SpeciesId = i % 2 == 0 ? FerrumIXIds.SlagHoundSpeciesId : FerrumIXIds.RailTrooperSpeciesId,
                    DisplayNamePt = i % 2 == 0 ? "Cão de Escória da Horda" : "Soldado Balístico da Horda",
                    DisplayNameEn = i % 2 == 0 ? "Horde Slag Hound" : "Horde Rail Trooper",
                    Zone = FerrumIXZoneId.Zone03d_NucleoDaRefinaria,
                    Level = 31 + (i % 2),
                    IsHordeReinforcement = true,
                    PosX = FerrumIXWorldData.AntechamberCenterX + Mathf.Cos(angle) * 18f,
                    PosZ = FerrumIXWorldData.AntechamberCenterZ + Mathf.Sin(angle) * 16f,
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
                    return;
                var clickedEnemy = FindEnemyByTransform(hit.transform);
                if (clickedEnemy != null && clickedEnemy.Alive)
                {
                    _selectedEnemy = clickedEnemy;
                    _selectedPlanetaryEnemy = null;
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
                if (on && (_selectedEnemy == null || !_selectedEnemy.Alive) && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive))
                {
                    AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nearLegacy, out var nearPlanetary);
                    if (nearPlanetary != null)
                    {
                        _selectedPlanetaryEnemy = nearPlanetary;
                        _selectedEnemy = null;
                    }
                    else if (nearLegacy != null)
                    {
                        _selectedEnemy = nearLegacy;
                        _selectedPlanetaryEnemy = null;
                    }
                }
            }

            if (svc.TickJackpotBasicAttack(AutoAttackToggleState.Enabled, (IWorldCombatTarget)_selectedEnemy ?? _selectedPlanetaryEnemy, basicAttackRange, ref _moveTargetPos, ref _hasMoveTarget))
            {
                TickAllEnemiesAi(dt);
                UpdateTargetHeaderAndOverheadBars();
                return;
            }

            if (svc.CanRunPlanetAutoAttack(dt, AutoAttackToggleState.Enabled, ref _moveTargetPos, ref _hasMoveTarget, out bool manualAutoPaused))
            {
                if (!TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange))
                {
                    if (_selectedEnemy != null && !svc.IsPlanetTargetValidForAutoAttack(_selectedEnemy, AutoAttackToggleRules.LeashMeters))
                    {
                        _selectedEnemy = null;
                        svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                    }
                    if (_selectedEnemy == null || !_selectedEnemy.Alive)
                    {
                        AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var cand, out var pCand);
                        if (pCand != null)
                        {
                            _selectedPlanetaryEnemy = pCand;
                            _selectedEnemy = null;
                            TryTickPlanetaryAutoAttack(svc, dt, basicAttackRange);
                        }
                        else if (cand != null)
                        {
                            _selectedEnemy = cand;
                            _selectedPlanetaryEnemy = null;
                        }
                    }
                    if (_selectedPlanetaryEnemy == null && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null && _heroActor != null)
                    {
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
                }
            }
            else if (manualAutoPaused)
            {
                _selectedEnemy = null;
                _selectedPlanetaryEnemy = null;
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

            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e == null || e.Root == null) continue;

                if (!e.Alive)
                {
                    if (e.RespawnTimer > 0f)
                    {
                        e.RespawnTimer -= dt;
                        if (e.RespawnTimer <= 0f)
                        {
                            e.Alive = true;
                            e.Hp = e.MaxHp;
                            e.Statuses.Clear();
                            e.Root.position = e.HomePos;
                            e.Root.gameObject.SetActive(true);
                            e.Animator?.ResetAlive();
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
                    if (toHero.sqrMagnitude > 0.01f)
                        e.Root.rotation = Quaternion.Slerp(e.Root.rotation, Quaternion.LookRotation(toHero.normalized, Vector3.up), 8f * dt);

                    bool isRanged = e.Spec.SpeciesId == FerrumIXIds.SmogDroneSpeciesId || e.Spec.SpeciesId == FerrumIXIds.RailTrooperSpeciesId;
                    float desiredRange = isRanged ? 11.5f : (e.Spec.IsFinalBoss ? 3.8f : 3.0f);

                    e.Animator?.SetCombatAlert(true);
                    bool moved = false;
                    float moveSpd = 0f;
                    if (distToHero > desiredRange)
                    {
                        float spd = e.Spec.IsFinalBoss ? 4.1f : (e.Spec.IsMiniBoss ? 3.8f : 4.7f);
                        Vector3 next = ePos + toHero.normalized * (spd * dt);
                        float ny = FerrumIXWorldData.SampleWalkableFloorY(next.x, next.z, out bool ok);
                        if (ok && Vector3.Distance(next, e.HomePos) <= aggroRadius + 16f)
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
                    e.Animator?.SetMoving(moved, moveSpd);
                }
                else
                {
                    e.Animator?.SetCombatAlert(false);
                    e.Animator?.SetMoving(false, 0f);
                }
            }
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
            EnsureCombatService().DestroyTelegraphRing(e.TelegraphRingGo);
            e.TelegraphRingGo = null;
            if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false);

            Vector3 deathPos = e.Root != null ? e.Root.position : _heroActor.position;
            e.Animator?.PlayDeath();
            if (e.Root != null) e.Root.gameObject.SetActive(false);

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
                if (AutoAttackToggleState.Enabled && _heroActor != null)
                {
                    var svc = EnsureCombatService();
                    AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.AggroRadiusMeters, out var nextLegacy, out var nextPlanetary);
                    if (nextPlanetary != null)
                    {
                        _selectedPlanetaryEnemy = nextPlanetary;
                        _selectedEnemy = null;
                    }
                    else if (nextLegacy != null)
                    {
                        _selectedEnemy = nextLegacy;
                        _selectedPlanetaryEnemy = null;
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
            FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 1.6f, mit, DamagePopupKind.IncomingEnemyDamage);
            if (!string.IsNullOrEmpty(label))
                FloatingDamageNumberSystem.Spawn(_heroActor.position + Vector3.up * 2.15f, 0, DamagePopupKind.Status, false, false, label);

            // Se o jogador estiver com Auto-Attack ativo e sem alvo valido, revida no inimigo mais proximo (legado ou planetario) sem dual-selection!
            if (AutoAttackToggleState.Enabled
                && _heroActor != null
                && (_selectedEnemy == null || !_selectedEnemy.Alive)
                && (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive))
            {
                var svc = EnsureCombatService();
                AcquireNearestAutoAttackTarget(svc, AutoAttackToggleRules.LeashMeters, out var nearLegacy, out var nearPlanetary);
                if (nearPlanetary != null)
                {
                    _selectedPlanetaryEnemy = nearPlanetary;
                    _selectedEnemy = null;
                }
                else if (nearLegacy != null)
                {
                    _selectedEnemy = nearLegacy;
                    _selectedPlanetaryEnemy = null;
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
            ClearHeroAndSquadStatuses();
            _planetaryDirector?.ResetTelegraphsOnHeroDeath();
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

        private void HideLegacyTargetAndOverheadUi()
        {
            _targetHeader?.Hide();
            WorldOverheadVitalsAndTargetOverlay.ClearActiveSelectedTarget();
            if (_overheadBarsParent != null)
                _overheadBarsParent.gameObject.SetActive(false);
            for (int i = 0; i < _enemies.Count; i++)
            {
                var e = _enemies[i];
                if (e?.OverheadRoot != null)
                    e.OverheadRoot.gameObject.SetActive(false);
            }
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

            // 1. Barra de Alvo / Chefe no topo central (CombatTargetHeaderHud)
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

            // Ícone AAA de Alvo Selecionado sobre o monstro focado (asas ciano ◀ [Nome] ▶ + HP + Nível + Retícula)
            if (!planetaryOwnsHeader && _selectedEnemy != null && _selectedEnemy.Alive && _selectedEnemy.Root != null)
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
            if (planetaryOwnsHeader)
            {
                if (_overheadBarsParent != null)
                    _overheadBarsParent.gameObject.SetActive(false);
                for (int i = 0; i < _enemies.Count; i++)
                {
                    if (_enemies[i]?.OverheadRoot != null)
                        _enemies[i].OverheadRoot.gameObject.SetActive(false);
                }
                return;
            }
            if (_hudCanvas == null || MainCamera == null) return;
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

            var layoutList = new List<EnemyOverheadLayoutItem>(_enemies.Count);
            var barEnemies = new List<FerrumEnemyRuntime>(_enemies.Count);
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
                Vector3 wp = e.Root.position + Vector3.up * (e.Spec.VisualHeightMeters + 0.55f);
                Vector3 sp = MainCamera.WorldToScreenPoint(wp);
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
                    ExtentUp = 27f,
                    ExtentDown = 7f,
                    Priority = EnemyOverheadBarStyleAndLayout.ComputePriority(false, rank, e.Hp < e.MaxHp, dist),
                    ShowNameplate = true,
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
                        if (e.OverheadRoot != null) e.OverheadRoot.gameObject.SetActive(false);
                        continue;
                    }
                    if (e.OverheadRoot == null) CreateEnemyOverheadBar(e);
                    e.OverheadRoot.gameObject.SetActive(true);
                    e.OverheadRoot.position = new Vector3(item.ResolvedScreenPos.x, item.ResolvedScreenPos.y, 0f);
                    var rank = e.Spec.IsFinalBoss ? EnemyBarRank.Boss : (e.Spec.IsMiniBoss ? EnemyBarRank.EliteOrGeneral : EnemyBarRank.Normal);
                    string dName = IsEnglish ? e.Spec.DisplayNameEn : e.Spec.DisplayNamePt;
                    e.OverheadStyled?.ApplyState(e, dName, e.Spec.Level, false, e.Hp / Mathf.Max(1f, e.MaxHp), Time.deltaTime, rank, e.Hp < e.MaxHp, false, item.ShowNameplate);
                }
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
                if (e.Root != null && (hit == e.Root || hit.IsChildOf(e.Root)))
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
                if (!e.Alive || e.Root == null) continue;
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
    }
}
