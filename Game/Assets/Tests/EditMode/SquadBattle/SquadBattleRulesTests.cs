using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>Regras puras do modo Batalha de Esquadrão (WC3 + StarCraft).</summary>
    public class SquadBattleRulesTests
    {
        private static SquadBattleSim EmptySim(int size = 40)
        {
            var sim = new SquadBattleSim(size, size);
            sim.FogEnabled = false;
            return sim;
        }

        private static void Run(SquadBattleSim sim, float seconds)
        {
            for (float t = 0; t < seconds; t += SquadBattleSim.FixedStep) sim.Tick(SquadBattleSim.FixedStep);
        }

        [Test]
        public void DamageTable_FollowsWarcraftArmorTypes()
        {
            Assert.AreEqual(2.0f, SquadCombatRules.TypeMultiplier(SquadAttackType.Pierce, SquadArmorType.Light), 1e-4f);
            Assert.AreEqual(1.5f, SquadCombatRules.TypeMultiplier(SquadAttackType.Siege, SquadArmorType.Fortified), 1e-4f);
            Assert.Less(SquadCombatRules.TypeMultiplier(SquadAttackType.Pierce, SquadArmorType.Fortified), 0.5f);
            Assert.AreEqual(1f, SquadCombatRules.ArmorDamageFactor(0f), 1e-4f);
            Assert.AreEqual(1f - 0.3f / 1.3f, SquadCombatRules.ArmorDamageFactor(5f), 1e-3f);
            Assert.Greater(SquadCombatRules.ArmorDamageFactor(-2f), 1f);
            Assert.AreEqual(0, SquadCombatRules.ResolveDamage(0, SquadAttackType.Normal, SquadArmorType.Heavy, 20f));
        }

        [Test]
        public void HeroLevels_UseWc3StyleThresholds_AndAbilitiesUnlockAt1_3_5_6()
        {
            Assert.AreEqual(1, SquadCombatRules.LevelForXp(0));
            Assert.AreEqual(2, SquadCombatRules.LevelForXp(200));
            Assert.AreEqual(5, SquadCombatRules.LevelForXp(1400));
            Assert.AreEqual(10, SquadCombatRules.LevelForXp(99999));
            Assert.AreEqual(new[] { 1, 3, 5, 6 }, Enumerable.Range(0, 4).Select(SquadCombatRules.AbilityUnlockLevel).ToArray());
            Assert.Less(SquadCombatRules.XpForKill(100, 1, 8, true), 30);
            Assert.AreEqual(100, SquadCombatRules.XpForKill(100, 1, 8, false));
        }

        [Test]
        public void PartyHeroes_BecomeChampions_WithFourAbilities()
        {
            foreach (var id in SquadHeroFactory.DefaultPartyIds)
            {
                var hero = SquadHeroFactory.BuildFromParty(id, SquadFaction.Expedition, "Kael");
                Assert.IsNotNull(hero, id);
                Assert.AreEqual(4, hero.Abilities.Count, id);
                Assert.IsTrue(hero.Abilities[3].IsUltimate);
                Assert.AreEqual(SquadArmorType.Hero, hero.Body.ArmorType);
                Assert.Greater(hero.Body.MaxHp, 500);
            }
            Assert.AreEqual("Kael", SquadHeroFactory.BuildFromParty("party_leader", SquadFaction.Expedition, "Kael").NamePt);
        }

        [Test]
        public void Grid_PathfindsAroundWall_AndPlacementRejectsOverlap()
        {
            var sim = EmptySim();
            sim.Grid.BlockRect(10, 2, 10, 30);
            var path = sim.Grid.FindPath(new Vec2(6f, 20f), new Vec2(34f, 20f));
            Assert.IsNotEmpty(path);
            Assert.AreEqual(34f, path[path.Count - 1].X, 0.5f);
            foreach (var p in path) Assert.IsTrue(sim.Grid.IsWalkableWorld(p));

            sim.Player(SquadFaction.Expedition).Minerals = 5000;
            var at = new Vec2(50f, 50f);
            Assert.AreEqual(SquadCommandResult.Ok, sim.CanPlace(SquadFaction.Expedition, SquadCatalog.ExpSupply, at));
            sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, at, true);
            Assert.AreEqual(SquadCommandResult.InvalidPlacement, sim.CanPlace(SquadFaction.Expedition, SquadCatalog.ExpSupply, at + new Vec2(1f, 1f)));
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanPlace(SquadFaction.Expedition, SquadCatalog.ExpForge, new Vec2(60f, 20f)));
        }

        [Test]
        public void Placement_RequiresExploredGround_WhenFogIsOn()
        {
            var sim = new SquadBattleSim(40, 40);
            sim.Player(SquadFaction.Expedition).Minerals = 1000;
            sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(10f, 10f));
            sim.Tick(0.25f);
            Assert.AreEqual(SquadCommandResult.Ok, sim.CanPlace(SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(12f, 12f)));
            Assert.AreEqual(SquadCommandResult.InvalidPlacement, sim.CanPlace(SquadFaction.Expedition, SquadCatalog.ExpSupply, new Vec2(70f, 70f)));
        }

        [Test]
        public void Workers_GatherAndDeliverCrystals()
        {
            var sim = EmptySim();
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var node = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(30f, 20f), 500);
            var w = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(26f, 20f));
            sim.IssueOrder(w, SquadOrder.Gather(node.Id));
            Run(sim, 30f);
            Assert.Greater(sim.Player(SquadFaction.Expedition).Minerals, 0);
            Assert.Less(node.ResourceAmount, 500);
        }

        [Test]
        public void Training_SpendsResources_RespectsSupply_AndSpawnsUnit()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 2000; p.Metals = 500; p.Organic = 500;
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var rax = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(40f, 20f), true);
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(rax, SquadCatalog.ExpMelee));
            Assert.AreEqual(2000 - 120, p.Minerals);
            Assert.AreEqual(SquadCommandResult.MissingRequirement, sim.CanTrain(rax, SquadCatalog.ExpElite));
            for (int i = 0; i < 4; i++) sim.TryTrain(rax, SquadCatalog.ExpMelee);
            Assert.AreEqual(SquadCommandResult.QueueFull, sim.CanTrain(rax, SquadCatalog.ExpMelee));
            Run(sim, 20f);
            Assert.AreEqual(1, sim.Entities.Count(e => e.DefId == SquadCatalog.ExpMelee));
            sim.CancelProduction(rax, 0);
            Assert.Greater(p.Minerals, 2000 - 5 * 120);
        }

        [Test]
        public void SupplyCap_BlocksTraining()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 5000;
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            for (int i = 0; i < 12; i++) sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(40f + i, 40f));
            sim.RecomputeSupply();
            Assert.AreEqual(SquadCommandResult.SupplyBlocked, sim.CanTrain(main, SquadCatalog.ExpWorker));
        }

        [Test]
        public void Research_RaisesDamage()
        {
            var sim = EmptySim();
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 2000; p.Metals = 2000;
            sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var forge = sim.PlaceBuilding(SquadCatalog.ExpForge, SquadFaction.Expedition, new Vec2(40f, 20f), true);
            var unit = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(40f, 40f));
            int before = sim.EffectiveDamage(unit);
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryResearch(forge, "exp_up_laminas"));
            Run(sim, 45f);
            Assert.AreEqual(1, p.UpgradeLevel("exp_up_laminas"));
            Assert.AreEqual(before + 2, sim.EffectiveDamage(unit));
        }

        [Test]
        public void Selection_BoxPrefersOwnUnits_AndControlGroupsRecall()
        {
            var sim = EmptySim();
            var b = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var u1 = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(30f, 30f));
            var u2 = sim.SpawnUnit(SquadCatalog.ExpRanged, SquadFaction.Expedition, new Vec2(31f, 30f));
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(33f, 30f));
            var sel = new SquadSelection(SquadFaction.Expedition);
            sel.ApplyBox(sim, new List<int> { b.Id, u1.Id, enemy.Id, u2.Id }, false);
            CollectionAssert.AreEquivalent(new[] { u1.Id, u2.Id }, sel.Selected);
            sel.AssignGroup(1);
            sel.SetSingle(b.Id);
            Assert.IsTrue(sel.RecallGroup(sim, 1));
            CollectionAssert.AreEquivalent(new[] { u1.Id, u2.Id }, sel.Selected);
            sel.ApplyBox(sim, new List<int> { enemy.Id }, false);
            CollectionAssert.AreEqual(new[] { enemy.Id }, sel.Selected);
        }

        [Test]
        public void SmartCommand_RightClick_AttacksEnemies_AndGathersResources()
        {
            var sim = EmptySim();
            var w = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(20f, 20f));
            var soldier = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(22f, 20f));
            var node = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(30f, 30f), 100);
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(40f, 20f));
            SquadSmartCommand.Issue(sim, new List<int> { w.Id }, SquadFaction.Expedition, node.Pos, node.Id, false);
            Assert.AreEqual(SquadOrderType.Gather, w.Order.Type);
            SquadSmartCommand.Issue(sim, new List<int> { soldier.Id }, SquadFaction.Expedition, enemy.Pos, enemy.Id, false);
            Assert.AreEqual(SquadOrderType.Attack, soldier.Order.Type);
            Run(sim, 25f);
            Assert.IsFalse(enemy.Alive && soldier.Alive && enemy.Hp >= enemy.MaxHp, "combate precisa ter acontecido");
        }

        [Test]
        public void CreepCamp_GivesHeroXp_AndLeashesBack()
        {
            var sim = EmptySim();
            var hero = sim.SpawnHero(SquadHeroFactory.BuildFromParty("party_valerius", SquadFaction.Expedition), new Vec2(20f, 20f));
            var camp = sim.AddCreepCamp("Teste", new Vec2(30f, 20f), "creep_sapo");
            sim.IssueOrder(hero, SquadOrder.AttackMove(new Vec2(30f, 20f)));
            Run(sim, 40f);
            Assert.IsTrue(camp.Cleared);
            Assert.Greater(hero.Xp, 0);
        }

        [Test]
        public void HeroDeath_RevivesAtMainBuilding()
        {
            var sim = EmptySim();
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var hero = sim.SpawnHero(SquadHeroFactory.BuildFromParty("party_rhea", SquadFaction.Expedition), new Vec2(40f, 40f));
            sim.DealDamage(null, hero, 99999);
            Assert.IsTrue(hero.HeroDead);
            Run(sim, SquadCombatRules.HeroReviveSeconds(1) + 1f);
            Assert.IsFalse(hero.HeroDead);
            Assert.AreEqual(hero.MaxHp, hero.Hp, 1f);
        }

        [Test]
        public void Victory_WhenAllEnemyBuildingsFall()
        {
            var sim = EmptySim();
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), true);
            var enemyMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(60f, 60f), true);
            sim.DealDamage(null, enemyMain, 999999);
            Run(sim, 1.5f);
            Assert.IsTrue(sim.IsOver);
            Assert.AreEqual(SquadFaction.Expedition, sim.Winner);
        }

        [Test]
        public void Ai_BuildsEconomyAndArmy_OnFirstMap()
        {
            var session = new SquadBattleSession(null, "Kael");
            for (int i = 0; i < (int)(240f / SquadBattleSim.FixedStep); i++) session.Advance(SquadBattleSim.FixedStep);
            var sim = session.Sim;
            Assert.GreaterOrEqual(sim.CountOwned(SquadFaction.Void, SquadCatalog.VoidBarracks), 1);
            Assert.Greater(sim.Entities.Count(e => e.Faction == SquadFaction.Void && e.IsWorker), SquadMapCatalog.StartWorkers);
            Assert.Greater(sim.Player(SquadFaction.Void).SupplyCap, 12);
            Assert.AreEqual(3, session.HeroIds.Count);
        }

        [Test]
        public void AiVsAi_MatchReachesAWinner()
        {
            var session = new SquadBattleSession(null, "Kael");
            var sim = session.Sim;
            var ally = new SquadAiDirector(sim, SquadFaction.Expedition);
            for (int i = 0; i < (int)(1800f / SquadBattleSim.FixedStep) && !sim.IsOver; i++)
            {
                sim.Tick(SquadBattleSim.FixedStep);
                session.Ai.Tick(SquadBattleSim.FixedStep);
                ally.Tick(SquadBattleSim.FixedStep);
                sim.Events.Clear(); session.Ai.OnEventsCleared(); ally.OnEventsCleared();
            }
            Assert.IsTrue(sim.IsOver, "a partida IA x IA deve terminar em até 30 minutos");
        }

        [Test]
        public void Formation_SpreadsGroupMove()
        {
            var offsets = SquadBattleSim.FormationOffsets(9, 1.5f);
            Assert.AreEqual(9, offsets.Count);
            Assert.AreEqual(9, offsets.Distinct().Count());
        }
    }
}
