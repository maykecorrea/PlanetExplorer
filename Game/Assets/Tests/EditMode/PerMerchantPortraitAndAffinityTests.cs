using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    [TestFixture]
    public sealed class PerMerchantPortraitAndAffinityTests
    {
        private static readonly string[] AllAureaNexoSlotAndPortraitPairs =
        {
            "Npc_Chancellor_Conclave|npc_aurea_chanceler_aurelius|d2a2143b",
            "Npc_Clan_Herald|npc_aurea_arauto_valerius|a28c0157",
            "Npc_MasterBroker_Exchange|npc_aurea_corretor_valen|a9961265",
            "Npc_DockAdmiral_Starport|npc_aurea_almirante_kora|96560f61",
            "Npc_Archivist_Lyceum|npc_aurea_arquivista_selene|a6c27b70",
            "Npc_Magistrate_Contracts|npc_aurea_magistrada_lyra|ae48e026",
            "Npc_Bank_Magister_NE|npc_aurea_magister_orion|329c3cdc",
            "Npc_Apothecary_Alchemist_NW|npc_aurea_alquimista_lyria|7a454c5f",
            "Npc_Tavern_Master_SW|npc_aurea_mestre_cuca_thalor|b706f29c",
            "Npc_Forge_Artificer_SE|npc_aurea_artifice_solon|eab84204",
            "Npc_Plaza_Merchant_W|npc_aurea_mercador_emporio|4758318f",
            "Npc_Plaza_Guide_E|npc_cosmic_imperial_scholar|fd78da61",
            "Npc_Lyceum_Scholar_01|npc_aurea_erudito_observatorio|f37b024a",
            "Npc_Plaza_Sentinel_N|npc_citadel_sentinel|23196c21"
        };

        private static string ResolveAssetsRoot()
        {
            var seeds = new[]
            {
                Directory.GetCurrentDirectory(),
                AppContext.BaseDirectory
            };

            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int i = 0; i < 8 && !string.IsNullOrEmpty(dir); i++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(candidate))
                        return candidate;

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                        return direct;

                    dir = Path.GetDirectoryName(dir);
                }
            }

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadScript(params string[] relativeParts)
        {
            string path = ResolveAssetsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
                path = Path.Combine(path, relativeParts[i]);
            Assert.IsTrue(File.Exists(path), "Arquivo C# ausente: " + path);
            return File.ReadAllText(path);
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (ch == '\n')
                    {
                        inLineComment = false;
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inBlockComment)
                {
                    if (ch == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (ch == '\n')
                    {
                        sb.Append(ch);
                    }
                    continue;
                }

                if (inVerbatimString)
                {
                    sb.Append(ch);
                    if (ch == '"' && next == '"')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inVerbatimString = false;
                    }
                    continue;
                }

                if (inString)
                {
                    sb.Append(ch);
                    if (ch == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (inChar)
                {
                    sb.Append(ch);
                    if (ch == '\\' && i + 1 < source.Length)
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (ch == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(ch);
                    sb.Append(next);
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    sb.Append(ch);
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    sb.Append(ch);
                    continue;
                }

                sb.Append(ch);
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string code, string methodSignature)
        {
            int sigIdx = code.IndexOf(methodSignature, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, "Assinatura nao encontrada: " + methodSignature);

            int openBrace = code.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, "Corpo nao encontrado para: " + methodSignature);

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            for (int i = openBrace; i < code.Length; i++)
            {
                char ch = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';

                if (inVerbatim)
                {
                    if (ch == '"' && next == '"') { i++; continue; }
                    if (ch == '"') inVerbatim = false;
                    continue;
                }
                if (inString)
                {
                    if (ch == '\\') { i++; continue; }
                    if (ch == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (ch == '\\') { i++; continue; }
                    if (ch == '\'') inChar = false;
                    continue;
                }
                if (ch == '@' && next == '"') { inVerbatim = true; i++; continue; }
                if (ch == '"') { inString = true; continue; }
                if (ch == '\'') { inChar = true; continue; }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openBrace, i - openBrace + 1);
                }
            }

            Assert.Fail("Chaves desbalanceadas ao extrair metodo: " + methodSignature);
            return string.Empty;
        }

        private static string FormatThresholds(float[] thresholds)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < thresholds.Length; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append(thresholds[i].ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        private static void AssertValidPngSignature(string path)
        {
            Assert.IsTrue(File.Exists(path), "PNG ausente no disco: " + path);
            byte[] header = new byte[8];
            using (var fs = File.OpenRead(path))
            {
                int read = fs.Read(header, 0, 8);
                Assert.AreEqual(8, read, "PNG truncado: " + path);
            }
            Assert.AreEqual((byte)0x89, header[0], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x50, header[1], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x4E, header[2], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x47, header[3], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x0D, header[4], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x0A, header[5], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x1A, header[6], "Assinatura PNG invalida: " + path);
            Assert.AreEqual((byte)0x0A, header[7], "Assinatura PNG invalida: " + path);
        }

        [Test]
        public void MerchantAffinityRules_EachRealMerchantHasDistinctProfile()
        {
            string[] merchantIds =
            {
                KoorDwarfMerchantSystem.MerchantNpcId,
                AureaNexoShopCatalog.ApothecaryShopId,
                AureaNexoShopCatalog.GrandEmporiumShopId,
                AureaNexoShopCatalog.AetherForgeShopId
            };

            var seenProfileIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var seenThresholds = new HashSet<string>(StringComparer.Ordinal);
            var seenFavMultipliers = new HashSet<string>(StringComparer.Ordinal);
            var seenCaps = new HashSet<string>(StringComparer.Ordinal);
            var seenRates = new HashSet<float>();

            for (int i = 0; i < merchantIds.Length; i++)
            {
                var p = MerchantAffinityRules.ResolveProfileForNpc(merchantIds[i]);
                Assert.IsNotNull(p, "Perfil nulo para " + merchantIds[i]);
                Assert.AreNotEqual("merchant_default", p.ProfileId, "Mercador real nao pode cair no perfil padrao: " + merchantIds[i]);
                Assert.IsTrue(seenProfileIds.Add(p.ProfileId), "ProfileId duplicado: " + p.ProfileId);
                Assert.AreEqual(5, p.LevelThresholds.Length, "Perfil deve ter 5 limiares (Nv.1..5): " + p.ProfileId);
                Assert.IsTrue(seenThresholds.Add(FormatThresholds(p.LevelThresholds)),
                    "Limiares duplicados no perfil: " + p.ProfileId);
                Assert.IsTrue(seenFavMultipliers.Add(p.FavoriteCategoryXpMultiplier.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)),
                    "FavoriteCategoryXpMultiplier duplicado no perfil: " + p.ProfileId);
                seenCaps.Add(
                    p.SellXpPerTransactionCap.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)
                    + "|" + p.SellXpDailyCap.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
                seenRates.Add(p.BuyXpPerSovereign);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.SpecialtyLabelPt), "SpecialtyLabelPt vazio: " + p.ProfileId);
                Assert.IsFalse(string.IsNullOrWhiteSpace(p.SpecialtyLabelEn), "SpecialtyLabelEn vazio: " + p.ProfileId);
            }

            Assert.GreaterOrEqual(seenCaps.Count, 3, "Perfis reais devem diferenciar tetos de venda (tx/diario).");
            Assert.GreaterOrEqual(seenRates.Count, 3, "Perfis reais devem diferenciar BuyXpPerSovereign.");

            NpcMerchantShop[] realShops =
            {
                new KoorDwarfMerchantSystem(),
                AureaNexoShopCatalog.CreateApothecaryShop(),
                AureaNexoShopCatalog.CreateGrandEmporiumShop(),
                AureaNexoShopCatalog.CreateAetherForgeShop()
            };

            for (int i = 0; i < realShops.Length; i++)
            {
                var shop = realShops[i];
                shop.AddAffinityXp(100000f);
                Assert.AreEqual(NpcMerchantShop.MaxAffinityLevel, shop.AffinityLevel, shop.NpcId + " deve atingir Nv.5.");
                float maxMultiplierAfterDiscount = 1f - (shop.AffinityDiscountPercent / 100f);
                Assert.GreaterOrEqual(
                    maxMultiplierAfterDiscount,
                    NpcMerchantShop.GlobalSellBackRatio,
                    "Desconto Nv.5 nao pode permitir arbitragem em " + shop.NpcId);

                Assert.IsNotNull(shop.Stock, "Estoque nulo em " + shop.NpcId);
                Assert.Greater(shop.Stock.Count, 0, "Estoque vazio em " + shop.NpcId);
                for (int s = 0; s < shop.Stock.Count; s++)
                {
                    var entry = shop.Stock[s];
                    int buyLv5 = shop.GetEffectiveBuyUnitPrice(entry);
                    int sellBack = NpcMerchantShop.ComputeSellValue(entry.NormalBasePrice);
                    Assert.GreaterOrEqual(
                        buyLv5,
                        sellBack,
                        "Arbitragem detectada em " + shop.NpcId + " item " + entry.ItemId + ": compra Lv5=" + buyLv5 + " < venda=" + sellBack);
                }
            }
        }

        [Test]
        public void NpcMerchantShops_AffinityIsCompletelyIndependentAcrossMerchants()
        {
            var store = new List<NpcMerchantShop>();
            var apothecary = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.ApothecaryShopId);
            var emporium = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.GrandEmporiumShopId);
            var forge = AureaNexoShopCatalog.GetOrCreateShop(store, AureaNexoShopCatalog.AetherForgeShopId);
            var koor = new KoorDwarfMerchantSystem();

            Assert.AreEqual(3, store.Count, "CustomNpcShops deve manter as 3 lojas distintas de Aurea-Nexo.");

            // Compra e venda apenas na Botica Cosmica (Lyria) nao pode vazar para nenhum outro mercador.
            const int spendVolume = 1000;
            apothecary.RecordTradeAffinity(spendVolume, ItemCategory.Consumable);
            var sellUnits = new List<KeyValuePair<EquipmentRarityTier, int>>
            {
                new KeyValuePair<EquipmentRarityTier, int>(EquipmentRarityTier.Rare, 2)
            };
            float apothecarySellGain = apothecary.RecordSellAffinity(sellUnits, 5100, ItemCategory.Consumable);

            Assert.Greater(apothecary.AffinityXp, 0f);
            Assert.Greater(apothecarySellGain, 0f);
            Assert.AreEqual(0f, emporium.AffinityXp, "Emporio nao pode herdar XP da Botica.");
            Assert.AreEqual(1, emporium.AffinityLevel);
            Assert.AreEqual(0f, forge.AffinityXp, "Forja Aether nao pode herdar XP da Botica.");
            Assert.AreEqual(1, forge.AffinityLevel);
            Assert.AreEqual(0f, koor.AffinityXp, "Gurim Korr nao pode herdar XP da Botica.");
            Assert.AreEqual(1, koor.AffinityLevel);

            // Sync preserva afinidade e estado diario da Forja Aether, Botica e Emporio.
            float savedApothecaryXp = apothecary.AffinityXp;
            float savedApothecarySellToday = apothecary.SellXpToday;
            AureaNexoShopCatalog.SyncApothecaryStock(apothecary);
            Assert.AreEqual(savedApothecaryXp, apothecary.AffinityXp, 0.0001f);
            Assert.AreEqual(savedApothecarySellToday, apothecary.SellXpToday, 0.0001f);

            forge.RecordTradeAffinity(600, ItemCategory.Ore);
            float savedForgeXp = forge.AffinityXp;
            AureaNexoShopCatalog.SyncAetherForgeStock(forge);
            Assert.AreEqual(savedForgeXp, forge.AffinityXp, 0.0001f);
            Assert.AreEqual(0f, emporium.AffinityXp, "Emporio nao pode herdar XP da Forja Aether.");
            Assert.AreEqual(0f, koor.AffinityXp, "Koor nao pode herdar XP da Forja Aether.");

            // Penalidade hostil so vale para quem permite offset hostil (Koor); Lyria permanece imune.
            apothecary.ApplyAffinityLevelPenaltyToHostile();
            Assert.GreaterOrEqual(apothecary.AffinityLevel, 1, "Lyria nao permite offset hostil.");
            koor.ApplyAffinityLevelPenaltyToHostile();
            Assert.AreEqual(NpcMerchantShop.MinAffinityLevel, koor.AffinityLevel, "Gurim Korr permite offset hostil.");

            // Bonus de pocoes/consumiveis acelera Lyria muito mais que Emporio no mesmo gasto em SOB.
            var freshApothecary = AureaNexoShopCatalog.CreateApothecaryShop();
            var freshEmporium = AureaNexoShopCatalog.CreateGrandEmporiumShop();
            freshApothecary.RecordTradeAffinity(500, ItemCategory.Consumable);
            freshEmporium.RecordTradeAffinity(500, ItemCategory.Consumable);

            Assert.Greater(
                freshApothecary.AffinityXp,
                freshEmporium.AffinityXp,
                "Bonus de pocoes deve render mais XP na Botica (Lyria) do que no Emporio.");
            Assert.Greater(
                freshApothecary.GetAffinityProgress01(),
                freshEmporium.GetAffinityProgress01(),
                "Bonus de pocoes deve avancar a barra de afinidade de Lyria mais rapido que a do Emporio.");
            Assert.AreEqual(45f, freshApothecary.AffinityXp, 0.001f, "500 * 0.06 * 1.50 = 45 XP na Botica.");
            Assert.AreEqual(20f, freshEmporium.AffinityXp, 0.001f, "500 * 0.04 * 1.00 = 20 XP no Emporio.");
        }

        [Test]
        public void CharacterPortraitCatalog_ResolvesAllAureaNexoNpcsAndMerchants()
        {
            string assetsRoot = ResolveAssetsRoot();
            string cutoutDir = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Portraits", "Cutout");
            string charsDir = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Portraits", "Characters");

            var seenAssets = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < AllAureaNexoSlotAndPortraitPairs.Length; i++)
            {
                string[] parts = AllAureaNexoSlotAndPortraitPairs[i].Split('|');
                string slotId = parts[0];
                string npcId = parts[1];
                string expectedPortraitId = parts[2];
                string expectedAsset = "char_portrait_" + expectedPortraitId;

                Assert.AreEqual(expectedAsset, CharacterPortraitCatalog.ResolveAssetName(slotId), "SlotId mismatch: " + slotId);
                Assert.AreEqual(expectedAsset, CharacterPortraitCatalog.ResolveAssetName(npcId), "NpcId mismatch: " + npcId);
                Assert.IsTrue(seenAssets.Add(expectedAsset), "Retrato duplicado entre os 14 NPCs de Aurea-Nexo: " + expectedAsset);

                string cutoutPng = Path.Combine(cutoutDir, expectedAsset + "_cut.png");
                AssertValidPngSignature(cutoutPng);

                string basePng = Path.Combine(charsDir, expectedAsset + ".png");
                string baseJpg = Path.Combine(charsDir, expectedAsset + ".jpg");
                Assert.IsTrue(
                    File.Exists(basePng) || File.Exists(baseJpg),
                    "Retrato base (.png ou .jpg) ausente em Characters/ para " + expectedAsset);
            }

            Assert.AreEqual(14, seenAssets.Count, "Todos os 14 NPCs de Aurea-Nexo devem ter retratos unicos.");

            // As 3 lojas de Aurea-Nexo resolvem para o retrato do seu proprio dono.
            Assert.AreEqual("char_portrait_7a454c5f", CharacterPortraitCatalog.ResolveAssetName(AureaNexoShopCatalog.ApothecaryShopId));
            Assert.AreEqual("char_portrait_4758318f", CharacterPortraitCatalog.ResolveAssetName(AureaNexoShopCatalog.GrandEmporiumShopId));
            Assert.AreEqual("char_portrait_eab84204", CharacterPortraitCatalog.ResolveAssetName(AureaNexoShopCatalog.AetherForgeShopId));

            // Gurim Korr permanece no seu proprio retrato oficial.
            Assert.AreEqual(
                CharacterPortraitCatalog.DwarfCanonicalAsset,
                CharacterPortraitCatalog.ResolveAssetName(KoorDwarfMerchantSystem.MerchantNpcId));
        }

        [Test]
        public void StaticGuards_NoHardcodedDwarfOrValeriusPortraitLeak()
        {
            // 1. UniversalNpcShopView: FallbackPortraitKey antes de npc_dwarf_blacksmith_portrait e anao guardado por IsDwarfShop.
            string shopView = StripCSharpComments(ReadScript("Scripts", "Presentation", "UI", "UniversalNpcShopView.cs"));
            string buildPortraitBody = ExtractMethodBody(shopView, "private VisualElement BuildOrnateCircularPortrait()");
            int fallbackKeyIdx = buildPortraitBody.IndexOf("FallbackPortraitKey", StringComparison.Ordinal);
            int dwarfAssetIdx = buildPortraitBody.IndexOf("npc_dwarf_blacksmith_portrait", StringComparison.Ordinal);
            Assert.GreaterOrEqual(fallbackKeyIdx, 0, "BuildOrnateCircularPortrait deve resolver _theme.FallbackPortraitKey.");
            Assert.GreaterOrEqual(dwarfAssetIdx, 0, "BuildOrnateCircularPortrait deve manter fallback do anao apenas guardado.");
            Assert.Less(fallbackKeyIdx, dwarfAssetIdx, "FallbackPortraitKey deve vir antes de npc_dwarf_blacksmith_portrait.");
            StringAssert.Contains("IsDwarfShop(", buildPortraitBody,
                "Fallback npc_dwarf_blacksmith_portrait deve estar protegido por IsDwarfShop(...).");

            // 2. DwarfMerchantAndBlacksmithModal: Close() zera todos os campos _vendor*.
            string dwarfModal = StripCSharpComments(ReadScript("Scripts", "Presentation", "UI", "DwarfMerchantAndBlacksmithModal.cs"));
            string closeBody = ExtractMethodBody(dwarfModal, "public void Close()");
            string[] vendorFields =
            {
                "_vendorNpcId",
                "_vendorDisplayName",
                "_vendorSubtitle",
                "_vendorPortraitPath",
                "_vendorPortraitKey",
                "_vendorShopProvider",
                "_vendorThemeOverride"
            };
            for (int i = 0; i < vendorFields.Length; i++)
            {
                StringAssert.Contains(vendorFields[i] + " = null;", closeBody,
                    "DwarfMerchantAndBlacksmithModal.Close() deve resetar " + vendorFields[i] + " para null.");
            }

            // 3. PartyDialogueBoxPanel: rastreia _valeriusTexKey e nao usa "V" como inicial padrao de NPC.
            string dialoguePanel = StripCSharpComments(ReadScript("Scripts", "Presentation", "Party", "PartyDialogueBoxPanel.cs"));
            StringAssert.Contains("private string _valeriusTexKey", dialoguePanel,
                "PartyDialogueBoxPanel deve rastrear _valeriusTexKey.");
            StringAssert.Contains("string.Equals(_valeriusTexKey, portraitKey", dialoguePanel,
                "Reuso de _valeriusTex deve validar _valeriusTexKey contra portraitKey.");
            StringAssert.DoesNotContain("ApplyPortrait(_leftRaw, _leftFallback, leftTex, \"V\")", dialoguePanel,
                "Fallback de inicial de NPC nao pode ser \"V\" fixo.");
            StringAssert.DoesNotContain("? \"V\"", dialoguePanel,
                "Fallback de inicial de NPC nao pode usar \"V\" como padrao.");
            StringAssert.DoesNotContain(": \"V\"", dialoguePanel,
                "Fallback de inicial de NPC nao pode usar \"V\" como padrao.");

            // 4. AureaNexoRuntimeController: OpenImperialForgeModal passa AetherForgeShopId ao abrir a forja.
            string aureaCtrl = StripCSharpComments(ReadScript("Scripts", "Presentation", "AureaNexo", "AureaNexoRuntimeController.cs"));
            string openForgeBody = ExtractMethodBody(aureaCtrl, "private void OpenImperialForgeModal()");
            StringAssert.Contains("AetherForgeShopId", openForgeBody,
                "OpenImperialForgeModal deve passar AureaNexoShopCatalog.AetherForgeShopId.");
            StringAssert.Contains("CreateAetherForgeShop", openForgeBody,
                "OpenImperialForgeModal deve criar a loja dedicada via CreateAetherForgeShop.");
            StringAssert.Contains("SyncAetherForgeStock", openForgeBody,
                "OpenImperialForgeModal deve sincronizar o estoque via SyncAetherForgeStock.");
            StringAssert.Contains("CreateAureaAetherForge", openForgeBody,
                "OpenImperialForgeModal deve aplicar o tema CreateAureaAetherForge.");
        }
    }
}
