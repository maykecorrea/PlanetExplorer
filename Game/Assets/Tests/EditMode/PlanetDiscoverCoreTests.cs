using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.PvP;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using Random = System.Random;

namespace PlanetDiscover.Tests
{
    public class PlanetDiscoverCoreTests
    {
        [Test]
        public void CoordsAndFacingArc_NegativeTilesAndBackAttack_ComputeAccurately()
        {
            WorldMath.TileToChunk(-1, -17, out int cx, out int cz, out int lx, out int lz);
            Assert.AreEqual(-1, cx);
            Assert.AreEqual(-2, cz);
            Assert.AreEqual(15, lx);
            Assert.AreEqual(15, lz);

            var target = new TileCoord(4, 4);
            // Alvo olhando para Norte (+Z). Atacante ao Sul (4, 3) está nas costas.
            Assert.AreEqual(RelativeArc.Back, WorldMath.ComputeAttackArc(new TileCoord(4, 3), target, Facing4.North));
            // Atacante ao Leste (5, 4) está no flanco.
            Assert.AreEqual(RelativeArc.Flank, WorldMath.ComputeAttackArc(new TileCoord(5, 4), target, Facing4.North));
            // Atacante ao Norte (4, 5) está na frente.
            Assert.AreEqual(RelativeArc.Front, WorldMath.ComputeAttackArc(new TileCoord(4, 5), target, Facing4.North));
        }

        [Test]
        public void Farming_PlantWaterGrowAndHarvest_ProducesCropWithQuality()
        {
            var grid = new WorldGrid3D(101, PlanetBiome.Temperate);
            var inv = new InventorySystem();
            inv.AddItem("seed_turnip", 2);
            var rng = new Random(42);

            Assert.IsTrue(FarmingEngine.TillSoil(grid, 0, 0, out _));
            Assert.IsTrue(FarmingEngine.PlantSeed(grid, 0, 0, "seed_turnip", inv, out _));
            Assert.IsTrue(FarmingEngine.WaterPlot(grid, 0, 0, out _));

            // Turnip leva 2 dias; em bioma Temperate (nativo) cresce ainda mais rápido
            FarmingEngine.AdvanceDay(grid, PlanetBiome.Temperate, Season.Spring, 0, 1f);
            Assert.IsTrue(FarmingEngine.WaterPlot(grid, 0, 0, out _));
            FarmingEngine.AdvanceDay(grid, PlanetBiome.Temperate, Season.Spring, 0, 1f);

            Assert.IsTrue(grid.GetTile(0, 0).Crop.IsMature);
            Assert.IsTrue(FarmingEngine.Harvest(grid, 0, 0, inv, 0, rng, out string itemId, out int amount, out _, out _));
            Assert.AreEqual("crop_turnip", itemId);
            Assert.GreaterOrEqual(amount, 1);
            Assert.GreaterOrEqual(inv.GetCount("crop_turnip"), 1);
        }

        [Test]
        public void Farming_GreenhouseLevel2_AutoIrrigatesCrops()
        {
            var grid = new WorldGrid3D(202, PlanetBiome.Volcanic);
            var inv = new InventorySystem();
            inv.AddItem("seed_turnip", 1);

            Assert.IsTrue(FarmingEngine.TillSoil(grid, 1, 1, out _));
            Assert.IsTrue(FarmingEngine.PlantSeed(grid, 1, 1, "seed_turnip", inv, out _));

            // Não rega manualmente, mas Estufa Nv.2 irriga automaticamente ao virar o dia
            FarmingEngine.AdvanceDay(grid, PlanetBiome.Volcanic, Season.Winter, greenhouseLevel: 2, eventGrowthMult: 1f);
            Assert.Greater(grid.GetTile(1, 1).Crop.GrowthProgress, 0.4f);
            Assert.IsTrue(grid.GetTile(1, 1).Crop.IsWatered);
        }

        [Test]
        public void Livestock_FeedProducesDailyAndNeglectCanCauseIllness()
        {
            var inv = new InventorySystem();
            inv.AddItem("item_animal_feed", 2);
            var livestock = new LivestockSystem();
            var rng = new Random(7);

            Assert.IsTrue(livestock.BuyAnimal(AnimalSpecies.CrystalHen, "Pipoca", inv, barnLevel: 1, out _));
            var hen = livestock.Animals[0];

            // Dia 1: já nasce alimentado -> gera Ovo de Cristal
            int produced = livestock.AdvanceDay(1, inv, rng);
            Assert.AreEqual(1, produced);
            Assert.IsTrue(hen.HasProductReady);
            Assert.IsTrue(livestock.CollectProduct(hen.InstanceId, inv, out _));
            Assert.AreEqual(1, inv.GetCount("prod_egg"));

            // Dia 2..4 sem comida: reduz afeição e fome
            for (int d = 0; d < 3; d++)
                livestock.AdvanceDay(1, inv, rng);

            Assert.AreEqual(0, hen.Hunger);
            Assert.Less(hen.Affection, 45);
        }

        [Test]
        public void TacticalCombat_RealTimeCT_HeightAndBackAttackIncreaseDamage()
        {
            var grid = new WorldGrid3D(555, PlanetBiome.Temperate);
            // Prepara chão plano e um degrau elevado para testar bônus de altura
            grid.GetTile(0, 0).Height = 3;
            grid.GetTile(0, 1).Height = 1;
            grid.GetTile(2, 1).Height = 1;

            var combat = new TacticalCombatEngine(grid, new Random(1));
            var highBackAttacker = new CombatUnitState
            {
                UnitId = "p1",
                Name = "Kael",
                IsPlayerTeam = true,
                BaseAtk = 25,
                BaseSpeed = 12,
                Position = new TileCoord(0, 0) // 2 degraus acima e atrás do inimigo
            };
            var frontLowAttacker = new CombatUnitState
            {
                UnitId = "p2",
                Name = "Recruit",
                IsPlayerTeam = true,
                BaseAtk = 25,
                BaseSpeed = 10,
                Position = new TileCoord(2, 1) // mesma altura e na frente
            };
            var targetA = new CombatUnitState
            {
                UnitId = "m1",
                Name = "Slime A",
                IsPlayerTeam = false,
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseDef = 10,
                Position = new TileCoord(0, 1),
                Facing = Facing4.South // costas voltadas para (0,0) que é -Z? North=+Z, então (0,0) está em -Z do (0,1): se olhar +Z (North), (0,0) fica atrás!
            };
            targetA.Facing = Facing4.North;

            var targetB = new CombatUnitState
            {
                UnitId = "m2",
                Name = "Slime B",
                IsPlayerTeam = false,
                BaseMaxHp = 500,
                CurrentHp = 500,
                BaseDef = 10,
                Position = new TileCoord(1, 1),
                Facing = Facing4.East // olhando direto para (2,1) -> ataque frontal
            };

            combat.StartEncounter(new[] { highBackAttacker, frontLowAttacker, targetA, targetB });

            // Testa pausa tática congelando CT
            combat.IsTacticalPaused = true;
            float ctBefore = highBackAttacker.ChargeTime;
            combat.Tick(1.0f);
            Assert.AreEqual(ctBefore, highBackAttacker.ChargeTime);

            // Despausa e avança até encher CT
            combat.IsTacticalPaused = false;
            combat.Tick(2.5f);
            Assert.AreEqual(100f, highBackAttacker.ChargeTime);
            Assert.AreEqual(100f, frontLowAttacker.ChargeTime);

            var repBackHigh = combat.ExecuteSkill(highBackAttacker, "skill_basic_strike", targetA.Position, out _);
            var repFrontLow = combat.ExecuteSkill(frontLowAttacker, "skill_basic_strike", targetB.Position, out _);

            Assert.IsTrue(repBackHigh[0].Hit);
            Assert.IsTrue(repFrontLow[0].Hit);
            Assert.AreEqual(RelativeArc.Back, repBackHigh[0].Arc);
            Assert.Greater(repBackHigh[0].FinalAmount, repFrontLow[0].FinalAmount);
            Assert.Greater(highBackAttacker.GetOrCreateJobProgress(highBackAttacker.ActiveJob).TotalJpEarned, 0);
        }

        [Test]
        public void ExperienceAndJobs_LevelUpAndUnlockSkills_WorksAcrossJobSwitch()
        {
            var unit = new CombatUnitState
            {
                UnitId = "hero",
                Name = "Kael",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                Level = 1,
                AutoLevelUpEnabled = false,
                UnlockedSkillIds = new List<string> { "skill_basic_strike" }
            };
            ExperienceSystem.GrantJobPoints(unit, JobType.Colonist, 60);

            // As 3 classes básicas iniciais (Espada = Vanguard, Arco = StarRanger, Magia = BioMage) estão liberadas desde o início;
            // já especialidades como Engineer exigem Colonist Nv.2 + BioMage Nv.2
            Assert.IsFalse(ExperienceSystem.SwitchJob(unit, JobType.Engineer, out _));

            Assert.IsTrue(ExperienceSystem.UnlockSkill(unit, "skill_first_aid", out _));
            Assert.IsTrue(unit.UnlockedSkillIds.Contains("skill_first_aid"));

            // Ganha XP suficiente para 2 níveis (Lv.1 -> Lv.3) e 50 JP (matando bicho) -> sobe de nível e pode alternar entre as 3 classes básicas
            int twoLevelXp = ExperienceSystem.XpForNextLevel(1) + ExperienceSystem.XpForNextLevel(2);
            var (gained, _, _) = ExperienceSystem.AwardExperience(unit, twoLevelXp, 50);
            Assert.GreaterOrEqual(gained, 2);
            Assert.GreaterOrEqual(unit.Level, 3);
            Assert.AreEqual(2, unit.GetOrCreateJobProgress(JobType.Colonist).JobLevel);

            Assert.IsTrue(ExperienceSystem.SwitchJob(unit, JobType.Vanguard, out _));
            Assert.AreEqual(JobType.Vanguard, unit.ActiveJob);
            Assert.AreEqual(JobType.Colonist, unit.SecondaryJob);
            Assert.IsTrue(unit.UnlockedSkillIds.Contains("skill_first_aid"));
        }

        [Test]
        public void ClassTree_Tier4Unlock_SpilloverAndMasteryPassives_Work()
        {
            var hero = new CombatUnitState
            {
                UnitId = "hero",
                Name = "Kael",
                IsPlayerTeam = true,
                ActiveJob = JobType.Colonist,
                BaseSpeed = 10,
                UnlockedSkillIds = new List<string> { "skill_basic_strike" }
            };
            var ally = new CombatUnitState
            {
                UnitId = "ally",
                Name = "Aria",
                IsPlayerTeam = true,
                ActiveJob = JobType.BioMage,
                BaseSpeed = 10,
                UnlockedSkillIds = new List<string> { "skill_basic_strike" }
            };
            var squad = new[] { hero, ally };

            // Spillover: hero ganha 100 JP em Colonist -> ally ganha 25 JP em Colonist
            ExperienceSystem.AwardExperience(hero, 50, 100, squad);
            Assert.AreEqual(25, ally.GetOrCreateJobProgress(JobType.Colonist).TotalJpEarned);

            // Masterizar Colonist (aprender skill_first_aid [40] + passive_jp_boost [60])
            Assert.IsTrue(ExperienceSystem.UnlockSkill(hero, "skill_first_aid", out _));
            Assert.IsTrue(ExperienceSystem.UnlockSkill(hero, "passive_jp_boost", out _));
            Assert.IsTrue(hero.GetOrCreateJobProgress(JobType.Colonist).IsMastered);
            Assert.AreEqual("passive_jp_boost", hero.EquippedPassiveId);

            // Passiva Mente Acadêmica aumenta JP ganho em +40% (100 -> 140)
            var (_, _, jpEarned) = ExperienceSystem.AwardExperience(hero, 10, 100);
            Assert.AreEqual(140, jpEarned);

            // Evolui Vanguarda Nv.3 (200 JP) + Bio-Mago Nv.2 (80 JP) -> desbloqueia Tier 4 Paladino Estelar
            Assert.IsFalse(ExperienceSystem.SwitchJob(hero, JobType.StarPaladin, out _));
            ExperienceSystem.GrantJobPoints(hero, JobType.Vanguard, 200);
            ExperienceSystem.GrantJobPoints(hero, JobType.BioMage, 80);
            Assert.IsTrue(ExperienceSystem.SwitchJob(hero, JobType.StarPaladin, out _));

            // Testa passivas em combate: Égide Solar + Fluxo Temporal (+25% CT)
            ExperienceSystem.GrantJobPoints(hero, JobType.StarPaladin, 160);
            Assert.IsTrue(ExperienceSystem.UnlockSkill(hero, "passive_auto_shield", out _));
            Assert.IsTrue(ExperienceSystem.EquipPassive(hero, "passive_auto_shield", out _));

            ExperienceSystem.GrantJobPoints(ally, JobType.BioMage, 360);
            ExperienceSystem.GrantJobPoints(ally, JobType.Colonist, 80);
            ExperienceSystem.GrantJobPoints(ally, JobType.Vanguard, 80);
            ExperienceSystem.GrantJobPoints(ally, JobType.StarRanger, 80);
            Assert.IsTrue(ExperienceSystem.SwitchJob(ally, JobType.VoidChronomancer, out _));
            ExperienceSystem.GrantJobPoints(ally, JobType.VoidChronomancer, 160);
            Assert.IsTrue(ExperienceSystem.UnlockSkill(ally, "passive_ct_quick", out _));
            Assert.IsTrue(ExperienceSystem.EquipPassive(ally, "passive_ct_quick", out _));

            var grid = new WorldGrid3D(111, PlanetBiome.Temperate);
            var combat = new TacticalCombatEngine(grid, new Random(5));
            combat.StartEncounter(new[] { hero, ally });
            Assert.IsTrue(hero.HasStatus(StatusEffectType.Shield));

            hero.ChargeTime = 0f;
            ally.ChargeTime = 0f;
            combat.Tick(0.5f);
            // Ally com Fluxo Temporal (+25% CT) carrega mais rápido que Hero com mesma BaseSpeed
            Assert.Greater(ally.ChargeTime, hero.ChargeTime);
        }

        [Test]
        public void MonsterAI_ChoosesTargetAndEvaluatesPosition()
        {
            var grid = new WorldGrid3D(333, PlanetBiome.Temperate);
            var combat = new TacticalCombatEngine(grid, new Random(3));
            var monster = MonsterCatalog.SpawnMonster("m1", "crystal_crab", 2, new TileCoord(0, 3));
            var player = new CombatUnitState
            {
                UnitId = "p1",
                Name = "Kael",
                IsPlayerTeam = true,
                Position = new TileCoord(0, 1),
                Facing = Facing4.South
            };

            combat.StartEncounter(new[] { player, monster });
            var decision = MonsterTacticalAI.DecideAction(monster, combat);

            Assert.AreEqual(player.Position, decision.TargetCoord);
            Assert.IsFalse(string.IsNullOrEmpty(decision.SkillId));
            // Caranguejo deve se mover adjacente ao jogador para atacar
            Assert.LessOrEqual(decision.Destination.ManhattanDistance(player.Position), 1);
        }

        [Test]
        public void CosmosTradeAndUpgrades_EnforcesWarpRequirementsAndArbitrageProfit()
        {
            var galaxy = new StarGalaxySystem(7742);
            var inv = new InventorySystem();
            var upgrades = new BaseUpgradeManager();
            var trade = new TradeDiplomacyEngine();

            // Pyros IV exige WarpTier 2 e ShieldTier 1 — deve bloquear inicialmente
            Assert.IsFalse(galaxy.CanTravelTo("planet_vulcan", upgrades.WarpDockLevel, upgrades.PlanetaryShieldLevel, out _, out _));

            // Compra Trigo Lunar em Oceania (surplus) e vende em Aetherion (high demand)
            var oceania = galaxy.GetPlanet("planet_oceania");
            var aetherion = galaxy.GetPlanet("planet_cristal");
            int buyPrice = trade.GetBuyPrice("crop_moonwheat", oceania);
            int sellPrice = trade.GetSellPrice("crop_moonwheat", ItemQuality.Normal, aetherion);
            Assert.Greater(sellPrice, buyPrice);

            // Evolui Doca Espacial para Nv.2 e Embaixada para Nv.1 usando Metais, Mat. Orgânica e Minerais
            inv.Gold = 5000;
            inv.AddItem("res_metals", 60);
            inv.AddItem("res_organic", 60);
            inv.AddItem("res_minerals", 60);
            Assert.IsTrue(upgrades.TryUpgrade(BaseModuleType.WarpDock, inv, out _));
            Assert.IsTrue(upgrades.TryUpgrade(BaseModuleType.PlanetaryShield, inv, out _));
            Assert.IsTrue(galaxy.TravelTo("planet_vulcan", upgrades.WarpDockLevel, upgrades.PlanetaryShieldLevel, mainHeroLevel: 42, out _));
            Assert.AreEqual("planet_vulcan", galaxy.GetCurrentPlanet().PlanetId);
        }

        [Test]
        public void SpecialEvents_MeteorShowerProtectsCropsWhenShieldActive()
        {
            var grid = new WorldGrid3D(888, PlanetBiome.Temperate);
            var events = new SpecialEventsEngine();
            var outcome = new SpecialEventOutcome();

            FarmingEngine.TillSoil(grid, -1, -1, out _);
            grid.GetTile(-1, -1).Crop.CropId = "turnip";

            events.ForceTriggerEvent(SpecialEventType.MeteorShower, grid, planetaryShieldLevel: 1, new Random(9), outcome);
            Assert.IsTrue(outcome.ShieldBlockedDamage);
            Assert.AreEqual(0, outcome.CropsDamaged);
            Assert.IsFalse(grid.GetTile(-1, -1).Crop.IsWithered);
        }

        [Test]
        public void BackendPersistence_SaveAndLoadRoundTrip_PreservesWorldAndProgression()
        {
            string tempDir = Path.Combine(Path.GetTempPath(), "PlanetDiscoverTests_" + Guid.NewGuid().ToString("N"));
            try
            {
                var session = new GameSession(9090);
                session.PerformFarmTool("till", 1, 1);
                session.PerformFarmTool("plant", 1, 1, "seed_turnip");
                session.Inventory.Gold = 1234;
                session.Story.TotalHarvests = 3;
                session.PvPProfile.EloRating = 1142;
                Assert.IsTrue(ExperienceSystem.SwitchJob(session.PlayerSquad[0], JobType.Vanguard, out _));
                ExperienceSystem.GrantJobPoints(session.PlayerSquad[0], JobType.Vanguard, 222);

                var repo = new LocalJsonSaveRepository(tempDir);
                Assert.IsTrue(repo.Save(session, "test_slot"));

                var loaded = new GameSession(1111);
                Assert.IsTrue(repo.Load(loaded, "test_slot"));

                Assert.AreEqual(1234, loaded.Inventory.Gold);
                Assert.AreEqual(3, loaded.Story.TotalHarvests);
                Assert.AreEqual(1142, loaded.PvPProfile.EloRating);
                Assert.AreEqual(JobType.Vanguard, loaded.PlayerSquad[0].ActiveJob);
                Assert.AreEqual(222, loaded.PlayerSquad[0].GetOrCreateJobProgress(JobType.Vanguard).AvailableJp);
                Assert.IsTrue(loaded.ActiveGrid.GetTile(1, 1).Crop.HasSeed);
                Assert.AreEqual("turnip", loaded.ActiveGrid.GetTile(1, 1).Crop.CropId);
                // Garante que células vazias desserializadas ainda aceitam novas construções
                Assert.IsTrue(loaded.ActiveGrid.PlaceStructure("fence", 0, -2, 1, 1, true));
            }
            finally
            {
                if (Directory.Exists(tempDir))
                    Directory.Delete(tempDir, true);
            }
        }

        [Test]
        public void StoryMode_QuestsTrackProgressAndClaimRewardsWithChoices()
        {
            var session = new GameSession(4444);
            Assert.AreEqual("ch1_first_harvest", StoryCampaignCatalog.GetCurrentQuest(session.Story).QuestId);

            // Colhe o nabo maduro inicial em (-2, 0) -> completa Cap.1 Missão 1
            var harvestRes = session.PerformFarmTool("harvest", -2, 0);
            Assert.IsTrue(harvestRes.Ok);

            var (_, _, ready1) = StoryCampaignCatalog.GetObjectiveProgress(session.Story, session.GetHighestBaseUpgradeLevel());
            Assert.IsTrue(ready1);
            int goldBefore = session.Inventory.Gold;
            Assert.IsTrue(session.ClaimCurrentStoryQuest().Ok);
            Assert.Greater(session.Inventory.Gold, goldBefore);
            Assert.AreEqual("ch1_first_defense", StoryCampaignCatalog.GetCurrentQuest(session.Story).QuestId);

            // Avança para Cap.2 e testa escolha narrativa com reputação
            session.Story.TotalCombatsWon = 1;
            Assert.IsTrue(session.ClaimCurrentStoryQuest().Ok);
            Assert.AreEqual(1, session.Inventory.GetCount("eq_plasmablade"));

            session.PlayerSquad[0].Level = 12;
            session.Galaxy.GetPlanet("planet_oceania").OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_oceania").Ok);
            int repBefore = session.Trade.GetReputation(FactionId.AquaGuild);
            Assert.IsTrue(session.ClaimCurrentStoryQuest("ch2_pact_trade").Ok);
            Assert.Greater(session.Trade.GetReputation(FactionId.AquaGuild), repBefore);
            Assert.AreEqual("ch3_crystal_upgrade", StoryCampaignCatalog.GetCurrentQuest(session.Story).QuestId);
        }

        [Test]
        public void PvPMode_SymmetricArena_OnlineActionsAndElo_Work()
        {
            var arena = PvPSystem.BuildSymmetricPvPArena(100);
            Assert.AreEqual(3, arena.PeekTile(0, 0).Height);
            Assert.AreEqual(GroundType.Water, arena.PeekTile(0, 2).Ground);
            Assert.IsFalse(arena.IsWalkable(0, 2));
            Assert.IsTrue(arena.IsWalkable(0, 3)); // ponte sobre a água!

            var session = new GameSession(5555);
            PvPActionPayload emitted = null;
            session.OnLocalPvPActionGenerated += p => emitted = p;

            Assert.IsTrue(session.StartPvPMatch(PvPModeType.OnlineMatch, balancedLevel10: true, null, "match_1", 1, "Vega", 1050).Ok);
            Assert.AreEqual(GameModeState.PvPArena, session.CurrentMode);
            Assert.AreEqual(10, session.Combat.Units[0].Level);

            var blueUnit = session.Combat.Units.Find(u => u.IsPlayerTeam);
            blueUnit.ChargeTime = 100f;
            Assert.IsTrue(session.PlayerMoveUnit(blueUnit.UnitId, new TileCoord(-3, -1)).Ok);
            Assert.IsNotNull(emitted);
            Assert.AreEqual("move", emitted.ActionType);

            // Simula ação remota do oponente vermelho
            var redUnit = session.Combat.Units.Find(u => !u.IsPlayerTeam);
            session.ApplyRemotePvPAction(new PvPActionPayload
            {
                Seq = 1,
                PlayerId = "remote_p2",
                ActionType = "move",
                UnitId = redUnit.UnitId,
                TargetX = 3,
                TargetZ = -1
            });
            Assert.AreEqual(new TileCoord(3, -1), redUnit.Position);

            // Finaliza partida derrotando o time vermelho -> ELO sobe e retorna à fazenda
            foreach (var u in session.Combat.Units)
            {
                if (!u.IsPlayerTeam && u.UnitId != redUnit.UnitId) u.CurrentHp = 0;
            }
            redUnit.CurrentHp = 1;
            blueUnit.Position = new TileCoord(2, -1);
            blueUnit.ChargeTime = 100f;
            Assert.IsTrue(session.PlayerUseSkill(blueUnit.UnitId, "skill_basic_strike", redUnit.Position).Ok);

            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.Greater(session.PvPProfile.EloRating, 1000);
            Assert.AreEqual(1, session.PvPProfile.Wins);
        }

        [Test]
        public void ResourceMineAndPlanetRarity_ThreeResources_WorkersMineAndMonsterScaling_Work()
        {
            var session = new GameSession(8888);

            // 1. Verifica os 3 tipos de recursos e a regra de 1 a 3 recursos dependendo da raridade do planeta
            var terra = session.Galaxy.GetPlanet("planet_terra_verde"); // Comum (1 recurso)
            var aetherion = session.Galaxy.GetPlanet("planet_cristal"); // Raro (2 recursos)
            var duna = session.Galaxy.GetPlanet("planet_duna");         // Lendário (3 recursos)

            Assert.AreEqual(PlanetRarity.Common, terra.Rarity);
            Assert.AreEqual(1, terra.AvailableResources.Count);
            Assert.Contains(PlanetResourceType.OrganicMatter, terra.AvailableResources);

            Assert.AreEqual(PlanetRarity.Rare, aetherion.Rarity);
            Assert.AreEqual(2, aetherion.AvailableResources.Count);
            Assert.Contains(PlanetResourceType.Minerals, aetherion.AvailableResources);
            Assert.Contains(PlanetResourceType.Metals, aetherion.AvailableResources);

            Assert.AreEqual(PlanetRarity.Legendary, duna.Rarity);
            Assert.AreEqual(3, duna.AvailableResources.Count);
            Assert.Contains(PlanetResourceType.Metals, duna.AvailableResources);
            Assert.Contains(PlanetResourceType.OrganicMatter, duna.AvailableResources);
            Assert.Contains(PlanetResourceType.Minerals, duna.AvailableResources);

            // 2. Verifica que a estrutura da Mina ("planetary_mine") existe no planeta e Robôs/Seres mineram lá
            Assert.IsNotNull(session.ActiveGrid.GetTile(-12, 10).Structure);
            Assert.AreEqual("planetary_mine", session.ActiveGrid.GetTile(-12, 10).Structure.BuildingId);

            // Contrata mais 1 Robô e 1 Ser para a Mina (gastando 8 Organic) e mede o avanço do tempo/dia
            session.Inventory.Gold = 2000;
            Assert.IsTrue(session.RecruitMinerForCurrentPlanet(MinerKind.Robot).Ok);
            Assert.IsTrue(session.RecruitMinerForCurrentPlanet(MinerKind.Being).Ok);

            int organicBefore = session.ResourceMine.OrganicMatter;
            session.Tick(10f);
            session.SleepAndAdvanceDay();
            Assert.Greater(session.ResourceMine.OrganicMatter, organicBefore);

            // Mineração manual direta na Mina em (-12, 10)
            int organicBeforeManual = session.ResourceMine.OrganicMatter;
            Assert.IsTrue(session.PerformFarmTool("mine", -12, 10).Ok);
            Assert.Greater(session.ResourceMine.OrganicMatter, organicBeforeManual);

            // 3. Verifica que quanto mais raro o planeta, mais monstros defendendo o planeta!
            int commonDefenders = ResourceMineSystem.GetDefenderMonsterCount(terra.Rarity, terra.DangerLevel);
            int rareDefenders = ResourceMineSystem.GetDefenderMonsterCount(aetherion.Rarity, aetherion.DangerLevel);
            int legendaryDefenders = ResourceMineSystem.GetDefenderMonsterCount(duna.Rarity, duna.DangerLevel);

            Assert.Less(commonDefenders, rareDefenders);
            Assert.Less(rareDefenders, legendaryDefenders);

            // Inicia combate em planeta Lendário (Kharak Duna) e confirma quantidade de monstros defendendo
            session.Upgrades.WarpDockLevel = 4;
            session.Galaxy.Ship.Fuel = 20;
            session.PlayerSquad[0].Level = 54;
            duna.OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_duna").Ok);
            Assert.IsTrue(session.StartTacticalSkirmish().Ok);

            int spawnedMonsters = 0;
            foreach (var u in session.Combat.Units)
            {
                if (!u.IsPlayerTeam) spawnedMonsters++;
            }
            Assert.AreEqual(legendaryDefenders, spawnedMonsters);
        }

        [Test]
        public void Free360MovementInFarm_AndGridSnapInTacticalCombat_WorkTogether()
        {
            var session = new GameSession(7777);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.AreEqual(0f, session.HeroWorldX, 0.001f);
            Assert.AreEqual(0f, session.HeroWorldZ, 0.001f);

            // Movimento diagonal livre 360° (câmera em 45° yaw)
            for (int i = 0; i < 10; i++)
            {
                var moveRes = session.MoveHeroFree360(0.6f, 0.8f, 45f, 0.05f);
                Assert.IsTrue(moveRes.Ok);
            }

            // Posição contínua não está presa a inteiros e rotação Yaw 360° foi calculada
            Assert.AreNotEqual(0f, session.HeroWorldX);
            Assert.AreNotEqual(0f, session.HeroWorldZ);
            Assert.GreaterOrEqual(session.HeroYawDegrees, 0f);
            Assert.Less(session.HeroYawDegrees, 360f);

            // Quando entra no Combate Tático (estilo FF Tactics), o herói trava na célula inteira da grade
            Assert.IsTrue(session.StartTacticalSkirmish().Ok);
            Assert.AreEqual(GameModeState.TacticalCombat, session.CurrentMode);
            Assert.AreEqual(session.HeroMapTile.X, session.HeroWorldX, 0.001f);
            Assert.AreEqual(session.HeroMapTile.Z, session.HeroWorldZ, 0.001f);
            Assert.AreEqual(session.HeroMapTile, session.PlayerSquad[0].Position);

            // Movimento 360° livre é bloqueado durante o combate tático em grade
            Assert.IsFalse(session.MoveHeroFree360(1f, 0f, 0f, 0.1f).Ok);
        }

        [Test]
        public void RealWorld24hClock_AndPlanetaryDayNightPhases_SyncAccurately()
        {
            var session = new GameSession(6060);
            Assert.IsTrue(session.Clock.SyncWithRealWorldClock);

            // 1. Verifica sincronização exata com relógio de 24h do mundo real em Terra Nova (offset 0h)
            var morningReal = new DateTime(2026, 11, 18, 8, 44, 15);
            session.Clock.SyncFromRealWorldTime(morningReal, triggerEvents: false);
            Assert.AreEqual(8, session.Clock.Hour);
            Assert.AreEqual(44, session.Clock.Minute);
            Assert.AreEqual(15, session.Clock.Second);
            Assert.AreEqual(PlanetaryDayPhase.Day, session.Clock.CurrentPhase);
            Assert.IsFalse(session.Clock.IsPlanetaryNight);

            // 2. Às 22:15 no mundo real -> Noite Planetária em Terra Nova
            var nightReal = new DateTime(2026, 11, 18, 22, 15, 0);
            session.Clock.SyncFromRealWorldTime(nightReal, triggerEvents: false);
            Assert.AreEqual(22, session.Clock.Hour);
            Assert.AreEqual(PlanetaryDayPhase.Night, session.Clock.CurrentPhase);
            Assert.IsTrue(session.Clock.IsPlanetaryNight);

            // 3. Viajar para Kharak Duna (offset axial +12h): enquanto é 22:15 (noite) em Terra Nova, é 10:15 (Dia Solar) em Kharak Duna!
            session.Upgrades.WarpDockLevel = 4;
            session.Galaxy.Ship.Fuel = 20;
            session.PlayerSquad[0].Level = 54;
            session.Galaxy.GetPlanet("planet_duna").OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_duna").Ok);
            session.Clock.SyncFromRealWorldTime(nightReal, triggerEvents: false);
            Assert.AreEqual(10, session.Clock.Hour);
            Assert.AreEqual(PlanetaryDayPhase.Day, session.Clock.CurrentPhase);
            Assert.IsFalse(session.Clock.IsPlanetaryNight);

            // 4. Virada de meia-noite real (dia seguinte no calendário real) avança o dia agrícola automaticamente
            int dayBefore = session.Clock.Day;
            var nextRealDay = new DateTime(2026, 11, 19, 10, 15, 0);
            session.Clock.SyncFromRealWorldTime(nextRealDay, triggerEvents: true);
            Assert.AreEqual(dayBefore + 1, session.Clock.Day);
        }

        [Test]
        public void BarracksFleetStudyAndPermadeath_AllCoreRules_WorkAccurately()
        {
            var session = new GameSession(31415);

            // 1. Quartel & Fábrica de Tropas (barracks_factory): economia HARDCORE (Metais, Matéria Orgânica e Minerais)
            session.ResourceMine.Metals = 80;
            session.ResourceMine.OrganicMatter = 80;
            session.ResourceMine.Minerals = 80;
            int initialSquadCount = session.PlayerSquad.Count;

            Assert.IsTrue(session.QueueTroopInBarracks(TroopOriginKind.BiologicalClone).Ok);
            Assert.IsTrue(session.QueueTroopInBarracks(TroopOriginKind.MechUnit).Ok);
            Assert.IsTrue(session.QueueTroopInBarracks(TroopOriginKind.SporeMutant).Ok);

            // Avança o tempo real para concluir as 3 tropas na fila (45s + 60s + 50s)
            session.Tick(46f);
            session.Tick(61f);
            session.Tick(51f);
            Assert.AreEqual(initialSquadCount + 3, session.PlayerSquad.Count);

            // Todos os soldados nascem iguais (Level 1, Recruta/Colonist) e podem escolher livremente as 3 classes básicas: Espada, Arco, Magia
            var newClone = session.PlayerSquad[initialSquadCount];
            Assert.AreEqual(JobType.Colonist, newClone.ActiveJob);
            Assert.IsTrue(ExperienceSystem.SwitchJob(newClone, JobType.Vanguard, out _));   // Espada
            Assert.IsTrue(ExperienceSystem.SwitchJob(newClone, JobType.StarRanger, out _)); // Arco
            Assert.IsTrue(ExperienceSystem.SwitchJob(newClone, JobType.BioMage, out _));    // Magia

            // 2. +Tropas = +Comida por dia para manter as tropas
            int dailyFoodNeeded = session.BarracksAndFleet.ComputeDailyFoodConsumption(session.PlayerSquad);
            Assert.AreEqual(session.PlayerSquad.Count, dailyFoodNeeded);

            // 3. Estudo de 24h / 48h / 78h conforme Tier 1..3 sorteado -> ganha habilidade especial do Tier e ★ no nome
            ExperienceSystem.GrantJobPoints(newClone, JobType.Colonist, 100);
            ExperienceSystem.GrantJobPoints(newClone, JobType.BioMage, 100);
            Assert.IsTrue(session.StartUnitClassStudy(newClone.UnitId, JobType.Engineer).Ok);
            Assert.IsTrue(newClone.IsCurrentlyStudying);
            Assert.Contains(newClone.StudyHoursRemaining, new[] { 24f, 48f, 78f });

            ExperienceSystem.AdvanceStudyHours(session.PlayerSquad, 80f);
            Assert.IsFalse(newClone.IsCurrentlyStudying);
            Assert.AreEqual(1, newClone.GraduationStars);
            Assert.IsTrue(newClone.DisplayNameWithStars.Contains("★"));
            Assert.AreEqual(1, newClone.GraduatedSpecialSkillIds.Count);

            // 4. Morte em 3 Rounds: Humano vira Cristal, Monstro vira Ossada da espécie (com 3 possibilidades + vantagens/desvantagens de habitat)
            var grid = session.ActiveGrid;
            var combat = new TacticalCombatEngine(grid, new Random(99));
            var fighter = session.PlayerSquad[0];
            fighter.Position = new TileCoord(0, 0);
            var slime = MonsterCatalog.SpawnMonster("m_down", "slime_sprout", 1, new TileCoord(0, 1), SporeMutationTrait.None, PlanetBiome.Temperate);
            slime.CurrentHp = 5;
            combat.StartEncounter(new[] { fighter, slime });

            fighter.ChargeTime = 100f;
            var hitRep = combat.ExecuteSkill(fighter, "skill_basic_strike", slime.Position, out _);
            Assert.IsTrue(hitRep[0].TargetDefeated);
            Assert.IsTrue(slime.IsDowned);
            Assert.AreEqual(3, slime.DownedRoundsRemaining);
            Assert.IsFalse(slime.IsPermanentlyDead);

            // Avança 3 rounds sem reviver -> morte permanente e monstro vira Ossada específica da espécie!
            combat.AdvanceDownedRoundCounter();
            combat.AdvanceDownedRoundCounter();
            combat.AdvanceDownedRoundCounter();
            Assert.IsTrue(slime.IsPermanentlyDead);
            Assert.AreEqual(1, combat.FieldDrops.Count);
            Assert.AreEqual(BattlefieldDropKind.MonsterRemains, combat.FieldDrops[0].Kind);
            Assert.AreEqual("Ossada Gelatinosa de Slime Broto", combat.FieldDrops[0].RemainsLabel);

            // Verifica desvantagem elemental de habitat: Slime Broto é fraco contra Fogo (+45%) e resistente contra Água (-30%)
            Assert.Greater(MonsterCatalog.GetElementalMultiplierForSpecies("slime_sprout", ElementType.Fire), 1.3f);
            Assert.Less(MonsterCatalog.GetElementalMultiplierForSpecies("slime_sprout", ElementType.Water), 0.8f);

            // Humano morrendo após 3 rounds vira Cristal com possibilidade de passar habilidade aprendida na universidade
            var combatHuman = new TacticalCombatEngine(grid, new Random(123));
            var fallenHuman = newClone;
            fallenHuman.IsDowned = true;
            fallenHuman.DownedRoundsRemaining = 1;
            fallenHuman.CurrentHp = 0;
            fallenHuman.Position = new TileCoord(1, 1);
            combatHuman.StartEncounter(new[] { fighter, fallenHuman });
            combatHuman.AdvanceDownedRoundCounter();
            Assert.IsTrue(fallenHuman.IsPermanentlyDead);
            Assert.AreEqual(BattlefieldDropKind.HumanCrystal, combatHuman.FieldDrops[0].Kind);
            Assert.IsTrue(combatHuman.FieldDrops[0].LearnableSkillIds.Count > 0);

            // 5. Doca Espacial (Nave Mãe 180s, Transporte de Guerreiros 120s, Nave de Recursos 90s), Base Principal única e Defesa sem Escudo
            session.Inventory.Gold = 5000;
            Assert.IsTrue(session.BuildStarshipInDock(StarshipClass.Mothership).Ok);
            Assert.AreEqual(1, session.BarracksAndFleet.ShipQueue.Count);
            session.Tick(185f); // Aguarda o tempo real de construção da Nave Mãe (superior ao das tropas)
            Assert.AreEqual(0, session.BarracksAndFleet.ShipQueue.Count);
            Assert.IsTrue(session.DeployMothershipOutpost("planet_oceania").Ok);
            var aliveWarrior = session.PlayerSquad[initialSquadCount + 1]; // Mecha vivo (newClone morreu acima no teste de permadeath)
            Assert.IsTrue(session.DeployWarriorToPlanet(aliveWarrior.UnitId, "planet_oceania").Ok);
            Assert.IsTrue(session.CollectResourcesWithFreighter("planet_oceania").Ok);

            // Outros planetas não podem construir módulos da base (servem apenas como fonte de recursos)
            session.PlayerSquad[0].Level = 12;
            session.Galaxy.GetPlanet("planet_oceania").OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_oceania").Ok);
            Assert.IsFalse(session.UpgradeBaseModule(BaseModuleType.Silo).Ok);
            Assert.IsFalse(session.QueueTroopInBarracks(TroopOriginKind.BiologicalClone).Ok);
        }

        [Test]
        public void EquipmentSlots_Backpacks20_50_150_ManaSleepRule_AndBuffFoods_AllWork()
        {
            var session = new GameSession(9090);
            var hero = session.PlayerSquad[0];

            // 1. Todas as Armas (Espada, Machado, Escudo, Cajado, Arco/Flecha, Rifle, Pistolas Duplas, Livro de Magia, Orbe de Antimatéria)
            string[] weapons =
            {
                "eq_sword_iron", "eq_axe_plasma", "eq_aetherstaff", "eq_bow_cosmic",
                "eq_rifle_pulse", "eq_dual_pistols", "eq_spellbook_void", "eq_antimatter_orb"
            };
            foreach (var w in weapons)
            {
                Assert.IsTrue(session.Inventory.AddItem(w, 1), w);
                Assert.IsTrue(session.EquipUnitItem(hero.UnitId, w).Ok, w);
            }
            // Verifica alcance longo ao equipar Rifle / Orbe em skill_basic_strike
            Assert.GreaterOrEqual(hero.EquippedWeaponBonusRange, 3);
            Assert.AreEqual(WeaponKind.AntimatterOrb, hero.EquippedWeaponKind);

            // Escudo na mão secundária + 5 slots de Armadura (Corpo, Antebraço, Braço, Perna/Caneleira/Joelho, Pés) + 4 Acessórios (Cabeça, Colar, Anel, Arma Oculta)
            string[] fullGear =
            {
                "eq_shield_aegis", "eq_exoarmor", "eq_forearm_bracer",
                "eq_arm_vambrace", "eq_leg_greaves", "eq_feet_boots",
                "eq_head_cocar_tech", "eq_necklace_crystal", "eq_ring_aether", "eq_hidden_blade"
            };
            int magBefore = hero.EffectiveMag;
            int defBefore = hero.EffectiveDef;
            int jumpBefore = hero.JumpHeight;
            foreach (var g in fullGear)
            {
                Assert.IsTrue(session.Inventory.AddItem(g, 1), g);
                Assert.IsTrue(session.EquipUnitItem(hero.UnitId, g).Ok, g);
            }
            Assert.Greater(hero.EffectiveMag, magBefore);
            Assert.Greater(hero.EffectiveDef, defBefore);
            Assert.Greater(hero.JumpHeight, jumpBefore);
            Assert.Greater(hero.BonusCritChance, 0.25f);

            // 2. Mochila de Itens de Cura: Nível 1 = 20, Nível 2 = 50, Nível 3 = 150
            Assert.AreEqual(1, session.MedicalBackpack.Tier);
            Assert.AreEqual(20, session.MedicalBackpack.Capacity);
            session.Inventory.AddItem("pot_heal", 200);
            Assert.IsTrue(session.StoreMedicalItemInBackpack("pot_heal", 20).Ok);
            Assert.IsFalse(session.StoreMedicalItemInBackpack("pot_heal", 1).Ok); // Bloqueado no limite 20!

            session.Inventory.AddItem("eq_backpack_t2", 1);
            Assert.IsTrue(session.EquipMedicalBackpack("eq_backpack_t2").Ok);
            Assert.AreEqual(50, session.MedicalBackpack.Capacity);
            Assert.IsTrue(session.StoreMedicalItemInBackpack("pot_heal", 30).Ok);
            Assert.IsFalse(session.StoreMedicalItemInBackpack("pot_heal", 1).Ok); // Bloqueado no limite 50!

            session.Inventory.AddItem("eq_backpack_t3", 1);
            Assert.IsTrue(session.EquipMedicalBackpack("eq_backpack_t3").Ok);
            Assert.AreEqual(150, session.MedicalBackpack.Capacity);
            Assert.IsTrue(session.StoreMedicalItemInBackpack("pot_heal", 100).Ok);
            Assert.IsFalse(session.StoreMedicalItemInBackpack("pot_heal", 1).Ok); // Bloqueado no limite 150!

            // 3. Cura (Magia gasta Mana | Poção cura HP) & Sono no acampamento ou na nave restaura HP e MP.
            hero.CurrentHp = 40;
            Assert.IsTrue(session.UseMedicalItem(hero.UnitId, "pot_heal").Ok);
            Assert.Greater(hero.CurrentHp, 40);

            int mpBeforeHeal = hero.CurrentMp;
            hero.CurrentHp = 40;
            Assert.IsTrue(session.CastExplorationHealSkill(hero.UnitId, hero.UnitId, "skill_first_aid").Ok);
            Assert.Less(hero.CurrentMp, mpBeforeHeal);

            // Viaja para Oceania e dorme no acampamento: HP e MP enchem por completo.
            session.Upgrades.WarpDockLevel = 4;
            session.Galaxy.Ship.Fuel = 20;
            hero.Level = 12;
            session.Galaxy.GetPlanet("planet_oceania").OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_oceania").Ok);
            hero.CurrentHp = 20;
            hero.CurrentMp = 4;
            Assert.IsTrue(session.SleepAndAdvanceDay().Ok);
            Assert.AreEqual(hero.MaxHp, hero.CurrentHp);
            Assert.AreEqual(hero.MaxMp, hero.CurrentMp);

            // Poção de Mana também recupera MP
            Assert.IsTrue(ItemCatalog.Get("pot_mana_rare").IsExtremelyRare);
            hero.CurrentMp = 4;
            session.Inventory.AddItem("pot_mana_rare", 1);
            Assert.IsTrue(session.StoreMedicalItemInBackpack("pot_mana_rare", 1).Ok);
            Assert.IsTrue(session.UseMedicalItem(hero.UnitId, "pot_mana_rare").Ok);
            Assert.Greater(hero.CurrentMp, 4);

            // Volta para Base Principal (Terra Nova), gasta mana e dorme lá -> 100% MP restaurado!
            hero.CurrentMp = 5;
            session.Galaxy.GetPlanet("planet_terra_verde").OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_terra_verde").Ok);
            Assert.IsTrue(session.SleepAndAdvanceDay().Ok);
            Assert.AreEqual(hero.MaxMp, hero.CurrentMp);

            // 4. Comidas = Buffs (1 por status) + Comidas Especiais (só fabricáveis no Planeta Base)
            session.Inventory.MaxSlots = 64;
            session.Galaxy.GetPlanet("planet_oceania").OrbitalDefenseCleared = true;
            Assert.IsTrue(session.TravelToPlanet("planet_oceania").Ok);
            session.Inventory.AddItem("crop_turnip", 10);
            session.Inventory.AddItem("crop_moonwheat", 10);
            session.Inventory.AddItem("crop_solarpepper", 10);
            session.Inventory.AddItem("crop_crystalberry", 10);
            session.Inventory.AddItem("prod_milk", 10);
            session.Inventory.AddItem("prod_egg", 10);
            session.Inventory.AddItem("prod_wool", 10);
            session.Inventory.AddItem("res_organic", 10);
            session.Inventory.AddItem("res_minerals", 10);

            // Comida Especial FALHA fora da Base Principal!
            Assert.IsFalse(session.CraftItem("cook_special_tupa_feast").Ok);

            // Volta para Base Principal (Terra Nova): Comidas normais (1 por status) + Especiais FUNCIONAM!
            Assert.IsTrue(session.TravelToPlanet("planet_terra_verde").Ok);
            Assert.IsTrue(session.CraftItem("cook_special_tupa_feast").Ok);
            Assert.IsTrue(session.CraftItem("cook_atk_steak").Ok);
            Assert.IsTrue(session.CraftItem("cook_int_elixir_soup").Ok);
            Assert.IsTrue(session.CraftItem("cook_hp_pie").Ok);
            Assert.IsTrue(session.CraftItem("cook_mp_tea").Ok);
            Assert.IsTrue(session.CraftItem("cook_def_fondue").Ok);
            Assert.IsTrue(session.CraftItem("cook_spd_pepper").Ok);
            Assert.IsTrue(session.CraftItem("cook_crit_omelet").Ok);

            int atkPreFood = hero.EffectiveAtk;
            int magPreFood = hero.EffectiveMag;
            int defPreFood = hero.EffectiveDef;
            int spdPreFood = hero.EffectiveSpeed;
            int maxHpPreFood = hero.MaxHp;
            int maxMpPreFood = hero.MaxMp;
            float critPreFood = hero.BonusCritChance;

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_atk_steak").Ok);
            Assert.Greater(hero.EffectiveAtk, atkPreFood);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_int_elixir_soup").Ok);
            Assert.Greater(hero.EffectiveMag, magPreFood);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_hp_pie").Ok);
            Assert.Greater(hero.MaxHp, maxHpPreFood);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_mp_tea").Ok);
            Assert.Greater(hero.MaxMp, maxMpPreFood);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_def_fondue").Ok);
            Assert.Greater(hero.EffectiveDef, defPreFood);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_spd_pepper").Ok);
            Assert.Greater(hero.EffectiveSpeed, spdPreFood);

            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_crit_omelet").Ok);
            Assert.Greater(hero.BonusCritChance, critPreFood);

            int atkBeforeSpecial = hero.EffectiveAtk;
            Assert.IsTrue(session.EatFoodBuff(hero.UnitId, "food_special_tupa_feast").Ok);
            Assert.Greater(hero.EffectiveAtk, atkBeforeSpecial);
        }

        [Test]
        public void CharacterVisualEquipment_AttachesToBonesUpdatesOnSwap_AndEnforcesTwoHandedShieldRule()
        {
            var session = new GameSession(5150);
            var hero = session.PlayerSquad[0];

            // 1. Regra de 2 mãos vs Escudo: equipar Rifle (2M) remove Escudo; equipar Escudo remove Rifle
            session.Inventory.AddItem("eq_shield_aegis", 1);
            session.Inventory.AddItem("eq_rifle_pulse", 1);
            session.Inventory.AddItem("eq_sword_iron", 1);
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_shield_aegis").Ok);
            Assert.AreEqual("eq_shield_aegis", hero.EquippedShieldOrOffhandId);
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_rifle_pulse").Ok);
            Assert.AreEqual("eq_rifle_pulse", hero.EquippedWeaponId);
            Assert.IsNull(hero.EquippedShieldOrOffhandId); // Escudo guardado ao equipar arma 2M

            // Troca para Espada + Escudo + Cocar + Arma Oculta + Mochila T2
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_sword_iron").Ok);
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_shield_aegis").Ok);
            session.Inventory.AddItem("eq_head_cocar_tech", 1);
            session.Inventory.AddItem("eq_hidden_blade", 1);
            session.Inventory.AddItem("eq_backpack_t2", 1);
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_head_cocar_tech").Ok);
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_hidden_blade").Ok);
            Assert.IsTrue(session.EquipMedicalBackpack("eq_backpack_t2").Ok);

            // 2. Cria esqueleto padrão Mixamo e testa acoplamento em ossos
            var root = new GameObject("TestHeroCharacter");
            var hips = new GameObject("mixamorig:Hips").transform; hips.SetParent(root.transform, false);
            var spine2 = new GameObject("mixamorig:Spine2").transform; spine2.SetParent(hips, false);
            var neck = new GameObject("mixamorig:Neck").transform; neck.SetParent(spine2, false);
            var head = new GameObject("mixamorig:Head").transform; head.SetParent(neck, false);
            var lShoulder = new GameObject("mixamorig:LeftShoulder").transform; lShoulder.SetParent(spine2, false);
            var lForeArm = new GameObject("mixamorig:LeftForeArm").transform; lForeArm.SetParent(lShoulder, false);
            var lHand = new GameObject("mixamorig:LeftHand").transform; lHand.SetParent(lForeArm, false);
            var rShoulder = new GameObject("mixamorig:RightShoulder").transform; rShoulder.SetParent(spine2, false);
            var rForeArm = new GameObject("mixamorig:RightForeArm").transform; rForeArm.SetParent(rShoulder, false);
            var rHand = new GameObject("mixamorig:RightHand").transform; rHand.SetParent(rForeArm, false);

            var ctrl = root.AddComponent<CharacterVisualEquipmentController>();
            ctrl.AllowProceduralFallbackProps = true;
            ctrl.ApplyVisualLoadout(hero, session.MedicalBackpack);

            // Deve ter 5 acessórios acoplados diretamente nos ossos exatos do personagem (sem ombreiras)!
            Assert.AreEqual(5, ctrl.ActiveAttachmentCount);
            var swordObj = ctrl.GetAttachmentObject("Weapon_Primary_eq_sword_iron");
            var shieldObj = ctrl.GetAttachmentObject("Shield_eq_shield_aegis");
            var cocarObj = ctrl.GetAttachmentObject("Head_eq_head_cocar_tech");
            var packObj = ctrl.GetAttachmentObject("Backpack_eq_backpack_t2");
            Assert.IsNotNull(swordObj);
            Assert.IsNotNull(shieldObj);
            Assert.IsNotNull(cocarObj);
            Assert.IsNotNull(packObj);
            Assert.AreSame(rHand, swordObj.transform.parent);
            Assert.AreSame(lHand, shieldObj.transform.parent);
            Assert.AreSame(head, cocarObj.transform.parent);
            Assert.IsTrue(packObj.transform.parent.IsChildOf(spine2));

            // 3. Troca dinâmica: equipa Pistolas Duplas (2 mãos) -> remove espada e escudo, cria 1 pistola na mão direita e 1 na esquerda!
            session.Inventory.AddItem("eq_dual_pistols", 1);
            Assert.IsTrue(session.EquipUnitItem(hero.UnitId, "eq_dual_pistols").Ok);
            ctrl.ApplyVisualLoadout(hero, session.MedicalBackpack);

            Assert.IsNull(ctrl.GetAttachmentObject("Weapon_Primary_eq_sword_iron"));
            Assert.IsNull(ctrl.GetAttachmentObject("Shield_eq_shield_aegis"));
            var pistolR = ctrl.GetAttachmentObject("Weapon_Primary_eq_dual_pistols");
            var pistolL = ctrl.GetAttachmentObject("Weapon_Off_eq_dual_pistols");
            Assert.IsNotNull(pistolR);
            Assert.IsNotNull(pistolL);
            Assert.AreSame(rHand, pistolR.transform.parent);
            Assert.AreSame(lHand, pistolL.transform.parent);

            // 4. Desequipa o Cocar -> objeto 3D é removido imediatamente do osso Head
            Assert.IsTrue(session.UnequipUnitSlot(hero.UnitId, EquipmentSlot.Headpiece).Ok);
            ctrl.ApplyVisualLoadout(hero, session.MedicalBackpack);
            Assert.IsNull(ctrl.GetAttachmentObject("Head_eq_head_cocar_tech"));

            UnityEngine.Object.DestroyImmediate(root);
        }

        [Test]
        public void OrbitalFleetCombat_MarshalBriefing_TriangleUpgradesAndShipEquipment_Work()
        {
            var session = new GameSession(2026);
            session.Inventory.Gold = 8000;
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 120, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 60, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 100, session.Inventory);

            // 1. Triângulo Tático: Infantaria (Caça) > Tanque (Bombardeiro) > Longo Alcance (Arqueiro) > Infantaria (Caça)
            Assert.Greater(OrbitalBattleSimulation.GetRoleTriangleMultiplier(CombatShipRole.InfantryFighter, CombatShipRole.TankBomber), 1.5f);
            Assert.Greater(OrbitalBattleSimulation.GetRoleTriangleMultiplier(CombatShipRole.TankBomber, CombatShipRole.LongRangeArtillery), 1.5f);
            Assert.Greater(OrbitalBattleSimulation.GetRoleTriangleMultiplier(CombatShipRole.LongRangeArtillery, CombatShipRole.InfantryFighter), 1.5f);

            // 2. Hangar: Criar nave nova, fazer Upgrade (troca visual t1 -> upg) e Equipar Equipamentos de Nave
            int startCount = session.Hangar.CombatShips.Count;
            Assert.IsTrue(session.QueueBuildCombatShipInHangar(CombatShipRole.InfantryFighter).Ok);
            session.Tick(80f);
            Assert.AreEqual(startCount + 1, session.Hangar.CombatShips.Count);

            var fighter = session.Hangar.CombatShips[0];
            Assert.AreEqual("ship_interceptor_t1", fighter.VisualModelId);
            int hpBefore = fighter.MaxHp;
            int atkBefore = fighter.AttackPower;

            Assert.IsTrue(session.UpgradeHangarShip(fighter.ShipId).Ok);
            Assert.AreEqual(2, fighter.UpgradeTier);
            Assert.AreEqual("ship_interceptor_upg", fighter.VisualModelId);
            Assert.Greater(fighter.MaxHp, hpBefore);
            Assert.Greater(fighter.AttackPower, atkBefore);

            // Fabrica e equipa arma, blindagem e módulo na nave dentro do Hangar
            Assert.IsTrue(session.CraftItem("craft_ship_twin_laser").Ok);
            Assert.IsTrue(session.CraftItem("craft_ship_titanium_plate").Ok);
            Assert.IsTrue(session.CraftItem("craft_ship_ion_thruster").Ok);

            int hpAfterUpgrade = fighter.MaxHp;
            int atkAfterUpgrade = fighter.AttackPower;
            int spdAfterUpgrade = fighter.Speed;

            Assert.IsTrue(session.EquipHangarShipPart(fighter.ShipId, "ship_wpn_twin_laser").Ok);
            Assert.IsTrue(session.EquipHangarShipPart(fighter.ShipId, "ship_arm_titanium_plate").Ok);
            Assert.IsTrue(session.EquipHangarShipPart(fighter.ShipId, "ship_mod_ion_thruster").Ok);

            Assert.Greater(fighter.AttackPower, atkAfterUpgrade);
            Assert.Greater(fighter.MaxHp, hpAfterUpgrade);
            Assert.Greater(fighter.Speed, spdAfterUpgrade);

            // 3. Viajar para planeta colonizado intercepta antes de descer na terra (Marechal configura + combate autônomo)
            var oceania = session.Galaxy.GetPlanet("planet_oceania");
            Assert.IsTrue(oceania.IsColonized);
            Assert.IsFalse(oceania.OrbitalDefenseCleared);

            session.PlayerSquad[0].Level = 12;
            Assert.IsTrue(session.TravelToPlanet("planet_oceania").Ok);
            Assert.AreEqual(GameModeState.OrbitalCombat, session.CurrentMode);
            Assert.IsNotNull(session.ActiveOrbitalBattle);
            Assert.AreEqual(OrbitalBattlePhase.MarshalBriefing, session.ActiveOrbitalBattle.Phase);

            // Testa simulação visual 3D autônoma + opção de pular direto pro resultado
            Assert.IsTrue(session.StartOrbitalSimulation3D().Ok);
            session.Tick(1.0f);
            Assert.IsTrue(session.SkipOrbitalToResult().Ok);
            Assert.AreEqual(OrbitalBattlePhase.Finished, session.ActiveOrbitalBattle.Phase);
            Assert.IsTrue(session.ActiveOrbitalBattle.PlayerVictory);
            Assert.IsTrue(oceania.OrbitalDefenseCleared);

            // Só após vencer o combate orbital E a batalha RTS em solo libera o pouso na superfície!
            Assert.IsTrue(session.PlanetConquest.MarkGroundConquestBattleWon(oceania, out string oceaniaGroundReason), oceaniaGroundReason);
            Assert.IsTrue(session.ConfirmOrbitalLandingOrRetreat().Ok);
            Assert.AreEqual(GameModeState.FarmAndExplore, session.CurrentMode);
            Assert.AreEqual("planet_oceania", session.ActivePlanet.PlanetId);

            // 4. Pátio do Hangar: Capacidade 10 naves, quadrados por Andar (1º=10, 2º=20, 3º=30), Escotilha + Turbina + Crescimento 0.1->0.3->0.7->1.0 + Pouso SpaceX
            var homeSession = new GameSession(4040);
            homeSession.Inventory.Gold = 8000;
            homeSession.ResourceMine.AddResource(PlanetResourceType.Metals, 250, homeSession.Inventory);
            homeSession.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 150, homeSession.Inventory);
            homeSession.ResourceMine.AddResource(PlanetResourceType.Minerals, 250, homeSession.Inventory);

            Assert.AreEqual(1, homeSession.Hangar.HangarLevel);
            Assert.AreEqual(10, HangarFleetManager.MaxShipCapacity);
            Assert.AreEqual(10, homeSession.Hangar.MaxPadSquares);
            Assert.AreEqual(7, homeSession.Hangar.UsedPadSquares); // 1 Caça(1) + 1 Pesada(3) + 1 Longa(3) = 7

            // No 1º andar (7/10 usados), cabe 1 Caça (1 quad.) e nasce em 0.1x saindo pela escotilha do telhado!
            Assert.IsTrue(homeSession.QueueBuildCombatShipInHangar(CombatShipRole.InfantryFighter).Ok);
            homeSession.Tick(80f);

            var newborn = homeSession.Hangar.CombatShips[homeSession.Hangar.CombatShips.Count - 1];
            Assert.AreEqual(0.1f, newborn.CurrentVisualScale, 0.02f); // 0s -> 0.1 (dentro do poço do hangar)
            Assert.AreEqual(HangarShipLaunchStage.IgnitingInsideFactory, newborn.LaunchStage);
            Assert.Greater(newborn.ThrusterThrottle, 0.3f);           // Pré-ignição da turbina

            homeSession.Hangar.TickProduction(1.0f, out _);
            Assert.AreEqual(0.3f, newborn.CurrentVisualScale, 0.02f); // 1s -> 0.3
            Assert.AreEqual(HangarShipLaunchStage.AscendingThroughHatch, newborn.LaunchStage);
            Assert.AreEqual(1.0f, newborn.HatchOpenAmount, 0.01f);    // Escotilha do telhado totalmente aberta!
            Assert.Greater(newborn.ThrusterThrottle, 1.0f);           // Turbina forte subindo pelo teto

            homeSession.Hangar.TickProduction(1.0f, out _);
            Assert.AreEqual(0.7f, newborn.CurrentVisualScale, 0.02f); // 2s -> 0.7

            homeSession.Hangar.TickProduction(1.0f, out _);
            Assert.AreEqual(1.0f, newborn.CurrentVisualScale, 0.02f); // 3s -> 1.0 (tamanho real!)
            Assert.AreEqual(HangarShipLaunchStage.CruisingToPad, newborn.LaunchStage);

            // 4.5s -> Descida vertical SpaceX com retro-propulsão máxima e GroundWash (fumaça) no pad!
            homeSession.Hangar.TickProduction(1.5f, out _);
            Assert.AreEqual(HangarShipLaunchStage.VerticalSpaceXLanding, newborn.LaunchStage);
            Assert.AreEqual(0f, newborn.HatchOpenAmount, 0.01f);      // Escotilha já fechou após a saída
            Assert.Greater(newborn.ThrusterThrottle, 1.0f);
            Assert.Greater(newborn.GroundWashIntensity, 0.1f);        // Fumaça circular no chão do pad

            // 5.2s -> Touchdown SpaceX em y=0; 5.8s -> Cutoff completo da turbina (0)
            homeSession.Hangar.TickProduction(0.75f, out _);
            Assert.AreEqual(HangarShipLaunchStage.DockedOnPad, newborn.LaunchStage);
            Assert.AreEqual(0f, newborn.LandingAltitudeY, 0.01f);
            homeSession.Hangar.TickProduction(0.65f, out _);
            Assert.AreEqual(0f, newborn.ThrusterThrottle, 0.01f);

            // Sobe para o 2º e 3º andar do Hangar -> libera 20 e 30 quadrados (comporta até 10 naves!)
            Assert.IsTrue(homeSession.UpgradeHangarFloor().Ok);
            Assert.AreEqual(20, homeSession.Hangar.MaxPadSquares);
            Assert.IsTrue(homeSession.QueueBuildCombatShipInHangar(CombatShipRole.TankBomber).Ok);
            Assert.IsTrue(homeSession.UpgradeHangarFloor().Ok);
            Assert.AreEqual(30, homeSession.Hangar.MaxPadSquares);
        }

        [Test]
        public void HeroMovement_RunningFbxHumanoid_PlayableLocomotionAndGroundY_Work()
        {
            // 1. Hero_Male_Base tem Avatar Humanoid válido e materiais URP com cores/texturas não lavadas
            var heroPrefab = Resources.Load<GameObject>("Models/Characters/Hero_Male_Base");
            Assert.IsNotNull(heroPrefab, "Hero_Male_Base deve existir em Resources/Models/Characters/");

            var prefabAnim = heroPrefab.GetComponentInChildren<Animator>();
            Assert.IsNotNull(prefabAnim);
            Assert.IsNotNull(prefabAnim.avatar);
            Assert.IsTrue(prefabAnim.avatar.isHuman);
            Assert.IsTrue(prefabAnim.avatar.isValid);

            var renderers = heroPrefab.GetComponentsInChildren<Renderer>(true);
            Assert.Greater(renderers.Length, 0);
            bool hasNonWhiteStyledMat = false;
            foreach (var r in renderers)
            {
                foreach (var mat in r.sharedMaterials)
                {
                    if (mat == null) continue;
                    Color baseCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : mat.color;
                    Texture baseTex = mat.HasProperty("_BaseMap") ? mat.GetTexture("_BaseMap") : null;
                    if (baseTex != null || baseCol != Color.white)
                        hasNonWhiteStyledMat = true;
                }
            }
            Assert.IsTrue(hasNonWhiteStyledMat, "Hero_Male_Base precisa de materiais URP estilizados ou texturizados em vez de tudo branco.");

            // 2. Clipe Running.fbx carregado como Humanoid com loopTime = true
            var runClips = Resources.LoadAll<AnimationClip>("Animations/Hero/Running");
            AnimationClip validRunClip = null;
            foreach (var c in runClips)
            {
                if (c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase))
                {
                    validRunClip = c;
                    break;
                }
            }
            Assert.IsNotNull(validRunClip, "Running.fbx deve fornecer AnimationClip válido em Resources/Animations/Hero/Running");
            Assert.IsTrue(validRunClip.isLooping, "Running.fbx deve estar marcado com loopTime = true");
            Assert.IsTrue(validRunClip.isHumanMotion, "Running.fbx deve estar importado como Humanoid");
#if UNITY_EDITOR
            var heroImp = UnityEditor.AssetImporter.GetAtPath("Assets/Resources/Models/Characters/Hero_Male_Base.fbx") as UnityEditor.ModelImporter;
            Assert.IsNotNull(heroImp);
            Quaternion heroLeftFootTPose = Quaternion.identity;
            foreach (var b in heroImp.humanDescription.skeleton)
                if (b.name == "mixamorig:LeftFoot") { heroLeftFootTPose = b.rotation; break; }

            var runImp = UnityEditor.AssetImporter.GetAtPath("Assets/Resources/Animations/Hero/Running.fbx") as UnityEditor.ModelImporter;
            Assert.IsNotNull(runImp);
            Quaternion runLeftFootTPose = Quaternion.identity;
            foreach (var b in runImp.humanDescription.skeleton)
                if (b.name == "mixamorig:LeftFoot") { runLeftFootTPose = b.rotation; break; }
            Assert.Less(Quaternion.Angle(heroLeftFootTPose, runLeftFootTPose), 2.0f,
                "Running.fbx deve ter T-Pose simétrica no LeftFoot (igual Hero_Male_Base) para evitar pé torto!");
#endif

            // 2b. Verifica em tempo real no Animator+PlayableGraph que AMBOS os pés apontam para frente (+Z) durante toda a corrida!
            var footCheckGo = UnityEngine.Object.Instantiate(heroPrefab, Vector3.zero, Quaternion.identity);
            try
            {
                var anim = footCheckGo.GetComponentInChildren<Animator>();
                var lf = anim.GetBoneTransform(HumanBodyBones.LeftFoot);
                var lt = anim.GetBoneTransform(HumanBodyBones.LeftToes);
                var rf = anim.GetBoneTransform(HumanBodyBones.RightFoot);
                var rt = anim.GetBoneTransform(HumanBodyBones.RightToes);
                Assert.IsNotNull(lf); Assert.IsNotNull(lt); Assert.IsNotNull(rf); Assert.IsNotNull(rt);

                float maxLeftZ = -2f, minLeftZ = 2f, maxRightZ = -2f, minRightZ = 2f;
                var samples = new System.Text.StringBuilder();
                float stepDt = validRunClip.length / 6f;
                for (int step = 0; step <= 6; step++)
                {
                    float t = step * stepDt;
                    validRunClip.SampleAnimation(footCheckGo, t);

                    Vector3 left3D = (lt.position - lf.position).normalized;
                    Vector3 right3D = (rt.position - rf.position).normalized;
                    samples.Append($"[{step}: L={left3D:F2} R={right3D:F2}] ");

                    if (left3D.z > maxLeftZ) maxLeftZ = left3D.z;
                    if (left3D.z < minLeftZ) minLeftZ = left3D.z;
                    if (right3D.z > maxRightZ) maxRightZ = right3D.z;
                    if (right3D.z < minRightZ) minRightZ = right3D.z;

                    // No plano 3D, nenhum pé deve torcer lateralmente (> ~35° fora do plano sagital da corrida)!
                    Assert.Less(Mathf.Abs(left3D.x), 0.58f, $"Pé esquerdo torcido lateralmente em t={t:F2}s! dir3D={left3D}");
                    Assert.Less(Mathf.Abs(right3D.x), 0.58f, $"Pé direito torcido lateralmente em t={t:F2}s! dir3D={right3D}");
                }
                Assert.Greater(maxLeftZ, 0.55f, $"Pé esquerdo não apontou +Z! maxLeftZ={maxLeftZ:F2} minLeftZ={minLeftZ:F2} | {samples}");
                Assert.Greater(maxRightZ, 0.55f, $"Pé direito não apontou +Z! maxRightZ={maxRightZ:F2} minRightZ={minRightZ:F2} | {samples}");

                // 2c. Verifica que masculinocorreepara (original restaurado) NÃO abre os braços em T-Pose!
                var stopClips = Resources.LoadAll<AnimationClip>("Animations/Hero/masculinocorreepara");
                AnimationClip validStopClip = null;
                foreach (var c in stopClips)
                    if (c != null && !c.name.StartsWith("__preview__", StringComparison.OrdinalIgnoreCase)) { validStopClip = c; break; }
                Assert.IsNotNull(validStopClip);

                var lArm = anim.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                var lHand = anim.GetBoneTransform(HumanBodyBones.LeftHand);
                var lHip = anim.GetBoneTransform(HumanBodyBones.LeftUpperLeg);
                var lKnee = anim.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
                var rHip = anim.GetBoneTransform(HumanBodyBones.RightUpperLeg);
                var rKnee = anim.GetBoneTransform(HumanBodyBones.RightLowerLeg);
                for (int s = 0; s <= 4; s++)
                {
                    validStopClip.SampleAnimation(footCheckGo, validStopClip.length * (s / 4f));
                    Assert.Less(lHand.position.y, lArm.position.y - 0.15f,
                        $"Braço esquerdo abriu em T-Pose na parada (step {s})! shoulderY={lArm.position.y:F2} handY={lHand.position.y:F2}");
                    float lMidZ = (lHip.position.z + lf.position.z) * 0.5f;
                    float rMidZ = (rHip.position.z + rf.position.z) * 0.5f;
                    Assert.GreaterOrEqual(lKnee.position.z, lMidZ - 0.04f,
                        $"Joelho esquerdo dobrou para trás na parada (step {s})! kneeZ={lKnee.position.z:F2} midZ={lMidZ:F2}");
                    Assert.GreaterOrEqual(rKnee.position.z, rMidZ - 0.04f,
                        $"Joelho direito dobrou para trás na parada (step {s})! kneeZ={rKnee.position.z:F2} midZ={rMidZ:F2}");
                }
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(footCheckGo);
            }

            // 3. EvaluateLocomotionState em rotação 360° usa sempre RunForward ("Running") em qualquer direção
            Assert.AreEqual(HeroMotionState.IdleOrStop, HeroAnimationController.EvaluateLocomotionState(0f, 0f, 0f, 0.5f));
            Assert.AreEqual(HeroMotionState.RunForward, HeroAnimationController.EvaluateLocomotionState(1f, 0f, 0f, 0f, false, false, true));
            Assert.AreEqual(HeroMotionState.RunForward, HeroAnimationController.EvaluateLocomotionState(0f, -1f, 0f, 0f, false, false, true));
            Assert.AreEqual(HeroMotionState.RunForward, HeroAnimationController.EvaluateLocomotionState(-0.7f, 0.7f, 0f, 0f, false, false, true));
            Assert.AreEqual(HeroMotionState.IdleOrStop, HeroAnimationController.EvaluateLocomotionState(0f, 0f, 0f, 14.5f, false));
            Assert.AreEqual(HeroMotionState.IdleOrStop, HeroAnimationController.EvaluateLocomotionState(0f, 0f, 0f, 15.2f, false), "Dança AFK removida: personagem parado deve permanecer apenas em Idle!");
            Assert.AreEqual(HeroMotionState.IdleOrStop, HeroAnimationController.EvaluateLocomotionState(0f, 0f, 0f, 15.2f, true), "Dança AFK removida: personagem feminina parada deve permanecer apenas em Idle!");

            // 4. Instância ao vivo no PlanetSurfaceRenderer persiste entre Rebuilds ao cruzar tiles,
            // mantém os pés exatamente no solo (hy) e não reinicia o PlayableGraph nem treme em degraus pequenos!
            var hostGo = new GameObject("TestSurfaceRendererHost");
            try
            {
                var session = new GameSession(9090);
                var art = new PixelArtGenerator();
                var surfRenderer = hostGo.AddComponent<PlanetSurfaceRenderer>();
                surfRenderer.Initialize(art);

                surfRenderer.Rebuild(session, session.HeroMapTile, session.HeroMapTile, null, null, null);
                var heroGoBefore = surfRenderer.LiveHeroObject;
                var heroAnimBefore = surfRenderer.LiveHeroAnimator;
                Assert.IsNotNull(heroGoBefore);
                Assert.IsNotNull(heroAnimBefore);

                heroAnimBefore.LoadAllClipsFromResources();
                Assert.AreSame(validRunClip, heroAnimBefore.GetLoadedClip(HeroMotionState.RunForward));

                var stopClip = heroAnimBefore.GetLoadedClip(HeroMotionState.RunStopTransition);
                Assert.IsNotNull(stopClip, "masculinocorreepara.fbx deve estar carregado em RunStopTransition");
                Assert.IsTrue(stopClip.isHumanMotion);
                Assert.IsFalse(stopClip.isLooping);
                Assert.LessOrEqual(stopClip.length, 1.15f, "Cauda estática do Blender (31..250) deve estar aparada em masculinocorreepara.fbx");

                var idleClip = heroAnimBefore.GetLoadedClip(HeroMotionState.IdleOrStop);
                Assert.IsNotNull(idleClip);
                Assert.IsTrue(idleClip.isLooping);
                Assert.LessOrEqual(idleClip.length, 6.80f, "Cauda estática do Blender (195..250) deve estar aparada em parado.fbx");

                float expectedHy = surfRenderer.GetWorldSurfaceY(session.ActiveGrid, session.HeroMapTile.X, session.HeroMapTile.Z);
                Assert.AreEqual(expectedHy, heroGoBefore.transform.position.y, 0.01f);

                // Inicia corrida (> MinRunTimeForStopTransition) e verifica preservação de PlayableGraph em degrau leve
                var animComp = heroGoBefore.GetComponentInChildren<Animator>();
                Assert.IsFalse(animComp.applyRootMotion);
                heroAnimBefore.UpdateLocomotion(0f, 1f, expectedHy, 0.15f);
                Assert.AreEqual(HeroMotionState.RunForward, heroAnimBefore.CurrentState);
                heroAnimBefore.UpdateLocomotion(0f, 1f, expectedHy + 0.25f, 0.05f);
                Assert.AreEqual(HeroMotionState.RunForward, heroAnimBefore.CurrentState, "Degrau leve não deve interromper Running por 1 frame!");

                // Soltar input após correr ativa masculinocorreepara (RunStopTransition) com transição fluida para parado (IdleOrStop)!
                heroAnimBefore.UpdateLocomotion(0f, 0f, expectedHy + 0.25f, 0.05f);
                Assert.AreEqual(HeroMotionState.RunStopTransition, heroAnimBefore.CurrentState, "Parar de correr deve ativar masculinocorreepara!");
                Assert.AreEqual("masculinocorreepara", heroAnimBefore.CurrentClipName);

                heroAnimBefore.UpdateLocomotion(0f, 0f, expectedHy + 0.25f, 0.20f);
                Assert.AreEqual(HeroMotionState.RunStopTransition, heroAnimBefore.CurrentState, "Frenagem deve continuar fluida durante o clipe!");

                // Ao finalizar o tempo de frenagem, transiciona suavemente para parado (IdleOrStop)
                heroAnimBefore.UpdateLocomotion(0f, 0f, expectedHy + 0.25f, 0.85f);
                Assert.AreEqual(HeroMotionState.IdleOrStop, heroAnimBefore.CurrentState, "Após concluir masculinocorreepara, deve entrar em parado!");

                // Retomar corrida durante masculinocorreepara cancela frenagem imediatamente sem travar!
                heroAnimBefore.UpdateLocomotion(0f, 1f, expectedHy + 0.25f, 0.20f);
                Assert.AreEqual(HeroMotionState.RunForward, heroAnimBefore.CurrentState);
                heroAnimBefore.UpdateLocomotion(0f, 0f, expectedHy + 0.25f, 0.05f);
                Assert.AreEqual(HeroMotionState.RunStopTransition, heroAnimBefore.CurrentState);
                heroAnimBefore.UpdateLocomotion(1f, 0f, expectedHy + 0.25f, 0.02f);
                Assert.AreEqual(HeroMotionState.RunForward, heroAnimBefore.CurrentState, "Apertar direção durante parada deve voltar instantaneamente para Running!");

                // Avança o herói para outro tile e aciona Rebuild(): o GameObject do herói NÃO deve ser destruído!
                session.HeroMapTile = new TileCoord(session.HeroMapTile.X + 1, session.HeroMapTile.Z);
                session.HeroWorldX += 1f;
                surfRenderer.Rebuild(session, session.HeroMapTile, session.HeroMapTile, null, null, null);
                Assert.AreSame(heroGoBefore, surfRenderer.LiveHeroObject, "Heroi ao vivo deve persistir no Rebuild para o PlayableGraph rodar liso!");
                Assert.AreSame(heroAnimBefore, surfRenderer.LiveHeroAnimator);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void CompactUnifiedHud_DisplaysResourcesWorldClockAndSurvivalBars()
        {
            var canvasGo = new GameObject("TestHeaderCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var session = new GameSession(5511);
                var hud = canvasGo.AddComponent<PlanetDiscover.Presentation.UI.CompactSceneVitalsAndClassBarHud>();
                hud.Initialize(canvasGo.transform, session, null, showSkillSlots: true);

                var hero = session.PlayerSquad[0];
                hero.CurrentHp = Math.Max(1, hero.MaxHp - 25);
                hero.CurrentMp = Math.Max(0, hero.MaxMp - 10);
                session.ResourceMine.AddResource(PlanetResourceType.Metals, 42, session.Inventory);
                session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 33, session.Inventory);
                session.ResourceMine.AddResource(PlanetResourceType.Minerals, 19, session.Inventory);
                session.Clock.SyncWithRealWorldClock = false;
                session.Clock.Day = 4;
                session.Clock.Hour = 14;
                session.Clock.Minute = 35;
                session.Clock.Second = 9;

                hud.Refresh(session);

                Assert.GreaterOrEqual(hud.ResourceChips.Count, 3);
                Assert.IsNotNull(hud.CosmicClockText);
                Assert.IsFalse(string.IsNullOrWhiteSpace(hud.CosmicClockText.text));
                Assert.IsNotNull(hud.ExpBarView);
                Assert.IsNotNull(hud.HungerFillImage);
                Assert.IsNotNull(hud.ThirstFillImage);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }

        [Test]
        public void Pets_FourCompanionsFollowHeroTrail24h_WithAnimationsWheelsAndHover()
        {
            // 1. Matemática pura do rastro e da locomoção
            var trail = new List<Vector3> { new Vector3(0f, 0f, -1f), new Vector3(0f, 0f, -2f), new Vector3(0f, 0f, -3f) };
            var p = PetCompanionController.SampleTrail(trail, Vector3.zero, 1.5f, Vector3.back, out var tan);
            Assert.AreEqual(-1.5f, p.z, 0.001f);
            Assert.AreEqual(1f, tan.z, 0.001f, "Tangente aponta no sentido do movimento do herói");
            var beyond = PetCompanionController.SampleTrail(trail, Vector3.zero, 5f, Vector3.back, out _);
            Assert.AreEqual(-5f, beyond.z, 0.001f, "Rastro curto deve extrapolar para trás");
            var empty = PetCompanionController.SampleTrail(new List<Vector3>(), new Vector3(2f, 0f, 2f), 2f, Vector3.left, out _);
            Assert.AreEqual(0f, empty.x, 0.001f);

            Assert.AreEqual(PetLocomotionState.Idle, PetCompanionController.EvaluateLocomotion(0.05f, 3f));
            Assert.AreEqual(PetLocomotionState.Walk, PetCompanionController.EvaluateLocomotion(1.5f, 3f));
            Assert.AreEqual(PetLocomotionState.Run, PetCompanionController.EvaluateLocomotion(5f, 3f));
            Assert.AreEqual(0f, PetCompanionController.DesiredFollowSpeed(0.05f, 9f));
            Assert.LessOrEqual(PetCompanionController.DesiredFollowSpeed(50f, 9f), 9f);

            // 2. Os 4 modelos e atlas existem; os cães têm Animation Legacy com Idle/Walk/Run
            Assert.AreEqual(4, PetCompanionController.Roster.Length);
            foreach (var def in PetCompanionController.Roster)
            {
                Assert.IsNotNull(Resources.Load<GameObject>(def.ModelResourcePath), $"Modelo do pet {def.Id} ausente");
                Assert.IsNotNull(Resources.Load<Texture2D>(def.AtlasResourcePath), $"Atlas do pet {def.Id} ausente");
            }
            foreach (var dogPath in new[] { "Models/Pets/pet_partoralemao", "Models/Pets/pet_pug" })
            {
                var anim = Resources.Load<GameObject>(dogPath).GetComponentInChildren<Animation>();
                Assert.IsNotNull(anim, $"{dogPath} deve ter componente Animation (Legacy)");
                var names = new HashSet<string>();
                foreach (AnimationState s in anim)
                {
                    string n = s.name;
                    int bar = n.LastIndexOf('|');
                    names.Add(bar >= 0 ? n.Substring(bar + 1) : n);
                }
                foreach (var req in new[] { "Idle", "Walk", "Run", "Sniff" })
                    Assert.IsTrue(names.Contains(req), $"{dogPath} sem clipe {req}");
            }

            // 3. Ao vivo: APENAS 1 Pet equipado por vez! Trocar o item no slot Pet altera os status passivos
            //    e troca imediatamente o pet 3D que anda atrás do herói 24h no mapa mundo!
            var hostGo = new GameObject("TestPetsHost");
            try
            {
                var session = new GameSession(5151);
                var hero = session.PlayerSquad[0];
                Assert.AreEqual("pet_partoralemao", hero.EquippedPetId, "Herói inicia com 1 pet equipado (Pastor Alemão)");
                Assert.IsTrue(session.Inventory.OwnedPetIds.Contains("pet_pug"));
                Assert.IsTrue(session.Inventory.OwnedPetIds.Contains("pet_roundrover"));
                Assert.IsTrue(session.Inventory.OwnedPetIds.Contains("pet_spacesgip"));
                Assert.AreEqual(1, session.Inventory.GetCount("pet_pug"));
                Assert.AreEqual(1, session.Inventory.GetCount("pet_roundrover"));
                Assert.AreEqual(1, session.Inventory.GetCount("pet_spacesgip"));
                Assert.IsFalse(session.Inventory.Stacks.Exists(s => s != null && ItemCatalog.Get(s.ItemId)?.EquipSlot == EquipmentSlot.Pet),
                    "Nenhum pet deve ficar em Inventory.Stacks.");
                Assert.IsFalse(session.Inventory.GridPlacements.Exists(p => p != null && ItemCatalog.Get(p.ItemId)?.EquipSlot == EquipmentSlot.Pet),
                    "Nenhum pet deve ocupar células em Inventory.GridPlacements.");

                var surf = hostGo.AddComponent<PlanetSurfaceRenderer>();
                surf.Initialize(new PixelArtGenerator());
                surf.Rebuild(session, session.HeroMapTile, session.HeroMapTile, null, null, null);

                var pets = surf.PetController;
                Assert.IsNotNull(pets);
                Assert.AreEqual(1, pets.PetCount, "Deve haver apenas 1 pet ativo por vez no mapa!");
                Assert.AreEqual("partoralemao", pets.ActivePetId);

                // Verifica que o Pastor Alemão anda/corre atrás do herói e volta ao Idle
                const float dt = 1f / 30f;
                session.HeroYawDegrees = 0f;
                bool shepherdMoved = false;
                for (int i = 0; i < 90; i++)
                {
                    session.HeroWorldZ += 4.6f * dt;
                    surf.UpdateFreeHeroTransform(session, 0f, 1f, dt);
                    surf.UpdateLiveWorldAnimations(session, dt);
                    var st = pets.GetPetState("partoralemao");
                    if (st == PetLocomotionState.Walk || st == PetLocomotionState.Run) shepherdMoved = true;
                }
                Assert.IsTrue(shepherdMoved, "Pastor Alemão deve andar/correr atrás do herói");

                var heroT = surf.LiveHeroObject.transform;
                Vector3 rel = pets.ActivePetObject.transform.position - heroT.position;
                rel.y = 0f;
                Assert.Less(rel.magnitude, 6f, "Pet ativo não pode ficar para trás demais");
                Assert.Less(Vector3.Dot(rel, heroT.forward), 0.2f, "Pet ativo deve seguir ATRÁS do herói");

                for (int i = 0; i < 120; i++)
                {
                    surf.UpdateFreeHeroTransform(session, 0f, 0f, dt);
                    surf.UpdateLiveWorldAnimations(session, dt);
                }
                var restState = pets.GetPetState("partoralemao");
                Assert.IsTrue(restState == PetLocomotionState.Idle || restState == PetLocomotionState.IdleVariation,
                    "Com o herói parado, o pet deve voltar ao Idle");

                // Troca para Round Rover via EquipmentManager -> ganha DEF/HP passivos, devolve Pastor Alemão ao inventário e troca o modelo 3D (4 rodas)!
                int atkWithDog = hero.EffectiveAtk;
                int defWithDog = hero.EffectiveDef;
                Assert.IsTrue(EquipmentManager.EquipItem(hero, "pet_roundrover", session.Inventory, out _));
                Assert.IsTrue(session.Inventory.OwnedPetIds.Contains("pet_partoralemao"), "Pet anterior deve voltar para OwnedPetIds");
                Assert.AreEqual(1, session.Inventory.GetCount("pet_partoralemao"), "Pet anterior deve voltar para o inventário");
                Assert.IsFalse(session.Inventory.Stacks.Exists(s => s != null && s.ItemId == "pet_partoralemao"),
                    "Pet anterior não deve voltar para Inventory.Stacks.");
                Assert.IsFalse(session.Inventory.GridPlacements.Exists(p => p != null && p.ItemId == "pet_partoralemao"),
                    "Pet anterior não deve ocupar células em Inventory.GridPlacements.");
                Assert.Greater(hero.EffectiveDef, defWithDog, "Round Rover deve conceder mais Defesa passiva");
                Assert.Less(hero.EffectiveAtk, atkWithDog, "Perde o bônus de ATK do Pastor Alemão ao trocar");

                surf.UpdateLiveWorldAnimations(session, dt);
                Assert.AreEqual(1, pets.PetCount, "Ainda deve existir exatamente 1 pet ativo!");
                Assert.AreEqual("roundrover", pets.ActivePetId);
                int wheels = 0;
                foreach (var r in pets.ActivePetObject.GetComponentsInChildren<Renderer>(true))
                    if (r.gameObject.name.IndexOf("Wheel", StringComparison.OrdinalIgnoreCase) >= 0) wheels++;
                Assert.AreEqual(4, wheels, "Round Rover deve ter 4 rodas animáveis");

                // Troca para Nave-Abelha -> ganha MAG/SPD passivos e paira no ar!
                int magWithRover = hero.EffectiveMag;
                int spdWithRover = hero.EffectiveSpeed;
                Assert.IsTrue(EquipmentManager.EquipItem(hero, "pet_spacesgip", session.Inventory, out _));
                Assert.Greater(hero.EffectiveMag, magWithRover, "Nave-Abelha deve dar bônus passivo de Magia");
                Assert.Greater(hero.EffectiveSpeed, spdWithRover, "Nave-Abelha deve dar bônus passivo de Velocidade");
                surf.UpdateLiveWorldAnimations(session, dt);
                Assert.AreEqual(1, pets.PetCount);
                Assert.AreEqual("spacesgip", pets.ActivePetId);
                Assert.Greater(pets.ActivePetObject.transform.position.y, heroT.position.y + 1.4f, "Nave-Abelha deve pairar no ar");

                // Desequipar o pet remove os bônus passivos e retira o pet do mapa (0 pets ativos)
                int spdWithShip = hero.EffectiveSpeed;
                Assert.IsTrue(EquipmentManager.UnequipSlot(hero, EquipmentSlot.Pet, session.Inventory, out _));
                Assert.Less(hero.EffectiveSpeed, spdWithShip, "Desequipar pet deve remover seus status passivos");
                surf.UpdateLiveWorldAnimations(session, dt);
                Assert.AreEqual(0, pets.PetCount, "Sem pet equipado, nenhum pet deve ficar no mapa");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void PetCompanion_UpdateLiveForActor_SpawnsRunningBehindHeroOnEquip_AndHasNoBlockingColliders()
        {
            var hostGo = new GameObject("TestActorPetHost");
            var heroGo = new GameObject("TestActorHero");
            try
            {
                heroGo.transform.position = new Vector3(10f, 1.5f, 10f);
                heroGo.transform.rotation = Quaternion.identity;

                var session = new GameSession(7771);
                var hero = session.PlayerSquad[0];
                // Começa sem pet equipado na cena (ex.: Khar-Dûn / Nave-Mãe)
                Assert.IsTrue(EquipmentManager.UnequipSlot(hero, EquipmentSlot.Pet, session.Inventory, out _));

                var pets = hostGo.AddComponent<PetCompanionController>();
                pets.EnsureRoot(hostGo.transform);
                const float dt = 1f / 30f;

                pets.UpdateLiveForActor(session, heroGo.transform, _ => 1.5f, dt, visible: true, isNight: false);
                Assert.AreEqual(0, pets.PetCount, "Sem pet equipado não deve spawnar nenhum pet.");

                // Equipa Pastor Alemão: deve surgir atrás e já vir correndo até o herói!
                Assert.IsTrue(EquipmentManager.EquipItem(hero, "pet_partoralemao", session.Inventory, out _));
                pets.UpdateLiveForActor(session, heroGo.transform, _ => 1.5f, dt, visible: true, isNight: false);

                Assert.AreEqual(1, pets.PetCount, "Ao equipar o pet ele deve aparecer imediatamente na cena.");
                Assert.AreEqual("partoralemao", pets.ActivePetId);
                Assert.AreEqual(PetLocomotionState.Run, pets.GetPetState("partoralemao"),
                    "Ao equipar em jogo, o pet deve vir correndo de trás até o herói.");

                foreach (var col in pets.ActivePetObject.GetComponentsInChildren<Collider>(true))
                    Assert.IsFalse(col.enabled, "Pet não pode manter Collider ligado bloqueando movimento do herói.");

                float initialDist = Vector3.Distance(
                    new Vector3(pets.ActivePetObject.transform.position.x, 0f, pets.ActivePetObject.transform.position.z),
                    new Vector3(heroGo.transform.position.x, 0f, heroGo.transform.position.z));

                for (int i = 0; i < 60; i++)
                    pets.UpdateLiveForActor(session, heroGo.transform, _ => 1.5f, dt, visible: true, isNight: false);

                float finalDist = Vector3.Distance(
                    new Vector3(pets.ActivePetObject.transform.position.x, 0f, pets.ActivePetObject.transform.position.z),
                    new Vector3(heroGo.transform.position.x, 0f, heroGo.transform.position.z));
                Assert.Less(finalDist, initialDist - 2.0f, "Pet deve correr para perto atrás do herói.");
                Assert.Less(Vector3.Dot(pets.ActivePetObject.transform.position - heroGo.transform.position, heroGo.transform.forward), 0.1f,
                    "Pet deve parar posicionado ATRÁS do herói.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(heroGo);
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void CosmicStarMap_FiveZoomPhases_11PlanetModels_AndKeplerianOrbits_Work()
        {
            // 1. Todos os 11 modelos 3D de planetas + 11 atlas de textura existem em Resources
            for (int i = 1; i <= 11; i++)
            {
                Assert.IsNotNull(Resources.Load<GameObject>($"Models/Planets/planet_{i}"), $"planet_{i}.fbx ausente");
                Assert.IsNotNull(Resources.Load<Texture2D>($"Textures/Planets/planet_{i}_tex"), $"planet_{i}_tex.png ausente");
            }

            // 2. 3ª Lei de Kepler: planeta mais próximo do Sol gira mais rápido que planeta distante
            float innerOmega = StarMapRenderer.ComputeKeplerianAngularSpeed(8f);
            float outerOmega = StarMapRenderer.ComputeKeplerianAngularSpeed(32f);
            Assert.Greater(innerOmega, outerOmega * 4f, "Planeta interno deve orbitar significativamente mais rápido (Kepler)");

            // 3. Mapeamento das 5 Fases de Zoom-Out
            Assert.AreEqual(CosmicZoomPhase.Phase1_LocalSolarSystem, StarMapRenderer.EvaluatePhaseFromZoomDistance(38f));
            Assert.AreEqual(CosmicZoomPhase.Phase2_NeighborSolarSystems, StarMapRenderer.EvaluatePhaseFromZoomDistance(96f));
            Assert.AreEqual(CosmicZoomPhase.Phase3_GalaxyCluster, StarMapRenderer.EvaluatePhaseFromZoomDistance(178f));
            Assert.AreEqual(CosmicZoomPhase.Phase4_UniversalQuadrant, StarMapRenderer.EvaluatePhaseFromZoomDistance(285f));
            Assert.AreEqual(CosmicZoomPhase.Phase5_FullUniverseMystery, StarMapRenderer.EvaluatePhaseFromZoomDistance(420f));

            // 4. Instanciação do Mapa Cósmico 5-Fases + verificação de movimento orbital + Fase 5 oculta (só a luz do Grande Sol Universal)
            var hostGo = new GameObject("TestCosmicMapHost");
            try
            {
                var session = new GameSession(7742);
                var starMap = hostGo.AddComponent<StarMapRenderer>();
                starMap.Initialize(new PixelArtGenerator());
                starMap.SetVisible(true);
                starMap.BuildOrRefresh(session.Galaxy, "planet_terra_verde");

                Assert.GreaterOrEqual(starMap.OrbitingBodyCount, 30, "Mapa cósmico deve ter dezenas de planetas, sistemas solares e galáxias em órbita");

                var p1Root = hostGo.transform.Find("StarMapRoot/Phase1_LocalSolarSystem");
                var p2Root = hostGo.transform.Find("StarMapRoot/Phase2_NeighborSolarSystems");
                var p5Root = hostGo.transform.Find("StarMapRoot/Phase5_FullUniverseMystery");
                Assert.IsNotNull(p1Root);
                Assert.IsNotNull(p2Root);
                Assert.IsNotNull(p5Root);

                // Fase 1: Sistema Solar Local ativo, Fase 5 oculta
                starMap.SetZoomDistance(StarMapRenderer.Phase1CameraDistance);
                Assert.IsTrue(p1Root.gameObject.activeSelf);
                Assert.IsFalse(p5Root.gameObject.activeSelf);

                // Verifica movimento real em órbita ao avançar o tempo
                var terraPivot = p1Root.Find("Planet_Terra Nova_OrbitPivot");
                Assert.IsNotNull(terraPivot);
                Vector3 posBefore = terraPivot.localPosition;
                starMap.StepAllOrbits(2.0f);
                Assert.Greater(Vector3.Distance(posBefore, terraPivot.localPosition), 0.1f, "Planeta deve se mover em órbita ao redor do Sol");

                // Fase 2: Sistemas Solares Vizinhos + Grande Sol Galáctico ativos
                starMap.SetZoomDistance(StarMapRenderer.Phase2CameraDistance);
                Assert.IsTrue(p2Root.gameObject.activeSelf);

                // Fase 5: Universo Completo Oculto — TUDO oculto exceto a Luz do Grande Sol Universal!
                starMap.SetZoomDistance(StarMapRenderer.Phase5CameraDistance);
                Assert.AreEqual(CosmicZoomPhase.Phase5_FullUniverseMystery, starMap.CurrentPhase);
                Assert.IsFalse(p1Root.gameObject.activeSelf);
                Assert.IsFalse(p2Root.gameObject.activeSelf);
                Assert.IsTrue(p5Root.gameObject.activeSelf);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(hostGo);
            }
        }

        [Test]
        public void HudHeaderSnapshot_PercentAndCompactUnifiedHudResources_Work()
        {
            var session = new GameSession(4242);
            var hero = session.PlayerSquad[0];
            hero.CurrentHp = hero.MaxHp;
            hero.CurrentMp = hero.MaxMp;
            session.ResourceMine.Metals = 77;
            session.ResourceMine.OrganicMatter = 55;
            session.ResourceMine.Minerals = 33;

            var snap = session.GetHudHeaderSnapshot();
            Assert.AreEqual(100, snap.HpPercentInt);
            Assert.AreEqual(100, snap.MpPercentInt);
            Assert.AreEqual(hero.MaxHp, snap.HpCurrent);
            Assert.AreEqual(hero.MaxMp, snap.MpCurrent);
            Assert.AreEqual(77, snap.Metals);
            Assert.AreEqual(55, snap.OrganicMatter);
            Assert.AreEqual(33, snap.Minerals);

            hero.CurrentHp = hero.MaxHp / 2;
            hero.CurrentMp = hero.MaxMp / 4;
            var halfSnap = session.GetHudHeaderSnapshot();
            Assert.LessOrEqual(halfSnap.HpPercentInt, 55);
            Assert.LessOrEqual(halfSnap.MpPercentInt, 30);

            var canvasGo = new GameObject("TestCompactHudCanvas", typeof(RectTransform), typeof(Canvas));
            try
            {
                var compact = canvasGo.AddComponent<PlanetDiscover.Presentation.UI.CompactSceneVitalsAndClassBarHud>();
                compact.Initialize(canvasGo.transform, session, null, showSkillSlots: true);
                compact.Refresh(session);

                Assert.GreaterOrEqual(compact.ResourceChips.Count, 3);
                Assert.IsNotNull(compact.ExpBarView);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(canvasGo);
            }
        }
    }
}
