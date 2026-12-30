using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Suite PureCore EditMode para os 3 tipos oficiais de comparacao de equipamento
    /// (Better / Worse / Equal + None), filtros de comparacao na mochila, contagem de tipos,
    /// localizacao completa nos 7 idiomas e integridade real das texturas PNG e arquivos .meta.
    /// </summary>
    [TestFixture]
    public sealed class ItemComparisonThreeTypesTests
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

        private static void AssertCleanLocalizedText(string text, string context, bool allowEmpty = false)
        {
            if (!allowEmpty)
                Assert.IsFalse(string.IsNullOrWhiteSpace(text), $"Texto localizado vazio em {context}");
            if (string.IsNullOrEmpty(text))
                return;

            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo proibido U+{cp:X4} encontrado em {context}: '{text}'");
                Assert.IsFalse(IsArabicPresentationForm(cp),
                    $"Arabic Presentation Form U+{cp:X4} encontrado em {context}: '{text}'");
            }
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

        private static void AssertValidTransparentRgbaPng(string pngPath, string label)
        {
            Assert.IsTrue(File.Exists(pngPath), $"PNG obrigatorio ausente ({label}): {pngPath}");
            var fi = new FileInfo(pngPath);
            Assert.Greater(fi.Length, 100L, $"PNG vazio ou corrompido ({label}): {pngPath}");

            byte[] png = File.ReadAllBytes(pngPath);
            Assert.GreaterOrEqual(png.Length, 33, $"PNG muito pequeno ({label})");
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
                string ctype = Encoding.ASCII.GetString(png, pos + 4, 4);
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

            Assert.Greater(width, 0, $"Largura invalida em {label}");
            Assert.Greater(height, 0, $"Altura invalida em {label}");
            Assert.AreEqual(8, bitDepth, $"BitDepth esperado 8 em {label}");
            Assert.AreEqual(6, colorType, $"ColorType esperado 6 (RGBA) em {label}");
            Assert.AreEqual(0, interlace, $"Interlace esperado 0 em {label}");

            byte[] compressed = idat.ToArray();
            Assert.Greater(compressed.Length, 2, $"Stream IDAT ausente em {label}");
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
            Assert.AreEqual(height * (stride + 1), raw.Length, $"Tamanho descomprimido invalido em {label}");

            byte[] prev = new byte[stride];
            byte[] curr = new byte[stride];
            int transparentPixels = 0;
            int visiblePixels = 0;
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
                        default: Assert.Fail($"Filtro PNG desconhecido {filter} em {label}"); break;
                    }
                }
                for (int px = 0; px < width; px++)
                {
                    byte alpha = curr[px * 4 + 3];
                    if (alpha == 0) transparentPixels++;
                    else if (alpha >= 128) visiblePixels++;
                }
                var tmp = prev;
                prev = curr;
                curr = tmp;
            }

            Assert.Greater(transparentPixels, 0, $"PNG {label} deve possuir fundo transparente");
            Assert.Greater(visiblePixels, 0, $"PNG {label} deve possuir desenho visivel");
        }

        // =====================================================================
        // a) ResolveInventoryComparisonType -> Better / Worse / Equal / None
        // =====================================================================

        [Test]
        public void ResolveInventoryComparisonType_ReturnsAllThreeEquipTypesAndNoneForNonEquip()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 500f };

            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT2 = ItemCatalog.Get("eq_t2_md_vanguarda");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            var bow = ItemCatalog.Get("eq_bow_cosmic");
            var rifle = ItemCatalog.Get("eq_rifle_pulse");
            var shield = ItemCatalog.Get("eq_shield_aegis");
            var necklace = ItemCatalog.Get("eq_necklace_crystal");

            Assert.IsNotNull(armorT1);
            Assert.IsNotNull(armorT2);
            Assert.IsNotNull(armorT4);
            Assert.IsNotNull(bow);
            Assert.IsNotNull(rifle);
            Assert.IsNotNull(shield);
            Assert.IsNotNull(necklace);

            // Nulls, pocoes, comidas, bebidas, minerios, drops, fazenda, mochilas e reliquias -> None
            string[] nonComparableIds =
            {
                "pot_heal",
                "pot_mana",
                "pot_fury_t1",
                "food_reactor_biscuit",
                "food_travel_ration",
                "drink_purified_water",
                "ore_iron",
                "ore_crystal",
                "drop_slime",
                "seed_turnip",
                "crop_turnip",
                "prod_milk",
                "item_fertilizer",
                "eq_backpack_t1",
                "eq_backpack_t2",
                "eq_backpack_t3",
                "frag_01_materia",
                "relic_cristal_genese_viva"
            };

            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(null, unit));
            Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, null));

            foreach (string nonEqId in nonComparableIds)
            {
                var def = ItemCatalog.Get(nonEqId);
                Assert.IsNotNull(def, $"Item ausente no ItemCatalog: {nonEqId}");
                Assert.AreEqual(ItemComparisonType.None, ItemHoverComparisonEngine.ResolveInventoryComparisonType(def, unit),
                    $"Item nao-equipavel ou mochila '{nonEqId}' deve retornar ItemComparisonType.None.");
            }

            // Slot vazio com atributos positivos -> Better
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, unit));
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(bow, unit));
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(shield, unit));
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(necklace, unit));

            // Slot vazio com equipamento sintetico neutro (0 stats) -> Equal
            var zeroStatRing = new ItemDefinition
            {
                Id = "syn_empty_zero_ring",
                Name = "Anel Neutro",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring
            };
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(zeroStatRing, unit));

            // Slot vazio com equipamento sintetico negativo -> Worse
            var negativeStatRing = new ItemDefinition
            {
                Id = "syn_empty_neg_ring",
                Name = "Anel Amaldicoado",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring,
                BonusDef = -5
            };
            Assert.AreEqual(ItemComparisonType.Worse, ItemHoverComparisonEngine.ResolveInventoryComparisonType(negativeStatRing, unit));

            // Equipa Armadura T2: T4 -> Better, T2 -> Equal, T1 -> Worse
            Assert.IsTrue(inv.AddItem(armorT2.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT2.Id, inv, out _));
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT4, unit));
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT2, unit));
            Assert.AreEqual(ItemComparisonType.Worse, ItemHoverComparisonEngine.ResolveInventoryComparisonType(armorT1, unit));

            // Equipa Arma 2M Arco -> Rifle e Better, Arco e Equal; ao equipar Rifle, Arco e Worse
            Assert.IsTrue(inv.AddItem(bow.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, bow.Id, inv, out _));
            Assert.AreEqual(ItemComparisonType.Better, ItemHoverComparisonEngine.ResolveInventoryComparisonType(rifle, unit));
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(bow, unit));

            Assert.IsTrue(inv.AddItem(rifle.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, rifle.Id, inv, out _));
            Assert.AreEqual(ItemComparisonType.Worse, ItemHoverComparisonEngine.ResolveInventoryComparisonType(bow, unit));
        }

        // =====================================================================
        // b) Identical Equipped Item -> Equal + Sidegrade + IsExactStatMatch + Neutral
        // =====================================================================

        [Test]
        public void BuildComparison_IdenticalEquippedItem_ReturnsEqualSidegradeExactStatMatchAndNeutralArrow()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(12);
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 500f };

            var armorT2 = ItemCatalog.Get("eq_t2_md_vanguarda");
            var bootsT2 = ItemCatalog.Get("bot_t2_botas_cineticas");
            var bow = ItemCatalog.Get("eq_bow_cosmic");
            var shield = ItemCatalog.Get("eq_shield_aegis");
            var swordIron = ItemCatalog.Get("eq_sword_iron");
            Assert.IsNotNull(armorT2);
            Assert.IsNotNull(bootsT2);
            Assert.IsNotNull(bow);
            Assert.IsNotNull(shield);
            Assert.IsNotNull(swordIron);

            // Equipa Armadura T2, Botas T2 e Escudo junto da Espada 1M (empunhar Arco 2M desequiparia o Escudo)
            Assert.IsTrue(inv.AddItem(armorT2.Id, 1));
            Assert.IsTrue(inv.AddItem(bootsT2.Id, 1));
            Assert.IsTrue(inv.AddItem(shield.Id, 1));
            Assert.IsTrue(inv.AddItem(swordIron.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT2.Id, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, bootsT2.Id, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, shield.Id, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, swordIron.Id, EquipmentSlot.Weapon, inv, out _));

            var naturalCases = new[]
            {
                (def: armorT2, forced: EquipmentSlot.None),
                (def: bootsT2, forced: EquipmentSlot.None),
                (def: shield,  forced: EquipmentSlot.None),
                (def: swordIron, forced: EquipmentSlot.Weapon)
            };

            foreach (var c in naturalCases)
            {
                var report = ItemHoverComparisonEngine.BuildComparison(c.def, unit, 1, c.forced);
                Assert.IsNotNull(report, c.def.Id);
                Assert.IsTrue(report.IsEquippable, c.def.Id);
                Assert.IsTrue(report.HasEquippedItem, c.def.Id);
                Assert.AreEqual(c.def.Id, report.EquippedItemId);
                Assert.AreEqual(0d, (double)report.NetScoreDelta, 0.001d, c.def.Id);
                Assert.AreEqual(ItemComparisonVerdict.Sidegrade, report.Verdict, c.def.Id);
                Assert.AreEqual(ItemComparisonType.Equal, report.ComparisonType, c.def.Id);
                Assert.IsTrue(report.IsExactStatMatch, $"Item identico '{c.def.Id}' deve ter IsExactStatMatch == true.");
                Assert.AreEqual(ItemComparisonType.Equal,
                    ItemHoverComparisonEngine.ResolveInventoryComparisonType(c.def, unit, c.forced), c.def.Id);
                Assert.AreEqual(ItemStatComparisonDirection.Neutral,
                    ItemHoverComparisonEngine.ResolveInventoryArrowDirection(c.def, unit, c.forced), c.def.Id);

                foreach (var line in report.StatLines)
                {
                    Assert.AreEqual(0d, (double)line.Delta, 0.001d, $"{c.def.Id}/{line.StatLabel}");
                    Assert.AreEqual(ItemStatComparisonDirection.Neutral, line.Direction, $"{c.def.Id}/{line.StatLabel}");
                }
            }

            // Tambem valida arma 2M (Arco) sem forcedCompareSlot
            Assert.IsTrue(inv.AddItem(bow.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, bow.Id, inv, out _));
            var bowReport = ItemHoverComparisonEngine.BuildComparison(bow, unit);
            Assert.IsNotNull(bowReport);
            Assert.IsTrue(bowReport.HasEquippedItem);
            Assert.AreEqual(ItemComparisonType.Equal, bowReport.ComparisonType);
            Assert.AreEqual(ItemComparisonVerdict.Sidegrade, bowReport.Verdict);
            Assert.IsTrue(bowReport.IsExactStatMatch);
            Assert.AreEqual(ItemComparisonType.Equal,
                ItemHoverComparisonEngine.ResolveInventoryComparisonType(bow, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral,
                ItemHoverComparisonEngine.ResolveInventoryArrowDirection(bow, unit));
        }

        // =====================================================================
        // c) Balanced Opposing-Stats Synthetic Item -> Equal & IsExactStatMatch == false
        // =====================================================================

        [Test]
        public void BuildComparison_BalancedOpposingStatsSyntheticItem_ReturnsEqualWithIsExactStatMatchFalse()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 500f };
            var swordIron = ItemCatalog.Get("eq_sword_iron");
            Assert.IsNotNull(swordIron);

            // eq_sword_iron possui BonusAtk == 10 (peso 2.2 => score 22.0)
            Assert.IsTrue(inv.AddItem(swordIron.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, swordIron.Id, EquipmentSlot.Weapon, inv, out _));

            // 1) Troca tatica exata: -10 ATQ (-22.0) e +10 MAG (+22.0) => NetScoreDelta == 0.0f
            var exactZeroTradeoff = new ItemDefinition
            {
                Id = "syn_opposing_exact_zero",
                Name = "Bastao Equilibrado",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                IsTwoHanded = true,
                BonusAtk = 0,
                BonusMag = 10
            };

            var repZero = ItemHoverComparisonEngine.BuildComparison(exactZeroTradeoff, unit, 1, EquipmentSlot.Weapon);
            Assert.IsNotNull(repZero);
            Assert.IsTrue(repZero.HasEquippedItem);
            Assert.AreEqual(0d, (double)repZero.NetScoreDelta, 0.001d);
            Assert.AreEqual(ItemComparisonVerdict.Sidegrade, repZero.Verdict);
            Assert.AreEqual(ItemComparisonType.Equal, repZero.ComparisonType);
            Assert.IsFalse(repZero.IsExactStatMatch, "Troca com deltas opostos nao pode marcar IsExactStatMatch.");
            Assert.IsTrue(repZero.StatLines.Exists(s => s.Direction == ItemStatComparisonDirection.Upgrade));
            Assert.IsTrue(repZero.StatLines.Exists(s => s.Direction == ItemStatComparisonDirection.Downgrade));
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(exactZeroTradeoff, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(exactZeroTradeoff, unit));

            // 2) Troca tatica dentro da tolerancia de Sidegrade (|NetScoreDelta| <= 0.5f): +0.4f via +1 HP
            var nearZeroTradeoff = new ItemDefinition
            {
                Id = "syn_opposing_near_zero",
                Name = "Lamina Tatica Sutil",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                IsTwoHanded = true,
                BonusAtk = 0,
                BonusMag = 10,
                BonusMaxHp = 1
            };

            var repNear = ItemHoverComparisonEngine.BuildComparison(nearZeroTradeoff, unit, 1, EquipmentSlot.Weapon);
            Assert.IsNotNull(repNear);
            Assert.AreEqual(0.4d, (double)repNear.NetScoreDelta, 0.01d);
            Assert.AreEqual(ItemComparisonVerdict.Sidegrade, repNear.Verdict);
            Assert.AreEqual(ItemComparisonType.Equal, repNear.ComparisonType);
            Assert.IsFalse(repNear.IsExactStatMatch);
            Assert.AreEqual(ItemComparisonType.Equal, ItemHoverComparisonEngine.ResolveInventoryComparisonType(nearZeroTradeoff, unit));
            Assert.AreEqual(ItemStatComparisonDirection.Neutral, ItemHoverComparisonEngine.ResolveInventoryArrowDirection(nearZeroTradeoff, unit));
        }

        // =====================================================================
        // d) CountBagComparisonTypes & MatchesComparisonFilter on Mixed Bags
        // =====================================================================

        [Test]
        public void CountBagComparisonTypes_And_MatchesComparisonFilter_WorkOnMixedBagAndIgnoreFarmAndHistorical()
        {
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 500f };

            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT2 = ItemCatalog.Get("eq_t2_md_vanguarda");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            var bootsT1 = ItemCatalog.Get("bot_t1_grevas_campo");
            var bootsT2 = ItemCatalog.Get("bot_t2_botas_cineticas");
            var bootsT4 = ItemCatalog.Get("bot_t4_passos_estrela");
            var bow = ItemCatalog.Get("eq_bow_cosmic");
            var rifle = ItemCatalog.Get("eq_rifle_pulse");
            var pot = ItemCatalog.Get("pot_heal");
            var ore = ItemCatalog.Get("ore_iron");
            var food = ItemCatalog.Get("food_reactor_biscuit");
            var backpack = ItemCatalog.Get("eq_backpack_t1");
            var seed = ItemCatalog.Get("seed_turnip");
            var histSword = ItemCatalog.Get("wpn_espada_do_destino");
            var histRelic = ItemCatalog.Get("relic_cristal_genese_viva");

            Assert.IsNotNull(armorT1);
            Assert.IsNotNull(armorT2);
            Assert.IsNotNull(armorT4);
            Assert.IsNotNull(bootsT1);
            Assert.IsNotNull(bootsT2);
            Assert.IsNotNull(bootsT4);
            Assert.IsNotNull(bow);
            Assert.IsNotNull(rifle);
            Assert.IsNotNull(pot);
            Assert.IsNotNull(ore);
            Assert.IsNotNull(food);
            Assert.IsNotNull(backpack);
            Assert.IsNotNull(seed);
            Assert.IsNotNull(histSword);
            Assert.IsNotNull(histRelic);

            // Equipa conjunto base no heroi: Armor T2, Boots T2, Bow 2M
            Assert.IsTrue(inv.AddItem(armorT2.Id, 1));
            Assert.IsTrue(inv.AddItem(bootsT2.Id, 1));
            Assert.IsTrue(inv.AddItem(bow.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT2.Id, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, bootsT2.Id, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, bow.Id, inv, out _));

            // 3 Better
            Assert.IsTrue(inv.AddItem(armorT4.Id, 1));
            Assert.IsTrue(inv.AddItem(bootsT4.Id, 1));
            Assert.IsTrue(inv.AddItem(rifle.Id, 1));
            // 2 Equal
            Assert.IsTrue(inv.AddItem(armorT2.Id, 1));
            Assert.IsTrue(inv.AddItem(bootsT2.Id, 1));
            // 2 Worse
            Assert.IsTrue(inv.AddItem(armorT1.Id, 1));
            Assert.IsTrue(inv.AddItem(bootsT1.Id, 1));
            // Nao-equipaveis + Mochila
            Assert.IsTrue(inv.AddItem(pot.Id, 3));
            Assert.IsTrue(inv.AddItem(ore.Id, 4));
            Assert.IsTrue(inv.AddItem(food.Id, 2));
            Assert.IsTrue(inv.AddItem(backpack.Id, 1));
            // Fazenda + Historicos (incl. espada historica equipavel)
            Assert.IsTrue(inv.AddItem(seed.Id, 4));
            Assert.IsTrue(inv.AddItem(histSword.Id, 1));
            Assert.IsTrue(inv.AddItem(histRelic.Id, 1));

            var counts = ItemHoverComparisonEngine.CountBagComparisonTypes(inv, unit);
            Assert.AreEqual(7, counts.EquipTotal);
            Assert.AreEqual(3, counts.Better);
            Assert.AreEqual(2, counts.Equal);
            Assert.AreEqual(2, counts.Worse);
            Assert.AreEqual(counts.EquipTotal, counts.Better + counts.Equal + counts.Worse);

            // MatchesComparisonFilter para Better / Equal / Worse / All
            Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT4, unit, InventoryComparisonFilter.All));
            Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT4, unit, InventoryComparisonFilter.Better));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT4, unit, InventoryComparisonFilter.Equal));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT4, unit, InventoryComparisonFilter.Worse));

            Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT2, unit, InventoryComparisonFilter.All));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT2, unit, InventoryComparisonFilter.Better));
            Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT2, unit, InventoryComparisonFilter.Equal));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT2, unit, InventoryComparisonFilter.Worse));

            Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT1, unit, InventoryComparisonFilter.All));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT1, unit, InventoryComparisonFilter.Better));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT1, unit, InventoryComparisonFilter.Equal));
            Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT1, unit, InventoryComparisonFilter.Worse));

            // Nao-equipaveis, Mochila e null nao correspondem a Better/Equal/Worse
            foreach (var nonEq in new[] { pot, ore, food, backpack, seed, histRelic })
            {
                Assert.IsTrue(ItemHoverComparisonEngine.MatchesComparisonFilter(nonEq, unit, InventoryComparisonFilter.All), nonEq.Id);
                Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(nonEq, unit, InventoryComparisonFilter.Better), nonEq.Id);
                Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(nonEq, unit, InventoryComparisonFilter.Equal), nonEq.Id);
                Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(nonEq, unit, InventoryComparisonFilter.Worse), nonEq.Id);
            }
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(null, unit, InventoryComparisonFilter.Better));
            Assert.IsFalse(ItemHoverComparisonEngine.MatchesComparisonFilter(armorT4, null, InventoryComparisonFilter.Better));

            // Mesmo com itens da Fazenda e Historicos (incl. equipaveis) presentes diretamente em GridPlacements,
            // CountBagComparisonTypes deve ignora-los!
            var legacyInv = new InventorySystem { MaxSlots = 48, MaxWeight = 500f };
            void InjectRawPlacement(string pid, ItemDefinition def, int gx, int gy)
            {
                legacyInv.Stacks.Add(new ItemStack { ItemId = def.Id, Quality = ItemQuality.Normal, Quantity = 1 });
                legacyInv.GridPlacements.Add(new InventoryGridPlacement
                {
                    PlacementId = pid,
                    ItemId = def.Id,
                    Quality = ItemQuality.Normal,
                    Quantity = 1,
                    GridX = gx,
                    GridY = gy,
                    Width = Math.Max(1, def.GridWidth),
                    Height = Math.Max(1, def.GridHeight)
                });
            }

            InjectRawPlacement("leg_better", armorT4, 0, 0);
            InjectRawPlacement("leg_equal", armorT2, 2, 0);
            InjectRawPlacement("leg_worse", armorT1, 4, 0);
            InjectRawPlacement("leg_farm", seed, 6, 0);
            InjectRawPlacement("leg_hist_sword", histSword, 7, 0);
            InjectRawPlacement("leg_hist_relic", histRelic, 8, 0);
            InjectRawPlacement("leg_pot", pot, 9, 0);
            legacyInv.GridPlacements.Add(new InventoryGridPlacement { PlacementId = "zero_qty", ItemId = armorT4.Id, Quantity = 0, GridX = 0, GridY = 5 });
            legacyInv.GridPlacements.Add(null);

            var legacyCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(legacyInv, unit);
            Assert.AreEqual(3, legacyCounts.EquipTotal, "Historicos e Fazenda em GridPlacements devem ser ignorados na contagem.");
            Assert.AreEqual(1, legacyCounts.Better);
            Assert.AreEqual(1, legacyCounts.Equal);
            Assert.AreEqual(1, legacyCounts.Worse);

            // Seguranca com parametros null
            var nullInvCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(null, unit);
            Assert.AreEqual(0, nullInvCounts.EquipTotal);
            Assert.AreEqual(0, nullInvCounts.Better);
            Assert.AreEqual(0, nullInvCounts.Equal);
            Assert.AreEqual(0, nullInvCounts.Worse);

            var nullUnitCounts = ItemHoverComparisonEngine.CountBagComparisonTypes(inv, null);
            Assert.AreEqual(0, nullUnitCounts.EquipTotal);
            Assert.AreEqual(0, nullUnitCounts.Better);
            Assert.AreEqual(0, nullUnitCounts.Equal);
            Assert.AreEqual(0, nullUnitCounts.Worse);
        }

        // =====================================================================
        // e) All 7 Languages in ItemComparisonLocalization
        // =====================================================================

        [Test]
        public void ItemComparisonLocalization_All7Languages_NonEmptyUniqueLabelsCleanAndValid()
        {
            Assert.AreEqual("Textures/UI/Items/icon_equip_compare_up", ItemComparisonLocalization.IconBetterPath);
            Assert.AreEqual("Textures/UI/Items/icon_equip_compare_equal", ItemComparisonLocalization.IconEqualPath);
            Assert.AreEqual("Textures/UI/Items/icon_equip_compare_down", ItemComparisonLocalization.IconWorsePath);

            Assert.AreEqual(ItemComparisonLocalization.IconBetterPath,
                ItemComparisonLocalization.ResolveComparisonIconResourcePath(ItemComparisonType.Better));
            Assert.AreEqual(ItemComparisonLocalization.IconEqualPath,
                ItemComparisonLocalization.ResolveComparisonIconResourcePath(ItemComparisonType.Equal));
            Assert.AreEqual(ItemComparisonLocalization.IconWorsePath,
                ItemComparisonLocalization.ResolveComparisonIconResourcePath(ItemComparisonType.Worse));
            Assert.IsNull(ItemComparisonLocalization.ResolveComparisonIconResourcePath(ItemComparisonType.None));

            Assert.AreEqual("Textures/UI/Tutorial/icon_tut_manual_grid",
                ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(InventoryComparisonFilter.All));
            Assert.AreEqual(ItemComparisonLocalization.IconBetterPath,
                ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(InventoryComparisonFilter.Better));
            Assert.AreEqual(ItemComparisonLocalization.IconEqualPath,
                ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(InventoryComparisonFilter.Equal));
            Assert.AreEqual(ItemComparisonLocalization.IconWorsePath,
                ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(InventoryComparisonFilter.Worse));

            // Monta relatorios reais cobrindo todos os vereditos
            var unit = CombatEarlyGameBalanceSystem.CreateBalancedHeroForLevel(10);
            var inv = new InventorySystem { MaxSlots = 48, MaxWeight = 500f };
            var armorT1 = ItemCatalog.Get("eq_t1_md_explorador");
            var armorT2 = ItemCatalog.Get("eq_t2_md_vanguarda");
            var armorT4 = ItemCatalog.Get("eq_t4_hv_tita_solar");
            var swordIron = ItemCatalog.Get("eq_sword_iron");
            var pot = ItemCatalog.Get("pot_heal");

            var repEmpty = ItemHoverComparisonEngine.BuildComparison(armorT2, unit);
            var repNotEq = ItemHoverComparisonEngine.BuildComparison(pot, unit);

            Assert.IsTrue(inv.AddItem(armorT2.Id, 1));
            Assert.IsTrue(inv.AddItem(swordIron.Id, 1));
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armorT2.Id, inv, out _));
            Assert.IsTrue(EquipmentManager.EquipItemInSlot(unit, swordIron.Id, EquipmentSlot.Weapon, inv, out _));

            var repBetter = ItemHoverComparisonEngine.BuildComparison(armorT4, unit);
            var repWorse = ItemHoverComparisonEngine.BuildComparison(armorT1, unit);
            var repEqualExact = ItemHoverComparisonEngine.BuildComparison(armorT2, unit);
            var repEqualTactical = ItemHoverComparisonEngine.BuildComparison(new ItemDefinition
            {
                Id = "syn_loc_sidegrade",
                Name = "Bastao Tatico",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                IsTwoHanded = true,
                BonusAtk = 0,
                BonusMag = swordIron.BonusAtk
            }, unit, 1, EquipmentSlot.Weapon);

            Assert.AreEqual(ItemComparisonVerdict.EmptySlotEquip, repEmpty.Verdict);
            Assert.AreEqual(ItemComparisonVerdict.Upgrade, repBetter.Verdict);
            Assert.AreEqual(ItemComparisonVerdict.Downgrade, repWorse.Verdict);
            Assert.AreEqual(ItemComparisonVerdict.Sidegrade, repEqualExact.Verdict);
            Assert.IsTrue(repEqualExact.IsExactStatMatch);
            Assert.AreEqual(ItemComparisonVerdict.Sidegrade, repEqualTactical.Verdict);
            Assert.IsFalse(repEqualTactical.IsExactStatMatch);
            Assert.AreEqual(ItemComparisonVerdict.NotEquippable, repNotEq.Verdict);

            var brSnapshot = new Dictionary<string, string>(StringComparer.Ordinal);
            var enSnapshot = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (GameLanguage lang in AllLanguages)
            {
                string barTitle = ItemComparisonLocalization.GetComparisonBarTitle(lang);
                AssertCleanLocalizedText(barTitle, $"GetComparisonBarTitle/{lang}");

                string lblBetter = ItemComparisonLocalization.GetComparisonTypeShortLabel(ItemComparisonType.Better, lang);
                string lblEqual = ItemComparisonLocalization.GetComparisonTypeShortLabel(ItemComparisonType.Equal, lang);
                string lblWorse = ItemComparisonLocalization.GetComparisonTypeShortLabel(ItemComparisonType.Worse, lang);
                string lblNone = ItemComparisonLocalization.GetComparisonTypeShortLabel(ItemComparisonType.None, lang);
                AssertCleanLocalizedText(lblBetter, $"ShortLabel(Better)/{lang}");
                AssertCleanLocalizedText(lblEqual, $"ShortLabel(Equal)/{lang}");
                AssertCleanLocalizedText(lblWorse, $"ShortLabel(Worse)/{lang}");
                Assert.IsEmpty(lblNone, $"ShortLabel(None)/{lang} deve ser vazio");
                CollectionAssert.AllItemsAreUnique(new[] { lblBetter, lblEqual, lblWorse },
                    $"ShortLabels de Better/Equal/Worse devem ser unicos em {lang}");

                string fltAll = ItemComparisonLocalization.GetComparisonFilterLabel(InventoryComparisonFilter.All, lang);
                string fltBetter = ItemComparisonLocalization.GetComparisonFilterLabel(InventoryComparisonFilter.Better, lang);
                string fltEqual = ItemComparisonLocalization.GetComparisonFilterLabel(InventoryComparisonFilter.Equal, lang);
                string fltWorse = ItemComparisonLocalization.GetComparisonFilterLabel(InventoryComparisonFilter.Worse, lang);
                AssertCleanLocalizedText(fltAll, $"FilterLabel(All)/{lang}");
                AssertCleanLocalizedText(fltBetter, $"FilterLabel(Better)/{lang}");
                AssertCleanLocalizedText(fltEqual, $"FilterLabel(Equal)/{lang}");
                AssertCleanLocalizedText(fltWorse, $"FilterLabel(Worse)/{lang}");
                CollectionAssert.AllItemsAreUnique(new[] { fltAll, fltBetter, fltEqual, fltWorse },
                    $"FilterLabels de All/Better/Equal/Worse devem ser unicos em {lang}");

                foreach (InventoryComparisonFilter f in new[]
                {
                    InventoryComparisonFilter.All,
                    InventoryComparisonFilter.Better,
                    InventoryComparisonFilter.Equal,
                    InventoryComparisonFilter.Worse
                })
                {
                    string fTip = ItemComparisonLocalization.GetComparisonFilterTooltip(f, 5, lang);
                    AssertCleanLocalizedText(fTip, $"FilterTooltip({f})/{lang}");
                    StringAssert.Contains("5", fTip, $"FilterTooltip({f})/{lang}");
                }

                string badgeBetter = ItemComparisonLocalization.GetBadgeTooltip(ItemComparisonType.Better, lang);
                string badgeEqual = ItemComparisonLocalization.GetBadgeTooltip(ItemComparisonType.Equal, lang);
                string badgeWorse = ItemComparisonLocalization.GetBadgeTooltip(ItemComparisonType.Worse, lang);
                string badgeNone = ItemComparisonLocalization.GetBadgeTooltip(ItemComparisonType.None, lang);
                AssertCleanLocalizedText(badgeBetter, $"BadgeTooltip(Better)/{lang}");
                AssertCleanLocalizedText(badgeEqual, $"BadgeTooltip(Equal)/{lang}");
                AssertCleanLocalizedText(badgeWorse, $"BadgeTooltip(Worse)/{lang}");
                AssertCleanLocalizedText(badgeNone, $"BadgeTooltip(None)/{lang}", allowEmpty: true);
                CollectionAssert.AllItemsAreUnique(new[] { badgeBetter, badgeEqual, badgeWorse },
                    $"BadgeTooltips de Better/Equal/Worse devem ser unicos em {lang}");

                string vEmpty = ItemComparisonLocalization.GetVerdictBannerLabel(repEmpty, lang);
                string vBetter = ItemComparisonLocalization.GetVerdictBannerLabel(repBetter, lang);
                string vWorse = ItemComparisonLocalization.GetVerdictBannerLabel(repWorse, lang);
                string vEqExact = ItemComparisonLocalization.GetVerdictBannerLabel(repEqualExact, lang);
                string vEqTact = ItemComparisonLocalization.GetVerdictBannerLabel(repEqualTactical, lang);
                string vNotEq = ItemComparisonLocalization.GetVerdictBannerLabel(repNotEq, lang);
                AssertCleanLocalizedText(vEmpty, $"Verdict(Empty)/{lang}");
                AssertCleanLocalizedText(vBetter, $"Verdict(Better)/{lang}");
                AssertCleanLocalizedText(vWorse, $"Verdict(Worse)/{lang}");
                AssertCleanLocalizedText(vEqExact, $"Verdict(EqualExact)/{lang}");
                AssertCleanLocalizedText(vEqTact, $"Verdict(EqualTactical)/{lang}");
                AssertCleanLocalizedText(vNotEq, $"Verdict(NotEq)/{lang}", allowEmpty: true);
                CollectionAssert.AllItemsAreUnique(new[] { vEmpty, vBetter, vWorse, vEqExact, vEqTact },
                    $"VerdictBannerLabels de todos os estados equipaveis devem ser unicos em {lang}");

                string eqLineFull = ItemComparisonLocalization.GetCurrentlyEquippedLine(repBetter, "Couraca Solar", lang);
                string eqLineEmpty = ItemComparisonLocalization.GetCurrentlyEquippedLine(repEmpty, "", lang);
                AssertCleanLocalizedText(eqLineFull, $"CurrentlyEquipped(Full)/{lang}");
                AssertCleanLocalizedText(eqLineEmpty, $"CurrentlyEquipped(Empty)/{lang}");
                StringAssert.Contains("Couraca Solar", eqLineFull, $"CurrentlyEquipped(Full)/{lang}");
                Assert.AreNotEqual(eqLineFull, eqLineEmpty, $"CurrentlyEquipped full vs empty em {lang}");

                string bannerBetter = ItemComparisonLocalization.GetActiveComparisonFilterBannerText(InventoryComparisonFilter.Better, 2, 7, lang);
                string bannerEqual = ItemComparisonLocalization.GetActiveComparisonFilterBannerText(InventoryComparisonFilter.Equal, 2, 7, lang);
                string bannerWorse = ItemComparisonLocalization.GetActiveComparisonFilterBannerText(InventoryComparisonFilter.Worse, 2, 7, lang);
                string bannerZeroMany = ItemComparisonLocalization.GetActiveComparisonFilterBannerText(InventoryComparisonFilter.Better, 0, 7, lang);
                string bannerZeroOne = ItemComparisonLocalization.GetActiveComparisonFilterBannerText(InventoryComparisonFilter.Worse, 0, 1, lang);
                AssertCleanLocalizedText(bannerBetter, $"FilterBanner(Better)/{lang}");
                AssertCleanLocalizedText(bannerEqual, $"FilterBanner(Equal)/{lang}");
                AssertCleanLocalizedText(bannerWorse, $"FilterBanner(Worse)/{lang}");
                AssertCleanLocalizedText(bannerZeroMany, $"FilterBannerZeroMany/{lang}");
                AssertCleanLocalizedText(bannerZeroOne, $"FilterBannerZeroOne/{lang}");
                StringAssert.Contains("2", bannerBetter);
                StringAssert.Contains("0", bannerZeroMany);
                StringAssert.Contains("7", bannerZeroMany);
                StringAssert.Contains("0", bannerZeroOne);
                StringAssert.Contains("1", bannerZeroOne);
                CollectionAssert.AllItemsAreUnique(new[] { bannerBetter, bannerEqual, bannerWorse },
                    $"FilterBanner texts de Better/Equal/Worse devem ser unicos em {lang}");

                if (lang == GameLanguage.BR || lang == GameLanguage.EN)
                {
                    var target = lang == GameLanguage.BR ? brSnapshot : enSnapshot;
                    target["BarTitle"] = barTitle;
                    target["ShortBetter"] = lblBetter;
                    target["ShortEqual"] = lblEqual;
                    target["ShortWorse"] = lblWorse;
                    target["FilterAll"] = fltAll;
                    target["BadgeBetter"] = badgeBetter;
                    target["BadgeEqual"] = badgeEqual;
                    target["BadgeWorse"] = badgeWorse;
                    target["VerdictBetter"] = vBetter;
                    target["VerdictEqualExact"] = vEqExact;
                    target["VerdictWorse"] = vWorse;
                    target["EqLineEmpty"] = eqLineEmpty;
                    target["BannerBetter"] = bannerBetter;
                }
            }

            foreach (var kv in brSnapshot)
            {
                Assert.IsTrue(enSnapshot.TryGetValue(kv.Key, out string enVal), kv.Key);
                Assert.AreNotEqual(kv.Value, enVal,
                    $"Chave '{kv.Key}' deve ter traducao EN distinta de BR (BR='{kv.Value}', EN='{enVal}').");
            }
        }

        // =====================================================================
        // f) Real PNG + .meta Files Exist, Non-Zero, 3 Distinct Files & Unique GUIDs
        // =====================================================================

        [Test]
        public void CompareIcons_RealPngAndMetaFiles_ExistNonZeroDistinctAndUniqueGuids()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string upPath = Path.Combine(assetsRoot, "Resources", ItemComparisonLocalization.IconBetterPath + ".png");
            string equalPath = Path.Combine(assetsRoot, "Resources", ItemComparisonLocalization.IconEqualPath + ".png");
            string downPath = Path.Combine(assetsRoot, "Resources", ItemComparisonLocalization.IconWorsePath + ".png");
            string allFilterPath = Path.Combine(assetsRoot, "Resources",
                ItemComparisonLocalization.ResolveComparisonFilterIconResourcePath(InventoryComparisonFilter.All) + ".png");

            AssertValidTransparentRgbaPng(upPath, "icon_equip_compare_up");
            AssertValidTransparentRgbaPng(equalPath, "icon_equip_compare_equal");
            AssertValidTransparentRgbaPng(downPath, "icon_equip_compare_down");
            Assert.IsTrue(File.Exists(allFilterPath), $"Icone do filtro All ausente: {allFilterPath}");
            Assert.Greater(new FileInfo(allFilterPath).Length, 0L);

            byte[] bytesUp = File.ReadAllBytes(upPath);
            byte[] bytesEqual = File.ReadAllBytes(equalPath);
            byte[] bytesDown = File.ReadAllBytes(downPath);
            Assert.IsFalse(bytesUp.SequenceEqual(bytesEqual), "icon_equip_compare_up.png e icon_equip_compare_equal.png devem ser arquivos distintos.");
            Assert.IsFalse(bytesUp.SequenceEqual(bytesDown), "icon_equip_compare_up.png e icon_equip_compare_down.png devem ser arquivos distintos.");
            Assert.IsFalse(bytesEqual.SequenceEqual(bytesDown), "icon_equip_compare_equal.png e icon_equip_compare_down.png devem ser arquivos distintos.");

            string[] requiredAssetsWithMeta =
            {
                upPath,
                equalPath,
                downPath,
                allFilterPath,
                Path.Combine(assetsRoot, "Scripts", "Core", "Localization", "ItemComparisonLocalization.cs"),
                Path.Combine(assetsRoot, "Tests", "EditMode", "ItemComparisonThreeTypesTests.cs")
            };

            var trackedGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var guidRx = new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline);
            foreach (string assetPath in requiredAssetsWithMeta)
            {
                Assert.IsTrue(File.Exists(assetPath), $"Asset obrigatorio ausente: {assetPath}");
                string metaPath = assetPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Meta obrigatorio ausente: {metaPath}");

                string meta = File.ReadAllText(metaPath);
                StringAssert.Contains("fileFormatVersion: 2", meta, metaPath);
                var m = guidRx.Match(meta);
                Assert.IsTrue(m.Success, $"GUID invalido em {metaPath}");
                string guid = m.Groups[1].Value.ToLowerInvariant();
                Assert.IsFalse(trackedGuids.ContainsKey(guid), $"GUID duplicado entre assets rastreados: {guid} ({metaPath})");
                trackedGuids[guid] = metaPath;
            }

            // Verifica unicidade global contra TODOS os .meta em Game/Assets
            var globalMatches = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string metaFile in Directory.GetFiles(assetsRoot, "*.meta", SearchOption.AllDirectories))
            {
                var m = guidRx.Match(File.ReadAllText(metaFile));
                if (!m.Success) continue;
                string g = m.Groups[1].Value.ToLowerInvariant();
                if (trackedGuids.ContainsKey(g))
                {
                    if (globalMatches.TryGetValue(g, out string existingPath))
                        Assert.Fail($"GUID {g} duplicado entre '{existingPath}' e '{metaFile}'");
                    globalMatches[g] = metaFile;
                }
            }
            Assert.AreEqual(trackedGuids.Count, globalMatches.Count);
        }
    }
}
