using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    public enum SquadAiDifficulty { Easy = 0, Normal = 1, Hard = 2 }

    /// <summary>
    /// Oponente IA (Legião do Vazio): macro estilo StarCraft (coletar, suprimento, quartéis, pesquisa) e micro estilo WC3
    /// (campeão caça acampamentos para subir de nível, ondas de ataque crescentes, defesa da base, retirada do campeão ferido).
    /// Usa exatamente a mesma API de comandos do jogador.
    /// </summary>
    public sealed class SquadAiDirector
    {
        public readonly SquadFaction Faction;
        public readonly SquadAiDifficulty Difficulty;
        public readonly List<string> DecisionLog = new List<string>();
        public int WavesLaunched { get; private set; }
        public int TargetWorkers = 16;
        public float ThinkInterval = 1f;
        /// <summary>Respiro inicial antes da 1ª onda (Fácil 7 min, Normal 5 min 30 s, Difícil 4 min).</summary>
        public float FirstWaveSeconds = 330f;

        private readonly SquadBattleSim _sim;
        private float _timer;
        private int _attackThreshold;
        private bool _attacking;
        private Vec2 _defendPoint;
        private float _defendUntil = -1f;
        private int _defendPriority;
        private int _creepCampTarget;
        private int _relayTargetId;
        private readonly Dictionary<int, float> _recentHitAttackers = new Dictionary<int, float>();
        private readonly List<int> _staleAttackersScratch = new List<int>();

        public SquadAiDirector(SquadBattleSim sim, SquadFaction faction, SquadAiDifficulty difficulty = SquadAiDifficulty.Normal)
        {
            _sim = sim; Faction = faction; Difficulty = difficulty;
            _attackThreshold = difficulty == SquadAiDifficulty.Easy ? 18 : difficulty == SquadAiDifficulty.Hard ? 12 : 14;
            sim.Player(faction).IncomeMultiplier = difficulty == SquadAiDifficulty.Easy ? 0.8f : difficulty == SquadAiDifficulty.Hard ? 1.25f : 1f;
            ThinkInterval = difficulty == SquadAiDifficulty.Hard ? 0.6f : 1f;
            FirstWaveSeconds = difficulty == SquadAiDifficulty.Easy ? 420f : difficulty == SquadAiDifficulty.Hard ? 240f : 330f;
        }

        private SquadPlayerState Me => _sim.Player(Faction);
        private bool IsTutorialHoldActive() => Faction == SquadFaction.Void && _sim.TerraNovaTutorial != null && _sim.TerraNovaTutorial.ShouldHoldEnemyWaves;

        public void Tick(float dt)
        {
            if (_sim.IsOver || _sim.Winner != SquadFaction.Neutral || Me.Defeated) return;
            ScanEvents();
            _timer -= dt;
            if (_timer > 0f) return;
            _timer = ThinkInterval;
            Think();
        }

        private int _eventCursor;
        private void ScanEvents()
        {
            if (_sim.Time >= _defendUntil)
                _defendPriority = 0;

            _staleAttackersScratch.Clear();
            foreach (var kv in _recentHitAttackers)
            {
                if (_sim.Time - kv.Value > 6f) _staleAttackersScratch.Add(kv.Key);
            }
            for (int i = 0; i < _staleAttackersScratch.Count; i++)
                _recentHitAttackers.Remove(_staleAttackersScratch[i]);

            var evs = _sim.Events;
            if (_eventCursor > evs.Count) _eventCursor = 0;
            for (int i = _eventCursor; i < evs.Count; i++)
            {
                var ev = evs[i];
                if (ev.Type == SquadEventType.Hit && ev.Faction == Faction)
                {
                    var victim = _sim.Get(ev.TargetId);
                    var src = ev.SourceId != 0 ? _sim.Get(ev.SourceId) : null;
                    bool isOrbital = src == null;
                    bool isHostile = !isOrbital && src.Faction != SquadFaction.Neutral && src.Faction != Faction;
                    bool isRelevantVictim = victim != null && (victim.IsBuilding || victim.IsWorker || victim.IsHero || (victim.IsUnitLike && !victim.IsWaveUnit));
                    if ((!isOrbital && !isHostile) || !isRelevantVictim) continue;

                    if (isHostile)
                        _recentHitAttackers[src.Id] = _sim.Time;

                    int priority = EvaluateThreatPriority(victim, src, ev.Point, isOrbital);
                    if (priority <= 0) continue;

                    bool activeDefense = _sim.Time < _defendUntil;
                    if (!activeDefense || priority >= _defendPriority)
                    {
                        _defendPoint = ev.Point;
                        _defendUntil = _sim.Time + 12f;
                        _defendPriority = priority;
                    }
                }
            }
            _eventCursor = evs.Count;
        }

        private int EvaluateThreatPriority(SquadEntity victim, SquadEntity src, Vec2 hitPoint, bool isOrbital)
        {
            if (isOrbital)
            {
                if (victim.IsBuilding || victim.IsWorker || victim.IsHero) return 3;
                return _recentHitAttackers.Count >= 2 ? 2 : 0;
            }

            if (victim.IsBuilding)
            {
                bool criticalBuilding = victim.IsPrimaryCitadel
                    || (victim.Building != null && (victim.Building.IsMain || victim.Building.AttackDamage > 0));
                return criticalBuilding ? 3 : 2;
            }

            bool nearOwnedBuilding = IsNearOwnedBuilding(victim.Pos, 28f);
            int nearbyHostiles = CountVisibleHostilesNear(hitPoint, 14f);

            if (victim.IsWorker)
            {
                if (nearbyHostiles >= 2 || src.IsHero || _recentHitAttackers.Count >= 2) return 3;
                return nearOwnedBuilding ? 2 : 0;
            }

            // Nao deixa um unico batedor inimigo puxar o exercito inteiro ao atingir uma tropa isolada
            if (nearbyHostiles >= 2 || _recentHitAttackers.Count >= 2)
                return nearOwnedBuilding ? 3 : 2;
            if (nearOwnedBuilding && src.IsHero)
                return 2;
            return 0;
        }

        private bool IsNearOwnedBuilding(Vec2 pos, float maxDist)
        {
            float maxSq = maxDist * maxDist;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsBuilding && e.Faction == Faction && Vec2.SqrDistance(e.Pos, pos) <= maxSq)
                    return true;
            }
            return false;
        }

        private int CountVisibleHostilesNear(Vec2 pos, float radius)
        {
            float rSq = radius * radius;
            int count = 0;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.Alive || !e.IsUnitLike || e.Faction == SquadFaction.Neutral || !SquadBattleSim.AreEnemies(Faction, e.Faction))
                    continue;
                if (!_sim.IsVisibleTo(Faction, e)) continue;
                if (Vec2.SqrDistance(e.Pos, pos) <= rSq) count++;
            }
            return count;
        }

        /// <summary>Chamado quando o consumidor limpa <see cref="SquadBattleSim.Events"/>.</summary>
        public void OnEventsCleared() => _eventCursor = 0;

        public void Think()
        {
            if (_sim.IsOver || _sim.Winner != SquadFaction.Neutral || Me.Defeated) return;
            bool tutorialHold = IsTutorialHoldActive();
            var main = FindMain();
            ManageWorkers(main, tutorialHold);
            if (!tutorialHold)
            {
                if (main != null) MacroBuild(main);
                UpgradeBaseStructures();
                TrainArmy();
                Research();
            }
            CommandArmy(main);
        }

        private static readonly SquadStructureBranch[] AiUpgradeOrder =
        {
            SquadStructureBranch.MineRefinery,
            SquadStructureBranch.GroundBarracks,
            SquadStructureBranch.Tower,
            SquadStructureBranch.MonsterDen,
            SquadStructureBranch.ShipHangar,
            SquadStructureBranch.Citadel,
            SquadStructureBranch.GeneralAltar,
        };

        private void UpgradeBaseStructures()
        {
            if (!_sim.IsPlanetaryConquestMode) return;
            int minReserve = Difficulty == SquadAiDifficulty.Hard ? 180 : 280;
            if (Me.Minerals < minReserve) return;

            bool enemyHasCosmic = HasEnemyWithLayer(SquadAltitudeLayer.Cosmic);

            SquadStructureBranch bestBranch = SquadStructureBranch.None;
            int bestScore = int.MinValue;
            foreach (var br in AiUpgradeOrder)
            {
                int lv = Me.GetStructureLevel(br);
                if (lv >= SquadStructureUpgradeRules.MaxLevel) continue;
                if (_sim.CanUpgradeStructure(Faction, br) != SquadCommandResult.Ok) continue;
                var upSpec = SquadStructureUpgradeRules.GetUpgradeSpec(Me, br);
                if (Me.Minerals - upSpec.CostMinerals < 120 || Me.Metals - upSpec.CostMetals < 40) continue;

                int score = (SquadStructureUpgradeRules.MaxLevel - lv) * 10;
                // Prioridade maxima: Torre Nv.4+ quando o inimigo ja opera unidades Cosmicas
                if (br == SquadStructureBranch.Tower && enemyHasCosmic && lv < SquadStructureUpgradeRules.TowerAntiCosmicLevel)
                    score += 80;
                // Prioridade alta: Hangar/Doca Nv.3+ para desbloquear esquadra Cosmica propria
                if (br == SquadStructureBranch.ShipHangar && lv < 3)
                    score += (Difficulty == SquadAiDifficulty.Hard ? 45 : 30);
                // Quando em upkeep alto, economia/refinaria vale mais
                if (_sim.UpkeepEnabled && Me.SupplyUsed > 50 && br == SquadStructureBranch.MineRefinery)
                    score += 25;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestBranch = br;
                }
            }
            if (bestBranch != SquadStructureBranch.None)
            {
                if (SquadStructureUpgradeRules.TryUpgrade(_sim, Faction, bestBranch) == SquadCommandResult.Ok)
                    Log("evolui " + bestBranch + " Nv." + Me.GetStructureLevel(bestBranch));
            }
        }

        private bool HasEnemyWithLayer(SquadAltitudeLayer layer)
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsUnitLike && SquadBattleSim.AreEnemies(Faction, e.Faction) && e.Faction != SquadFaction.Neutral
                    && _sim.IsVisibleTo(Faction, e)
                    && e.EffectiveAltitudeLayer == layer)
                    return true;
            }
            return false;
        }

        private bool HasEnemyWithTag(SquadUnitTags tag)
        {
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsUnitLike && SquadBattleSim.AreEnemies(Faction, e.Faction) && e.Faction != SquadFaction.Neutral
                    && _sim.IsVisibleTo(Faction, e)
                    && (e.Tags & tag) != 0)
                    return true;
            }
            return false;
        }

        private SquadEntity FindMain()
        {
            SquadEntity fallbackMain = null;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsBuilding || !e.Alive) continue;
                if (e.IsPrimaryCitadel) return e;
                if (e.Building.IsMain && fallbackMain == null) fallbackMain = e;
            }
            return fallbackMain;
        }

        private SquadEntity NearestAnyResource(Vec2 from, float maxDist)
        {
            SquadEntity best = null;
            float bd = maxDist;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.IsResource || !e.Alive) continue;
                float d = Vec2.Distance(from, e.Pos);
                if (d < bd) { bd = d; best = e; }
            }
            return best;
        }

        private List<SquadEntity> Mine(Func<SquadEntity, bool> pred)
        {
            var l = new List<SquadEntity>();
            foreach (var e in _sim.Entities) if (e.Faction == Faction && e.Alive && pred(e)) l.Add(e);
            return l;
        }

        private void Log(string s) { if (DecisionLog.Count > 200) DecisionLog.RemoveAt(0); DecisionLog.Add(_sim.Time.ToString("0") + "s " + s); }

        // ── Economia ───────────────────────────────────────────────────

        private SquadEntity PickLeastSaturatedNode(Vec2 from, PlanetResourceType type, float maxDist, Dictionary<int, int> workersPerNode)
        {
            SquadEntity best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (!e.IsResource || !e.Alive || e.ResourceType != type) continue;
                float d = Vec2.Distance(from, e.Pos);
                if (d > maxDist) continue;
                workersPerNode.TryGetValue(e.Id, out int assigned);
                float score = d + assigned * 12f;
                if (score < bestScore)
                {
                    bestScore = score;
                    best = e;
                }
            }
            return best;
        }

        private PlanetResourceType? ResolveGatherType(SquadEntity w, SquadEntity aliveNode)
        {
            if (w.Order.Type == SquadOrderType.ReturnCargo && w.Carry > 0)
                return w.CarryType;
            if (aliveNode != null)
                return aliveNode.ResourceType;
            if (w.Carry > 0)
                return w.CarryType;
            if (w.HasLastGatherPos)
                return w.LastGatherType;
            return null;
        }

        private static void AdjustNodeCount(Dictionary<int, int> workersPerNode, int nodeId, int delta)
        {
            if (nodeId == 0) return;
            workersPerNode.TryGetValue(nodeId, out int count);
            int next = count + delta;
            if (next <= 0) workersPerNode.Remove(nodeId);
            else workersPerNode[nodeId] = next;
        }

        private void ManageWorkers(SquadEntity main, bool tutorialThrottle = false)
        {
            var workers = Mine(e => e.IsWorker);
            int onMinerals = 0;
            int onMetal = 0;
            int onOrganic = 0;
            var workersPerNode = new Dictionary<int, int>();
            foreach (var w in workers)
            {
                if (w.Order.Type != SquadOrderType.Gather && w.Order.Type != SquadOrderType.ReturnCargo) continue;
                var aliveNode = _sim.GetAlive(w.GatherNodeId);
                var nodeType = ResolveGatherType(w, aliveNode);
                if (nodeType == PlanetResourceType.Metals) onMetal++;
                else if (nodeType == PlanetResourceType.OrganicMatter) onOrganic++;
                else if (nodeType == PlanetResourceType.Minerals) onMinerals++;
                if (w.Order.Type == SquadOrderType.Gather && aliveNode != null)
                    AdjustNodeCount(workersPerNode, aliveNode.Id, 1);
            }
            bool hasBarracks = _sim.HasCompleted(Faction, SquadCatalog.BarracksOf(Faction));
            bool hasMetalNeed = hasBarracks;
            bool hasOrganicNeed = hasBarracks || _sim.TroopsTrained[(int)Faction] > 0;
            Vec2 searchBase = main != null ? main.Pos : (workers.Count > 0 ? workers[0].Pos : Vec2.Zero);
            bool hasMineralNode = _sim.NearestResource(searchBase, PlanetResourceType.Minerals, 80f) != null;
            bool hasMetalNode = hasMetalNeed && _sim.NearestResource(searchBase, PlanetResourceType.Metals, 80f) != null;
            bool hasOrganicNode = hasOrganicNeed && _sim.NearestResource(searchBase, PlanetResourceType.OrganicMatter, 80f) != null;
            int desiredMetal = hasMetalNode ? 4 : 0;
            int desiredOrganic = hasOrganicNode ? 2 : 0;

            foreach (var w in workers)
            {
                if (w.Order.Type != SquadOrderType.None && w.Order.Type != SquadOrderType.Stop) continue;
                PlanetResourceType type;
                if (hasMineralNode && onMinerals < 2) type = PlanetResourceType.Minerals;
                else if (hasOrganicNode && onOrganic < 1) type = PlanetResourceType.OrganicMatter;
                else if (hasMetalNode && onMetal < desiredMetal) type = PlanetResourceType.Metals;
                else if (hasOrganicNode && onOrganic < desiredOrganic) type = PlanetResourceType.OrganicMatter;
                else type = PlanetResourceType.Minerals;
                Vec2 origin = main != null ? main.Pos : w.Pos;
                var node = PickLeastSaturatedNode(origin, type, 40f, workersPerNode)
                    ?? PickLeastSaturatedNode(origin, type, 80f, workersPerNode)
                    ?? NearestAnyResource(origin, 80f)
                    ?? NearestAnyResource(w.Pos, 120f);
                if (node != null)
                {
                    _sim.IssueOrder(w, SquadOrder.Gather(node.Id));
                    AdjustNodeCount(workersPerNode, node.Id, 1);
                    if (node.ResourceType == PlanetResourceType.Metals) onMetal++;
                    else if (node.ResourceType == PlanetResourceType.OrganicMatter) onOrganic++;
                    else onMinerals++;
                }
            }

            // Rebalanceamento de trabalhadores saturados (apenas sem carga em transito)
            bool TryReassign(SquadEntity w, PlanetResourceType targetType, ref int srcCounter, ref int dstCounter)
            {
                var targetNode = PickLeastSaturatedNode(searchBase, targetType, 80f, workersPerNode);
                if (targetNode == null || targetNode.Id == w.GatherNodeId) return false;
                AdjustNodeCount(workersPerNode, w.GatherNodeId, -1);
                _sim.IssueOrder(w, SquadOrder.Gather(targetNode.Id));
                AdjustNodeCount(workersPerNode, targetNode.Id, 1);
                srcCounter--;
                dstCounter++;
                return true;
            }

            if (hasMineralNode)
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var aliveNode = _sim.GetAlive(w.GatherNodeId);
                    var nodeType = ResolveGatherType(w, aliveNode);
                    if (nodeType == PlanetResourceType.Metals && (onMetal > desiredMetal || (onMinerals == 0 && onMetal > 1)))
                        TryReassign(w, PlanetResourceType.Minerals, ref onMetal, ref onMinerals);
                    else if (nodeType == PlanetResourceType.OrganicMatter && (onOrganic > desiredOrganic || (onMinerals == 0 && onOrganic > 1)))
                        TryReassign(w, PlanetResourceType.Minerals, ref onOrganic, ref onMinerals);
                }
            }

            if (hasMetalNode && onMetal == 0 && onMinerals > 3)
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var nodeType = ResolveGatherType(w, _sim.GetAlive(w.GatherNodeId));
                    if (nodeType == PlanetResourceType.Minerals && TryReassign(w, PlanetResourceType.Metals, ref onMinerals, ref onMetal))
                        break;
                }
            }

            if (hasOrganicNode && onOrganic == 0 && onMinerals > 4)
            {
                foreach (var w in workers)
                {
                    if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                    var nodeType = ResolveGatherType(w, _sim.GetAlive(w.GatherNodeId));
                    if (nodeType == PlanetResourceType.Minerals && TryReassign(w, PlanetResourceType.OrganicMatter, ref onMinerals, ref onOrganic))
                        break;
                }
            }

            // Espalha no maximo 1 trabalhador por ciclo de um no lotado (>=4) para outro do mesmo tipo com folga
            foreach (var w in workers)
            {
                if (w.Order.Type != SquadOrderType.Gather || w.Carry > 0) continue;
                var curNode = _sim.GetAlive(w.GatherNodeId);
                if (curNode == null || !curNode.IsResource) continue;
                workersPerNode.TryGetValue(curNode.Id, out int curCount);
                if (curCount < 4) continue;
                var alt = PickLeastSaturatedNode(searchBase, curNode.ResourceType, 45f, workersPerNode);
                if (alt == null || alt.Id == curNode.Id) continue;
                workersPerNode.TryGetValue(alt.Id, out int altCount);
                if (altCount <= curCount - 2)
                {
                    AdjustNodeCount(workersPerNode, curNode.Id, -1);
                    _sim.IssueOrder(w, SquadOrder.Gather(alt.Id));
                    AdjustNodeCount(workersPerNode, alt.Id, 1);
                    break;
                }
            }

            string workerId = SquadCatalog.WorkerOf(Faction);
            int queuedWorkers = 0;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsBuilding || !e.Alive) continue;
                for (int q = 0; q < e.Production.Count; q++)
                    if (!e.Production[q].IsUpgrade && e.Production[q].Id == workerId)
                        queuedWorkers++;
            }
            int workerCap = tutorialThrottle ? Math.Min(TargetWorkers, 6) : TargetWorkers;
            if (workers.Count + queuedWorkers < workerCap)
            {
                foreach (var b in Mine(e => e.IsCompleteBuilding
                    && e.Production.Count == 0
                    && e.Building != null
                    && (e.Building.IsMain || e.Building.StructureBranch == SquadStructureBranch.MineRefinery)))
                {
                    if (workers.Count + queuedWorkers >= workerCap) break;
                    if (b.Building.Trains == null || b.Building.Trains.Length == 0) continue;
                    if (_sim.TryTrainSilently(b, workerId))
                    {
                        queuedWorkers++;
                        Log(b.Building.StructureBranch == SquadStructureBranch.MineRefinery ? "treina trabalhador (refinaria)" : "treina trabalhador");
                    }
                }
            }
        }

        private void MacroBuild(SquadEntity main)
        {
            var p = Me;
            int barracks = _sim.CountOwned(Faction, SquadCatalog.BarracksOf(Faction));
            int supplyUnfinished = 0;
            foreach (var e in _sim.Entities) if (e.Faction == Faction && e.IsBuilding && e.UnderConstruction && e.Building.SupplyProvided > 0) supplyUnfinished++;
            int pendingSupplyOrders = CountPendingBuildOrders(SquadCatalog.SupplyOf(Faction));

            if (p.SupplyCap < SquadCatalog.MaxSupply && p.SupplyUsed + 6 >= p.SupplyCap && supplyUnfinished + pendingSupplyOrders == 0)
            { if (TryBuild(main, SquadCatalog.SupplyOf(Faction))) { Log("constrói suprimento"); return; } }
            if (barracks == 0 && CountPendingBuildOrders(SquadCatalog.BarracksOf(Faction)) == 0)
            { if (TryBuild(main, SquadCatalog.BarracksOf(Faction))) { Log("constrói quartel"); return; } }
            if (_sim.HasCompleted(Faction, SquadCatalog.BarracksOf(Faction)))
            {
                if (_sim.IsPlanetaryConquestMode)
                {
                    string denId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidMonsterPit : SquadConquestCatalog.ExpMonsterDen;
                    string shipId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidShipyard : SquadConquestCatalog.ExpShipHangar;
                    string extractorId = Faction == SquadFaction.Void ? SquadConquestCatalog.VoidMineExtractor : SquadConquestCatalog.ExpMineRefinery;
                    var extractorDef = SquadCatalog.Building(extractorId);
                    if (extractorDef != null && _sim.CountOwned(Faction, extractorId) == 0 && CountPendingBuildOrders(extractorId) == 0
                        && p.Minerals >= Math.Max(200, extractorDef.CostMinerals) && p.Metals >= Math.Max(40, extractorDef.CostMetals))
                    { if (TryBuild(main, extractorId)) { Log("reconstrói extrator de minérios"); return; } }
                    if (_sim.CountOwned(Faction, denId) == 0 && CountPendingBuildOrders(denId) == 0 && p.Minerals >= 220 && p.Metals >= 60)
                    { if (TryBuild(main, denId)) { Log("reconstrói covil de monstros"); return; } }
                    if (_sim.CountOwned(Faction, shipId) == 0 && CountPendingBuildOrders(shipId) == 0 && p.Minerals >= 280 && p.Metals >= 140)
                    { if (TryBuild(main, shipId)) { Log("reconstrói hangar/doca de naves"); return; } }
                }
                if (_sim.CountOwned(Faction, SquadCatalog.ForgeOf(Faction)) == 0 && CountPendingBuildOrders(SquadCatalog.ForgeOf(Faction)) == 0 && p.Minerals >= 200 && p.Metals >= 50)
                { if (TryBuild(main, SquadCatalog.ForgeOf(Faction))) { Log("constrói forja"); return; } }
                if (_sim.CountOwned(Faction, SquadCatalog.SanctumOf(Faction)) == 0 && CountPendingBuildOrders(SquadCatalog.SanctumOf(Faction)) == 0 && p.Minerals >= 250 && p.Metals >= 100)
                { if (TryBuild(main, SquadCatalog.SanctumOf(Faction))) { Log("constrói santuário"); return; } }
                if (barracks < 2 && Mine(e => e.IsWorker).Count >= 10 && p.Minerals >= 300 && CountPendingBuildOrders(SquadCatalog.BarracksOf(Faction)) == 0)
                { if (TryBuild(main, SquadCatalog.BarracksOf(Faction))) { Log("constrói 2º quartel"); return; } }
                int desiredTowers = _sim.IsPlanetaryConquestMode ? (Difficulty == SquadAiDifficulty.Hard ? 5 : 4) : (Difficulty == SquadAiDifficulty.Hard ? 2 : 1);
                if (_sim.CountOwned(Faction, SquadCatalog.TowerOf(Faction)) < desiredTowers && _sim.Time > (_sim.IsPlanetaryConquestMode ? 120f : 240f) && p.Minerals >= 250 && p.Metals >= 40 && CountPendingBuildOrders(SquadCatalog.TowerOf(Faction)) == 0)
                { if (TryBuild(main, SquadCatalog.TowerOf(Faction))) { Log("constrói torre"); return; } }
                // Expansão natural e macro expansões adicionais estilo WC3/StarCraft quando a economia sobra
                string mainId = SquadCatalog.MainOf(Faction);
                int mainCount = _sim.CountOwned(Faction, mainId);
                int maxMains = Difficulty == SquadAiDifficulty.Easy ? 2 : Difficulty == SquadAiDifficulty.Hard ? 4 : 3;
                float minExpandTime = mainCount < 2 ? 140f : 240f + (mainCount - 2) * 120f;
                int minExpandMinerals = mainCount < 2 ? 480 : 750 + (mainCount - 2) * 250;
                int minExpandMetals = mainCount < 2 ? 0 : 150 + (mainCount - 2) * 100;
                if (_sim.Time > minExpandTime && mainCount < maxMains
                    && p.Minerals >= minExpandMinerals && p.Metals >= minExpandMetals
                    && CountPendingBuildOrders(mainId) == 0)
                { if (TryExpandToNatural(main)) Log("expande para " + (mainCount + 1) + "ª base"); }
            }
        }

        private bool TryExpandToNatural(SquadEntity main)
        {
            var mainDef = SquadCatalog.Building(SquadCatalog.MainOf(Faction));
            if (mainDef == null || Me.Minerals < mainDef.CostMinerals || Me.Metals < mainDef.CostMetals) return false;
            SquadEntity bestNode = null;
            float bestDist = float.MaxValue;
            foreach (var e in _sim.Entities)
            {
                if (!e.IsResource || !e.Alive || e.ResourceType != PlanetResourceType.Minerals) continue;
                float d = Vec2.Distance(main.Pos, e.Pos);
                if (d < 26f || d > 135f) continue;
                bool occupiedOrHostile = false;
                foreach (var o in _sim.Entities)
                {
                    if (!o.Alive || !o.IsBuilding || o.Building == null) continue;
                    if (SquadBattleSim.AreEnemies(Faction, o.Faction) && Vec2.Distance(o.Pos, e.Pos) < 28f)
                    { occupiedOrHostile = true; break; }
                    if (o.Faction == Faction && o.Building.IsMain && Vec2.Distance(o.Pos, e.Pos) < 22f)
                    { occupiedOrHostile = true; break; }
                }
                if (occupiedOrHostile) continue;
                if (d < bestDist) { bestDist = d; bestNode = e; }
            }
            if (bestNode == null) return false;
            var towardMain = (main.Pos - bestNode.Pos).Normalized;
            for (float r = 7f; r <= 14f; r += 2f)
            {
                for (int k = 0; k < 8; k++)
                {
                    double a = Math.Atan2(towardMain.Z, towardMain.X) + (k - 3.5) * 0.45;
                    var p = _sim.Grid.SnapBuildingCenter(bestNode.Pos + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * r, mainDef.FootprintTiles);
                    if (_sim.CanPlace(Faction, mainDef.Id, p) != SquadCommandResult.Ok) continue;
                    if (!HasClearance(p, mainDef.FootprintTiles) || OverlapsPendingSite(p, mainDef.FootprintTiles)) continue;
                    SquadEntity builder = null; float bd = float.MaxValue;
                    foreach (var w in Mine(e => e.IsWorker))
                    {
                        if (w.Order.Type == SquadOrderType.Build) continue;
                        float wd = Vec2.Distance(w.Pos, p);
                        if (wd < bd) { bd = wd; builder = w; }
                    }
                    if (builder != null && _sim.OrderBuild(builder, mainDef.Id, p) == SquadCommandResult.Ok)
                        return true;
                }
            }
            return false;
        }

        private int CountPendingBuildOrders(string buildingId)
        {
            int n = 0;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsWorker || !e.Alive) continue;
                if (e.Order.Type == SquadOrderType.Build && e.Order.BuildingId == buildingId) n++;
                foreach (var q in e.Queue) if (q.Type == SquadOrderType.Build && q.BuildingId == buildingId) n++;
            }
            return n;
        }

        private bool TryBuild(SquadEntity main, string buildingId)
        {
            var d = SquadCatalog.Building(buildingId);
            if (d == null) return false;
            if (Me.Minerals < d.CostMinerals || Me.Metals < d.CostMetals) return false;
            if (!_sim.HasCompleted(Faction, d.RequiresBuilding)) return false;
            var spot = FindBuildSpot(main, d);
            if (!spot.HasValue) return false;
            SquadEntity builder = null; float bd = float.MaxValue;
            foreach (var w in Mine(e => e.IsWorker))
            {
                if (w.Order.Type == SquadOrderType.Build) continue;
                float dist = Vec2.Distance(w.Pos, spot.Value) + (w.Carry > 0 ? 6f : 0f);
                if (dist < bd) { bd = dist; builder = w; }
            }
            if (builder == null) return false;
            return _sim.OrderBuild(builder, buildingId, spot.Value) == SquadCommandResult.Ok;
        }

        /// <summary>Espiral ao redor do centro, longe da linha de recursos e com corredor livre.</summary>
        public Vec2? FindBuildSpot(SquadEntity main, SquadBuildingDef d)
        {
            var mapCenter = new Vec2(_sim.Grid.WorldWidth * 0.5f, _sim.Grid.WorldHeight * 0.5f);
            var forward = (mapCenter - main.Pos).Normalized;
            Vec2? best = null; float bestScore = float.MaxValue;
            for (float r = 9f; r <= 26f; r += 2f)
            {
                for (int k = 0; k < 16; k++)
                {
                    double a = k * Math.PI * 2 / 16;
                    var p = _sim.Grid.SnapBuildingCenter(main.Pos + new Vec2((float)Math.Cos(a), (float)Math.Sin(a)) * r, d.FootprintTiles);
                    if (_sim.CanPlace(Faction, d.Id, p) != SquadCommandResult.Ok) continue;
                    if (!HasClearance(p, d.FootprintTiles)) continue;
                    if (OverlapsPendingSite(p, d.FootprintTiles)) continue;
                    bool nearRes = false;
                    foreach (var e in _sim.Entities) if (e.IsResource && Vec2.Distance(e.Pos, p) < d.FootprintTiles + 4.5f) { nearRes = true; break; }
                    if (nearRes) continue;
                    var dir = (p - main.Pos).Normalized;
                    float facing = dir.X * forward.X + dir.Z * forward.Z; // torres na frente, resto ao lado
                    float score = r + (d.AttackDamage > 0 ? -facing * 10f : Math.Abs(facing) * 3f);
                    if (score < bestScore) { bestScore = score; best = p; }
                }
                if (best.HasValue && r > 14f) break;
            }
            return best;
        }

        private bool OverlapsPendingSite(Vec2 p, int footprint)
        {
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != Faction || !e.IsWorker || !e.Alive) continue;
                if (e.Order.Type == SquadOrderType.Build && Overlap(p, footprint, e.Order)) return true;
                foreach (var q in e.Queue) if (q.Type == SquadOrderType.Build && Overlap(p, footprint, q)) return true;
            }
            return false;
        }

        private static bool Overlap(Vec2 p, int footprint, SquadOrder o)
        {
            var od = SquadCatalog.Building(o.BuildingId);
            if (od == null) return false;
            float min = (footprint + od.FootprintTiles) * SquadGrid.TileSize * 0.5f + SquadGrid.TileSize;
            return Math.Abs(p.X - o.Point.X) < min && Math.Abs(p.Z - o.Point.Z) < min;
        }

        private bool HasClearance(Vec2 center, int footprint)
        {
            _sim.Grid.AnchorFor(center, footprint, out int ax, out int az);
            for (int z = az - 1; z <= az + footprint; z++)
                for (int x = ax - 1; x <= ax + footprint; x++)
                    if (!_sim.Grid.IsWalkable(x, z)) return false;
            return true;
        }

        // ── Exército ───────────────────────────────────────────────────

        private void TrainArmy()
        {
            foreach (var b in Mine(e => e.IsCompleteBuilding && e.Building.Trains.Length > 0 && !e.Building.IsMain
                && e.DefId != SquadConquestCatalog.VoidMineExtractor
                && e.Building.StructureBranch != SquadStructureBranch.MineRefinery))
            {
                if (b.Production.Count >= 2) continue;
                string pick = PickUnit(b);
                if (pick != null && _sim.TryTrainSilently(b, pick)) Log("treina " + pick);
            }
        }

        private string PickUnit(SquadEntity b)
        {
            var army = Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit);
            bool enemyHasCloaked = HasEnemyWithTag(SquadUnitTags.Cloaked);
            bool enemyHasCosmic = HasEnemyWithLayer(SquadAltitudeLayer.Cosmic);
            bool enemyHasAir = HasEnemyWithLayer(SquadAltitudeLayer.Air);
            bool enemyHasMassive = HasEnemyWithTag(SquadUnitTags.Massive);
            bool enemyHasDivine = false;
            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var e = _sim.Entities[i];
                if (e.Alive && e.IsUnitLike && SquadBattleSim.AreEnemies(Faction, e.Faction) && e.Faction != SquadFaction.Neutral
                    && _sim.IsVisibleTo(Faction, e)
                    && e.Unit != null && e.Unit.ArmorType == SquadArmorType.Divine)
                { enemyHasDivine = true; break; }
            }

            // Respeita faixas de Upkeep quando economia esta apertada
            bool upkeepCautious = _sim.UpkeepEnabled && Me.SupplyUsed >= 48 && Me.Minerals < 280;

            bool hasDetector = false;
            int branchCount = 0;
            int melee = 0, ranged = 0, caster = 0, siege = 0;
            var targetBranch = b.Building.StructureBranch == SquadStructureBranch.MonsterDen ? SquadTroopBranch.Monster : SquadTroopBranch.AirShip;
            foreach (var u in army)
            {
                if (u.Unit.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0) hasDetector = true;
                if (u.Unit.Branch == targetBranch) branchCount++;
                switch (u.Unit.Role)
                {
                    case SquadUnitRole.Melee: case SquadUnitRole.Elite: melee++; break;
                    case SquadUnitRole.Ranged: ranged++; break;
                    case SquadUnitRole.Caster: caster++; break;
                    case SquadUnitRole.Siege: siege++; break;
                }
            }

            if ((b.Building.StructureBranch == SquadStructureBranch.MonsterDen || b.Building.StructureBranch == SquadStructureBranch.ShipHangar))
            {
                int cap = targetBranch == SquadTroopBranch.AirShip ? (enemyHasCosmic ? 7 : 5) : 7;
                if (branchCount >= cap) return null;
            }

            string bestId = null;
            int bestScore = int.MinValue;
            int candIdx = 0;
            foreach (var id in b.Building.Trains)
            {
                int currentIdx = candIdx++;
                var u = SquadCatalog.Unit(id);
                if (u == null || u.Role == SquadUnitRole.Worker) continue;
                if (_sim.CanTrain(b, id) != SquadCommandResult.Ok) continue;
                if (upkeepCautious && u.Supply >= 4) continue;

                int score = 10 + u.RequiredStructureLevel * 4;
                if (enemyHasCloaked && !hasDetector && (u.IsDetector || (u.Tags & SquadUnitTags.Detector) != 0))
                    score += 65;
                if (enemyHasCosmic)
                {
                    if ((u.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Cosmic) != 0) score += 35;
                    if (u.ResolveAltitudeLayer() == SquadAltitudeLayer.Cosmic) score += 28;
                    if (HasAbilityKind(u, SquadAbilityKind.GravityPull)) score += 50;
                }
                if (enemyHasAir && (u.ResolveDefaultTargetLayers() & SquadAltitudeLayer.Air) != 0 && u.IsRanged)
                    score += 20;
                if (enemyHasMassive && ((u.BonusVsTags & SquadUnitTags.Massive) != 0 || u.AttackType == SquadAttackType.Magic || u.AttackType == SquadAttackType.Spell))
                    score += 22;
                if (enemyHasDivine && u.AttackType == SquadAttackType.Chaos)
                    score += 45;
                if (u.AttackType == SquadAttackType.Spell || u.ArmorType == SquadArmorType.Divine)
                    score += 8;

                // Balanceamento de papeis
                if (u.Role == SquadUnitRole.Melee || u.Role == SquadUnitRole.Elite)
                    score += melee <= ranged ? 18 : 2;
                else if (u.Role == SquadUnitRole.Ranged)
                    score += ranged * 1.2f < melee ? 22 : 4;
                else if (u.Role == SquadUnitRole.Caster)
                    score += caster < Math.Max(1, army.Count / 5) ? 20 : 0;
                else if (u.Role == SquadUnitRole.Siege)
                    score += siege < Math.Max(1, army.Count / 6) ? 16 : -4;

                if (b.Building.StructureBranch == SquadStructureBranch.MonsterDen || b.Building.StructureBranch == SquadStructureBranch.ShipHangar)
                    score += ((currentIdx + branchCount + (int)(_sim.Time * 0.1f)) % 3 == 0) ? 3 : 0;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestId = id;
                }
            }
            return bestId;
        }

        private static bool HasAbilityKind(SquadUnitDef u, SquadAbilityKind kind)
        {
            if (u?.UnitAbilities == null) return false;
            for (int i = 0; i < u.UnitAbilities.Length; i++)
                if (u.UnitAbilities[i] != null && u.UnitAbilities[i].Kind == kind) return true;
            return false;
        }

        private string PickEliteId() => Faction == SquadFaction.Void ? SquadCatalog.VoidElite : SquadCatalog.ExpElite;

        private void Research()
        {
            foreach (var b in Mine(e => e.IsCompleteBuilding && e.Building.Researches.Length > 0))
            {
                if (b.Production.Count > 0) continue;
                foreach (var up in b.Building.Researches)
                {
                    if (_sim.CanResearch(b, up) != SquadCommandResult.Ok) continue;
                    var d = SquadCatalog.Upgrade(up);
                    int next = Me.UpgradeLevel(up) + 1;
                    if (Me.Minerals - d.CostMineralsAt(next) < 150) continue; // não trava a produção do exército
                    _sim.TryResearch(b, up); Log("pesquisa " + up);
                    break;
                }
            }
        }

        private int ArmySupply(List<SquadEntity> army) { int s = 0; foreach (var u in army) s += u.Unit.Supply; return s; }

        private void CommandArmy(SquadEntity main)
        {
            // Unidades de onda automática (LanePush), trabalhadores e guardas em postura defensiva não são puxados pela IA
            var army = Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit && !e.IsDefendingStance);
            var heroes = Mine(e => e.IsHero);
            int supply = ArmySupply(army);
            var enemyBase = FindEnemyBase();

            // 0) Respeita o tutorial inicial de Terra Nova ANTES de _defendUntil: apenas IA Arconde (Void) segura ondas e ataques nos Passos 1-3
            if (IsTutorialHoldActive())
            {
                _attacking = false;
                if (main != null)
                {
                    var mapCenter = new Vec2(_sim.Grid.WorldWidth * 0.5f, _sim.Grid.WorldHeight * 0.5f);
                    var rally = main.Pos + (mapCenter - main.Pos).Normalized * 14f;
                    var guardIds = new List<int>();
                    foreach (var u in army)
                    {
                        if (u.Order.Type == SquadOrderType.LanePush || (u.Order.Type == SquadOrderType.None && Vec2.Distance(u.Pos, rally) > 8f)
                            || (u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, rally) > 12f))
                            guardIds.Add(u.Id);
                    }
                    foreach (var h in heroes)
                    {
                        if (h.IsDefendingStance) continue;
                        if (h.Hp01 < 0.28f && Vec2.Distance(h.Pos, main.Pos) > 12f)
                        {
                            if (h.Order.Type != SquadOrderType.Move || Vec2.Distance(h.Order.Point, main.Pos) > 8f)
                            {
                                _sim.IssueOrder(h, SquadOrder.Move(main.Pos));
                                Log("campeão recua");
                            }
                            continue;
                        }
                        if (h.Order.Type == SquadOrderType.LanePush || (h.Order.Type == SquadOrderType.None && Vec2.Distance(h.Pos, rally) > 8f)
                            || (h.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(h.Order.Point, rally) > 12f))
                            guardIds.Add(h.Id);
                    }
                    if (guardIds.Count > 0) _sim.IssueGroupOrder(guardIds, SquadOrder.Move(rally));
                }
                return;
            }

            // 1) Defesa
            if (_sim.Time < _defendUntil)
            {
                foreach (var u in army)
                {
                    if (u.Order.Type == SquadOrderType.Cast || u.Order.Type == SquadOrderType.Attack) continue;
                    bool needsOrder = u.Order.Type == SquadOrderType.None
                        || u.Order.Type == SquadOrderType.Stop
                        || (u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, _defendPoint) > 12f);
                    if (needsOrder) _sim.IssueOrder(u, SquadOrder.AttackMove(_defendPoint));
                }
                var defendHeroes = new List<SquadEntity>();
                foreach (var h in heroes)
                {
                    if (h.Hp01 < 0.28f && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                    {
                        if (h.Order.Type != SquadOrderType.Move || Vec2.Distance(h.Order.Point, main.Pos) > 8f)
                        {
                            _sim.IssueOrder(h, SquadOrder.Move(main.Pos));
                            Log("campeão recua");
                        }
                        continue;
                    }
                    if (h.Hp01 > 0.3f)
                    {
                        defendHeroes.Add(h);
                        if (!h.IsDefendingStance && h.Order.Type != SquadOrderType.Cast && h.Order.Type != SquadOrderType.Attack)
                        {
                            bool needsOrder = h.Order.Type == SquadOrderType.None
                                || h.Order.Type == SquadOrderType.Stop
                                || (h.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(h.Order.Point, _defendPoint) > 12f);
                            if (needsOrder) _sim.IssueOrder(h, SquadOrder.AttackMove(_defendPoint));
                        }
                    }
                }
                if (defendHeroes.Count > 0) UseHeroAbilities(defendHeroes);
                _attacking = false;
                return;
            }

            // 2) Campeão ferido recua (pula UseHeroAbilities no herói em retirada para não sobrescrever a fuga)
            var castableHeroes = new List<SquadEntity>();
            foreach (var h in heroes)
            {
                if (h.Hp01 < 0.28f && main != null && Vec2.Distance(h.Pos, main.Pos) > 12f)
                {
                    if (h.Order.Type != SquadOrderType.Move || Vec2.Distance(h.Order.Point, main.Pos) > 8f)
                    {
                        _sim.IssueOrder(h, SquadOrder.Move(main.Pos));
                        Log("campeão recua");
                    }
                    continue;
                }
                castableHeroes.Add(h);
            }

            if (castableHeroes.Count > 0) UseHeroAbilities(castableHeroes);

            // 3) Ataque em ondas (na Conquista Planetária, respeita dificuldade: Fácil 190s, Normal 140s, Difícil 95s)
            float conquestFirstWave = Difficulty == SquadAiDifficulty.Easy ? 190f
                : Difficulty == SquadAiDifficulty.Hard ? 95f
                : 140f;
            float effectiveFirstWave = _sim.IsPlanetaryConquestMode ? Math.Min(FirstWaveSeconds, conquestFirstWave) : FirstWaveSeconds;
            if (!_attacking && supply >= _attackThreshold && enemyBase != null && _sim.Time >= effectiveFirstWave)
            {
                _attacking = true; WavesLaunched++;
                _attackThreshold = Math.Min(46, _attackThreshold + (Difficulty == SquadAiDifficulty.Hard ? 8 : 6));
                Log("lança onda " + WavesLaunched + " (" + supply + " sup)");
            }
            if (_attacking)
            {
                if (supply < 6 || enemyBase == null) { _attacking = false; Log("onda encerrada"); }
                else
                {
                    var ids = new List<int>();
                    foreach (var u in army)
                        if (u.Order.Type == SquadOrderType.None
                            || (u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, enemyBase.Pos) > 14f))
                            ids.Add(u.Id);
                    foreach (var h in castableHeroes)
                    {
                        if (h.Hp01 < 0.45f || h.IsDefendingStance) continue;
                        bool joinWave = h.Order.Type == SquadOrderType.None
                            || h.Order.Type == SquadOrderType.Stop
                            || h.Order.Type == SquadOrderType.Move
                            || (h.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(h.Order.Point, enemyBase.Pos) > 14f);
                        if (joinWave)
                            ids.Add(h.Id);
                    }
                    if (ids.Count > 0) _sim.IssueGroupOrder(ids, SquadOrder.AttackMove(enemyBase.Pos));
                    return;
                }
            }

            // 3.5) Contesta/captura Relés Táticos neutros ou inimigos com destacamento ocioso
            ContestRelays(army, main, enemyBase, supply);

            // 4) Caçar criaturas com o campeão + exército (XP estilo WC3)
            var camp = PickCreepCamp(heroes, supply);
            if (camp != null)
            {
                var ids = new List<int>();
                foreach (var h in castableHeroes) if (!h.IsDefendingStance && h.Hp01 >= 0.55f && h.Order.Type == SquadOrderType.None) ids.Add(h.Id);
                foreach (var u in army) if (u.Order.Type == SquadOrderType.None) ids.Add(u.Id);
                if (ids.Count > 0) { _sim.IssueGroupOrder(ids, SquadOrder.AttackMove(camp.Center)); if (_creepCampTarget != camp.Id) Log("caça " + camp.NamePt); }
                _creepCampTarget = camp.Id;
                return;
            }

            // 5) Concentra no ponto de encontro em frente à base
            if (main != null)
            {
                var mapCenter = new Vec2(_sim.Grid.WorldWidth * 0.5f, _sim.Grid.WorldHeight * 0.5f);
                var rally = main.Pos + (mapCenter - main.Pos).Normalized * 14f;
                var idle = new List<int>();
                foreach (var u in army) if (u.Order.Type == SquadOrderType.None && Vec2.Distance(u.Pos, rally) > 8f) idle.Add(u.Id);
                foreach (var h in castableHeroes) if (!h.IsDefendingStance && h.Order.Type == SquadOrderType.None && Vec2.Distance(h.Pos, rally) > 8f) idle.Add(h.Id);
                if (idle.Count > 0) _sim.IssueGroupOrder(idle, SquadOrder.Move(rally));
            }
        }

        private void ContestRelays(List<SquadEntity> army, SquadEntity main, SquadEntity enemyBase, int supply)
        {
            if (_sim.Relays.Count == 0 || army.Count == 0) return;

            SquadControlRelay best = null;
            float bestScore = float.MaxValue;
            for (int i = 0; i < _sim.Relays.Count; i++)
            {
                var r = _sim.Relays[i];
                if (r == null || r.Owner == Faction) continue;
                bool isEnemyOwned = r.Owner != SquadFaction.Neutral;
                if (isEnemyOwned && supply < 6) continue;
                if (isEnemyOwned && main != null && enemyBase != null && supply < 8
                    && Vec2.Distance(r.Pos, main.Pos) > Vec2.Distance(r.Pos, enemyBase.Pos))
                    continue;

                float dist = main != null ? Vec2.Distance(main.Pos, r.Pos) : Vec2.Distance(army[0].Pos, r.Pos);
                // Prioriza relés neutros antes dos inimigos
                float score = dist + (isEnemyOwned ? 65f : 0f) + (r.Contested ? 20f : 0f);
                if (score < bestScore)
                {
                    bestScore = score;
                    best = r;
                }
            }
            if (best == null)
            {
                _relayTargetId = 0;
                return;
            }

            float capRad = Math.Max(6f, best.CaptureRadius);
            int assigned = 0;
            for (int i = 0; i < army.Count; i++)
            {
                var u = army[i];
                bool onRelay = Vec2.Distance(u.Pos, best.Pos) <= capRad;
                bool headingToRelay = u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, best.Pos) <= capRad + 2f;
                if (onRelay || headingToRelay) assigned++;
            }

            int desired = best.Owner == SquadFaction.Neutral ? 2 : 4;
            int need = desired - assigned;
            if (need <= 0) return;

            var squadIds = new List<int>(need);
            // Prefere unidades Ground/Air em vez de Cosmic para captura de relés
            for (int pass = 0; pass < 2 && squadIds.Count < need; pass++)
            {
                for (int i = 0; i < army.Count && squadIds.Count < need; i++)
                {
                    var u = army[i];
                    if (u.Order.Type != SquadOrderType.None) continue;
                    bool isCosmic = u.EffectiveAltitudeLayer == SquadAltitudeLayer.Cosmic;
                    if (pass == 0 && isCosmic) continue;
                    if (pass == 1 && !isCosmic) continue;
                    squadIds.Add(u.Id);
                }
            }

            if (squadIds.Count > 0)
            {
                _sim.IssueGroupOrder(squadIds, SquadOrder.AttackMove(best.Pos));
                if (_relayTargetId != best.Id)
                {
                    Log("contesta relé " + best.NamePt);
                    _relayTargetId = best.Id;
                }
            }
        }

        private SquadCreepCamp PickCreepCamp(List<SquadEntity> heroes, int armySupply)
        {
            SquadEntity lead = null;
            for (int i = 0; i < heroes.Count; i++)
            {
                if (heroes[i].Alive && heroes[i].Hp01 >= 0.45f && (lead == null || heroes[i].Level > lead.Level))
                    lead = heroes[i];
            }
            if (lead == null) return null;
            int power = lead.Level * 2 + armySupply;
            var army = Mine(e => e.IsUnitLike && !e.IsWorker && !e.IsHero && !e.IsWaveUnit && !e.IsDefendingStance);
            SquadCreepCamp best = null; float bd = float.MaxValue;
            var home = FindMain();
            var enemyBase = FindEnemyBase();
            foreach (var c in _sim.Camps)
            {
                if (c.Cleared || c.Members.Count == 0) continue;
                // Só caça no próprio lado do mapa até o campeão líder chegar ao nível 4.
                if (lead.Level < 4 && home != null && enemyBase != null && Vec2.Distance(c.Center, home.Pos) > Vec2.Distance(c.Center, enemyBase.Pos)) continue;

                // Garante poder efetivo contra as camadas de todos os creeps vivos (impede mandar exército só-solo para acampamento aéreo)
                bool canClearAll = true;
                bool hasSpellResist = false;
                bool hasChaos = false;
                int minAntiLayerPower = int.MaxValue;
                bool hasNonGroundCreep = false;
                for (int m = 0; m < c.Members.Count; m++)
                {
                    var creep = _sim.GetAlive(c.Members[m]);
                    if (creep == null) continue;
                    if (creep.Unit != null && (creep.Unit.Level >= 6 || creep.Unit.SpellResistanceFactor < 0.99f)) hasSpellResist = true;
                    if (creep.Unit != null && (creep.Unit.Level >= 7 || creep.Unit.AttackType == SquadAttackType.Chaos)) hasChaos = true;

                    int antiLayerUnits = 0;
                    int antiLayerArmy = 0;
                    int antiLayerPower = 0;
                    for (int hi = 0; hi < heroes.Count; hi++)
                    {
                        if (heroes[hi].Alive && heroes[hi].Hp01 >= 0.45f && _sim.CanHitDomain(heroes[hi], creep))
                        {
                            antiLayerUnits++;
                            antiLayerPower += Math.Max(2, heroes[hi].Level * 2);
                        }
                    }
                    for (int u = 0; u < army.Count; u++)
                    {
                        if (_sim.CanHitDomain(army[u], creep))
                        {
                            antiLayerUnits++;
                            antiLayerArmy++;
                            antiLayerPower += army[u].Unit != null ? Math.Max(1, army[u].Unit.Supply) : 1;
                        }
                    }
                    if (antiLayerUnits == 0) { canClearAll = false; break; }
                    if (creep.EffectiveAltitudeLayer != SquadAltitudeLayer.Ground)
                    {
                        hasNonGroundCreep = true;
                        if (army.Count >= 4 && antiLayerArmy < Math.Max(2, army.Count / 3))
                        { canClearAll = false; break; }
                        if (antiLayerPower < minAntiLayerPower) minAntiLayerPower = antiLayerPower;
                    }
                }
                if (!canClearAll) continue;

                int need = c.Level * 3;
                if (hasSpellResist) need += 3; // Lv.6+ resistencia magica 30%
                if (hasChaos) need += 6;       // Lv.7+ dano Chaos (ignora armaduras)
                if (power < need) continue;
                if (hasNonGroundCreep && minAntiLayerPower < need) continue;

                float d = Vec2.Distance(lead.Pos, c.Center);
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        private SquadEntity FindBestAreaDamageTarget(SquadEntity hero, SquadAbilityDef a, int minHits)
        {
            float castRange = a.Range > 0f ? a.Range : 10f;
            float blastRad = Math.Max(1.5f, a.Radius);
            SquadEntity best = null;
            int bestCount = 0;

            for (int i = 0; i < _sim.Entities.Count; i++)
            {
                var anchor = _sim.Entities[i];
                if (!anchor.Alive || anchor.IsResource || !SquadBattleSim.AreEnemies(Faction, anchor.Faction)) continue;
                if (anchor.Faction == SquadFaction.Neutral && anchor.TargetId == 0 && hero.TargetId != anchor.Id && !anchor.Leashing && anchor.LastDamagedAt < _sim.Time - 5f)
                    continue;
                if (!_sim.IsVisibleTo(Faction, anchor) || !_sim.CanHitDomain(hero, anchor)) continue;
                if (_sim.DistanceEdge(hero, anchor) > castRange + 0.5f) continue;

                int hits = 0;
                for (int j = 0; j < _sim.Entities.Count; j++)
                {
                    var other = _sim.Entities[j];
                    if (!other.Alive || other.IsResource || other.IsMagicImmune || !SquadBattleSim.AreEnemies(Faction, other.Faction)) continue;
                    if (other.Faction == SquadFaction.Neutral && other.TargetId == 0 && hero.TargetId != other.Id && !other.Leashing && other.LastDamagedAt < _sim.Time - 5f)
                        continue;
                    if (!_sim.IsVisibleTo(Faction, other) || !_sim.CanHitDomain(hero, other)) continue;
                    if (Vec2.Distance(other.Pos, anchor.Pos) <= blastRad + other.Radius) hits++;
                }
                if (hits > bestCount)
                {
                    bestCount = hits;
                    best = anchor;
                }
            }
            return best != null && bestCount >= minHits ? best : null;
        }

        private void UseHeroAbilities(List<SquadEntity> heroes)
        {
            foreach (var h in heroes)
            {
                if (!h.Alive || h.Hero == null) continue;
                SquadEntity enemy = null; float ed = 10f;
                SquadEntity cloakedTarget = null; float cd = 12f;
                SquadEntity cosmicEnemy = null;
                SquadEntity airEnemy = null;
                SquadEntity manaEnemy = null;
                SquadEntity buffedEnemy = null;
                SquadEntity allyLow = null;
                int enemiesNear = 0;
                int cloakedNear = 0;
                bool heroHasDebuff = h.StunTimer > 0f || h.SlowTimer > 0f || h.ArmorShredTimer > 0f || h.PoisonTimer > 0f || h.SilenceTimer > 0f || h.EnsnareTimer > 0f || h.GravityPulledTimer > 0f;

                foreach (var e in _sim.Entities)
                {
                    if (!e.Alive || e.IsResource || !e.IsUnitLike) continue;
                    float d = Vec2.Distance(e.Pos, h.Pos);
                    if (e.Faction == Faction)
                    {
                        if (d < 9f && e.Hp01 < 0.65f && (allyLow == null || e.Hp01 < allyLow.Hp01))
                            allyLow = e;
                        continue;
                    }
                    // Ignora creeps neutros ociosos (só conjura em creeps efetivamente em combate)
                    if (e.Faction == SquadFaction.Neutral && e.TargetId == 0 && h.TargetId != e.Id && !e.Leashing && e.LastDamagedAt < _sim.Time - 5f)
                        continue;
                    // Detecção honesta de furtividade: só considera camuflados em tile visível que se expuseram recentemente (ataque/dano/Reveal expirando)
                    bool isCloaker = e.Unit != null && (e.Unit.StartsCloaked || (e.Unit.Tags & SquadUnitTags.Cloaked) != 0 || (e.Tags & SquadUnitTags.Cloaked) != 0);
                    bool tileVisible = _sim.Grid == null || _sim.IsTileVisible(Faction, _sim.Grid.TileX(e.Pos.X), _sim.Grid.TileZ(e.Pos.Z));
                    if (isCloaker && tileVisible && d < 12f && e.RevealedTimer <= 0.1f && !_sim.IsDetectedBy(Faction, e)
                        && (e.CloakDelayTimer > 0f || e.LastDamagedAt >= _sim.Time - 2.5f || e.RevealedTimer > 0f))
                    {
                        cloakedNear++;
                        if (d < cd) { cd = d; cloakedTarget = e; }
                    }
                    // Honestidade de neblina e camuflagem: ignora inimigos ocultos ou furtivos não detectados
                    if (!_sim.IsVisibleTo(Faction, e))
                        continue;
                    if (d < 9f) enemiesNear++;
                    if (d < ed) { ed = d; enemy = e; }
                    if (d < 14f && e.EffectiveAltitudeLayer == SquadAltitudeLayer.Cosmic && e.GravityPulledTimer <= 0.1f && !e.IsMagicImmune) cosmicEnemy = e;
                    if (d < 12f && e.EffectiveAltitudeLayer == SquadAltitudeLayer.Air)
                        airEnemy = e;
                    if (d < 11f && e.Mana >= 30f && (manaEnemy == null || e.Mana > manaEnemy.Mana)) manaEnemy = e;
                    if (d < 11f && (e.ShieldHp > 10f || e.RallyBuffTimer > 0.5f || e.StimpackTimer > 0.5f || e.IsSummoned)) buffedEnemy = e;
                }

                for (int s = h.Hero.Abilities.Count - 1; s >= 0; s--)
                {
                    if (_sim.CanCast(h, s) != SquadCommandResult.Ok) continue;
                    var a = h.Hero.Abilities[s];
                    switch (a.Kind)
                    {
                        case SquadAbilityKind.Heal:
                            if (h.Hp01 < 0.65f || allyLow != null)
                            { _sim.OrderCast(h, s, allyLow?.Id ?? h.Id, allyLow?.Pos ?? h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Shield:
                            if (h.ShieldHp < 10f && (enemiesNear >= 1 || h.Hp01 < 0.78f))
                            { _sim.OrderCast(h, s, h.Id, h.Pos); s = -1; }
                            else if (allyLow != null && allyLow.ShieldHp < 10f)
                            { _sim.OrderCast(h, s, allyLow.Id, allyLow.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Rally:
                            if (enemiesNear >= 2)
                            { _sim.OrderCast(h, s, 0, h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Taunt:
                            if (enemiesNear >= 2 && h.Hp01 >= 0.45f)
                            { _sim.OrderCast(h, s, 0, h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Stimpack:
                            if (enemy != null && h.Hp01 >= 0.55f && h.StimpackTimer <= 0.1f)
                            { _sim.OrderCast(h, s, 0, h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.SiegeToggle:
                            if (enemy != null && !h.SiegeModeActive && ed > 6f)
                            { _sim.OrderCast(h, s, 0, h.Pos); s = -1; }
                            else if (h.SiegeModeActive && (enemy == null || ed < 4f))
                            { _sim.OrderCast(h, s, 0, h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Summon:
                            if (enemy != null || enemiesNear >= 1)
                            { _sim.OrderCast(h, s, 0, enemy != null ? Vec2.Lerp(h.Pos, enemy.Pos, 0.4f) : h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Reveal:
                            if (cloakedNear > 0 && cloakedTarget != null && cloakedTarget.RevealedTimer <= 0.1f && !_sim.IsDetectedBy(Faction, cloakedTarget))
                            { _sim.OrderCast(h, s, 0, cloakedTarget.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Dispel:
                            if (heroHasDebuff)
                            { _sim.OrderCast(h, s, h.Id, h.Pos); s = -1; }
                            else if (buffedEnemy != null)
                            { _sim.OrderCast(h, s, buffedEnemy.Id, buffedEnemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.GravityPull:
                            if (cosmicEnemy != null && cosmicEnemy.GravityPulledTimer <= 0.1f && !cosmicEnemy.IsMagicImmune)
                            { _sim.OrderCast(h, s, cosmicEnemy.Id, cosmicEnemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Ensnare:
                            if (airEnemy != null && airEnemy.EnsnareTimer <= 0.2f)
                            { _sim.OrderCast(h, s, airEnemy.Id, airEnemy.Pos); s = -1; }
                            else if (enemy != null && enemy.EffectiveAltitudeLayer == SquadAltitudeLayer.Ground && enemy.EnsnareTimer <= 0.2f)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.ManaBurn:
                            if (manaEnemy != null)
                            { _sim.OrderCast(h, s, manaEnemy.Id, manaEnemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Silence:
                            if (manaEnemy != null && manaEnemy.SilenceTimer <= 0.2f)
                            { _sim.OrderCast(h, s, manaEnemy.Id, manaEnemy.Pos); s = -1; }
                            else if (enemy != null && enemy.Unit != null && enemy.Unit.Role == SquadUnitRole.Caster && enemy.SilenceTimer <= 0.2f)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.SuicideDetonate:
                            if (enemiesNear >= 2 && h.Hp01 <= 0.35f)
                            { _sim.OrderCast(h, s, 0, h.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.BlinkStrike:
                            if (enemy != null && ed >= 3.5f && h.Hp01 >= 0.45f && !enemy.IsMagicImmune)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.AreaDamage:
                        {
                            var aoeTarget = FindBestAreaDamageTarget(h, a, Math.Max(2, a.AutocastMinEnemies));
                            if (aoeTarget != null)
                            { _sim.OrderCast(h, s, aoeTarget.Id, aoeTarget.Pos); s = -1; }
                            break;
                        }
                        case SquadAbilityKind.ArmorShred:
                            if (enemy != null && enemy.ArmorShredTimer <= 0.2f)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.PoisonDoT:
                            if (enemy != null && enemy.PoisonTimer <= 0.2f && !enemy.IsMagicImmune)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Slow:
                            if (enemy != null && enemy.SlowTimer <= 0.2f && !enemy.IsMagicImmune)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Stun:
                            if (enemy != null && enemy.StunTimer <= 0.1f && !enemy.IsMagicImmune)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                        case SquadAbilityKind.Damage:
                        default:
                            if (enemy != null && !enemy.IsMagicImmune)
                            { _sim.OrderCast(h, s, enemy.Id, enemy.Pos); s = -1; }
                            break;
                    }
                }
            }
        }

        private SquadEntity FindEnemyBase()
        {
            var enemy = Faction == SquadFaction.Void ? SquadFaction.Expedition : SquadFaction.Void;
            SquadEntity best = null;
            foreach (var e in _sim.Entities)
            {
                if (e.Faction != enemy || !e.IsBuilding || !e.Alive) continue;
                if (e.IsPrimaryCitadel) return e;
                if (best == null || (e.Building.IsMain && !best.Building.IsMain)) best = e;
            }
            return best;
        }
    }

    public sealed partial class SquadBattleSim
    {
        /// <summary>Treina sem gerar alerta (usado pela IA para não poluir o feed do jogador).</summary>
        public bool TryTrainSilently(SquadEntity building, string unitId)
        {
            if (CanTrain(building, unitId) != SquadCommandResult.Ok) return false;
            return TryTrain(building, unitId) == SquadCommandResult.Ok;
        }
    }
}
