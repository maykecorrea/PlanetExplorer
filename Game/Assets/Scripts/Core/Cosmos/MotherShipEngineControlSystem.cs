using System;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    public enum MotherShipDriveMode
    {
        Eco = 0,
        Balanced = 1,
        Overdrive = 2
    }

    public enum EnginePowerChannel
    {
        Thrusters = 0,
        FuelEfficiency = 1,
        ReactorCooling = 2
    }

    public enum FuelRefuelSource
    {
        WarpCells = 0,
        Minerals = 1,
        Sovereigns = 2
    }

    public enum FuelRefuelBatch
    {
        Plus5 = 0,
        Plus10 = 1,
        Full = 2
    }

    public enum ShipSubsystemType
    {
        WarpDrive = 0,
        FuelTank = 1,
        ReactorStabilizer = 2,
        PlanetaryShield = 3
    }

    public enum ReactorOperationalState
    {
        Nominal = 0,
        EcoOptimal = 1,
        OverdriveActive = 2,
        LowFuel = 3,
        ThermalWarning = 4,
        FuelDepleted = 5
    }

    /// <summary>
    /// Estado serializável persistido em <see cref="StarshipState.EngineConfig"/> (salvo automaticamente
    /// dentro de <c>GameSaveSnapshot.Galaxy.Ship</c> sem alterar <c>GameSession.cs</c>).
    /// Guarda perfil de propulsão, alocação de energia do motor (12 pips) e níveis de tanque/estabilizador.
    /// </summary>
    [Serializable]
    public sealed class MotherShipEngineConfigState
    {
        public bool Initialized = true;
        public MotherShipDriveMode DriveMode = MotherShipDriveMode.Balanced;
        public int ThrusterPips = MotherShipEngineControlSystem.DefaultChannelPips;
        public int EfficiencyPips = MotherShipEngineControlSystem.DefaultChannelPips;
        public int CoolingPips = MotherShipEngineControlSystem.DefaultChannelPips;
        public int FuelTankLevel = 1;
        public int ReactorStabilizerLevel = 1;
    }

    public struct MotherShipEngineTelemetry
    {
        public int Fuel;
        public int MaxFuel;
        public float FuelRatio01;
        public int FuelPercentInt;

        public int WarpDockLevel;
        public int WarpTier;
        public float MaxWarpDistanceLy;
        public int WarpRouteDiscountPercent;

        public int PlanetaryShieldLevel;
        public int ShieldTier;

        public int FuelTankLevel;
        public float SpaceFlightMaxWarpFuel;

        public int ReactorStabilizerLevel;

        public MotherShipDriveMode DriveMode;
        public int ThrusterPips;
        public int EfficiencyPips;
        public int CoolingPips;

        public float CruiseSpeedMultiplier;
        public float WarpSpeedMultiplier;
        public float FuelBurnRateMultiplier;
        public float RechargeRateMultiplier;
        public float ThermalLoad01;
        public int CoreTemperatureKelvin;

        public SpacePropulsionProfile EquivalentSpaceProfile;
        public ReactorOperationalState OperationalState;
    }

    /// <summary>
    /// Modificadores reais de voo 3D derivados da configuração do Reator/Motor da Nave-Mãe.
    /// Consumidos diretamente por <see cref="SpaceFlightPhysicsWorld.ApplyEngineConfig"/>.
    /// </summary>
    public struct MotherShipFlightModifiers
    {
        public float MaxWarpFuelBonus;
        public float ThrustMultiplier;
        public float BoostMultiplier;
        public float WarpSpeedMultiplier;
        public float WarpFuelBurnMultiplier;
        public float WarpFuelRegenMultiplier;
        public SpacePropulsionProfile EquivalentSpaceProfile;
        public float ThermalLoad01;
    }

    public struct FuelRefuelQuote
    {
        public FuelRefuelSource Source;
        public FuelRefuelBatch Batch;
        public bool IsTankFull;
        public bool CanRefuel;
        public int FuelGain;
        public int ResultFuel;
        public int MaxFuel;
        public int CostAmount;
        public long AvailableAmount;
        public string CostUnitPt;
        public string CostUnitEn;
        public string BlockedReasonPt;
        public string BlockedReasonEn;
    }

    public struct FuelRefuelResult
    {
        public bool Ok;
        public FuelRefuelSource Source;
        public FuelRefuelBatch Batch;
        public int FuelAdded;
        public int NewFuel;
        public int MaxFuel;
        public int CostSpent;
        public string MessagePt;
        public string MessageEn;
    }

    public struct ShipSubsystemPreview
    {
        public ShipSubsystemType Subsystem;
        public string TitlePt;
        public string TitleEn;
        public string SubtitlePt;
        public string SubtitleEn;

        public int CurrentLevel;
        public int MaxLevel;
        public bool IsMaxLevel;
        public int CurrentTier;
        public int NextTier;

        public int GoldCost;
        public int MetalsCost;
        public int MineralsCost;
        public int OrganicCost;

        public long HaveGold;
        public int HaveMetals;
        public int HaveMinerals;
        public int HaveOrganic;

        public bool CanAfford;
        public string BlockedReasonPt;
        public string BlockedReasonEn;

        public string CurrentPrimaryStatPt;
        public string NextPrimaryStatPt;
        public string CurrentSecondaryStatPt;
        public string NextSecondaryStatPt;
        public string DeltaSummaryPt;
    }

    public struct ShipSubsystemUpgradeResult
    {
        public bool Ok;
        public ShipSubsystemType Subsystem;
        public int PreviousLevel;
        public int NewLevel;
        public string MessagePt;
        public string MessageEn;
    }

    /// <summary>
    /// Snapshot imutável de comparação Antes/Depois de uma evolução de subsistema da Nave-Mãe,
    /// derivado diretamente das fórmulas oficiais de telemetria e níveis de módulo em Core.
    /// </summary>
    public sealed class SubsystemUpgradeComparisonSnapshot
    {
        public ShipSubsystemType Subsystem { get; }
        public int FromTier { get; }
        public int ToTier { get; }
        public string TitlePt { get; }
        public string TitleEn { get; }
        public string BeforeLine1Pt { get; }
        public string AfterLine1Pt { get; }
        public string BeforeLine1En { get; }
        public string AfterLine1En { get; }
        public string BeforeLine2Pt { get; }
        public string AfterLine2Pt { get; }
        public string BeforeLine2En { get; }
        public string AfterLine2En { get; }
        public string DeltaHeadlinePt { get; }
        public string DeltaHeadlineEn { get; }

        public SubsystemUpgradeComparisonSnapshot(
            ShipSubsystemType subsystem,
            int fromTier,
            int toTier,
            string titlePt,
            string titleEn,
            string beforeLine1Pt,
            string afterLine1Pt,
            string beforeLine1En,
            string afterLine1En,
            string beforeLine2Pt,
            string afterLine2Pt,
            string beforeLine2En,
            string afterLine2En,
            string deltaHeadlinePt,
            string deltaHeadlineEn)
        {
            Subsystem = subsystem;
            FromTier = fromTier;
            ToTier = toTier;
            TitlePt = titlePt;
            TitleEn = titleEn;
            BeforeLine1Pt = beforeLine1Pt;
            AfterLine1Pt = afterLine1Pt;
            BeforeLine1En = beforeLine1En;
            AfterLine1En = afterLine1En;
            BeforeLine2Pt = beforeLine2Pt;
            AfterLine2Pt = afterLine2Pt;
            BeforeLine2En = beforeLine2En;
            AfterLine2En = afterLine2En;
            DeltaHeadlinePt = deltaHeadlinePt;
            DeltaHeadlineEn = deltaHeadlineEn;
        }
    }

    /// <summary>
    /// Núcleo puro (C# Core, zero UnityEngine) de administração do Combustível de Dobra,
    /// Configuração do Motor, Alocação de Energia do Reator e Evolução de Subsistemas da Nave-Mãe.
    /// </summary>
    public static class MotherShipEngineControlSystem
    {
        public const int TotalPowerBudgetPips = 12;
        public const int MinChannelPips = 1;
        public const int MaxChannelPips = 8;
        public const int DefaultChannelPips = 4;

        public const int MaxFuelTankLevel = 5;
        public const int MaxReactorStabilizerLevel = 5;

        public const string WarpCellItemId = "item_warp_fuel";
        public const int FuelPerWarpCell = 5;
        public const int SovereignsPerFuelUnit = 18;
        public const int MineralsPerFiveFuel = 2;

        private static readonly int[] TankCapacityByLevel = { 20, 30, 42, 56, 75 };
        private static readonly float[] SpaceWarpFuelBonusByLevel = { 0f, 25f, 55f, 90f, 140f };

        private static readonly (int gold, int metals, int organic, int minerals)[] TankUpgradeCosts =
        {
            (350, 8, 0, 10),    // Nv. 1 -> 2
            (700, 16, 0, 20),   // Nv. 2 -> 3
            (1150, 26, 0, 32),  // Nv. 3 -> 4
            (1750, 38, 0, 48)   // Nv. 4 -> 5
        };

        private static readonly (int gold, int metals, int organic, int minerals)[] StabilizerUpgradeCosts =
        {
            (420, 10, 0, 12),   // Nv. 1 -> 2
            (840, 20, 0, 24),   // Nv. 2 -> 3
            (1360, 30, 0, 36),  // Nv. 3 -> 4
            (2050, 44, 0, 52)   // Nv. 4 -> 5
        };

        public static int GetMaxFuelForTankLevel(int tankLevel)
        {
            int idx = ClampInt(tankLevel, 1, MaxFuelTankLevel) - 1;
            return TankCapacityByLevel[idx];
        }

        public static float GetSpaceWarpFuelBonusForTankLevel(int tankLevel)
        {
            int idx = ClampInt(tankLevel, 1, MaxFuelTankLevel) - 1;
            return SpaceWarpFuelBonusByLevel[idx];
        }

        public static int ComputeMineralRefuelCost(int fuelGain)
        {
            if (fuelGain <= 0) return 0;
            return Math.Max(1, (int)Math.Ceiling(fuelGain * (double)MineralsPerFiveFuel / 5.0));
        }

        public static int ComputeWarpCellRefuelCost(int fuelGain)
        {
            if (fuelGain <= 0) return 0;
            return Math.Max(1, (int)Math.Ceiling(fuelGain / (double)FuelPerWarpCell));
        }

        public static int ComputeSovereignRefuelCost(int fuelGain)
        {
            if (fuelGain <= 0) return 0;
            return fuelGain * SovereignsPerFuelUnit;
        }

        /// <summary>
        /// Garante estado válido e retrocompatível para saves legados (onde <c>EngineConfig</c> veio nulo ou zerado).
        /// </summary>
        public static MotherShipEngineConfigState EnsureConfig(StarshipState ship)
        {
            if (ship == null)
                return new MotherShipEngineConfigState();

            if (ship.EngineConfig == null)
                ship.EngineConfig = new MotherShipEngineConfigState();

            var cfg = ship.EngineConfig;
            bool uninitializedLegacy = !cfg.Initialized
                || (cfg.ThrusterPips == 0 && cfg.EfficiencyPips == 0 && cfg.CoolingPips == 0);

            if (uninitializedLegacy)
            {
                cfg.DriveMode = MotherShipDriveMode.Balanced;
                cfg.ThrusterPips = DefaultChannelPips;
                cfg.EfficiencyPips = DefaultChannelPips;
                cfg.CoolingPips = DefaultChannelPips;
                cfg.FuelTankLevel = Math.Max(1, cfg.FuelTankLevel);
                cfg.ReactorStabilizerLevel = Math.Max(1, cfg.ReactorStabilizerLevel);
                cfg.Initialized = true;
            }

            if ((int)cfg.DriveMode < 0 || (int)cfg.DriveMode > (int)MotherShipDriveMode.Overdrive)
                cfg.DriveMode = MotherShipDriveMode.Balanced;

            cfg.FuelTankLevel = ClampInt(cfg.FuelTankLevel, 1, MaxFuelTankLevel);
            cfg.ReactorStabilizerLevel = ClampInt(cfg.ReactorStabilizerLevel, 1, MaxReactorStabilizerLevel);
            NormalizePowerAllocation(cfg);

            int tankCap = GetMaxFuelForTankLevel(cfg.FuelTankLevel);
            if (ship.MaxFuel < tankCap)
                ship.MaxFuel = tankCap;
            ship.Fuel = ClampInt(ship.Fuel, 0, Math.Max(1, ship.MaxFuel));

            return cfg;
        }

        private static void NormalizePowerAllocation(MotherShipEngineConfigState cfg)
        {
            cfg.ThrusterPips = ClampInt(cfg.ThrusterPips, MinChannelPips, MaxChannelPips);
            cfg.EfficiencyPips = ClampInt(cfg.EfficiencyPips, MinChannelPips, MaxChannelPips);
            cfg.CoolingPips = ClampInt(cfg.CoolingPips, MinChannelPips, MaxChannelPips);

            int guard = 0;
            while (cfg.ThrusterPips + cfg.EfficiencyPips + cfg.CoolingPips > TotalPowerBudgetPips && guard++ < 32)
            {
                if (cfg.ThrusterPips >= cfg.EfficiencyPips && cfg.ThrusterPips >= cfg.CoolingPips && cfg.ThrusterPips > MinChannelPips)
                    cfg.ThrusterPips--;
                else if (cfg.EfficiencyPips >= cfg.CoolingPips && cfg.EfficiencyPips > MinChannelPips)
                    cfg.EfficiencyPips--;
                else if (cfg.CoolingPips > MinChannelPips)
                    cfg.CoolingPips--;
            }

            guard = 0;
            while (cfg.ThrusterPips + cfg.EfficiencyPips + cfg.CoolingPips < TotalPowerBudgetPips && guard++ < 32)
            {
                if (cfg.CoolingPips <= cfg.EfficiencyPips && cfg.CoolingPips <= cfg.ThrusterPips && cfg.CoolingPips < MaxChannelPips)
                    cfg.CoolingPips++;
                else if (cfg.EfficiencyPips <= cfg.ThrusterPips && cfg.EfficiencyPips < MaxChannelPips)
                    cfg.EfficiencyPips++;
                else if (cfg.ThrusterPips < MaxChannelPips)
                    cfg.ThrusterPips++;
            }
        }

        public static void SetDriveMode(StarshipState ship, MotherShipDriveMode mode, bool applyRecommendedAllocation = false)
        {
            var cfg = EnsureConfig(ship);
            cfg.DriveMode = mode;
            if (applyRecommendedAllocation)
                ApplyRecommendedAllocation(ship, mode);
        }

        public static void ApplyRecommendedAllocation(StarshipState ship, MotherShipDriveMode mode)
        {
            var cfg = EnsureConfig(ship);
            cfg.DriveMode = mode;
            switch (mode)
            {
                case MotherShipDriveMode.Eco:
                    cfg.ThrusterPips = 2;
                    cfg.EfficiencyPips = 5;
                    cfg.CoolingPips = 5;
                    break;
                case MotherShipDriveMode.Overdrive:
                    cfg.ThrusterPips = 7;
                    cfg.EfficiencyPips = 2;
                    cfg.CoolingPips = 3;
                    break;
                default:
                    cfg.ThrusterPips = 4;
                    cfg.EfficiencyPips = 4;
                    cfg.CoolingPips = 4;
                    break;
            }
        }

        public static void ResetAllocationBalanced(StarshipState ship)
        {
            var cfg = EnsureConfig(ship);
            cfg.ThrusterPips = DefaultChannelPips;
            cfg.EfficiencyPips = DefaultChannelPips;
            cfg.CoolingPips = DefaultChannelPips;
        }

        public static int GetChannelPips(StarshipState ship, EnginePowerChannel channel)
        {
            var cfg = EnsureConfig(ship);
            switch (channel)
            {
                case EnginePowerChannel.Thrusters: return cfg.ThrusterPips;
                case EnginePowerChannel.FuelEfficiency: return cfg.EfficiencyPips;
                default: return cfg.CoolingPips;
            }
        }

        private static void SetChannelPipsInternal(MotherShipEngineConfigState cfg, EnginePowerChannel channel, int value)
        {
            switch (channel)
            {
                case EnginePowerChannel.Thrusters: cfg.ThrusterPips = value; break;
                case EnginePowerChannel.FuelEfficiency: cfg.EfficiencyPips = value; break;
                case EnginePowerChannel.ReactorCooling: cfg.CoolingPips = value; break;
            }
        }

        /// <summary>
        /// Ajusta um canal de calibração do motor mantendo o orçamento total fixo em 12 pips (1..8 por canal).
        /// </summary>
        public static bool TryAdjustAllocation(StarshipState ship, EnginePowerChannel channel, int delta, out string feedbackPt)
        {
            var cfg = EnsureConfig(ship);
            if (delta == 0)
            {
                feedbackPt = "Alocação inalterada.";
                return false;
            }

            int steps = Math.Abs(delta);
            int dir = delta > 0 ? 1 : -1;
            int moved = 0;

            for (int s = 0; s < steps; s++)
            {
                int cur = GetChannelPips(ship, channel);
                if (dir > 0)
                {
                    if (cur >= MaxChannelPips) break;
                    if (!TryFindDonorChannel(cfg, channel, out var donor)) break;
                    int donorVal = GetChannelPips(ship, donor);
                    SetChannelPipsInternal(cfg, donor, donorVal - 1);
                    SetChannelPipsInternal(cfg, channel, cur + 1);
                    moved++;
                }
                else
                {
                    if (cur <= MinChannelPips) break;
                    if (!TryFindReceiverChannel(cfg, channel, out var receiver)) break;
                    int recVal = GetChannelPips(ship, receiver);
                    SetChannelPipsInternal(cfg, receiver, recVal + 1);
                    SetChannelPipsInternal(cfg, channel, cur - 1);
                    moved++;
                }
            }

            if (moved == 0)
            {
                feedbackPt = dir > 0
                    ? $"{GetChannelNamePt(channel)} já está no limite máximo ({MaxChannelPips}/{MaxChannelPips})."
                    : $"{GetChannelNamePt(channel)} já está no limite mínimo ({MinChannelPips}/{MaxChannelPips}).";
                return false;
            }

            feedbackPt = $"{GetChannelNamePt(channel)} ajustado para {GetChannelPips(ship, channel)}/{MaxChannelPips} (Orçamento {TotalPowerBudgetPips}/{TotalPowerBudgetPips}).";
            return true;
        }

        public static bool TrySetChannelPips(StarshipState ship, EnginePowerChannel channel, int targetPips, out string feedbackPt)
        {
            EnsureConfig(ship);
            int clamped = ClampInt(targetPips, MinChannelPips, MaxChannelPips);
            int cur = GetChannelPips(ship, channel);
            if (clamped == cur)
            {
                feedbackPt = $"{GetChannelNamePt(channel)} já está em {cur}/{MaxChannelPips}.";
                return false;
            }
            return TryAdjustAllocation(ship, channel, clamped - cur, out feedbackPt);
        }

        private static bool TryFindDonorChannel(MotherShipEngineConfigState cfg, EnginePowerChannel exclude, out EnginePowerChannel donor)
        {
            donor = exclude;
            int best = MinChannelPips;
            // Ordem determinística: retira primeiro do outro canal com mais pips; em empate, prioriza Eficiência -> Resfriamento -> Impulso
            EnginePowerChannel[] candidates =
            {
                EnginePowerChannel.FuelEfficiency,
                EnginePowerChannel.ReactorCooling,
                EnginePowerChannel.Thrusters
            };
            bool found = false;
            for (int i = 0; i < candidates.Length; i++)
            {
                var c = candidates[i];
                if (c == exclude) continue;
                int v = GetChannelPipsRaw(cfg, c);
                if (v > best)
                {
                    best = v;
                    donor = c;
                    found = true;
                }
            }
            return found;
        }

        private static bool TryFindReceiverChannel(MotherShipEngineConfigState cfg, EnginePowerChannel exclude, out EnginePowerChannel receiver)
        {
            receiver = exclude;
            int lowest = MaxChannelPips;
            EnginePowerChannel[] candidates =
            {
                EnginePowerChannel.ReactorCooling,
                EnginePowerChannel.FuelEfficiency,
                EnginePowerChannel.Thrusters
            };
            bool found = false;
            for (int i = 0; i < candidates.Length; i++)
            {
                var c = candidates[i];
                if (c == exclude) continue;
                int v = GetChannelPipsRaw(cfg, c);
                if (v < lowest)
                {
                    lowest = v;
                    receiver = c;
                    found = true;
                }
            }
            return found;
        }

        private static int GetChannelPipsRaw(MotherShipEngineConfigState cfg, EnginePowerChannel c)
        {
            switch (c)
            {
                case EnginePowerChannel.Thrusters: return cfg.ThrusterPips;
                case EnginePowerChannel.FuelEfficiency: return cfg.EfficiencyPips;
                default: return cfg.CoolingPips;
            }
        }

        /// <summary>
        /// Calcula todos os multiplicadores reais de velocidade, consumo, recarga e carga térmica do Reator.
        /// </summary>
        public static MotherShipEngineTelemetry ComputeTelemetry(StarshipState ship, BaseUpgradeManager upgrades)
        {
            var cfg = EnsureConfig(ship);
            int warpDockLv = ClampInt(upgrades != null ? upgrades.WarpDockLevel : 1, 1, 5);
            int shieldLv = ClampInt(upgrades != null ? upgrades.PlanetaryShieldLevel : 0, 0, 5);
            int safeMaxFuel = Math.Max(1, ship != null ? ship.MaxFuel : GetMaxFuelForTankLevel(cfg.FuelTankLevel));
            int clampedFuel = ClampInt(ship != null ? ship.Fuel : 0, 0, safeMaxFuel);

            return ComputeTelemetryInternal(
                fuel: clampedFuel,
                maxFuel: safeMaxFuel,
                warpDockLevel: warpDockLv,
                shieldLevel: shieldLv,
                tankLevel: cfg.FuelTankLevel,
                stabilizerLevel: cfg.ReactorStabilizerLevel,
                mode: cfg.DriveMode,
                thrusterPips: cfg.ThrusterPips,
                efficiencyPips: cfg.EfficiencyPips,
                coolingPips: cfg.CoolingPips,
                ship: ship);
        }

        private static MotherShipEngineTelemetry ComputeTelemetryInternal(
            int fuel,
            int maxFuel,
            int warpDockLevel,
            int shieldLevel,
            int tankLevel,
            int stabilizerLevel,
            MotherShipDriveMode mode,
            int thrusterPips,
            int efficiencyPips,
            int coolingPips,
            StarshipState ship)
        {
            float modeCruise;
            float modeWarp;
            float modeBurn;
            float modeRecharge;
            float modeHeat;
            SpacePropulsionProfile spaceProfile;

            switch (mode)
            {
                case MotherShipDriveMode.Eco:
                    modeCruise = 0.85f;
                    modeWarp = 0.90f;
                    modeBurn = 0.68f;
                    modeRecharge = 1.28f;
                    modeHeat = 0.44f;
                    spaceProfile = SpacePropulsionProfile.Tactical;
                    break;
                case MotherShipDriveMode.Overdrive:
                    modeCruise = 1.32f;
                    modeWarp = 1.28f;
                    modeBurn = 1.42f;
                    modeRecharge = 0.80f;
                    modeHeat = 0.86f;
                    spaceProfile = SpacePropulsionProfile.Overdrive;
                    break;
                default: // Balanced
                    modeCruise = 1.00f;
                    modeWarp = 1.00f;
                    modeBurn = 1.00f;
                    modeRecharge = 1.00f;
                    modeHeat = 0.62f;
                    spaceProfile = SpacePropulsionProfile.Cruise;
                    break;
            }

            float thrusterDelta = thrusterPips - DefaultChannelPips;
            float effDelta = efficiencyPips - DefaultChannelPips;
            float coolDelta = coolingPips - DefaultChannelPips;

            float warpBonusCruise = 1f + (warpDockLevel - 1) * 0.06f;
            float warpBonusSpeed = 1f + (warpDockLevel - 1) * 0.09f;
            float stabBonusCruise = 1f + (stabilizerLevel - 1) * 0.025f;
            float stabBonusWarp = 1f + (stabilizerLevel - 1) * 0.03f;

            float cruiseMult = ClampFloat(modeCruise * (1f + thrusterDelta * 0.055f) * warpBonusCruise * stabBonusCruise, 0.55f, 2.40f);
            float warpMult = ClampFloat(modeWarp * (1f + thrusterDelta * 0.065f) * warpBonusSpeed * stabBonusWarp, 0.60f, 2.65f);

            float burnMult = ClampFloat(
                modeBurn * (1f - effDelta * 0.065f) * (1f - (stabilizerLevel - 1) * 0.045f),
                0.35f,
                1.85f);

            float rechargeMult = ClampFloat(
                modeRecharge * (1f + coolDelta * 0.08f) * (1f + (stabilizerLevel - 1) * 0.11f),
                0.45f,
                2.60f);

            float thermalLoad = ClampFloat(
                modeHeat + thrusterDelta * 0.045f - coolDelta * 0.065f - (stabilizerLevel - 1) * 0.05f,
                0.12f,
                1.00f);

            int tempKelvin = (int)Math.Round(320f + thermalLoad * 960f);
            float fuelRatio = maxFuel > 0 ? ClampFloat(fuel / (float)maxFuel, 0f, 1f) : 0f;

            int warpTier = ship != null ? ship.WarpTier(warpDockLevel) : (warpDockLevel >= 4 ? 3 : warpDockLevel >= 2 ? 2 : 1);
            float maxDist = ship != null ? ship.MaxWarpDistance(warpDockLevel) : (22f + (warpDockLevel - 1) * 14f);
            int shieldTier = ship != null ? ship.ShieldTier(shieldLevel) : (shieldLevel >= 3 ? 2 : shieldLevel >= 1 ? 1 : 0);
            int routeDiscountPct = (int)Math.Round((1f - Math.Max(0.45f, 1.0f - (warpDockLevel - 1) * 0.12f)) * 100f);

            ReactorOperationalState opState;
            if (fuel <= 0)
                opState = ReactorOperationalState.FuelDepleted;
            else if (thermalLoad >= 0.88f)
                opState = ReactorOperationalState.ThermalWarning;
            else if (fuelRatio <= 0.25f)
                opState = ReactorOperationalState.LowFuel;
            else if (mode == MotherShipDriveMode.Overdrive)
                opState = ReactorOperationalState.OverdriveActive;
            else if (mode == MotherShipDriveMode.Eco)
                opState = ReactorOperationalState.EcoOptimal;
            else
                opState = ReactorOperationalState.Nominal;

            return new MotherShipEngineTelemetry
            {
                Fuel = fuel,
                MaxFuel = maxFuel,
                FuelRatio01 = fuelRatio,
                FuelPercentInt = (int)Math.Round(fuelRatio * 100f),
                WarpDockLevel = warpDockLevel,
                WarpTier = warpTier,
                MaxWarpDistanceLy = maxDist,
                WarpRouteDiscountPercent = routeDiscountPct,
                PlanetaryShieldLevel = shieldLevel,
                ShieldTier = shieldTier,
                FuelTankLevel = tankLevel,
                SpaceFlightMaxWarpFuel = MothershipLoadoutSystem.BaseMaxWarpFuel + GetSpaceWarpFuelBonusForTankLevel(tankLevel),
                ReactorStabilizerLevel = stabilizerLevel,
                DriveMode = mode,
                ThrusterPips = thrusterPips,
                EfficiencyPips = efficiencyPips,
                CoolingPips = coolingPips,
                CruiseSpeedMultiplier = cruiseMult,
                WarpSpeedMultiplier = warpMult,
                FuelBurnRateMultiplier = burnMult,
                RechargeRateMultiplier = rechargeMult,
                ThermalLoad01 = thermalLoad,
                CoreTemperatureKelvin = tempKelvin,
                EquivalentSpaceProfile = spaceProfile,
                OperationalState = opState
            };
        }

        /// <summary>
        /// Deriva os modificadores físicos reais (empuxo, boost, dobra, queima, recarga e bônus de tanque)
        /// a partir de <see cref="MotherShipEngineConfigState"/> para aplicação direta no <see cref="SpaceFlightPhysicsWorld"/>.
        /// </summary>
        public static MotherShipFlightModifiers ComputeFlightModifiers(MotherShipEngineConfigState config)
        {
            var tempShip = new StarshipState { EngineConfig = config ?? new MotherShipEngineConfigState() };
            return ComputeFlightModifiers(tempShip);
        }

        public static MotherShipFlightModifiers ComputeFlightModifiers(StarshipState ship)
        {
            var cfg = EnsureConfig(ship);
            var tel = ComputeTelemetryInternal(
                fuel: ship != null ? ship.Fuel : 0,
                maxFuel: Math.Max(1, ship != null ? ship.MaxFuel : GetMaxFuelForTankLevel(cfg.FuelTankLevel)),
                warpDockLevel: 1,
                shieldLevel: 0,
                tankLevel: cfg.FuelTankLevel,
                stabilizerLevel: cfg.ReactorStabilizerLevel,
                mode: cfg.DriveMode,
                thrusterPips: cfg.ThrusterPips,
                efficiencyPips: cfg.EfficiencyPips,
                coolingPips: cfg.CoolingPips,
                ship: ship);

            float boostMult = ClampFloat(1f + (tel.CruiseSpeedMultiplier - 1f) * 0.65f, 0.72f, 1.65f);
            return new MotherShipFlightModifiers
            {
                MaxWarpFuelBonus = GetSpaceWarpFuelBonusForTankLevel(cfg.FuelTankLevel),
                ThrustMultiplier = tel.CruiseSpeedMultiplier,
                BoostMultiplier = boostMult,
                WarpSpeedMultiplier = tel.WarpSpeedMultiplier,
                WarpFuelBurnMultiplier = tel.FuelBurnRateMultiplier,
                WarpFuelRegenMultiplier = tel.RechargeRateMultiplier,
                EquivalentSpaceProfile = tel.EquivalentSpaceProfile,
                ThermalLoad01 = tel.ThermalLoad01
            };
        }

        // =========================================================================
        // REABASTECIMENTO DE COMBUSTÍVEL DE DOBRA (+5 / +10 / COMPLETAR 100%)
        // =========================================================================
        public static FuelRefuelQuote QuoteRefuel(
            StarshipState ship,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            FuelRefuelSource source,
            FuelRefuelBatch batch)
        {
            EnsureConfig(ship);
            int maxFuel = Math.Max(1, ship != null ? ship.MaxFuel : 20);
            int curFuel = ClampInt(ship != null ? ship.Fuel : 0, 0, maxFuel);
            int missing = Math.Max(0, maxFuel - curFuel);

            long avail = GetAvailableRefuelResource(inv, resourceMine, source);
            GetRefuelUnitLabels(source, out string unitPt, out string unitEn);

            if (missing <= 0)
            {
                return new FuelRefuelQuote
                {
                    Source = source,
                    Batch = batch,
                    IsTankFull = true,
                    CanRefuel = false,
                    FuelGain = 0,
                    ResultFuel = curFuel,
                    MaxFuel = maxFuel,
                    CostAmount = 0,
                    AvailableAmount = avail,
                    CostUnitPt = unitPt,
                    CostUnitEn = unitEn,
                    BlockedReasonPt = "Tanque de dobra já está em 100%.",
                    BlockedReasonEn = "Warp fuel tank is already at 100%."
                };
            }

            int requested = batch == FuelRefuelBatch.Plus5 ? 5 : (batch == FuelRefuelBatch.Plus10 ? 10 : missing);
            int gain = Math.Min(missing, requested);

            int cost;
            switch (source)
            {
                case FuelRefuelSource.WarpCells:
                    cost = ComputeWarpCellRefuelCost(gain);
                    break;
                case FuelRefuelSource.Minerals:
                    cost = ComputeMineralRefuelCost(gain);
                    break;
                default:
                    cost = ComputeSovereignRefuelCost(gain);
                    break;
            }

            bool affordable = avail >= cost;
            return new FuelRefuelQuote
            {
                Source = source,
                Batch = batch,
                IsTankFull = false,
                CanRefuel = affordable && gain > 0,
                FuelGain = gain,
                ResultFuel = Math.Min(maxFuel, curFuel + gain),
                MaxFuel = maxFuel,
                CostAmount = cost,
                AvailableAmount = avail,
                CostUnitPt = unitPt,
                CostUnitEn = unitEn,
                BlockedReasonPt = affordable ? "" : $"Necessário: {cost:N0} {unitPt} (disponível: {avail:N0}).",
                BlockedReasonEn = affordable ? "" : $"Required: {cost:N0} {unitEn} (available: {avail:N0})."
            };
        }

        public static bool TryRefuel(
            StarshipState ship,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            FuelRefuelSource source,
            FuelRefuelBatch batch,
            out FuelRefuelResult result)
        {
            if (ship == null || inv == null)
            {
                result = new FuelRefuelResult
                {
                    Ok = false,
                    Source = source,
                    Batch = batch,
                    MessagePt = "Sistema da Nave-Mãe indisponível para reabastecimento.",
                    MessageEn = "Mothership system unavailable for refueling."
                };
                return false;
            }

            var quote = QuoteRefuel(ship, inv, resourceMine, source, batch);
            if (!quote.CanRefuel)
            {
                result = new FuelRefuelResult
                {
                    Ok = false,
                    Source = source,
                    Batch = batch,
                    FuelAdded = 0,
                    NewFuel = ship.Fuel,
                    MaxFuel = ship.MaxFuel,
                    CostSpent = 0,
                    MessagePt = quote.BlockedReasonPt,
                    MessageEn = quote.BlockedReasonEn
                };
                return false;
            }

            bool spent;
            switch (source)
            {
                case FuelRefuelSource.WarpCells:
                    spent = inv.RemoveItem(WarpCellItemId, quote.CostAmount);
                    break;
                case FuelRefuelSource.Minerals:
                    spent = ConsumePlanetaryResource(inv, resourceMine, PlanetResourceType.Minerals, quote.CostAmount);
                    break;
                default:
                    if (inv.Gold >= quote.CostAmount)
                    {
                        inv.Gold -= quote.CostAmount;
                        spent = true;
                    }
                    else
                    {
                        spent = false;
                    }
                    break;
            }

            if (!spent)
            {
                result = new FuelRefuelResult
                {
                    Ok = false,
                    Source = source,
                    Batch = batch,
                    NewFuel = ship.Fuel,
                    MaxFuel = ship.MaxFuel,
                    MessagePt = quote.BlockedReasonPt,
                    MessageEn = quote.BlockedReasonEn
                };
                return false;
            }

            ship.Fuel = Math.Min(ship.MaxFuel, ship.Fuel + quote.FuelGain);
            result = new FuelRefuelResult
            {
                Ok = true,
                Source = source,
                Batch = batch,
                FuelAdded = quote.FuelGain,
                NewFuel = ship.Fuel,
                MaxFuel = ship.MaxFuel,
                CostSpent = quote.CostAmount,
                MessagePt = $"Combustível de Dobra +{quote.FuelGain} ({ship.Fuel}/{ship.MaxFuel}) · -{quote.CostAmount:N0} {quote.CostUnitPt}.",
                MessageEn = $"Warp Fuel +{quote.FuelGain} ({ship.Fuel}/{ship.MaxFuel}) · -{quote.CostAmount:N0} {quote.CostUnitEn}."
            };
            return true;
        }

        public const int EmergencyWarpFuelGrant = 5;

        /// <summary>
        /// Verdadeiro somente em estado real de softlock: tanque zerado (0), zero células de dobra,
        /// minerais insuficientes e SOB insuficientes para reabastecer sequer 1 unidade.
        /// </summary>
        public static bool CanTriggerEmergencyWarpRecovery(StarshipState ship, InventorySystem inv, ResourceMineSystem resourceMine)
        {
            if (ship == null) return false;
            EnsureConfig(ship);
            if (ship.Fuel > 0) return false;
            if (inv != null && inv.GetCount(WarpCellItemId) >= 1) return false;
            if (GetAvailableResource(inv, resourceMine, PlanetResourceType.Minerals) >= ComputeMineralRefuelCost(1)) return false;
            if (inv != null && inv.Gold >= ComputeSovereignRefuelCost(1)) return false;
            return true;
        }

        /// <summary>
        /// Aciona os coletores solares de emergência (+5 Combustível de Dobra gratuito) quando o jogador
        /// está realmente travado em Fuel == 0 sem células, minerais ou SOB.
        /// </summary>
        public static bool TryEmergencyWarpRecovery(
            StarshipState ship,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            out FuelRefuelResult result)
        {
            if (ship == null)
            {
                result = new FuelRefuelResult
                {
                    Ok = false,
                    MessagePt = "Sistema da Nave-Mãe indisponível para recuperação de emergência.",
                    MessageEn = "Mothership system unavailable for emergency recovery."
                };
                return false;
            }

            EnsureConfig(ship);
            if (!CanTriggerEmergencyWarpRecovery(ship, inv, resourceMine))
            {
                string reasonPt = ship.Fuel > 0
                    ? "Recuperação de emergência disponível apenas com o tanque zerado (0)."
                    : "Você ainda possui Células de Dobra, Minerais ou SOB para reabastecer normalmente.";
                string reasonEn = ship.Fuel > 0
                    ? "Emergency recovery is only available when the warp tank is depleted (0)."
                    : "You still have Warp Cells, Minerals or SOB to refuel normally.";
                result = new FuelRefuelResult
                {
                    Ok = false,
                    NewFuel = ship.Fuel,
                    MaxFuel = ship.MaxFuel,
                    MessagePt = reasonPt,
                    MessageEn = reasonEn
                };
                return false;
            }

            int grant = Math.Min(Math.Max(1, ship.MaxFuel), EmergencyWarpFuelGrant);
            ship.Fuel = Math.Min(ship.MaxFuel, ship.Fuel + grant);
            result = new FuelRefuelResult
            {
                Ok = true,
                FuelAdded = grant,
                NewFuel = ship.Fuel,
                MaxFuel = ship.MaxFuel,
                CostSpent = 0,
                MessagePt = $"Coletores solares de emergência acionados! +{grant} Combustível de Dobra ({ship.Fuel}/{ship.MaxFuel}).",
                MessageEn = $"Emergency solar collectors engaged! +{grant} Warp Fuel ({ship.Fuel}/{ship.MaxFuel})."
            };
            return true;
        }

        public static long GetAvailableRefuelResource(InventorySystem inv, ResourceMineSystem resourceMine, FuelRefuelSource source)
        {
            switch (source)
            {
                case FuelRefuelSource.WarpCells:
                    return inv != null ? inv.GetCount(WarpCellItemId) : 0;
                case FuelRefuelSource.Minerals:
                    return GetAvailableResource(inv, resourceMine, PlanetResourceType.Minerals);
                default:
                    return inv != null ? inv.Gold : 0;
            }
        }

        public static int GetAvailableResource(InventorySystem inv, ResourceMineSystem resourceMine, PlanetResourceType type)
        {
            int mineAmt = resourceMine != null ? Math.Max(0, resourceMine.GetResourceAmount(type)) : 0;
            int invAmt = inv != null ? Math.Max(0, inv.GetCount(ResourceMineSystem.GetResourceItemId(type))) : 0;
            return Math.Max(mineAmt, invAmt);
        }

        private static bool ConsumePlanetaryResource(InventorySystem inv, ResourceMineSystem resourceMine, PlanetResourceType type, int amount)
        {
            if (amount <= 0) return true;
            int available = GetAvailableResource(inv, resourceMine, type);
            if (available < amount)
                return false;

            string itemId = ResourceMineSystem.GetResourceItemId(type);
            if (resourceMine != null)
            {
                int mineBefore = Math.Max(0, resourceMine.GetResourceAmount(type));
                int invBefore = inv != null ? Math.Max(0, inv.GetCount(itemId)) : 0;
                int targetRemaining = Math.Max(0, Math.Max(mineBefore, invBefore) - amount);
                int fromMine = Math.Min(mineBefore, amount);

                if (fromMine > 0 && !resourceMine.ConsumeResource(type, fromMine, inv))
                    return false;

                if (inv != null)
                {
                    int remainder = amount - fromMine;
                    if (remainder > 0)
                    {
                        inv.RemoveItem(itemId, remainder);
                    }
                    else
                    {
                        TrimInventoryIfUnsyncedAfterMineSpend(inv, type, invBefore, targetRemaining);
                    }
                }
                return true;
            }

            if (inv != null)
                return inv.RemoveItem(itemId, amount);
            return false;
        }

        private static void TrimInventoryIfUnsyncedAfterMineSpend(
            InventorySystem inv,
            PlanetResourceType type,
            int invBefore,
            int targetRemaining)
        {
            if (inv == null) return;
            string itemId = ResourceMineSystem.GetResourceItemId(type);
            int invAfter = Math.Max(0, inv.GetCount(itemId));
            // Quando mineBefore > invBefore < fromMine, ResourceMineSystem.ConsumeResource nao consegue remover
            // parcialmente da mochila; aparamos apenas o excedente acima de targetRemaining para evitar recurso fantasma.
            if (invAfter == invBefore && invAfter > targetRemaining)
                inv.RemoveItem(itemId, invAfter - targetRemaining);
        }

        // =========================================================================
        // UPGRADES DE SUBSISTEMAS DO MOTOR, TANQUE, REATOR & ESCUDO
        // =========================================================================
        public static ShipSubsystemPreview GetSubsystemPreview(
            StarshipState ship,
            BaseUpgradeManager upgrades,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            ShipSubsystemType subsystem)
        {
            var cfg = EnsureConfig(ship);
            var currTel = ComputeTelemetry(ship, upgrades);

            long haveGold = inv != null ? inv.Gold : 0;
            int haveMetals = GetAvailableResource(inv, resourceMine, PlanetResourceType.Metals);
            int haveMinerals = GetAvailableResource(inv, resourceMine, PlanetResourceType.Minerals);
            int haveOrganic = GetAvailableResource(inv, resourceMine, PlanetResourceType.OrganicMatter);

            switch (subsystem)
            {
                case ShipSubsystemType.WarpDrive:
                {
                    int currLv = ClampInt(upgrades != null ? upgrades.WarpDockLevel : 1, 1, 5);
                    int maxLv = BaseUpgradeManager.Catalog[BaseModuleType.WarpDock].MaxLevel;
                    bool isMax = currLv >= maxLv;
                    int nextLv = isMax ? currLv : currLv + 1;
                    var cost = (!isMax && upgrades != null)
                        ? upgrades.GetNextUpgradeCost(BaseModuleType.WarpDock)
                        : (0, 0, 0, 0);

                    var nextTel = ComputeTelemetryInternal(
                        currTel.Fuel, currTel.MaxFuel, nextLv, currTel.PlanetaryShieldLevel,
                        cfg.FuelTankLevel, cfg.ReactorStabilizerLevel, cfg.DriveMode,
                        cfg.ThrusterPips, cfg.EfficiencyPips, cfg.CoolingPips, ship);

                    return BuildSubsystemPreview(
                        subsystem,
                        "MOTOR WARP & DOBRA", "WARP DRIVE CORE",
                        "Amplia alcance interestelar, Tier de dobra e velocidade quântica.",
                        "Expands interstellar warp range, tier access and quantum speed.",
                        currLv, maxLv, isMax, currTel.WarpTier, nextTel.WarpTier,
                        cost.Item1, cost.Item2, cost.Item4, cost.Item3,
                        haveGold, haveMetals, haveMinerals, haveOrganic,
                        $"Tier {currTel.WarpTier} · {currTel.MaxWarpDistanceLy:0} ly",
                        $"Tier {nextTel.WarpTier} · {nextTel.MaxWarpDistanceLy:0} ly",
                        $"Dobra ×{currTel.WarpSpeedMultiplier:0.00} · Desc. -{currTel.WarpRouteDiscountPercent}%",
                        $"Dobra ×{nextTel.WarpSpeedMultiplier:0.00} · Desc. -{nextTel.WarpRouteDiscountPercent}%",
                        isMax ? "NÍVEL MÁXIMO ALCANÇADO" : $"+{nextTel.MaxWarpDistanceLy - currTel.MaxWarpDistanceLy:0} ly · Dobra ×{nextTel.WarpSpeedMultiplier:0.00}");
                }

                case ShipSubsystemType.FuelTank:
                {
                    int currLv = cfg.FuelTankLevel;
                    int maxLv = MaxFuelTankLevel;
                    bool isMax = currLv >= maxLv;
                    int nextLv = isMax ? currLv : currLv + 1;
                    var cost = !isMax ? TankUpgradeCosts[currLv - 1] : (0, 0, 0, 0);

                    int currCap = Math.Max(currTel.MaxFuel, GetMaxFuelForTankLevel(currLv));
                    int nextCap = isMax ? currCap : Math.Max(currCap, GetMaxFuelForTankLevel(nextLv));
                    float currSpace = MothershipLoadoutSystem.BaseMaxWarpFuel + GetSpaceWarpFuelBonusForTankLevel(currLv);
                    float nextSpace = MothershipLoadoutSystem.BaseMaxWarpFuel + GetSpaceWarpFuelBonusForTankLevel(nextLv);

                    return BuildSubsystemPreview(
                        subsystem,
                        "TANQUE DE COMBUSTÍVEL DE DOBRA", "WARP FUEL TANK",
                        "Aumenta células máximas do reservatório e autonomia espacial.",
                        "Increases maximum warp cells and deep-space fuel capacity.",
                        currLv, maxLv, isMax, currLv, nextLv,
                        cost.Item1, cost.Item2, cost.Item4, cost.Item3,
                        haveGold, haveMetals, haveMinerals, haveOrganic,
                        $"{currCap} células máx.",
                        $"{nextCap} células máx.",
                        $"Espaço 3D: {currSpace:0} un.",
                        $"Espaço 3D: {nextSpace:0} un.",
                        isMax ? "CAPACIDADE MÁXIMA" : $"+{nextCap - currCap} células · +{nextSpace - currSpace:0} un. 3D");
                }

                case ShipSubsystemType.ReactorStabilizer:
                {
                    int currLv = cfg.ReactorStabilizerLevel;
                    int maxLv = MaxReactorStabilizerLevel;
                    bool isMax = currLv >= maxLv;
                    int nextLv = isMax ? currLv : currLv + 1;
                    var cost = !isMax ? StabilizerUpgradeCosts[currLv - 1] : (0, 0, 0, 0);

                    var nextTel = ComputeTelemetryInternal(
                        currTel.Fuel, currTel.MaxFuel, currTel.WarpDockLevel, currTel.PlanetaryShieldLevel,
                        cfg.FuelTankLevel, nextLv, cfg.DriveMode,
                        cfg.ThrusterPips, cfg.EfficiencyPips, cfg.CoolingPips, ship);

                    return BuildSubsystemPreview(
                        subsystem,
                        "ESTABILIZADOR DO REATOR", "REACTOR STABILIZER",
                        "Reduz queima de plasma e temperatura do núcleo; acelera recarga.",
                        "Reduces plasma burn and core heat; boosts passive recharge.",
                        currLv, maxLv, isMax, currLv, nextLv,
                        cost.Item1, cost.Item2, cost.Item4, cost.Item3,
                        haveGold, haveMetals, haveMinerals, haveOrganic,
                        $"Recarga ×{currTel.RechargeRateMultiplier:0.00} · {currTel.CoreTemperatureKelvin}K",
                        $"Recarga ×{nextTel.RechargeRateMultiplier:0.00} · {nextTel.CoreTemperatureKelvin}K",
                        $"Consumo ×{currTel.FuelBurnRateMultiplier:0.00}",
                        $"Consumo ×{nextTel.FuelBurnRateMultiplier:0.00}",
                        isMax ? "ESTABILIZAÇÃO SUPREMA" : $"Recarga ×{nextTel.RechargeRateMultiplier:0.00} · -{currTel.CoreTemperatureKelvin - nextTel.CoreTemperatureKelvin}K");
                }

                default: // PlanetaryShield
                {
                    int currLv = ClampInt(upgrades != null ? upgrades.PlanetaryShieldLevel : 0, 0, 5);
                    int maxLv = BaseUpgradeManager.Catalog[BaseModuleType.PlanetaryShield].MaxLevel;
                    bool isMax = currLv >= maxLv;
                    int nextLv = isMax ? currLv : currLv + 1;
                    var cost = (!isMax && upgrades != null)
                        ? upgrades.GetNextUpgradeCost(BaseModuleType.PlanetaryShield)
                        : (0, 0, 0, 0);

                    int currTier = ship != null ? ship.ShieldTier(currLv) : (currLv >= 3 ? 2 : currLv >= 1 ? 1 : 0);
                    int nextTier = ship != null ? ship.ShieldTier(nextLv) : (nextLv >= 3 ? 2 : nextLv >= 1 ? 1 : 0);

                    return BuildSubsystemPreview(
                        subsystem,
                        "ESCUDO PLANETÁRIO & TÉRMICO", "PLANETARY & THERMAL SHIELD",
                        "Libera entrada em planetas vulcânicos/extremos e fortalece defesa.",
                        "Unlocks hazardous planet entry and reinforces orbital defense.",
                        currLv, maxLv, isMax, currTier, nextTier,
                        cost.Item1, cost.Item2, cost.Item4, cost.Item3,
                        haveGold, haveMetals, haveMinerals, haveOrganic,
                        $"Escudo Tier {currTier} (Nv.{currLv})",
                        $"Escudo Tier {nextTier} (Nv.{nextLv})",
                        GetShieldAccessLabelPt(currTier),
                        GetShieldAccessLabelPt(nextTier),
                        isMax ? "BLINDAGEM MÁXIMA" : (nextTier > currTier ? $"DESBLOQUEIA ESCUDO TIER {nextTier}!" : $"Blindagem Nv.{nextLv}/{maxLv}"));
                }
            }
        }

        public static bool TryUpgradeSubsystem(
            StarshipState ship,
            BaseUpgradeManager upgrades,
            InventorySystem inv,
            ResourceMineSystem resourceMine,
            ShipSubsystemType subsystem,
            out ShipSubsystemUpgradeResult result)
        {
            if (ship == null || inv == null)
            {
                result = new ShipSubsystemUpgradeResult
                {
                    Ok = false,
                    Subsystem = subsystem,
                    MessagePt = "Sessão da Nave-Mãe indisponível.",
                    MessageEn = "Mothership session unavailable."
                };
                return false;
            }

            var cfg = EnsureConfig(ship);
            var preview = GetSubsystemPreview(ship, upgrades, inv, resourceMine, subsystem);

            if (preview.IsMaxLevel)
            {
                result = new ShipSubsystemUpgradeResult
                {
                    Ok = false,
                    Subsystem = subsystem,
                    PreviousLevel = preview.CurrentLevel,
                    NewLevel = preview.CurrentLevel,
                    MessagePt = $"{preview.TitlePt} já está no nível máximo ({preview.MaxLevel}).",
                    MessageEn = $"{preview.TitleEn} is already at max level ({preview.MaxLevel})."
                };
                return false;
            }

            if (!preview.CanAfford)
            {
                result = new ShipSubsystemUpgradeResult
                {
                    Ok = false,
                    Subsystem = subsystem,
                    PreviousLevel = preview.CurrentLevel,
                    NewLevel = preview.CurrentLevel,
                    MessagePt = preview.BlockedReasonPt,
                    MessageEn = preview.BlockedReasonEn
                };
                return false;
            }

            if (subsystem == ShipSubsystemType.WarpDrive || subsystem == ShipSubsystemType.PlanetaryShield)
            {
                if (upgrades == null)
                {
                    result = new ShipSubsystemUpgradeResult
                    {
                        Ok = false,
                        Subsystem = subsystem,
                        MessagePt = "Gerenciador de upgrades indisponível.",
                        MessageEn = "Upgrade manager unavailable."
                    };
                    return false;
                }

                int prevMineMetals = resourceMine != null ? resourceMine.Metals : 0;
                int prevMineMinerals = resourceMine != null ? resourceMine.Minerals : 0;
                int prevMineOrganic = resourceMine != null ? resourceMine.OrganicMatter : 0;
                int invMetalsBefore = inv.GetCount(ResourceMineSystem.GetResourceItemId(PlanetResourceType.Metals));
                int invMineralsBefore = inv.GetCount(ResourceMineSystem.GetResourceItemId(PlanetResourceType.Minerals));
                int invOrganicBefore = inv.GetCount(ResourceMineSystem.GetResourceItemId(PlanetResourceType.OrganicMatter));
                int targetMetals = Math.Max(0, Math.Max(prevMineMetals, invMetalsBefore) - preview.MetalsCost);
                int targetMinerals = Math.Max(0, Math.Max(prevMineMinerals, invMineralsBefore) - preview.MineralsCost);
                int targetOrganic = Math.Max(0, Math.Max(prevMineOrganic, invOrganicBefore) - preview.OrganicCost);

                resourceMine?.SyncFromInventory(inv);
                var mod = subsystem == ShipSubsystemType.WarpDrive ? BaseModuleType.WarpDock : BaseModuleType.PlanetaryShield;
                int prevLv = upgrades.GetLevel(mod);
                bool ok = upgrades.TryUpgrade(mod, inv, resourceMine, out string reason);
                if (!ok && resourceMine != null)
                {
                    resourceMine.Metals = prevMineMetals;
                    resourceMine.Minerals = prevMineMinerals;
                    resourceMine.OrganicMatter = prevMineOrganic;
                }
                else if (ok && resourceMine != null)
                {
                    TrimInventoryIfUnsyncedAfterMineSpend(inv, PlanetResourceType.Metals, invMetalsBefore, targetMetals);
                    TrimInventoryIfUnsyncedAfterMineSpend(inv, PlanetResourceType.Minerals, invMineralsBefore, targetMinerals);
                    if (preview.OrganicCost > 0)
                        TrimInventoryIfUnsyncedAfterMineSpend(inv, PlanetResourceType.OrganicMatter, invOrganicBefore, targetOrganic);
                }
                int newLv = upgrades.GetLevel(mod);
                result = new ShipSubsystemUpgradeResult
                {
                    Ok = ok,
                    Subsystem = subsystem,
                    PreviousLevel = prevLv,
                    NewLevel = newLv,
                    MessagePt = ok ? $"{preview.TitlePt} evoluído para Nv.{newLv}! ({preview.DeltaSummaryPt})" : reason,
                    MessageEn = ok ? $"{preview.TitleEn} upgraded to Lv.{newLv}!" : reason
                };
                return ok;
            }

            // Upgrades internos do Núcleo Quântico (FuelTank & ReactorStabilizer): validação + débito atômico
            if (inv.Gold < preview.GoldCost
                || GetAvailableResource(inv, resourceMine, PlanetResourceType.Metals) < preview.MetalsCost
                || GetAvailableResource(inv, resourceMine, PlanetResourceType.Minerals) < preview.MineralsCost
                || (preview.OrganicCost > 0 && GetAvailableResource(inv, resourceMine, PlanetResourceType.OrganicMatter) < preview.OrganicCost))
            {
                result = new ShipSubsystemUpgradeResult
                {
                    Ok = false,
                    Subsystem = subsystem,
                    PreviousLevel = preview.CurrentLevel,
                    NewLevel = preview.CurrentLevel,
                    MessagePt = preview.BlockedReasonPt,
                    MessageEn = preview.BlockedReasonEn
                };
                return false;
            }

            inv.Gold -= preview.GoldCost;
            ConsumePlanetaryResource(inv, resourceMine, PlanetResourceType.Metals, preview.MetalsCost);
            ConsumePlanetaryResource(inv, resourceMine, PlanetResourceType.Minerals, preview.MineralsCost);
            if (preview.OrganicCost > 0)
                ConsumePlanetaryResource(inv, resourceMine, PlanetResourceType.OrganicMatter, preview.OrganicCost);

            int oldLevel = preview.CurrentLevel;
            int upgradedLevel = oldLevel + 1;

            if (subsystem == ShipSubsystemType.FuelTank)
            {
                cfg.FuelTankLevel = upgradedLevel;
                ship.MaxFuel = Math.Max(ship.MaxFuel, GetMaxFuelForTankLevel(upgradedLevel));
            }
            else
            {
                cfg.ReactorStabilizerLevel = upgradedLevel;
            }

            result = new ShipSubsystemUpgradeResult
            {
                Ok = true,
                Subsystem = subsystem,
                PreviousLevel = oldLevel,
                NewLevel = upgradedLevel,
                MessagePt = $"{preview.TitlePt} evoluído para Nv.{upgradedLevel}! ({preview.DeltaSummaryPt})",
                MessageEn = $"{preview.TitleEn} upgraded to Lv.{upgradedLevel}!"
            };
            return true;
        }

        /// <summary>
        /// Constrói um snapshot imutável Antes/Depois para o modal AAA de comparação de upgrade de subsistema.
        /// Mantido em Core (sem depender de <c>GameSession</c> em Backend): usa os níveis reais de módulo
        /// (WarpDrive: 1..5, FuelTank: 1..5, ReactorStabilizer: 1..5, PlanetaryShield: 0..5).
        /// </summary>
        public static SubsystemUpgradeComparisonSnapshot BuildUpgradeComparison(
            StarshipState ship,
            BaseUpgradeManager upgrades,
            ShipSubsystemType subsystem,
            int fromLevel,
            int toLevel)
        {
            var cfg = EnsureConfig(ship);
            int warpDockLv = ClampInt(upgrades != null ? upgrades.WarpDockLevel : 1, 1, 5);
            int shieldLv = ClampInt(upgrades != null ? upgrades.PlanetaryShieldLevel : 0, 0, 5);
            int safeMaxFuel = Math.Max(1, ship != null ? ship.MaxFuel : GetMaxFuelForTankLevel(cfg.FuelTankLevel));
            int clampedFuel = ClampInt(ship != null ? ship.Fuel : 0, 0, safeMaxFuel);

            switch (subsystem)
            {
                case ShipSubsystemType.WarpDrive:
                {
                    int maxLv = BaseUpgradeManager.Catalog[BaseModuleType.WarpDock].MaxLevel;
                    int fromLv = ClampInt(fromLevel, 1, maxLv);
                    int toLv = ClampInt(toLevel, 1, maxLv);
                    var beforeTel = ComputeTelemetryInternal(
                        clampedFuel, safeMaxFuel, fromLv, shieldLv,
                        cfg.FuelTankLevel, cfg.ReactorStabilizerLevel, cfg.DriveMode,
                        cfg.ThrusterPips, cfg.EfficiencyPips, cfg.CoolingPips, ship);
                    var afterTel = ComputeTelemetryInternal(
                        clampedFuel, safeMaxFuel, toLv, shieldLv,
                        cfg.FuelTankLevel, cfg.ReactorStabilizerLevel, cfg.DriveMode,
                        cfg.ThrusterPips, cfg.EfficiencyPips, cfg.CoolingPips, ship);
                    float distGain = afterTel.MaxWarpDistanceLy - beforeTel.MaxWarpDistanceLy;

                    return new SubsystemUpgradeComparisonSnapshot(
                        subsystem,
                        fromLv,
                        toLv,
                        "MOTOR WARP & DOBRA",
                        "WARP DRIVE CORE",
                        $"Tier {beforeTel.WarpTier} · {beforeTel.MaxWarpDistanceLy:0} ly",
                        $"Tier {afterTel.WarpTier} · {afterTel.MaxWarpDistanceLy:0} ly",
                        $"Tier {beforeTel.WarpTier} · {beforeTel.MaxWarpDistanceLy:0} ly",
                        $"Tier {afterTel.WarpTier} · {afterTel.MaxWarpDistanceLy:0} ly",
                        $"Dobra ×{beforeTel.WarpSpeedMultiplier:0.00} · Desc. -{beforeTel.WarpRouteDiscountPercent}%",
                        $"Dobra ×{afterTel.WarpSpeedMultiplier:0.00} · Desc. -{afterTel.WarpRouteDiscountPercent}%",
                        $"Warp ×{beforeTel.WarpSpeedMultiplier:0.00} · Disc. -{beforeTel.WarpRouteDiscountPercent}%",
                        $"Warp ×{afterTel.WarpSpeedMultiplier:0.00} · Disc. -{afterTel.WarpRouteDiscountPercent}%",
                        distGain > 0f ? $"+{distGain:0} ly · Dobra ×{afterTel.WarpSpeedMultiplier:0.00}" : $"Motor Warp Nv.{toLv}",
                        distGain > 0f ? $"+{distGain:0} ly · Warp ×{afterTel.WarpSpeedMultiplier:0.00}" : $"Warp Drive Lv.{toLv}");
                }

                case ShipSubsystemType.FuelTank:
                {
                    int fromLv = ClampInt(fromLevel, 1, MaxFuelTankLevel);
                    int toLv = ClampInt(toLevel, 1, MaxFuelTankLevel);
                    int beforeCap = GetMaxFuelForTankLevel(fromLv);
                    int afterCap = GetMaxFuelForTankLevel(toLv);
                    float beforeSpace = MothershipLoadoutSystem.BaseMaxWarpFuel + GetSpaceWarpFuelBonusForTankLevel(fromLv);
                    float afterSpace = MothershipLoadoutSystem.BaseMaxWarpFuel + GetSpaceWarpFuelBonusForTankLevel(toLv);
                    int capGain = afterCap - beforeCap;
                    float spaceGain = afterSpace - beforeSpace;

                    return new SubsystemUpgradeComparisonSnapshot(
                        subsystem,
                        fromLv,
                        toLv,
                        "TANQUE DE COMBUSTÍVEL DE DOBRA",
                        "WARP FUEL TANK",
                        $"{beforeCap} células máx.",
                        $"{afterCap} células máx.",
                        $"{beforeCap} max cells",
                        $"{afterCap} max cells",
                        $"Espaço 3D: {beforeSpace:0} un.",
                        $"Espaço 3D: {afterSpace:0} un.",
                        $"3D Space: {beforeSpace:0} u.",
                        $"3D Space: {afterSpace:0} u.",
                        capGain > 0 ? $"+{capGain} células · +{spaceGain:0} un. 3D" : $"Tanque Nv.{toLv}",
                        capGain > 0 ? $"+{capGain} cells · +{spaceGain:0} 3D u." : $"Fuel Tank Lv.{toLv}");
                }

                case ShipSubsystemType.ReactorStabilizer:
                {
                    int fromLv = ClampInt(fromLevel, 1, MaxReactorStabilizerLevel);
                    int toLv = ClampInt(toLevel, 1, MaxReactorStabilizerLevel);
                    var beforeTel = ComputeTelemetryInternal(
                        clampedFuel, safeMaxFuel, warpDockLv, shieldLv,
                        cfg.FuelTankLevel, fromLv, cfg.DriveMode,
                        cfg.ThrusterPips, cfg.EfficiencyPips, cfg.CoolingPips, ship);
                    var afterTel = ComputeTelemetryInternal(
                        clampedFuel, safeMaxFuel, warpDockLv, shieldLv,
                        cfg.FuelTankLevel, toLv, cfg.DriveMode,
                        cfg.ThrusterPips, cfg.EfficiencyPips, cfg.CoolingPips, ship);
                    int tempDrop = beforeTel.CoreTemperatureKelvin - afterTel.CoreTemperatureKelvin;

                    return new SubsystemUpgradeComparisonSnapshot(
                        subsystem,
                        fromLv,
                        toLv,
                        "ESTABILIZADOR DO REATOR",
                        "REACTOR STABILIZER",
                        $"Recarga ×{beforeTel.RechargeRateMultiplier:0.00} · {beforeTel.CoreTemperatureKelvin}K",
                        $"Recarga ×{afterTel.RechargeRateMultiplier:0.00} · {afterTel.CoreTemperatureKelvin}K",
                        $"Recharge ×{beforeTel.RechargeRateMultiplier:0.00} · {beforeTel.CoreTemperatureKelvin}K",
                        $"Recharge ×{afterTel.RechargeRateMultiplier:0.00} · {afterTel.CoreTemperatureKelvin}K",
                        $"Consumo ×{beforeTel.FuelBurnRateMultiplier:0.00}",
                        $"Consumo ×{afterTel.FuelBurnRateMultiplier:0.00}",
                        $"Fuel Burn ×{beforeTel.FuelBurnRateMultiplier:0.00}",
                        $"Fuel Burn ×{afterTel.FuelBurnRateMultiplier:0.00}",
                        tempDrop > 0 ? $"Recarga ×{afterTel.RechargeRateMultiplier:0.00} · -{tempDrop}K" : $"Estabilizador Nv.{toLv}",
                        tempDrop > 0 ? $"Recharge ×{afterTel.RechargeRateMultiplier:0.00} · -{tempDrop}K" : $"Stabilizer Lv.{toLv}");
                }

                default: // PlanetaryShield
                {
                    int maxLv = BaseUpgradeManager.Catalog[BaseModuleType.PlanetaryShield].MaxLevel;
                    int fromLv = ClampInt(fromLevel, 0, maxLv);
                    int toLv = ClampInt(toLevel, 0, maxLv);
                    int beforeTier = ship != null ? ship.ShieldTier(fromLv) : (fromLv >= 3 ? 2 : fromLv >= 1 ? 1 : 0);
                    int afterTier = ship != null ? ship.ShieldTier(toLv) : (toLv >= 3 ? 2 : toLv >= 1 ? 1 : 0);

                    return new SubsystemUpgradeComparisonSnapshot(
                        subsystem,
                        fromLv,
                        toLv,
                        "ESCUDO PLANETÁRIO & TÉRMICO",
                        "PLANETARY & THERMAL SHIELD",
                        $"Escudo Tier {beforeTier} (Nv.{fromLv})",
                        $"Escudo Tier {afterTier} (Nv.{toLv})",
                        $"Shield Tier {beforeTier} (Lv.{fromLv})",
                        $"Shield Tier {afterTier} (Lv.{toLv})",
                        GetShieldAccessSummaryPt(beforeTier),
                        GetShieldAccessSummaryPt(afterTier),
                        GetShieldAccessSummaryEn(beforeTier),
                        GetShieldAccessSummaryEn(afterTier),
                        afterTier > beforeTier ? $"DESBLOQUEIA ESCUDO TIER {afterTier}!" : $"Blindagem Nv.{toLv}/{maxLv}",
                        afterTier > beforeTier ? $"UNLOCKS SHIELD TIER {afterTier}!" : $"Plating Lv.{toLv}/{maxLv}");
                }
            }
        }

        // =========================================================================
        // RÓTULOS & TEXTOS LOCALIZÁVEIS
        // =========================================================================
        public static string GetDriveModeNamePt(MotherShipDriveMode mode)
        {
            switch (mode)
            {
                case MotherShipDriveMode.Eco: return "ECONÔMICO";
                case MotherShipDriveMode.Overdrive: return "SOBRECARGA";
                default: return "EQUILIBRADO";
            }
        }

        public static string GetDriveModeNameEn(MotherShipDriveMode mode)
        {
            switch (mode)
            {
                case MotherShipDriveMode.Eco: return "ECONOMICAL";
                case MotherShipDriveMode.Overdrive: return "OVERDRIVE";
                default: return "BALANCED";
            }
        }

        public static string GetDriveModeSummaryPt(MotherShipDriveMode mode)
        {
            switch (mode)
            {
                case MotherShipDriveMode.Eco:
                    return "-32% consumo · +28% recarga · núcleo frio";
                case MotherShipDriveMode.Overdrive:
                    return "+32% cruzeiro · +28% dobra · alta carga térmica";
                default:
                    return "Relação ideal velocidade × eficiência × estabilidade";
            }
        }

        public static string GetDriveModeSummaryEn(MotherShipDriveMode mode)
        {
            switch (mode)
            {
                case MotherShipDriveMode.Eco:
                    return "-32% burn · +28% recharge · cool core";
                case MotherShipDriveMode.Overdrive:
                    return "+32% cruise · +28% warp · high thermal load";
                default:
                    return "Ideal speed × efficiency × stability balance";
            }
        }

        public static string GetChannelNamePt(EnginePowerChannel channel)
        {
            switch (channel)
            {
                case EnginePowerChannel.Thrusters: return "Impulso";
                case EnginePowerChannel.FuelEfficiency: return "Eficiência de Combustível";
                default: return "Resfriamento do Reator";
            }
        }

        public static string GetOperationalStatusTextPt(ReactorOperationalState state)
        {
            switch (state)
            {
                case ReactorOperationalState.FuelDepleted:
                    return "TANQUE ESGOTADO · REABASTECIMENTO DE DOBRA OBRIGATÓRIO";
                case ReactorOperationalState.ThermalWarning:
                    return "ALERTA TÉRMICO · ELEVE RESFRIAMENTO OU ESTABILIZADOR";
                case ReactorOperationalState.LowFuel:
                    return "RESERVA CRÍTICA · REABASTEÇA O COMBUSTÍVEL DE DOBRA";
                case ReactorOperationalState.OverdriveActive:
                    return "SOBRECARGA QUÂNTICA ATIVA · IMPULSO MÁXIMO ENGATADO";
                case ReactorOperationalState.EcoOptimal:
                    return "MODO ECONÔMICO · RESSONÂNCIA DE BAIXO CONSUMO";
                default:
                    return "ESTÁVEL · CRISTAIS CIANO EM RESSONÂNCIA HARMONIZADA";
            }
        }

        public static string GetOperationalStatusTextEn(ReactorOperationalState state)
        {
            switch (state)
            {
                case ReactorOperationalState.FuelDepleted:
                    return "TANK DEPLETED · WARP FUEL REFILL REQUIRED";
                case ReactorOperationalState.ThermalWarning:
                    return "THERMAL WARNING · BOOST COOLING OR STABILIZER";
                case ReactorOperationalState.LowFuel:
                    return "LOW RESERVE · REFUEL WARP CORE SOON";
                case ReactorOperationalState.OverdriveActive:
                    return "QUANTUM OVERDRIVE ACTIVE · MAXIMUM THRUST";
                case ReactorOperationalState.EcoOptimal:
                    return "ECONOMICAL CRUISE · LOW-BURN HARMONIC RESONANCE";
                default:
                    return "STABLE · CYAN CRYSTALS IN HARMONIC RESONANCE";
            }
        }

        public static string GetShieldAccessSummaryPt(int shieldTier)
        {
            if (shieldTier <= 0) return "Planetas Seguros (T0)";
            if (shieldTier == 1) return "Vulcânicos e Raros (T1)";
            return "Setores Extremos (T2)";
        }

        public static string GetShieldAccessSummaryEn(int shieldTier)
        {
            if (shieldTier <= 0) return "Safe Planets (T0)";
            if (shieldTier == 1) return "Volcanic & Rare (T1)";
            return "Extreme Sectors (T2)";
        }

        private static string GetShieldAccessLabelPt(int shieldTier) => GetShieldAccessSummaryPt(shieldTier);

        private static void GetRefuelUnitLabels(FuelRefuelSource source, out string pt, out string en)
        {
            switch (source)
            {
                case FuelRefuelSource.WarpCells:
                    pt = "Célula(s) de Dobra";
                    en = "Warp Cell(s)";
                    break;
                case FuelRefuelSource.Minerals:
                    pt = "Minerais";
                    en = "Minerals";
                    break;
                default:
                    pt = "SOB";
                    en = "SOB";
                    break;
            }
        }

        private static ShipSubsystemPreview BuildSubsystemPreview(
            ShipSubsystemType subsystem,
            string titlePt, string titleEn,
            string subPt, string subEn,
            int currLv, int maxLv, bool isMax,
            int currTier, int nextTier,
            int goldCost, int metalsCost, int mineralsCost, int organicCost,
            long haveGold, int haveMetals, int haveMinerals, int haveOrganic,
            string currPrimaryPt, string nextPrimaryPt,
            string currSecondaryPt, string nextSecondaryPt,
            string deltaPt)
        {
            bool canAfford = !isMax
                && haveGold >= goldCost
                && haveMetals >= metalsCost
                && haveMinerals >= mineralsCost
                && (organicCost <= 0 || haveOrganic >= organicCost);

            string blockedPt = "";
            string blockedEn = "";
            if (isMax)
            {
                blockedPt = "Subsistema no nível máximo.";
                blockedEn = "Subsystem at maximum level.";
            }
            else if (!canAfford)
            {
                if (haveGold < goldCost)
                {
                    blockedPt = $"SOB insuficientes ({goldCost:N0} necessários).";
                    blockedEn = $"Insufficient SOB ({goldCost:N0} required).";
                }
                else
                {
                    blockedPt = $"Faltam materiais ({metalsCost} Met. · {mineralsCost} Min.).";
                    blockedEn = $"Missing materials ({metalsCost} Met. · {mineralsCost} Min.).";
                }
            }

            return new ShipSubsystemPreview
            {
                Subsystem = subsystem,
                TitlePt = titlePt,
                TitleEn = titleEn,
                SubtitlePt = subPt,
                SubtitleEn = subEn,
                CurrentLevel = currLv,
                MaxLevel = maxLv,
                IsMaxLevel = isMax,
                CurrentTier = currTier,
                NextTier = nextTier,
                GoldCost = goldCost,
                MetalsCost = metalsCost,
                MineralsCost = mineralsCost,
                OrganicCost = organicCost,
                HaveGold = haveGold,
                HaveMetals = haveMetals,
                HaveMinerals = haveMinerals,
                HaveOrganic = haveOrganic,
                CanAfford = canAfford,
                BlockedReasonPt = blockedPt,
                BlockedReasonEn = blockedEn,
                CurrentPrimaryStatPt = currPrimaryPt,
                NextPrimaryStatPt = nextPrimaryPt,
                CurrentSecondaryStatPt = currSecondaryPt,
                NextSecondaryStatPt = nextSecondaryPt,
                DeltaSummaryPt = deltaPt
            };
        }

        private static int ClampInt(int v, int min, int max) => v < min ? min : (v > max ? max : v);
        private static float ClampFloat(float v, float min, float max) => v < min ? min : (v > max ? max : v);
    }
}
