using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Tooltip de item com arte grande lateral, ícones sem distorção, arte dos cristais/armas, equipamento sem pilha e rótulos PT/EN.</summary>
    public class ItemTooltipArtAndIconTests
    {
        private static string ItemsDir => Path.Combine(Application.dataPath, "Resources", "Textures", "UI", "Items");

        // ───────────── layout do tooltip ─────────────

        [TestCase(true, 1920f)] [TestCase(true, 1440f)] [TestCase(true, 1100f)]
        [TestCase(false, 1920f)] [TestCase(false, 1440f)] [TestCase(false, 1100f)]
        public void TooltipMetrics_ArtColumnIsAtLeast35PercentAndTooltipFitsScreen(bool isEquip, float overlayW)
        {
            SplitCharacterModalPanel.ComputeItemTooltipMetrics(isEquip, overlayW, out float total, out float content, out float art);
            Assert.GreaterOrEqual(art / total, SplitCharacterModalPanel.ItemTooltipArtMinShare - 0.005f, "Arte deve ocupar ≥ ~35% da largura do tooltip.");
            Assert.LessOrEqual(total, overlayW - 24f + 0.01f, "Tooltip nunca pode passar da largura da tela.");
            Assert.GreaterOrEqual(content, 180f, "Coluna de texto precisa de largura mínima legível.");
        }

        [Test]
        public void ItemTooltip_HasLargeSideArt_ScaleToFit_NoSmallTopIcon_AndNoDecorativeCircle()
        {
            var holder = new GameObject("ItemTooltipArtTestHost");
            try
            {
                var session = new GameSession(9301);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.Open(CharacterModalTab.Inventory);

                foreach (string id in new[] { "eq_exoarmor", "eq_sword_iron", "pot_heal_high", "relic_cristal_genese_viva", "frag_06_espaco" })
                {
                    var def = ItemCatalog.Get(id);
                    Assert.IsNotNull(def, id);
                    modal.ShowHoverComparisonForItem(def, 1, new Vector2(600f, 400f));
                    var tip = modal.HoverCompareTooltipElement;
                    Assert.IsNotNull(tip, id);
                    Assert.IsNull(tip.Q("hover_tooltip_icon_box"), "O ícone pequeno do topo foi substituído pelo painel lateral grande.");
                    var artCol = tip.Q("hover_tooltip_art_col");
                    var body = tip.Q("hover_tooltip_body");
                    Assert.IsNotNull(artCol, id + ": coluna de arte");
                    Assert.IsNotNull(body, id + ": coluna de texto");
                    Assert.Less(tip.IndexOf(body), tip.IndexOf(artCol), "Texto à esquerda, arte à direita (igual ao tooltip de habilidade).");
                    Assert.AreEqual(FlexDirection.Row, tip.style.flexDirection.value);

                    var img = tip.Q<Image>("hover_tooltip_art");
                    Assert.IsNotNull(img, id + ": arte sem textura");
                    Assert.AreEqual(ScaleMode.ScaleToFit, img.scaleMode, "Arte deve preservar a proporção real (nunca esticar).");
                    Assert.IsFalse(img.style.width.value.value > 0f && img.style.height.value.value > 0f && img.style.width.value.value == img.style.height.value.value,
                        "Arte não pode ter caixa quadrada forçada (causa do 'espremido').");
                    Assert.AreEqual(1f, img.style.flexGrow.value, "Arte preenche a altura do tooltip ao lado do texto.");

                    float w = tip.style.width.value.value, aw = artCol.style.width.value.value;
                    Assert.GreaterOrEqual(aw / w, 0.34f, id + ": arte ≥ ~35% da largura do tooltip.");
                    var frame = tip.Q("hover_tooltip_art_frame");
                    Assert.LessOrEqual(frame.style.paddingLeft.value.value / aw, 0.06f, "folga lateral da arte ≤ 6% (arte usa o espaço todo)");
                    Assert.LessOrEqual(frame.style.paddingTop.value.value / (aw * 1.08f), 0.06f, "folga vertical da arte ≤ 6%");
                    Assert.AreEqual(1f, frame.style.backgroundColor.value.a, 0.001f, "Fundo da arte 100% sólido.");
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        [Test]
        public void ItemContextMenu_HidesUseAndQuickUse_ForNonUsableItems_AndRenumbers()
        {
            var holder = new GameObject("ItemCtxButtonsTestHost");
            try
            {
                var session = new GameSession(9302);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                float weightBeforeRelic = session.Inventory.CurrentWeight;
                Assert.IsTrue(session.Inventory.AddItem("relic_cristal_genese_viva", 1));
                Assert.AreEqual(weightBeforeRelic, session.Inventory.CurrentWeight, 0.0001f,
                    "Item histórico não deve contribuir peso em CurrentWeight.");

                var relicDef = ItemCatalog.Get("relic_cristal_genese_viva");
                Assert.IsNotNull(relicDef);
                Assert.AreEqual(0f, relicDef.Weight, 0.0001f, "Relíquia histórica deve ter Weight == 0f.");
                Assert.IsNull(session.Inventory.GridPlacements.Find(p => p.ItemId == "relic_cristal_genese_viva"),
                    "Item histórico não deve entrar em GridPlacements.");
                Assert.IsNotNull(session.Inventory.HistoricalStacks.Find(s => s.ItemId == "relic_cristal_genese_viva"),
                    "Item histórico deve viver em HistoricalStacks.");

                Assert.IsTrue(session.Inventory.AddItem("ore_iron", 1));
                Assert.IsTrue(session.Inventory.AddItem("pot_fury_t1", 1));
                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.Open(CharacterModalTab.Inventory);

                var ore = session.Inventory.GridPlacements.Find(p => p.ItemId == "ore_iron");
                Assert.IsNotNull(ore);
                modal.OpenItemContextMenuForPlacement(ore, new Vector2(400f, 300f));
                var menu = modal.ItemContextMenuElement;
                Assert.IsNull(menu.Q<Button>("ctx_btn_use"), "Minério não utilizável não mostra 'Utilizar' apagado.");
                Assert.IsNull(menu.Q<Button>("ctx_btn_quick_use"), "Minério não utilizável não mostra 'Uso Rápido' apagado.");
                var discard = menu.Q<Button>("ctx_btn_discard");
                Assert.IsNotNull(discard);
                StringAssert.StartsWith("1.", CosmicUi.ButtonText(discard));

                modal.CloseItemContextMenu();
                var pot = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_fury_t1");
                Assert.IsNotNull(pot);
                modal.OpenItemContextMenuForPlacement(pot, new Vector2(400f, 300f));
                menu = modal.ItemContextMenuElement;
                Assert.IsNotNull(menu.Q<Button>("ctx_btn_use"));
                Assert.IsNotNull(menu.Q<Button>("ctx_btn_quick_use"));
                StringAssert.StartsWith("3.", CosmicUi.ButtonText(menu.Q<Button>("ctx_btn_discard")));
                modal.CloseItemContextMenu();

                modal.ShowHoverComparisonForItem(relicDef, 1, new Vector2(600f, 400f));
                var tip = modal.HoverCompareTooltipElement;
                Assert.IsNotNull(tip);
                var titleLbl = tip.Q<Label>("hover_tooltip_title");
                Assert.IsNotNull(titleLbl);
                Color titleColor = titleLbl.style.color.value;
                Assert.AreEqual(HistoricalItemRules.ColorR, titleColor.r, 0.005f);
                Assert.AreEqual(HistoricalItemRules.ColorG, titleColor.g, 0.005f);
                Assert.AreEqual(HistoricalItemRules.ColorB, titleColor.b, 0.005f);
                Assert.IsNotNull(tip.Q("item_historical_seal"), "Tooltip de item histórico deve exibir item_historical_seal.");
                var metaLbl = tip.Q<Label>("hover_tooltip_meta");
                Assert.IsNotNull(metaLbl);
                StringAssert.DoesNotContain("Venda", metaLbl.text, "Item histórico não exibe preço de venda.");
                StringAssert.DoesNotContain("SOB", metaLbl.text, "Item histórico não exibe preço de venda em SOB.");
                Assert.AreEqual(0, ItemHoverComparisonEngine.BuildComparison(relicDef, session.PlayerSquad[0], 1).SellPriceSovereigns);
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        [Test]
        public void PotionOfOblivion_HasNoQuickUseButton_AndCannotEnterQuickUseSlots()
        {
            var def = ItemCatalog.Get("pot_oblivion");
            Assert.IsNotNull(def);
            Assert.IsFalse(def.CanAssignToQuickUse, "Poção do Esquecimento não deve permitir Uso Rápido.");
            Assert.IsTrue(SplitCharacterModalPanel.IsUsableInventoryItem(def), "Poção do Esquecimento continua utilizável pelo inventário.");
            Assert.IsFalse(SplitCharacterModalPanel.CanAssignToQuickUse(def));
            Assert.IsFalse(HudConsumableQuickBar.IsUsableConsumable("pot_oblivion"));

            var holder = new GameObject("OblivionNoQuickUseHost");
            try
            {
                var session = new GameSession(9303);
                session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
                session.Inventory.AddItem("pot_oblivion", 2);
                CollectionAssert.DoesNotContain(HudConsumableQuickBar.ListUsableConsumables(session), "pot_oblivion");

                var ui = holder.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var modal = holder.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, starterUnit: session.PlayerSquad[0], inventory: session.Inventory, medicalBackpack: session.MedicalBackpack);
                modal.Open(CharacterModalTab.Inventory);

                var placement = session.Inventory.GridPlacements.Find(p => p.ItemId == "pot_oblivion");
                modal.OpenItemContextMenuForPlacement(placement, new Vector2(400f, 300f));
                var menu = modal.ItemContextMenuElement;
                Assert.IsNotNull(menu.Q<Button>("ctx_btn_use"), "Poção do Esquecimento ainda deve ter '1. Utilizar'.");
                Assert.IsNull(menu.Q<Button>("ctx_btn_quick_use"), "Poção do Esquecimento NÃO deve exibir 'Uso Rápido'.");
                var discard = menu.Q<Button>("ctx_btn_discard");
                Assert.IsNotNull(discard);
                StringAssert.StartsWith("2.", CosmicUi.ButtonText(discard), "Sem 'Uso Rápido', Descartar deve ficar numerado como '2.'.");

                Assert.IsFalse(modal.AttachItemToQuickUseMenu("pot_oblivion", out _));
                Assert.IsFalse(modal.AttachItemToQuickUseSlot("pot_oblivion", 0, out _, out _, out _));
                modal.OpenQuickUseSlotPicker("pot_oblivion");
                Assert.IsFalse(modal.IsQuickUseSlotPickerOpen);
            }
            finally { UnityEngine.Object.DestroyImmediate(holder); }
        }

        // ───────────── ícones ─────────────

        private static bool TryReadPngSize(string path, out int w, out int h)
        {
            w = h = 0;
            using (var fs = File.OpenRead(path))
            {
                var b = new byte[24];
                if (fs.Read(b, 0, 24) < 24) return false;
                if (b[1] != (byte)'P' || b[2] != (byte)'N' || b[3] != (byte)'G') return false;
                w = (b[16] << 24) | (b[17] << 16) | (b[18] << 8) | b[19];
                h = (b[20] << 24) | (b[21] << 16) | (b[22] << 8) | b[23];
                return true;
            }
        }

        [Test]
        public void ItemIcons_ImportedTexturesKeepTheirSourceAspect_NoNpotSqueeze()
        {
            var bad = new System.Collections.Generic.List<string>();
            foreach (string f in Directory.GetFiles(ItemsDir, "*.png"))
            {
                if (!TryReadPngSize(f, out int sw, out int sh) || sw <= 0 || sh <= 0) continue;
                var tex = Resources.Load<Texture2D>("Textures/UI/Items/" + Path.GetFileNameWithoutExtension(f));
                if (tex == null) { bad.Add(Path.GetFileName(f) + " (não carrega)"); continue; }
                float src = (float)sw / sh, got = (float)tex.width / tex.height;
                if (Mathf.Abs(src - got) / src > 0.01f) bad.Add($"{Path.GetFileName(f)} src {sw}x{sh} importado {tex.width}x{tex.height}");
            }
            Assert.IsEmpty(bad, "Ícones re-escalados para potência de 2 saem espremidos:\n" + string.Join("\n", bad.Take(15)));
        }

        [Test]
        public void ItemIconMetas_DisableNpotScaling()
        {
            var bad = Directory.GetFiles(ItemsDir, "*.png.meta").Where(m =>
            {
                string t = File.ReadAllText(m);
                return t.Contains("textureType: 0") && !t.Contains("nPOTScale: 0");
            }).Select(Path.GetFileName).ToList();
            Assert.IsEmpty(bad, "Meta com nPOTScale != 0 (ícone espremido): " + string.Join(", ", bad.Take(10)));
        }

        private static Texture2D ReadPng(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            Assert.IsTrue(ImageConversion.LoadImage(t, File.ReadAllBytes(path)), path);
            return t;
        }

        private static readonly string[] FragIds =
        {
            "frag_01_materia", "frag_02_vida", "frag_03_energia", "frag_04_mente", "frag_05_tempo", "frag_06_espaco", "frag_07_convergencia"
        };

        [Test]
        public void CrystalItems_UseTheirMatchingMaykeArt_WithTransparentBackground()
        {
            for (int i = 0; i < 7; i++)
            {
                string frag = Path.Combine(ItemsDir, FragIds[i] + ".png");
                Assert.IsTrue(File.Exists(frag), FragIds[i] + ".png (jpg antigo deve ter virado png sem fundo)");
                Assert.IsFalse(File.Exists(Path.Combine(ItemsDir, FragIds[i] + ".jpg")), "jpg antigo (arte trocada) não pode coexistir.");
                var def = DestinyCrystalCatalog.All[i];
                string crystal = Path.Combine(Application.dataPath, "Resources", def.IconResourcePath + ".png");
                Assert.IsTrue(File.Exists(crystal), crystal);
                CollectionAssert.AreEqual(File.ReadAllBytes(crystal), File.ReadAllBytes(frag),
                    $"Fragmento {i + 1} e Cristal do Destino {i + 1} devem usar a MESMA arte do Mayke (imagem {i + 1}).");
                var tex = ReadPng(frag);
                try
                {
                    Assert.AreEqual(0f, tex.GetPixel(2, 2).a, 0.01f, "canto sem fundo");
                    Assert.AreEqual(0f, tex.GetPixel(tex.width - 3, tex.height - 3).a, 0.01f);
                    Assert.Greater(tex.GetPixel(tex.width / 2, tex.height / 2).a, 0.5f, "centro opaco (arte)");
                    Assert.AreEqual(tex.width, tex.height, "quadrado (padding transparente), proporção preservada");
                }
                finally { UnityEngine.Object.DestroyImmediate(tex); }
            }
            // Cristal da Gênese Viva: arte exclusiva do Flow (não reutiliza mais a arte 6 / Fragmento 6)
            string relicPath = Path.Combine(ItemsDir, "relic_cristal_genese_viva.png");
            CollectionAssert.AreNotEqual(File.ReadAllBytes(Path.Combine(ItemsDir, FragIds[5] + ".png")),
                File.ReadAllBytes(relicPath), "Relíquia não pode mais reutilizar a arte 6.");
            var relicTex = ReadPng(relicPath);
            try
            {
                Assert.AreEqual(512, relicTex.width);
                Assert.AreEqual(512, relicTex.height);
                Assert.AreEqual(0f, relicTex.GetPixel(2, 2).a, 0.01f, "canto da relíquia sem fundo");
                Assert.AreEqual(0f, relicTex.GetPixel(relicTex.width - 3, relicTex.height - 3).a, 0.01f);
                var px = relicTex.GetPixels32();
                int x0 = relicTex.width, y0 = relicTex.height, x1 = -1, y1 = -1;
                for (int y = 0; y < relicTex.height; y++)
                    for (int x = 0; x < relicTex.width; x++)
                        if (px[y * relicTex.width + x].a > 16)
                        { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                float fill = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1) / (float)Mathf.Max(relicTex.width, relicTex.height);
                Assert.GreaterOrEqual(fill, 0.88f, $"relíquia fill={fill:0.00}");
            }
            finally { UnityEngine.Object.DestroyImmediate(relicTex); }
            Assert.IsFalse(PlanetDiscover.Core.Combat.GenesisRootsSkill.IconIsPlaceholder);
            Assert.IsNotNull(PlanetDiscover.Presentation.UI.SplitCharacterModalPanel.ResolveItemIconTexture("relic_cristal_genese_viva"));
            foreach (string id in FragIds) Assert.IsNotNull(SplitCharacterModalPanel.ResolveItemIconTexture(id), id);
        }

        [Test]
        public void AllItemIcons_FillTheirBox_LongestAxisAtLeast88Percent()
        {
            var low = new System.Collections.Generic.List<string>();
            int count = 0;
            foreach (string f in Directory.GetFiles(ItemsDir, "*.png", SearchOption.AllDirectories))
            {
                var t = ReadPng(f);
                try
                {
                    var px = t.GetPixels32(); int x0 = t.width, y0 = t.height, x1 = -1, y1 = -1; bool anyTransparent = false;
                    for (int y = 0; y < t.height; y++)
                        for (int x = 0; x < t.width; x++)
                        {
                            byte a = px[y * t.width + x].a;
                            if (a < 250) anyTransparent = true;
                            if (a > 16) { if (x < x0) x0 = x; if (x > x1) x1 = x; if (y < y0) y0 = y; if (y > y1) y1 = y; }
                        }
                    if (!anyTransparent || x1 < 0) continue;   // arte opaca de borda a borda: já preenche tudo
                    float fill = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1) / (float)Mathf.Max(t.width, t.height);
                    count++;
                    if (fill < 0.88f) low.Add($"{Path.GetFileName(f)}={fill:0.00}");
                }
                finally { UnityEngine.Object.DestroyImmediate(t); }
            }
            Assert.Greater(count, 100);
            Assert.IsEmpty(low, "Arte pequena demais dentro da caixa (limite: eixo maior ≥ 88%): " + string.Join(", ", low.Take(15)));
        }

        [Test]
        public void ItemArtContainers_DrawNoCircleOrDiscBackdrop()
        {
            string ui = Path.Combine(Application.dataPath, "Scripts", "Presentation", "UI");
            string modal = File.ReadAllText(Path.Combine(ui, "SplitCharacterModalPanel.cs"));
            int i = modal.IndexOf("private static void PaintAaaShowcaseSocket", StringComparison.Ordinal);
            Assert.GreaterOrEqual(i, 0);
            int j = modal.IndexOf("private static", i + 20, StringComparison.Ordinal);
            string socket = modal.Substring(i, j - i);
            StringAssert.DoesNotContain(".Arc(", socket, "Moldura da arte do item não pode desenhar disco/halo circular.");
            int k = modal.IndexOf("private static void PaintAaaCosmicCardFrame", StringComparison.Ordinal);
            int l = modal.IndexOf("private static", k + 20, StringComparison.Ordinal);
            StringAssert.DoesNotContain(".Arc(", modal.Substring(k, l - k), "Moldura do tooltip não pode ter cúpula/círculo translúcido.");
            StringAssert.DoesNotContain("PaintEquippedShowcaseGlow", File.ReadAllText(Path.Combine(ui, "SplitCharacterModalPanel.Equipment.cs")));
            string aura = File.ReadAllText(Path.Combine(ui, "CosmicTheme", "CosmicAuraFrame.cs"));
            StringAssert.DoesNotContain("CosmicSurface.Slot)\n            {\n                var c = r.center;", aura.Replace("\r", ""), "Slot de item sem brilho radial (disco).");
            StringAssert.DoesNotContain("brilho radial da raridade.", aura);
        }

        // ───────────── dados ─────────────

        [Test]
        public void EquipmentItems_NeverStack_MaxStackIsOne()
        {
            var bad = ItemCatalog.All.Where(d => d.Category == ItemCategory.Equipment || d.EquipSlot != EquipmentSlot.None)
                .Where(d => d.MaxStack != 1).Select(d => $"{d.Id}={d.MaxStack}").ToList();
            Assert.IsEmpty(bad, "Equipamento não deve empilhar: " + string.Join(", ", bad.Take(15)));
            Assert.AreEqual(1, ItemCatalog.Get("eq_exoarmor").MaxStack);
            var inv = new InventorySystem { MaxWeight = 500f };
            Assert.IsTrue(inv.AddItem("eq_exoarmor", 2));
            inv.EnsureGridSynchronized();
            Assert.AreEqual(2, inv.GridPlacements.Count(p => p.ItemId == "eq_exoarmor"), "Duas armaduras = duas peças separadas (cada uma com seus encaixes).");
            Assert.Greater(ItemCatalog.Get("pot_heal").MaxStack, 1, "Consumíveis continuam empilhando.");
        }

        // ───────────── PT/EN dos rótulos ─────────────

        [Test]
        public void ItemCategoryLabels_TranslateCleanly_NoMixedPtEn()
        {
            string en = EnglishTextCatalog.Translate("Espólio de Monstro  ·  0,1 kg  ·  Venda: 1 Soberanos");
            StringAssert.Contains("Monster Loot", en);
            StringAssert.DoesNotContain("Espólio", en);
            foreach (string pt in new[]
            {
                "Espólio de Monstro", "Gema de Encaixe", "Elixir / Poção de Buff", "Poção / Consumível", "Refeição Especial", "Alimento",
                "Semente Agrícola", "Colheita Orgânica", "Produto Animal", "Minério / Metal", "Componente de Nave", "Equipamento", "Recurso",
                "Insumo Agrícola", "Insumo Pecuário", "Combustível de Nave", "Inventário da Fazenda", "Bolsa ∞"
            })
            {
                string t = EnglishTextCatalog.Translate(pt);
                Assert.AreNotEqual(pt, t, pt + " sem tradução");
                Assert.IsFalse(t.Any(c => c >= '\u00C0' && c <= '\u00FF'), $"'{pt}' -> '{t}' ainda tem português");
            }
            Assert.AreEqual("Monster Loot", EnglishTextCatalog.Translate("Espólio de Monstro"));
            Assert.AreEqual("Agricultural Supply", EnglishTextCatalog.Translate("Insumo Agrícola"));
            Assert.AreEqual("Livestock Supply", EnglishTextCatalog.Translate("Insumo Pecuário"));
            Assert.AreEqual("Ship Warp Fuel", EnglishTextCatalog.Translate("Combustível de Nave"));
            Assert.AreEqual("Farm Inventory", EnglishTextCatalog.Translate("Inventário da Fazenda"));
            Assert.AreEqual("Infinite Bag", EnglishTextCatalog.Translate("Bolsa ∞"));

            string farmMetaEn = EnglishTextCatalog.Translate("Insumo Agrícola  ·  0,3 kg  ·  Venda: 6 Soberanos");
            StringAssert.Contains("Agricultural Supply", farmMetaEn);
            StringAssert.DoesNotContain("Insumo", farmMetaEn);
            Assert.IsFalse(farmMetaEn.Any(c => c >= '\u00C0' && c <= '\u00FF'), farmMetaEn);

            var expectedHoverLabels = new[]
            {
                new System.Collections.Generic.KeyValuePair<string, string>("item_fertilizer", "Insumo Agrícola"),
                new System.Collections.Generic.KeyValuePair<string, string>("item_animal_feed", "Insumo Pecuário"),
                new System.Collections.Generic.KeyValuePair<string, string>("item_medkit", "Insumo Pecuário"),
                new System.Collections.Generic.KeyValuePair<string, string>("item_warp_fuel", "Combustível de Nave")
            };

            foreach (var pair in expectedHoverLabels)
            {
                var def = ItemCatalog.Get(pair.Key);
                Assert.IsNotNull(def, $"Definição ausente: {pair.Key}");
                Assert.IsTrue(def.DisallowQuickUse, $"{pair.Key} não pode entrar no Uso Rápido");
                Assert.IsFalse(def.CanAssignToQuickUse, $"{pair.Key} não pode entrar no Uso Rápido");

                string directLabel = ItemHoverComparisonEngine.GetCategoryDisplayNamePtBr(def);
                Assert.AreEqual(pair.Value, directLabel, pair.Key);

                var report = ItemHoverComparisonEngine.BuildComparison(def, null, 1);
                Assert.IsNotNull(report, pair.Key);
                Assert.IsFalse(report.IsEquippable, pair.Key);
                Assert.AreEqual(pair.Value, report.TargetSlotDisplayName, pair.Key);
                StringAssert.DoesNotContain("Consumível", report.TargetSlotDisplayName, pair.Key);
                StringAssert.DoesNotContain("Poção", report.TargetSlotDisplayName, pair.Key);
                StringAssert.DoesNotContain("CONSUMÍVEL", report.VerdictLabel ?? string.Empty, pair.Key);
                StringAssert.DoesNotContain("POÇÃO", report.VerdictLabel ?? string.Empty, pair.Key);

                string translatedSlot = EnglishTextCatalog.Translate(report.TargetSlotDisplayName);
                Assert.AreNotEqual(report.TargetSlotDisplayName, translatedSlot, pair.Key);
                Assert.IsFalse(translatedSlot.Any(c => c >= '\u00C0' && c <= '\u00FF'), translatedSlot);
            }

            Assert.AreEqual("Consumível", ItemHoverComparisonEngine.GetCategoryDisplayNamePtBr(ItemCatalog.Get("pot_heal")));
        }

        [Test]
        public void FarmTabIcon_Exists_IsSquareTransparent256Png_WithValidMeta()
        {
            string tabsDir = Path.Combine(Application.dataPath, "Resources", "Textures", "UI", "Tabs");
            string pngPath = Path.Combine(tabsDir, "tab_farm_icon.png");
            string metaPath = pngPath + ".meta";
            string petsMetaPath = Path.Combine(tabsDir, "tab_pets_icon.png.meta");

            Assert.IsTrue(File.Exists(pngPath), $"Ícone da aba Fazenda ausente: {pngPath}");
            Assert.IsTrue(File.Exists(metaPath), $".meta do ícone da aba Fazenda ausente: {metaPath}");

            Assert.IsTrue(TryReadPngSize(pngPath, out int sw, out int sh), "Cabeçalho PNG inválido em tab_farm_icon.png");
            Assert.AreEqual(256, sw);
            Assert.AreEqual(256, sh);
            Assert.AreEqual(sw, sh);

            var tex = ReadPng(pngPath);
            try
            {
                Assert.AreEqual(0f, tex.GetPixel(2, 2).a, 0.01f, "Canto superior/inferior esquerdo deve ser transparente");
                Assert.AreEqual(0f, tex.GetPixel(tex.width - 3, 2).a, 0.01f);
                Assert.AreEqual(0f, tex.GetPixel(2, tex.height - 3).a, 0.01f);
                Assert.AreEqual(0f, tex.GetPixel(tex.width - 3, tex.height - 3).a, 0.01f);

                var px = tex.GetPixels32();
                int x0 = tex.width, y0 = tex.height, x1 = -1, y1 = -1;
                for (int y = 0; y < tex.height; y++)
                {
                    for (int x = 0; x < tex.width; x++)
                    {
                        if (px[y * tex.width + x].a > 16)
                        {
                            if (x < x0) x0 = x;
                            if (x > x1) x1 = x;
                            if (y < y0) y0 = y;
                            if (y > y1) y1 = y;
                        }
                    }
                }
                Assert.GreaterOrEqual(x1, 0, "tab_farm_icon.png não pode estar vazio");
                float fill = Mathf.Max(x1 - x0 + 1, y1 - y0 + 1) / (float)Mathf.Max(tex.width, tex.height);
                Assert.GreaterOrEqual(fill, 0.88f, $"tab_farm_icon.png fill={fill:0.00}");
            }
            finally { UnityEngine.Object.DestroyImmediate(tex); }

            var imported = Resources.Load<Texture2D>("Textures/UI/Tabs/tab_farm_icon");
            Assert.IsNotNull(imported, "Resources.Load<Texture2D>(\"Textures/UI/Tabs/tab_farm_icon\") retornou null");
            Assert.AreEqual(imported.width, imported.height, "tab_farm_icon importado deve manter proporção 1:1");
            Assert.AreEqual(256, imported.width);

            string meta = File.ReadAllText(metaPath);
            var guidMatch = System.Text.RegularExpressions.Regex.Match(
                meta,
                @"^guid:\s*([0-9a-fA-F]{32})\s*$",
                System.Text.RegularExpressions.RegexOptions.Multiline);
            Assert.IsTrue(guidMatch.Success, "tab_farm_icon.png.meta precisa de guid válido de 32 hex");
            StringAssert.Contains("TextureImporter:", meta);
            StringAssert.Contains("textureType: 0", meta);
            StringAssert.Contains("alphaIsTransparency: 1", meta);
            StringAssert.Contains("alphaUsage: 1", meta);
            StringAssert.Contains("enableMipMap: 0", meta);

            if (File.Exists(petsMetaPath))
            {
                string petsMeta = File.ReadAllText(petsMetaPath);
                var petsGuid = System.Text.RegularExpressions.Regex.Match(
                    petsMeta,
                    @"^guid:\s*([0-9a-fA-F]{32})\s*$",
                    System.Text.RegularExpressions.RegexOptions.Multiline);
                if (petsGuid.Success)
                    Assert.AreNotEqual(petsGuid.Groups[1].Value, guidMatch.Groups[1].Value, "GUID do tab_farm_icon não pode colidir com tab_pets_icon");
            }
        }

        // ───────────── banner de equipar ─────────────

        [Test]
        public void EquipBanner_HoldIsOneSecondShorter_AndStatLabelsAreFullyEnglish()
        {
            Assert.AreEqual(3.40f, EquipmentEquipBannerOverlay.HoldDuration, 0.0001f, "Banner fica 1 s a menos (4.40 → 3.40).");
            Assert.AreEqual(0.24f, EquipmentEquipBannerOverlay.EnterDuration, 0.0001f);
            Assert.AreEqual(0.45f, EquipmentEquipBannerOverlay.ExitDuration, 0.0001f);
            string[] labels = { "ATQ", "MAG", "DEF", "DEF.M", "HP Máx", "MP Máx", "VEL", "FOR", "INT", "DES", "VIT", "Crítico", "Vel. Ataque", "Res. Elemental", "Res. Efeitos", "Poder Habilidade" };
            foreach (string pt in labels)
            {
                var d = new EquipStatDelta { Label = pt, Delta = pt == "Crítico" || pt.StartsWith("Res") || pt.StartsWith("Vel. A") || pt.StartsWith("Poder") ? 0.08f : 4f, IsPercent = pt == "Crítico" || pt.StartsWith("Res") || pt.StartsWith("Vel. A") || pt.StartsWith("Poder") };
                string en = d.FormatLineEn();
                Assert.IsFalse(en.Any(c => c >= '\u00C0' && c <= '\u00FF'), $"'{pt}' -> '{en}' ainda tem português");
                StringAssert.DoesNotContain("Poder", en);
                StringAssert.DoesNotContain("Habilidade", en);
                StringAssert.DoesNotContain("Skill Poder", en);
            }
            Assert.AreEqual("▲  +8%  Skill Power", new EquipStatDelta { Label = "Poder Habilidade", Delta = 0.08f, IsPercent = true }.FormatLineEn());
            Assert.AreEqual("▲  +8%  Poder Habilidade", new EquipStatDelta { Label = "Poder Habilidade", Delta = 0.08f, IsPercent = true }.FormatLine());
            Assert.AreEqual("▼  -12  Max MP", new EquipStatDelta { Label = "MP Máx", Delta = -12f }.FormatLineEn());
            Assert.AreEqual("Skill Power", EnglishTextCatalog.Translate("Poder Habilidade"));
        }

        // ───────────── saves antigos: equipamento empilhado ─────────────

        [Test]
        public void OldSave_EquipmentStackGreaterThanOne_SplitsWithoutLoss()
        {
            var inv = new InventorySystem(9999f);
            inv.Stacks.Add(new ItemStack { ItemId = "eq_exoarmor", Quality = ItemQuality.Normal, Quantity = 3 });
            inv.EnsureGridSynchronized();
            Assert.AreEqual(3, inv.GetCount("eq_exoarmor"));
            Assert.AreEqual(0, inv.GetOverflowQuantity("eq_exoarmor"));
            Assert.AreEqual(3, inv.Stacks.Count(s => s.ItemId == "eq_exoarmor"));
            Assert.IsTrue(inv.Stacks.Where(s => s.ItemId == "eq_exoarmor").All(s => s.Quantity == 1));
            Assert.IsTrue(inv.Stacks.All(s =>
            {
                var d = ItemCatalog.Get(s.ItemId);
                return d == null || s.Quantity <= d.MaxStack;
            }));
        }

        [Test]
        public void OldSave_EquipmentStack_GoesToOverflowMailbox_WhenGridIsFull_ThenClaimsWhenSpaceFrees()
        {
            var inv = new InventorySystem(9999f);
            // 75 pilhas 1×1 (AddItem mesclaria poções). Sobram 5 células; o exoarmor é 2×3 (6).
            for (int i = 0; i < 75; i++)
                inv.Stacks.Add(new ItemStack { ItemId = "pot_heal", Quality = ItemQuality.Normal, Quantity = 1 });
            inv.Stacks.Add(new ItemStack { ItemId = "eq_exoarmor", Quality = ItemQuality.Normal, Quantity = 3 });
            inv.EnsureGridSynchronized();
            int inBag = inv.GetCount("eq_exoarmor");
            int mailed = inv.GetOverflowQuantity("eq_exoarmor");
            Assert.AreEqual(3, inBag + mailed, "Nenhum exoesqueleto pode sumir.");
            Assert.Greater(mailed, 0, "Sem espaço 2×3, o excedente vai para a caixa de transbordo.");
            Assert.LessOrEqual(inBag, 1);

            // Libera várias linhas da grade (20 células no fim não bastam para três peças 2×3).
            Assert.IsTrue(inv.RemoveItem("pot_heal", 40));
            inv.EnsureGridSynchronized();
            Assert.AreEqual(3, inv.GetCount("eq_exoarmor") + inv.GetOverflowQuantity("eq_exoarmor"), "sem perda após reclamar");
            Assert.AreEqual(3, inv.GetCount("eq_exoarmor"));
            Assert.AreEqual(0, inv.GetOverflowQuantity("eq_exoarmor"));
        }

        [Test]
        public void ItemIconDisplayInsets_LeaveAtMost6PercentPadding()
        {
            Assert.LessOrEqual(LootFeedLayout.SlotIconInset / LootFeedLayout.SlotSize, 0.06f);
            Assert.LessOrEqual(OrnateUiFrames.ItemSlotIconInset / OrnateUiFrames.ItemSlotSize, 0.06f);
        }
    }
}
