using System;
using System.Collections.Generic;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class ExclusivePetsPersistenceTests
    {
        private static readonly string[] StarterStoredPetIds =
        {
            "pet_pug",
            "pet_roundrover",
            "pet_spacesgip"
        };

        private static void AssertZeroPetsInBag(InventorySystem inv)
        {
            Assert.IsNotNull(inv);
            if (inv.Stacks != null)
            {
                for (int i = 0; i < inv.Stacks.Count; i++)
                {
                    var s = inv.Stacks[i];
                    if (s == null) continue;
                    Assert.IsFalse(InventorySystem.IsPetItem(s.ItemId), $"Unexpected pet '{s.ItemId}' found in Inventory.Stacks.");
                }
            }
            if (inv.GridPlacements != null)
            {
                for (int i = 0; i < inv.GridPlacements.Count; i++)
                {
                    var p = inv.GridPlacements[i];
                    if (p == null) continue;
                    Assert.IsFalse(InventorySystem.IsPetItem(p.ItemId), $"Unexpected pet '{p.ItemId}' found in Inventory.GridPlacements.");
                }
            }
            if (inv.OverflowMailbox != null)
            {
                for (int i = 0; i < inv.OverflowMailbox.Count; i++)
                {
                    var st = inv.OverflowMailbox[i];
                    if (st == null) continue;
                    Assert.IsFalse(InventorySystem.IsPetItem(st.ItemId), $"Unexpected pet '{st.ItemId}' found in Inventory.OverflowMailbox.");
                }
            }
        }

        private static float ComputeExpectedBagWeight(InventorySystem inv)
        {
            double total = 0d;
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var s = inv.Stacks[i];
                if (s == null || s.Quantity <= 0) continue;
                var def = ItemCatalog.Get(s.ItemId);
                if (def != null && HistoricalItemRules.IsPet(def)) continue;
                double unitW = def != null ? Math.Max(0d, (double)def.Weight) : 0.25d;
                total += unitW * (long)s.Quantity;
            }
            return (float)Math.Round(total, 2);
        }

        private static string InjectLegacyPetIntoInventoryJson(
            string json,
            string stackJsonObject,
            string placementJsonObject)
        {
            int invKeyIdx = json.IndexOf("\"Inventory\"", StringComparison.Ordinal);
            Assert.GreaterOrEqual(invKeyIdx, 0, "Expected 'Inventory' object in save JSON.");

            int invBraceStart = json.IndexOf('{', invKeyIdx);
            Assert.Greater(invBraceStart, invKeyIdx);

            int depth = 0;
            int invBraceEnd = -1;
            bool inString = false;
            for (int i = invBraceStart; i < json.Length; i++)
            {
                char c = json[i];
                if (c == '\\' && inString) { i++; continue; }
                if (c == '"') { inString = !inString; continue; }
                if (inString) continue;
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0) { invBraceEnd = i; break; }
                }
            }
            Assert.Greater(invBraceEnd, invBraceStart, "Could not locate closing brace for 'Inventory' object.");

            string invBlock = json.Substring(invBraceStart, invBraceEnd - invBraceStart + 1);
            invBlock = AppendObjectToJsonArray(invBlock, "Stacks", stackJsonObject);
            invBlock = AppendObjectToJsonArray(invBlock, "GridPlacements", placementJsonObject);

            return json.Substring(0, invBraceStart) + invBlock + json.Substring(invBraceEnd + 1);
        }

        private static string AppendObjectToJsonArray(string objectJson, string arrayFieldName, string elementJson)
        {
            string token = "\"" + arrayFieldName + "\"";
            int keyIdx = objectJson.IndexOf(token, StringComparison.Ordinal);
            Assert.GreaterOrEqual(keyIdx, 0, $"Expected array '{arrayFieldName}' inside Inventory JSON.");

            int arrStart = objectJson.IndexOf('[', keyIdx + token.Length);
            Assert.Greater(arrStart, keyIdx);

            int depth = 0;
            int arrEnd = -1;
            bool inString = false;
            for (int i = arrStart; i < objectJson.Length; i++)
            {
                char c = objectJson[i];
                if (c == '\\' && inString) { i++; continue; }
                if (c == '"') { inString = !inString; continue; }
                if (inString) continue;
                if (c == '[') depth++;
                else if (c == ']')
                {
                    depth--;
                    if (depth == 0) { arrEnd = i; break; }
                }
            }
            Assert.Greater(arrEnd, arrStart, $"Could not locate end of array '{arrayFieldName}'.");

            string inside = objectJson.Substring(arrStart + 1, arrEnd - arrStart - 1);
            string insertion = string.IsNullOrWhiteSpace(inside)
                ? "\n" + elementJson + "\n"
                : ",\n" + elementJson + "\n";

            return objectJson.Substring(0, arrEnd) + insertion + objectJson.Substring(arrEnd);
        }

        [Test]
        public void FreshSession_StarterPetsInOwnedPetIds_ZeroInBagStacks_ZeroWeightFromPets()
        {
            var session = new GameSession();
            Assert.IsNotNull(session.PlayerSquad);
            Assert.Greater(session.PlayerSquad.Count, 0);

            var hero = session.PlayerSquad[0];
            Assert.AreEqual("pet_partoralemao", hero.EquippedPetId);

            Assert.AreEqual(3, session.Inventory.OwnedPetIds.Count);
            for (int i = 0; i < StarterStoredPetIds.Length; i++)
            {
                string petId = StarterStoredPetIds[i];
                Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(petId), $"Starter pet '{petId}' must be in OwnedPetIds.");
                Assert.AreEqual(1, session.Inventory.GetCount(petId), $"GetCount('{petId}') must be 1.");
            }

            AssertZeroPetsInBag(session.Inventory);
            Assert.AreEqual(session.Inventory.Stacks.Count, session.Inventory.GridPlacements.Count);
            Assert.AreEqual(ComputeExpectedBagWeight(session.Inventory), session.Inventory.CurrentWeight, 0.001f);
        }

        [Test]
        public void LegacySaveJson_MigratesBagPetsToOwnedPetIds_AndPreservesVoluntaryUnequip()
        {
            var repo = new LocalJsonSaveRepository("__memory__");
            var source = new GameSession();
            float expectedBagWeight = ComputeExpectedBagWeight(source.Inventory);

            // Simulate a pre-migration save where pet_pug & pet_t1_coruja_polen resided in the bag instead of OwnedPetIds.
            source.Inventory.OwnedPetIds.RemoveAll(id => string.Equals(id, "pet_pug", StringComparison.OrdinalIgnoreCase));

            string json = repo.SerializeToJson(source);
            json = InjectLegacyPetIntoInventoryJson(
                json,
                "{\"ItemId\":\"pet_t1_coruja_polen\",\"Quality\":0,\"Quantity\":1}",
                "{\"PlacementId\":\"legacy_coruja\",\"ItemId\":\"pet_t1_coruja_polen\",\"Quality\":0,\"Quantity\":1,\"GridX\":8,\"GridY\":7,\"Width\":2,\"Height\":1}");
            json = InjectLegacyPetIntoInventoryJson(
                json,
                "{\"ItemId\":\"pet_pug\",\"Quality\":0,\"Quantity\":1}",
                "{\"PlacementId\":\"legacy_pug\",\"ItemId\":\"pet_pug\",\"Quality\":0,\"Quantity\":1,\"GridX\":6,\"GridY\":7,\"Width\":2,\"Height\":1}");

            var loaded = new GameSession();
            repo.DeserializeFromJson(loaded, json);

            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_t1_coruja_polen"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_spacesgip"));
            AssertZeroPetsInBag(loaded.Inventory);
            Assert.AreEqual(loaded.Inventory.Stacks.Count, loaded.Inventory.GridPlacements.Count);
            Assert.AreEqual(expectedBagWeight, loaded.Inventory.CurrentWeight, 0.001f);

            var hero = loaded.PlayerSquad[0];
            Assert.AreEqual("pet_partoralemao", hero.EquippedPetId);

            var unequip = loaded.UnequipUnitSlot(hero.UnitId, EquipmentSlot.Pet);
            Assert.IsTrue(unequip.Ok, unequip.Message);
            Assert.IsTrue(string.IsNullOrEmpty(hero.EquippedPetId));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_partoralemao"));

            loaded.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(hero.EquippedPetId),
                "Voluntary pet unequip must be preserved when EnsureProtagonistStarterGear runs.");
        }

        [Test]
        public void SaveAndReload_PreservesAllOwnedPets_AndNewGameResetsCleanly()
        {
            var repo = new LocalJsonSaveRepository("__memory__");
            var source = new GameSession();
            string[] extraPets =
            {
                "pet_t1_besouro_bit",
                "pet_t2_drone_gaivota",
                "pet_t4_fenix_postal",
                "pet_t6_borboleta_anu"
            };

            for (int i = 0; i < extraPets.Length; i++)
                Assert.IsTrue(source.Inventory.AddItem(extraPets[i], 1));

            Assert.AreEqual(StarterStoredPetIds.Length + extraPets.Length, source.Inventory.OwnedPetIds.Count);
            AssertZeroPetsInBag(source.Inventory);

            string json = repo.SerializeToJson(source);
            var reloaded = new GameSession();
            repo.DeserializeFromJson(reloaded, json);

            Assert.AreEqual(StarterStoredPetIds.Length + extraPets.Length, reloaded.Inventory.OwnedPetIds.Count);
            for (int i = 0; i < StarterStoredPetIds.Length; i++)
                Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount(StarterStoredPetIds[i]));
            for (int i = 0; i < extraPets.Length; i++)
                Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount(extraPets[i]));
            AssertZeroPetsInBag(reloaded.Inventory);

            reloaded.ResetCampaignIdentityForNewGame();

            Assert.AreEqual("pet_partoralemao", reloaded.PlayerSquad[0].EquippedPetId);
            Assert.AreEqual(StarterStoredPetIds.Length, reloaded.Inventory.OwnedPetIds.Count);
            for (int i = 0; i < StarterStoredPetIds.Length; i++)
                Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount(StarterStoredPetIds[i]));
            for (int i = 0; i < extraPets.Length; i++)
                Assert.AreEqual(0, reloaded.Inventory.GetOwnedPetCount(extraPets[i]));
            AssertZeroPetsInBag(reloaded.Inventory);
        }

        [Test]
        public void DepartingHero_ReturnsEquippedPetToOwnedPetIds_EvenWhenBagIsFull()
        {
            var session = new GameSession();
            const string companionId = "seasonal_pet_return_test";
            const string companionPetId = "pet_t3_golem_basalto";

            var companion = new CombatUnitState
            {
                UnitId = companionId,
                Name = "Aliado Temporário",
                IsPlayerTeam = true,
                IsSeasonalEventMember = true,
                BaseMaxHp = 150,
                CurrentHp = 150,
                EquippedPetId = companionPetId
            };
            session.PlayerSquad.Add(companion);

            // Lock bag capacity & weight so a regular bag insertion would fail.
            session.Inventory.MaxSlots = session.Inventory.Stacks.Count;
            session.Inventory.MaxWeight = 0f;
            int stacksBefore = session.Inventory.Stacks.Count;
            int placementsBefore = session.Inventory.GridPlacements.Count;
            int overflowBefore = session.Inventory.OverflowMailbox.Count;

            bool left = session.LeaveSeasonalCompanionByUnitId(companionId);
            Assert.IsTrue(left, "Seasonal companion should leave the squad cleanly.");
            Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(companionPetId),
                "Departing hero's equipped pet must return to OwnedPetIds even when bag is full.");
            Assert.AreEqual(stacksBefore, session.Inventory.Stacks.Count);
            Assert.AreEqual(placementsBefore, session.Inventory.GridPlacements.Count);
            Assert.AreEqual(overflowBefore, session.Inventory.OverflowMailbox.Count);
            AssertZeroPetsInBag(session.Inventory);
        }
    }
}
