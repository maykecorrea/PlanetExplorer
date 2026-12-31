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
        public float MaxWarpDistance(int warpDockLevel) => 28f + (Math.Max(1, warpDockLevel) - 1) * 14f;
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
                OrbitalDefenseCleared = false, // Exige limpeza orbital explícita (paridade com Server/planet_conquest.mjs)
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

        public PlanetNode GetCurrentPlanet() => Ship != null ? GetPlanetOrSecret(Ship.CurrentPlanetId) : null;
        public PlanetNode GetPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId) || Planets == null) return null;
            string clean = planetId.Trim();
            return Planets.Find(p => p != null && string.Equals(p.PlanetId, clean, StringComparison.OrdinalIgnoreCase));
        }

        public float DistanceBetween(PlanetNode a, PlanetNode b)
        {
            float dx = a.StarX - b.StarX;
            float dy = a.StarY - b.StarY;
            float dz = a.StarZ - b.StarZ;
            return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }

        [NonSerialized]
        public float ColonyWarpFuelCostMultiplier = 1.0f;

        /// <summary>Sincroniza o desconto de combustível de dobra das colônias conquistadas (até -25%).</summary>
        public void SyncColonyWarpFuelMultiplier(PlanetConquestManager conquest)
        {
            ColonyWarpFuelCostMultiplier = conquest != null
                ? Math.Max(0.75f, Math.Min(1.0f, conquest.GetGalacticConquestBonuses().WarpFuelCostMultiplier))
                : 1.0f;
        }

        public int ComputeFuelCost(PlanetNode from, PlanetNode to, int warpDockLevel)
        {
            return ComputeFuelCost(from, to, warpDockLevel, ColonyWarpFuelCostMultiplier);
        }

        public int ComputeFuelCost(PlanetNode from, PlanetNode to, int warpDockLevel, PlanetConquestManager conquest)
        {
            float mult = conquest != null ? conquest.GetGalacticConquestBonuses().WarpFuelCostMultiplier : ColonyWarpFuelCostMultiplier;
            return ComputeFuelCost(from, to, warpDockLevel, mult);
        }

        public int ComputeFuelCost(PlanetNode from, PlanetNode to, int warpDockLevel, float colonyFuelCostMultiplier)
        {
            if (from == null || to == null) return 1;
            float dist = DistanceBetween(from, to);
            float discount = Math.Max(0.45f, 1.0f - (warpDockLevel - 1) * 0.12f);
            float colonyMult = float.IsNaN(colonyFuelCostMultiplier) || float.IsInfinity(colonyFuelCostMultiplier)
                ? 1.0f
                : Math.Max(0.75f, Math.Min(1.0f, colonyFuelCostMultiplier));
            return Math.Max(1, (int)Math.Ceiling((dist / 7f) * discount * colonyMult));
        }

        [Obsolete("Use overload passing explicit mainHeroLevel.")]
        public bool CanTravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, out int fuelCost, out string reason)
        {
            return CanTravelTo(targetPlanetId, warpDockLevel, shieldLevel, mainHeroLevel: 1, out fuelCost, out reason);
        }

        public bool CanTravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, int mainHeroLevel, out int fuelCost, out string reason)
        {
            fuelCost = 0;
            if (Ship == null)
            {
                reason = "Nave indisponível.";
                return false;
            }
            var current = GetCurrentPlanet();
            var target = GetPlanetOrSecret(targetPlanetId);
            if (current == null || target == null)
            {
                reason = "Planeta inválido.";
                return false;
            }
            if (string.Equals(current.PlanetId, target.PlanetId, StringComparison.OrdinalIgnoreCase))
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
                int reqDockLv = target.RequiredWarpTier >= 3 ? 4 : (target.RequiredWarpTier >= 2 ? 2 : 1);
                reason = $"Requer Motor de Dobra Nível {reqDockLv} na Base (Tier {target.RequiredWarpTier}).";
                return false;
            }
            if (Ship.ShieldTier(shieldLevel) < target.RequiredShieldTier)
            {
                int reqShieldLv = target.RequiredShieldTier >= 2 ? 3 : (target.RequiredShieldTier >= 1 ? 1 : 0);
                reason = $"Requer Escudo Planetário/Térmico Nível {reqShieldLv} (Tier {target.RequiredShieldTier}).";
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

        /// <summary>
        /// Registra de forma idempotente o Planeta Secreto (<c>planet_secret_aether</c>) no setor estelar
        /// após coletar 5/5 pedaços do Mapa Cósmico, preservando os 11 planetas iniciais em sessões novas.
        /// </summary>
        public PlanetNode EnsureSecretPlanetAetherUnlocked()
        {
            if (Planets == null)
                Planets = new List<PlanetNode>();
            var existing = Planets.Find(p =>
                p != null && string.Equals(p.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase));
            if (existing != null) return existing;
            var node = SecretPlanetBiomeRegistry.CreateSecretPlanetNode(GalaxySeed);
            Planets.Add(node);
            return node;
        }

        /// <summary>
        /// Sincroniza a presença do Planeta Secreto (<c>planet_secret_aether</c>) na lista <see cref="Planets"/>.
        /// Quando <paramref name="unlocked"/> é <c>true</c>, delega para <see cref="EnsureSecretPlanetAetherUnlocked"/>;
        /// quando <c>false</c>, remove todas as ocorrências do planeta secreto (case-insensitive) e reposiciona
        /// <see cref="StarshipState.CurrentPlanetId"/> em <c>planet_terra_verde</c> caso a nave estivesse nele.
        /// Retorna <c>true</c> se o estado da galáxia foi alterado.
        /// </summary>
        public bool SetSecretPlanetAetherUnlocked(bool unlocked)
        {
            if (Planets == null)
                Planets = new List<PlanetNode>();

            if (unlocked)
            {
                bool alreadyPresent = Planets.Exists(p =>
                    p != null && string.Equals(p.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase));
                EnsureSecretPlanetAetherUnlocked();
                return !alreadyPresent;
            }

            int removed = Planets.RemoveAll(p =>
                p != null && string.Equals(p.PlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase));
            bool shipReset = false;
            if (Ship != null && string.Equals(Ship.CurrentPlanetId, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                Ship.CurrentPlanetId = "planet_terra_verde";
                shipReset = true;
            }
            return removed > 0 || shipReset;
        }

        /// <summary>
        /// Valida os requisitos reais de progressão (nível do herói principal, Tier de Dobra e Tier de Escudo)
        /// para pouso direto a partir do Voo Espacial 3D sem falsos bloqueios de distância ou combustível quando
        /// a nave já voou fisicamente até a órbita do planeta.
        /// </summary>
        public bool CanLandOnPlanet(
            string targetPlanetId,
            int warpDockLevel,
            int shieldLevel,
            int mainHeroLevel,
            out string reasonPt,
            out string reasonEn)
        {
            var target = GetAnyPlanet(targetPlanetId);
            if (target == null)
            {
                reasonPt = "Planeta não encontrado no setor estelar.";
                reasonEn = "Planet not found in the star sector.";
                return false;
            }

            if (mainHeroLevel < target.RequiredMinLevel)
            {
                reasonPt = $"BLOQUEADO POR NÍVEL: {target.Name} exige Herói Principal no Nível {target.RequiredMinLevel} (atual: Lv. {mainHeroLevel}).";
                reasonEn = $"LEVEL LOCKED: {target.Name} requires Main Hero Level {target.RequiredMinLevel} (current: Lv. {mainHeroLevel}).";
                return false;
            }

            int currentWarpTier = Ship != null ? Ship.WarpTier(warpDockLevel) : 1;
            if (currentWarpTier < target.RequiredWarpTier)
            {
                int reqDockLv = target.RequiredWarpTier >= 3 ? 4 : (target.RequiredWarpTier >= 2 ? 2 : 1);
                reasonPt = $"DOBRA INSUFICIENTE: {target.Name} exige Motor de Dobra Tier {target.RequiredWarpTier} (Doca Nv. {reqDockLv} na Base).";
                reasonEn = $"WARP TIER LOCKED: {target.Name} requires Warp Drive Tier {target.RequiredWarpTier} (Dock Lv. {reqDockLv} at Base).";
                return false;
            }

            int currentShieldTier = Ship != null ? Ship.ShieldTier(shieldLevel) : 0;
            if (currentShieldTier < target.RequiredShieldTier)
            {
                int reqShieldLv = target.RequiredShieldTier >= 2 ? 3 : (target.RequiredShieldTier >= 1 ? 1 : 0);
                reasonPt = $"ESCUDO INSUFICIENTE: {target.Name} exige Escudo Planetário Tier {target.RequiredShieldTier} (Nv. {reqShieldLv} na Base).";
                reasonEn = $"SHIELD TIER LOCKED: {target.Name} requires Planetary Shield Tier {target.RequiredShieldTier} (Lv. {reqShieldLv} at Base).";
                return false;
            }

            reasonPt = $"Aproximação orbital autorizada para {target.Name}.";
            reasonEn = $"Orbital landing cleared for {target.Name}.";
            return true;
        }

        [Obsolete("Use overload passing explicit mainHeroLevel.")]
        public bool TravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, out string reason)
        {
            return TravelTo(targetPlanetId, warpDockLevel, shieldLevel, mainHeroLevel: 1, out reason);
        }

        public bool TravelTo(string targetPlanetId, int warpDockLevel, int shieldLevel, int mainHeroLevel, out string reason)
        {
            if (!CanTravelTo(targetPlanetId, warpDockLevel, shieldLevel, mainHeroLevel, out int fuelCost, out reason))
                return false;

            var dest = GetPlanetOrSecret(targetPlanetId);
            Ship.Fuel -= fuelCost;
            Ship.CurrentPlanetId = dest != null ? dest.PlanetId : targetPlanetId.Trim();
            reason = dest != null
                ? $"Pouso concluído em {dest.Name} ({dest.Biome})!"
                : "Pouso concluído!";
            return true;
        }

        public static readonly string[] SecretCampaignPlanetIds =
        {
            SecretPlanetSceneCatalog.ObsidianOrbPlanetId,
            SecretPlanetSceneCatalog.NebulaDraconisPlanetId,
            SecretPlanetSceneCatalog.TalassaGeladaPlanetId,
            SecretPlanetSceneCatalog.EtherForgePlanetId,
            SecretPlanetSceneCatalog.ThroneOfStarsPlanetId,
        };

        public static bool IsSecretCampaignPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string clean = planetId.Trim();
            if (string.Equals(clean, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
                return true;
            for (int i = 0; i < SecretCampaignPlanetIds.Length; i++)
                if (string.Equals(clean, SecretCampaignPlanetIds[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool TryCreateSecretCampaignPlanetNode(string planetId, int galaxySeed, out PlanetNode node)
        {
            node = null;
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string clean = planetId.Trim();
            if (string.Equals(clean, SecretPlanetBiomeRegistry.SecretPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                node = SecretPlanetBiomeRegistry.CreateSecretPlanetNode(galaxySeed);
                return true;
            }
            if (string.Equals(clean, SecretPlanetSceneCatalog.ObsidianOrbPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                node = new PlanetNode
                {
                    PlanetId = SecretPlanetSceneCatalog.ObsidianOrbPlanetId,
                    Name = "Orbe de Obsidiana",
                    Biome = PlanetBiome.Volcanic,
                    ControllingFaction = FactionId.PyroForge,
                    SurfaceSeed = galaxySeed + 1409,
                    StarX = 32f, StarY = -6f, StarZ = -24f,
                    DangerLevel = 3,
                    RequiredMinLevel = 45,
                    RequiredWarpTier = 2,
                    RequiredShieldTier = 1,
                    PlanetaryTimezoneOffsetHours = -5f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_meteor", "drop_magma", "res_metals" },
                    HighDemandItemIds = new List<string> { "pot_panacea", "res_organic" }
                };
                return true;
            }
            if (string.Equals(clean, SecretPlanetSceneCatalog.NebulaDraconisPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                node = new PlanetNode
                {
                    PlanetId = SecretPlanetSceneCatalog.NebulaDraconisPlanetId,
                    Name = "Nébula Draconis",
                    Biome = PlanetBiome.Volcanic,
                    ControllingFaction = FactionId.CrystalConclave,
                    SurfaceSeed = galaxySeed + 1709,
                    StarX = -34f, StarY = 9f, StarZ = -20f,
                    DangerLevel = 4,
                    RequiredMinLevel = 68,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 1,
                    PlanetaryTimezoneOffsetHours = 7f,
                    Rarity = PlanetRarity.Legendary,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals, PlanetResourceType.OrganicMatter },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 4),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_crystal", "drop_void", "res_organic" },
                    HighDemandItemIds = new List<string> { "pot_supreme_anu", "ore_meteor" }
                };
                return true;
            }
            if (string.Equals(clean, SecretPlanetSceneCatalog.TalassaGeladaPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                node = new PlanetNode
                {
                    PlanetId = SecretPlanetSceneCatalog.TalassaGeladaPlanetId,
                    Name = "Tálassa Gelada",
                    Biome = PlanetBiome.Glacial,
                    ControllingFaction = FactionId.AquaGuild,
                    SurfaceSeed = galaxySeed + 1801,
                    StarX = 26f, StarY = -7f, StarZ = 8f,
                    DangerLevel = 3,
                    RequiredMinLevel = 48,
                    RequiredWarpTier = 2,
                    RequiredShieldTier = 1,
                    PlanetaryTimezoneOffsetHours = -7f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.OrganicMatter },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "res_minerals", "res_organic" },
                    HighDemandItemIds = new List<string> { "drop_magma", "res_metals" }
                };
                return true;
            }
            if (string.Equals(clean, SecretPlanetSceneCatalog.EtherForgePlanetId, StringComparison.OrdinalIgnoreCase))
            {
                node = new PlanetNode
                {
                    PlanetId = SecretPlanetSceneCatalog.EtherForgePlanetId,
                    Name = "Forja de Éter",
                    Biome = PlanetBiome.Volcanic,
                    ControllingFaction = FactionId.PyroForge,
                    SurfaceSeed = galaxySeed + 1907,
                    StarX = 36f, StarY = 7f, StarZ = 22f,
                    DangerLevel = 3,
                    RequiredMinLevel = 72,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 2,
                    PlanetaryTimezoneOffsetHours = -9f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_meteor", "item_warp_fuel", "res_metals" },
                    HighDemandItemIds = new List<string> { "pot_heal_high", "res_organic" }
                };
                return true;
            }
            if (string.Equals(clean, SecretPlanetSceneCatalog.ThroneOfStarsPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                node = new PlanetNode
                {
                    PlanetId = SecretPlanetSceneCatalog.ThroneOfStarsPlanetId,
                    Name = "Trono das Estrelas",
                    Biome = PlanetBiome.Crystalline,
                    ControllingFaction = FactionId.TerranUnion,
                    SurfaceSeed = galaxySeed + 2503,
                    StarX = -6f, StarY = 14f, StarZ = 38f,
                    DangerLevel = 4,
                    RequiredMinLevel = 88,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 2,
                    PlanetaryTimezoneOffsetHours = 0f,
                    Rarity = PlanetRarity.Legendary,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 4),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_crystal", "drop_void", "pot_supreme_anu" },
                    HighDemandItemIds = new List<string> { "pot_phoenix_serum" }
                };
                return true;
            }
            return false;
        }

        public static readonly string[] StoryWaypointPlanetIds =
        {
            TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId,
            TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId,
        };

        public static readonly string[] ExtraCosmosConquestPlanetIds =
        {
            "cosmos_planet_12",
            "cosmos_planet_13",
            "cosmos_planet_15",
            "cosmos_planet_16",
            "cosmos_planet_20",
            "cosmos_planet_21",
            "cosmos_planet_22",
            "cosmos_planet_23",
            "cosmos_planet_24",
            "cosmos_planet_jupiter",
        };

        [NonSerialized]
        private List<PlanetNode> _extraConquestAndWaypointPlanets;
        [NonSerialized]
        private int _extraConquestAndWaypointSeed;

        /// <summary>
        /// Catálogo somente-leitura dos 2 waypoints orbitais de história (<c>planet_mar_nevoa</c>,
        /// <c>planet_porto_livre</c>) e dos 10 mundos extras não-secretos do Cosmos conquistáveis/colonizáveis,
        /// mantido fora de <see cref="Planets"/> para preservar <c>Planets.Count == 11</c> em campanhas novas.
        /// </summary>
        public IReadOnlyList<PlanetNode> ExtraConquestAndWaypointPlanets
        {
            get
            {
                if (_extraConquestAndWaypointPlanets == null || _extraConquestAndWaypointSeed != GalaxySeed)
                {
                    _extraConquestAndWaypointPlanets = BuildExtraConquestAndWaypointPlanets(GalaxySeed);
                    _extraConquestAndWaypointSeed = GalaxySeed;
                }
                return _extraConquestAndWaypointPlanets.AsReadOnly();
            }
        }

        public static bool IsStoryWaypointPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string clean = planetId.Trim();
            for (int i = 0; i < StoryWaypointPlanetIds.Length; i++)
                if (string.Equals(clean, StoryWaypointPlanetIds[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static bool IsExtraCosmosConquestPlanetId(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            string clean = planetId.Trim();
            for (int i = 0; i < ExtraCosmosConquestPlanetIds.Length; i++)
                if (string.Equals(clean, ExtraCosmosConquestPlanetIds[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static List<PlanetNode> BuildExtraConquestAndWaypointPlanets(int seed)
        {
            return new List<PlanetNode>
            {
                // 2 Waypoints orbitais de história (desbloqueiam o lockout de CanLandOnPlanet fora do DevMode)
                new PlanetNode
                {
                    PlanetId = TerraNovaOrbitalEntryRules.MarDeNevoaSpacePlanetId,
                    Name = "Mar de Névoa Ômega",
                    Biome = PlanetBiome.Oceanic,
                    ControllingFaction = FactionId.AquaGuild,
                    SurfaceSeed = seed + 901,
                    StarX = -30f, StarY = -2f, StarZ = 20f,
                    DangerLevel = 4,
                    RequiredMinLevel = 85,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 2,
                    PlanetaryTimezoneOffsetHours = -11f,
                    Rarity = PlanetRarity.Legendary,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.OrganicMatter },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 4),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "drop_void", "res_minerals" },
                    HighDemandItemIds = new List<string> { "pot_supreme_anu", "item_warp_fuel" }
                },
                new PlanetNode
                {
                    PlanetId = TerraNovaOrbitalEntryRules.PortoLivreSpacePlanetId,
                    Name = "Porto Livre de ANU",
                    Biome = PlanetBiome.Temperate,
                    ControllingFaction = FactionId.TerranUnion,
                    SurfaceSeed = seed + 1103,
                    StarX = 4f, StarY = 9f, StarZ = 31f,
                    DangerLevel = 4,
                    RequiredMinLevel = 92,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 2,
                    PlanetaryTimezoneOffsetHours = 0f,
                    Rarity = PlanetRarity.Legendary,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 4),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "pot_supreme_anu", "pot_phoenix_serum" },
                    HighDemandItemIds = new List<string> { "ore_crystal", "ore_meteor" }
                },
                // 10 Mundos extras não-secretos do Cosmos (paridade 1:1 com SquadPlanetTheaterCatalog e Server/planet_conquest.mjs)
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_12",
                    Name = "Vespera Prime",
                    Biome = PlanetBiome.Temperate,
                    ControllingFaction = FactionId.TerranUnion,
                    SurfaceSeed = seed + 1201,
                    StarX = 12f, StarY = 3f, StarZ = 12f,
                    DangerLevel = 1,
                    RequiredMinLevel = 10,
                    RequiredWarpTier = 1,
                    RequiredShieldTier = 0,
                    PlanetaryTimezoneOffsetHours = 1f,
                    Rarity = PlanetRarity.Common,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.OrganicMatter },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Common, 1),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "crop_turnip", "res_organic" },
                    HighDemandItemIds = new List<string> { "res_metals", "ore_iron" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_13",
                    Name = "Kaelor Abissal",
                    Biome = PlanetBiome.Oceanic,
                    ControllingFaction = FactionId.AquaGuild,
                    SurfaceSeed = seed + 1301,
                    StarX = -14f, StarY = -5f, StarZ = 19f,
                    DangerLevel = 3,
                    RequiredMinLevel = 40,
                    RequiredWarpTier = 2,
                    RequiredShieldTier = 1,
                    PlanetaryTimezoneOffsetHours = -4f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.OrganicMatter },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "res_minerals", "res_organic" },
                    HighDemandItemIds = new List<string> { "ore_meteor", "pot_heal_high" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_15",
                    Name = "Zefíria IV",
                    Biome = PlanetBiome.Temperate,
                    ControllingFaction = FactionId.NomadFreefolk,
                    SurfaceSeed = seed + 1511,
                    StarX = 20f, StarY = 6f, StarZ = -4f,
                    DangerLevel = 2,
                    RequiredMinLevel = 25,
                    RequiredWarpTier = 1,
                    RequiredShieldTier = 0,
                    PlanetaryTimezoneOffsetHours = 5f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 2),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "res_organic", "res_minerals" },
                    HighDemandItemIds = new List<string> { "res_metals", "pot_panacea" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_16",
                    Name = "Cinturão de Ágata",
                    Biome = PlanetBiome.Crystalline,
                    ControllingFaction = FactionId.CrystalConclave,
                    SurfaceSeed = seed + 1601,
                    StarX = -20f, StarY = 2f, StarZ = 6f,
                    DangerLevel = 2,
                    RequiredMinLevel = 20,
                    RequiredWarpTier = 1,
                    RequiredShieldTier = 0,
                    PlanetaryTimezoneOffsetHours = 7f,
                    Rarity = PlanetRarity.Common,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Common, 2),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_crystal", "res_minerals" },
                    HighDemandItemIds = new List<string> { "crop_moonwheat", "res_organic" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_20",
                    Name = "Santuário de Jade",
                    Biome = PlanetBiome.Temperate,
                    ControllingFaction = FactionId.TerranUnion,
                    SurfaceSeed = seed + 2003,
                    StarX = -11f, StarY = 5f, StarZ = -15f,
                    DangerLevel = 2,
                    RequiredMinLevel = 30,
                    RequiredWarpTier = 1,
                    RequiredShieldTier = 0,
                    PlanetaryTimezoneOffsetHours = 3f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 2),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "res_organic", "drop_slime" },
                    HighDemandItemIds = new List<string> { "ore_iron", "res_metals" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_21",
                    Name = "Escarpa Carmesim",
                    Biome = PlanetBiome.Arid,
                    ControllingFaction = FactionId.PyroForge,
                    SurfaceSeed = seed + 2111,
                    StarX = 16f, StarY = -4f, StarZ = -21f,
                    DangerLevel = 2,
                    RequiredMinLevel = 22,
                    RequiredWarpTier = 1,
                    RequiredShieldTier = 0,
                    PlanetaryTimezoneOffsetHours = -2f,
                    Rarity = PlanetRarity.Common,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Common, 2),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_iron", "res_metals" },
                    HighDemandItemIds = new List<string> { "crop_turnip", "pot_heal" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_22",
                    Name = "Aurelia Nova",
                    Biome = PlanetBiome.Crystalline,
                    ControllingFaction = FactionId.CrystalConclave,
                    SurfaceSeed = seed + 2207,
                    StarX = -25f, StarY = 6f, StarZ = -6f,
                    DangerLevel = 3,
                    RequiredMinLevel = 52,
                    RequiredWarpTier = 2,
                    RequiredShieldTier = 1,
                    PlanetaryTimezoneOffsetHours = 9f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.Metals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_crystal", "res_metals" },
                    HighDemandItemIds = new List<string> { "res_organic", "pot_panacea" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_23",
                    Name = "Bastião de Quartzo",
                    Biome = PlanetBiome.Crystalline,
                    ControllingFaction = FactionId.CrystalConclave,
                    SurfaceSeed = seed + 2309,
                    StarX = 29f, StarY = 3f, StarZ = -18f,
                    DangerLevel = 3,
                    RequiredMinLevel = 56,
                    RequiredWarpTier = 2,
                    RequiredShieldTier = 1,
                    PlanetaryTimezoneOffsetHours = 10f,
                    Rarity = PlanetRarity.Rare,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Minerals, PlanetResourceType.Metals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Rare, 3),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_crystal", "res_minerals" },
                    HighDemandItemIds = new List<string> { "item_warp_fuel", "res_organic" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_24",
                    Name = "Horizonte Cinza",
                    Biome = PlanetBiome.Arid,
                    ControllingFaction = FactionId.NomadFreefolk,
                    SurfaceSeed = seed + 2411,
                    StarX = -32f, StarY = -8f, StarZ = -12f,
                    DangerLevel = 4,
                    RequiredMinLevel = 78,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 2,
                    PlanetaryTimezoneOffsetHours = 12f,
                    Rarity = PlanetRarity.Legendary,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 4),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "ore_meteor", "drop_void", "res_metals" },
                    HighDemandItemIds = new List<string> { "pot_heal_high", "pot_supreme_anu" }
                },
                new PlanetNode
                {
                    PlanetId = "cosmos_planet_jupiter",
                    Name = "Júpiter Titã",
                    Biome = PlanetBiome.Oceanic,
                    ControllingFaction = FactionId.AquaGuild,
                    SurfaceSeed = seed + 2609,
                    StarX = 38f, StarY = -10f, StarZ = 28f,
                    DangerLevel = 4,
                    RequiredMinLevel = 90,
                    RequiredWarpTier = 3,
                    RequiredShieldTier = 2,
                    PlanetaryTimezoneOffsetHours = -12f,
                    Rarity = PlanetRarity.Legendary,
                    AvailableResources = new List<PlanetResourceType> { PlanetResourceType.Metals, PlanetResourceType.OrganicMatter, PlanetResourceType.Minerals },
                    DefenderMonsterCount = ResourceMineSystem.GetDefenderMonsterCount(PlanetRarity.Legendary, 4),
                    IsColonized = false,
                    OrbitalDefenseCleared = true,
                    SurplusItemIds = new List<string> { "drop_void", "ore_meteor", "item_warp_fuel" },
                    HighDemandItemIds = new List<string> { "pot_phoenix_serum", "pot_supreme_anu" }
                }
            };
        }

        private static PlanetNode ClonePlanetNode(PlanetNode src)
        {
            if (src == null) return null;
            return new PlanetNode
            {
                PlanetId = src.PlanetId,
                Name = src.Name,
                Biome = src.Biome,
                ControllingFaction = src.ControllingFaction,
                SurfaceSeed = src.SurfaceSeed,
                StarX = src.StarX,
                StarY = src.StarY,
                StarZ = src.StarZ,
                DangerLevel = src.DangerLevel,
                RequiredMinLevel = src.RequiredMinLevel,
                RequiredWarpTier = src.RequiredWarpTier,
                RequiredShieldTier = src.RequiredShieldTier,
                PlanetaryTimezoneOffsetHours = src.PlanetaryTimezoneOffsetHours,
                Rarity = src.Rarity,
                AvailableResources = src.AvailableResources != null ? new List<PlanetResourceType>(src.AvailableResources) : new List<PlanetResourceType>(),
                DefenderMonsterCount = src.DefenderMonsterCount,
                IsColonized = src.IsColonized,
                OrbitalDefenseCleared = src.OrbitalDefenseCleared,
                SurplusItemIds = src.SurplusItemIds != null ? new List<string>(src.SurplusItemIds) : new List<string>(),
                HighDemandItemIds = src.HighDemandItemIds != null ? new List<string>(src.HighDemandItemIds) : new List<string>()
            };
        }

        public PlanetNode GetExtraConquestOrWaypointPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return null;
            string clean = planetId.Trim();
            var list = ExtraConquestAndWaypointPlanets;
            for (int i = 0; i < list.Count; i++)
            {
                var p = list[i];
                if (p != null && string.Equals(p.PlanetId, clean, StringComparison.OrdinalIgnoreCase))
                    return p;
            }
            return null;
        }

        /// <summary>
        /// Resolve um planeta em <see cref="Planets"/>, nos 6 planetas secretos dedicados ou em
        /// <see cref="ExtraConquestAndWaypointPlanets"/> (preservando <c>Planets.Count == 11</c> em saves novos).
        /// </summary>
        public PlanetNode GetAnyPlanet(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return null;
            string clean = planetId.Trim();
            var found = GetPlanet(planetId);
            if (found != null) return found;
            if (Planets != null)
            {
                found = Planets.Find(p => p != null && string.Equals(p.PlanetId, clean, StringComparison.OrdinalIgnoreCase));
                if (found != null) return found;
            }
            if (TryCreateSecretCampaignPlanetNode(clean, GalaxySeed, out var secret))
                return secret;
            return GetExtraConquestOrWaypointPlanet(clean);
        }

        /// <summary>
        /// Resolve um planeta tanto na lista ativa (<see cref="Planets"/> — preservando Count==11 em saves novos)
        /// quanto entre os 6 planetas secretos dedicados e <see cref="ExtraConquestAndWaypointPlanets"/>.
        /// </summary>
        public PlanetNode GetPlanetOrSecret(string planetId) => GetAnyPlanet(planetId);

        /// <summary>Registra de forma idempotente qualquer planeta secreto na galaxia ativa quando visitado/conquistado.</summary>
        public PlanetNode EnsureSecretCampaignPlanetRegistered(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return null;
            var existing = GetPlanet(planetId);
            if (existing != null) return existing;
            if (!TryCreateSecretCampaignPlanetNode(planetId, GalaxySeed, out var node)) return null;
            if (Planets == null) Planets = new List<PlanetNode>();
            Planets.Add(node);
            return node;
        }

        /// <summary>
        /// Registra de forma idempotente um dos 10 mundos extras não-secretos do Cosmos na lista ativa
        /// <see cref="Planets"/> ao iniciar conquista RTS ou reentrar na colônia (limpo em <see cref="ResetShipAndOrbitForNewCampaign"/>).
        /// </summary>
        public PlanetNode EnsureExtraConquestPlanetRegistered(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return null;
            string clean = planetId.Trim();
            if (!IsExtraCosmosConquestPlanetId(clean)) return null;
            var existing = GetPlanet(clean);
            if (existing != null) return existing;
            var template = GetExtraConquestOrWaypointPlanet(clean);
            if (template == null) return null;
            if (Planets == null) Planets = new List<PlanetNode>();
            var clone = ClonePlanetNode(template);
            Planets.Add(clone);
            return clone;
        }

        /// <summary>
        /// Restaura nave, combustível, configuração de motor e defesas orbitais para nova campanha,
        /// preservando <see cref="GalaxySeed"/> e a lista canônica de 11 planetas (remove planetas secretos).
        /// </summary>
        public void ResetShipAndOrbitForNewCampaign()
        {
            Ship = new StarshipState();
            ColonyWarpFuelCostMultiplier = 1.0f;
            SetSecretPlanetAetherUnlocked(false);
            if (Planets == null) return;
            for (int i = Planets.Count - 1; i >= 0; i--)
            {
                var p = Planets[i];
                if (p == null)
                {
                    Planets.RemoveAt(i);
                    continue;
                }
                if (p.PlanetId != null && p.PlanetId.StartsWith("cosmos_planet_", StringComparison.OrdinalIgnoreCase))
                {
                    Planets.RemoveAt(i);
                    continue;
                }
                p.OrbitalDefenseCleared = !p.IsColonized;
            }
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

        /// <summary>
        /// Recuperação de emergência anti-softlock quando o tanque está em 0 e não há células, minerais ou SOB.
        /// </summary>
        public bool TryEmergencyWarpRecovery(InventorySystem inv, ResourceMineSystem resourceMine, out string reason)
        {
            bool ok = MotherShipEngineControlSystem.TryEmergencyWarpRecovery(Ship, inv, resourceMine, out var res);
            reason = res.MessagePt;
            return ok;
        }
    }
}
