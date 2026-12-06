using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Tests
{
    /// <summary>Regras do Engaste de Gemas (GemSocketRules) + paridade com o catálogo do servidor.</summary>
    public class GemSocketRulesTests
    {
        private static ItemDefinition PickArmor(int minSockets, string exceptId = null) =>
            ItemCatalog.All.Where(d => d != null && d.Category == ItemCategory.Equipment && d.EquipSlot == EquipmentSlot.Armor
                                       && d.GemSlots >= minSockets && !UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(d)
                                       && !string.Equals(d.Id, exceptId, StringComparison.OrdinalIgnoreCase))
                .OrderBy(d => d.Id, StringComparer.Ordinal).First();

        private static ItemDefinition PickNoSocketItem() =>
            ItemCatalog.All.Where(d => d != null && d.Category == ItemCategory.Equipment && d.GemSlots == 0
                                       && (d.EquipSlot == EquipmentSlot.Feet || d.EquipSlot == EquipmentSlot.Shoulder || d.EquipSlot == EquipmentSlot.Headpiece
                                           || d.EquipSlot == EquipmentSlot.Gloves || d.EquipSlot == EquipmentSlot.Necklace))
                .OrderBy(d => d.Id, StringComparer.Ordinal).First();

        private static (CombatUnitState unit, InventorySystem inv, ItemDefinition armor) NewHeroWithArmor(int minSockets = 2)
        {
            var armor = PickArmor(minSockets);
            var inv = new InventorySystem();
            inv.AddItem(armor.Id, 1);
            var unit = new CombatUnitState { UnitId = "hero_gem_rules", Name = "Kael", Level = 40 };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, armor.Id, inv, out string m), m);
            return (unit, inv, armor);
        }

        [Test]
        public void Socket_ConsumesGem_BindsHostItem_AndAddsExactStats()
        {
            var (unit, inv, armor) = NewHeroWithArmor();
            inv.AddItem("gem_esmeralda_t3", 2);
            var gem = ItemCatalog.Get("gem_esmeralda_t3");
            int spd0 = unit.EffectiveSpeed;
            float aspd0 = unit.EquippedAttackSpeedBonusPercent;

            var r = GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_esmeralda_t3", inv);
            Assert.AreEqual(GemSocketResultCode.Socketed, r.Code);
            Assert.AreEqual(1, inv.GetCount("gem_esmeralda_t3"), "Engastar consome exatamente 1 gema.");
            Assert.AreEqual(armor.Id, unit.SocketedGems.Single().HostItemId, "A gema fica vinculada ao item equipado.");
            Assert.AreEqual(spd0 + gem.BonusSpeed, unit.EffectiveSpeed);
            Assert.AreEqual(aspd0 + gem.BonusAttackSpeedPercent, unit.EquippedAttackSpeedBonusPercent, 0.0001f);

            var totals = GemSocketRules.AggregateActiveGemBonuses(unit);
            Assert.AreEqual(1, totals.Count);
            Assert.AreEqual(gem.BonusSpeed, totals.Speed);
            Assert.AreEqual(gem.BonusDex, totals.Dex);
        }

        [Test]
        public void Replace_ReturnsPreviousGem_SameGemRejected_Unsocket_ReturnsIntact()
        {
            var (unit, inv, _) = NewHeroWithArmor();
            inv.AddItem("gem_rubi_t2", 1);
            inv.AddItem("gem_safira_t2", 1);
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 1, "gem_rubi_t2", inv).Success);

            inv.AddItem("gem_rubi_t2", 1);
            Assert.AreEqual(GemSocketResultCode.SameGemAlreadySocketed, GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 1, "gem_rubi_t2", inv).Code);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"), "Recusa não consome nada.");

            var rep = GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 1, "gem_safira_t2", inv);
            Assert.AreEqual(GemSocketResultCode.Replaced, rep.Code);
            Assert.AreEqual("gem_rubi_t2", rep.PreviousGemItemId);
            Assert.AreEqual(2, inv.GetCount("gem_rubi_t2"), "A gema anterior volta à bolsa.");
            Assert.AreEqual(0, inv.GetCount("gem_safira_t2"));
            Assert.AreEqual("gem_safira_t2", GemSocketManager.GetSocketedGemId(unit, EquipmentSlot.Armor, 1));

            Assert.AreEqual(GemSocketResultCode.Removed, GemSocketRules.TryUnsocket(unit, EquipmentSlot.Armor, 1, inv).Code);
            Assert.AreEqual(1, inv.GetCount("gem_safira_t2"), "Remover devolve a gema intacta.");
            Assert.AreEqual(GemSocketResultCode.SocketAlreadyEmpty, GemSocketRules.TryUnsocket(unit, EquipmentSlot.Armor, 1, inv).Code);
        }

        [Test]
        public void Validation_RejectsInvalidRequests_WithoutSideEffects()
        {
            var (unit, inv, armor) = NewHeroWithArmor();
            inv.AddItem("gem_opala_t1", 1);
            int max = GemSocketManager.GetMaxPossibleSlotCount(unit, EquipmentSlot.Armor);
            Assert.AreEqual(armor.GemSlots, max);

            Assert.AreEqual(GemSocketResultCode.SocketOutOfRange, GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, max, "gem_opala_t1", inv).Code);
            Assert.AreEqual(GemSocketResultCode.SocketOutOfRange, GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, -1, "gem_opala_t1", inv).Code);
            Assert.AreEqual(GemSocketResultCode.NotAGem, GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, armor.Id, inv).Code);
            Assert.AreEqual(GemSocketResultCode.NotAGem, GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_rubi_t9", inv).Code);
            Assert.AreEqual(GemSocketResultCode.GemNotOwned, GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_rubi_t6", inv).Code);
            Assert.AreEqual(GemSocketResultCode.NoItemEquipped, GemSocketRules.TrySocket(unit, EquipmentSlot.Ring, 0, "gem_opala_t1", inv).Code);

            var boots = PickNoSocketItem();
            inv.AddItem(boots.Id, 1);
            Assert.IsTrue(EquipmentManager.EquipItem(unit, boots.Id, inv, out _));
            Assert.AreEqual(GemSocketResultCode.NoSockets, GemSocketRules.TrySocket(unit, boots.EquipSlot, 0, "gem_opala_t1", inv).Code);

            Assert.AreEqual(1, inv.GetCount("gem_opala_t1"));
            Assert.AreEqual(0, unit.SocketedGems.Count);
        }

        [Test]
        public void SwappingOrUnequippingItem_ReturnsAllItsGems_AndStatsGoBack()
        {
            var (unit, inv, armor) = NewHeroWithArmor();
            var other = PickArmor(1, armor.Id);
            inv.AddItem(other.Id, 1);
            inv.AddItem("gem_diamante_t4", 2);
            int hp0 = unit.MaxHp;
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_diamante_t4", inv).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 1, "gem_diamante_t4", inv).Success);
            Assert.Greater(unit.MaxHp, hp0);

            // Troca de armadura: as 2 gemas voltam à bolsa e NÃO migram para o novo item
            Assert.IsTrue(EquipmentManager.EquipItem(unit, other.Id, inv, out string msg), msg);
            StringAssert.Contains("gema", msg);
            Assert.AreEqual(2, inv.GetCount("gem_diamante_t4"));
            Assert.AreEqual(0, unit.SocketedGems.Count);
            Assert.IsNull(GemSocketManager.GetSocketedGemId(unit, EquipmentSlot.Armor, 0));

            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_diamante_t4", inv).Success);
            Assert.IsTrue(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Armor, inv, out _));
            Assert.AreEqual(2, inv.GetCount("gem_diamante_t4"));
            Assert.AreEqual(0, unit.SocketedGems.Count);
        }

        [Test]
        public void FullBag_BlocksRemovalAndUnequip_NothingIsLost()
        {
            var (unit, inv, armor) = NewHeroWithArmor();
            inv.AddItem("gem_ametista_t2", 1);
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_ametista_t2", inv).Success);

            inv.MaxWeight = inv.CurrentWeight; // bolsa no limite de peso
            Assert.AreEqual(GemSocketResultCode.BagFull, GemSocketRules.TryUnsocket(unit, EquipmentSlot.Armor, 0, inv).Code);
            Assert.IsFalse(EquipmentManager.UnequipSlot(unit, EquipmentSlot.Armor, inv, out _));
            Assert.AreEqual(armor.Id, unit.EquippedArmorId, "Item continua equipado.");
            Assert.AreEqual("gem_ametista_t2", GemSocketManager.GetSocketedGemId(unit, EquipmentSlot.Armor, 0), "Gema continua engastada.");
            Assert.AreEqual(0, inv.GetCount("gem_ametista_t2"));
        }

        [Test]
        public void Sanitize_AdoptsLegacy_ReturnsOrphansAndDuplicates_DropsFakeIds_AndIsIdempotent()
        {
            var (unit, inv, armor) = NewHeroWithArmor();
            unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = EquipmentSlot.Armor, SocketIndex = 0, GemItemId = "gem_rubi_t1" });            // legado (sem host)
            unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = EquipmentSlot.Armor, SocketIndex = 0, GemItemId = "gem_rubi_t2", HostItemId = armor.Id }); // duplicado
            unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = EquipmentSlot.Armor, SocketIndex = 4, GemItemId = "gem_rubi_t3", HostItemId = armor.Id }); // fora do item (GemSlots)
            unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = EquipmentSlot.Weapon, SocketIndex = 0, GemItemId = "gem_rubi_t4", HostItemId = "wpn_x" }); // sem item
            unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = EquipmentSlot.Armor, SocketIndex = 1, GemItemId = "gem_rubi_t1", HostItemId = "outro_item" }); // item trocado
            unit.SocketedGems.Add(new EquippedGemSocketEntry { Slot = EquipmentSlot.Armor, SocketIndex = 1, GemItemId = "potion_hack" });             // falso

            int expectedReturned = armor.GemSlots > 4 ? 3 : 4;
            var rep = GemSocketRules.SanitizeUnit(unit, inv);
            Assert.AreEqual(1, rep.Adopted);
            Assert.AreEqual(1, rep.DroppedInvalid);
            Assert.AreEqual(expectedReturned, rep.Returned);
            Assert.AreEqual("gem_rubi_t1", GemSocketRules.GetActiveGemId(unit, EquipmentSlot.Armor, 0));
            Assert.AreEqual(armor.Id, unit.SocketedGems.First(e => e.SocketIndex == 0).HostItemId);
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t2"));
            Assert.AreEqual(1, inv.GetCount("gem_rubi_t4"));

            var again = GemSocketRules.SanitizeUnit(unit, inv);
            Assert.IsFalse(again.Changed, "Sanitizar duas vezes não muda nada.");
        }

        [Test]
        public void Preview_MatchesRealStatsAfterSocketing_AndDoesNotMutate()
        {
            var (unit, inv, _) = NewHeroWithArmor();
            inv.AddItem("gem_opala_t5", 1);
            int before = unit.SocketedGems.Count;
            var lines = GemSocketRules.PreviewChange(unit, EquipmentSlot.Armor, 0, "gem_opala_t5");
            Assert.AreEqual(before, unit.SocketedGems.Count, "Prévia não pode alterar o herói.");
            Assert.AreEqual(GemSocketRules.StatKeys.Length, lines.Count);

            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_opala_t5", inv).Success);
            Assert.AreEqual(unit.MaxHp, lines.First(l => l.Key == "hp").Projected, 0.01f);
            Assert.AreEqual(unit.EffectiveAtk, lines.First(l => l.Key == "atk").Projected, 0.01f);
            Assert.AreEqual(unit.EffectiveMag, lines.First(l => l.Key == "mag").Projected, 0.01f);
            Assert.AreEqual(unit.EffectiveDef, lines.First(l => l.Key == "def").Projected, 0.01f);
            Assert.Greater(lines.First(l => l.Key == "atk").Delta, 0f);

            var removal = GemSocketRules.PreviewChange(unit, EquipmentSlot.Armor, 0, null);
            Assert.Less(removal.First(l => l.Key == "atk").Delta, 0f, "Prévia de remoção mostra perda (-).");
        }

        [Test]
        public void UniqueWeapon_LockedSocket_ReportsRequiredLevel()
        {
            var inv = new InventorySystem();
            inv.AddItem("wpn_leg_paladina_solar", 1);
            inv.AddItem("gem_rubi_t1", 1);
            var unit = new CombatUnitState { UnitId = "u", Name = "U", Level = 20 };
            Assert.IsTrue(EquipmentManager.EquipItem(unit, "wpn_leg_paladina_solar", inv, out _));
            var r = GemSocketRules.TrySocket(unit, EquipmentSlot.Weapon, 1, "gem_rubi_t1", inv);
            Assert.AreEqual(GemSocketResultCode.SocketLocked, r.Code);
            Assert.AreEqual(30, r.RequiredLevel);
            var views = GemSocketRules.GetSocketViews(unit, EquipmentSlot.Weapon);
            Assert.AreEqual(5, views.Count);
            Assert.IsTrue(views[0].Unlocked);
            Assert.IsFalse(views[1].Unlocked);
            Assert.AreEqual(85, views[4].UnlockLevel);
        }

        [Test]
        public void Messages_AreSingleLanguage()
        {
            var r = new GemSocketResult { Code = GemSocketResultCode.Socketed, GemItemId = "gem_rubi_t1", SocketIndex = 0, HostItemId = PickArmor(1).Id };
            string pt = GemSocketRules.FormatResult(r, GameLanguage.BR);
            string en = GemSocketRules.FormatResult(r, GameLanguage.EN);
            StringAssert.Contains("engastada", pt);
            StringAssert.DoesNotContain("socketed", pt);
            StringAssert.Contains("socketed", en);
            StringAssert.DoesNotContain("engastada", en);
            StringAssert.Contains("Ruby", en);
        }

        [Test]
        public void Manifest_ListsActiveSockets_EquippedItemsAndBag_AndSerializes()
        {
            var (unit, inv, armor) = NewHeroWithArmor();
            inv.AddItem("gem_safira_t4", 3);
            Assert.IsTrue(GemSocketRules.TrySocket(unit, EquipmentSlot.Armor, 0, "gem_safira_t4", inv).Success);
            var m = GemSocketRules.BuildManifest(new[] { unit }, inv);
            Assert.AreEqual(1, m.heroes.Count);
            var h = m.heroes[0];
            Assert.AreEqual(40, h.level);
            Assert.IsTrue(h.equipped.Any(e => e.slot == "Armor" && e.itemId == armor.Id));
            Assert.AreEqual(1, h.sockets.Count);
            Assert.AreEqual("Armor", h.sockets[0].slot);
            Assert.AreEqual(armor.Id, h.sockets[0].host);
            Assert.AreEqual(2, m.bag.Single(b => b.id == "gem_safira_t4").qty);

            string json = JsonUtility.ToJson(new VpsSaveDataDto { format = "pd-raw-v1", content = "x", gems = m });
            StringAssert.Contains("\"gems\"", json);
            StringAssert.Contains("gem_safira_t4", json);
        }

        [Test]
        public void ManifestFromRawSave_ReadsEncryptedSnapshot()
        {
            var session = new GameSession(5151);
            try
            {
                var leader = session.PlayerSquad[0];
                var armor = PickArmor(1);
                session.Inventory.AddItem(armor.Id, 1);
                session.Inventory.AddItem("gem_esmeralda_t2", 1);
                Assert.IsTrue(EquipmentManager.EquipItem(leader, armor.Id, session.Inventory, out _));
                Assert.IsTrue(GemSocketRules.TrySocket(leader, EquipmentSlot.Armor, 0, "gem_esmeralda_t2", session.Inventory).Success);

                var repo = new LocalJsonSaveRepository();
                string json = repo.SerializeToJson(session);
                string raw = "ENC1:" + PlanetDiscover.Core.Security.CryptoVault.EncryptAndSignPayload(json, "save_slot_1");
                var m = GemSaveManifestBuilder.TryBuildFromRaw(raw, "save_slot_1");
                Assert.IsNotNull(m);
                var hero = m.heroes.First(x => x.heroId == leader.UnitId);
                Assert.IsTrue(hero.sockets.Any(s => s.gem == "gem_esmeralda_t2" && s.slot == "Armor"));
                Assert.IsNull(GemSaveManifestBuilder.TryBuildFromRaw("ENC1:lixo", "save_slot_1"), "Save ilegível não quebra o upload.");
            }
            finally
            {
                session.Dispose();
            }
        }

        // -------- paridade com o servidor ------------------------------------------------------
        [Serializable] private sealed class GemRowDto { public string id; public int tier; public int atk, mag, def, mdef, str, @int, dex, sta, speed, maxHp, maxMp; public float crit, hit, aspd, elemRes, debuffRes; }
        [Serializable] private sealed class ItemRowDto { public string id; public string slot; public int gemSlots; public bool unique; }
        [Serializable] private sealed class CatalogDto { public List<int> uniqueWeaponUnlockLevels; public List<GemRowDto> gems; public List<ItemRowDto> items; }

        [Test]
        public void ServerCatalogJson_MatchesUnityCatalog()
        {
            string path = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "Server", "catalog", "gem_socket_catalog.json"));
            Assert.IsTrue(File.Exists(path), "Rode Planet Discover/Gemas/Exportar catálogo de engaste: " + path);
            var dto = JsonUtility.FromJson<CatalogDto>(File.ReadAllText(path));
            Assert.AreEqual(36, dto.gems.Count);
            CollectionAssert.AreEqual(new[] { 15, 30, 50, 70, 85 }, dto.uniqueWeaponUnlockLevels);
            foreach (var g in dto.gems)
            {
                var d = ItemCatalog.Get(g.id);
                Assert.IsNotNull(d, g.id);
                Assert.AreEqual(d.BonusAtk, g.atk, g.id); Assert.AreEqual(d.BonusMag, g.mag, g.id); Assert.AreEqual(d.BonusDef, g.def, g.id);
                Assert.AreEqual(d.BonusMDef, g.mdef, g.id); Assert.AreEqual(d.BonusStr, g.str, g.id); Assert.AreEqual(d.BonusInt, g.@int, g.id);
                Assert.AreEqual(d.BonusDex, g.dex, g.id); Assert.AreEqual(d.BonusSta, g.sta, g.id); Assert.AreEqual(d.BonusSpeed, g.speed, g.id);
                Assert.AreEqual(d.BonusMaxHp, g.maxHp, g.id); Assert.AreEqual(d.BonusMaxMp, g.maxMp, g.id);
                Assert.AreEqual(d.BonusCritChance, g.crit, 0.0001f, g.id); Assert.AreEqual(d.BonusElementalResistPercent, g.elemRes, 0.0001f, g.id);
            }
            ItemCatalog.EnsureAllSkillNecklacesLoaded();
            var expected = ItemCatalog.All.Where(d => d != null && d.Category == ItemCategory.Equipment && !GemSocketManager.IsGem(d)
                                                      && (d.GemSlots > 0 || UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(d)))
                .ToDictionary(d => d.Id, d => d);
            Assert.AreEqual(expected.Count, dto.items.Count, "Catálogo do servidor desatualizado: reexporte.");
            foreach (var it in dto.items)
            {
                Assert.IsTrue(expected.TryGetValue(it.id, out var d), "Item a mais no JSON: " + it.id);
                Assert.AreEqual(Math.Min(5, d.GemSlots), it.gemSlots, it.id);
                Assert.AreEqual(UniqueWeaponScalingSystem.IsDynamicUniqueWeapon(d), it.unique, it.id);
            }
        }
    }
}
