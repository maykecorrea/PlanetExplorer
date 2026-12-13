using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Loja do mercador AAA: layout dos cards, total/estado de compra, textos EN/PT e Afinidade (grind).</summary>
    public class MerchantShopAaaTests
    {
        // ---------------- Layout ----------------

        [Test]
        public void CardHeight_FillsListViewportWithFourCards_AndIsClamped()
        {
            float h = ShopLayoutMath.ComputeCardHeight(700f);
            float used = h * 4f + ShopLayoutMath.CardGap * 3f;
            Assert.LessOrEqual(used, 700f, "4 cards + gaps nunca passam da viewport.");
            Assert.Greater(used, 700f - 4f, "4 cards preenchem a viewport sem sobra vazia relevante.");

            Assert.AreEqual(ShopLayoutMath.MinCardHeight, ShopLayoutMath.ComputeCardHeight(300f), "Viewport pequena respeita o mínimo.");
            Assert.AreEqual(ShopLayoutMath.MaxCardHeight, ShopLayoutMath.ComputeCardHeight(2000f), "Viewport enorme respeita o máximo.");
            Assert.AreEqual(ShopLayoutMath.DefaultCardHeight, ShopLayoutMath.ComputeCardHeight(0f), "Sem layout ainda usa a altura padrão.");
        }

        [Test]
        public void ItemArt_IsAtLeastTwoAndHalfTimesTheOldSixtyEightPixelIcon_AtDefaultCardHeight()
        {
            float icon = ShopLayoutMath.ComputeIconSize(ShopLayoutMath.DefaultCardHeight);
            Assert.GreaterOrEqual(icon, 68f * 2f, "A arte do card deve ser pelo menos ~2x o ícone antigo de 68 px.");
            Assert.LessOrEqual(icon, ShopLayoutMath.DefaultCardHeight - ShopLayoutMath.CardPadding * 2f + 0.01f, "A arte ocupa a altura útil do card.");
        }

        // ---------------- Total, estado e quantidade ----------------

        [Test]
        public void TotalPrice_AndAffordState_FollowQuantity()
        {
            Assert.AreEqual(204, ShopLayoutMath.ComputeTotalPrice(68, 3));
            Assert.AreEqual(int.MaxValue, ShopLayoutMath.ComputeTotalPrice(int.MaxValue, 5), "Total não estoura int.");

            Assert.IsTrue(ShopLayoutMath.CanAfford(ShopModeTab.Buy, 204, 68, 3));
            Assert.IsFalse(ShopLayoutMath.CanAfford(ShopModeTab.Buy, 203, 68, 3));
            Assert.IsTrue(ShopLayoutMath.CanAfford(ShopModeTab.Sell, 0, 68, 3), "Vender nunca depende de saldo.");

            Assert.AreEqual(ShopActionState.Ready, ShopLayoutMath.ResolveActionState(ShopModeTab.Buy, 500, 68, 1, 5, 5));
            Assert.AreEqual(ShopActionState.CannotAfford, ShopLayoutMath.ResolveActionState(ShopModeTab.Buy, 10, 68, 1, 5, 5));
            Assert.AreEqual(ShopActionState.SoldOut, ShopLayoutMath.ResolveActionState(ShopModeTab.Buy, 500, 68, 1, 0, 5));
            Assert.AreEqual(ShopActionState.Empty, ShopLayoutMath.ResolveActionState(ShopModeTab.Sell, 500, 68, 1, 0, 0));
            Assert.IsFalse(ShopLayoutMath.IsActionEnabled(ShopActionState.CannotAfford));
            Assert.IsTrue(ShopLayoutMath.IsActionEnabled(ShopActionState.Ready));
        }

        [Test]
        public void ClampQuantity_NeverLeavesOneToCap()
        {
            Assert.AreEqual(1, ShopLayoutMath.ClampQuantity(0, 5));
            Assert.AreEqual(5, ShopLayoutMath.ClampQuantity(int.MaxValue, 5));
            Assert.AreEqual(1, ShopLayoutMath.ClampQuantity(7, 0), "Cap inválido é tratado como 1.");
            Assert.AreEqual("03", ShopLayoutMath.FormatQuantity(3));
        }

        [Test]
        public void FormatAmount_UsesLanguageSeparator_WithoutDependingOnSystemCulture()
        {
            Assert.AreEqual("6.038", ShopLayoutMath.FormatAmount(6038, true));
            Assert.AreEqual("6,038", ShopLayoutMath.FormatAmount(6038, false));
            Assert.AreEqual("854.894", ShopLayoutMath.FormatAmount(854894, true));
            Assert.AreEqual("53", ShopLayoutMath.FormatAmount(53, true));
            Assert.AreEqual("-1.200", ShopLayoutMath.FormatAmount(-1200, true));
        }

        // ---------------- Localização EN/PT ----------------

        [Test]
        public void ShopText_IsFullyLocalized_NoMixedLanguage()
        {
            var old = LocalizationCatalog.ActiveLanguage;
            try
            {
                LocalizationCatalog.ActiveLanguage = GameLanguage.BR;
                Assert.AreEqual("COMPRAR", ShopText.ActionVerb(ShopModeTab.Buy));
                Assert.AreEqual("EQUIPAMENTOS", ShopText.CategoryLabel(ShopCategoryFilter.Equipment));
                Assert.AreEqual("Ordenar: Nome", ShopText.SortLabel(ShopSortMode.Name));
                Assert.AreEqual("Estoque: 5/5", ShopText.StockLine(ShopModeTab.Buy, 5, 5));
                Assert.AreEqual("68 SOB", ShopText.Price(68));
                Assert.AreEqual("Mochila: 12/40", ShopText.Backpack(12, 40));
                Assert.AreEqual("AFINIDADE · Nv. 1", ShopText.AffinityTitle(1));

                LocalizationCatalog.ActiveLanguage = GameLanguage.EN;
                Assert.AreEqual("BUY", ShopText.ActionVerb(ShopModeTab.Buy));
                Assert.AreEqual("EQUIPMENT", ShopText.CategoryLabel(ShopCategoryFilter.Equipment));
                Assert.AreEqual("Sort: Name", ShopText.SortLabel(ShopSortMode.Name));
                Assert.AreEqual("Stock: 5/5", ShopText.StockLine(ShopModeTab.Buy, 5, 5));
                Assert.AreEqual("68 SOB", ShopText.Price(68));
                Assert.AreEqual("1,234 SOB", ShopText.Price(1234));
                Assert.AreEqual("Backpack: 12/40", ShopText.Backpack(12, 40));
                Assert.AreEqual("AFFINITY · Lv. 1", ShopText.AffinityTitle(1));
                Assert.AreEqual("+5% discount at Lv. 2", ShopText.AffinityNextHint(5, 2));
                Assert.AreEqual("SOLD OUT", ShopText.SoldOut);
                StringAssert.Contains("SOB", ShopText.SellJunkCount(7, 568));
                StringAssert.DoesNotContain("Soberanos", ShopText.SellJunkCount(7, 568));
                Assert.AreEqual("\"Rare supplies don't come cheap down here.\"", ShopText.Quote("\"Suprimentos raros custam caro por aqui.\""));
            }
            finally { LocalizationCatalog.ActiveLanguage = old; }
        }

        [Test]
        public void ShopText_PriceNote_TranslatesMarkupReason()
        {
            var old = LocalizationCatalog.ActiveLanguage;
            try
            {
                var row = new UniversalShopRowModel { Mode = ShopModeTab.Buy, HasPriceMarkup = true, MarkupOrDiscountPercent = 51 };
                LocalizationCatalog.ActiveLanguage = GameLanguage.BR;
                Assert.AreEqual("+51% Juros de Escassez", ShopText.PriceNote(row, null, "Juros de Escassez", "0% Juros · Nave-Mãe"));
                LocalizationCatalog.ActiveLanguage = GameLanguage.EN;
                Assert.AreEqual("+51% Scarcity Markup", ShopText.PriceNote(row, null, "Juros de Escassez", "0% Juros · Nave-Mãe"));
            }
            finally { LocalizationCatalog.ActiveLanguage = old; }
        }

        // ---------------- Afinidade: VENDER é só uma pitada ----------------

        [Test]
        public void SellAffinity_PerTier_IsTiny_AndGrowsWithRarity()
        {
            float common = MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.Normal);
            float rare = MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.Rare);
            float epic = MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.Epic);
            float legendary = MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.Legendary);
            float ultra = MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.UltraLegendary);

            Assert.Less(common, rare);
            Assert.Less(rare, epic);
            Assert.Less(epic, legendary);
            Assert.Less(legendary, ultra);
            Assert.LessOrEqual(common, 0.05f, "Item comum rende no máximo 0,05 XP.");
            Assert.LessOrEqual(ultra, 1.0f, "Mesmo o tier mais alto rende no máximo 1 XP por unidade.");
            Assert.AreEqual(0f, MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.Unique), "Únicos não são vendáveis: 0 XP.");

            // Lv1 -> Lv2 em vendas comuns: precisa de milhares de unidades, não de "algumas vendas".
            Assert.GreaterOrEqual(MerchantAffinityRules.LevelThresholds[1] / common, 2000f);
        }

        [Test]
        public void SellingOneItem_GrantsTinyFractionalAffinity_NotWholeNumbers()
        {
            var session = new GameSession();
            var shop = session.KoorDwarfMerchant;
            Assert.IsTrue(session.Inventory.AddItem("w2m_t1_machado_orbital", 1));
            float before = shop.AffinityXp;

            Assert.IsTrue(shop.TrySellItem(session.Inventory, "w2m_t1_machado_orbital", 1, out int gold, out string msg), msg);
            Assert.Greater(gold, 0);
            float gain = shop.AffinityXp - before;
            Assert.Greater(gain, 0f, "Vender dá uma pitada de XP.");
            Assert.LessOrEqual(gain, 0.1f, "Uma venda comum rende no máximo ~0,1 XP.");
            Assert.AreEqual(1, shop.AffinityLevel, "Uma venda nunca sobe o nível.");
        }

        [Test]
        public void BulkSelling_CannotFarmAffinity_PerTransactionAndPerDay()
        {
            // Mesma transação: 99 comuns rendem muito menos que 99 × 0,03 (retorno decrescente) e respeitam o teto.
            var commons = new List<KeyValuePair<EquipmentRarityTier, int>> { new KeyValuePair<EquipmentRarityTier, int>(EquipmentRarityTier.Normal, 99) };
            float bulk = MerchantAffinityRules.ComputeSellTransactionXp(commons);
            Assert.Less(bulk, 99f * 0.03f * 0.1f, "Lote de 99 comuns é limitado pelo retorno decrescente.");
            Assert.Less(bulk, 0.25f);

            var legendaries = new List<KeyValuePair<EquipmentRarityTier, int>> { new KeyValuePair<EquipmentRarityTier, int>(EquipmentRarityTier.UltraLegendary, 99) };
            Assert.LessOrEqual(MerchantAffinityRules.ComputeSellTransactionXp(legendaries), MerchantAffinityRules.SellXpPerTransactionCap + 0.0001f);

            // Dia: spam de transações para no teto diário e zera no dia seguinte.
            var shop = new NpcMerchantShop();
            var one = new List<KeyValuePair<EquipmentRarityTier, int>> { new KeyValuePair<EquipmentRarityTier, int>(EquipmentRarityTier.UltraLegendary, 1) };
            for (int i = 0; i < 100; i++) shop.RecordSellAffinity(one, 5000);
            Assert.LessOrEqual(shop.SellXpToday, MerchantAffinityRules.SellXpDailyCap + 0.0001f);
            Assert.LessOrEqual(shop.AffinityXp, MerchantAffinityRules.SellXpDailyCap + 0.0001f);
            Assert.AreEqual(0f, shop.RecordSellAffinity(one, 5000), "Passado o teto diário, vender não rende mais nada.");

            float afterDayOne = shop.AffinityXp;
            Assert.Greater(shop.RecordSellAffinity(one, 5001), 0f, "No dia seguinte o teto reinicia.");
            Assert.Greater(shop.AffinityXp, afterDayOne);
            Assert.AreEqual(1, shop.AffinityLevel, "Dias de vendas máximas ainda não passam do Nv. 1.");
        }

        [Test]
        public void SellJunkBulk_IsASingleTransaction_WithTinyAffinity()
        {
            var session = new GameSession();
            var shop = session.KoorDwarfMerchant;
            Assert.IsTrue(session.Inventory.AddItem("w2m_t1_machado_orbital", 3));
            float before = shop.AffinityXp;

            Assert.IsTrue(UniversalShopLogic.TrySellAllJunk(shop, session.Inventory, out int count, out int earned, out string msg), msg);
            Assert.GreaterOrEqual(count, 3);
            float gain = shop.AffinityXp - before;
            Assert.Greater(gain, 0f);
            Assert.LessOrEqual(gain, MerchantAffinityRules.SellXpPerTransactionCap + 0.0001f, "VENDER SUCATA rende no máximo o teto de UMA transação.");
            Assert.LessOrEqual(gain, count * MerchantAffinityRules.SellXpForRarity(EquipmentRarityTier.Normal) + 0.0001f,
                "O lote nunca rende mais que somar as unidades sem desconto.");
        }

        // ---------------- Afinidade: curva (compras são a fonte principal) ----------------

        [Test]
        public void BuyingIsTheMainSource_AndLevelOneToTwoIsARealGrind()
        {
            var shop = new NpcMerchantShop();
            shop.RecordTradeAffinity(600);   // ~11 poções de 53 Sob.
            Assert.AreEqual(1, shop.AffinityLevel, "600 Sob. em compras não bastam para o Nv. 2.");
            Assert.AreEqual(30f, shop.AffinityXp, 0.01f);
            Assert.AreEqual(0.30f, shop.GetAffinityProgress01(), 0.001f);

            shop.RecordTradeAffinity(1400);  // total 2.000 Sob. gastos
            Assert.AreEqual(2, shop.AffinityLevel);
            Assert.GreaterOrEqual(shop.AffinityDiscountPercent, 5);

            Assert.AreEqual(100f, MerchantAffinityRules.LevelThresholds[1]);
            Assert.AreEqual(400f, MerchantAffinityRules.LevelThresholds[2]);
            Assert.AreEqual(1200f, MerchantAffinityRules.LevelThresholds[3]);
            Assert.AreEqual(3000f, MerchantAffinityRules.LevelThresholds[4]);
        }

        [Test]
        public void AffinityXp_IsFractional_InProgressAndDisplay()
        {
            var shop = new NpcMerchantShop();
            shop.AddAffinityXp(12.4f);
            Assert.AreEqual(12.4f, shop.AffinityXpIntoLevel, 0.001f);
            Assert.AreEqual(100f, shop.AffinityXpSpanForNextLevel, 0.001f);
            Assert.AreEqual("12,4", MerchantAffinityRules.FormatXp(shop.AffinityXpIntoLevel, true));
            Assert.AreEqual("12.4", MerchantAffinityRules.FormatXp(shop.AffinityXpIntoLevel, false));
            Assert.AreEqual("0,0", MerchantAffinityRules.FormatXp(0.03f, true));
        }

        [Test]
        public void FractionalAffinity_SurvivesSaveLoad_AndOldIntegerSavesStillLoad()
        {
            var shop = new NpcMerchantShop();
            shop.AddAffinityXp(12.45f);
            shop.RecordSellAffinity(new List<KeyValuePair<EquipmentRarityTier, int>>
            {
                new KeyValuePair<EquipmentRarityTier, int>(EquipmentRarityTier.Epic, 1)
            }, 4242);

            string json = JsonUtility.ToJson(shop);
            var loaded = JsonUtility.FromJson<NpcMerchantShop>(json);
            Assert.AreEqual(shop.AffinityXp, loaded.AffinityXp, 0.0001f, "XP fracionário persiste no save.");
            Assert.AreEqual(shop.SellXpToday, loaded.SellXpToday, 0.0001f);
            Assert.AreEqual(4242, loaded.SellXpDayKey);

            var legacy = JsonUtility.FromJson<NpcMerchantShop>("{\"AffinityXp\":600}");
            Assert.AreEqual(600f, legacy.AffinityXp, 0.0001f, "Save antigo com XP inteiro continua carregando.");
        }
    }
}
