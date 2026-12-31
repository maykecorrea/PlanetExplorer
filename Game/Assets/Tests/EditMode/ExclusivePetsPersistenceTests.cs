using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Story;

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

        private static int CountOverflowItems(InventorySystem inv, string itemId)
        {
            if (inv?.OverflowMailbox == null || string.IsNullOrWhiteSpace(itemId)) return 0;
            string cleanId = itemId.Trim();
            int total = 0;
            for (int i = 0; i < inv.OverflowMailbox.Count; i++)
            {
                var st = inv.OverflowMailbox[i];
                if (st == null || st.Quantity <= 0 || string.IsNullOrWhiteSpace(st.ItemId)) continue;
                if (string.Equals(st.ItemId.Trim(), cleanId, StringComparison.OrdinalIgnoreCase))
                    total += st.Quantity;
            }
            return total;
        }

        private static float ComputeExpectedBagWeight(InventorySystem inv)
        {
            double total = 0d;
            for (int i = 0; i < inv.Stacks.Count; i++)
            {
                var s = inv.Stacks[i];
                if (s == null || s.Quantity <= 0) continue;
                var def = ItemCatalog.Get(s.ItemId) ?? ItemCatalog.Get((s.ItemId ?? string.Empty).Trim().ToLowerInvariant());
                if (def != null && (HistoricalItemRules.IsPet(def) || HistoricalItemRules.IsHistorical(def) || InventorySystem.IsFarmItem(def))) continue;
                double unitW = def != null ? Math.Max(0d, (double)def.Weight) : 0.25d;
                total += unitW * (long)s.Quantity;
            }
            return (float)Math.Round(total, 2);
        }

        private static string TransformInventoryJsonBlock(string json, Func<string, string> transform)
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
            invBlock = transform(invBlock);
            return json.Substring(0, invBraceStart) + invBlock + json.Substring(invBraceEnd + 1);
        }

        private static string InjectLegacyPetIntoInventoryJson(
            string json,
            string stackJsonObject,
            string placementJsonObject)
        {
            return TransformInventoryJsonBlock(json, invBlock =>
            {
                invBlock = AppendObjectToJsonArray(invBlock, "Stacks", stackJsonObject);
                invBlock = AppendObjectToJsonArray(invBlock, "GridPlacements", placementJsonObject);
                return invBlock;
            });
        }

        private static string InjectElementIntoInventoryArray(string json, string arrayFieldName, string elementJson)
        {
            return TransformInventoryJsonBlock(json, invBlock =>
                AppendObjectToJsonArray(invBlock, arrayFieldName, elementJson));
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

        private static bool InvokeHasAnyPetOwnedInSession(GameSession session)
        {
            MethodInfo mi = typeof(GameSession).GetMethod(
                "HasAnyPetOwnedInSession",
                BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(mi, "Expected GameSession.HasAnyPetOwnedInSession method.");
            return (bool)mi.Invoke(session, null);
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

        [Test]
        public void DepartingSeasonalCompanion_WithSocketedPetAndGear_NormalBag_ReturnsPetGemsAndGearCleanly()
        {
            var session = new GameSession();
            const string companionId = "seasonal_socketed_normal_bag";
            const string petId = "pet_t4_fenix_postal";
            const string armorId = "arm_t3_exoplaca_quantica";

            var companion = new CombatUnitState
            {
                UnitId = companionId,
                Name = "Fenix Sazonal",
                IsPlayerTeam = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = "evt_normal_bag",
                Level = 80,
                BaseMaxHp = 220,
                CurrentHp = 220
            };
            session.PlayerSquad.Add(companion);

            Assert.IsTrue(session.Inventory.AddItem(petId, 1));
            Assert.IsTrue(session.Inventory.AddItem(armorId, 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_rubi_t4", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_safira_t3", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_esmeralda_t5", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_diamante_t3", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_ametista_t3", 1));

            Assert.IsTrue(EquipmentManager.EquipItem(companion, petId, session.Inventory, out string eqPetMsg), eqPetMsg);
            Assert.IsTrue(EquipmentManager.EquipItem(companion, armorId, session.Inventory, out string eqArmMsg), eqArmMsg);

            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 0, "gem_rubi_t4", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 1, "gem_safira_t3", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 2, "gem_esmeralda_t5", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Armor, 0, "gem_diamante_t3", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Armor, 1, "gem_ametista_t3", session.Inventory).Success);
            Assert.AreEqual(5, companion.SocketedGems.Count);

            bool left = session.LeaveSeasonalCompanionByUnitId(companionId);
            Assert.IsTrue(left, "Seasonal companion should leave cleanly with normal bag space.");
            Assert.IsNull(session.FindRosterUnit(companionId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedPetId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedArmorId));
            Assert.AreEqual(0, companion.SocketedGems.Count);

            Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(petId));
            Assert.AreEqual(1, session.Inventory.GetCount(armorId));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_rubi_t4"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_safira_t3"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_esmeralda_t5"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_diamante_t3"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_ametista_t3"));
            Assert.AreEqual(0, session.Inventory.OverflowMailbox.Count);
            AssertZeroPetsInBag(session.Inventory);
        }

        [Test]
        public void DepartingSeasonalCompanion_WithSocketedT6PetAndGear_FullZeroSlotBag_PreservesAllGemsAndPet()
        {
            var session = new GameSession();
            const string companionId = "seasonal_socketed_full_bag";
            const string petId = "pet_t6_borboleta_anu";
            const string armorId = "arm_t4_manto_solar_anu";

            var companion = new CombatUnitState
            {
                UnitId = companionId,
                Name = "Guardiao Soberano",
                IsPlayerTeam = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = "evt_full_bag",
                Level = 85,
                BaseMaxHp = 320,
                CurrentHp = 320
            };
            session.PlayerSquad.Add(companion);

            Assert.IsTrue(session.Inventory.AddItem(petId, 1));
            Assert.IsTrue(session.Inventory.AddItem(armorId, 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_rubi_t5", 2));
            Assert.IsTrue(session.Inventory.AddItem("gem_opala_t6", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_ametista_t5", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_esmeralda_t4", 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_diamante_t4", 2));
            Assert.IsTrue(session.Inventory.AddItem("gem_safira_t4", 1));

            Assert.IsTrue(EquipmentManager.EquipItem(companion, petId, session.Inventory, out string eqPetMsg), eqPetMsg);
            Assert.IsTrue(EquipmentManager.EquipItem(companion, armorId, session.Inventory, out string eqArmMsg), eqArmMsg);

            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 0, "gem_rubi_t5", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 1, "gem_rubi_t5", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 2, "gem_opala_t6", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 3, "gem_ametista_t5", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Pet, 4, "gem_esmeralda_t4", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Armor, 0, "gem_diamante_t4", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Armor, 1, "gem_diamante_t4", session.Inventory).Success);
            Assert.IsTrue(GemSocketRules.TrySocket(companion, EquipmentSlot.Armor, 2, "gem_safira_t4", session.Inventory).Success);
            Assert.AreEqual(8, companion.SocketedGems.Count);

            // Force a 100% full zero-slot, zero-weight regular backpack.
            session.Inventory.Stacks.Clear();
            session.Inventory.GridPlacements.Clear();
            session.Inventory.OverflowMailbox.Clear();
            session.Inventory.MaxSlots = 0;
            session.Inventory.MaxWeight = 0f;

            bool left = session.LeaveSeasonalCompanionByUnitId(companionId);
            Assert.IsTrue(left, "Seasonal companion should leave cleanly even when bag is MaxSlots=0, MaxWeight=0.");
            Assert.IsNull(session.FindRosterUnit(companionId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedPetId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedArmorId));
            Assert.AreEqual(0, companion.SocketedGems.Count);

            Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(petId),
                "Socketed T6 pet must return directly to OwnedPetIds even on a 0-slot/0-weight bag.");
            Assert.AreEqual(0, session.Inventory.Stacks.Count);
            Assert.AreEqual(0, session.Inventory.GridPlacements.Count);
            Assert.AreEqual(0f, session.Inventory.CurrentWeight, 0.0001f);

            Assert.AreEqual(2, CountOverflowItems(session.Inventory, "gem_rubi_t5"));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_opala_t6"));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_ametista_t5"));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_esmeralda_t4"));
            Assert.AreEqual(2, CountOverflowItems(session.Inventory, "gem_diamante_t4"));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_safira_t4"));
            AssertZeroPetsInBag(session.Inventory);
        }

        [Test]
        public void DepartingReserveSeasonalCanonicalAlly_WithDestinyCrystalAndSocketedT2Pet_FullBag_RoutesCrystalAndGemsSafely()
        {
            var session = new GameSession();
            const string companionId = "party_kael_seasonal_test";
            const string eventId = "evt_reserve_crystal_pet";
            const string canonicalPetId = "pet_t2_drone_gaivota";
            const string crystalId = "crystal_02_chama_solar";

            Assert.IsTrue(session.Inventory.AddItem(crystalId, 1));
            Assert.IsTrue(session.Inventory.AddItem("gem_safira_t2", 1));

            var reserveAlly = new CombatUnitState
            {
                UnitId = companionId,
                Name = "Kael (Sazonal)",
                IsPlayerTeam = true,
                IsCanonicalAlly = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = eventId,
                Level = 30,
                BaseMaxHp = 180,
                CurrentHp = 180,
                EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                EquippedPetId = " PET_T2_DRONE_GAIVOTA "
            };
            session.ReserveSquad.Add(reserveAlly);

            Assert.IsTrue(GemSocketRules.TrySocket(reserveAlly, EquipmentSlot.Weapon, 101, crystalId, session.Inventory).Success);
            Assert.IsTrue(session.Inventory.RemoveItem("gem_safira_t2", 1));
            reserveAlly.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 0,
                GemItemId = "gem_safira_t2",
                HostItemId = canonicalPetId
            });

            session.Inventory.Stacks.Clear();
            session.Inventory.GridPlacements.Clear();
            session.Inventory.OverflowMailbox.Clear();
            session.Inventory.MaxSlots = 0;
            session.Inventory.MaxWeight = 0f;
            int swordCountBefore = session.Inventory.GetCount(DestinyCrystalGems.SwordOfDestinyItemId);

            int removed = session.LeaveSeasonalEventCompanions(eventId);
            Assert.AreEqual(1, removed);
            Assert.AreEqual(0, session.ReserveSquad.Count);
            Assert.IsTrue(string.IsNullOrEmpty(reserveAlly.EquippedPetId));
            Assert.IsTrue(string.IsNullOrEmpty(reserveAlly.EquippedWeaponId));
            Assert.AreEqual(0, reserveAlly.SocketedGems.Count);

            Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(canonicalPetId),
                "Non-canonical EquippedPetId on departing ally must return canonicalized to OwnedPetIds.");
            Assert.AreEqual(1, session.Inventory.GetHistoricalCount(crystalId),
                "Socketed Destiny Crystal must return cleanly to HistoricalStacks without loss.");
            Assert.AreEqual(0, CountOverflowItems(session.Inventory, crystalId),
                "Historical Destiny Crystal must not duplicate into OverflowMailbox.");
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_safira_t2"),
                "Socketed pet gem must preserve in OverflowMailbox when bag has 0 slots and 0 weight.");
            Assert.AreEqual(swordCountBefore, session.Inventory.GetCount(DestinyCrystalGems.SwordOfDestinyItemId),
                "Canonical borrowed Sword of Destiny must not duplicate into Inventory.");
            AssertZeroPetsInBag(session.Inventory);
        }

        [Test]
        public void LegacySaveJson_NonCanonicalCasingAcrossAllContainers_MigratesZeroBagAndSkipsStarterOverwrite()
        {
            var repo = new LocalJsonSaveRepository("__memory__");
            var source = new GameSession();
            source.PlayerSquad[0].EquippedPetId = "";
            source.Inventory.OwnedPetIds.Clear();
            source.Inventory.Stacks.Clear();
            source.Inventory.GridPlacements.Clear();
            source.Inventory.OverflowMailbox.Clear();

            string json = repo.SerializeToJson(source);
            // Lockstep legacy entries with non-canonical casing/padding
            json = InjectLegacyPetIntoInventoryJson(
                json,
                "{\"ItemId\":\"PET_PUG\",\"Quality\":0,\"Quantity\":1}",
                "{\"PlacementId\":\"leg_pug_upper\",\"ItemId\":\"PET_PUG\",\"Quality\":0,\"Quantity\":1,\"GridX\":0,\"GridY\":0,\"Width\":2,\"Height\":1}");
            json = InjectLegacyPetIntoInventoryJson(
                json,
                "{\"ItemId\":\" pet_spacesgip \",\"Quality\":0,\"Quantity\":1}",
                "{\"PlacementId\":\"leg_spacesgip_pad\",\"ItemId\":\" pet_spacesgip \",\"Quality\":0,\"Quantity\":1,\"GridX\":2,\"GridY\":0,\"Width\":2,\"Height\":1}");
            // Non-lockstep orphan GridPlacement with non-canonical casing/padding
            json = InjectElementIntoInventoryArray(
                json,
                "GridPlacements",
                "{\"PlacementId\":\"leg_orphan_fenix\",\"ItemId\":\" PET_T4_FENIX_POSTAL \",\"Quality\":0,\"Quantity\":1,\"GridX\":4,\"GridY\":0,\"Width\":2,\"Height\":1}");
            // OverflowMailbox legacy pets (including whitespace & qty > 1)
            json = InjectElementIntoInventoryArray(
                json,
                "OverflowMailbox",
                "{\"ItemId\":\" pet_roundrover \",\"Quality\":0,\"Quantity\":1}");
            json = InjectElementIntoInventoryArray(
                json,
                "OverflowMailbox",
                "{\"ItemId\":\"PET_T2_DRONE_GAIVOTA\",\"Quality\":0,\"Quantity\":2}");
            // Pre-existing non-canonical entry in OwnedPetIds
            json = InjectElementIntoInventoryArray(json, "OwnedPetIds", "\"PET_T3_GOLEM_BASALTO\"");

            var loaded = new GameSession();
            repo.DeserializeFromJson(loaded, json);

            Assert.AreEqual(0, loaded.Inventory.Stacks.Count);
            Assert.AreEqual(0, loaded.Inventory.GridPlacements.Count);
            Assert.AreEqual(0, loaded.Inventory.OverflowMailbox.Count);
            Assert.AreEqual(0f, loaded.Inventory.CurrentWeight, 0.0001f);
            Assert.AreEqual(0, loaded.Inventory.UsedGridCells);

            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_spacesgip"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_t3_golem_basalto"));
            Assert.AreEqual(1, loaded.Inventory.GetOwnedPetCount("pet_t4_fenix_postal"));
            Assert.AreEqual(2, loaded.Inventory.GetOwnedPetCount("pet_t2_drone_gaivota"));
            Assert.AreEqual(0, loaded.Inventory.GetOwnedPetCount("pet_partoralemao"),
                "Starter pet must not be duplicated when non-canonical pets exist.");
            Assert.IsTrue(string.IsNullOrEmpty(loaded.PlayerSquad[0].EquippedPetId),
                "EnsureProtagonistStarterGear during DeserializeFromJson must not overwrite empty hero pet slot when non-canonical pets exist.");

            loaded.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(loaded.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(0, loaded.Inventory.GetOwnedPetCount("pet_partoralemao"));
            AssertZeroPetsInBag(loaded.Inventory);

            // Also verify mixed save with regular non-pet items keeps regular lockstep and exact regular weight.
            var mixedSource = new GameSession();
            mixedSource.PlayerSquad[0].EquippedPetId = "";
            mixedSource.Inventory.OwnedPetIds.Clear();
            mixedSource.Inventory.Stacks.Clear();
            mixedSource.Inventory.GridPlacements.Clear();
            mixedSource.Inventory.OverflowMailbox.Clear();
            Assert.IsTrue(mixedSource.Inventory.AddItem("pot_heal", 3));
            float expectedRegularWeight = ComputeExpectedBagWeight(mixedSource.Inventory);

            string mixedJson = repo.SerializeToJson(mixedSource);
            mixedJson = InjectLegacyPetIntoInventoryJson(
                mixedJson,
                "{\"ItemId\":\"PET_PUG\",\"Quality\":0,\"Quantity\":1}",
                "{\"PlacementId\":\"mix_pug\",\"ItemId\":\"PET_PUG\",\"Quality\":0,\"Quantity\":1,\"GridX\":5,\"GridY\":5,\"Width\":2,\"Height\":1}");
            mixedJson = InjectElementIntoInventoryArray(
                mixedJson,
                "OverflowMailbox",
                "{\"ItemId\":\" pet_roundrover \",\"Quality\":0,\"Quantity\":1}");
            mixedJson = InjectElementIntoInventoryArray(mixedJson, "OwnedPetIds", "\"PET_T3_GOLEM_BASALTO\"");

            var mixedLoaded = new GameSession();
            repo.DeserializeFromJson(mixedLoaded, mixedJson);

            Assert.AreEqual(1, mixedLoaded.Inventory.Stacks.Count);
            Assert.AreEqual("pot_heal", mixedLoaded.Inventory.Stacks[0].ItemId);
            Assert.AreEqual(3, mixedLoaded.Inventory.Stacks[0].Quantity);
            Assert.AreEqual(1, mixedLoaded.Inventory.GridPlacements.Count);
            Assert.AreEqual(0, mixedLoaded.Inventory.OverflowMailbox.Count);
            Assert.AreEqual(expectedRegularWeight, mixedLoaded.Inventory.CurrentWeight, 0.001f);
            Assert.AreEqual(1, mixedLoaded.Inventory.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, mixedLoaded.Inventory.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, mixedLoaded.Inventory.GetOwnedPetCount("pet_t3_golem_basalto"));
            Assert.IsTrue(string.IsNullOrEmpty(mixedLoaded.PlayerSquad[0].EquippedPetId));
            AssertZeroPetsInBag(mixedLoaded.Inventory);
        }

        [Test]
        public void HasAnyPetOwnedInSession_RecognizesAllNonCanonicalSources_AndIgnoresUnknownOrEmptyIds()
        {
            GameSession CreateClearedPetSession()
            {
                var s = new GameSession();
                s.PlayerSquad[0].EquippedPetId = "";
                s.Inventory.OwnedPetIds.Clear();
                s.Inventory.Stacks.Clear();
                s.Inventory.GridPlacements.Clear();
                s.Inventory.OverflowMailbox.Clear();
                return s;
            }

            // 1. Empty session -> false
            var emptySession = CreateClearedPetSession();
            Assert.IsFalse(InvokeHasAnyPetOwnedInSession(emptySession));

            // 2. Non-canonical in OwnedPetIds
            var sOwned = CreateClearedPetSession();
            sOwned.Inventory.OwnedPetIds.Add("PET_PUG");
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sOwned));
            sOwned.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sOwned.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(0, sOwned.Inventory.GetOwnedPetCount("pet_partoralemao"));

            // 3. Non-canonical in Stacks
            var sStacks = CreateClearedPetSession();
            sStacks.Inventory.Stacks.Add(new ItemStack { ItemId = " pet_roundrover ", Quality = ItemQuality.Normal, Quantity = 1 });
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sStacks));
            sStacks.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sStacks.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(1, sStacks.Inventory.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(0, sStacks.Inventory.GetOwnedPetCount("pet_partoralemao"));

            // 4. Non-canonical in GridPlacements
            var sGrid = CreateClearedPetSession();
            sGrid.Inventory.GridPlacements.Add(new InventoryGridPlacement
            {
                PlacementId = "grid_only_pet",
                ItemId = "PET_T3_GOLEM_BASALTO",
                Quality = ItemQuality.Normal,
                Quantity = 1,
                GridX = 0,
                GridY = 0,
                Width = 2,
                Height = 1
            });
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sGrid));
            sGrid.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sGrid.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(1, sGrid.Inventory.GetOwnedPetCount("pet_t3_golem_basalto"));

            // 5. Non-canonical in OverflowMailbox
            var sOverflow = CreateClearedPetSession();
            sOverflow.Inventory.OverflowMailbox.Add(new ItemStack { ItemId = " pet_t2_drone_gaivota ", Quality = ItemQuality.Normal, Quantity = 1 });
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sOverflow));
            sOverflow.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sOverflow.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(1, sOverflow.Inventory.GetOwnedPetCount("pet_t2_drone_gaivota"));

            // 6. Equipped on PlayerSquad ally or ReserveSquad unit
            var sActiveAlly = CreateClearedPetSession();
            sActiveAlly.PlayerSquad[1].EquippedPetId = " PET_SPACESGIP ";
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sActiveAlly));
            sActiveAlly.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sActiveAlly.PlayerSquad[0].EquippedPetId));

            var sReserve = CreateClearedPetSession();
            sReserve.ReserveSquad.Add(new CombatUnitState
            {
                UnitId = "reserve_pet_owner",
                Name = "Reserva",
                IsPlayerTeam = true,
                EquippedPetId = "PET_T6_HERDEIRO_DRACONIS"
            });
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sReserve));
            sReserve.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sReserve.PlayerSquad[0].EquippedPetId));

            // 7. Unknown/corrupt/zero-qty entries must NOT falsely suppress starter pet healing
            var sInvalid = CreateClearedPetSession();
            sInvalid.Inventory.OwnedPetIds.Add("");
            sInvalid.Inventory.OwnedPetIds.Add("   ");
            sInvalid.Inventory.OwnedPetIds.Add("PET_T3_DRAGAO_ANAO"); // Not registered in ItemCatalog
            sInvalid.Inventory.Stacks.Add(new ItemStack { ItemId = "PET_PUG", Quantity = 0 });
            sInvalid.Inventory.OverflowMailbox.Add(new ItemStack { ItemId = "pet_roundrover", Quantity = 0 });
            Assert.IsFalse(InvokeHasAnyPetOwnedInSession(sInvalid));
            Assert.AreEqual(0, sInvalid.Inventory.GetDistinctOwnedPetIds().Count);
            sInvalid.EnsureProtagonistStarterGear();
            Assert.AreEqual("pet_partoralemao", sInvalid.PlayerSquad[0].EquippedPetId);
        }

        [Test]
        public void SaveAndReload_ZeroSlotBag_StarterExpandedDuplicates_PlayerAndReserveEquipped_AndHeroPetSocketedGems()
        {
            var repo = new LocalJsonSaveRepository("__memory__");
            var source = new GameSession();
            var hero = source.PlayerSquad[0];
            var activeAlly = source.PlayerSquad[1];
            hero.Level = 85;

            const string heroPetId = "pet_t6_borboleta_anu";
            const string activeAllyPetId = "pet_t4_fenix_postal";
            const string reservePetId = "pet_t3_golem_basalto";
            const string reserveUnitId = "clone_reserve_roundtrip";

            string[] heroPetGems =
            {
                "gem_rubi_t5",
                "gem_safira_t4",
                "gem_esmeralda_t5",
                "gem_diamante_t6",
                "gem_opala_t6"
            };

            for (int i = 0; i < heroPetGems.Length; i++)
                Assert.IsTrue(source.Inventory.AddItem(heroPetGems[i], 1));
            Assert.IsTrue(source.Inventory.AddItem(heroPetId, 1));

            Assert.IsTrue(source.EquipUnitItem(hero.UnitId, heroPetId).Ok);
            for (int i = 0; i < heroPetGems.Length; i++)
            {
                var sockRes = GemSocketRules.TrySocket(hero, EquipmentSlot.Pet, i, heroPetGems[i], source.Inventory);
                Assert.IsTrue(sockRes.Success, $"Failed socketing {heroPetGems[i]} at slot {i}: {sockRes.Code}");
            }

            // Clear all regular non-pet items and lock bag to strictly 0 slots and 0 max weight.
            source.Inventory.Stacks.Clear();
            source.Inventory.GridPlacements.Clear();
            source.Inventory.OverflowMailbox.Clear();
            source.Inventory.MaxSlots = 0;
            source.Inventory.MaxWeight = 0f;

            // Add starter + expanded pets (including duplicate copies) onto the zero-slot/zero-weight bag.
            Assert.IsTrue(source.Inventory.AddItem("pet_partoralemao", 1)); // +1 already unequipped from hero swap => 2
            Assert.IsTrue(source.Inventory.AddItem("pet_pug", 1));          // +1 starter => 2
            Assert.IsTrue(source.Inventory.AddItem("pet_t1_besouro_bit", 2));
            Assert.IsTrue(source.Inventory.AddItem("pet_t2_drone_gaivota", 2));
            Assert.IsTrue(source.Inventory.AddItem(reservePetId, 2));       // 1 equipped on Reserve + 1 spare
            Assert.IsTrue(source.Inventory.AddItem(activeAllyPetId, 2));    // 1 equipped on PlayerSquad[1] + 1 spare
            Assert.IsTrue(source.Inventory.AddItem("pet_t5_mantis_eclipse", 1));
            Assert.IsTrue(source.Inventory.AddItem(heroPetId, 1));          // 1 equipped on Hero + 1 spare
            Assert.IsTrue(source.Inventory.AddItem("pet_t6_herdeiro_draconis", 1));

            Assert.IsTrue(source.EquipUnitItem(activeAlly.UnitId, activeAllyPetId).Ok);

            var reserveAlly = new CombatUnitState
            {
                UnitId = reserveUnitId,
                Name = "Clone Reserva",
                IsPlayerTeam = true,
                Level = 50,
                BaseMaxHp = 160,
                CurrentHp = 160,
                BaseMaxMp = 60,
                CurrentMp = 60
            };
            source.ReserveSquad.Add(reserveAlly);
            Assert.IsTrue(source.EquipUnitItem(reserveUnitId, reservePetId).Ok);

            Assert.AreEqual(0, source.Inventory.Stacks.Count);
            Assert.AreEqual(0, source.Inventory.GridPlacements.Count);
            Assert.AreEqual(0, source.Inventory.OverflowMailbox.Count);
            Assert.AreEqual(0, source.Inventory.UsedGridCells);
            Assert.AreEqual(0f, source.Inventory.CurrentWeight, 0.0001f);
            Assert.AreEqual(15, source.Inventory.OwnedPetIds.Count);

            int expectedAtk = hero.EffectiveAtk;
            int expectedMag = hero.EffectiveMag;
            int expectedMaxHp = hero.MaxHp;
            int expectedSpd = hero.EffectiveSpeed;
            float expectedCrit = hero.BonusCritChance;

            string json = repo.SerializeToJson(source);
            var reloaded = new GameSession();
            repo.DeserializeFromJson(reloaded, json);

            Assert.AreEqual(0, reloaded.Inventory.MaxSlots, "Zero-slot bag MaxSlots=0 must round-trip cleanly.");
            Assert.AreEqual(0, reloaded.Inventory.Stacks.Count);
            Assert.AreEqual(0, reloaded.Inventory.GridPlacements.Count);
            Assert.AreEqual(0, reloaded.Inventory.OverflowMailbox.Count);
            Assert.AreEqual(0, reloaded.Inventory.UsedGridCells);
            Assert.AreEqual(0f, reloaded.Inventory.CurrentWeight, 0.0001f);
            AssertZeroPetsInBag(reloaded.Inventory);

            Assert.AreEqual(15, reloaded.Inventory.OwnedPetIds.Count);
            Assert.AreEqual(2, reloaded.Inventory.GetOwnedPetCount("pet_partoralemao"));
            Assert.AreEqual(2, reloaded.Inventory.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount("pet_roundrover"));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount("pet_spacesgip"));
            Assert.AreEqual(2, reloaded.Inventory.GetOwnedPetCount("pet_t1_besouro_bit"));
            Assert.AreEqual(2, reloaded.Inventory.GetOwnedPetCount("pet_t2_drone_gaivota"));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount(reservePetId));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount(activeAllyPetId));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount("pet_t5_mantis_eclipse"));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount(heroPetId));
            Assert.AreEqual(1, reloaded.Inventory.GetOwnedPetCount("pet_t6_herdeiro_draconis"));

            var reloadedHero = reloaded.PlayerSquad[0];
            var reloadedActiveAlly = reloaded.FindRosterUnit(activeAlly.UnitId);
            var reloadedReserveAlly = reloaded.ReserveSquad.Find(u => u != null && string.Equals(u.UnitId, reserveUnitId, StringComparison.OrdinalIgnoreCase));
            Assert.IsNotNull(reloadedActiveAlly);
            Assert.IsNotNull(reloadedReserveAlly);

            Assert.AreEqual(heroPetId, reloadedHero.EquippedPetId);
            Assert.AreEqual(activeAllyPetId, reloadedActiveAlly.EquippedPetId);
            Assert.AreEqual(reservePetId, reloadedReserveAlly.EquippedPetId);

            Assert.AreEqual(5, GemSocketManager.CountSocketedGems(reloadedHero, EquipmentSlot.Pet));
            for (int i = 0; i < heroPetGems.Length; i++)
            {
                string socketedGem = GemSocketManager.GetSocketedGemId(reloadedHero, EquipmentSlot.Pet, i);
                Assert.AreEqual(heroPetGems[i], socketedGem, $"Expected gem '{heroPetGems[i]}' preserved at Pet socket {i}.");
                var entry = reloadedHero.SocketedGems.Find(e => e != null && e.Slot == EquipmentSlot.Pet && e.SocketIndex == i);
                Assert.IsNotNull(entry);
                Assert.AreEqual(heroPetId, entry.HostItemId);
                Assert.IsTrue(GemSocketRules.IsEntryActive(reloadedHero, entry));
            }

            Assert.AreEqual(expectedAtk, reloadedHero.EffectiveAtk);
            Assert.AreEqual(expectedMag, reloadedHero.EffectiveMag);
            Assert.AreEqual(expectedMaxHp, reloadedHero.MaxHp);
            Assert.AreEqual(expectedSpd, reloadedHero.EffectiveSpeed);
            Assert.AreEqual(expectedCrit, reloadedHero.BonusCritChance, 0.0001f);

            // On zero-slot bag, unequipping a gemmed pet must fail transactionally without losing pet or gems.
            var blockedUnequip = reloaded.UnequipUnitSlot(reloadedHero.UnitId, EquipmentSlot.Pet);
            Assert.IsFalse(blockedUnequip.Ok, "Unequipping a gemmed pet with MaxSlots=0 must fail transactionally.");
            Assert.AreEqual(heroPetId, reloadedHero.EquippedPetId);
            Assert.AreEqual(5, GemSocketManager.CountSocketedGems(reloadedHero, EquipmentSlot.Pet));

            // Restoring bag slots allows unequipping pet to OwnedPetIds and returning all 5 gems to Stacks.
            reloaded.Inventory.MaxSlots = 10;
            var okUnequip = reloaded.UnequipUnitSlot(reloadedHero.UnitId, EquipmentSlot.Pet);
            Assert.IsTrue(okUnequip.Ok, okUnequip.Message);
            Assert.IsTrue(string.IsNullOrEmpty(reloadedHero.EquippedPetId));
            Assert.AreEqual(2, reloaded.Inventory.GetOwnedPetCount(heroPetId));
            for (int i = 0; i < heroPetGems.Length; i++)
                Assert.AreEqual(1, reloaded.Inventory.GetCount(heroPetGems[i]));
        }

        private static GameSession CreateClearedPetSession(bool configuredAvatar = false)
        {
            var s = new GameSession();
            if (configuredAvatar)
            {
                s.RestoreAvatarCustomization(new AvatarCustomizationData
                {
                    IsConfigured = true,
                    BodyPresetId = AvatarCustomizationData.DefaultBodyPresetMale,
                    DisplayName = "Orion",
                    ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro
                });
            }
            s.PlayerSquad[0].EquippedPetId = "";
            for (int i = 1; i < s.PlayerSquad.Count; i++)
            {
                if (s.PlayerSquad[i] != null)
                    s.PlayerSquad[i].EquippedPetId = null;
            }
            s.ReserveSquad.Clear();
            s.Inventory.OwnedPetIds.Clear();
            s.Inventory.Stacks.Clear();
            s.Inventory.GridPlacements.Clear();
            s.Inventory.OverflowMailbox.Clear();
            return s;
        }

        [Test]
        public void HasAnyPetOwnedInSession_IgnoresCorruptAndNonPetEquippedPetIds_OnPlayerAndReserveSquads_SoStarterPetIsGranted()
        {
            string[] invalidIds =
            {
                "PET_INEXISTENTE",
                " PET_INEXISTENTE ",
                "sword_iron",
                "eq_sword_iron",
                "pot_heal",
                "   "
            };

            // 1. Corrupt/non-pet EquippedPetId on PlayerSquad ally must NOT block starter pet grant.
            for (int i = 0; i < invalidIds.Length; i++)
            {
                string badId = invalidIds[i];
                var sActive = CreateClearedPetSession(configuredAvatar: false);
                sActive.PlayerSquad[1].EquippedPetId = badId;

                Assert.IsFalse(InvokeHasAnyPetOwnedInSession(sActive),
                    $"PlayerSquad corrupt/non-pet EquippedPetId '{badId}' must not count as an owned pet.");
                sActive.EnsureProtagonistStarterGear();
                Assert.AreEqual(GameSession.StarterPetItemId, sActive.PlayerSquad[0].EquippedPetId,
                    $"EnsureProtagonistStarterGear must grant starter pet when PlayerSquad ally holds '{badId}'.");
            }

            // 2. Corrupt/non-pet EquippedPetId on ReserveSquad unit must NOT block starter pet grant.
            for (int i = 0; i < invalidIds.Length; i++)
            {
                string badId = invalidIds[i];
                var sReserve = CreateClearedPetSession(configuredAvatar: false);
                sReserve.ReserveSquad.Add(new CombatUnitState
                {
                    UnitId = "reserve_corrupt_" + i,
                    Name = "Reserva Corrompida",
                    IsPlayerTeam = true,
                    EquippedPetId = badId
                });

                Assert.IsFalse(InvokeHasAnyPetOwnedInSession(sReserve),
                    $"ReserveSquad corrupt/non-pet EquippedPetId '{badId}' must not count as an owned pet.");
                sReserve.EnsureProtagonistStarterGear();
                Assert.AreEqual(GameSession.StarterPetItemId, sReserve.PlayerSquad[0].EquippedPetId,
                    $"EnsureProtagonistStarterGear must grant starter pet when ReserveSquad unit holds '{badId}'.");
            }

            // 3. Combined corrupt IDs across PlayerSquad, ReserveSquad, and OwnedPetIds on configured Avatar path.
            var sAvatar = CreateClearedPetSession(configuredAvatar: true);
            sAvatar.PlayerSquad[1].EquippedPetId = "PET_INEXISTENTE";
            sAvatar.ReserveSquad.Add(new CombatUnitState
            {
                UnitId = "reserve_sword_iron",
                Name = "Reserva Espada",
                IsPlayerTeam = true,
                EquippedPetId = "sword_iron"
            });
            sAvatar.ReserveSquad.Add(new CombatUnitState
            {
                UnitId = "reserve_eq_sword_iron",
                Name = "Reserva Catalogada",
                IsPlayerTeam = true,
                EquippedPetId = "eq_sword_iron"
            });
            sAvatar.Inventory.OwnedPetIds.Add("PET_INEXISTENTE");
            sAvatar.Inventory.OwnedPetIds.Add("sword_iron");

            Assert.IsFalse(InvokeHasAnyPetOwnedInSession(sAvatar));
            sAvatar.EnsureProtagonistStarterGear();
            Assert.AreEqual(GameSession.StarterPetItemId, sAvatar.PlayerSquad[0].EquippedPetId,
                "Configured Avatar must receive starter pet when squad/reserve/collection only hold corrupt/non-pet IDs.");

            // 4. Save/reload round-trip with corrupt PlayerSquad/ReserveSquad EquippedPetIds heals starter pet on load.
            var repo = new LocalJsonSaveRepository("__memory__");
            var corruptSaveSource = CreateClearedPetSession(configuredAvatar: false);
            corruptSaveSource.PlayerSquad[1].EquippedPetId = "PET_INEXISTENTE";
            corruptSaveSource.ReserveSquad.Add(new CombatUnitState
            {
                UnitId = "reserve_save_corrupt",
                Name = "Reserva Save",
                IsPlayerTeam = true,
                EquippedPetId = "sword_iron"
            });
            string corruptJson = repo.SerializeToJson(corruptSaveSource);
            var reloaded = new GameSession();
            repo.DeserializeFromJson(reloaded, corruptJson);
            Assert.AreEqual(GameSession.StarterPetItemId, reloaded.PlayerSquad[0].EquippedPetId,
                "Save reload with corrupt PlayerSquad/ReserveSquad pet IDs must heal protagonist starter pet.");

            // 5. Valid padded pet IDs on PlayerSquad or ReserveSquad MUST count as owned and avoid duplicate starter grant.
            var sValidActive = CreateClearedPetSession(configuredAvatar: false);
            sValidActive.PlayerSquad[1].EquippedPetId = " PET_PUG ";
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sValidActive));
            sValidActive.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sValidActive.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(0, sValidActive.Inventory.GetOwnedPetCount(GameSession.StarterPetItemId));

            var sValidReserve = CreateClearedPetSession(configuredAvatar: true);
            sValidReserve.ReserveSquad.Add(new CombatUnitState
            {
                UnitId = "reserve_valid_padded",
                Name = "Reserva Valida",
                IsPlayerTeam = true,
                EquippedPetId = " pet_roundrover "
            });
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sValidReserve));
            sValidReserve.EnsureProtagonistStarterGear();
            Assert.IsTrue(string.IsNullOrEmpty(sValidReserve.PlayerSquad[0].EquippedPetId));
            Assert.AreEqual(0, sValidReserve.Inventory.GetOwnedPetCount(GameSession.StarterPetItemId));
        }

        [Test]
        public void EnsureProtagonistStarterGear_HealsWhitespaceOrCorruptEquippedPetId_WhenNoPetOwned_AndPreservesValidPaddedPetId()
        {
            string[] corruptHeroPetIds =
            {
                "   ",
                "\t ",
                "PET_INEXISTENTE",
                " PET_INEXISTENTE ",
                "sword_iron",
                "eq_sword_iron"
            };

            // 1. Canonical protagonist: heals whitespace-only and corrupt uncataloged/non-pet IDs when !HasAnyPetOwnedInSession().
            for (int i = 0; i < corruptHeroPetIds.Length; i++)
            {
                string raw = corruptHeroPetIds[i];
                var s = CreateClearedPetSession(configuredAvatar: false);
                s.PlayerSquad[0].EquippedPetId = raw;

                Assert.IsFalse(InvokeHasAnyPetOwnedInSession(s));
                s.EnsureProtagonistStarterGear();
                Assert.AreEqual(GameSession.StarterPetItemId, s.PlayerSquad[0].EquippedPetId,
                    $"Canonical protagonist EquippedPetId '{raw}' must heal to starter pet when no pet is owned.");
            }

            // 2. Configured Avatar protagonist: heals whitespace-only and corrupt uncataloged/non-pet IDs when !HasAnyPetOwnedInSession().
            for (int i = 0; i < corruptHeroPetIds.Length; i++)
            {
                string raw = corruptHeroPetIds[i];
                var s = CreateClearedPetSession(configuredAvatar: true);
                s.PlayerSquad[0].EquippedPetId = raw;

                Assert.IsFalse(InvokeHasAnyPetOwnedInSession(s));
                s.EnsureProtagonistStarterGear();
                Assert.AreEqual(GameSession.StarterPetItemId, s.PlayerSquad[0].EquippedPetId,
                    $"Avatar protagonist EquippedPetId '{raw}' must heal to starter pet when no pet is owned.");
            }

            // 3. Valid padded pet ID (" PET_PUG ") MUST be preserved on both canonical and Avatar paths.
            var sCanonicalPadded = CreateClearedPetSession(configuredAvatar: false);
            sCanonicalPadded.PlayerSquad[0].EquippedPetId = " PET_PUG ";
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sCanonicalPadded),
                "Valid padded EquippedPetId ' PET_PUG ' on protagonist must satisfy HasAnyPetOwnedInSession.");
            sCanonicalPadded.EnsureProtagonistStarterGear();
            Assert.AreEqual(" PET_PUG ", sCanonicalPadded.PlayerSquad[0].EquippedPetId,
                "Canonical EnsureProtagonistStarterGear must preserve valid padded pet ID ' PET_PUG '.");
            Assert.AreEqual(0, sCanonicalPadded.Inventory.GetOwnedPetCount(GameSession.StarterPetItemId));

            var sAvatarPadded = CreateClearedPetSession(configuredAvatar: true);
            sAvatarPadded.PlayerSquad[0].EquippedPetId = " PET_PUG ";
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sAvatarPadded));
            sAvatarPadded.EnsureProtagonistStarterGear();
            Assert.AreEqual(" PET_PUG ", sAvatarPadded.PlayerSquad[0].EquippedPetId,
                "Avatar EnsureProtagonistStarterGear must preserve valid padded pet ID ' PET_PUG '.");
            Assert.AreEqual(0, sAvatarPadded.Inventory.GetOwnedPetCount(GameSession.StarterPetItemId));

            // 4. When HasAnyPetOwnedInSession() is true (another pet already owned), EnsureProtagonistStarterGear must NOT grant duplicate starter.
            var sWithOtherPet = CreateClearedPetSession(configuredAvatar: false);
            sWithOtherPet.PlayerSquad[0].EquippedPetId = "   ";
            sWithOtherPet.Inventory.OwnedPetIds.Add("pet_roundrover");
            Assert.IsTrue(InvokeHasAnyPetOwnedInSession(sWithOtherPet));
            sWithOtherPet.EnsureProtagonistStarterGear();
            Assert.AreEqual("   ", sWithOtherPet.PlayerSquad[0].EquippedPetId);
            Assert.AreEqual(0, sWithOtherPet.Inventory.GetOwnedPetCount(GameSession.StarterPetItemId));

            // 5. Save/reload round-trip heals whitespace/corrupt protagonist EquippedPetId and preserves valid padded " PET_PUG ".
            var repo = new LocalJsonSaveRepository("__memory__");

            var sWsSave = CreateClearedPetSession(configuredAvatar: true);
            sWsSave.PlayerSquad[0].EquippedPetId = "   ";
            var reloadedWs = new GameSession();
            repo.DeserializeFromJson(reloadedWs, repo.SerializeToJson(sWsSave));
            Assert.AreEqual(GameSession.StarterPetItemId, reloadedWs.PlayerSquad[0].EquippedPetId);

            var sCorruptSave = CreateClearedPetSession(configuredAvatar: false);
            sCorruptSave.PlayerSquad[0].EquippedPetId = "PET_INEXISTENTE";
            var reloadedCorrupt = new GameSession();
            repo.DeserializeFromJson(reloadedCorrupt, repo.SerializeToJson(sCorruptSave));
            Assert.AreEqual(GameSession.StarterPetItemId, reloadedCorrupt.PlayerSquad[0].EquippedPetId);

            var sPaddedSave = CreateClearedPetSession(configuredAvatar: true);
            sPaddedSave.PlayerSquad[0].EquippedPetId = " PET_PUG ";
            var reloadedPadded = new GameSession();
            repo.DeserializeFromJson(reloadedPadded, repo.SerializeToJson(sPaddedSave));
            Assert.AreEqual(" PET_PUG ", reloadedPadded.PlayerSquad[0].EquippedPetId);
            Assert.AreEqual(0, reloadedPadded.Inventory.GetOwnedPetCount(GameSession.StarterPetItemId));
        }

        [Test]
        public void ReturnNonRelicGearToInventoryBeforeLeaving_NormalBag_RecoversPaddedDestinyCrystalsAndPetGems()
        {
            // Note: DestinyCrystalCatalog defines crystal_01_materia..crystal_07_polaridade (crystal_bravura is uncataloged).
            var session = new GameSession();
            const string companionId = "seasonal_normal_padded_crystals_pet_gems";
            const string canonicalPetId = "pet_t4_fenix_postal";
            const string crystal1 = "crystal_01_materia";
            const string crystal2 = "crystal_02_chama_solar";
            const string crystal3 = "crystal_03_cinetico";

            var companion = new CombatUnitState
            {
                UnitId = companionId,
                Name = "Kael (Normal Bag)",
                IsPlayerTeam = true,
                IsCanonicalAlly = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = "evt_normal_padded_crystals",
                Level = 80,
                BaseMaxHp = 260,
                CurrentHp = 260,
                EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                EquippedPetId = " PET_T4_FENIX_POSTAL "
            };
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 100,
                GemItemId = " " + crystal1 + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 101,
                GemItemId = " " + crystal2.ToUpperInvariant() + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 102,
                GemItemId = " " + crystal3 + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 0,
                GemItemId = " gem_rubi_t4 ",
                HostItemId = canonicalPetId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 1,
                GemItemId = " GEM_SAFIRA_T3 ",
                HostItemId = canonicalPetId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 2,
                GemItemId = "gem_esmeralda_t5",
                HostItemId = canonicalPetId
            });
            // Uncataloged corrupt entry alongside valid items must not block recovery.
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 103,
                GemItemId = " crystal_bravura ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });

            session.PlayerSquad.Add(companion);
            int swordCountBefore = session.Inventory.GetCount(DestinyCrystalGems.SwordOfDestinyItemId);

            bool left = session.LeaveSeasonalCompanionByUnitId(companionId);
            Assert.IsTrue(left, "Departing companion should leave cleanly on normal bag.");
            Assert.IsNull(session.FindRosterUnit(companionId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedPetId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedWeaponId));
            Assert.AreEqual(0, companion.SocketedGems.Count);

            Assert.AreEqual(1, session.Inventory.GetHistoricalCount(crystal1));
            Assert.AreEqual(1, session.Inventory.GetHistoricalCount(crystal2));
            Assert.AreEqual(1, session.Inventory.GetHistoricalCount(crystal3));
            Assert.AreEqual(0, CountOverflowItems(session.Inventory, crystal1));
            Assert.AreEqual(0, CountOverflowItems(session.Inventory, crystal2));
            Assert.AreEqual(0, CountOverflowItems(session.Inventory, crystal3));
            Assert.IsNull(DestinyCrystalCatalog.GetById("crystal_bravura"));
            Assert.AreEqual(0, session.Inventory.GetHistoricalCount("crystal_bravura"));

            Assert.AreEqual(1, session.Inventory.GetCount("gem_rubi_t4"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_safira_t3"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_esmeralda_t5"));
            Assert.AreEqual(0, session.Inventory.OverflowMailbox.Count,
                "All valid Pet gems and Destiny Crystals must fit cleanly without overflowing on a normal bag.");
            Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(canonicalPetId));
            Assert.AreEqual(swordCountBefore, session.Inventory.GetCount(DestinyCrystalGems.SwordOfDestinyItemId),
                "Canonical ally borrowed Sword of Destiny must not duplicate into inventory.");
            AssertZeroPetsInBag(session.Inventory);
        }

        [Test]
        public void ReturnNonRelicGearToInventoryBeforeLeaving_FullZeroSlotBag_RecoversPaddedDestinyCrystalsAndPetGemsWithCleanFallback()
        {
            // Subcase A: 0-slot, 0-weight bag with BOTH padded Destiny Crystals AND EquipmentSlot.Pet gems.
            var session = new GameSession();
            const string companionId = "reserve_full_bag_padded_crystals_pet_gems";
            const string eventId = "evt_full_bag_padded_crystals";
            const string canonicalPetId = "pet_t6_borboleta_anu";
            const string crystal1 = "crystal_01_materia";
            const string crystal5 = "crystal_05_futuro";

            var companion = new CombatUnitState
            {
                UnitId = companionId,
                Name = "Aelira (Full Bag)",
                IsPlayerTeam = true,
                IsCanonicalAlly = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = eventId,
                Level = 85,
                BaseMaxHp = 320,
                CurrentHp = 320,
                EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                EquippedPetId = " PET_T6_BORBOLETA_ANU "
            };
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 100,
                GemItemId = " " + crystal1 + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 104,
                GemItemId = " " + crystal5.ToUpperInvariant() + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 0,
                GemItemId = " gem_rubi_t5 ",
                HostItemId = canonicalPetId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 1,
                GemItemId = " GEM_OPALA_T6 ",
                HostItemId = canonicalPetId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 2,
                GemItemId = "gem_ametista_t5",
                HostItemId = canonicalPetId
            });
            companion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 105,
                GemItemId = " crystal_bravura ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });

            session.ReserveSquad.Add(companion);
            session.Inventory.Stacks.Clear();
            session.Inventory.GridPlacements.Clear();
            session.Inventory.OverflowMailbox.Clear();
            session.Inventory.MaxSlots = 0;
            session.Inventory.MaxWeight = 0f;
            int swordCountBefore = session.Inventory.GetCount(DestinyCrystalGems.SwordOfDestinyItemId);

            int removed = session.LeaveSeasonalEventCompanions(eventId);
            Assert.AreEqual(1, removed);
            Assert.AreEqual(0, session.ReserveSquad.Count);
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedPetId));
            Assert.IsTrue(string.IsNullOrEmpty(companion.EquippedWeaponId));
            Assert.AreEqual(0, companion.SocketedGems.Count);

            Assert.AreEqual(1, session.Inventory.GetHistoricalCount(crystal1));
            Assert.AreEqual(1, session.Inventory.GetHistoricalCount(crystal5));
            Assert.AreEqual(0, CountOverflowItems(session.Inventory, crystal1));
            Assert.AreEqual(0, CountOverflowItems(session.Inventory, crystal5));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_rubi_t5"));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_opala_t6"));
            Assert.AreEqual(1, CountOverflowItems(session.Inventory, "gem_ametista_t5"));
            Assert.AreEqual(0, session.Inventory.Stacks.Count);
            Assert.AreEqual(0, session.Inventory.GridPlacements.Count);
            Assert.AreEqual(0f, session.Inventory.CurrentWeight, 0.0001f);
            Assert.AreEqual(1, session.Inventory.GetOwnedPetCount(canonicalPetId));
            Assert.AreEqual(swordCountBefore, session.Inventory.GetCount(DestinyCrystalGems.SwordOfDestinyItemId));
            AssertZeroPetsInBag(session.Inventory);

            // Expanding bag space claims all fallback overflowed Pet gems back into Stacks with zero loss.
            session.Inventory.MaxSlots = 10;
            session.Inventory.MaxWeight = 20f;
            int claimed = session.Inventory.TryClaimOverflowMailbox();
            Assert.AreEqual(3, claimed);
            Assert.AreEqual(0, session.Inventory.OverflowMailbox.Count);
            Assert.AreEqual(1, session.Inventory.GetCount("gem_rubi_t5"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_opala_t6"));
            Assert.AreEqual(1, session.Inventory.GetCount("gem_ametista_t5"));

            // Subcase B: 0-slot, 0-weight bag with ONLY padded Destiny Crystals and unsocketed Pet (direct zero-space return, zero overflow).
            var crystalOnlySession = new GameSession();
            const string crystalOnlyUnitId = "seasonal_full_bag_crystals_only";
            const string crystal4 = "crystal_04_passado";
            const string crystal6 = "crystal_06_vida";
            int pugBefore = crystalOnlySession.Inventory.GetOwnedPetCount("pet_pug");

            var crystalOnlyCompanion = new CombatUnitState
            {
                UnitId = crystalOnlyUnitId,
                Name = "Kael (Crystals Only)",
                IsPlayerTeam = true,
                IsCanonicalAlly = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = "evt_crystals_only",
                EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                EquippedPetId = " PET_PUG "
            };
            crystalOnlyCompanion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 103,
                GemItemId = " " + crystal4 + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            crystalOnlyCompanion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 105,
                GemItemId = " " + crystal6.ToUpperInvariant() + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            crystalOnlySession.PlayerSquad.Add(crystalOnlyCompanion);
            crystalOnlySession.Inventory.Stacks.Clear();
            crystalOnlySession.Inventory.GridPlacements.Clear();
            crystalOnlySession.Inventory.OverflowMailbox.Clear();
            crystalOnlySession.Inventory.MaxSlots = 0;
            crystalOnlySession.Inventory.MaxWeight = 0f;

            Assert.IsTrue(crystalOnlySession.LeaveSeasonalCompanionByUnitId(crystalOnlyUnitId));
            Assert.AreEqual(1, crystalOnlySession.Inventory.GetHistoricalCount(crystal4));
            Assert.AreEqual(1, crystalOnlySession.Inventory.GetHistoricalCount(crystal6));
            Assert.AreEqual(0, crystalOnlySession.Inventory.OverflowMailbox.Count,
                "Destiny Crystals alone on a 0-slot bag must route directly to HistoricalStacks without touching OverflowMailbox.");
            Assert.AreEqual(0, crystalOnlySession.Inventory.Stacks.Count);
            Assert.AreEqual(pugBefore + 1, crystalOnlySession.Inventory.GetOwnedPetCount("pet_pug"));
            Assert.AreEqual(0, crystalOnlyCompanion.SocketedGems.Count);
            AssertZeroPetsInBag(crystalOnlySession.Inventory);

            // Subcase C: Partial bag capacity (MaxSlots=1) routes crystal to HistoricalStacks, 1st gem to Stacks, 2nd gem to OverflowMailbox.
            var partialSession = new GameSession();
            const string partialUnitId = "seasonal_partial_slot_gems";
            const string crystal7 = "crystal_07_polaridade";
            var partialCompanion = new CombatUnitState
            {
                UnitId = partialUnitId,
                Name = "Aliada Parcial",
                IsPlayerTeam = true,
                IsCanonicalAlly = true,
                IsSeasonalEventMember = true,
                SeasonalEventId = "evt_partial_slot",
                Level = 45,
                EquippedWeaponId = DestinyCrystalGems.SwordOfDestinyItemId,
                EquippedPetId = " PET_T3_GOLEM_BASALTO "
            };
            partialCompanion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Weapon,
                SocketIndex = 106,
                GemItemId = " " + crystal7 + " ",
                HostItemId = DestinyCrystalGems.SwordOfDestinyItemId
            });
            partialCompanion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 0,
                GemItemId = " gem_rubi_t2 ",
                HostItemId = "pet_t3_golem_basalto"
            });
            partialCompanion.SocketedGems.Add(new EquippedGemSocketEntry
            {
                Slot = EquipmentSlot.Pet,
                SocketIndex = 1,
                GemItemId = " gem_safira_t2 ",
                HostItemId = "pet_t3_golem_basalto"
            });
            partialSession.PlayerSquad.Add(partialCompanion);
            partialSession.Inventory.Stacks.Clear();
            partialSession.Inventory.GridPlacements.Clear();
            partialSession.Inventory.OverflowMailbox.Clear();
            partialSession.Inventory.MaxSlots = 1;
            partialSession.Inventory.MaxWeight = 10f;

            Assert.IsTrue(partialSession.LeaveSeasonalCompanionByUnitId(partialUnitId));
            Assert.AreEqual(1, partialSession.Inventory.GetHistoricalCount(crystal7));
            Assert.AreEqual(1, partialSession.Inventory.Stacks.Count);
            Assert.AreEqual(1, partialSession.Inventory.GetCount("gem_rubi_t2"));
            Assert.AreEqual(1, partialSession.Inventory.OverflowMailbox.Count);
            Assert.AreEqual(1, CountOverflowItems(partialSession.Inventory, "gem_safira_t2"));
            Assert.AreEqual(1, partialSession.Inventory.GetOwnedPetCount("pet_t3_golem_basalto"));
            Assert.AreEqual(0, partialCompanion.SocketedGems.Count);
            AssertZeroPetsInBag(partialSession.Inventory);
        }
    }
}
