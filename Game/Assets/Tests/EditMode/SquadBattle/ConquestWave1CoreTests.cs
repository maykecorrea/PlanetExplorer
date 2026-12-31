using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Suite pure-Core EditMode cobrindo todas as correcoes e novos contratos da Wave 1 (PR-2):
    /// mapas/rotas, economia Option A (Organico + Upkeep), upgrades Nv.1..5 (Forge/SupplyPylon/Sanctum/GeneralAltar),
    /// detectores reais de torre, Draw/Surrender/GeneralsDefeated unicos/fog em predios,
    /// perigos ambientais (CryoStorm + multiplos telegrafos), ataque orbital + IA,
    /// snapshot Capture/Restore deterministico, selecao/grade e integridade dos catalogos.
    /// Zero dependencias de UnityEngine, UnityEditor ou Presentation.
    /// </summary>
    public sealed class ConquestWave1CoreTests
    {
        private static void Run(SquadBattleSim sim, float seconds)
        {
            int steps = Math.Max(1, (int)Math.Ceiling(seconds / SquadBattleSim.FixedStep));
            for (int i = 0; i < steps && !sim.IsOver; i++)
                sim.Tick(SquadBattleSim.FixedStep);
        }

        private static SquadBattleSim CreateOpenSim(int size = 48, bool fog = false, int seed = 1337)
        {
            var sim = new SquadBattleSim(size, size, seed)
            {
                FogEnabled = fog
            };
            var exp = sim.Player(SquadFaction.Expedition);
            exp.Minerals = 5000;
            exp.Metals = 5000;
            exp.Organic = 5000;
            var vd = sim.Player(SquadFaction.Void);
            vd.Minerals = 5000;
            vd.Metals = 5000;
            vd.Organic = 5000;
            return sim;
        }

        private static SquadHeroDef CreateTestHero(string id, SquadFaction faction, float maxHp = 800f, float dmg = 25f)
        {
            return new SquadHeroDef
            {
                HeroId = id,
                NamePt = id,
                Faction = faction,
                Body = new SquadUnitDef
                {
                    Id = id,
                    NamePt = id,
                    Faction = faction,
                    Role = SquadUnitRole.Melee,
                    MaxHp = (int)maxHp,
                    MaxMana = 200,
                    Armor = 2,
                    ArmorType = SquadArmorType.Hero,
                    Damage = (int)dmg,
                    AttackRange = 2.0f,
                    AttackCooldown = 1.0f,
                    MoveSpeed = 4.6f,
                    SightRange = 12f,
                    Radius = 0.65f,
                    ModelPath = "Models/Characters/Classes/Class_04_Vanguarda"
                }
            };
        }

        private static SquadBattleSim BuildTheaterSim(SquadTheaterLayoutKind layoutKind)
        {
            var spec = new SquadPlanetTheaterSpec
            {
                PlanetId = "test_" + layoutKind.ToString().ToLowerInvariant(),
                PlanetNamePt = layoutKind.ToString(),
                LayoutKind = layoutKind,
                Biome = PlanetBiome.Temperate,
                DangerLevel = 2,
                Rarity = PlanetRarity.Rare,
                HazardKind = SquadBiomeHazardKind.None,
                WidthTiles = 96,
                HeightTiles = 96,
                CreepPool = new[] { "creep_sapo", "creep_guaxinim", "creep_cao" },
                BossCreepId = "creep_dragao"
            };
            var sim = new SquadBattleSim(spec.WidthTiles, spec.HeightTiles, 2025);
            SquadMapCatalog.BuildForPlanet(sim, spec, new[] { CreateTestHero("hero_exp", SquadFaction.Expedition) });
            return sim;
        }

        private static SquadBattleSim BuildAuroraSim()
        {
            var layout = SquadMapCatalog.AuroraRiftLayout();
            var sim = new SquadBattleSim(layout.WidthTiles, layout.HeightTiles, 2025);
            SquadMapCatalog.BuildAuroraRift(
                sim,
                layout,
                new[] { CreateTestHero("hero_exp", SquadFaction.Expedition) },
                CreateTestHero("hero_void", SquadFaction.Void));
            return sim;
        }

        private static int CountBlockedTilesOnLane(SquadBattleSim sim, IReadOnlyList<Vec2> waypoints)
        {
            int blocked = 0;
            var visited = new HashSet<int>();
            for (int i = 0; i < waypoints.Count - 1; i++)
            {
                Vec2 a = waypoints[i];
                Vec2 b = waypoints[i + 1];
                float dist = Vec2.Distance(a, b);
                int samples = Math.Max(2, (int)Math.Ceiling(dist / 0.5f));
                for (int s = 0; s <= samples; s++)
                {
                    float t = s / (float)samples;
                    float wx = a.X + (b.X - a.X) * t;
                    float wz = a.Z + (b.Z - a.Z) * t;
                    int tx = sim.Grid.TileX(wx);
                    int tz = sim.Grid.TileZ(wz);
                    int key = tz * sim.Grid.Width + tx;
                    if (!visited.Add(key)) continue;
                    if (sim.Grid.IsTerrainBlocked(tx, tz)) blocked++;
                }
            }
            return blocked;
        }

        private static float MinDistanceToNaturalResources(SquadBattleSim sim, Vec2 campCenter, PlanetResourceType? filter = null)
        {
            float min = float.MaxValue;
            for (int i = 0; i < sim.Entities.Count; i++)
            {
                var e = sim.Entities[i];
                if (!e.IsResource || !e.Alive) continue;
                if (filter.HasValue && e.ResourceType != filter.Value) continue;
                // Ignora depositos dentro da base inicial para medir expansoes naturais.
                if (Vec2.Distance(e.Pos, sim.ActiveMap.ExpeditionStart) < 20f
                    || Vec2.Distance(e.Pos, sim.ActiveMap.VoidStart) < 20f)
                    continue;
                float d = Vec2.Distance(campCenter, e.Pos);
                if (d < min) min = d;
            }
            return min;
        }

        private static SquadPlanetTheaterSpec FindMappedTheater(string planetId)
        {
            var all = new List<SquadPlanetTheaterSpec>();
            all.AddRange(SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters());
            all.AddRange(SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters());
            return all.FirstOrDefault(s => string.Equals(s.PlanetId, planetId, StringComparison.OrdinalIgnoreCase));
        }

        // 1. All 7 maps x 3 lanes x 2 factions + key geometry invariants
        [Test]
        public void Maps_AllSevenLayouts_HaveZeroBlockedLaneTiles_KeyClearances_AndCampSpacing()
        {
            var maps = new List<(string Name, SquadBattleSim Sim)>
            {
                ("AuroraRift", BuildAuroraSim())
            };
            foreach (SquadTheaterLayoutKind kind in Enum.GetValues(typeof(SquadTheaterLayoutKind)))
                maps.Add((kind.ToString(), BuildTheaterSim(kind)));

            Assert.AreEqual(7, maps.Count, "Esperados 7 mapas (AuroraRift + 6 layouts de Conquista).");

            var lanes = new[] { SquadLaneId.Top, SquadLaneId.Mid, SquadLaneId.Bot };
            var factions = new[] { SquadFaction.Expedition, SquadFaction.Void };

            foreach (var entry in maps)
            {
                var sim = entry.Sim;
                foreach (var fac in factions)
                {
                    foreach (var lane in lanes)
                    {
                        var wps = SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, lane, fac);
                        Assert.GreaterOrEqual(wps.Length, 4, $"{entry.Name}/{fac}/{lane} sem waypoints suficientes.");
                        int blocked = CountBlockedTilesOnLane(sim, wps);
                        Assert.AreEqual(0, blocked, $"{entry.Name}/{fac}/{lane} possui {blocked} tile(s) de terreno bloqueados.");
                    }
                }

                // Folga de acampamento neutro para arcos minerais naturais >= 10m (e >= 9m para nos de metal espelhados no AuroraRift)
                for (int c = 0; c < sim.Camps.Count; c++)
                {
                    float minMineralArc = MinDistanceToNaturalResources(sim, sim.Camps[c].Center, PlanetResourceType.Minerals);
                    Assert.GreaterOrEqual(minMineralArc, 10f, $"{entry.Name} camp '{sim.Camps[c].NamePt}' muito proximo de arco mineral natural: {minMineralArc:0.00}m");
                    float minAnyNat = MinDistanceToNaturalResources(sim, sim.Camps[c].Center);
                    Assert.GreaterOrEqual(minAnyNat, 9f, $"{entry.Name} camp '{sim.Camps[c].NamePt}' muito proximo de deposito natural: {minAnyNat:0.00}m");
                }

                if (entry.Name == SquadTheaterLayoutKind.CidadelaEclipse.ToString())
                {
                    var midExp = SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, SquadLaneId.Mid, SquadFaction.Expedition);
                    var midVoid = SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, SquadLaneId.Mid, SquadFaction.Void);
                    Assert.AreEqual(0, CountBlockedTilesOnLane(sim, midExp), "CidadelaEclipse Mid Expedition deve estar livre.");
                    Assert.AreEqual(0, CountBlockedTilesOnLane(sim, midVoid), "CidadelaEclipse Mid Void deve estar livre.");
                    float ws = sim.ActiveMap.WorldSize;
                    var gate = new Vec2(ws * 0.5f - 14f, ws * 0.5f - 26f);
                    Assert.IsFalse(sim.Grid.IsTerrainBlocked(sim.Grid.TileX(gate.X), sim.Grid.TileZ(gate.Z)), "Portao decorativo de CidadelaEclipse nao deve bloquear terreno.");
                }

                if (entry.Name == "AuroraRift")
                {
                    foreach (var fac in factions)
                    {
                        Assert.AreEqual(0, CountBlockedTilesOnLane(sim, SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, SquadLaneId.Top, fac)), $"AuroraRift Top {fac} bloqueado.");
                        Assert.AreEqual(0, CountBlockedTilesOnLane(sim, SquadLaneWaveSystem.GetWaypoints(sim.ActiveMap, SquadLaneId.Bot, fac)), $"AuroraRift Bot {fac} bloqueado.");
                    }
                }

                if (entry.Name == SquadTheaterLayoutKind.LabirintoPrismas.ToString())
                {
                    float ws = sim.ActiveMap.WorldSize;
                    var ruinA = new Vec2(ws * 0.32f, ws * 0.72f);
                    var ruinB = SquadMapCatalog.Mirror(sim.ActiveMap, ruinA);
                    Assert.IsTrue(sim.Grid.IsTerrainBlocked(sim.Grid.TileX(ruinA.X), sim.Grid.TileZ(ruinA.Z)), "Ruina principal de LabirintoPrismas deve bloquear terreno.");
                    Assert.IsTrue(sim.Grid.IsTerrainBlocked(sim.Grid.TileX(ruinB.X), sim.Grid.TileZ(ruinB.Z)), "Ruina espelhada de LabirintoPrismas deve bloquear terreno.");
                }
            }
        }

        // 2. Option A: Organic cost & UpkeepEnabled=true in Conquest
        [Test]
        public void OptionA_OrganicCost_AndConquestUpkeep_EnforcedOnLivingUnitsOnly()
        {
            SquadConquestCatalog.EnsureInitialized();
            var conquestSession = SquadBattleSession.CreatePlanetaryConquest(
                "planet_vulcan", "Vulcan", 2, new[] { "party_leader" }, seed: 42);
            Assert.IsTrue(conquestSession.Sim.UpkeepEnabled, "Conquista Planetaria deve iniciar com UpkeepEnabled = true.");

            var sim = CreateOpenSim();
            var main = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var barracks = sim.PlaceBuilding(SquadCatalog.ExpBarracks, SquadFaction.Expedition, new Vec2(32f, 20f), complete: true);
            var supply = sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(20f, 32f), complete: true);
            Assert.IsNotNull(main);
            Assert.IsNotNull(barracks);
            Assert.IsNotNull(supply);
            sim.RecomputeSupply();

            var meleeDef = SquadCatalog.Unit(SquadCatalog.ExpMelee);
            var workerDef = SquadCatalog.Unit(SquadCatalog.ExpWorker);
            var siegeDef = SquadCatalog.Unit(SquadCatalog.ExpSiege);
            Assert.Greater(meleeDef.CostOrganic, 0, "Tropa viva deve custar Organico.");
            Assert.AreEqual(0, workerDef.CostOrganic, "Trabalhador mecanico nao deve custar Organico.");
            Assert.AreEqual(0, siegeDef.CostOrganic, "Unidade mecanica de cerco nao deve custar Organico.");

            var p = sim.Player(SquadFaction.Expedition);
            p.Organic = 0;
            Assert.AreEqual(SquadCommandResult.NotEnoughOrganic, sim.TryTrain(barracks, SquadCatalog.ExpMelee));

            // Unidade mecanica continua treinando com 0 Organico.
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(main, SquadCatalog.ExpWorker));
            Assert.AreEqual(0, p.Organic);

            // Treinar tropa viva desconta Organico e cancelar reembolsa 100%.
            p.Organic = meleeDef.CostOrganic + 15;
            int orgBefore = p.Organic;
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryTrain(barracks, SquadCatalog.ExpMelee));
            Assert.AreEqual(orgBefore - meleeDef.CostOrganic, p.Organic);
            Assert.IsTrue(sim.CancelProduction(barracks, 0, SquadFaction.Expedition));
            Assert.AreEqual(orgBefore, p.Organic, "Cancelamento deve reembolsar 100% do Organico.");
        }

        // 3. Structure upgrades Nv.1 -> Nv.5 bonuses & proportional UnderConstruction HP
        [Test]
        public void StructureUpgrades_ApplyRealBonuses_AndScaleUnderConstructionHpProportionally()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = CreateOpenSim(size: 64);
            var exp = sim.Player(SquadFaction.Expedition);
            var vd = sim.Player(SquadFaction.Void);
            exp.Minerals = 50000; exp.Metals = 50000; exp.Organic = 5000;
            vd.Minerals = 50000; vd.Metals = 50000; vd.Organic = 5000;

            var expMain = sim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 16f), complete: true);
            var expForge = sim.PlaceBuilding(SquadCatalog.ExpForge, SquadFaction.Expedition, new Vec2(28f, 16f), complete: true);
            var expPylon = sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(16f, 28f), complete: true);
            var expSanctum = sim.PlaceBuilding(SquadCatalog.ExpSanctum, SquadFaction.Expedition, new Vec2(28f, 28f), complete: true);
            var expPylonBuilding = sim.PlaceBuilding(SquadCatalog.ExpSupply, SquadFaction.Expedition, new Vec2(40f, 28f), complete: false);
            expPylonBuilding.BuildProgress = 0.5f;
            expPylonBuilding.Hp = expPylonBuilding.MaxHp * 0.4f;
            float ratioBefore = expPylonBuilding.Hp / expPylonBuilding.MaxHp;

            var vdMain = sim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(80f, 80f), complete: true);
            var vdAltar = sim.PlaceBuilding(SquadCatalog.VoidForge, SquadFaction.Void, new Vec2(92f, 80f), complete: true);
            Assert.IsNotNull(expMain);
            Assert.IsNotNull(expForge);
            Assert.IsNotNull(expPylon);
            Assert.IsNotNull(expSanctum);
            Assert.IsNotNull(vdMain);
            Assert.IsNotNull(vdAltar);

            sim.RecomputeSupply();
            int supplyCapLv1 = exp.SupplyCap;

            // Evoluir Cidadela ate Nv.5 para liberar upgrades Nv.5
            for (int lv = 2; lv <= 5; lv++)
            {
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Citadel));
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Void, SquadStructureBranch.Citadel));
            }

            int supplyAfterCitadel = exp.SupplyCap;
            Assert.Greater(supplyAfterCitadel, supplyCapLv1);

            for (int lv = 2; lv <= 5; lv++)
            {
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.SupplyPylon));
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Forge));
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Expedition, SquadStructureBranch.Sanctum));
                Assert.AreEqual(SquadCommandResult.Ok, SquadStructureUpgradeRules.TryUpgrade(sim, SquadFaction.Void, SquadStructureBranch.GeneralAltar));
            }

            // Formulas esperadas Nv.5
            Assert.AreEqual(16, SquadStructureUpgradeRules.SupplyPylonSupplyBonus(5));
            Assert.AreEqual(0.20f, SquadStructureUpgradeRules.GetForgeCostDiscount(5), 1e-4f);
            Assert.AreEqual(1.48f, SquadStructureUpgradeRules.GetForgeSpeedMultiplier(5), 1e-4f);
            Assert.AreEqual(1.60f, SquadStructureUpgradeRules.GetSanctumHealMultiplier(5), 1e-4f);
            Assert.AreEqual(1.48f, SquadStructureUpgradeRules.GetGeneralAltarReviveSpeedMultiplier(5), 1e-4f);
            Assert.AreEqual(0.32f, SquadStructureUpgradeRules.GetGeneralAltarHpBonusPct(5), 1e-4f);

            // SupplyPylon bonus real no SupplyCap (+16 para a torre completa; em construcao nao soma ate concluir)
            Assert.AreEqual(supplyAfterCitadel + 16, exp.SupplyCap, "SupplyPylon Nv.5 deve somar +16 ao SupplyCap.");

            // HP proporcional preservado em edificio UnderConstruction (sem cura gratis!)
            Assert.AreEqual(ratioBefore, expPylonBuilding.Hp / expPylonBuilding.MaxHp, 0.02f, "Upgrade deve escalar HP proporcionalmente em UnderConstruction.");

            // Desconto real da Forja em TryResearch
            var upDef = SquadCatalog.Upgrade("exp_up_laminas");
            Assert.IsNotNull(upDef);
            int minBefore = exp.Minerals;
            Assert.AreEqual(SquadCommandResult.Ok, sim.TryResearch(expForge, "exp_up_laminas"));
            int expectedDiscountedMin = (int)Math.Round(upDef.CostMineralsAt(1) * (1f - SquadStructureUpgradeRules.GetForgeCostDiscount(5)));
            Assert.AreEqual(expectedDiscountedMin, minBefore - exp.Minerals, "Forja Nv.5 deve aplicar 20% de desconto real no custo de pesquisa.");

            // Cura da aura do Santuario Nv.5 supera Nv.1
            var injuredLv1 = CreateOpenSim(size: 48);
            var s1 = injuredLv1.PlaceBuilding(SquadCatalog.ExpSanctum, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var u1 = injuredLv1.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(26f, 20f));
            u1.Hp = 100f;
            var injuredLv5 = CreateOpenSim(size: 48);
            injuredLv5.Player(SquadFaction.Expedition).SetStructureLevel(SquadStructureBranch.Sanctum, 5);
            var s5 = injuredLv5.PlaceBuilding(SquadCatalog.ExpSanctum, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var u5 = injuredLv5.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(26f, 20f));
            u5.Hp = 100f;
            Assert.IsNotNull(s1);
            Assert.IsNotNull(s5);
            Run(injuredLv1, 3.0f);
            Run(injuredLv5, 3.0f);
            Assert.Greater(u5.Hp, u1.Hp, "Aura do Santuario Nv.5 deve curar mais que Nv.1.");

            // Bonus de HP real do Altar Nv.5 em general Void
            var voidHero = CreateTestHero("void_gen_test", SquadFaction.Void, maxHp: 1000f);
            var spawnedGen = sim.SpawnHero(voidHero, new Vec2(88f, 88f));
            Assert.AreEqual(1320f, spawnedGen.MaxHp, 1f, "Altar Nv.5 deve conceder +32% HP ao general Void.");
        }

        // 4. Real building detector (no synthetic Unit mutation!)
        [Test]
        public void RealBuildingDetectors_ExpTowerAndVoidTower_RevealCloakedEnemies()
        {
            SquadConquestCatalog.EnsureInitialized();
            var expDef = SquadCatalog.Building(SquadCatalog.ExpTower);
            var voidDef = SquadCatalog.Building(SquadCatalog.VoidTower);
            Assert.IsTrue(expDef.IsDetector && expDef.DetectionRadius >= 11f, "exp_torre deve ser detector real com raio >= 11m.");
            Assert.IsTrue(voidDef.IsDetector && voidDef.DetectionRadius >= 11f, "void_espinho deve ser detector real com raio >= 11m.");

            var sim = CreateOpenSim(size: 48, fog: true);
            var expTower = sim.PlaceBuilding(SquadCatalog.ExpTower, SquadFaction.Expedition, new Vec2(20f, 20f), complete: true);
            var cloakedVoid = sim.SpawnUnit("arc_inf_stalker", SquadFaction.Void, new Vec2(28f, 20f));
            Assert.IsNull(expTower.Unit, "Torre nao deve depender de mutacao sintetica em Unit.");
            cloakedVoid.CloakDelayTimer = 0f;
            sim.Tick(SquadBattleSim.FixedStep);
            Assert.IsTrue(cloakedVoid.IsCurrentlyCloaked);
            Assert.IsTrue(sim.IsDetectedBy(SquadFaction.Expedition, cloakedVoid), "exp_torre concluida deve detectar inimigo camuflado dentro de DetectionRadius.");

            var simVoid = CreateOpenSim(size: 48, fog: true);
            var voidTower = simVoid.PlaceBuilding(SquadCatalog.VoidTower, SquadFaction.Void, new Vec2(20f, 20f), complete: true);
            var cloakedExp = simVoid.SpawnUnit("anu_inf_stealth", SquadFaction.Expedition, new Vec2(28f, 20f));
            Assert.IsNull(voidTower.Unit);
            cloakedExp.CloakDelayTimer = 0f;
            simVoid.Tick(SquadBattleSim.FixedStep);
            Assert.IsTrue(cloakedExp.IsCurrentlyCloaked);
            Assert.IsTrue(simVoid.IsDetectedBy(SquadFaction.Void, cloakedExp), "void_espinho concluida deve detectar inimigo camuflado dentro de DetectionRadius.");
        }

        // 5. Draw, Surrender, unique GeneralsDefeated, fogged enemy building non-targetable
        [Test]
        public void MatchEndAndFog_DrawEvent_SurrenderZeroReward_UniqueGeneralsDefeated_AndFoggedBuilding()
        {
            // Mutual-kill Draw
            var drawSim = CreateOpenSim(size: 48, fog: false);
            var expMain = drawSim.PlaceBuilding(SquadCatalog.ExpMain, SquadFaction.Expedition, new Vec2(16f, 24f), complete: true);
            var vdMain = drawSim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(32f, 24f), complete: true);
            expMain.IsPrimaryCitadel = true;
            vdMain.IsPrimaryCitadel = true;
            expMain.Hp = 0f;
            vdMain.Hp = 0f;
            Run(drawSim, 1.5f);
            Assert.IsTrue(drawSim.IsOver && drawSim.IsDraw);
            Assert.AreEqual(SquadFaction.Neutral, drawSim.Winner);
            Assert.IsTrue(drawSim.Events.Any(ev => ev.Type == SquadEventType.Draw && ev.Faction == SquadFaction.Neutral));
            var drawReport = drawSim.BuildMatchReport(SquadFaction.Expedition);
            Assert.IsTrue(drawReport.IsDraw);
            Assert.IsFalse(drawReport.Victory);
            Assert.AreEqual(0, drawReport.RewardMinerals);

            // Surrender clears orbital strikes & hazard telegraphs and pays 0 reward
            var surSim = CreateOpenSim(size: 48, fog: false);
            surSim.IsPlanetaryConquestMode = true;
            surSim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 10, costMetals: 10, requireVisible: false);
            Assert.IsTrue(surSim.TryCallOrbitalStrike(SquadFaction.Expedition, new Vec2(24f, 24f)));
            surSim.ActiveHazardKind = SquadBiomeHazardKind.MagmaPulse;
            surSim.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.MagmaPulse,
                Pos = new Vec2(26f, 26f),
                Radius = 6f,
                Damage = 50,
                Total = 2f,
                Remaining = 1.5f
            });
            surSim.ActiveHazardIntervalSeconds = 100f;
            surSim.BiomeHazardTimer = 100f;
            surSim.Tick(SquadBattleSim.FixedStep);
            Assert.IsTrue(surSim.BiomeHazardTelegraphActive);
            Assert.IsTrue(surSim.Surrender(SquadFaction.Expedition));
            Assert.IsTrue(surSim.IsSurrender);
            Assert.AreEqual(0, surSim.PendingOrbitalStrikes.Count);
            Assert.AreEqual(0, surSim.ActiveBiomeHazardTelegraphs.Count);
            Assert.IsFalse(surSim.BiomeHazardTelegraphActive);
            var surReport = surSim.BuildMatchReport(SquadFaction.Expedition);
            Assert.IsTrue(surReport.IsSurrender);
            Assert.AreEqual(0, surReport.RewardMinerals);
            Assert.AreEqual(0, surReport.RewardMetals);

            // GeneralsDefeated counts unique DefIds (respawn does not double count)
            var genSim = CreateOpenSim(size: 48, fog: false);
            var gMain = genSim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(36f, 36f), complete: true);
            Assert.IsNotNull(gMain);
            var genDef = CreateTestHero("unique_gen_alpha", SquadFaction.Void, maxHp: 200f);
            var gen = genSim.SpawnHero(genDef, new Vec2(24f, 24f));
            var killer = genSim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(22f, 24f));
            genSim.DealDamage(killer, gen, 5000);
            Assert.AreEqual(1, genSim.GeneralsDefeated[(int)SquadFaction.Expedition]);
            gen.ReviveTimer = 0.01f;
            Run(genSim, 0.25f);
            Assert.IsTrue(gen.Alive, "Heroi deveria reviver com Altar/Main Void presente.");
            genSim.DealDamage(killer, gen, 5000);
            Assert.AreEqual(1, genSim.GeneralsDefeated[(int)SquadFaction.Expedition], "Respawn do mesmo general nao pode inflar GeneralsDefeated.");

            // Fogged enemy building is NOT visible/targetable
            var fogSim = CreateOpenSim(size: 80, fog: true);
            var expUnit = fogSim.SpawnUnit(SquadCatalog.ExpRanged, SquadFaction.Expedition, new Vec2(10f, 10f));
            var vdBldg = fogSim.PlaceBuilding(SquadCatalog.VoidSupply, SquadFaction.Void, new Vec2(68f, 68f), complete: true);
            fogSim.Tick(SquadBattleSim.FixedStep);
            Assert.IsFalse(fogSim.IsVisibleTo(SquadFaction.Expedition, vdBldg), "Predio inimigo na nevoa nao deve ser visivel.");
            var expPosBefore = expUnit.Pos;
            fogSim.IssueOrder(expUnit, SquadOrder.Attack(vdBldg.Id));
            fogSim.Tick(SquadBattleSim.FixedStep);
            Assert.AreEqual(0, expUnit.TargetId, "Unidade nao deve conseguir travar alvo em predio inimigo oculto na nevoa.");
            Assert.AreEqual(vdBldg.MaxHp, vdBldg.Hp, 1e-3f, "Predio inimigo na nevoa nao deve sofrer dano.");
            Assert.AreEqual(expPosBefore.X, expUnit.Pos.X, 1e-3f, "Unidade nao deve perseguir predio oculto na nevoa.");
            Assert.AreEqual(expPosBefore.Z, expUnit.Pos.Z, 1e-3f, "Unidade nao deve perseguir predio oculto na nevoa.");
        }

        // 6. Biome hazards: MagmaPulse skips Air/Cosmic, CryoStorm hits+slows Ground/Air & skips Cosmic, concurrent hazards
        [Test]
        public void BiomeHazards_MagmaSkipsAirCosmic_CryoStormSlowsGroundAndAir_AndSupportsMultipleConcurrent()
        {
            SquadConquestCatalog.EnsureInitialized();
            var cryoSpec = FindMappedTheater("cosmos_planet_18");
            Assert.IsNotNull(cryoSpec);
            Assert.AreEqual(SquadBiomeHazardKind.CryoStorm, cryoSpec.HazardKind);

            // MagmaPulse skips Air & Cosmic
            var magma = CreateOpenSim(size: 48, fog: false);
            magma.ActiveHazardKind = SquadBiomeHazardKind.MagmaPulse;
            magma.ActiveHazardIntervalSeconds = 100f;
            magma.BiomeHazardTimer = 100f;
            var g1 = magma.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(24f, 24f));
            var a1 = magma.SpawnUnit("anu_air_kamikaze_dart", SquadFaction.Expedition, new Vec2(24f, 25f));
            var c1 = magma.SpawnUnit("anu_cosmic_seraph_fighter", SquadFaction.Expedition, new Vec2(25f, 24f));
            float g1Hp = g1.Hp, a1Hp = a1.Hp, c1Hp = c1.Hp;
            magma.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.MagmaPulse,
                Pos = new Vec2(24f, 24f),
                Radius = 8f,
                Damage = 80,
                Total = 1f,
                Remaining = 0.05f
            });
            Run(magma, 0.25f);
            Assert.Less(g1.Hp, g1Hp, "MagmaPulse deve atingir unidades Ground.");
            Assert.AreEqual(a1Hp, a1.Hp, 1e-3f, "MagmaPulse deve ignorar Air.");
            Assert.AreEqual(c1Hp, c1.Hp, 1e-3f, "MagmaPulse deve ignorar Cosmic.");

            // CryoStorm hits + slows Ground/Air, skips Cosmic, supports 2 concurrent telegraphs
            var cryo = CreateOpenSim(size: 64, fog: false);
            cryo.ActiveHazardKind = SquadBiomeHazardKind.CryoStorm;
            cryo.ActiveHazardIntervalSeconds = 100f;
            cryo.BiomeHazardTimer = 100f;
            var g2 = cryo.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(20f, 20f));
            var a2 = cryo.SpawnUnit("anu_air_kamikaze_dart", SquadFaction.Expedition, new Vec2(20f, 21f));
            var c2 = cryo.SpawnUnit("anu_cosmic_seraph_fighter", SquadFaction.Expedition, new Vec2(21f, 20f));
            var g3 = cryo.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(46f, 46f));
            float g2Hp = g2.Hp, a2Hp = a2.Hp, c2Hp = c2.Hp, g3Hp = g3.Hp;
            cryo.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.CryoStorm, Pos = new Vec2(20f, 20f), Radius = 8f, Damage = 70, Total = 1f, Remaining = 0.05f
            });
            cryo.ActiveBiomeHazardTelegraphs.Add(new SquadBiomeHazardTelegraph
            {
                Kind = SquadBiomeHazardKind.CryoStorm, Pos = new Vec2(46f, 46f), Radius = 8f, Damage = 70, Total = 1f, Remaining = 0.15f
            });
            Assert.AreEqual(2, cryo.ActiveBiomeHazardTelegraphs.Count);
            Run(cryo, 0.35f);
            Assert.Less(g2.Hp, g2Hp, "CryoStorm deve causar dano em Ground.");
            Assert.Greater(g2.SlowTimer, 0f, "CryoStorm deve aplicar Slow em Ground.");
            Assert.Less(a2.Hp, a2Hp, "CryoStorm deve causar dano em Air.");
            Assert.Greater(a2.SlowTimer, 0f, "CryoStorm deve aplicar Slow em Air.");
            Assert.AreEqual(c2Hp, c2.Hp, 1e-3f, "CryoStorm deve ignorar Cosmic.");
            Assert.AreEqual(0f, c2.SlowTimer, 1e-3f, "CryoStorm nao deve aplicar Slow em Cosmic.");
            Assert.Less(g3.Hp, g3Hp, "Segundo perigo ambiental simultaneo tambem deve impactar.");
        }

        // 7. OrbitalStrike: idempotent post-Tick(0.05f), respects IsMagicImmune, fog-gated, AI calls it
        [Test]
        public void OrbitalStrike_IdempotentInit_RespectsMagicImmune_FogGated_AndAiInvokesIt()
        {
            SquadConquestCatalog.EnsureInitialized();
            var sim = CreateOpenSim(size: 64, fog: true);
            sim.IsPlanetaryConquestMode = true;
            sim.Tick(SquadBattleSim.FixedStep);
            sim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 100, costMetals: 50, requireVisible: true);
            Assert.AreEqual(0f, sim.OrbitalStrikeCooldowns[(int)SquadFaction.Expedition], 1e-4f, "ConfigureConquestOrbitalRules deve ser idempotente apos Tick(0.05f).");

            // Bloqueado na nevoa
            Assert.IsFalse(sim.TryCallOrbitalStrike(SquadFaction.Expedition, new Vec2(56f, 56f), out _), "OrbitalStrike com requireVisible deve bloquear alvo na nevoa.");

            // Respeita IsMagicImmune em unidade inimiga visivel
            var expSpotter = sim.SpawnUnit(SquadCatalog.ExpRanged, SquadFaction.Expedition, new Vec2(20f, 20f));
            var normalVoid = sim.SpawnUnit(SquadCatalog.VoidMelee, SquadFaction.Void, new Vec2(24f, 20f));
            var immuneVoid = sim.SpawnUnit("creep_cosmo_hierof", SquadFaction.Void, new Vec2(24f, 21f));
            Assert.IsTrue(immuneVoid.IsMagicImmune, "creep_cosmo_hierof deve ser imune a magia.");
            float normHp = normalVoid.Hp, immHp = immuneVoid.Hp;
            Run(sim, 0.35f);
            Assert.IsNotNull(expSpotter);
            Assert.IsTrue(sim.TryCallOrbitalStrike(SquadFaction.Expedition, new Vec2(24f, 20f)));
            Run(sim, 3.0f);
            Assert.Less(normalVoid.Hp, normHp, "OrbitalStrike deve ferir alvo nao-imune.");
            Assert.AreEqual(immHp, immuneVoid.Hp, 1e-3f, "OrbitalStrike deve respeitar IsMagicImmune.");

            // IA aciona OrbitalStrike quando possui recursos, cooldown zerado e cluster inimigo visivel
            var aiSim = CreateOpenSim(size: 80, fog: true);
            aiSim.IsPlanetaryConquestMode = true;
            aiSim.ConfigureConquestOrbitalRules(initialCooldown: 0f, costMinerals: 150, costMetals: 75, requireVisible: true);
            var vdMain = aiSim.PlaceBuilding(SquadCatalog.VoidMain, SquadFaction.Void, new Vec2(50f, 50f), complete: true);
            var vdEye = aiSim.SpawnUnit(SquadCatalog.VoidRanged, SquadFaction.Void, new Vec2(30f, 30f));
            Assert.IsNotNull(vdMain);
            Assert.IsNotNull(vdEye);
            for (int i = 0; i < 6; i++)
                aiSim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(33f + (i % 3) * 1.2f, 30f + (i / 3) * 1.2f));
            aiSim.Player(SquadFaction.Void).Minerals = 2500;
            aiSim.Player(SquadFaction.Void).Metals = 1500;
            aiSim.Player(SquadFaction.Void).Organic = 1000;
            var ai = new SquadAiDirector(aiSim, SquadFaction.Void, SquadAiDifficulty.Hard);
            var aiState = ai.ExportAiState();
            aiState.NextOrbitalAllowedTime = 0f;
            ai.ImportAiState(aiState);
            bool aiCalledOrbital = false;
            for (int t = 0; t < 20; t++)
            {
                aiSim.Tick(SquadBattleSim.FixedStep);
                ai.Tick(1.0f);
                if (aiSim.PendingOrbitalStrikes.Any(s => s.Faction == SquadFaction.Void)
                    || aiSim.OrbitalStrikeCooldowns[(int)SquadFaction.Void] > 0.5f)
                {
                    aiCalledOrbital = true;
                    break;
                }
            }
            Assert.IsTrue(aiCalledOrbital, "IA Hard deve acionar TryCallOrbitalStrike em cluster inimigo visivel.");
        }

        // 8. SquadBattleSnapshot Capture -> Restore deterministic round-trip
        [Test]
        public void Snapshot_CaptureRestore_PreservesStateAndTicksDeterministically()
        {
            SquadConquestCatalog.EnsureInitialized();
            var s1 = SquadBattleSession.CreatePlanetaryConquest("planet_vulcan", "Vulcan", 2, new[] { "party_leader" }, seed: 777);
            s1.Sim.Player(SquadFaction.Expedition).Minerals = 1234;
            s1.Sim.Player(SquadFaction.Expedition).Metals = 567;
            s1.Sim.Player(SquadFaction.Expedition).Organic = 432;
            s1.Sim.Player(SquadFaction.Expedition).SetStructureLevel(SquadStructureBranch.Forge, 3);
            s1.Sim.Player(SquadFaction.Expedition).UpgradeLevels["exp_up_laminas"] = 2;
            var hero = s1.Sim.Get(s1.HeroIds[0]);
            Assert.IsNotNull(hero);
            hero.Hp = hero.MaxHp * 0.65f;
            s1.Advance(0.5f);

            var snap = SquadBattleSnapshot.Capture(s1);
            Assert.IsNotNull(snap);
            Assert.AreEqual(SquadBattleSnapshot.CurrentVersion, snap.Version);

            // Clona sessao e restaura snapshot
            var s2 = SquadBattleSession.CreatePlanetaryConquest("planet_vulcan", "Vulcan", 2, new[] { "party_leader" }, seed: 999);
            Assert.IsTrue(SquadBattleSnapshot.Restore(s2, snap));

            Assert.AreEqual(s1.Sim.Time, s2.Sim.Time, 1e-4f);
            Assert.AreEqual(s1.Sim.Entities.Count, s2.Sim.Entities.Count);
            Assert.AreEqual(s1.Sim.Player(SquadFaction.Expedition).Minerals, s2.Sim.Player(SquadFaction.Expedition).Minerals);
            Assert.AreEqual(s1.Sim.Player(SquadFaction.Expedition).Metals, s2.Sim.Player(SquadFaction.Expedition).Metals);
            Assert.AreEqual(s1.Sim.Player(SquadFaction.Expedition).Organic, s2.Sim.Player(SquadFaction.Expedition).Organic);
            Assert.AreEqual(3, s2.Sim.Player(SquadFaction.Expedition).GetStructureLevel(SquadStructureBranch.Forge));
            Assert.AreEqual(2, s2.Sim.Player(SquadFaction.Expedition).UpgradeLevel("exp_up_laminas"));
            Assert.AreEqual(s1.Sim.Get(s1.HeroIds[0]).Hp, s2.Sim.Get(s2.HeroIds[0]).Hp, 1e-3f);
            CollectionAssert.AreEqual(s1.Sim.Fog.Raw(SquadFaction.Expedition), s2.Sim.Fog.Raw(SquadFaction.Expedition));
            Assert.AreEqual(s1.Ai.ExportAiState().Timer, s2.Ai.ExportAiState().Timer, 1e-4f);
            Assert.AreEqual(snap.RngSeed, SquadBattleSnapshot.Capture(s2).RngSeed);

            // Continua simulando de forma deterministica
            for (int i = 0; i < 60; i++)
            {
                s1.Advance(SquadBattleSim.FixedStep);
                s2.Advance(SquadBattleSim.FixedStep);
            }
            Assert.AreEqual(s1.Sim.Time, s2.Sim.Time, 1e-4f);
            Assert.AreEqual(s1.Sim.Entities.Count, s2.Sim.Entities.Count);
            Assert.AreEqual(s1.Sim.Get(s1.HeroIds[0]).Hp, s2.Sim.Get(s2.HeroIds[0]).Hp, 1e-3f);
            Assert.AreEqual(s1.Sim.Player(SquadFaction.Expedition).Minerals, s2.Sim.Player(SquadFaction.Expedition).Minerals);
        }

        // 9. SquadSelection & SquadGrid contracts
        [Test]
        public void SelectionAndGrid_Cap24_AddToGroup_HeroTab_SealedWalkable_Clearance_AndOverlapOccupy()
        {
            var sim = CreateOpenSim(size: 40, fog: false);
            var sel = new SquadSelection(SquadFaction.Expedition);
            var units = new List<int>();
            for (int i = 0; i < 28; i++)
                units.Add(sim.SpawnUnit(SquadCatalog.ExpMelee, SquadFaction.Expedition, new Vec2(10f + (i % 7) * 2f, 10f + (i / 7) * 2f)).Id);

            sel.ApplyBox(sim, units, additive: false);
            Assert.AreEqual(SquadSelection.MaxSelection, sel.Selected.Count);
            var beforeCap = sel.Selected.ToList();
            sel.Toggle(sim, units[27]);
            CollectionAssert.AreEqual(beforeCap, sel.Selected, "Shift-click no teto 24 nao deve substituir nem limpar a selecao.");

            sel.AssignGroup(1, sim);
            sel.Clear();
            sel.ApplyBox(sim, units.Skip(24).ToList(), additive: false);
            sel.AddToGroup(1, sim);
            Assert.AreEqual(SquadSelection.MaxSelection, sel.Group(1).Count, "AddToGroup deve respeitar o teto 24.");

            // Tab entre herois distintos
            var hA = sim.SpawnHero(CreateTestHero("hero_alpha", SquadFaction.Expedition), new Vec2(30f, 10f));
            var hB = sim.SpawnHero(CreateTestHero("hero_beta", SquadFaction.Expedition), new Vec2(32f, 10f));
            Assert.AreNotEqual(SquadSelection.SubgroupKeyOf(hA), SquadSelection.SubgroupKeyOf(hB), "Herois distintos devem ter SubgroupKey distintos para Tab.");
            sel.ApplyBox(sim, new[] { hA.Id, hB.Id }, additive: false);
            Assert.AreEqual(2, sel.SubgroupKeys(sim).Count);

            // TryNearestWalkable em mapa completamente vedado
            var sealedGrid = new SquadGrid(12, 12);
            sealedGrid.BlockRect(0, 0, 11, 11);
            Assert.IsFalse(sealedGrid.TryNearestWalkable(new Vec2(12f, 12f), out _, 18), "Mapa vedado deve retornar false em TryNearestWalkable.");

            // Folga de 8 vizinhos (bloqueio puramente diagonal bloqueia requireClearance)
            var diagGrid = new SquadGrid(12, 12);
            diagGrid.SetTerrainBlocked(6, 6, true);
            Assert.IsFalse(diagGrid.HasLineOfWalk(diagGrid.TileCenter(2, 5), diagGrid.TileCenter(8, 5), requireClearance: true),
                "Obstaculo diagonal adjacente deve falhar HasLineOfWalk com folga de 8 vizinhos.");

            // Occupy / Release seguro com sobreposicao
            var ovGrid = new SquadGrid(12, 12);
            Vec2 center = ovGrid.CenterForAnchor(4, 4, 2);
            ovGrid.Occupy(center, 2, 101);
            ovGrid.Occupy(center, 2, 102);
            Assert.AreEqual(2, ovGrid.OccupantCountAt(4, 4));
            ovGrid.Release(101);
            Assert.AreEqual(102, ovGrid.OccupantAt(4, 4), "Release do primeiro ocupante deve promover o segundo sem abrir buraco.");
            Assert.AreEqual(1, ovGrid.OccupantCountAt(4, 4));
            ovGrid.Release(102);
            Assert.AreEqual(0, ovGrid.OccupantAt(4, 4));
            Assert.AreEqual(0, ovGrid.OccupantCountAt(4, 4));
        }

        // 10. Catalog invariants
        [Test]
        public void Catalogs_UniqueHotkeys_ZeroDupSkillIds_SecondaryGeneralsAligned_LancadorSight_AndProbeHangarOnly()
        {
            SquadConquestCatalog.EnsureInitialized();

            // 12/12 construcoes produtoras com hotkeys unicos de 1 caractere
            int producerCount = 0;
            foreach (var b in SquadCatalog.AllBuildings)
            {
                if (b.Trains == null || b.Trains.Length == 0) continue;
                producerCount++;
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (string unitId in b.Trains)
                {
                    var u = SquadCatalog.Unit(unitId);
                    Assert.IsNotNull(u, $"Unidade '{unitId}' ausente para edificio '{b.Id}'.");
                    Assert.AreEqual(1, (u.Hotkey ?? "").Length, $"Hotkey invalido '{u.Hotkey}' em '{unitId}' ({b.Id}).");
                    Assert.IsTrue(seen.Add(u.Hotkey), $"Hotkey duplicado '{u.Hotkey}' no edificio '{b.Id}' (unidade '{unitId}').");
                }
            }
            Assert.AreEqual(12, producerCount, "Esperados 12 edificios de producao.");

            // Zero SkillId duplicados entre unidades e generais
            var skillOwners = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var u in SquadCatalog.AllUnits)
            {
                if (u.UnitAbilities == null) continue;
                foreach (var ab in u.UnitAbilities)
                {
                    if (string.IsNullOrEmpty(ab?.SkillId)) continue;
                    Assert.IsFalse(skillOwners.ContainsKey(ab.SkillId),
                        $"SkillId duplicado '{ab.SkillId}' entre '{(skillOwners.TryGetValue(ab.SkillId, out var prev) ? prev : "")}' e '{u.Id}'.");
                    skillOwners[ab.SkillId] = u.Id;
                }
            }
            foreach (var g in SquadConquestCatalog.ArchonGenerals)
            {
                if (g.HeroDef?.Abilities == null) continue;
                foreach (var ab in g.HeroDef.Abilities)
                {
                    if (string.IsNullOrEmpty(ab?.SkillId)) continue;
                    Assert.IsFalse(skillOwners.ContainsKey(ab.SkillId),
                        $"SkillId duplicado '{ab.SkillId}' entre '{(skillOwners.TryGetValue(ab.SkillId, out var prev) ? prev : "")}' e general '{g.GeneralId}'.");
                    skillOwners[ab.SkillId] = g.GeneralId;
                }
            }

            // 26/26 teatros (10 campanha + 15 cosmos + 1 secreto) alinhados entre Catalog e TheaterCatalog
            var allTheaters = new List<SquadPlanetTheaterSpec>();
            allTheaters.AddRange(SquadPlanetTheaterCatalog.GetAllMappedCampaignTheaters());
            allTheaters.AddRange(SquadPlanetTheaterCatalog.GetAllCosmosExtraTheaters());
            allTheaters.Add(SquadPlanetTheaterCatalog.GetForPlanetId("planet_secret_aether"));
            Assert.AreEqual(26, allTheaters.Count, "Esperados 26 teatros (10 campanha + 15 cosmos + 1 secreto).");

            foreach (var spec in allTheaters)
            {
                int tier = Math.Max(1, spec.DangerLevel + (spec.Rarity == PlanetRarity.Legendary ? 1 : 0));
                if (spec.DefendingGeneralIds.Length < 2) continue;
                var fromConq = SquadConquestCatalog.GetDefendingGeneralsForPlanet(spec.PlanetId, Math.Max(3, tier));
                Assert.GreaterOrEqual(fromConq.Count, 2, $"Planeta '{spec.PlanetId}' deveria retornar 2 generais.");
                Assert.AreEqual(spec.DefendingGeneralIds[0], fromConq[0].GeneralId, $"General primario desalinhado em '{spec.PlanetId}'.");
                Assert.AreEqual(spec.DefendingGeneralIds[1], fromConq[1].GeneralId, $"General secundario desalinhado em '{spec.PlanetId}'.");
            }

            // anu_cls_lancador_orbital: SightRange >= AttackRange
            var lancador = SquadCatalog.Unit("anu_cls_lancador_orbital");
            Assert.IsNotNull(lancador);
            Assert.GreaterOrEqual(lancador.SightRange, lancador.AttackRange, "anu_cls_lancador_orbital SightRange deve ser >= AttackRange.");

            // anu_det_probe somente em ShipHangar (nao em ExpSanctum)
            var probe = SquadCatalog.Unit("anu_det_probe");
            Assert.IsNotNull(probe);
            Assert.AreEqual(SquadTroopBranch.AirShip, probe.Branch);
            var trainers = SquadCatalog.AllBuildings
                .Where(b => b.Trains != null && Array.IndexOf(b.Trains, "anu_det_probe") >= 0)
                .Select(b => b.Id)
                .ToList();
            CollectionAssert.AreEquivalent(new[] { SquadConquestCatalog.ExpShipHangar }, trainers,
                "anu_det_probe deve ser treinado exclusivamente no ShipHangar.");
        }
    }
}
