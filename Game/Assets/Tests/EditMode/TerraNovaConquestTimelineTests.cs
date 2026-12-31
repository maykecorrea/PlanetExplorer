using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite pura (Core-only) validando a cronologia oficial de Terra Nova (144.txt):
    /// - startWithoutPlayerMain (0 predios ANU, base Arconde completa com 9 tipos + IsPrimaryCitadel, 4 coletores livres, Met1 livre da Forja, coletor organico Arconde, heroi fallback)
    /// - TerraNovaRtsTutorialState (Passos 1->2->3->4->Completed, baseline Step 2, sem duplo-notify, SkipAll, ConsumeJustCompleted, bloqueio de ondas dos dois lados)
    /// - TryQuickEstablishOrUpgradeBase sem cheat +80/+40 e com construcao real de ExpMain
    /// - MoveHeroSquadFreely, ToggleHeroGuardStance (0.55f DR) e CheckVictory pela Cidadela Primaria
    /// - SquadAiDirector (_attackThreshold <= 46 e pausa durante tutorial)
    /// - PlanetConquestManager (bloqueio do bypass [L], TerraNovaConquered apenas apos pouso, campo publico TerraNovaRtsTutorialCompleted e reset)
    /// - BasePlacementRules multi-instancia (MaxCount > 1) preservando torretas irmas
    /// </summary>
    public sealed class TerraNovaConquestTimelineTests
    {
        private static void Run(SquadBattleSim sim, float seconds)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(seconds / SquadBattleSim.FixedStep));
            for (int i = 0; i < steps; i++)
            {
                if (sim.IsOver) break;
                sim.Tick(SquadBattleSim.FixedStep);
            }
        }

        private static List<SquadHeroDef> BuildDefaultHeroes()
        {
            var list = new List<SquadHeroDef>();
            foreach (var id in SquadHeroFactory.DefaultPartyIds)
            {
                var h = SquadHeroFactory.BuildFromParty(id, SquadFaction.Expedition, "Kael");
                if (h != null) list.Add(h);
            }
            return list;
        }

        private static SquadBattleSim BuildTerraNovaSim(bool startWithoutPlayerMain, IList<SquadHeroDef> heroes = null, int seed = 2026)
        {
            SquadConquestCatalog.EnsureInitialized();
            var spec = SquadPlanetTheaterCatalog.GetForPlanetId("planet_terra_verde");
            var map = SquadMapCatalog.LayoutForTheater(spec);
            var sim = new SquadBattleSim(map.WidthTiles, map.HeightTiles, seed);
            SquadMapCatalog.BuildForPlanet(sim, spec, heroes, voidHero: null, startWithoutPlayerMain: startWithoutPlayerMain);
            return sim;
        }

        private static bool IsInsideBuildingFootprint(SquadGrid grid, SquadEntity building, Vec2 point)
        {
            int half = building.Footprint / 2;
            int bx = grid.TileX(building.Pos.X);
            int bz = grid.TileZ(building.Pos.Z);
            int px = grid.TileX(point.X);
            int pz = grid.TileZ(point.Z);
            return px >= bx - half && px < bx - half + building.Footprint
                && pz >= bz - half && pz < bz - half + building.Footprint;
        }

        [Test]
        public void StartWithoutPlayerMain_SpawnsZeroAnuBuildings_FullArchonBase_FourClearCollectors_BalancedArchon_AndFallbackHero()
        {
            var sim = BuildTerraNovaSim(startWithoutPlayerMain: true, heroes: null);

            Assert.IsTrue(sim.IsTerraNovaMode);
            Assert.IsNotNull(sim.TerraNovaTutorial, "Terra Nova com startWithoutPlayerMain=true deve criar o tutorial RTS.");
            Assert.AreEqual(TerraNovaTutorialStep.Step1_BuildBase, sim.TerraNovaTutorial.Step);

            // 0 predios ANU iniciais
            int anuBuildings = sim.Entities.Count(e => e.Faction == SquadFaction.Expedition && e.IsBuilding);
            Assert.AreEqual(0, anuBuildings, "Primeiro pouso em Terra Nova deve iniciar com 0 predios ANU.");

            // Base Arconde completa com todos os 9 tipos (incluindo VoidSanctum) e IsPrimaryCitadel
            string[] expectedArchonTypes =
            {
                SquadCatalog.VoidMain,
                SquadCatalog.VoidBarracks,
                SquadCatalog.VoidForge,
                SquadCatalog.VoidSanctum,
                SquadCatalog.VoidSupply,
                SquadCatalog.VoidTower,
                SquadConquestCatalog.VoidMonsterPit,
                SquadConquestCatalog.VoidShipyard,
                SquadConquestCatalog.VoidMineExtractor
            };
            foreach (var bId in expectedArchonTypes)
            {
                Assert.IsTrue(
                    sim.Entities.Any(e => e.Faction == SquadFaction.Void && e.IsCompleteBuilding && e.DefId == bId),
                    $"Base Arconde deve iniciar completa com '{bId}'.");
            }
            var voidMain = sim.Entities.FirstOrDefault(e => e.Faction == SquadFaction.Void && e.DefId == SquadCatalog.VoidMain);
            Assert.IsNotNull(voidMain);
            Assert.IsTrue(voidMain.IsPrimaryCitadel, "VoidMain inicial deve ser marcado como IsPrimaryCitadel.");

            // 4 coletores ANU iniciais livres de recursos
            var anuWorkers = sim.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsWorker).ToList();
            Assert.AreEqual(4, anuWorkers.Count, "Devem nascer exatamente 4 coletores ANU iniciais.");
            var resources = sim.Entities.Where(e => e.IsResource).ToList();
            foreach (var w in anuWorkers)
            {
                foreach (var res in resources)
                {
                    bool sameTile = sim.Grid.TileX(w.Pos.X) == sim.Grid.TileX(res.Pos.X)
                        && sim.Grid.TileZ(w.Pos.Z) == sim.Grid.TileZ(res.Pos.Z);
                    Assert.IsFalse(sameTile, $"Coletor ANU {w.DefId} nao pode sobrepor recurso {res.ResourceType} no tile ({sim.Grid.TileX(w.Pos.X)},{sim.Grid.TileZ(w.Pos.Z)}).");
                }
            }

            // Coletor Arconde balanceado em Materia Organica
            var voidWorkers = sim.Entities.Where(e => e.Faction == SquadFaction.Void && e.IsWorker).ToList();
            Assert.GreaterOrEqual(voidWorkers.Count, 3);
            bool hasVoidOrganicGatherer = voidWorkers.Any(w =>
            {
                if (w.Order.Type != SquadOrderType.Gather) return false;
                var node = sim.GetAlive(w.Order.TargetId);
                return node != null && node.IsResource && node.ResourceType == PlanetResourceType.OrganicMatter;
            });
            Assert.IsTrue(hasVoidOrganicGatherer, "Base Arconde deve iniciar com ao menos 1 coletor designado para Materia Organica.");

            // Heroi fallback quando expeditionHeroes e null
            var nullHeroList = sim.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsHero).ToList();
            Assert.GreaterOrEqual(nullHeroList.Count, 1, "Deve spawnar heroi fallback quando expeditionHeroes e null.");

            // Heroi fallback quando expeditionHeroes esta vazio
            var simEmptyHeroes = BuildTerraNovaSim(startWithoutPlayerMain: true, heroes: new List<SquadHeroDef>(), seed: 2027);
            var emptyHeroList = simEmptyHeroes.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsHero).ToList();
            Assert.GreaterOrEqual(emptyHeroList.Count, 1, "Deve spawnar heroi fallback quando expeditionHeroes esta vazio.");
        }

        [Test]
        public void FullAnuBase_Met1IsClearOfForge_AndTutorialIsNullWhenStartWithoutPlayerMainIsFalse()
        {
            var sim = BuildTerraNovaSim(startWithoutPlayerMain: false, heroes: BuildDefaultHeroes());

            Assert.IsNull(sim.TerraNovaTutorial, "Quando startWithoutPlayerMain=false, TerraNovaTutorial nao deve ser criado.");

            var forge = sim.Entities.FirstOrDefault(e => e.Faction == SquadFaction.Expedition && e.DefId == SquadCatalog.ExpForge);
            Assert.IsNotNull(forge);
            var metals = sim.Entities.Where(e => e.IsResource && e.ResourceType == PlanetResourceType.Metals).ToList();
            Assert.GreaterOrEqual(metals.Count, 2);
            foreach (var met in metals)
            {
                Assert.IsFalse(
                    IsInsideBuildingFootprint(sim.Grid, forge, met.Pos),
                    $"No de Metal ({met.Pos.X:F1}, {met.Pos.Z:F1}) nao pode sobrepor a pegada de ExpForge ({forge.Pos.X:F1}, {forge.Pos.Z:F1}).");
            }
        }

        [Test]
        public void TerraNovaRtsTutorial_Steps1To4_NoPrematureStep2_NoDoubleNotify_SkipAll_AndBothFactionWaveHold()
        {
            // 1) Fluxo completo 1->2->3->4->Completed com baseline no Step 2 e ConsumeJustCompleted
            var tut = new TerraNovaRtsTutorialState();
            int completedEvents = 0;
            tut.OnCompletedCallback += () => completedEvents++;

            Assert.AreEqual(TerraNovaTutorialStep.Step1_BuildBase, tut.Step);
            Assert.IsTrue(tut.ShouldHoldEnemyWaves);
            Assert.IsFalse(tut.ConsumeJustCompleted());

            // Entregas antes do Step 2 e ataque antes do Step 4 nao podem avancar passos prematuramente
            tut.NotifyResourceDelivered(PlanetResourceType.Minerals, 50);
            tut.NotifyResourceDelivered(PlanetResourceType.Metals, 20);
            tut.NotifyResourceDelivered(PlanetResourceType.OrganicMatter, 30);
            tut.NotifyAttackCommandIssued();
            Assert.IsFalse(tut.AttackCommandIssued);
            Assert.AreEqual(TerraNovaTutorialStep.Step1_BuildBase, tut.Step);

            // Step 1 -> Step 2 (snapshot do baseline impede conclusao imediata pelas entregas previas)
            tut.NotifyBaseEstablished();
            Assert.AreEqual(TerraNovaTutorialStep.Step2_BuildMinersAndGather, tut.Step);
            Assert.IsTrue(tut.ShouldHoldEnemyWaves);
            Assert.AreEqual(0, tut.MineralsDeliveredInStep);
            Assert.AreEqual(0, tut.MetalsDeliveredInStep);
            Assert.AreEqual(0, tut.OrganicDeliveredInStep);

            tut.NotifyMinerBuilt();
            Assert.AreEqual(TerraNovaTutorialStep.Step2_BuildMinersAndGather, tut.Step,
                "Entregas previas ao Step 2 nao podem concluir o Step 2 prematuramente.");

            tut.NotifyResourceDelivered(PlanetResourceType.Minerals, 8);
            Assert.AreEqual(TerraNovaTutorialStep.Step2_BuildMinersAndGather, tut.Step, "Faltam entregas de Metal e Organica no Step 2.");
            tut.NotifyResourceDelivered(PlanetResourceType.OrganicMatter, 6);
            Assert.AreEqual(TerraNovaTutorialStep.Step2_BuildMinersAndGather, tut.Step, "Falta entrega de Metal no Step 2.");
            tut.NotifyResourceDelivered(PlanetResourceType.Metals, 5);
            Assert.AreEqual(TerraNovaTutorialStep.Step3_TrainSoldiers, tut.Step);
            Assert.IsTrue(tut.ShouldHoldEnemyWaves);

            // Ataque durante Step 3 continua ignorado
            tut.NotifyAttackCommandIssued();
            Assert.IsFalse(tut.AttackCommandIssued);
            Assert.AreEqual(TerraNovaTutorialStep.Step3_TrainSoldiers, tut.Step);

            // Step 3 -> Step 4 (agora as ondas sao liberadas)
            tut.NotifySoldierTrained();
            Assert.AreEqual(TerraNovaTutorialStep.Step4_CommandAttack, tut.Step);
            Assert.IsFalse(tut.ShouldHoldEnemyWaves);

            // Step 4 -> Completed
            tut.NotifyAttackCommandIssued();
            Assert.AreEqual(TerraNovaTutorialStep.Completed, tut.Step);
            Assert.IsTrue(tut.IsCompleted);
            Assert.IsFalse(tut.IsActive);
            Assert.IsFalse(tut.ShouldHoldEnemyWaves);
            Assert.AreEqual(1, completedEvents);
            Assert.IsTrue(tut.ConsumeJustCompleted());
            Assert.IsFalse(tut.ConsumeJustCompleted(), "ConsumeJustCompleted deve retornar true apenas uma vez.");

            // 2) SkipAll()
            var skippedTut = new TerraNovaRtsTutorialState();
            int skipCallbacks = 0;
            skippedTut.OnCompletedCallback += () => skipCallbacks++;
            skippedTut.SkipAll();
            Assert.IsTrue(skippedTut.Skipped);
            Assert.IsTrue(skippedTut.IsCompleted);
            Assert.IsFalse(skippedTut.IsActive);
            Assert.IsFalse(skippedTut.ShouldHoldEnemyWaves);
            Assert.AreEqual(1, skipCallbacks);
            Assert.IsTrue(skippedTut.ConsumeJustCompleted());
            Assert.IsFalse(skippedTut.ConsumeJustCompleted());
            skippedTut.SkipAll();
            Assert.AreEqual(1, skipCallbacks, "Chamar SkipAll repetido nao deve disparar callback novamente.");

            // 3) Sem duplo-notify em TryQuickTrainMinerRobot / TryQuickTrainSoldier (TryTrain notifica uma vez)
            var sim = BuildTerraNovaSim(startWithoutPlayerMain: false, heroes: BuildDefaultHeroes());
            sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();
            sim.TerraNovaTutorial.NotifyBaseEstablished();
            var expPlayer = sim.Player(SquadFaction.Expedition);
            expPlayer.Minerals = 2000;
            expPlayer.Metals = 1000;
            expPlayer.Organic = 500;

            int minersBefore = sim.TerraNovaTutorial.MinersBuilt;
            Assert.IsTrue(sim.TryQuickTrainMinerRobot(SquadFaction.Expedition, out _));
            Assert.AreEqual(minersBefore, sim.TerraNovaTutorial.MinersBuilt,
                "Enfileirar minerador nao deve completar o tutorial antes de terminar o treino.");
            for (int t = 0; t < 400 && sim.TerraNovaTutorial.MinersBuilt < minersBefore + 1; t++)
                sim.Tick(0.1f);
            Assert.AreEqual(minersBefore + 1, sim.TerraNovaTutorial.MinersBuilt,
                "TryQuickTrainMinerRobot deve notificar o tutorial exatamente uma vez ao concluir.");

            int soldiersBefore = sim.TerraNovaTutorial.SoldiersTrained;
            Assert.IsTrue(sim.TryQuickTrainSoldier(SquadFaction.Expedition, out _));
            Assert.AreEqual(soldiersBefore, sim.TerraNovaTutorial.SoldiersTrained,
                "Enfileirar soldado nao deve completar o tutorial antes de terminar o treino.");
            for (int t = 0; t < 400 && sim.TerraNovaTutorial.SoldiersTrained < soldiersBefore + 1; t++)
                sim.Tick(0.1f);
            Assert.AreEqual(soldiersBefore + 1, sim.TerraNovaTutorial.SoldiersTrained,
                "TryQuickTrainSoldier deve notificar o tutorial exatamente uma vez ao concluir.");

            // 4) ShouldHoldEnemyWaves segura ondas inimigas (Void), mantendo ondas aliadas (Expedition) ativas
            sim.TerraNovaTutorial = new TerraNovaRtsTutorialState();
            sim.TerraNovaTutorial.NotifyBaseEstablished();
            Assert.IsTrue(sim.TerraNovaTutorial.ShouldHoldEnemyWaves);
            sim.Player(SquadFaction.Expedition).WaveConfig.AutoWavesEnabled = true;
            sim.Player(SquadFaction.Expedition).WaveConfig.WaveTimer = 0.05f;
            sim.Player(SquadFaction.Void).WaveConfig.AutoWavesEnabled = true;
            sim.Player(SquadFaction.Void).WaveConfig.WaveTimer = 0.05f;
            int expWavesBefore = sim.Player(SquadFaction.Expedition).WaveConfig.WavesDispatched;
            int voidWavesBefore = sim.Player(SquadFaction.Void).WaveConfig.WavesDispatched;

            SquadLaneWaveSystem.TickWaves(sim, 1.0f);
            Assert.Greater(sim.Player(SquadFaction.Expedition).WaveConfig.WavesDispatched, expWavesBefore,
                "Ondas aliadas ANU devem continuar despachando enquanto ShouldHoldEnemyWaves=true.");
            Assert.AreEqual(voidWavesBefore, sim.Player(SquadFaction.Void).WaveConfig.WavesDispatched,
                "Ondas Arconde devem ficar pausadas enquanto ShouldHoldEnemyWaves=true.");

            sim.TerraNovaTutorial.SkipAll();
            SquadLaneWaveSystem.TickWaves(sim, 1.0f);
            Assert.Greater(sim.Player(SquadFaction.Void).WaveConfig.WavesDispatched, voidWavesBefore,
                "Apos encerrar tutorial, ondas Arconde devem voltar a despachar.");
        }

        [Test]
        public void TryQuickEstablishOrUpgradeBase_DoesNotGrantCheatResources_AndPlacesRealExpMain()
        {
            var sim = BuildTerraNovaSim(startWithoutPlayerMain: true, heroes: BuildDefaultHeroes());
            var exp = sim.Player(SquadFaction.Expedition);
            var mainDef = SquadCatalog.Building(SquadCatalog.ExpMain);
            Assert.IsNotNull(mainDef);

            // Sem recursos suficientes: falha sem nenhum cheat silencioso (+80/+40)
            exp.Minerals = 0;
            exp.Metals = 0;
            exp.Organic = 0;
            bool failed = sim.TryQuickEstablishOrUpgradeBase(SquadFaction.Expedition, out _);
            Assert.IsFalse(failed, "Nao pode estabelecer base sem recursos.");
            Assert.AreEqual(0, exp.Minerals, "Nenhum cheat de minerais (+80) permitido.");
            Assert.AreEqual(0, exp.Metals, "Nenhum cheat de metais permitido.");
            Assert.AreEqual(0, exp.Organic, "Nenhum cheat de organicos (+40) permitido.");
            Assert.IsFalse(sim.HasMainBuilding(SquadFaction.Expedition));

            // Com recursos suficientes: despacha construtor real para erguer ExpMain
            exp.Minerals = mainDef.CostMinerals + 50;
            exp.Metals = mainDef.CostMetals + 50;
            exp.Organic = 0;
            int minBefore = exp.Minerals;
            int metBefore = exp.Metals;

            bool ok = sim.TryQuickEstablishOrUpgradeBase(SquadFaction.Expedition, out string fb);
            Assert.IsTrue(ok, fb);
            Assert.LessOrEqual(exp.Minerals, minBefore);
            Assert.LessOrEqual(exp.Metals, metBefore);

            bool hasBuilderOrMain = sim.HasMainBuilding(SquadFaction.Expedition)
                || sim.Entities.Any(e => e.Faction == SquadFaction.Expedition && e.IsWorker
                    && e.Order.Type == SquadOrderType.Build && e.Order.BuildingId == SquadCatalog.ExpMain);
            Assert.IsTrue(hasBuilderOrMain, "Deve posicionar ExpMain ou despachar coletor para construi-lo.");

            // Avanca simulacao para confirmar construcao real de ExpMain (IsPrimaryCitadel)
            Run(sim, 10f);
            var placedMain = sim.Entities.FirstOrDefault(e => e.Faction == SquadFaction.Expedition && e.IsBuilding && e.DefId == SquadCatalog.ExpMain);
            Assert.IsNotNull(placedMain, "Coletor deve iniciar/erguer a estrutura real ExpMain.");
            Assert.IsTrue(placedMain.IsPrimaryCitadel, "Primeira ExpMain construida deve receber IsPrimaryCitadel.");

            // Sem coletor vivo: falha sem cobrar recursos e sem criar fundacao remota sem construtor
            var simNoWorker = BuildTerraNovaSim(startWithoutPlayerMain: true, heroes: BuildDefaultHeroes(), seed: 2033);
            foreach (var w in simNoWorker.Entities.Where(e => e.Faction == SquadFaction.Expedition && e.IsWorker).ToList())
                simNoWorker.DealDamage(null, w, 99999);
            var exp2 = simNoWorker.Player(SquadFaction.Expedition);
            exp2.Minerals = mainDef.CostMinerals;
            exp2.Metals = mainDef.CostMetals;
            Assert.IsFalse(simNoWorker.TryQuickEstablishOrUpgradeBase(SquadFaction.Expedition, out string fb2),
                "Sem coletores vivos, TryQuickEstablishOrUpgradeBase deve falhar sem criar fundacao remota.");
            Assert.IsFalse(string.IsNullOrWhiteSpace(fb2), "Falha sem coletores vivos deve retornar feedback claro.");
            Assert.AreEqual(mainDef.CostMinerals, exp2.Minerals, "Falha sem coletores vivos nao pode cobrar minerais.");
            Assert.AreEqual(mainDef.CostMetals, exp2.Metals, "Falha sem coletores vivos nao pode cobrar metais.");
            Assert.IsNull(simNoWorker.GetMainBase(SquadFaction.Expedition),
                "Nao pode posicionar ExpMain sem coletor vivo para construir.");
        }

        [Test]
        public void MoveHeroSquadFreely_HonorsSelection_Slow_WallBlock_ManualMoveGrace_AndCancelsOrders()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(48, 48, 91);
            sim.FogEnabled = false;

            var h1Def = SquadHeroFactory.BuildFromParty(SquadHeroFactory.DefaultPartyIds[0], SquadFaction.Expedition, "Kael");
            var h2Def = SquadHeroFactory.BuildFromParty(SquadHeroFactory.DefaultPartyIds[1], SquadFaction.Expedition, "Aurelia");
            var h1 = sim.SpawnHero(h1Def, new Vec2(30f, 30f));
            var h2 = sim.SpawnHero(h2Def, new Vec2(30f, 36f));
            var dummyEnemy = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(60f, 30f));
            var heroIds = new List<int> { h1.Id, h2.Id };

            // Cancela Attack e Hold + ativa ManualMoveGraceTimer + move somente subconjunto selecionado
            sim.IssueOrder(h1, SquadOrder.Attack(dummyEnemy.Id));
            Assert.AreEqual(SquadOrderType.Attack, h1.Order.Type);
            Vec2 h2Start = h2.Pos;
            Assert.IsTrue(sim.MoveHeroSquadFreely(SquadFaction.Expedition, heroIds, new[] { h1.Id }, new Vec2(1f, 0f), 0.1f));
            Assert.AreEqual(SquadOrderType.None, h1.Order.Type, "Movimento livre deve cancelar ordem Attack.");
            Assert.Greater(h1.ManualMoveGraceTimer, 0f);
            Assert.Greater(h1.Pos.X, 30f);
            Assert.AreEqual(h2Start.X, h2.Pos.X, 1e-4f, "Heroi fora da selecao nao deve mover.");
            Assert.AreEqual(h2Start.Z, h2.Pos.Z, 1e-4f);

            sim.IssueOrder(h1, SquadOrder.Hold());
            Assert.AreEqual(SquadOrderType.Hold, h1.Order.Type);
            Assert.IsTrue(sim.MoveHeroSquadFreely(SquadFaction.Expedition, heroIds, new[] { h1.Id }, new Vec2(1f, 0f), 0.05f));
            Assert.AreEqual(SquadOrderType.None, h1.Order.Type, "Movimento livre deve cancelar ordem Hold.");

            // Respeita Slow via MoveSpeedOf
            float xBeforeNorm = h1.Pos.X;
            sim.MoveHeroSquadFreely(SquadFaction.Expedition, heroIds, new[] { h1.Id }, new Vec2(1f, 0f), 0.1f);
            float distNormal = h1.Pos.X - xBeforeNorm;

            h1.SlowTimer = 2.0f;
            h1.SlowFactor = 0.50f;
            float xBeforeSlow = h1.Pos.X;
            sim.MoveHeroSquadFreely(SquadFaction.Expedition, heroIds, new[] { h1.Id }, new Vec2(1f, 0f), 0.1f);
            float distSlow = h1.Pos.X - xBeforeSlow;
            Assert.AreEqual(distNormal * 0.5f, distSlow, 0.05f, "Slow de 50% deve reduzir deslocamento pela metade.");
            h1.SlowTimer = 0f;
            h1.SlowFactor = 0f;

            // Bloqueio por parede zera velocidade
            int wallTx = sim.Grid.TileX(h1.Pos.X) + 1;
            int h1Tz = sim.Grid.TileZ(h1.Pos.Z);
            sim.Grid.BlockRect(wallTx, h1Tz - 3, wallTx + 2, h1Tz + 3);
            h1.Pos = new Vec2(wallTx * SquadGrid.TileSize - Math.Max(h1.Radius, 0.15f) - 0.02f, h1.Pos.Z);
            h1.Velocity = new Vec2(5f, 0f);
            bool movedIntoWall = sim.MoveHeroSquadFreely(SquadFaction.Expedition, heroIds, new[] { h1.Id }, new Vec2(1f, 0f), 0.1f);
            Assert.IsFalse(movedIntoWall, "Parede bloqueada deve impedir deslocamento.");
            Assert.AreEqual(0f, h1.Velocity.X, 1e-4f, "Bloqueio por parede deve zerar Velocity.X.");
            Assert.AreEqual(0f, h1.Velocity.Z, 1e-4f, "Bloqueio por parede deve zerar Velocity.Z.");
        }

        [Test]
        public void ToggleHeroGuardStance_Applies055DamageReduction_AndTogglesHold()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(48, 48, 92);
            sim.FogEnabled = false;
            var hDef = SquadHeroFactory.BuildFromParty(SquadHeroFactory.DefaultPartyIds[0], SquadFaction.Expedition, "Kael");
            var hero = sim.SpawnHero(hDef, new Vec2(24f, 24f));
            var attacker = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(28f, 24f));

            float hp0 = hero.Hp;
            sim.DealDamage(attacker, hero, 100);
            float normalDamage = hp0 - hero.Hp;

            Assert.IsTrue(sim.ToggleHeroGuardStance(SquadFaction.Expedition, hero.Id));
            Assert.IsTrue(hero.IsDefendingStance);
            Assert.AreEqual(SquadOrderType.Hold, hero.Order.Type);

            float hp1 = hero.Hp;
            sim.DealDamage(attacker, hero, 100);
            float guardDamage = hp1 - hero.Hp;
            Assert.AreEqual(normalDamage * 0.55f, guardDamage, 1.5f, "Postura de Defesa deve aplicar multiplicador 0.55f de dano.");

            Assert.IsFalse(sim.ToggleHeroGuardStance(SquadFaction.Expedition, hero.Id));
            Assert.IsFalse(hero.IsDefendingStance);
            Assert.AreEqual(SquadOrderType.None, hero.Order.Type);
        }

        [Test]
        public void CheckVictory_WinsImmediatelyWhenPrimaryArchonCitadelDies_EvenWithExpansionVoidMain()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = new SquadBattleSim(64, 64, 93);
            sim.FogEnabled = false;
            sim.IsPlanetaryConquestMode = true;

            sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), complete: true);
            var primaryVoid = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(100f, 100f), complete: true);
            var expansionVoid = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(60f, 100f), complete: true);

            Assert.IsTrue(primaryVoid.IsPrimaryCitadel, "Primeiro VoidMain deve ser a Cidadela Primaria.");
            Assert.IsFalse(expansionVoid.IsPrimaryCitadel, "Expansao VoidMain nao deve substituir a Cidadela Primaria.");

            sim.DealDamage(null, primaryVoid, 999999);
            Assert.IsTrue(sim.IsOver, "Destruir a Cidadela Primaria Arconde deve encerrar a partida mesmo com expansao viva.");
            Assert.AreEqual(SquadFaction.Expedition, sim.Winner);
            Assert.IsTrue(expansionVoid.Alive);
        }

        [Test]
        public void SquadAiDirector_CapsAttackThresholdAt46_AndRespectsTutorialHold()
        {
            SquadConquestCatalog.EnsureInitialized();
            var thresholdField = typeof(SquadAiDirector).GetField("_attackThreshold", BindingFlags.NonPublic | BindingFlags.Instance);
            var attackingField = typeof(SquadAiDirector).GetField("_attacking", BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.IsNotNull(thresholdField);
            Assert.IsNotNull(attackingField);

            foreach (var diff in new[] { SquadAiDifficulty.Easy, SquadAiDifficulty.Normal, SquadAiDifficulty.Hard })
            {
                var sim = new SquadBattleSim(64, 64, 94);
                sim.FogEnabled = false;
                sim.IsPlanetaryConquestMode = true;
                sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), complete: true);
                sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(100f, 100f), complete: true);
                for (int i = 0; i < 6; i++)
                    sim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, new Vec2(88f - i * 4f, 100f), complete: true);
                // Forca suprimento alto suficiente para sempre disparar ondas
                for (int i = 0; i < 25; i++)
                    sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(96f, 92f));

                var ai = new SquadAiDirector(sim, SquadFaction.Void, diff);
                ai.FirstWaveSeconds = 0f;
                for (int wave = 0; wave < 10; wave++)
                {
                    attackingField.SetValue(ai, false);
                    ai.Tick(Math.Max(1.1f, ai.ThinkInterval + 0.1f));
                    int th = (int)thresholdField.GetValue(ai);
                    Assert.LessOrEqual(th, 46, $"Difficulty {diff} wave {wave}: _attackThreshold ({th}) excedeu cap 46.");
                }
                Assert.GreaterOrEqual(ai.WavesLaunched, 8);
            }

            // Respeita pausa do tutorial de Terra Nova
            var tutSim = BuildTerraNovaSim(startWithoutPlayerMain: true, heroes: BuildDefaultHeroes(), seed: 95);
            Assert.IsNotNull(tutSim.TerraNovaTutorial);
            Assert.IsTrue(tutSim.TerraNovaTutorial.ShouldHoldEnemyWaves);
            for (int i = 0; i < 20; i++)
                tutSim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(100f, 100f));
            var tutAi = new SquadAiDirector(tutSim, SquadFaction.Void, SquadAiDifficulty.Hard);
            tutAi.FirstWaveSeconds = 0f;
            tutAi.Tick(1.1f);
            tutAi.Tick(1.1f);
            Assert.AreEqual(0, tutAi.WavesLaunched, "IA Arconde nao deve lancar ondas ofensivas durante ShouldHoldEnemyWaves=true.");
        }

        [Test]
        public void PlanetConquestManager_SealsLandingBypass_DelaysTerraNovaConquered_AndResetsTutorialCompletedField()
        {
            var galaxy = new StarGalaxySystem(7742);
            var terra = galaxy.GetPlanet(PlanetConquestManager.RecommendedFirstBasePlanetId);
            Assert.IsNotNull(terra);

            var mgr = new PlanetConquestManager();
            mgr.EnsureInitializedForGalaxy(galaxy);

            // Campo publico real (para serializacao JSON sem auto-property)
            var field = typeof(PlanetConquestManager).GetField("TerraNovaRtsTutorialCompleted", BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(field, "TerraNovaRtsTutorialCompleted deve ser um campo publico.");
            Assert.AreEqual(typeof(bool), field.FieldType);
            Assert.IsFalse(mgr.TerraNovaRtsTutorialCompleted);

            // Mesmo com orbita limpa (Stage=ReadyForMothershipLanding ou GroundConquestBattle), [L] fica bloqueado sem GroundBattleWon
            Assert.IsTrue(mgr.MarkOrbitalPhaseCleared(terra.PlanetId, galaxy, out _));
            Assert.IsFalse(mgr.CompleteMothershipLanding(terra, 9, -2, out _, out string blockedMsg1),
                "CompleteMothershipLanding deve falhar quando GroundBattleWon=false (ReadyForMothershipLanding).");
            Assert.IsFalse(string.IsNullOrWhiteSpace(blockedMsg1));
            Assert.IsFalse(mgr.TerraNovaConquered);

            Assert.IsTrue(mgr.BeginGroundConquestBattle(terra, heroLevel: 1, devOverride: false, out _));
            Assert.IsFalse(mgr.CompleteMothershipLanding(terra, 9, -2, out _, out _),
                "CompleteMothershipLanding deve falhar quando GroundBattleWon=false (GroundConquestBattle).");
            Assert.IsFalse(mgr.TerraNovaConquered);

            // Apos vencer a batalha RTS, TerraNovaConquered ainda permanece false ate o pouso do QG
            Assert.IsTrue(mgr.MarkGroundConquestBattleWon(terra, out _));
            Assert.IsFalse(mgr.TerraNovaConquered, "TerraNovaConquered deve continuar false ate o pouso oficial do QG.");

            // Pouso oficial apos vitoria conclui conquista e marca TerraNovaConquered=true
            Assert.IsTrue(mgr.CompleteMothershipLanding(terra, 9, -2, out var reward, out _));
            Assert.IsNotNull(reward);
            Assert.IsTrue(mgr.TerraNovaConquered);
            Assert.IsTrue(mgr.IsPlanetConquered(terra.PlanetId));

            // Tutorial completed + reset de nova campanha
            mgr.MarkTerraNovaRtsTutorialCompleted();
            Assert.IsTrue(mgr.TerraNovaRtsTutorialCompleted);
            mgr.ResetForNewCampaign(galaxy);
            Assert.IsFalse(mgr.TerraNovaRtsTutorialCompleted, "ResetForNewCampaign deve zerar TerraNovaRtsTutorialCompleted.");
            Assert.IsFalse(mgr.TerraNovaConquered);
        }

        [Test]
        public void BasePlacementRules_MultiInstanceOriginAware_MoveAndDemolishPreserveSiblingTurrets()
        {
            Assert.IsTrue(BaseBuildingCatalog.TryGet("anu_defense_turret", out var turretDef));
            Assert.Greater(turretDef.MaxCount, 1, "Torreta ANU deve suportar multiplas instancias.");

            var grid = new BaseFootprintGrid(BaseBuildZone.Default);
            grid.AddBuilding(new PlacedBaseBuilding
            {
                BuildingId = BaseBuildingCatalog.HeadquartersId,
                OriginX = 0,
                OriginZ = 0,
                Width = 2,
                Depth = 2
            });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = turretDef.Id, OriginX = 4, OriginZ = 0, Width = 1, Depth = 1 });
            grid.AddBuilding(new PlacedBaseBuilding { BuildingId = turretDef.Id, OriginX = 6, OriginZ = 0, Width = 1, Depth = 1 });

            // CanDemolish por origem alvo
            Assert.IsTrue(BasePlacementRules.CanDemolish(grid, turretDef.Id, 6, 0, out var targetB, out _));
            Assert.AreEqual(6, targetB.OriginX);
            Assert.AreEqual(0, targetB.OriginZ);
            Assert.IsFalse(BasePlacementRules.CanDemolish(grid, turretDef.Id, 5, 5, out _, out _));

            // CloneWithoutBuilding remove apenas a torre especifica e preserva a irma
            var withoutSecond = BasePlacementRules.CloneWithoutBuilding(grid, turretDef.Id, 6, 0);
            Assert.AreEqual(1, withoutSecond.CountOf(turretDef.Id));
            Assert.IsTrue(withoutSecond.IsOccupied(4, 0), "Torreta irma (4,0) deve permanecer ocupada.");
            Assert.IsFalse(withoutSecond.IsOccupied(6, 0), "Torreta removida (6,0) deve liberar seu tile.");

            // EvaluateMove por origem impede sobrepor a irma e permite girar/mover no proprio tile
            var overlapSibling = BasePlacementRules.EvaluateMove(turretDef, 4, 0, 0, grid, colonyFounded: true, sourceOriginX: 6, sourceOriginZ: 0);
            Assert.IsFalse(overlapSibling.IsValid, "Nao pode mover torreta (6,0) sobre a irma (4,0).");
            Assert.AreEqual(BasePlacementFailure.Overlap, overlapSibling.Failure);

            var moveOk = BasePlacementRules.EvaluateMove(turretDef, 6, 2, 1, grid, colonyFounded: true, sourceOriginX: 6, sourceOriginZ: 0);
            Assert.IsTrue(moveOk.IsValid, moveOk.Message);

            // Mesmo no limite MaxCount (8/8), mover uma irma funciona e novo Build falha com (8/8)
            for (int i = 2; i < turretDef.MaxCount; i++)
                grid.AddBuilding(new PlacedBaseBuilding { BuildingId = turretDef.Id, OriginX = 4 + (i % 4), OriginZ = 2 + (i / 4), Width = 1, Depth = 1 });
            Assert.AreEqual(turretDef.MaxCount, grid.CountOf(turretDef.Id));

            var buildAtCap = BasePlacementRules.Evaluate(turretDef, 8, 4, 0, grid, colonyFounded: true, canAfford: true);
            Assert.IsFalse(buildAtCap.IsValid);
            Assert.AreEqual(BasePlacementFailure.LimitReached, buildAtCap.Failure);
            StringAssert.Contains($"({turretDef.MaxCount}/{turretDef.MaxCount})", buildAtCap.Message);

            var moveAtCap = BasePlacementRules.EvaluateMove(turretDef, 8, 4, 0, grid, colonyFounded: true, sourceOriginX: 6, sourceOriginZ: 0);
            Assert.IsTrue(moveAtCap.IsValid, "Mover torreta existente no limite 8/8 deve ser permitido: " + moveAtCap.Message);
        }
    }
}
