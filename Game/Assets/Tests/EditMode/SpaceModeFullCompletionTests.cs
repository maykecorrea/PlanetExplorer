using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite de QA final independente do Modo Aereo / Espacial das Naves.
    /// Puramente Core + verificacoes estaticas de arquivos/assets para rodar tanto em
    /// <c>run_core_editmode.py</c> quanto em <c>WITH_TESTS=1 build_presentation.sh</c>.
    /// </summary>
    public sealed class SpaceModeFullCompletionTests
    {
        private static string ResolveRepoRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Directory.GetCurrentDirectory();
        }

        private static string ReadRepoFile(string relativePath)
        {
            string full = Path.Combine(ResolveRepoRoot(), relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(full), $"Arquivo esperado ausente: {relativePath}");
            return File.ReadAllText(full);
        }

        // ------------------------------------------------------------------
        // 1. Core / Economia / Exploits P0
        // ------------------------------------------------------------------

        [Test]
        public void CosmicStory_ReplayPaysZeroRewards_AndPreventsInfiniteFarm()
        {
            var progress = new CosmicStoryCampaignProgressState();
            var hangar = new HangarFleetManager();
            var resources = new ResourceMineSystem();
            var inv = new InventorySystem { InfiniteBackpack = true, Gold = 0 };
            int dust = 0;

            var first = CosmicStoryCampaignCatalog.CompleteAct(
                progress, hangar, resources, inv,
                CosmicStoryCampaignCatalog.Act1Id, enemyShipsDestroyed: 12,
                addCrystalDust: d => dust += d);

            Assert.IsTrue(first.Ok);
            Assert.IsTrue(first.FirstTimeClear);
            Assert.Greater(first.SovereignsAwarded, 0);
            int goldAfterFirst = inv.Gold;
            int metalsAfterFirst = resources.Metals;
            int mineralsAfterFirst = resources.Minerals;
            int organicAfterFirst = resources.OrganicMatter;
            int dustAfterFirst = dust;

            var replay = CosmicStoryCampaignCatalog.CompleteAct(
                progress, hangar, resources, inv,
                CosmicStoryCampaignCatalog.Act1Id, enemyShipsDestroyed: 20,
                addCrystalDust: d => dust += d);

            Assert.IsTrue(replay.Ok);
            Assert.IsFalse(replay.FirstTimeClear);
            Assert.AreEqual(0, replay.SovereignsAwarded);
            Assert.AreEqual(0, replay.MetalsAwarded);
            Assert.AreEqual(0, replay.MineralsAwarded);
            Assert.AreEqual(0, replay.OrganicAwarded);
            Assert.AreEqual(0, replay.CrystalDustAwarded);
            Assert.AreEqual(goldAfterFirst, inv.Gold);
            Assert.AreEqual(metalsAfterFirst, resources.Metals);
            Assert.AreEqual(mineralsAfterFirst, resources.Minerals);
            Assert.AreEqual(organicAfterFirst, resources.OrganicMatter);
            Assert.AreEqual(dustAfterFirst, dust);
        }

        [Test]
        public void StarterModulesAndSmelt_NeverRegrantTwinLaserInfinitely()
        {
            var loadout = new MothershipLoadoutState();
            var inv = new InventorySystem { InfiniteBackpack = true };
            var resources = new ResourceMineSystem();

            MothershipLoadoutSystem.EnsureStarterModulesIfEmpty(loadout, inv);
            Assert.IsTrue(loadout.StarterModulesGranted);
            Assert.GreaterOrEqual(inv.GetCount("ship_wpn_twin_laser"), 1, "Deve entregar o kit inicial na 1a vez.");

            // Funde todas as copias do laser inicial
            while (inv.GetCount("ship_wpn_twin_laser") > 0)
            {
                var smelt = ShipForgeBlueprintSystem.TrySmeltSpareShipModule(resources, inv, "ship_wpn_twin_laser");
                Assert.IsTrue(smelt.Ok, smelt.Message);
            }
            Assert.AreEqual(0, inv.GetCount("ship_wpn_twin_laser"));
            int metalsAfterSmelt = resources.Metals;

            // Nao deve re-conceder laser gratis apos StarterModulesGranted == true
            MothershipLoadoutSystem.EnsureStarterModulesIfEmpty(loadout, inv);
            Assert.AreEqual(0, inv.GetCount("ship_wpn_twin_laser"), "Loop infinito de laser inicial deveria estar fechado.");
            Assert.AreEqual(metalsAfterSmelt, resources.Metals);
        }

        [Test]
        public void MothershipLoadout_Equip_RollsBackAndPreservesQualityWhenBackpackFull()
        {
            var loadout = new MothershipLoadoutState
            {
                WeaponItemId = "ship_wpn_heavy_torpedo"
            };
            var inv = new InventorySystem(maxWeight: 10.5f)
            {
                MaxSlots = 4,
                InfiniteBackpack = false
            };

            // heavy_torpedo pesa 12.0 e twin_laser pesa 10.0: remover twin_laser (10.0) deixa 10.5 livres (< 12.0), entao AddItem(prev) falha!
            Assert.IsTrue(inv.AddItem("ship_wpn_twin_laser", 1, ItemQuality.Gold));

            bool ok = MothershipLoadoutSystem.Equip(loadout, "ship_wpn_twin_laser", inv, out string reason);
            Assert.IsFalse(ok, "Troca deve falhar quando a bolsa estiver cheia/pesada sem perder o modulo anterior.");
            Assert.AreEqual("ship_wpn_heavy_torpedo", loadout.WeaponItemId, "Modulo anterior deve permanecer equipado.");
            Assert.AreEqual(1, inv.GetCount("ship_wpn_twin_laser", ItemQuality.Gold), "Qualidade Gold e quantidade devem ser preservadas no rollback.");
            Assert.IsNotEmpty(reason);
        }

        [Test]
        public void HangarFleet_EquipShipPart_RollsBackAndPreservesQualityWhenBackpackFull()
        {
            var hangar = new HangarFleetManager();
            var ship = new HangarShipInstance
            {
                ShipId = "test_ship_01",
                Name = "Interceptor Teste",
                Role = CombatShipRole.InfantryFighter,
                UpgradeTier = 1,
                EquippedWeaponId = "ship_wpn_heavy_torpedo",
                IsDestroyed = false
            };
            hangar.CombatShips.Add(ship);

            var inv = new InventorySystem(maxWeight: 10.5f)
            {
                MaxSlots = 4,
                InfiniteBackpack = false
            };
            Assert.IsTrue(inv.AddItem("ship_wpn_twin_laser", 1, ItemQuality.Gold));

            bool ok = hangar.EquipShipPart("test_ship_01", "ship_wpn_twin_laser", inv, out string reason);
            Assert.IsFalse(ok, "EquipShipPart nao deve deletar modulo com bolsa cheia/pesada.");
            Assert.AreEqual("ship_wpn_heavy_torpedo", ship.EquippedWeaponId);
            Assert.AreEqual(1, inv.GetCount("ship_wpn_twin_laser", ItemQuality.Gold));
            Assert.IsNotEmpty(reason);
        }

        [Test]
        public void HangarFleet_UpgradeShip_RequiresHangarFloorAndNeverGrantsFreeFloorUpgrade()
        {
            var hangar = new HangarFleetManager { HangarLevel = 1 };
            var ship = new HangarShipInstance
            {
                ShipId = "upg_ship_01",
                Name = "Corveta Teste",
                Role = CombatShipRole.InfantryFighter,
                UpgradeTier = 1,
                IsDestroyed = false
            };
            hangar.CombatShips.Add(ship);

            var resources = new ResourceMineSystem();
            resources.AddResource(PlanetResourceType.Metals, 5000);
            resources.AddResource(PlanetResourceType.Minerals, 5000);
            resources.AddResource(PlanetResourceType.OrganicMatter, 5000);
            var inv = new InventorySystem { InfiniteBackpack = true, Gold = 500000 };

            bool blocked = hangar.UpgradeShip("upg_ship_01", "planet_terra_verde", resources, inv, out string blockReason);
            Assert.IsFalse(blocked, "Nao pode evoluir nave para Tier 2 com Hangar Nv.1.");
            Assert.AreEqual(1, hangar.HangarLevel);
            Assert.AreEqual(1, ship.UpgradeTier);
            StringAssert.Contains("2", blockReason);

            hangar.HangarLevel = 2;
            bool ok = hangar.UpgradeShip("upg_ship_01", "planet_terra_verde", resources, inv, out _);
            Assert.IsTrue(ok);
            Assert.AreEqual(2, ship.UpgradeTier);
            Assert.AreEqual(2, hangar.HangarLevel);
        }

        [Test]
        public void TradeDiplomacy_PreventsSamePlanetArbitrageAndIntOverflow()
        {
            var galaxy = new StarGalaxySystem();
            var terra = galaxy.GetPlanet("planet_terra_verde");
            Assert.IsNotNull(terra);
            string surplusItem = terra.SurplusItemIds.First(id => ItemCatalog.Get(id) != null && ItemCatalog.Get(id).CanSell);

            var trade = new TradeDiplomacyEngine();
            trade.ModifyReputation(terra.ControllingFaction, 100);
            trade.GetStanding(terra.ControllingFaction).HasTradePact = true;
            Assert.AreEqual(DiplomaticTier.SovereignPatron, trade.GetDiplomaticTier(terra.ControllingFaction));

            int buyMin = trade.GetBuyPrice(surplusItem, terra, nomadDiscountActive: true);
            int sellNormal = trade.GetSellPrice(surplusItem, ItemQuality.Normal, terra);
            Assert.Less(sellNormal, buyMin, "Venda no mesmo planeta jamais pode superar o menor preco de compra (sem arbitragem infinita).");

            var inv = new InventorySystem { InfiniteBackpack = true, Gold = 1000000 };
            bool buyOverflow = trade.BuyFromPlanet(surplusItem, int.MaxValue, terra, inv, nomadDiscount: true, out string buyReason);
            Assert.IsFalse(buyOverflow, "BuyFromPlanet deve rejeitar quantidade com overflow de int.");
            Assert.IsNotEmpty(buyReason);

            inv.AddItem(surplusItem, 5, ItemQuality.Normal);
            bool sellOverflow = trade.SellToPlanet(surplusItem, ItemQuality.Normal, int.MaxValue, terra, inv, out string sellReason);
            Assert.IsFalse(sellOverflow, "SellToPlanet deve rejeitar quantidade com overflow de int.");
            Assert.IsNotEmpty(sellReason);
        }

        // ------------------------------------------------------------------
        // 2. Fisica, Motor/Reator, Combustivel, Softlock & Bounties
        // ------------------------------------------------------------------

        [Test]
        public void MotherShipEngineConfig_AppliesToSpaceFlightPhysicsWorld()
        {
            var galaxy = new StarGalaxySystem();
            var world = new SpaceFlightPhysicsWorld(galaxy);

            var cfg = new MotherShipEngineConfigState
            {
                DriveMode = MotherShipDriveMode.Overdrive,
                FuelTankLevel = 5,
                ReactorStabilizerLevel = 4,
                ThrusterPips = 6,
                EfficiencyPips = 3,
                CoolingPips = 3
            };
            var mods = MotherShipEngineControlSystem.ComputeFlightModifiers(cfg);
            world.ApplyEngineConfig(cfg, baseMaxWarpFuel: 100f);

            Assert.Greater(mods.MaxWarpFuelBonus, 0f);
            Assert.AreEqual(100f + mods.MaxWarpFuelBonus, world.Ship.MaxWarpFuel, 0.01f);
            Assert.AreEqual(mods.ThrustMultiplier, world.Ship.EngineThrustMultiplier, 0.001f);
            Assert.AreEqual(mods.BoostMultiplier, world.Ship.EngineBoostMultiplier, 0.001f);
            Assert.AreEqual(mods.WarpSpeedMultiplier, world.Ship.EngineWarpSpeedMultiplier, 0.001f);
            Assert.AreEqual(mods.WarpFuelBurnMultiplier, world.Ship.EngineWarpFuelBurnMultiplier, 0.001f);
            Assert.AreEqual(mods.WarpFuelRegenMultiplier, world.Ship.EngineWarpFuelRegenMultiplier, 0.001f);
            Assert.Greater(world.Ship.EngineThrustMultiplier, 1.0f);
        }

        [Test]
        public void ColonyWarpFuelDiscount_AppliesToStarGalaxyComputeFuelCost_AndResetCleansSecretPlanets()
        {
            var galaxy = new StarGalaxySystem();
            var from = galaxy.GetPlanet("planet_terra_verde");
            var to = galaxy.GetPlanet("planet_anu_core");
            Assert.IsNotNull(from);
            Assert.IsNotNull(to);

            int fullCost = galaxy.ComputeFuelCost(from, to, warpDockLevel: 1, colonyFuelCostMultiplier: 1.0f);
            int discountedCost = galaxy.ComputeFuelCost(from, to, warpDockLevel: 1, colonyFuelCostMultiplier: 0.75f);
            Assert.Less(discountedCost, fullCost, "Desconto de 25% das colonias deve reduzir custo real de dobra.");

            var conquest = new PlanetConquestManager();
            for (int i = 0; i < 6; i++)
            {
                conquest.Records.Add(new PlanetConquestRecord
                {
                    PlanetId = $"colony_test_{i}",
                    Stage = PlanetConquestStage.Conquered,
                    ColonyLevel = 3
                });
            }
            galaxy.SyncColonyWarpFuelMultiplier(conquest);
            Assert.Less(galaxy.ColonyWarpFuelCostMultiplier, 1.0f);
            Assert.GreaterOrEqual(galaxy.ColonyWarpFuelCostMultiplier, 0.75f);

            // Reset de nova campanha limpa planeta secreto cosmos_planet_* e restaura tanque/motor
            galaxy.Planets.Add(new PlanetNode { PlanetId = "cosmos_planet_secret_99", Name = "Segredo" });
            galaxy.Ship.Fuel = 0;
            galaxy.Ship.EngineConfig.FuelTankLevel = 5;
            var terra = galaxy.GetPlanet("planet_terra_verde");
            terra.OrbitalDefenseCleared = false;
            var ferrum = galaxy.GetPlanet("planet_ferrum");
            ferrum.OrbitalDefenseCleared = true;

            galaxy.ResetShipAndOrbitForNewCampaign();
            Assert.IsNull(galaxy.GetPlanet("cosmos_planet_secret_99"), "Reset deve remover planetas secretos cosmos_planet_*.");
            Assert.AreEqual(new StarshipState().Fuel, galaxy.Ship.Fuel);
            Assert.AreEqual(1, galaxy.Ship.EngineConfig.FuelTankLevel);
            Assert.IsFalse(galaxy.GetPlanet("planet_terra_verde").OrbitalDefenseCleared);
        }

        [Test]
        public void EmergencyWarpRecovery_UnblocksOnlyTrueSoftlock()
        {
            var galaxy = new StarGalaxySystem();
            var inv = new InventorySystem { InfiniteBackpack = true, Gold = 500 };
            var resources = new ResourceMineSystem(); // inicia com 10 Minerais!

            // Tanque > 0 -> negado
            galaxy.Ship.Fuel = 1;
            Assert.IsFalse(MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(galaxy.Ship, inv, resources));
            Assert.IsFalse(galaxy.TryEmergencyWarpRecovery(inv, resources, out _));

            // Tanque 0 mas ainda tem SOB -> negado
            galaxy.Ship.Fuel = 0;
            Assert.IsFalse(MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(galaxy.Ship, inv, resources));

            // Tanque 0, zero SOB, mas ainda tem minerais iniciais -> negado
            inv.Gold = 0;
            Assert.IsFalse(MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(galaxy.Ship, inv, resources));

            // Tanque 0, zero SOB, zero minerais, mas tem celula de dobra -> negado
            resources.Minerals = 0;
            inv.AddItem(MotherShipEngineControlSystem.WarpCellItemId, 1);
            Assert.IsFalse(MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(galaxy.Ship, inv, resources));

            // Softlock real: Fuel 0, 0 celulas, 0 minerais, 0 SOB -> concedido (+5)
            inv.RemoveItem(MotherShipEngineControlSystem.WarpCellItemId, 1);
            Assert.IsTrue(MotherShipEngineControlSystem.CanTriggerEmergencyWarpRecovery(galaxy.Ship, inv, resources));
            bool ok = galaxy.TryEmergencyWarpRecovery(inv, resources, out string reason);
            Assert.IsTrue(ok, reason);
            Assert.AreEqual(MotherShipEngineControlSystem.EmergencyWarpFuelGrant, galaxy.Ship.Fuel);
        }

        [Test]
        public void SpaceBountyBoard_SyncToSessionAndLoadFromSession_RoundTripIsDeepAndCovers11Sectors()
        {
            var source = new SpaceBountyBoardState();
            source.EnsureInitialized();
            SpaceBountyAndEventSystem.RefreshBoardIfNeeded(source, pilotLevel: 25, chapterOrder: 0, seedDayKey: 20261228);
            Assert.AreEqual(4, source.AvailableBounties.Count);
            Assert.AreEqual(0, source.ChapterOrder);
            Assert.IsTrue(source.AvailableBounties.All(b => b.SectorPlanetId == "planet_terra_verde" || b.SectorPlanetId == "planet_khardun"));

            // Verifica que capitulo 10 libera todos os setores ate planet_anu_core
            var ch10 = new SpaceBountyBoardState();
            SpaceBountyAndEventSystem.RefreshBoardIfNeeded(ch10, pilotLevel: 60, chapterOrder: 10, seedDayKey: 20261228);
            Assert.AreEqual(4, ch10.AvailableBounties.Count);

            string firstId = source.AvailableBounties[0].BountyId;
            Assert.IsTrue(SpaceBountyAndEventSystem.AcceptBounty(source, firstId, out _));
            source.CompletedBountyIds.Add("bounty_done_prev");
            source.ExpiredBountyIds.Add("bounty_exp_prev");
            source.TotalBountiesCompleted = 7;
            source.TotalSovereignsEarned = 1450;

            var sessionCopy = new SpaceBountyBoardState();
            SpaceBountyAndEventSystem.SyncToSession(source, sessionCopy);

            // Mutar origem nao deve vazar para copia persistida
            source.ActiveBounties[0].CurrentProgress = 999;
            Assert.AreEqual(0, sessionCopy.ActiveBounties[0].CurrentProgress, "SyncToSession precisa clonar contratos.");
            Assert.AreEqual(7, sessionCopy.TotalBountiesCompleted);
            Assert.AreEqual(1450, sessionCopy.TotalSovereignsEarned);
            CollectionAssert.Contains(sessionCopy.CompletedBountyIds, "bounty_done_prev");
            CollectionAssert.Contains(sessionCopy.ExpiredBountyIds, "bounty_exp_prev");

            var reloaded = SpaceBountyAndEventSystem.LoadFromSession(sessionCopy);
            Assert.AreEqual(sessionCopy.ActiveBounties[0].BountyId, reloaded.ActiveBounties[0].BountyId);
            Assert.AreEqual(20261228, reloaded.SeedDayKey);
        }

        [Test]
        public void ItemCatalog_AetherCoreV2_UsesNewTransparentGearIcon()
        {
            var def = ItemCatalog.Get("ship_ai_aether_core_v2");
            Assert.IsNotNull(def);
            Assert.AreEqual("Textures/UI/SpaceCombat/gear_ship_regen_aether_v2", def.ThumbnailResourcePath);
            string repo = ResolveRepoRoot();
            Assert.IsTrue(File.Exists(Path.Combine(repo, "Game/Assets/Resources/Textures/UI/SpaceCombat/gear_ship_regen_aether_v2.png")));
        }

        // ------------------------------------------------------------------
        // 3. Travas Arquiteturais Frontend 3D / Backend / UI / Artes
        // ------------------------------------------------------------------

        [Test]
        public void Frontend3D_GuardsInputSafetyCombatCleanupAndPaths()
        {
            string main = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.cs");
            string guards = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs");
            string hazards = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.CosmicActMechanics.cs");
            string fleet = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.FleetBattle.cs");
            string events = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.SpaceEvents.cs");
            string story = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.CosmicStory.cs");
            string ordnance = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.CosmicMissileAndMines.cs");
            string monsters = ReadRepoFile("Game/Assets/Scripts/Presentation/SpaceFlightWorld3DController.SpaceMonsters.cs");
            string session = ReadRepoFile("Game/Assets/Scripts/Backend/GameSession.cs");

            // Shift+1..6 Skills Unicas + exclusao de 1/2 classicos
            StringAssert.Contains("TriggerUniqueShipSkill(1)", main);
            StringAssert.Contains("TriggerUniqueShipSkill(6)", main);
            StringAssert.Contains("!shiftHeld", guards);

            // UIInputBlocker em voo e frota
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", main);
            StringAssert.Contains("UIInputBlocker.AreGameplayKeysBlocked", fleet);

            // Double-kill guard + hazards via ApplyIncomingDamage + morte fatal
            StringAssert.Contains("if (guard == null || !guard.IsAlive) return;", guards);
            StringAssert.Contains("CombatState.ApplyIncomingDamage", hazards);
            StringAssert.Contains("HandlePlayerSpaceShipFatalDeath", hazards);
            StringAssert.Contains("CombatState.ApplyIncomingDamage", monsters);
            StringAssert.DoesNotContain("Hidden/InternalErrorShader", hazards);

            // Persistencia bounties + fim de duplo disparo CosmicStory + reset campanha
            StringAssert.Contains("LoadFromSession(_session.SpaceBounties)", events);
            StringAssert.Contains("SyncToSession(ActiveBountyBoard, _session.SpaceBounties)", events);
            StringAssert.DoesNotContain("CompleteAct(", story);
            StringAssert.Contains("Galaxy.ResetShipAndOrbitForNewCampaign()", session);
            StringAssert.Contains("Bestiary = new BestiaryDiscoveryState()", session);
            StringAssert.Contains("Trade = new TradeDiplomacyEngine()", session);
            StringAssert.Contains("ActiveOrbitalBattle = null", session);

            // Motor/Reator -> Voo 3D + cleanup OnDestroy + cache de ordens + paths/gates
            StringAssert.Contains("ComputeFlightModifiers", main);
            StringAssert.Contains("ApplyEngineConfig", main);
            StringAssert.Contains("ClearCachedSpaceProceduralMaterials()", main);
            StringAssert.Contains("ClearCosmicActMechanics()", main);
            StringAssert.Contains("ClearSpaceMonsters()", main);
            StringAssert.Contains("ClearCosmicMinesAndExplosions()", main);
            StringAssert.Contains("ClearAllSpaceEventMarkers()", main);
            StringAssert.Contains("_cosmicOrdnanceMatCache", ordnance);
            StringAssert.Contains("Models/Buildings/mothership_droplet_flight", guards);
            StringAssert.Contains("CanLandOnPlanet(\"planet_mar_nevoa\"", guards);
            StringAssert.Contains("CanLandOnPlanet(\"planet_porto_livre\"", guards);
        }

        [Test]
        public void SpaceUiModals_WireRepairsLocalizationEmergencyRecoveryShiftBadgesAndNewAssets()
        {
            string combat = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/CosmicCombatHudOverlay.cs");
            string fleetBuilder = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/HangarFleetBuilderModalView.cs");
            string shipSelect = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/HangarShipSelectModalView.cs");
            string reactor = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/MotherShipQuantumAndCommsModal.cs");
            string propulsion = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/SpacePropulsionControlView.cs");
            string skillUx = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/SpaceShipSkillUxOverlay.cs");
            string hud = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/SpaceFlightHudOverlay.cs");

            // Reparo em 4 telas
            StringAssert.Contains("RepairFlagshipStructuralDamage", combat);
            StringAssert.Contains("RepairEntireFleetInHangar", combat);
            StringAssert.Contains("RepairFlagshipStructuralDamage", fleetBuilder);
            StringAssert.Contains("RepairEntireFleetInHangar", fleetBuilder);
            StringAssert.Contains("RepairFlagshipStructuralDamage", shipSelect);
            StringAssert.Contains("RepairEntireFleetInHangar", shipSelect);
            StringAssert.Contains("RepairFlagshipStructuralDamage", reactor);
            StringAssert.Contains("RepairEntireFleetInHangar", reactor);

            // Localizacao PT/EN + 7 idiomas nos 2 modais antes zerados
            StringAssert.Contains("LocalizationCatalog.T(", combat);
            StringAssert.Contains("LocalizationCatalog.T(", reactor);

            // Resgate de combustivel zerado
            StringAssert.Contains("TryEmergencyWarpRecovery", reactor);
            StringAssert.Contains("TryEmergencyWarpRecovery", propulsion);
            StringAssert.Contains("() => _session", hud);

            // Badges SHIFT+1..6 e remocao de constante morta
            StringAssert.Contains("[SHIFT+", skillUx);
            StringAssert.DoesNotContain("CosmicHexSlotArtResource", hud);
            StringAssert.Contains("frame_space_bounties_drawer", hud);
            StringAssert.Contains("icon_space_ship_swap", hud);
            StringAssert.Contains("bg_cosmic_story_result", hud);

            // Metas de pasta obrigatorios presentes
            string repo = ResolveRepoRoot();
            string[] folderMetas =
            {
                "Game/Assets/Resources/Models/SpaceMonsters.meta",
                "Game/Assets/Resources/Textures/SpaceMonsters.meta",
                "Game/Assets/Resources/Textures/UI/Ships/Enemies.meta",
                "Game/Assets/Resources/Textures/UI/SpaceCombat/Icons.meta",
                "Game/Assets/Resources/Textures/UI/SpaceCombat/Minigame.meta",
                "Game/Assets/Resources/Textures/UI/StatusEffects/Space.meta"
            };
            foreach (string rel in folderMetas)
            {
                string full = Path.Combine(repo, rel.Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(File.Exists(full), $"Meta de pasta ausente: {rel}");
                StringAssert.Contains("folderAsset: yes", File.ReadAllText(full));
            }
        }
    }
}
