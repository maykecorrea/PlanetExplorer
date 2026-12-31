using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests
{
    /// <summary>
    /// Suite EditMode final de integracao completa:
    /// - Roundtrip Save/Load + ResetCampaignIdentityForNewGame dos 6 novos campos de meta-progresso;
    /// - GameProfileSummaryBuilder.TryBuildFromRaw lendo LocationLabel (e SecretPlanetAetherUnlocked);
    /// - 6 cenas secretas dedicadas (incl. Scene_Secret_TalassaGelada / cosmos_planet_18), 10 planetas cosmos extras nao-secretos (12 com 2 waypoints) e paridade exata ComputeBattleRewards + fundacao + escaramuca;
    /// - SquadBattleSim.SetUnitAutocast / ToggleSiege / OrderUnitCast;
    /// - SquadSmartCommand.Issue checando dominio Ground/Air/Cosmic;
    /// - BarracksAndFleetSystem.CanConstructBuildingsOnPlanet multi-colonia;
    /// - BaseUpgradeManager.GetUpgradeModuleForBuilding + BaseBuildZone.Expanded + ExpandedDefenses;
    /// - SquadTechTreeAndCounterRules (Spell/Divine, OrganicPerMin, Upkeep);
    /// - Integridade 100% em disco de PortraitPath/IconKey/ThumbnailPath, 14+4 icon_mod_*, 12 Ground_* PBR e 157/157 metas Sprite (textureType: 8).
    /// </summary>
    public class BaseAndRtsFullCompletionTests
    {
        private static readonly string[] SecretFiveRtsIds =
        {
            "cosmos_planet_14",
            "cosmos_planet_17",
            "cosmos_planet_18",
            "cosmos_planet_19",
            "cosmos_planet_25"
        };

        private static readonly (string PlanetId, string SceneName)[] AllSixSecretScenes =
        {
            (SecretPlanetSceneCatalog.SanctuaryPlanetId, SecretPlanetSceneCatalog.SanctuarySceneName),
            (SecretPlanetSceneCatalog.ObsidianOrbPlanetId, SecretPlanetSceneCatalog.ObsidianOrbSceneName),
            (SecretPlanetSceneCatalog.NebulaDraconisPlanetId, SecretPlanetSceneCatalog.NebulaDraconisSceneName),
            (SecretPlanetSceneCatalog.TalassaGeladaPlanetId, SecretPlanetSceneCatalog.TalassaGeladaSceneName),
            (SecretPlanetSceneCatalog.EtherForgePlanetId, SecretPlanetSceneCatalog.EtherForgeSceneName),
            (SecretPlanetSceneCatalog.ThroneOfStarsPlanetId, SecretPlanetSceneCatalog.ThroneOfStarsSceneName)
        };

        private static string GetResourcesRoot()
        {
            string cwd = Directory.GetCurrentDirectory();
            string candidate = Path.Combine(cwd, "Game", "Assets", "Resources");
            if (Directory.Exists(candidate)) return candidate;
            candidate = Path.Combine(cwd, "Assets", "Resources");
            if (Directory.Exists(candidate)) return candidate;
            throw new DirectoryNotFoundException("Pasta Game/Assets/Resources nao encontrada a partir de: " + cwd);
        }

        private static string GetScenesRoot(string resourcesRoot)
        {
            string scenesRoot = Path.GetFullPath(Path.Combine(resourcesRoot, "..", "Scenes"));
            if (Directory.Exists(scenesRoot)) return scenesRoot;
            throw new DirectoryNotFoundException("Pasta Game/Assets/Scenes nao encontrada a partir de: " + resourcesRoot);
        }

        private static bool ResourceTextureExists(string resRoot, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return false;
            string clean = relativePath.Trim().TrimStart('/').Replace('\\', '/');
            string[] exts = { "", ".png", ".jpg", ".jpeg" };
            foreach (var ext in exts)
            {
                if (File.Exists(Path.Combine(resRoot, clean + ext)))
                    return true;
            }
            return false;
        }

        private static SquadBattleSim CreateEmptySim(int size = 48)
        {
            var sim = new SquadBattleSim(size, size);
            sim.FogEnabled = false;
            return sim;
        }

        [Test]
        public void SaveLoadRoundtrip_AndResetCampaign_CoversAllSixNewMetaFields()
        {
            var session = new GameSession(galaxySeed: 42);
            session.CurrentSaveLocationLabel = "Orbe de Obsidiana";
            session.RestoreCosmicMapMinigameProgress(GameSession.CosmicMapMinigameRequiredPieces, true);

            Assert.IsTrue(session.MarkSecretPlanetRelicClaimed("cosmos_planet_14"));
            Assert.IsFalse(session.MarkSecretPlanetRelicClaimed("cosmos_planet_14"));
            Assert.IsTrue(session.MarkSecretPlanetGuardianDefeated("cosmos_planet_17"));
            Assert.IsTrue(session.MarkArchonGeneralDefeated("gen_archon_kralox"));
            session.MarkArchonBaseVisited();
            Assert.IsTrue(session.MarkStarMapSecretDiscovered("cosmos_planet_19"));
            session.SetPreferredWavePreset("AirSuperiority");

            var repo = new LocalJsonSaveRepository(Path.GetTempPath());
            string json = repo.SerializeToJson(session);
            Assert.IsFalse(string.IsNullOrWhiteSpace(json));

            var loaded = new GameSession(galaxySeed: 99);
            repo.DeserializeFromJson(loaded, json);

            Assert.IsTrue(loaded.HasClaimedSecretPlanetRelic("cosmos_planet_14"));
            Assert.IsTrue(loaded.IsSecretPlanetGuardianDefeated("cosmos_planet_17"));
            Assert.IsTrue(loaded.IsArchonGeneralDefeated("gen_archon_kralox"));
            Assert.IsTrue(loaded.ArchonBaseVisited);
            Assert.IsTrue(loaded.HasDiscoveredStarMapSecret("cosmos_planet_19"));
            Assert.AreEqual("AirSuperiority", loaded.PreferredWavePreset);

            loaded.ConfigureNewGameHero("NovaCampanha", false);

            Assert.IsFalse(loaded.HasClaimedSecretPlanetRelic("cosmos_planet_14"));
            Assert.IsFalse(loaded.IsSecretPlanetGuardianDefeated("cosmos_planet_17"));
            Assert.IsFalse(loaded.IsArchonGeneralDefeated("gen_archon_kralox"));
            Assert.IsFalse(loaded.ArchonBaseVisited);
            Assert.IsFalse(loaded.HasDiscoveredStarMapSecret("cosmos_planet_19"));
            Assert.AreEqual("Balanced", loaded.PreferredWavePreset);
        }

        [Test]
        public void GameProfileDashboardSync_TryBuildFromRaw_ReadsLocationLabelAndSecretAether()
        {
            var session = new GameSession(galaxySeed: 7);
            session.CurrentSaveLocationLabel = "Santuario do Eter";
            session.RestoreCosmicMapMinigameProgress(GameSession.CosmicMapMinigameRequiredPieces, true);
            var repo = new LocalJsonSaveRepository(Path.GetTempPath());
            string rawJson = repo.SerializeToJson(session);

            var payload = GameProfileSummaryBuilder.TryBuildFromRaw(rawJson, "save_slot_1", meta: null);
            Assert.IsNotNull(payload);
            Assert.AreEqual("Santuario do Eter", payload.locationLabel);
            Assert.IsTrue(payload.secretPlanetAetherUnlocked);
        }

        [Test]
        public void StartAndCompletePlanetaryConquestBattle_CoversAllSixSecretScenes_ExtraCosmos_AndExactRewards()
        {
            string scenesRoot = GetScenesRoot(GetResourcesRoot());
            var allSecrets = SecretPlanetSceneCatalog.GetAll();
            Assert.AreEqual(6, SecretPlanetSceneCatalog.SecretPlanetCount);
            Assert.AreEqual(6, allSecrets.Count, "SecretPlanetSceneCatalog deve expor exatamente 6 cenas secretas dedicadas.");

            var secretIdSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in AllSixSecretScenes)
            {
                Assert.IsTrue(secretIdSet.Add(entry.PlanetId), $"ID secreto duplicado: {entry.PlanetId}");
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(entry.PlanetId, out var spec), $"Spec ausente para {entry.PlanetId}");
                Assert.AreEqual(entry.SceneName, spec.SceneName, $"Cena divergente para {entry.PlanetId}");
                string scenePath = Path.Combine(scenesRoot, entry.SceneName + ".unity");
                Assert.IsTrue(File.Exists(scenePath), $"Cena secreta ausente em disco: {entry.SceneName}.unity");
                Assert.IsTrue(File.Exists(scenePath + ".meta"), $"Meta de cena secreta ausente: {entry.SceneName}.unity.meta");
            }

            var session = new GameSession(galaxySeed: 123);
            Assert.AreEqual(11, session.Galaxy.Planets.Count, "Galaxy deve manter 11 planetas principais em campanha nova.");

            // 10 planetas extras nao-secretos do Cosmos + 2 waypoints orbitais de historia = 12 entradas
            Assert.AreEqual(10, StarGalaxySystem.ExtraCosmosConquestPlanetIds.Length,
                "Devem existir exatamente 10 planetas cosmos extras nao-secretos.");
            Assert.AreEqual(2, StarGalaxySystem.StoryWaypointPlanetIds.Length,
                "Devem existir exatamente 2 waypoints orbitais de historia.");
            Assert.AreEqual(12, session.Galaxy.ExtraConquestAndWaypointPlanets.Count,
                "ExtraConquestAndWaypointPlanets deve conter exatamente 12 entradas (10 cosmos nao-secretos + 2 waypoints).");
            foreach (var extraId in StarGalaxySystem.ExtraCosmosConquestPlanetIds)
            {
                Assert.IsFalse(secretIdSet.Contains(extraId), $"Planeta secreto nao deve aparecer nos 10 extras nao-secretos: {extraId}");
                Assert.IsNotNull(session.Galaxy.GetPlanetOrSecret(extraId), $"GetPlanetOrSecret falhou para extra cosmos {extraId}");
            }
            foreach (var wpId in StarGalaxySystem.StoryWaypointPlanetIds)
            {
                Assert.IsFalse(secretIdSet.Contains(wpId), $"Planeta secreto nao deve colidir com waypoint: {wpId}");
                Assert.IsNotNull(session.Galaxy.GetPlanetOrSecret(wpId), $"GetPlanetOrSecret falhou para waypoint {wpId}");
            }

            // Santuario do Eter nao suporta conquista RTS nem fundacao de colonia
            var aetherNode = session.Galaxy.GetPlanetOrSecret(SecretPlanetSceneCatalog.SanctuaryPlanetId);
            Assert.IsNotNull(aetherNode, "GetPlanetOrSecret falhou para planet_secret_aether.");
            Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetSceneCatalog.SanctuaryPlanetId, out var aetherSpec));
            Assert.IsFalse(aetherSpec.SupportsPlanetaryConquestRts);
            Assert.IsFalse(session.StartPlanetaryConquestBattle(SecretPlanetSceneCatalog.SanctuaryPlanetId, devOverride: true).Ok);
            Assert.IsFalse(session.CompletePlanetaryConquestBattle(SecretPlanetSceneCatalog.SanctuaryPlanetId, victory: true, autoFoundBase: true).Ok);

            // Talassa Gelada (cosmos_planet_18) deve estar tipado como Glacial nv.48
            var talassaNode = session.Galaxy.GetPlanetOrSecret(SecretPlanetSceneCatalog.TalassaGeladaPlanetId);
            Assert.IsNotNull(talassaNode);
            Assert.AreEqual(PlanetBiome.Glacial, talassaNode.Biome);
            Assert.AreEqual(48, talassaNode.RequiredMinLevel);

            foreach (var planetId in SecretFiveRtsIds)
            {
                var node = session.Galaxy.GetPlanetOrSecret(planetId);
                Assert.IsNotNull(node, $"GetPlanetOrSecret falhou para {planetId}");
                Assert.IsTrue(SecretPlanetSceneCatalog.TryGetByPlanetId(planetId, out var spec));
                Assert.IsTrue(spec.SupportsPlanetaryConquestRts, $"{planetId} deve suportar Conquista RTS.");

                bool expectFirstBase = !session.PlanetConquest.HasFirstBase;
                int goldBefore = session.Inventory.Gold;
                int dustBefore = session.CrystalDust;
                int metalsBefore = session.ResourceMine.Metals;
                int mineralsBefore = session.ResourceMine.Minerals;
                int organicBefore = session.ResourceMine.OrganicMatter;

                var startRes = session.StartPlanetaryConquestBattle(planetId, devOverride: true);
                Assert.IsTrue(startRes.Ok, $"StartPlanetaryConquestBattle falhou para {planetId}: {startRes.Message}");

                var completeRes = session.CompletePlanetaryConquestBattle(planetId, victory: true, autoFoundBase: true);
                Assert.IsTrue(completeRes.Ok, $"CompletePlanetaryConquestBattle falhou para {planetId}: {completeRes.Message}");
                Assert.IsTrue(session.PlanetConquest.IsPlanetConquered(planetId));
                Assert.IsTrue(session.PlanetConquest.GetRecord(planetId).GroundBattleWon);

                var expectedBattle = PlanetConquestManager.ComputeBattleRewards(node.Rarity, node.DangerLevel, won: true);
                int rarityBonus = PlanetConquestManager.GetRarityMultiplier(node.Rarity);
                int expectedSov = expectedBattle.Sovereigns + (expectFirstBase ? 500 : 350) + rarityBonus * 220 + node.DangerLevel * 90;
                int expectedMet = expectedBattle.Metals + 16 + rarityBonus * 10;
                int expectedMin = expectedBattle.Minerals + 14 + rarityBonus * 8;
                int expectedOrg = expectedBattle.Organic + 12 + rarityBonus * 8;
                int expectedDust = expectedBattle.CrystalDust + 45 + rarityBonus * 30;

                Assert.AreEqual(expectedSov, session.Inventory.Gold - goldBefore, $"Recompensa SOB exata divergente em {planetId}");
                Assert.AreEqual(expectedDust, session.CrystalDust - dustBefore, $"Recompensa Po exata divergente em {planetId}");
                Assert.AreEqual(expectedMet, session.ResourceMine.Metals - metalsBefore, $"Recompensa Metais exata divergente em {planetId}");
                Assert.AreEqual(expectedMin, session.ResourceMine.Minerals - mineralsBefore, $"Recompensa Minerais exata divergente em {planetId}");
                Assert.AreEqual(expectedOrg, session.ResourceMine.OrganicMatter - organicBefore, $"Recompensa Organicos exata divergente em {planetId}");
            }

            // Vitoria repetida em planeta ja conquistado (anti-farm 0.20x exato)
            {
                int goldBefore = session.Inventory.Gold;
                int dustBefore = session.CrystalDust;
                int metalsBefore = session.ResourceMine.Metals;
                int mineralsBefore = session.ResourceMine.Minerals;
                int organicBefore = session.ResourceMine.OrganicMatter;

                var repeatRes = session.CompletePlanetaryConquestBattle(SecretPlanetSceneCatalog.TalassaGeladaPlanetId, victory: true, autoFoundBase: false);
                Assert.IsTrue(repeatRes.Ok, repeatRes.Message);
                Assert.IsTrue(session.LastConquestWasRepeatSkirmish);

                var skirmish = PlanetConquestManager.ComputeRepeatSkirmishRewards(talassaNode.Rarity, talassaNode.DangerLevel);
                Assert.AreEqual(144, skirmish.Sovereigns);
                Assert.AreEqual(19, skirmish.CrystalDust);
                Assert.AreEqual(4, skirmish.Metals);
                Assert.AreEqual(4, skirmish.Minerals);
                Assert.AreEqual(3, skirmish.Organic);

                Assert.AreEqual(skirmish.Sovereigns, session.Inventory.Gold - goldBefore);
                Assert.AreEqual(skirmish.CrystalDust, session.CrystalDust - dustBefore);
                Assert.AreEqual(skirmish.Metals, session.ResourceMine.Metals - metalsBefore);
                Assert.AreEqual(skirmish.Minerals, session.ResourceMine.Minerals - mineralsBefore);
                Assert.AreEqual(skirmish.Organic, session.ResourceMine.OrganicMatter - organicBefore);
            }

            // Paridade exata com Server/planet_conquest.mjs computeBattleRewards
            var win = PlanetConquestManager.ComputeBattleRewards(PlanetRarity.Common, 1, true, 24, 3, 2, 35);
            Assert.AreEqual(180 + 120 + 96 + 105 + 240, win.Sovereigns);
            Assert.AreEqual(10 + 6 + 3 + 8, win.Metals);
            Assert.AreEqual(8 + 5 + 9 + 6, win.Minerals);
            Assert.AreEqual(6 + 4 + 3, win.Organic);
            Assert.AreEqual(25 + 20 + 10 + 50, win.CrystalDust);

            var loss = PlanetConquestManager.ComputeBattleRewards(PlanetRarity.Legendary, 4, false, 180);
            Assert.AreEqual(160 + 60, loss.Sovereigns);
            Assert.AreEqual(2, loss.Metals);
            Assert.AreEqual(2, loss.Minerals);
            Assert.AreEqual(1, loss.Organic);
            Assert.AreEqual(5, loss.CrystalDust);
        }

        [Test]
        public void SquadBattleSim_SupportsSetUnitAutocast_ToggleSiege_AndOrderUnitCast()
        {
            var sim = CreateEmptySim();
            var ab = new SquadAbilityDef
            {
                SkillId = "test_bolt",
                NamePt = "Raio",
                Kind = SquadAbilityKind.Damage,
                Power = 40,
                Range = 10f,
                ManaCost = 0,
                Cooldown = 2f,
                AutocastEnabled = false
            };
            var siegeAb = new SquadAbilityDef
            {
                SkillId = "test_siege",
                NamePt = "Cerco",
                Kind = SquadAbilityKind.SiegeToggle,
                Cooldown = 1f,
                AutocastEnabled = false
            };
            var def = new SquadUnitDef
            {
                Id = "test_tank_unit",
                Faction = SquadFaction.Expedition,
                MaxHp = 400,
                MaxMana = 100,
                Damage = 25,
                AttackRange = 5f,
                SightRange = 12f,
                AttackCooldown = 1f,
                Radius = 0.6f,
                MoveSpeed = 4f,
                UnitAbilities = new[] { ab, siegeAb }
            };

            var wrap = new SquadHeroDef { HeroId = def.Id, ClassId = def.Id, Faction = SquadFaction.Expedition, Body = def };
            var unit = sim.SpawnHero(wrap, new Vec2(10f, 10f));
            unit.Kind = SquadEntityKind.Unit;
            unit.Hero = null;

            var enemyDef = new SquadUnitDef
            {
                Id = "test_target",
                Faction = SquadFaction.Void,
                MaxHp = 500,
                Damage = 1,
                AttackRange = 1f,
                SightRange = 8f,
                Radius = 0.6f
            };
            var enemy = sim.SpawnHero(new SquadHeroDef { HeroId = enemyDef.Id, ClassId = enemyDef.Id, Faction = SquadFaction.Void, Body = enemyDef }, new Vec2(15f, 10f));
            enemy.Kind = SquadEntityKind.Unit;
            enemy.Hero = null;

            Assert.IsTrue(sim.SetUnitAutocast(unit.Id, 0, true));
            Assert.IsTrue(unit.AbilityAutocast[0]);
            Assert.IsTrue(sim.SetUnitAutocast(unit.Id, 0, false));
            Assert.IsFalse(unit.AbilityAutocast[0]);

            Assert.AreEqual(SquadCommandResult.Ok, sim.ToggleSiege(unit.Id));
            Assert.IsTrue(unit.SiegeModeActive);
            Assert.AreEqual(SquadCommandResult.NotReady, sim.ToggleSiege(unit.Id));
            int siegeCooldownTicks = (int)Math.Ceiling(SquadBattleSim.SiegeToggleMinCooldownSeconds / SquadBattleSim.FixedStep) + 2;
            for (int i = 0; i < siegeCooldownTicks; i++) sim.Tick(SquadBattleSim.FixedStep);
            Assert.AreEqual(SquadCommandResult.Ok, sim.ToggleSiege(unit.Id));
            Assert.IsFalse(unit.SiegeModeActive);

            float hpBefore = enemy.Hp;
            Assert.AreEqual(SquadCommandResult.Ok, sim.OrderUnitCast(unit.Id, 0, enemy.Id, enemy.Pos));
            for (int i = 0; i < 20; i++) sim.Tick(SquadBattleSim.FixedStep);
            Assert.Less(enemy.Hp, hpBefore, "OrderUnitCast deve executar a habilidade de unidade nao-heroi.");
        }

        [Test]
        public void SquadSmartCommand_RespectsDomain_GroundCannotAttackAirOrCosmic()
        {
            var sim = CreateEmptySim();
            var groundDef = new SquadUnitDef
            {
                Id = "test_ground_melee",
                Faction = SquadFaction.Expedition,
                MaxHp = 300,
                Damage = 20,
                AttackRange = 1.6f,
                CanTargetAir = false,
                CanTargetGround = true,
                TargetLayers = SquadAltitudeLayer.Ground,
                AltitudeLayer = SquadAltitudeLayer.Ground,
                Radius = 0.5f,
                MoveSpeed = 4f
            };
            var cosmicDef = new SquadUnitDef
            {
                Id = "test_cosmic_ship",
                Faction = SquadFaction.Void,
                MaxHp = 400,
                Damage = 10,
                AttackRange = 6f,
                IsFlying = true,
                AltitudeLayer = SquadAltitudeLayer.Cosmic,
                Radius = 0.8f
            };
            var ground = sim.SpawnHero(new SquadHeroDef { HeroId = groundDef.Id, ClassId = groundDef.Id, Faction = SquadFaction.Expedition, Body = groundDef }, new Vec2(8f, 8f));
            ground.Kind = SquadEntityKind.Unit;
            ground.Hero = null;
            var cosmic = sim.SpawnHero(new SquadHeroDef { HeroId = cosmicDef.Id, ClassId = cosmicDef.Id, Faction = SquadFaction.Void, Body = cosmicDef }, new Vec2(12f, 8f));
            cosmic.Kind = SquadEntityKind.Unit;
            cosmic.Hero = null;

            var issued = SquadSmartCommand.Issue(sim, new[] { ground.Id }, SquadFaction.Expedition, cosmic.Pos, cosmic.Id, false);
            Assert.AreNotEqual(SquadOrderType.Attack, issued, "Unidade terrestre nao deve emitir Attack contra alvo Cosmic inatingivel.");
        }

        [Test]
        public void MultiColonyConstruction_AndBaseUpgradeSystemMapping_AndExpandedCatalog()
        {
            Assert.IsTrue(BarracksAndFleetSystem.CanConstructBuildingsOnPlanet("planet_terra_verde"));
            Assert.IsFalse(BarracksAndFleetSystem.CanConstructBuildingsOnPlanet("planet_oceania"));

            var galaxy = new StarGalaxySystem(55);
            var conquest = new PlanetConquestManager();
            conquest.EnsureInitializedForGalaxy(galaxy);
            var oceania = galaxy.GetPlanet("planet_oceania");
            Assert.IsNotNull(oceania);
            Assert.IsFalse(BarracksAndFleetSystem.CanConstructBuildingsOnPlanet("planet_oceania", conquest));

            Assert.IsTrue(conquest.MarkOrbitalPhaseCleared("planet_oceania", galaxy, out _));
            Assert.IsTrue(conquest.BeginGroundConquestBattle(oceania, 99, devOverride: true, out _));
            Assert.IsTrue(conquest.MarkGroundConquestBattleWon(oceania, out _));
            Assert.IsTrue(conquest.CompleteMothershipLanding(oceania, 0, 0, out _, out _));
            Assert.IsTrue(BarracksAndFleetSystem.CanConstructBuildingsOnPlanet("planet_oceania", conquest));

            Assert.AreEqual(BaseModuleType.Silo, BaseUpgradeManager.GetUpgradeModuleForBuilding("planetary_mine"));
            Assert.AreEqual(BaseModuleType.Barn, BaseUpgradeManager.GetUpgradeModuleForBuilding("barn_building"));
            Assert.AreEqual(BaseModuleType.ArmoryLab, BaseUpgradeManager.GetUpgradeModuleForBuilding("barracks_factory"));
            Assert.AreEqual(BaseModuleType.WarpDock, BaseUpgradeManager.GetUpgradeModuleForBuilding("starship_pad"));
            Assert.IsNotNull(BaseUpgradeManager.GetUpgradeModuleForBuilding("anu_defense_turret"));
            Assert.AreEqual(-24, BaseBuildZone.Expanded.MinX);
            Assert.AreEqual(24, BaseBuildZone.Expanded.MaxX);
            Assert.AreEqual(7, BaseBuildingCatalog.ExpandedDefenses.Count);
            Assert.AreEqual(14, BaseBuildingCatalog.AllIncludingDefenses().Count);
        }

        [Test]
        public void TechTreeAndCounterRules_CoverSpellDivineOrganicAndUpkeep()
        {
            StringAssert.Contains("habilidade", SquadTechTreeAndCounterRules.AttackCounterSummaryPt(SquadAttackType.Spell));
            StringAssert.Contains("Divina", SquadTechTreeAndCounterRules.ArmorStrengthSummaryPt(SquadArmorType.Divine));

            var sim = CreateEmptySim();
            sim.UpkeepEnabled = true;
            var econLow = SquadTechTreeAndCounterRules.ComputeEconomy(sim, SquadFaction.Expedition);
            Assert.AreEqual(0, econLow.UpkeepBandIndex);
            Assert.AreEqual("0-50", econLow.UpkeepBandLabel);
            Assert.GreaterOrEqual(econLow.OrganicPerMin, 0);
            Assert.AreEqual(1.0f, econLow.UpkeepMultiplier, 0.001f);
            Assert.AreEqual(1, SquadTechTreeAndCounterRules.UpkeepBandIndexFor(65, true));
            Assert.AreEqual(2, SquadTechTreeAndCounterRules.UpkeepBandIndexFor(95, true));
        }

        [Test]
        public void AllCatalogPortraits_AndFourteenIconMods_AndArconteEterCard_ExistOnDisk()
        {
            string resRoot = GetResourcesRoot();

            string[] modIcons =
            {
                "anu_forge", "anu_astral_lyceum", "anu_supply_pylon", "anu_astral_shrine", "anu_relay_beacon", "anu_spire_tower",
                "archon_barracks", "archon_altar", "archon_obelisk", "archon_pylon", "archon_tower", "archon_monster_pit",
                "archon_shipyard", "archon_extractor"
            };
            foreach (var mod in modIcons)
            {
                Assert.IsTrue(File.Exists(Path.Combine(resRoot, $"Textures/UI/PlanetaryConquest/Modules/icon_mod_{mod}.png")),
                    $"icon_mod_{mod}.png ausente em disco.");
            }
            Assert.IsTrue(File.Exists(Path.Combine(resRoot, "Textures/UI/Professions/Cards/card_hero_arconte_eter.png")));

            var missing = new List<string>();
            void Check(string owner, string path)
            {
                if (string.IsNullOrWhiteSpace(path)) { missing.Add($"{owner}: <vazio>"); return; }
                if (!ResourceTextureExists(resRoot, path)) missing.Add($"{owner}: {path}");
            }

            foreach (var u in SquadCatalog.AllUnits)
            {
                if (!string.IsNullOrWhiteSpace(u.PortraitPath)) Check("Unit:" + u.Id, u.PortraitPath);
                if (!string.IsNullOrWhiteSpace(u.IconKey)) Check("UnitIcon:" + u.Id, u.IconKey);
            }
            foreach (var b in SquadCatalog.AllBuildings)
            {
                if (!string.IsNullOrWhiteSpace(b.ThumbnailPath)) Check("Bld:" + b.Id, b.ThumbnailPath);
                if (!string.IsNullOrWhiteSpace(b.IconKey)) Check("BldIcon:" + b.Id, b.IconKey);
            }
            Assert.IsEmpty(missing, "Texturas ausentes em disco:\n" + string.Join("\n", missing.Take(25)));
        }

        [Test]
        public void GroundPbrTextures_DefenseThumbnails_AndPlanetaryConquestSpriteMetas_AreComplete()
        {
            string resRoot = GetResourcesRoot();

            // 1. 12 texturas PBR de terreno (6 layouts x albedo + _normal.png) + .meta
            string groundDir = Path.Combine(resRoot, "Textures", "SquadBattle");
            Assert.IsTrue(Directory.Exists(groundDir), $"Pasta ausente: {groundDir}");
            string[] layouts = Enum.GetNames(typeof(SquadTheaterLayoutKind));
            Assert.AreEqual(6, layouts.Length, "Esperados 6 layouts em SquadTheaterLayoutKind.");

            var missingGround = new List<string>();
            foreach (var layout in layouts)
            {
                foreach (var suffix in new[] { ".png", "_normal.png" })
                {
                    string file = Path.Combine(groundDir, $"Ground_{layout}{suffix}");
                    if (!File.Exists(file) || new FileInfo(file).Length == 0)
                        missingGround.Add(Path.GetFileName(file));
                    if (!File.Exists(file + ".meta"))
                        missingGround.Add(Path.GetFileName(file) + ".meta");
                }
            }
            Assert.IsEmpty(missingGround, "Texturas PBR Ground_* ausentes/vazias:\n" + string.Join("\n", missingGround));
            string[] groundPngs = Directory.GetFiles(groundDir, "Ground_*.png", SearchOption.TopDirectoryOnly);
            Assert.AreEqual(12, groundPngs.Length, $"Esperadas 12 texturas Ground_*.png em Textures/SquadBattle/, encontrado {groundPngs.Length}.");

            // 2. 4 novos icones icon_mod_anu_* de defesa + 14/14 thumbnails unicos de BaseBuildingCatalog
            string[] newDefenseMods =
            {
                "anu_defense_turret",
                "anu_wall_straight",
                "anu_gatehouse",
                "anu_bridge"
            };
            string modulesDir = Path.Combine(resRoot, "Textures", "UI", "PlanetaryConquest", "Modules");
            foreach (var mod in newDefenseMods)
            {
                string png = Path.Combine(modulesDir, $"icon_mod_{mod}.png");
                Assert.IsTrue(File.Exists(png) && new FileInfo(png).Length > 0, $"icon_mod_{mod}.png ausente ou vazio em disco.");
                Assert.IsTrue(File.Exists(png + ".meta"), $"icon_mod_{mod}.png.meta ausente em disco.");
            }

            var seenThumbs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var allBuildings = BaseBuildingCatalog.AllIncludingDefenses();
            Assert.AreEqual(14, allBuildings.Count);
            foreach (var def in allBuildings)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(def.ThumbnailResourcePath), $"ThumbnailResourcePath vazio em {def.Id}.");
                Assert.IsTrue(seenThumbs.Add(def.ThumbnailResourcePath), $"ThumbnailResourcePath duplicado: {def.ThumbnailResourcePath} ({def.Id}).");
                Assert.IsTrue(ResourceTextureExists(resRoot, def.ThumbnailResourcePath), $"Thumbnail ausente em disco para {def.Id}: {def.ThumbnailResourcePath}");
            }

            // 3. 157/157 .png.meta em Textures/UI/PlanetaryConquest/ configurados como Sprite (textureType: 8)
            string pcRoot = Path.Combine(resRoot, "Textures", "UI", "PlanetaryConquest");
            Assert.IsTrue(Directory.Exists(pcRoot), $"Pasta ausente: {pcRoot}");
            string[] pcPngs = Directory.GetFiles(pcRoot, "*.png", SearchOption.AllDirectories);
            string[] pcMetas = Directory.GetFiles(pcRoot, "*.png.meta", SearchOption.AllDirectories);
            Assert.AreEqual(157, pcPngs.Length, $"Esperados 157 PNGs em Textures/UI/PlanetaryConquest/, encontrado {pcPngs.Length}.");
            Assert.AreEqual(157, pcMetas.Length, $"Esperados 157 .png.meta em Textures/UI/PlanetaryConquest/, encontrado {pcMetas.Length}.");

            var nonSpriteMetas = new List<string>();
            foreach (var metaPath in pcMetas)
            {
                string content = File.ReadAllText(metaPath);
                var match = Regex.Match(content, @"^\s*textureType:\s*(\d+)\s*$", RegexOptions.Multiline);
                if (!match.Success || match.Groups[1].Value != "8")
                {
                    string rel = metaPath.Substring(pcRoot.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    string found = match.Success ? match.Groups[1].Value : "<ausente>";
                    nonSpriteMetas.Add($"{rel} (textureType={found})");
                }
            }
            Assert.IsEmpty(nonSpriteMetas, "Metas em Textures/UI/PlanetaryConquest/ sem textureType: 8:\n" + string.Join("\n", nonSpriteMetas.Take(25)));
        }
    }
}
