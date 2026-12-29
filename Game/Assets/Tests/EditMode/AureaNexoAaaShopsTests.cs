using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode guards for Aurea-Nexo AAA shops, bespoke UI art assets,
    /// shop catalog economy integrity, persistence wiring, and obsidian modal theme contracts.
    /// </summary>
    [TestFixture]
    public sealed class AureaNexoAaaShopsTests
    {
        private readonly struct ExpectedPngSpec
        {
            public readonly string FileName;
            public readonly int Width;
            public readonly int Height;
            public readonly bool RequireRgba;

            public ExpectedPngSpec(string fileName, int width, int height, bool requireRgba)
            {
                FileName = fileName;
                Width = width;
                Height = height;
                RequireRgba = requireRgba;
            }
        }

        private struct ParsedColor
        {
            public float R;
            public float G;
            public float B;
            public float A;
        }

        private static readonly ExpectedPngSpec[] ExpectedShopPngs =
        {
            // 8 opaque backdrops (1376x768)
            new ExpectedPngSpec("bg_aurea_apothecary.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_emporium.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_exchange.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_bank.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_tavern.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_citadel_hub.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_contracts.png", 1376, 768, false),
            new ExpectedPngSpec("bg_aurea_docks.png", 1376, 768, false),

            // 8 transparent RGBA frames/rings/icons (color_type == 6)
            new ExpectedPngSpec("frame_aurea_modal_perimeter.png", 1376, 768, true),
            new ExpectedPngSpec("frame_aurea_portrait_ring.png", 512, 512, true),
            new ExpectedPngSpec("frame_aurea_medallion_ring.png", 384, 384, true),
            new ExpectedPngSpec("frame_aurea_tab_banner_active.png", 768, 220, true),
            new ExpectedPngSpec("frame_aurea_tab_banner_idle.png", 768, 220, true),
            new ExpectedPngSpec("icon_aurea_shop_buy.png", 256, 256, true),
            new ExpectedPngSpec("icon_aurea_shop_sell.png", 256, 256, true),
            new ExpectedPngSpec("icon_aurea_shop_close.png", 256, 256, true)
        };

        private static readonly string[] AllEightBackdropKeys =
        {
            "bg_aurea_apothecary",
            "bg_aurea_emporium",
            "bg_aurea_exchange",
            "bg_aurea_bank",
            "bg_aurea_tavern",
            "bg_aurea_citadel_hub",
            "bg_aurea_contracts",
            "bg_aurea_docks"
        };

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex LowerHexGuidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex AnyGuidRegex = new Regex(@"^guid:\s*([0-9a-fA-F]+)\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex TextureType8Regex = new Regex(@"^\s*textureType:\s*8\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex FolderAssetYesRegex = new Regex(@"^\s*folderAsset:\s*yes\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex UnicodeEscapeRegex = new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

        [Test]
        public void ArtAssets_All16AureaShopPngsAndMetas_ExistValidDimensionsAlphaAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string shopsDir = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "AureaNexo", "Shops");
            string shopsFolderMeta = shopsDir + ".meta";

            Assert.IsTrue(Directory.Exists(shopsDir), $"Pasta de artes ausente: {shopsDir}");
            Assert.IsTrue(File.Exists(shopsFolderMeta), $"Meta da pasta Shops ausente: {shopsFolderMeta}");

            string folderMetaText = File.ReadAllText(shopsFolderMeta);
            Assert.IsTrue(FolderAssetYesRegex.IsMatch(folderMetaText), "Shops.meta deve conter 'folderAsset: yes'.");
            Match folderGuidMatch = LowerHexGuidRegex.Match(folderMetaText);
            Assert.IsTrue(folderGuidMatch.Success, "Shops.meta deve conter GUID 32-hex lowercase valido.");

            var ownedMetas = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                Path.GetFullPath(shopsFolderMeta)
            };
            var aureaGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [folderGuidMatch.Groups[1].Value] = "Shops.meta"
            };

            Assert.AreEqual(16, ExpectedShopPngs.Length, "Lista esperada deve conter exatamente 16 PNGs.");

            foreach (ExpectedPngSpec spec in ExpectedShopPngs)
            {
                string pngPath = Path.Combine(shopsDir, spec.FileName);
                string metaPath = pngPath + ".meta";

                Assert.IsTrue(File.Exists(pngPath), $"PNG obrigatorio ausente: {spec.FileName}");
                Assert.IsTrue(File.Exists(metaPath), $"Meta obrigatoria ausente: {spec.FileName}.meta");

                long fileSize = new FileInfo(pngPath).Length;
                Assert.Greater(fileSize, 1024L, $"PNG vazio ou suspeitamente pequeno ({fileSize} bytes): {spec.FileName}");

                byte[] header = new byte[26];
                using (var fs = File.OpenRead(pngPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(26, read, $"Cabecalho PNG/IHDR incompleto em {spec.FileName}");
                }

                for (int i = 0; i < PngSignature.Length; i++)
                {
                    Assert.AreEqual(PngSignature[i], header[i],
                        $"Assinatura PNG invalida no byte {i} de {spec.FileName}");
                }

                Assert.AreEqual((byte)'I', header[12], $"Chunk IHDR ausente em {spec.FileName}");
                Assert.AreEqual((byte)'H', header[13], $"Chunk IHDR ausente em {spec.FileName}");
                Assert.AreEqual((byte)'D', header[14], $"Chunk IHDR ausente em {spec.FileName}");
                Assert.AreEqual((byte)'R', header[15], $"Chunk IHDR ausente em {spec.FileName}");

                int width = ReadBigEndianInt32(header, 16);
                int height = ReadBigEndianInt32(header, 20);
                byte colorType = header[25];

                Assert.AreEqual(spec.Width, width, $"Largura invalida em {spec.FileName}: esperado {spec.Width}, obtido {width}.");
                Assert.AreEqual(spec.Height, height, $"Altura invalida em {spec.FileName}: esperado {spec.Height}, obtido {height}.");

                if (spec.RequireRgba)
                {
                    Assert.AreEqual(6, colorType,
                        $"Asset transparente {spec.FileName} deve ser RGBA (color_type == 6), obtido {colorType}.");
                }

                string metaText = File.ReadAllText(metaPath);
                Assert.IsTrue(TextureType8Regex.IsMatch(metaText),
                    $"Meta {spec.FileName}.meta deve configurar 'textureType: 8' (Sprite 2D/UI).");

                Match guidMatch = LowerHexGuidRegex.Match(metaText);
                Assert.IsTrue(guidMatch.Success,
                    $"Meta {spec.FileName}.meta deve conter GUID 32-hex lowercase valido.");

                string guid = guidMatch.Groups[1].Value;
                if (aureaGuids.TryGetValue(guid, out string prevOwner))
                    Assert.Fail($"Colisao interna de GUID entre '{prevOwner}' e '{spec.FileName}.meta': {guid}");
                aureaGuids[guid] = spec.FileName + ".meta";
                ownedMetas.Add(Path.GetFullPath(metaPath));
            }

            foreach (string otherMeta in Directory.EnumerateFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                if (ownedMetas.Contains(Path.GetFullPath(otherMeta)))
                    continue;

                string otherText = File.ReadAllText(otherMeta);
                Match m = AnyGuidRegex.Match(otherText);
                if (!m.Success) continue;

                string otherGuid = m.Groups[1].Value;
                if (aureaGuids.TryGetValue(otherGuid, out string owner))
                    Assert.Fail($"Colisao de GUID entre '{owner}' e '{otherMeta}': {otherGuid}");
            }
        }

        [Test]
        public void AureaNexoShopCatalog_Apothecary9Items_MatchHubRulesAndExactPrices()
        {
            var shop = AureaNexoShopCatalog.CreateApothecaryShop();
            Assert.IsNotNull(shop);
            Assert.AreEqual(AureaNexoShopCatalog.ApothecaryShopId, shop.NpcId);
            Assert.AreEqual(1.0f, shop.BuyMarkupMultiplier, 0.0001f);

            var offers = AureaNexoHubRules.BuildCosmicApothecaryCatalog();
            Assert.IsNotNull(offers);
            Assert.AreEqual(9, offers.Count, "A Botica Cosmica deve listar exatamente 9 itens.");
            Assert.IsNotNull(shop.Stock);
            Assert.AreEqual(9, shop.Stock.Count, "A loja persistente da Botica deve conter exatamente 9 entradas.");

            var lv5Shop = AureaNexoShopCatalog.CreateApothecaryShop();
            lv5Shop.AffinityXp = MerchantAffinityRules.MaxAffinityXp;
            Assert.AreEqual(NpcMerchantShop.MaxAffinityLevel, lv5Shop.AffinityLevel);
            Assert.AreEqual(20, lv5Shop.AffinityDiscountPercent);

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < offers.Count; i++)
            {
                var offer = offers[i];
                Assert.IsNotNull(offer);
                Assert.IsTrue(seen.Add(offer.ItemId), $"ItemId duplicado na Botica: {offer.ItemId}");

                var entry = shop.Stock.Find(e => e != null && string.Equals(e.ItemId, offer.ItemId, StringComparison.OrdinalIgnoreCase));
                Assert.IsNotNull(entry, $"Item da Botica ausente em CreateApothecaryShop(): {offer.ItemId}");
                Assert.AreEqual(offer.PriceSob, entry.MerchantUnitPrice,
                    $"Preco divergente na Botica para {offer.ItemId}.");
                Assert.AreEqual(-1, entry.MaxStock, $"MaxStock deve ser -1 (ilimitado) para {offer.ItemId}.");
                Assert.AreEqual(-1, entry.RemainingStock, $"RemainingStock deve ser -1 (ilimitado) para {offer.ItemId}.");

                var def = ItemCatalog.Get(offer.ItemId);
                Assert.IsNotNull(def, $"Item da Botica ausente no ItemCatalog: {offer.ItemId}");
                Assert.AreEqual(def.Name, entry.DisplayName,
                    $"DisplayName da Botica deve corresponder ao ItemCatalog para {offer.ItemId}.");

                var lv5Entry = lv5Shop.Stock.Find(e => e != null && string.Equals(e.ItemId, offer.ItemId, StringComparison.OrdinalIgnoreCase));
                Assert.IsNotNull(lv5Entry);

                int sellBack = NpcMerchantShop.ComputeSellValue(def.BasePrice);
                int lv1Buy = shop.GetEffectiveBuyUnitPrice(entry);
                int lv5Buy = lv5Shop.GetEffectiveBuyUnitPrice(lv5Entry);

                Assert.LessOrEqual(sellBack, lv1Buy,
                    $"Arbitragem Lv.1 na Botica para {offer.ItemId}: compra {lv1Buy} < revenda {sellBack}.");
                Assert.LessOrEqual(sellBack, lv5Buy,
                    $"Arbitragem Lv.5 (-20%) na Botica para {offer.ItemId}: compra {lv5Buy} < revenda {sellBack}.");
            }

            // SyncApothecaryStock deve preservar afinidade e fila de Buyback.
            shop.AffinityXp = 123.5f;
            shop.BuybackItems.Add(new MerchantBuybackEntry
            {
                ItemId = "pot_heal_high",
                DisplayName = ItemCatalog.Get("pot_heal_high").Name,
                Quantity = 1,
                SoldUnitSovereigns = 35,
                BuybackUnitSovereigns = 37
            });
            AureaNexoShopCatalog.SyncApothecaryStock(shop);
            Assert.AreEqual(123.5f, shop.AffinityXp, 0.001f);
            Assert.AreEqual(1, shop.BuybackItems.Count);
            Assert.AreEqual(9, shop.Stock.Count);
        }

        [Test]
        public void AureaNexoShopCatalog_GrandEmporium_AllItemsValidZeroArbitrageAndPersistable()
        {
            var shop = AureaNexoShopCatalog.CreateGrandEmporiumShop();
            Assert.IsNotNull(shop);
            Assert.AreEqual(AureaNexoShopCatalog.GrandEmporiumShopId, shop.NpcId);
            Assert.IsNotNull(shop.Stock);
            Assert.GreaterOrEqual(shop.Stock.Count, 12, "O Grande Emporio deve oferecer pelo menos 12 itens.");

            var lv5Shop = AureaNexoShopCatalog.CreateGrandEmporiumShop();
            lv5Shop.AffinityXp = MerchantAffinityRules.MaxAffinityXp;
            Assert.AreEqual(NpcMerchantShop.MaxAffinityLevel, lv5Shop.AffinityLevel);
            Assert.AreEqual(20, lv5Shop.AffinityDiscountPercent);

            var peakExchangeSellByItem = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var galaxies = new[] { new StarGalaxySystem(7742), new StarGalaxySystem(1337) };
            foreach (StarGalaxySystem galaxy in galaxies)
            {
                for (int hourSeed = 0; hourSeed < 200; hourSeed++)
                {
                    var quotes = AureaNexoHubRules.BuildExchangeQuotes(galaxy, hourSeed);
                    for (int qIdx = 0; qIdx < quotes.Count; qIdx++)
                    {
                        var quote = quotes[qIdx];
                        if (quote == null || string.IsNullOrWhiteSpace(quote.ItemId)) continue;
                        if (!peakExchangeSellByItem.TryGetValue(quote.ItemId, out int cur) || quote.SellPriceSob > cur)
                            peakExchangeSellByItem[quote.ItemId] = quote.SellPriceSob;
                    }
                }
            }

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < shop.Stock.Count; i++)
            {
                var entry = shop.Stock[i];
                Assert.IsNotNull(entry);
                Assert.IsTrue(seen.Add(entry.ItemId), $"ItemId duplicado no Grande Emporio: {entry.ItemId}");
                Assert.Greater(entry.MerchantUnitPrice, 0, $"Preco invalido no Grande Emporio para {entry.ItemId}");

                var def = ItemCatalog.Get(entry.ItemId);
                Assert.IsNotNull(def, $"Item do Grande Emporio ausente no ItemCatalog: {entry.ItemId}");
                Assert.AreEqual(def.Name, entry.DisplayName,
                    $"DisplayName divergente no Grande Emporio para {entry.ItemId}.");

                Assert.IsFalse(BossUniqueItemRules.IsBossExclusive(def),
                    $"Item BossUnique proibido no Grande Emporio: {entry.ItemId}");
                Assert.IsTrue(BossUniqueItemRules.CanAppearInShopForSale(def),
                    $"BossUniqueItemRules bloqueou listagem no Grande Emporio: {entry.ItemId}");
                Assert.IsFalse(HistoricalItemRules.IsHistorical(def),
                    $"Item historico proibido no Grande Emporio: {entry.ItemId}");
                Assert.IsFalse(HistoricalItemRules.IsPet(def),
                    $"Pet proibido no Grande Emporio: {entry.ItemId}");
                Assert.IsTrue(HistoricalItemRules.CanListInShop(def),
                    $"HistoricalItemRules bloqueou listagem no Grande Emporio: {entry.ItemId}");

                var lv5Entry = lv5Shop.Stock[i];
                int lv5Buy = lv5Shop.GetEffectiveBuyUnitPrice(lv5Entry);
                int sellBack = NpcMerchantShop.ComputeSellValue(def.BasePrice);
                Assert.LessOrEqual(sellBack, lv5Buy,
                    $"Arbitragem de revenda Lv.5 (-20%) no Grande Emporio para {entry.ItemId}: compra {lv5Buy} < revenda {sellBack}.");

                if (peakExchangeSellByItem.TryGetValue(entry.ItemId, out int peakExchangeSell))
                {
                    Assert.LessOrEqual(peakExchangeSell, lv5Buy,
                        $"Arbitragem Bolsa Prismatica Lv.5 (-20%) para {entry.ItemId}: compra {lv5Buy} < pico venda Bolsa {peakExchangeSell}.");
                }
            }

            // Round-trip compra -> venda -> buyback com sincronizacao 1:1 Stacks/GridPlacements
            var roundTripEntry = shop.Stock.Find(e =>
            {
                var d = ItemCatalog.Get(e.ItemId);
                return d != null && d.CanSell && d.EquipSlot != EquipmentSlot.Backpack;
            });
            Assert.IsNotNull(roundTripEntry, "Nenhum item negociavel encontrado no Grande Emporio.");
            string itemId = roundTripEntry.ItemId;

            const int startingGold = 50000;
            var inv = new InventorySystem { Gold = startingGold, MaxSlots = 48, MaxWeight = 500f };

            Assert.IsTrue(shop.TryBuyItem(inv, itemId, 1, out int buyCost, out string buyMsg),
                $"Falha ao comprar {itemId}: {buyMsg}");
            Assert.Greater(buyCost, 0);
            Assert.AreEqual(1, inv.GetCount(itemId));
            Assert.AreEqual(startingGold - buyCost, inv.Gold);
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count, "Stacks e GridPlacements dessincronizados apos compra.");

            Assert.IsTrue(shop.TrySellItem(inv, itemId, 1, out int sellGold, out string sellMsg),
                $"Falha ao vender {itemId}: {sellMsg}");
            Assert.Greater(sellGold, 0);
            Assert.AreEqual(0, inv.GetCount(itemId));
            Assert.AreEqual(startingGold - buyCost + sellGold, inv.Gold);
            Assert.AreEqual(1, shop.BuybackItems.Count);
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count, "Stacks e GridPlacements dessincronizados apos venda.");

            Assert.IsTrue(shop.TryBuybackItem(inv, 0, 1, out int buybackCost, out string bbMsg),
                $"Falha no buyback de {itemId}: {bbMsg}");
            Assert.Greater(buybackCost, sellGold);
            Assert.AreEqual(1, inv.GetCount(itemId));
            Assert.AreEqual(startingGold - buyCost + sellGold - buybackCost, inv.Gold);
            Assert.AreEqual(0, shop.BuybackItems.Count);
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count, "Stacks e GridPlacements dessincronizados apos buyback.");

            // Persistencia via AureaNexoShopCatalog.GetOrCreateShop
            var store = new List<NpcMerchantShop>();
            var apo1 = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.ApothecaryShopId);
            var emp1 = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.GrandEmporiumShopId);
            Assert.AreEqual(2, store.Count);
            Assert.IsNotNull(apo1);
            Assert.IsNotNull(emp1);

            emp1.AffinityXp = 410f;
            var emp2 = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.GrandEmporiumShopId.ToUpperInvariant());
            Assert.AreSame(emp1, emp2, "GetOrCreateShop deve reutilizar instancia persistida (case-insensitive).");
            Assert.AreEqual(410f, emp2.AffinityXp, 0.001f);
            Assert.AreEqual(2, store.Count);

            var apo2 = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.ApothecaryShopId.ToUpperInvariant());
            Assert.AreSame(apo1, apo2);
            Assert.AreEqual(2, store.Count);
        }

        [Test]
        public void StaticGuards_AureaNexoRuntimeController_EliminatesLegacyDosModalAndUsesAaaThemes()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string ctrlPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "AureaNexo", "AureaNexoRuntimeController.cs");
            Assert.IsTrue(File.Exists(ctrlPath), $"AureaNexoRuntimeController.cs ausente: {ctrlPath}");

            string rawSrc = File.ReadAllText(ctrlPath);
            string code = StripCSharpComments(rawSrc);

            // Legado DOS proibido
            StringAssert.DoesNotContain("CosmicOrnateUi.Frame", code,
                "AureaNexoRuntimeController.cs nao pode manter chamadas CosmicOrnateUi.Frame.");
            StringAssert.DoesNotContain("HudUiKit.TexPanelMain", code,
                "AureaNexoRuntimeController.cs nao pode referenciar HudUiKit.TexPanelMain.");
            StringAssert.DoesNotContain("frame_panel_main", code,
                "AureaNexoRuntimeController.cs nao pode referenciar frame_panel_main.");

            string[] forbiddenNavyTriples =
            {
                "0.024f, 0.040f, 0.088f",
                "0.022f, 0.042f, 0.095f",
                "0.015f, 0.032f, 0.072f",
                "0.008f, 0.016f, 0.042f"
            };
            foreach (string navy in forbiddenNavyTriples)
            {
                Assert.IsFalse(ContainsColorTriple(code, navy),
                    $"Fundo azul-marinho proibido encontrado em AureaNexoRuntimeController.cs: {navy}");
            }

            // Fiamento AAA
            StringAssert.Contains("CreateAureaCosmicApothecary", code);
            StringAssert.Contains("CreateAureaGrandEmporium", code);
            StringAssert.Contains("AureaNexoShopCatalog", code);

            foreach (string bgKey in AllEightBackdropKeys)
            {
                StringAssert.Contains(bgKey, code,
                    $"AureaNexoRuntimeController.cs deve referenciar o backdrop dedicado '{bgKey}'.");
            }

            StringAssert.Contains("frame_aurea_modal_perimeter", code);
            StringAssert.Contains("frame_aurea_portrait_ring", code);
            StringAssert.Contains("icon_aurea_shop_close", code);

            string exchangeBody = ExtractMethodBody(code, "private void OpenPrismaticExchangeModal(");
            Assert.IsTrue(
                exchangeBody.Contains("Textures/UI/Items/", StringComparison.Ordinal)
                || exchangeBody.Contains("ResolveItemIconTexture", StringComparison.Ordinal),
                "OpenPrismaticExchangeModal() deve exibir icones reais dos itens na Bolsa Prismatica.");

            // Contratos de auto-persistencia preservados nos 6 metodos obrigatorios
            string[] requiredPersistMethods =
            {
                "public bool CompleteContract(",
                "public bool TryRenewContractsBoard(",
                "private void ExecutePrismaticTrade(",
                "private void ExecuteBankExchange(",
                "private void OpenCosmicApothecaryModal(",
                "private void RestSquadAtImperialTavern("
            };
            foreach (string signature in requiredPersistMethods)
            {
                string body = ExtractMethodBody(code, signature);
                StringAssert.Contains("TryAutoPersistActiveCampaignSlot(", body,
                    $"Metodo '{signature}' deve preservar chamada TryAutoPersistActiveCampaignSlot(.");
            }

            // Zero CreatePrimitive em todos os metodos de lojas e modais de servico
            // (as 4 ocorrencias pre-existentes em geometria de fundo do mundo ficam fora do escopo de UI).
            string[] modalAndShopMethods =
            {
                "private KoorDwarfShopPanel EnsureAureaShopPanel(",
                "private void OpenGrandEmporiumShopModal(",
                "private void OpenImperialForgeModal(",
                "private void EnsureServiceModalUi(",
                "private void OpenFastTravelModal(",
                "private void OpenPrismaticExchangeModal(",
                "private void OpenQuantumBankModal(",
                "private void OpenCosmicApothecaryModal(",
                "private void OpenImperialTavernModal(",
                "private void OpenContractsModal("
            };
            foreach (string signature in modalAndShopMethods)
            {
                string body = ExtractMethodBody(code, signature);
                StringAssert.DoesNotContain("CreatePrimitive", body,
                    $"Metodo de loja/modal '{signature}' nao pode usar CreatePrimitive.");
            }

            List<string> iconViolations = FindForbiddenUnicodeViolationsInScript(ctrlPath);
            Assert.IsEmpty(iconViolations,
                "AureaNexoRuntimeController.cs contem emojis/glifos Unicode proibidos:\n" + string.Join("\n", iconViolations));
        }

        [Test]
        public void StaticGuards_UniversalNpcShopViewAndPanel_PreserveObsidianAndAureaFactories()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string shopViewPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "UniversalNpcShopView.cs");
            string shopPanelPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "KoorDwarfShopPanel.cs");

            Assert.IsTrue(File.Exists(shopViewPath), $"UniversalNpcShopView.cs ausente: {shopViewPath}");
            Assert.IsTrue(File.Exists(shopPanelPath), $"KoorDwarfShopPanel.cs ausente: {shopPanelPath}");

            string viewCode = StripCSharpComments(File.ReadAllText(shopViewPath));
            StringAssert.Contains("CreateAureaCosmicApothecary", viewCode);
            StringAssert.Contains("CreateAureaGrandEmporium", viewCode);

            // BackdropTint e CardBg neutros (R == G == B) nos defaults e nas 2 fabricas de Aurea-Nexo
            AssertColorFieldExactNeutralRgb(viewCode, "BackdropTint", "UniversalNpcShopView defaults");
            AssertColorFieldExactNeutralRgb(viewCode, "CardBg", "UniversalNpcShopView defaults");

            string apoFactory = ExtractMethodBody(viewCode, "CreateAureaCosmicApothecary(");
            AssertColorFieldExactNeutralRgb(apoFactory, "BackdropTint", "CreateAureaCosmicApothecary");
            AssertColorFieldExactNeutralRgb(apoFactory, "CardBg", "CreateAureaCosmicApothecary");

            string empFactory = ExtractMethodBody(viewCode, "CreateAureaGrandEmporium(");
            AssertColorFieldExactNeutralRgb(empFactory, "BackdropTint", "CreateAureaGrandEmporium");
            AssertColorFieldExactNeutralRgb(empFactory, "CardBg", "CreateAureaGrandEmporium");

            // Fallbacks obsidiana (sem azul-petroleo/teal antigo)
            Assert.IsFalse(ContainsColorTriple(viewCode, "0.11f, 0.25f, 0.27f"),
                "UniversalNpcShopView.cs nao pode manter fallback teal (0.11f, 0.25f, 0.27f).");
            Assert.IsFalse(ContainsColorTriple(viewCode, "0.05f, 0.14f, 0.17f"),
                "UniversalNpcShopView.cs nao pode manter fallback teal (0.05f, 0.14f, 0.17f).");

            List<string> viewIconViolations = FindForbiddenUnicodeViolationsInScript(shopViewPath);
            Assert.IsEmpty(viewIconViolations,
                "UniversalNpcShopView.cs contem emojis/glifos Unicode proibidos:\n" + string.Join("\n", viewIconViolations));

            string panelCode = StripCSharpComments(File.ReadAllText(shopPanelPath));
            string closeBody = ExtractMethodBody(panelCode, "public void Close(");
            StringAssert.Contains("ReleaseOwnerIfExists(\"UniversalShopInspector\")", closeBody,
                "KoorDwarfShopPanel.Close() deve liberar o palco 3D 'UniversalShopInspector'.");

            string openTutorialBody = ExtractMethodBody(panelCode, "public void OpenShopTutorial(");
            StringAssert.Contains("_overrideShop != null", openTutorialBody,
                "KoorDwarfShopPanel.OpenShopTutorial() deve ignorar lojas com _overrideShop != null.");

            string completeTutorialBody = ExtractMethodBody(panelCode, "public void CompleteShopTutorial(");
            StringAssert.Contains("_overrideShop != null", completeTutorialBody,
                "KoorDwarfShopPanel.CompleteShopTutorial() deve ignorar lojas com _overrideShop != null.");

            List<string> panelIconViolations = FindForbiddenUnicodeViolationsInScript(shopPanelPath);
            Assert.IsEmpty(panelIconViolations,
                "KoorDwarfShopPanel.cs contem emojis/glifos Unicode proibidos:\n" + string.Join("\n", panelIconViolations));
        }

        [Test]
        public void StaticGuards_SessionAndSaveRepository_PersistCustomNpcShops()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string sessionPath = Path.Combine(assetsRoot, "Scripts", "Backend", "GameSession.cs");
            string saveRepoPath = Path.Combine(assetsRoot, "Scripts", "Backend", "SaveRepository.cs");

            Assert.IsTrue(File.Exists(sessionPath), $"GameSession.cs ausente: {sessionPath}");
            Assert.IsTrue(File.Exists(saveRepoPath), $"SaveRepository.cs ausente: {saveRepoPath}");

            string sessionCode = StripCSharpComments(File.ReadAllText(sessionPath));
            StringAssert.Contains("CustomNpcShops", sessionCode,
                "GameSession.cs deve declarar CustomNpcShops.");
            StringAssert.Contains("GetOrCreateCustomNpcShop", sessionCode,
                "GameSession.cs deve expor GetOrCreateCustomNpcShop.");

            string resetBody = ExtractMethodBody(sessionCode, "ResetCampaignIdentityForNewGame(");
            StringAssert.Contains("CustomNpcShops", resetBody,
                "GameSession.ResetCampaignIdentityForNewGame deve limpar CustomNpcShops.");

            string saveCode = StripCSharpComments(File.ReadAllText(saveRepoPath));
            string snapshotBody = ExtractMethodBody(saveCode, "class GameSaveSnapshot");
            StringAssert.Contains("CustomNpcShops", snapshotBody,
                "GameSaveSnapshot deve incluir CustomNpcShops.");

            string serializeBody = ExtractMethodBody(saveCode, "public string SerializeToJson(");
            StringAssert.Contains("CustomNpcShops", serializeBody,
                "SaveRepository.SerializeToJson deve capturar CustomNpcShops.");
            StringAssert.Contains("CloneCustomNpcShops", serializeBody,
                "SaveRepository.SerializeToJson deve clonar CustomNpcShops com seguranca.");

            string deserializeBody = ExtractMethodBody(saveCode, "public void DeserializeFromJson(");
            StringAssert.Contains("CustomNpcShops", deserializeBody,
                "SaveRepository.DeserializeFromJson deve restaurar CustomNpcShops.");
            StringAssert.Contains("RestoreCustomNpcShops", deserializeBody,
                "SaveRepository.DeserializeFromJson deve chamar session.RestoreCustomNpcShops.");
        }

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                string dir = seed;
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate)) return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts", "Core"))) return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static int ReadBigEndianInt32(byte[] buf, int offset)
        {
            return (buf[offset] << 24)
                 | (buf[offset + 1] << 16)
                 | (buf[offset + 2] << 8)
                 | buf[offset + 3];
        }

        private static bool ContainsColorTriple(string code, string tripleCsv)
        {
            if (code.Contains(tripleCsv, StringComparison.Ordinal))
                return true;

            string[] parts = tripleCsv.Split(',');
            if (parts.Length != 3) return false;

            float r = float.Parse(parts[0].Trim().TrimEnd('f', 'F'), CultureInfo.InvariantCulture);
            float g = float.Parse(parts[1].Trim().TrimEnd('f', 'F'), CultureInfo.InvariantCulture);
            float b = float.Parse(parts[2].Trim().TrimEnd('f', 'F'), CultureInfo.InvariantCulture);

            Regex colorRegex = new Regex(@"new\s+(?:UnityEngine\.)?Color\s*\(([^)]+)\)", RegexOptions.Compiled);
            foreach (Match m in colorRegex.Matches(code))
            {
                if (TryParseColorArgs(m.Groups[1].Value, out ParsedColor c))
                {
                    if (Math.Abs(c.R - r) <= 0.0005f
                        && Math.Abs(c.G - g) <= 0.0005f
                        && Math.Abs(c.B - b) <= 0.0005f)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        private static void AssertColorFieldExactNeutralRgb(string code, string fieldName, string context)
        {
            Regex fieldRegex = new Regex(
                @"\b" + Regex.Escape(fieldName) + @"\s*=\s*(?:new\s+(?:UnityEngine\.)?Color\s*\(([^)]+)\)|(?:UnityEngine\.)?Color\.black)",
                RegexOptions.Compiled);
            Match m = fieldRegex.Match(code);
            Assert.IsTrue(m.Success, $"{context}: atribuicao de cor '{fieldName}' nao encontrada.");

            if (!m.Groups[1].Success)
                return; // Color.black -> R==G==B==0

            Assert.IsTrue(TryParseColorArgs(m.Groups[1].Value, out ParsedColor c),
                $"{context}: nao foi possivel interpretar literal de cor para '{fieldName}': {m.Value}");
            Assert.AreEqual(c.R, c.G, 0.0001f, $"{context}: '{fieldName}' deve ser neutro (R==G), obtido ({c.R}, {c.G}, {c.B}).");
            Assert.AreEqual(c.G, c.B, 0.0001f, $"{context}: '{fieldName}' deve ser neutro (G==B), obtido ({c.R}, {c.G}, {c.B}).");
        }

        private static bool TryParseColorArgs(string argsCsv, out ParsedColor color)
        {
            color = default;
            string[] parts = argsCsv.Split(',');
            if (parts.Length < 3 || parts.Length > 4) return false;

            if (!TryParseFloatLiteral(parts[0], out float r)) return false;
            if (!TryParseFloatLiteral(parts[1], out float g)) return false;
            if (!TryParseFloatLiteral(parts[2], out float b)) return false;
            float a = 1f;
            if (parts.Length == 4 && !TryParseFloatLiteral(parts[3], out a)) return false;

            color = new ParsedColor { R = r, G = g, B = b, A = a };
            return true;
        }

        private static bool TryParseFloatLiteral(string token, out float value)
        {
            string trimmed = token.Trim().TrimEnd('f', 'F', 'd', 'D');
            return float.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLine = false;
            bool inBlock = false;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLine)
                {
                    if (c == '\n') { inLine = false; sb.Append('\n'); }
                    continue;
                }
                if (inBlock)
                {
                    if (c == '*' && next == '/') { inBlock = false; i++; }
                    else if (c == '\n') { sb.Append('\n'); }
                    continue;
                }
                if (inString)
                {
                    sb.Append(c);
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') { sb.Append(next); i++; continue; }
                        if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\' && i + 1 < source.Length) { sb.Append(next); i++; continue; }
                        if (c == '"') inString = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && i + 1 < source.Length) { sb.Append(next); i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLine = true; i++; continue; }
                if (c == '/' && next == '*') { inBlock = true; i++; continue; }
                if (c == '\'') { inChar = true; sb.Append(c); continue; }
                if (c == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Bloco/metodo nao encontrado: '{signatureMarker}'.");
            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Chave de abertura nao encontrada para: '{signatureMarker}'.");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') { i++; continue; }
                        if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '"') inString = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }
                if (c == '\'') { inChar = true; continue; }
                if (c == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    continue;
                }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }

            Assert.Fail($"Chave de fechamento nao encontrada para: '{signatureMarker}'.");
            return string.Empty;
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static List<string> FindForbiddenUnicodeViolationsInScript(string filePath)
        {
            var violations = new List<string>();
            string[] lines = File.ReadAllLines(filePath);
            string fileName = Path.GetFileName(filePath);

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (isVerbatim)
                            {
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            else
                            {
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            j++;
                        }
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }
                        foreach (Match m in UnicodeEscapeRegex.Matches(body))
                        {
                            string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                            int escCp = Convert.ToInt32(hex, 16);
                            if (IsForbiddenIconCodePoint(escCp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} escape U+{escCp:X4}");
                                break;
                            }
                        }
                        i = j;
                        continue;
                    }
                    i++;
                }
            }
            return violations;
        }
    }
}
