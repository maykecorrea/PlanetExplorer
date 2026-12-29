using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Cosmos
{
    public enum DiplomaticTier
    {
        Hostile = 0,          // -100 .. -50 (Comércio bloqueado)
        Wary = 1,             // -49  .. -1  (+12% sobretaxa de compra)
        Neutral = 2,          // 0    .. 24  (Preço padrão)
        Friendly = 3,         // 25   .. 54  (-8% compra / +8% venda · libera Pacto Comercial)
        Allied = 4,           // 55   .. 84  (-15% compra / +15% venda · Contratos Prioritários)
        SovereignPatron = 5   // 85   .. 100 (-22% compra / +24% venda · Contratos Soberanos + Pó de Estrela)
    }

    public enum TradeContractTier
    {
        Standard = 1,
        Priority = 2,
        Sovereign = 3
    }

    [Serializable]
    public class FactionStanding
    {
        public FactionId Faction;
        public int Reputation = 10; // -100 a +100
        public bool HasTradePact;   // Pacto Comercial assinado (Requer Amigável+, -5% extra na compra e +10% bônus em contratos)
    }

    [Serializable]
    public class TradeContract
    {
        public string ContractId;
        public string Title;
        public TradeContractTier Tier = TradeContractTier.Standard;
        public FactionId Faction;
        public string OriginPlanetId;
        public string TargetPlanetId;
        public string RequiredItemId;
        public int RequiredQuantity;
        public int RewardGold;         // Mantido para compatibilidade JSON — representa Soberanos
        public int RewardCrystalDust;  // Bônus em Pó de Estrela (Contratos Prioritários / Soberanos)
        public int RewardReputation;
        public int RemainingDays;
        public bool Completed;

        public int RewardSovereigns
        {
            get => RewardGold;
            set => RewardGold = value;
        }
    }

    /// <summary>
    /// Rota comercial interplanetária calculada em tempo real entre dois dos 11 planetas do setor.
    /// </summary>
    public sealed class InterplanetaryTradeRoute
    {
        public string OriginPlanetId;
        public string OriginPlanetName;
        public string DestinationPlanetId;
        public string DestinationPlanetName;
        public string ItemId;
        public string ItemName;
        public int BuyPriceSovereigns;
        public int SellPriceSovereigns;
        public int NetProfitPerUnit;
        public float RoiPercent;
        public float DistanceLightYears;
        public int DestinationMinLevel;
        public int DestinationWarpTier;
        public FactionId DestinationFaction;
    }

    /// <summary>
    /// Motor Oficial de Contratos, Rotas Comerciais nos 11 Planetas e Diplomacia Galáctica (Moeda: Soberanos):
    /// - Analisa excedentes (Surplus) e alta demanda (HighDemand) entre os 11 planetas.
    /// - 6 Patamares Diplomáticos (Hostil → Soberania Aliada) + Pactos Comerciais por facção.
    /// - Unifica Commodities Comerciais (margem dinâmica por demanda/qualidade/reputação) com a regra global de
    ///   recompra 25% (`NpcMerchantShop`) para equipamentos/itens comuns sem demanda planetária.
    /// - Contratos Interplanetários em 3 Tiers (Padrão, Prioritário e Soberano) pagando Soberanos + Pó de Estrela + Reputação.
    /// </summary>
    [Serializable]
    public class TradeDiplomacyEngine
    {
        public const int TradePactSignCostSovereigns = 250;
        public const int MinReputationForTradePact = 25;

        public List<FactionStanding> Standings = new List<FactionStanding>();
        public List<TradeContract> ActiveContracts = new List<TradeContract>();
        public int TotalCompletedContracts;
        public int TotalTradeVolumeSovereigns;

        public TradeDiplomacyEngine()
        {
            EnsureAllFactionsInitialized();
        }

        public void EnsureAllFactionsInitialized()
        {
            foreach (FactionId f in Enum.GetValues(typeof(FactionId)))
            {
                if (Standings.Find(x => x.Faction == f) == null)
                    Standings.Add(new FactionStanding { Faction = f, Reputation = 10, HasTradePact = false });
            }
        }

        public FactionStanding GetStanding(FactionId faction)
        {
            EnsureAllFactionsInitialized();
            var s = Standings.Find(x => x.Faction == faction);
            if (s == null)
            {
                s = new FactionStanding { Faction = faction, Reputation = 10 };
                Standings.Add(s);
            }
            return s;
        }

        public int GetReputation(FactionId faction) => GetStanding(faction).Reputation;
        public bool HasTradePact(FactionId faction) => GetStanding(faction).HasTradePact;

        public DiplomaticTier GetDiplomaticTier(FactionId faction) => EvaluateDiplomaticTier(GetReputation(faction));

        public static DiplomaticTier EvaluateDiplomaticTier(int reputation)
        {
            if (reputation <= -50) return DiplomaticTier.Hostile;
            if (reputation < 0) return DiplomaticTier.Wary;
            if (reputation < 25) return DiplomaticTier.Neutral;
            if (reputation < 55) return DiplomaticTier.Friendly;
            if (reputation < 85) return DiplomaticTier.Allied;
            return DiplomaticTier.SovereignPatron;
        }

        public static string GetDiplomaticTierLabel(DiplomaticTier tier)
        {
            switch (tier)
            {
                case DiplomaticTier.Hostile: return "Hostil";
                case DiplomaticTier.Wary: return "Desconfiada";
                case DiplomaticTier.Neutral: return "Neutra";
                case DiplomaticTier.Friendly: return "Amigável";
                case DiplomaticTier.Allied: return "Aliada";
                case DiplomaticTier.SovereignPatron: return "Soberania Aliada";
                default: return "Neutra";
            }
        }

        public static string GetFactionDisplayName(FactionId faction)
        {
            switch (faction)
            {
                case FactionId.TerranUnion: return "União de Terra Nova";
                case FactionId.AquaGuild: return "Guilda Oceânica de Vael-Mora";
                case FactionId.PyroForge: return "Forja Vulcânica de Pyros";
                case FactionId.CrystalConclave: return "Conclave Cristalino de Aetherion";
                case FactionId.NomadFreefolk: return "Nômades Livres das Dunas";
                default: return faction.ToString();
            }
        }

        public static string GetContractTierLabel(TradeContractTier tier)
        {
            switch (tier)
            {
                case TradeContractTier.Sovereign: return "SOBERANO";
                case TradeContractTier.Priority: return "PRIORITÁRIO";
                default: return "PADRÃO";
            }
        }

        public void ModifyReputation(FactionId faction, int delta)
        {
            var s = GetStanding(faction);
            s.Reputation = Math.Clamp(s.Reputation + delta, -100, 100);
            if (s.Reputation < 0 && s.HasTradePact)
                s.HasTradePact = false;
        }

        public static bool IsTradeCommodity(string itemId)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null) return false;
            return def.Category == ItemCategory.Crop
                || def.Category == ItemCategory.AnimalProduct
                || def.Category == ItemCategory.Ore
                || def.Category == ItemCategory.Seed
                || def.Category == ItemCategory.MonsterDrop
                || itemId.StartsWith("res_", StringComparison.OrdinalIgnoreCase)
                || itemId.StartsWith("pot_", StringComparison.OrdinalIgnoreCase)
                || itemId == "item_warp_fuel";
        }

        public int GetBuyPrice(string itemId, PlanetNode planet, bool nomadDiscountActive = false)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null || planet == null) return 0;

            float supplyMult = planet.SurplusItemIds.Contains(itemId) ? 0.72f :
                               planet.HighDemandItemIds.Contains(itemId) ? 1.45f : 1.0f;

            var standing = GetStanding(planet.ControllingFaction);
            float tierMult;
            switch (EvaluateDiplomaticTier(standing.Reputation))
            {
                case DiplomaticTier.Wary: tierMult = 1.12f; break;
                case DiplomaticTier.Friendly: tierMult = 0.92f; break;
                case DiplomaticTier.Allied: tierMult = 0.85f; break;
                case DiplomaticTier.SovereignPatron: tierMult = 0.78f; break;
                default: tierMult = 1.0f - Math.Clamp(standing.Reputation, 0, 24) * 0.002f; break;
            }

            float pactMult = standing.HasTradePact ? 0.95f : 1.0f;
            float eventMult = nomadDiscountActive ? 0.75f : 1.0f;

            return Math.Max(5, (int)Math.Round(def.BasePrice * supplyMult * tierMult * pactMult * eventMult));
        }

        /// <summary>
        /// Preço de venda planetário:
        /// - Itens em Alta Demanda / Commodities comerciais usam a tabela interplanetária (até 1.65× + Qualidade + Reputação).
        /// - Equipamentos e demais itens sem demanda planetária seguem a regra oficial global de recompra 25% (`NpcMerchantShop`).
        /// </summary>
        public int GetSellPrice(string itemId, ItemQuality quality, PlanetNode planet)
        {
            var def = ItemCatalog.Get(itemId);
            if (def == null || planet == null || !def.CanSell) return 0;

            bool highDemand = planet.HighDemandItemIds.Contains(itemId);
            bool surplus = planet.SurplusItemIds.Contains(itemId);
            bool commodity = IsTradeCommodity(itemId);

            // Regra unificada: equipamentos/itens comuns que não são commodity comercial pagam 25% (NpcMerchantShop)
            if (!commodity && !highDemand)
                return NpcMerchantShop.ComputeSellValue(def.BasePrice);

            float demandMult = highDemand ? 1.65f :
                               surplus ? 0.60f : 0.85f;

            float qualityMult = ItemCatalog.QualityPriceMultiplier(quality);
            var standing = GetStanding(planet.ControllingFaction);
            float tierBonus;
            switch (EvaluateDiplomaticTier(standing.Reputation))
            {
                case DiplomaticTier.Friendly: tierBonus = 1.08f; break;
                case DiplomaticTier.Allied: tierBonus = 1.15f; break;
                case DiplomaticTier.SovereignPatron: tierBonus = 1.24f; break;
                default: tierBonus = 1.0f + Math.Max(0, standing.Reputation) * 0.0015f; break;
            }
            if (standing.HasTradePact) tierBonus += 0.05f;

            int normalSell = Math.Max(1, (int)Math.Round(def.BasePrice * demandMult * tierBonus));
            int minSamePlanetBuy = GetBuyPrice(itemId, planet, nomadDiscountActive: true);
            if (minSamePlanetBuy > 0)
            {
                int noArbitrageCap = Math.Max(1, minSamePlanetBuy - 1);
                if (normalSell > noArbitrageCap)
                    normalSell = noArbitrageCap;
            }

            if (quality == ItemQuality.Normal)
                return normalSell;
            return Math.Max(1, (int)Math.Round(normalSell * qualityMult));
        }

        public bool BuyFromPlanet(string itemId, int quantity, PlanetNode planet, InventorySystem inv, bool nomadDiscount, out string reason)
        {
            var itemDef = ItemCatalog.Get(itemId);
            if (quantity <= 0 || planet == null || inv == null || itemDef == null)
            {
                reason = "Item ou planeta inválido.";
                return false;
            }
            if (!HistoricalItemRules.CanListInShop(itemDef))
            {
                reason = "Itens históricos e Pets não estão à venda.";
                return false;
            }
            if (!BossUniqueItemRules.CanAppearInShopForSale(itemDef))
            {
                reason = BossUniqueItemRules.ShopBuyRefusal(itemDef, true);
                return false;
            }
            if (GetDiplomaticTier(planet.ControllingFaction) == DiplomaticTier.Hostile)
            {
                reason = $"{GetFactionDisplayName(planet.ControllingFaction)} está Hostil e recusa comércio até melhorar a diplomacia.";
                return false;
            }

            int unitPrice = GetBuyPrice(itemId, planet, nomadDiscount);
            long totalLong = (long)unitPrice * quantity;
            if (totalLong <= 0 || totalLong > int.MaxValue)
            {
                reason = "Quantidade inválida (valor total excede o limite seguro).";
                return false;
            }
            int total = (int)totalLong;
            if (inv.Gold < total)
            {
                reason = $"SOB insuficientes ({total:N0} SOB necessários).";
                return false;
            }
            if (!inv.AddItem(itemId, quantity))
            {
                reason = "Inventário sem espaço.";
                return false;
            }

            inv.Gold -= total;
            TotalTradeVolumeSovereigns = (int)Math.Min(int.MaxValue, (long)TotalTradeVolumeSovereigns + total);
            ModifyReputation(planet.ControllingFaction, 1);
            reason = $"Comprado {quantity}x {itemDef.Name} por {total:N0} SOB.";
            return true;
        }

        public bool SellToPlanet(string itemId, ItemQuality quality, int quantity, PlanetNode planet, InventorySystem inv, out string reason)
        {
            var itemDef = ItemCatalog.Get(itemId);
            if (quantity <= 0 || planet == null || inv == null || itemDef == null)
            {
                reason = "Item ou planeta inválido.";
                return false;
            }
            if (!itemDef.CanSell)
            {
                reason = HistoricalItemRules.SellRefusal(itemDef, true);
                return false;
            }
            if (inv.GetCount(itemId, quality) < quantity)
            {
                reason = "Quantidade insuficiente no inventário.";
                return false;
            }

            int unitPrice = GetSellPrice(itemId, quality, planet);
            long totalLong = (long)unitPrice * quantity;
            if (totalLong <= 0 || totalLong > int.MaxValue)
            {
                reason = "Quantidade inválida (valor total excede o limite seguro).";
                return false;
            }
            int total = (int)totalLong;
            if ((long)inv.Gold + total > int.MaxValue)
            {
                reason = "Saldo de SOB atingiria o limite máximo seguro.";
                return false;
            }
            if (!inv.RemoveItem(itemId, quantity, quality))
            {
                reason = "Falha ao remover item do inventário.";
                return false;
            }
            inv.Gold += total;
            TotalTradeVolumeSovereigns = (int)Math.Min(int.MaxValue, (long)TotalTradeVolumeSovereigns + total);
            ModifyReputation(planet.ControllingFaction, planet.HighDemandItemIds.Contains(itemId) ? 3 : 2);

            string demandTag = planet.HighDemandItemIds.Contains(itemId) ? " [ALTA DEMANDA!]" : "";
            reason = $"Vendido {quantity}x {itemDef.Name} ({quality}) por +{total:N0} SOB!{demandTag}";
            return true;
        }

        public bool OfferDiplomaticGift(FactionId faction, int sovereignsGift, InventorySystem inv, out string reason)
        {
            if (inv == null)
            {
                reason = "Inventário indisponível.";
                return false;
            }
            if (sovereignsGift <= 0 || inv.Gold < sovereignsGift)
            {
                reason = "SOB insuficientes para envio diplomático.";
                return false;
            }
            inv.Gold -= sovereignsGift;
            int gain = Math.Max(2, sovereignsGift / 25);
            var prevTier = GetDiplomaticTier(faction);
            ModifyReputation(faction, gain);
            var newTier = GetDiplomaticTier(faction);
            string tierMsg = newTier > prevTier ? $" ★ Novo status: {GetDiplomaticTierLabel(newTier)}!" : "";
            reason = $"Acordo diplomático com {GetFactionDisplayName(faction)}: +{gain} reputação (Atual: {GetReputation(faction)} · {GetDiplomaticTierLabel(newTier)}).{tierMsg}";
            return true;
        }

        public bool SignTradePact(FactionId faction, InventorySystem inv, out string reason)
        {
            if (inv == null)
            {
                reason = "Inventário indisponível.";
                return false;
            }
            var standing = GetStanding(faction);
            if (standing.HasTradePact)
            {
                reason = $"Você já possui Pacto Comercial ativo com {GetFactionDisplayName(faction)}.";
                return false;
            }
            if (standing.Reputation < MinReputationForTradePact)
            {
                reason = $"Requer reputação Amigável ({MinReputationForTradePact}+) com {GetFactionDisplayName(faction)} (Atual: {standing.Reputation}).";
                return false;
            }
            if (inv.Gold < TradePactSignCostSovereigns)
            {
                reason = $"SOB insuficientes ({TradePactSignCostSovereigns:N0} SOB necessários para assinar o Pacto).";
                return false;
            }

            inv.Gold -= TradePactSignCostSovereigns;
            standing.HasTradePact = true;
            ModifyReputation(faction, 5);
            reason = $"★ PACTO COMERCIAL ASSINADO com {GetFactionDisplayName(faction)}! (-5% na compra, +5% na venda e +15% nos contratos!)";
            return true;
        }

        /// <summary>
        /// Calcula as melhores rotas comerciais entre os 11 planetas do StarGalaxySystem,
        /// ordenadas por lucro líquido por unidade em Soberanos.
        /// Se filterPlanetId for informado, retorna rotas partindo OU chegando naquele planeta.
        /// </summary>
        public List<InterplanetaryTradeRoute> GetBestTradeRoutes(StarGalaxySystem galaxy, string filterPlanetId = null, int maxRoutes = 12)
        {
            var routes = new List<InterplanetaryTradeRoute>();
            if (galaxy == null || galaxy.Planets == null || galaxy.Planets.Count == 0)
                return routes;

            foreach (var origin in galaxy.Planets)
            {
                if (origin == null || origin.SurplusItemIds == null) continue;
                foreach (var dest in galaxy.Planets)
                {
                    if (dest == null || dest.PlanetId == origin.PlanetId || dest.HighDemandItemIds == null) continue;
                    if (!string.IsNullOrEmpty(filterPlanetId) && origin.PlanetId != filterPlanetId && dest.PlanetId != filterPlanetId)
                        continue;

                    foreach (string itemId in origin.SurplusItemIds)
                    {
                        if (!dest.HighDemandItemIds.Contains(itemId)) continue;
                        var def = ItemCatalog.Get(itemId);
                        if (def == null) continue;

                        int buy = GetBuyPrice(itemId, origin, nomadDiscountActive: false);
                        int sell = GetSellPrice(itemId, ItemQuality.Normal, dest);
                        int profit = sell - buy;
                        if (profit <= 0) continue;

                        routes.Add(new InterplanetaryTradeRoute
                        {
                            OriginPlanetId = origin.PlanetId,
                            OriginPlanetName = origin.Name,
                            DestinationPlanetId = dest.PlanetId,
                            DestinationPlanetName = dest.Name,
                            ItemId = itemId,
                            ItemName = def.Name,
                            BuyPriceSovereigns = buy,
                            SellPriceSovereigns = sell,
                            NetProfitPerUnit = profit,
                            RoiPercent = buy > 0 ? (profit * 100f) / buy : 0f,
                            DistanceLightYears = galaxy.DistanceBetween(origin, dest),
                            DestinationMinLevel = dest.RequiredMinLevel,
                            DestinationWarpTier = dest.RequiredWarpTier,
                            DestinationFaction = dest.ControllingFaction
                        });
                    }
                }
            }

            routes.Sort((a, b) => b.NetProfitPerUnit.CompareTo(a.NetProfitPerUnit));
            if (routes.Count > maxRoutes)
                routes.RemoveRange(maxRoutes, routes.Count - maxRoutes);
            return routes;
        }

        /// <summary>
        /// Preenche o quadro de Contratos Interplanetários usando rotas reais entre os 11 planetas.
        /// </summary>
        public int RefreshContractBoard(StarGalaxySystem galaxy, Random rng, int maxActiveContracts = 5)
        {
            if (galaxy == null || galaxy.Planets == null || galaxy.Planets.Count == 0) return 0;
            rng = rng ?? new Random(7742);

            int openCount = ActiveContracts.FindAll(c => c != null && !c.Completed).Count;
            if (openCount >= maxActiveContracts) return 0;

            var bestRoutes = GetBestTradeRoutes(galaxy, null, 24);
            int added = 0;
            int safety = 0;
            while (openCount < maxActiveContracts && safety < 24)
            {
                safety++;
                if (bestRoutes.Count > 0)
                {
                    var route = bestRoutes[rng.Next(bestRoutes.Count)];
                    bool alreadyExists = ActiveContracts.Exists(c =>
                        !c.Completed && c.TargetPlanetId == route.DestinationPlanetId && c.RequiredItemId == route.ItemId);
                    if (alreadyExists) continue;

                    var destPlanet = galaxy.GetPlanet(route.DestinationPlanetId);
                    if (destPlanet == null) continue;
                    var c = BuildContractForPlanetAndItem(destPlanet, route.OriginPlanetId, route.ItemId, rng);
                    ActiveContracts.Add(c);
                    openCount++;
                    added++;
                }
                else
                {
                    var planet = galaxy.Planets[rng.Next(galaxy.Planets.Count)];
                    GenerateContractFor(planet, rng);
                    openCount++;
                    added++;
                }
            }
            return added;
        }

        public TradeContract GenerateContractFor(PlanetNode planet, Random rng)
        {
            rng = rng ?? new Random(7742);
            string itemId = planet != null && planet.HighDemandItemIds.Count > 0
                ? planet.HighDemandItemIds[rng.Next(planet.HighDemandItemIds.Count)]
                : "crop_turnip";
            var contract = BuildContractForPlanetAndItem(planet, null, itemId, rng);
            ActiveContracts.Add(contract);
            return contract;
        }

        private TradeContract BuildContractForPlanetAndItem(PlanetNode destPlanet, string originPlanetId, string itemId, Random rng)
        {
            var standing = GetStanding(destPlanet.ControllingFaction);
            var dipTier = EvaluateDiplomaticTier(standing.Reputation);

            TradeContractTier cTier = TradeContractTier.Standard;
            if (destPlanet.DangerLevel >= 4 || dipTier == DiplomaticTier.SovereignPatron)
                cTier = TradeContractTier.Sovereign;
            else if (destPlanet.DangerLevel >= 3 || dipTier == DiplomaticTier.Allied)
                cTier = TradeContractTier.Priority;

            int qty = cTier == TradeContractTier.Sovereign ? rng.Next(3, 6)
                    : cTier == TradeContractTier.Priority ? rng.Next(2, 6)
                    : rng.Next(2, 5);
            int baseVal = ItemCatalog.Get(itemId)?.BasePrice ?? 50;
            float tierMult = cTier == TradeContractTier.Sovereign ? 3.10f
                           : cTier == TradeContractTier.Priority ? 2.55f : 2.15f;
            float pactMult = standing.HasTradePact ? 1.15f : 1.0f;

            int rewardSov = Math.Max(60, (int)Math.Round(baseVal * qty * tierMult * pactMult));
            int rewardDust = cTier == TradeContractTier.Sovereign ? 35
                           : cTier == TradeContractTier.Priority ? 18 : 6;
            int rewardRep = cTier == TradeContractTier.Sovereign ? 18
                          : cTier == TradeContractTier.Priority ? 14 : 12;

            string itemName = ItemCatalog.Get(itemId)?.Name ?? itemId;
            return new TradeContract
            {
                ContractId = Guid.NewGuid().ToString("N").Substring(0, 6),
                Title = $"[{GetContractTierLabel(cTier)}] Entrega de {itemName} → {destPlanet.Name}",
                Tier = cTier,
                Faction = destPlanet.ControllingFaction,
                OriginPlanetId = originPlanetId ?? "",
                TargetPlanetId = destPlanet.PlanetId,
                RequiredItemId = itemId,
                RequiredQuantity = qty,
                RewardGold = rewardSov,
                RewardCrystalDust = rewardDust,
                RewardReputation = rewardRep,
                RemainingDays = cTier == TradeContractTier.Sovereign ? 7 : 5
            };
        }

        public bool CompleteContract(string contractId, PlanetNode currentPlanet, InventorySystem inv, out string reason)
        {
            return CompleteContract(contractId, currentPlanet, inv, out _, out reason);
        }

        public bool CompleteContract(string contractId, PlanetNode currentPlanet, InventorySystem inv, out int crystalDustEarned, out string reason)
        {
            crystalDustEarned = 0;
            var c = ActiveContracts.Find(x => x.ContractId == contractId && !x.Completed);
            if (c == null)
            {
                reason = "Contrato não encontrado.";
                return false;
            }
            if (currentPlanet == null || currentPlanet.PlanetId != c.TargetPlanetId)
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
            crystalDustEarned = Math.Max(0, c.RewardCrystalDust);
            TotalCompletedContracts++;
            TotalTradeVolumeSovereigns = (int)Math.Min(int.MaxValue, (long)TotalTradeVolumeSovereigns + Math.Max(0, c.RewardGold));
            ModifyReputation(c.Faction, c.RewardReputation);

            string dustPart = crystalDustEarned > 0 ? $" · +{crystalDustEarned} Pó de Estrela" : "";
            reason = $"Contrato concluído! +{c.RewardGold:N0} SOB{dustPart} e +{c.RewardReputation} reputação com {GetFactionDisplayName(c.Faction)}.";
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
