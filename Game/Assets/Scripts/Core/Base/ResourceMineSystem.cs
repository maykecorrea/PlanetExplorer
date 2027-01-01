using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Base
{
    public enum PlanetResourceType
    {
        Metals = 0,        // Metais
        OrganicMatter = 1, // Matéria Orgânica
        Minerals = 2       // Minerais
    }

    public enum PlanetRarity
    {
        Common = 0,    // Comum: produz 1 tipo de recurso, menos monstros
        Rare = 1,      // Raro: produz 2 tipos de recursos, quantidade média de monstros
        Legendary = 2  // Lendário: produz os 3 tipos de recursos, muitos monstros defendendo
    }

    public enum MinerKind
    {
        Robot = 0, // Robô Minerador
        Being = 1  // Ser / Criatura Mineradora
    }

    [Serializable]
    public class MinerWorker
    {
        public string WorkerId;
        public string Name;
        public MinerKind Kind;
        public int Level = 1;
        public float Efficiency = 1.0f; // Bônus de produção diária e em ciclo
        public string AssignedPlanetId;
    }

    [Serializable]
    public class PlanetaryMineState
    {
        public string PlanetId;
        public int MineLevel = 1;
        public TileCoord MinePosition = new TileCoord(-4, 3);
        public int StoredMetals;
        public int StoredOrganicMatter;
        public int StoredMinerals;
        public float MiningProgress; // 0..1 para ciclos contínuos em tempo real
    }

    /// <summary>
    /// Sistema de Recursos Planetários (Metais, Matéria Orgânica, Minerais) e da Mina Planetária,
    /// onde Robôs e Seres extraem os recursos disponíveis conforme a raridade do planeta (1 a 3 tipos).
    /// </summary>
    [Serializable]
    public class ResourceMineSystem
    {
        public int Metals;
        public int OrganicMatter;
        public int Minerals;

        public List<MinerWorker> Workers = new List<MinerWorker>();
        public List<PlanetaryMineState> PlanetMines = new List<PlanetaryMineState>();

        public ResourceMineSystem()
        {
            Metals = 10;
            OrganicMatter = 10;
            Minerals = 10;
        }

        public static string GetResourceDisplayName(PlanetResourceType type)
        {
            switch (type)
            {
                case PlanetResourceType.Metals: return "Metais";
                case PlanetResourceType.OrganicMatter: return "Matéria Orgânica";
                case PlanetResourceType.Minerals: return "Minerais";
                default: return type.ToString();
            }
        }

        public static string GetResourceItemId(PlanetResourceType type)
        {
            switch (type)
            {
                case PlanetResourceType.Metals: return "res_metals";
                case PlanetResourceType.OrganicMatter: return "res_organic";
                case PlanetResourceType.Minerals: return "res_minerals";
                default: return "res_metals";
            }
        }

        public static string GetRarityDisplayName(PlanetRarity rarity)
        {
            switch (rarity)
            {
                case PlanetRarity.Common: return "Comum (1 Recurso)";
                case PlanetRarity.Rare: return "Raro (2 Recursos)";
                case PlanetRarity.Legendary: return "Lendário (3 Recursos)";
                default: return rarity.ToString();
            }
        }

        /// <summary>
        /// Quantidade de recursos produzidos por um planeta baseada na sua raridade (1 a 3).
        /// </summary>
        public static int GetResourceCountForRarity(PlanetRarity rarity)
        {
            switch (rarity)
            {
                case PlanetRarity.Common: return 1;
                case PlanetRarity.Rare: return 2;
                case PlanetRarity.Legendary: return 3;
                default: return 1;
            }
        }

        /// <summary>
        /// Quanto mais raro o planeta, mais monstros defendendo o planeta!
        /// Comum = 2 monstros, Raro = 4 monstros, Lendário = 6 monstros (+1 em invasão pirata).
        /// </summary>
        public static int GetDefenderMonsterCount(PlanetRarity rarity, int dangerLevel, bool isRaid = false)
        {
            int baseDefenders;
            switch (rarity)
            {
                case PlanetRarity.Common:
                    baseDefenders = 2;
                    break;
                case PlanetRarity.Rare:
                    baseDefenders = 4;
                    break;
                case PlanetRarity.Legendary:
                    baseDefenders = 6;
                    break;
                default:
                    baseDefenders = 2;
                    break;
            }
            if (isRaid) baseDefenders += 1;
            return baseDefenders;
        }

        public int GetResourceAmount(PlanetResourceType type)
        {
            switch (type)
            {
                case PlanetResourceType.Metals: return Metals;
                case PlanetResourceType.OrganicMatter: return OrganicMatter;
                case PlanetResourceType.Minerals: return Minerals;
                default: return 0;
            }
        }

        public void AddResource(PlanetResourceType type, int amount, InventorySystem inv = null)
        {
            if (amount <= 0) return;
            switch (type)
            {
                case PlanetResourceType.Metals: Metals += amount; break;
                case PlanetResourceType.OrganicMatter: OrganicMatter += amount; break;
                case PlanetResourceType.Minerals: Minerals += amount; break;
            }
            if (inv != null)
            {
                string itemId = GetResourceItemId(type);
                if (!inv.AddItem(itemId, amount))
                {
                    if (inv.OverflowMailbox == null) inv.OverflowMailbox = new List<ItemStack>();
                    inv.OverflowMailbox.Add(new ItemStack { ItemId = itemId, Quality = ItemQuality.Normal, Quantity = amount });
                }
            }
        }

        public bool ConsumeResource(PlanetResourceType type, int amount, InventorySystem inv = null)
        {
            if (amount <= 0) return true;
            if (GetResourceAmount(type) < amount) return false;
            switch (type)
            {
                case PlanetResourceType.Metals: Metals -= amount; break;
                case PlanetResourceType.OrganicMatter: OrganicMatter -= amount; break;
                case PlanetResourceType.Minerals: Minerals -= amount; break;
            }
            if (inv != null)
            {
                string itemId = GetResourceItemId(type);
                int takeFromInv = Math.Min(Math.Max(0, inv.GetCount(itemId)), amount);
                if (takeFromInv > 0)
                    inv.RemoveItem(itemId, takeFromInv);

                int remaining = amount - takeFromInv;
                if (remaining > 0 && inv.OverflowMailbox != null && inv.OverflowMailbox.Count > 0)
                {
                    // Drena primeiro pilhas Normal; depois qualquer qualidade do mesmo itemId para impedir duplicacao via OverflowMailbox.
                    remaining = DrainOverflowMailbox(inv.OverflowMailbox, itemId, remaining, normalOnly: true);
                    if (remaining > 0)
                        DrainOverflowMailbox(inv.OverflowMailbox, itemId, remaining, normalOnly: false);
                }
            }
            return true;
        }

        private static int DrainOverflowMailbox(List<ItemStack> mailbox, string itemId, int remaining, bool normalOnly)
        {
            for (int i = mailbox.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var stack = mailbox[i];
                if (stack == null || stack.Quantity <= 0) continue;
                if (!string.Equals(stack.ItemId, itemId, StringComparison.OrdinalIgnoreCase)) continue;
                if (normalOnly && stack.Quality != ItemQuality.Normal) continue;
                int take = Math.Min(remaining, stack.Quantity);
                stack.Quantity -= take;
                remaining -= take;
                if (stack.Quantity <= 0)
                    mailbox.RemoveAt(i);
            }
            return remaining;
        }

        public PlanetaryMineState GetOrCreateMine(string planetId)
        {
            if (PlanetMines == null) PlanetMines = new List<PlanetaryMineState>();
            var mine = PlanetMines.Find(m => m != null && string.Equals(m.PlanetId, planetId, StringComparison.OrdinalIgnoreCase));
            if (mine == null)
            {
                mine = new PlanetaryMineState
                {
                    PlanetId = planetId,
                    MineLevel = 1,
                    MinePosition = new TileCoord(-4, 3)
                };
                PlanetMines.Add(mine);
            }
            return mine;
        }

        public List<MinerWorker> GetWorkersOnPlanet(string planetId)
        {
            if (Workers == null) Workers = new List<MinerWorker>();
            return Workers.FindAll(w => w != null && string.Equals(w.AssignedPlanetId, planetId, StringComparison.OrdinalIgnoreCase));
        }

        public int GetMaxWorkersForMine(int mineLevel) => 2 + mineLevel * 2;

        public int GetRecruitCostGold(MinerKind kind) => kind == MinerKind.Robot ? 250 : 220;

        public (int gold, int metals, int organic, int minerals) GetRecruitCost(MinerKind kind)
        {
            return kind == MinerKind.Robot
                ? (250, 8, 0, 4)
                : (220, 0, 8, 4);
        }

        public bool RecruitWorker(MinerKind kind, string planetId, InventorySystem inv, out string reason)
        {
            var mine = GetOrCreateMine(planetId);
            var currentWorkers = GetWorkersOnPlanet(planetId);
            int maxCap = GetMaxWorkersForMine(mine.MineLevel);
            if (currentWorkers.Count >= maxCap)
            {
                reason = $"A Mina deste planeta atingiu o limite ({currentWorkers.Count}/{maxCap}). Evolua a Mina!";
                return false;
            }

            var (gold, metals, organic, minerals) = GetRecruitCost(kind);
            if (inv.Gold < gold)
            {
                reason = $"SOB insuficientes ({gold:N0} SOB necessários).";
                return false;
            }
            if (Metals < metals || OrganicMatter < organic || Minerals < minerals)
            {
                reason = $"Recursos insuficientes para contratar {(kind == MinerKind.Robot ? "Robô" : "Ser")}: requer {metals} Metais, {organic} Mat. Orgânica, {minerals} Minerais.";
                return false;
            }

            inv.Gold -= gold;
            ConsumeResource(PlanetResourceType.Metals, metals, inv);
            ConsumeResource(PlanetResourceType.OrganicMatter, organic, inv);
            ConsumeResource(PlanetResourceType.Minerals, minerals, inv);

            int idx = Workers.Count + 1;
            var worker = new MinerWorker
            {
                WorkerId = $"miner_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                Name = kind == MinerKind.Robot ? $"Robô Escavador MK-{idx}" : $"Ser Bio-Minerador #{idx}",
                Kind = kind,
                Level = 1,
                Efficiency = kind == MinerKind.Robot ? 1.25f : 1.15f,
                AssignedPlanetId = planetId
            };
            Workers.Add(worker);
            reason = $"{worker.Name} enviado para a Mina!";
            return true;
        }

        public (int gold, int metals, int organic, int minerals) GetUpgradeMineCost(int currentMineLevel)
        {
            return (350 * currentMineLevel, 6 * currentMineLevel, 0, 6 * currentMineLevel);
        }

        public bool UpgradeMine(string planetId, InventorySystem inv, out string reason)
        {
            var mine = GetOrCreateMine(planetId);
            if (mine.MineLevel >= 5)
            {
                reason = "A Mina já está no nível máximo (Nv.5).";
                return false;
            }

            var (goldCost, metalsCost, organicCost, mineralsCost) = GetUpgradeMineCost(mine.MineLevel);
            if (inv.Gold < goldCost)
            {
                reason = $"SOB insuficientes ({goldCost:N0} SOB necessários para evoluir a Mina).";
                return false;
            }
            if (Metals < metalsCost || (organicCost > 0 && OrganicMatter < organicCost) || Minerals < mineralsCost)
            {
                reason = $"Faltam recursos para evoluir a Mina: {metalsCost} Metais, {mineralsCost} Minerais.";
                return false;
            }

            inv.Gold -= goldCost;
            ConsumeResource(PlanetResourceType.Metals, metalsCost, inv);
            if (organicCost > 0)
            {
                ConsumeResource(PlanetResourceType.OrganicMatter, organicCost, inv);
            }
            ConsumeResource(PlanetResourceType.Minerals, mineralsCost, inv);

            mine.MineLevel++;
            reason = $"Mina Planetária evoluída para o Nível {mine.MineLevel}! Capacidade e extração aumentadas.";
            return true;
        }

        /// <summary>
        /// Registra a entrega física feita por um bot coletor estilo Warcraft (da jazida até a Mina/Base),
        /// sincronizando ResourceMine, InventorySystem e o estoque armazenado da mina planetária.
        /// </summary>
        public int RecordHarvesterDelivery(string planetId, PlanetResourceType type, int baseAmount, InventorySystem inv = null)
        {
            if (string.IsNullOrWhiteSpace(planetId) || baseAmount <= 0) return 0;
            var mine = GetOrCreateMine(planetId);
            int scaled = Math.Max(1, baseAmount + Math.Max(0, mine.MineLevel - 1));
            AddResource(type, scaled, inv);
            switch (type)
            {
                case PlanetResourceType.Metals: mine.StoredMetals += scaled; break;
                case PlanetResourceType.OrganicMatter: mine.StoredOrganicMatter += scaled; break;
                case PlanetResourceType.Minerals: mine.StoredMinerals += scaled; break;
            }
            return scaled;
        }

        /// <summary>Sincroniza contadores internos com os itens reais no inventário (e OverflowMailbox) para evitar dessincronização.</summary>
        public void SyncFromInventory(InventorySystem inv)
        {
            if (Metals < 0) Metals = 0;
            if (Minerals < 0) Minerals = 0;
            if (OrganicMatter < 0) OrganicMatter = 0;
            if (inv == null) return;
            int invMetals = Math.Max(0, inv.GetCount("res_metals")) + Math.Max(0, inv.GetOverflowQuantity("res_metals"));
            int invMinerals = Math.Max(0, inv.GetCount("res_minerals")) + Math.Max(0, inv.GetOverflowQuantity("res_minerals"));
            int invOrganic = Math.Max(0, inv.GetCount("res_organic")) + Math.Max(0, inv.GetOverflowQuantity("res_organic"));
            if (invMetals > Metals) Metals = invMetals;
            if (invMinerals > Minerals) Minerals = invMinerals;
            if (invOrganic > OrganicMatter) OrganicMatter = invOrganic;
        }

        /// <summary>
        /// Garante coletores iniciais estilo Warcraft (2 Robôs + 1 Ser Bio-Minerador) ao fundar uma nova base
        /// para que o ciclo visual e econômico de coleta comece imediatamente.
        /// </summary>
        public int EnsureStarterHarvestersForBase(string planetId)
        {
            if (string.IsNullOrWhiteSpace(planetId)) return 0;
            GetOrCreateMine(planetId);
            var existing = GetWorkersOnPlanet(planetId);
            int robotCount = 0, beingCount = 0;
            for (int i = 0; i < existing.Count; i++)
            {
                if (existing[i].Kind == MinerKind.Robot) robotCount++;
                else if (existing[i].Kind == MinerKind.Being) beingCount++;
            }

            int added = 0;
            void AddStarter(MinerKind kind, string name, float eff)
            {
                Workers.Add(new MinerWorker
                {
                    WorkerId = $"miner_{Guid.NewGuid().ToString("N").Substring(0, 6)}",
                    Name = name,
                    Kind = kind,
                    Level = 1,
                    Efficiency = eff,
                    AssignedPlanetId = planetId
                });
                added++;
            }

            if (robotCount < 1) { AddStarter(MinerKind.Robot, "Rover Coletor Aranha MK-1", 1.25f); robotCount++; }
            if (robotCount < 2) { AddStarter(MinerKind.Robot, "Drone Gravitacional MK-2", 1.30f); robotCount++; }
            if (beingCount < 1) { AddStarter(MinerKind.Being, "Golem Indígena Coletor #1", 1.20f); beingCount++; }
            return added;
        }

        /// <summary>
        /// Simula a mineração em tempo real pelos robôs e seres na Mina do planeta (ritmo HARDCORE).
        /// Produz Metais, Matéria Orgânica e/ou Minerais dependendo dos recursos que o planeta possui (1 a 3),
        /// aplicando bônus de afinidade de Robôs (Metais/Minerais) e Seres (Orgânicos/Minerais).
        /// </summary>
        /// <param name="heroHarvestSpeedMultiplier">Speed do herói · Ritmo de Colheita &amp; Mineração (+2%/pt, ver SpeedStatRules).</param>
        /// <param name="isPlanetEligibleForMining">Opcional: filtra planetas conquistados com base ativa.</param>
        public int TickMining(StarGalaxySystem galaxy, InventorySystem inv, float deltaSeconds, out string logMessage,
            float heroHarvestSpeedMultiplier = 1f, Func<string, bool> isPlanetEligibleForMining = null)
        {
            logMessage = null;
            int totalExtracted = 0;
            if (galaxy == null || galaxy.Planets == null) return 0;
            if (float.IsNaN(deltaSeconds) || float.IsInfinity(deltaSeconds) || deltaSeconds <= 0f) return 0;

            float safeHarvestMult = float.IsNaN(heroHarvestSpeedMultiplier) || float.IsInfinity(heroHarvestSpeedMultiplier)
                ? 1f
                : Math.Max(1f, heroHarvestSpeedMultiplier);

            foreach (var planet in galaxy.Planets)
            {
                if (planet == null) continue;
                if (isPlanetEligibleForMining != null && !isPlanetEligibleForMining(planet.PlanetId)) continue;
                var workers = GetWorkersOnPlanet(planet.PlanetId);
                if (workers.Count == 0) continue;

                var mine = GetOrCreateMine(planet.PlanetId);
                int mineLevel = Math.Max(1, mine.MineLevel);
                if (float.IsNaN(mine.MiningProgress) || float.IsInfinity(mine.MiningProgress) || mine.MiningProgress < 0f)
                    mine.MiningProgress = 0f;

                float totalPower = 0f;
                int robotCount = 0;
                int beingCount = 0;
                foreach (var w in workers)
                {
                    if (w == null) continue;
                    float eff = float.IsNaN(w.Efficiency) || float.IsInfinity(w.Efficiency) || w.Efficiency <= 0f ? 1f : w.Efficiency;
                    int lv = Math.Max(1, w.Level);
                    totalPower += eff * (1f + (lv - 1) * 0.2f);
                    if (w.Kind == MinerKind.Robot) robotCount++;
                    else beingCount++;
                }

                // Ritmo HARDCORE: cada ciclo real leva ~48s base / poder total dos robôs e seres
                float speed = (totalPower * (1f + (mineLevel - 1) * 0.25f)) / 48f;
                speed *= safeHarvestMult; // Speed: ciclos de mineração mais curtos
                double nextProgress = (double)mine.MiningProgress + (double)deltaSeconds * speed;
                if (double.IsNaN(nextProgress) || double.IsInfinity(nextProgress) || nextProgress < 0d)
                {
                    mine.MiningProgress = 0f;
                    continue;
                }

                if (nextProgress >= 1d)
                {
                    const int maxCyclesPerTick = 10000;
                    int cycles = nextProgress >= maxCyclesPerTick ? maxCyclesPerTick : (int)Math.Floor(nextProgress);
                    mine.MiningProgress = nextProgress >= maxCyclesPerTick ? 0f : (float)(nextProgress - cycles);

                    if (planet.AvailableResources != null && planet.AvailableResources.Count > 0)
                    {
                        foreach (var resType in planet.AvailableResources)
                        {
                            int affinityBonus = 0;
                            if (robotCount > 0 && (resType == PlanetResourceType.Metals || resType == PlanetResourceType.Minerals))
                                affinityBonus += Math.Max(1, robotCount / 2);
                            if (beingCount > 0 && (resType == PlanetResourceType.OrganicMatter || resType == PlanetResourceType.Minerals))
                                affinityBonus += Math.Max(1, beingCount / 2);

                            long rawYield = (long)cycles * (mineLevel + affinityBonus);
                            int yieldAmount = rawYield <= 1L ? 1 : (rawYield > int.MaxValue ? int.MaxValue : (int)rawYield);
                            AddResource(resType, yieldAmount, inv);
                            switch (resType)
                            {
                                case PlanetResourceType.Metals: mine.StoredMetals += yieldAmount; break;
                                case PlanetResourceType.OrganicMatter: mine.StoredOrganicMatter += yieldAmount; break;
                                case PlanetResourceType.Minerals: mine.StoredMinerals += yieldAmount; break;
                            }
                            long sum = (long)totalExtracted + yieldAmount;
                            totalExtracted = sum > int.MaxValue ? int.MaxValue : (int)sum;
                        }

                        if (galaxy.Ship != null && string.Equals(planet.PlanetId, galaxy.Ship.CurrentPlanetId, StringComparison.OrdinalIgnoreCase))
                        {
                            logMessage = $"Mina de {planet.Name}: Robôs/Seres extraíram recursos ({FormatPlanetResources(planet.AvailableResources)})!";
                        }
                    }
                }
                else
                {
                    mine.MiningProgress = (float)nextProgress;
                }
            }

            return totalExtracted;
        }

        /// <summary>
        /// Produção diária garantida da Mina em todos os planetas com Robôs e Seres trabalhando.
        /// </summary>
        public int AdvanceDay(StarGalaxySystem galaxy, InventorySystem inv, float heroHarvestSpeedMultiplier = 1f,
            Func<string, bool> isPlanetEligibleForMining = null)
        {
            if (galaxy == null || galaxy.Planets == null) return 0;
            float safeHarvestMult = float.IsNaN(heroHarvestSpeedMultiplier) || float.IsInfinity(heroHarvestSpeedMultiplier)
                ? 1f
                : Math.Max(1f, heroHarvestSpeedMultiplier);

            int dailyTotal = 0;
            foreach (var planet in galaxy.Planets)
            {
                if (planet == null) continue;
                if (isPlanetEligibleForMining != null && !isPlanetEligibleForMining(planet.PlanetId)) continue;
                var workers = GetWorkersOnPlanet(planet.PlanetId);
                if (workers.Count == 0 || planet.AvailableResources == null || planet.AvailableResources.Count == 0) continue;

                var mine = GetOrCreateMine(planet.PlanetId);
                int mineLevel = Math.Max(1, mine.MineLevel);
                int baseYieldPerType = workers.Count * mineLevel;

                foreach (var resType in planet.AvailableResources)
                {
                    // Robôs têm bônus em Metais/Minerais; Seres têm bônus em Matéria Orgânica/Minerais
                    int bonus = 0;
                    foreach (var w in workers)
                    {
                        if (w == null) continue;
                        if (w.Kind == MinerKind.Robot && (resType == PlanetResourceType.Metals || resType == PlanetResourceType.Minerals))
                            bonus++;
                        else if (w.Kind == MinerKind.Being && (resType == PlanetResourceType.OrganicMatter || resType == PlanetResourceType.Minerals))
                            bonus++;
                    }

                    int amount = Math.Max(1, baseYieldPerType + bonus);
                    amount = PlanetDiscover.Core.Combat.SpeedStatRules.ScaleYield(amount, safeHarvestMult); // Speed: mais ciclos por dia
                    AddResource(resType, amount, inv);
                    switch (resType)
                    {
                        case PlanetResourceType.Metals: mine.StoredMetals += amount; break;
                        case PlanetResourceType.OrganicMatter: mine.StoredOrganicMatter += amount; break;
                        case PlanetResourceType.Minerals: mine.StoredMinerals += amount; break;
                    }
                    long sum = (long)dailyTotal + amount;
                    dailyTotal = sum > int.MaxValue ? int.MaxValue : (int)sum;
                }
            }
            return dailyTotal;
        }

        /// <summary>
        /// Extração direta quando o jogador ou unidade trabalha manualmente na Mina.
        /// </summary>
        public string MineDirectlyAtFacility(PlanetNode planet, InventorySystem inv, Random rng)
        {
            if (planet == null || planet.AvailableResources == null || planet.AvailableResources.Count == 0)
                return "Este planeta não possui veios ativos na Mina.";

            var safeRng = rng ?? new Random();
            var mine = GetOrCreateMine(planet.PlanetId);
            int mineLevel = Math.Max(1, mine.MineLevel);
            var extractedNames = new List<string>();

            foreach (var resType in planet.AvailableResources)
            {
                int qty = safeRng.Next(1, 2 + mineLevel);
                AddResource(resType, qty, inv);
                extractedNames.Add($"{qty}x {GetResourceDisplayName(resType)}");
            }

            return $"Mineração concluída na Mina de {planet.Name}: {string.Join(", ", extractedNames)}!";
        }

        public static string FormatPlanetResources(List<PlanetResourceType> resources)
        {
            if (resources == null || resources.Count == 0) return "Nenhum";
            var names = new List<string>();
            foreach (var r in resources)
                names.Add(GetResourceDisplayName(r));
            return string.Join(" / ", names);
        }
    }
}
