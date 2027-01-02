using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Base;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Farming;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Core.TimeEvents;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suíte abrangente de contrato e integração ponta a ponta (100% PureCore · zero UnityEngine/Backend refs
    /// para execução direta no CI e no PureCoreEditMode) validando:
    /// 1) Separação completa de itens agrícolas/pecuários (FarmStacks, 0 kg / 0 slots na mochila) e Pets (OwnedPetIds),
    ///    upgrade/migração de saves legados com preservação de ItemQuality e lockstep 1:1 da mochila,
    ///    todos os motores Core de Fazenda/Pecuária/Cozinha/Forja/Quartel/Comércio/Lojas operando sobre FarmStacks,
    ///    localização nos 7 idiomas e contrato de exportação do dashboard.
    /// 2) Contratos completos de fonte para Presentation UI (SplitCharacterModalPanel + InventoryTabs + FarmTab +
    ///    PartyRosterAndAutoLevel + GameHUDController), USS (FarmInventoryTab.uss), PNGs reais e .meta GUIDs únicos.
    /// </summary>
    [TestFixture]
    public sealed class FarmInventoryCompartmentTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static readonly string[] FarmItemIds =
        {
            "seed_turnip",
            "seed_moonwheat",
            "seed_solarpepper",
            "seed_crystalberry",
            "crop_turnip",
            "crop_moonwheat",
            "crop_solarpepper",
            "crop_crystalberry",
            "prod_milk",
            "prod_egg",
            "prod_wool",
            "item_fertilizer",
            "item_animal_feed",
            "item_medkit"
        };

        private static string ResolveGameAssetsRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                        return candidate;
                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                        return direct;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadRelativeAssetFile(params string[] relativeParts)
        {
            string[] allParts = new string[relativeParts.Length + 1];
            allParts[0] = ResolveGameAssetsRoot();
            Array.Copy(relativeParts, 0, allParts, 1, relativeParts.Length);
            string fullPath = Path.Combine(allParts);
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo obrigatorio ausente: {fullPath}");
            return File.ReadAllText(fullPath);
        }

        private static string ExtractSlice(string source, string startMarker, string endMarker)
        {
            int start = source.IndexOf(startMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, $"Marcador inicial ausente: '{startMarker}'");
            int end = source.IndexOf(endMarker, start + startMarker.Length, StringComparison.Ordinal);
            Assert.Greater(end, start, $"Marcador final '{endMarker}' ausente apos '{startMarker}'");
            return source.Substring(start, end - start);
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Assinatura ausente: '{signatureMarker}'");
            int braceOpen = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(braceOpen, 0, $"Bloco '{{' ausente para: '{signatureMarker}'");

            int depth = 0;
            bool inStr = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = braceOpen; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (ch == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (ch == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inStr)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && next == '"') { i++; continue; }
                        if (ch == '"') { inStr = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (ch == '\\') { i++; continue; }
                        if (ch == '"') { inStr = false; }
                    }
                    continue;
                }
                if (inChar)
                {
                    if (ch == '\\') { i++; continue; }
                    if (ch == '\'') { inChar = false; }
                    continue;
                }

                if (ch == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (ch == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (ch == '@' && next == '"') { inStr = true; inVerbatim = true; i++; continue; }
                if (ch == '"') { inStr = true; inVerbatim = false; continue; }
                if (ch == '\'') { inChar = true; continue; }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(sigIdx, i - sigIdx + 1);
                }
            }

            Assert.Fail($"Fechamento '}}' nao encontrado para: '{signatureMarker}'");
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

        private static bool IsArabicPresentationForm(int cp)
        {
            return (cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF);
        }

        private static void AssertNoForbiddenGlyphs(string text, string context, bool checkArabicPresForms = true)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"Texto vazio em {context}");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo proibido U+{cp:X4} encontrado em {context}: '{text}'");
                if (checkArabicPresForms)
                {
                    Assert.IsFalse(IsArabicPresentationForm(cp),
                        $"Arabic Presentation Form U+{cp:X4} encontrado em {context}: '{text}'");
                }
            }
        }

        private static List<string> FindForbiddenUnicodeIconsInScriptStringLiterals(string source, string fileLabel)
        {
            var violations = new List<string>();
            string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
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
                                violations.Add($"{fileLabel}:{lineIdx + 1} U+{cp:X4}");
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

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", " ", RegexOptions.Compiled);
        }

        private static void AssertNoDarkBlueCastColorsInCSharp(string source, string fileLabel)
        {
            var colorRx = new Regex(
                @"new\s+Color\s*\(\s*([0-9]*\.?[0-9]+)f?\s*,\s*([0-9]*\.?[0-9]+)f?\s*,\s*([0-9]*\.?[0-9]+)f?(?:\s*,\s*[0-9]*\.?[0-9]+f?)?\s*\)",
                RegexOptions.Compiled);
            string[] lines = source.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;
                int cIdx = line.IndexOf("//", StringComparison.Ordinal);
                string codeLine = cIdx >= 0 ? line.Substring(0, cIdx) : line;

                foreach (Match m in colorRx.Matches(codeLine))
                {
                    float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (r < 0.2f && g < 0.2f && b < 0.2f)
                    {
                        Assert.LessOrEqual(b - r, 0.0101f,
                            $"{fileLabel}:{lineIdx + 1} possui tom azul-lavado escuro Color({r}, {g}, {b}).");
                    }
                }
            }
        }

        // =====================================================================
        // 1. Starter State & GameSession Backend Contract
        // =====================================================================

        [Test]
        public void StarterState_AndGameSessionContract_SeparateFarmItemsAndPets_FromAdventureBag()
        {
            // 1) SeedStarterItems (Core) e kit inicial exato de GameSession.SeedStarterState
            var seedOnlyInv = new InventorySystem();
            seedOnlyInv.SeedStarterItems();
            Assert.AreEqual(5, seedOnlyInv.GetFarmCount("seed_turnip"));
            Assert.AreEqual(5, seedOnlyInv.GetCount("seed_turnip"));
            Assert.AreEqual(0, seedOnlyInv.Stacks.Count, "SeedStarterItems nao deve colocar sementes em Stacks");
            Assert.AreEqual(0, seedOnlyInv.GridPlacements.Count, "SeedStarterItems nao deve ocupar GridPlacements");
            Assert.AreEqual(0f, seedOnlyInv.CurrentWeight, 0.0001f);

            var inv = new InventorySystem();
            // Itens de Fazenda iniciais (GameSession.SeedStarterState L777-780)
            Assert.IsTrue(inv.AddItem("seed_turnip", 8));
            Assert.IsTrue(inv.AddItem("seed_moonwheat", 4));
            Assert.IsTrue(inv.AddItem("item_animal_feed", 6));
            Assert.IsTrue(inv.AddItem("item_fertilizer", 2));

            // Itens de Nave, Pocoes, Bebidas, Comidas e Recursos iniciais (GameSession.SeedStarterState L781-798)
            var nonFarmStarter = new[]
            {
                new KeyValuePair<string, int>("item_warp_fuel", 2),
                new KeyValuePair<string, int>("pot_heal", 2),
                new KeyValuePair<string, int>("pot_fury_t1", 2),
                new KeyValuePair<string, int>("pot_arcane_t1", 2),
                new KeyValuePair<string, int>("pot_iron_t1", 2),
                new KeyValuePair<string, int>("pot_vital_regen", 2),
                new KeyValuePair<string, int>("pot_haste_t1", 1),
                new KeyValuePair<string, int>("pot_panacea", 1),
                new KeyValuePair<string, int>("pot_xp_boost", 1),
                new KeyValuePair<string, int>("pot_crystal_luck", 1),
                new KeyValuePair<string, int>("drink_purified_water", 2),
                new KeyValuePair<string, int>("drink_electrolyte_flask", 1),
                new KeyValuePair<string, int>("drink_cosmic_espresso", 1),
                new KeyValuePair<string, int>("food_travel_ration", 2),
                new KeyValuePair<string, int>("food_reactor_biscuit", 1),
                new KeyValuePair<string, int>("res_metals", 10),
                new KeyValuePair<string, int>("res_organic", 10),
                new KeyValuePair<string, int>("res_minerals", 10)
            };

            double expectedBagWeight = 0d;
            foreach (var kv in nonFarmStarter)
            {
                Assert.IsTrue(inv.AddItem(kv.Key, kv.Value), $"Falha ao adicionar item inicial da mochila '{kv.Key}'");
                var def = ItemCatalog.Get(kv.Key);
                Assert.IsNotNull(def, $"Definicao ausente para '{kv.Key}'");
                Assert.IsFalse(InventorySystem.IsFarmItem(def), $"Item de mochila '{kv.Key}' nao deve ser IsFarmItem");
                Assert.IsFalse(InventorySystem.IsPetItem(kv.Key), $"Item de mochila '{kv.Key}' nao deve ser Pet");
                expectedBagWeight += Math.Max(0d, (double)def.Weight) * kv.Value;
            }

            // Pets iniciais (GameSession.SeedStarterState L801-803)
            Assert.IsTrue(inv.AddItem("pet_pug", 1));
            Assert.IsTrue(inv.AddItem("pet_roundrover", 1));
            Assert.IsTrue(inv.AddItem("pet_spacesgip", 1));

            // ZERO farm items e ZERO pets em Stacks ou GridPlacements
            Assert.IsFalse(inv.Stacks.Any(s => InventorySystem.IsFarmItem(s.ItemId) || InventorySystem.IsPetItem(s.ItemId)),
                "Nenhum item de Fazenda ou Pet pode residir em Inventory.Stacks");
            Assert.IsFalse(inv.GridPlacements.Any(p => InventorySystem.IsFarmItem(p.ItemId) || InventorySystem.IsPetItem(p.ItemId)),
                "Nenhum item de Fazenda ou Pet pode residir em Inventory.GridPlacements");

            // FarmStacks + OwnedPetIds completos e peso da mochila exatamente igual ao dos itens de aventura
            Assert.AreEqual(4, inv.DistinctFarmVarietyCount);
            Assert.AreEqual(20, inv.TotalFarmItemQuantity);
            Assert.AreEqual(8, inv.GetFarmCount("seed_turnip"));
            Assert.AreEqual(4, inv.GetFarmCount("seed_moonwheat"));
            Assert.AreEqual(6, inv.GetFarmCount("item_animal_feed"));
            Assert.AreEqual(2, inv.GetFarmCount("item_fertilizer"));

            Assert.AreEqual(3, inv.OwnedPetIds.Count);
            CollectionAssert.AreEquivalent(new[] { "pet_pug", "pet_roundrover", "pet_spacesgip" }, inv.OwnedPetIds);

            Assert.AreEqual(nonFarmStarter.Length, inv.Stacks.Count);
            Assert.AreEqual(inv.Stacks.Count, inv.GridPlacements.Count);
            foreach (var kv in nonFarmStarter)
            {
                Assert.IsTrue(inv.Stacks.Any(s => s.ItemId == kv.Key && s.Quantity == kv.Value),
                    $"Item nao-fazenda '{kv.Key}' deve permanecer em Stacks");
                Assert.IsTrue(inv.GridPlacements.Any(p => p.ItemId == kv.Key && p.Quantity == kv.Value),
                    $"Item nao-fazenda '{kv.Key}' deve permanecer em GridPlacements");
            }
            Assert.AreEqual((float)Math.Round(expectedBagWeight, 2), inv.CurrentWeight, 0.001f,
                "Itens da Fazenda e Pets devem contribuir exatamente 0 kg ao peso da mochila");

            // Verificacao de todos os 14 IDs oficiais da Fazenda no catalogo
            foreach (string farmId in FarmItemIds)
            {
                var fDef = ItemCatalog.Get(farmId);
                Assert.IsNotNull(fDef, $"Item oficial de Fazenda ausente: {farmId}");
                Assert.IsTrue(InventorySystem.IsFarmItem(fDef), $"{farmId} deve ser IsFarmItem");
                Assert.AreEqual(InventoryItemTypeFilter.Farming, InventorySystem.ClassifyItemType(fDef), farmId);
                Assert.AreNotEqual(InventoryItemTypeFilter.Potions, InventorySystem.ClassifyItemType(fDef), farmId);
            }

            // 2) Contrato de fonte do Backend GameSession.cs
            string sessionSrc = ReadRelativeAssetFile("Scripts", "Backend", "GameSession.cs");
            StringAssert.DoesNotContain("\"tool_hoe\"", sessionSrc);
            StringAssert.DoesNotContain("\"tool_can\"", sessionSrc);

            string seedStarterBody = ExtractMethodBody(sessionSrc, "private void SeedStarterState(");
            StringAssert.Contains("Inventory.AddItem(\"seed_turnip\", 8);", seedStarterBody);
            StringAssert.Contains("Inventory.AddItem(\"seed_moonwheat\", 4);", seedStarterBody);
            StringAssert.Contains("Inventory.AddItem(\"item_animal_feed\", 6);", seedStarterBody);
            StringAssert.Contains("Inventory.AddItem(\"item_fertilizer\", 2);", seedStarterBody);
            StringAssert.Contains("Inventory.AddItem(\"item_warp_fuel\", 2);", seedStarterBody);
            StringAssert.Contains("Inventory.AddItem(\"pet_spacesgip\", 1);", seedStarterBody);

            string restoreBody = ExtractMethodBody(sessionSrc, "public void RestoreCoreState(");
            StringAssert.Contains("Inventory.FarmStacks ??= new List<ItemStack>();", restoreBody);
            StringAssert.Contains("Inventory.MigratePetsFromBag();", restoreBody);
            StringAssert.Contains("Inventory.MigrateFarmItemsFromBag();", restoreBody);

            string farmToolBody = ExtractMethodBody(sessionSrc, "public ActionResult PerformFarmTool(");
            StringAssert.Contains("FarmingEngine.FertilizePlot(", farmToolBody);
            StringAssert.Contains("FarmingEngine.PlantSeed(", farmToolBody);
            StringAssert.Contains("FarmingEngine.Harvest(", farmToolBody);
        }

        // =====================================================================
        // 2. Legacy Save Upgrade (SaveRepository Contract + Bag Migration)
        // =====================================================================

        [Test]
        public void LegacySaveUpgrade_SaveRepositoryContract_AndMigration_PreservesQualitiesAndLockstep()
        {
            // 1) Contrato de fonte do SaveRepository.cs (SerializeToJson -> DeserializeFromJson)
            string saveSrc = ReadRelativeAssetFile("Scripts", "Backend", "SaveRepository.cs");
            string serializeBody = ExtractMethodBody(saveSrc, "public string SerializeToJson(");
            StringAssert.Contains("snap.Inventory.OwnedPetIds", serializeBody,
                "SerializeToJson deve garantir OwnedPetIds nao-nulo antes de JsonUtility.ToJson.");
            StringAssert.Contains("snap.Inventory.FarmStacks ??= new List<ItemStack>();", serializeBody,
                "SerializeToJson deve garantir FarmStacks nao-nulo antes de JsonUtility.ToJson.");
            StringAssert.Contains("JsonUtility.ToJson(snap", serializeBody);

            string deserializeBody = ExtractMethodBody(saveSrc, "public void DeserializeFromJson(");
            StringAssert.Contains("snap.Inventory.OwnedPetIds", deserializeBody,
                "DeserializeFromJson deve inicializar OwnedPetIds antes da migracao.");
            StringAssert.Contains("snap.Inventory.FarmStacks ??= new List<ItemStack>();", deserializeBody,
                "DeserializeFromJson deve inicializar FarmStacks antes da migracao.");
            int petMigIdx = deserializeBody.IndexOf("snap.Inventory.MigratePetsFromBag();", StringComparison.Ordinal);
            int farmMigIdx = deserializeBody.IndexOf("snap.Inventory.MigrateFarmItemsFromBag();", StringComparison.Ordinal);
            int restoreIdx = deserializeBody.IndexOf("session.RestoreCoreState(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(petMigIdx, 0, "DeserializeFromJson deve chamar MigratePetsFromBag.");
            Assert.Greater(farmMigIdx, petMigIdx, "DeserializeFromJson deve chamar MigrateFarmItemsFromBag apos MigratePetsFromBag.");
            Assert.Greater(restoreIdx, farmMigIdx, "DeserializeFromJson deve migrar pets e fazenda antes de RestoreCoreState.");

            // 2) Simulacao fiel de save legado com itens de Fazenda + Pets + Mochila em lockstep 1:1 + OverflowMailbox
            var potDef = ItemCatalog.Get("pot_heal");
            var swordDef = ItemCatalog.Get("eq_sword_iron");
            var foodDef = ItemCatalog.Get("food_reactor_biscuit");
            var drinkDef = ItemCatalog.Get("drink_purified_water");
            var warpDef = ItemCatalog.Get("item_warp_fuel");
            var resDef = ItemCatalog.Get("res_metals");
            Assert.IsNotNull(potDef);
            Assert.IsNotNull(swordDef);
            Assert.IsNotNull(foodDef);
            Assert.IsNotNull(drinkDef);
            Assert.IsNotNull(warpDef);
            Assert.IsNotNull(resDef);

            var legacyInv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            void InjectLegacy(string pid, string id, ItemQuality q, int qty, int gx, int gy, int w = 1, int h = 1)
            {
                legacyInv.Stacks.Add(new ItemStack { ItemId = id, Quality = q, Quantity = qty });
                legacyInv.GridPlacements.Add(new InventoryGridPlacement
                {
                    PlacementId = pid,
                    ItemId = id,
                    Quality = q,
                    Quantity = qty,
                    GridX = gx,
                    GridY = gy,
                    Width = w,
                    Height = h
                });
            }

            InjectLegacy("p0", "pet_pug", ItemQuality.Normal, 1, 0, 0, 2, 1);
            InjectLegacy("p1", "seed_turnip", ItemQuality.Normal, 8, 2, 0);
            InjectLegacy("p2", "pot_heal", ItemQuality.Normal, 3, 3, 0, Math.Max(1, potDef.GridWidth), Math.Max(1, potDef.GridHeight));
            InjectLegacy("p3", "crop_moonwheat", ItemQuality.Gold, 5, 4, 0);
            InjectLegacy("p4", "crop_moonwheat", ItemQuality.Cosmic, 2, 5, 0);
            InjectLegacy("p5", "eq_sword_iron", ItemQuality.Silver, 1, 6, 0, Math.Max(1, swordDef.GridWidth), Math.Max(1, swordDef.GridHeight));
            InjectLegacy("p6", "pet_spacesgip", ItemQuality.Normal, 1, 8, 0, 2, 1);
            InjectLegacy("p7", "item_fertilizer", ItemQuality.Normal, 4, 0, 2);
            InjectLegacy("p8", "food_reactor_biscuit", ItemQuality.Normal, 2, 1, 2, Math.Max(1, foodDef.GridWidth), Math.Max(1, foodDef.GridHeight));
            InjectLegacy("p9", "prod_milk", ItemQuality.Silver, 3, 2, 2);
            InjectLegacy("p10", "drink_purified_water", ItemQuality.Normal, 2, 3, 2, Math.Max(1, drinkDef.GridWidth), Math.Max(1, drinkDef.GridHeight));
            InjectLegacy("p11", "item_warp_fuel", ItemQuality.Normal, 2, 4, 2, Math.Max(1, warpDef.GridWidth), Math.Max(1, warpDef.GridHeight));
            InjectLegacy("p12", "res_metals", ItemQuality.Normal, 10, 5, 2, Math.Max(1, resDef.GridWidth), Math.Max(1, resDef.GridHeight));

            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "pet_roundrover", Quality = ItemQuality.Normal, Quantity = 1 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "item_animal_feed", Quality = ItemQuality.Normal, Quantity = 6 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "item_medkit", Quality = ItemQuality.Normal, Quantity = 2 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "crop_crystalberry", Quality = ItemQuality.Cosmic, Quantity = 3 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "ore_iron", Quality = ItemQuality.Normal, Quantity = 4 });

            int movedPets = legacyInv.MigratePetsFromBag();
            int movedFarm = legacyInv.MigrateFarmItemsFromBag();
            Assert.AreEqual(3, movedPets, "2 pets na grade + 1 pet no OverflowMailbox");
            Assert.AreEqual(33, movedFarm, "8+5+2+4+3 na grade + 6+2+3 no OverflowMailbox");

            // Idempotencia: segunda execucao nao altera nem duplica nada
            Assert.AreEqual(0, legacyInv.MigratePetsFromBag());
            Assert.AreEqual(0, legacyInv.MigrateFarmItemsFromBag());

            // Validacao do lockstep 1:1 restante e zero vazamentos
            Assert.AreEqual(6, legacyInv.Stacks.Count);
            Assert.AreEqual(legacyInv.Stacks.Count, legacyInv.GridPlacements.Count);
            for (int i = 0; i < legacyInv.Stacks.Count; i++)
            {
                var st = legacyInv.Stacks[i];
                var pl = legacyInv.GridPlacements[i];
                Assert.IsFalse(InventorySystem.IsFarmItem(st.ItemId), $"Item de fazenda residual em Stacks: {st.ItemId}");
                Assert.IsFalse(InventorySystem.IsPetItem(st.ItemId), $"Pet residual em Stacks: {st.ItemId}");
                Assert.AreEqual(st.ItemId, pl.ItemId);
                Assert.AreEqual(st.Quality, pl.Quality);
                Assert.AreEqual(st.Quantity, pl.Quantity);
            }

            // Coordenadas dos itens nao-fazenda preservadas pelo lockstep
            Assert.AreEqual(3, legacyInv.GridPlacements[0].GridX); // pot_heal
            Assert.AreEqual(6, legacyInv.GridPlacements[1].GridX); // eq_sword_iron
            Assert.AreEqual(1, legacyInv.GridPlacements[2].GridX); // food_reactor_biscuit
            Assert.AreEqual(3, legacyInv.GridPlacements[3].GridX); // drink_purified_water
            Assert.AreEqual(4, legacyInv.GridPlacements[4].GridX); // item_warp_fuel
            Assert.AreEqual(5, legacyInv.GridPlacements[5].GridX); // res_metals

            // OverflowMailbox mantem apenas ore_iron
            Assert.AreEqual(1, legacyInv.OverflowMailbox.Count);
            Assert.AreEqual("ore_iron", legacyInv.OverflowMailbox[0].ItemId);
            Assert.AreEqual(4, legacyInv.OverflowMailbox[0].Quantity);

            // Pets e qualidades agricolas preservados integralmente
            CollectionAssert.AreEquivalent(new[] { "pet_pug", "pet_spacesgip", "pet_roundrover" }, legacyInv.OwnedPetIds);
            Assert.AreEqual(8, legacyInv.GetFarmCount("seed_turnip", ItemQuality.Normal));
            Assert.AreEqual(5, legacyInv.GetFarmCount("crop_moonwheat", ItemQuality.Gold));
            Assert.AreEqual(2, legacyInv.GetFarmCount("crop_moonwheat", ItemQuality.Cosmic));
            Assert.AreEqual(7, legacyInv.GetFarmCount("crop_moonwheat"));
            Assert.AreEqual(4, legacyInv.GetFarmCount("item_fertilizer"));
            Assert.AreEqual(3, legacyInv.GetFarmCount("prod_milk", ItemQuality.Silver));
            Assert.AreEqual(6, legacyInv.GetFarmCount("item_animal_feed"));
            Assert.AreEqual(2, legacyInv.GetFarmCount("item_medkit"));
            Assert.AreEqual(3, legacyInv.GetFarmCount("crop_crystalberry", ItemQuality.Cosmic));

            double expectedWeight = potDef.Weight * 3d
                + swordDef.Weight * 1d
                + foodDef.Weight * 2d
                + drinkDef.Weight * 2d
                + warpDef.Weight * 2d
                + resDef.Weight * 10d;
            Assert.AreEqual((float)Math.Round(expectedWeight, 2), legacyInv.CurrentWeight, 0.001f);

            // 3) Recuperacao quando save legado chega fora de lockstep (Stacks != GridPlacements)
            var outOfSyncPetsAndFarm = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            outOfSyncPetsAndFarm.Stacks.Add(new ItemStack { ItemId = "pet_spacesgip", Quality = ItemQuality.Normal, Quantity = 1 });
            outOfSyncPetsAndFarm.Stacks.Add(new ItemStack { ItemId = "crop_solarpepper", Quality = ItemQuality.Gold, Quantity = 4 });
            outOfSyncPetsAndFarm.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });

            Assert.AreEqual(1, outOfSyncPetsAndFarm.MigratePetsFromBag());
            Assert.AreEqual(4, outOfSyncPetsAndFarm.MigrateFarmItemsFromBag());
            Assert.AreEqual(1, outOfSyncPetsAndFarm.GetOwnedPetCount("pet_spacesgip"));
            Assert.AreEqual(4, outOfSyncPetsAndFarm.GetFarmCount("crop_solarpepper", ItemQuality.Gold));
            Assert.AreEqual(1, outOfSyncPetsAndFarm.Stacks.Count);
            Assert.AreEqual(1, outOfSyncPetsAndFarm.GridPlacements.Count);
            Assert.AreEqual("pot_heal", outOfSyncPetsAndFarm.Stacks[0].ItemId);
            Assert.AreEqual(2, outOfSyncPetsAndFarm.Stacks[0].Quantity);

            // Recuperacao direta de MigrateFarmItemsFromBag com item orfao em GridPlacements fora de lockstep
            var outOfSyncFarmOnly = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            outOfSyncFarmOnly.Stacks.Add(new ItemStack { ItemId = "crop_solarpepper", Quality = ItemQuality.Gold, Quantity = 4 });
            outOfSyncFarmOnly.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });
            outOfSyncFarmOnly.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "orphan_prod",
                ItemId = "prod_egg",
                Quality = ItemQuality.Cosmic,
                Quantity = 3,
                GridX = 0,
                GridY = 0,
                Width = 1,
                Height = 1
            });
            Assert.AreEqual(7, outOfSyncFarmOnly.MigrateFarmItemsFromBag());
            Assert.AreEqual(4, outOfSyncFarmOnly.GetFarmCount("crop_solarpepper", ItemQuality.Gold));
            Assert.AreEqual(3, outOfSyncFarmOnly.GetFarmCount("prod_egg", ItemQuality.Cosmic));
            Assert.AreEqual(1, outOfSyncFarmOnly.Stacks.Count);
            Assert.AreEqual(1, outOfSyncFarmOnly.GridPlacements.Count);
            Assert.AreEqual("pot_heal", outOfSyncFarmOnly.Stacks[0].ItemId);
            Assert.AreEqual(2, outOfSyncFarmOnly.Stacks[0].Quantity);
        }

        // =====================================================================
        // 3. All Core Gameplay & Economy Systems vs FarmStacks
        // =====================================================================

        [Test]
        public void AllCoreGameplayAndEconomySystems_OperateSeamlesslyAgainstFarmStacks()
        {
            // 1) FarmingEngine com mochila bloqueada (MaxSlots=0, MaxWeight=0f)
            var tightInv = new InventorySystem { Gold = 10000, MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(tightInv.AddItem("item_fertilizer", 2));
            Assert.IsTrue(tightInv.AddItem("seed_moonwheat", 2));

            var grid = new WorldGrid3D(7742, PlanetBiome.Oceanic);
            Assert.IsTrue(FarmingEngine.TillSoil(grid, 1, 1, out _));
            Assert.IsTrue(FarmingEngine.WaterPlot(grid, 1, 1, out _));
            Assert.IsTrue(FarmingEngine.FertilizePlot(grid, 1, 1, tightInv, out _));
            Assert.IsTrue(FarmingEngine.PlantSeed(grid, 1, 1, "seed_moonwheat", tightInv, out _));
            Assert.AreEqual(1, tightInv.GetFarmCount("item_fertilizer"));
            Assert.AreEqual(1, tightInv.GetFarmCount("seed_moonwheat"));

            for (int day = 0; day < 4; day++)
                FarmingEngine.AdvanceDay(grid, PlanetBiome.Oceanic, Season.Summer, greenhouseLevel: 2, eventGrowthMult: 1f);

            Assert.IsTrue(grid.GetTile(1, 1).Crop.IsMature, "Trigo Lunar irrigado deve amadurecer em <= 4 dias");
            Assert.IsTrue(FarmingEngine.Harvest(
                grid, 1, 1, tightInv, greenhouseLevel: 2, rng: new Random(42),
                out string harvestedId, out int harvestedQty, out ItemQuality harvestedQuality, out string hMsg), hMsg);
            Assert.AreEqual("crop_moonwheat", harvestedId);
            Assert.GreaterOrEqual(harvestedQty, 2);
            Assert.AreEqual(harvestedQty, tightInv.GetFarmCount("crop_moonwheat", harvestedQuality));
            Assert.AreEqual(0, tightInv.Stacks.Count);
            Assert.AreEqual(0, tightInv.GridPlacements.Count);
            Assert.AreEqual(0f, tightInv.CurrentWeight, 0.0001f);

            // 2) LivestockSystem (tratar, alimentar manual, auto-alimentador Nv.2, coletar produto)
            var barn = new LivestockSystem();
            barn.Animals.Add(new AnimalInstance
            {
                InstanceId = "cow_1",
                Name = "Luna",
                Species = AnimalSpecies.Moowarp,
                IsSick = true,
                FedToday = false,
                HasProductReady = true,
                PendingProductItemId = "prod_milk",
                PendingProductQuality = ItemQuality.Gold
            });
            barn.Animals.Add(new AnimalInstance
            {
                InstanceId = "hen_1",
                Name = "Cristal",
                Species = AnimalSpecies.CrystalHen,
                IsSick = false,
                FedToday = false,
                HasProductReady = false
            });
            Assert.IsTrue(tightInv.AddItem("item_medkit", 1));
            Assert.IsTrue(tightInv.AddItem("item_animal_feed", 3));
            Assert.IsTrue(barn.TreatSickAnimal("cow_1", tightInv, out _));
            Assert.IsTrue(barn.FeedAnimal("cow_1", tightInv, out _));
            Assert.IsTrue(barn.CollectProduct("cow_1", tightInv, out _));
            Assert.AreEqual(1, tightInv.GetFarmCount("prod_milk", ItemQuality.Gold));
            Assert.AreEqual(0, tightInv.GetFarmCount("item_medkit"));
            Assert.AreEqual(2, tightInv.GetFarmCount("item_animal_feed"));

            // AdvanceDay com Celeiro Nv.2 consome racao restante de FarmStacks para alimentar hen_1
            int produced = barn.AdvanceDay(barnLevel: 2, tightInv, new Random(7));
            Assert.GreaterOrEqual(produced, 1);
            Assert.AreEqual(1, tightInv.GetFarmCount("item_animal_feed"));
            Assert.IsTrue(barn.Animals[1].HasProductReady);
            Assert.IsTrue(barn.CollectProduct("hen_1", tightInv, out _));
            Assert.AreEqual(1, tightInv.GetFarmCount("prod_egg"));
            Assert.AreEqual(0, tightInv.Stacks.Count);
            Assert.AreEqual(0f, tightInv.CurrentWeight, 0.0001f);

            // 3) KitchenCookingSystem: BuyPantryIngredient para FarmStacks mesmo em mochila cheia + Cook consumindo FarmStacks
            Assert.IsTrue(KitchenCookingSystem.BuyPantryIngredient("crop_turnip", 2, tightInv, out string pantryMsg), pantryMsg);
            Assert.AreEqual(2, tightInv.GetFarmCount("crop_turnip"));
            Assert.AreEqual(0, tightInv.Stacks.Count);
            Assert.AreEqual(0f, tightInv.CurrentWeight, 0.0001f);

            var bagAndFarmInv = new InventorySystem { Gold = 5000, MaxSlots = 48, MaxWeight = 200f };
            Assert.IsTrue(bagAndFarmInv.AddItem("prod_milk", 2, ItemQuality.Silver));
            Assert.IsTrue(bagAndFarmInv.AddItem("crop_turnip", 3, ItemQuality.Normal));
            Assert.IsTrue(bagAndFarmInv.AddItem("drop_slime", 3, ItemQuality.Normal));
            Assert.IsTrue(bagAndFarmInv.AddItem("crop_moonwheat", 4, ItemQuality.Gold));
            Assert.IsTrue(bagAndFarmInv.AddItem("item_fertilizer", 2, ItemQuality.Normal));
            Assert.IsTrue(bagAndFarmInv.AddItem("item_animal_feed", 2, ItemQuality.Normal));

            Assert.IsTrue(KitchenCookingSystem.CanCook("brew_galactic_milkshake", bagAndFarmInv, armoryLevel: 1));
            Assert.GreaterOrEqual(KitchenCookingSystem.GetMaxCookableQuantity("brew_galactic_milkshake", bagAndFarmInv, armoryLevel: 1), 1);
            var cookRes = KitchenCookingSystem.Cook("brew_galactic_milkshake", 1, bagAndFarmInv, armoryLevel: 1);
            Assert.IsTrue(cookRes.Ok, cookRes.Message);
            Assert.AreEqual(1, bagAndFarmInv.GetCount("drink_galactic_milkshake"));
            Assert.AreEqual(1, bagAndFarmInv.GetFarmCount("prod_milk"), "Cozinha deve consumir prod_milk de FarmStacks");
            Assert.AreEqual(2, bagAndFarmInv.GetFarmCount("crop_turnip"), "Cozinha deve consumir crop_turnip de FarmStacks");

            // 4) CraftingEngine: receita craft_fertilizer (consome prod_milk de FarmStacks + drop_slime de Stacks -> gera item_fertilizer em FarmStacks)
            var fertRecipe = CraftingEngine.Recipes.Find(r => r.RecipeId == "craft_fertilizer");
            Assert.IsNotNull(fertRecipe);
            Assert.IsTrue(CraftingEngine.CanCraft(fertRecipe, bagAndFarmInv, armoryLevel: 1));
            Assert.IsTrue(CraftingEngine.Craft("craft_fertilizer", bagAndFarmInv, armoryLevel: 1, out string craftMsg), craftMsg);
            Assert.AreEqual(0, bagAndFarmInv.GetFarmCount("prod_milk"));
            Assert.AreEqual(2, bagAndFarmInv.GetCount("drop_slime"));
            Assert.AreEqual(5, bagAndFarmInv.GetFarmCount("item_fertilizer"), "Adubo fabricado deve entrar diretamente em FarmStacks");
            Assert.IsFalse(bagAndFarmInv.Stacks.Any(s => s.ItemId == "item_fertilizer"));

            // CraftingEngine: craft_heal_potion consome crop_turnip de FarmStacks + drop_slime de Stacks -> gera pot_heal em Stacks
            Assert.IsTrue(CraftingEngine.Craft("craft_heal_potion", bagAndFarmInv, armoryLevel: 1, out string potCraftMsg), potCraftMsg);
            Assert.AreEqual(0, bagAndFarmInv.GetFarmCount("crop_turnip"));
            Assert.AreEqual(2, bagAndFarmInv.GetCount("pot_heal"));

            // 5) BarracksAndFleetSystem.ConsumeDailyTroopFood consome de FarmStacks sem tocar OrganicMatter nem enfraquecer tropas
            var barracks = new BarracksAndFleetSystem();
            var mine = new ResourceMineSystem { OrganicMatter = 10 };
            var squad = new List<CombatUnitState>
            {
                new CombatUnitState { UnitId = "u1", Name = "Kael", IsPlayerTeam = true, BaseMaxHp = 100, CurrentHp = 100 },
                new CombatUnitState { UnitId = "u2", Name = "Valerius", IsPlayerTeam = true, BaseMaxHp = 100, CurrentHp = 100 }
            };
            int cropMoonBefore = bagAndFarmInv.GetFarmCount("crop_moonwheat");
            string troopMsg = barracks.ConsumeDailyTroopFood(squad, bagAndFarmInv, mine);
            StringAssert.DoesNotContain("ALERTA DE SUPRIMENTOS", troopMsg);
            Assert.AreEqual(cropMoonBefore - 2, bagAndFarmInv.GetFarmCount("crop_moonwheat"),
                "Tropas devem consumir colheita de FarmStacks");
            Assert.AreEqual(10, mine.OrganicMatter, "Nao deve gastar Materia Organica enquanto houver comida em FarmStacks");
            Assert.AreEqual(100, squad[0].CurrentHp);
            Assert.AreEqual(100, squad[1].CurrentHp);

            // 6) TradeDiplomacyEngine: BuyFromPlanet -> FarmStacks, SellToPlanet -> FarmStacks, CompleteContract -> FarmStacks
            var galaxy = new StarGalaxySystem(7742);
            var terra = galaxy.GetPlanet("planet_terra_verde");
            Assert.IsNotNull(terra);
            var trade = new TradeDiplomacyEngine();

            Assert.IsTrue(trade.BuyFromPlanet("seed_solarpepper", 2, terra, tightInv, false, out string buyMsg), buyMsg);
            Assert.AreEqual(2, tightInv.GetFarmCount("seed_solarpepper"));
            Assert.AreEqual(0, tightInv.Stacks.Count);

            int goldBeforeTradeSell = bagAndFarmInv.Gold;
            int expectedMoonSell = trade.GetSellPrice("crop_moonwheat", ItemQuality.Gold, terra);
            Assert.IsTrue(trade.SellToPlanet("crop_moonwheat", ItemQuality.Gold, 1, terra, bagAndFarmInv, out string tradeSellMsg), tradeSellMsg);
            Assert.AreEqual(goldBeforeTradeSell + expectedMoonSell, bagAndFarmInv.Gold);
            Assert.AreEqual(1, bagAndFarmInv.GetFarmCount("crop_moonwheat", ItemQuality.Gold));

            Assert.IsTrue(bagAndFarmInv.AddItem("crop_turnip", 3, ItemQuality.Normal));
            var contract = new TradeContract
            {
                ContractId = "ctr_farm_test",
                Title = "Entrega de Nabo",
                Tier = TradeContractTier.Priority,
                Faction = terra.ControllingFaction,
                TargetPlanetId = terra.PlanetId,
                RequiredItemId = "crop_turnip",
                RequiredQuantity = 2,
                RewardGold = 250,
                RewardCrystalDust = 15,
                RewardReputation = 12
            };
            trade.ActiveContracts.Add(contract);
            int goldBeforeCtr = bagAndFarmInv.Gold;
            Assert.IsTrue(trade.CompleteContract("ctr_farm_test", terra, bagAndFarmInv, out int dustEarned, out string ctrMsg), ctrMsg);
            Assert.IsTrue(contract.Completed);
            Assert.AreEqual(goldBeforeCtr + 250, bagAndFarmInv.Gold);
            Assert.AreEqual(15, dustEarned);
            Assert.AreEqual(1, bagAndFarmInv.GetFarmCount("crop_turnip"));

            // 7) UniversalShopLogic & NpcMerchantShop (Sell rows, QuickSellJunk guard, TrySellItem qualidades, Buyback para FarmStacks)
            var shop = new NpcMerchantShop { NpcId = "npc_farm_test", DisplayName = "Mercador" };
            Assert.IsTrue(bagAndFarmInv.AddItem("seed_turnip", 4, ItemQuality.Normal));
            Assert.IsTrue(bagAndFarmInv.AddItem("item_medkit", 2, ItemQuality.Normal));
            Assert.IsTrue(bagAndFarmInv.AddItem("item_warp_fuel", 1, ItemQuality.Normal));

            var sellRows = UniversalShopLogic.BuildRows(shop, bagAndFarmInv, ShopModeTab.Sell, ShopCategoryFilter.All, ShopSortMode.Name, string.Empty);
            Assert.AreEqual(1, sellRows.First(r => r.ItemId == "crop_moonwheat").AvailableQuantity);
            Assert.AreEqual(1, sellRows.First(r => r.ItemId == "crop_turnip").AvailableQuantity);
            Assert.AreEqual(5, sellRows.First(r => r.ItemId == "item_fertilizer").AvailableQuantity);
            Assert.AreEqual(2, sellRows.First(r => r.ItemId == "item_animal_feed").AvailableQuantity);
            Assert.AreEqual(2, sellRows.First(r => r.ItemId == "item_medkit").AvailableQuantity);
            Assert.AreEqual(4, sellRows.First(r => r.ItemId == "seed_turnip").AvailableQuantity);

            // ComputeMaxActionQuantity ignora limites da mochila para itens de Fazenda
            var buySeedRow = new UniversalShopRowModel
            {
                Mode = ShopModeTab.Buy,
                ItemId = "seed_turnip",
                Definition = ItemCatalog.Get("seed_turnip"),
                EffectiveUnitPrice = 15,
                MaxStock = 20,
                AvailableQuantity = 20
            };
            Assert.AreEqual(20, UniversalShopLogic.ComputeMaxActionQuantity(buySeedRow, tightInv));

            // IsQuickSellJunk e TrySellAllJunk protegem 100% dos itens da Fazenda e item_warp_fuel
            foreach (string farmId in FarmItemIds)
                Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get(farmId)), farmId);
            Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(ItemCatalog.Get("item_warp_fuel")));

            Assert.IsTrue(UniversalShopLogic.TrySellAllJunk(shop, bagAndFarmInv, out int junkSold, out _, out _));
            Assert.AreEqual(1, junkSold, "Somente drop_slime remanescente deve ser vendido como sucata");
            Assert.AreEqual(5, bagAndFarmInv.GetFarmCount("item_fertilizer"));
            Assert.AreEqual(1, bagAndFarmInv.GetCount("item_warp_fuel"));

            // NpcMerchantShop.TrySellItem com multi-qualidade em FarmStacks -> BuybackItems -> TryBuybackItem
            Assert.IsTrue(tightInv.AddItem("crop_solarpepper", 2, ItemQuality.Normal));
            Assert.IsTrue(tightInv.AddItem("crop_solarpepper", 1, ItemQuality.Cosmic));
            int goldBeforeNpcSell = tightInv.Gold;
            int pepperSellUnit = NpcMerchantShop.ComputeSellValue(ItemCatalog.Get("crop_solarpepper").BasePrice);
            Assert.IsTrue(shop.TrySellItem(tightInv, "crop_solarpepper", 2, out int npcGold, out string npcMsg), npcMsg);
            Assert.AreEqual(pepperSellUnit * 2, npcGold);
            Assert.AreEqual(goldBeforeNpcSell + npcGold, tightInv.Gold);
            Assert.AreEqual(0, tightInv.GetFarmCount("crop_solarpepper", ItemQuality.Cosmic));
            Assert.AreEqual(1, tightInv.GetFarmCount("crop_solarpepper", ItemQuality.Normal));

            int cosmicBbIdx = shop.BuybackItems.FindIndex(b => b.ItemId == "crop_solarpepper" && b.Quality == ItemQuality.Cosmic);
            Assert.GreaterOrEqual(cosmicBbIdx, 0, "Buyback deve registrar qualidade Cosmic vendida de FarmStacks");
            Assert.IsTrue(shop.TryBuybackItem(tightInv, cosmicBbIdx, 1, out _, out string bbMsg), bbMsg);
            Assert.AreEqual(1, tightInv.GetFarmCount("crop_solarpepper", ItemQuality.Cosmic));
            Assert.AreEqual(0, tightInv.Stacks.Count);
            Assert.AreEqual(0f, tightInv.CurrentWeight, 0.0001f);
        }

        // =====================================================================
        // 4. 7-Language Localization, BagTypeFilters & Dashboard Sync Contract
        // =====================================================================

        [Test]
        public void LocalizationSevenLanguages_BagTypeFilters_AndDashboardSyncContract_AllValid()
        {
            // 1) BagTypeFilters exclui Farming (Count == 9) enquanto AllTypeFilters preserva 10
            var allFilters = InventorySortFilterLocalization.AllTypeFilters;
            var bagFilters = InventorySortFilterLocalization.BagTypeFilters;
            Assert.AreEqual(10, allFilters.Count);
            Assert.AreEqual(9, bagFilters.Count);
            CollectionAssert.Contains(allFilters, InventoryItemTypeFilter.Farming);
            CollectionAssert.DoesNotContain(bagFilters, InventoryItemTypeFilter.Farming);
            Assert.AreEqual(9, new HashSet<InventoryItemTypeFilter>(bagFilters).Count);

            // 2) FarmInventoryLocalization nos 7 idiomas: zero emojis / zero Arabic Presentation Forms
            var farmCats = FarmInventoryLocalization.AllFarmCategories;
            Assert.AreEqual(5, farmCats.Count);
            CollectionAssert.AreEqual(
                new[]
                {
                    FarmInventoryCategoryFilter.All,
                    FarmInventoryCategoryFilter.Seeds,
                    FarmInventoryCategoryFilter.Crops,
                    FarmInventoryCategoryFilter.Livestock,
                    FarmInventoryCategoryFilter.Supplies
                },
                farmCats);

            var probeDefs = new[]
            {
                ItemCatalog.Get("seed_turnip"),
                ItemCatalog.Get("crop_moonwheat"),
                ItemCatalog.Get("prod_milk"),
                ItemCatalog.Get("item_fertilizer"),
                ItemCatalog.Get("item_animal_feed"),
                ItemCatalog.Get("item_medkit"),
                ItemCatalog.Get("item_warp_fuel")
            };
            foreach (var def in probeDefs) Assert.IsNotNull(def);

            foreach (var lang in AllLanguages)
            {
                var texts = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("BagLabel", FarmInventoryLocalization.GetBagCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("BagSub(5)", FarmInventoryLocalization.GetBagCompartmentSubtitle(lang, 5)),
                    new KeyValuePair<string, string>("BagWeight", FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, 12.5f, 175f, false)),
                    new KeyValuePair<string, string>("BagWeightInf", FarmInventoryLocalization.GetBagCompartmentWeightSubtitle(lang, 12.5f, 175f, true)),
                    new KeyValuePair<string, string>("BagTooltip", FarmInventoryLocalization.GetBagCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("FarmLabel", FarmInventoryLocalization.GetFarmCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("FarmSub", FarmInventoryLocalization.GetFarmCompartmentSubtitle(lang, 20)),
                    new KeyValuePair<string, string>("FarmTooltip", FarmInventoryLocalization.GetFarmCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("PetsLabel", FarmInventoryLocalization.GetPetsCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("PetsSub", FarmInventoryLocalization.GetPetsCompartmentSubtitle(lang, 3)),
                    new KeyValuePair<string, string>("PetsTooltip", FarmInventoryLocalization.GetPetsCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("BagStatusChip", FarmInventoryLocalization.GetBagStatusChipLabel(lang)),
                    new KeyValuePair<string, string>("ExclusiveBadge", FarmInventoryLocalization.GetExclusiveStorageBadge(lang)),
                    new KeyValuePair<string, string>("Greenhouse", FarmInventoryLocalization.GetGreenhouseLevelPill(lang, 2)),
                    new KeyValuePair<string, string>("Barn", FarmInventoryLocalization.GetBarnLevelPill(lang, 2)),
                    new KeyValuePair<string, string>("Silo", FarmInventoryLocalization.GetSiloLevelPill(lang, 2)),
                    new KeyValuePair<string, string>("HeaderTitle", FarmInventoryLocalization.GetHeaderTitle(lang)),
                    new KeyValuePair<string, string>("HeaderSub", FarmInventoryLocalization.GetHeaderSubtitle(lang)),
                    new KeyValuePair<string, string>("StockBadge", FarmInventoryLocalization.GetStockSummaryBadge(lang, 4, 20)),
                    new KeyValuePair<string, string>("AgSupply", FarmInventoryLocalization.GetAgriculturalSupplyLabel(lang)),
                    new KeyValuePair<string, string>("LivSupply", FarmInventoryLocalization.GetLivestockSupplyLabel(lang)),
                    new KeyValuePair<string, string>("ShipFuel", FarmInventoryLocalization.GetShipFuelLabel(lang)),
                    new KeyValuePair<string, string>("SeedCat", FarmInventoryLocalization.GetSeedCategoryLabel(lang)),
                    new KeyValuePair<string, string>("CropCat", FarmInventoryLocalization.GetCropCategoryLabel(lang)),
                    new KeyValuePair<string, string>("AnimalCat", FarmInventoryLocalization.GetAnimalProductCategoryLabel(lang)),
                    new KeyValuePair<string, string>("IdealSeason", FarmInventoryLocalization.GetIdealSeasonLabel(lang)),
                    new KeyValuePair<string, string>("GrowthDur", FarmInventoryLocalization.GetGrowthDurationLabel(lang)),
                    new KeyValuePair<string, string>("Days(1)", FarmInventoryLocalization.FormatDaysCount(lang, 1)),
                    new KeyValuePair<string, string>("Days(4)", FarmInventoryLocalization.FormatDaysCount(lang, 4)),
                    new KeyValuePair<string, string>("Regrowth", FarmInventoryLocalization.GetContinuousRegrowthLabel(lang)),
                    new KeyValuePair<string, string>("SingleHarvest", FarmInventoryLocalization.GetSingleHarvestLabel(lang)),
                    new KeyValuePair<string, string>("PrimaryUse", FarmInventoryLocalization.GetPrimaryUseLabel(lang)),
                    new KeyValuePair<string, string>("SellValue", FarmInventoryLocalization.GetSellValueLabel(lang)),
                    new KeyValuePair<string, string>("CurrentStock", FarmInventoryLocalization.GetCurrentStockLabel(lang)),
                    new KeyValuePair<string, string>("PrefBiome", FarmInventoryLocalization.GetPreferredBiomeLabel(lang)),
                    new KeyValuePair<string, string>("Yield", FarmInventoryLocalization.GetYieldLabel(lang)),
                    new KeyValuePair<string, string>("Quality", FarmInventoryLocalization.GetQualitySectionLabel(lang)),
                    new KeyValuePair<string, string>("BagWeightLbl", FarmInventoryLocalization.GetBackpackWeightLabel(lang)),
                    new KeyValuePair<string, string>("ZeroWeightLbl", FarmInventoryLocalization.GetZeroBagWeightLabel(lang)),
                    new KeyValuePair<string, string>("UnitWeightLbl", FarmInventoryLocalization.GetUnitRefWeightLabel(lang)),
                    new KeyValuePair<string, string>("DiscardOne", FarmInventoryLocalization.GetDiscardOneLabel(lang)),
                    new KeyValuePair<string, string>("DiscardStack", FarmInventoryLocalization.GetDiscardStackLabel(lang)),
                    new KeyValuePair<string, string>("ConfirmPrompt", FarmInventoryLocalization.GetConfirmDiscardPrompt(lang)),
                    new KeyValuePair<string, string>("ConfirmBtn", FarmInventoryLocalization.GetConfirmButtonLabel(lang)),
                    new KeyValuePair<string, string>("CancelBtn", FarmInventoryLocalization.GetCancelButtonLabel(lang)),
                    new KeyValuePair<string, string>("DiscardToast", FarmInventoryLocalization.GetDiscardSuccessToast(lang, "Trigo Lunar", 2)),
                    new KeyValuePair<string, string>("EmptyTitle", FarmInventoryLocalization.GetEmptyStateTitle(lang)),
                    new KeyValuePair<string, string>("EmptyHint", FarmInventoryLocalization.GetEmptyStateHint(lang)),
                    new KeyValuePair<string, string>("NoSelTitle", FarmInventoryLocalization.GetNoSelectionTitle(lang)),
                    new KeyValuePair<string, string>("NoSelHint", FarmInventoryLocalization.GetNoSelectionHint(lang)),
                    new KeyValuePair<string, string>("SortTooltip", InventorySortFilterLocalization.GetSortTooltip(lang)),
                    new KeyValuePair<string, string>("FilterTooltip", InventorySortFilterLocalization.GetTypeFilterTooltip(lang))
                };

                foreach (var f in bagFilters)
                    texts.Add(new KeyValuePair<string, string>($"BagShort({f})", FarmInventoryLocalization.GetBagCategoryShortLabel(f, lang)));
                foreach (var fc in farmCats)
                {
                    texts.Add(new KeyValuePair<string, string>($"FarmCat({fc})", FarmInventoryLocalization.GetFarmCategoryLabel(fc, lang)));
                    texts.Add(new KeyValuePair<string, string>($"FarmTag({fc})", FarmInventoryLocalization.GetFarmCategoryShortTag(fc, lang)));
                }
                foreach (var pDef in probeDefs)
                {
                    texts.Add(new KeyValuePair<string, string>($"ItemCat({pDef.Id})", FarmInventoryLocalization.GetItemCategoryLabel(pDef, lang)));
                    texts.Add(new KeyValuePair<string, string>($"PrimaryUseSummary({pDef.Id})", FarmInventoryLocalization.GetPrimaryUseSummary(pDef, lang)));
                    texts.Add(new KeyValuePair<string, string>($"NonUsableHint({pDef.Id})", FarmInventoryLocalization.GetSpecializedNonUsableHint(pDef, lang)));
                }
                foreach (Season s in Enum.GetValues(typeof(Season)))
                    texts.Add(new KeyValuePair<string, string>($"Season({s})", FarmInventoryLocalization.GetSeasonLabel(s, lang)));
                foreach (PlanetBiome b in Enum.GetValues(typeof(PlanetBiome)))
                    texts.Add(new KeyValuePair<string, string>($"Biome({b})", FarmInventoryLocalization.GetBiomeLabel(b, lang)));
                foreach (ItemQuality q in Enum.GetValues(typeof(ItemQuality)))
                    texts.Add(new KeyValuePair<string, string>($"Quality({q})", FarmInventoryLocalization.GetQualityLabel(q, lang)));

                foreach (var kv in texts)
                    AssertNoForbiddenGlyphs(kv.Value, $"FarmLocalization.{kv.Key}/{lang}", checkArabicPresForms: true);
            }

            // 3) MultiLanguageTextCatalog + EnglishTextCatalog nos 7 idiomas para rotulos de categoria e fazenda
            string[] sharedCategoryKeys =
            {
                "Semente Agrícola",
                "Colheita Orgânica",
                "Produto Animal",
                "Poção / Consumível",
                "Elixir / Poção de Buff",
                "Insumo Agrícola",
                "Insumo Pecuário",
                "Combustível de Nave",
                "Espólio de Monstro",
                "Gema de Encaixe",
                "Bolsa ∞",
                "Abrir Inventário Exclusivo da Fazenda",
                "Inventário da Fazenda"
            };

            foreach (string key in sharedCategoryKeys)
            {
                string en = EnglishTextCatalog.Translate(key);
                Assert.AreNotEqual(key, en, $"EnglishTextCatalog deve traduzir '{key}'");
                Assert.IsFalse(en.Any(c => c >= '\u00C0' && c <= '\u00FF'), $"'{key}' -> '{en}' manteve acento PT");
                AssertNoForbiddenGlyphs(en, $"EnglishTextCatalog[{key}]");

                foreach (var lang in AllLanguages)
                {
                    string translated = lang == GameLanguage.BR ? key : MultiLanguageTextCatalog.Translate(key, lang);
                    AssertNoForbiddenGlyphs(translated, $"MultiLanguageTextCatalog[{key}/{lang}]");
                    if (lang == GameLanguage.EN || lang == GameLanguage.FR || lang == GameLanguage.AL || lang == GameLanguage.CH || lang == GameLanguage.AR)
                        Assert.AreNotEqual(key, translated, $"'{key}' nao foi traduzido para {lang}");
                }
            }

            // 4) ItemHoverComparisonEngine
            Assert.AreEqual("Insumo Agrícola", ItemHoverComparisonEngine.GetCategoryDisplayNamePtBr(ItemCatalog.Get("item_fertilizer")));
            Assert.AreEqual("Insumo Pecuário", ItemHoverComparisonEngine.GetCategoryDisplayNamePtBr(ItemCatalog.Get("item_animal_feed")));
            Assert.AreEqual("Insumo Pecuário", ItemHoverComparisonEngine.GetCategoryDisplayNamePtBr(ItemCatalog.Get("item_medkit")));
            Assert.AreEqual("Combustível de Nave", ItemHoverComparisonEngine.GetCategoryDisplayNamePtBr(ItemCatalog.Get("item_warp_fuel")));

            // 5) Contrato de fonte do Backend GameProfileDashboardSync.cs
            string dashSrc = ReadRelativeAssetFile("Scripts", "Backend", "GameProfileDashboardSync.cs");
            string buildCoreBody = ExtractMethodBody(dashSrc, "private static VpsGameProfilePayload BuildCore(");
            int stacksIdx = buildCoreBody.IndexOf("inv.Stacks", StringComparison.Ordinal);
            int farmStacksIdx = buildCoreBody.IndexOf("inv.FarmStacks", StringComparison.Ordinal);
            Assert.GreaterOrEqual(stacksIdx, 0, "GameProfileDashboardSync.BuildCore deve iterar inv.Stacks.");
            Assert.Greater(farmStacksIdx, stacksIdx, "GameProfileDashboardSync.BuildCore deve exportar inv.FarmStacks apos inv.Stacks.");
            StringAssert.Contains("inv.FarmStacks.Count && payload.items.Count < 350", buildCoreBody);
            StringAssert.Contains("BuildInventoryItemDto(", buildCoreBody);
            StringAssert.Contains("payload.items.Add(dto);", buildCoreBody);

            string resolveCatBody = ExtractMethodBody(dashSrc, "private static string ResolveCategoryLabel(");
            StringAssert.Contains("InventorySystem.IsFarmSupplyConsumable(def.Id)", resolveCatBody);
            StringAssert.Contains("\"Insumo Pecuário\"", resolveCatBody);
            StringAssert.Contains("\"Insumo Agrícola\"", resolveCatBody);
            StringAssert.Contains("InventorySystem.IsShipFuelItem(def.Id)", resolveCatBody);
            StringAssert.Contains("\"Combustível de Nave\"", resolveCatBody);

            Assert.IsEmpty(FindForbiddenUnicodeIconsInScriptStringLiterals(dashSrc, "GameProfileDashboardSync.cs"));
        }

        // =====================================================================
        // 5. Presentation & USS Source Contract Verification (PureCore)
        // =====================================================================

        [Test]
        public void PresentationModalCore_SourceContract_WiresCompartmentsAndSpecializedHints()
        {
            string mainSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs");

            // Invariantes preservados de abas e marcadores de testes existentes
            StringAssert.Contains("public const int TotalCharacterModalTabs = 10;", mainSrc);
            StringAssert.Contains("Pets = 9", mainSrc);
            StringAssert.Contains("SkillTree = 3", mainSrc);
            StringAssert.Contains("Attributes = 4", mainSrc);
            StringAssert.Contains("Clan = 2", mainSrc);
            StringAssert.Contains("tab_pets", mainSrc);
            StringAssert.Contains("\"Bolsa 10×8\"", mainSrc);
            StringAssert.Contains("\"Bolsa ∞\"", mainSrc);

            // Integracao de migracoes e FarmStacks signature
            string syncBody = ExtractMethodBody(mainSrc, "private bool SyncInventoryFromSession(");
            StringAssert.Contains("MigratePetsFromBag();", syncBody);
            StringAssert.Contains("MigrateFarmItemsFromBag();", syncBody);

            string openBody = ExtractMethodBody(mainSrc, "public void Open(");
            StringAssert.Contains("MigratePetsFromBag();", openBody);
            StringAssert.Contains("MigrateFarmItemsFromBag();", openBody);

            string refreshBody = ExtractMethodBody(mainSrc, "private void RefreshActiveTabContent(");
            StringAssert.Contains("MigratePetsFromBag();", refreshBody);
            StringAssert.Contains("MigrateFarmItemsFromBag();", refreshBody);

            string sigBody = ExtractMethodBody(mainSrc, "private static ulong ComputeInventoryGridSignature(");
            StringAssert.Contains("inv.FarmStacks", sigBody,
                "ComputeInventoryGridSignature deve incluir inv.FarmStacks para atualizar a UI da Fazenda em tempo real.");

            // BuildInventoryView delega Farm, constroi ribbon, usa CountNonFarmBagPlacements e omite itens da Fazenda na grade 10x8
            string buildInvBody = ExtractMethodBody(mainSrc, "private void BuildInventoryView(");
            StringAssert.Contains("MigrateFarmItemsFromBag();", buildInvBody);
            StringAssert.Contains("if (_activeInventoryCompartment == InventoryCompartment.Farm)", buildInvBody);
            StringAssert.Contains("BuildFarmInventoryView(root);", buildInvBody);
            StringAssert.Contains("InventoryItemTypeFilter.Farming", buildInvBody);
            StringAssert.Contains("BuildInventoryCompartmentAndFilterRibbon(", buildInvBody);
            StringAssert.Contains("CountNonFarmBagPlacements(", buildInvBody);
            StringAssert.Contains("InventorySystem.IsFarmItem(p.ItemId)", buildInvBody);

            int ribbonAddIdx = buildInvBody.IndexOf("fillHost.Add(ribbon);", StringComparison.Ordinal);
            int gridAddIdx = buildInvBody.IndexOf("fillHost.Add(gridFrame);", StringComparison.Ordinal);
            Assert.GreaterOrEqual(ribbonAddIdx, 0, "BuildInventoryView deve montar ribbon em fillHost.");
            Assert.Greater(gridAddIdx, ribbonAddIdx, "ribbon deve aparecer acima da grade da mochila.");

            // FormatItemCategoryPtBr, BuildNonUsableActionHint e BuildDetailedItemEffectLines
            string fmtCatBody = ExtractMethodBody(mainSrc, "private static string FormatItemCategoryPtBr(");
            int specCatIdx = fmtCatBody.IndexOf("TryFormatSpecializedItemCategoryPtBr(def, out string specCat)", StringComparison.Ordinal);
            int switchCatIdx = fmtCatBody.IndexOf("switch (def.Category)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(specCatIdx, 0, "FormatItemCategoryPtBr deve chamar TryFormatSpecializedItemCategoryPtBr.");
            Assert.Greater(switchCatIdx, specCatIdx, "TryFormatSpecializedItemCategoryPtBr deve rodar antes de switch (def.Category).");

            string nonUsableBody = ExtractMethodBody(mainSrc, "private static string BuildNonUsableActionHint(");
            StringAssert.Contains("TryBuildSpecializedNonUsableHint(def, out string specHint)", nonUsableBody);

            string detailLinesBody = ExtractMethodBody(mainSrc, "private static List<(string Text, Color Color, bool Bold)> BuildDetailedItemEffectLines(");
            StringAssert.Contains("ItemCatalog.Get(ResolveCropItemId(def.PlantsCropId))", detailLinesBody);
            StringAssert.DoesNotContain("ItemCatalog.Get(def.PlantsCropId)", detailLinesBody);

            // Reset seguro de estado da Fazenda ao fechar/desabilitar/trocar aba
            string closeBody = ExtractMethodBody(mainSrc, "public void Close(");
            StringAssert.Contains("_activeInventoryCompartment = InventoryCompartment.Bag;", closeBody);
            StringAssert.Contains("_farmDiscardConfirmArmed = false;", closeBody);

            var unicodeViolations = FindForbiddenUnicodeIconsInScriptStringLiterals(mainSrc, "SplitCharacterModalPanel.cs");
            Assert.IsEmpty(unicodeViolations,
                "SplitCharacterModalPanel.cs contem emojis/glifos Unicode proibidos:\n" + string.Join("\n", unicodeViolations));
        }

        [Test]
        public void PresentationInventoryTabsAndFarmTab_SourceContract_SupportsSwitchingSubTabsAndRealPngs()
        {
            string tabsSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.InventoryTabs.cs");
            string farmSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.FarmTab.cs");

            // InventoryTabs.cs
            StringAssert.Contains("public enum InventoryCompartment", tabsSrc);
            StringAssert.Contains("Bag = 0", tabsSrc);
            StringAssert.Contains("Farm = 1", tabsSrc);
            StringAssert.Contains("public const string FarmInventoryStylesheetResource = \"UI/FarmInventoryTab\";", tabsSrc);
            StringAssert.Contains("public static SplitCharacterModalPanel Instance", tabsSrc);
            StringAssert.Contains("public void EnsureInitialized()", tabsSrc);
            StringAssert.Contains("public void SelectInventoryCompartment(InventoryCompartment compartment)", tabsSrc);
            StringAssert.Contains("public void OpenFarmInventory()", tabsSrc);
            StringAssert.Contains("Resources.Load<StyleSheet>(FarmInventoryStylesheetResource)", tabsSrc);
            StringAssert.Contains("\"Textures/UI/Tabs/tab_farm_icon\"", tabsSrc);
            StringAssert.Contains("\"Textures/UI/Tabs/tab_inventory_icon\"", tabsSrc);
            StringAssert.Contains("\"Textures/UI/Tabs/tab_pets_icon\"", tabsSrc);
            StringAssert.Contains("btn_inv_compartment_bag", tabsSrc);
            StringAssert.Contains("btn_inv_compartment_farm", tabsSrc);
            StringAssert.Contains("public bool IsFarmInventoryMenuAvailable()", tabsSrc);
            StringAssert.Contains("FarmMenuAvailabilityRules.IsFarmMenuAvailable(", tabsSrc);
            StringAssert.Contains("if (!isPetsMode && farmMenuAvailable)", tabsSrc);
            StringAssert.Contains("farmBtn.userData = PreLocalizedText.Marker;", tabsSrc);
            StringAssert.DoesNotContain("btn_inv_compartment_pets", tabsSrc);
            StringAssert.Contains("btn_inv_dropdown_category", tabsSrc);
            StringAssert.Contains("btn_inv_dropdown_compare", tabsSrc);
            StringAssert.Contains("btn_inv_clear_filters_inline", tabsSrc);
            StringAssert.Contains("inventory_bag_category_menu", tabsSrc);
            StringAssert.Contains("inventory_comparison_filter_menu", tabsSrc);
            StringAssert.Contains("CloseInventoryRibbonDropdownMenus", tabsSrc);
            StringAssert.Contains("ClearAllInventoryFilters", tabsSrc);
            StringAssert.DoesNotContain("SelectTab(CharacterModalTab.Pets)", tabsSrc);
            StringAssert.Contains("InventorySortFilterLocalization.BagTypeFilters", tabsSrc);
            StringAssert.Contains("FarmInventoryLocalization.AllFarmCategories", tabsSrc);
            StringAssert.Contains("SelectFarmCategoryFilter(", tabsSrc);
            StringAssert.Contains("TryFormatSpecializedItemCategoryPtBr", tabsSrc);
            StringAssert.Contains("TryBuildSpecializedNonUsableHint", tabsSrc);
            StringAssert.Contains("ResolveCropItemId", tabsSrc);

            // FarmTab.cs
            StringAssert.Contains("BuildFarmInventoryView(VisualElement root)", farmSrc);
            StringAssert.Contains("EnsureFarmInventoryStylesheet(root);", farmSrc);
            StringAssert.Contains("MigrateFarmItemsFromBag();", farmSrc);
            StringAssert.Contains("BuildInventoryCompartmentAndFilterRibbon(", farmSrc);
            StringAssert.Contains("\"farm_inventory_root\"", farmSrc);
            StringAssert.Contains("\"farm_inventory_split\"", farmSrc);
            StringAssert.Contains("\"farm_grid_scroll\"", farmSrc);
            StringAssert.Contains("\"farm_cards_grid\"", farmSrc);
            StringAssert.Contains("\"farm_inspector_panel\"", farmSrc);
            StringAssert.Contains("GetFilteredFarmStacks(_activeFarmCategoryFilter)", farmSrc);
            StringAssert.Contains("\"Textures/UI/Tabs/tab_farm_icon\"", farmSrc);
            StringAssert.Contains("btn_farm_discard_one", farmSrc);
            StringAssert.Contains("btn_farm_discard_stack", farmSrc);
            StringAssert.Contains("btn_farm_discard_confirm", farmSrc);
            StringAssert.Contains("RemoveFarmItem(", farmSrc);
            StringAssert.Contains("BuildFarmEmptyStateCard(", farmSrc);

            // Todos os PNGs referenciados diretamente nas duas partials existem com .meta valido
            string assetsRoot = ResolveGameAssetsRoot();
            string[] referencedPngResources =
            {
                "Textures/UI/Tabs/tab_inventory_icon",
                "Textures/UI/Tabs/tab_farm_icon",
                "Textures/UI/Tabs/tab_pets_icon",
                "Textures/UI/Tabs/tab_equipment_icon",
                "Textures/UI/Items/pot_heal",
                "Textures/UI/Items/food_reactor_biscuit",
                "Textures/UI/Items/drink_purified_water",
                "Textures/UI/Items/gem_rubi_t1",
                "Textures/UI/Items/crystal_01_materia",
                "Textures/UI/Items/res_metals",
                "Textures/UI/Items/drop_void",
                "Textures/UI/Items/item_warp_fuel",
                "Textures/UI/Items/seed_turnip",
                "Textures/UI/Items/crop_moonwheat",
                "Textures/UI/Items/prod_milk",
                "Textures/UI/Items/item_fertilizer",
                "Textures/UI/Tutorial/icon_tut_manual_grid",
                "Textures/UI/Items/crop_crystalberry",
                "Textures/UI/BaseBuild/thumb_barn_building",
                "Textures/UI/panels/icon_resource_organic",
                "Textures/UI/Missions/Icons/icon_daily_harvest",
                "Textures/UI/Equipment/SetPanel/icon_set_arrow_down",
                "Textures/UI/AureaNexo/icon_aurea_check",
                "Textures/UI/AureaNexo/icon_aurea_close"
            };
            foreach (string resPath in referencedPngResources)
            {
                string pngPath = Path.Combine(assetsRoot, "Resources", resPath + ".png");
                Assert.IsTrue(File.Exists(pngPath), $"PNG real referenciado ausente: {resPath}.png");
                Assert.IsTrue(File.Exists(pngPath + ".meta"), $"Meta do PNG ausente: {resPath}.png.meta");
            }

            // Zero emojis/glifos proibidos e zero tons azul-lavado escuros
            var unicodeViolations = FindForbiddenUnicodeIconsInScriptStringLiterals(tabsSrc, "SplitCharacterModalPanel.InventoryTabs.cs");
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(farmSrc, "SplitCharacterModalPanel.FarmTab.cs"));
            Assert.IsEmpty(unicodeViolations, "Glifos Unicode proibidos:\n" + string.Join("\n", unicodeViolations));

            AssertNoDarkBlueCastColorsInCSharp(tabsSrc, "SplitCharacterModalPanel.InventoryTabs.cs");
            AssertNoDarkBlueCastColorsInCSharp(farmSrc, "SplitCharacterModalPanel.FarmTab.cs");
        }

        [Test]
        public void PresentationToolbarAndGameHud_SourceContract_EnforcesBagFiltersAndMarketSales()
        {
            string toolbarSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs");
            string hudSrc = ReadRelativeAssetFile("Scripts", "Presentation", "GameHUDController.cs");

            // PartyRosterAndAutoLevel.cs: usa BagTypeFilters (sem Farming no dropdown da mochila) e oculta controles fora do compartimento Bag
            string cycleBody = ExtractMethodBody(toolbarSrc, "public void CycleInventoryTypeFilter(");
            StringAssert.Contains("InventorySortFilterLocalization.BagTypeFilters", cycleBody);
            StringAssert.DoesNotContain("AllTypeFilters", cycleBody);

            string menuBody = ExtractMethodBody(toolbarSrc, "public void ToggleInventoryTypeFilterMenu(");
            StringAssert.Contains("InventorySortFilterLocalization.BagTypeFilters", menuBody);
            StringAssert.Contains("CountNonFarmBagPlacements(_inventory, f)", menuBody);
            StringAssert.DoesNotContain("AllTypeFilters", menuBody);

            string syncBody = ExtractMethodBody(toolbarSrc, "private void SyncInventorySortForActiveTab(");
            StringAssert.Contains("_activeTab == CharacterModalTab.Inventory", syncBody);
            StringAssert.Contains("_activeInventoryCompartment == InventoryCompartment.Bag", syncBody);
            StringAssert.Contains("_inventorySortBtn.style.display = showInvControls", syncBody);
            StringAssert.Contains("_inventoryTypeFilterBtn.style.display = showInvControls", syncBody);
            StringAssert.Contains("_inventoryMultiSelectBtn.style.display = showInvControls", syncBody);
            StringAssert.Contains("InventoryItemTypeFilter.Farming", syncBody);
            StringAssert.Contains("GameSettingsManager.SetInventoryTypeFilter(InventoryItemTypeFilter.All);", syncBody);

            // GameHUDController.cs: AppendMarketSellButtons le Stacks + FarmStacks e botoes/resumos chamam OpenFarmInventory()
            string sellBody = ExtractMethodBody(hudSrc, "private void AppendMarketSellButtons(");
            StringAssert.Contains("inv.Stacks", sellBody);
            StringAssert.Contains("inv.FarmStacks", sellBody);
            StringAssert.Contains("AccumulateMarketSellEntries(", sellBody);

            StringAssert.DoesNotContain("OpenExclusiveFarmInventoryFromHud", hudSrc);
            StringAssert.DoesNotContain("\"Abrir Inventário Exclusivo da Fazenda\"", hudSrc);
            StringAssert.Contains("BuildFarmStockpileSummaryLabel(", hudSrc);
            StringAssert.Contains("TotalFarmItemQuantity", hudSrc);

            var unicodeViolations = FindForbiddenUnicodeIconsInScriptStringLiterals(toolbarSrc, "SplitCharacterModalPanel.PartyRosterAndAutoLevel.cs");
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(hudSrc, "GameHUDController.cs"));
            Assert.IsEmpty(unicodeViolations, "Glifos Unicode proibidos:\n" + string.Join("\n", unicodeViolations));
        }

        [Test]
        public void FarmInventoryTabUss_AndAllNewFileMetas_ValidAndSupported()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string ussPath = Path.Combine(assetsRoot, "Resources", "UI", "FarmInventoryTab.uss");
            Assert.IsTrue(File.Exists(ussPath), $"FarmInventoryTab.uss ausente: {ussPath}");

            string ussRaw = File.ReadAllText(ussPath);
            string ussCode = StripCssComments(ussRaw);

            string[] requiredSelectors =
            {
                "#inventory_compartment_bar",
                ".pd-inv-comp-btn",
                ".pd-inv-comp-btn:hover",
                ".pd-inv-comp-btn--active",
                ".pd-inv-comp-btn--farm-active",
                ".pd-inv-comp-badge",
                "#inventory_subtabs_ribbon",
                ".pd-inv-pill-tab",
                ".pd-inv-pill-tab:hover",
                ".pd-inv-pill-tab--active",
                ".pd-inv-pill-count",
                "#farm_inventory_root",
                "#farm_inventory_split",
                "#farm_grid_scroll",
                "#farm_cards_grid",
                "#farm_inspector_panel",
                ".pd-farm-struct-pill",
                ".pd-farm-card",
                ".pd-farm-card:hover",
                ".pd-farm-card--selected",
                ".pd-farm-card-qty",
                ".pd-farm-card-tag",
                ".pd-farm-inspector-card",
                ".pd-farm-stat-row",
                ".pd-farm-empty-box",
                ".pd-farm-danger-btn",
                ".pd-inv-dropdown-trigger",
                ".pd-inv-clear-chip",
                "#inventory_bag_category_menu",
                "#inventory_comparison_filter_menu",
                ".pd-inv-dropdown-popover",
                ".pd-inv-dropdown-opt",
                ".pd-inv-dropdown-check"
            };
            foreach (string sel in requiredSelectors)
                StringAssert.Contains(sel, ussCode, $"Seletor USS obrigatorio ausente em FarmInventoryTab.uss: {sel}");

            string[] unsupportedPatterns =
            {
                @"\bbox-shadow\s*:",
                @"\bbackdrop-filter\s*:",
                @"(?<![a-zA-Z-])gap\s*:",
                @"\brow-gap\s*:",
                @"\bcolumn-gap\s*:",
                @"\btransform\s*:",
                @"\blinear-gradient\s*\(",
                @"\bradial-gradient\s*\(",
                @"\bz-index\s*:",
                @"\bpointer-events\s*:",
                @"\buser-select\s*:",
                @"\bbox-sizing\s*:"
            };
            foreach (string pat in unsupportedPatterns)
            {
                var m = Regex.Match(ussCode, pat, RegexOptions.IgnoreCase);
                Assert.IsFalse(m.Success,
                    $"Propriedade CSS nao suportada pelo Unity UI Toolkit encontrada em FarmInventoryTab.uss: '{m.Value}'");
            }

            AssertNoForbiddenGlyphs(ussRaw, "FarmInventoryTab.uss", checkArabicPresForms: true);

            // Verificacao de todos os novos arquivos e seus .meta (GUIDs de 32 hex unicos em todo Game/Assets/)
            string[] newRelativeAssets =
            {
                Path.Combine("Scripts", "Core", "Localization", "FarmInventoryLocalization.cs"),
                Path.Combine("Resources", "UI", "FarmInventoryTab.uss"),
                Path.Combine("Resources", "Textures", "UI", "Tabs", "tab_farm_icon.png"),
                Path.Combine("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.InventoryTabs.cs"),
                Path.Combine("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.FarmTab.cs"),
                Path.Combine("Tests", "EditMode", "FarmInventoryCompartmentTests.cs")
            };

            var newGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var guidLineRx = new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);
            foreach (string rel in newRelativeAssets)
            {
                string assetFull = Path.Combine(assetsRoot, rel);
                string metaFull = assetFull + ".meta";
                Assert.IsTrue(File.Exists(assetFull), $"Novo arquivo ausente: {rel}");
                Assert.IsTrue(File.Exists(metaFull), $"Arquivo .meta ausente para novo arquivo: {rel}.meta");

                string metaText = File.ReadAllText(metaFull);
                StringAssert.Contains("fileFormatVersion: 2", metaText, $"{rel}.meta");
                var gm = guidLineRx.Match(metaText);
                Assert.IsTrue(gm.Success, $"GUID invalido em {rel}.meta");
                string guid = gm.Groups[1].Value.ToLowerInvariant();
                Assert.IsFalse(newGuids.ContainsKey(guid), $"GUID duplicado entre novos arquivos: {guid} ({rel})");
                newGuids[guid] = rel;
            }

            // Verifica unicidade global de todos os GUIDs dos novos arquivos em Game/Assets/
            var seenGlobal = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string metaPath in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                var gm = guidLineRx.Match(File.ReadAllText(metaPath));
                if (!gm.Success) continue;
                string g = gm.Groups[1].Value.ToLowerInvariant();
                if (newGuids.ContainsKey(g))
                {
                    if (seenGlobal.TryGetValue(g, out string prevPath))
                        Assert.Fail($"GUID {g} duplicado entre '{prevPath}' e '{metaPath}'");
                    seenGlobal[g] = metaPath;
                }
            }
            Assert.AreEqual(newGuids.Count, seenGlobal.Count);

            // Verificacao basica do cabecalho PNG 256x256 e TextureImporter de tab_farm_icon.png
            string iconPngPath = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Tabs", "tab_farm_icon.png");
            byte[] pngBytes = File.ReadAllBytes(iconPngPath);
            Assert.GreaterOrEqual(pngBytes.Length, 26);
            Assert.AreEqual(0x89, pngBytes[0]);
            Assert.AreEqual((byte)'P', pngBytes[1]);
            Assert.AreEqual((byte)'N', pngBytes[2]);
            Assert.AreEqual((byte)'G', pngBytes[3]);
            int width = (pngBytes[16] << 24) | (pngBytes[17] << 16) | (pngBytes[18] << 8) | pngBytes[19];
            int height = (pngBytes[20] << 24) | (pngBytes[21] << 16) | (pngBytes[22] << 8) | pngBytes[23];
            Assert.AreEqual(256, width);
            Assert.AreEqual(256, height);

            string iconMeta = File.ReadAllText(iconPngPath + ".meta");
            StringAssert.Contains("TextureImporter:", iconMeta);
            StringAssert.Contains("alphaIsTransparency: 1", iconMeta);
            StringAssert.Contains("nPOTScale: 1", iconMeta);
            StringAssert.Contains("enableMipMap: 0", iconMeta);
        }
    }
}
