using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Tests
{
    /// <summary>Cristais do Destino como gemas: 7 encaixes dedicados na Espada do Destino, efeitos reais, história, save, UI.</summary>
    public class DestinyCrystalGemsTests
    {
        private const string Sword = DestinyCrystalGems.SwordOfDestinyItemId;

        private static (CombatUnitState unit, InventorySystem inv) HeroWithSword(int level = 30)
        {
            var inv = new InventorySystem();
            inv.AddItem(Sword, 1);
            var unit = new CombatUnitState { UnitId = "hero_destiny", Name = "Kael", Level = level };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, Sword, inv, out string m), m);
            return (unit, inv);
        }

        private static string CrystalForSlot(int slot) => DestinyCrystalGems.ExpectedCrystalForSocket(DestinyCrystalGems.DestinySocketBase + slot)?.CrystalId;

        [Test]
        public void Catalog_RegistersSevenLegendaryUniqueStoryBoundCrystals_WithIcons()
        {
            Assert.AreEqual(7, DestinyCrystalCatalog.All.Count);
            var ordered = DestinyCrystalGems.OrderedBySocket();
            for (int i = 0; i < 7; i++)
            {
                var cd = ordered[i];
                Assert.AreEqual(i, cd.SwordSocketSlotIndex);
                var def = ItemCatalog.Get(cd.CrystalId);
                Assert.IsNotNull(def, cd.CrystalId);
                Assert.AreEqual(EquipmentRarityTier.Legendary, def.RarityTier);
                Assert.AreEqual(1, def.MaxStack);
                Assert.IsTrue(def.IsStoryBound);
                Assert.AreEqual(0, def.BasePrice);
                Assert.AreEqual(cd.IconResourcePath, def.ThumbnailResourcePath);
                Assert.IsFalse(GemSocketManager.IsGem(def), "cristal não entra na Forja 2→1 nem na lista de gemas comuns");
                Assert.IsTrue(GemSocketRules.IsSocketableId(cd.CrystalId));
                Assert.IsNotNull(Resources.Load<Texture2D>(cd.IconResourcePath), cd.IconResourcePath);
            }
        }

        [Test]
        public void DestinySocket_AcceptsOnlyItsOwnCrystal_AndRemovalIsFree()
        {
            var (unit, inv) = HeroWithSword();
            foreach (var cd in DestinyCrystalCatalog.All) inv.AddItem(cd.CrystalId, 1);
            int gold = inv.Gold;
            for (int slot = 0; slot < 7; slot++)
            {
                int idx = DestinyCrystalGems.DestinySocketBase + slot;
                string right = CrystalForSlot(slot);
                string wrong = CrystalForSlot((slot + 1) % 7);
                var bad = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, idx, wrong, inv);
                Assert.IsFalse(bad.Success);
                Assert.AreEqual(GemSocketResultCode.WrongDestinyCrystal, bad.Code);
                Assert.AreEqual(right, bad.RequiredGemItemId);
                var ok = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, idx, right, inv);
                Assert.IsTrue(ok.Success, ok.Code.ToString());
                Assert.AreEqual(0, inv.GetCount(right));
            }
            Assert.AreEqual(7, DestinyCrystalGems.EvaluateActive(unit).ActiveCount);
            Assert.IsTrue(DestinyCrystalGems.EvaluateActive(unit).FullAwakening);

            var off = GemSocketRules.TryUnsocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.DestinySocketBase + 2, inv);
            Assert.IsTrue(off.Success);
            Assert.AreEqual(1, inv.GetCount(CrystalForSlot(2)));
            Assert.AreEqual(gold, inv.Gold, "remover cristal é grátis");
        }

        [Test]
        public void Crystal_RejectedFromNormalSockets_AndNormalGem_RejectedFromDestinySocket()
        {
            var (unit, inv) = HeroWithSword();
            string c = CrystalForSlot(0);
            inv.AddItem(c, 1);
            inv.AddItem("gem_rubi_t2", 1);
            var r1 = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, 0, c, inv);
            Assert.AreEqual(GemSocketResultCode.CrystalNeedsDestinySocket, r1.Code);
            var r2 = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.DestinySocketBase, "gem_rubi_t2", inv);
            Assert.AreEqual(GemSocketResultCode.DestinySocketOnlyForCrystal, r2.Code);
            Assert.AreEqual(1, inv.GetCount(c));
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"));
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, 0, "gem_rubi_t2", inv).Success, "encaixes comuns da espada seguem aceitando gemas comuns");

            // Sem a Espada do Destino não há encaixes do destino.
            var other = new CombatUnitState { UnitId = "h2", Name = "Lyra", Level = 30 };
            inv.AddItem("wpn_leg_paladina_solar", 1);
            Assert.IsTrue(EquipmentManager.EquipItem(other, "wpn_leg_paladina_solar", inv, out _));
            var r3 = GemSocketRules.TrySocket(other, EquipmentSlot.Weapon, DestinyCrystalGems.DestinySocketBase, c, inv);
            Assert.AreEqual(GemSocketResultCode.DestinySocketRequiresSword, r3.Code);
            Assert.AreEqual(0, GemSocketRules.GetDestinySocketViews(other, inv, new[] { other }).Count);
        }

        [Test]
        public void Crystals_ApplyRealStatEffects_AndFullAwakening()
        {
            var (unit, inv) = HeroWithSword();
            var before = GearPassiveEffectsEngine.Evaluate(unit);
            foreach (var cd in DestinyCrystalCatalog.All)
            {
                inv.AddItem(cd.CrystalId, 1);
                Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(cd), cd.CrystalId, inv).Success);
            }
            var after = GearPassiveEffectsEngine.Evaluate(unit);
            var m = DestinyCrystalGems.EvaluateActive(unit);
            Assert.AreEqual(7, m.ActiveCount);
            Assert.Greater(after.PhysicalDamageBonusPercent, before.PhysicalDamageBonusPercent + 0.2f, "Matéria + Polaridade + Despertar");
            Assert.Greater(after.MagicalDamageBonusPercent, before.MagicalDamageBonusPercent + 0.1f);
            Assert.AreEqual(before.FireDamageBonusPercent + 0.10f, after.FireDamageBonusPercent, 0.001f);
            Assert.AreEqual(before.DefPenetrationPercent + 0.08f, after.DefPenetrationPercent, 0.001f);
            Assert.AreEqual(before.MDefPenetrationPercent + 0.10f, after.MDefPenetrationPercent, 0.001f);
            Assert.AreEqual(before.KnockbackBonusMeters + 0.5f, after.KnockbackBonusMeters, 0.001f);
            Assert.Greater(after.CooldownReductionPercent, 0.14f);
            Assert.Greater(after.HealingBonusPercent, 0.09f);
            Assert.Greater(after.AllElementalResistPercent, before.AllElementalResistPercent);

            // Bônus de item (crítico do Futuro) só contam com o cristal engastado na espada equipada.
            float critOn = unit.BonusCritChance;
            Assert.IsTrue(GemSocketRules.TryUnsocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(DestinyCrystalCatalog.GetByNumber(5)), inv).Success);
            Assert.Less(unit.BonusCritChance, critOn);
            Assert.IsFalse(DestinyCrystalGems.EvaluateActive(unit).FullAwakening);
        }

        [Test]
        public void Story_GrantsCrystalToBag_Idempotent_AndUnique()
        {
            var session = new GameSession(9171);
            try
            {
                Assert.AreEqual(0, session.SyncDestinyCrystalGems().Granted.Count, "novo jogo sem fragmentos = sem cristais");
                session.MainStory.SwordFragmentsCollected = 2;
                var rep = session.SyncDestinyCrystalGems();
                CollectionAssert.AreEquivalent(new[] { DestinyCrystalCatalog.GetByNumber(1).CrystalId, DestinyCrystalCatalog.GetByNumber(2).CrystalId }, rep.Granted);
                Assert.AreEqual(0, session.SyncDestinyCrystalGems().Granted.Count, "idempotente");
                string c1 = DestinyCrystalCatalog.GetByNumber(1).CrystalId;
                Assert.AreEqual(1, session.Inventory.GetCount(c1));

                // cópia extra na bolsa é removida (único)
                session.Inventory.AddItem(c1, 1);
                session.SyncDestinyCrystalGems();
                Assert.AreEqual(1, session.Inventory.GetCount(c1));

                // engastado → não reaparece na bolsa
                var leader = session.PlayerSquad[0];
                session.Inventory.AddItem(Sword, 1);
                Assert.IsTrue(EquipmentManager.EquipItem(leader, Sword, session.Inventory, out _));
                Assert.IsTrue(GemSocketRules.TrySocket(leader, EquipmentSlot.Weapon, DestinyCrystalGems.DestinySocketBase, c1, session.Inventory).Success);
                Assert.AreEqual(0, session.SyncDestinyCrystalGems().Granted.Count);
                Assert.AreEqual(0, session.Inventory.GetCount(c1));
                Assert.AreEqual(1, DestinyCrystalGems.CountOwned(c1, session.Inventory, session.PlayerSquad));
            }
            finally { session.Dispose(); }
        }

        [Test]
        public void SaveLoad_RoundTrip_KeepsDestinySockets_AndMigratesOldSaves()
        {
            var session = new GameSession(9172);
            try
            {
                var leader = session.PlayerSquad[0];
                session.MainStory.SwordFragmentsCollected = 3;
                session.SyncDestinyCrystalGems();
                session.Inventory.AddItem(Sword, 1);
                Assert.IsTrue(EquipmentManager.EquipItem(leader, Sword, session.Inventory, out _));
                var c3 = DestinyCrystalCatalog.GetByNumber(3);
                Assert.IsTrue(GemSocketRules.TrySocket(leader, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(c3), c3.CrystalId, session.Inventory).Success);

                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);
                var restored = new GameSession(9172);
                try
                {
                    repo.DeserializeFromJson(restored, json);
                    var rl = restored.PlayerSquad[0];
                    var views = GemSocketRules.GetDestinySocketViews(rl, restored.Inventory, restored.PlayerSquad);
                    Assert.AreEqual(7, views.Count);
                    Assert.AreEqual(c3.CrystalId, views[c3.SwordSocketSlotIndex].GemItemId);
                    Assert.AreEqual(0, restored.Inventory.GetCount(c3.CrystalId), "não duplica no load");
                    Assert.AreEqual(1, restored.Inventory.GetCount(DestinyCrystalCatalog.GetByNumber(1).CrystalId));
                    Assert.AreEqual(1, DestinyCrystalGems.EvaluateActive(rl).ActiveCount);
                }
                finally { restored.Dispose(); }

                // Save antigo: fragmentos coletados mas sem itens → o load concede os cristais.
                var old = new GameSession(9173);
                try
                {
                    old.MainStory.SwordFragmentsCollected = 4;
                    string oldJson = repo.SerializeToJson(old);
                    var mig = new GameSession(9173);
                    try
                    {
                        repo.DeserializeFromJson(mig, oldJson);
                        for (int n = 1; n <= 4; n++) Assert.AreEqual(1, mig.Inventory.GetCount(DestinyCrystalCatalog.GetByNumber(n).CrystalId), "frag " + n);
                        Assert.AreEqual(0, mig.Inventory.GetCount(DestinyCrystalCatalog.GetByNumber(5).CrystalId));
                    }
                    finally { mig.Dispose(); }
                }
                finally { old.Dispose(); }
            }
            finally { session.Dispose(); }
        }

        [Test]
        public void Crystals_CannotBeSold()
        {
            var inv = new InventorySystem();
            string c = DestinyCrystalCatalog.GetByNumber(1).CrystalId;
            inv.AddItem(c, 1);
            var koor = new KoorDwarfMerchantSystem();
            Assert.IsFalse(koor.TrySellItem(inv, c, 1, out int gold, out string msg));
            Assert.AreEqual(0, gold);
            Assert.AreEqual(1, inv.GetCount(c));
        }

        [Test]
        public void AuraResonance_TintsAndRaisesGlow_WithActiveCrystals()
        {
            var (unit, inv) = HeroWithSword();
            Assert.IsFalse(DestinyCrystalGems.TryGetAuraResonance(unit, out _, out _, out _, out int n0));
            Assert.AreEqual(0, n0);
            var cd = DestinyCrystalCatalog.GetByNumber(2);
            inv.AddItem(cd.CrystalId, 1);
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(cd), cd.CrystalId, inv).Success);
            Assert.IsTrue(DestinyCrystalGems.TryGetAuraResonance(unit, out float r, out float g, out float b, out int n1));
            Assert.AreEqual(1, n1);
            Assert.AreEqual(cd.GlowR, r, 0.01f); Assert.AreEqual(cd.GlowG, g, 0.01f); Assert.AreEqual(cd.GlowB, b, 0.01f);
            Assert.AreEqual(4, WeaponBladeAuraController.ResolveGlowLevel(0, 3));
            Assert.AreEqual(9, WeaponBladeAuraController.ResolveGlowLevel(9, 3));
            var tinted = WeaponBladeAuraController.ResolveDestinyAuraColor(Color.white, Color.red, 7);
            Assert.Less(tinted.g, 1f, "com cristais a aura puxa para a cor do cristal");
        }

        [Test]
        public void DestinyViews_LockedUntilObtained_ThenEmpty_ThenFilled()
        {
            var (unit, inv) = HeroWithSword();
            var views = GemSocketRules.GetDestinySocketViews(unit, inv, new[] { unit });
            Assert.AreEqual(7, views.Count);
            Assert.IsTrue(views.All(v => v.IsDestiny && !v.DestinyObtained && v.IsEmpty));
            CollectionAssert.AreEqual(Enumerable.Range(1, 7).ToList(), views.Select(v => v.DisplayNumber).ToList());
            var cd = DestinyCrystalCatalog.GetByNumber(6);
            inv.AddItem(cd.CrystalId, 1);
            views = GemSocketRules.GetDestinySocketViews(unit, inv, new[] { unit });
            Assert.IsTrue(views[cd.SwordSocketSlotIndex].DestinyObtained);
            Assert.IsTrue(views[cd.SwordSocketSlotIndex].IsEmpty);
            Assert.AreEqual(1, views.Count(v => v.DestinyObtained));
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, DestinyCrystalGems.SocketIndexFor(cd), cd.CrystalId, inv).Success);
            views = GemSocketRules.GetDestinySocketViews(unit, inv, new[] { unit });
            Assert.AreEqual(cd.CrystalId, views[cd.SwordSocketSlotIndex].GemItemId);
            Assert.IsTrue(views[cd.SwordSocketSlotIndex].DestinyObtained);
        }

        [Test]
        public void EnglishNames_AndTranslation()
        {
            var cd = DestinyCrystalCatalog.GetByNumber(1);
            Assert.AreEqual("Matter Crystal", DestinyCrystalGems.NameOf(cd.CrystalId, false));
            string t = EnglishTextCatalog.Translate(ItemCatalog.Get(cd.CrystalId).Name);
            StringAssert.Contains("Matter Crystal", t);
            Assert.IsTrue(DestinyCrystalGems.EffectLines(cd.CrystalId, false).Count > 0);
            Assert.IsTrue(DestinyCrystalGems.EffectLines(cd.CrystalId, true).Count > 0);
        }

        [Test]
        public void GemsScreen_ShowsDestinyRow_LockedSilhouettes_AndEmptyStateMentionsCrystals()
        {
            var host = new GameObject("TestDestinyGemsHost");
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                var session = new GameSession(4243);
                session.ConfigureNewGameHero("Kael", false);
                var hero = session.PlayerSquad[0];
                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, null, null, null, hero, session.Inventory, session.MedicalBackpack);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);
                var doc = host.GetComponent<UIDocument>();
                var t = typeof(SplitCharacterModalPanel);
                var gemsField = t.GetField("_equipShowGemsSubView", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                var refresh = t.GetMethod("RefreshActiveTabContent", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);

                if (EquipmentManager.GetEquippedItemId(hero, EquipmentSlot.Weapon) != Sword)
                {
                    session.Inventory.AddItem(Sword, 1);
                    Assert.IsTrue(EquipmentManager.EquipItem(hero, Sword, session.Inventory, out _));
                }
                gemsField.SetValue(modal, true); refresh.Invoke(modal, null);
                var root = doc.rootVisualElement;
                Assert.IsNotNull(root.Q<VisualElement>("destiny_sockets_row"), "fileira de 7 encaixes do destino sob a espada");
                Assert.AreEqual(7, root.Query<VisualElement>().Where(e => e.name != null && e.name.StartsWith("destiny_socket_") && e.name.Length <= "destiny_socket_7".Length).ToList().Count);
                var empty = root.Q<Label>("equip_gems_empty_body");
                Assert.IsNotNull(empty, "sem gemas/cristais = estado vazio");
                Assert.IsTrue(empty.text.Contains("Cristais do Destino") || empty.text.Contains("Destiny Crystals"));

                session.Inventory.AddItem(DestinyCrystalCatalog.GetByNumber(1).CrystalId, 1);
                refresh.Invoke(modal, null);
                Assert.IsNotNull(root.Q<VisualElement>("destiny_bag_" + DestinyCrystalCatalog.GetByNumber(1).CrystalId));
                Assert.IsNull(root.Q<VisualElement>("equip_gems_empty_state"));

                modal.OpenDestinySocketOverlay(0);
                Assert.IsTrue(modal.GemSocketOverlayIsDestiny);
                Assert.AreEqual(DestinyCrystalGems.DestinySocketBase, modal.GemSocketOverlaySocketIndex);
                Assert.IsNull(root.Q<VisualElement>("gem_overlay_gem_list_empty"), "o cristal certo aparece na lista");
                modal.SelectGemSocketInOverlay(1);
                Assert.AreEqual(DestinyCrystalGems.DestinySocketBase + 1, modal.GemSocketOverlaySocketIndex);
                Assert.IsNotNull(root.Q<VisualElement>("gem_overlay_gem_list_empty"), "encaixe 2 não obtido: lista vazia explicativa");
            }
            finally { UnityEngine.Object.DestroyImmediate(host); }
        }

        [Test]
        public void GemSocketOverlay_UsesLargeAdaptiveShowcaseVitrine_ForBagGems()
        {
            var host = new GameObject("TestGemVitrineShowcaseHost");
            GameSession session = null;
            try
            {
                var ui = host.AddComponent<UIThemeAndPanelManager>();
                ui.EnsureInitialized();
                session = new GameSession(4244);
                session.ConfigureNewGameHero("Kael", false);
                var hero = session.PlayerSquad[0];
                var armor = ItemCatalog.All.First(d => d != null && d.Category == ItemCategory.Equipment
                                                       && d.EquipSlot == EquipmentSlot.Armor && d.GemSlots >= 1);
                session.Inventory.AddItem(armor.Id, 1);
                Assert.IsTrue(EquipmentManager.EquipItem(hero, armor.Id, session.Inventory, out _));

                var modal = host.AddComponent<SplitCharacterModalPanel>();
                modal.Initialize(ui, null, null, null, hero, session.Inventory, session.MedicalBackpack);
                modal.Open(PlanetDiscover.Presentation.UI.CharacterModalTab.Equipment);
                var root = host.GetComponent<UIDocument>().rootVisualElement;

                // 1 gema: Vitrine Hero Spotlight panorâmica (100% até 360px × 236px) preenchendo a coluna
                session.Inventory.AddItem("gem_rubi_t1", 1);
                modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 0);
                var card1 = root.Q<VisualElement>("gem_overlay_gem_gem_rubi_t1");
                Assert.IsNotNull(card1);
                Assert.AreEqual(FlexDirection.Column, card1.style.flexDirection.value);
                var vit1 = card1.Q<VisualElement>("gem_overlay_gem_vitrine");
                Assert.IsNotNull(vit1);
                Assert.AreEqual(Length.Percent(100), vit1.style.width.value);
                Assert.AreEqual(360f, vit1.style.maxWidth.value.value, 0.01f);
                Assert.AreEqual(236f, vit1.style.height.value.value, 0.01f);

                // 2 gemas: 2 cards horizontais amplos com vitrine 148x148
                session.Inventory.AddItem("gem_safira_t1", 1);
                modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 0);
                var card2 = root.Q<VisualElement>("gem_overlay_gem_gem_rubi_t1");
                Assert.AreEqual(FlexDirection.Row, card2.style.flexDirection.value);
                Assert.AreEqual(148f, card2.Q<VisualElement>("gem_overlay_gem_vitrine").style.width.value.value, 0.01f);

                // 3+ gemas: lista espaçosa com vitrine 104x104
                session.Inventory.AddItem("gem_esmeralda_t1", 1);
                modal.OpenGemSocketOverlay(EquipmentSlot.Armor, 0);
                var card3 = root.Q<VisualElement>("gem_overlay_gem_gem_rubi_t1");
                Assert.AreEqual(104f, card3.Q<VisualElement>("gem_overlay_gem_vitrine").style.width.value.value, 0.01f);
            }
            finally
            {
                session?.Dispose();
                UnityEngine.Object.DestroyImmediate(host);
            }
        }
    }
}
