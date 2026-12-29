using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Base
{
    public enum BaseModuleType
    {
        Silo = 0,
        Barn = 1,
        Greenhouse = 2,
        ArmoryLab = 3,
        WarpDock = 4,
        PlanetaryShield = 5
    }

    public class BaseModuleDefinition
    {
        public BaseModuleType Module;
        public string Name;
        public string Summary;
        public int MaxLevel = 5;
        public int BaseGoldCost;
        public int BaseMetalsCost;
        public int BaseOrganicCost;
        public int BaseMineralsCost;
    }

    /// <summary>
    /// Gerencia upgrades da Base Planetária e da Nave Espacial (Silo, Celeiro, Estufa,
    /// Forja Tática, Doca Espacial e Embaixada) usando Metais e Minerais
    /// (economia HARDCORE).
    /// </summary>
    [Serializable]
    public class BaseUpgradeManager
    {
        public int SiloLevel = 1;
        public int BarnLevel = 1;
        public int GreenhouseLevel = 0;
        public int ArmoryLabLevel = 1;
        public int WarpDockLevel = 1;
        public int PlanetaryShieldLevel = 0;

        public static readonly Dictionary<BaseModuleType, BaseModuleDefinition> Catalog =
            new Dictionary<BaseModuleType, BaseModuleDefinition>
            {
                [BaseModuleType.Silo] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.Silo,
                    Name = "Silo & Hangar de Carga",
                    Summary = "Aumenta em +12 os slots do inventário por nível.",
                    BaseGoldCost = 280,
                    BaseMetalsCost = 8,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 4
                },
                [BaseModuleType.Barn] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.Barn,
                    Name = "Celeiro Automatizado",
                    Summary = "Aumenta limite de animais (+2/nível) e ativa alimentador automático no Nv.2.",
                    BaseGoldCost = 320,
                    BaseMetalsCost = 6,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 3
                },
                [BaseModuleType.Greenhouse] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.Greenhouse,
                    Name = "Estufa Climática",
                    Summary = "Nv.1 ignora estação; Nv.2 ativa irrigadores automáticos na fazenda.",
                    BaseGoldCost = 380,
                    BaseMetalsCost = 5,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 6
                },
                [BaseModuleType.ArmoryLab] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.ArmoryLab,
                    Name = "Forja & Lab Bio-Tático",
                    Summary = "Desbloqueia receitas raras e concede +2 ATK/MAG por nível ao esquadrão.",
                    BaseGoldCost = 400,
                    BaseMetalsCost = 10,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 8
                },
                [BaseModuleType.WarpDock] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.WarpDock,
                    Name = "Doca Espacial & Comando de Frota",
                    Summary = "Constrói Naves Mãe, Transporte de Guerreiros e Naves de Recursos; amplia alcance de dobra.",
                    BaseGoldCost = 500,
                    BaseMetalsCost = 14,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 12
                },
                [BaseModuleType.PlanetaryShield] = new BaseModuleDefinition
                {
                    Module = BaseModuleType.PlanetaryShield,
                    Name = "Embaixada & Radar Galáctico",
                    Summary = "Diplomacia contínua com facções (+Reputação diária) e alerta de invasões nos planetas.",
                    BaseGoldCost = 450,
                    BaseMetalsCost = 8,
                    BaseOrganicCost = 0,
                    BaseMineralsCost = 10
                }
            };

        public int GetLevel(BaseModuleType module)
        {
            switch (module)
            {
                case BaseModuleType.Silo: return SiloLevel;
                case BaseModuleType.Barn: return BarnLevel;
                case BaseModuleType.Greenhouse: return GreenhouseLevel;
                case BaseModuleType.ArmoryLab: return ArmoryLabLevel;
                case BaseModuleType.WarpDock: return WarpDockLevel;
                default: return PlanetaryShieldLevel;
            }
        }

        private void SetLevel(BaseModuleType module, int value)
        {
            switch (module)
            {
                case BaseModuleType.Silo: SiloLevel = value; break;
                case BaseModuleType.Barn: BarnLevel = value; break;
                case BaseModuleType.Greenhouse: GreenhouseLevel = value; break;
                case BaseModuleType.ArmoryLab: ArmoryLabLevel = value; break;
                case BaseModuleType.WarpDock: WarpDockLevel = value; break;
                case BaseModuleType.PlanetaryShield: PlanetaryShieldLevel = value; break;
            }
        }

        public (int goldCost, int metalsCost, int organicCost, int mineralsCost) GetNextUpgradeCost(BaseModuleType module)
        {
            var def = Catalog[module];
            int curr = GetLevel(module);
            int nextFactor = curr + 1;
            return (
                def.BaseGoldCost * nextFactor,
                def.BaseMetalsCost * nextFactor,
                def.BaseOrganicCost * nextFactor,
                def.BaseMineralsCost * nextFactor
            );
        }

        public bool TryUpgrade(BaseModuleType module, InventorySystem inv, out string reason)
        {
            return TryUpgrade(module, inv, null, out reason);
        }

        public bool TryUpgrade(BaseModuleType module, InventorySystem inv, ResourceMineSystem resourceMine, out string reason)
        {
            var def = Catalog[module];
            int curr = GetLevel(module);
            if (curr >= def.MaxLevel)
            {
                reason = $"{def.Name} já está no nível máximo ({def.MaxLevel}).";
                return false;
            }

            var (goldCost, metalsCost, organicCost, mineralsCost) = GetNextUpgradeCost(module);
            if (inv.Gold < goldCost)
            {
                reason = $"SOB insuficientes ({goldCost:N0} SOB necessários).";
                return false;
            }

            int haveMetals = resourceMine != null ? resourceMine.Metals : inv.GetCount("res_metals");
            int haveOrganic = organicCost > 0
                ? (resourceMine != null ? resourceMine.OrganicMatter : inv.GetCount("res_organic"))
                : 0;
            int haveMinerals = resourceMine != null ? resourceMine.Minerals : inv.GetCount("res_minerals");

            if (haveMetals < metalsCost || (organicCost > 0 && haveOrganic < organicCost) || haveMinerals < mineralsCost)
            {
                reason = $"Recursos insuficientes para {def.Name}: requer {metalsCost} Metais, {mineralsCost} Minerais.";
                return false;
            }

            inv.Gold -= goldCost;
            if (resourceMine != null)
            {
                resourceMine.ConsumeResource(PlanetResourceType.Metals, metalsCost, inv);
                if (organicCost > 0)
                    resourceMine.ConsumeResource(PlanetResourceType.OrganicMatter, organicCost, inv);
                resourceMine.ConsumeResource(PlanetResourceType.Minerals, mineralsCost, inv);
            }
            else
            {
                inv.RemoveItem("res_metals", metalsCost);
                if (organicCost > 0)
                    inv.RemoveItem("res_organic", organicCost);
                inv.RemoveItem("res_minerals", mineralsCost);
            }

            int nextLevel = curr + 1;
            SetLevel(module, nextLevel);

            if (module == BaseModuleType.Silo)
                inv.MaxSlots = Math.Max(inv.MaxSlots, 48 + (nextLevel - 1) * 12);

            reason = $"{def.Name} evoluído para Nível {nextLevel}!";
            return true;
        }

        /// <summary>Mapeia um predio do <see cref="BaseBuildingCatalog"/> para seu modulo de upgrade correspondente.</summary>
        public static BaseModuleType? GetUpgradeModuleForBuilding(string buildingId)
        {
            return TryGetUpgradeModuleForBuilding(buildingId, out var module) ? module : (BaseModuleType?)null;
        }

        public static bool TryGetUpgradeModuleForBuilding(string buildingId, out BaseModuleType module)
        {
            module = BaseModuleType.Silo;
            if (string.IsNullOrWhiteSpace(buildingId)) return false;
            switch (buildingId.Trim().ToLowerInvariant())
            {
                case "base_hub":
                case "planetary_mine":
                case "anu_bridge":
                    module = BaseModuleType.Silo;
                    return true;
                case "barn_building":
                    module = BaseModuleType.Barn;
                    return true;
                case "anu_astral_shrine":
                    module = BaseModuleType.Greenhouse;
                    return true;
                case "barracks_factory":
                case "anu_spire_tower":
                    module = BaseModuleType.ArmoryLab;
                    return true;
                case "hangar_building":
                case "starship_pad":
                case "anu_relay_beacon":
                    module = BaseModuleType.WarpDock;
                    return true;
                case "embassy_comms":
                case "anu_defense_turret":
                case "anu_wall_straight":
                case "anu_gatehouse":
                    module = BaseModuleType.PlanetaryShield;
                    return true;
                default:
                    return false;
            }
        }

        public static string GetPrimaryBuildingIdForModule(BaseModuleType module)
        {
            switch (module)
            {
                case BaseModuleType.Silo: return "planetary_mine";
                case BaseModuleType.Barn: return "barn_building";
                case BaseModuleType.Greenhouse: return "anu_astral_shrine";
                case BaseModuleType.ArmoryLab: return "barracks_factory";
                case BaseModuleType.WarpDock: return "hangar_building";
                case BaseModuleType.PlanetaryShield: return "embassy_comms";
                default: return BaseBuildingCatalog.HeadquartersId;
            }
        }
    }
}
