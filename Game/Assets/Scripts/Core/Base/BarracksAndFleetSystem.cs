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
        public string OriginPlanetId = BarracksAndFleetSystem.MainBasePlanetId;
    }

    [Serializable]
    public class ShipProductionOrder
    {
        public string OrderId;
        public StarshipClass Class;
        public string ShipName;
        public float TotalSeconds;
        public float RemainingSeconds;
        public string OriginPlanetId = BarracksAndFleetSystem.MainBasePlanetId;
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
        public const int DefaultMaxSquadCap = 24;
        public const float MinFreighterTravelSeconds = 15f;

        public int BarracksLevel = 1;
        public int EmbassyLevel = 1;
        public int NextTroopSequence = 1;
        public int NextShipSequence = 3;

        public List<TroopProductionOrder> TroopQueue = new List<TroopProductionOrder>();
        public List<ShipProductionOrder> ShipQueue = new List<ShipProductionOrder>();
        public List<StarshipInstance> Fleet = new List<StarshipInstance>();
        public List<PlanetGarrisonState> Garrisons = new List<PlanetGarrisonState>();

        public BarracksAndFleetSystem()
        {
            // Base principal já começa estabelecida e com 1 Nave de Transporte + 1 Nave de Recursos (2 naves protegendo)
            Garrisons.Add(new PlanetGarrisonState
            {
                PlanetId = MainBasePlanetId,
                OutpostEstablished = true,
                ProtectingShipsCount = 2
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

        /// <summary>Sincroniza níveis de estrutura do Quartel e Embaixada com o BaseUpgradeManager (mínimo 1).</summary>
        public void SyncStructureLevels(BaseUpgradeManager upgrades)
        {
            if (upgrades == null) return;
            BarracksLevel = Math.Max(1, upgrades.ArmoryLabLevel);
            EmbassyLevel = Math.Max(1, upgrades.PlanetaryShieldLevel);
        }

        /// <summary>Sincroniza níveis explícitos de Quartel e Embaixada garantindo valor mínimo 1.</summary>
        public void SyncStructureLevels(int barracksLevel, int embassyLevel)
        {
            BarracksLevel = Math.Max(1, barracksLevel);
            EmbassyLevel = Math.Max(1, embassyLevel);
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
                    OutpostEstablished = string.Equals(planetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase),
                    DeployedUnitIds = new List<string>()
                };
                Garrisons.Add(g);
            }
            if (g.DeployedUnitIds == null)
                g.DeployedUnitIds = new List<string>();
            return g;
        }

        private static string NormalizePlanetId(string planetId)
        {
            return string.IsNullOrWhiteSpace(planetId) ? MainBasePlanetId : planetId.Trim();
        }

        private void AdjustProtectingShips(string planetId, int delta)
        {
            if (string.IsNullOrWhiteSpace(planetId) || delta == 0) return;
            var g = GetOrCreateGarrison(planetId.Trim());
            g.ProtectingShipsCount = Math.Max(0, g.ProtectingShipsCount + delta);
        }

        /// <summary>Remove uma nave destruída/perdida da frota e decrementa a contagem de escolta do planeta onde estava estacionada.</summary>
        public bool RecordShipLoss(string shipId)
        {
            if (string.IsNullOrWhiteSpace(shipId) || Fleet == null) return false;
            int idx = Fleet.FindIndex(s => s != null && string.Equals(s.ShipId, shipId.Trim(), StringComparison.OrdinalIgnoreCase));
            if (idx < 0) return false;
            var lost = Fleet[idx];
            Fleet.RemoveAt(idx);
            if (lost.TravelSecondsRemaining <= 0f && string.IsNullOrWhiteSpace(lost.TargetPlanetId))
                AdjustProtectingShips(NormalizePlanetId(lost.CurrentPlanetId), -1);
            return true;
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
            if (resources == null || inv == null)
            {
                reason = "Recursos ou inventário indisponíveis.";
                return false;
            }
            if (TroopQueue == null) TroopQueue = new List<TroopProductionOrder>();

            var (metals, organic, minerals, seconds, label) = GetTroopCost(kind);
            if (resources.Metals < metals || resources.OrganicMatter < organic || resources.Minerals < minerals)
            {
                reason = $"Recursos insuficientes para {label}: requer {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.";
                return false;
            }

            resources.ConsumeResource(PlanetResourceType.Metals, metals, inv);
            resources.ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            resources.ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            int effectiveBarracksLevel = Math.Max(1, BarracksLevel);
            float speedFactor = Math.Max(0.4f, 1.0f - (effectiveBarracksLevel - 1) * 0.12f);
            var mut = kind == TroopOriginKind.SporeMutant
                ? (SporeMutationTrait)(rng != null ? rng.Next(1, 5) : 1)
                : SporeMutationTrait.None;

            int minNext = Math.Max(1, TroopQueue.Count + 1);
            if (NextTroopSequence < minNext) NextTroopSequence = minNext;
            int num = NextTroopSequence++;

            string originPlanet = NormalizePlanetId(currentPlanetId);
            var order = new TroopProductionOrder
            {
                OrderId = $"troop_ord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Kind = kind,
                UnitName = kind == TroopOriginKind.BiologicalClone ? $"Recruta #{num}" :
                           kind == TroopOriginKind.MechUnit ? $"Mecha Titan-{num}" : $"Bio-Mutante #{num} [{mut}]",
                TotalSeconds = seconds * speedFactor,
                RemainingSeconds = seconds * speedFactor,
                Mutation = mut,
                OriginPlanetId = originPlanet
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
            => TickTroopProduction(deltaSeconds, playerSquad, out logs, DefaultMaxSquadCap);

        public List<CombatUnitState> TickTroopProduction(float deltaSeconds, IList<CombatUnitState> playerSquad, out List<string> logs, int maxSquadCap)
        {
            logs = new List<string>();
            var spawned = new List<CombatUnitState>();
            if (TroopQueue == null || TroopQueue.Count == 0 || playerSquad == null) return spawned;
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return spawned;

            int effectiveCap = maxSquadCap > 0 ? maxSquadCap : DefaultMaxSquadCap;
            float remainingDelta = deltaSeconds;
            int safety = 0;

            while (TroopQueue.Count > 0 && remainingDelta > 0f && safety++ < 1000)
            {
                var current = TroopQueue[0];
                if (current == null)
                {
                    TroopQueue.RemoveAt(0);
                    continue;
                }

                if (current.RemainingSeconds > remainingDelta)
                {
                    current.RemainingSeconds -= remainingDelta;
                    break;
                }

                remainingDelta -= Math.Max(0f, current.RemainingSeconds);
                current.RemainingSeconds = 0f;

                if (playerSquad.Count >= effectiveCap)
                {
                    logs.Add($"QUARTEL: {current.UnitName} concluído, aguardando vaga no esquadrão ({playerSquad.Count}/{effectiveCap}).");
                    break;
                }

                TroopQueue.RemoveAt(0);
                string originPlanet = NormalizePlanetId(current.OriginPlanetId);
                var unit = CreateEqualBaseTroop(current, playerSquad.Count + 1, playerSquad.Count, effectiveCap);
                if (unit == null)
                {
                    TroopQueue.Insert(0, current);
                    logs.Add($"QUARTEL: {current.UnitName} aguardando vaga no esquadrão ({playerSquad.Count}/{effectiveCap}).");
                    break;
                }

                unit.AssignedPlanetId = originPlanet;
                playerSquad.Add(unit);
                var originGarrison = GetOrCreateGarrison(originPlanet);
                if (!originGarrison.DeployedUnitIds.Contains(unit.UnitId))
                    originGarrison.DeployedUnitIds.Add(unit.UnitId);

                spawned.Add(unit);
                string destLabel = string.Equals(originPlanet, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)
                    ? "Base Principal"
                    : originPlanet;
                logs.Add($"QUARTEL: {unit.DisplayNameWithStars} ({unit.OriginKind}) concluído e pronto em {destLabel}!");
            }

            return spawned;
        }

        public static CombatUnitState CreateEqualBaseTroop(TroopProductionOrder order, int squadIndex)
            => CreateEqualBaseTroop(order, squadIndex, Math.Max(0, squadIndex - 1), DefaultMaxSquadCap);

        public static CombatUnitState CreateEqualBaseTroop(TroopProductionOrder order, int squadIndex, int currentSquadCount, int maxSquadCap)
        {
            if (order == null) return null;
            int effectiveCap = maxSquadCap > 0 ? maxSquadCap : DefaultMaxSquadCap;
            if (currentSquadCount >= effectiveCap) return null;

            string originPlanet = NormalizePlanetId(order.OriginPlanetId);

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
                AssignedPlanetId = originPlanet,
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
            if (squad == null || squad.Count == 0) return 0;
            int aliveCount = 0;
            foreach (var u in squad)
            {
                if (u != null && !u.IsPermanentlyDead) aliveCount++;
            }
            return aliveCount; // 1 unidade de alimento/matéria orgânica por tropa viva por dia (0 se não houver tropas vivas)
        }

        public string ConsumeDailyTroopFood(IList<CombatUnitState> squad, InventorySystem inv, ResourceMineSystem resources)
        {
            if (squad == null || squad.Count == 0)
                return "Suprimentos das Tropas: nenhuma tropa ativa para alimentar (0 consumidos).";

            int needed = ComputeDailyFoodConsumption(squad);
            if (needed <= 0)
                return "Suprimentos das Tropas: nenhuma tropa viva para alimentar (0 consumidos).";

            int remaining = needed;

            // Consome colheitas/rações/produtos ou Matéria Orgânica para alimentar as tropas
            string[] foodItems = { "crop_turnip", "crop_moonwheat", "crop_solarpepper", "crop_crystalberry", "prod_milk", "prod_egg", "item_animal_feed" };
            if (inv != null)
            {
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
            }

            if (remaining > 0 && resources != null && resources.OrganicMatter > 0)
            {
                int takeOrg = Math.Min(remaining, resources.OrganicMatter);
                resources.ConsumeResource(PlanetResourceType.OrganicMatter, takeOrg, inv);
                remaining -= takeOrg;
            }

            if (remaining > 0)
            {
                // Falta de comida enfraquece temporariamente apenas as tropas afetadas/sem ração
                int fedRemaining = needed - remaining;
                int penalized = 0;
                foreach (var u in squad)
                {
                    if (u == null || u.IsPermanentlyDead) continue;
                    if (fedRemaining > 0)
                    {
                        fedRemaining--;
                        continue;
                    }
                    if (u.IsAlive)
                    {
                        u.CurrentHp = Math.Max(1, (int)(u.CurrentHp * 0.8f));
                        penalized++;
                    }
                }
                return $"ALERTA DE SUPRIMENTOS: Faltou comida para {remaining} tropa(s) (Consumo diário: {needed})! {penalized} tropa(s) sem ração perderam 20% de vigor.";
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
            if (resources == null || inv == null)
            {
                reason = "Recursos ou inventário indisponíveis.";
                return false;
            }
            if (ShipQueue == null) ShipQueue = new List<ShipProductionOrder>();
            if (Fleet == null) Fleet = new List<StarshipInstance>();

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

            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            float speedFactor = Math.Max(0.5f, 1.0f - (effectiveWarpDockLevel - 1) * 0.10f);
            int minNextShip = Math.Max(1, Fleet.Count + ShipQueue.Count + 1);
            if (NextShipSequence < minNextShip) NextShipSequence = minNextShip;
            int idx = NextShipSequence++;

            string originPlanet = NormalizePlanetId(currentPlanetId);
            var order = new ShipProductionOrder
            {
                OrderId = $"ship_ord_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Class = shipClass,
                ShipName = shipClass == StarshipClass.Mothership ? $"Nave Mãe Colônia-{idx}" :
                           shipClass == StarshipClass.TroopTransport ? $"Transporte Tático-{idx}" : $"Cargueiro Estelar-{idx}",
                TotalSeconds = buildSeconds * speedFactor,
                RemainingSeconds = buildSeconds * speedFactor,
                OriginPlanetId = originPlanet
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
            if (ShipQueue == null || ShipQueue.Count == 0) return built;
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return built;
            if (Fleet == null) Fleet = new List<StarshipInstance>();

            float remainingDelta = deltaSeconds;
            int safety = 0;

            while (ShipQueue.Count > 0 && remainingDelta > 0f && safety++ < 1000)
            {
                var current = ShipQueue[0];
                if (current == null)
                {
                    ShipQueue.RemoveAt(0);
                    continue;
                }

                if (current.RemainingSeconds > remainingDelta)
                {
                    current.RemainingSeconds -= remainingDelta;
                    break;
                }

                remainingDelta -= Math.Max(0f, current.RemainingSeconds);
                current.RemainingSeconds = 0f;
                ShipQueue.RemoveAt(0);

                string originPlanet = NormalizePlanetId(current.OriginPlanetId);
                var ship = new StarshipInstance
                {
                    ShipId = $"ship_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    Name = current.ShipName,
                    Class = current.Class,
                    CurrentPlanetId = originPlanet
                };
                Fleet.Add(ship);
                AdjustProtectingShips(originPlanet, +1);
                built.Add(ship);
                string destLabel = string.Equals(originPlanet, MainBasePlanetId, StringComparison.OrdinalIgnoreCase)
                    ? "Base Principal"
                    : originPlanet;
                logs.Add($"DOCA ESPACIAL: {ship.Name} finalizada e pronta para decolagem em {destLabel}!");
            }

            return built;
        }

        /// <summary>
        /// Envia uma Nave Mãe para estabelecer posto de mineração em outro planeta (consome combustível).
        /// </summary>
        public bool DeployMothershipToPlanet(string targetPlanetId, StarGalaxySystem galaxy, int warpDockLevel, out string reason)
        {
            if (string.IsNullOrWhiteSpace(targetPlanetId))
            {
                reason = "Planeta de destino inválido.";
                return false;
            }
            if (galaxy == null || galaxy.Ship == null)
            {
                reason = "Dados galácticos indisponíveis.";
                return false;
            }

            string cleanTargetId = targetPlanetId.Trim();
            var to = galaxy.GetPlanetOrSecret(cleanTargetId);
            if (to == null)
            {
                reason = "Planeta de destino inválido.";
                return false;
            }

            var garrison = GetOrCreateGarrison(cleanTargetId);
            if (garrison.OutpostEstablished)
            {
                reason = "Este planeta já possui um Posto de Extração estabelecido por uma Nave Mãe.";
                return false;
            }

            if (Fleet == null || !Fleet.Exists(s => s != null && s.Class == StarshipClass.Mothership))
            {
                reason = "Construa uma Nave Mãe na Doca Espacial da Base Principal primeiro!";
                return false;
            }

            var mothership = Fleet.Find(s => s != null && s.Class == StarshipClass.Mothership && s.TravelSecondsRemaining <= 0f
                && string.Equals(s.CurrentPlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.Mothership && s.TravelSecondsRemaining <= 0f);
            if (mothership == null)
            {
                reason = "Nenhuma Nave Mãe disponível no momento (todas estão em viagem).";
                return false;
            }

            string launchOrigin = NormalizePlanetId(mothership.CurrentPlanetId);
            var from = galaxy.GetPlanetOrSecret(launchOrigin) ?? galaxy.GetPlanetOrSecret(MainBasePlanetId) ?? galaxy.GetCurrentPlanet();
            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            int fuelCost = galaxy.ComputeFuelCost(from, to, effectiveWarpDockLevel);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente para a Nave Mãe ({fuelCost} necessários).";
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            if (!string.Equals(launchOrigin, cleanTargetId, StringComparison.OrdinalIgnoreCase))
            {
                AdjustProtectingShips(launchOrigin, -1);
                AdjustProtectingShips(cleanTargetId, +1);
            }
            mothership.CurrentPlanetId = cleanTargetId;
            garrison.OutpostEstablished = true;
            reason = $"Nave Mãe estabeleceu Posto de Extração em {to.Name} (-{fuelCost} combustível)!";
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
            if (unit == null || !unit.IsAlive || unit.IsPermanentlyDead)
            {
                reason = "Guerreiro indisponível.";
                return false;
            }
            if (unit.IsCurrentlyStudying)
            {
                reason = $"{unit.DisplayNameWithStars} está estudando na Academia ({unit.StudyHoursRemaining:0.#}h restantes) e não pode ser destacado agora.";
                return false;
            }
            if (unit.IsDowned)
            {
                reason = $"{unit.DisplayNameWithStars} está incapacitado e não pode ser destacado agora.";
                return false;
            }
            if (string.IsNullOrWhiteSpace(targetPlanetId))
            {
                reason = "Planeta de destino inválido.";
                return false;
            }
            if (galaxy == null || galaxy.Ship == null)
            {
                reason = "Dados galácticos indisponíveis.";
                return false;
            }

            string cleanTargetId = targetPlanetId.Trim();
            var to = galaxy.GetPlanetOrSecret(cleanTargetId);
            if (to == null)
            {
                reason = "Planeta de destino inválido.";
                return false;
            }

            if (Fleet == null || !Fleet.Exists(s => s != null && s.Class == StarshipClass.TroopTransport))
            {
                reason = "Requer uma Nave de Transporte de Guerreiros na frota!";
                return false;
            }

            if (string.Equals(unit.AssignedPlanetId, cleanTargetId, StringComparison.OrdinalIgnoreCase))
            {
                reason = $"{unit.DisplayNameWithStars} já está destacado neste planeta.";
                return false;
            }

            string unitOrigin = NormalizePlanetId(unit.AssignedPlanetId);
            var transport = Fleet.Find(s => s != null && s.Class == StarshipClass.TroopTransport && s.TravelSecondsRemaining <= 0f
                && string.Equals(s.CurrentPlanetId, unitOrigin, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.TroopTransport && s.TravelSecondsRemaining <= 0f
                && string.Equals(s.CurrentPlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.TroopTransport && s.TravelSecondsRemaining <= 0f);
            if (transport == null)
            {
                reason = "Todas as Naves de Transporte de Guerreiros estão em viagem no momento.";
                return false;
            }

            var from = galaxy.GetPlanetOrSecret(unitOrigin) ?? galaxy.GetCurrentPlanet();
            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            int fuelCost = Math.Max(1, galaxy.ComputeFuelCost(from, to, effectiveWarpDockLevel) / 2);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente para o Transporte de Guerreiros ({fuelCost} necessários).";
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;
            if (!string.IsNullOrEmpty(unit.AssignedPlanetId))
                GetOrCreateGarrison(unitOrigin).DeployedUnitIds.Remove(unit.UnitId);

            unit.AssignedPlanetId = cleanTargetId;
            var targetGarrison = GetOrCreateGarrison(cleanTargetId);
            if (!targetGarrison.DeployedUnitIds.Contains(unit.UnitId))
                targetGarrison.DeployedUnitIds.Add(unit.UnitId);

            string transportOrigin = NormalizePlanetId(transport.CurrentPlanetId);
            if (!string.Equals(transportOrigin, cleanTargetId, StringComparison.OrdinalIgnoreCase))
            {
                AdjustProtectingShips(transportOrigin, -1);
                AdjustProtectingShips(cleanTargetId, +1);
            }
            transport.CurrentPlanetId = cleanTargetId;
            reason = $"{transport.Name} fez o deploy de {unit.DisplayNameWithStars} em {to.Name} (-{fuelCost} combustível)!";
            return true;
        }

        /// <summary>
        /// Despacha uma Nave de Recursos em viagem real até um posto/mina em outro planeta para coletar carga acumulada
        /// (Unhauled* ou estoque da mina) e entregá-la na Base Principal via <see cref="TickResourceShipDispatches"/>.
        /// </summary>
        public bool DispatchResourceShipToCollect(
            string targetPlanetId,
            StarGalaxySystem galaxy,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            int warpDockLevel,
            out string reason)
        {
            if (string.IsNullOrWhiteSpace(targetPlanetId))
            {
                reason = "Planeta de destino inválido.";
                return false;
            }

            string cleanTargetId = targetPlanetId.Trim();
            if (string.Equals(cleanTargetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
            {
                reason = "Os recursos de Terra Nova já estão na Base Principal.";
                return false;
            }
            if (galaxy == null || galaxy.Ship == null)
            {
                reason = "Dados galácticos indisponíveis.";
                return false;
            }
            if (resourceMine == null)
            {
                reason = "Sistema de mineração indisponível.";
                return false;
            }

            var planet = galaxy.GetPlanetOrSecret(cleanTargetId);
            if (planet == null)
            {
                reason = "Planeta inválido para coleta.";
                return false;
            }

            var garrison = GetOrCreateGarrison(cleanTargetId);
            var existingMine = resourceMine.PlanetMines != null
                ? resourceMine.PlanetMines.Find(m => m != null && string.Equals(m.PlanetId, cleanTargetId, StringComparison.OrdinalIgnoreCase))
                : null;
            var workers = resourceMine.Workers != null ? resourceMine.GetWorkersOnPlanet(cleanTargetId) : null;
            bool hasValidMine = existingMine != null && (
                existingMine.StoredMetals > 0 ||
                existingMine.StoredOrganicMatter > 0 ||
                existingMine.StoredMinerals > 0 ||
                (workers != null && workers.Count > 0));
            if (!garrison.OutpostEstablished && !hasValidMine)
            {
                reason = $"Estabeleça um Posto de Extração (Nave Mãe) ou uma Mina ativa em {planet.Name} antes de enviar a Nave de Recursos!";
                return false;
            }

            if (Fleet == null || !Fleet.Exists(s => s != null && s.Class == StarshipClass.ResourceFreighter))
            {
                reason = "Requer uma Nave de Recursos na frota!";
                return false;
            }

            var freighter = Fleet.Find(s => s != null && s.Class == StarshipClass.ResourceFreighter
                && s.TravelSecondsRemaining <= 0f
                && s.CargoMetals <= 0 && s.CargoOrganic <= 0 && s.CargoMinerals <= 0
                && string.Equals(s.CurrentPlanetId, MainBasePlanetId, StringComparison.OrdinalIgnoreCase))
                ?? Fleet.Find(s => s != null && s.Class == StarshipClass.ResourceFreighter
                && s.TravelSecondsRemaining <= 0f
                && s.CargoMetals <= 0 && s.CargoOrganic <= 0 && s.CargoMinerals <= 0);
            if (freighter == null)
            {
                reason = "Todas as Naves de Recursos já estão em viagem de coleta! Aguarde o retorno.";
                return false;
            }

            string launchOrigin = NormalizePlanetId(freighter.CurrentPlanetId);
            var from = galaxy.GetPlanetOrSecret(MainBasePlanetId) ?? galaxy.GetCurrentPlanet();
            int effectiveWarpDockLevel = Math.Max(1, warpDockLevel);
            int fuelCost = Math.Max(1, galaxy.ComputeFuelCost(from, planet, effectiveWarpDockLevel) / 2);
            if (galaxy.Ship.Fuel < fuelCost)
            {
                reason = $"Combustível insuficiente para a Nave de Recursos ({fuelCost} necessários).";
                return false;
            }

            galaxy.Ship.Fuel -= fuelCost;

            int cargoMetals = 0;
            int cargoOrganic = 0;
            int cargoMinerals = 0;

            // Prioriza carga real ainda não transportada (Unhauled*); se vazia, coleta estoque acumulado da mina (sem geração infinita).
            // Nota: ResourceMineSystem.TickMining atualmente também credita recursos globais; uma wave seguinte deve redirecionar minas externas para Unhauled*.
            if (garrison.UnhauledMetals > 0 || garrison.UnhauledOrganic > 0 || garrison.UnhauledMinerals > 0)
            {
                cargoMetals = Math.Max(0, garrison.UnhauledMetals);
                cargoOrganic = Math.Max(0, garrison.UnhauledOrganic);
                cargoMinerals = Math.Max(0, garrison.UnhauledMinerals);
                garrison.UnhauledMetals = 0;
                garrison.UnhauledOrganic = 0;
                garrison.UnhauledMinerals = 0;
            }
            else if (existingMine != null && (existingMine.StoredMetals > 0 || existingMine.StoredOrganicMatter > 0 || existingMine.StoredMinerals > 0))
            {
                cargoMetals = Math.Max(0, existingMine.StoredMetals);
                cargoOrganic = Math.Max(0, existingMine.StoredOrganicMatter);
                cargoMinerals = Math.Max(0, existingMine.StoredMinerals);
                existingMine.StoredMetals = 0;
                existingMine.StoredOrganicMatter = 0;
                existingMine.StoredMinerals = 0;
            }

            float dist = from != null ? galaxy.DistanceBetween(from, planet) : 15f;
            float warpSpeedBonus = Math.Max(0.55f, 1.0f - (effectiveWarpDockLevel - 1) * 0.10f);
            float travelSeconds = Math.Max(MinFreighterTravelSeconds, (float)Math.Ceiling((MinFreighterTravelSeconds + dist * 1.5f) * warpSpeedBonus));

            AdjustProtectingShips(launchOrigin, -1);
            freighter.TargetPlanetId = cleanTargetId;
            freighter.TravelSecondsRemaining = travelSeconds;
            freighter.CargoMetals = cargoMetals;
            freighter.CargoOrganic = cargoOrganic;
            freighter.CargoMinerals = cargoMinerals;

            int cargoTotal = cargoMetals + cargoOrganic + cargoMinerals;
            reason = cargoTotal > 0
                ? $"{freighter.Name} partiu para {planet.Name} com +{cargoTotal} carga ({cargoMetals} Metais, {cargoOrganic} Mat. Orgânica, {cargoMinerals} Minerais) prevista para entrega em {travelSeconds:0}s (-{fuelCost} combustível)."
                : $"{freighter.Name} partiu em viagem de coleta para {planet.Name} (retorno em {travelSeconds:0}s, sem carga acumulada no posto ainda, -{fuelCost} combustível).";
            return true;
        }

        /// <summary>
        /// Avança viagens em andamento das Naves de Recursos e entrega a carga real na Base Principal ao chegar.
        /// </summary>
        public int TickResourceShipDispatches(
            float deltaSeconds,
            ResourceMineSystem resourceMine,
            InventorySystem inv,
            out List<string> logs)
        {
            logs = new List<string>();
            int totalDelivered = 0;
            if (Fleet == null || Fleet.Count == 0) return 0;
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return 0;

            for (int i = 0; i < Fleet.Count; i++)
            {
                var ship = Fleet[i];
                if (ship == null || ship.Class != StarshipClass.ResourceFreighter)
                    continue;

                int metals = Math.Max(0, ship.CargoMetals);
                int organic = Math.Max(0, ship.CargoOrganic);
                int minerals = Math.Max(0, ship.CargoMinerals);
                int cargoTotal = metals + organic + minerals;
                bool hasPendingDispatch = ship.TravelSecondsRemaining > 0f || cargoTotal > 0 || !string.IsNullOrWhiteSpace(ship.TargetPlanetId);
                if (!hasPendingDispatch)
                    continue;

                if (ship.TravelSecondsRemaining > 0f)
                {
                    ship.TravelSecondsRemaining -= deltaSeconds;
                    if (ship.TravelSecondsRemaining > 0f)
                        continue;
                }

                if (cargoTotal > 0 && resourceMine == null)
                {
                    ship.TravelSecondsRemaining = 0f;
                    continue;
                }

                string originTarget = string.IsNullOrWhiteSpace(ship.TargetPlanetId) ? MainBasePlanetId : ship.TargetPlanetId;
                ship.TravelSecondsRemaining = 0f;
                ship.TargetPlanetId = null;
                ship.CurrentPlanetId = MainBasePlanetId;
                ship.CargoMetals = 0;
                ship.CargoOrganic = 0;
                ship.CargoMinerals = 0;
                AdjustProtectingShips(MainBasePlanetId, +1);

                if (cargoTotal > 0)
                {
                    if (metals > 0) resourceMine.AddResource(PlanetResourceType.Metals, metals, inv);
                    if (organic > 0) resourceMine.AddResource(PlanetResourceType.OrganicMatter, organic, inv);
                    if (minerals > 0) resourceMine.AddResource(PlanetResourceType.Minerals, minerals, inv);
                    totalDelivered += cargoTotal;
                    logs.Add($"DOCA ESPACIAL: {ship.Name} retornou de {originTarget} e entregou +{metals} Metais, +{organic} Mat. Orgânica, +{minerals} Minerais na Base Principal!");
                }
                else
                {
                    logs.Add($"DOCA ESPACIAL: {ship.Name} retornou de {originTarget} à Base Principal sem carga acumulada para coletar.");
                }
            }

            return totalDelivered;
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
            if (galaxy == null || galaxy.Planets == null || resourceMine == null || inv == null) return reports;

            foreach (var planet in galaxy.Planets)
            {
                if (planet == null) continue;
                var workers = resourceMine.Workers != null ? resourceMine.GetWorkersOnPlanet(planet.PlanetId) : null;
                int workerCount = workers != null ? workers.Count : 0;
                var garrison = GetOrCreateGarrison(planet.PlanetId);
                var grid = ResolvePlanetGrid(planetGrids, planet.PlanetId);
                int fortificationPower = ComputeFortificationDefensePower(grid, BaseBuildZone.Expanded);
                if (workerCount == 0 && !garrison.OutpostEstablished && fortificationPower <= 0) continue;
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

                    if (workerCount > 0 && resourceMine.Workers != null)
                    {
                        var lostWorker = workers[workerCount - 1];
                        if (resourceMine.Workers.Remove(lostWorker))
                        {
                            if (workerCount == 1)
                            {
                                reports.Add($"ALERTA CRÍTICO EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram o ÚLTIMO minerador ({lostWorker.Name}) — extração paralisada e recursos saqueados! Envie tropas e um novo minerador.");
                            }
                            else
                            {
                                reports.Add($"ATAQUE EM {planet.Name}: Sem tropas suficientes para defender! Monstros destruíram {lostWorker.Name} (restam {workerCount - 1}) e saquearam recursos!");
                            }
                        }
                        else
                        {
                            reports.Add($"ALERTA EM {planet.Name}: Sem tropas suficientes para defender! Recursos foram saqueados por monstros.");
                        }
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
