using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Testes automatizados do Modo Conquista Planetária (StarCraft + LoL + Warcraft):
    /// - Catálogo completo: 22 Classes Arcanas + 13 Heróis Únicos, 9 Monstros ANU, 9 Naves ANU,
    ///   11 Monstros Arconde, 5 Naves Arconde, 6 Generais Especiais Arconde e modelos 3D Base ANU / Base Arconde.
    /// - Upgrades Nv.1→5 de todas as estruturas (Cidadela, Torres, Quartel, Monstros, Hangar, Refinaria).
    /// - Ondas automáticas em 3 rotas estilo LoL + auto-cast de skills reais das tropas + naves voadoras.
    /// - Correções de bugs do RTS (seleção inimiga em grupo, reembolso de construtor morto, busca de novo recurso).
    /// - Fluxo Conquista Planetária → Modo Base + Coleta Warcraft real na Terra Nova + BasePlacementRules.
    /// </summary>
    public class PlanetaryConquestRtsAndHarvestingTests
    {
        private static void Run(SquadBattleSim sim, float seconds)
        {
            for (float t = 0f; t < seconds; t += SquadBattleSim.FixedStep)
                sim.Tick(SquadBattleSim.FixedStep);
        }

        private static SquadBattleSession CreateConquest(string planetId, int tier = 1, string[] party = null)
        {
            return SquadBattleSession.CreatePlanetaryConquest(
                planetId,
                planetId == "planet_anu_core" ? "Coração de ANU" : "Terra Nova",
                tier,
                party ?? new[] { "party_leader" },
                "Kael",
                SquadAiDifficulty.Normal);
        }

        [Test]
        public void Catalog_ContainsAll22Classes_13UniqueHeroes_Monsters_Ships_Collectors_And6ArchonGenerals()
        {
            SquadConquestCatalog.EnsureInitialized();

            Assert.AreEqual(22, SquadConquestCatalog.AnuGroundClasses.Count, "Deve conter todas as 22 Classes Arcanas do jogo.");
            Assert.AreEqual(13, SquadConquestCatalog.AnuUniqueClasses.Count, "Deve conter os 13 Heróis/Classes Únicas.");
            Assert.AreEqual(9, SquadConquestCatalog.AnuMonsters.Count, "Deve conter os 9 Monstros Aliados ANU.");
            Assert.AreEqual(9, SquadConquestCatalog.AnuShips.Count, "Deve conter as 9 Naves Estelares ANU.");
            Assert.AreEqual(11, SquadConquestCatalog.ArchonMonsters.Count, "Deve conter os 11 Monstros Corrompidos Arconde.");
            Assert.AreEqual(5, SquadConquestCatalog.ArchonShips.Count, "Deve conter as 5 Naves da Armada Arconde.");
            Assert.AreEqual(6, SquadConquestCatalog.ArchonGenerals.Count, "Deve conter os 6 Generais Especiais do Império Arconde.");

            // Todos os 3 coletores reais Warcraft existem no catálogo
            Assert.IsNotNull(SquadCatalog.Unit(SquadCatalog.ExpWorker));
            Assert.IsNotNull(SquadCatalog.Unit(SquadConquestCatalog.ExpWorkerDrone));
            Assert.IsNotNull(SquadCatalog.Unit(SquadConquestCatalog.ExpWorkerGolem));
            Assert.IsTrue(SquadCatalog.Unit(SquadConquestCatalog.ExpWorkerDrone).IsFlying);

            // Todas as tropas de combate têm skills reais do jogo
            foreach (var u in SquadConquestCatalog.AnuGroundClasses)
                Assert.GreaterOrEqual(u.UnitAbilities.Length, 2, $"{u.Id} precisa de ao menos 2 skills reais.");
            foreach (var u in SquadConquestCatalog.AnuUniqueClasses)
                Assert.GreaterOrEqual(u.UnitAbilities.Length, 2, $"{u.Id} precisa de ao menos 2 skills reais.");
            foreach (var u in SquadConquestCatalog.AnuMonsters)
                Assert.GreaterOrEqual(u.UnitAbilities.Length, 2, $"{u.Id} precisa de ao menos 2 skills reais.");
            foreach (var u in SquadConquestCatalog.AnuShips)
            {
                Assert.IsTrue(u.IsFlying, $"{u.Id} deve ser unidade aérea voadora.");
                Assert.GreaterOrEqual(u.UnitAbilities.Length, 2, $"{u.Id} precisa de ao menos 2 skills reais.");
            }
        }

        [Test]
        public void Catalog_BaseAnuUsesRealTerraNovaAndAureaNexoModels_AndBaseArcondeUsesArchonBasePaths()
        {
            SquadConquestCatalog.EnsureInitialized();

            var expMain = SquadCatalog.Building(SquadCatalog.ExpMain);
            var expRax = SquadCatalog.Building(SquadCatalog.ExpBarracks);
            var expMon = SquadCatalog.Building(SquadConquestCatalog.ExpMonsterDen);
            var expShip = SquadCatalog.Building(SquadConquestCatalog.ExpShipHangar);
            var expMine = SquadCatalog.Building(SquadConquestCatalog.ExpMineRefinery);
            var expTower = SquadCatalog.Building(SquadCatalog.ExpTower);

            Assert.IsTrue(expMain.ModelPath.StartsWith("Models/AureaNexo/"));
            Assert.IsTrue(expMain.FallbackModelPath.StartsWith("Models/Stage01Props/"));
            Assert.IsTrue(expRax.ModelPath.StartsWith("Models/AureaNexo/"));
            Assert.IsTrue(expMon.ModelPath.StartsWith("Models/Stage01Props/"));
            Assert.IsTrue(expShip.ModelPath.StartsWith("Models/Stage01Props/"));
            Assert.IsTrue(expMine.ModelPath.StartsWith("Models/Stage01Props/"));
            Assert.IsTrue(expTower.ModelPath.StartsWith("Models/AureaNexo/"));

            // Base Arconde aponta para caminhos plug-and-play Models/ArchonBase/*
            string[] archonIds =
            {
                SquadCatalog.VoidMain, SquadCatalog.VoidBarracks, SquadCatalog.VoidForge,
                SquadCatalog.VoidSanctum, SquadCatalog.VoidSupply, SquadCatalog.VoidTower,
                SquadConquestCatalog.VoidMonsterPit, SquadConquestCatalog.VoidShipyard, SquadConquestCatalog.VoidMineExtractor
            };
            foreach (var id in archonIds)
            {
                var b = SquadCatalog.Building(id);
                Assert.IsNotNull(b, $"Prédio Arconde '{id}' ausente.");
                Assert.IsTrue(b.ModelPath.StartsWith("Models/ArchonBase/"), $"{id} deve usar Models/ArchonBase/* (atual: {b.ModelPath})");
            }
        }

        [Test]
        public void Catalog_All6ArchonGenerals_Have4RealSkills_AndDefendMatchingPlanets()
        {
            SquadConquestCatalog.EnsureInitialized();

            foreach (var gen in SquadConquestCatalog.ArchonGenerals)
            {
                Assert.IsNotNull(gen.HeroDef, gen.GeneralId);
                Assert.AreEqual(4, gen.HeroDef.Abilities.Count, $"{gen.GeneralId} deve ter 4 habilidades.");
                Assert.IsTrue(gen.HeroDef.Abilities[3].IsUltimate, $"{gen.GeneralId} deve ter Ultimate no slot 4.");
                Assert.IsTrue(gen.PortraitPath.StartsWith("Textures/UI/PlanetaryConquest/Generals/"));
                Assert.IsTrue(gen.ModelPath.StartsWith("Models/ArchonBase/Generals/"));
                Assert.IsNotEmpty(gen.FallbackModelPath);
            }

            var terraDefs = SquadConquestCatalog.GetDefendingGeneralsForPlanet("planet_terra_verde", 1);
            Assert.AreEqual(1, terraDefs.Count);
            Assert.AreEqual("gen_archon_vorath", terraDefs[0].GeneralId);

            var anuCoreDefs = SquadConquestCatalog.GetDefendingGeneralsForPlanet("planet_anu_core", 5);
            Assert.AreEqual(2, anuCoreDefs.Count, "Planetas Tier >= 3 recebem 2 Generais Arconde.");
            Assert.AreEqual("gen_archon_malakor_avatar", anuCoreDefs[0].GeneralId);
        }

        [Test]
        public void StructureUpgrades_Lv1To5_RespectCitadelCap_SpendResources_AndScaleTowersAndHp()
        {
            var session = CreateConquest("planet_terra_verde", 1);
            var sim = session.Sim;
            var player = sim.Player(SquadFaction.Expedition);
            player.Minerals = 10000;
            player.Metals = 10000;

            var tower = sim.Entities.First(e => e.IsCompleteBuilding && e.Faction == SquadFaction.Expedition && e.Building.StructureBranch == SquadStructureBranch.Tower);
            float baseTowerMaxHp = tower.MaxHp;

            // T2 na Torre é permitido com Cidadela Nv.1 (RequiredCitadelLevel = next - 1 = 1)
            Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Tower));
            Assert.AreEqual(2, player.GetStructureLevel(SquadStructureBranch.Tower));
            Assert.AreEqual(2, tower.StructureLevel);
            Assert.Greater(tower.MaxHp, baseTowerMaxHp);

            // T3 na Torre exige Cidadela Nv.2 -> bloqueado enquanto Cidadela está Nv.1
            Assert.AreEqual(SquadCommandResult.MissingRequirement, SquadStructureUpgradeRules.CanUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Tower));

            // Evolui Cidadela até Nv.5 e depois evolui Torre até Nv.5
            for (int lv = 2; lv <= 5; lv++)
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Citadel));
            Assert.AreEqual(5, player.GetStructureLevel(SquadStructureBranch.Citadel));
            Assert.AreEqual(SquadCommandResult.Invalid, SquadStructureUpgradeRules.CanUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Citadel));

            for (int lv = 3; lv <= 5; lv++)
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Tower));
            Assert.AreEqual(5, player.GetStructureLevel(SquadStructureBranch.Tower));
            Assert.AreEqual(3.2f, SquadStructureUpgradeRules.TowerSplashRadius(5), 0.01f);
            Assert.Greater(SquadStructureUpgradeRules.TowerDamageMultiplier(5), 2.5f);
        }

        [Test]
        public void StructureUpgrades_MineRefinery_IncreasesHarvesterCarryAndSpeed()
        {
            Assert.AreEqual(0, SquadStructureUpgradeRules.HarvesterCarryBonus(1));
            Assert.AreEqual(12, SquadStructureUpgradeRules.HarvesterCarryBonus(5));
            Assert.Greater(SquadStructureUpgradeRules.HarvesterSpeedMultiplier(5), 1.5f);
        }

        [Test]
        public void PlanetaryConquestMap_SpawnsBothBases_Collectors_AndDefendingGenerals()
        {
            var session = CreateConquest("planet_anu_core", 5, new[] { "party_leader", "party_aurelia" });
            var sim = session.Sim;

            Assert.IsTrue(sim.IsPlanetaryConquestMode);
            Assert.AreEqual("planet_anu_core", sim.TargetPlanetId);

            // Base ANU tem Cidadela, Quartel, Santuário Monstros, Hangar Naves, Refinaria e 4 Torres
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadCatalog.ExpMain));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadCatalog.ExpBarracks));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadConquestCatalog.ExpMonsterDen));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadConquestCatalog.ExpShipHangar));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadConquestCatalog.ExpMineRefinery));
            Assert.AreEqual(4, sim.Entities.Count(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadCatalog.ExpTower));

            // Base Arconde tem Cidadela Catedral, Cripta, Fossa Monstros, Doca Orbital, Altar Generais, Extrator e 4 Torres
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Void && e.DefId == SquadCatalog.VoidMain));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Void && e.DefId == SquadConquestCatalog.VoidMonsterPit));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Void && e.DefId == SquadConquestCatalog.VoidShipyard));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Void && e.DefId == SquadCatalog.VoidForge));
            Assert.AreEqual(4, sim.Entities.Count(e => e.Faction == SquadFaction.Void && e.DefId == SquadCatalog.VoidTower));

            // 5 coletores ANU iniciais incluindo os 3 modelos Warcraft (Aranha, Drone, Golem)
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadCatalog.ExpWorker));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadConquestCatalog.ExpWorkerDrone));
            Assert.IsTrue(sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadConquestCatalog.ExpWorkerGolem));

            // 2 Generais Especiais Arconde defendem Coração de ANU (Tier 5)
            int archonGenerals = sim.Entities.Count(e => e.Faction == SquadFaction.Void && e.IsHero);
            Assert.AreEqual(2, archonGenerals);
        }

        [Test]
        public void LaneWaves_DispatchAcrossThreeLanes_AndHonorFocusLane()
        {
            var session = CreateConquest("planet_terra_verde", 1);
            var sim = session.Sim;

            // Avança 7s para disparar a 1ª onda (timer inicial 6s)
            Run(sim, 7f);

            var anuWaveUnits = sim.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit && e.Alive).ToList();
            Assert.GreaterOrEqual(anuWaveUnits.Count, 5, "Onda inicial ANU deve despachar tropas Terrenas, Monstros e Naves.");
            Assert.IsTrue(anuWaveUnits.Any(u => u.AssignedLane == SquadLaneId.Top));
            Assert.IsTrue(anuWaveUnits.Any(u => u.AssignedLane == SquadLaneId.Mid));
            Assert.IsTrue(anuWaveUnits.Any(u => u.AssignedLane == SquadLaneId.Bot));

            // Foca todas as ondas na rota Top
            sim.Player(SquadFaction.Expedition).WaveConfig.FocusLane = SquadLaneId.Top;
            int beforeCount = sim.Entities.Count(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit);
            int spawned = SquadLaneWaveSystem.DispatchWave(sim, SquadFaction.Expedition);
            Assert.Greater(spawned, 0);
            var newlySpawned = sim.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsWaveUnit).Skip(beforeCount).ToList();
            Assert.IsTrue(newlySpawned.All(u => u.AssignedLane == SquadLaneId.Top));
        }

        [Test]
        public void AutoSkills_TroopsMonstersAndShips_CastRealAbilitiesInCombat()
        {
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;
            var caster = sim.SpawnUnit("anu_cls_arcanista_plasma", SquadFaction.Expedition, new Vec2(20f, 20f));
            var target = sim.SpawnUnit("arc_mon_khardun_crust_devourer", SquadFaction.Void, new Vec2(25f, 20f));

            Run(sim, 4f);
            bool sawAbilityEvent = sim.Events.Any(ev => ev.Type == SquadEventType.Cast && ev.SourceId == caster.Id);
            Assert.IsTrue(sawAbilityEvent, "Tropas com UnitAbilities devem conjurar habilidades automaticamente em combate.");
            Assert.Less(target.Hp, target.MaxHp);
        }

        [Test]
        public void FlyingAirShips_CrossBlockedTerrain_AndReachTarget()
        {
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;
            // Muralha intransponível no meio do mapa
            sim.Grid.BlockRect(22, 0, 25, 47);

            var ship = sim.SpawnUnit("anu_ship_ship_anu_solar_interceptor", SquadFaction.Expedition, new Vec2(16f, 24f));
            var targetPos = new Vec2(36f, 24f);
            sim.IssueOrder(ship, SquadOrder.Move(targetPos));

            Run(sim, 6f);
            Assert.Greater(ship.Pos.X, 26f, "Nave voadora deve atravessar obstáculos terrestres sem ficar presa na muralha.");
        }

        [Test]
        public void Selection_AssignGroup_RejectsEnemyEntities()
        {
            var sim = new SquadBattleSim(40, 40);
            var enemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(20f, 20f));
            var ally = sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(10f, 10f));

            var sel = new SquadSelection(SquadFaction.Expedition);
            sel.SetSingle(enemy.Id);
            sel.AssignGroup(1, sim);
            Assert.IsFalse(sel.RecallGroup(sim, 1), "Unidades inimigas não podem ser vinculadas a grupos de controle do jogador.");

            sel.SetSingle(ally.Id);
            sel.AssignGroup(1, sim);
            Assert.IsTrue(sel.RecallGroup(sim, 1));
            Assert.AreEqual(1, sel.Selected.Count);
            Assert.AreEqual(ally.Id, sel.Selected[0]);
        }

        [Test]
        public void DeadBuilder_RefundsResources_WhenKilledBeforeStartingConstruction()
        {
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;
            var p = sim.Player(SquadFaction.Expedition);
            p.Minerals = 500;
            p.Metals = 200;

            var worker = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(10f, 10f));
            var buildPos = new Vec2(35f, 35f);
            var res = sim.OrderBuild(worker, SquadCatalog.ExpSupply, buildPos);
            Assert.AreEqual(SquadCommandResult.Ok, res);
            Assert.Less(p.Minerals, 500);

            // Mata o construtor antes de chegar ao canteiro -> deve reembolsar
            sim.DealDamage(null, worker, 9999);
            sim.Tick(SquadBattleSim.FixedStep);
            Assert.AreEqual(500, p.Minerals, "Recursos reservados por construtor abatido antes da obra devem ser reembolsados.");
        }

        [Test]
        public void Worker_FindsNearbyResourceNode_WhenCurrentNodeDepletes()
        {
            var sim = new SquadBattleSim(48, 48);
            sim.FogEnabled = false;
            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(14f, 20f), true);
            var node1 = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(24f, 20f), 10);
            var node2 = sim.SpawnResource(PlanetResourceType.Minerals, new Vec2(26f, 24f), 500);
            var worker = sim.SpawnUnit(SquadCatalog.ExpWorker, SquadFaction.Expedition, new Vec2(21f, 20f));

            sim.IssueOrder(worker, SquadOrder.Gather(node1.Id));
            Run(sim, 35f);

            Assert.IsFalse(node1.Alive, "Primeiro veio deve ter se esgotado.");
            Assert.Less(node2.ResourceAmount, 500, "Coletor deve migrar automaticamente para o segundo veio próximo.");
            Assert.Greater(sim.Player(SquadFaction.Expedition).Minerals, 10);
        }

        [Test]
        public void PlanetaryConquestFlow_VictoryUnlocksBaseMode_GrantsSpoils_AndSpawnsThreeStarterHarvesters()
        {
            var session = new GameSession();
            string pid = PlanetConquestManager.RecommendedFirstBasePlanetId;
            var planet = session.Galaxy.GetPlanet(pid);
            Assert.IsNotNull(planet);

            // Libera órbita e inicia batalha de Conquista Planetária
            session.ClearOrbitalConquestHook(pid);
            var startRes = session.StartPlanetaryConquestBattle(pid);
            Assert.IsTrue(startRes.Ok, startRes.Message);
            Assert.AreEqual(PlanetConquestStage.GroundConquestBattle, session.PlanetConquest.GetOrCreateRecord(planet).Stage);

            int metalsBefore = session.ResourceMine.Metals;
            int mineralsBefore = session.ResourceMine.Minerals;
            int goldBefore = session.Inventory.Gold;

            // Vitória com autoFoundBase = true -> conquista planeta e entra no Modo Base com 3 coletores Warcraft
            var winRes = session.CompletePlanetaryConquestBattle(pid, victory: true, bonusMetals: 40, bonusMinerals: 60, bonusOrganic: 25, autoFoundBase: true);
            Assert.IsTrue(winRes.Ok, winRes.Message);

            var rec = session.PlanetConquest.GetOrCreateRecord(planet);
            Assert.IsTrue(rec.GroundBattleWon);
            Assert.IsTrue(rec.IsConquered);
            Assert.AreEqual(PlanetConquestStage.Conquered, rec.Stage);
            Assert.Greater(session.Inventory.Gold, goldBefore);
            Assert.GreaterOrEqual(session.ResourceMine.Metals, metalsBefore + 40);
            Assert.GreaterOrEqual(session.ResourceMine.Minerals, mineralsBefore + 60);

            // Coletores iniciais Warcraft criados na mina do planeta (2 Robôs + 1 Ser Bio-Minerador)
            var workers = session.ResourceMine.GetWorkersOnPlanet(pid);
            Assert.GreaterOrEqual(workers.Count, 3, "Modo Base deve iniciar com os 3 coletores Warcraft ativos.");
            Assert.AreEqual(2, workers.Count(w => w.Kind == MinerKind.Robot));
            Assert.AreEqual(1, workers.Count(w => w.Kind == MinerKind.Being));
        }

        [Test]
        public void TerraNovaHarvesters_RecordHarvesterDelivery_DepositsRealResourcesIntoInventoryAndMine()
        {
            var session = new GameSession();
            string pid = PlanetConquestManager.RecommendedFirstBasePlanetId;
            session.ClearOrbitalConquestHook(pid);
            session.CompletePlanetaryConquestBattle(pid, victory: true, autoFoundBase: true);

            int metalsBefore = session.ResourceMine.Metals;
            int invMetalsBefore = session.Inventory.GetCount("res_metals");

            int deposited = session.RecordHarvesterDeliveryForActivePlanet(PlanetResourceType.Metals, 3);
            Assert.GreaterOrEqual(deposited, 3);
            Assert.AreEqual(metalsBefore + deposited, session.ResourceMine.Metals);
            Assert.AreEqual(invMetalsBefore + deposited, session.Inventory.GetCount("res_metals"));
        }

        [Test]
        public void BasePlacementRules_EvaluateMove_AllowsRotatingAtOwnRevealEdge()
        {
            var grid = new BaseFootprintGrid(BaseBuildZone.Default);
            Assert.IsTrue(BaseBuildingCatalog.TryGet(BaseBuildingCatalog.HeadquartersId, out var hqDef));
            Assert.IsTrue(BaseBuildingCatalog.TryGet("starship_pad", out var padDef));
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = hqDef.Id, OriginX = 0, OriginZ = 0, Width = hqDef.Width, Depth = hqDef.Depth, RotationQuarterTurns = 0 });
            // Coloca o pad no limite da zona revelada e gira no mesmo ponto
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = padDef.Id, OriginX = 6, OriginZ = 0, Width = padDef.Width, Depth = padDef.Depth, RotationQuarterTurns = 0 });

            var ev = BasePlacementRules.EvaluateMove(padDef, 6, 0, 1, grid, colonyFounded: true);
            Assert.IsTrue(ev.IsValid, $"Rotação na própria borda revelada não pode falhar como NotRevealed: {ev.Message}");
        }

        [Test]
        public void PlanetConquestManager_LegacyRetiredGuardianStage_StillMigratesToMothershipLanding()
        {
            var mgr = new PlanetConquestManager();
            mgr.Records.Add(new PlanetConquestRecord
            {
                PlanetId = "planet_terra_verde",
                Stage = (PlanetConquestStage)PlanetConquestManager.RetiredGuardianStageValue
            });
            mgr.MigrateRetiredGuardianStage();
            Assert.AreEqual(PlanetConquestStage.ReadyForMothershipLanding, mgr.Records[0].Stage);
            Assert.IsTrue(mgr.Records[0].OrbitCleared);
        }
    }
}
