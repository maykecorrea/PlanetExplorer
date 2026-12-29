using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>Tema cósmico global (Game/Docs/UI_STYLE_PLAN.md): tokens, ícones reais, cartão do herói, baú no topo, migração automática.</summary>
    public class CosmicThemeTests
    {
        [TearDown]
        public void TearDown()
        {
            HeroIdentityCardInteraction.OpenMenuOverride = null;
            GameplayShortcutRouter.ResetForTests();
        }

        [Test]
        public void Tokens_SpacingScale_AndRealResourceIconsExist()
        {
            Assert.AreEqual(4f, CosmicTheme.Space4);
            Assert.AreEqual(8f, CosmicTheme.Space8);
            Assert.AreEqual(12f, CosmicTheme.Space12);
            Assert.AreEqual(16f, CosmicTheme.Space16);
            foreach (var path in new[] { CosmicTheme.IconSovereigns, CosmicTheme.IconMetals, CosmicTheme.IconMinerals, CosmicTheme.IconCrystalDust })
                Assert.IsNotNull(Resources.Load<Texture2D>(path), "Ícone real do projeto ausente: " + path);
            Assert.AreEqual(CosmicNeonTheme.UssResource, CosmicTheme.UssResource, "Folha única do sistema neon");
            Assert.IsNotNull(Resources.Load<StyleSheet>(CosmicTheme.UssResource), "CosmicNeon.uss");
            Assert.IsNull(Resources.Load<StyleSheet>("UI/CosmicTheme"), "Sem folha duplicada");
            Assert.IsNull(Resources.Load<Shader>("Shaders/UI/UI_CosmicAura"), "Sem shader neon duplicado");
            Assert.AreEqual(CosmicNeonTheme.NeonCyan, CosmicTheme.Cyan, "Paleta-base única");
        }

        [Test]
        public void Chamfer_IsClampedForSmallBadges_AndRarityColorsDiffer()
        {
            Assert.AreEqual(14f, CosmicTheme.ClampChamfer(14f, 300f, 120f), 0.001f);
            Assert.LessOrEqual(CosmicTheme.ClampChamfer(14f, 60f, 20f), 7.01f);
            Assert.AreNotEqual(CosmicTheme.RarityColor(EquipmentRarityTier.Epic), CosmicTheme.RarityColor(EquipmentRarityTier.Rare));
            Assert.AreNotEqual(CosmicTheme.RarityColor(EquipmentRarityTier.Legendary), CosmicTheme.RarityColor(EquipmentRarityTier.Normal));
        }

        [Test]
        public void ChamferPolygon_HasEightCorners_AndClipStaysInside()
        {
            var pts = new List<Vector2>();
            CosmicSkin.BuildChamfer(pts, new Rect(0, 0, 200, 100), 12f);
            Assert.AreEqual(8, pts.Count);
            var clipped = new List<Vector2>();
            CosmicSkin.ClipY(pts, 0f, 30f, clipped);
            Assert.GreaterOrEqual(clipped.Count, 4);
            foreach (var p in clipped) Assert.LessOrEqual(p.y, 30.001f);
            var perim = new List<Vector2>();
            CosmicSkin.SamplePerimeter(pts, 40, perim);
            Assert.AreEqual(40, perim.Count);
        }

        static GameObject BuildHud(out CompactSceneVitalsAndClassBarHud hud, int gold = 3158)
        {
            var canvasGo = new GameObject("CosmicCanvas", typeof(RectTransform), typeof(Canvas));
            var session = new GameSession(9101);
            session.ConfigureNewGameHero("Kael", false, CharacterPortraitCatalog.DefaultMalePortraitId);
            session.Inventory.Gold = gold;
            hud = canvasGo.AddComponent<CompactSceneVitalsAndClassBarHud>();
            hud.Initialize(canvasGo.transform, session, showSkillSlots: false);
            return canvasGo;
        }

        [Test]
        public void HeroCard_ShowsRealIconsWithValues_NoCurrencyWords_AndStaysCompact()
        {
            var go = BuildHud(out var hud);
            try
            {
                var card = go.transform.Find("CompactHeroIdentityCard") as RectTransform;
                Assert.IsNotNull(card);
                Assert.AreEqual(3, hud.ResourceChips.Count);
                string[] expectedIcons = { CosmicTheme.IconSovereigns, CosmicTheme.IconMetals, CosmicTheme.IconMinerals };
                string[] names = { "SOB", "Metais", "Minerais" };
                for (int i = 0; i < 3; i++)
                {
                    var chip = hud.ResourceChips[i];
                    Assert.AreEqual(expectedIcons[i], chip.IconPath);
                    Assert.IsNotNull(chip.Icon.texture, "Ícone do chip " + names[i]);
                    Assert.AreEqual(names[i], chip.DisplayName, "Nome vai para o tooltip");
                    Assert.AreEqual(card, chip.Root.parent);
                }
                Assert.AreEqual("3.158", hud.ResourceChips[0].Value.text.Replace(",", "."));
                foreach (var t in card.GetComponentsInChildren<UnityEngine.UI.Text>(true))
                {
                    if (t.gameObject.name == "TipText") continue;
                    StringAssert.DoesNotContain("Soberanos:", t.text);
                    StringAssert.DoesNotContain("Metais:", t.text);
                }
                Assert.Less(card.sizeDelta.x, 430f);
                Assert.AreEqual(HudTopLeftLayout.CardHeight, card.sizeDelta.y, 0.01f);
                // Retrato sem moldura: nenhum frame_deity_gold/anel quando o shader existe.
                if (CosmicTheme.NeonAvailable)
                {
                    Assert.IsNull(card.Find("FrameArt"), "Cartão usa a superfície cósmica, não a moldura plana");
                    var aura = card.Find("CardAura");
                    Assert.IsNotNull(aura, "Cartão com moldura neon (CosmicNeonGraphic)");
                    Assert.AreEqual(CosmicNeonStyle.Panel, aura.GetComponent<CosmicNeonGraphic>().Style);
                }
                // Chips cabem dentro do cartão.
                foreach (var chip in hud.ResourceChips)
                    Assert.LessOrEqual(chip.Root.anchoredPosition.x + chip.Root.sizeDelta.x, card.sizeDelta.x + 0.5f);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void HeroCard_IsClickable_AndOpensHeroSheetThroughActiveScene()
        {
            var go = BuildHud(out var hud);
            try
            {
                var card = go.transform.Find("CompactHeroIdentityCard");
                var img = card.GetComponent<UnityEngine.UI.Image>();
                Assert.IsTrue(img.raycastTarget, "Cartão inteiro recebe o clique");
                var inter = card.GetComponent<HeroIdentityCardInteraction>();
                Assert.IsNotNull(inter);

                CharacterModalTab? opened = null;
                GameplayShortcutRouter.SetHostForTests(new GameplayShortcutHost { ToggleCharacterTab = t => opened = t });
                Assert.IsTrue(inter.OpenMenu());
                Assert.AreEqual(CharacterModalTab.Attributes, opened, "Clique = tecla C (ficha do herói)");

                GameplayShortcutRouter.SetHostForTests(new GameplayShortcutHost { BlocksShortcuts = true, ToggleCharacterTab = t => opened = null });
                opened = CharacterModalTab.Inventory;
                Assert.IsFalse(inter.OpenMenu(), "Respeita cena que bloqueia atalhos");
                Assert.AreEqual(CharacterModalTab.Inventory, opened);

                inter.SetHoverForCapture(true);
                Assert.Greater(card.localScale.x, 1f, "Hover dá o pop");
                inter.SetHoverForCapture(false);
                Assert.AreEqual(1f, card.localScale.x, 0.0001f);

                hud.ShowCardTooltip(1);
                var tip = card.Find("CardTooltip");
                Assert.IsTrue(tip.gameObject.activeSelf);
                Assert.AreEqual("Metais", tip.GetComponentInChildren<UnityEngine.UI.Text>(true).text);
                hud.ShowCardTooltip(-1);
                Assert.IsFalse(tip.gameObject.activeSelf);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void TreasureChest_CenteredObsidianAaa_Scrim_RealIcons_WrappedHeader_AndSafeScroll()
        {
            var go = new GameObject("ChestUi");
            try
            {
                var ui = go.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var chest = go.AddComponent<TreasureChestLootModalPanel>();
                chest.Initialize(ui);
                var result = new TreasureChestOpenResult { Ok = true, RolledBracket = TreasureChestRewardTier.CommonLoot, GoldEarned = 80, CrystalDustEarned = 20 };
                result.DroppedItems.Add(new RolledDropResult { ItemId = "ore_crystal", Quantity = 2, RarityTier = EquipmentRarityTier.Normal });
                result.DroppedItems.Add(new RolledDropResult { ItemId = "pot_heal_high", Quantity = 1, RarityTier = EquipmentRarityTier.Epic });
                chest.ShowLoot(result);

                var root = chest.PanelRoot;
                Assert.IsNotNull(root);
                Assert.AreEqual(PickingMode.Position, root.pickingMode, "Scrim clicável com grace period");
                Color bg = root.style.backgroundColor.keyword != StyleKeyword.Undefined && root.style.backgroundColor.keyword != StyleKeyword.Null
                    ? root.style.backgroundColor.value
                    : root.resolvedStyle.backgroundColor;
                if (bg.a > 0.01f)
                {
                    Assert.GreaterOrEqual(bg.a, 0.35f, "Opacidade mínima do scrim");
                    Assert.LessOrEqual(bg.a, 0.65f, "Opacidade máxima do scrim");
                    Assert.LessOrEqual(bg.b - bg.r, 0.01f, "Zero tom azulado no scrim");
                }
                else
                {
                    Assert.IsTrue(root.ClassListContains("tc-backdrop"), "Folha USS tc-backdrop aplicada no scrim");
                }

                Assert.IsNotNull(chest.ModalCard);
                Assert.IsTrue(chest.ModalCard.ClassListContains("tc-card"), "Cartão usa classe tc-card");

                var header = chest.ModalCard.Q("ChestHeader");
                Assert.IsNotNull(header, "ChestHeader deve existir");
                Assert.IsNotNull(header.Q<Label>(className: "tc-title"), "ChestHeader deve conter o título");
                Assert.IsNotNull(header.Q<Button>(className: "tc-close-btn"), "ChestHeader deve conter o botão de fechar");

                var currencies = chest.ModalCard.Q("ChestCurrencies");
                Assert.IsNotNull(currencies, "ChestCurrencies deve existir");
                var icons = currencies.Query("ResIcon").ToList();
                Assert.AreEqual(2, icons.Count);
                foreach (var ic in icons)
                {
                    Assert.IsNotNull(ic.style.backgroundImage.value.texture, "Imagem real do recurso");
                }
                var labels = currencies.Query<Label>().ToList();
                Assert.IsTrue(labels.Exists(l => l.text.Contains("80") && l.text.Contains("SOB")), "Deve exibir +80 SOB");
                Assert.IsTrue(labels.Exists(l => l.text.Contains("20") && l.text.Contains("Pó de Estrela")), "Deve exibir +20 Pó de Estrela");

                var slots = chest.ModalCard.Query("CosmicItemSlot").ToList();
                Assert.AreEqual(2, slots.Count);

                var scroll = chest.ModalCard.Q<ScrollView>("ChestItems");
                Assert.IsNotNull(scroll, "ScrollView ChestItems deve existir");
                Assert.AreEqual(Overflow.Hidden, scroll.contentViewport.style.overflow.value, "Viewport do scroll deve cortar overflow");

                var collect = chest.ModalCard.Q<Button>("ChestCollect");
                Assert.IsNotNull(collect);
                StringAssert.Contains("COLETAR", CosmicUi.ButtonText(collect));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void Applier_ClassifiesButtonsByOriginalColor_AndDefersPanelsOwnedByOtherBranches()
        {
            var b = new Button();
            Assert.AreEqual(CosmicSurface.Energy, CosmicThemeApplier.ClassifyButton(b, new Color(0.96f, 0.78f, 0.28f), out var gold));
            Assert.AreEqual(CosmicTheme.Gold, gold);
            Assert.AreEqual(CosmicSurface.Energy, CosmicThemeApplier.ClassifyButton(b, new Color(0.85f, 0.15f, 0.2f), out var red));
            Assert.AreEqual(CosmicTheme.Life, red);
            Assert.AreEqual(CosmicSurface.Badge, CosmicThemeApplier.ClassifyButton(b, new Color(0.10f, 0.12f, 0.18f), out _), "Neutro escuro vira vidro neon");
            b.AddToClassList("pd-btn-danger");
            Assert.AreEqual(CosmicTheme.Life, (CosmicThemeApplier.ClassifyButton(b, Color.clear, out var dz) == CosmicSurface.Energy) ? dz : Color.black);

            Assert.IsFalse(CosmicThemeApplier.ShouldApply(ExclusivePanelId.SplitCharacterModal));
            Assert.IsFalse(CosmicThemeApplier.ShouldApply(ExclusivePanelId.BestiaryCodex));
            Assert.IsFalse(CosmicThemeApplier.ShouldApply(ExclusivePanelId.Login));
            Assert.IsFalse(CosmicThemeApplier.ShouldApply(ExclusivePanelId.Settings));
            Assert.IsTrue(CosmicThemeApplier.ShouldApply(ExclusivePanelId.DwarfMerchantAndBlacksmith));
            Assert.IsTrue(CosmicThemeApplier.ShouldApply(ExclusivePanelId.TreasureChestLootModal));

            var accent = CosmicThemeApplier.AccentFrom(new Color(0.5f, 0.5f, 0.52f), CosmicTheme.Cyan);
            Assert.AreEqual(CosmicTheme.Cyan, accent, "Borda cinza vira ciano (nada sem energia)");
        }

        [Test]
        public void Skin_AttachKeepsChildrenAndText_AndIsIdempotent()
        {
            var host = new VisualElement();
            var child = new Label("x");
            host.Add(child);
            host.style.backgroundColor = new Color(0.05f, 0.06f, 0.1f, 1f);
            var s1 = CosmicSkin.Attach(host, CosmicSurface.Panel, CosmicTheme.Cyan);
            var s2 = CosmicSkin.Attach(host, CosmicSurface.Badge, CosmicTheme.Gold);
            Assert.AreSame(s1, s2);
            Assert.AreEqual(CosmicSurface.Badge, s1.Surface);
            Assert.AreEqual(1, host.childCount, "Pele não cria filhos");
            Assert.Less(host.style.backgroundColor.value.a, 0.01f, "Caixa plana removida");
            Assert.IsTrue(host.ClassListContains(CosmicSkin.SkinnedClass));

            var btn = CosmicUi.EnergyButton("OK", CosmicTheme.Gold, null);
            Assert.AreEqual("OK", CosmicUi.ButtonText(btn));
        }
    
        [Test]
        public void ChestBadge_ShowsTextWithoutLeadingSymbol()
        {
            Assert.AreEqual("LOOT COMUM (68,9%)", TreasureChestLootModalPanel.BadgeDisplayText(
                TreasureChestLootModalPanel.FormatBracketBadge(TreasureChestRewardTier.CommonLoot, false)));
            Assert.AreEqual("TESOURO ÉPICO (1%)", TreasureChestLootModalPanel.BadgeDisplayText(
                TreasureChestLootModalPanel.FormatBracketBadge(TreasureChestRewardTier.Epic, false)));
        }
    }
}
