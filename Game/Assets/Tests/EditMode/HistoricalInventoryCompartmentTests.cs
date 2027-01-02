using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite abrangente 100% PureCore + NUnit (zero refs UnityEngine/Presentation/Backend fora de strings,
    /// executavel diretamente no PureCoreEditMode e no Unity Editor) validando o compartimento exclusivo
    /// de Itens Historicos (0 kg, 0 espacos na mochila, assinatura visual Rosa Astral #FF78C8 + Ouro #FFE285):
    /// 1) Catalogo completo dos 25 IDs historicos (peso 0, IsStoryBound, bloqueios de venda/descarte/loja).
    /// 2) Adicao em mochila 0-slots / 0-kg exclusivamente em HistoricalStacks e convivencia com itens pesados.
    /// 3) Migracao de saves legados (Stacks + GridPlacements + OverflowMailbox) com lockstep 1:1 e coordenadas.
    /// 4) CurrentWeight ignora itens historicos mesmo se injetados crus em Stacks sem migracao.
    /// 5) Operacao transparente de GetCount, RemoveItem, EquipmentManager e GemSocketRules/BuildManifest em 0-slot/0-kg.
    /// 6) Distancias de cor RGB (>= 0.45f) do novo #FF78C8 contra Teal antigo, Ciano, Azul, Esmeralda, Ouro e Carmesim.
    /// 7) Auditoria completa de localizacao nos 7 idiomas (HistoricalInventoryLocalization + HistoricalItemRules + catalogos).
    /// 8) Contratos completos de fonte para UI/Backend/USS/PNG real 256x256 RGBA transparente e .meta GUIDs unicos.
    /// </summary>
    [TestFixture]
    public sealed class HistoricalInventoryCompartmentTests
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

        private static readonly string[] All25HistoricalIds =
        {
            DestinyCrystalGems.SwordOfDestinyItemId, // wpn_espada_do_destino
            "relic_dimensional_ring",
            "relic_cristal_genese_viva",
            "relic_mapa_eclipse",
            "relic_sextante_vivo",
            "wpn_leg_grao_arquiteto",
            "key_anel_dimensional",
            "key_memoria_intacta_anu",
            "key_vaelmora_chave_1_arvore",
            "key_vaelmora_chave_2_serpente",
            "key_vaelmora_chave_3_slime",
            "frag_01_materia",
            "frag_02_vida",
            "frag_03_energia",
            "frag_04_mente",
            "frag_05_tempo",
            "frag_06_espaco",
            "frag_07_convergencia",
            "crystal_01_materia",
            "crystal_02_chama_solar",
            "crystal_03_cinetico",
            "crystal_04_passado",
            "crystal_05_futuro",
            "crystal_06_vida",
            "crystal_07_polaridade"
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

        private static void AssertBalancedBraces(string text, string context)
        {
            int depth = 0;
            for (int i = 0; i < text.Length; i++)
            {
                if (text[i] == '{') depth++;
                else if (text[i] == '}')
                {
                    depth--;
                    Assert.GreaterOrEqual(depth, 0, $"Chave '}}' extra encontrada em {context}");
                }
            }
            Assert.AreEqual(0, depth, $"Chaves desbalanceadas em {context} (saldo={depth})");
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

        private static void AssertNoDarkBlueCastColorsInUss(string cssWithoutComments, string fileLabel)
        {
            var hexRx = new Regex(@"#([0-9a-fA-F]{6})\b", RegexOptions.Compiled);
            var rgbaRx = new Regex(@"rgba?\s*\(\s*(\d+)\s*,\s*(\d+)\s*,\s*(\d+)", RegexOptions.Compiled);
            string[] lines = cssWithoutComments.Split(new[] { "\r\n", "\n" }, StringSplitOptions.None);
            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                foreach (Match m in hexRx.Matches(line))
                {
                    string hx = m.Groups[1].Value;
                    int r = int.Parse(hx.Substring(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int g = int.Parse(hx.Substring(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    int b = int.Parse(hx.Substring(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                    if (r < 52 && g < 52 && b < 52)
                    {
                        Assert.LessOrEqual(b - r, 3,
                            $"{fileLabel}:{lineIdx + 1} hex #{hx} ({r},{g},{b}) possui dominante azulada escura.");
                    }
                }
                foreach (Match m in rgbaRx.Matches(line))
                {
                    int r = int.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                    int g = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
                    int b = int.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);
                    if (r < 52 && g < 52 && b < 52)
                    {
                        Assert.LessOrEqual(b - r, 3,
                            $"{fileLabel}:{lineIdx + 1} rgba({r},{g},{b}) possui dominante azulada escura.");
                    }
                }
            }
        }

        private static double EuclideanRgbDistance(float r1, float g1, float b1, float r2, float g2, float b2)
        {
            double dr = r1 - r2;
            double dg = g1 - g2;
            double db = b1 - b2;
            return Math.Sqrt(dr * dr + dg * dg + db * db);
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                 | (data[offset + 1] << 16)
                 | (data[offset + 2] << 8)
                 | data[offset + 3];
        }

        private static byte PaethPredictor(byte a, byte b, byte c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            return pb <= pc ? b : c;
        }

        // =====================================================================
        // 1. All 25 Historical IDs: Weight == 0f, IsStoryBound, Protection Flags
        // =====================================================================

        [Test]
        public void All25HistoricalIds_HaveZeroWeight_StoryBound_AndFullProtectionFlags()
        {
            Assert.AreEqual(25, All25HistoricalIds.Length);
            Assert.AreEqual(25, new HashSet<string>(All25HistoricalIds, StringComparer.OrdinalIgnoreCase).Count);

            var expectedSet = new HashSet<string>(All25HistoricalIds, StringComparer.OrdinalIgnoreCase);
            var catalogHistoricalIds = ItemCatalog.All
                .Where(d => d != null && d.IsHistorical)
                .Select(d => d.Id)
                .ToList();

            Assert.AreEqual(25, catalogHistoricalIds.Count,
                "ItemCatalog deve conter exatamente 25 itens com IsHistorical == true.");
            CollectionAssert.AreEquivalent(expectedSet, catalogHistoricalIds);

            int crystals = 0, keysAndRelics = 0, equip = 0, frags = 0;
            foreach (string id in All25HistoricalIds)
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item historico ausente no ItemCatalog: {id}");
                Assert.IsTrue(def.IsHistorical, $"{id} deve ter IsHistorical == true");
                Assert.IsTrue(def.IsStoryBound, $"{id} deve ter IsStoryBound == true");
                Assert.IsTrue(HistoricalItemRules.IsHistorical(def), id);
                Assert.IsTrue(HistoricalItemRules.IsHistorical(id), id);
                Assert.IsTrue(InventorySystem.IsHistoricalItem(def), id);
                Assert.IsTrue(InventorySystem.IsHistoricalItem(id), id);
                Assert.AreEqual(0f, def.Weight, 0.0001f, $"{id} deve ter Weight == 0f");
                Assert.IsTrue(def.IsSellProtected, $"{id} deve ter IsSellProtected == true");
                Assert.IsFalse(def.CanSell, $"{id} deve ter CanSell == false");
                Assert.IsFalse(def.CanDiscard, $"{id} deve ter CanDiscard == false");
                Assert.IsFalse(def.CanBeSoldByShop, $"{id} deve ter CanBeSoldByShop == false");
                Assert.IsFalse(HistoricalItemRules.CanSell(def), id);
                Assert.IsFalse(HistoricalItemRules.CanDiscard(def), id);
                Assert.IsFalse(HistoricalItemRules.CanListInShop(def), id);
                Assert.IsFalse(UniversalShopLogic.IsQuickSellJunk(def), id);

                var cat = InventorySystem.ClassifyHistoricalCategory(def);
                switch (cat)
                {
                    case HistoricalInventoryCategoryFilter.Crystals: crystals++; break;
                    case HistoricalInventoryCategoryFilter.KeysAndRelics: keysAndRelics++; break;
                    case HistoricalInventoryCategoryFilter.Equipment: equip++; break;
                    case HistoricalInventoryCategoryFilter.Fragments: frags++; break;
                    default:
                        Assert.Fail($"Categoria historica inesperada {cat} para {id}");
                        break;
                }
            }

            Assert.AreEqual(7, crystals, "Devem existir 7 Cristais do Destino");
            Assert.AreEqual(8, keysAndRelics, "Devem existir 8 Chaves e Reliquias");
            Assert.AreEqual(3, equip, "Devem existir 3 Equipamentos historicos");
            Assert.AreEqual(7, frags, "Devem existir 7 Fragmentos");

            // Guarda do Ferreiro: sacrificio de arma historica bloqueado antes de consumir
            var enchantState = new WeaponEnchantProgressState();
            var guardInv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(guardInv.AddItem("wpn_espada_do_destino", 1));
            var sacRes = BlacksmithEnchantAndDismantleSystem.FeedSacrificeWeaponXp(
                enchantState, guardInv, "wpn_leg_grao_arquiteto", "wpn_espada_do_destino", 1);
            Assert.IsFalse(sacRes.Ok, "Arma historica nao pode ser sacrificada no Ferreiro");
            Assert.AreEqual(1, guardInv.GetCount("wpn_espada_do_destino"));
        }

        // =====================================================================
        // 2. Adding All 25 Historical Items to 0-Slot / 0-Weight Inventory
        // =====================================================================

        [Test]
        public void AddingAll25HistoricalItems_ToZeroSlotZeroWeightInventory_SucceedsIntoHistoricalStacksOnly()
        {
            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };

            foreach (string id in All25HistoricalIds)
            {
                bool ok = inv.TryAddItemWithReason(id, 1, out InventoryRejectReason reason);
                Assert.IsTrue(ok, $"Falha ao adicionar item historico '{id}' em mochila 0-slot/0-kg (reason={reason})");
                Assert.AreEqual(InventoryRejectReason.None, reason, id);
            }

            Assert.AreEqual(25, inv.HistoricalStacks.Count);
            Assert.AreEqual(25, inv.DistinctHistoricalItemCount);
            Assert.AreEqual(25, inv.TotalHistoricalItemQuantity);
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.GridPlacements.Count);
            Assert.AreEqual(0, inv.OverflowMailbox.Count);
            Assert.AreEqual(0, inv.UsedGridCells);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            foreach (string id in All25HistoricalIds)
            {
                Assert.AreEqual(1, inv.GetHistoricalCount(id), id);
                Assert.AreEqual(1, inv.GetCount(id), id);
                Assert.AreEqual(1, inv.GetCount(id.ToUpperInvariant()), $"GetCount case-insensitive para {id}");
            }

            Assert.AreEqual(25, inv.GetFilteredHistoricalStacks(HistoricalInventoryCategoryFilter.All).Count);
            Assert.AreEqual(7, inv.GetFilteredHistoricalStacks(HistoricalInventoryCategoryFilter.Crystals).Count);
            Assert.AreEqual(8, inv.GetFilteredHistoricalStacks(HistoricalInventoryCategoryFilter.KeysAndRelics).Count);
            Assert.AreEqual(3, inv.GetFilteredHistoricalStacks(HistoricalInventoryCategoryFilter.Equipment).Count);
            Assert.AreEqual(7, inv.GetFilteredHistoricalStacks(HistoricalInventoryCategoryFilter.Fragments).Count);

            // Itens comuns com peso/espaco continuam bloqueados pela mochila 0-slot/0-kg
            Assert.IsFalse(inv.TryAddItemWithReason("ore_iron", 1, out InventoryRejectReason regularReason));
            Assert.AreNotEqual(InventoryRejectReason.None, regularReason);
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);
        }

        // =====================================================================
        // 3. Adding Historical Items Alongside Weighted Regular Bag Items
        // =====================================================================

        [Test]
        public void AddingHistoricalItems_AlongsideWeightedRegularItems_AddsZeroWeightAndZeroGridCells()
        {
            var swordDef = ItemCatalog.Get("eq_sword_iron");
            var potDef = ItemCatalog.Get("pot_heal");
            var oreDef = ItemCatalog.Get("ore_iron");
            Assert.IsNotNull(swordDef);
            Assert.IsNotNull(potDef);
            Assert.IsNotNull(oreDef);

            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            Assert.IsTrue(inv.AddItem("eq_sword_iron", 1));
            Assert.IsTrue(inv.AddItem("pot_heal", 3));
            Assert.IsTrue(inv.AddItem("ore_iron", 5));

            float weightBefore = inv.CurrentWeight;
            int usedCellsBefore = inv.UsedGridCells;
            int stacksBefore = inv.Stacks.Count;
            int placementsBefore = inv.GridPlacements.Count;

            double expectedRegularWeight = Math.Round(
                (double)swordDef.Weight * 1 + (double)potDef.Weight * 3 + (double)oreDef.Weight * 5, 2);
            Assert.Greater(weightBefore, 0f);
            Assert.Greater(usedCellsBefore, 0);
            Assert.AreEqual((float)expectedRegularWeight, weightBefore, 0.001f);
            Assert.AreEqual(3, stacksBefore);
            Assert.AreEqual(3, placementsBefore);

            foreach (string id in All25HistoricalIds)
                Assert.IsTrue(inv.TryAddItemWithReason(id, 1, out InventoryRejectReason reason) && reason == InventoryRejectReason.None, id);

            Assert.AreEqual(weightBefore, inv.CurrentWeight, 0.0001f,
                "Nenhum item historico pode adicionar peso na mochila.");
            Assert.AreEqual(usedCellsBefore, inv.UsedGridCells,
                "Nenhum item historico pode consumir celulas da grade 10x8.");
            Assert.AreEqual(stacksBefore, inv.Stacks.Count);
            Assert.AreEqual(placementsBefore, inv.GridPlacements.Count);
            Assert.AreEqual(25, inv.HistoricalStacks.Count);
            Assert.AreEqual(25, inv.TotalHistoricalItemQuantity);

            // Mesmo com mochila no teto exato de peso e slots (3 slots, peso exato), todos os 25 historicos entram!
            var exactCapInv = new InventorySystem { MaxSlots = 3, MaxWeight = weightBefore };
            Assert.IsTrue(exactCapInv.AddItem("eq_sword_iron", 1));
            Assert.IsTrue(exactCapInv.AddItem("pot_heal", 3));
            Assert.IsTrue(exactCapInv.AddItem("ore_iron", 5));
            Assert.IsFalse(exactCapInv.AddItem("drop_slime", 1), "Mochila lotada deve rejeitar item comum");
            foreach (string id in All25HistoricalIds)
                Assert.IsTrue(exactCapInv.AddItem(id, 1), $"Mochila cheia nao pode bloquear historico '{id}'");
            Assert.AreEqual(weightBefore, exactCapInv.CurrentWeight, 0.0001f);
            Assert.AreEqual(3, exactCapInv.Stacks.Count);

            // Hover engine reporta 0 kg e veredito historico para reliquia nao-equipavel
            var hero = new CombatUnitState { UnitId = "u_hover", Name = "Kael", Level = 10 };
            var relicHover = ItemHoverComparisonEngine.BuildComparison(ItemCatalog.Get("relic_cristal_genese_viva"), hero, 1);
            Assert.AreEqual(0f, relicHover.TotalWeightKg, 0.0001f);
            Assert.AreEqual("ITEM HISTÓRICO · 0 KG · 0 ESPAÇOS", relicHover.VerdictLabel);

            var swordHover = ItemHoverComparisonEngine.BuildComparison(ItemCatalog.Get("wpn_espada_do_destino"), hero, 1);
            Assert.AreEqual(0f, swordHover.TotalWeightKg, 0.0001f);
        }

        // =====================================================================
        // 4. Legacy Bag Migration (Stacks + GridPlacements + OverflowMailbox)
        // =====================================================================

        [Test]
        public void MigrateHistoricalItemsFromBag_MovesStacksPlacementsAndOverflow_PreservingCoordsAndLockstep()
        {
            var potDef = ItemCatalog.Get("pot_heal");
            var swordDef = ItemCatalog.Get("eq_sword_iron");
            var oreDef = ItemCatalog.Get("ore_iron");
            Assert.IsNotNull(potDef);
            Assert.IsNotNull(swordDef);
            Assert.IsNotNull(oreDef);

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

            InjectLegacy("p0", "key_anel_dimensional", ItemQuality.Normal, 1, 0, 0);
            InjectLegacy("p1", "pot_heal", ItemQuality.Normal, 3, 3, 1, Math.Max(1, potDef.GridWidth), Math.Max(1, potDef.GridHeight));
            InjectLegacy("p2", "relic_cristal_genese_viva", ItemQuality.Normal, 1, 1, 0);
            InjectLegacy("p3", "eq_sword_iron", ItemQuality.Silver, 1, 6, 2, Math.Max(1, swordDef.GridWidth), Math.Max(1, swordDef.GridHeight));
            InjectLegacy("p4", "crystal_01_materia", ItemQuality.Normal, 1, 2, 0);
            InjectLegacy("p5", "ore_iron", ItemQuality.Normal, 5, 0, 4, Math.Max(1, oreDef.GridWidth), Math.Max(1, oreDef.GridHeight));

            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "frag_06_espaco", Quality = ItemQuality.Normal, Quantity = 1 });
            legacyInv.OverflowMailbox.Add(new ItemStack { ItemId = "drop_slime", Quality = ItemQuality.Normal, Quantity = 4 });

            double expectedRegularWeight = Math.Round(
                (double)potDef.Weight * 3 + (double)swordDef.Weight * 1 + (double)oreDef.Weight * 5, 2);

            int stacksBefore = legacyInv.Stacks.Count;
            int cellsBefore = legacyInv.GridPlacements.Sum(p => p == null ? 0 : Math.Max(1, p.Width) * Math.Max(1, p.Height));
            float weightBefore = legacyInv.CurrentWeight;

            // CurrentWeight ja exclui itens historicos mesmo antes da migracao (peso = apenas itens comuns)
            Assert.AreEqual((float)expectedRegularWeight, weightBefore, 0.001f);

            int moved = legacyInv.MigrateHistoricalItemsFromBag();
            Assert.AreEqual(4, moved, "3 historicos na grade + 1 no OverflowMailbox devem migrar");

            // Idempotencia: segunda execucao nao altera nem duplica nada
            Assert.AreEqual(0, legacyInv.MigrateHistoricalItemsFromBag());

            // Todos os 4 historicos em HistoricalStacks
            Assert.AreEqual(4, legacyInv.HistoricalStacks.Count);
            Assert.AreEqual(1, legacyInv.GetHistoricalCount("key_anel_dimensional"));
            Assert.AreEqual(1, legacyInv.GetHistoricalCount("relic_cristal_genese_viva"));
            Assert.AreEqual(1, legacyInv.GetHistoricalCount("crystal_01_materia"));
            Assert.AreEqual(1, legacyInv.GetHistoricalCount("frag_06_espaco"));

            // Celulas e pilhas na mochila caem e peso permanece <= antes (apenas itens regulares)
            int cellsAfter = legacyInv.GridPlacements.Sum(p => p == null ? 0 : Math.Max(1, p.Width) * Math.Max(1, p.Height));
            Assert.Less(legacyInv.Stacks.Count, stacksBefore);
            Assert.Less(cellsAfter, cellsBefore);
            Assert.LessOrEqual(legacyInv.CurrentWeight, weightBefore);
            Assert.AreEqual((float)expectedRegularWeight, legacyInv.CurrentWeight, 0.001f);

            // Lockstep 1:1 e coordenadas exatas (GridX, GridY) dos itens regulares preservadas
            Assert.AreEqual(3, legacyInv.Stacks.Count);
            Assert.AreEqual(legacyInv.Stacks.Count, legacyInv.GridPlacements.Count);
            for (int i = 0; i < legacyInv.Stacks.Count; i++)
            {
                var st = legacyInv.Stacks[i];
                var pl = legacyInv.GridPlacements[i];
                Assert.IsFalse(InventorySystem.IsHistoricalItem(st.ItemId), $"Item historico residual em Stacks: {st.ItemId}");
                Assert.AreEqual(st.ItemId, pl.ItemId);
                Assert.AreEqual(st.Quality, pl.Quality);
                Assert.AreEqual(st.Quantity, pl.Quantity);
            }

            Assert.AreEqual("pot_heal", legacyInv.GridPlacements[0].ItemId);
            Assert.AreEqual(3, legacyInv.GridPlacements[0].GridX);
            Assert.AreEqual(1, legacyInv.GridPlacements[0].GridY);

            Assert.AreEqual("eq_sword_iron", legacyInv.GridPlacements[1].ItemId);
            Assert.AreEqual(6, legacyInv.GridPlacements[1].GridX);
            Assert.AreEqual(2, legacyInv.GridPlacements[1].GridY);

            Assert.AreEqual("ore_iron", legacyInv.GridPlacements[2].ItemId);
            Assert.AreEqual(0, legacyInv.GridPlacements[2].GridX);
            Assert.AreEqual(4, legacyInv.GridPlacements[2].GridY);

            // OverflowMailbox mantem apenas o item nao-historico drop_slime
            Assert.AreEqual(1, legacyInv.OverflowMailbox.Count);
            Assert.AreEqual("drop_slime", legacyInv.OverflowMailbox[0].ItemId);
            Assert.AreEqual(4, legacyInv.OverflowMailbox[0].Quantity);

            // Recuperacao mesmo quando save legado chega fora de lockstep (Stacks != GridPlacements)
            var outOfLockstep = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            outOfLockstep.Stacks.Add(new ItemStack { ItemId = "crystal_01_materia", Quality = ItemQuality.Normal, Quantity = 1 });
            outOfLockstep.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 2 });
            outOfLockstep.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "orphan_frag",
                ItemId = "frag_06_espaco",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 1,
                Height = 1
            });

            int recovered = outOfLockstep.MigrateHistoricalItemsFromBag();
            Assert.AreEqual(2, recovered);
            Assert.AreEqual(1, outOfLockstep.GetHistoricalCount("crystal_01_materia"));
            Assert.AreEqual(1, outOfLockstep.GetHistoricalCount("frag_06_espaco"));
            Assert.AreEqual(1, outOfLockstep.Stacks.Count);
            Assert.AreEqual(1, outOfLockstep.GridPlacements.Count);
            Assert.AreEqual("pot_heal", outOfLockstep.Stacks[0].ItemId);
            Assert.AreEqual(2, outOfLockstep.Stacks[0].Quantity);
        }

        // =====================================================================
        // 5. CurrentWeight Skips Unmigrated Historical Items in Raw Stacks
        // =====================================================================

        [Test]
        public void CurrentWeight_SkipsUnmigratedHistoricalItems_EvenWhenInjectedRawIntoStacks()
        {
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            inv.Stacks.Add(new ItemStack { ItemId = "wpn_espada_do_destino", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.Stacks.Add(new ItemStack { ItemId = "wpn_leg_grao_arquiteto", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.Stacks.Add(new ItemStack { ItemId = "relic_dimensional_ring", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.Stacks.Add(new ItemStack { ItemId = "relic_cristal_genese_viva", Quality = ItemQuality.Normal, Quantity = 5 });
            inv.Stacks.Add(new ItemStack { ItemId = "CRYSTAL_01_MATERIA", Quality = ItemQuality.Normal, Quantity = 2 });
            inv.Stacks.Add(new ItemStack { ItemId = "frag_06_espaco", Quality = ItemQuality.Normal, Quantity = 3 });
            inv.Stacks.Add(new ItemStack { ItemId = "key_anel_dimensional", Quality = ItemQuality.Normal, Quantity = 1 });

            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f,
                "CurrentWeight deve ignorar 100% dos itens historicos mesmo antes da migracao.");

            var oreDef = ItemCatalog.Get("ore_iron");
            Assert.IsNotNull(oreDef);
            inv.Stacks.Add(new ItemStack { ItemId = "ore_iron", Quality = ItemQuality.Normal, Quantity = 4 });
            float expectedOreWeight = (float)Math.Round((double)oreDef.Weight * 4, 2);

            Assert.AreEqual(expectedOreWeight, inv.CurrentWeight, 0.001f,
                "CurrentWeight deve somar apenas o peso dos itens nao-historicos presentes em Stacks.");
        }

        // =====================================================================
        // 6. Transparent GetCount, RemoveItem, EquipmentManager & GemSocketRules in 0-Slot/0-Kg
        // =====================================================================

        [Test]
        public void TransparentApis_EquipmentAndDestinyGemSockets_WorkWithZeroSlotsAndZeroWeight()
        {
            // 1) GetCount e RemoveItem transparentes em mochila 0-slot/0-kg
            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };
            Assert.IsTrue(inv.AddItem("key_vaelmora_chave_1_arvore", 1));
            Assert.IsTrue(inv.AddItem("frag_01_materia", 1));
            Assert.AreEqual(1, inv.GetCount("key_vaelmora_chave_1_arvore"));
            Assert.AreEqual(1, inv.GetCount("frag_01_materia"));
            Assert.IsTrue(inv.RemoveItem("key_vaelmora_chave_1_arvore", 1));
            Assert.AreEqual(0, inv.GetCount("key_vaelmora_chave_1_arvore"));
            Assert.AreEqual(0, inv.GetHistoricalCount("key_vaelmora_chave_1_arvore"));
            Assert.IsFalse(inv.RemoveItem("key_vaelmora_chave_1_arvore", 1));
            Assert.AreEqual(0, inv.Stacks.Count);

            // 2) EquipmentManager.EquipItemInSlot / UnequipSlot / AutoEquipBestFromInventory
            Assert.IsTrue(inv.AddItem("wpn_espada_do_destino", 1));
            Assert.IsTrue(inv.AddItem("relic_dimensional_ring", 1));
            Assert.IsTrue(inv.AddItem("wpn_leg_grao_arquiteto", 1));

            var unit = new CombatUnitState
            {
                UnitId = "hero_hist",
                Name = "Kael",
                Level = 30,
                BaseAtk = 32,
                BaseMag = 12
            };

            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "wpn_espada_do_destino", EquipmentSlot.Weapon, inv, out string eqMsg), eqMsg);
            Assert.AreEqual("wpn_espada_do_destino", unit.EquippedWeaponId);
            Assert.AreEqual(0, inv.GetCount("wpn_espada_do_destino"));

            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "relic_dimensional_ring", EquipmentSlot.Ring, inv, out string ringMsg), ringMsg);
            Assert.AreEqual("relic_dimensional_ring", unit.EquippedRingId);
            Assert.AreEqual(0, inv.GetCount("relic_dimensional_ring"));

            // Troca de arma pela wpn_leg_grao_arquiteto devolve wpn_espada_do_destino direto para HistoricalStacks em 0-slot/0-kg
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "wpn_leg_grao_arquiteto", EquipmentSlot.Weapon, inv, out string swapMsg), swapMsg);
            Assert.AreEqual("wpn_leg_grao_arquiteto", unit.EquippedWeaponId);
            Assert.AreEqual(1, inv.GetHistoricalCount("wpn_espada_do_destino"));
            Assert.AreEqual(0, inv.Stacks.Count);

            Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Weapon, inv, out string uneqWpnMsg), uneqWpnMsg);
            Assert.IsTrue(string.IsNullOrEmpty(unit.EquippedWeaponId));
            Assert.AreEqual(1, inv.GetHistoricalCount("wpn_leg_grao_arquiteto"));

            Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Ring, inv, out string uneqRingMsg), uneqRingMsg);
            Assert.IsTrue(string.IsNullOrEmpty(unit.EquippedRingId));
            Assert.AreEqual(1, inv.GetHistoricalCount("relic_dimensional_ring"));
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            // AutoEquipBestFromInventory com Stacks vazio (somente HistoricalStacks)
            int autoCount = EquipmentManager.AutoEquipBestFromInventory(
                unit, inv, AutoLevelUpDestinyMode.Aggressive, out List<string> equippedNames);
            Assert.AreEqual(2, autoCount, "AutoEquip deve equipar a melhor arma e o anel diretamente de HistoricalStacks");
            Assert.AreEqual(2, equippedNames.Count);
            Assert.AreEqual("wpn_leg_grao_arquiteto", unit.EquippedWeaponId);
            Assert.AreEqual("relic_dimensional_ring", unit.EquippedRingId);
            Assert.AreEqual(0, inv.Stacks.Count);

            // Agora testar AutoEquip substituindo wpn_espada_do_destino -> wpn_leg_grao_arquiteto
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "wpn_espada_do_destino", EquipmentSlot.Weapon, inv, out _));
            Assert.AreEqual("wpn_espada_do_destino", unit.EquippedWeaponId);
            Assert.AreEqual(1, inv.GetHistoricalCount("wpn_leg_grao_arquiteto"));
            int upgradeCount = EquipmentManager.AutoEquipBestFromInventory(
                unit, inv, AutoLevelUpDestinyMode.Balanced, out _);
            Assert.AreEqual(1, upgradeCount);
            Assert.AreEqual("wpn_leg_grao_arquiteto", unit.EquippedWeaponId);
            Assert.AreEqual(1, inv.GetHistoricalCount("wpn_espada_do_destino"));

            // 3) GemSocketRules: TrySocket / TryUnsocket / TryReturnAllGemsFromSlots / BuildManifest com crystal_01..07 + Espada do Destino em 0-slot/0-kg
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, "wpn_espada_do_destino", EquipmentSlot.Weapon, inv, out _));
            Assert.AreEqual("wpn_espada_do_destino", unit.EquippedWeaponId);

            foreach (var cd in DestinyCrystalCatalog.All)
                Assert.IsTrue(inv.AddItem(cd.CrystalId, 1), cd.CrystalId);

            // Manifesto antes de engastar: todos os 7 cristais presentes em m.bag a partir de HistoricalStacks
            var manifestBefore = GemSocketRules.BuildManifest(new[] { unit }, inv);
            foreach (var cd in DestinyCrystalCatalog.All)
            {
                var entry = manifestBefore.bag.Find(b => string.Equals(b.id, cd.CrystalId, StringComparison.OrdinalIgnoreCase));
                Assert.IsNotNull(entry, $"BuildManifest.bag deve incluir cristal '{cd.CrystalId}' vindo de HistoricalStacks");
                Assert.AreEqual(1, entry.qty, cd.CrystalId);
            }

            // Engasta todos os 7 cristais
            foreach (var cd in DestinyCrystalCatalog.All)
            {
                int socketIdx = DestinyCrystalGems.SocketIndexFor(cd);
                var sockRes = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, socketIdx, cd.CrystalId, inv);
                Assert.IsTrue(sockRes.Success, $"Falha ao engastar {cd.CrystalId}: {sockRes.Code}");
                Assert.AreEqual(0, inv.GetCount(cd.CrystalId));
            }
            Assert.AreEqual(7, DestinyCrystalGems.EvaluateActive(unit).ActiveCount);
            Assert.IsTrue(DestinyCrystalGems.EvaluateActive(unit).FullAwakening);

            var manifestSocketed = GemSocketRules.BuildManifest(new[] { unit }, inv);
            Assert.AreEqual(1, manifestSocketed.heroes.Count);
            Assert.AreEqual(7, manifestSocketed.heroes[0].sockets.Count);
            Assert.AreEqual(0, manifestSocketed.bag.Count);

            // TryUnsocket devolve para HistoricalStacks em mochila 0-slot/0-kg
            var c3 = DestinyCrystalCatalog.GetByNumber(3);
            var unsockRes = GemSocketRules.TryUnsocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(c3), inv);
            Assert.IsTrue(unsockRes.Success, unsockRes.Code.ToString());
            Assert.AreEqual(GemSocketResultCode.Removed, unsockRes.Code);
            Assert.AreEqual(1, inv.GetHistoricalCount(c3.CrystalId));
            Assert.AreEqual(0, inv.Stacks.Count);

            var manifestPartial = GemSocketRules.BuildManifest(new[] { unit }, inv);
            Assert.AreEqual(6, manifestPartial.heroes[0].sockets.Count);
            Assert.IsTrue(manifestPartial.bag.Any(b => b.id == c3.CrystalId && b.qty == 1));

            // TryReturnAllGemsFromSlots devolve os 6 restantes para HistoricalStacks mesmo com MaxSlots = 0, MaxWeight = 0f
            Assert.IsTrue(GemSocketRules.TryReturnAllGemsFromSlots(unit, inv, new[] { EquipmentSlot.Weapon }, out var returnedGems));
            Assert.AreEqual(6, returnedGems.Count);
            foreach (var cd in DestinyCrystalCatalog.All)
                Assert.AreEqual(1, inv.GetHistoricalCount(cd.CrystalId), cd.CrystalId);

            // Reengasta todos os 7 e desequipa a Espada do Destino: espada + 7 cristais retornam a HistoricalStacks em 0-slot/0-kg
            foreach (var cd in DestinyCrystalCatalog.All)
                Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(cd), cd.CrystalId, inv).Success);

            Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Weapon, inv, out string fullUneqMsg), fullUneqMsg);
            Assert.IsTrue(string.IsNullOrEmpty(unit.EquippedWeaponId));
            Assert.AreEqual(1, inv.GetHistoricalCount("wpn_espada_do_destino"));
            foreach (var cd in DestinyCrystalCatalog.All)
                Assert.AreEqual(1, inv.GetHistoricalCount(cd.CrystalId), cd.CrystalId);
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.GridPlacements.Count);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);
        }

        // =====================================================================
        // 6B. OverflowMailbox & Case-Insensitive Routing Guards
        // =====================================================================

        [Test]
        public void TryClaimOverflowMailbox_RoutesHistoricalFarmAndPetItemsOutOfRegularBag()
        {
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            inv.OverflowMailbox.Add(new ItemStack { ItemId = "frag_06_espaco", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.OverflowMailbox.Add(new ItemStack { ItemId = "relic_cristal_genese_viva", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.OverflowMailbox.Add(new ItemStack { ItemId = "seed_turnip", Quality = ItemQuality.Silver, Quantity = 4 });
            inv.OverflowMailbox.Add(new ItemStack { ItemId = "pet_pug", Quality = ItemQuality.Normal, Quantity = 1 });

            int claimed = inv.TryClaimOverflowMailbox();
            Assert.AreEqual(7, claimed);
            Assert.AreEqual(0, inv.OverflowMailbox.Count);
            Assert.AreEqual(1, inv.GetHistoricalCount("frag_06_espaco"));
            Assert.AreEqual(1, inv.GetHistoricalCount("relic_cristal_genese_viva"));
            Assert.AreEqual(2, inv.HistoricalStacks.Count);
            Assert.AreEqual(4, inv.GetFarmCount("seed_turnip", ItemQuality.Silver));
            Assert.AreEqual(1, inv.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(0, inv.Stacks.Count, "Overflow historico/fazenda/pet nao pode cair em Stacks da mochila.");
            Assert.AreEqual(0, inv.GridPlacements.Count, "Overflow historico/fazenda/pet nao pode ocupar GridPlacements.");
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);
            Assert.AreEqual(0, inv.UsedGridCells);

            // Tambem via EnsureGridSynchronized / UsedGridCells com ID maiusculo e item regular misto
            var viaSync = new InventorySystem { MaxSlots = 48, MaxWeight = 175f };
            viaSync.OverflowMailbox.Add(new ItemStack { ItemId = "FRAG_06_ESPACO", Quality = ItemQuality.Normal, Quantity = 1 });
            viaSync.OverflowMailbox.Add(new ItemStack { ItemId = "relic_cristal_genese_viva", Quality = ItemQuality.Normal, Quantity = 1 });
            viaSync.OverflowMailbox.Add(new ItemStack { ItemId = "seed_turnip", Quality = ItemQuality.Normal, Quantity = 2 });
            viaSync.OverflowMailbox.Add(new ItemStack { ItemId = "pet_pug", Quality = ItemQuality.Normal, Quantity = 1 });

            int cellsAfterSync = viaSync.UsedGridCells;
            Assert.AreEqual(0, cellsAfterSync);
            Assert.AreEqual(0, viaSync.OverflowMailbox.Count);
            Assert.AreEqual(0, viaSync.Stacks.Count);
            Assert.AreEqual(0, viaSync.GridPlacements.Count);
            Assert.AreEqual(0f, viaSync.CurrentWeight, 0.0001f);
            Assert.AreEqual(1, viaSync.GetHistoricalCount("frag_06_espaco"));
            Assert.AreEqual(1, viaSync.GetHistoricalCount("relic_cristal_genese_viva"));
            Assert.AreEqual(2, viaSync.GetFarmCount("seed_turnip"));
            Assert.AreEqual(1, viaSync.GetOwnedPetCount("pet_pug"));
            Assert.IsTrue(viaSync.HistoricalStacks.All(s =>
                s.ItemId == "frag_06_espaco" || s.ItemId == "relic_cristal_genese_viva"));
        }

        [Test]
        public void TryAddItemWithReason_AcceptsUppercaseHistoricalId_RoutesToHistoricalStacks()
        {
            var inv = new InventorySystem { MaxSlots = 0, MaxWeight = 0f };

            bool addedSword = inv.TryAddItemWithReason("WPN_ESPADA_DO_DESTINO", 1, out InventoryRejectReason swordReason);
            Assert.IsTrue(addedSword, $"ID historico em maiusculas deve ser aceito (reason={swordReason})");
            Assert.AreEqual(InventoryRejectReason.None, swordReason);
            Assert.AreEqual(1, inv.HistoricalStacks.Count);
            Assert.AreEqual("wpn_espada_do_destino", inv.HistoricalStacks[0].ItemId);
            Assert.AreEqual(1, inv.GetHistoricalCount("wpn_espada_do_destino"));
            Assert.AreEqual(1, inv.GetCount("WPN_ESPADA_DO_DESTINO"));
            Assert.AreEqual(1, inv.GetCount("wpn_espada_do_destino"));
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.GridPlacements.Count);
            Assert.AreEqual(0, inv.UsedGridCells);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);

            Assert.IsTrue(inv.TryAddItemWithReason("RELIC_CRISTAL_GENESE_VIVA", 1, out InventoryRejectReason relicReason) && relicReason == InventoryRejectReason.None);
            Assert.IsTrue(inv.TryAddItemWithReason("CRYSTAL_01_MATERIA", 1, out InventoryRejectReason crystalReason) && crystalReason == InventoryRejectReason.None);
            Assert.AreEqual(3, inv.HistoricalStacks.Count);
            Assert.AreEqual(0, inv.Stacks.Count);
            Assert.AreEqual(0, inv.GridPlacements.Count);
            Assert.AreEqual(0, inv.UsedGridCells);
            Assert.AreEqual(0f, inv.CurrentWeight, 0.0001f);
        }

        // =====================================================================
        // 7. Signature Color #FF78C8 Distance Checks (>= 0.45f)
        // =====================================================================

        [Test]
        public void HistoricalSignatureColor_HasMinimumEuclideanRgbDistance_FromAllCompetingPalettes()
        {
            Assert.AreEqual(1.00f, HistoricalItemRules.ColorR, 0.001f);
            Assert.AreEqual(0.47f, HistoricalItemRules.ColorG, 0.001f);
            Assert.AreEqual(0.78f, HistoricalItemRules.ColorB, 0.001f);
            Assert.AreEqual("#FF78C8", HistoricalItemRules.HexPrimary);

            Assert.AreEqual(1.00f, HistoricalItemRules.AccentR, 0.001f);
            Assert.AreEqual(0.89f, HistoricalItemRules.AccentG, 0.001f);
            Assert.AreEqual(0.52f, HistoricalItemRules.AccentB, 0.001f);
            Assert.AreEqual("#FFE285", HistoricalItemRules.HexAccent);

            var competingPalettes = new (string label, float r, float g, float b)[]
            {
                ("Old Teal",           0.18f,  0.90f,  0.79f),
                ("Normal Cyan",        0.24f,  0.88f,  1.00f),
                ("Rare Blue",          0.22f,  0.74f,  1.00f),
                ("Farm Emerald",       0.204f, 0.827f, 0.600f),
                ("Legendary Gold",     1.00f,  0.84f,  0.22f),
                ("BossUnique Crimson", BossUniqueItemRules.PrimaryR, BossUniqueItemRules.PrimaryG, BossUniqueItemRules.PrimaryB)
            };

            Assert.AreEqual(0.96f, BossUniqueItemRules.PrimaryR, 0.001f);
            Assert.AreEqual(0.24f, BossUniqueItemRules.PrimaryG, 0.001f);
            Assert.AreEqual(0.36f, BossUniqueItemRules.PrimaryB, 0.001f);

            foreach (var c in competingPalettes)
            {
                double dist = EuclideanRgbDistance(
                    HistoricalItemRules.ColorR, HistoricalItemRules.ColorG, HistoricalItemRules.ColorB,
                    c.r, c.g, c.b);
                Assert.GreaterOrEqual(dist, 0.45d,
                    $"Cor historica #FF78C8 precisa ter distancia RGB >= 0.45 de '{c.label}' ({c.r}, {c.g}, {c.b}), atual={dist:F4}");
            }
        }

        // =====================================================================
        // 8. Full 7-Language Localization Audit
        // =====================================================================

        [Test]
        public void LocalizationAudit_All7Languages_HistoricalInventoryAndRules_ValidDistinctAndClean()
        {
            var histCats = HistoricalInventoryLocalization.AllHistoricalCategories;
            Assert.AreEqual(5, histCats.Count);
            CollectionAssert.AreEqual(
                new[]
                {
                    HistoricalInventoryCategoryFilter.All,
                    HistoricalInventoryCategoryFilter.Crystals,
                    HistoricalInventoryCategoryFilter.KeysAndRelics,
                    HistoricalInventoryCategoryFilter.Equipment,
                    HistoricalInventoryCategoryFilter.Fragments
                },
                histCats);

            var histDef = ItemCatalog.Get("relic_cristal_genese_viva");
            var petDef = ItemCatalog.Get("pet_pug");
            Assert.IsNotNull(histDef);
            Assert.IsNotNull(petDef);

            var brTexts = new Dictionary<string, string>(StringComparer.Ordinal);
            var enTexts = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (var lang in AllLanguages)
            {
                var entries = new List<KeyValuePair<string, string>>
                {
                    new KeyValuePair<string, string>("Rules.TierLabel", HistoricalItemRules.TierLabel(lang)),
                    new KeyValuePair<string, string>("Rules.NoSellNote", HistoricalItemRules.NoSellNote(lang)),
                    new KeyValuePair<string, string>("Rules.SellRefusal(hist)", HistoricalItemRules.SellRefusal(histDef, lang)),
                    new KeyValuePair<string, string>("Rules.SellRefusal(pet)", HistoricalItemRules.SellRefusal(petDef, lang)),
                    new KeyValuePair<string, string>("Rules.DiscardRefusal(hist)", HistoricalItemRules.DiscardRefusal(histDef, lang)),
                    new KeyValuePair<string, string>("Rules.DiscardRefusal(pet)", HistoricalItemRules.DiscardRefusal(petDef, lang)),

                    new KeyValuePair<string, string>("Loc.CompLabel", HistoricalInventoryLocalization.GetHistoricalCompartmentLabel(lang)),
                    new KeyValuePair<string, string>("Loc.CompTooltip", HistoricalInventoryLocalization.GetHistoricalCompartmentTooltip(lang)),
                    new KeyValuePair<string, string>("Loc.StatusChip", HistoricalInventoryLocalization.GetHistoricalStatusChipLabel(lang)),
                    new KeyValuePair<string, string>("Loc.TooltipMetaSuffix", HistoricalInventoryLocalization.GetTooltipMetaWeightSpaceSuffix(lang)),
                    new KeyValuePair<string, string>("Loc.ZeroBadge", HistoricalInventoryLocalization.GetZeroWeightZeroSpaceBadge(lang)),
                    new KeyValuePair<string, string>("Loc.HeaderTitle", HistoricalInventoryLocalization.GetHistoricalHeaderTitle(lang)),
                    new KeyValuePair<string, string>("Loc.HeaderSub", HistoricalInventoryLocalization.GetHistoricalHeaderSubtitle(lang)),
                    new KeyValuePair<string, string>("Loc.TelemetryCount(1)", HistoricalInventoryLocalization.GetTelemetryCountPill(lang, 1, 1)),
                    new KeyValuePair<string, string>("Loc.TelemetryCount(25)", HistoricalInventoryLocalization.GetTelemetryCountPill(lang, 25, 25)),
                    new KeyValuePair<string, string>("Loc.TelemetryWeight", HistoricalInventoryLocalization.GetTelemetryWeightPill(lang)),
                    new KeyValuePair<string, string>("Loc.TelemetrySpace", HistoricalInventoryLocalization.GetTelemetrySpacePill(lang)),
                    new KeyValuePair<string, string>("Loc.TelemetryProtection", HistoricalInventoryLocalization.GetTelemetryProtectionPill(lang)),
                    new KeyValuePair<string, string>("Loc.InspWeightTitle", HistoricalInventoryLocalization.GetInspectorSectionWeightSpaceTitle(lang)),
                    new KeyValuePair<string, string>("Loc.InspWeightLine", HistoricalInventoryLocalization.GetInspectorWeightSpaceLine(lang)),
                    new KeyValuePair<string, string>("Loc.InspEffectsTitle", HistoricalInventoryLocalization.GetInspectorEffectsTitle(lang)),
                    new KeyValuePair<string, string>("Loc.InspProtTitle", HistoricalInventoryLocalization.GetInspectorProtectionTitle(lang)),
                    new KeyValuePair<string, string>("Loc.InspStoryOrigin", HistoricalInventoryLocalization.GetInspectorStoryOriginLabel(lang)),
                    new KeyValuePair<string, string>("Loc.Equip(false)", HistoricalInventoryLocalization.GetEquipActionLabel(lang, false)),
                    new KeyValuePair<string, string>("Loc.Equip(true)", HistoricalInventoryLocalization.GetEquipActionLabel(lang, true)),
                    new KeyValuePair<string, string>("Loc.OpenDestiny", HistoricalInventoryLocalization.GetOpenDestinySocketsActionLabel(lang)),
                    new KeyValuePair<string, string>("Loc.EmptyTitle", HistoricalInventoryLocalization.GetEmptyStateTitle(lang)),
                    new KeyValuePair<string, string>("Loc.EmptyBody", HistoricalInventoryLocalization.GetEmptyStateBody(lang)),
                    new KeyValuePair<string, string>("Farm.BagTooltip", FarmInventoryLocalization.GetBagCompartmentTooltip(lang))
                };

                foreach (var cat in histCats)
                {
                    entries.Add(new KeyValuePair<string, string>(
                        $"Loc.Category({cat})",
                        HistoricalInventoryLocalization.GetHistoricalCategoryLabel(lang, cat)));
                }

                // Subtitle numerico separado (nao precisa diferir EN vs BR, mas nao pode conter glifos proibidos)
                string compSub = HistoricalInventoryLocalization.GetHistoricalCompartmentSubtitle(lang, 25);
                AssertNoForbiddenGlyphs(compSub, $"Loc.CompSub/{lang}", checkArabicPresForms: true);
                StringAssert.Contains("25", compSub);

                foreach (var kv in entries)
                {
                    AssertNoForbiddenGlyphs(kv.Value, $"{kv.Key}/{lang}", checkArabicPresForms: true);
                    if (lang == GameLanguage.BR) brTexts[kv.Key] = kv.Value;
                    else if (lang == GameLanguage.EN) enTexts[kv.Key] = kv.Value;
                }
            }

            foreach (var kv in brTexts)
            {
                Assert.IsTrue(enTexts.TryGetValue(kv.Key, out string enVal), kv.Key);
                Assert.AreNotEqual(kv.Value, enVal,
                    $"Chave '{kv.Key}' deve possuir traducao EN distinta de BR (BR='{kv.Value}', EN='{enVal}').");
            }

            // Catalogos shared (EnglishTextCatalog + MultiLanguageTextCatalog nos 7 idiomas)
            string[] catalogKeys =
            {
                "HISTÓRICO / ÚNICO",
                "Não pode ser vendido ou descartado",
                "Itens históricos e Pets não estão à venda.",
                "ITEM HISTÓRICO · 0 KG · 0 ESPAÇOS",
                "Cristal da Gênese Viva"
            };
            foreach (string key in catalogKeys)
            {
                string en = EnglishTextCatalog.Translate(key);
                Assert.AreNotEqual(key, en, $"EnglishTextCatalog deve traduzir '{key}'");
                AssertNoForbiddenGlyphs(en, $"EnglishTextCatalog[{key}]");
                foreach (var lang in AllLanguages)
                {
                    string translated = lang == GameLanguage.BR ? key : MultiLanguageTextCatalog.Translate(key, lang);
                    AssertNoForbiddenGlyphs(translated, $"MultiLanguageTextCatalog[{key}/{lang}]");
                    if (lang == GameLanguage.EN || lang == GameLanguage.FR || lang == GameLanguage.AL || lang == GameLanguage.CH || lang == GameLanguage.AR)
                        Assert.AreNotEqual(key, translated, $"'{key}' nao foi traduzido para {lang}");
                }
            }

            string enSacrifice = EnglishTextCatalog.Translate("Este item histórico/único não pode ser sacrificado.");
            Assert.AreNotEqual("Este item histórico/único não pode ser sacrificado.", enSacrifice);
            AssertNoForbiddenGlyphs(enSacrifice, "EnglishTextCatalog[SacrificeGuard]");
        }

        [Test]
        public void LocalizationAudit_All7Languages_NewHistoricalLocalizationHelpers_CleanAndNonEmpty()
        {
            Assert.AreEqual("HISTORISCH / EINZIGARTIG", HistoricalItemRules.TierLabel(GameLanguage.AL));

            string[] statCodes =
            {
                "ATK", "MAG", "DEF", "MDEF", "CRIT", "SPD", "STR", "INT",
                "DEX", "VIT", "HIT", "HP", "MP", "ASPD", "DEBUFF_RES", "ELEM_RES"
            };

            string[] categorySampleIds =
            {
                "wpn_espada_do_destino",
                "wpn_leg_grao_arquiteto",
                "eq_escudo_do_destino",
                "relic_dimensional_ring",
                "relic_cristal_genese_viva",
                "crystal_01_materia",
                "frag_01_materia",
                "key_anel_dimensional",
                "eq_sword_iron",
                "gem_rubi_t1",
                "pot_heal",
                "ore_iron",
                "pet_pug",
                "seed_turnip"
            };

            var sampleDefs = categorySampleIds.Select(id =>
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item ausente no ItemCatalog: {id}");
                return def;
            }).ToArray();

            var histDefs = All25HistoricalIds.Select(id =>
            {
                var def = ItemCatalog.Get(id);
                Assert.IsNotNull(def, $"Item historico ausente no ItemCatalog: {id}");
                return def;
            }).ToArray();

            foreach (var lang in AllLanguages)
            {
                string lockTag = HistoricalInventoryLocalization.GetHistoricalSealLockTag(lang);
                AssertNoForbiddenGlyphs(lockTag, $"GetHistoricalSealLockTag/{lang}", checkArabicPresForms: true);

                string qtyLabel = HistoricalInventoryLocalization.FormatContextMenuQtyLabel(lang);
                AssertNoForbiddenGlyphs(qtyLabel, $"FormatContextMenuQtyLabel/{lang}", checkArabicPresForms: true);

                string badgeFirst = HistoricalInventoryLocalization.FormatCrystalSocketedBadge(1, DestinyCrystalGems.SocketCount, lang);
                string badgeLast = HistoricalInventoryLocalization.FormatCrystalSocketedBadge(7, DestinyCrystalGems.SocketCount, lang);
                AssertNoForbiddenGlyphs(badgeFirst, $"FormatCrystalSocketedBadge(1)/{lang}", checkArabicPresForms: true);
                AssertNoForbiddenGlyphs(badgeLast, $"FormatCrystalSocketedBadge(7)/{lang}", checkArabicPresForms: true);
                StringAssert.Contains("1/7", badgeFirst);
                StringAssert.Contains("7/7", badgeLast);
                StringAssert.Contains(HistoricalItemRules.TierLabel(lang), badgeFirst);

                foreach (string statCode in statCodes)
                {
                    string pill = HistoricalInventoryLocalization.GetStatPillShortLabel(statCode, lang);
                    AssertNoForbiddenGlyphs(pill, $"GetStatPillShortLabel({statCode})/{lang}", checkArabicPresForms: true);
                }

                foreach (var def in sampleDefs)
                {
                    string catLabel = HistoricalInventoryLocalization.FormatEquipmentCategoryLabel(def, lang);
                    AssertNoForbiddenGlyphs(catLabel, $"FormatEquipmentCategoryLabel({def.Id})/{lang}", checkArabicPresForms: true);
                }

                foreach (var def in histDefs)
                {
                    string origin = HistoricalInventoryLocalization.FormatStoryOriginLabel(def.Id, lang);
                    AssertNoForbiddenGlyphs(origin, $"FormatStoryOriginLabel({def.Id})/{lang}", checkArabicPresForms: true);

                    string name = HistoricalInventoryLocalization.GetItemName(def, lang);
                    AssertNoForbiddenGlyphs(name, $"GetItemName({def.Id})/{lang}", checkArabicPresForms: true);

                    string desc = HistoricalInventoryLocalization.GetItemDescription(def, lang);
                    AssertNoForbiddenGlyphs(desc, $"GetItemDescription({def.Id})/{lang}", checkArabicPresForms: true);

                    string special = HistoricalInventoryLocalization.GetItemSpecialEffect(def, lang);
                    if (!string.IsNullOrWhiteSpace(special))
                        AssertNoForbiddenGlyphs(special, $"GetItemSpecialEffect({def.Id})/{lang}", checkArabicPresForms: true);
                }

                foreach (var cd in DestinyCrystalCatalog.All)
                {
                    string[] effs = HistoricalInventoryLocalization.GetCrystalEffectLines(cd.CrystalId, lang);
                    Assert.IsNotEmpty(effs, $"GetCrystalEffectLines({cd.CrystalId})/{lang}");
                    for (int i = 0; i < effs.Length; i++)
                        AssertNoForbiddenGlyphs(effs[i], $"GetCrystalEffectLines({cd.CrystalId})[{i}]/{lang}", checkArabicPresForms: true);

                    string lore = HistoricalInventoryLocalization.GetCrystalLoreSummary(cd.CrystalId, lang);
                    AssertNoForbiddenGlyphs(lore, $"GetCrystalLoreSummary({cd.CrystalId})/{lang}", checkArabicPresForms: true);
                }
            }

            Assert.AreEqual("[BLOQ]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.BR));
            Assert.AreEqual("[BLOQ]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.PT));
            Assert.AreEqual("[LOCKED]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.EN));
            Assert.AreEqual("[VERR.]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.FR));
            Assert.AreEqual("[GESP.]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.AL));
            Assert.AreEqual("[锁定]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.CH));
            Assert.AreEqual("[مقفل]", HistoricalInventoryLocalization.GetHistoricalSealLockTag(GameLanguage.AR));
        }

        // =====================================================================
        // 9. Source-Contract Checks (Presentation, Backend, USS, PNG, .meta GUIDs)
        // =====================================================================

        [Test]
        public void PresentationAndBackend_SourceContract_WiresHistoricalCompartmentAndColors()
        {
            string mainSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.cs");
            string tabsSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.InventoryTabs.cs");
            string histSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.HistoricalTab.cs");
            string missionsSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.MissionsTab.cs");
            string missionsUss = ReadRelativeAssetFile("Resources", "UI", "MissionsJournalTab.uss");
            string equipSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.Equipment.cs");
            string gemsSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.GemSockets.cs");
            string dwarfSrc = ReadRelativeAssetFile("Scripts", "Presentation", "UI", "DwarfMerchantAndBlacksmithModal.cs");
            string saveSrc = ReadRelativeAssetFile("Scripts", "Backend", "SaveRepository.cs");
            string sessionSrc = ReadRelativeAssetFile("Scripts", "Backend", "GameSession.cs");
            string dashSrc = ReadRelativeAssetFile("Scripts", "Backend", "GameProfileDashboardSync.cs");

            // 1) SplitCharacterModalPanel.cs: invariantes de 10 abas + migracao + fallback de compartimento + cores #FF78C8
            StringAssert.Contains("public const int TotalCharacterModalTabs = 10;", mainSrc);
            StringAssert.Contains("Pets = 9", mainSrc);
            StringAssert.Contains("SkillTree = 3", mainSrc);
            StringAssert.Contains("Attributes = 4", mainSrc);
            StringAssert.Contains("Clan = 2", mainSrc);
            StringAssert.Contains("tab_pets", mainSrc);

            string syncBody = ExtractMethodBody(mainSrc, "private bool SyncInventoryFromSession(");
            StringAssert.Contains("MigrateHistoricalItemsFromBag();", syncBody);
            string openBody = ExtractMethodBody(mainSrc, "public void Open(");
            StringAssert.Contains("MigrateHistoricalItemsFromBag();", openBody);
            string refreshBody = ExtractMethodBody(mainSrc, "private void RefreshActiveTabContent(");
            StringAssert.Contains("MigrateHistoricalItemsFromBag();", refreshBody);
            string closeBody = ExtractMethodBody(mainSrc, "public void Close(");
            StringAssert.Contains("_selectedHistoricalItemId = string.Empty;", closeBody);
            StringAssert.Contains("_activeHistoricalCategoryFilter = HistoricalInventoryCategoryFilter.All;", closeBody);

            string sigBody = ExtractMethodBody(mainSrc, "private static ulong ComputeInventoryGridSignature(");
            StringAssert.Contains("inv.HistoricalStacks", sigBody);

            string buildInvBody = ExtractMethodBody(mainSrc, "private void BuildInventoryView(");
            StringAssert.Contains("MigrateHistoricalItemsFromBag();", buildInvBody);
            StringAssert.Contains("if (_activeInventoryCompartment == InventoryCompartment.Historical)", buildInvBody);
            StringAssert.Contains("_activeInventoryCompartment = InventoryCompartment.Bag;", buildInvBody);
            StringAssert.DoesNotContain("BuildHistoricalInventoryView(root);", buildInvBody);
            StringAssert.Contains("InventorySystem.IsHistoricalItem(", buildInvBody);

            string neonColorBody = ExtractMethodBody(mainSrc, "private static Color GetNeonInventoryBorderColor(");
            StringAssert.Contains("def.IsHistorical", neonColorBody);
            StringAssert.Contains("HistoricalItemRules.ColorR", neonColorBody);

            string sealBody = ExtractMethodBody(mainSrc, "private static VisualElement BuildHistoricalSeal(");
            StringAssert.Contains("HistoricalItemRules.TierLabel(", sealBody);
            StringAssert.Contains("HistoricalItemRules.NoSellNote(", sealBody);
            StringAssert.Contains("new Color(0.03f, 0.03f, 0.03f, 1f)", sealBody);

            string hoverBody = ExtractMethodBody(mainSrc, "private void ShowHoverComparisonTooltipForSlot(");
            StringAssert.Contains("HistoricalItemRules.TierLabel(UiLang)", hoverBody);
            StringAssert.Contains("HistoricalInventoryLocalization.GetTooltipMetaWeightSpaceSuffix(UiLang)", hoverBody);

            // 2) SplitCharacterModalPanel.InventoryTabs.cs (redireciona Historicos para MISSOES e expoe ribbon de filtros)
            StringAssert.Contains("public enum InventoryCompartment", tabsSrc);
            StringAssert.Contains("Bag = 0", tabsSrc);
            StringAssert.Contains("Farm = 1", tabsSrc);
            StringAssert.Contains("Historical = 2", tabsSrc);
            StringAssert.Contains("public void OpenHistoricalInventory()", tabsSrc);
            StringAssert.Contains("SelectHistoricalCategoryFilter(", tabsSrc);
            StringAssert.Contains("CountNonFarmBagPlacements(", tabsSrc);
            StringAssert.Contains("InventorySystem.IsHistoricalItem(p.ItemId)", tabsSrc);
            StringAssert.Contains("BuildHistoricalCategoryFilterRibbon()", tabsSrc);
            StringAssert.Contains("btn_inv_subtab_historical_", tabsSrc);
            StringAssert.Contains("GetFilteredHistoricalStacks(", tabsSrc);
            StringAssert.Contains("\"Textures/UI/Tabs/tab_historical_icon\"", tabsSrc);
            StringAssert.DoesNotContain("btn_inv_compartment_historical", tabsSrc);

            string openHistBody = ExtractMethodBody(tabsSrc, "public void OpenHistoricalInventory(");
            StringAssert.Contains("_missionsSubTabIndex = MissionsHistoricalSubTabIndex;", openHistBody);
            StringAssert.Contains("Open(CharacterModalTab.Missions);", openHistBody);

            string selectCompBody = ExtractMethodBody(tabsSrc, "public void SelectInventoryCompartment(");
            StringAssert.Contains("InventoryCompartment.Historical", selectCompBody);
            StringAssert.Contains("OpenHistoricalInventory();", selectCompBody);

            // 2b) SplitCharacterModalPanel.MissionsTab.cs & MissionsJournalTab.uss (sub-aba 5: HISTORICOS)
            StringAssert.Contains("public const int MissionsHistoricalSubTabIndex = 5;", missionsSrc);
            StringAssert.Contains("MissionsHistoricalTabIconResource = \"Textures/UI/Tabs/tab_historical_icon\"", missionsSrc);
            StringAssert.Contains("missions_historical_host", missionsSrc);
            StringAssert.Contains("BuildHistoricalInventoryView(histHost);", missionsSrc);
            StringAssert.Contains("inv_comp_historical_icon", missionsSrc);
            StringAssert.Contains("inv_comp_historical_badge", missionsSrc);
            StringAssert.Contains("pd-missions-subtab-btn-historical-active", missionsSrc);
            StringAssert.Contains("HistoricalInventoryLocalization.GetHistoricalCompartmentLabel(", missionsSrc);
            StringAssert.Contains("PreLocalizedText.Marker", missionsSrc);

            string buildMissionsBody = ExtractMethodBody(missionsSrc, "private void BuildMissionsView(");
            int histHostIdx = buildMissionsBody.IndexOf("missions_historical_host", StringComparison.Ordinal);
            int histBuildIdx = buildMissionsBody.IndexOf("BuildHistoricalInventoryView(histHost);", StringComparison.Ordinal);
            int scrollIdx = buildMissionsBody.IndexOf("missions_journal_scroll", StringComparison.Ordinal);
            Assert.GreaterOrEqual(histHostIdx, 0, "missions_historical_host ausente em BuildMissionsView");
            Assert.GreaterOrEqual(histBuildIdx, 0, "BuildHistoricalInventoryView(histHost); ausente em BuildMissionsView");
            Assert.Greater(scrollIdx, histHostIdx, "missions_historical_host deve ser montado antes de missions_journal_scroll");
            Assert.Greater(scrollIdx, histBuildIdx, "BuildHistoricalInventoryView(histHost); deve ser montado antes de missions_journal_scroll");

            string missionsUssCode = StripCssComments(missionsUss);
            AssertBalancedBraces(missionsUssCode, "MissionsJournalTab.uss");
            StringAssert.Contains(".pd-missions-subtab-btn-historical-active", missionsUssCode);
            StringAssert.Contains(".pd-missions-hist-badge", missionsUssCode);
            StringAssert.Contains(".pd-missions-historical-host", missionsUssCode);

            // 3) SplitCharacterModalPanel.HistoricalTab.cs
            StringAssert.Contains("BuildHistoricalInventoryView(VisualElement root)", histSrc);
            StringAssert.Contains("EnsureFarmInventoryStylesheet(root);", histSrc);
            StringAssert.Contains("BuildHistoricalCategoryFilterRibbon()", histSrc);
            StringAssert.DoesNotContain("BuildInventoryCompartmentAndFilterRibbon(", histSrc);
            StringAssert.Contains("MigrateHistoricalItemsFromBag();", histSrc);
            StringAssert.Contains("\"historical_inventory_root\"", histSrc);
            StringAssert.Contains("\"historical_header_banner\"", histSrc);
            StringAssert.Contains("\"historical_telemetry_pills\"", histSrc);
            StringAssert.Contains("\"historical_inventory_split\"", histSrc);
            StringAssert.Contains("\"historical_grid_scroll\"", histSrc);
            StringAssert.Contains("\"historical_cards_grid\"", histSrc);
            StringAssert.Contains("\"historical_inspector_panel\"", histSrc);
            StringAssert.Contains("\"historical_inspector_hero_card\"", histSrc);
            StringAssert.Contains("\"historical_inspector_protection_card\"", histSrc);
            StringAssert.Contains("\"historical_inspector_effects_card\"", histSrc);
            StringAssert.Contains("btn_hist_equip_item", histSrc);
            StringAssert.Contains("btn_hist_open_gem_sockets", histSrc);
            StringAssert.Contains("BuildHistoricalSeal(selDef)", histSrc);
            StringAssert.Contains("DestinyCrystalGems.EffectLines(", histSrc);
            StringAssert.DoesNotContain("RemoveHistoricalItem(", histSrc);
            StringAssert.DoesNotContain("btn_hist_discard", histSrc);
            StringAssert.DoesNotContain("btn_hist_sell", histSrc);

            // 4) SplitCharacterModalPanel.Equipment.cs & GemSockets.cs & DwarfMerchantAndBlacksmithModal.cs
            string eqCountBody = ExtractMethodBody(equipSrc, "private int CountEquippableBagMatchesForSlot(");
            StringAssert.Contains("_inventory.HistoricalStacks", eqCountBody);
            string eqCollectBody = ExtractMethodBody(equipSrc, "private List<(string itemId, ItemDefinition def, int qty)> CollectContextualEquippableItems(");
            StringAssert.Contains("_inventory.HistoricalStacks", eqCollectBody);
            StringAssert.Contains("HistoricalItemRules.ColorR", equipSrc);

            string crystalBagBody = ExtractMethodBody(gemsSrc, "private void BuildDestinyCrystalBagSection(");
            StringAssert.DoesNotContain("_inventory?.Stacks == null", crystalBagBody);
            StringAssert.Contains("_inventory.GetCount(cd.CrystalId)", crystalBagBody);
            StringAssert.Contains("HistoricalItemRules.ColorR", crystalBagBody);

            string collectGemsBody = ExtractMethodBody(gemsSrc, "private List<(string itemId, ItemDefinition def, int qty, int tier)> CollectBagGems(");
            StringAssert.Contains("if (_inventory == null) return list;", collectGemsBody);
            StringAssert.Contains("if (_inventory.Stacks == null) return list;", collectGemsBody);

            string collectWpnBody = ExtractMethodBody(dwarfSrc, "private List<string> CollectPlayerWeaponIds(");
            StringAssert.Contains("_session?.Inventory?.HistoricalStacks", collectWpnBody);
            StringAssert.Contains("HistoricalItemRules.ColorR", dwarfSrc);

            // 5) Backend: SaveRepository.cs, GameSession.cs, GameProfileDashboardSync.cs
            string saveSerializeBody = ExtractMethodBody(saveSrc, "public string SerializeToJson(");
            StringAssert.Contains("snap.Inventory.HistoricalStacks ??= new List<ItemStack>();", saveSerializeBody);

            string saveDeserializeBody = ExtractMethodBody(saveSrc, "public void DeserializeFromJson(");
            StringAssert.Contains("snap.Inventory.HistoricalStacks ??= new List<ItemStack>();", saveDeserializeBody);
            int migHistIdx = saveDeserializeBody.IndexOf("snap.Inventory.MigrateHistoricalItemsFromBag();", StringComparison.Ordinal);
            int restoreIdx = saveDeserializeBody.IndexOf("session.RestoreCoreState(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(migHistIdx, 0);
            Assert.Greater(restoreIdx, migHistIdx);

            string sessionRestoreBody = ExtractMethodBody(sessionSrc, "public void RestoreCoreState(");
            StringAssert.Contains("Inventory.HistoricalStacks ??= new List<ItemStack>();", sessionRestoreBody);
            StringAssert.Contains("Inventory.MigrateHistoricalItemsFromBag();", sessionRestoreBody);
            string shieldCheckBody = ExtractMethodBody(sessionSrc, "private bool HasAnyShieldOwnedInSession(");
            StringAssert.Contains("Inventory.HistoricalStacks", shieldCheckBody);

            string dashBuildBody = ExtractMethodBody(dashSrc, "private static VpsGameProfilePayload BuildCore(");
            StringAssert.Contains("inv.HistoricalStacks", dashBuildBody);
            StringAssert.Contains("inv.HistoricalStacks.Count && payload.items.Count < 350", dashBuildBody);
            string dashRarityBody = ExtractMethodBody(dashSrc, "private static string ResolveRarityLabel(");
            StringAssert.Contains("def.IsHistorical", dashRarityBody);
            StringAssert.Contains("\"Histórico\"", dashRarityBody);

            // 6) Zero forbidden glyphs & zero dark blue-cast colors across touched C# files
            var unicodeViolations = new List<string>();
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(mainSrc, "SplitCharacterModalPanel.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(tabsSrc, "SplitCharacterModalPanel.InventoryTabs.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(histSrc, "SplitCharacterModalPanel.HistoricalTab.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(missionsSrc, "SplitCharacterModalPanel.MissionsTab.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(equipSrc, "SplitCharacterModalPanel.Equipment.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(gemsSrc, "SplitCharacterModalPanel.GemSockets.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(dwarfSrc, "DwarfMerchantAndBlacksmithModal.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(saveSrc, "SaveRepository.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(sessionSrc, "GameSession.cs"));
            unicodeViolations.AddRange(FindForbiddenUnicodeIconsInScriptStringLiterals(dashSrc, "GameProfileDashboardSync.cs"));
            Assert.IsEmpty(unicodeViolations,
                "Glifos Unicode proibidos encontrados:\n" + string.Join("\n", unicodeViolations));

            AssertNoDarkBlueCastColorsInCSharp(tabsSrc, "SplitCharacterModalPanel.InventoryTabs.cs");
            AssertNoDarkBlueCastColorsInCSharp(histSrc, "SplitCharacterModalPanel.HistoricalTab.cs");
            AssertNoDarkBlueCastColorsInCSharp(equipSrc, "SplitCharacterModalPanel.Equipment.cs");
        }

        [Test]
        public void FarmInventoryTabUss_HistoricalPng256RgbaTransparent_AndUniqueMetaGuids_AllValid()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            // 1) FarmInventoryTab.uss: seletores obrigatorios, chaves balanceadas, zero props nao suportadas, zero blue-cast
            string ussPath = Path.Combine(assetsRoot, "Resources", "UI", "FarmInventoryTab.uss");
            Assert.IsTrue(File.Exists(ussPath), $"FarmInventoryTab.uss ausente: {ussPath}");
            string ussRaw = File.ReadAllText(ussPath);
            string ussCode = StripCssComments(ussRaw);
            AssertBalancedBraces(ussCode, "FarmInventoryTab.uss");

            string[] requiredHistoricalSelectors =
            {
                ".pd-inv-comp-btn--historical-active",
                "#historical_inventory_root",
                "#historical_header_banner",
                "#historical_telemetry_pills",
                "#historical_inventory_split",
                "#historical_grid_scroll",
                "#historical_cards_grid",
                "#historical_inspector_panel",
                "#historical_inspector_scroll",
                ".pd-hist-struct-pill",
                ".pd-hist-card",
                ".pd-hist-card:hover",
                ".pd-hist-card--selected",
                ".pd-hist-card-icon-wrap",
                ".pd-hist-card-tag",
                ".pd-hist-card-title",
                ".pd-hist-card-footer",
                ".pd-hist-card-qty",
                ".pd-hist-card-weight",
                ".pd-hist-inspector-card",
                ".pd-hist-inspector-card-title",
                ".pd-hist-stat-row",
                ".pd-hist-stat-key",
                ".pd-hist-stat-val",
                ".pd-hist-action-btn",
                ".pd-hist-empty-box"
            };
            foreach (string sel in requiredHistoricalSelectors)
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
                    $"Propriedade USS nao suportada encontrada em FarmInventoryTab.uss: '{m.Value}'");
            }

            AssertNoDarkBlueCastColorsInUss(ussCode, "FarmInventoryTab.uss");
            AssertNoForbiddenGlyphs(ussRaw, "FarmInventoryTab.uss", checkArabicPresForms: true);

            // 2) PNGs referenciados pela aba Histórica existem com .meta
            string[] referencedPngResources =
            {
                "Textures/UI/Tabs/tab_historical_icon",
                "Textures/UI/Items/crystal_01_materia",
                "Textures/UI/Items/relic_cristal_genese_viva",
                "Textures/UI/Items/wpn_espada_do_destino",
                "Textures/UI/Items/frag_01_materia",
                "Textures/UI/Login/icon_login_lock"
            };
            foreach (string resPath in referencedPngResources)
            {
                string pngFile = Path.Combine(assetsRoot, "Resources", resPath + ".png");
                Assert.IsTrue(File.Exists(pngFile), $"PNG ausente: {resPath}.png");
                Assert.IsTrue(File.Exists(pngFile + ".meta"), $"Meta ausente: {resPath}.png.meta");
            }

            // 3) Verificacao real de 256x256 RGBA com transparencia real para Textures/UI/Tabs/tab_historical_icon.png
            string iconPngPath = Path.Combine(assetsRoot, "Resources", "Textures", "UI", "Tabs", "tab_historical_icon.png");
            byte[] png = File.ReadAllBytes(iconPngPath);
            Assert.GreaterOrEqual(png.Length, 33);
            Assert.AreEqual(0x89, png[0]);
            Assert.AreEqual((byte)'P', png[1]);
            Assert.AreEqual((byte)'N', png[2]);
            Assert.AreEqual((byte)'G', png[3]);
            Assert.AreEqual(0x0D, png[4]);
            Assert.AreEqual(0x0A, png[5]);
            Assert.AreEqual(0x1A, png[6]);
            Assert.AreEqual(0x0A, png[7]);

            int width = 0, height = 0;
            byte bitDepth = 0, colorType = 0, interlace = 0;
            var idat = new MemoryStream();
            int pos = 8;
            while (pos + 12 <= png.Length)
            {
                int len = ReadBigEndianInt32(png, pos);
                string ctype = System.Text.Encoding.ASCII.GetString(png, pos + 4, 4);
                int dataOff = pos + 8;
                if (ctype == "IHDR")
                {
                    width = ReadBigEndianInt32(png, dataOff);
                    height = ReadBigEndianInt32(png, dataOff + 4);
                    bitDepth = png[dataOff + 8];
                    colorType = png[dataOff + 9];
                    interlace = png[dataOff + 12];
                }
                else if (ctype == "IDAT")
                {
                    idat.Write(png, dataOff, len);
                }
                else if (ctype == "IEND")
                {
                    break;
                }
                pos = dataOff + len + 4;
            }

            Assert.AreEqual(256, width, "tab_historical_icon.png deve ter largura 256px");
            Assert.AreEqual(256, height, "tab_historical_icon.png deve ter altura 256px");
            Assert.AreEqual(8, bitDepth, "tab_historical_icon.png deve ter bitDepth == 8");
            Assert.AreEqual(6, colorType, "tab_historical_icon.png deve ser RGBA (colorType == 6)");
            Assert.AreEqual(0, interlace);

            byte[] compressed = idat.ToArray();
            Assert.Greater(compressed.Length, 2);
            byte[] raw;
            using (var ms = new MemoryStream(compressed, 2, compressed.Length - 2))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            using (var outMs = new MemoryStream(height * (width * 4 + 1)))
            {
                ds.CopyTo(outMs);
                raw = outMs.ToArray();
            }

            const int bpp = 4;
            int stride = width * bpp;
            Assert.AreEqual(height * (stride + 1), raw.Length);
            byte[] prev = new byte[stride];
            byte[] curr = new byte[stride];
            int transparentPixels = 0;
            int opaquePixels = 0;
            byte[] cornerAlphas = new byte[4];

            for (int y = 0; y < height; y++)
            {
                int rowOff = y * (stride + 1);
                byte filter = raw[rowOff];
                for (int i = 0; i < stride; i++)
                {
                    byte x = raw[rowOff + 1 + i];
                    byte a = i >= bpp ? curr[i - bpp] : (byte)0;
                    byte b = prev[i];
                    byte c = i >= bpp ? prev[i - bpp] : (byte)0;
                    switch (filter)
                    {
                        case 0: curr[i] = x; break;
                        case 1: curr[i] = (byte)(x + a); break;
                        case 2: curr[i] = (byte)(x + b); break;
                        case 3: curr[i] = (byte)(x + ((a + b) >> 1)); break;
                        case 4: curr[i] = (byte)(x + PaethPredictor(a, b, c)); break;
                        default: Assert.Fail($"Filtro PNG desconhecido: {filter}"); break;
                    }
                }
                for (int px = 0; px < width; px++)
                {
                    byte alpha = curr[px * 4 + 3];
                    if (alpha == 0) transparentPixels++;
                    else if (alpha >= 200) opaquePixels++;
                    if (y == 0 && px == 0) cornerAlphas[0] = alpha;
                    else if (y == 0 && px == width - 1) cornerAlphas[1] = alpha;
                    else if (y == height - 1 && px == 0) cornerAlphas[2] = alpha;
                    else if (y == height - 1 && px == width - 1) cornerAlphas[3] = alpha;
                }
                var tmp = prev;
                prev = curr;
                curr = tmp;
            }

            Assert.AreEqual(0, cornerAlphas[0], "Canto superior esquerdo deve ser transparente");
            Assert.AreEqual(0, cornerAlphas[1], "Canto superior direito deve ser transparente");
            Assert.AreEqual(0, cornerAlphas[2], "Canto inferior esquerdo deve ser transparente");
            Assert.AreEqual(0, cornerAlphas[3], "Canto inferior direito deve ser transparente");
            Assert.Greater(transparentPixels, 256 * 256 / 4, "Icone deve possuir fundo realmente transparente");
            Assert.Greater(opaquePixels, 256 * 256 / 10, "Icone deve possuir desenho opaco substancial");

            string iconMeta = File.ReadAllText(iconPngPath + ".meta");
            StringAssert.Contains("TextureImporter:", iconMeta);
            StringAssert.Contains("alphaIsTransparency: 1", iconMeta);
            StringAssert.Contains("nPOTScale: 1", iconMeta);
            StringAssert.Contains("enableMipMap: 0", iconMeta);

            // 4) Unicidade global de GUIDs de todos os novos arquivos em Game/Assets/
            string[] newRelativeAssets =
            {
                Path.Combine("Scripts", "Core", "Localization", "HistoricalInventoryLocalization.cs"),
                Path.Combine("Resources", "Textures", "UI", "Tabs", "tab_historical_icon.png"),
                Path.Combine("Scripts", "Presentation", "UI", "SplitCharacterModalPanel.HistoricalTab.cs"),
                Path.Combine("Tests", "EditMode", "HistoricalInventoryCompartmentTests.cs")
            };

            var newGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var guidLineRx = new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);
            foreach (string rel in newRelativeAssets)
            {
                string assetFull = Path.Combine(assetsRoot, rel);
                string metaFull = assetFull + ".meta";
                Assert.IsTrue(File.Exists(assetFull), $"Novo arquivo ausente: {rel}");
                Assert.IsTrue(File.Exists(metaFull), $"Arquivo .meta ausente: {rel}.meta");

                string metaText = File.ReadAllText(metaFull);
                StringAssert.Contains("fileFormatVersion: 2", metaText, $"{rel}.meta");
                var gm = guidLineRx.Match(metaText);
                Assert.IsTrue(gm.Success, $"GUID invalido em {rel}.meta");
                string guid = gm.Groups[1].Value.ToLowerInvariant();
                Assert.IsFalse(newGuids.ContainsKey(guid), $"GUID duplicado entre novos arquivos: {guid} ({rel})");
                newGuids[guid] = rel;
            }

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
        }
    }
}
