using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Farming
{
    public enum AnimalSpecies
    {
        Moowarp = 0,
        CrystalHen = 1,
        NebulaSheep = 2
    }

    [Serializable]
    public class AnimalInstance
    {
        public string InstanceId;
        public string Name;
        public AnimalSpecies Species;
        public int Affection = 40; // 0..100
        public int Hunger = 80;    // 0..100 (100 = bem alimentado)
        public bool IsSick;
        public bool FedToday;
        public bool PettedToday;
        public bool HasProductReady;
        public string PendingProductItemId;
        public ItemQuality PendingProductQuality;
    }

    /// <summary>
    /// Sistema de criação de animais estilo Harvest Moon com alimentação, carinho,
    /// risco de doença e produção diária de recursos para comércio/crafting.
    /// </summary>
    [Serializable]
    public class LivestockSystem
    {
        public List<AnimalInstance> Animals = new List<AnimalInstance>();

        public static string ProductIdFor(AnimalSpecies species)
        {
            switch (species)
            {
                case AnimalSpecies.Moowarp: return "prod_milk";
                case AnimalSpecies.CrystalHen: return "prod_egg";
                default: return "prod_wool";
            }
        }

        public static int BuyCostFor(AnimalSpecies species)
        {
            switch (species)
            {
                case AnimalSpecies.Moowarp: return 220;
                case AnimalSpecies.CrystalHen: return 130;
                default: return 280;
            }
        }

        public int MaxCapacity(int barnLevel) => 2 + barnLevel * 2;

        public bool BuyAnimal(AnimalSpecies species, string customName, InventorySystem inv, int barnLevel, out string reason)
        {
            if (inv == null)
            {
                reason = "Inventário indisponível.";
                return false;
            }
            if (Animals == null)
                Animals = new List<AnimalInstance>();
            if (Animals.Count >= MaxCapacity(barnLevel))
            {
                reason = $"Celeiro cheio ({Animals.Count}/{MaxCapacity(barnLevel)}). Evolua o Celeiro!";
                return false;
            }

            int cost = BuyCostFor(species);
            if (cost <= 0 || inv.Gold < cost)
            {
                reason = $"SOB insuficientes ({cost:N0} SOB necessários).";
                return false;
            }

            var animal = new AnimalInstance
            {
                InstanceId = Guid.NewGuid().ToString("N").Substring(0, 8),
                Name = string.IsNullOrEmpty(customName) ? species.ToString() : customName,
                Species = species,
                Affection = 45,
                Hunger = 100,
                FedToday = true
            };
            Animals.Add(animal);
            if (!Animals.Contains(animal))
            {
                reason = "Falha ao adicionar animal ao Celeiro.";
                return false;
            }
            if (inv.Gold < cost)
            {
                Animals.Remove(animal);
                reason = $"SOB insuficientes ({cost:N0} SOB necessários).";
                return false;
            }
            try
            {
                inv.Gold -= cost;
            }
            catch
            {
                Animals.Remove(animal);
                throw;
            }

            reason = $"{species} adicionado ao Celeiro!";
            return true;
        }

        public bool FeedAnimal(string instanceId, InventorySystem inv, out string reason)
        {
            var animal = Animals.Find(a => a.InstanceId == instanceId);
            if (animal == null)
            {
                reason = "Animal não encontrado.";
                return false;
            }
            if (animal.FedToday)
            {
                reason = $"{animal.Name} já foi alimentado hoje.";
                return false;
            }
            if (!inv.RemoveItem("item_animal_feed", 1))
            {
                reason = "Sem Ração Espacial no inventário.";
                return false;
            }

            animal.FedToday = true;
            animal.Hunger = 100;
            animal.Affection = Math.Min(100, animal.Affection + 6);
            reason = $"{animal.Name} alimentado (+6 afeição).";
            return true;
        }

        public bool PetAnimal(string instanceId, out string reason)
        {
            var animal = Animals.Find(a => a.InstanceId == instanceId);
            if (animal == null)
            {
                reason = "Animal não encontrado.";
                return false;
            }
            if (animal.PettedToday)
            {
                reason = $"{animal.Name} já recebeu carinho hoje.";
                return false;
            }

            animal.PettedToday = true;
            animal.Affection = Math.Min(100, animal.Affection + 8);
            reason = $"{animal.Name} está mais feliz! (Afeição: {animal.Affection}%)";
            return true;
        }

        public bool TreatSickAnimal(string instanceId, InventorySystem inv, out string reason)
        {
            var animal = Animals.Find(a => a.InstanceId == instanceId);
            if (animal == null || !animal.IsSick)
            {
                reason = "Este animal está saudável.";
                return false;
            }
            if (!inv.RemoveItem("item_medkit", 1))
            {
                reason = "Falta Tônico Animal para curar.";
                return false;
            }

            animal.IsSick = false;
            animal.Affection = Math.Min(100, animal.Affection + 10);
            reason = $"{animal.Name} foi curado!";
            return true;
        }

        public bool CollectProduct(string instanceId, InventorySystem inv, out string reason)
        {
            var animal = Animals.Find(a => a.InstanceId == instanceId);
            if (animal == null || !animal.HasProductReady)
            {
                reason = "Nenhum produto pronto neste animal.";
                return false;
            }

            if (!inv.AddItem(animal.PendingProductItemId, 1, animal.PendingProductQuality))
            {
                reason = "Inventário cheio!";
                return false;
            }

            var itemDef = ItemCatalog.Get(animal.PendingProductItemId);
            reason = $"Coletado {itemDef?.Name} ({animal.PendingProductQuality}) de {animal.Name}!";
            animal.HasProductReady = false;
            animal.PendingProductItemId = null;
            return true;
        }

        public int AdvanceDay(int barnLevel, InventorySystem inv, Random rng, float affectionBonusMult = 1.0f)
        {
            int producedCount = 0;
            bool hasAutoFeeder = barnLevel >= 2;

            foreach (var animal in Animals)
            {
                // Auto-alimentador do Celeiro Nível 2+ consome ração automaticamente
                if (!animal.FedToday && hasAutoFeeder && inv.RemoveItem("item_animal_feed", 1))
                {
                    animal.FedToday = true;
                    animal.Hunger = 100;
                }

                if (animal.FedToday)
                {
                    animal.Hunger = 100;
                    if (!animal.IsSick && !animal.HasProductReady)
                    {
                        animal.HasProductReady = true;
                        animal.PendingProductItemId = ProductIdFor(animal.Species);
                        double qRoll = (animal.Affection / 100.0) * 0.8 + rng.NextDouble() * 0.45;
                        animal.PendingProductQuality = qRoll > 1.05 ? ItemQuality.Cosmic :
                                                       qRoll > 0.80 ? ItemQuality.Gold :
                                                       qRoll > 0.50 ? ItemQuality.Silver : ItemQuality.Normal;
                        producedCount++;
                    }
                    if (affectionBonusMult > 1f)
                        animal.Affection = Math.Min(100, animal.Affection + 5);
                }
                else
                {
                    animal.Hunger = Math.Max(0, animal.Hunger - 45);
                    animal.Affection = Math.Max(0, animal.Affection - 12);
                    if (animal.Hunger == 0 && rng.NextDouble() < 0.5)
                        animal.IsSick = true;
                }

                animal.FedToday = false;
                animal.PettedToday = false;
            }

            return producedCount;
        }
    }
}
