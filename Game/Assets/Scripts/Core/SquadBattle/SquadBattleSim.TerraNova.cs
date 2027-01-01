using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;

namespace PlanetDiscover.Core.SquadBattle
{
    /// <summary>
    /// Extensão dedicada ao Modo RTS de Terra Nova:
    /// ações rápidas de Base (Colocar/Evoluir Base, Robô Minerador, Soldado, Torre),
    /// comandos exclusivos para tropas produzidas pela Base (nunca sequestram Heróis ou ondas automáticas),
    /// movimentação livre contínua e postura de Defesa do Esquadrão de Heróis.
    /// </summary>
    public sealed partial class SquadBattleSim
    {
        public const int BaseCarryOrganic = 6;
        private const float HeroFormationLateralSpacing = 1.8f;
        private const float HeroManualMoveGraceSeconds = 0.28f;

        public bool IsTerraNovaMode;
        public TerraNovaRtsTutorialState TerraNovaTutorial;

        public SquadEntity GetMainBase(SquadFaction faction)
        {
            SquadEntity fallback = null;
            foreach (var e in Entities)
            {
                if (!e.Alive || e.Faction != faction || !e.IsBuilding || e.Building == null || !e.Building.IsMain)
                    continue;
                if (e.IsPrimaryCitadel) return e;
                if (fallback == null) fallback = e;
            }
            return fallback;
        }

        public bool HasMainBuilding(SquadFaction faction) => GetMainBase(faction) != null;

        public SquadEntity GetEnemyMainBase(SquadFaction humanFaction)
        {
            var enemy = humanFaction == SquadFaction.Expedition ? SquadFaction.Void : SquadFaction.Expedition;
            return GetMainBase(enemy);
        }

        public SquadEntity GetBarracks(SquadFaction faction)
        {
            string barracksId = SquadCatalog.BarracksOf(faction);
            SquadEntity unfinished = null;
            foreach (var e in Entities)
            {
                if (!e.Alive || e.Faction != faction || !e.IsBuilding || e.DefId != barracksId) continue;
                if (!e.UnderConstruction) return e;
                if (unfinished == null) unfinished = e;
            }
            return unfinished;
        }

        public List<SquadEntity> GetAllBarracks(SquadFaction faction, bool completedOnly = false)
        {
            string barracksId = SquadCatalog.BarracksOf(faction);
            var list = new List<SquadEntity>();
            foreach (var e in Entities)
            {
                if (!e.Alive || e.Faction != faction || !e.IsBuilding || e.DefId != barracksId) continue;
                if (completedOnly && e.UnderConstruction) continue;
                list.Add(e);
            }
            return list;
        }

        /// <summary>
        /// Passo 1 / Botão Rápido: quando não há Base Principal, posiciona e inicia a construção real da Cidadela
        /// no ponto válido mais próximo do spawn (sem conceder recursos gratuitos); se já existir, evolui Cidadela/Quartel.
        /// </summary>
        public bool TryQuickEstablishOrUpgradeBase(SquadFaction faction, out string feedback)
        {
            var main = GetMainBase(faction);
            if (main == null)
                return TryEstablishInitialMainBase(faction, out feedback);

            if (main.UnderConstruction)
            {
                int pct = (int)Math.Round(Math.Max(0f, Math.Min(1f, main.BuildProgress)) * 100f);
                if (!HasWorkerBuildingOrRepairing(faction, main))
                {
                    var helper = FindBestBuilderWorker(faction, main.Pos);
                    if (helper != null && OrderRepair(new[] { helper.Id }, main.Id, queue: false) == SquadCommandResult.Ok)
                    {
                        feedback = LocalizationCatalog.T(
                            $"Base Principal em construção ({pct}%) - coletor enviado para acelerar a obra!",
                            $"Main Base under construction ({pct}%) - collector dispatched to speed it up!");
                        return false;
                    }
                }
                feedback = LocalizationCatalog.T(
                    $"Base Principal em construção ({pct}%).",
                    $"Main Base under construction ({pct}%).");
                return false;
            }

            var r = TryUpgradeStructureCore(faction, SquadStructureBranch.Citadel, emitAlert: false);
            if (r == SquadCommandResult.Ok)
            {
                feedback = FormatUpgradeStartedFeedback(
                    faction,
                    SquadStructureBranch.Citadel,
                    "Centro de Comando",
                    "Command Center");
                return true;
            }

            var r2 = TryUpgradeStructureCore(faction, SquadStructureBranch.GroundBarracks, emitAlert: false);
            if (r2 == SquadCommandResult.Ok)
            {
                feedback = FormatUpgradeStartedFeedback(
                    faction,
                    SquadStructureBranch.GroundBarracks,
                    "Quartel",
                    "Barracks");
                return true;
            }

            bool citadelResourceErr = r == SquadCommandResult.NotEnoughMinerals
                || r == SquadCommandResult.NotEnoughMetals
                || r == SquadCommandResult.NotEnoughOrganic;
            bool barracksResourceErr = r2 == SquadCommandResult.NotEnoughMinerals
                || r2 == SquadCommandResult.NotEnoughMetals
                || r2 == SquadCommandResult.NotEnoughOrganic;
            var failure = citadelResourceErr && (r2 == SquadCommandResult.MissingRequirement || r2 == SquadCommandResult.Invalid)
                ? r
                : (r2 == SquadCommandResult.NotReady
                    || (r == SquadCommandResult.NotReady && !barracksResourceErr)
                    ? SquadCommandResult.NotReady
                    : r2);
            feedback = LocalizeUpgradeFailure(failure);
            return false;
        }

        private bool TryEstablishInitialMainBase(SquadFaction faction, out string feedback)
        {
            string mainId = SquadCatalog.MainOf(faction);
            var def = SquadCatalog.Building(mainId);
            if (def == null)
            {
                feedback = LocalizationCatalog.T(
                    "Definição da Base Principal não encontrada.",
                    "Main Base definition not found.");
                return false;
            }

            if (HasWorkerQueuedBuild(faction, mainId))
            {
                feedback = LocalizationCatalog.T(
                    "Um coletor já está indo erguer a Base Principal!",
                    "A collector is already on the way to construct the Main Base!");
                return true;
            }

            var p = Player(faction);
            if (!HasCompleted(faction, def.RequiresBuilding))
            {
                feedback = LocalizeCommandResult(SquadCommandResult.MissingRequirement);
                return false;
            }
            if (p.Minerals < def.CostMinerals)
            {
                feedback = LocalizeCommandResult(SquadCommandResult.NotEnoughMinerals);
                return false;
            }
            if (p.Metals < def.CostMetals)
            {
                feedback = LocalizeCommandResult(SquadCommandResult.NotEnoughMetals);
                return false;
            }

            Vec2 desired = ResolveInitialBaseAnchor(faction);
            if (!SquadPlacementRules.TryFindNearestValid(this, faction, mainId, desired, 18, out Vec2 buildPos))
            {
                var eval = SquadPlacementRules.Evaluate(this, faction, mainId, desired);
                feedback = LocalizePlacementFail(eval.OverallReason);
                return false;
            }

            var builder = FindBestBuilderWorker(faction, buildPos);
            if (builder != null)
            {
                var res = OrderBuild(builder, mainId, buildPos, queue: false);
                if (res == SquadCommandResult.Ok)
                {
                    feedback = LocalizationCatalog.T(
                        "Coletor enviado para construir a Base Principal!",
                        "Collector dispatched to construct the Main Base!");
                    return true;
                }
                feedback = LocalizeCommandResult(res);
                return false;
            }

            feedback = HasAnyAliveWorker(faction)
                ? LocalizationCatalog.T(
                    "Todos os coletores estão ocupados em outras obras. Aguarde para construir a Base Principal.",
                    "All collectors are busy with other constructions. Wait to build the Main Base.")
                : LocalizationCatalog.T(
                    "Nenhum coletor vivo disponível para construir a Base Principal.",
                    "No living collector available to construct the Main Base.");
            return false;
        }

        private Vec2 ResolveInitialBaseAnchor(SquadFaction faction)
        {
            if (ActiveMap != null)
                return faction == SquadFaction.Void ? ActiveMap.VoidStart : ActiveMap.ExpeditionStart;

            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (e.Alive && e.Faction == faction && (e.IsHero || e.IsWorker))
                    return e.Pos;
            }
            return new Vec2(Grid.WorldWidth * 0.25f, Grid.WorldHeight * 0.25f);
        }

        private static bool HasQueuedBuildOrder(SquadEntity w)
        {
            for (int i = 0; i < w.Queue.Count; i++)
                if (w.Queue[i].Type == SquadOrderType.Build) return true;
            return false;
        }

        private SquadEntity FindBestBuilderWorker(SquadFaction faction, Vec2 target)
        {
            SquadEntity bestIdle = null;
            float bestIdleDist = float.MaxValue;
            SquadEntity bestFree = null;
            float bestFreeDist = float.MaxValue;
            SquadEntity bestNoRepair = null;
            float bestNoRepairDist = float.MaxValue;
            SquadEntity bestAny = null;
            float bestAnyDist = float.MaxValue;

            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (!e.Alive || e.Faction != faction || !e.IsWorker) continue;
                float d2 = Vec2.SqrDistance(e.Pos, target);
                bool idle = e.Order.Type == SquadOrderType.None || e.Order.Type == SquadOrderType.Stop || e.Order.Type == SquadOrderType.Hold;
                bool hasQueuedBuild = HasQueuedBuildOrder(e);
                bool isRepairing = e.Order.Type == SquadOrderType.Repair;
                bool isBuilding = e.Order.Type == SquadOrderType.Build;
                if (idle && !hasQueuedBuild && d2 < bestIdleDist)
                {
                    bestIdleDist = d2;
                    bestIdle = e;
                }
                if (!isBuilding && !isRepairing && !hasQueuedBuild && d2 < bestFreeDist)
                {
                    bestFreeDist = d2;
                    bestFree = e;
                }
                if (!isBuilding && !isRepairing && d2 < bestNoRepairDist)
                {
                    bestNoRepairDist = d2;
                    bestNoRepair = e;
                }
                if (!isBuilding && d2 < bestAnyDist)
                {
                    bestAnyDist = d2;
                    bestAny = e;
                }
            }
            return bestIdle ?? bestFree ?? bestNoRepair ?? bestAny;
        }

        /// <summary>
        /// Passo 2 / Botão Rápido: treina um Robô Minerador na Base Principal (iterando todas as cidadelas completas).
        /// A notificação do tutorial ocorre uma única vez dentro de <see cref="TryTrain"/>.
        /// </summary>
        public bool TryQuickTrainMinerRobot(SquadFaction faction, out string feedback)
        {
            string workerId = SquadCatalog.WorkerOf(faction);
            SquadEntity anyMain = null;
            SquadEntity completedMain = null;
            SquadCommandResult bestResult = SquadCommandResult.Invalid;

            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (!e.Alive || e.Faction != faction || !e.IsBuilding || e.Building == null || !e.Building.IsMain)
                    continue;
                if (anyMain == null) anyMain = e;
                if (e.UnderConstruction) continue;
                if (completedMain == null) completedMain = e;

                var check = CanTrain(e, workerId);
                if (check == SquadCommandResult.Ok)
                {
                    var res = TryTrain(e, workerId);
                    if (res == SquadCommandResult.Ok)
                    {
                        feedback = LocalizationCatalog.T(
                            "Robô Minerador em produção na Base!",
                            "Miner Robot queued at the Base!");
                        return true;
                    }
                    bestResult = PickActionableFailure(bestResult, res);
                }
                else
                {
                    bestResult = PickActionableFailure(bestResult, check);
                }
            }

            if (anyMain == null)
            {
                feedback = LocalizationCatalog.T(
                    "Base Principal não encontrada. Coloque a Cidadela primeiro.",
                    "Main Base not found. Place the Citadel first.");
                return false;
            }
            if (completedMain == null)
            {
                int pct = (int)Math.Round(Math.Max(0f, Math.Min(1f, anyMain.BuildProgress)) * 100f);
                if (HasWorkerBuildingOrRepairing(faction, anyMain))
                {
                    feedback = LocalizationCatalog.T(
                        $"Base Principal em construção ({pct}%) - aguarde finalizar para treinar o Minerador.",
                        $"Main Base is under construction ({pct}%) - wait for completion to train a Miner.");
                }
                else
                {
                    var helper = FindBestBuilderWorker(faction, anyMain.Pos);
                    if (helper != null && OrderRepair(new[] { helper.Id }, anyMain.Id, queue: false) == SquadCommandResult.Ok)
                    {
                        feedback = LocalizationCatalog.T(
                            $"Base Principal em construção ({pct}%) - coletor enviado para acelerar a obra! Treine o Minerador ao concluir.",
                            $"Main Base is under construction ({pct}%) - collector dispatched to speed up construction! Train a Miner once finished.");
                    }
                    else
                    {
                        feedback = LocalizationCatalog.T(
                            $"Base Principal em construção ({pct}%) - aguarde finalizar para treinar o Minerador.",
                            $"Main Base is under construction ({pct}%) - wait for completion to train a Miner.");
                    }
                }
                return false;
            }

            feedback = LocalizeCommandResult(bestResult);
            return false;
        }

        private bool HasAnyAliveWorker(SquadFaction faction)
        {
            for (int i = 0; i < Entities.Count; i++)
            {
                var w = Entities[i];
                if (w.Alive && w.Faction == faction && w.IsWorker)
                    return true;
            }
            return false;
        }

        private bool HasWorkerQueuedBuild(SquadFaction faction, string buildingId)
        {
            if (string.IsNullOrEmpty(buildingId)) return false;
            for (int i = 0; i < Entities.Count; i++)
            {
                var w = Entities[i];
                if (!w.Alive || w.Faction != faction || !w.IsWorker) continue;
                if (w.Order.Type == SquadOrderType.Build && w.Order.BuildingId == buildingId)
                    return true;
                for (int q = 0; q < w.Queue.Count; q++)
                {
                    var qo = w.Queue[q];
                    if (qo.Type == SquadOrderType.Build && qo.BuildingId == buildingId)
                        return true;
                }
            }
            return false;
        }

        private static bool OrderMatchesBuilding(SquadOrder o, SquadEntity building)
        {
            if (o.Type == SquadOrderType.Repair)
                return o.TargetId == building.Id;
            if (o.Type == SquadOrderType.Build)
            {
                if (o.TargetId != 0)
                    return o.TargetId == building.Id;
                if (o.BuildingId != building.DefId)
                    return false;
                float snapTol = Math.Max(0.5f, SquadGrid.TileSize * 0.5f);
                return Vec2.SqrDistance(o.Point, building.Pos) <= snapTol * snapTol;
            }
            return false;
        }

        private bool HasWorkerBuildingOrRepairing(SquadFaction faction, SquadEntity building)
        {
            if (building == null) return false;
            for (int i = 0; i < Entities.Count; i++)
            {
                var w = Entities[i];
                if (!w.Alive || w.Faction != faction || !w.IsWorker) continue;
                if (OrderMatchesBuilding(w.Order, building)) return true;
            }
            return false;
        }

        /// <summary>
        /// Passo 3 / Botão Rápido: treina um Soldado iterando TODOS os Quartéis completos
        /// (uma fila cheia no Quartel #1 não bloqueia o Quartel #2).
        /// A notificação do tutorial ocorre uma única vez dentro de <see cref="TryTrain"/>.
        /// </summary>
        public bool TryQuickTrainSoldier(SquadFaction faction, out string feedback)
        {
            var allBarracks = GetAllBarracks(faction, completedOnly: true);
            if (allBarracks.Count == 0)
            {
                bool hasUnfinished = GetBarracks(faction) != null;
                feedback = hasUnfinished
                    ? LocalizationCatalog.T(
                        "Quartel ainda está em construção.",
                        "Barracks is still under construction.")
                    : LocalizationCatalog.T(
                        "Construa um Quartel primeiro para treinar soldados.",
                        "Build a Barracks first to train soldiers.");
                return false;
            }

            string[] preferredOrder = faction == SquadFaction.Void
                ? new[]
                {
                    "arc_inf_acolyte",
                    "arc_inf_marksman",
                    "arc_inf_stalker",
                    "arc_inf_templar",
                    "archon_aa_orbital_flak",
                    SquadCatalog.VoidMelee,
                    SquadCatalog.VoidRanged
                }
                : new[]
                {
                    "anu_cls_vanguarda",
                    "anu_cls_sucateiro",
                    "anu_inf_stealth",
                    "anu_aa_orbital_flak",
                    "anu_cls_atirador_fotons",
                    SquadCatalog.ExpMelee,
                    SquadCatalog.ExpRanged
                };

            SquadCommandResult bestResult = SquadCommandResult.Invalid;

            for (int b = 0; b < allBarracks.Count; b++)
            {
                var barracks = allBarracks[b];
                string chosenId = null;

                for (int p = 0; p < preferredOrder.Length; p++)
                {
                    string cand = preferredOrder[p];
                    if (SquadCatalog.Unit(cand) == null) continue;
                    var check = CanTrain(barracks, cand);
                    if (check == SquadCommandResult.Ok)
                    {
                        chosenId = cand;
                        break;
                    }
                    bestResult = PickActionableFailure(bestResult, check);
                }

                if (chosenId == null && barracks.Building?.Trains != null)
                {
                    for (int i = 0; i < barracks.Building.Trains.Length; i++)
                    {
                        string cand = barracks.Building.Trains[i];
                        var u = SquadCatalog.Unit(cand);
                        if (u == null || u.Role == SquadUnitRole.Worker) continue;
                        var check = CanTrain(barracks, cand);
                        if (check == SquadCommandResult.Ok)
                        {
                            chosenId = cand;
                            break;
                        }
                        bestResult = PickActionableFailure(bestResult, check);
                    }
                }

                if (chosenId == null) continue;

                var res = TryTrain(barracks, chosenId);
                if (res == SquadCommandResult.Ok)
                {
                    var uDef = SquadCatalog.Unit(chosenId);
                    string unitName = !string.IsNullOrEmpty(uDef?.NamePt)
                        ? uDef.NamePt
                        : (faction == SquadFaction.Void ? "Saqueador Abissal" : "Vanguarda");
                    feedback = LocalizationCatalog.T(
                        $"Soldado ({unitName}) em treinamento!",
                        $"Soldier ({LocalizationCatalog.TranslateText(unitName, GameLanguage.EN)}) queued!");
                    return true;
                }
                bestResult = PickActionableFailure(bestResult, res);
            }

            feedback = LocalizeCommandResult(bestResult);
            return false;
        }

        /// <summary>
        /// Retorna todas as estruturas de produção de tropas (Quartel, Covil de Monstros e Hangar de Naves).
        /// </summary>
        public List<SquadEntity> GetAllProductionBuildings(SquadFaction faction, bool completedOnly = false)
        {
            var list = new List<SquadEntity>();
            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (!e.Alive || e.Faction != faction || !e.IsBuilding || e.Building == null) continue;
                if (completedOnly && e.UnderConstruction) continue;
                var br = e.Building.StructureBranch;
                if (br == SquadStructureBranch.GroundBarracks
                    || br == SquadStructureBranch.MonsterDen
                    || br == SquadStructureBranch.ShipHangar)
                {
                    list.Add(e);
                }
            }
            return list;
        }

        /// <summary>
        /// Botão Rápido: constrói uma Torre de Defesa se não houver nenhuma; caso já exista, evolui as Torres.
        /// </summary>
        public bool TryQuickBuildDefenseTower(SquadFaction faction, out string feedback)
        {
            string towerId = SquadCatalog.TowerOf(faction);
            SquadEntity anyTower = null;
            bool hasCompletedTower = false;
            for (int i = 0; i < Entities.Count; i++)
            {
                var e = Entities[i];
                if (!e.Alive || e.Faction != faction || !e.IsBuilding) continue;
                if (e.DefId != towerId && (e.Building == null || e.Building.StructureBranch != SquadStructureBranch.Tower)) continue;
                if (anyTower == null) anyTower = e;
                if (!e.UnderConstruction) { hasCompletedTower = true; break; }
            }

            if (!hasCompletedTower && anyTower == null)
            {
                if (HasWorkerQueuedBuild(faction, towerId))
                {
                    feedback = LocalizationCatalog.T(
                        "Um coletor já está indo construir uma Torre de Defesa!",
                        "A collector is already on the way to build a Defense Tower!");
                    return false;
                }
                var def = SquadCatalog.Building(towerId);
                if (def == null)
                {
                    feedback = LocalizationCatalog.T(
                        "Definição de Torre de Defesa não encontrada.",
                        "Defense Tower definition not found.");
                    return false;
                }
                var p = Player(faction);
                if (!HasCompleted(faction, def.RequiresBuilding))
                {
                    feedback = LocalizeCommandResult(SquadCommandResult.MissingRequirement);
                    return false;
                }
                if (p.Minerals < def.CostMinerals)
                {
                    feedback = LocalizeCommandResult(SquadCommandResult.NotEnoughMinerals);
                    return false;
                }
                if (p.Metals < def.CostMetals)
                {
                    feedback = LocalizeCommandResult(SquadCommandResult.NotEnoughMetals);
                    return false;
                }

                var myBase = GetMainBase(faction);
                Vec2 anchor = myBase != null ? myBase.Pos : ResolveInitialBaseAnchor(faction);
                Vec2 center = new Vec2(Grid.WorldWidth * 0.5f, Grid.WorldHeight * 0.5f);
                Vec2 toCenter = (center - anchor).Normalized;
                if (toCenter.SqrLength < 0.01f)
                    toCenter = faction == SquadFaction.Void ? new Vec2(-0.707f, -0.707f) : new Vec2(0.707f, 0.707f);
                Vec2 desired = anchor + toCenter * 10f;

                if (!SquadPlacementRules.TryFindNearestValid(this, faction, towerId, desired, 16, out Vec2 buildPos))
                {
                    var eval = SquadPlacementRules.Evaluate(this, faction, towerId, desired);
                    feedback = LocalizePlacementFail(eval.OverallReason);
                    return false;
                }

                var builder = FindBestBuilderWorker(faction, buildPos);
                if (builder != null)
                {
                    var buildRes = OrderBuild(builder, towerId, buildPos, queue: false);
                    if (buildRes == SquadCommandResult.Ok)
                    {
                        feedback = LocalizationCatalog.T(
                            "Coletor enviado para construir Torre de Defesa!",
                            "Collector dispatched to build a Defense Tower!");
                        return true;
                    }
                    feedback = LocalizeCommandResult(buildRes);
                    return false;
                }

                feedback = HasAnyAliveWorker(faction)
                    ? LocalizationCatalog.T(
                        "Todos os coletores estão ocupados em outras obras. Aguarde para construir a Torre de Defesa.",
                        "All collectors are busy with other constructions. Wait to build the Defense Tower.")
                    : LocalizationCatalog.T(
                        "Nenhum coletor vivo disponível para construir a Torre de Defesa.",
                        "No living collector available to build a Defense Tower.");
                return false;
            }

            if (!hasCompletedTower && anyTower != null)
            {
                int pct = (int)Math.Round(Math.Max(0f, Math.Min(1f, anyTower.BuildProgress)) * 100f);
                if (!HasWorkerBuildingOrRepairing(faction, anyTower))
                {
                    var helper = FindBestBuilderWorker(faction, anyTower.Pos);
                    if (helper != null && OrderRepair(new[] { helper.Id }, anyTower.Id, queue: false) == SquadCommandResult.Ok)
                    {
                        feedback = LocalizationCatalog.T(
                            $"Torre de Defesa em construção ({pct}%) - coletor enviado para acelerar a obra!",
                            $"Defense Tower under construction ({pct}%) - collector dispatched to speed up construction!");
                        return false;
                    }
                }
                feedback = LocalizationCatalog.T(
                    $"Torre de Defesa em construção ({pct}%).",
                    $"Defense Tower under construction ({pct}%).");
                return false;
            }

            var res = TryUpgradeStructure(faction, SquadStructureBranch.Tower);
            if (res == SquadCommandResult.Ok)
            {
                feedback = FormatUpgradeStartedFeedback(
                    faction,
                    SquadStructureBranch.Tower,
                    "Torres de Defesa",
                    "Defense Towers");
                return true;
            }
            feedback = LocalizeUpgradeFailure(res);
            return false;
        }

        /// <summary>
        /// Coleta apenas tropas de combate produzidas pela Base (EXCLUI Heróis, Robôs Mineradores, invocações e unidades de onda!).
        /// Assim o Esquadrão de Heróis e as ondas automáticas mantêm comportamento independente das ordens rápidas da Base.
        /// </summary>
        public List<int> GetBaseCombatTroopIds(SquadFaction faction)
        {
            var list = new List<int>();
            foreach (var e in Entities)
            {
                if (!e.Alive || e.Faction != faction) continue;
                if (e.Kind != SquadEntityKind.Unit) continue; // exclui Heróis (Hero), Construções e Recursos
                if (e.IsWorker) continue;
                if (e.IsWaveUnit) continue;
                if (e.IsSummoned || (e.Tags & SquadUnitTags.Summoned) != 0) continue;
                list.Add(e.Id);
            }
            return list;
        }

        /// <summary>
        /// Passo 4 / Botão Rápido: envia todas as tropas da Base para atacar a Base Inimiga (Heróis mantêm movimento livre).
        /// </summary>
        public int CommandBaseTroopsAttackEnemyBase(SquadFaction faction)
        {
            var enemyBase = GetEnemyMainBase(faction);
            Vec2 targetPos = enemyBase != null
                ? enemyBase.Pos
                : (ActiveMap != null
                    ? (faction == SquadFaction.Expedition ? ActiveMap.VoidStart : ActiveMap.ExpeditionStart)
                    : (faction == SquadFaction.Expedition ? new Vec2(Grid.WorldWidth - 20f, Grid.WorldHeight - 20f) : new Vec2(20f, 20f)));

            var troops = GetBaseCombatTroopIds(faction);
            if (troops.Count > 0)
                IssueGroupOrder(troops, SquadOrder.AttackMove(targetPos), queue: false);

            var allProd = GetAllProductionBuildings(faction, completedOnly: false);
            for (int i = 0; i < allProd.Count; i++)
                SetRally(allProd[i], targetPos, enemyBase != null ? enemyBase.Id : 0);

            if (faction == HumanFaction)
                TerraNovaTutorial?.NotifyAttackCommandIssued(troops.Count);
            Alert(faction, troops.Count > 0
                ? LocalizationCatalog.T(
                    $"[ATAQUE] {troops.Count} tropas avançando contra a Base Inimiga!",
                    $"[ATTACK] {troops.Count} troops advancing against the Enemy Base!")
                : LocalizationCatalog.T(
                    "[ATAQUE] Ponto de ataque marcado na Base Inimiga! Novas tropas avançarão automaticamente.",
                    "[ATTACK] Attack point marked on the Enemy Base! New troops will advance automatically."));
            return troops.Count;
        }

        /// <summary>
        /// Botão Rápido: recua as tropas da Base para defender o perímetro da Base aliada (Heróis mantêm movimento livre).
        /// </summary>
        public int CommandBaseTroopsDefendBase(SquadFaction faction)
        {
            var myBase = GetMainBase(faction);
            Vec2 anchor = myBase != null
                ? myBase.Pos
                : (ActiveMap != null
                    ? (faction == SquadFaction.Void ? ActiveMap.VoidStart : ActiveMap.ExpeditionStart)
                    : new Vec2(Grid.WorldWidth * 0.5f, Grid.WorldHeight * 0.5f));
            Vec2 center = new Vec2(Grid.WorldWidth * 0.5f, Grid.WorldHeight * 0.5f);
            Vec2 toCenter = (center - anchor).Normalized;
            if (toCenter.SqrLength < 0.01f)
                toCenter = faction == SquadFaction.Void ? new Vec2(-0.707f, -0.707f) : new Vec2(0.707f, 0.707f);
            Vec2 defendPos = anchor + toCenter * 10f;

            var troops = GetBaseCombatTroopIds(faction);
            if (troops.Count > 0)
                IssueGroupOrder(troops, SquadOrder.AttackMove(defendPos), queue: false);

            var allProd = GetAllProductionBuildings(faction, completedOnly: false);
            for (int i = 0; i < allProd.Count; i++)
                SetRally(allProd[i], defendPos, 0);

            Alert(faction, troops.Count > 0
                ? LocalizationCatalog.T(
                    $"[DEFESA] {troops.Count} tropas recuando para defender a Base!",
                    $"[DEFENSE] {troops.Count} troops falling back to defend the Base!")
                : LocalizationCatalog.T(
                    "[DEFESA] Perímetro defensivo definido na Base.",
                    "[DEFENSE] Defensive perimeter set at the Base."));
            return troops.Count;
        }

        /// <summary>
        /// Botão Rápido: ordena que as tropas da Base escoltem e lutem ao lado do Herói líder!
        /// </summary>
        public int CommandBaseTroopsFollowHero(SquadFaction faction, int leadHeroId)
        {
            SquadEntity hero = leadHeroId != 0 ? GetAlive(leadHeroId) : null;
            if (hero == null || hero.Faction != faction || !hero.IsHero)
            {
                hero = null;
                foreach (var e in Entities)
                    if (e.Alive && e.Faction == faction && e.IsHero) { hero = e; break; }
            }
            if (hero == null)
            {
                Alert(faction, LocalizationCatalog.T(
                    "[ESCOLTA] Nenhum herói vivo disponível para escoltar.",
                    "[ESCORT] No living hero available to escort."));
                return 0;
            }

            var troops = GetBaseCombatTroopIds(faction);
            if (troops.Count > 0)
            {
                var followOrder = SquadOrder.AttackMove(hero.Pos);
                followOrder.TargetId = hero.Id;
                IssueGroupOrder(troops, followOrder, queue: false);
            }

            var allProd = GetAllProductionBuildings(faction, completedOnly: false);
            for (int i = 0; i < allProd.Count; i++)
                SetRally(allProd[i], hero.Pos, hero.Id);

            Alert(faction, troops.Count > 0
                ? LocalizationCatalog.T(
                    $"[ESCOLTA] {troops.Count} tropas reagrupando com {hero.NamePt}!",
                    $"[ESCORT] {troops.Count} troops regrouping with {hero.NamePt}!")
                : LocalizationCatalog.T(
                    $"[ESCOLTA] Novas tropas irão escoltar {hero.NamePt}!",
                    $"[ESCORT] New troops will escort {hero.NamePt}!"));
            return troops.Count;
        }

        /// <summary>
        /// Alterna a postura ativa de Defesa/Bloqueio de um Herói (+45% redução de dano recebido).
        /// Ao ativar, cancela perseguição/movimento para manter guarda firme. Retorna o novo estado da postura.
        /// </summary>
        public bool ToggleHeroGuardStance(SquadFaction f, int heroId)
        {
            var e = GetAlive(heroId);
            if (e == null || e.Faction != f || !e.IsHero) return false;
            if (e.StunTimer > 0f)
            {
                Alert(f, LocalizationCatalog.T(
                    $"[{e.NamePt}] Atordoado - não é possível alternar a Postura de Defesa.",
                    $"[{e.NamePt}] Stunned - cannot toggle Guard Stance."), e.Pos);
                return e.IsDefendingStance;
            }

            e.IsDefendingStance = !e.IsDefendingStance;
            if (e.IsDefendingStance)
            {
                e.TargetId = 0;
                e.Velocity = Vec2.Zero;
                e.Path.Clear();
                e.PathIndex = 0;
                e.Queue.Clear();
                e.Order = SquadOrder.Hold();
                Alert(f, LocalizationCatalog.T(
                    $"[{e.NamePt}] Postura de Defesa ATIVA (+45% redução de dano).",
                    $"[{e.NamePt}] Guard Stance ACTIVE (+45% damage reduction)."), e.Pos);
            }
            else
            {
                if (e.Order.Type == SquadOrderType.Hold)
                    e.Order = new SquadOrder();
                Alert(f, LocalizationCatalog.T(
                    $"[{e.NamePt}] Postura de Defesa desativada.",
                    $"[{e.NamePt}] Guard Stance disabled."), e.Pos);
            }
            return e.IsDefendingStance;
        }

        /// <summary>
        /// Movimento livre em tempo real do Esquadrão de Heróis (WASD), independente das ordens RTS da Base.
        /// </summary>
        public bool MoveHeroSquadFreely(SquadFaction faction, IList<int> heroIds, Vec2 worldDir, float dt)
            => MoveHeroSquadFreely(faction, heroIds, null, worldDir, dt);

        /// <summary>
        /// Movimento livre em tempo real dos Heróis selecionados (ou todos os vivos se nenhum herói estiver selecionado).
        /// Mantém espaçamento lateral (~1.8m), respeita Slow/Ensnare/Rally via MoveSpeedOf, voo sobre obstáculos e folga de raio.
        /// </summary>
        public bool MoveHeroSquadFreely(SquadFaction faction, IList<int> heroIds, IList<int> selectedIds, Vec2 worldDir, float dt)
        {
            if (heroIds == null || heroIds.Count == 0) return false;
            if (float.IsNaN(dt) || float.IsInfinity(dt) || dt <= 0f) return false;
            if (float.IsNaN(worldDir.X) || float.IsInfinity(worldDir.X)
                || float.IsNaN(worldDir.Z) || float.IsInfinity(worldDir.Z)) return false;
            float len = worldDir.Length;
            if (float.IsNaN(len) || float.IsInfinity(len) || len < 0.01f) return false;
            dt = Math.Min(dt, 0.1f);
            Vec2 dir = worldDir * (1f / len);
            Vec2 side = new Vec2(dir.Z, -dir.X);

            var allAlive = new List<SquadEntity>(heroIds.Count);
            var selectedAlive = new List<SquadEntity>(heroIds.Count);
            var seenIds = new HashSet<int>();
            bool hasSelectionFilter = selectedIds != null && selectedIds.Count > 0;

            for (int i = 0; i < heroIds.Count; i++)
            {
                int id = heroIds[i];
                if (!seenIds.Add(id)) continue;
                var h = GetAlive(id);
                if (h == null || !h.IsHero || h.Faction != faction || h.StunTimer > 0f) continue;
                allAlive.Add(h);
                if (hasSelectionFilter && ContainsId(selectedIds, h.Id))
                    selectedAlive.Add(h);
            }

            var movers = selectedAlive.Count > 0 ? selectedAlive : allAlive;
            if (movers.Count == 0) return false;

            Vec2 centroid = Vec2.Zero;
            if (movers.Count > 1)
            {
                for (int i = 0; i < movers.Count; i++) centroid += movers[i].Pos;
                centroid = centroid * (1f / movers.Count);
                movers.Sort((a, b) =>
                {
                    float pa = (a.Pos.X - centroid.X) * side.X + (a.Pos.Z - centroid.Z) * side.Z;
                    float pb = (b.Pos.X - centroid.X) * side.X + (b.Pos.Z - centroid.Z) * side.Z;
                    return pa.CompareTo(pb);
                });
            }

            int moved = 0;
            for (int i = 0; i < movers.Count; i++)
            {
                var h = movers[i];
                float speed = MoveSpeedOf(h);
                if (float.IsNaN(speed) || float.IsInfinity(speed) || speed <= 0f)
                {
                    h.Velocity = Vec2.Zero;
                    continue;
                }

                CancelOrdersForManualMove(h);
                h.ManualMoveGraceTimer = HeroManualMoveGraceSeconds;

                Vec2 moveDir = dir;
                if (movers.Count > 1)
                {
                    float desiredOffset = (i - (movers.Count - 1) * 0.5f) * HeroFormationLateralSpacing;
                    float curOffset = (h.Pos.X - centroid.X) * side.X + (h.Pos.Z - centroid.Z) * side.Z;
                    float latBias = Math.Max(-1f, Math.Min(1f, (desiredOffset - curOffset) * 0.45f));
                    Vec2 blended = dir + side * (latBias * 0.35f);
                    float blen = blended.Length;
                    if (!float.IsNaN(blen) && !float.IsInfinity(blen) && blen > 0.01f) moveDir = blended * (1f / blen);
                }

                Vec2 prevPos = h.Pos;
                Vec2 next = prevPos + moveDir * (speed * dt);
                if (float.IsNaN(next.X) || float.IsInfinity(next.X)
                    || float.IsNaN(next.Z) || float.IsInfinity(next.Z))
                {
                    h.Velocity = Vec2.Zero;
                    continue;
                }
                float margin = h.IsEffectivelyFlying ? Math.Max(h.Radius + 0.5f, 1.5f) : Math.Max(2.5f, h.Radius + 0.5f);
                float maxW = Math.Max(margin, Grid.WorldWidth - margin);
                float maxH = Math.Max(margin, Grid.WorldHeight - margin);
                next.X = Math.Max(margin, Math.Min(maxW, next.X));
                next.Z = Math.Max(margin, Math.Min(maxH, next.Z));

                bool movedPos = false;
                if (h.IsEffectivelyFlying)
                {
                    if (Vec2.SqrDistance(next, prevPos) > 1e-6f)
                    {
                        h.Pos = next;
                        movedPos = true;
                    }
                }
                else if (CanStandWithClearance(next, h.Radius))
                {
                    h.Pos = next;
                    movedPos = true;
                }
                else
                {
                    var tryX = new Vec2(next.X, prevPos.Z);
                    var tryZ = new Vec2(prevPos.X, next.Z);
                    if (Math.Abs(tryX.X - prevPos.X) > 1e-4f && CanStandWithClearance(tryX, h.Radius))
                    {
                        h.Pos = tryX;
                        movedPos = true;
                    }
                    else if (Math.Abs(tryZ.Z - prevPos.Z) > 1e-4f && CanStandWithClearance(tryZ, h.Radius))
                    {
                        h.Pos = tryZ;
                        movedPos = true;
                    }
                }

                if (movedPos)
                {
                    Vec2 actualDelta = h.Pos - prevPos;
                    h.Velocity = actualDelta * (1f / dt);
                    h.FacingDeg = (float)(Math.Atan2(actualDelta.X, actualDelta.Z) * (180.0 / Math.PI));
                    moved++;
                }
                else
                {
                    h.Velocity = Vec2.Zero;
                    h.FacingDeg = (float)(Math.Atan2(dir.X, dir.Z) * (180.0 / Math.PI));
                }
            }
            return moved > 0;
        }

        private bool CanStandWithClearance(Vec2 center, float radius)
        {
            return Grid.IsCircleWalkable(center, radius);
        }

        private static void CancelOrdersForManualMove(SquadEntity h)
        {
            if (h == null) return;
            h.IsDefendingStance = false;
            switch (h.Order.Type)
            {
                case SquadOrderType.Move:
                case SquadOrderType.AttackMove:
                case SquadOrderType.Patrol:
                case SquadOrderType.Attack:
                case SquadOrderType.Cast:
                case SquadOrderType.LanePush:
                case SquadOrderType.Hold:
                    h.Order = new SquadOrder();
                    h.TargetId = 0;
                    h.Path.Clear();
                    h.PathIndex = 0;
                    h.Queue.Clear();
                    break;
            }
        }

        private static bool ContainsId(IList<int> list, int id)
        {
            for (int i = 0; i < list.Count; i++)
                if (list[i] == id) return true;
            return false;
        }

        private static SquadCommandResult PickActionableFailure(SquadCommandResult current, SquadCommandResult candidate)
        {
            return FailurePriority(candidate) > FailurePriority(current) ? candidate : current;
        }

        private static int FailurePriority(SquadCommandResult r)
        {
            switch (r)
            {
                case SquadCommandResult.SupplyBlocked: return 5;
                case SquadCommandResult.NotEnoughMinerals: return 4;
                case SquadCommandResult.NotEnoughMetals: return 4;
                case SquadCommandResult.NotEnoughOrganic: return 4;
                case SquadCommandResult.MissingRequirement: return 3;
                case SquadCommandResult.QueueFull: return 2;
                case SquadCommandResult.NotReady: return 1;
                default: return 0;
            }
        }

        private string FormatUpgradeStartedFeedback(SquadFaction faction, SquadStructureBranch branch, string namePt, string nameEn)
        {
            var order = GetStructureUpgradeOrder(faction, branch);
            int targetLevel = order != null
                ? order.TargetLevel
                : Math.Min(SquadStructureUpgradeRules.MaxLevel, Player(faction).GetStructureLevel(branch) + 1);
            float durationSeconds = order != null
                ? order.TotalSeconds
                : GetStructureUpgradeDurationSeconds(branch, targetLevel);
            int totalSec = Math.Max(1, (int)Math.Ceiling(Math.Max(0f, durationSeconds)));
            string durationLabel = totalSec >= 60 ? $"{totalSec / 60}m {totalSec % 60:00}s" : $"{totalSec}s";
            string structureName = LocalizationCatalog.T(namePt, nameEn);
            return ConquestLocalization.Format(
                "pc.upgrade_started_fmt",
                "Evoluindo {0} para Nv.{1} ({2})...",
                "Upgrading {0} to Lv.{1} ({2})...",
                structureName,
                targetLevel,
                durationLabel);
        }

        private static string LocalizeUpgradeFailure(SquadCommandResult r)
        {
            if (r == SquadCommandResult.NotReady)
            {
                return ConquestLocalization.T(
                    "pc.err.upgrade_in_progress",
                    "Esta estrutura já está em evolução.",
                    "Already upgrading this structure.");
            }
            return LocalizeCommandResult(r);
        }

        private static string LocalizeCommandResult(SquadCommandResult r)
        {
            switch (r)
            {
                case SquadCommandResult.NotEnoughMinerals:
                    return LocalizationCatalog.T("Cristais insuficientes.", "Not enough Crystals.");
                case SquadCommandResult.NotEnoughMetals:
                    return LocalizationCatalog.T("Metal insuficiente.", "Not enough Metal.");
                case SquadCommandResult.NotEnoughOrganic:
                    return LocalizationCatalog.T("Orgânico insuficiente.", "Not enough Organic.");
                case SquadCommandResult.SupplyBlocked:
                    return LocalizationCatalog.T("Suprimento esgotado: construa mais Pilares de Suprimento.", "Supply blocked: build more Supply pylons.");
                case SquadCommandResult.MissingRequirement:
                    return LocalizationCatalog.T("Requisito de tecnologia ou nível de base não cumprido.", "Technology or structure level requirement not met.");
                case SquadCommandResult.QueueFull:
                    return LocalizationCatalog.T("Fila de produção cheia.", "Production queue is full.");
                case SquadCommandResult.InvalidPlacement:
                    return LocalizationCatalog.T("Não é possível construir aqui.", "Cannot build here.");
                case SquadCommandResult.NotReady:
                    return LocalizationCatalog.T("Ainda não está pronto.", "Not ready yet.");
                case SquadCommandResult.Invalid:
                    return LocalizationCatalog.T("Comando inválido.", "Invalid command.");
                default:
                    return "";
            }
        }

        private static string LocalizePlacementFail(SquadPlacementFailReason r)
        {
            switch (r)
            {
                case SquadPlacementFailReason.InvalidDef:
                    return LocalizationCatalog.T("Estrutura inválida para esta facção.", "Invalid structure for this faction.");
                case SquadPlacementFailReason.MissingRequirement:
                    return LocalizationCatalog.T("Requisito de tecnologia ou estrutura não cumprido.", "Technology or structure requirement not met.");
                case SquadPlacementFailReason.NotEnoughMinerals:
                    return LocalizationCatalog.T("Cristais insuficientes.", "Not enough Crystals.");
                case SquadPlacementFailReason.NotEnoughMetals:
                    return LocalizationCatalog.T("Metal insuficiente.", "Not enough Metal.");
                case SquadPlacementFailReason.OutOfBounds:
                    return LocalizationCatalog.T("Fora dos limites do mapa.", "Out of map bounds.");
                case SquadPlacementFailReason.UnwalkableTerrain:
                    return LocalizationCatalog.T("Terreno bloqueado ou intransponível.", "Blocked or unwalkable terrain.");
                case SquadPlacementFailReason.FogUnexplored:
                    return LocalizationCatalog.T("Área não explorada pela sua facção.", "Area not yet explored by your faction.");
                case SquadPlacementFailReason.OccupiedByBuilding:
                    return LocalizationCatalog.T("Espaço ocupado por outra estrutura.", "Space occupied by another structure.");
                case SquadPlacementFailReason.OccupiedByResource:
                    return LocalizationCatalog.T("Espaço ocupado por depósito de recurso.", "Space occupied by a resource node.");
                case SquadPlacementFailReason.TooCloseToMineralLine:
                    return LocalizationCatalog.T("Muito próximo da linha mineral (mínimo 2,5 células).", "Too close to the mineral line (minimum 2.5 tiles).");
                case SquadPlacementFailReason.BlockedByEnemyUnit:
                    return LocalizationCatalog.T("Bloqueado por unidade inimiga.", "Blocked by an enemy unit.");
                case SquadPlacementFailReason.BlockedByNeutralCreep:
                    return LocalizationCatalog.T("Bloqueado por criatura neutra.", "Blocked by a neutral creature.");
                default:
                    return LocalizationCatalog.T("Não é possível construir aqui.", "Cannot build here.");
            }
        }
    }
}
