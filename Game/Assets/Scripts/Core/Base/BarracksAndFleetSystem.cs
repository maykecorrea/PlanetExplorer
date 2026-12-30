using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Base
{
    public enum StarshipClass
    {
        Mothership = 0,       // Nave Mãe: coloniza/abre posto de extração em outros planetas
        TroopTransport = 1,   // Nave de Transporte de Guerreiros: faz deploy de soldados nos planetas
        ResourceFreighter = 2 // Nave de Recursos: coleta os recursos dos planetas e traz para a Base Principal
    }

    [Serializable]
    public class TroopProductionOrder
    {
        public string OrderId;
        public TroopOriginKind Kind;
        public string UnitName;
        public float TotalSeconds;
        public float RemainingSeconds;
        public SporeMutationTrait Mutation = SporeMutationTrait.None;
    }

    [Serializable]
    public class ShipProductionOrder
    {
        public string OrderId;
        public StarshipClass Class;
        public string ShipName;
        public float TotalSeconds;
        public float RemainingSeconds;
    }

    [Serializable]
    public class StarshipInstance
    {
        public string ShipId;
        public string Name;
        public StarshipClass Class;
        public string CurrentPlanetId = "planet_terra_verde";
        public string TargetPlanetId;
        public float TravelSecondsRemaining;
        public int CargoMetals;
        public int CargoOrganic;
        public int CargoMinerals;
    }

    [Serializable]
    public class PlanetGarrisonState
    {
        public string PlanetId;
        public bool OutpostEstablished; // Aberto por uma Nave Mãe
        public List<string> DeployedUnitIds = new List<string>();
        public int ProtectingShipsCount;
        public int UnhauledMetals;
        public int UnhauledOrganic;
        public int UnhauledMinerals;
    }

    /// <summary>
    /// Gerencia o Quartel & Fábrica de Tropas (barracks_factory) com fila em tempo real,
    /// o Consumo Diário de Comida (+tropas = +comida/dia), e a Doca Espacial (starship_dock)
    /// com os 3 tipos de Naves (Nave Mãe, Nave de Transporte de Guerreiros e Nave de Recursos),
    /// além da defesa de planetas sem escudo ("coloca tropas ou perde!").
    /// </summary>
    [Serializable]
    public class BarracksAndFleetSystem
    {
        public const string MainBasePlanetId = "planet_terra_verde";

        public int BarracksLevel = 1;
        public int EmbassyLevel = 1;

        public List<TroopProductionOrder> TroopQueue = new List<TroopProductionOrder>();
        public List<ShipProductionOrder> ShipQueue = new List<ShipProductionOrder>();
        public List<StarshipInstance> Fleet = new List<StarshipInstance>();
        public List<PlanetGarrisonState> Garrisons = new List<PlanetGarrisonState>();

        public BarracksAndFleetSystem()
        {
            // Base principal já começa estabelecida e com 1 Nave de Transporte + 1 Nave de Recursos
            Garrisons.Add(new PlanetGarrisonState
            {
                PlanetId = MainBasePlanetId,
                OutpostEstablished = true,
                ProtectingShipsCount = 1
            });

            Fleet.Add(new StarshipInstance
            {
                ShipId = "ship_transport_1",
                Name = "Transporte Valquíria I",
                Class = StarshipClass.TroopTransport,
                CurrentPlanetId = MainBasePlanetId
            });

            Fleet.Add(new StarshipInstance
            {
                ShipId = "ship_freighter_1",
                Name = "Cargueiro Atlas I",
                Class = StarshipClass.ResourceFreighter,
                CurrentPlanetId = MainBasePlanetId
            });
        }

        public static bool CanConstructBuildingsOnPlanet(string planetId)
            => CanConstructBuildingsOnPlanet(planetId, conquest: null);

        public static bool CanConstructBuildingsOnPlanet(string planetId, PlanetConquestManager conquest)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return false;
            if (string.Equals(planetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)) return true;
            return conquest != null && conquest.IsPlanetConquered(planetId);
        }

        public PlanetGarrisonState GetOrCreateGarrison(string planetId)
        {
            if (Garrisons == null) Garrisons = new List<PlanetGarrisonState>();
            var g = Garrisons.Find(x => x != null && string.Equals(x.PlanetId, planetId, StringComparison.OrdinalIgnoreCase));
            if (g == null)
            {
                g = new PlanetGarrisonState
                {
                    PlanetId = planetId,
                    OutpostEstablished = string.Equals(planetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)
                };
                Garrisons.Add(g);
            }
            return g;
        }

        // --- CUSTO E FILA DO QUARTEL & FÁBRICA DE TROPAS (barracks_factory) [ECONOMIA HARDCORE] ---
        public static (int metals, int organic, int minerals, float buildSeconds, string label) GetTroopCost(TroopOriginKind kind)
        {
            switch (kind)
            {
                case TroopOriginKind.BiologicalClone:
                    // Tropas Biológicas / Clones Táticos (Gastam Matéria Orgânica + Minerais + Metais)
                    return (4, 12, 6, 45f, "Soldado Clone Tático (Nascem iguais -> Espada/Arco/Magia)");
                case TroopOriginKind.MechUnit:
                    // Tropas Mecânicas / Mechas de Combate (Gastam Metais + Minerais)
                    return (18, 0, 10, 60f, "Mecha de Combate Pesado (Blindagem + Artilharia)");
                case TroopOriginKind.SporeMutant:
                default:
                    // Criaturas Bio-Mutantes estilo Spore (Gastam muita Matéria Orgânica + Minerais)
                    return (0, 20, 6, 50f, "Criatura Bio-Mutante (Mutações Spore)");
            }
        }

        public bool QueueTroopProduction(
            TroopOriginKind kind,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            Random rng,
            out string reason)
            => QueueTroopProduction(kind, currentPlanetId, resources, inv, rng, out reason, conquest: null);

        public bool QueueTroopProduction(
            TroopOriginKind kind,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            Random rng,
            out string reason,
            PlanetConquestManager conquest)
        {
            if (!CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "Conquiste este planeta (ou retorne à Base Principal) para produzir tropas e construir estruturas!";
                return false;
            }

            var (metals, organic, minerals, seconds, label) = GetTroopCost(kind);
            if (resources.Metals < metals || resources.OrganicMatter < organic || resources.Minerals < minerals)
            {
                reason = $"Recursos insuficientes para {label}: requer {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.";
                return false;
            }

            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            float speedFactor = Math.Max(0.4f, 1.0f - (BarracksLevel - 1) * 0.12f);
            var mut = kind == TroopOriginKind.SporeMutant
                ? (SporeMutationTrait)(rng != null ? rng.Next(1, 5) : 1)
                : SporeMutationTrait.None;

            int num = TroopQueue.Count + 1;
            var order = new TroopProductionOrder
            {
                OrderId = $"troop_ord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Kind = kind,
                UnitName = kind == TroopOriginKind.BiologicalClone ? $"Recruta #{num}" :
                           kind == TroopOriginKind.MechUnit ? $"Mecha Titan-{num}" : $"Bio-Mutante #{num} [{mut}]",
                TotalSeconds = seconds * speedFactor,
                RemainingSeconds = seconds * speedFactor,
                Mutation = mut
            };
            TroopQueue.Add(order);
            reason = $"Quartel: {order.UnitName} entrou na fila de produção ({order.RemainingSeconds:0}s em tempo real)!";
            return true;
        }

        /// <summary>
        /// Avança a fila de produção de tropas em tempo real e cria as unidades prontas.
        /// Todos os soldados nascem iguais (Level 1, Colonist/Recruta, podendo escolher Espada, Arco ou Magia).
        /// </summary>
        public List<CombatUnitState> TickTroopProduction(float deltaSeconds, IList<CombatUnitState> playerSquad, out List<string> logs)
        {
            logs = new List<string>();
            var spawned = new List<CombatUnitState>();
            if (TroopQueue.Count == 0 || deltaSeconds <= 0f) return spawned;

            var current = TroopQueue[0];
            current.RemainingSeconds -= deltaSeconds;
            if (current.RemainingSeconds <= 0f)
            {
                TroopQueue.RemoveAt(0);
                var unit = CreateEqualBaseTroop(current, playerSquad.Count + 1);
                playerSquad.Add(unit);
                var homeGarrison = GetOrCreateGarrison(MainBasePlanetId);
                if (!homeGarrison.DeployedUnitIds.Contains(unit.UnitId))
                    homeGarrison.DeployedUnitIds.Add(unit.UnitId);

                spawned.Add(unit);
                logs.Add($"QUARTEL: {unit.DisplayNameWithStars} ({unit.OriginKind}) concluído e pronto na Base Principal!");
            }

            return spawned;
        }

        public static CombatUnitState CreateEqualBaseTroop(TroopProductionOrder order, int squadIndex)
        {
            // Regra: "a classe n vai nascer fixa ao personagem, todos vao nascer iguais, porem ao decorrer das batalhas vc pode selecionar qual classe ele vai ter (espada, arco, magia)"
            var unit = new CombatUnitState
            {
                UnitId = $"troop_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Name = order.UnitName,
                IsPlayerTeam = true,
                OriginKind = order.Kind,
                ActiveJob = JobType.Colonist,
                SecondaryJob = JobType.Colonist,
                Level = 1,
                BaseMaxHp = 110,
                CurrentHp = 110,
                BaseMaxMp = 40,
                CurrentMp = 40,
                BaseAtk = 18,
                BaseMag = 18,
                BaseDef = 12,
                BaseSpeed = 11,
                JobPoints = 100,
                AssignedPlanetId = MainBasePlanetId,
                Position = new World.TileCoord(-1 + (squadIndex % 3), 1),
                UnlockedSkillIds = new List<string> { "skill_basic_strike", "skill_revive_spark" }
            };

            if (order.Kind == TroopOriginKind.MechUnit)
            {
                unit.BonusFlatDef += 5;
                unit.BonusFlatAtk += 3;
            }
            else if (order.Kind == TroopOriginKind.SporeMutant)
            {
                if (order.Mutation == SporeMutationTrait.ArmoredShell) unit.BonusFlatDef += 5;
                else if (order.Mutation == SporeMutationTrait.WingedJump) unit.BonusJump += 2;
                else if (order.Mutation == SporeMutationTrait.ThermalSkin) unit.BonusFlatMag += 4;
                else if (order.Mutation == SporeMutationTrait.ToxicGlands) unit.BonusFlatAtk += 4;
            }

            unit.CurrentHp = unit.MaxHp;
            unit.CurrentMp = unit.MaxMp;
            unit.GetOrCreateJobProgress(JobType.Colonist).AvailableJp = unit.JobPoints;
            return unit;
        }

        // --- CONSUMO DIÁRIO DE COMIDA DAS TROPAS (+Tropas = +Comida por Dia) ---
        public int ComputeDailyFoodConsumption(IList<CombatUnitState> squad)
        {
            int aliveCount = 0;
            foreach (var u in squad)
            {
                if (u != null && !u.IsPermanentlyDead) aliveCount++;
            }
            return Math.Max(1, aliveCount); // 1 unidade de alimento/matéria orgânica por tropa viva por dia
        }

        public string ConsumeDailyTroopFood(IList<CombatUnitState> squad, InventorySystem inv, ResourceMineSystem resources)
        {
            int needed = ComputeDailyFoodConsumption(squad);
            int remaining = needed;

            // Consome colheitas/rações/produtos ou Matéria Orgânica para alimentar as tropas
            string[] foodItems = { "crop_turnip", "crop_moonwheat", "crop_solarpepper", "crop_crystalberry", "prod_milk", "prod_egg", "item_animal_feed" };
            foreach (var itemId in foodItems)
            {
                if (remaining <= 0) break;
                int have = inv.GetCount(itemId);
                if (have > 0)
                {
                    int take = Math.Min(remaining, have);
                    inv.RemoveItem(itemId, take);
                    remaining -= take;
                }
            }

            if (remaining > 0 && resources.OrganicMatter > 0)
            {
                int takeOrg = Math.Min(remaining, resources.OrganicMatter);
                resources.ConsumeResource(PlanetResourceType.OrganicMatter, takeOrg, inv);
                remaining -= takeOrg;
            }

            if (remaining > 0)
            {
                // Falta de comida enfraquece temporariamente o HP atual das tropas
                foreach (var u in squad)
                {
                    if (u != null && u.IsAlive)
                        u.CurrentHp = Math.Max(1, (int)(u.CurrentHp * 0.8f));
                }
                return $"ALERTA DE SUPRIMENTOS: Faltou comida para {remaining} tropa(s) (Consumo diário: {needed})! Tropas perderam 20% de vigor.";
            }

            return $"Suprimentos das Tropas: {needed} unidades de alimento consumidas pelo exército.";
        }

        // --- DOCA ESPACIAL: 3 TIPOS DE NAVES (Nave Mãe, Transporte de Guerreiros, Nave de Recursos) [HARDCORE + TEMPO SUPERIOR ÀS TROPAS] ---
        public static (int metals, int organic, int minerals, int gold, float buildSeconds, string label) GetShipBuildCost(StarshipClass shipClass)
        {
            switch (shipClass)
            {
                case StarshipClass.Mothership:
                    return (35, 0, 25, 900, 180f, "Nave Mãe (Estabelece Posto de Extração em Planeta)");
                case StarshipClass.TroopTransport:
                    return (20, 0, 12, 450, 120f, "Nave de Transporte de Guerreiros (Deploy de Tropas)");
                case StarshipClass.ResourceFreighter:
                default:
                    return (15, 0, 10, 350, 90f, "Nave de Recursos (Coleta e Traz Recursos para a Base Principal)");
            }
        }

        public bool BuildStarship(
            StarshipClass shipClass,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason,
            int warpDockLevel = 1)
            => BuildStarship(shipClass, currentPlanetId, resources, inv, out reason, warpDockLevel, conquest: null);

        public bool BuildStarship(
            StarshipClass shipClass,
            string currentPlanetId,
            ResourceMineSystem resources,
            InventorySystem inv,
            out string reason,
            int warpDockLevel,
            PlanetConquestManager conquest)
        {
            if (!CanConstructBuildingsOnPlanet(currentPlanetId, conquest))
            {
                reason = "Naves só podem ser construídas na Doca Espacial da Base Principal ou de uma colônia conquistada!";
                return false;
            }

            var (metals, organic, minerals, gold, buildSeconds, label) = GetShipBuildCost(shipClass);
            if (inv.Gold < gold)
            {
                reason = $"SOB insuficientes ({gold:N0} SOB necessários para {label}).";
                return false;
            }
            if (resources.Metals < metals || (organic > 0 && resources.OrganicMatter < organic) || resources.Minerals < minerals)
            {
                reason = $"Faltam recursos na Doca Espacial: {metals} Metais, {minerals} Minerais.";
                return false;
            }

            inv.Gold -= gold;
            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            if (organic > 0)
                resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            float speedFactor = Math.Max(0.5f, 1.0f - (warpDockLevel - 1) * 0.10f);
            int idx = Fleet.Count + ShipQueue.Count + 1;
            var order = new ShipProductionOrder
            {
                OrderId = $"ship_ord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Class = shipClass,
                ShipName = shipClass == StarshipClass.Mothership ? $"Nave Mãe Colónia-{idx}" :
                           shipClass == StarshipClass.TroopTransport ? $"Transporte Tático-{idx}" : $"Cargueiro Estelar-{idx}",
                TotalSeconds = buildSeconds * speedFactor,
                RemainingSeconds = buildSeconds * speedFactor
            };
            ShipQueue.Add(order);
            reason = $"Doca Espacial: {order.ShipName} entrou em construção ({order.RemainingSeconds:0}s em tempo real)!";
            return true;
        }

        /// <summary>
        /// Avança a fila de construção de naves na Doca Espacial em tempo real.
        /// </summary>
        public List<StarshipInstance> TickShipProduction(float deltaSeconds, out List<string> logs)
        {
            logs = new List<string>();
            var built = new List<StarshipInstance>();
            if (ShipQueue.Count == 0 || deltaSeconds <= 0f) return built;

            var current = ShipQueue[0];
            current.RemainingSeconds -= deltaSeconds;
            if (current.RemainingSeconds <= 0f)
            {
                ShipQueue.RemoveAt(0);
                var ship = new StarshipInstance
                {
                    ShipId = $"ship_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    Name = current.ShipName,
                    Class = current.Class,
                    CurrentPlanetId = MainBasePlanetId
                };
                Fleet.Add(ship);
                GetOrCreateGarrison(MainBasePlanetId).ProtectingShipsCount++;
                built.Add(ship);
                logs.Add($"DOCA ESPACIAL: {ship.Name} finalizada e pronta para decolagem!");
            }

            return built;
        }

        /// <summary>
        /// Envia uma Nave Mãe para estabelecer posto de mineração em outro planeta (consome combustível).
        /// </summary>
        public bool DeployMothershipToPlanet(string targetPlanetId, StarGalaxySystem galaxy, int warpDockLevel, out string reason)
        {
            var garrison = GetOrCreateGarrison(targetPlanetId);
            if (garrison.OutpostEstablished)
            {
                reason = "Este planeta já possui um Posto de Extração estabelecido por uma Nave Mãe.";
                return false;
            }

            var mothership = Fleet.Find(s => s.Class == StarshipClass.Mothership);
            if (mothership == null)
            {
                reason = "Construa uma Nave Mãe na Doca Espacial da Base Principal primeiro!";
                return false;
            }

            var from = galaxy.GetPlanet(MainBasePlanetId);
            var to = galaxy.GetPlanet(targetPlanetId);
            int fuelCost = galaxy.ComputeFuelCost(from, to, warpDockLevel);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente para a Nave Mãe ({fuelCost} necessários).";
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            mothership.CurrentPlanetId = targetPlanetId;
            garrison.OutpostEstablished = true;
            garrison.ProtectingShipsCount++;
            reason = $"Nave Mãe estabeleceu Posto de Extração em {to?.Name ?? targetPlanetId} (-{fuelCost} combustível)!";
            return true;
        }

        /// <summary>
        /// Usa a Nave de Transporte de Guerreiros para fazer o deploy de soldados em um planeta para protegê-lo (consome combustível).
        /// </summary>
        public bool DeployWarriorToPlanet(
            CombatUnitState unit,
            string targetPlanetId,
            StarGalaxySystem galaxy,
            int warpDockLevel,
            out string reason)
        {
            if (unit == null || !unit.IsAlive)
            {
                reason = "Guerreiro indisponível.";
                return false;
            }

            var transport = Fleet.Find(s => s.Class == StarshipClass.TroopTransport);
            if (transport == null)
            {
                reason = "Requer uma Nave de Transporte de Guerreiros na frota!";
                return false;
            }

            if (unit.AssignedPlanetId == targetPlanetId)
            {
                reason = $"{unit.DisplayNameWithStars} já está destacado neste planeta.";
                return false;
            }

            var from = galaxy.GetPlanet(unit.AssignedPlanetId ?? MainBasePlanetId) ?? galaxy.GetCurrentPlanet();
            var to = galaxy.GetPlanet(targetPlanetId);
            int fuelCost = Math.Max(1, galaxy.ComputeFuelCost(from, to, warpDockLevel) / 2);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente para o Transporte de Guerreiros ({fuelCost} necessários).";
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            if (!string.IsNullOrEmpty(unit.AssignedPlanetId))
                GetOrCreateGarrison(unit.AssignedPlanetId).DeployedUnitIds.Remove(unit.UnitId);

            unit.AssignedPlanetId = targetPlanetId;
            var targetGarrison = GetOrCreateGarrison(targetPlanetId);
            if (!targetGarrison.DeployedUnitIds.Contains(unit.UnitId))
                targetGarrison.DeployedUnitIds.Add(unit.UnitId);

            transport.CurrentPlanetId = targetPlanetId;
            reason = $"{transport.Name} fez o deploy de {unit.DisplayNameWithStars} em {to?.Name ?? targetPlanetId} (-{fuelCost} combustível)!";
            return true;
        }

        /// <summary>
        /// Usa a Nave de Recursos para coletar os recursos acumulados nos outros planetas e trazê-los para a Base Principal.
        /// </summary>
        public bool DispatchResourceShipToCollect(
            string targetPlanetId,
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            int warpDockLevel,
            out string reason)
        {
            if (targetPlanetId == MainBasePlanetId)
            {
                reason = "Os recursos de Terra Nova já estão na Base Principal.";
                return false;
            }

            var freighter = Fleet.Find(s => s.Class == StarshipClass.ResourceFreighter);
            if (freighter == null)
            {
                reason = "Requer uma Nave de Recursos na frota!";
                return false;
            }

            var from = galaxy.GetPlanet(MainBasePlanetId);
            var to = galaxy.GetPlanet(targetPlanetId);
            int fuelCost = Math.Max(1, galaxy.ComputeFuelCost(from, to, warpDockLevel) / 2);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente para a Nave de Recursos ({fuelCost} necessários).";
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            var mine = resourceMine.GetOrCreateMine(targetPlanetId);
            var planet = galaxy.GetPlanet(targetPlanetId);

            int collectedTotal = 0;
            if (planet != null && planet.AvailableResources != null)
            {
                foreach (var rType in planet.AvailableResources)
                {
                    int yieldAmt = 3 * mine.MineLevel;
                    resourceMine.AddResource(rType, yieldAmt, inv);
                    collectedTotal += yieldAmt;
                }
            }

            freighter.CurrentPlanetId = MainBasePlanetId;
            reason = $"{freighter.Name} coletou +{collectedTotal} recursos ({ResourceMineSystem.FormatPlanetResources(planet?.AvailableResources)}) de {planet?.Name} e entregou na Base Principal (-{fuelCost} combustível)!";
            return true;
        }

        public static int GetFortificationDefenseContribution(string buildingId)
        {
            if (string.IsNullOrWhiteSpace(buildingId)) return 0;
            switch (buildingId.Trim().ToLowerInvariant())
            {
                case "anu_spire_tower": return 4;
                case "anu_defense_turret": return 2;
                case "anu_gatehouse": return 2;
                case "anu_wall_straight": return 1;
                default: return 0;
            }
        }

        public static float GetFortificationSiegeMitigationContribution(string buildingId)
        {
            if (string.IsNullOrWhiteSpace(buildingId)) return 0f;
            switch (buildingId.Trim().ToLowerInvariant())
            {
                case "anu_spire_tower": return 0.14f;
                case "anu_defense_turret": return 0.08f;
                case "anu_gatehouse": return 0.06f;
                case "anu_wall_straight": return 0.02f;
                default: return 0f;
            }
        }

        public static int ComputeFortificationDefensePower(BaseFootprintGrid footprint)
        {
            if (footprint == null || footprint.Buildings == null) return 0;
            int total = 0;
            for (int i = 0; i < footprint.Buildings.Count; i++)
                total += GetFortificationDefenseContribution(footprint.Buildings[i].BuildingId);
            return total;
        }

        public static int ComputeFortificationDefensePower(WorldGrid3D grid, BaseBuildZone zone = null)
        {
            if (grid == null) return 0;
            return ComputeFortificationDefensePower(BaseFootprintGrid.FromWorldGrid(grid, zone ?? BaseBuildZone.Expanded));
        }

        public static float ComputeFortificationSiegeMitigation(BaseFootprintGrid footprint)
        {
            if (footprint == null || footprint.Buildings == null) return 0f;
            float total = 0f;
            for (int i = 0; i < footprint.Buildings.Count; i++)
                total += GetFortificationSiegeMitigationContribution(footprint.Buildings[i].BuildingId);
            return Math.Max(0f, Math.Min(PlanetConquestManager.MaxDefenseSiegeMitigation, total));
        }

        public static float ComputeFortificationSiegeMitigation(WorldGrid3D grid, BaseBuildZone zone = null)
        {
            if (grid == null) return 0f;
            return ComputeFortificationSiegeMitigation(BaseFootprintGrid.FromWorldGrid(grid, zone ?? BaseBuildZone.Expanded));
        }

        private static WorldGrid3D ResolvePlanetGrid(IDictionary<string, WorldGrid3D> planetGrids, string planetId)
        {
            if (planetGrids == null || string.IsNullOrWhiteSpace(planetId)) return null;
            if (planetGrids.TryGetValue(planetId, out var direct)) return direct;
            foreach (var kv in planetGrids)
            {
                if (string.Equals(kv.Key, planetId, StringComparison.OrdinalIgnoreCase))
                    return kv.Value;
            }
            return null;
        }

        private int ComputeGarrisonDefensePower(PlanetGarrisonState garrison, IList<CombatUnitState> allTroops)
        {
            if (garrison == null) return 0;
            int defendersPower = Math.Max(0, garrison.ProtectingShipsCount);
            if (garrison.DeployedUnitIds == null || allTroops == null) return defendersPower;
            foreach (var uid in garrison.DeployedUnitIds)
            {
                foreach (var u in allTroops)
                {
                    if (u != null && u.UnitId == uid && u.IsAlive)
                        defendersPower += 2;
                }
            }
            return defendersPower;
        }

        public int ComputeColonyDefensePower(string planetId, IList<CombatUnitState> allTroops, BaseFootprintGrid footprint = null)
        {
            var garrison = GetOrCreateGarrison(planetId);
            return ComputeGarrisonDefensePower(garrison, allTroops) + ComputeFortificationDefensePower(footprint);
        }

        public int ComputeColonyDefensePower(string planetId, IList<CombatUnitState> allTroops, WorldGrid3D planetGrid)
        {
            var garrison = GetOrCreateGarrison(planetId);
            return ComputeGarrisonDefensePower(garrison, allTroops) + ComputeFortificationDefensePower(planetGrid, BaseBuildZone.Expanded);
        }

        /// <summary>
        /// Calcula a mitigação total da penalidade de cerco (0..MaxDefenseSiegeMitigation) combinando
        /// naves de escolta, guerreiros vivos destacados e fortificações construídas no Modo Base.
        /// </summary>
        public float ComputeColonySiegeMitigation(string planetId, IList<CombatUnitState> allTroops, BaseFootprintGrid footprint = null)
        {
            var garrison = GetOrCreateGarrison(planetId);
            float mitigation = Math.Max(0, garrison.ProtectingShipsCount) * 0.04f;
            if (garrison.DeployedUnitIds != null && allTroops != null)
            {
                foreach (var uid in garrison.DeployedUnitIds)
                {
                    foreach (var u in allTroops)
                    {
                        if (u != null && u.UnitId == uid && u.IsAlive)
                            mitigation += 0.06f;
                    }
                }
            }
            mitigation += ComputeFortificationSiegeMitigation(footprint);
            return Math.Max(0f, Math.Min(PlanetConquestManager.MaxDefenseSiegeMitigation, mitigation));
        }

        public float ComputeColonySiegeMitigation(string planetId, IList<CombatUnitState> allTroops, WorldGrid3D planetGrid)
        {
            var fp = planetGrid != null ? BaseFootprintGrid.FromWorldGrid(planetGrid, BaseBuildZone.Expanded) : null;
            return ComputeColonySiegeMitigation(planetId, allTroops, fp);
        }

        /// <summary>
        /// Regra #8: "Sem escudo. Coloca tropas ou perde!"
        /// Avalia ataques de monstros/invasores aos planetas mineradores: se não houver tropas/naves/fortificações
        /// suficientes defendendo o planeta de acordo com a sua raridade, perde parte dos recursos e trabalhadores daquele planeta!
        /// </summary>
        public List<string> EvaluatePlanetaryDefenseWithoutShields(
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            IList<CombatUnitState> allTroops)
            => EvaluatePlanetaryDefenseWithoutShields(galaxy, resourceMine, inv, allTroops, planetGrids: null);

        public List<string> EvaluatePlanetaryDefenseWithoutShields(
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            IList<CombatUnitState> allTroops,
            IDictionary<string, WorldGrid3D> planetGrids)
        {
            var reports = new List<string>();
            if (galaxy == null || galaxy.Planets == null || resourceMine == null) return reports;

            foreach (var planet in galaxy.Planets)
            {
                if (planet == null) continue;
                var workers = resourceMine.GetWorkersOnPlanet(planet.PlanetId);
                var garrison = GetOrCreateGarrison(planet.PlanetId);
                var grid = ResolvePlanetGrid(planetGrids, planet.PlanetId);
                int fortificationPower = ComputeFortificationDefensePower(grid, BaseBuildZone.Expanded);
                if (workers.Count == 0 && !garrison.OutpostEstablished && fortificationPower <= 0) continue;
                if (string.Equals(planet.PlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)) continue; // Base principal é defendida diretamente pelo jogador

                // Conta guerreiros vivos destacados + naves de escolta + fortificações colocadas na colônia
                int defendersPower = ComputeGarrisonDefensePower(garrison, allTroops) + fortificationPower;

                int requiredPower = planet.Rarity == PlanetRarity.Legendary ? 4 :
                                    planet.Rarity == PlanetRarity.Rare ? 2 : 1;

                if (defendersPower >= requiredPower)
                {
                    reports.Add(fortificationPower > 0
                        ? $"Defesa de {planet.Name}: Tropas, naves e fortificações (+{fortificationPower}) repeliram os monstros locais com sucesso!"
                        : $"Defesa de {planet.Name}: Tropas e naves repeliram os monstros locais com sucesso!");
                }
                else
                {
                    // Sem escudo: não colocou tropas/fortificações suficientes -> perde recursos e 1 minerador!
                    int lostRes = 2;
                    if (planet.AvailableResources != null && planet.AvailableResources.Count > 0)
                    {
                        foreach (var rt in planet.AvailableResources)
                        {
                            int have = resourceMine.GetResourceAmount(rt);
                            int take = Math.Min(lostRes, have);
                            if (take > 0) resourceMine.ConsumeResource(rt, take, inv);
                        }
                    }

                    if (workers.Count > 0)
                    {
                        var lostWorker = workers[workers.Count - 1];
                        resourceMine.Workers.Remove(lostWorker);
                        reports.Add($"ATAQUE EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram {lostWorker.Name} e saquearam recursos!");
                    }
                    else
                    {
                        reports.Add($"ATAQUE EM {planet.Name}: Posto sem guerreiros de guarda sofreu saque de monstros!");
                    }
                }
            }
            return reports;
        }
    }
}
