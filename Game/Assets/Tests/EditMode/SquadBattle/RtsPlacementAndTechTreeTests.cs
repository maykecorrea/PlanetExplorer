using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    public class RtsPlacementAndTechTreeTests
    {
        private static SquadBattleSim EmptySim(int size = 48)
        {
            var sim = new SquadBattleSim(size, size);
            sim.FogEnabled = false;
            return sim;
        }

        private static void Run(SquadBattleSim sim, float seconds)
        {
            for (float t = 0f; t < seconds; t += SquadBattleSim.FixedStep)
                sim.Tick(SquadBattleSim.FixedStep);
        }

        [Test]
        public void PlacementEvaluate_ReportsPerTileReasons_AndGlobalErrors()
        {
            var sim = new SquadBattleSim(40, 40);
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 2000;
            p.Metals = 1000;

            // Global: InvalidDef
            var invalid = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, "nao_existe", new Vec2(20f, 20f));
            Assert.IsFalse(invalid.CanPlace);
            Assert.AreEqual(SquadPlacementFailReason.InvalidDef, invalid.OverallReason);

            // Wrong faction def
            var wrongFac = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.VoidSupply, new Vec2(20f, 20f));
            Assert.AreEqual(SquadPlacementFailReason.InvalidDef, wrongFac.OverallReason);

            // OutOfBounds on corner
            sim.Fog.RevealAll(SquadFaction.Expedition);
            var oob = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(-2f, -2f));
            Assert.IsFalse(oob.CanPlace);
            Assert.AreEqual(SquadPlacementFailReason.OutOfBounds, oob.OverallReason);
            Assert.IsTrue(oob.Tiles.Any(t => t.Reason == SquadPlacementFailReason.OutOfBounds));

            // UnwalkableTerrain
            sim.Grid.SetTerrainBlocked(10, 10, true);
            var blocked = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, sim.Grid.TileCenter(10, 10));
            Assert.IsFalse(blocked.CanPlace);
            Assert.AreEqual(SquadPlacementFailReason.UnwalkableTerrain, blocked.OverallReason);
            Assert.IsTrue(blocked.Tiles.Any(t => t.Tx == 10 && t.Tz == 10 && t.Reason == SquadPlacementFailReason.UnwalkableTerrain));

            // OccupiedByBuilding
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(30f, 30f), true);
            var occBld = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(30f, 30f));
            Assert.AreEqual(SquadPlacementFailReason.OccupiedByBuilding, occBld.OverallReason);
            Assert.IsTrue(occBld.Tiles.All(t => t.Reason == SquadPlacementFailReason.OccupiedByBuilding));

            // OccupiedByResource
            var res = sim.SpawnResource(PlanetResourceType.Minerals, sim.Grid.TileCenter(20, 20), 400);
            var occRes = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadConquestCatalog.ExpMineRefinery, res.Pos);
            Assert.AreEqual(SquadPlacementFailReason.OccupiedByResource, occRes.OverallReason);
            Assert.IsTrue(occRes.Tiles.Any(t => t.Tx == 20 && t.Tz == 20 && t.Reason == SquadPlacementFailReason.OccupiedByResource));

            // BlockedByEnemyUnit
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, sim.Grid.TileCenter(25, 10));
            var occEnemy = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, enemy.Pos);
            Assert.AreEqual(SquadPlacementFailReason.BlockedByEnemyUnit, occEnemy.OverallReason);
            Assert.IsTrue(occEnemy.Tiles.Any(t => t.Reason == SquadPlacementFailReason.BlockedByEnemyUnit));

            // BlockedByNeutralCreep (and enemy overrides neutral on same tile)
            var neutral = sim.SpawnUnit("creep_sapo", SquadFaction.Neutral, sim.Grid.TileCenter(28, 10));
            var occNeutral = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, neutral.Pos);
            Assert.AreEqual(SquadPlacementFailReason.BlockedByNeutralCreep, occNeutral.OverallReason);
            Assert.IsTrue(occNeutral.Tiles.Any(t => t.Tx == 28 && t.Tz == 10 && t.Reason == SquadPlacementFailReason.BlockedByNeutralCreep));
            Assert.AreEqual("Bloqueado por criatura neutra.", SquadPlacementRules.FailReasonTextPt(SquadPlacementFailReason.BlockedByNeutralCreep));

            var enemyOnNeutral = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, neutral.Pos);
            var occOverlap = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, enemyOnNeutral.Pos);
            Assert.AreEqual(SquadPlacementFailReason.BlockedByEnemyUnit, occOverlap.OverallReason);

            // MissingRequirement (Forge requires Barracks)
            var missReq = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpForge, new Vec2(50f, 50f));
            Assert.AreEqual(SquadPlacementFailReason.MissingRequirement, missReq.OverallReason);

            // NotEnoughMinerals
            p.Minerals = 10;
            var noMin = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(50f, 50f));
            Assert.AreEqual(SquadPlacementFailReason.NotEnoughMinerals, noMin.OverallReason);

            // NotEnoughMetals
            p.Minerals = 2000;
            p.Metals = 0;
            var noMet = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadConquestCatalog.ExpMineRefinery, new Vec2(50f, 50f));
            Assert.AreEqual(SquadPlacementFailReason.NotEnoughMetals, noMet.OverallReason);

            // FogUnexplored
            var fogSim = new SquadBattleSim(40, 40);
            fogSim.Player(SquadFaction.Expedition).Minerals = 1000;
            var fogEval = SquadPlacementRules.Evaluate(fogSim, SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(50f, 50f));
            Assert.AreEqual(SquadPlacementFailReason.FogUnexplored, fogEval.OverallReason);
            Assert.IsTrue(fogEval.Tiles.All(t => t.Reason == SquadPlacementFailReason.FogUnexplored));
        }

        [Test]
        public void PlacementEvaluate_MineralLineBlocksNonDropoff_ButAllowsDropoff()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 2000;
            p.Metals = 1000;

            var nodeCenter = sim.Grid.TileCenter(20, 20);
            sim.SpawnResource(PlanetResourceType.Minerals, nodeCenter, 500);

            // 2 tiles away: TooCloseToMineralLine for non-dropoff (Supply)
            var nearPos = sim.Grid.TileCenter(22, 20);
            var nonDropoff = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, nearPos);
            Assert.IsFalse(nonDropoff.CanPlace);
            Assert.AreEqual(SquadPlacementFailReason.TooCloseToMineralLine, nonDropoff.OverallReason);
            Assert.IsTrue(nonDropoff.Tiles.Any(t => t.Reason == SquadPlacementFailReason.TooCloseToMineralLine));

            // Dropoff (Refinery) placed adjacent (not overlapping resource tile) is allowed
            var dropoffPos = sim.Grid.CenterForAnchor(21, 19, 3);
            var dropoff = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadConquestCatalog.ExpMineRefinery, dropoffPos);
            Assert.IsTrue(dropoff.CanPlace, SquadPlacementRules.FailReasonTextPt(dropoff.OverallReason));

            // Far enough (>= 2.5 tiles): Supply allowed
            var farPos = sim.Grid.CenterForAnchor(23, 20, 2);
            var farEval = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, farPos);
            Assert.IsTrue(farEval.CanPlace, SquadPlacementRules.FailReasonTextPt(farEval.OverallReason));
        }

        [Test]
        public void TryFindNearestValid_FindsCleanSpotAroundBlocker_AndFailsWhenUnaffordable()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 1000;
            p.Metals = 500;

            var center = new Vec2(30f, 30f);
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, center, true);

            Assert.IsTrue(SquadPlacementRules.TryFindNearestValid(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, center, 8, out var valid));
            var check = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, valid);
            Assert.IsTrue(check.CanPlace);
            Assert.Greater(Vec2.Distance(center, valid), 1f);

            p.Minerals = 0;
            Assert.IsFalse(SquadPlacementRules.TryFindNearestValid(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, center, 8, out _));
        }

        [Test]
        public void PlacementPreviewRanges_ComputeTowerBonuses_Splash_Aura_AndResourceLinks()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 5000;
            p.Metals = 5000;

            // Tower at Lv 1 vs Lv 3 vs Lv 5
            var towerLv1 = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpTower, new Vec2(40f, 40f));
            float baseRange = SquadCatalog.Building(SquadCatalog.ExpTower).AttackRange;
            Assert.AreEqual(baseRange, towerLv1.AttackRange, 1e-3f);
            Assert.AreEqual(0f, towerLv1.SplashRadius, 1e-3f);

            p.SetStructureLevel(SquadStructureBranch.Tower, 4);
            var towerLv4 = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpTower, new Vec2(40f, 40f));
            Assert.AreEqual(baseRange + SquadStructureUpgradeRules.TowerRangeBonus(4), towerLv4.AttackRange, 1e-3f);
            Assert.AreEqual(SquadStructureUpgradeRules.TowerSplashRadius(4), towerLv4.SplashRadius, 1e-3f);

            // Refinery and Main resource links
            var c1 = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(28f, 20f), 400);
            var m1 = sim.SpawnResource(PlanetResourceType.Metals, new Vec2(20f, 28f), 400);
            sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(80f, 80f), 400); // far away

            var refEval = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadConquestCatalog.ExpMineRefinery, new Vec2(20f, 20f));
            Assert.Greater(refEval.AuraOrGatherRadius, 0f);
            Assert.AreEqual(2, refEval.ResourceLinks.Count);
            Assert.IsTrue(refEval.ResourceLinks.Contains(c1.Pos));
            Assert.IsTrue(refEval.ResourceLinks.Contains(m1.Pos));

            // Citadel attack ring is gated by IsPlanetaryConquestMode
            var mainEval = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpMain, new Vec2(20f, 20f));
            Assert.AreEqual(SquadPlacementRules.MainBaseAuraRadius, mainEval.AuraOrGatherRadius, 1e-3f);
            Assert.AreEqual(2, mainEval.ResourceLinks.Count);
            Assert.AreEqual(0f, mainEval.AttackRange, 1e-3f);
            Assert.AreEqual(0f, mainEval.SplashRadius, 1e-3f);

            sim.IsPlanetaryConquestMode = true;
            var mainConquestEval = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpMain, new Vec2(20f, 20f));
            Assert.Greater(mainConquestEval.AttackRange, 0f);
            Assert.AreEqual(SquadCatalog.Building(SquadCatalog.ExpMain).AttackRange, mainConquestEval.AttackRange, 1e-3f);
            Assert.AreEqual(SquadPlacementRules.MainBaseAuraRadius, mainConquestEval.AuraOrGatherRadius, 1e-3f);
            Assert.AreEqual(2, mainConquestEval.ResourceLinks.Count);
            sim.IsPlanetaryConquestMode = false;

            // Sanctum has 15m heal aura preview without resource links
            var sanctumEval = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSanctum, new Vec2(20f, 20f));
            Assert.AreEqual(15f, sanctumEval.AuraOrGatherRadius, 1e-3f);
            Assert.AreEqual(SquadPlacementRules.MainBaseAuraRadius, sanctumEval.AuraOrGatherRadius, 1e-3f);
            Assert.AreEqual(0, sanctumEval.ResourceLinks.Count);
            Assert.AreEqual(0f, sanctumEval.AttackRange, 1e-3f);

            // Supply silo no longer previews a dead aura
            var siloEval = SquadPlacementRules.Evaluate(sim, SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(50f, 50f));
            Assert.AreEqual(0f, siloEval.AuraOrGatherRadius, 1e-3f);
        }

        [Test]
        public void CancelConstruction_Refunds75Percent_ReleasesGrid_AndEmitsEvents()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 1000;
            p.Metals = 500;

            var def = SquadCatalog.Building(SquadConquestCatalog.ExpMonsterDen); // 180 min, 60 met
            var pos = new Vec2(30f, 30f);
            var site = sim.PlaceBuilding(def.Id, SquadFaction.Expedition, pos, complete: false);
            p.Minerals -= def.CostMinerals;
            p.Metals -= def.CostMetals;

            int minBeforeCancel = p.Minerals;
            int metBeforeCancel = p.Metals;
            sim.Events.Clear();

            var res = sim.CancelConstruction(site, 0.75f);
            Assert.AreEqual(SquadCommandResult.Ok, res);
            Assert.AreEqual(minBeforeCancel + (int)Math.Round(def.CostMinerals * 0.75f), p.Minerals);
            Assert.AreEqual(metBeforeCancel + (int)Math.Round(def.CostMetals * 0.75f), p.Metals);
            Assert.IsNull(sim.Get(site.Id));
            Assert.IsFalse(site.Alive);

            sim.Grid.AnchorFor(site.Pos, def.FootprintTiles, out int ax, out int az);
            for (int z = az; z < az + def.FootprintTiles; z++)
                for (int x = ax; x < ax + def.FootprintTiles; x++)
                    Assert.AreEqual(0, sim.Grid.OccupantAt(x, z));

            Assert.IsTrue(sim.Events.Any(e => e.Type == SquadEventType.Died && e.SourceId == site.Id));
            Assert.IsTrue(sim.Events.Any(e => e.Type == SquadEventType.Alert && e.Faction == SquadFaction.Expedition));

            // Completed building cannot be canceled via CancelConstruction
            var done = sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(50f, 50f), complete: true);
            Assert.AreEqual(SquadCommandResult.Invalid, sim.CancelConstruction(done));
        }

        [Test]
        public void RepairOrder_HealsDamagedBuilding_SpendsResources_AndResumesGathering()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 500;
            p.Metals = 200;

            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var node = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(32f, 20f), 500);
            var worker = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(26f, 20f));
            worker.LastGatherResourceId = node.Id;

            sim.DealDamage(null, main, 300);
            Assert.Less(main.Hp, main.MaxHp);

            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderRepair(new[] { worker.Id }, main.Id));
            Assert.AreEqual(SquadOrderType.Repair, worker.Order.Type);

            for (float t = 0f; t < 18f && main.Hp < main.MaxHp; t += SquadBattleSim.FixedStep)
                sim.Tick(SquadBattleSim.FixedStep);

            Assert.AreEqual(main.MaxHp, main.Hp, 0.5f);
            Assert.Less(p.Minerals, 500, "Reparo deve consumir pequena fracao proporcional do custo.");
            Assert.AreEqual(SquadOrderType.Gather, worker.Order.Type, "Ao concluir reparo, trabalhador deve retomar coleta.");
            Assert.AreEqual(node.Id, worker.GatherNodeId);
        }

        [Test]
        public void BuildCompletion_AutoResumesLastGatherResource_OrNearestWithin14m()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 1000;
            p.Metals = 500;

            // Case A: alive LastGatherResourceId (even > 14m away)
            var farAliveNode = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(55f, 20f), 500);
            var workerA = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(20f, 20f));
            workerA.LastGatherResourceId = farAliveNode.Id;

            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderBuild(workerA, SquadCatalog.ExpSupply, new Vec2(24f, 20f)));
            Run(sim, 4f);
            Assert.AreEqual(SquadOrderType.Gather, workerA.Order.Type);
            Assert.AreEqual(farAliveNode.Id, workerA.GatherNodeId);

            // Case B: no LastGatherResourceId, resource within 14m -> auto-resumes it
            var sim2 = EmptySim();
            sim2.Player(SquadFaction.Expedition).Minerals = 1000;
            var nearNode = sim2.SpawnResource(PlanetResourceType.Metals, new Vec2(34f, 20f), 500);
            var workerB = sim2.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(20f, 20f));
            Assert.AreEqual(SquadCommandResult.Ok, sim2.OrderBuild(workerB, SquadCatalog.ExpSupply, new Vec2(24f, 20f)));
            Run(sim2, 4f);
            Assert.AreEqual(SquadOrderType.Gather, workerB.Order.Type);
            Assert.AreEqual(nearNode.Id, workerB.GatherNodeId);
        }

        [Test]
        public void DamageMultiplier_AndSummaries_MatchSquadCombatRules()
        {
            foreach (SquadAttackType atk in Enum.GetValues(typeof(SquadAttackType)))
            {
                Assert.IsNotEmpty(SquadTechTreeAndCounterRules.AttackCounterSummaryPt(atk));
                foreach (SquadArmorType arm in Enum.GetValues(typeof(SquadArmorType)))
                {
                    Assert.AreEqual(
                        SquadCombatRules.TypeMultiplier(atk, arm),
                        SquadTechTreeAndCounterRules.DamageMultiplier(atk, arm),
                        1e-5f,
                        $"{atk} vs {arm}");
                }
            }
            foreach (SquadArmorType arm in Enum.GetValues(typeof(SquadArmorType)))
                Assert.IsNotEmpty(SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(arm));
        }

        [Test]
        public void TechTree_GlobalQueue_AllCombatUnits_AndEconomySnapshot_WorkAccurately()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 3000;
            p.Metals = 1500;
            p.Organic = 500;

            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var rax = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(36f, 20f), true);
            var forgeUnderBuild = sim.PlaceBuilding(SquadCatalog.ExpForge, SquadFaction.Expedition, new Vec2(36f, 34f), false);

            // Tech tree covers Tier 1..5 and reflects Completed / Building / Locked
            var tree = SquadTechTreeAndCounterRules.BuildTechTree(sim, SquadFaction.Expedition);
            Assert.IsTrue(tree.Any(n => n.Tier == 1));
            Assert.IsTrue(tree.Any(n => n.Tier == 2));
            Assert.IsTrue(tree.Any(n => n.Tier == 3));
            Assert.IsTrue(tree.Any(n => n.Tier == 4));
            Assert.IsTrue(tree.Any(n => n.Tier == 5));
            Assert.IsTrue(tree.First(n => n.Id == SquadCatalog.ExpMain).IsCompleted);
            Assert.IsTrue(tree.First(n => n.Id == SquadCatalog.ExpForge).IsBuilding);
            Assert.IsFalse(tree.First(n => n.Id == "exp_up_laminas").IsUnlocked);
            Assert.IsTrue(forgeUnderBuild.UnderConstruction);

            // Global production queue across multiple buildings
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(main, SquadCatalog.ExpWorker));
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(rax, SquadCatalog.ExpMelee));
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(rax, SquadCatalog.ExpRanged));
            Run(sim, 2f);

            var globalQ = SquadTechTreeAndCounterRules.BuildGlobalProductionQueue(sim, SquadFaction.Expedition);
            Assert.AreEqual(3, globalQ.Count);
            Assert.AreEqual(0, globalQ[0].QueueIndex);
            Assert.Greater(globalQ[0].Progress01, 0f);
            Assert.IsTrue(globalQ.Any(q => q.BuildingId == main.Id && q.ItemId == SquadCatalog.ExpWorker));
            Assert.IsTrue(globalQ.Any(q => q.BuildingId == rax.Id && q.ItemId == SquadCatalog.ExpRanged && q.QueueIndex == 1));

            // All combat unit ids (heroes + combat units, excludes workers & enemies)
            var nodeMin = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(12f, 20f), 500);
            var nodeMet = sim.SpawnResource(PlanetResourceType.Metals, new Vec2(20f, 12f), 500);
            var w1 = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(15f, 20f));
            var w2 = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(20f, 15f));
            var idleW = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(24f, 24f));
            sim.IssueOrder(w1, SquadOrder.Gather(nodeMin.Id));
            sim.IssueOrder(w2, SquadOrder.Gather(nodeMet.Id));
            var hero = sim.SpawnHero(SquadHeroFactory.BuildFromParty("party_leader", SquadFaction.Expedition, "Kael"), new Vec2(40f, 40f));
            var melee = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(42f, 40f));
            sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(60f, 60f));

            var army = SquadTechTreeAndCounterRules.GetAllCombatUnitIds(sim, SquadFaction.Expedition);
            CollectionAssert.AreEquivalent(new[] { hero.Id, melee.Id }, army);
            Assert.IsFalse(army.Contains(w1.Id));
            Assert.IsFalse(army.Contains(idleW.Id));

            // Economy snapshot
            var econ = SquadTechTreeAndCounterRules.ComputeEconomy(sim, SquadFaction.Expedition);
            Assert.AreEqual(2, econ.ActiveMiners);
            Assert.AreEqual(1, econ.IdleWorkers);
            Assert.Greater(econ.MineralsPerMin, 0);
            Assert.Greater(econ.MetalsPerMin, 0);
            Assert.AreEqual(2, econ.TotalArmyUnits);
            Assert.AreEqual(1, econ.HeroCount);
        }

        [Test]
        public void WavePresets_UpdateLineups_AndLaneWaveSystemHonorsPresets()
        {
            var session = SquadBattleSession.CreatePlanetaryConquest(
                "planet_terra_verde", "Terra Nova", 1, new[] { "party_leader" }, "Kael", SquadAiDifficulty.Normal);
            var sim = session.Sim;
            var p = sim.Player(SquadFaction.Expedition);
            p.SetStructureLevel(SquadStructureBranch.GroundBarracks, 4);
            p.SetStructureLevel(SquadStructureBranch.MonsterDen, 4);
            p.SetStructureLevel(SquadStructureBranch.ShipHangar, 4);

            foreach (SquadWavePreset preset in Enum.GetValues(typeof(SquadWavePreset)))
                Assert.IsNotEmpty(SquadTechTreeAndCounterRules.WavePresetLabelPt(preset));

            // Rush
            SquadTechTreeAndCounterRules.ApplyWavePreset(sim, SquadFaction.Expedition, SquadWavePreset.Rush);
            Assert.AreEqual(SquadWavePreset.Rush, p.WaveConfig.Preset);
            Assert.Less(p.WaveConfig.WaveIntervalSeconds, 22f);

            // AirSuperiority spawns air ships across all lanes
            p.WaveConfig.FocusLane = SquadLaneId.All;
            SquadTechTreeAndCounterRules.ApplyWavePreset(sim, SquadFaction.Expedition, SquadWavePreset.AirSuperiority);
            int beforeAir = sim.Entities.Count(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit && e.IsFlying);
            SquadLaneWaveSystem.DispatchWave(sim, SquadFaction.Expedition);
            int afterAir = sim.Entities.Count(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit && e.IsFlying);
            Assert.GreaterOrEqual(afterAir - beforeAir, 3, "AirSuperiority deve despachar naves nas 3 rotas.");

            // Siege dispatches siege/heavy units
            SquadTechTreeAndCounterRules.ApplyWavePreset(sim, SquadFaction.Expedition, SquadWavePreset.Siege);
            Assert.AreEqual(SquadWavePreset.Siege, p.WaveConfig.Preset);
            Assert.IsTrue(p.WaveConfig.GroundLineup.Any(id => SquadCatalog.Unit(id)?.Role == SquadUnitRole.Siege));

            // HeroEscort routes spawned wave units toward alive hero
            var hero = sim.Entities.First(e => e.Faction == SquadFaction.Expedition && e.IsHero && e.Alive);
            hero.Pos = new Vec2(70f, 70f);
            SquadTechTreeAndCounterRules.ApplyWavePreset(sim, SquadFaction.Expedition, SquadWavePreset.HeroEscort);
            int beforeEscort = sim.Entities.Count(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit);
            SquadLaneWaveSystem.DispatchWave(sim, SquadFaction.Expedition);
            var escortUnits = sim.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit).Skip(beforeEscort).ToList();
            Assert.IsNotEmpty(escortUnits);
            Assert.IsTrue(escortUnits.All(u => u.Order.Type == SquadOrderType.AttackMove && Vec2.Distance(u.Order.Point, hero.Pos) < 1f));
        }

        [Test]
        public void UnderAttackAlerts_CapsAt8_NewestLast()
        {
            var sim = EmptySim();
            var ally = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(40f, 40f));

            // Neutral/enemy damage shouldn't record human alerts
            sim.DealDamage(enemy, sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, new Vec2(70f, 70f), true), 5);
            Assert.AreEqual(0, sim.UnderAttackAlerts.Count);

            for (int i = 0; i < 11; i++)
            {
                ally.Pos = new Vec2(20f + i, 20f);
                sim.Tick(10.5f);
                sim.DealDamage(enemy, ally, 5);
            }

            Assert.AreEqual(8, sim.UnderAttackAlerts.Count);
            Assert.AreEqual(30f, sim.UnderAttackAlerts[7].Pos.X, 0.01f, "Alerta mais recente deve ficar por ultimo.");
            Assert.AreEqual(23f, sim.UnderAttackAlerts[0].Pos.X, 0.01f, "Alertas mais antigos devem ser descartados (cap 8).");
            Assert.Greater(sim.UnderAttackAlerts[7].Time, sim.UnderAttackAlerts[0].Time);
        }
    }
}
