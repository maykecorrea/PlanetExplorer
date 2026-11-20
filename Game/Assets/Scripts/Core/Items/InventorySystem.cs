using System;
using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    [Serializable]
    public class ItemStack
    {
        public string ItemId;
        public ItemQuality Quality;
        public int Quantity;
    }

    /// <summary>
    /// Inventário unificado com suporte a qualidade de itens, limite de capacidade
    /// expansível por Silo e créditos galácticos.
    /// </summary>
    [Serializable]
    public class InventorySystem
    {
        public int Gold = 400;
        public int MaxSlots = 48;
        public List<ItemStack> Stacks = new List<ItemStack>();

        public int GetCount(string itemId, ItemQuality? qualityFilter = null)
        {
            int total = 0;
            foreach (var s in Stacks)
            {
                if (s.ItemId != itemId) continue;
                if (qualityFilter.HasValue && s.Quality != qualityFilter.Value) continue;
                total += s.Quantity;
            }
            return total;
        }

        public bool AddItem(string itemId, int quantity, ItemQuality quality = ItemQuality.Normal)
        {
            if (quantity <= 0 || ItemCatalog.Get(itemId) == null) return false;

            var def = ItemCatalog.Get(itemId);
            foreach (var s in Stacks)
            {
                if (s.ItemId == itemId && s.Quality == quality && s.Quantity < def.MaxStack)
                {
                    int add = Math.Min(quantity, def.MaxStack - s.Quantity);
                    s.Quantity += add;
                    quantity -= add;
                    if (quantity <= 0) return true;
                }
            }

            while (quantity > 0)
            {
                if (Stacks.Count >= MaxSlots) return false;
                int add = Math.Min(quantity, def.MaxStack);
                Stacks.Add(new ItemStack { ItemId = itemId, Quality = quality, Quantity = add });
                quantity -= add;
            }

            return true;
        }

        public bool RemoveItem(string itemId, int quantity, ItemQuality? exactQuality = null)
        {
            if (quantity <= 0 || GetCount(itemId, exactQuality) < quantity)
                return false;

            int remaining = quantity;
            for (int i = Stacks.Count - 1; i >= 0 && remaining > 0; i--)
            {
                var s = Stacks[i];
                if (s.ItemId != itemId) continue;
                if (exactQuality.HasValue && s.Quality != exactQuality.Value) continue;

                int take = Math.Min(remaining, s.Quantity);
                s.Quantity -= take;
                remaining -= take;
                if (s.Quantity <= 0)
                    Stacks.RemoveAt(i);
            }

            return true;
        }
    }
}
