using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.SquadBattle
{
    public sealed partial class SquadBattleSim
    {
        private const float IdleChaseLeashRadius = 16f;
        private const int MaxUnreachableGoalRetries = 3;
        private const float PathRetryBackoffSeconds = 0.45f;
        private const float MaxTickSubStep = 0.25f;
        private const float MaxTotalTickDt = 60f;
        private const float SeparationCellSize = 4.0f;
        private readonly Dictionary<int, Vec2> _idleLeashAnchor = new Dictionary<int, Vec2>();
        private readonly Dictionary<int, int> _unreachableGoalRetries = new Dictionary<int, int>();
        private readonly Dictionary<int, Vec2> _lastUnreachableGoal = new Dictionary<int, Vec2>();
        private readonly Dictionary<int, (Vec2 Anchor, Vec2 Goal)> _moveStuckState = new Dictionary<int, (Vec2 Anchor, Vec2 Goal)>();
        private readonly Dictionary<int, SquadFaction> _poisonSourceFaction = new Dictionary<int, SquadFaction>();
        private readonly Dictionary<int, float> _lastRepairNoResAlertTime = new Dictionary<int, float>();
        private readonly Dictionary<int, float> _lastRelayProgressEmitTime = new Dictionary<int, float>();
        internal readonly float[] _relayOrganicAccum = new float[3];
        public readonly List<SquadBiomeHazardTelegraph> ActiveBiomeHazardTelegraphs = new List<SquadBiomeHazardTelegraph>();
        internal bool _syncedLegacyHazardActive;
        private readonly List<SquadEntity> _tickSnapshot = new List<SquadEntity>(256);
        private readonly Dictionary<long, List<SquadEntity>> _sepBuckets = new Dictionary<long, List<SquadEntity>>(64);
        private readonly List<List<SquadEntity>> _sepBucketPool = new List<List<SquadEntity>>(64);
        private readonly List<SquadEntity> _sepUnitsScratch = new List<SquadEntity>(128);
        private int _victoryCheckDeferDepth;
        private bool _pendingVictoryCheck;

        internal void ResetDeferredVictoryCheck()
        {
            _victoryCheckDeferDepth = 0;
            _pendingVictoryCheck = false;
        }

        private void BeginDeferredVictoryCheck()
        {
            _victoryCheckDeferDepth++;
        }

        private void EndDeferredVictoryCheck()
        {
            if (_victoryCheckDeferDepth > 0) _victoryCheckDeferDepth--;
            if (_victoryCheckDeferDepth == 0 && _pendingVictoryCheck)
            {
                _pendingVictoryCheck = false;
                CheckVictory();
            }
        }

        private void RequestVictoryCheck()
        {
            if (_victoryCheckDeferDepth > 0)
                _pendingVictoryCheck = true;
            else
                CheckVictory();
        }

        /// <summary>Avança a simulação. Chame com passos fixos (<see cref="FixedStep"/>) para resultados determinísticos.</summary>
        public void Tick(float dt)
        {
            if (IsOver || Paused || float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return;
            EnsureConquestOrbitalRulesInitialized();
            float remaining = Math.Min(dt, MaxTotalTickDt);
            _inTick = true;
            try
            {
                while (remaining > 0f && !IsOver)
                {
                    float step = remaining > MaxTickSubStep ? MaxTickSubStep : remaining;
                    remaining -= step;
                    if (remaining < 1e-6f) remaining = 0f;
                    _detectorCacheDirty = true;
                    TickSingleStep(step);
                }
            }
            finally
            {
                _inTick = false;
                _detectorCacheDirty = true;
            }
        }

        private void TickSingleStep(float dt)
        {
            Time += dt;
            if (!_fogInitialized)
            {
                _fogInitialized = true;
                UpdateFog(0f);
            }
            RebuildDetectorCache();

            SquadLaneWaveSystem.TickWaves(this, dt);

            _tickSnapshot.Clear();
            _tickSnapshot.AddRange(Entities);
            BeginDeferredVictoryCheck();
            try
            {
                for (int i = 0; i < _tickSnapshot.Count; i++)
                {
                    if (IsOver) break;
                    var e = _tickSnapshot[i];
                    if (e.IsResource) continue;
                    if (e.IsHero && e.HeroDead) { TickDeadHero(e, dt); continue; }
                    if (!e.Alive) continue;
                    TickStatus(e, dt);
                    if (!e.Alive || (e.IsHero && e.HeroDead)) continue;
                    if (e.IsBuilding) TickBuilding(e, dt);
                    else TickUnit(e, dt);
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
            if (IsOver) return;
            SquadStructureUpgradeTimerRules.TickUpgrades(this, Players[(int)SquadFaction.Expedition], dt);
            SquadStructureUpgradeTimerRules.TickUpgrades(this, Players[(int)SquadFaction.Void], dt);
            ResolveSeparation(dt);
            TickRelays(dt);
            TickOrbitalStrikes(dt);
            TickBiomeHazard(dt);
            if (IsOver) return;

            _supplyTimer -= dt;
            if (_supplyTimer <= 0f)
            {
                _supplyTimer = 0.5f;
                RecomputeSupply();
                EvaluateTerraNovaTutorialStep2Fallback();
            }
            _fogElapsed += dt;
            _fogTimer -= dt;
            if (_fogTimer <= 0f) { _fogTimer = 0.2f; UpdateFog(_fogElapsed); _fogElapsed = 0f; }
            _victoryTimer -= dt;
            if (_victoryTimer <= 0f) { _victoryTimer = 1f; CheckVictory(); }
        }

        private void TickStatus(SquadEntity e, float dt)
        {
            if (e.StunTimer > 0f) e.StunTimer = Math.Max(0f, e.StunTimer - dt);
            if (e.RallyBuffTimer > 0f) e.RallyBuffTimer = Math.Max(0f, e.RallyBuffTimer - dt);
            if (e.AttackTimer > 0f) e.AttackTimer = Math.Max(0f, e.AttackTimer - dt);
            if (e.AttackAnimTimer > 0f) e.AttackAnimTimer = Math.Max(0f, e.AttackAnimTimer - dt);
            if (e.UnitSkillCheckTimer > 0f) e.UnitSkillCheckTimer = Math.Max(0f, e.UnitSkillCheckTimer - dt);
            if (e.AutocastTickCooldown > 0f) e.AutocastTickCooldown = Math.Max(0f, e.AutocastTickCooldown - dt);
            if (e.CreepLastSwitchTimer > 0f) e.CreepLastSwitchTimer = Math.Max(0f, e.CreepLastSwitchTimer - dt);
            if (e.SilenceTimer > 0f) e.SilenceTimer = Math.Max(0f, e.SilenceTimer - dt);
            if (e.EnsnareTimer > 0f)
            {
                e.EnsnareTimer = Math.Max(0f, e.EnsnareTimer - dt);
                if (e.EnsnareTimer > 0f && e.Unit != null && e.IsFlying && !e.IsEffectivelyFlying && !Grid.IsWalkableWorld(e.Pos))
                {
                    if (Grid.TryNearestWalkable(e.Pos, out Vec2 safeGround, 18))
                    {
                        e.Pos = safeGround;
                        e.Path.Clear();
                        e.Velocity = Vec2.Zero;
                    }
                }
            }
            if (e.GravityPulledTimer > 0f) e.GravityPulledTimer = Math.Max(0f, e.GravityPulledTimer - dt);
            if (e.RevealedTimer > 0f) e.RevealedTimer = Math.Max(0f, e.RevealedTimer - dt);
            if (e.CloakDelayTimer > 0f) e.CloakDelayTimer = Math.Max(0f, e.CloakDelayTimer - dt);
            if (e.ManualMoveGraceTimer > 0f) e.ManualMoveGraceTimer = Math.Max(0f, e.ManualMoveGraceTimer - dt);
            if (e.StimpackTimer > 0f) e.StimpackTimer = Math.Max(0f, e.StimpackTimer - dt);

            if (e.SlowTimer > 0f)
            {
                e.SlowTimer -= dt;
                if (e.SlowTimer <= 0f) { e.SlowTimer = 0f; e.SlowFactor = 0f; }
            }
            if (e.AttackSlowTimer > 0f)
            {
                e.AttackSlowTimer -= dt;
                if (e.AttackSlowTimer <= 0f) { e.AttackSlowTimer = 0f; e.AttackSlowFactor = 0f; }
            }
            if (e.ArmorShredTimer > 0f)
            {
                e.ArmorShredTimer -= dt;
                if (e.ArmorShredTimer <= 0f) { e.ArmorShredTimer = 0f; e.ArmorShredAmount = 0f; }
            }
            if (e.ShieldTimer > 0f)
            {
                e.ShieldTimer -= dt;
                if (e.ShieldTimer <= 0f) { e.ShieldTimer = 0f; e.ShieldHp = 0f; }
            }
            if (e.TauntTimer > 0f)
            {
                e.TauntTimer -= dt;
                if (e.TauntTimer <= 0f || GetAlive(e.TauntTargetId) == null)
                {
                    e.TauntTimer = 0f;
                    e.TauntTargetId = 0;
                }
            }

            if (e.SiegeModeActive && _siegeDeployTimer.TryGetValue(e.Id, out float siegeRem))
            {
                if (e.Velocity.SqrLength < 0.04f)
                {
                    siegeRem -= dt;
                    if (siegeRem <= 0f) _siegeDeployTimer.Remove(e.Id);
                    else _siegeDeployTimer[e.Id] = siegeRem;
                }
                else
                {
                    _siegeDeployTimer[e.Id] = SiegeDeploySeconds;
                }
            }

            if (e.IsSummoned)
            {
                e.SummonLifeTimer -= dt;
                if (e.SummonLifeTimer <= 0f)
                {
                    ExpireSummon(e);
                    return;
                }
            }

            if (e.PoisonTimer > 0f && e.PoisonDps > 0f)
            {
                e.PoisonTimer -= dt;
                var src = e.PoisonSourceId != 0 ? Get(e.PoisonSourceId) : null;
                if (src != null && src.Faction != SquadFaction.Neutral)
                    _poisonSourceFaction[e.Id] = src.Faction;
                SquadFaction attribFaction = src != null
                    ? src.Faction
                    : (_poisonSourceFaction.TryGetValue(e.Id, out SquadFaction cachedFac) ? cachedFac : SquadFaction.Neutral);

                if (e.IsMagicImmune || IsCCBlockedByInvuln(e))
                {
                    _poisonAccum.Remove(e.Id);
                    if (e.IsMagicImmune || e.PoisonTimer <= 0f)
                    {
                        e.PoisonTimer = 0f;
                        e.PoisonDps = 0f;
                        e.PoisonSourceId = 0;
                        _poisonSourceFaction.Remove(e.Id);
                    }
                }
                else
                {
                    float rawResist = e.Unit != null ? e.Unit.SpellResistanceFactor : 1f;
                    float resist = (float.IsNaN(rawResist) || float.IsInfinity(rawResist)) ? 1f : Math.Max(0f, rawResist);
                    _poisonAccum.TryGetValue(e.Id, out float acc);
                    acc += e.PoisonDps * dt * resist;
                    int pdmg = (int)Math.Floor(acc);
                    if (pdmg >= 1)
                    {
                        acc -= pdmg;
                        int resolvedDmg = SquadCombatRules.ResolveSpellDamage(pdmg, 1f, e.IsMagicImmune);
                        if (resolvedDmg > 0)
                            DealDamageCore(src, attribFaction, e, resolvedDmg, orbitalAlert: false);
                        if (!e.Alive || (e.IsHero && e.HeroDead))
                        {
                            _poisonAccum.Remove(e.Id);
                            _poisonSourceFaction.Remove(e.Id);
                            return;
                        }
                    }
                    if (e.PoisonTimer <= 0f)
                    {
                        e.PoisonTimer = 0f;
                        e.PoisonDps = 0f;
                        e.PoisonSourceId = 0;
                        _poisonAccum.Remove(e.Id);
                        _poisonSourceFaction.Remove(e.Id);
                    }
                    else
                    {
                        _poisonAccum[e.Id] = acc;
                    }
                }
            }
            else if (e.PoisonTimer > 0f)
            {
                e.PoisonTimer = Math.Max(0f, e.PoisonTimer - dt);
                if (e.PoisonTimer <= 0f)
                {
                    e.PoisonDps = 0f;
                    e.PoisonSourceId = 0;
                    _poisonAccum.Remove(e.Id);
                    _poisonSourceFaction.Remove(e.Id);
                }
            }

            if (e.Unit != null && !e.UnderConstruction)
            {
                float regen = e.Unit.HpRegen * (e.Leashing ? 25f : 1f);
                float manaRegen = e.Unit.ManaRegen;
                // Regeneracao suave para creeps ociosos no acampamento (fora de combate/leash)
                if (e.IsCreep && !e.Leashing && e.TargetId == 0 && e.Hp < e.MaxHp && Time - e.LastDamagedAt > 4f)
                {
                    var camp = FindCamp(e.CampId);
                    Vec2 home = camp != null ? camp.Center : e.HomePos;
                    if (Vec2.Distance(e.Pos, home) <= 5.5f)
                        regen = Math.Max(regen, 5f);
                }
                // Regeneração acelerada estilo Warcraft 3 perto da Base Principal ou Santuário (somente fora de combate >= 3s)
                if (e.Faction != SquadFaction.Neutral && Time - e.LastDamagedAt >= FountainOutOfCombatSeconds && (e.Hp < e.MaxHp || (e.MaxMana > 0f && e.Mana < e.MaxMana)))
                {
                    float healMult = GetAlliedHealingSourceMultiplier(e);
                    if (healMult > 0f)
                    {
                        if (e.IsHero)
                        {
                            regen += Math.Max(14f, e.MaxHp * 0.055f) * healMult;
                            manaRegen += 5.0f * healMult;
                        }
                        else if (!e.IsWorker)
                        {
                            regen += 3.5f * healMult;
                        }
                    }
                }
                if (e.Hp < e.MaxHp) e.Hp = Math.Min(e.MaxHp, e.Hp + regen * dt);
                if (e.MaxMana > 0f && e.Mana < e.MaxMana) e.Mana = Math.Min(e.MaxMana, e.Mana + manaRegen * dt);
            }
            if (e.IsHero || (e.Unit != null && e.Unit.UnitAbilities.Length > 0))
                for (int i = 0; i < e.AbilityCooldowns.Length; i++) if (e.AbilityCooldowns[i] > 0f) e.AbilityCooldowns[i] = Math.Max(0f, e.AbilityCooldowns[i] - dt);
        }

        private SquadCreepCamp FindCamp(int campId)
        {
            for (int i = 0; i < Camps.Count; i++)
                if (Camps[i].Id == campId) return Camps[i];
            return null;
        }

        private float GetAlliedHealingSourceMultiplier(SquadEntity unit)
        {
            const float radiusSqr = 15f * 15f;
            float best = 0f;
            for (int i = 0; i < Entities.Count; i++)
            {
                var b = Entities[i];
                if (!b.Alive || !b.IsCompleteBuilding || b.Faction != unit.Faction || b.Building == null) continue;
                bool isSanctum = b.DefId == SquadCatalog.ExpSanctum
                    || b.DefId == SquadCatalog.VoidSanctum
                    || b.Building.StructureBranch == SquadStructureBranch.Sanctum;
                if (!b.Building.IsMain && !isSanctum) continue;
                if (Vec2.SqrDistance(unit.Pos, b.Pos) > radiusSqr) continue;
                float mult = 1f;
                if (isSanctum)
                {
                    int lv = Math.Max(b.StructureLevel, Player(unit.Faction).GetStructureLevel(SquadStructureBranch.Sanctum));
                    mult = SquadStructureUpgradeRules.GetSanctumHealMultiplier(lv);
                }
                if (mult > best) best = mult;
            }
            return best;
        }

        // ── Construções ─────────────────────────────────────────────────

        private void TickBuilding(SquadEntity b, float dt)
        {
            if (b.UnderConstruction)
            {
                float rawStep = dt / Math.Max(1f, b.Building.BuildSeconds);
                float step = Math.Min(rawStep, Math.Max(0f, 1f - b.BuildProgress));
                b.BuildProgress = Math.Min(1f, b.BuildProgress + step);
                b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.9f * step);
                if (b.BuildProgress >= 1f)
                {
                    b.Hp = Math.Max(1f, Math.Min(b.MaxHp, b.Hp));
                    b.UnderConstruction = false;
                    OnBuildingCompleted(b);
                }
                return;
            }

            if (b.Production.Count > 0)
            {
                var item = b.Production[0];
                item.Remaining -= dt;
                if (item.Remaining <= 0f)
                {
                    b.Production.RemoveAt(0);
                    if (item.IsUpgrade)
                    {
                        var p = Player(b.Faction);
                        p.ResearchInProgress.Remove(item.Id);
                        p.UpgradeLevels[item.Id] = p.UpgradeLevel(item.Id) + 1;
                        Emit(new SquadEvent { Type = SquadEventType.ResearchComplete, SourceId = b.Id, Faction = b.Faction, Text = SquadCatalog.Upgrade(item.Id)?.NamePt ?? item.Id, Amount = p.UpgradeLevels[item.Id] });
                    }
                    else SpawnTrained(b, item.Id);
                }
            }

            if (CanAttack(b)) TickTowerAttack(b);
        }

        private PlanetResourceType PickBalancedWorkerResourceType(SquadFaction faction, Vec2 fromPos, int excludeUnitId)
        {
            if (!IsTerraNovaMode)
                return PlanetResourceType.Minerals;

            int minW = 0, metW = 0, orgW = 0;
            for (int i = 0; i < Entities.Count; i++)
            {
                var w = Entities[i];
                if (w.Id == excludeUnitId || !w.Alive || w.Faction != faction || !w.IsWorker) continue;
                PlanetResourceType rt;
                if (w.Order.Type == SquadOrderType.ReturnCargo || (w.Carry > 0 && w.Order.Type != SquadOrderType.Gather))
                {
                    rt = w.CarryType;
                }
                else if (w.Order.Type == SquadOrderType.Gather)
                {
                    var gn = GetAlive(w.GatherNodeId);
                    if (gn != null && gn.IsResource) rt = gn.ResourceType;
                    else if (w.Carry > 0) rt = w.CarryType;
                    else continue;
                }
                else
                {
                    // Ignora LastGatherType obsoleto de trabalhadores ociosos ou em obra/reparo.
                    continue;
                }
                if (rt == PlanetResourceType.Metals) metW++;
                else if (rt == PlanetResourceType.OrganicMatter) orgW++;
                else minW++;
            }

            bool hasMin = NearestVisibleResource(faction, fromPos, PlanetResourceType.Minerals, 40f) != null;
            bool hasMet = NearestVisibleResource(faction, fromPos, PlanetResourceType.Metals, 40f) != null;
            bool hasOrg = NearestVisibleResource(faction, fromPos, PlanetResourceType.OrganicMatter, 40f) != null;

            int bestCount = int.MaxValue;
            PlanetResourceType best = PlanetResourceType.Minerals;
            if (hasMin && minW < bestCount) { bestCount = minW; best = PlanetResourceType.Minerals; }
            if (hasOrg && orgW < bestCount) { bestCount = orgW; best = PlanetResourceType.OrganicMatter; }
            if (hasMet && metW < bestCount) { bestCount = metW; best = PlanetResourceType.Metals; }
            return best;
        }

        private void SpawnTrained(SquadEntity b, string unitId)
        {
            var def = SquadCatalog.Unit(unitId);
            if (def == null) return;
            float half = b.Footprint * SquadGrid.TileSize * 0.5f + 1.2f;
            Vec2 toward = b.HasRally ? (b.RallyPoint - b.Pos).Normalized : new Vec2(b.Faction == SquadFaction.Void ? -0.7f : 0.7f, b.Faction == SquadFaction.Void ? -0.7f : 0.7f);
            if (toward.SqrLength < 0.01f) toward = new Vec2(0, -1);
            var u = SpawnUnitDef(def, b.Faction, b.Pos + toward * half, SquadEntityKind.Unit, null);
            TroopsTrained[(int)b.Faction]++;
            Emit(new SquadEvent { Type = SquadEventType.TrainComplete, SourceId = u.Id, TargetId = b.Id, Faction = b.Faction, Text = def.NamePt, Point = u.Pos });
            if (b.Faction == HumanFaction && TerraNovaTutorial != null)
            {
                if (u.IsWorker) TerraNovaTutorial.NotifyMinerBuilt();
                else if (u.Unit != null && u.Unit.Damage > 0 && u.Unit.Branch != SquadTroopBranch.AirShip && u.Unit.Branch != SquadTroopBranch.Monster)
                    TerraNovaTutorial.NotifySoldierTrained();
            }
            RecomputeSupply();
            if (u.IsWorker)
            {
                var rt = b.HasRally ? GetAlive(b.RallyTargetId) : null;
                if (rt != null && rt.IsResource)
                {
                    IssueOrder(u, SquadOrder.Gather(rt.Id));
                }
                else
                {
                    var prefType = PickBalancedWorkerResourceType(b.Faction, u.Pos, u.Id);
                    var node = NearestVisibleResource(b.Faction, u.Pos, prefType, 40f)
                        ?? NearestVisibleResource(b.Faction, u.Pos, PlanetResourceType.Minerals, 40f)
                        ?? NearestAnyVisibleResource(b.Faction, u.Pos, 40f);
                    if (node != null) IssueOrder(u, SquadOrder.Gather(node.Id));
                    else if (b.HasRally) IssueOrder(u, SquadOrder.Move(b.RallyPoint));
                }
            }
            else if (b.HasRally)
            {
                var rt = GetAlive(b.RallyTargetId);
                if (rt != null && AreEnemies(u.Faction, rt.Faction) && !rt.IsResource)
                    IssueOrder(u, SquadOrder.Attack(rt.Id));
                else if (rt != null && rt.Faction == u.Faction && rt.IsHero)
                    IssueOrder(u, SquadOrder.AttackMove(rt.Pos));
                else
                    IssueOrder(u, SquadOrder.AttackMove(b.RallyPoint));
            }
            else if (IsPlanetaryConquestMode && !u.IsWorker && b.Faction != SquadFaction.Void)
            {
                var lane = Player(b.Faction).WaveConfig.FocusLane == SquadLaneId.All ? SquadLaneId.Mid : Player(b.Faction).WaveConfig.FocusLane;
                var wps = SquadLaneWaveSystem.GetWaypoints(ActiveMap, lane, b.Faction);
                u.AssignedLane = lane;
                u.LaneWaypointIndex = 0;
                IssueOrder(u, SquadOrder.LanePush(lane, wps[wps.Length - 1]));
            }
        }

        private void TickTowerAttack(SquadEntity b)
        {
            var t = GetAlive(b.TargetId);
            float range = AttackRangeOf(b);
            if (t == null || !IsValidAutoTarget(b, t) || DistanceEdge(b, t) > range) { t = AcquireTarget(b, range); b.TargetId = t?.Id ?? 0; }
            if (t != null && b.AttackTimer <= 0f) PerformAttack(b, t);
        }

        private void TickDeadHero(SquadEntity h, float dt)
        {
            for (int i = 0; i < h.AbilityCooldowns.Length; i++)
                if (h.AbilityCooldowns[i] > 0f)
                    h.AbilityCooldowns[i] = Math.Max(0f, h.AbilityCooldowns[i] - dt);

            SquadEntity altar = null;
            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (!e.Alive || e.Faction != h.Faction || !e.IsCompleteBuilding || e.Building == null || !e.Building.RevivesHeroes)
                    continue;
                altar = e;
                if (e.Building.StructureBranch == SquadStructureBranch.GeneralAltar) break;
            }
            // Sem Altar ou Base Principal concluída viva, heróis não revivem.
            if (altar == null) return;

            float reviveSpeed = altar.Building.StructureBranch == SquadStructureBranch.GeneralAltar
                ? SquadStructureUpgradeRules.GetGeneralAltarReviveSpeedMultiplier(
                    Math.Max(altar.StructureLevel, Player(h.Faction).GetStructureLevel(SquadStructureBranch.GeneralAltar)))
                : 1f;
            h.ReviveTimer -= dt * reviveSpeed;
            if (h.ReviveTimer > 0f) return;

            float half = altar.Footprint * SquadGrid.TileSize * 0.5f + 1.5f;
            Vec2 revivePos = Grid.NearestWalkable(altar.Pos + new Vec2(h.Faction == SquadFaction.Void ? -half : half, 0f));
            h.HeroDead = false;
            ClearStatusOnHeroDeath(h);
            h.Pos = revivePos;
            RefreshHeroStats(h, true);
            h.Hp = h.MaxHp; h.Mana = h.MaxMana;
            _detectorCacheDirty = true;
            h.Queue.Clear(); BeginOrder(h, new SquadOrder());
            Emit(new SquadEvent { Type = SquadEventType.HeroRevived, SourceId = h.Id, Point = h.Pos, Faction = h.Faction, Text = h.NamePt });
        }

        // ── Unidades ───────────────────────────────────────────────────

        private void TickUnit(SquadEntity e, float dt)
        {
            if (e.StunTimer > 0f) { e.Velocity = Vec2.Zero; return; }
            if (e.IsCreep) TickCreepBrain(e);
            if (e.Unit.HealPower > 0 && e.SilenceTimer <= 0f && !HasActiveAutocastHealAbility(e)) TickAutoHeal(e, dt);
            if (TryTriggerSuicideContact(e)) return;
            if (!e.IsHero && !e.IsWorker && e.Unit.UnitAbilities.Length > 0 && e.SilenceTimer <= 0f && e.AutocastTickCooldown <= 0f)
            {
                e.AutocastTickCooldown = 0.35f;
                TickUnitAutoAbilities(e);
                if (!e.Alive) return;
            }

            if (e.TauntTimer > 0f && e.TauntTargetId != 0 && !e.IsHero && (e.Tags & SquadUnitTags.Heroic) == 0 && !e.IsWorker && !e.Leashing)
            {
                var taunter = GetAlive(e.TauntTargetId);
                if (taunter == null || !IsVisibleTo(e.Faction, taunter))
                {
                    e.TauntTimer = 0f;
                    e.TauntTargetId = 0;
                }
                else if (CanAttack(e) && CanHitDomain(e, taunter))
                {
                    e.TargetId = taunter.Id;
                    TickAttackTarget(e, dt, taunter, finishWhenDead: false);
                    return;
                }
            }

            if (e.SiegeModeActive && e.Order.Type != SquadOrderType.Cast)
            {
                TickIdle(e, dt, holdPosition: true);
                return;
            }

            if (e.Order.Type != SquadOrderType.None && e.Order.Type != SquadOrderType.Stop)
                _idleLeashAnchor.Remove(e.Id);

            switch (e.Order.Type)
            {
                case SquadOrderType.None:
                case SquadOrderType.Stop:
                    if (e.Order.Type == SquadOrderType.Stop) e.Order.Type = SquadOrderType.None;
                    TickIdle(e, dt, holdPosition: false);
                    break;
                case SquadOrderType.Hold:
                    TickIdle(e, dt, holdPosition: true);
                    break;
                case SquadOrderType.Move:
                    if (MoveTowards(e, e.Order.Point, ArrivalRadius(e), dt)) { e.Leashing = false; CompleteOrder(e); }
                    break;
                case SquadOrderType.AttackMove:
                case SquadOrderType.Patrol:
                    TickAttackMove(e, dt);
                    break;
                case SquadOrderType.LanePush:
                    TickLanePush(e, dt);
                    break;
                case SquadOrderType.Attack:
                    TickAttackTarget(e, dt, GetAlive(e.Order.TargetId), finishWhenDead: true);
                    break;
                case SquadOrderType.Gather:
                case SquadOrderType.ReturnCargo:
                    TickWorker(e, dt);
                    break;
                case SquadOrderType.Build:
                    TickBuildOrder(e, dt);
                    break;
                case SquadOrderType.Repair:
                    TickRepair(e, dt);
                    break;
                case SquadOrderType.Cast:
                    TickCast(e, dt);
                    break;
            }
        }

        private bool TryTriggerSuicideContact(SquadEntity e)
        {
            if (e == null || !e.Alive || e.IsHero || e.IsWorker || e.Unit == null) return false;
            if (e.SilenceTimer > 0f || e.StunTimer > 0f) return false;
            if (e.Order.Type == SquadOrderType.Hold || e.Order.Type == SquadOrderType.Move) return false;
            var abs = e.Unit.UnitAbilities;
            if (abs == null || abs.Length == 0) return false;
            int suicideSlot = -1;
            SquadAbilityDef suicideAb = null;
            int count = Math.Min(abs.Length, e.AbilityCooldowns.Length);
            for (int i = 0; i < count; i++)
            {
                var ab = abs[i];
                if (ab == null || ab.Kind != SquadAbilityKind.SuicideDetonate) continue;
                if (i < e.AbilityAutocast.Length && !e.AbilityAutocast[i]) continue;
                if (e.AbilityCooldowns[i] > 0f || e.Mana < ab.ManaCost) continue;
                suicideSlot = i;
                suicideAb = ab;
                break;
            }
            if (suicideSlot < 0) return false;

            float triggerDist = suicideAb.Range > 0f ? Math.Min(1.6f, suicideAb.Range) : 1.6f;
            float blastRad = Math.Max(triggerDist, suicideAb.Radius);
            int minEnemies = Math.Max(1, suicideAb.AutocastMinEnemies);
            SquadEntity contactEnemy = null;
            int enemiesInBlast = 0;
            for (int i = 0; i < Entities.Count; i++)
            {
                var o = Entities[i];
                if (o == e || !o.Alive || o.IsResource || !AreEnemies(e.Faction, o.Faction)) continue;
                if (!IsVisibleTo(e.Faction, o) || !CanHitDomain(e, o)) continue;
                float edge = DistanceEdge(e, o);
                if (edge <= triggerDist && contactEnemy == null)
                    contactEnemy = o;
                if (edge <= blastRad)
                    enemiesInBlast++;
            }
            if (contactEnemy != null && enemiesInBlast >= minEnemies)
            {
                return ExecuteUnitAbility(e, suicideSlot, suicideAb, contactEnemy, e.Pos);
            }
            return false;
        }

        /// <summary>Movimentação automática estilo LoL ao longo dos waypoints da rota, atacando inimigos, torres e a Cidadela.</summary>
        private void TickLanePush(SquadEntity e, float dt)
        {
            var wps = SquadLaneWaveSystem.GetWaypoints(ActiveMap, e.Order.Lane == SquadLaneId.All ? SquadLaneId.Mid : e.Order.Lane, e.Faction);
            if (wps == null || wps.Length == 0) { CompleteOrder(e); return; }
            int idx = Math.Max(0, Math.Min(wps.Length - 1, e.LaneWaypointIndex));
            bool onFinalWp = idx >= wps.Length - 1;

            if (CanAttack(e) && !e.IsWorker)
            {
                var t = GetAlive(e.TargetId);
                float dropRange = onFinalWp ? 32f : AcquireRange(e) + 4f;
                if (t == null || !IsValidAutoTarget(e, t) || DistanceEdge(e, t) > dropRange)
                    t = AcquireTarget(e, onFinalWp ? 32f : AcquireRange(e) + 1.5f);
                e.TargetId = t?.Id ?? 0;
                if (t != null)
                {
                    TickAttackTarget(e, dt, t, finishWhenDead: false);
                    return;
                }
            }

            Vec2 wp = wps[idx];
            float arrive = !onFinalWp ? 6.5f : ArrivalRadius(e) + 1.2f;
            if (MoveTowards(e, wp, arrive, dt))
            {
                if (!onFinalWp)
                {
                    e.LaneWaypointIndex = idx + 1;
                    e.Path.Clear();
                }
                else
                {
                    // Chegou na base inimiga: adquire qualquer estrutura viva restante
                    var foe = AcquireTarget(e, 32f);
                    if (foe != null) { e.TargetId = foe.Id; TickAttackTarget(e, dt, foe, finishWhenDead: false); }
                    else CompleteOrder(e);
                }
            }
        }

        /// <summary>Conjuração automática tática via árvore de 4 prioridades (<see cref="SquadUnitAutocastAi"/>).</summary>
        private void TickUnitAutoAbilities(SquadEntity u)
        {
            if (u == null || !u.Alive || u.Unit == null || u.Unit.UnitAbilities == null || u.Unit.UnitAbilities.Length == 0) return;
            if (!SquadUnitAutocastAi.TryPickAutocast(this, u, out int slot, out SquadEntity target, out Vec2 point)) return;
            if (slot < 0 || slot >= u.Unit.UnitAbilities.Length || slot >= u.AbilityCooldowns.Length) return;
            var a = u.Unit.UnitAbilities[slot];
            if (a == null) return;
            if (a.Kind == SquadAbilityKind.SuicideDetonate && (u.Order.Type == SquadOrderType.Hold || u.Order.Type == SquadOrderType.Move)) return;
            ExecuteUnitAbility(u, slot, a, target, point);
        }

        private bool ExecuteUnitAbility(SquadEntity caster, int slot, SquadAbilityDef a, SquadEntity target, Vec2 point)
        {
            if (!ValidateAbilityExecution(caster, a, target, point, out Vec2 resolvedPoint))
                return false;

            caster.Mana = Math.Max(0f, caster.Mana - a.ManaCost);
            caster.AbilityCooldowns[slot] = Math.Max(SiegeToggleMinCooldownSeconds, a.Cooldown);
            caster.AttackAnimTimer = 0.45f;
            if (target != null) Face(caster, target.Pos);

            SquadStructureBranch sb = BranchToStructure(caster.Unit.Branch);
            float scale = sb != SquadStructureBranch.None
                ? SquadStructureUpgradeRules.TroopWaveStatScale(Player(caster.Faction).GetStructureLevel(sb))
                : 1f;
            int power = a.Power > 0 ? Math.Max(1, (int)Math.Round(a.Power * scale)) : 0;

            Emit(new SquadEvent
            {
                Type = SquadEventType.Cast,
                SourceId = caster.Id,
                TargetId = target?.Id ?? 0,
                Point = a.Kind == SquadAbilityKind.SuicideDetonate ? caster.Pos : (target != null ? target.Pos : resolvedPoint),
                Text = a.SkillId,
                Amount = slot,
                Faction = caster.Faction,
                AbilityKind = a.Kind
            });

            BeginDeferredVictoryCheck();
            try
            {
                ApplyAbilityEffect(caster, a, target, resolvedPoint, power, scale, isHeroCast: false);
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
            return true;
        }

        private float ArrivalRadius(SquadEntity e) => 0.45f + e.Radius * 0.5f;

        private void TickIdle(SquadEntity e, float dt, bool holdPosition)
        {
            if (e.ManualMoveGraceTimer > 0f) { _idleLeashAnchor.Remove(e.Id); return; }
            e.Velocity = Vec2.Zero;
            if (!CanAttack(e) || e.IsWorker || e.Leashing || e.IsDefendingStance) { _idleLeashAnchor.Remove(e.Id); return; }
            if (e.IsCreep && !e.Leashing && e.TargetId == 0) return; // criaturas só acordam via cérebro do acampamento
            var t = GetAlive(e.TargetId);
            if (t == null || !IsValidAutoTarget(e, t)) t = AcquireTarget(e, holdPosition ? AttackRangeOf(e) + 0.5f : AcquireRange(e));
            e.TargetId = t?.Id ?? 0;
            if (t == null) { _idleLeashAnchor.Remove(e.Id); return; }
            if (holdPosition)
            {
                if (DistanceEdge(e, t) <= AttackRangeOf(e)) { Face(e, t.Pos); if (e.AttackTimer <= 0f) PerformAttack(e, t); }
                else e.TargetId = 0;
                return;
            }
            // Ataque automático com coleira: não persegue longe da posição de descanso / início do engajamento.
            if (!e.IsCreep)
            {
                if (!_idleLeashAnchor.TryGetValue(e.Id, out Vec2 anchor))
                {
                    anchor = e.Pos;
                    _idleLeashAnchor[e.Id] = anchor;
                }
                float maxLeash = Math.Max(IdleChaseLeashRadius, AttackRangeOf(e) + 4f);
                if (Vec2.Distance(e.Pos, anchor) > maxLeash || Vec2.Distance(t.Pos, anchor) > maxLeash + AttackRangeOf(e))
                {
                    e.TargetId = 0;
                    _idleLeashAnchor.Remove(e.Id);
                    BeginOrder(e, SquadOrder.Move(anchor));
                    return;
                }
            }
            TickAttackTarget(e, dt, t, finishWhenDead: false);
        }

        private float AcquireRange(SquadEntity e) => Math.Max(AttackRangeOf(e) + 1.5f, e.SightRange * 0.75f);

        private void TickAttackMove(SquadEntity e, float dt)
        {
            if (e.Order.Type == SquadOrderType.AttackMove && e.Order.TargetId != 0)
            {
                var follow = GetAlive(e.Order.TargetId);
                if (follow != null && follow.Faction == e.Faction && follow.IsHero)
                    e.Order.Point = follow.Pos;
                else
                    e.Order.TargetId = 0;
            }
            if (CanAttack(e) && !e.IsWorker)
            {
                var t = GetAlive(e.TargetId);
                if (t == null || !IsValidAutoTarget(e, t) || DistanceEdge(e, t) > AcquireRange(e) + 4f) t = AcquireTarget(e, AcquireRange(e));
                e.TargetId = t?.Id ?? 0;
                if (t != null) { TickAttackTarget(e, dt, t, finishWhenDead: false); return; }
            }
            if (e.Order.Type == SquadOrderType.AttackMove && e.Order.TargetId != 0)
            {
                var follow = GetAlive(e.Order.TargetId);
                if (follow != null && follow.Faction == e.Faction && follow.IsHero)
                {
                    float escortRadius = e.Radius + follow.Radius + 1.8f;
                    if (Vec2.Distance(e.Pos, follow.Pos) <= escortRadius)
                    {
                        e.Velocity = Vec2.Zero;
                        return;
                    }
                    MoveTowards(e, follow.Pos, escortRadius, dt, chasing: true);
                    return;
                }
                e.Order.TargetId = 0;
            }
            if (e.Order.Type == SquadOrderType.Patrol && Vec2.Distance(e.Order.Point, e.Order.PatrolOrigin) <= ArrivalRadius(e) + 0.4f)
            {
                e.Velocity = Vec2.Zero;
                e.Order = new SquadOrder();
                CompleteOrder(e);
                return;
            }
            if (MoveTowards(e, e.Order.Point, ArrivalRadius(e) + 0.4f, dt)) CompleteOrder(e);
        }

        private SquadEntity FindNearestMeleeThreat(SquadEntity u, float maxEdgeDist)
        {
            SquadEntity best = null;
            float bestDist = maxEdgeDist;
            for (int i = 0; i < Entities.Count; i++)
            {
                var o = Entities[i];
                if (!o.Alive || !o.IsUnitLike || !AreEnemies(u.Faction, o.Faction)) continue;
                if (o.Unit == null || o.Unit.IsRanged) continue;
                if (!IsVisibleTo(u.Faction, o) || !CanHitDomain(o, u)) continue;
                float d = DistanceEdge(u, o);
                if (d < bestDist) { bestDist = d; best = o; }
            }
            return best;
        }

        private void TickAttackTarget(SquadEntity e, float dt, SquadEntity t, bool finishWhenDead)
        {
            if (t == null || !t.Alive || t.IsResource)
            {
                e.TargetId = 0;
                if (finishWhenDead) CompleteOrder(e);
                return;
            }
            if (!CanHitDomain(e, t))
            {
                e.TargetId = 0;
                if (finishWhenDead) CompleteOrder(e);
                return;
            }
            if (!IsVisibleTo(e.Faction, t))
            {
                e.TargetId = 0;
                e.Velocity = Vec2.Zero;
                if (finishWhenDead) CompleteOrder(e);
                return;
            }
            if (!CanAttack(e)) { if (finishWhenDead) MoveTowards(e, t.Pos, e.Radius + t.Radius + 0.3f, dt); return; }

            if (!e.IsWorker && !e.IsBuilding && !e.IsCreep && !e.SiegeModeActive && e.EnsnareTimer <= 0f && e.TauntTimer <= 0f
                && e.Order.Type != SquadOrderType.Hold && e.Order.Type != SquadOrderType.Attack && e.AttackTimer > 0.15f)
            {
                var threat = FindNearestMeleeThreat(e, 2.8f);
                if (threat != null && SquadUnitAutocastAi.ShouldKite(this, e, threat, out Vec2 retreatDir))
                {
                    Vec2 kiteGoal = e.IsEffectivelyFlying ? ClampToWorld(e.Pos + retreatDir * 2.5f) : Grid.NearestWalkable(e.Pos + retreatDir * 2.5f);
                    bool withinLeash = true;
                    if (_idleLeashAnchor.TryGetValue(e.Id, out Vec2 leashAnchor))
                    {
                        float maxLeash = Math.Max(IdleChaseLeashRadius, AttackRangeOf(e) + 4f);
                        withinLeash = Vec2.Distance(kiteGoal, leashAnchor) <= maxLeash;
                    }
                    if (withinLeash)
                    {
                        // Recuo curto direto sem destruir e.Path / e.PathGoal / e.RepathTimer a cada frame.
                        var toKite = kiteGoal - e.Pos;
                        float kd = toKite.Length;
                        if (kd > 0.25f)
                        {
                            var dirK = toKite * (1f / kd);
                            float spd = MoveSpeedOf(e);
                            var nextK = e.IsEffectivelyFlying
                                ? ClampToWorld(e.Pos + dirK * Math.Min(kd, spd * dt))
                                : e.Pos + dirK * Math.Min(kd, spd * dt);
                            if (!e.IsEffectivelyFlying && !Grid.IsWalkableWorld(nextK))
                            {
                                var nx = new Vec2(nextK.X, e.Pos.Z);
                                var nz = new Vec2(e.Pos.X, nextK.Z);
                                nextK = Grid.IsWalkableWorld(nx) ? nx : Grid.IsWalkableWorld(nz) ? nz : e.Pos;
                            }
                            e.Velocity = (nextK - e.Pos) * (1f / dt);
                            e.Pos = nextK;
                            Face(e, e.Pos + dirK);
                        }
                        else
                        {
                            e.Velocity = Vec2.Zero;
                        }
                        return;
                    }
                }
            }

            float range = AttackRangeOf(e);
            float d = DistanceEdge(e, t);
            if (d <= range)
            {
                e.Velocity = Vec2.Zero;
                e.Path.Clear();
                Face(e, t.Pos);
                if (e.AttackTimer <= 0f) PerformAttack(e, t);
            }
            else
            {
                MoveTowards(e, t.Pos, e.Radius + t.Radius + range * 0.8f, dt, chasing: true);
            }
        }

        private void PerformAttack(SquadEntity e, SquadEntity t)
        {
            if (e.IsDefendingStance) e.IsDefendingStance = false;
            e.AttackTimer = AttackCooldownOf(e);
            e.AttackAnimTimer = 0.45f;
            if (e.Unit != null && (e.Unit.StartsCloaked || (e.Tags & SquadUnitTags.Cloaked) != 0))
                e.CloakDelayTimer = Math.Max(e.CloakDelayTimer, 1.5f);
            var atkType = e.Building != null ? e.Building.AttackType : e.Unit.AttackType;
            int raw = EffectiveDamage(e);
            int spread = e.Unit != null ? e.Unit.DamageSpread : 2;
            raw += NextRngRange(-spread, spread + 1);
            int bonusDmg = e.Unit != null ? e.Unit.BonusDamageAmount : 0;
            var bonusTags = e.Unit != null ? e.Unit.BonusVsTags : SquadUnitTags.None;
            bool siegeBonusActive = IsSiegeDeployed(e);
            Emit(new SquadEvent { Type = SquadEventType.Attack, SourceId = e.Id, TargetId = t.Id, Point = t.Pos, Faction = e.Faction, Amount = AttackRangeOf(e) > 3f ? 1 : 0 });
            float tResist = t.Unit != null ? t.Unit.SpellResistanceFactor : 1f;
            int rawMain = siegeBonusActive && ArmorTypeOf(t) == SquadArmorType.Fortified ? (int)Math.Round(raw * 1.30f) : raw;
            int dmg = SquadCombatRules.ResolveDamageWithTags(rawMain, atkType, ArmorTypeOf(t), EffectiveArmor(t), t.Tags, bonusDmg, bonusTags, t.IsMagicImmune, tResist);
            BeginDeferredVictoryCheck();
            try
            {
                if (dmg > 0) DealDamage(e, t, dmg);
                float splash = e.Unit != null
                    ? e.Unit.SplashRadius
                    : (e.Building != null ? Math.Max(e.Building.AttackSplashRadius, SquadStructureUpgradeRules.TowerSplashRadius(Math.Max(e.StructureLevel, Player(e.Faction).GetStructureLevel(e.Building.StructureBranch)))) : 0f);
                if (splash > 0f)
                {
                    foreach (var o in Snapshot())
                    {
                        if (o == t || !o.Alive || o.IsResource || !AreEnemies(e.Faction, o.Faction)) continue;
                        if (!CanHitDomain(e, o)) continue;
                        float dist = Vec2.Distance(o.Pos, t.Pos) - o.Radius;
                        if (dist > splash) continue;
                        float splashScale = dist < splash * 0.4f ? 0.75f : 0.4f;
                        int sRaw = (int)Math.Round(raw * splashScale * (siegeBonusActive && ArmorTypeOf(o) == SquadArmorType.Fortified ? 1.30f : 1f));
                        int sBonus = (int)Math.Round(bonusDmg * splashScale);
                        float oResist = o.Unit != null ? o.Unit.SpellResistanceFactor : 1f;
                        int sd = SquadCombatRules.ResolveDamageWithTags(sRaw, atkType, ArmorTypeOf(o), EffectiveArmor(o), o.Tags, sBonus, bonusTags, o.IsMagicImmune, oResist);
                        if (sd > 0) DealDamage(e, o, sd);
                    }
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
        }

        public void DealDamage(SquadEntity src, SquadEntity t, int dmg)
        {
            DealDamageCore(src, src?.Faction ?? SquadFaction.Neutral, t, dmg, orbitalAlert: false);
        }

        private void DealDamageCore(SquadEntity src, SquadFaction attribFaction, SquadEntity t, int dmg, bool orbitalAlert)
        {
            if (t == null || !t.Alive || t.IsResource || dmg <= 0) return;
            if (t.Faction == HumanFaction && InvulnerabilityGuard.IsInvulnerable) return;
            if (t.IsDefendingStance)
                dmg = Math.Max(1, (int)Math.Round(dmg * 0.55f));
            if (t.ShieldHp > 0f)
            {
                float absorbed = Math.Min(t.ShieldHp, dmg);
                t.ShieldHp -= absorbed;
                dmg = Math.Max(0, (int)Math.Round(dmg - absorbed));
                if (t.ShieldHp <= 0.01f) { t.ShieldHp = 0f; t.ShieldTimer = 0f; }
            }
            if (dmg > 0) t.Hp -= dmg;
            t.LastDamagedAt = Time;
            t.LastAttackerId = src?.Id ?? 0;
            Emit(new SquadEvent { Type = SquadEventType.Hit, SourceId = src?.Id ?? 0, TargetId = t.Id, Amount = dmg, Point = t.Pos, Faction = t.Faction });
            if (t.Faction != SquadFaction.Neutral && Time - _lastUnderAttackAlert[(int)t.Faction] > 10f && attribFaction != SquadFaction.Neutral && AreEnemies(attribFaction, t.Faction))
            {
                _lastUnderAttackAlert[(int)t.Faction] = Time;
                string alertText = orbitalAlert
                    ? ((t.IsBuilding || t.IsWorker) ? "Nossa base está sob ataque orbital!" : "Suas tropas estão sob ataque orbital!")
                    : ((t.IsBuilding || t.IsWorker) ? "Nossa base está sob ataque!" : "Suas tropas estão sob ataque!");
                Emit(new SquadEvent { Type = SquadEventType.UnderAttack, TargetId = t.Id, Point = t.Pos, Faction = t.Faction, Text = alertText });
                if (t.Faction == HumanFaction)
                    PushUnderAttackAlert(t.Pos, alertText);
            }
            // Revide: quem apanha parado responde (WC3/SC).
            if (src != null && src.Alive && t.IsUnitLike && !t.IsWorker && t.TargetId == 0 &&
                (t.Order.Type == SquadOrderType.None || t.Order.Type == SquadOrderType.Hold) && CanAttack(t) && !t.Leashing)
                t.TargetId = src.Id;
            if (t.IsCreep && src != null && !t.Leashing) WakeCamp(t.CampId, src.Id);
            if (t.Hp <= 0f) KillCore(src, attribFaction, t);
        }

        private void ClearStatusOnHeroDeath(SquadEntity t)
        {
            if (t == null) return;
            t.StunTimer = 0f;
            t.RallyBuffTimer = 0f;
            t.HealTimer = 0f;
            t.SlowTimer = 0f;
            t.SlowFactor = 0f;
            t.AttackSlowTimer = 0f;
            t.AttackSlowFactor = 0f;
            t.PoisonTimer = 0f;
            t.PoisonDps = 0f;
            t.PoisonSourceId = 0;
            _poisonAccum.Remove(t.Id);
            _poisonSourceFaction.Remove(t.Id);
            t.ArmorShredTimer = 0f;
            t.ArmorShredAmount = 0f;
            t.SilenceTimer = 0f;
            t.ShieldHp = 0f;
            t.ShieldTimer = 0f;
            t.TauntTimer = 0f;
            t.TauntTargetId = 0;
            t.EnsnareTimer = 0f;
            t.GravityPulledTimer = 0f;
            t.RevealedTimer = 0f;
            t.CloakDelayTimer = 0f;
            t.SiegeModeActive = false;
            _siegeDeployTimer.Remove(t.Id);
            t.StimpackTimer = 0f;
            t.IsDefendingStance = false;
            t.ManualMoveGraceTimer = 0f;
            t.AttackTimer = 0f;
            t.AttackAnimTimer = 0f;
            _idleLeashAnchor.Remove(t.Id);
            _unreachableGoalRetries.Remove(t.Id);
            _lastUnreachableGoal.Remove(t.Id);
            _moveStuckState.Remove(t.Id);
        }

        private void Kill(SquadEntity killer, SquadEntity t)
        {
            KillCore(killer, killer?.Faction ?? SquadFaction.Neutral, t);
        }

        private void KillCore(SquadEntity killer, SquadFaction attribFaction, SquadEntity t)
        {
            t.Hp = 0f;
            _idleLeashAnchor.Remove(t.Id);
            _unreachableGoalRetries.Remove(t.Id);
            _lastUnreachableGoal.Remove(t.Id);
            _moveStuckState.Remove(t.Id);
            _poisonSourceFaction.Remove(t.Id);
            _lastRepairNoResAlertTime.Remove(t.Id);
            Emit(new SquadEvent { Type = SquadEventType.Died, SourceId = t.Id, TargetId = killer?.Id ?? 0, Point = t.Pos, Faction = t.Faction });
            if (t.Faction != SquadFaction.Neutral) Player(t.Faction).Losses++;
            if (attribFaction != SquadFaction.Neutral)
            {
                var kp = Player(attribFaction);
                kp.Kills++;
                if (t.IsCreep) CreepsKilled[(int)attribFaction]++;
                if (t.IsHero && AreEnemies(attribFaction, t.Faction)) TryRecordUniqueGeneralDefeat(attribFaction, t);
                int bounty = t.Unit != null ? t.Unit.BountyMinerals : 0;
                if (!t.IsSummoned && bounty > 0 && (t.Faction == SquadFaction.Neutral || IsPlanetaryConquestMode))
                {
                    kp.Minerals += bounty;
                    kp.MineralsGathered += bounty;
                }
                if (!t.IsSummoned && !IsOver) GrantKillXp(attribFaction, t);
            }
            // Fix Bug #3: trabalhador morto a caminho da obra devolve o custo pago antecipadamente
            if (t.IsWorker)
            {
                if (t.Order.Type == SquadOrderType.Build) RefundBuildOrder(t.Faction, t.Order);
                foreach (var q in t.Queue) if (q.Type == SquadOrderType.Build) RefundBuildOrder(t.Faction, q);
                t.Queue.Clear();
            }
            if (t.IsHero)
            {
                t.HeroDead = true;
                t.ReviveTimer = SquadCombatRules.HeroReviveSeconds(t.Level);
                t.Queue.Clear(); t.Order = new SquadOrder(); t.TargetId = 0; t.Velocity = Vec2.Zero;
                ClearStatusOnHeroDeath(t);
                return;
            }
            if (t.IsBuilding)
            {
                Grid.Release(t.Id);
                RemoveLastKnownBuilding(t.Id);
                _repairMinAccumByEntity.Remove(t.Id);
                _repairMetAccumByEntity.Remove(t.Id);
                foreach (var item in t.Production)
                {
                    if (item.IsUpgrade) Player(t.Faction).ResearchInProgress.Remove(item.Id);
                    else if (t.Faction == HumanFaction && TerraNovaTutorial != null)
                    {
                        var u = SquadCatalog.Unit(item.Id);
                        if (u != null && u.Role == SquadUnitRole.Worker) TerraNovaTutorial.NotifyMinerCancelled();
                    }
                }
                t.Production.Clear();
                if (t.IsPrimaryCitadel && !_everCompletedPrimaryCitadel[(int)t.Faction])
                    _everHadPrimaryCitadel[(int)t.Faction] = false;
            }
            RemoveNonHeroEntity(t, killer);
            if (t.IsBuilding && t.Building != null)
            {
                SquadStructureUpgradeTimerRules.OnBranchBuildingRemoved(this, t.Faction, t.Building.StructureBranch, t.Id);
                RequestVictoryCheck();
            }
        }

        private void GrantKillXp(SquadFaction f, SquadEntity victim)
        {
            int baseXp = victim.IsHero ? 100 * victim.Level : victim.Unit != null ? victim.Unit.XpValue : victim.Building != null ? victim.Building.XpValue : 0;
            if (baseXp <= 0) return;
            var heroes = new List<SquadEntity>();
            foreach (var e in Entities)
                if (e.IsHero && e.Alive && e.Faction == f && Vec2.Distance(e.Pos, victim.Pos) <= SquadCombatRules.HeroXpShareRadius) heroes.Add(e);
            if (heroes.Count == 0) return;
            int victimLevel = victim.IsHero ? victim.Level : victim.Unit != null ? victim.Unit.Level : 1;
            foreach (var h in heroes)
            {
                int xp = SquadCombatRules.XpForKill(baseXp, victimLevel, h.Level, victim.IsCreep) / heroes.Count;
                AddHeroXp(h, Math.Max(1, xp));
            }
        }

        public void AddHeroXp(SquadEntity h, int xp)
        {
            if (h == null || !h.IsHero) return;
            h.Xp += xp;
            int lvl = SquadCombatRules.LevelForXp(h.Xp);
            if (lvl > h.Level)
            {
                h.Level = lvl;
                RefreshHeroStats(h, false);
                h.Hp = Math.Min(h.MaxHp, h.Hp + h.MaxHp * 0.25f);
                Emit(new SquadEvent { Type = SquadEventType.LevelUp, SourceId = h.Id, Amount = lvl, Point = h.Pos, Faction = h.Faction, Text = h.NamePt });
            }
        }

        // ── Alvos ───────────────────────────────────────────────────────

        public float DistanceEdge(SquadEntity a, SquadEntity b) => Math.Max(0f, Vec2.Distance(a.Pos, b.Pos) - a.Radius - b.Radius);

        private bool IsValidAutoTarget(SquadEntity e, SquadEntity t)
        {
            if (t == null || !t.Alive || t.IsResource || !AreEnemies(e.Faction, t.Faction)) return false;
            if (!IsVisibleTo(e.Faction, t)) return false;
            if (!CanHitDomain(e, t)) return false;
            if (t.IsCreep && !e.IsCreep && e.Order.Type != SquadOrderType.Attack && t.TargetId == 0 && !(e.Order.Type == SquadOrderType.AttackMove)) return false;
            return true;
        }

        /// <summary>Prioridade por função (<see cref="SquadUnitAutocastAi.ScoreTargetForRole(SquadBattleSim, SquadEntity, SquadEntity)"/>), respeitando Taunt, Cloak/Detector e domínio Ar/Solo.</summary>
        private SquadEntity AcquireTarget(SquadEntity e, float range)
        {
            if (e.TauntTimer > 0f && e.TauntTargetId != 0 && !e.IsHero && (e.Tags & SquadUnitTags.Heroic) == 0)
            {
                var taunter = GetAlive(e.TauntTargetId);
                if (taunter != null && IsValidAutoTarget(e, taunter) && DistanceEdge(e, taunter) <= Math.Max(range, 8.5f))
                    return taunter;
            }
            SquadEntity best = null;
            float bestScore = -9999f;
            foreach (var t in Entities)
            {
                if (!IsValidAutoTarget(e, t)) continue;
                float d = DistanceEdge(e, t);
                if (d > range) continue;
                float score = SquadUnitAutocastAi.ScoreTargetForRole(this, e, t);
                if (score <= -9999f) continue;
                if (score > bestScore) { bestScore = score; best = t; }
            }
            return best;
        }

        private void Face(SquadEntity e, Vec2 p)
        {
            var d = p - e.Pos;
            if (d.SqrLength > 0.0001f) e.FacingDeg = (float)(Math.Atan2(d.X, d.Z) * 180.0 / Math.PI);
        }

        // ── Movimento ───────────────────────────────────────────────────

        private void UpdateBuildStuckTimer(SquadEntity e, float dt)
        {
            if (e.Order.Type != SquadOrderType.Build)
            {
                if (e.BuildStuckTimer != 0f || _buildProgressAnchor.ContainsKey(e.Id))
                {
                    e.BuildStuckTimer = 0f;
                    _buildProgressAnchor.Remove(e.Id);
                    _buildProgressTime.Remove(e.Id);
                }
                return;
            }
            if (!_buildProgressAnchor.TryGetValue(e.Id, out Vec2 anchor) || Vec2.Distance(e.Pos, anchor) > 0.25f)
            {
                _buildProgressAnchor[e.Id] = e.Pos;
                _buildProgressTime[e.Id] = 0f;
                e.BuildStuckTimer = 0f;
            }
            else
            {
                float stalled = (_buildProgressTime.TryGetValue(e.Id, out float prev) ? prev : 0f) + dt;
                _buildProgressTime[e.Id] = stalled;
                e.BuildStuckTimer = stalled;
            }
        }

        private void RecordUnreachableGoalAttempt(SquadEntity e, Vec2 goal, float dt, bool chasing)
        {
            e.RepathTimer = PathRetryBackoffSeconds;
            int retries = 1;
            if (_lastUnreachableGoal.TryGetValue(e.Id, out Vec2 prevBadGoal)
                && Vec2.Distance(prevBadGoal, goal) <= 1.0f
                && _unreachableGoalRetries.TryGetValue(e.Id, out int prevRetries))
            {
                retries = prevRetries + 1;
            }
            _lastUnreachableGoal[e.Id] = goal;
            _unreachableGoalRetries[e.Id] = retries;
            e.Path.Clear();
            e.Velocity = Vec2.Zero;
            UpdateBuildStuckTimer(e, dt);
            if (retries < MaxUnreachableGoalRetries) return;

            _unreachableGoalRetries.Remove(e.Id);
            _lastUnreachableGoal.Remove(e.Id);
            _moveStuckState.Remove(e.Id);
            if (chasing)
            {
                e.TargetId = 0;
                if (e.Order.Type == SquadOrderType.Attack)
                    CompleteOrder(e);
            }
            else if (e.Order.Type == SquadOrderType.Build)
            {
                RefundBuildOrder(e.Faction, e.Order);
                Alert(e.Faction, SquadCommandResultText.Pt(SquadCommandResult.InvalidPlacement), e.Order.Point);
                e.Order = new SquadOrder();
                CompleteOrder(e);
            }
            else if (e.Order.Type == SquadOrderType.LanePush)
            {
                e.TargetId = 0;
                var wps = SquadLaneWaveSystem.GetWaypoints(ActiveMap, e.Order.Lane == SquadLaneId.All ? SquadLaneId.Mid : e.Order.Lane, e.Faction);
                if (wps != null && e.LaneWaypointIndex < wps.Length - 1)
                {
                    e.LaneWaypointIndex++;
                    e.Path.Clear();
                    e.PathIndex = 0;
                    e.RepathTimer = 0f;
                    e.StuckTimer = 0f;
                }
                else
                {
                    var foe = AcquireTarget(e, 32f);
                    if (foe != null)
                    {
                        e.TargetId = foe.Id;
                        e.Path.Clear();
                    }
                    else
                    {
                        CompleteOrder(e);
                    }
                }
            }
            else
            {
                e.Leashing = false;
                if (e.Order.Type == SquadOrderType.Patrol)
                    e.Order = new SquadOrder();
                CompleteOrder(e);
            }
        }

        /// <summary>Segue o caminho A* (ou linha direta se for nave aérea) até <paramref name="goal"/>. Retorna true ao chegar.</summary>
        private bool MoveTowards(SquadEntity e, Vec2 goal, float arriveRadius, float dt, bool chasing = false)
        {
            if (e.SiegeModeActive || e.EnsnareTimer > 0f) { e.Velocity = Vec2.Zero; UpdateBuildStuckTimer(e, dt); return false; }
            float distGoal = Vec2.Distance(e.Pos, goal);
            if (distGoal <= arriveRadius)
            {
                e.Velocity = Vec2.Zero;
                e.BuildStuckTimer = 0f;
                _buildProgressAnchor.Remove(e.Id);
                _buildProgressTime.Remove(e.Id);
                _unreachableGoalRetries.Remove(e.Id);
                _lastUnreachableGoal.Remove(e.Id);
                _moveStuckState.Remove(e.Id);
                return true;
            }

            // Naves aéreas, drones e naves cósmicas (camada != Ground) sobrevoam cordilheiras e construções diretamente!
            if (e.IsEffectivelyFlying)
            {
                _unreachableGoalRetries.Remove(e.Id);
                _lastUnreachableGoal.Remove(e.Id);
                _moveStuckState.Remove(e.Id);
                float fSpeed = MoveSpeedOf(e);
                var toF = goal - e.Pos;
                var dirF = toF * (1f / Math.Max(0.0001f, distGoal));
                var stepF = dirF * Math.Min(distGoal, fSpeed * dt);
                var nextF = ClampToWorld(e.Pos + stepF);
                e.Velocity = (nextF - e.Pos) * (1f / dt);
                e.Pos = nextF;
                Face(e, e.Pos + dirF);
                e.StuckTimer = 0f;
                UpdateBuildStuckTimer(e, dt);
                return Vec2.Distance(e.Pos, goal) <= arriveRadius;
            }

            e.RepathTimer -= dt;
            bool goalMoved = Vec2.Distance(e.PathGoal, goal) > (chasing ? 1.5f : 0.6f);
            bool pathExhausted = e.Path.Count > 0 && e.PathIndex >= e.Path.Count;
            bool needPath = goalMoved || e.RepathTimer <= 0f || pathExhausted;
            if (needPath)
            {
                e.Path = Grid.FindPath(e.Pos, goal, 12000, e.Radius);
                e.PathIndex = 0; e.PathGoal = goal; e.RepathTimer = chasing ? 0.8f : 3f;
                if (e.Path.Count == 0)
                {
                    RecordUnreachableGoalAttempt(e, goal, dt, chasing);
                    return false;
                }
                if (Vec2.Distance(e.Path[e.Path.Count - 1], goal) <= Math.Max(arriveRadius, SquadGrid.TileSize * 1.25f))
                {
                    _unreachableGoalRetries.Remove(e.Id);
                    _lastUnreachableGoal.Remove(e.Id);
                }
            }
            if (e.Path.Count == 0 || e.PathIndex >= e.Path.Count)
            {
                e.Velocity = Vec2.Zero;
                UpdateBuildStuckTimer(e, dt);
                return false;
            }
            var wp = e.Path[e.PathIndex];
            bool last = e.PathIndex == e.Path.Count - 1;
            bool isPartialUnreachable = last && Vec2.Distance(wp, goal) > Math.Max(arriveRadius, SquadGrid.TileSize * 1.25f);
            if (last && !isPartialUnreachable) wp = Grid.IsWalkableWorld(goal) ? goal : wp;
            float speed = MoveSpeedOf(e);
            var to = wp - e.Pos;
            float dist = to.Length;
            if (dist < 0.55f && !last) { e.PathIndex++; UpdateBuildStuckTimer(e, dt); return false; }
            if (isPartialUnreachable && dist <= Math.Max(0.8f, arriveRadius))
            {
                if (e.RepathTimer > PathRetryBackoffSeconds) e.RepathTimer = PathRetryBackoffSeconds;
                if (e.RepathTimer <= dt)
                {
                    RecordUnreachableGoalAttempt(e, goal, dt, chasing);
                }
                else
                {
                    e.Velocity = Vec2.Zero;
                    UpdateBuildStuckTimer(e, dt);
                }
                return false;
            }
            var dir = to * (1f / Math.Max(0.0001f, dist));
            var step = dir * Math.Min(dist, speed * dt);
            var next = e.Pos + step;
            if (!Grid.IsWalkableWorld(next))
            {
                // desliza nos eixos
                var nx = new Vec2(next.X, e.Pos.Z); var nz = new Vec2(e.Pos.X, next.Z);
                if (Grid.IsWalkableWorld(nx)) next = nx; else if (Grid.IsWalkableWorld(nz)) next = nz; else { e.RepathTimer = PathRetryBackoffSeconds; next = e.Pos; }
            }
            var moved = next - e.Pos;
            e.Velocity = moved * (1f / dt);
            e.Pos = next;
            Face(e, e.Pos + dir);
            UpdateBuildStuckTimer(e, dt);
            float anchorThresh = Math.Max(0.25f, Math.Min(0.45f, speed * 0.25f));
            bool advancedFromAnchor = !_moveStuckState.TryGetValue(e.Id, out var stuckState)
                || Vec2.Distance(stuckState.Goal, goal) > 1.0f
                || Vec2.Distance(e.Pos, stuckState.Anchor) > anchorThresh;
            if (advancedFromAnchor)
            {
                _moveStuckState[e.Id] = (e.Pos, goal);
                e.StuckTimer = 0f;
            }
            else
            {
                e.StuckTimer += dt;
                if (e.StuckTimer > 1.2f)
                {
                    e.StuckTimer = 0f;
                    _moveStuckState.Remove(e.Id);
                    if (distGoal < arriveRadius + 1.6f) { e.Velocity = Vec2.Zero; return true; }
                    RecordUnreachableGoalAttempt(e, goal, dt, chasing);
                }
            }
            if (last && Vec2.Distance(e.Pos, goal) <= arriveRadius)
            {
                e.Velocity = Vec2.Zero;
                _moveStuckState.Remove(e.Id);
                return true;
            }
            return false;
        }

        private static long SeparationCellKey(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;

        /// <summary>Separação suave com hash espacial entre unidades da mesma camada, validando folga radial contra obstáculos.</summary>
        private void ResolveSeparation(float dt)
        {
            if (IsOver) return;
            _sepUnitsScratch.Clear();
            foreach (var kv in _sepBuckets)
            {
                kv.Value.Clear();
                _sepBucketPool.Add(kv.Value);
            }
            _sepBuckets.Clear();

            int n = Entities.Count;
            for (int i = 0; i < n; i++)
            {
                var u = Entities[i];
                if (!u.IsUnitLike || !u.Alive) continue;
                _sepUnitsScratch.Add(u);
                int cx = (int)Math.Floor(u.Pos.X / SeparationCellSize);
                int cz = (int)Math.Floor(u.Pos.Z / SeparationCellSize);
                long key = SeparationCellKey(cx, cz);
                if (!_sepBuckets.TryGetValue(key, out var bucket))
                {
                    int last = _sepBucketPool.Count - 1;
                    if (last >= 0) { bucket = _sepBucketPool[last]; _sepBucketPool.RemoveAt(last); }
                    else bucket = new List<SquadEntity>(8);
                    _sepBuckets[key] = bucket;
                }
                bucket.Add(u);
            }

            int unitCount = _sepUnitsScratch.Count;
            for (int i = 0; i < unitCount; i++)
            {
                var a = _sepUnitsScratch[i];
                int cx = (int)Math.Floor(a.Pos.X / SeparationCellSize);
                int cz = (int)Math.Floor(a.Pos.Z / SeparationCellSize);
                for (int dz = -1; dz <= 1; dz++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        if (!_sepBuckets.TryGetValue(SeparationCellKey(cx + dx, cz + dz), out var bucket)) continue;
                        for (int k = 0; k < bucket.Count; k++)
                        {
                            var b = bucket[k];
                            if (b.Id <= a.Id) continue;
                            if (a.EffectiveAltitudeLayer != b.EffectiveAltitudeLayer) continue;
                            float min = a.Radius + b.Radius;
                            var d = b.Pos - a.Pos;
                            float sq = d.SqrLength;
                            if (sq >= min * min) continue;
                            float dist = (float)Math.Sqrt(sq);
                            Vec2 dir = dist > 1e-4f ? d * (1f / dist) : new Vec2(((a.Id * 7 + b.Id) % 2 == 0) ? 1f : -1f, 0.3f).Normalized;
                            float push = (min - dist) * 0.5f;
                            bool aImmobile = a.Order.Type == SquadOrderType.Hold || a.SiegeModeActive || a.EnsnareTimer > 0f;
                            bool bImmobile = b.Order.Type == SquadOrderType.Hold || b.SiegeModeActive || b.EnsnareTimer > 0f;
                            if (aImmobile && bImmobile) continue;
                            float wa, wb;
                            if (aImmobile) { wa = 0f; wb = 1f; }
                            else if (bImmobile) { wa = 1f; wb = 0f; }
                            else
                            {
                                bool aStill = a.Velocity.SqrLength < 0.01f, bStill = b.Velocity.SqrLength < 0.01f;
                                wa = aStill && !bStill ? 0.3f : !aStill && bStill ? 0.7f : 0.5f;
                                wb = 1f - wa;
                            }
                            var na = a.Pos - dir * (push * 2f * wa);
                            var nb = b.Pos + dir * (push * 2f * wb);
                            if (a.IsEffectivelyFlying) a.Pos = ClampToWorld(na);
                            else if (Grid.IsCircleWalkable(na, a.Radius)) a.Pos = na;
                            if (b.IsEffectivelyFlying) b.Pos = ClampToWorld(nb);
                            else if (Grid.IsCircleWalkable(nb, b.Radius)) b.Pos = nb;
                        }
                    }
                }
            }
        }

        // ── Trabalhadores (Coleta estilo Warcraft) ──────────────────────

        public SquadEntity NearestResource(Vec2 from, PlanetResourceType type, float maxDist)
        {
            SquadEntity best = null; float bd = maxDist;
            foreach (var e in Entities)
                if (e.IsResource && e.Alive && e.ResourceType == type) { float d = Vec2.Distance(from, e.Pos); if (d < bd) { bd = d; best = e; } }
            return best;
        }

        private SquadEntity NearestAnyResource(Vec2 from, float maxDist)
        {
            SquadEntity best = null; float bd = maxDist;
            foreach (var e in Entities)
                if (e.IsResource && e.Alive) { float d = Vec2.Distance(from, e.Pos); if (d < bd) { bd = d; best = e; } }
            return best;
        }

        private SquadEntity NearestVisibleResource(SquadFaction faction, Vec2 from, PlanetResourceType type, float maxDist)
        {
            SquadEntity best = null; float bd = maxDist;
            foreach (var e in Entities)
                if (e.IsResource && e.Alive && e.ResourceType == type && (!FogEnabled || IsVisibleTo(faction, e)))
                {
                    float d = Vec2.Distance(from, e.Pos);
                    if (d < bd) { bd = d; best = e; }
                }
            return best;
        }

        private SquadEntity NearestAnyVisibleResource(SquadFaction faction, Vec2 from, float maxDist)
        {
            SquadEntity best = null; float bd = maxDist;
            foreach (var e in Entities)
                if (e.IsResource && e.Alive && (!FogEnabled || IsVisibleTo(faction, e)))
                {
                    float d = Vec2.Distance(from, e.Pos);
                    if (d < bd) { bd = d; best = e; }
                }
            return best;
        }

        private SquadEntity FindAutoResumeResource(SquadEntity w, float maxDist = 14f, Vec2? fallbackOrigin = null)
        {
            int lastId = w.LastGatherResourceId != 0 ? w.LastGatherResourceId : w.LastGatherNodeId;
            var back = GetAlive(lastId);
            if (back != null && back.IsResource) return back;
            Vec2 origin = w.HasLastGatherPos ? w.LastGatherPos : w.Pos;
            var typed = NearestResource(origin, w.LastGatherType, maxDist);
            if (typed != null) return typed;
            var anyOrigin = NearestAnyResource(origin, maxDist);
            if (anyOrigin != null) return anyOrigin;
            var nearWorker = NearestAnyResource(w.Pos, maxDist);
            if (nearWorker != null) return nearWorker;
            return fallbackOrigin.HasValue ? NearestAnyResource(fallbackOrigin.Value, maxDist) : null;
        }

        public SquadEntity NearestDropoff(SquadFaction f, Vec2 from)
        {
            SquadEntity best = null; float bd = float.MaxValue;
            foreach (var e in Entities)
                if (e.Faction == f && e.IsCompleteBuilding && e.Building.IsDropoff) { float d = Vec2.Distance(from, e.Pos); if (d < bd) { bd = d; best = e; } }
            return best;
        }

        private int CarryCapacity(SquadEntity w, PlanetResourceType type)
        {
            var p = Player(w.Faction);
            int bonus = p.SumEffect(SquadUpgradeEffect.WorkerCarry)
                + SquadStructureUpgradeRules.HarvesterCarryBonus(p.GetStructureLevel(SquadStructureBranch.MineRefinery));
            int baseCap = type == PlanetResourceType.Metals ? BaseCarryMetals : type == PlanetResourceType.OrganicMatter ? BaseCarryOrganic : BaseCarryMinerals;
            int cap = baseCap + (type == PlanetResourceType.Metals ? bonus / 2 : bonus);
            if (w.DefId == SquadConquestCatalog.ExpWorkerGolem || w.DefId == SquadConquestCatalog.VoidWorkerGolem)
                cap = (int)Math.Round(cap * 1.5f);
            return cap;
        }

        private void TickWorker(SquadEntity w, float dt)
        {
            bool returning = w.Order.Type == SquadOrderType.ReturnCargo || (w.Carry > 0 && w.GatherTimer <= 0f && (w.Carry >= CarryCapacity(w, w.CarryType) || GetAlive(w.GatherNodeId) == null));
            if (returning)
            {
                int resumeId = w.LastGatherResourceId != 0 ? w.LastGatherResourceId : w.LastGatherNodeId;
                if (w.Carry <= 0)
                {
                    var resumeCand = resumeId != 0 ? GetAlive(resumeId) : null;
                    var resume = (resumeCand != null && resumeCand.IsResource) ? resumeCand : FindAutoResumeResource(w, 28f);
                    if (resume != null) BeginOrder(w, SquadOrder.Gather(resume.Id));
                    else CompleteOrder(w);
                    return;
                }
                var drop = NearestDropoff(w.Faction, w.Pos);
                if (drop == null) { w.Velocity = Vec2.Zero; w.Path.Clear(); CompleteOrder(w); return; }
                if (DistanceEdge(w, drop) <= 0.9f || MoveTowards(w, drop.Pos, w.Radius + drop.Radius + 0.6f, dt))
                {
                    var p = Player(w.Faction);
                    float upkeep = SquadCombatRules.UpkeepMultiplier(GetSupplyUsed(w.Faction), UpkeepEnabled);
                    int amount = w.Carry <= 0 ? 0 : Math.Max(1, (int)Math.Round(w.Carry * p.IncomeMultiplier * GetPassiveIncomeBonusMultiplier(w.Faction) * upkeep));
                    string resKind;
                    if (w.CarryType == PlanetResourceType.Metals) { p.Metals += amount; p.MetalsGathered += amount; resKind = "metals"; }
                    else if (w.CarryType == PlanetResourceType.OrganicMatter) { p.Organic += amount; p.OrganicGathered += amount; resKind = "organic"; }
                    else { p.Minerals += amount; p.MineralsGathered += amount; resKind = "minerals"; }
                    if (w.Faction == HumanFaction) TerraNovaTutorial?.NotifyResourceDelivered(w.CarryType, amount);
                    Emit(new SquadEvent { Type = SquadEventType.ResourceDelivered, SourceId = w.Id, TargetId = drop.Id, Amount = amount, Faction = w.Faction, Point = drop.Pos, Text = resKind });
                    w.Carry = 0;
                    int back = w.GatherNodeId != 0 ? w.GatherNodeId : resumeId;
                    if (w.Order.Type == SquadOrderType.ReturnCargo)
                    {
                        var backCand = back != 0 ? GetAlive(back) : null;
                        var resume = (backCand != null && backCand.IsResource) ? backCand : FindAutoResumeResource(w, 28f);
                        if (resume != null) BeginOrder(w, SquadOrder.Gather(resume.Id));
                        else CompleteOrder(w);
                    }
                    else w.Path.Clear();
                }
                return;
            }

            var node = GetAlive(w.GatherNodeId);
            if (node == null || !node.IsResource)
            {
                var refill = FindAutoResumeResource(w, 28f);
                if (refill == null) { if (w.Carry > 0) BeginOrder(w, SquadOrder.Return()); else CompleteOrder(w); return; }
                w.GatherNodeId = refill.Id; w.Order.TargetId = refill.Id; node = refill;
            }
            w.LastGatherNodeId = node.Id;
            w.LastGatherResourceId = node.Id;
            w.LastGatherPos = node.Pos;
            w.LastGatherType = node.ResourceType;
            w.HasLastGatherPos = true;
            if (DistanceEdge(w, node) > 0.8f)
            {
                w.GatherTimer = 0f;
                MoveTowards(w, node.Pos, w.Radius + node.Radius + 0.5f, dt);
                return;
            }
            w.Velocity = Vec2.Zero;
            Face(w, node.Pos);
            if (w.Carry > 0 && w.CarryType != node.ResourceType) { BeginOrder(w, SquadOrder.Return()); return; }
            var wp = Player(w.Faction);
            float gatherSpeedMult = SquadStructureUpgradeRules.HarvesterSpeedMultiplier(wp.GetStructureLevel(SquadStructureBranch.MineRefinery))
                * (1f + 0.10f * wp.SumEffect(SquadUpgradeEffect.WorkerCarry)); // +20% velocidade de mineração por nível
            w.GatherTimer += dt * gatherSpeedMult;
            w.AttackAnimTimer = 0.3f;
            if (w.GatherTimer >= GatherSeconds)
            {
                w.GatherTimer = 0f;
                int cap = CarryCapacity(w, node.ResourceType);
                int take = Math.Min(cap - w.Carry, node.ResourceAmount);
                node.ResourceAmount -= take;
                w.Carry += take; w.CarryType = node.ResourceType;
                if (node.ResourceAmount <= 0)
                {
                    DepleteResource(node);
                    if (w.Carry >= cap)
                        BeginOrder(w, SquadOrder.Return());
                    else
                    {
                        var nextNode = FindAutoResumeResource(w, 28f);
                        if (nextNode != null)
                        {
                            w.GatherNodeId = nextNode.Id;
                            w.Order.TargetId = nextNode.Id;
                        }
                        else if (w.Carry > 0)
                            BeginOrder(w, SquadOrder.Return());
                        else
                            CompleteOrder(w);
                    }
                }
            }
        }

        private void DepleteResource(SquadEntity node)
        {
            if (node == null || !node.IsResource) return;
            node.ResourceAmount = 0;
            Grid.Release(node.Id);
            Emit(new SquadEvent { Type = SquadEventType.Died, SourceId = node.Id, Point = node.Pos, Faction = SquadFaction.Neutral });
            Entities.Remove(node);
            _byId.Remove(node.Id);
            EvaluateTerraNovaTutorialStep2Fallback();
        }

        private void EvaluateTerraNovaTutorialStep2Fallback()
        {
            if (TerraNovaTutorial == null || TerraNovaTutorial.Step != TerraNovaTutorialStep.Step2_BuildMinersAndGather)
                return;
            bool hasMin = false, hasMet = false, hasOrg = false;
            for (int i = 0; i < Entities.Count; i++)
            {
                var res = Entities[i];
                if (!res.Alive || !res.IsResource) continue;
                if (res.ResourceType == PlanetResourceType.Minerals) hasMin = true;
                else if (res.ResourceType == PlanetResourceType.Metals) hasMet = true;
                else if (res.ResourceType == PlanetResourceType.OrganicMatter) hasOrg = true;
            }
            var hp = Player(HumanFaction);
            var wDef = SquadCatalog.Unit(SquadCatalog.WorkerOf(HumanFaction));
            int wSupply = wDef != null ? wDef.Supply : 1;
            bool minerCapReached = hp.SupplyCap >= SquadCatalog.MaxSupply && hp.SupplyUsed + wSupply > hp.SupplyCap;
            TerraNovaTutorial.TryAdvanceStep2Fallback(hasMin, hasMet, hasOrg, minerCapReached);
        }

        private void TickBuildOrder(SquadEntity w, float dt)
        {
            var d = SquadCatalog.Building(w.Order.BuildingId);
            if (d == null) { CompleteOrder(w); return; }
            float reach = d.FootprintTiles * SquadGrid.TileSize * 0.5f + w.Radius + 0.8f;
            bool siteFree = Grid.CanPlace(w.Order.Point, d.FootprintTiles, null) && !TooCloseToMineralLine(d, w.Order.Point);
            // Fix Bug #2: usa BuildStuckTimer contínuo (ancora rolante > 0.25m, não zerado por oscilação!)
            if (siteFree && Vec2.Distance(w.Pos, w.Order.Point) > reach && w.BuildStuckTimer > 6f)
            {
                siteFree = false;
            }
            if (siteFree && Vec2.Distance(w.Pos, w.Order.Point) > reach)
            {
                var target = Grid.NearestWalkable(w.Order.Point + (w.Pos - w.Order.Point).Normalized * (reach - 0.5f));
                bool arrived = MoveTowards(w, target, 0.6f, dt);
                float distToSite = Vec2.Distance(w.Pos, w.Order.Point);
                if (!arrived && distToSite > reach) return;
                if (distToSite > reach + 0.75f) return;
            }
            w.BuildStuckTimer = 0f;
            _buildProgressAnchor.Remove(w.Id);
            _buildProgressTime.Remove(w.Id);
            bool ok = siteFree && Grid.CanPlace(w.Order.Point, d.FootprintTiles, null) && !TooCloseToMineralLine(d, w.Order.Point) && !BlockedByForeignUnits(w.Faction, w.Order.Point, d.FootprintTiles) && HasCompleted(w.Faction, d.RequiresBuilding);
            var order = w.Order;
            if (!ok)
            {
                RefundBuildOrder(w.Faction, order);
                Alert(w.Faction, SquadCommandResultText.Pt(SquadCommandResult.InvalidPlacement), order.Point);
                w.Order = new SquadOrder();
                CompleteOrder(w);
                return;
            }
            PlaceBuilding(order.BuildingId, w.Faction, order.Point, complete: false);
            w.Order = new SquadOrder();
            if (w.Queue.Count > 0) CompleteOrder(w);
            else
            {
                var back = FindAutoResumeResource(w, 14f, order.Point);
                BeginOrder(w, back != null ? SquadOrder.Gather(back.Id) : new SquadOrder());
            }
        }

        private void TickRepair(SquadEntity w, float dt)
        {
            if (!w.IsWorker) { CompleteOrder(w); return; }
            var b = GetAlive(w.Order.TargetId);
            if (b == null || !b.IsBuilding || b.Building == null || b.Faction != w.Faction)
            {
                FinishRepairAndResume(w);
                return;
            }
            if (!b.UnderConstruction && b.Hp >= b.MaxHp - 0.01f)
            {
                b.Hp = b.MaxHp;
                _lastRepairNoResAlertTime.Remove(b.Id);
                FinishRepairAndResume(w);
                return;
            }

            float half = b.Footprint * SquadGrid.TileSize * 0.5f;
            float dx = Math.Max(0f, Math.Abs(w.Pos.X - b.Pos.X) - half);
            float dz = Math.Max(0f, Math.Abs(w.Pos.Z - b.Pos.Z) - half);
            float distToFootprint = (float)Math.Sqrt(dx * dx + dz * dz);
            float repairReach = w.Radius + 1.25f;

            if (distToFootprint > repairReach)
            {
                var dir = (w.Pos - b.Pos).Normalized;
                if (dir.SqrLength < 0.01f) dir = new Vec2(1f, 0f);
                Vec2 edge = Grid.NearestWalkable(b.Pos + dir * (b.Radius + w.Radius + 0.25f));
                bool arrived = MoveTowards(w, edge, 0.45f, dt);
                dx = Math.Max(0f, Math.Abs(w.Pos.X - b.Pos.X) - half);
                dz = Math.Max(0f, Math.Abs(w.Pos.Z - b.Pos.Z) - half);
                distToFootprint = (float)Math.Sqrt(dx * dx + dz * dz);
                if (!arrived && distToFootprint > repairReach) return;
                if (distToFootprint > repairReach + 0.75f) return;
            }

            w.Velocity = Vec2.Zero;
            Face(w, b.Pos);
            w.AttackAnimTimer = 0.3f;

            if (b.UnderConstruction)
            {
                float rawStep = (dt * 0.5f) / Math.Max(1f, b.Building.BuildSeconds);
                float step = Math.Min(rawStep, Math.Max(0f, 1f - b.BuildProgress));
                b.BuildProgress = Math.Min(1f, b.BuildProgress + step);
                b.Hp = Math.Min(b.MaxHp, b.Hp + b.MaxHp * 0.9f * step);
                if (b.BuildProgress >= 1f)
                {
                    b.Hp = Math.Max(1f, Math.Min(b.MaxHp, b.Hp));
                    b.UnderConstruction = false;
                    OnBuildingCompleted(b);
                    FinishRepairAndResume(w);
                }
                return;
            }

            const float repairTotalCostRatio = 0.35f;
            var p = Player(w.Faction);
            float repairRate = Math.Max(18f, b.MaxHp / Math.Max(12f, b.Building.BuildSeconds));
            float healWanted = Math.Min(b.MaxHp - b.Hp, repairRate * dt);
            float hpFrac = healWanted / Math.Max(1f, b.MaxHp);
            float minCostF = b.Building.CostMinerals * repairTotalCostRatio * hpFrac;
            float metCostF = b.Building.CostMetals * repairTotalCostRatio * hpFrac;

            if (b.Building.CostMinerals > 0 && p.Minerals <= 0)
            {
                EmitRepairOutOfResourceAlert(w.Faction, b, SquadCommandResult.NotEnoughMinerals);
                FinishRepairAndResume(w);
                return;
            }
            if (b.Building.CostMetals > 0 && p.Metals <= 0)
            {
                EmitRepairOutOfResourceAlert(w.Faction, b, SquadCommandResult.NotEnoughMetals);
                FinishRepairAndResume(w);
                return;
            }

            _repairMinAccumByEntity.TryGetValue(b.Id, out float prevMinAcc);
            _repairMetAccumByEntity.TryGetValue(b.Id, out float prevMetAcc);
            float affordFrac = 1f;
            bool minClamped = false;
            bool metClamped = false;
            if (minCostF > 1e-6f && (int)Math.Floor(prevMinAcc + minCostF) > p.Minerals)
            {
                affordFrac = Math.Min(affordFrac, Math.Max(0f, (p.Minerals - prevMinAcc) / minCostF));
                minClamped = true;
            }
            if (metCostF > 1e-6f && (int)Math.Floor(prevMetAcc + metCostF) > p.Metals)
            {
                affordFrac = Math.Min(affordFrac, Math.Max(0f, (p.Metals - prevMetAcc) / metCostF));
                metClamped = true;
            }

            float actualHeal = healWanted * affordFrac;
            float minAcc = prevMinAcc + minCostF * affordFrac;
            float metAcc = prevMetAcc + metCostF * affordFrac;
            if (minAcc >= 1f)
            {
                int spend = Math.Min(p.Minerals, (int)Math.Floor(minAcc));
                p.Minerals -= spend;
                minAcc -= spend;
            }
            if (metAcc >= 1f)
            {
                int spend = Math.Min(p.Metals, (int)Math.Floor(metAcc));
                p.Metals -= spend;
                metAcc -= spend;
            }
            _repairMinAccumByEntity[b.Id] = minAcc;
            _repairMetAccumByEntity[b.Id] = metAcc;

            b.Hp = Math.Min(b.MaxHp, b.Hp + actualHeal);
            if (b.Hp >= b.MaxHp - 0.01f && !minClamped && !metClamped)
            {
                b.Hp = b.MaxHp;
                _repairMinAccumByEntity.Remove(b.Id);
                _repairMetAccumByEntity.Remove(b.Id);
                _lastRepairNoResAlertTime.Remove(b.Id);
                FinishRepairAndResume(w);
            }
            else if (minClamped || metClamped)
            {
                EmitRepairOutOfResourceAlert(w.Faction, b, minClamped ? SquadCommandResult.NotEnoughMinerals : SquadCommandResult.NotEnoughMetals);
                FinishRepairAndResume(w);
            }
        }

        private void EmitRepairOutOfResourceAlert(SquadFaction faction, SquadEntity building, SquadCommandResult reason)
        {
            if (!_lastRepairNoResAlertTime.TryGetValue(building.Id, out float lastAt) || Time - lastAt >= 5f)
            {
                _lastRepairNoResAlertTime[building.Id] = Time;
                Alert(faction, SquadCommandResultText.Pt(reason), building.Pos);
            }
        }

        private void OnBuildingCompleted(SquadEntity b)
        {
            if (b == null) return;
            if (b.IsPrimaryCitadel) _everCompletedPrimaryCitadel[(int)b.Faction] = true;
            _detectorCacheDirty = true;
            _repairMinAccumByEntity.Remove(b.Id);
            _repairMetAccumByEntity.Remove(b.Id);
            _lastRepairNoResAlertTime.Remove(b.Id);
            SquadStructureUpgradeTimerRules.SyncEntityUpgradeVisualState(Player(b.Faction), b);
            RecomputeSupply();
            Emit(new SquadEvent { Type = SquadEventType.BuildingComplete, SourceId = b.Id, Point = b.Pos, Faction = b.Faction, Text = b.NamePt });

            if (b.Faction == HumanFaction && TerraNovaTutorial != null && b.Building != null
                && (b.Building.IsMain || b.DefId == SquadCatalog.BarracksOf(b.Faction)))
            {
                TerraNovaTutorial.NotifyBaseEstablished();
            }

            if (b.Building != null && b.Building.IsDropoff)
            {
                for (int i = 0; i < Entities.Count; i++)
                {
                    var w = Entities[i];
                    if (!w.Alive || w.Faction != b.Faction || !w.IsWorker || w.Carry <= 0) continue;
                    if (w.Order.Type == SquadOrderType.None || w.Order.Type == SquadOrderType.Stop || w.Order.Type == SquadOrderType.Hold)
                        BeginOrder(w, SquadOrder.Return());
                }
            }
        }

        private void FinishRepairAndResume(SquadEntity w)
        {
            w.Order = new SquadOrder();
            if (w.Queue.Count > 0) { CompleteOrder(w); return; }
            var back = FindAutoResumeResource(w, 14f);
            BeginOrder(w, back != null ? SquadOrder.Gather(back.Id) : new SquadOrder());
        }

        // ── Habilidades / cura automática ──────────────────────────────

        private void TickCast(SquadEntity h, float dt)
        {
            int slot = h.Order.AbilitySlot;
            bool isHero = h.IsHero && h.Hero != null;
            SquadAbilityDef a = isHero
                ? (slot >= 0 && slot < h.Hero.Abilities.Count ? h.Hero.Abilities[slot] : null)
                : (h.Unit?.UnitAbilities != null && slot >= 0 && slot < h.Unit.UnitAbilities.Length ? h.Unit.UnitAbilities[slot] : null);
            if (a == null) { CompleteOrder(h); return; }

            SquadEntity target = a.NeedsTarget ? GetAlive(h.Order.TargetId) : null;
            if (target == null && !a.NeedsTarget && !a.NeedsPoint && h.Order.TargetId != 0 && (a.Kind == SquadAbilityKind.Heal || a.Kind == SquadAbilityKind.Shield))
            {
                var ally = GetAlive(h.Order.TargetId);
                if (ally != null && ally.Faction == h.Faction && ally.IsUnitLike) target = ally;
            }
            bool allowGroundBlink = a.Kind == SquadAbilityKind.BlinkStrike && h.Order.TargetId == 0;
            if (a.NeedsTarget && !allowGroundBlink && target == null) { CompleteOrder(h); return; }
            if (a.NeedsTarget && !allowGroundBlink && (!FogEnabled || Time > 0.1f || target.IsCurrentlyCloaked) && !IsVisibleTo(h.Faction, target)) { CompleteOrder(h); return; }
            if (a.NeedsTarget && !allowGroundBlink && a.Kind != SquadAbilityKind.GravityPull && !CanHitDomain(h, target)) { CompleteOrder(h); return; }
            Vec2 at = target != null ? target.Pos : (a.NeedsPoint || allowGroundBlink) ? h.Order.Point : h.Pos;
            float range = a.Range + (target != null ? target.Radius : 0f);
            if (a.NeedsTarget || a.NeedsPoint || target != null)
            {
                if (Vec2.Distance(h.Pos, at) > range + h.Radius) { MoveTowards(h, at, range * 0.9f, dt, chasing: target != null); return; }
            }
            h.Velocity = Vec2.Zero;
            Face(h, at);
            BeginDeferredVictoryCheck();
            try
            {
                if (isHero)
                {
                    if (CanCast(h, slot) == SquadCommandResult.Ok) ExecuteCast(h, slot, target, at);
                }
                else
                {
                    if (CanUnitCast(h, slot) == SquadCommandResult.Ok) ExecuteUnitAbility(h, slot, a, target, at);
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
            CompleteOrder(h);
        }

        private static bool HasActiveAutocastHealAbility(SquadEntity e)
        {
            var abs = e?.Unit?.UnitAbilities;
            if (abs == null || abs.Length == 0) return false;
            int count = Math.Min(abs.Length, e.AbilityAutocast.Length);
            for (int i = 0; i < count; i++)
            {
                var ab = abs[i];
                if (ab != null && ab.Kind == SquadAbilityKind.Heal && e.AbilityAutocast[i])
                    return true;
            }
            return false;
        }

        private void TickAutoHeal(SquadEntity c, float dt)
        {
            c.HealTimer -= dt;
            if (c.HealTimer > 0f || c.Mana < c.Unit.HealManaCost) return;
            if (c.Order.Type == SquadOrderType.Move || c.Order.Type == SquadOrderType.Attack
                || c.Order.Type == SquadOrderType.Cast || c.Order.Type == SquadOrderType.Hold)
                return;
            SquadEntity best = null; float worst = 1f;
            foreach (var e in Entities)
            {
                if (e.Faction != c.Faction || !e.IsUnitLike || !e.Alive || e == c && e.Hp01 > 0.6f) continue;
                if (Vec2.Distance(e.Pos, c.Pos) > c.Unit.AttackRange + 1f) continue;
                float h01 = e.Hp01;
                if (e.MaxHp - e.Hp < c.Unit.HealPower * 0.6f) continue;
                if (h01 < worst) { worst = h01; best = e; }
            }
            if (best == null) return;
            int bonusPct = Player(c.Faction).SumEffect(SquadUpgradeEffect.CasterPower);
            float heal = c.Unit.HealPower * (1f + bonusPct / 100f);
            best.Hp = Math.Min(best.MaxHp, best.Hp + heal);
            c.Mana -= c.Unit.HealManaCost;
            c.HealTimer = c.Unit.HealCooldown;
            Emit(new SquadEvent { Type = SquadEventType.Cast, SourceId = c.Id, TargetId = best.Id, Point = best.Pos, Text = "heal", Amount = -1, Faction = c.Faction });
        }

        // ── Criaturas ───────────────────────────────────────────────────

        private void WakeCamp(int campId, int attackerId)
        {
            var camp = Camps.Find(c => c.Id == campId);
            if (camp == null) return;
            foreach (var id in camp.Members)
            {
                var m = GetAlive(id);
                if (m == null || m.Leashing) continue;
                if (m.TargetId == 0) m.TargetId = attackerId;
            }
        }

        private void TickCreepBrain(SquadEntity c)
        {
            var camp = Camps.Find(k => k.Id == c.CampId);
            Vec2 home = camp != null ? camp.Center : c.HomePos;
            if (c.Leashing) { if (c.Order.Type != SquadOrderType.Move) { c.Leashing = false; } return; }
            if (Vec2.Distance(c.Pos, home) > CreepLeashRadius)
            {
                c.TargetId = 0; c.Leashing = true;
                BeginOrder(c, SquadOrder.Move(c.HomePos));
                c.Leashing = true;
                return;
            }
            if (c.TargetId == 0)
            {
                foreach (var e in Entities)
                {
                    if (!e.Alive || !e.IsUnitLike || e.Faction == SquadFaction.Neutral) continue;
                    if (!IsVisibleTo(c.Faction, e) || !CanHitDomain(c, e)) continue;
                    if (Vec2.Distance(e.Pos, home) <= CreepAggroRadius) { WakeCamp(c.CampId, e.Id); break; }
                }
            }
            var t = GetAlive(c.TargetId);
            if (t != null && (!IsVisibleTo(c.Faction, t) || !CanHitDomain(c, t) || Vec2.Distance(t.Pos, home) > CreepLeashRadius + 2f))
            {
                c.TargetId = 0;
                t = null;
            }
            if (t != null && c.CreepLastSwitchTimer <= 0f)
            {
                float curDist = DistanceEdge(c, t);
                if (curDist > AttackRangeOf(c) + 1.5f)
                {
                    SquadEntity closer = null;
                    float closerDist = curDist - 1.5f;
                    foreach (var e in Entities)
                    {
                        if (e == t || !e.Alive || !e.IsUnitLike || e.Faction == SquadFaction.Neutral) continue;
                        if (!IsVisibleTo(c.Faction, e) || !CanHitDomain(c, e)) continue;
                        if (Vec2.Distance(e.Pos, home) > CreepLeashRadius) continue;
                        float d = DistanceEdge(c, e);
                        if (d < closerDist) { closerDist = d; closer = e; }
                    }
                    if (closer != null)
                    {
                        c.TargetId = closer.Id;
                        c.CreepLastSwitchTimer = 1.5f;
                    }
                    else if (Vec2.Distance(c.Pos, home) > CreepLeashRadius * 0.85f)
                    {
                        c.TargetId = 0;
                        BeginOrder(c, SquadOrder.Move(c.HomePos));
                        c.Leashing = true;
                        c.CreepLastSwitchTimer = 1.5f;
                    }
                }
            }
        }

        // ── Vitória ─────────────────────────────────────────────────────

        private void CheckVictory()
        {
            if (IsOver) return;
            for (int f = 1; f <= 2; f++)
            {
                var fac = (SquadFaction)f;
                bool aliveKeyBuilding = false;
                if (IsPlanetaryConquestMode)
                {
                    // Estilo LoL / StarCraft Conquista: destruir a Cidadela Principal inimiga vence imediatamente (mesmo após expansões!).
                    if (_everHadPrimaryCitadel[f])
                    {
                        bool allowUnfinished = !_everCompletedPrimaryCitadel[f];
                        foreach (var e in Entities)
                        {
                            if (e.Faction == fac && e.IsBuilding && e.Alive && e.IsPrimaryCitadel && (!e.UnderConstruction || allowUnfinished))
                            {
                                aliveKeyBuilding = true;
                                break;
                            }
                        }
                    }
                    else
                    {
                        // Fallback: nenhuma estrutura foi marcada IsPrimaryCitadel (mantém testes legados intactos).
                        foreach (var e in Entities)
                        {
                            if (e.Faction == fac && e.IsBuilding && e.Alive && !e.UnderConstruction && e.Building != null && e.Building.IsMain)
                            {
                                aliveKeyBuilding = true;
                                break;
                            }
                        }
                        // Em Terra Nova sem base inicial do jogador, ou antes da conclusao da cidadela primaria,
                        // perder uma fundacao ou construir silo/quartel nao pode causar derrota instantanea,
                        // mas perder todas as construcoes, herois e trabalhadores encerra a partida sem soft-lock.
                        if (!aliveKeyBuilding && fac == HumanFaction && !_everCompletedPrimaryCitadel[f])
                        {
                            foreach (var e in Entities)
                            {
                                if (e.Faction != fac || !e.Alive) continue;
                                if (IsTerraNovaMode
                                    ? (e.IsHero || e.IsWorker || e.IsBuilding)
                                    : (e.IsHero || (e.IsBuilding && !e.UnderConstruction)))
                                {
                                    aliveKeyBuilding = true;
                                    break;
                                }
                            }
                        }
                    }
                }
                else
                {
                    foreach (var e in Entities)
                        if (e.Faction == fac && e.IsBuilding && e.Alive) { aliveKeyBuilding = true; break; }
                }
                if (!aliveKeyBuilding && !Players[f].Defeated && _everHadBuilding[f])
                {
                    Players[f].Defeated = true;
                }
            }
            bool expDead = Players[1].Defeated, voidDead = Players[2].Defeated;
            if (expDead || voidDead)
            {
                IsOver = true;
                bool isDraw = expDead && voidDead;
                IsDraw = isDraw;
                Winner = isDraw ? SquadFaction.Neutral : expDead ? SquadFaction.Void : SquadFaction.Expedition;
                PendingOrbitalStrikes.Clear();
                ClearActiveHazardTelegraphs();
                BiomeHazardTelegraphPos = Vec2.Zero;
                Emit(new SquadEvent
                {
                    Type = isDraw ? SquadEventType.Draw : (Winner == HumanFaction ? SquadEventType.Victory : SquadEventType.Defeat),
                    Faction = Winner,
                    Text = isDraw ? "draw" : null
                });
            }
        }

        /// <summary>Recompensa da partida (compatibilidade): delega para a fórmula única oficial de <see cref="BuildMatchReport"/>.</summary>
        public void ComputeRewards(SquadFaction f, out int metals, out int minerals, out int organic)
        {
            var report = BuildMatchReport(f);
            metals = report.RewardMetals;
            minerals = report.RewardMinerals;
            organic = report.RewardOrganic;
        }

        // ── Relés Táticos Neutros (captura por proximidade) ─────────────

        private void EmitRelayCaptureProgress(SquadControlRelay relay, float prev, float next)
        {
            if (Math.Abs(next - prev) < 0.0001f) return;
            int prevBucket = (int)Math.Floor(prev * 4f);
            int nextBucket = (int)Math.Floor(next * 4f);
            bool crossedMilestone = prevBucket != nextBucket || prev <= 0.0001f;
            if (!crossedMilestone && _lastRelayProgressEmitTime.TryGetValue(relay.Id, out float lastAt) && Time - lastAt < 0.5f)
                return;
            _lastRelayProgressEmitTime[relay.Id] = Time;
            EmitTactical(new SquadTacticalEvent
            {
                Type = SquadTacticalEventType.RelayCaptureProgress,
                Faction = relay.CapturingFaction,
                Point = relay.Pos,
                Radius = relay.CaptureRadius,
                Amount = (int)Math.Round(next * 100f),
                RelayId = relay.Id,
                Text = "relay_capture_progress"
            });
        }

        private void TickRelays(float dt)
        {
            if (IsOver || Relays.Count == 0) return;

            for (int r = 0; r < Relays.Count; r++)
            {
                var relay = Relays[r];
                if (relay == null) continue;
                float rSq = relay.CaptureRadius * relay.CaptureRadius;
                int expCount = 0;
                int voidCount = 0;

                for (int i = 0; i < Entities.Count; i++)
                {
                    var e = Entities[i];
                    if (!e.Alive || !e.IsUnitLike || e.IsWorker || e.Faction == SquadFaction.Neutral) continue;
                    // Apenas unidades terrestres capturam relés de superfície (Air e Cosmic bloqueados).
                    if (e.EffectiveAltitudeLayer != SquadAltitudeLayer.Ground) continue;
                    if (Vec2.SqrDistance(e.Pos, relay.Pos) > rSq) continue;
                    if (e.Faction == SquadFaction.Expedition) expCount++;
                    else if (e.Faction == SquadFaction.Void) voidCount++;
                }

                relay.Contested = expCount > 0 && voidCount > 0;
                if (relay.Contested) continue;

                SquadFaction presenter = expCount > 0 ? SquadFaction.Expedition
                    : voidCount > 0 ? SquadFaction.Void
                    : SquadFaction.Neutral;

                if (presenter == SquadFaction.Neutral)
                {
                    if (relay.Owner == SquadFaction.Neutral)
                    {
                        if (relay.CaptureProgress01 > 0f)
                        {
                            float prev = relay.CaptureProgress01;
                            relay.CaptureProgress01 = Math.Max(0f, relay.CaptureProgress01 - RelayCaptureRatePerSecond * 0.25f * dt);
                            if (relay.CaptureProgress01 <= 0.0001f)
                            {
                                relay.CaptureProgress01 = 0f;
                                relay.CapturingFaction = SquadFaction.Neutral;
                                _lastRelayProgressEmitTime.Remove(relay.Id);
                            }
                            else
                            {
                                EmitRelayCaptureProgress(relay, prev, relay.CaptureProgress01);
                            }
                        }
                    }
                    else if (relay.CaptureProgress01 < 1f)
                    {
                        float prev = relay.CaptureProgress01;
                        relay.CapturingFaction = relay.Owner;
                        relay.CaptureProgress01 = Math.Min(1f, relay.CaptureProgress01 + RelayCaptureRatePerSecond * 0.20f * dt);
                        EmitRelayCaptureProgress(relay, prev, relay.CaptureProgress01);
                    }
                    continue;
                }

                if (relay.Owner == presenter)
                {
                    relay.CapturingFaction = presenter;
                    if (relay.CaptureProgress01 < 1f)
                    {
                        float prev = relay.CaptureProgress01;
                        relay.CaptureProgress01 = Math.Min(1f, relay.CaptureProgress01 + RelayCaptureRatePerSecond * dt);
                        EmitRelayCaptureProgress(relay, prev, relay.CaptureProgress01);
                    }
                    continue;
                }

                if (relay.Owner != SquadFaction.Neutral)
                {
                    // Primeiro neutraliza o controle inimigo até 0%
                    float prev = relay.CaptureProgress01;
                    relay.CapturingFaction = presenter;
                    relay.CaptureProgress01 = Math.Max(0f, relay.CaptureProgress01 - RelayCaptureRatePerSecond * 1.25f * dt);
                    if (relay.CaptureProgress01 <= 0.0001f)
                    {
                        var oldOwner = relay.Owner;
                        relay.Owner = SquadFaction.Neutral;
                        relay.CaptureProgress01 = 0f;
                        _lastRelayProgressEmitTime.Remove(relay.Id);
                        EmitTactical(new SquadTacticalEvent
                        {
                            Type = SquadTacticalEventType.RelayNeutralized,
                            Faction = oldOwner,
                            Point = relay.Pos,
                            Radius = relay.CaptureRadius,
                            RelayId = relay.Id,
                            Text = "relay_neutralized"
                        });
                        Alert(oldOwner, relay.NamePt + " foi neutralizado!", relay.Pos);
                    }
                    else
                    {
                        EmitRelayCaptureProgress(relay, prev, relay.CaptureProgress01);
                    }
                    continue;
                }

                // Relé neutro: progride captura 0..1 para o controlador presente
                if (relay.CapturingFaction != presenter)
                {
                    float prev = relay.CaptureProgress01;
                    relay.CaptureProgress01 = Math.Max(0f, relay.CaptureProgress01 - RelayCaptureRatePerSecond * 1.4f * dt);
                    if (relay.CaptureProgress01 <= 0.0001f)
                    {
                        relay.CaptureProgress01 = 0f;
                        relay.CapturingFaction = presenter;
                        _lastRelayProgressEmitTime.Remove(relay.Id);
                    }
                    else
                    {
                        EmitRelayCaptureProgress(relay, prev, relay.CaptureProgress01);
                    }
                }
                else
                {
                    float prev = relay.CaptureProgress01;
                    relay.CaptureProgress01 = Math.Min(1f, relay.CaptureProgress01 + RelayCaptureRatePerSecond * dt);
                    if (relay.CaptureProgress01 >= 1f && prev < 1f)
                    {
                        relay.Owner = presenter;
                        relay.TimesCaptured++;
                        RelaysCapturedCount[(int)presenter]++;
                        if (presenter == SquadFaction.Expedition) relay.EverCapturedByExpedition = true;
                        else if (presenter == SquadFaction.Void) relay.EverCapturedByVoid = true;
                        _lastRelayProgressEmitTime.Remove(relay.Id);
                        ResyncOrbitalCooldownForRelays(presenter);

                        EmitTactical(new SquadTacticalEvent
                        {
                            Type = SquadTacticalEventType.RelayCaptured,
                            Faction = presenter,
                            Point = relay.Pos,
                            Radius = relay.CaptureRadius,
                            RelayId = relay.Id,
                            Text = "relay_captured"
                        });
                        Alert(presenter, relay.NamePt + " capturado! Bônus tático ativo.", relay.Pos);
                    }
                    else
                    {
                        EmitRelayCaptureProgress(relay, prev, relay.CaptureProgress01);
                    }
                }
            }

            // Geração passiva contínua para quem segura Relés Táticos (+25% quando controla 1+, respeitando Upkeep e IncomeMultiplier)
            for (int f = 1; f <= 2; f++)
            {
                var fac = (SquadFaction)f;
                int owned = CountRelaysOwnedBy(fac);
                if (owned <= 0) continue;

                float upkeep = SquadCombatRules.UpkeepMultiplier(GetSupplyUsed(fac), UpkeepEnabled);
                float bonusMult = GetPassiveIncomeBonusMultiplier(fac) * Players[f].IncomeMultiplier * upkeep;
                _relayMineralsAccum[f] += owned * 4.0f * bonusMult * dt;
                _relayMetalsAccum[f] += owned * 1.5f * bonusMult * dt;
                _relayOrganicAccum[f] += owned * 1.5f * bonusMult * dt;

                if (_relayMineralsAccum[f] >= 1f)
                {
                    int addMin = (int)Math.Floor(_relayMineralsAccum[f]);
                    _relayMineralsAccum[f] -= addMin;
                    Players[f].Minerals += addMin;
                    Players[f].MineralsGathered += addMin;
                }
                if (_relayMetalsAccum[f] >= 1f)
                {
                    int addMet = (int)Math.Floor(_relayMetalsAccum[f]);
                    _relayMetalsAccum[f] -= addMet;
                    Players[f].Metals += addMet;
                    Players[f].MetalsGathered += addMet;
                }
                if (_relayOrganicAccum[f] >= 1f)
                {
                    int addOrg = (int)Math.Floor(_relayOrganicAccum[f]);
                    _relayOrganicAccum[f] -= addOrg;
                    Players[f].Organic += addOrg;
                    Players[f].OrganicGathered += addOrg;
                }
            }
        }

        // ── Ataque Orbital da Nave-Mãe ──────────────────────────────────

        private void TickOrbitalStrikes(float dt)
        {
            if (IsOver) return;
            for (int f = 1; f <= 2; f++)
                if (OrbitalStrikeCooldowns[f] > 0f)
                    OrbitalStrikeCooldowns[f] = Math.Max(0f, OrbitalStrikeCooldowns[f] - dt);

            BeginDeferredVictoryCheck();
            try
            {
                for (int i = PendingOrbitalStrikes.Count - 1; i >= 0; i--)
                {
                    if (IsOver) break;
                    var strike = PendingOrbitalStrikes[i];
                    strike.TimeRemaining -= dt;
                    if (strike.TimeRemaining > 0f)
                    {
                        PendingOrbitalStrikes[i] = strike;
                        continue;
                    }

                    PendingOrbitalStrikes.RemoveAt(i);
                    ExecuteOrbitalStrikeImpact(strike);
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
        }

        private void ExecuteOrbitalStrikeImpact(SquadPendingOrbitalStrike strike)
        {
            if (IsOver) return;
            EmitTactical(new SquadTacticalEvent
            {
                Type = SquadTacticalEventType.OrbitalStrikeImpact,
                Faction = strike.Faction,
                Point = strike.TargetPos,
                Radius = strike.Radius,
                Amount = strike.Damage,
                Text = "orbital_strike_impact"
            });
            Emit(new SquadEvent
            {
                Type = SquadEventType.Cast,
                Faction = strike.Faction,
                Point = strike.TargetPos,
                Amount = strike.Damage,
                Text = "orbital_strike_impact",
                AbilityKind = SquadAbilityKind.AreaDamage
            });

            var targets = Snapshot();
            BeginDeferredVictoryCheck();
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (IsOver) break;
                    var e = targets[i];
                    if (!e.Alive || e.IsResource || !AreEnemies(strike.Faction, e.Faction)) continue;
                    float dist = Vec2.Distance(e.Pos, strike.TargetPos);
                    if (dist > strike.Radius + e.Radius) continue;

                    float falloff = dist <= strike.Radius * 0.45f ? 1.0f : 0.72f;
                    float typeScale = e.IsBuilding ? 0.65f : (e.IsHero ? 0.85f : 1.0f);
                    int rawDmg = Math.Max(1, (int)Math.Round(strike.Damage * falloff * typeScale));
                    float resist = e.Unit != null ? e.Unit.SpellResistanceFactor : 1f;
                    int dmg = SquadCombatRules.ResolveSpellDamage(rawDmg, resist, e.IsMagicImmune);
                    if (dmg > 0)
                        DealDamageCore(null, strike.Faction, e, dmg, orbitalAlert: true);
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
        }

        // ── Perigo Ambiental de Bioma ───────────────────────────────────

        internal void ClearActiveHazardTelegraphs()
        {
            ActiveBiomeHazardTelegraphs.Clear();
            BiomeHazardTelegraphActive = false;
            BiomeHazardTelegraphRemaining = 0f;
            _syncedLegacyHazardActive = false;
        }

        internal void SyncLegacyBiomeHazardTelegraph()
        {
            if (ActiveBiomeHazardTelegraphs.Count > 0)
            {
                var first = ActiveBiomeHazardTelegraphs[0];
                BiomeHazardTelegraphActive = true;
                BiomeHazardTelegraphPos = first.Pos;
                BiomeHazardTelegraphRemaining = first.Remaining;
                BiomeHazardTelegraphTotal = first.Total;
                _syncedLegacyHazardActive = true;
            }
            else
            {
                BiomeHazardTelegraphActive = false;
                BiomeHazardTelegraphRemaining = 0f;
                _syncedLegacyHazardActive = false;
            }
        }

        private void TickBiomeHazard(float dt)
        {
            if (IsOver || ActiveHazardKind == SquadBiomeHazardKind.None || ActiveHazardIntervalSeconds <= 0f) return;

            // Compatibilidade com reset/injeção direta nos campos legados de telégrafo único.
            if (_syncedLegacyHazardActive && !BiomeHazardTelegraphActive && ActiveBiomeHazardTelegraphs.Count > 0)
            {
                ActiveBiomeHazardTelegraphs.Clear();
                _syncedLegacyHazardActive = false;
            }
            else if (!_syncedLegacyHazardActive && BiomeHazardTelegraphActive && ActiveBiomeHazardTelegraphs.Count == 0)
            {
                float total = BiomeHazardTelegraphTotal > 0.01f ? BiomeHazardTelegraphTotal : 2.0f;
                ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
                {
                    Kind = ActiveHazardKind,
                    Pos = BiomeHazardTelegraphPos,
                    Radius = ActiveHazardRadius,
                    Damage = ActiveHazardDamage,
                    Total = total,
                    Remaining = BiomeHazardTelegraphRemaining > 0f ? BiomeHazardTelegraphRemaining : total
                });
            }

            BeginDeferredVictoryCheck();
            try
            {
                for (int i = ActiveBiomeHazardTelegraphs.Count - 1; i >= 0; i--)
                {
                    if (IsOver) break;
                    var h = ActiveBiomeHazardTelegraphs[i];
                    h.Remaining -= dt;
                    if (h.Remaining <= 0f)
                    {
                        ActiveBiomeHazardTelegraphs.RemoveAt(i);
                        ExecuteBiomeHazardStrike(h);
                    }
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }

            if (IsOver)
            {
                SyncLegacyBiomeHazardTelegraph();
                return;
            }

            BiomeHazardTimer -= dt;
            if (BiomeHazardTimer <= 0f)
            {
                var hazard = new SquadBiomeHazardTelegraph
                {
                    Kind = ActiveHazardKind,
                    Pos = PickBiomeHazardTargetPos(),
                    Radius = ActiveHazardRadius,
                    Damage = ActiveHazardDamage,
                    Total = 2.0f,
                    Remaining = 2.0f
                };
                ActiveBiomeHazardTelegraphs.Add(hazard);
                BiomeHazardTimer = ActiveHazardIntervalSeconds;

                EmitTactical(new SquadTacticalEvent
                {
                    Type = SquadTacticalEventType.BiomeHazardTelegraph,
                    Faction = SquadFaction.Neutral,
                    Point = hazard.Pos,
                    Radius = hazard.Radius,
                    Amount = hazard.Damage,
                    HazardKind = hazard.Kind,
                    Text = "biome_hazard_telegraph"
                });
            }

            SyncLegacyBiomeHazardTelegraph();
        }

        private Vec2 PickBiomeHazardTargetPos()
        {
            float ws = ActiveMap != null ? ActiveMap.WorldSize : Grid.WorldWidth;
            float minSafe = ws * 0.25f;
            float maxSafe = ws * 0.75f;
            Vec2 center = new Vec2(Grid.WorldWidth * 0.5f, Grid.WorldHeight * 0.5f);
            float centerClear = Math.Min(16f, ws * 0.12f);
            bool avoidCamps = ActiveHazardRadius < ws * 0.4f;

            for (int attempt = 0; attempt < 24; attempt++)
            {
                float x = minSafe + (float)NextRngDouble() * (maxSafe - minSafe);
                float z = minSafe + (float)NextRngDouble() * (maxSafe - minSafe);
                Vec2 candidate = new Vec2(x, z);
                if (!Grid.IsWalkableWorld(candidate)) continue;
                if (ActiveMap != null && Vec2.Distance(candidate, center) < centerClear) continue;
                if (avoidCamps && IsNearAliveNeutralCamp(candidate, 8f)) continue;
                return candidate;
            }
            return Grid.NearestWalkable(new Vec2(ws * 0.5f, ws * 0.5f), 20);
        }

        private bool IsNearAliveNeutralCamp(Vec2 p, float minDist)
        {
            float minSq = minDist * minDist;
            for (int i = 0; i < Camps.Count; i++)
            {
                var c = Camps[i];
                if (c != null && !c.Cleared && c.Members.Count > 0 && Vec2.SqrDistance(p, c.Center) < minSq)
                    return true;
            }
            return false;
        }

        private void EmitBiomeHazardUnderAttackAlert(SquadEntity e, SquadBiomeHazardKind kind)
        {
            if (e == null || e.Faction == SquadFaction.Neutral) return;
            if (Time - _lastUnderAttackAlert[(int)e.Faction] <= 10f) return;
            _lastUnderAttackAlert[(int)e.Faction] = Time;
            string alertText = kind == SquadBiomeHazardKind.CryoStorm
                ? "Suas tropas foram atingidas por tempestade criogênica!"
                : "Suas tropas estão sob perigo ambiental!";
            Emit(new SquadEvent { Type = SquadEventType.UnderAttack, TargetId = e.Id, Point = e.Pos, Faction = e.Faction, Text = alertText });
            if (e.Faction == HumanFaction)
                PushUnderAttackAlert(e.Pos, alertText);
        }

        private void ExecuteBiomeHazardStrike(SquadBiomeHazardTelegraph hazard)
        {
            if (hazard == null) return;
            EmitTactical(new SquadTacticalEvent
            {
                Type = SquadTacticalEventType.BiomeHazardStrike,
                Faction = SquadFaction.Neutral,
                Point = hazard.Pos,
                Radius = hazard.Radius,
                Amount = hazard.Damage,
                HazardKind = hazard.Kind,
                Text = "biome_hazard_strike"
            });

            var targets = Snapshot();
            BeginDeferredVictoryCheck();
            try
            {
                for (int i = 0; i < targets.Count; i++)
                {
                    if (IsOver) break;
                    var e = targets[i];
                    if (!e.Alive || !e.IsUnitLike) continue;
                    if (e.Faction == SquadFaction.Neutral) continue;
                    if (e.Faction == HumanFaction && InvulnerabilityGuard.IsInvulnerable) continue;
                    if (Vec2.Distance(e.Pos, hazard.Pos) > hazard.Radius + e.Radius) continue;

                    var layer = e.EffectiveAltitudeLayer;
                    float resist = e.Unit != null ? e.Unit.SpellResistanceFactor : 1f;
                    int baseRaw = Math.Max(1, hazard.Damage);
                    bool ccBlocked = e.IsMagicImmune || IsCCBlockedByInvuln(e);
                    switch (hazard.Kind)
                    {
                        case SquadBiomeHazardKind.MagmaPulse:
                        {
                            if (layer == SquadAltitudeLayer.Air || layer == SquadAltitudeLayer.Cosmic) continue;
                            int dmg = SquadCombatRules.ResolveDamageWithTags(baseRaw, SquadAttackType.Spell, ArmorTypeOf(e), EffectiveArmor(e) * 0.5f, e.Tags, 0, SquadUnitTags.None, e.IsMagicImmune, resist);
                            if (dmg > 0)
                            {
                                EmitBiomeHazardUnderAttackAlert(e, hazard.Kind);
                                DealDamage(null, e, dmg);
                            }
                            break;
                        }
                        case SquadBiomeHazardKind.IonicTide:
                        {
                            int dmg = SquadCombatRules.ResolveDamageWithTags(Math.Max(1, (int)Math.Round(baseRaw * 0.70f)), SquadAttackType.Spell, ArmorTypeOf(e), EffectiveArmor(e) * 0.5f, e.Tags, 0, SquadUnitTags.None, e.IsMagicImmune, resist);
                            if (dmg > 0)
                            {
                                EmitBiomeHazardUnderAttackAlert(e, hazard.Kind);
                                DealDamage(null, e, dmg);
                            }
                            if (e.Alive && !ccBlocked) e.StunTimer = Math.Max(e.StunTimer, 1.2f);
                            break;
                        }
                        case SquadBiomeHazardKind.SporeStorm:
                        {
                            int dmg = SquadCombatRules.ResolveDamageWithTags(Math.Max(1, (int)Math.Round(baseRaw * 0.80f)), SquadAttackType.Spell, ArmorTypeOf(e), EffectiveArmor(e) * 0.5f, e.Tags, 0, SquadUnitTags.None, e.IsMagicImmune, resist);
                            if (dmg > 0)
                            {
                                EmitBiomeHazardUnderAttackAlert(e, hazard.Kind);
                                DealDamage(null, e, dmg);
                            }
                            if (e.Alive && !ccBlocked && e.MaxMana > 0f) e.Mana = Math.Max(0f, e.Mana - 25f);
                            break;
                        }
                        case SquadBiomeHazardKind.AetherFissure:
                        {
                            if (layer == SquadAltitudeLayer.Air || layer == SquadAltitudeLayer.Cosmic) continue;
                            int dmg = SquadCombatRules.ResolveDamageWithTags(Math.Max(1, (int)Math.Round(baseRaw * 1.15f)), SquadAttackType.Spell, ArmorTypeOf(e), EffectiveArmor(e) * 0.5f, e.Tags, 0, SquadUnitTags.None, e.IsMagicImmune, resist);
                            if (dmg > 0)
                            {
                                EmitBiomeHazardUnderAttackAlert(e, hazard.Kind);
                                DealDamage(null, e, dmg);
                            }
                            if (e.Alive && !ccBlocked) e.StunTimer = Math.Max(e.StunTimer, 0.9f);
                            break;
                        }
                        case SquadBiomeHazardKind.CryoStorm:
                        {
                            if (layer == SquadAltitudeLayer.Cosmic) continue;
                            int dmg = SquadCombatRules.ResolveDamageWithTags(Math.Max(1, (int)Math.Round(baseRaw * 0.85f)), SquadAttackType.Spell, ArmorTypeOf(e), EffectiveArmor(e) * 0.5f, e.Tags, 0, SquadUnitTags.None, e.IsMagicImmune, resist);
                            if (dmg > 0)
                            {
                                EmitBiomeHazardUnderAttackAlert(e, hazard.Kind);
                                DealDamage(null, e, dmg);
                            }
                            if (e.Alive && !ccBlocked)
                            {
                                ApplyPairedDebuff(ref e.SlowTimer, ref e.SlowFactor, 3.5f, 0.35f);
                                ApplyPairedDebuff(ref e.AttackSlowTimer, ref e.AttackSlowFactor, 3.5f, 0.20f);
                            }
                            break;
                        }
                    }
                }
            }
            finally
            {
                EndDeferredVictoryCheck();
            }
        }
    }

    /// <summary>Telégrafo ativo de um perigo ambiental de bioma (suporta múltiplos impactos simultâneos).</summary>
    [Serializable]
    public sealed class SquadBiomeHazardTelegraph
    {
        public SquadBiomeHazardKind Kind;
        public Vec2 Pos;
        public float Radius;
        public int Damage;
        public float Remaining;
        public float Total;
    }
}
