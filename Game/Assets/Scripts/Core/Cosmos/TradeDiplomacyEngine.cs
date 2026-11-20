using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Cosmos
{
    [Serializable]
    public class FactionStanding
    {
        public FactionId Faction;
        public int Reputation = 10; // -100 a +100
    }

    [Serializable]
    public class TradeContract
    {
        public string ContractId;
        public FactionId Faction;
        public string TargetPlanetId;
        public string RequiredItemId;
        public int RequiredQuantity;
        public int RewardGold;
        public int RewardReputation;
        public int RemainingDays;
        public bool Completed;
    }

    /// <summary>
    /// Sistema de negociação e diplomacia galáctica estilo Spore + Harvest Moon:
    /// preços dinâmicos por escassez/abundância planetária, reputação, barganha e contratos.
    /// </summary>
    [Serializable]
    public class TradeDiplomacyEngine
    {
        public List<FactionStanding> Standings = new List<FactionStanding>();
        public List<TradeContract> ActiveContracts = new List<TradeContract>();

        public TradeDiplomacyEngine()
        {
            foreach (FactionId f in Enum.GetValues(typeof(FactionId)))
                Standings.Add(new FactionStanding { Faction = f, Reputation = 10 });
        }

        public int GetReputation(FactionId faction)
        {
            var s = Standings.Find(x => x.Faction == faction);
            return s != null ? s.Reputation : 0;
        }

        public void ModifyReputation(FactionId faction, int delta)
        {
            var s = Standings.Find(x => x.Faction == faction);
            if (s == null)
            {
                s = new FactionStanding { Faction = faction, Reputation = 0 };
                Standings.Add(s);
            }
            s.Reputation = Math.Clamp(s.Reputation + delta, -100, 100);
        }

        public int GetBuyPrice(string itemId, PlanetNode planet, bool nomadDiscountActive = false)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null) return 0;

            float supplyMult = planet.SurplusItemIds.Contains(itemId) ? 0.72f :
                               planet.HighDemandItemIds.Contains(itemId) ? 1.45f : 1.0f;

            int rep = GetReputation(planet.ControllingFaction);
            float repDiscount = 1.0f - Math.Clamp(rep, -50, 100) * 0.002f; // até -20%
            float eventMult = nomadDiscountActive ? 0.75f : 1.0f;

            return Math.Max(5, (int)Math.Round(def.BasePrice * supplyMult * repDiscount * eventMult));
        }

        public int GetSellPrice(string itemId, ItemQuality quality, PlanetNode planet)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null) return 0;

            float demandMult = planet.HighDemandItemIds.Contains(itemId) ? 1.65f :
                               planet.SurplusItemIds.Contains(itemId) ? 0.60f : 0.90f;

            float qualityMult = ItemCatalog.QualityPriceMultiplier(quality);
            int rep = GetReputation(planet.ControllingFaction);
            float repBonus = 1.0f + Math.Max(0, rep) * 0.0015f;

            return Math.Max(3, (int)Math.Round(def.BasePrice * qualityMult * demandMult * repBonus));
        }

        public bool BuyFromPlanet(string itemId, int quantity, PlanetNode planet, InventorySystem inv, bool nomadDiscount, out string reason)
        {
            if (quantity <= 0 || ItemCatalog.Get(itemId) == null)
            {
                reason = "Item inválido.";
                return false;
            }
            if (GetReputation(planet.ControllingFaction) < -50)
            {
                reason = "Facção hostil recusa comércio até melhorar a diplomacia.";
                return false;
            }

            int unitPrice = GetBuyPrice(itemId, planet, nomadDiscount);
            int total = unitPrice * quantity;
            if (inv.Gold < total)
            {
                reason = $"Ouro insuficiente ({total}G necessários).";
                return false;
            }
            if (!inv.AddItem(itemId, quantity))
            {
                reason = "Inventário sem espaço.";
                return false;
            }

            inv.Gold -= total;
            ModifyReputation(planet.ControllingFaction, 1);
            reason = $"Comprado {quantity}x {ItemCatalog.Get(itemId).Name} por {total}G.";
            return true;
        }

        public bool SellToPlanet(string itemId, ItemQuality quality, int quantity, PlanetNode planet, InventorySystem inv, out string reason)
        {
            if (quantity <= 0 || ItemCatalog.Get(itemId) == null)
            {
                reason = "Item inválido.";
                return false;
            }
            if (inv.GetCount(itemId, quality) < quantity)
            {
                reason = "Quantidade insuficiente no inventário.";
                return false;
            }

            int unitPrice = GetSellPrice(itemId, quality, planet);
            int total = unitPrice * quantity;
            inv.RemoveItem(itemId, quantity, quality);
            inv.Gold += total;
            ModifyReputation(planet.ControllingFaction, 2);

            reason = $"Vendido {quantity}x {ItemCatalog.Get(itemId).Name} ({quality}) por +{total}G!";
            return true;
        }

        public bool OfferDiplomaticGift(FactionId faction, int goldGift, InventorySystem inv, out string reason)
        {
            if (goldGift <= 0 || inv.Gold < goldGift)
            {
                reason = "Ouro insuficiente para envio diplomático.";
                return false;
            }
            inv.Gold -= goldGift;
            int gain = Math.Max(2, goldGift / 25);
            ModifyReputation(faction, gain);
            reason = $"Acordo diplomático com {faction}: +{gain} reputação (Atual: {GetReputation(faction)}).";
            return true;
        }

        public TradeContract GenerateContractFor(PlanetNode planet, Random rng)
        {
            string itemId = planet.HighDemandItemIds.Count > 0
                ? planet.HighDemandItemIds[rng.Next(planet.HighDemandItemIds.Count)]
                : "crop_turnip";
            int qty = rng.Next(2, 6);
            int baseVal = ItemCatalog.Get(itemId)?.BasePrice ?? 50;

            var contract = new TradeContract
            {
                ContractId = Guid.NewGuid().ToString("N").Substring(0, 6),
                Faction = planet.ControllingFaction,
                TargetPlanetId = planet.PlanetId,
                RequiredItemId = itemId,
                RequiredQuantity = qty,
                RewardGold = (int)Math.Round(baseVal * qty * 2.1f),
                RewardReputation = 12,
                RemainingDays = 5
            };
            ActiveContracts.Add(contract);
            return contract;
        }

        public bool CompleteContract(string contractId, PlanetNode currentPlanet, InventorySystem inv, out string reason)
        {
            var c = ActiveContracts.Find(x => x.ContractId == contractId && !x.Completed);
            if (c == null)
            {
                reason = "Contrato não encontrado.";
                return false;
            }
            if (currentPlanet.PlanetId != c.TargetPlanetId)
            {
                reason = "Viaje até o planeta do contrato para entregar a carga.";
                return false;
            }
            if (!inv.RemoveItem(c.RequiredItemId, c.RequiredQuantity))
            {
                var def = ItemCatalog.Get(c.RequiredItemId);
                reason = $"Faltam {c.RequiredQuantity}x {def?.Name ?? c.RequiredItemId}.";
                return false;
            }

            c.Completed = true;
            inv.Gold += c.RewardGold;
            ModifyReputation(c.Faction, c.RewardReputation);
            reason = $"Contrato concluído! +{c.RewardGold}G e +{c.RewardReputation} reputação com {c.Faction}.";
            return true;
        }

        public void AdvanceDay()
        {
            for (int i = ActiveContracts.Count - 1; i >= 0; i--)
            {
                if (ActiveContracts[i].Completed) continue;
                ActiveContracts[i].RemainingDays--;
                if (ActiveContracts[i].RemainingDays <= 0)
                    ActiveContracts.RemoveAt(i);
            }
        }
    }
}
