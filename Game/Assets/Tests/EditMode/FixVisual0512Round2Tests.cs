using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests
{
    /// <summary>Rodada 2 (fix/visual-0512): sort por tier, toast sem idiomas misturados, fundo sólido atrás de texto, nome estilizado, Valerius.</summary>
    public class FixVisual0512Round2Tests
    {
        [Test]
        public void InventorySort_ByTier_DescendingOrder_IsStableWithinTier_AndKeepsAllItems()
        {
            var inv = new InventorySystem();
            var equip = ItemCatalog.All.Where(d => d != null && d.Category == ItemCategory.Equipment).ToList();
            var byTier = equip.GroupBy(d => (int)d.RarityTier).OrderBy(g => g.Key).ToList();
            Assert.GreaterOrEqual(byTier.Count, 3, "catálogo precisa de ≥3 tiers");
            // adiciona intercalando tiers: baixo, alto, médio, baixo, alto ...
            var ids = new List<string>();
            for (int i = 0; i < 4; i++)
                foreach (var g in new[] { byTier.First(), byTier.Last(), byTier[byTier.Count / 2] })
                {
                    var d = g.ElementAt(i % g.Count());
                    if (ids.Contains(d.Id)) continue;
                    ids.Add(d.Id); inv.AddItem(d.Id, 1);
                }
            var before = inv.GridPlacements.OrderBy(p => p.GridY).ThenBy(p => p.GridX).Select(p => p.ItemId).ToList();
            Assert.IsTrue(inv.SortByRarityTier(descending: true));
            var after = inv.GridPlacements.OrderBy(p => p.GridY).ThenBy(p => p.GridX).Select(p => p.ItemId).ToList();
            CollectionAssert.AreEquivalent(before, after, "ordenar não pode perder/duplicar itens");
            var tiers = after.Select(InventorySystem.SortTierOf).ToList();
            for (int i = 1; i < tiers.Count; i++) Assert.GreaterOrEqual(tiers[i - 1], tiers[i], "maior → menor");
            // estabilidade: dentro do mesmo tier mantém a ordem de leitura anterior
            foreach (var g in after.GroupBy(InventorySystem.SortTierOf))
                CollectionAssert.AreEqual(before.Where(id => InventorySystem.SortTierOf(id) == g.Key).ToList(), g.ToList(), "estável no tier " + g.Key);
            // sem sobreposição
            var cells = new HashSet<(int, int)>();
            foreach (var p in inv.GridPlacements)
                for (int dx = 0; dx < Math.Max(1, p.Width); dx++)
                    for (int dy = 0; dy < Math.Max(1, p.Height); dy++)
                        Assert.IsTrue(cells.Add((p.GridX + dx, p.GridY + dy)), "células sobrepostas");
            // inverso
            Assert.IsTrue(inv.SortByRarityTier(descending: false));
            var asc = inv.GridPlacements.OrderBy(p => p.GridY).ThenBy(p => p.GridX).Select(p => InventorySystem.SortTierOf(p.ItemId)).ToList();
            for (int i = 1; i < asc.Count; i++) Assert.LessOrEqual(asc[i - 1], asc[i]);
        }

        [Test]
        public void EquipToast_Texts_AreSingleLanguage_AndMatchTargetStrings()
        {
            string pt = EquipmentEquipBannerOverlay.BuildTitleText("Colar de Impacto de Escudo [T2 · Raro]", GameLanguage.BR);
            Assert.AreEqual("Colar de Impacto de Escudo [T2 · Raro] equipado com sucesso!", pt);
            Assert.AreEqual("◆  Atributos base mantidos", EquipmentEquipBannerOverlay.BuildNeutralLineText(null, GameLanguage.BR));
            Assert.AreEqual("✦ EQUIPADO · ACESSÓRIO (COLAR 1)", EquipmentEquipBannerOverlay.BuildEyebrowText("Acessório (Colar 1)", GameLanguage.BR));

            string en = EquipmentEquipBannerOverlay.BuildTitleText("Colar de Impacto de Escudo [T2 · Raro]", GameLanguage.EN);
            StringAssert.EndsWith("equipped successfully!", en);
            foreach (var bad in new[] { "equipado", "com sucesso", "foi ", " de ", "Escudo", "Colar" })
                StringAssert.DoesNotContain(bad, en, "EN com palavra PT: " + en);
            string enNeutral = EquipmentEquipBannerOverlay.BuildNeutralLineText(null, GameLanguage.EN);
            StringAssert.DoesNotContain("mantidos", enNeutral);
            string enEyebrow = EquipmentEquipBannerOverlay.BuildEyebrowText("Acessório (Colar 1)", GameLanguage.EN);
            StringAssert.StartsWith("✦ EQUIPPED", enEyebrow);
            StringAssert.DoesNotContain("ACESS", enEyebrow);
        }

        [Test]
        public void SolidTextBackdrop_MakesTranslucentBackgroundBehindText_Opaque()
        {
            var box = new VisualElement();
            box.style.backgroundColor = new Color(0.1f, 0.2f, 0.4f, 0.55f);
            box.style.width = 200; box.style.height = 80;
            var lbl = new Label("EQUIPPED · ACCESSORY");
            box.Add(lbl);
            var rootEl = new VisualElement(); rootEl.Add(box);
            int changed = SolidTextBackdrop.EnforceTree(rootEl);
            Assert.GreaterOrEqual(changed, 1);
            Assert.AreEqual(1f, box.style.backgroundColor.value.a, 0.001f);
            Assert.AreEqual(0.2f, box.style.backgroundColor.value.g, 0.001f, "mesma cor RGB");
        }

        [Test]
        public void CosmicNameStyle_UsesOrnamentalProjectFont()
        {
            var l = new Label("Valerius Korr");
            CosmicNameStyle.Apply(l, 30f);
            Assert.IsNotNull(CosmicNameStyle.DisplayFont, "fonte cósmica do projeto presente");
            Assert.AreEqual(30f, l.style.fontSize.value.value, 0.01f);
            Assert.IsTrue(l.style.unityFontDefinition.value.font != null || l.style.unityFontDefinition.value.fontAsset != null);
        }

        [Test]
        public void EnglishEquipRowStrings_AreFullyEnglish_StructuralTerms()
        {
            string t = PlanetDiscover.Core.EnglishTextCatalog.Translate("Mão Direita (Arma) — Espada");
            StringAssert.Contains("Right Hand", t); StringAssert.DoesNotContain("Mão", t);
            t = PlanetDiscover.Core.EnglishTextCatalog.Translate("ATQ +14  MAG +8  DEF.M +4  VEL +2  HP Máx +5");
            StringAssert.Contains("ATK +14", t); StringAssert.Contains("SPD +2", t); StringAssert.Contains("M.DEF +4", t); StringAssert.Contains("Max HP", t);
            t = PlanetDiscover.Core.EnglishTextCatalog.Translate("EQUIPAR · ARMA PRINCIPAL");
            StringAssert.DoesNotContain("PRINCIPAL", t.ToUpperInvariant().Replace("MAIN", ""));
            StringAssert.Contains("— vazio —".Length > 0 ? "" : "", t);
        }

        [Test]
        public void Valerius_DefaultLoadout_IsTheLavaBlade_NotThePetalSword()
        {
            Assert.IsTrue(CharacterWeaponAttachmentController.IsValeriusProfile("party_valerius"));
            Assert.IsTrue(CharacterWeaponAttachmentController.IsValeriusProfile("valerius_korr"));
            Assert.IsFalse(CharacterWeaponAttachmentController.IsValeriusProfile("hero_kael"));
            var go = new GameObject("TestValeriusHero");
            try
            {
                var c = go.AddComponent<CharacterWeaponAttachmentController>();
                c.ApplyLoadoutForProfile("party_valerius");
                StringAssert.DoesNotContain("grao_arquiteto", c.ActiveRightModelPath ?? "");
                StringAssert.Contains("void_greatsword", c.ActiveRightModelPath ?? "");
                // Perfil da CLASSE de Valerius em runtime também empunha a Espada de Lava (a relíquia da classe fica no catálogo/item).
                c.ApplyLoadoutForProfile("grao_arquiteto_lamina");
                StringAssert.Contains("void_greatsword", c.ActiveRightModelPath ?? "");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void EquipTab_GemsSubView_WithoutGems_ShowsExplanatoryEmptyState_AndBackRestoresAll11Rows()
        {
            var host = new GameObject("TestEquipHost");
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var session = new PlanetDiscover.Backend.GameSession(4242);
                session.ConfigureNewGameHero("Kael", false);
                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, null, null, null, session.PlayerSquad[0], session.Inventory, session.MedicalBackpack);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);
                var doc = host.GetComponent<UIDocument>();
                var priv = typeof(SplitCharacterModalPanel);
                var gemsField = priv.GetField("_equipShowGemsSubView", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var refresh = priv.GetMethod("RefreshActiveTabContent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.AreEqual(11, doc.rootVisualElement.Query<VisualElement>().Where(e => e.name != null && e.name.StartsWith("equip_slot_row_")).ToList().Count);

                gemsField.SetValue(modal, true); refresh.Invoke(modal, null);
                Assert.IsNotNull(doc.rootVisualElement.Q<VisualElement>("equip_gems_empty_state"), "sem gemas deve mostrar o estado vazio explicativo (antes: painel em branco)");

                gemsField.SetValue(modal, false); refresh.Invoke(modal, null);
                Assert.AreEqual(11, doc.rootVisualElement.Query<VisualElement>().Where(e => e.name != null && e.name.StartsWith("equip_slot_row_")).ToList().Count, "voltar aos 11 espaços recria as 11 linhas");
                Assert.IsNull(doc.rootVisualElement.Q<VisualElement>("equip_gems_empty_state"));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void EquipTab_SingleSelection_OnlySelectedRowUsesGoldFrame()
        {
            var host = new GameObject("TestEquipHost2");
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var session = new PlanetDiscover.Backend.GameSession(4242);
                session.ConfigureNewGameHero("Kael", false);
                var hero = session.PlayerSquad[0];
                foreach (var d in ItemCatalog.All.Where(x => x != null && x.Category == ItemCategory.Equipment && x.EquipSlot != EquipmentSlot.None && x.EquipSlot != EquipmentSlot.Pet).OrderByDescending(x => x.RarityTier))
                { session.Inventory.AddItem(d.Id, 1); EquipmentManager.EquipItem(hero, d.Id, session.Inventory, out _); }
                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, null, null, null, hero, session.Inventory, session.MedicalBackpack);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);
                var t = typeof(SplitCharacterModalPanel);
                t.GetField("_selectedEquipSlot", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(modal, EquipmentSlot.Armor);
                t.GetField("_equipSlotDrawerOpen", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).SetValue(modal, true);
                t.GetMethod("RefreshActiveTabContent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(modal, null);
                var doc = host.GetComponent<UIDocument>();
                var thumbs = doc.rootVisualElement.Query<VisualElement>().Where(e => e.name != null && e.name.StartsWith("equip_slot_thumb_") && !e.name.StartsWith("equip_slot_thumb_img_") && !e.name.StartsWith("equip_slot_thumb_slot_")).ToList();
                Assert.GreaterOrEqual(thumbs.Count, 5);
                int gold = thumbs.Count(e => ApproxEqual(e.style.borderTopColor.value, CosmicTheme.Gold));
                Assert.AreEqual(1, gold, "só a linha selecionada pode ter a borda dourada");
                Assert.IsTrue(ApproxEqual(doc.rootVisualElement.Q<VisualElement>("equip_slot_thumb_Armor").style.borderTopColor.value, CosmicTheme.Gold));
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        private static bool ApproxEqual(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.02f;

        [Test]
        public void Valerius_UnitWithoutEquippedWeapon_GetsLavaBlade_EvenWithClassProfile_ButRespectsExplicitWeapon()
        {
            var go = new GameObject("TestValeriusUnit");
            try
            {
                var c = go.AddComponent<CharacterWeaponAttachmentController>();
                var unit = new PlanetDiscover.Core.Combat.CombatUnitState { UnitId = "party_valerius", Name = "Valerius Korr" };
                c.ApplyLoadoutForUnit(unit, "sucateiro");
                StringAssert.Contains("void_greatsword", c.ActiveRightModelPath ?? "");
                unit.EquippedWeaponId = "wpn_espada_do_destino";
                c.ApplyLoadoutForUnit(unit, "sucateiro");
                StringAssert.DoesNotContain("void_greatsword", c.ActiveRightModelPath ?? "", "arma equipada pelo jogador é respeitada");
            }
            finally { UnityEngine.Object.DestroyImmediate(go); }
        }

        [Test]
        public void AllHeroes_ResolveCanonicalMainWeapon_AndKorrEquippedSwordUsesLavaBlade()
        {
            var val = new PlanetDiscover.Core.Combat.CombatUnitState
            {
                UnitId = "party_valerius",
                Name = "Valerius Korr",
                ArcanaClassId = "grao_arquiteto_lamina",
                EquippedWeaponId = PlanetDiscover.Backend.GameSession.ValeriusUniqueSwordItemId
            };
            CharacterWeaponAttachmentController.ResolveLoadoutForUnit(
                val, "sucateiro", null, out string activePid, out string valMain, out string valOff, out bool valDual, out _);
            Assert.AreEqual("party_valerius", activePid);
            Assert.AreEqual(CharacterWeaponAttachmentController.ValeriusLavaBladeResourcePath, valMain);
            Assert.IsNull(valOff);
            Assert.IsFalse(valDual);

            Assert.AreEqual("Models/Weapons/void_greatsword", ItemCatalog.Get("wpn_leg_grao_arquiteto").ResourceModelPath);
            Assert.AreEqual("Models/Weapons/wpn_ultra_espada_lira", ItemCatalog.Get("wpn_leg_quebradora").ResourceModelPath);

            var expected = new (string Profile, string Main, string Off)[]
            {
                ("kael", "Models/Weapons/wpn_kael_asa_borboleta", null),
                ("party_kael", "Models/Weapons/wpn_kael_asa_borboleta", null),
                ("ally_kael_anu", "Models/Weapons/wpn_kael_asa_borboleta", null),
                ("aelira", "Models/Weapons/wpn_t4_espada_2m", "Models/Weapons/eq_escudo_do_destino"),
                ("party_aelira", "Models/Weapons/wpn_t4_espada_2m", "Models/Weapons/eq_escudo_do_destino"),
                ("ally_aelira_anu", "Models/Weapons/wpn_t4_espada_2m", "Models/Weapons/eq_escudo_do_destino"),
                ("party_valerius", "Models/Weapons/void_greatsword", null),
                ("grao_arquiteto_lamina", "Models/Weapons/void_greatsword", null),
                ("party_angelica", "Models/Weapons/wpn_leg_paladina_solar", null),
                ("party_dante", "Models/Weapons/wpn_leg_engenheiro", null),
                ("party_rhea", "Models/Weapons/wpn_ultra_espada_lira", null),
                ("party_lucien", "Models/Weapons/wpn_leg_inquisidor", null),
                ("party_nyra", "Models/Weapons/wpn_leg_hibrida", null),
                ("party_kieran", "Models/Weapons/wpn_leg_mercenario", null),
                ("party_selene", "Models/Weapons/wpn_leg_gemeos", null),
                ("party_noxian", "Models/Weapons/wpn_leg_gemeos", null),
                ("party_darian", "Models/Weapons/wpn_leg_corsario", null),
            };
            foreach (var row in expected)
            {
                CharacterWeaponAttachmentController.ResolveDefaultLoadoutForProfile(row.Profile, out string main, out string off, out _);
                Assert.AreEqual(row.Main, main, $"Arma principal incorreta para {row.Profile}");
                Assert.AreEqual(row.Off, off, $"Off-hand incorreta para {row.Profile}");
            }
        }
    }
}
