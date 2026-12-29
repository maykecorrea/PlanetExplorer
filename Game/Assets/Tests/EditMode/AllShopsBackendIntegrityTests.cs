using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class AllShopsBackendIntegrityTests
    {
        [Test]
        public void AureaNexoBotica_AllNineItemsExist_MatchItemCatalogNames_AndNoArbitrage()
        {
            var offers = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            Assert.IsNotNull(offers);
            Assert.AreEqual(9, offers.Count, "A Botica Cosmica deve listar exatamente 9 itens.");

            var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                Assert.IsNotNull(offer);
                Assert.IsTrue(seenIds.Add(offer.ItemId), $"ItemId duplicado na Botica: {offer.ItemId}");
                Assert.Greater(offer.PriceSob, 0, $"Preco invalido para {offer.ItemId}");

                var def = ItemCatalog.Get(offer.ItemId);
                Assert.IsNotNull(def, $"Item da Botica ausente no ItemCatalog: {offer.ItemId}");
                Assert.AreEqual(def.Name, offer.DisplayNamePt, $"Nome PT da Botica diverge do ItemCatalog para {offer.ItemId}");

                int sellBack = NpcMerchantShop.ComputeSellValue(def.BasePrice);
                Assert.LessOrEqual(sellBack, offer.PriceSob, $"Arbitragem detectada em {offer.ItemId}: compra {offer.PriceSob} < revenda {sellBack}");
            }
        }

        [Test]
        public void AureaNexoBotica_BuffPotions_Have15MinuteDurationInRulesCatalogAndBuffSystem()
        {
            var offers = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            string[] timedIds = { "pot_crystal_luck", "pot_xp_boost" };

            for (int i = 0; i < timedIds.Length; i++)
            {
                string id = timedIds[i];
                var offer = offers.Find(o => string.Equals(o.ItemId, id, StringComparison.OrdinalIgnoreCase));
                Assert.IsNotNull(offer, $"Oferta ausente na Botica: {id}");
                StringAssert.Contains("15 min", offer.BenefitNotePt, $"BenefitNotePt de {id} deve informar 15 min.");
                Assert.IsFalse(offer.BenefitNotePt.Contains("10 min"), $"BenefitNotePt de {id} nao deve manter 10 min obsoleto.");

                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item ausente no ItemCatalog: {id}");
                StringAssert.Contains("15 min", def.Description, $"Descricao no ItemCatalog de {id} deve informar 15 min.");

                var buffDef = PotionBuffSystem.Get(id);
                Assert.IsNotNull(buffDef, $"Definicao ausente no PotionBuffSystem: {id}");
                Assert.AreEqual(900f, buffDef.DurationSeconds, 0.01f, $"Duracao de {id} deve ser 900s (15 min).");
            }
        }

        [Test]
        public void AureaNexoBotica_BuyingAllNineItems_AddsEveryItemToInventoryAndDeductsExactPrice()
        {
            var offers = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            var inv = new InventorySystem { Gold = 10000, MaxSlots = 48, MaxWeight = 200f };
            int expectedGold = inv.Gold;

            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                Assert.GreaterOrEqual(inv.Gold, offer.PriceSob);
                bool added = inv.TryAddItemWithReason(offer.ItemId, 1, out var reason);
                Assert.IsTrue(added, $"Falha ao adicionar item da Botica {offer.ItemId}: {reason}");
                Assert.AreEqual(InventoryRejectReason.None, reason);
                inv.Gold -= offer.PriceSob;
                expectedGold -= offer.PriceSob;

                Assert.AreEqual(1, inv.GetCount(offer.ItemId), $"Item comprado na Botica nao encontrado na mochila: {offer.ItemId}");
            }

            Assert.AreEqual(expectedGold, inv.Gold);
            Assert.AreEqual(offers.Count, inv.Stacks.Count);
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count);
        }

        [Test]
        public void AureaNexoPrismaticExchange_AllSevenCommoditiesExist_AndMatchItemCatalogNames()
        {
            var quotes = AureaNexoHubRules.BuildExchangeQuotes(new StarGalaxySystem(7742), 1);
            Assert.IsNotNull(quotes);
            Assert.AreEqual(7, quotes.Count, "A Bolsa Prismatica deve listar exatamente 7 commodities.");

            for (int i = 0; i < quotes.Count; i++)
            {
                var q = quotes[i];
                Assert.IsNotNull(q);
                var def = ItemCatalog.Get(q.ItemId);
                Assert.IsNotNull(def, $"Commodity ausente no ItemCatalog: {q.ItemId}");
                Assert.AreEqual(def.Name, q.DisplayNamePt, $"Nome PT da Bolsa diverge do ItemCatalog para {q.ItemId}");
                Assert.Greater(q.BuyPriceSob, q.SellPriceSob, $"Spread invalido para {q.ItemId}");
            }
        }

        [Test]
        public void KoorDwarfMerchant_RejectsZeroAndNegativeQuantity_AcrossBuySellAndBuyback()
        {
            var shop = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { Gold = 5000, MaxSlots = 48, MaxWeight = 200f };
            Assert.IsTrue(inv.AddItem("ore_iron", 3));
            Assert.IsTrue(shop.TrySellItem(inv, "ore_iron", 1, out _, out _));
            Assert.AreEqual(1, shop.BuybackItems.Count);
            int goldBaseline = inv.Gold;
            int bbQtyBaseline = shop.BuybackItems[0].Quantity;

            int[] badQuantities = { 0, -3 };
            for (int i = 0; i < badQuantities.Length; i++)
            {
                int q = badQuantities[i];
                Assert.IsFalse(shop.TryBuyItem(inv, "pot_heal", q, out int buyCost, out _), $"TryBuyItem deveria rejeitar qty={q}");
                Assert.AreEqual(0, buyCost);
                Assert.IsFalse(shop.TrySellItem(inv, "ore_iron", q, out int sellGain, out _), $"TrySellItem deveria rejeitar qty={q}");
                Assert.AreEqual(0, sellGain);
                Assert.IsFalse(shop.TryBuybackItem(inv, 0, q, out int bbCost, out _), $"TryBuybackItem deveria rejeitar qty={q}");
                Assert.AreEqual(0, bbCost);
            }

            Assert.AreEqual(goldBaseline, inv.Gold);
            Assert.AreEqual(2, inv.GetCount("ore_iron"));
            Assert.AreEqual(bbQtyBaseline, shop.BuybackItems[0].Quantity);
        }

        [Test]
        public void KoorDwarfMerchant_RejectsIntMaxValueOverflow_WithoutWrappingGoldNegative()
        {
            var shop = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { Gold = 5000, InfiniteBackpack = true };
            Assert.IsTrue(inv.AddItem("ore_iron", 2));
            int baselineGold = inv.Gold;

            Assert.IsFalse(shop.TryBuyItem(inv, "pot_heal", int.MaxValue, out int buyCost, out _));
            Assert.AreEqual(0, buyCost);
            Assert.AreEqual(baselineGold, inv.Gold);
            Assert.AreEqual(0, inv.GetCount("pot_heal"));

            Assert.IsFalse(shop.TrySellItem(inv, "ore_iron", int.MaxValue, out int sellGain, out _));
            Assert.AreEqual(0, sellGain);
            Assert.AreEqual(baselineGold, inv.Gold);
            Assert.AreEqual(2, inv.GetCount("ore_iron"));

            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "pot_heal",
                DisplayName = "Pocao Teste",
                Quantity = int.MaxValue,
                SoldUnitSovereigns = 10,
                BuybackUnitSovereigns = 100,
                Quality = ItemQuality.Normal
            });
            Assert.IsFalse(shop.TryBuybackItem(inv, 0, int.MaxValue, out int bbCost, out _));
            Assert.AreEqual(0, bbCost);
            Assert.AreEqual(baselineGold, inv.Gold);
            Assert.AreEqual(1, shop.BuybackItems.Count);
            Assert.AreEqual(int.MaxValue, shop.BuybackItems[0].Quantity);
        }

        [Test]
        public void KoorDwarfMerchant_RejectsBuybackWithNonPositiveUnitPrice()
        {
            var shop = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { Gold = 500, MaxSlots = 48, MaxWeight = 200f };
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "pot_heal",
                DisplayName = "Zero Price",
                Quantity = 2,
                SoldUnitSovereigns = 0,
                BuybackUnitSovereigns = 0,
                Quality = ItemQuality.Normal
            });
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "pot_mana",
                DisplayName = "Negative Price",
                Quantity = 2,
                SoldUnitSovereigns = -10,
                BuybackUnitSovereigns = -10,
                Quality = ItemQuality.Normal
            });

            Assert.IsFalse(shop.TryBuybackItem(inv, 0, 1, out int cost0, out _));
            Assert.AreEqual(0, cost0);
            Assert.IsFalse(shop.TryBuybackItem(inv, 1, 1, out int cost1, out _));
            Assert.AreEqual(0, cost1);

            Assert.AreEqual(500, inv.Gold);
            Assert.AreEqual(0, inv.GetCount("pot_heal"));
            Assert.AreEqual(0, inv.GetCount("pot_mana"));
            Assert.AreEqual(2, shop.BuybackItems.Count);
        }

        [Test]
        public void KoorDwarfMerchant_SellThenBuyback_PreservesItemQualityAndSeparatesEntries()
        {
            var shop = new KoorDwarfMerchantSystem();
            var inv = new InventorySystem { Gold = 1000, MaxSlots = 48, MaxWeight = 200f };

            Assert.IsTrue(inv.AddItem("ore_iron", 1, ItemQuality.Normal));
            Assert.IsTrue(inv.AddItem("ore_iron", 1, ItemQuality.Cosmic));

            Assert.IsTrue(shop.TrySellItem(inv, "ore_iron", 1, out _, out _));
            Assert.IsTrue(shop.TrySellItem(inv, "ore_iron", 1, out _, out _));

            Assert.AreEqual(0, inv.GetCount("ore_iron"));
            Assert.AreEqual(2, shop.BuybackItems.Count, "Qualidades distintas nao devem se fundir no Buy Back.");

            int normalIdx = shop.BuybackItems.FindIndex(b => b.Quality == ItemQuality.Normal);
            int cosmicIdx = shop.BuybackItems.FindIndex(b => b.Quality == ItemQuality.Cosmic);
            Assert.GreaterOrEqual(normalIdx, 0);
            Assert.GreaterOrEqual(cosmicIdx, 0);
            Assert.AreNotEqual(normalIdx, cosmicIdx);

            // Recompra do indice maior primeiro para nao deslocar o indice restante
            int first = Math.Max(normalIdx, cosmicIdx);
            int second = Math.Min(normalIdx, cosmicIdx);
            Assert.IsTrue(shop.TryBuybackItem(inv, first, 1, out _, out _));
            Assert.IsTrue(shop.TryBuybackItem(inv, second, 1, out _, out _));

            Assert.AreEqual(1, inv.GetCount("ore_iron", ItemQuality.Normal));
            Assert.AreEqual(1, inv.GetCount("ore_iron", ItemQuality.Cosmic));
            Assert.AreEqual(0, shop.BuybackItems.Count);
        }

        [Test]
        public void KoorDwarfMerchant_MatchesIdsCaseInsensitively_AndRejectsUnknownCatalogItems()
        {
            var shop = new KoorDwarfMerchantSystem();
            var lowerEntry = shop.GetEntry("pot_heal");
            Assert.IsNotNull(lowerEntry);
            Assert.AreSame(lowerEntry, shop.GetEntry("POT_HEAL"));
            Assert.AreSame(lowerEntry, shop.GetEntry("Pot_Heal"));
            Assert.AreEqual(shop.GetRemainingStock("pot_heal"), shop.GetRemainingStock("POT_HEAL"));
            Assert.AreEqual(shop.GetBuyPrice("pot_heal"), shop.GetBuyPrice("POT_HEAL"));

            int stockCountBefore = shop.Stock.Count;
            shop.AddStockEntry("nonexistent_stub_item_xyz", 5);
            Assert.AreEqual(stockCountBefore, shop.Stock.Count, "AddStockEntry nao deve fabricar itens ausentes no ItemCatalog.");

            var inv = new InventorySystem { Gold = 5000, MaxSlots = 48, MaxWeight = 200f };
            Assert.IsFalse(shop.TryBuyItem(inv, "nonexistent_stub_item_xyz", 1, out int cost, out _));
            Assert.AreEqual(0, cost);
            Assert.AreEqual(5000, inv.Gold);

            // Verifica merge case-insensitive no Buy Back ao vender o mesmo item com mesma qualidade e preco
            var ironDef = ItemCatalog.Get("ore_iron");
            Assert.IsNotNull(ironDef);
            int sellUnit = NpcMerchantShop.ComputeSellValue(ironDef.BasePrice);
            int bbUnit = NpcMerchantShop.ComputeBuybackUnitPrice(sellUnit);
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "ORE_IRON",
                DisplayName = ironDef.Name,
                Quantity = 1,
                SoldUnitSovereigns = sellUnit,
                BuybackUnitSovereigns = bbUnit,
                Quality = ItemQuality.Normal
            });
            Assert.IsTrue(inv.AddItem("ore_iron", 1, ItemQuality.Normal));
            Assert.IsTrue(shop.TrySellItem(inv, "ore_iron", 1, out _, out _));
            Assert.AreEqual(1, shop.BuybackItems.Count);
            Assert.AreEqual(2, shop.BuybackItems[0].Quantity);
        }

        [Test]
        public void InventorySystem_MultiStackMerge_KeepsStacksAndGridPlacementsSynchronizedOneToOne()
        {
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 200f };
            // Cria dois stacks parciais de pot_mana (MaxStack=20) separados por outro item
            inv.Stacks.Add(new ItemStack { ItemId = "pot_mana", Quality = ItemQuality.Normal, Quantity = 12 });
            inv.Stacks.Add(new ItemStack { ItemId = "ore_iron", Quality = ItemQuality.Normal, Quantity = 4 });
            inv.Stacks.Add(new ItemStack { ItemId = "pot_mana", Quality = ItemQuality.Normal, Quantity = 10 });
            inv.EnsureGridSynchronized();

            // Adiciona 25: preenche +8 no stack 0 (->20), +10 no stack 2 (->20) e cria novo stack com 7
            Assert.IsTrue(inv.TryAddItemWithReason("pot_mana", 25, out var reason));
            Assert.AreEqual(InventoryRejectReason.None, reason);

            Assert.AreEqual(47, inv.GetCount("pot_mana"));
            Assert.AreEqual(4, inv.GetCount("ore_iron"));
            AssertStacksAndGridInSync(inv);

            // Remocao seguida de novo merge deve continuar 1:1 sem sobreposicao
            Assert.IsTrue(inv.RemoveItem("pot_mana", 12));
            Assert.IsTrue(inv.TryAddItemWithReason("pot_mana", 9, out reason));
            Assert.AreEqual(InventoryRejectReason.None, reason);
            Assert.AreEqual(44, inv.GetCount("pot_mana"));
            AssertStacksAndGridInSync(inv);

            // Idempotencia de EnsureGridSynchronized
            int beforeCount = inv.GridPlacements.Count;
            inv.EnsureGridSynchronized();
            Assert.AreEqual(beforeCount, inv.GridPlacements.Count);
            AssertStacksAndGridInSync(inv);
        }

        [Test]
        public void InventorySystem_ZeroOrNegativeMaxStack_ClampsToOne()
        {
            var def = ItemCatalog.Get("drop_slime");
            Assert.IsNotNull(def);
            int originalMaxStack = def.MaxStack;
            try
            {
                int[] badMaxStacks = { 0, -5 };
                for (int t = 0; t < badMaxStacks.Length; t++)
                {
                    def.MaxStack = badMaxStacks[t];
                    var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 200f };
                    Assert.IsTrue(inv.TryAddItemWithReason("drop_slime", 3, out var reason), $"Falhou com MaxStack={badMaxStacks[t]}");
                    Assert.AreEqual(InventoryRejectReason.None, reason);
                    Assert.AreEqual(3, inv.GetCount("drop_slime"));
                    Assert.AreEqual(3, inv.Stacks.Count, $"MaxStack={badMaxStacks[t]} deve ser clampado para 1 (3 pilhas separadas).");
                    for (int i = 0; i < inv.Stacks.Count; i++)
                        Assert.AreEqual(1, inv.Stacks[i].Quantity);
                    AssertStacksAndGridInSync(inv);
                }
            }
            finally
            {
                def.MaxStack = originalMaxStack;
            }
        }

        [Test]
        public void InventorySystem_RejectsOverflowCleanly_WithoutLosingExistingItems()
        {
            // Caso 1: Excesso de peso
            var lightInv = new InventorySystem { MaxSlots = 48, MaxWeight = 1.0f };
            Assert.IsTrue(lightInv.TryAddItemWithReason("ore_iron", 2, out _)); // 0.80 kg
            Assert.IsFalse(lightInv.TryAddItemWithReason("ore_iron", 1, out var weightReason));
            Assert.AreEqual(InventoryRejectReason.WeightExceeded, weightReason);
            Assert.AreEqual(2, lightInv.GetCount("ore_iron"));
            AssertStacksAndGridInSync(lightInv);

            // Caso 2: Grade / slots cheios
            var smallInv = new InventorySystem { MaxSlots = 2, MaxWeight = 500f };
            Assert.IsTrue(smallInv.TryAddItemWithReason("ore_iron", 99, out _));
            Assert.IsTrue(smallInv.TryAddItemWithReason("drop_slime", 99, out _));
            Assert.IsFalse(smallInv.TryAddItemWithReason("ore_crystal", 1, out var slotReason));
            Assert.AreEqual(InventoryRejectReason.GridFull, slotReason);
            Assert.AreEqual(99, smallInv.GetCount("ore_iron"));
            Assert.AreEqual(99, smallInv.GetCount("drop_slime"));
            Assert.AreEqual(0, smallInv.GetCount("ore_crystal"));
            AssertStacksAndGridInSync(smallInv);

            // Caso 3: Quantidade int.MaxValue com mochila infinita nao deve perder itens nem travar saldo
            var infInv = new InventorySystem { InfiniteBackpack = true };
            Assert.IsTrue(infInv.TryAddItemWithReason("ore_iron", 5, out _));
            infInv.OverflowMailbox.Add(new ItemStack { ItemId = "ore_iron", Quality = ItemQuality.Normal, Quantity = int.MaxValue });
            infInv.OverflowMailbox.Add(new ItemStack { ItemId = "ore_iron", Quality = ItemQuality.Normal, Quantity = 10 });
            Assert.AreEqual(int.MaxValue, infInv.GetOverflowQuantity("ore_iron"), "GetOverflowQuantity deve saturar em int.MaxValue sem wrap negativo.");
            Assert.AreEqual(5, infInv.GetCount("ore_iron"));

            // Caso 4: Overflow com int.MaxValue em mochila finita (peso excedido) sem perder itens
            Assert.IsFalse(smallInv.TryAddItemWithReason("ore_crystal", int.MaxValue, out var hugeWeightReason));
            Assert.AreEqual(InventoryRejectReason.WeightExceeded, hugeWeightReason);
            Assert.AreEqual(99, smallInv.GetCount("ore_iron"));
            Assert.AreEqual(99, smallInv.GetCount("drop_slime"));
            AssertStacksAndGridInSync(smallInv);

            // Caso 5: Overflow de stacksNeeded (int.MaxValue com peso livre ilimitado e slots limitados)
            var slotOnlyInv = new InventorySystem { MaxSlots = 2, MaxWeight = float.MaxValue };
            Assert.IsTrue(slotOnlyInv.TryAddItemWithReason("ore_iron", 99, out _));
            Assert.IsTrue(slotOnlyInv.TryAddItemWithReason("drop_slime", 99, out _));
            Assert.IsFalse(slotOnlyInv.TryAddItemWithReason("ore_crystal", int.MaxValue, out var hugeSlotReason));
            Assert.AreEqual(InventoryRejectReason.GridFull, hugeSlotReason);
            Assert.AreEqual(99, slotOnlyInv.GetCount("ore_iron"));
            Assert.AreEqual(99, slotOnlyInv.GetCount("drop_slime"));
            AssertStacksAndGridInSync(slotOnlyInv);
        }

        [Test]
        public void UniversalShopLogic_IsQuickSellJunk_RejectsUnsellableAndHighRarityEvenWithJunkSubstrings()
        {
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(null));

            EquipmentRarityTier[] protectedRarities =
            {
                EquipmentRarityTier.Rare,
                EquipmentRarityTier.Epic,
                EquipmentRarityTier.Legendary,
                EquipmentRarityTier.UltraLegendary,
                EquipmentRarityTier.Unique,
                EquipmentRarityTier.BossUnique
            };
            string[] junkSubstrings = { "scrap", "sucata", "junk", "fragment", "shard" };

            for (int i = 0; i < protectedRarities.Length; i++)
            {
                string id = $"drop_{junkSubstrings[i % junkSubstrings.Length]}_protected_{i}";
                var def = new ItemDefinition
                {
                    Id = id,
                    Name = "Protected " + i,
                    Category = ItemCategory.MonsterDrop,
                    RarityTier = protectedRarities[i],
                    BasePrice = 100
                };
                Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(def), $"Raridade {protectedRarities[i]} com substring de sucata nao deve ser vendida como lixo.");
            }

            var storyBoundScrap = new ItemDefinition
            {
                Id = "drop_scrap_story_item",
                Name = "Story Scrap",
                Category = ItemCategory.MonsterDrop,
                RarityTier = EquipmentRarityTier.Normal,
                IsStoryBound = true,
                BasePrice = 10
            };
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(storyBoundScrap));

            var backpackJunk = new ItemDefinition
            {
                Id = "eq_junk_backpack_test",
                Name = "Backpack Junk",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Backpack,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 10
            };
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(backpackJunk));

            var normalScrap = new ItemDefinition
            {
                Id = "drop_scrap_common_test",
                Name = "Common Scrap",
                Category = ItemCategory.MonsterDrop,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 20
            };
            Assert.IsTrue(UniversalShopLogic.IsQuickSellJunk(normalScrap));
        }

        [Test]
        public void UniversalShopLogic_ComputeMaxActionQuantity_ReturnsZeroWhenUnaffordableOrNoFit_AndAllowsBuybackOver99()
        {
            var ironDef = ItemCatalog.Get("ore_iron");
            Assert.IsNotNull(ironDef);

            Assert.AreEqual(0, UniversalShopLogic.ComputeMaxActionQuantity(null, new InventorySystem()));

            var buyRow = new UniversalShopRowModel
            {
                Mode = ShopModeTab.Buy,
                ItemId = ironDef.Id,
                Definition = ironDef,
                EffectiveUnitPrice = 50,
                MaxStock = 10,
                AvailableQuantity = 10
            };

            // Sem ouro suficiente
            var poorInv = new InventorySystem { Gold = 49, MaxSlots = 48, MaxWeight = 200f };
            Assert.AreEqual(0, UniversalShopLogic.ComputeMaxActionQuantity(buyRow, poorInv));

            // Estoque esgotado
            var emptyStockRow = new UniversalShopRowModel
            {
                Mode = ShopModeTab.Buy,
                ItemId = ironDef.Id,
                Definition = ironDef,
                EffectiveUnitPrice = 50,
                MaxStock = 10,
                AvailableQuantity = 0
            };
            var richInv = new InventorySystem { Gold = 100000, MaxSlots = 48, MaxWeight = 200f };
            Assert.AreEqual(0, UniversalShopLogic.ComputeMaxActionQuantity(emptyStockRow, richInv));

            // Sem peso livre
            var heavyInv = new InventorySystem { Gold = 100000, MaxSlots = 48, MaxWeight = 0.1f };
            Assert.AreEqual(0, UniversalShopLogic.ComputeMaxActionQuantity(buyRow, heavyInv));

            // Sem slots livres e sem espaco de merge
            var fullSlotInv = new InventorySystem { Gold = 100000, MaxSlots = 1, MaxWeight = 200f };
            Assert.IsTrue(fullSlotInv.AddItem("drop_slime", 1));
            Assert.AreEqual(0, UniversalShopLogic.ComputeMaxActionQuantity(buyRow, fullSlotInv));

            // Buy Back com quantidade > 99 nao pode ser truncado para 99
            var bbRow = new UniversalShopRowModel
            {
                Mode = ShopModeTab.BuyBack,
                ItemId = ironDef.Id,
                Definition = ironDef,
                EffectiveUnitPrice = 10,
                MaxStock = 150,
                AvailableQuantity = 150
            };
            var infInv = new InventorySystem { Gold = 100000, InfiniteBackpack = true };
            Assert.AreEqual(150, UniversalShopLogic.ComputeMaxActionQuantity(bbRow, infInv));
        }

        [Test]
        public void UniversalShopLogic_BuildRowsBuyBack_SkipsUnknownCatalogItems()
        {
            var shop = new KoorDwarfMerchantSystem();
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "nonexistent_stub_item_xyz",
                DisplayName = "Fantasma",
                Quantity = 3,
                SoldUnitSovereigns = 10,
                BuybackUnitSovereigns = 11,
                Quality = ItemQuality.Normal
            });
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "ore_iron",
                DisplayName = "Minerio de Ferro",
                Quantity = 2,
                SoldUnitSovereigns = 10,
                BuybackUnitSovereigns = 11,
                Quality = ItemQuality.Normal
            });

            var rows = UniversalShopLogic.BuildRows(
                shop,
                new InventorySystem(),
                ShopModeTab.BuyBack,
                ShopCategoryFilter.All,
                ShopSortMode.Name,
                string.Empty);

            Assert.AreEqual(1, rows.Count);
            Assert.AreEqual("ore_iron", rows[0].ItemId);
        }

        [Test]
        public void LivestockSystem_NullSafe_NoGoldDeductOnFailure_AndSuccessAddsAnimal()
        {
            var barn = new LivestockSystem();
            Assert.IsFalse(barn.BuyAnimal(AnimalSpecies.CrystalHen, "Luna", null, 1, out _));
            Assert.AreEqual(0, barn.Animals.Count);

            int henCost = LivestockSystem.BuyCostFor(AnimalSpecies.CrystalHen);
            var poorInv = new InventorySystem { Gold = henCost - 1 };
            Assert.IsFalse(barn.BuyAnimal(AnimalSpecies.CrystalHen, "Luna", poorInv, 1, out _));
            Assert.AreEqual(henCost - 1, poorInv.Gold);
            Assert.AreEqual(0, barn.Animals.Count);

            var richInv = new InventorySystem { Gold = 5000 };
            // barnLevel=0 => MaxCapacity=2
            Assert.IsTrue(barn.BuyAnimal(AnimalSpecies.CrystalHen, "A", richInv, 0, out _));
            Assert.AreEqual(5000 - henCost, richInv.Gold);
            Assert.IsTrue(barn.BuyAnimal(AnimalSpecies.CrystalHen, "B", richInv, 0, out _));
            int afterTwo = richInv.Gold;

            Assert.IsFalse(barn.BuyAnimal(AnimalSpecies.Moowarp, "C", richInv, 0, out _));
            Assert.AreEqual(afterTwo, richInv.Gold);
            Assert.AreEqual(2, barn.Animals.Count);
        }

        [Test]
        public void TradeDiplomacyEngine_NullSafe_OverflowSafe_AndNoGoldChangeOnFailure()
        {
            var galaxy = new StarGalaxySystem(7742);
            var trade = new TradeDiplomacyEngine();
            var terra = galaxy.GetPlanet("planet_terra_verde");
            Assert.IsNotNull(terra);

            Assert.IsFalse(trade.OfferDiplomaticGift(FactionId.TerranUnion, 100, null, out _));
            Assert.IsFalse(trade.SignTradePact(FactionId.TerranUnion, null, out _));

            // Compra com overflow de quantidade
            var inv = new InventorySystem { Gold = 5000, MaxSlots = 48, MaxWeight = 200f };
            Assert.IsFalse(trade.BuyFromPlanet("crop_moonwheat", int.MaxValue, terra, inv, false, out _));
            Assert.AreEqual(5000, inv.Gold);

            // Compra sem capacidade de peso nao desconta ouro para item comum da mochila (ore_iron = 0.40f > 0.05f)
            var tightInv = new InventorySystem { Gold = 5000, MaxSlots = 48, MaxWeight = 0.05f };
            Assert.IsFalse(trade.BuyFromPlanet("ore_iron", 1, terra, tightInv, false, out _));
            Assert.AreEqual(5000, tightInv.Gold);
            Assert.AreEqual(0, tightInv.GetCount("ore_iron"));

            // Item da Fazenda (crop_moonwheat) roteia para FarmStacks com 0 kg de impacto na mochila mesmo com MaxWeight apertado
            int expectedMoonwheatCost = trade.GetBuyPrice("crop_moonwheat", terra, false);
            Assert.IsTrue(trade.BuyFromPlanet("crop_moonwheat", 1, terra, tightInv, false, out _));
            Assert.AreEqual(5000 - expectedMoonwheatCost, tightInv.Gold);
            Assert.AreEqual(1, tightInv.GetFarmCount("crop_moonwheat"));
            Assert.AreEqual(1, tightInv.GetCount("crop_moonwheat"));
            Assert.AreEqual(1, tightInv.FarmStacks.Count);
            Assert.AreEqual(0, tightInv.Stacks.Count);
            Assert.AreEqual(0f, tightInv.CurrentWeight, 0.0001f);

            // Venda com qualidade ausente e com int.MaxValue nao credita ouro
            Assert.IsTrue(inv.AddItem("ore_iron", 1, ItemQuality.Normal));
            Assert.IsFalse(trade.SellToPlanet("ore_iron", ItemQuality.Cosmic, 1, terra, inv, out _));
            Assert.AreEqual(5000, inv.Gold);
            Assert.AreEqual(1, inv.GetCount("ore_iron", ItemQuality.Normal));

            Assert.IsFalse(trade.SellToPlanet("ore_iron", ItemQuality.Normal, int.MaxValue, terra, inv, out _));
            Assert.AreEqual(5000, inv.Gold);
            Assert.AreEqual(1, inv.GetCount("ore_iron", ItemQuality.Normal));

            // Venda valida remove item e credita valor exato
            int expectedGain = trade.GetSellPrice("ore_iron", ItemQuality.Normal, terra);
            Assert.IsTrue(trade.SellToPlanet("ore_iron", ItemQuality.Normal, 1, terra, inv, out _));
            Assert.AreEqual(5000 + expectedGain, inv.Gold);
            Assert.AreEqual(0, inv.GetCount("ore_iron"));
        }

        [Test]
        public void KitchenCookingSystem_BuyPantryIngredient_NullSafe_NoGoldDeductOnFullInv_AndOverflowSafe()
        {
            var offers = KitchenCookingSystem.GetPantryOffers();
            Assert.IsNotNull(offers);
            Assert.Greater(offers.Count, 0);
            var offer = offers[0];

            Assert.IsFalse(KitchenCookingSystem.BuyPantryIngredient(offer.ItemId, 1, null, out _));

            // Sem espaco/peso nao pode descontar ouro
            var fullInv = new InventorySystem { Gold = 5000, MaxSlots = 48, MaxWeight = 0.01f };
            Assert.IsFalse(KitchenCookingSystem.BuyPantryIngredient(offer.ItemId, 1, fullInv, out _));
            Assert.AreEqual(5000, fullInv.Gold);
            Assert.AreEqual(0, fullInv.GetCount(offer.ItemId));

            // Quantidade int.MaxValue e clampada para 50 sem overflow
            var bigInv = new InventorySystem { Gold = 1000000, InfiniteBackpack = true };
            Assert.IsTrue(KitchenCookingSystem.BuyPantryIngredient(offer.ItemId, int.MaxValue, bigInv, out _));
            Assert.AreEqual(50, bigInv.GetCount(offer.ItemId));
            Assert.AreEqual(1000000 - (offer.UnitPriceSovereigns * 50), bigInv.Gold);

            // Custo total que ultrapassa int.MaxValue (via long guard) e rejeitado sem wrap negativo
            int originalPrice = offer.UnitPriceSovereigns;
            try
            {
                offer.UnitPriceSovereigns = (int.MaxValue / 2) + 100;
                var checkInv = new InventorySystem { Gold = 5000, InfiniteBackpack = true };
                Assert.IsFalse(KitchenCookingSystem.BuyPantryIngredient(offer.ItemId, 4, checkInv, out _));
                Assert.AreEqual(5000, checkInv.Gold);
                Assert.AreEqual(0, checkInv.GetCount(offer.ItemId));
            }
            finally
            {
                offer.UnitPriceSovereigns = originalPrice;
            }
        }

        [Test]
        public void UniversalShopLogic_BuildRows_PrefersLiveItemCatalogNameOverStaleSerializedDisplayName()
        {
            var ironDef = ItemCatalog.Get("ore_iron");
            var manaDef = ItemCatalog.Get("pot_mana");
            Assert.IsNotNull(ironDef);
            Assert.IsNotNull(manaDef);

            const string staleBuyName = "Nome Legado Obsoleto Buy";
            const string staleBuyBackName = "Nome Legado Obsoleto BuyBack";
            Assert.AreNotEqual(ironDef.Name, staleBuyName);
            Assert.AreNotEqual(manaDef.Name, staleBuyBackName);

            var shop = new NpcMerchantShop();
            shop.Stock.Add(new MerchantStockEntry
            {
                ItemId = "ore_iron",
                DisplayName = staleBuyName,
                MaxStock = 5,
                RemainingStock = 5,
                NormalBasePrice = ironDef.BasePrice,
                MerchantUnitPrice = ironDef.BasePrice
            });
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "pot_mana",
                DisplayName = staleBuyBackName,
                Quantity = 2,
                SoldUnitSovereigns = 10,
                BuybackUnitSovereigns = 11,
                Quality = ItemQuality.Normal
            });

            var buyRows = UniversalShopLogic.BuildRows(
                shop,
                new InventorySystem(),
                ShopModeTab.Buy,
                ShopCategoryFilter.All,
                ShopSortMode.Name,
                string.Empty);
            Assert.AreEqual(1, buyRows.Count);
            Assert.AreEqual(ironDef.Name, buyRows[0].DisplayName,
                "BuildRows(Buy) deve priorizar def.Name vivo do ItemCatalog sobre DisplayName serializado antigo.");

            var bbRows = UniversalShopLogic.BuildRows(
                shop,
                new InventorySystem(),
                ShopModeTab.BuyBack,
                ShopCategoryFilter.All,
                ShopSortMode.Name,
                string.Empty);
            Assert.AreEqual(1, bbRows.Count);
            Assert.AreEqual(manaDef.Name, bbRows[0].DisplayName,
                "BuildRows(BuyBack) deve priorizar def.Name vivo do ItemCatalog sobre DisplayName serializado antigo.");
        }

        [Test]
        public void ResourceMineSystem_AddResource_FullInventoryPreservesItemInOverflowMailbox()
        {
            var mine = new ResourceMineSystem();
            int metalsBefore = mine.Metals;
            int mineralsBefore = mine.Minerals;

            // Caso 1: Grade/slots cheios (com peso livre suficiente)
            var fullSlotInv = new InventorySystem { MaxSlots = 1, MaxWeight = 500f };
            Assert.IsTrue(fullSlotInv.AddItem("drop_slime", 1));
            mine.AddResource(PlanetResourceType.Metals, 3, fullSlotInv);

            Assert.AreEqual(metalsBefore + 3, mine.Metals, "ResourceMine.Metals deve continuar sendo incrementado.");
            Assert.AreEqual(0, fullSlotInv.GetCount("res_metals"), "Item nao deve entrar na mochila cheia.");
            Assert.AreEqual(3, fullSlotInv.GetOverflowQuantity("res_metals"),
                "Com slots cheios, AddResource deve preservar o item em inv.OverflowMailbox em vez de descartar.");
            AssertStacksAndGridInSync(fullSlotInv);

            // Caso 2: Limite de peso excedido
            var lightInv = new InventorySystem { MaxSlots = 48, MaxWeight = 0.01f };
            mine.AddResource(PlanetResourceType.Minerals, 2, lightInv);

            Assert.AreEqual(mineralsBefore + 2, mine.Minerals, "ResourceMine.Minerals deve continuar sendo incrementado.");
            Assert.AreEqual(0, lightInv.GetCount("res_minerals"), "Item nao deve entrar na mochila sem peso livre.");
            Assert.AreEqual(2, lightInv.GetOverflowQuantity("res_minerals"),
                "Com peso excedido, AddResource deve preservar o item em inv.OverflowMailbox em vez de descartar.");
            AssertStacksAndGridInSync(lightInv);
        }

        [Test]
        public void Round2ShopAndInventoryFixes_SourceContracts_StayWired()
        {
            // 1. AureaNexoRuntimeController: persistencia apos Botica/Exchange/Bank/Tavern/Contract e clamp int.MaxValue
            string aurea = ReadRepoFile("Game/Assets/Scripts/Presentation/AureaNexo/AureaNexoRuntimeController.cs");
            string completeContract = ExtractBlock(aurea, "public bool CompleteContract(");
            StringAssert.Contains("int.MaxValue", completeContract);
            StringAssert.Contains("offer.RewardSob", completeContract);
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", completeContract);
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", ExtractBlock(aurea, "public bool TryRenewContractsBoard("));
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", ExtractBlock(aurea, "private void ExecutePrismaticTrade("));
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", ExtractBlock(aurea, "private void ExecuteBankExchange("));
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", ExtractBlock(aurea, "private void OpenCosmicApothecaryModal("));
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", ExtractBlock(aurea, "private void RestSquadAtImperialTavern("));

            // 2. SplitCharacterModalPanel: sincroniza _inventory em Open()/Toggle() e assina/desassina OnStateChanged
            string split = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/SplitCharacterModalPanel.cs");
            string syncHelper = ExtractBlock(split, "private bool SyncInventoryFromSession(");
            StringAssert.Contains("_inventory =", syncHelper);
            StringAssert.Contains(".Inventory", syncHelper);
            string splitOpen = ExtractBlock(split, "public void Open(CharacterModalTab tab");
            StringAssert.Contains("SyncInventoryFromSession(", splitOpen);
            StringAssert.Contains("SubscribeToSessionState(", splitOpen);
            StringAssert.Contains("SyncInventoryFromSession(", ExtractBlock(split, "public void Toggle(CharacterModalTab tab"));
            StringAssert.Contains("OnStateChanged +=", ExtractBlock(split, "private void SubscribeToSessionState("));
            StringAssert.Contains("OnStateChanged -=", ExtractBlock(split, "private void UnsubscribeFromSessionState("));

            // 3. KharDunWorldCombatController & VaelMoraSceneRuntimeController.UnifiedHud: pot_heal_high no fallback [R]
            string kd = ReadRepoFile("Game/Assets/Scripts/Presentation/KharDunWorldCombatController.cs");
            StringAssert.Contains("\"pot_heal_high\"", ExtractBlock(kd, "private static readonly string[] HealPotionFallbackIds ="));
            StringAssert.Contains("HealPotionFallbackIds", ExtractBlock(kd, "private bool TryUseFallbackHealPotion("));
            StringAssert.Contains("TryUseFallbackHealPotion(", ExtractBlock(kd, "if (DesktopInputRouter.WasUsePotionPressed()"));

            string vm = ReadRepoFile("Game/Assets/Scripts/Presentation/VaelMora/VaelMoraSceneRuntimeController.UnifiedHud.cs");
            StringAssert.Contains("\"pot_heal_high\"", ExtractBlock(vm, "private static readonly string[] HealPotionFallbackIds ="));
            StringAssert.Contains("HealPotionFallbackIds", ExtractBlock(vm, "private bool TryUseSessionPotion("));

            // 4. HangarInteriorRuntimeController: notifica e persiste em onStateMutated da Forja Espacial
            string hangar = ReadRepoFile("Game/Assets/Scripts/Presentation/HangarInteriorRuntimeController.cs");
            string onStateMutated = ExtractBlock(hangar, "onStateMutated: () =>");
            StringAssert.Contains("NotifyStateChanged(", onStateMutated);
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", onStateMutated);
        }

        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Nao foi possivel localizar a raiz do repositorio.");
            return null;
        }

        private static string ReadRepoFile(string relPath)
            => File.ReadAllText(Path.Combine(FindRepoRoot(), relPath));

        private static string ExtractBlock(string src, string startMarker)
        {
            int start = src.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.Greater(start, -1, $"Bloco nao encontrado: {startMarker}");
            int openBrace = src.IndexOf('{', start);
            Assert.Greater(openBrace, -1, $"Abertura de bloco '{{' nao encontrada para: {startMarker}");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = openBrace; i < src.Length; i++)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inVerbatimString)
                {
                    if (c == '"' && next == '"') { i++; continue; }
                    if (c == '"') inVerbatimString = false;
                    continue;
                }
                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '@' && next == '"') { inVerbatimString = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return src.Substring(start, (i - start) + 1);
                }
            }

            Assert.Fail($"Fechamento de bloco '}}' nao encontrado para: {startMarker}");
            return string.Empty;
        }

        private static void AssertStacksAndGridInSync(InventorySystem inv)
        {
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count, "Stacks e GridPlacements devem ter exatamente o mesmo tamanho.");
            var usedCells = new HashSet<(int x, int y)>();
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var s = inv.Stacks[i];
                var p = inv.GridPlacements[i];
                Assert.IsNotNull(s);
                Assert.IsNotNull(p);
                Assert.AreEqual(s.ItemId, p.ItemId, $"ItemId divergente no indice {i}.");
                Assert.AreEqual(s.Quality, p.Quality, $"Quality divergente no indice {i}.");
                Assert.AreEqual(s.Quantity, p.Quantity, $"Quantity divergente no indice {i}.");

                int w = Math.Max(1, p.Width);
                int h = Math.Max(1, p.Height);
                for (int dy = 0; dy < h; dy++)
                {
                    for (int dx = 0; dx < w; dx++)
                        Assert.IsTrue(usedCells.Add((p.GridX + dx, p.GridY + dy)), $"Celula sobreposta ({p.GridX + dx}, {p.GridY + dy}) no indice {i}.");
                }
            }
        }
    }
}
