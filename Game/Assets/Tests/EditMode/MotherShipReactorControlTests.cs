using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Valida integralmente o novo Console AAA do Núcleo Quântico &amp; Controle do Motor da Nave-Mãe (Print 7):
    /// - Regras puras em <see cref="MotherShipEngineControlSystem"/> (reabastecimento por Células/Minerais/Soberanos,
    ///   modos ECO/EQUILIBRADO/SOBRECARGA, alocação 12 pips de energia, multiplicadores computados e upgrades dos 4 subsistemas);
    /// - Retrocompatibilidade de saves legados em <see cref="StarshipState.EngineConfig"/>;
    /// - UI interativa AAA em <see cref="MotherShipQuantumAndCommsModal"/> + USS + artes dedicadas.
    /// </summary>
    public class MotherShipReactorControlTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    UnityEngine.Object.DestroyImmediate(_created[i]);
            }
            _created.Clear();
        }

        private UIThemeAndPanelManager CreateUiHost(string name)
        {
            var go = new GameObject(name);
            _created.Add(go);
            var ui = go.AddComponent<UIThemeAndPanelManager>();
            ui.EnsureInitialized();
            return ui;
        }

        private static GameSession CreateRichSession(int initialFuel = 6)
        {
            var session = new GameSession();
            session.Galaxy.Ship.Fuel = initialFuel;
            session.Galaxy.Ship.MaxFuel = 20;
            session.Inventory.Gold = 25000;
            session.Inventory.AddItem(MotherShipEngineControlSystem.WarpCellItemId, 6);
            session.ResourceMine.AddResource(PlanetResourceType.Metals, 500, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.Minerals, 500, session.Inventory);
            session.ResourceMine.AddResource(PlanetResourceType.OrganicMatter, 500, session.Inventory);
            return session;
        }

        // =========================================================================
        // 1. COMPATIBILIDADE DE SAVES LEGADOS & NORMALIZAÇÃO
        // =========================================================================
        [Test]
        public void EnsureConfig_InitializesNullOrZeroedLegacyStateCleanly()
        {
            var ship = new StarshipState
            {
                Fuel = 12,
                MaxFuel = 20,
                EngineConfig = new MotherShipEngineConfigState
                {
                    Initialized = false,
                    ThrusterPips = 0,
                    EfficiencyPips = 0,
                    CoolingPips = 0,
                    FuelTankLevel = 0,
                    ReactorStabilizerLevel = 0
                }
            };

            var cfg = MotherShipEngineControlSystem.EnsureConfig(ship);
            Assert.IsTrue(cfg.Initialized);
            Assert.AreEqual(MotherShipDriveMode.Balanced, cfg.DriveMode);
            Assert.AreEqual(4, cfg.ThrusterPips);
            Assert.AreEqual(4, cfg.EfficiencyPips);
            Assert.AreEqual(4, cfg.CoolingPips);
            Assert.AreEqual(1, cfg.FuelTankLevel);
            Assert.AreEqual(1, cfg.ReactorStabilizerLevel);
            Assert.AreEqual(20, ship.MaxFuel);

            // Também funciona quando EngineConfig é null
            ship.EngineConfig = null;
            var rebuilt = MotherShipEngineControlSystem.EnsureConfig(ship);
            Assert.IsNotNull(rebuilt);
            Assert.AreEqual(MotherShipEngineControlSystem.TotalPowerBudgetPips,
                rebuilt.ThrusterPips + rebuilt.EfficiencyPips + rebuilt.CoolingPips);
        }

        // =========================================================================
        // 2. REABASTECIMENTO DE COMBUSTÍVEL (CÉLULAS / MINERAIS / SOBERANOS)
        // =========================================================================
        [Test]
        public void Refuel_WithWarpCells_SupportsPlus5_Plus10_AndFull_WithoutOverfill()
        {
            var ship = new StarshipState { Fuel = 2, MaxFuel = 20 };
            var inv = new InventorySystem();
            inv.AddItem(MotherShipEngineControlSystem.WarpCellItemId, 4);

            Assert.IsTrue(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, null, FuelRefuelSource.WarpCells, FuelRefuelBatch.Plus5, out var r1));
            Assert.AreEqual(5, r1.FuelAdded);
            Assert.AreEqual(7, ship.Fuel);
            Assert.AreEqual(3, inv.GetCount(MotherShipEngineControlSystem.WarpCellItemId));

            Assert.IsTrue(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, null, FuelRefuelSource.WarpCells, FuelRefuelBatch.Plus10, out var r2));
            Assert.AreEqual(10, r2.FuelAdded);
            Assert.AreEqual(17, ship.Fuel);
            Assert.AreEqual(1, inv.GetCount(MotherShipEngineControlSystem.WarpCellItemId));

            // Faltam 3 para 20: Full consome 1 célula e para exatamente em 20/20
            Assert.IsTrue(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, null, FuelRefuelSource.WarpCells, FuelRefuelBatch.Full, out var r3));
            Assert.AreEqual(3, r3.FuelAdded);
            Assert.AreEqual(20, ship.Fuel);
            Assert.AreEqual(0, inv.GetCount(MotherShipEngineControlSystem.WarpCellItemId));

            // Tanque cheio não consome nada e falha limpo
            inv.AddItem(MotherShipEngineControlSystem.WarpCellItemId, 2);
            Assert.IsFalse(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, null, FuelRefuelSource.WarpCells, FuelRefuelBatch.Plus5, out _));
            Assert.AreEqual(2, inv.GetCount(MotherShipEngineControlSystem.WarpCellItemId));
        }

        [Test]
        public void Refuel_WithMinerals_AndSovereigns_DeductsExactCosts_AndBlocksWhenInsufficient()
        {
            var ship = new StarshipState { Fuel = 5, MaxFuel = 20 };
            var inv = new InventorySystem { Gold = 100 };
            var mine = new ResourceMineSystem { Minerals = 6 };

            // +5 por Minerais = 2 Minerais
            Assert.IsTrue(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, mine, FuelRefuelSource.Minerals, FuelRefuelBatch.Plus5, out var mRes));
            Assert.AreEqual(10, ship.Fuel);
            Assert.AreEqual(2, mRes.CostSpent);
            Assert.AreEqual(4, mine.Minerals);

            // +5 por Soberanos = 90 SOB (saldo 100 -> 10)
            Assert.IsTrue(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, mine, FuelRefuelSource.Sovereigns, FuelRefuelBatch.Plus5, out var gRes));
            Assert.AreEqual(15, ship.Fuel);
            Assert.AreEqual(90, gRes.CostSpent);
            Assert.AreEqual(10, inv.Gold);

            // Tentativa de completar com SOB insuficiente (faltam 5 = 90 SOB, tem 10): falha atômica sem gastar
            Assert.IsFalse(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, mine, FuelRefuelSource.Sovereigns, FuelRefuelBatch.Full, out _));
            Assert.AreEqual(15, ship.Fuel);
            Assert.AreEqual(10, inv.Gold);

            // Completar 100% usando Minerais (faltam 5 -> 2 Minerais)
            Assert.IsTrue(MotherShipEngineControlSystem.TryRefuel(
                ship, inv, mine, FuelRefuelSource.Minerals, FuelRefuelBatch.Full, out var fullMin));
            Assert.AreEqual(20, ship.Fuel);
            Assert.AreEqual(2, fullMin.CostSpent);
            Assert.AreEqual(2, mine.Minerals);
        }

        // =========================================================================
        // 3. MODOS DO MOTOR (ECO / EQUILIBRADO / SOBRECARGA) & CALIBRAÇÃO 12 PIPS
        // =========================================================================
        [Test]
        public void DriveModes_AndPowerCalibration_ProduceRealMonotonicMultipliers()
        {
            var ship = new StarshipState { Fuel = 14, MaxFuel = 20 };
            var upg = new BaseUpgradeManager();

            MotherShipEngineControlSystem.SetDriveMode(ship, MotherShipDriveMode.Eco);
            var eco = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);

            MotherShipEngineControlSystem.SetDriveMode(ship, MotherShipDriveMode.Balanced);
            var bal = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);

            MotherShipEngineControlSystem.SetDriveMode(ship, MotherShipDriveMode.Overdrive);
            var ovr = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);

            Assert.Less(eco.CruiseSpeedMultiplier, bal.CruiseSpeedMultiplier);
            Assert.Less(bal.CruiseSpeedMultiplier, ovr.CruiseSpeedMultiplier);

            Assert.Less(eco.WarpSpeedMultiplier, bal.WarpSpeedMultiplier);
            Assert.Less(bal.WarpSpeedMultiplier, ovr.WarpSpeedMultiplier);

            Assert.Less(eco.FuelBurnRateMultiplier, bal.FuelBurnRateMultiplier);
            Assert.Less(bal.FuelBurnRateMultiplier, ovr.FuelBurnRateMultiplier);

            Assert.Greater(eco.RechargeRateMultiplier, bal.RechargeRateMultiplier);
            Assert.Greater(bal.RechargeRateMultiplier, ovr.RechargeRateMultiplier);

            Assert.Less(eco.CoreTemperatureKelvin, bal.CoreTemperatureKelvin);
            Assert.Less(bal.CoreTemperatureKelvin, ovr.CoreTemperatureKelvin);

            // Presets recomendados mantêm orçamento fixo em 12 pips
            foreach (MotherShipDriveMode mode in Enum.GetValues(typeof(MotherShipDriveMode)))
            {
                MotherShipEngineControlSystem.ApplyRecommendedAllocation(ship, mode);
                var cfg = ship.EngineConfig;
                Assert.AreEqual(MotherShipEngineControlSystem.TotalPowerBudgetPips,
                    cfg.ThrusterPips + cfg.EfficiencyPips + cfg.CoolingPips,
                    $"Orçamento total deve permanecer 12 no modo {mode}.");
            }

            // Ajuste fino de Impulso/Eficiência/Resfriamento mantém soma == 12 e altera multiplicadores reais
            MotherShipEngineControlSystem.SetDriveMode(ship, MotherShipDriveMode.Balanced);
            MotherShipEngineControlSystem.ResetAllocationBalanced(ship);
            var baseTel = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);

            Assert.IsTrue(MotherShipEngineControlSystem.TrySetChannelPips(ship, EnginePowerChannel.Thrusters, 8, out _));
            var highThrust = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);
            Assert.AreEqual(8, highThrust.ThrusterPips);
            Assert.AreEqual(12, highThrust.ThrusterPips + highThrust.EfficiencyPips + highThrust.CoolingPips);
            Assert.Greater(highThrust.CruiseSpeedMultiplier, baseTel.CruiseSpeedMultiplier);
            Assert.Greater(highThrust.WarpSpeedMultiplier, baseTel.WarpSpeedMultiplier);

            Assert.IsTrue(MotherShipEngineControlSystem.TrySetChannelPips(ship, EnginePowerChannel.FuelEfficiency, 7, out _));
            var highEff = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);
            Assert.Less(highEff.FuelBurnRateMultiplier, baseTel.FuelBurnRateMultiplier);

            Assert.IsTrue(MotherShipEngineControlSystem.TrySetChannelPips(ship, EnginePowerChannel.ReactorCooling, 8, out _));
            var highCool = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);
            Assert.Greater(highCool.RechargeRateMultiplier, baseTel.RechargeRateMultiplier);
            Assert.Less(highCool.CoreTemperatureKelvin, baseTel.CoreTemperatureKelvin);
        }

        // =========================================================================
        // 4. UPGRADES DOS 4 SUBSISTEMAS (WARP / TANQUE / ESTABILIZADOR / ESCUDO)
        // =========================================================================
        [Test]
        public void SubsystemUpgrades_AdvanceAllFourModules_ConsumeMaterials_AndUpdateStats()
        {
            var session = CreateRichSession(initialFuel: 10);
            var ship = session.Galaxy.Ship;
            var upg = session.Upgrades;
            var inv = session.Inventory;
            var mine = session.ResourceMine;

            // 1) Motor Warp: Nv 1 -> 2 libera Warp Tier 2 e amplia alcance
            var warpPreview = MotherShipEngineControlSystem.GetSubsystemPreview(ship, upg, inv, mine, ShipSubsystemType.WarpDrive);
            Assert.IsTrue(warpPreview.CanAfford);
            Assert.AreEqual(1, warpPreview.CurrentTier);
            Assert.AreEqual(2, warpPreview.NextTier);
            Assert.IsTrue(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.WarpDrive, out var wRes));
            Assert.AreEqual(2, upg.WarpDockLevel);
            Assert.AreEqual(2, ship.WarpTier(upg.WarpDockLevel));
            Assert.AreEqual(2, wRes.NewLevel);

            // 2) Tanque de Combustível: Nv 1 -> 2 -> 3 -> 4 -> 5 amplia MaxFuel (20 -> 30 -> 42 -> 56 -> 75)
            int[] expectedCaps = { 30, 42, 56, 75 };
            for (int i = 0; i < expectedCaps.Length; i++)
            {
                Assert.IsTrue(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.FuelTank, out _));
                Assert.AreEqual(expectedCaps[i], ship.MaxFuel);
            }
            // No nível máximo (5/5) bloqueia sem gastar recursos
            long goldBeforeCap = inv.Gold;
            Assert.IsFalse(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.FuelTank, out _));
            Assert.AreEqual(goldBeforeCap, inv.Gold);

            // 3) Estabilizador do Reator: reduz queima e temperatura, aumenta recarga
            var beforeStab = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);
            Assert.IsTrue(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.ReactorStabilizer, out _));
            var afterStab = MotherShipEngineControlSystem.ComputeTelemetry(ship, upg);
            Assert.AreEqual(2, ship.EngineConfig.ReactorStabilizerLevel);
            Assert.Greater(afterStab.RechargeRateMultiplier, beforeStab.RechargeRateMultiplier);
            Assert.Less(afterStab.FuelBurnRateMultiplier, beforeStab.FuelBurnRateMultiplier);
            Assert.Less(afterStab.CoreTemperatureKelvin, beforeStab.CoreTemperatureKelvin);

            // 4) Escudo Planetário: Nv 0 -> 1 (Tier 1) -> 3 (Tier 2)
            Assert.AreEqual(0, ship.ShieldTier(upg.PlanetaryShieldLevel));
            Assert.IsTrue(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.PlanetaryShield, out _));
            Assert.AreEqual(1, ship.ShieldTier(upg.PlanetaryShieldLevel));
            Assert.IsTrue(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.PlanetaryShield, out _));
            Assert.IsTrue(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.PlanetaryShield, out _));
            Assert.AreEqual(2, ship.ShieldTier(upg.PlanetaryShieldLevel));
        }

        [Test]
        public void SubsystemUpgrade_FailsAtomically_WhenResourcesOrSovereignsInsufficient()
        {
            var ship = new StarshipState();
            var upg = new BaseUpgradeManager();
            var inv = new InventorySystem { Gold = 50 }; // insuficiente
            var mine = new ResourceMineSystem { Metals = 1, Minerals = 1, OrganicMatter = 1 };

            Assert.IsFalse(MotherShipEngineControlSystem.TryUpgradeSubsystem(ship, upg, inv, mine, ShipSubsystemType.FuelTank, out _));
            Assert.AreEqual(1, ship.EngineConfig.FuelTankLevel);
            Assert.AreEqual(20, ship.MaxFuel);
            Assert.AreEqual(50, inv.Gold);
            Assert.AreEqual(1, mine.Metals);
        }

        // =========================================================================
        // 5. CONSOLE AAA UI TOOLKIT + ARTES + INTEGRAÇÃO DE SESSÃO
        // =========================================================================
        [Test]
        public void ReactorConsoleModal_LoadsBespokeArtAndUss_AndDrivesFullInteractiveWorkflow()
        {
            Assert.IsNotNull(Resources.Load<StyleSheet>(MotherShipQuantumAndCommsModal.StyleSheetResourcePath),
                "Stylesheet MotherShipReactorControl.uss deve existir em Resources/UI/.");
            Assert.IsNotNull(Resources.Load<Texture2D>(MotherShipQuantumAndCommsModal.BackgroundArtResourcePath),
                "Arte bg_reactor_console_chamber.png deve carregar via Resources.");
            Assert.IsNotNull(Resources.Load<Texture2D>(MotherShipQuantumAndCommsModal.ShellFrameArtResourcePath),
                "Moldura frame_reactor_console_shell.png deve carregar via Resources.");
            Assert.IsNull(typeof(MotherShipQuantumAndCommsModal).GetMethod("OpenDialogue"),
                "Modal do Núcleo Quântico nunca deve reintroduzir OpenDialogue.");

            var ui = CreateUiHost("ReactorConsoleInteractiveTest");
            var session = CreateRichSession(initialFuel: 6);
            int mutatedCount = 0;

            var modal = new MotherShipQuantumAndCommsModal(ui);
            modal.OpenReactorConsole(session, null, "Comandante Kael", onToast: null, onStateMutated: () => mutatedCount++);

            Assert.IsTrue(modal.IsOpen);
            Assert.IsNotNull(ui.Root.Q<Image>("ship_ouros_emblem"), "Emblema AAA oficial ship_ouros_emblem deve estar presente.");
            Assert.IsNotNull(ui.Root.Q<VisualElement>("ReactorCorePainter2D"), "Telemetria Painter2D do núcleo deve estar montada.");
            Assert.IsNotNull(ui.Root.Q<VisualElement>("ReactorPlasmaFuelGauge"), "Barra de plasma do combustível deve estar montada.");

            // 1) Aba Combustível: reabastecer +5 com Célula de Dobra (6 -> 11)
            modal.SelectTab(ReactorConsoleTab.Fuel);
            modal.SelectRefuelSource(FuelRefuelSource.WarpCells);
            modal.ExecuteRefuel(FuelRefuelBatch.Plus5);
            Assert.AreEqual(11, session.Galaxy.Ship.Fuel);
            Assert.AreEqual("11 / 20", ui.Root.Q<Label>("ReactorHoloFuelLabel").text);

            // 2) Aba Configuração do Motor: alternar para SOBRECARGA + aumentar Impulso
            modal.SelectTab(ReactorConsoleTab.EngineConfig);
            modal.ApplyDriveMode(MotherShipDriveMode.Overdrive);
            Assert.AreEqual(MotherShipDriveMode.Overdrive, session.Galaxy.Ship.EngineConfig.DriveMode);
            Assert.IsTrue(ui.Root.Q<Label>("ReactorHoloModePill").text.Contains("SOBRECARGA"));

            modal.SetPowerChannelPips(EnginePowerChannel.Thrusters, 7);
            Assert.AreEqual(7, session.Galaxy.Ship.EngineConfig.ThrusterPips);
            Assert.AreEqual("7 / 8", ui.Root.Q<Label>("CalVal_Thrusters").text);

            // 3) Aba Upgrades: evoluir Tanque de Combustível (20 -> 30) e Escudo Planetário (0 -> 1)
            modal.SelectTab(ReactorConsoleTab.Upgrades);
            modal.ExecuteSubsystemUpgrade(ShipSubsystemType.FuelTank);
            Assert.AreEqual(30, session.Galaxy.Ship.MaxFuel);

            modal.ExecuteSubsystemUpgrade(ShipSubsystemType.PlanetaryShield);
            Assert.AreEqual(1, session.Upgrades.PlanetaryShieldLevel);

            Assert.GreaterOrEqual(mutatedCount, 5);

            // Animação Tick(dt) executa limpa sem exceções
            modal.Tick(0.016f);
            modal.Tick(0.032f);

            modal.Close();
            Assert.IsFalse(modal.IsOpen);
        }

        [Test]
        public void ReactorConsoleModal_LegacyOpenReactorCore_StillOpensCleanAaaConsole()
        {
            var ui = CreateUiHost("ReactorLegacyOverloadTest");
            var modal = new MotherShipQuantumAndCommsModal(ui);
            modal.OpenReactorCore("NÚCLEO QUÂNTICO", "ESTÁVEL", 12, 20, 2, 1, "Terra Nova", 5000, null, "Vespera");

            Assert.IsTrue(modal.IsOpen);
            Assert.IsNotNull(ui.Root.Q<Image>("ship_ouros_emblem"));
            Assert.AreEqual("12 / 20", ui.Root.Q<Label>("ReactorHoloFuelLabel").text);
            modal.Close();
            Assert.IsFalse(modal.IsOpen);
        }
    }
}
