using System;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>Camada HISTÓRICO / ÚNICO + Pets: nunca à venda, fora da sucata, sem descarte, sem preço de venda.</summary>
    public class HistoricalItemRulesTests
    {
        private static readonly string[] HistoricalSample =
        {
            "crystal_01_materia", "crystal_04_passado", "crystal_07_polaridade", "relic_cristal_genese_viva",
            DestinyCrystalGems.SwordOfDestinyItemId, "relic_dimensional_ring", "key_anel_dimensional", "key_memoria_intacta_anu",
            "key_vaelmora_chave_1_arvore", "key_vaelmora_chave_2_serpente", "key_vaelmora_chave_3_slime", "frag_01_materia", "frag_07_convergencia",
        };

        private static string[] PetIds => ItemCatalog.All.Where(d => d != null && d.EquipSlot == EquipmentSlot.Pet).Select(d => d.Id).ToArray();

        [Test]
        public void Catalog_MarksHistoricalItems_AndAllPetsAreProtected()
        {
            foreach (var cd in DestinyCrystalCatalog.All)
            {
                var c = ItemCatalog.Get(cd.CrystalId);
                Assert.IsNotNull(c, cd.CrystalId);
                Assert.IsTrue(c.IsHistorical && c.IsSellProtected && !c.CanSell && !c.CanDiscard, cd.CrystalId);
                Assert.AreEqual(0f, c.Weight, 0.0001f, cd.CrystalId);
            }
            foreach (var id in HistoricalSample)
            {
                var d = ItemCatalog.Get(id);
                Assert.IsNotNull(d, id);
                Assert.IsTrue(d.IsHistorical && d.IsSellProtected && !d.CanSell && !d.CanDiscard, id);
                Assert.AreEqual(0f, d.Weight, 0.0001f, id);
            }
            Assert.GreaterOrEqual(PetIds.Length, 4);
            CollectionAssert.IsSubsetOf(new[] { "pet_pug", "pet_roundrover", "pet_spacesgip" }, PetIds);
            foreach (var id in PetIds)
            {
                var d = ItemCatalog.Get(id);
                Assert.IsFalse(d.IsHistorical, "Pet mantém o próprio rótulo: " + id);
                Assert.IsTrue(d.IsSellProtected && !d.CanSell && !d.CanDiscard, id);
            }
            Assert.IsTrue(ItemCatalog.Get("gem_rubi_t1").CanSell);
            Assert.AreEqual("HISTÓRICO / ÚNICO", HistoricalItemRules.TierLabel(true));
            Assert.AreEqual("HISTORICAL / UNIQUE", HistoricalItemRules.TierLabel(false));
            Assert.AreEqual("HISTORISCH / EINZIGARTIG", HistoricalItemRules.TierLabel(PlanetDiscover.Core.GameLanguage.AL));
            Assert.AreEqual("Não pode ser vendido ou descartado", HistoricalItemRules.NoSellNote(true));
        }

        [Test]
        public void HistoricalSignatureColor_IsAstralRose_StrictlyDifferentFromOldTealAndNormalCyan()
        {
            Assert.AreEqual(1.00f, HistoricalItemRules.ColorR, 0.001f);
            Assert.AreEqual(0.47f, HistoricalItemRules.ColorG, 0.001f);
            Assert.AreEqual(0.78f, HistoricalItemRules.ColorB, 0.001f);
            Assert.AreEqual("#FF78C8", HistoricalItemRules.HexPrimary);

            var signature = new Color(HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB, 1f);
            var oldTeal = new Color(0.18f, 0.90f, 0.79f, 1f);
            var normalCyan = new Color(0.24f, 0.88f, 1.00f, 1f);

            Assert.AreNotEqual(oldTeal, signature, "Cor histórica não pode permanecer no antigo verde-azulado.");
            Assert.AreNotEqual(normalCyan, signature, "Cor histórica deve ser distinta do ciano comum.");

            float distOldTeal = Vector3.Distance(
                new Vector3(signature.r, signature.g, signature.b),
                new Vector3(oldTeal.r, oldTeal.g, oldTeal.b));
            float distNormalCyan = Vector3.Distance(
                new Vector3(signature.r, signature.g, signature.b),
                new Vector3(normalCyan.r, normalCyan.g, normalCyan.b));

            Assert.Greater(distOldTeal, 0.50f, "Cor assinatura deve se destacar fortemente do antigo teal.");
            Assert.Greater(distNormalCyan, 0.50f, "Cor assinatura deve se destacar fortemente do ciano comum.");
        }

        [Test]
        public void HistoricalItems_AddIntoZeroSlotZeroWeightInventory_IntoHistoricalStacksOnly()
        {
            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            var allHistoricalIds = HistoricalSample
                .Concat(DestinyCrystalCatalog.All.Select(c => c.CrystalId))
                .Concat(HistoricalItemRules.FixedHistoricalIds)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            foreach (var id in allHistoricalIds)
            {
                bool added = inv.TryAddItemWithReason(id, 1, out InventoryRejectReason reason);
                Assert.IsTrue(added, $"Item histórico '{id}' deve entrar com MaxSlots=0 e MaxWeight=0: {reason}");
                Assert.AreEqual(InventoryRejectReason.None, reason, id);
                Assert.AreEqual(1, inv.GetCount(id), id);
                Assert.AreEqual(1, inv.GetHistoricalCount(id), id);
                Assert.IsTrue(
                    inv.HistoricalStacks.Any(s => string.Equals(s.ItemId, id, StringComparison.OrdinalIgnoreCase) && s.Quantity == 1),
                    $"Item histórico '{id}' deve residir em HistoricalStacks.");
            }

            Assert.AreEqual(allHistoricalIds.Length, inv.HistoricalStacks.Count);
            Assert.AreEqual(0, inv.Stacks.Count, "Itens históricos não podem entrar em Stacks da mochila.");
            Assert.AreEqual(0, inv.GridPlacements.Count, "Itens históricos não podem ocupar GridPlacements.");
            Assert.AreEqual(0, inv.UsedGridCells, "Itens históricos devem ocupar 0 células da grade.");
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f, "Itens históricos devem somar 0 kg na mochila.");
        }

        private static InventorySystem BagWithProtectedAndJunk()
        {
            var inv = new InventorySystem { MaxWeight = 9999f };
            foreach (var id in HistoricalSample) inv.AddItem(id, 1);
            foreach (var id in PetIds) inv.AddItem(id, 1);
            inv.AddItem("gem_rubi_t1", 1);
            return inv;
        }

        [Test]
        public void Shop_SellBuyAndBuybackLists_NeverContainProtectedItems()
        {
            var inv = BagWithProtectedAndJunk();
            var shop = new KoorDwarfMerchantSystem();
            var sell = UniversalShopLogic.BuildRows(shop, inv, ShopModeTab.Sell, ShopCategoryFilter.All, ShopSortMode.Name, null);
            Assert.IsTrue(sell.Any(r => r.ItemId == "gem_rubi_t1"), "itens comuns seguem vendáveis");
            foreach (var r in sell) Assert.IsFalse(HistoricalItemRules.IsProtected(r.ItemId), "na lista de venda: " + r.ItemId);

            // Mesmo se alguém tentar estocar: AddStockEntry recusa e BuildRows filtra entradas injetadas.
            int before = shop.Stock.Count;
            shop.AddStockEntry("pet_pug");
            shop.AddStockEntry(DestinyCrystalGems.SwordOfDestinyItemId);
            Assert.AreEqual(before, shop.Stock.Count);
            shop.Stock.Add(new MerchantStockEntry { ItemId = "relic_cristal_genese_viva", DisplayName = "x", MaxStock = -1, RemainingStock = -1, NormalBasePrice = 10, MerchantUnitPrice = 10 });
            var buy = UniversalShopLogic.BuildRows(shop, inv, ShopModeTab.Buy, ShopCategoryFilter.All, ShopSortMode.Name, null);
            Assert.IsFalse(buy.Any(r => HistoricalItemRules.IsProtected(r.ItemId)));
            inv.Gold = 99999;
            Assert.IsFalse(shop.TryBuyItem(inv, "relic_cristal_genese_viva", 1, out _, out string bm));
            StringAssert.Contains("não está à venda", bm);
        }

        [Test]
        public void SellJunk_SellAndPlanetTrade_RejectProtectedItems()
        {
            var inv = BagWithProtectedAndJunk();
            var shop = new KoorDwarfMerchantSystem();
            foreach (var id in HistoricalSample.Concat(PetIds))
            {
                var d = ItemCatalog.Get(id);
                Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(d), "sucata: " + id);
                Assert.IsFalse(shop.TrySellItem(inv, id, 1, out int g, out string msg), "venda: " + id);
                Assert.AreEqual(0, g);
                StringAssert.Contains("não pode ser vendido", msg);
                Assert.AreEqual(0, NpcMerchantShop.ComputeSellValue(id), "sem preço de venda: " + id);
                Assert.AreEqual(1, inv.GetCount(id));
                Assert.AreEqual(0, ItemHoverComparisonEngine.BuildComparison(d, new CombatUnitState { UnitId = "h", Name = "H", Level = 10 }).SellPriceSovereigns, "tooltip sem preço: " + id);
            }
            UniversalShopLogic.TrySellAllJunk(shop, inv, out _, out _, out _);
            foreach (var id in HistoricalSample.Concat(PetIds)) Assert.AreEqual(1, inv.GetCount(id), "sucata não levou " + id);

            var session = new GameSession(5511);
            try
            {
                var planet = session.ActivePlanet;
                Assert.IsNotNull(planet);
                session.Inventory.AddItem("pet_pug", 1);
                session.Inventory.AddItem("relic_cristal_genese_viva", 1);
                Assert.AreEqual(0, session.Trade.GetSellPrice("pet_pug", ItemQuality.Normal, planet));
                Assert.IsFalse(session.Trade.SellToPlanet("pet_pug", ItemQuality.Normal, 1, planet, session.Inventory, out _));
                Assert.IsFalse(session.Trade.SellToPlanet("relic_cristal_genese_viva", ItemQuality.Normal, 1, planet, session.Inventory, out _));
                Assert.IsFalse(session.TrySellToKoorDwarf("relic_cristal_genese_viva").Ok);
                Assert.AreEqual(1, session.Inventory.GetCount("relic_cristal_genese_viva"));
            }
            finally { session.Dispose(); }
        }

        [Test]
        public void Discard_IsRejected_ForHistoricalAndPets()
        {
            var host = new GameObject("TestHistoricalDiscard");
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var session = new GameSession(5512);
                session.ConfigureNewGameHero("Kael", false);
                session.Inventory.MaxWeight = 9999f;
                foreach (var id in new[] { "relic_cristal_genese_viva", "crystal_02_chama_solar", "pet_spacesgip", "gem_rubi_t1" }) session.Inventory.AddItem(id, 1);
                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, null, null, null, session.PlayerSquad[0], session.Inventory, session.MedicalBackpack);
                foreach (var id in new[] { "relic_cristal_genese_viva", "crystal_02_chama_solar", "pet_spacesgip" })
                {
                    int before = session.Inventory.GetCount(id);
                    Assert.Greater(before, 0, id);
                    Assert.IsFalse(modal.DiscardInventoryItem(id, out string m), id);
                    Assert.AreEqual(before, session.Inventory.GetCount(id), m);
                }
                Assert.IsTrue(modal.DiscardInventoryItem("gem_rubi_t1", out _), "itens comuns seguem descartáveis");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void Load_RestoresGenesisCrystal_SoldByOldVersions()
        {
            var session = new GameSession(5513);
            try
            {
                var hero = session.PlayerSquad[0];
                Assert.IsTrue(GenesisRootsSkill.GrantFromBossDefeat(hero, session.Inventory));
                session.Inventory.RemoveItem(GenesisRootsSkill.RelicItemId, 1); // vendido numa versão antiga
                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);
                var restored = new GameSession(5513);
                try
                {
                    repo.DeserializeFromJson(restored, json);
                    Assert.AreEqual(1, restored.Inventory.GetCount(GenesisRootsSkill.RelicItemId));
                    Assert.AreEqual(0, restored.RestoreLostHistoricalItems(), "idempotente");
                }
                finally { restored.Dispose(); }
            }
            finally { session.Dispose(); }
        }
    }
}
