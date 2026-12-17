using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Cosmos
{
    public enum FactionId
    {
        TerranUnion = 0,
        AquaGuild = 1,
        PyroForge = 2,
        CrystalConclave = 3,
        NomadFreefolk = 4
    }

    [Serializable]
    public class PlanetNode
    {
        public string PlanetId;
        public string Name;
        public PlanetBiome Biome;
        public FactionId ControllingFaction;
        public int SurfaceSeed;
        public float StarX;
        public float StarY;
        public float StarZ;
        public int DangerLevel;       // 1..4
        public int RequiredMinLevel = 1; // Bloqueio oficial de nível do Personagem Principal para entrar no planeta!
        public int RequiredWarpTier;  // 1..3
        public int RequiredShieldTier;// 0..2
        public float PlanetaryTimezoneOffsetHours; // Fuso horário axial do planeta (-12h a +12h em relação ao relógio 24h do mundo real)
        public PlanetRarity Rarity = PlanetRarity.Common;
        public List<PlanetResourceType> AvailableResources = new List<PlanetResourceType>(); // 1 a 3 recursos dependendo da raridade
        public int DefenderMonsterCount = 2; // Mais raro = mais monstros defendendo o planeta
        public bool IsColonized = true;            // Planeta colonizado possui frota orbital antes da descida em terra
        public bool OrbitalDefenseCleared = false; // Vira true após vencer o combate autônomo de naves
        public List<string> SurplusItemIds = new List<string>();
        public List<string> HighDemandItemIds = new List<string>();
    }

    [Serializable]
    public class StarshipState
    {
        public string CurrentPlanetId = "planet_terra_verde";
        public int Fuel = 12;
        public int MaxFuel = 20;
        public MotherShipEngineConfigState EngineConfig = new MotherShipEngineConfigState();

        public int WarpTier(int warpDockLevel) => warpDockLevel >= 4 ? 3 : warpDockLevel >= 2 ? 2 : 1;
        public float MaxWarpDistance(int warpDockLevel) => 22f + (warpDockLevel - 1) * 14f;
        public int ShieldTier(int shieldLevel) => shieldLevel >= 3 ? 2 : shieldLevel >= 1 ? 1 : 0;
    }

    /// <summary>
    /// Sistema estelar estilo Spore com liberdade de escolha de destino entre planetas,
    /// biomas distintos, perigos e especialidades econômicas.
    /// </summary>
    [Serializable]
    public class StarGalaxySystem
    {
        public int GalaxySeed;
        public StarshipState Ship = new StarshipState();
        public List<PlanetNode> Planets = new List<PlanetNode>();

        public StarGalaxySystem(int galaxySeed = 7742)
        {
            GalaxySeed = galaxySeed;
            GenerateDefaultSector(galaxySeed);
        }

        private void GenerateDefaultSector(int seed)
        {
            Planets.Clear();
            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_terra_verde",
                Name = "Terra Nova",
                Biome = PlanetBiome.Temperate,
                ControllingFaction = FactionId.TerranUnion,
                SurfaceSeed = seed + 11,
                StarX = 6.5f,
                StarY = 0.5f,
                StarZ = 4.5f,
                DangerLevel = 1,
                RequiredMinLevel = 1,
                RequiredWarpTier = 1,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = 0f,
                Rarity = PlanetRarity.Common,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.OrganicMatter },
                DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Common, 1),
                IsColonized = true,
                OrbitalDefenseCleared = true, // Base Principal já pertence ao jogador
                SurplusItemIds = new List<string> { "crop_turnip", "prod_milk", "seed_turnip", "res_organic" },
                HighDemandItemIds = new List<string> { "crop_crystalberry", "ore_crystal", "prod_wool", "res_metals" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_oceania",
                Name = "Oceania Prime",
                Biome = PlanetBiome.Oceanic,
                ControllingFaction = FactionId.AquaGuild,
                SurfaceSeed = seed + 29,
                StarX = 14f,
                StarY = 2f,
                StarZ = 6f,
                DangerLevel = 1,
                RequiredMinLevel = 12,
                RequiredWarpTier = 1,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = 4f,
                Rarity = PlanetRarity.Common,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals },
                DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Common, 1),
                SurplusItemIds = new List<string> { "crop_moonwheat", "seed_moonwheat", "res_minerals" },
                HighDemandItemIds = new List<string> { "crop_solarpepper", "ore_iron", "prod_milk" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_cristal",
                Name = "Aetherion",
                Biome = PlanetBiome.Crystalline,
                ControllingFaction = FactionId.CrystalConclave,
                SurfaceSeed = seed + 53,
                StarX = -15f,
                StarY = 4f,
                StarZ = 10f,
                DangerLevel = 2,
                RequiredMinLevel = 25,
                RequiredWarpTier = 1,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = 8f,
                Rarity = PlanetRarity.Rare,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.Metals },
                DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 2),
                SurplusItemIds = new List<string> { "ore_crystal", "prod_egg", "seed_crystalberry", "crop_crystalberry", "res_minerals" },
                HighDemandItemIds = new List<string> { "crop_turnip", "crop_moonwheat", "drop_magma", "res_organic" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_vulcan",
                Name = "Pyros IV",
                Biome = PlanetBiome.Volcanic,
                ControllingFaction = FactionId.PyroForge,
                SurfaceSeed = seed + 79,
                StarX = 24f,
                StarY = -3f,
                StarZ = -14f,
                DangerLevel = 3,
                RequiredMinLevel = 42,
                RequiredWarpTier = 2,
                RequiredShieldTier = 1,
                PlanetaryTimezoneOffsetHours = -6f,
                Rarity = PlanetRarity.Rare,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals },
                DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                SurplusItemIds = new List<string> { "crop_solarpepper", "seed_solarpepper", "ore_meteor", "drop_magma", "res_metals" },
                HighDemandItemIds = new List<string> { "crop_moonwheat", "prod_egg", "pot_heal", "res_organic" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_duna",
                Name = "Kharak Duna / Miragem",
                Biome = PlanetBiome.Arid,
                ControllingFaction = FactionId.NomadFreefolk,
                SurfaceSeed = seed + 107,
                StarX = -22f,
                StarY = -2f,
                StarZ = -18f,
                DangerLevel = 3,
                RequiredMinLevel = 54,
                RequiredWarpTier = 2,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = 12f,
                Rarity = PlanetRarity.Legendary,
                AvailableResources = new List<PlanetResourceType>
                {
                    PlanetResourceType.Metals,
                    PlanetResourceType.OrganicMatter,
                    PlanetResourceType.Minerals
                },
                DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 3),
                SurplusItemIds = new List<string> { "prod_wool", "ore_iron", "res_metals", "res_organic", "res_minerals" },
                HighDemandItemIds = new List<string> { "crop_turnip", "crop_crystalberry", "prod_milk" }
            });

            // 6 mundos adicionais da campanha para completar os 11 planetas oficiais do Bestiário (Lv. 1 -> Lv. 105)
            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_khardun",
                Name = "Khar-Dûn (Cap. I)",
                Biome = PlanetBiome.Arid,
                ControllingFaction = FactionId.NomadFreefolk,
                SurfaceSeed = seed + 131,
                StarX = 10f,
                StarY = -1f,
                StarZ = -6f,
                DangerLevel = 1,
                RequiredMinLevel = 1,
                RequiredWarpTier = 1,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = 2f,
                Rarity = PlanetRarity.Common,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals },
                DefenderMonsterCount = 3,
                IsColonized = false,
                OrbitalDefenseCleared = true,
                SurplusItemIds = new List<string> { "ore_iron", "ore_crystal", "res_metals" },
                HighDemandItemIds = new List<string> { "pot_heal", "crop_turnip" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_ferrum",
                Name = "Ferrum-IX (Cap. III)",
                Biome = PlanetBiome.Volcanic,
                ControllingFaction = FactionId.PyroForge,
                SurfaceSeed = seed + 157,
                StarX = 18f,
                StarY = 1f,
                StarZ = -10f,
                DangerLevel = 2,
                RequiredMinLevel = 22,
                RequiredWarpTier = 1,
                RequiredShieldTier = 0,
                PlanetaryTimezoneOffsetHours = -3f,
                Rarity = PlanetRarity.Rare,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals },
                DefenderMonsterCount = 3,
                SurplusItemIds = new List<string> { "ore_iron", "ore_meteor", "item_warp_fuel" },
                HighDemandItemIds = new List<string> { "pot_panacea", "crop_moonwheat" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_vyr",
                Name = "Selva de Vyr (Cap. VI)",
                Biome = PlanetBiome.Temperate,
                ControllingFaction = FactionId.TerranUnion,
                SurfaceSeed = seed + 181,
                StarX = -18f,
                StarY = 3f,
                StarZ = -12f,
                DangerLevel = 3,
                RequiredMinLevel = 65,
                RequiredWarpTier = 2,
                RequiredShieldTier = 1,
                PlanetaryTimezoneOffsetHours = 6f,
                Rarity = PlanetRarity.Rare,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                DefenderMonsterCount = 4,
                SurplusItemIds = new List<string> { "drop_slime", "pot_panacea", "res_organic" },
                HighDemandItemIds = new List<string> { "ore_meteor", "pot_fury_t2" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_fenda",
                Name = "Fenda dos Destroços (Cap. VII)",
                Biome = PlanetBiome.Crystalline,
                ControllingFaction = FactionId.CrystalConclave,
                SurfaceSeed = seed + 211,
                StarX = 28f,
                StarY = 5f,
                StarZ = 14f,
                DangerLevel = 4,
                RequiredMinLevel = 75,
                RequiredWarpTier = 3,
                RequiredShieldTier = 1,
                PlanetaryTimezoneOffsetHours = -8f,
                Rarity = PlanetRarity.Legendary,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals },
                DefenderMonsterCount = 4,
                SurplusItemIds = new List<string> { "drop_void", "item_warp_fuel", "ore_meteor" },
                HighDemandItemIds = new List<string> { "pot_heal_high", "pot_mana_rare" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_eclipse",
                Name = "Santuário do Eclipse (Cap. VIII)",
                Biome = PlanetBiome.Arid,
                ControllingFaction = FactionId.CrystalConclave,
                SurfaceSeed = seed + 239,
                StarX = -28f,
                StarY = -4f,
                StarZ = 16f,
                DangerLevel = 4,
                RequiredMinLevel = 85,
                RequiredWarpTier = 3,
                RequiredShieldTier = 2,
                PlanetaryTimezoneOffsetHours = -10f,
                Rarity = PlanetRarity.Legendary,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.Metals },
                DefenderMonsterCount = 5,
                SurplusItemIds = new List<string> { "drop_void", "pot_reflect_veil" },
                HighDemandItemIds = new List<string> { "pot_supreme_anu", "ore_crystal" }
            });

            Planets.Add(new PlanetNode
            {
                PlanetId = "planet_anu_core",
                Name = "Coração de ANU (Endgame)",
                Biome = PlanetBiome.Crystalline,
                ControllingFaction = FactionId.TerranUnion,
                SurfaceSeed = seed + 271,
                StarX = 0f,
                StarY = 8f,
                StarZ = 28f,
                DangerLevel = 4,
                RequiredMinLevel = 92,
                RequiredWarpTier = 3,
                RequiredShieldTier = 2,
                PlanetaryTimezoneOffsetHours = 0f,
                Rarity = PlanetRarity.Legendary,
                AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                DefenderMonsterCount = 5,
                SurplusItemIds = new List<string> { "ore_crystal", "ore_meteor", "drop_void", "pot_supreme_anu" },
                HighDemandItemIds = new List<string> { "pot_phoenix_serum" }
            });
        }

        public PlanetNode GetCurrentPlanet() => GetPlanet(Ship.CurrentPlanetId);
        public PlanetNode GetPlanet(string planetId) => Planets.Find(p => p.PlanetId == planetId);

        public float DistanceBetween(PlanetNode a, PlanetNode b)
        {
            float dx = a.StarX - b.StarX;
            float dy = a.StarY - b.StarY;
            float dz = a.StarZ - b.StarZ;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        public int ComputeFuelCost(PlanetNode from, PlanetNode to, int warpDockLevel)
        {
            float dist = DistanceBetween(from, to);
            float discount = Math.Max(0.45f, 1.0f - (warpDockLevel - 1) * 0.12f);
            return Math.Max(1, (int)Math.Ceiling((dist / 7f) * discount));
        }

        public bool CanTravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, out int fuelCost, out string reason)
        {
            return CanTravelTo(targetPlanetId, warpDockLevel, shieldLevel, mainHeroLevel: 100, out fuelCost, out reason);
        }

        public bool CanTravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, int mainHeroLevel, out int fuelCost, out string reason)
        {
            fuelCost = 0;
            var current = GetCurrentPlanet();
            var target = GetPlanet(targetPlanetId);
            if (current == null || target == null)
            {
                reason = "Planeta inválido.";
                return false;
            }
            if (current.PlanetId == target.PlanetId)
            {
                reason = "Você já está neste planeta.";
                return false;
            }
            if (mainHeroLevel < target.RequiredMinLevel)
            {
                reason = $"BLOQUEADO POR NÍVEL: {target.Name} exige Personagem Principal no Nível {target.RequiredMinLevel} (atual: Lv. {mainHeroLevel}).";
                return false;
            }
            if (Ship.WarpTier(warpDockLevel) < target.RequiredWarpTier)
            {
                reason = $"Requer Motor de Dobra Nível {target.RequiredWarpTier * 2 - 1} na Base.";
                return false;
            }
            if (Ship.ShieldTier(shieldLevel) < target.RequiredShieldTier)
            {
                reason = $"Requer Escudo Planetário/Térmico Nível {target.RequiredShieldTier}.";
                return false;
            }

            float dist = DistanceBetween(current, target);
            if (dist > Ship.MaxWarpDistance(warpDockLevel))
            {
                reason = $"Planeta além do alcance atual ({dist:0.0} ly). Evolua a Doca Espacial!";
                return false;
            }

            fuelCost = ComputeFuelCost(current, target, warpDockLevel);
            if (Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente ({fuelCost} células necessárias, você tem {Ship.Fuel}).";
                return false;
            }

            reason = $"Rota pronta para {target.Name} (Custo: {fuelCost} combustível).";
            return true;
        }

        public bool TravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, out string reason)
        {
            return TravelTo(targetPlanetId, warpDockLevel, shieldLevel, mainHeroLevel: 100, out reason);
        }

        public bool TravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, int mainHeroLevel, out string reason)
        {
            if (!CanTravelTo(targetPlanetId, warpDockLevel, shieldLevel, mainHeroLevel, out int fuelCost, out reason))
                return false;

            Ship.Fuel -= fuelCost;
            Ship.CurrentPlanetId = targetPlanetId;
            var dest = GetCurrentPlanet();
            reason = $"Pouso concluído em {dest.Name} ({dest.Biome})!";
            return true;
        }

        public bool RefuelFromInventory(InventorySystem inv, out string reason)
        {
            if (Ship.Fuel >= Ship.MaxFuel)
            {
                reason = "Tanque já está cheio.";
                return false;
            }
            if (!inv.RemoveItem("item_warp_fuel", 1))
            {
                reason = "Sem Célula de Dobra no inventário.";
                return false;
            }
            Ship.Fuel = Math.Min(Ship.MaxFuel, Ship.Fuel + 5);
            reason = $"Nave reabastecida (+5 combustível, total {Ship.Fuel}/{Ship.MaxFuel}).";
            return true;
        }
    }
}
