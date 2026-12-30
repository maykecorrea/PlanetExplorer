using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    public enum BattleFleetWingRole
    {
        Vanguard = 0,  // Caças & Interceptadores na ponta de lança
        Escort = 1,    // Escolta imediata da Nave-Mãe (360°)
        Artillery = 2, // Railguns, Cruzadores de Mísseis e Cerco de longa distância
        Support = 3    // Fragatas Astrolábio e Arcas com escudos/cura de frota
    }

    /// <summary>
    /// Nave construída pelo jogador no Estaleiro do Hangar 360° para compor sua Frota de Batalha Espacial 3D.
    /// Quando o jogador decola para o espaço, TODAS as naves com <see cref="DeployedInSpaceFleet"/> = true
    /// saem junto com ele em formação real 3D com seus modelos, status e habilidades únicas!
    /// </summary>
    [Serializable]
    public sealed class CraftedBattleFleetShip
    {
        public string InstanceId;
        public string ShipCatalogId;
        public string CustomCallsign;
        public bool DeployedInSpaceFleet = true;
        public BattleFleetWingRole WingRole = BattleFleetWingRole.Escort;
        public int UpgradeLevel = 1; // 1..5
        public int BattlesSurvived;
        public int TotalKills;

        public float LevelStatMultiplier => 1f + Math.Max(0, UpgradeLevel - 1) * 0.16f;
    }

    public struct HangarFleetActionResult
    {
        public bool Ok;
        public string InstanceId;
        public string ShipCatalogId;
        public string Message;
    }

    public struct FleetShipBuildCost
    {
        public int Sovereigns;
        public int Metals;
        public int Minerals;
        /// <summary>Mantido em 0 por compatibilidade de API/testes; Matéria Orgânica é exclusiva de tropas vivas.</summary>
        public int Organic;
    }

    /// <summary>
    /// Regras puras C# (Zero UnityEngine) de Construção de Naves no Hangar, Montagem da Frota de Batalha
    /// e Embarque Coletivo no Espaço 3D ("montar a minha frota de batalha e na hora que for pro espaço vão tudo junto").
    /// </summary>
    public static class HangarBattleFleetRules
    {
        public const int MaxUpgradeLevel = 5;
        public const int MaxPlanetaryCapitalsDeployed = 1;

        public static int GetMaxDeployedFleetCapacity(int hangarLevel)
        {
            if (hangarLevel >= 3) return 16;
            if (hangarLevel == 2) return 10;
            return 6;
        }

        public static int GetMaxTotalOwnedFleetCapacity(int hangarLevel)
        {
            if (hangarLevel >= 3) return 32;
            if (hangarLevel == 2) return 20;
            return 12;
        }

        public static bool IsPlanetaryCapital(PlayableShipDefinition def)
        {
            return def != null && def.ShipClass == PlayableShipClass.PlanetaryCapital;
        }

        public static BattleFleetWingRole GetDefaultWingRole(PlayableShipDefinition def)
        {
            if (def == null) return BattleFleetWingRole.Escort;
            switch (def.ShipClass)
            {
                case PlayableShipClass.LightFighter:
                case PlayableShipClass.Interceptor:
                    return BattleFleetWingRole.Vanguard;
                case PlayableShipClass.RailArtillery:
                case PlayableShipClass.MissileCruiser:
                case PlayableShipClass.SiegeDreadnought:
                    return BattleFleetWingRole.Artillery;
                case PlayableShipClass.SupportFrigate:
                case PlayableShipClass.PlanetaryCapital:
                    return BattleFleetWingRole.Support;
                default:
                    return BattleFleetWingRole.Escort;
            }
        }

        public static SpaceFleetShipClass MapToSimulationClass(PlayableShipDefinition def)
        {
            if (def == null) return SpaceFleetShipClass.Interceptor;
            switch (def.ShipClass)
            {
                case PlayableShipClass.LightFighter:
                case PlayableShipClass.Interceptor:
                    return SpaceFleetShipClass.Interceptor;
                case PlayableShipClass.SupportFrigate:
                case PlayableShipClass.RailArtillery:
                case PlayableShipClass.MissileCruiser:
                    return SpaceFleetShipClass.Frigate;
                default:
                    return SpaceFleetShipClass.SiegeCruiser;
            }
        }

        public static FleetShipBuildCost ComputeBuildCost(PlayableShipDefinition def)
        {
            if (def == null) return default;
            if (def.UnlockSovereigns > 0 || def.UnlockMetals > 0)
            {
                return new FleetShipBuildCost
                {
                    Sovereigns = Math.Max(220, (int)Math.Round(def.UnlockSovereigns * 0.72f)),
                    Metals = Math.Max(12, (int)Math.Round(def.UnlockMetals * 0.75f)),
                    Minerals = Math.Max(8, (int)Math.Round(def.UnlockMinerals * 0.75f)),
                    Organic = 0
                };
            }
            // Chassi base (ex.: Falcão / Soberana) ainda tem custo enxuto de fabricação de unidade extra para a frota
            int tier = Math.Max(1, def.Tier);
            return new FleetShipBuildCost
            {
                Sovereigns = 280 * tier,
                Metals = 16 * tier,
                Minerals = 10 * tier,
                Organic = 0
            };
        }

        public static FleetShipBuildCost ComputeUpgradeCost(PlayableShipDefinition def, int currentLevel)
        {
            var baseCost = ComputeBuildCost(def);
            float mult = 0.42f * Math.Max(1, currentLevel);
            return new FleetShipBuildCost
            {
                Sovereigns = Math.Max(160, (int)Math.Round(baseCost.Sovereigns * mult)),
                Metals = Math.Max(8, (int)Math.Round(baseCost.Metals * mult)),
                Minerals = Math.Max(6, (int)Math.Round(baseCost.Minerals * mult)),
                Organic = 0
            };
        }

        public static bool CanAfford(FleetShipBuildCost cost, ResourceMineSystem resources, InventorySystem inv)
        {
            if (resources == null || inv == null) return false;
            int metals = ShipForgeBlueprintSystem.ReadMaterialCount(PlanetResourceType.Metals, resources, inv);
            int minerals = ShipForgeBlueprintSystem.ReadMaterialCount(PlanetResourceType.Minerals, resources, inv);
            return inv.Gold >= cost.Sovereigns && metals >= cost.Metals && minerals >= cost.Minerals;
        }

        private static void ConsumeCost(FleetShipBuildCost cost, ResourceMineSystem resources, InventorySystem inv)
        {
            if (inv != null)
                inv.Gold = Math.Max(0, inv.Gold - cost.Sovereigns);
            ShipForgeBlueprintSystem.ConsumeMaterial(PlanetResourceType.Metals, cost.Metals, resources, inv);
            ShipForgeBlueprintSystem.ConsumeMaterial(PlanetResourceType.Minerals, cost.Minerals, resources, inv);
        }

        /// <summary>
        /// Garante que o jogador tenha sua lista de Frota de Batalha inicializada no Hangar (semeia 2 escoltas iniciais
        /// para quem acabou de abrir o Hangar pela primeira vez, sem duplicar em saves já configurados).
        /// </summary>
        public static void EnsureInitialized(HangarFleetManager hangar)
        {
            if (hangar == null) return;
            PlayableShipCatalog.EnsureInitialized(hangar);
            if (hangar.BattleFleet == null)
                hangar.BattleFleet = new List<CraftedBattleFleetShip>();

            if (!hangar.BattleFleetStarterSeeded && hangar.BattleFleet.Count == 0)
            {
                hangar.BattleFleetStarterSeeded = true;
                hangar.BattleFleet.Add(new CraftedBattleFleetShip
                {
                    InstanceId = "bf_starter_falcon_01",
                    ShipCatalogId = PlayableShipCatalog.FalconShipId,
                    CustomCallsign = "XF-01 · ASA ALFA",
                    DeployedInSpaceFleet = true,
                    WingRole = BattleFleetWingRole.Vanguard,
                    UpgradeLevel = 1
                });
                hangar.BattleFleet.Add(new CraftedBattleFleetShip
                {
                    InstanceId = "bf_starter_solar_02",
                    ShipCatalogId = "ship_anu_solar_interceptor",
                    CustomCallsign = "ANU-F1 · GUARDIÃ SOLAR",
                    DeployedInSpaceFleet = true,
                    WingRole = BattleFleetWingRole.Escort,
                    UpgradeLevel = 1
                });
            }
        }

        public static int CountDeployed(HangarFleetManager hangar)
        {
            EnsureInitialized(hangar);
            int c = 0;
            for (int i = 0; i < hangar.BattleFleet.Count; i++)
                if (hangar.BattleFleet[i] != null && hangar.BattleFleet[i].DeployedInSpaceFleet) c++;
            return c;
        }

        public static int CountDeployedCapitals(HangarFleetManager hangar)
        {
            EnsureInitialized(hangar);
            int c = 0;
            for (int i = 0; i < hangar.BattleFleet.Count; i++)
            {
                var s = hangar.BattleFleet[i];
                if (s == null || !s.DeployedInSpaceFleet) continue;
                var def = PlayableShipCatalog.TryGetExact(s.ShipCatalogId);
                if (IsPlanetaryCapital(def)) c++;
            }
            return c;
        }

        public static List<CraftedBattleFleetShip> GetDeployedFleet(HangarFleetManager hangar)
        {
            EnsureInitialized(hangar);
            var list = new List<CraftedBattleFleetShip>();
            if (hangar?.BattleFleet == null) return list;
            for (int i = 0; i < hangar.BattleFleet.Count; i++)
            {
                var s = hangar.BattleFleet[i];
                if (s != null && s.DeployedInSpaceFleet && PlayableShipCatalog.TryGetExact(s.ShipCatalogId) != null)
                    list.Add(s);
            }
            return list;
        }

        public static int ComputeShipCombatPower(CraftedBattleFleetShip ship)
        {
            if (ship == null) return 0;
            var def = PlayableShipCatalog.Get(ship.ShipCatalogId);
            float basePower = (def.RatingFirepower * 5.2f + def.RatingArmor * 3.8f + def.RatingShield * 3.8f + def.RatingSpeed * 2.2f + def.RatingMobility * 2.0f) * (0.85f + def.Tier * 0.35f);
            return Math.Max(100, (int)Math.Round(basePower * ship.LevelStatMultiplier));
        }

        public static int ComputeDeployedFleetCombatPower(HangarFleetManager hangar)
        {
            var deployed = GetDeployedFleet(hangar);
            int sum = 0;
            for (int i = 0; i < deployed.Count; i++)
                sum += ComputeShipCombatPower(deployed[i]);
            return sum;
        }

        /// <summary>
        /// Fabrica uma nova nave no Estaleiro do Hangar 360° e a adiciona à Frota de Batalha do jogador!
        /// Também desbloqueia automaticamente o chassi para pilotagem direta caso ainda não estivesse desbloqueado.
        /// </summary>
        public static HangarFleetActionResult TryBuildFleetShip(
            HangarFleetManager hangar,
            ResourceMineSystem resources,
            InventorySystem inv,
            string shipCatalogId,
            bool deployImmediately = true,
            bool devFreeOverride = false,
            CosmicStoryCampaignProgressState storyProgress = null)
        {
            if (hangar == null)
                return new HangarFleetActionResult { Ok = false, Message = "Hangar indisponível." };
            EnsureInitialized(hangar);
            var def = PlayableShipCatalog.TryGetExact(shipCatalogId);
            if (def == null)
                return new HangarFleetActionResult { Ok = false, Message = "Projeto de nave não encontrado no catálogo." };

            // Verifica trava de Blueprint da Campanha Cósmica (ex.: naves Arconte capturadas ou Arca Planetária)
            if (!devFreeOverride && !string.IsNullOrEmpty(def.RequiredCosmicStoryActId))
            {
                bool storyUnlocked = storyProgress != null && storyProgress.IsActCompleted(def.RequiredCosmicStoryActId);
                bool pilotUnlocked = PlayableShipCatalog.IsUnlocked(hangar, def.ShipId);
                if (!storyUnlocked && !pilotUnlocked)
                {
                    return new HangarFleetActionResult
                    {
                        Ok = false,
                        ShipCatalogId = def.ShipId,
                        Message = $"Projeto trancado! Complete {def.RequiredCosmicStoryActLabelPt} no Modo História Cósmico para liberar a fabricação."
                    };
                }
            }

            int maxOwned = GetMaxTotalOwnedFleetCapacity(hangar.HangarLevel);
            if (hangar.BattleFleet.Count >= maxOwned)
            {
                return new HangarFleetActionResult
                {
                    Ok = false,
                    ShipCatalogId = def.ShipId,
                    Message = $"Hangar cheio ({hangar.BattleFleet.Count}/{maxOwned} naves). Evolua o Hangar ou desmonte uma unidade."
                };
            }

            var cost = ComputeBuildCost(def);
            if (!devFreeOverride && !CanAfford(cost, resources, inv))
            {
                return new HangarFleetActionResult
                {
                    Ok = false,
                    ShipCatalogId = def.ShipId,
                    Message = $"Recursos insuficientes para fabricar {def.NamePt} (Requer {cost.Sovereigns} SOB · {cost.Metals} Met · {cost.Minerals} Min)."
                };
            }

            if (!devFreeOverride)
                ConsumeCost(cost, resources, inv);

            // Desbloqueia automaticamente o chassi para pilotagem no Ace Combat Selector também!
            if (!PlayableShipCatalog.IsUnlocked(hangar, def.ShipId))
                hangar.UnlockedPilotShipIds.Add(def.ShipId);

            int maxDeploy = GetMaxDeployedFleetCapacity(hangar.HangarLevel);
            bool canDeploy = deployImmediately && CountDeployed(hangar) < maxDeploy;
            if (canDeploy && IsPlanetaryCapital(def) && CountDeployedCapitals(hangar) >= MaxPlanetaryCapitalsDeployed)
                canDeploy = false;

            int seq = NextCallsignSuffix(hangar.BattleFleet, def.Callsign);
            var instance = new CraftedBattleFleetShip
            {
                InstanceId = $"bf_{def.ShipId}_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                ShipCatalogId = def.ShipId,
                CustomCallsign = $"{def.Callsign}-{seq:00}",
                DeployedInSpaceFleet = canDeploy,
                WingRole = GetDefaultWingRole(def),
                UpgradeLevel = 1
            };
            hangar.BattleFleet.Add(instance);
            hangar.ShipForgeTotalCrafted++;

            string deployTag = canDeploy
                ? "EMBARCADA NA FROTA ATIVA (voa junto no Espaço!)"
                : "estacionada no Hangar (limite de frota ativa atingido).";
            return new HangarFleetActionResult
            {
                Ok = true,
                InstanceId = instance.InstanceId,
                ShipCatalogId = def.ShipId,
                Message = $"✦ {def.NamePt} [{instance.CustomCallsign}] construída no Estaleiro — {deployTag}"
            };
        }

        private static int NextCallsignSuffix(List<CraftedBattleFleetShip> fleet, string callsign)
        {
            if (fleet == null || string.IsNullOrEmpty(callsign)) return 1;
            string prefix = callsign + "-";
            int maxSuffix = 0;
            for (int i = 0; i < fleet.Count; i++)
            {
                var ship = fleet[i];
                if (ship == null || string.IsNullOrEmpty(ship.CustomCallsign)) continue;
                if (!ship.CustomCallsign.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                if (int.TryParse(ship.CustomCallsign.Substring(prefix.Length), out int n) && n > maxSuffix)
                    maxSuffix = n;
            }
            return maxSuffix + 1;
        }

        public static HangarFleetActionResult TryToggleDeploy(HangarFleetManager hangar, string instanceId)
        {
            EnsureInitialized(hangar);
            var ship = FindByInstanceId(hangar, instanceId);
            if (ship == null)
                return new HangarFleetActionResult { Ok = false, Message = "Nave da frota não encontrada." };

            if (ship.DeployedInSpaceFleet)
            {
                ship.DeployedInSpaceFleet = false;
                return new HangarFleetActionResult
                {
                    Ok = true,
                    InstanceId = ship.InstanceId,
                    ShipCatalogId = ship.ShipCatalogId,
                    Message = $"{ship.CustomCallsign} recolhida ao Hangar (Reserva)."
                };
            }

            int maxDeploy = GetMaxDeployedFleetCapacity(hangar.HangarLevel);
            if (CountDeployed(hangar) >= maxDeploy)
            {
                return new HangarFleetActionResult
                {
                    Ok = false,
                    InstanceId = ship.InstanceId,
                    Message = $"Frota ativa no limite ({maxDeploy}/{maxDeploy}). Recolha outra nave ou evolua o Hangar!"
                };
            }

            var def = PlayableShipCatalog.Get(ship.ShipCatalogId);
            if (IsPlanetaryCapital(def) && CountDeployedCapitals(hangar) >= MaxPlanetaryCapitalsDeployed)
            {
                return new HangarFleetActionResult
                {
                    Ok = false,
                    InstanceId = ship.InstanceId,
                    Message = "Limite de 1 Fortaleza Planetária ativa por frota. Recolha a atual antes de embarcar outra."
                };
            }

            ship.DeployedInSpaceFleet = true;
            return new HangarFleetActionResult
            {
                Ok = true,
                InstanceId = ship.InstanceId,
                ShipCatalogId = ship.ShipCatalogId,
                Message = $"✦ {ship.CustomCallsign} escalada para a Frota Ativa — sairá junto no Espaço 3D!"
            };
        }

        public static HangarFleetActionResult TryCycleWingRole(HangarFleetManager hangar, string instanceId)
        {
            EnsureInitialized(hangar);
            var ship = FindByInstanceId(hangar, instanceId);
            if (ship == null)
                return new HangarFleetActionResult { Ok = false, Message = "Nave da frota não encontrada." };

            ship.WingRole = (BattleFleetWingRole)(((int)ship.WingRole + 1) % 4);
            return new HangarFleetActionResult
            {
                Ok = true,
                InstanceId = ship.InstanceId,
                ShipCatalogId = ship.ShipCatalogId,
                Message = $"{ship.CustomCallsign} → Ala {GetWingLabelPt(ship.WingRole)}."
            };
        }

        public static HangarFleetActionResult TryUpgradeFleetShip(
            HangarFleetManager hangar,
            ResourceMineSystem resources,
            InventorySystem inv,
            string instanceId,
            bool devFreeOverride = false)
        {
            EnsureInitialized(hangar);
            var ship = FindByInstanceId(hangar, instanceId);
            if (ship == null)
                return new HangarFleetActionResult { Ok = false, Message = "Nave da frota não encontrada." };
            if (ship.UpgradeLevel >= MaxUpgradeLevel)
                return new HangarFleetActionResult { Ok = false, InstanceId = ship.InstanceId, Message = $"{ship.CustomCallsign} já está no Nível Máximo (Mk.{MaxUpgradeLevel})!" };

            var def = PlayableShipCatalog.Get(ship.ShipCatalogId);
            var cost = ComputeUpgradeCost(def, ship.UpgradeLevel);
            if (!devFreeOverride && !CanAfford(cost, resources, inv))
            {
                return new HangarFleetActionResult
                {
                    Ok = false,
                    InstanceId = ship.InstanceId,
                    Message = $"Recursos insuficientes para evoluir {ship.CustomCallsign} ({cost.Sovereigns} SOB · {cost.Metals} Met · {cost.Minerals} Min)."
                };
            }

            if (!devFreeOverride)
                ConsumeCost(cost, resources, inv);

            ship.UpgradeLevel++;
            return new HangarFleetActionResult
            {
                Ok = true,
                InstanceId = ship.InstanceId,
                ShipCatalogId = ship.ShipCatalogId,
                Message = $"✦ {ship.CustomCallsign} evoluída para Mk.{ship.UpgradeLevel} (+{(int)Math.Round((ship.LevelStatMultiplier - 1f) * 100f)}% poder)!"
            };
        }

        public static HangarFleetActionResult TryScrapFleetShip(HangarFleetManager hangar, ResourceMineSystem resources, InventorySystem inv, string instanceId)
        {
            EnsureInitialized(hangar);
            var ship = FindByInstanceId(hangar, instanceId);
            if (ship == null)
                return new HangarFleetActionResult { Ok = false, Message = "Nave da frota não encontrada." };

            var def = PlayableShipCatalog.Get(ship.ShipCatalogId);
            var cost = ComputeBuildCost(def);
            int refundSob = Math.Max(60, cost.Sovereigns / 2);
            int refundMet = Math.Max(4, cost.Metals / 2);
            int refundMin = Math.Max(2, cost.Minerals / 2);

            hangar.BattleFleet.Remove(ship);
            if (inv != null) inv.Gold += refundSob;
            if (resources != null)
            {
                resources.AddResource(PlanetResourceType.Metals, refundMet, inv);
                resources.AddResource(PlanetResourceType.Minerals, refundMin, inv);
            }

            return new HangarFleetActionResult
            {
                Ok = true,
                InstanceId = instanceId,
                Message = $"{ship.CustomCallsign} desmontada (+{refundSob} SOB · +{refundMet} Met · +{refundMin} Min)."
            };
        }

        public static CraftedBattleFleetShip FindByInstanceId(HangarFleetManager hangar, string instanceId)
        {
            if (hangar?.BattleFleet == null || string.IsNullOrWhiteSpace(instanceId)) return null;
            for (int i = 0; i < hangar.BattleFleet.Count; i++)
            {
                if (hangar.BattleFleet[i] != null && string.Equals(hangar.BattleFleet[i].InstanceId, instanceId, StringComparison.OrdinalIgnoreCase))
                    return hangar.BattleFleet[i];
            }
            return null;
        }

        public static string GetWingLabelPt(BattleFleetWingRole role)
        {
            switch (role)
            {
                case BattleFleetWingRole.Vanguard: return "VANGUARDA";
                case BattleFleetWingRole.Artillery: return "ARTILHARIA";
                case BattleFleetWingRole.Support: return "SUPORTE";
                default: return "ESCOLTA";
            }
        }

        public static string GetWingLabelEn(BattleFleetWingRole role)
        {
            switch (role)
            {
                case BattleFleetWingRole.Vanguard: return "VANGUARD";
                case BattleFleetWingRole.Artillery: return "ARTILLERY";
                case BattleFleetWingRole.Support: return "SUPPORT";
                default: return "ESCORT";
            }
        }
    }
}
