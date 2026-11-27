using System;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests
{
    public class InterplanetaryTradeAndSovereignsTests
    {
        [Test]
        public void ElevenPlanets_GenerateProfitableInterplanetaryRoutes_AndUnify25PercentRule()
        {
            var galaxy = new StarGalaxySystem(7742);
            var trade = new TradeDiplomacyEngine();

            Assert.AreEqual(11, galaxy.Planets.Count, "Setor oficial deve conter os 11 planetas.");

            var routes = trade.GetBestTradeRoutes(galaxy, null, 20);
            Assert.GreaterOrEqual(routes.Count, 8, "Os 11 planetas devem gerar múltiplas rotas comerciais lucrativas.");
            foreach (var r in routes)
            {
                Assert.Greater(r.SellPriceSovereigns, r.BuyPriceSovereigns, $"Rota {r.ItemId} ({r.OriginPlanetId}->{r.DestinationPlanetId}) deve gerar lucro.");
                Assert.Greater(r.NetProfitPerUnit, 0);
                Assert.Greater(r.RoiPercent, 0f);
            }

            // Equipamento comum (não-commodity) sem demanda planetária segue regra global 25% (NpcMerchantShop)
            var terra = galaxy.GetPlanet("planet_terra_verde");
            var eqDef = ItemCatalog.Get("eq_t1_hv_armor");
            if (eqDef != null)
            {
                int expected25 = NpcMerchantShop.ComputeSellValue(eqDef.BasePrice);
                Assert.AreEqual(expected25, trade.GetSellPrice(eqDef.Id, ItemQuality.Normal, terra));
            }
        }

        [Test]
        public void DiplomacyTiers_TradePacts_AndMessagesUseSoberanosExclusively()
        {
            var galaxy = new StarGalaxySystem(7742);
            var trade = new TradeDiplomacyEngine();
            var inv = new InventorySystem { Gold = 2000 };
            var oceania = galaxy.GetPlanet("planet_oceania");

            // Hostil bloqueia compra
            trade.ModifyReputation(oceania.ControllingFaction, -70);
            Assert.AreEqual(DiplomaticTier.Hostile, trade.GetDiplomaticTier(oceania.ControllingFaction));
            Assert.IsFalse(trade.BuyFromPlanet("crop_moonwheat", 1, oceania, inv, false, out string hostileMsg));
            Assert.IsFalse(hostileMsg.Contains("Ouro"));

            // Sobe para Amigável (25+) e assina Pacto Comercial
            trade.ModifyReputation(oceania.ControllingFaction, 95); // -> +35 (Friendly)
            Assert.AreEqual(DiplomaticTier.Friendly, trade.GetDiplomaticTier(oceania.ControllingFaction));
            int priceBeforePact = trade.GetBuyPrice("crop_moonwheat", oceania);

            Assert.IsTrue(trade.SignTradePact(oceania.ControllingFaction, inv, out string pactMsg));
            Assert.IsTrue(trade.HasTradePact(oceania.ControllingFaction));
            Assert.IsFalse(pactMsg.Contains("Ouro"));

            int priceAfterPact = trade.GetBuyPrice("crop_moonwheat", oceania);
            Assert.LessOrEqual(priceAfterPact, priceBeforePact, "Pacto Comercial deve reduzir o preço de compra.");

            Assert.IsTrue(trade.BuyFromPlanet("crop_moonwheat", 2, oceania, inv, false, out string buyMsg));
            Assert.IsTrue(buyMsg.Contains("Soberanos"), $"Mensagem de compra deve usar Soberanos: {buyMsg}");
            Assert.IsFalse(buyMsg.Contains("Ouro"));

            Assert.AreEqual("Soberanos", LocalizationCatalog.Get("inventory.gold", GameLanguage.BR));
        }

        [Test]
        public void InterplanetaryContracts_RefreshBoard_AndAwardSovereignsAndCrystalDust()
        {
            var session = new GameSession(7742);
            int openBefore = session.Trade.ActiveContracts.FindAll(c => !c.Completed).Count;
            Assert.GreaterOrEqual(openBefore, 3, "Sessão inicial deve preencher o quadro de contratos interplanetários.");

            // Força um contrato para o planeta atual e entrega a carga
            var current = session.ActivePlanet;
            var contract = session.Trade.GenerateContractFor(current, new Random(123));
            session.Inventory.AddItem(contract.RequiredItemId, contract.RequiredQuantity);

            int sovBefore = session.Inventory.Gold;
            int dustBefore = session.CrystalDust;
            var res = session.TryCompleteInterplanetaryContract(contract.ContractId);

            Assert.IsTrue(res.Ok, res.Message);
            Assert.IsTrue(res.Message.Contains("Soberanos"), $"Mensagem de contrato deve usar Soberanos: {res.Message}");
            Assert.IsFalse(res.Message.Contains("Ouro"));
            Assert.Greater(session.Inventory.Gold, sovBefore);
            Assert.GreaterOrEqual(session.CrystalDust, dustBefore + contract.RewardCrystalDust);
            Assert.AreEqual(1, session.Trade.TotalCompletedContracts);
        }
    }
}
