using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Core.SelvaVyr;
using PlanetDiscover.Presentation.Combat;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Presentation.SelvaVyr
{
    public sealed partial class SelvaVyrRuntimeController
    {
        private PlanetaryMonsterFieldDirector _planetaryDirector;
        private IWorldCombatTarget _selectedPlanetaryEnemy;
        private bool _heroStatusesTickedThisUpdate;
        private const float SelectedPlanetaryMaxKeepDistanceMeters = 14f;
        private int _planetaryDetourSide = 1;

        public PlanetaryMonsterFieldDirector PlanetaryMonsterDirector => _planetaryDirector;

        private void InitializePlanetaryMonsters()
        {
            if (_planetaryDirector != null) return;
            _planetaryDirector = gameObject.GetComponent<PlanetaryMonsterFieldDirector>()
                              ?? gameObject.AddComponent<PlanetaryMonsterFieldDirector>();

            var keepOuts = PlanetaryMonsterMovementRules.BuildSelvaVyrKeepOutZones();
            Vector3 heroStart = _heroActor != null
                ? _heroActor.position
                : new Vector3(SelvaVyrWorldData.DefaultSpawnX, _floorY, SelvaVyrWorldData.DefaultSpawnZ);

            _planetaryDirector.Initialize(
                PlanetaryMonsterMapId.SelvaVyr,
                _world != null && _world.WorldRoot != null ? _world.WorldRoot.transform : transform,
                this,
                (float x, float z, out bool walkable) => SelvaVyrWorldData.SampleWalkableFloorY(x, z, out walkable),
                (float curX, float curZ, float nextX, float nextZ) =>
                {
                    if (_progress == null) return false;
                    float curY = SelvaVyrWorldData.SampleWalkableFloorY(curX, curZ, out _);
                    float nextY = SelvaVyrWorldData.SampleWalkableFloorY(nextX, nextZ, out _);
                    return IsSelvaBarrierBlocked(new Vector3(curX, curY, curZ), nextX, nextZ)
                        || IsSelvaBarrierBlocked(new Vector3(nextX, nextY, nextZ), curX, curZ);
                },
                keepOuts,
                heroStart,
                HandlePlanetaryMonsterDamageHero,
                HandlePlanetaryMonsterDefeated);
        }

        private void TickPlanetaryMonsters(float dt, bool uiBlocked)
        {
            if (_planetaryDirector == null || _heroActor == null)
            {
                _heroStatusesTickedThisUpdate = false;
                return;
            }

            if (_selectedPlanetaryEnemy != null &&
                (!_selectedPlanetaryEnemy.Alive
                 || _selectedPlanetaryEnemy.Transform == null
                 || Vector3.Distance(_heroActor.position, _selectedPlanetaryEnemy.Transform.position) > SelectedPlanetaryMaxKeepDistanceMeters))
            {
                _selectedPlanetaryEnemy = null;
            }

            // Mantem _heroUnit.Statuses sincronizado com a cadencia de debuffs mesmo se chamado sem UnifiedWorldCombatService.Tick
            if (!uiBlocked && !_isRewindingDeath && !_heroStatusesTickedThisUpdate)
                TickHeroStatusesFallback(Mathf.Clamp(dt, 0f, 0.1f));
            _heroStatusesTickedThisUpdate = false;

            _planetaryDirector.Tick(
                dt,
                _heroActor.position,
                combatAllowed: !uiBlocked && !_isRewindingDeath,
                uiBlocked: uiBlocked,
                isPortuguese: !IsEnglish,
                activeSelectedTarget: _selectedPlanetaryEnemy,
                isAutoAttacking: AutoAttackToggleState.Enabled);
        }

        private void TickHeroStatusesFallback(float dt)
        {
            if (dt <= 0f || _heroUnit == null || _heroUnit.Statuses == null || _heroUnit.Statuses.Count == 0)
                return;

            for (int i = _heroUnit.Statuses.Count - 1; i >= 0; i--)
            {
                var st = _heroUnit.Statuses[i];
                if (st == null)
                {
                    _heroUnit.Statuses.RemoveAt(i);
                    continue;
                }
                st.RemainingSeconds -= dt;
                if (st.RemainingSeconds <= 0f)
                    _heroUnit.Statuses.RemoveAt(i);
            }
        }

        private void HidePlanetaryOverlay()
        {
            if (_planetaryDirector == null) return;
            Vector3 heroPos = _heroActor != null ? _heroActor.position : Vector3.zero;
            _planetaryDirector.Tick(
                0f,
                heroPos,
                combatAllowed: false,
                uiBlocked: true,
                isPortuguese: !IsEnglish,
                activeSelectedTarget: null,
                isAutoAttacking: false);
        }

        private bool TryHandlePlanetaryMonsterClick(Transform hit)
        {
            if (_planetaryDirector == null || hit == null) return false;
            var clicked = _planetaryDirector.FindByTransform(hit);
            if (clicked == null || !clicked.Alive) return false;

            _selectedPlanetaryEnemy = clicked;
            _selectedEnemy = null;
            EnsureCombatService().CancelJackpotChase();
            bool isDouble = string.Equals(_lastEnemyClickId, clicked.SpawnId, StringComparison.Ordinal)
                         && (Time.unscaledTime - _lastEnemyClickTime) <= 0.45f;
            _lastEnemyClickId = clicked.SpawnId;
            _lastEnemyClickTime = Time.unscaledTime;
            if (isDouble)
                AutoAttackToggleState.Enabled = true;
            return true;
        }

        private bool TryTickPlanetaryAutoAttack(UnifiedWorldCombatService svc, float dt, float attackRange)
        {
            if (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive || _selectedPlanetaryEnemy.Transform == null || _heroActor == null)
                return false;

            _selectedEnemy = null;

            if (!svc.IsPlanetTargetValidForAutoAttack(_selectedPlanetaryEnemy, AutoAttackToggleRules.LeashMeters))
            {
                _selectedPlanetaryEnemy = null;
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                return false;
            }

            Vector3 heroPos = _heroActor.position;
            Vector3 enemyPos = _selectedPlanetaryEnemy.Transform.position;
            float bodyR = Mathf.Max(0.45f, _selectedPlanetaryEnemy.VisualHeightMeters * 0.25f);
            float surfDist = AutoCombatRules.SurfaceDistance(
                new Vector2(heroPos.x, heroPos.z),
                new Vector2(enemyPos.x, enemyPos.z),
                bodyR);
            Vector3 toE = enemyPos - heroPos;
            toE.y = 0f;
            if (surfDist > attackRange)
            {
                if (svc.CheckPlanetAutoChaseStuck(_selectedPlanetaryEnemy, dt, ref _moveTargetPos, ref _hasMoveTarget))
                {
                    _selectedPlanetaryEnemy = null;
                    return false;
                }
                Vector3 moveGoal = ResolveCombatChaseGoal(heroPos, enemyPos, _selectedPlanetaryEnemy.Transform, ref _planetaryDetourSide);
                svc.SetPlanetAutoMoveGoal(moveGoal, ref _moveTargetPos, ref _hasMoveTarget);
            }
            else
            {
                svc.ClearPlanetAutoMoveIfOwned(ref _moveTargetPos, ref _hasMoveTarget);
                if (toE.sqrMagnitude > 0.01f)
                    _heroActor.rotation = Quaternion.Slerp(_heroActor.rotation, Quaternion.LookRotation(toE.normalized, Vector3.up), 14f * dt);
                if (svc.BasicAttackCooldown <= 0f)
                    svc.ExecuteBasicAttack(_selectedPlanetaryEnemy);
            }
            return true;
        }

        private Vector3 ResolveCombatChaseGoal(Vector3 heroPos, Vector3 targetPos, Transform targetTransform, ref int detourSide)
        {
            bool straightClear = CombatLineOfSightAndDetour.HasCombatLineOfSight(heroPos, targetPos, _heroActor, targetTransform)
                              && CombatLineOfSightAndDetour.HasClearBodyStep(heroPos, targetPos, _heroActor, bodyRadius: 0.35f, probeHeight: 0.85f)
                              && (_progress == null || !IsSelvaBarrierBlocked(heroPos, targetPos.x, targetPos.z));
            if (straightClear)
                return targetPos;

            Vector3 flat = targetPos - heroPos;
            flat.y = 0f;
            float lookahead = Mathf.Min(3.2f, Mathf.Max(1.6f, flat.magnitude));
            Vector3 dir = CombatLineOfSightAndDetour.ChooseDetourDirection(
                heroPos,
                targetPos,
                lookahead,
                ref detourSide,
                isPointBlocked: p =>
                {
                    SelvaVyrWorldData.SampleWalkableFloorY(p.x, p.z, out bool walkable);
                    return !walkable || (_progress != null && IsSelvaBarrierBlocked(heroPos, p.x, p.z));
                },
                ignoreRootA: _heroActor,
                ignoreRootB: targetTransform);
            if (dir.sqrMagnitude < 0.001f)
                return targetPos;

            Vector3 goal = heroPos + dir * lookahead;
            float gy = SelvaVyrWorldData.SampleWalkableFloorY(goal.x, goal.z, out bool ok);
            if (!ok || (_progress != null && IsSelvaBarrierBlocked(heroPos, goal.x, goal.z)))
                return targetPos;
            goal.y = gy;
            return goal;
        }

        private bool TryFireCompanionAtPlanetaryTarget(Transform companion, float maxRange, int baseDmg, string label)
        {
            if (_selectedPlanetaryEnemy == null || !_selectedPlanetaryEnemy.Alive || _selectedPlanetaryEnemy.Transform == null || companion == null)
                return false;

            Vector3 cPos = companion.position;
            Vector3 tPos = _selectedPlanetaryEnemy.Transform.position;
            if (!AutoAttackToggleRules.HasVerticalDeltaOk(cPos.y, tPos.y))
                return false;

            float dist = Vector3.Distance(cPos, tPos);
            if (dist > maxRange) return false;

            if (!CombatLineOfSightAndDetour.HasCombatLineOfSight(cPos, tPos, companion, _selectedPlanetaryEnemy.Transform))
                return false;

            Vector3 aim = tPos - cPos;
            aim.y = 0f;
            if (aim.sqrMagnitude > 0.01f)
                companion.rotation = Quaternion.LookRotation(aim.normalized, Vector3.up);

            _selectedPlanetaryEnemy.ApplyDamageFromService(baseDmg, isCrit: false, label, ElementType.Physical, null);
            return true;
        }

        private void HandlePlanetaryMonsterDamageHero(
            int rawDmg,
            string label,
            StatusEffectType status,
            float statusDurationSec,
            PlanetaryMonsterSkillDef skill)
        {
            if (_isRewindingDeath) return;

            if (_heroUnit != null && _heroUnit.Statuses != null
                && status != StatusEffectType.None
                && statusDurationSec > 0.05f
                && EnemyCombatBarRules.IsDebuffStatus(status))
            {
                bool updated = false;
                for (int i = 0; i < _heroUnit.Statuses.Count; i++)
                {
                    if (_heroUnit.Statuses[i].Type == status)
                    {
                        _heroUnit.Statuses[i].RemainingSeconds = Mathf.Max(_heroUnit.Statuses[i].RemainingSeconds, statusDurationSec);
                        updated = true;
                        break;
                    }
                }
                if (!updated)
                    _heroUnit.Statuses.Add(new ActiveStatusEffect { Type = status, RemainingSeconds = statusDurationSec });
            }

            ApplyDamageToHero(rawDmg, label);
        }

        private void HandlePlanetaryMonsterDefeated(IWorldCombatTarget target, PlanetaryMonsterSpeciesDef species, int level)
        {
            if (species == null) return;

            // Pisos e inclinacoes de recompensa de F6 (Lv 65-76) escalonados acima de Miragem (32/16/35 e +24/+12/+18)
            int xp = Mathf.Max(48, species.BaseXpReward + Mathf.Max(0, level - species.MinLevel) * 32);
            int jp = Mathf.Max(24, species.BaseJpReward + Mathf.Max(0, level - species.MinLevel) * 16);
            int sov = Mathf.Max(52, species.BaseSovereignsReward + Mathf.Max(0, level - species.MinLevel) * 24);

            List<RolledDropResult> drops = null;
            List<RolledDropResult> deliveredDrops = null;
            int overflowedTotal = 0;
            if (_session != null)
            {
                var squad = _session.PlayerSquad;
                if (squad != null)
                {
                    bool spilloverApplied = false;
                    for (int i = 0; i < squad.Count; i++)
                    {
                        var u = squad[i];
                        if (u == null || !u.IsAlive) continue;
                        bool grantSpillover = !spilloverApplied && (_heroUnit == null || ReferenceEquals(u, _heroUnit));
                        if (grantSpillover) spilloverApplied = true;
                        ExperienceSystem.AwardExperience(u, xp, jp, grantSpillover ? squad : null);
                    }
                }

                _session.AwardCombatKillWeaponMasteryXp(xp);
                if (_session.Inventory != null)
                    _session.Inventory.Gold += sov;

                float luckMult = KillDropRules.ResolveLuckMultiplier(_heroUnit, _heroUnit);
                drops = MonsterBestiaryCodex.RollMonsterDrops(
                    species.SpeciesId,
                    _combatRng,
                    luckMult,
                    level,
                    target != null ? target.Rank : MonsterCombatRank.Soldier);

                if (drops != null && _session.Inventory != null)
                {
                    deliveredDrops = new List<RolledDropResult>(drops.Count);
                    for (int i = 0; i < drops.Count; i++)
                    {
                        var d = drops[i];
                        if (d != null && !string.IsNullOrWhiteSpace(d.ItemId) && d.Quantity > 0
                            && _session.TryAddItemOrOverflow(d.ItemId, d.Quantity, out int added, out int overflowed))
                        {
                            overflowedTotal += overflowed;
                            int deliveredQty = added + overflowed;
                            if (deliveredQty > 0)
                            {
                                deliveredDrops.Add(new RolledDropResult
                                {
                                    ItemId = d.ItemId,
                                    Quantity = deliveredQty,
                                    RarityTier = d.RarityTier
                                });
                            }
                        }
                    }
                }

                _session.Bestiary?.RecordKill(species.SpeciesId, 1);
                _session.NotifyWorldEnemyDefeated(1, isBoss: species.ThreatTier == PlanetaryMonsterThreatTier.Apex);
                LootFeedOverlay.PresentKill(deliveredDrops, xp, sov);
            }

            string mName = IsEnglish ? species.NameEn : species.NamePt;
            string dropSuffix = string.Empty;
            if (deliveredDrops != null && deliveredDrops.Count > 0)
            {
                var firstDef = ItemCatalog.Get(deliveredDrops[0].ItemId);
                string firstName = firstDef != null && !string.IsNullOrEmpty(firstDef.Name) ? firstDef.Name : deliveredDrops[0].ItemId;
                dropSuffix = deliveredDrops.Count > 1
                    ? $" · {firstName} +{deliveredDrops.Count - 1}"
                    : $" · {firstName}";
            }
            string overflowSuffix = overflowedTotal > 0
                ? (IsEnglish ? $" · {overflowedTotal} Overflow" : $" · {overflowedTotal} Transbordo")
                : string.Empty;

            ShowToast($"✦ {mName} · +{xp} XP · +{jp} JP · +{sov} SOB{dropSuffix}{overflowSuffix}", overflowedTotal > 0 ? 4.8f : 3.8f);

            if (ReferenceEquals(_selectedPlanetaryEnemy, target))
                _selectedPlanetaryEnemy = null;

            _unifiedCompactHud?.Refresh(_session);
            _questTracker?.Refresh(_session);
        }

        private readonly List<IWorldCombatTarget> _planetaryHandlesScratch = new List<IWorldCombatTarget>(24);

        private void CollectPlanetarySolidBodies(Vector3 nearPos, float maxDistSq, List<SolidBodyCircle> outBodies)
        {
            _planetaryDirector?.CollectSolidBodies(nearPos, maxDistSq, outBodies);
        }

        private void CollectPlanetarySolidHandles(Vector3 nearPos, float maxDistSq, List<WorldBodyHandle> outHandles)
        {
            if (_planetaryDirector == null || outHandles == null) return;
            _planetaryHandlesScratch.Clear();
            _planetaryDirector.CollectAliveTargets(_planetaryHandlesScratch);
            for (int i = 0; i < _planetaryHandlesScratch.Count; i++)
            {
                var t = _planetaryHandlesScratch[i];
                if (t == null || !t.Alive || t.Transform == null || !t.Transform.gameObject.activeInHierarchy) continue;
                Vector3 p = t.Transform.position;
                float dx = p.x - nearPos.x, dz = p.z - nearPos.z;
                if (dx * dx + dz * dz > maxDistSq) continue;
                float r = t.IsFinalBoss ? 1.55f : (t.IsMiniBoss ? 1.15f : 0.72f);
                outHandles.Add(new WorldBodyHandle(t.Transform, r, false, 0f));
            }
        }

        private void DisposePlanetaryMonsters()
        {
            _selectedPlanetaryEnemy = null;
            _heroStatusesTickedThisUpdate = false;
            if (_planetaryDirector != null)
                _planetaryDirector.Dispose();
        }
    }
}
