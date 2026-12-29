using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoDirectShopPersistenceTests
    {
        [Test]
        public void CompletedNpcFirstConversationIds_FreshMarkDuplicateCaseAndBlank()
        {
            var session = new GameSession();
            const string rawKey = "  Npc_Apothecary_Alchemist_NW ";
            const string trimmedKey = "Npc_Apothecary_Alchemist_NW";
            const string lowerKey = "npc_apothecary_alchemist_nw";
            const string upperKey = "NPC_APOTHECARY_ALCHEMIST_NW";

            Assert.IsNotNull(session.CompletedNpcFirstConversationIds);
            Assert.AreEqual(0, session.CompletedNpcFirstConversationIds.Count);
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(null));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(string.Empty));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation("   \t "));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(trimmedKey));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(lowerKey));

            int stateChangedCount = 0;
            session.OnStateChanged += () => stateChangedCount++;

            Assert.IsFalse(session.MarkNpcFirstConversationCompleted(null));
            Assert.IsFalse(session.MarkNpcFirstConversationCompleted(string.Empty));
            Assert.IsFalse(session.MarkNpcFirstConversationCompleted("   \t "));
            Assert.AreEqual(0, stateChangedCount);
            Assert.AreEqual(0, session.CompletedNpcFirstConversationIds.Count);

            Assert.IsTrue(session.MarkNpcFirstConversationCompleted(rawKey));
            Assert.AreEqual(1, stateChangedCount);
            Assert.AreEqual(1, session.CompletedNpcFirstConversationIds.Count);

            string stored = null;
            foreach (string id in session.CompletedNpcFirstConversationIds)
                stored = id;
            Assert.AreEqual(trimmedKey, stored, "Stored NPC first-conversation ID must be trimmed.");

            Assert.IsTrue(session.HasCompletedNpcFirstConversation(trimmedKey));
            Assert.IsTrue(session.HasCompletedNpcFirstConversation("  " + lowerKey + "  "));
            Assert.IsTrue(session.HasCompletedNpcFirstConversation(upperKey));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation("Npc_GrandEmporium_Merchant_SE"));

            Assert.IsFalse(session.MarkNpcFirstConversationCompleted(rawKey));
            Assert.IsFalse(session.MarkNpcFirstConversationCompleted(trimmedKey));
            Assert.IsFalse(session.MarkNpcFirstConversationCompleted(lowerKey));
            Assert.IsFalse(session.MarkNpcFirstConversationCompleted("  " + upperKey + " "));
            Assert.AreEqual(1, stateChangedCount);
            Assert.AreEqual(1, session.CompletedNpcFirstConversationIds.Count);
        }

        [Test]
        public void CompletedNpcFirstConversationIds_SaveLoadRoundTrip_DedupesAndPreserves()
        {
            var repo = new LocalJsonSaveRepository("__memory__");
            var source = new GameSession();

            string forgeKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_ImperialForge_Smith_W");
            string apothecaryKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_Apothecary_Alchemist_NW");
            string emporiumKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_GrandEmporium_Merchant_SE");
            string uncompletedKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_QuantumBank_Teller_NE");

            // Seed unsorted, padded, case-variant duplicates and blanks directly to verify SerializeToJson normalization.
            source.CompletedNpcFirstConversationIds.Add("  " + forgeKey.ToUpperInvariant() + " ");
            source.CompletedNpcFirstConversationIds.Add(forgeKey);
            source.CompletedNpcFirstConversationIds.Add(emporiumKey);
            source.CompletedNpcFirstConversationIds.Add("  " + apothecaryKey + "\t");
            source.CompletedNpcFirstConversationIds.Add("   ");
            source.CompletedNpcFirstConversationIds.Add(string.Empty);

            string json = repo.SerializeToJson(source);
            StringAssert.Contains("\"Version\": 8", json);

            List<string> serializedIds = ExtractJsonStringArray(json, "CompletedNpcFirstConversationIds");
            Assert.AreEqual(3, serializedIds.Count, "Serialized CompletedNpcFirstConversationIds must dedupe case variants and drop blanks.");
            Assert.IsTrue(StringComparer.OrdinalIgnoreCase.Equals(apothecaryKey, serializedIds[0]));
            Assert.IsTrue(StringComparer.OrdinalIgnoreCase.Equals(emporiumKey, serializedIds[1]));
            Assert.IsTrue(StringComparer.OrdinalIgnoreCase.Equals(forgeKey, serializedIds[2]));
            for (int i = 0; i < serializedIds.Count; i++)
                Assert.AreEqual(serializedIds[i].Trim(), serializedIds[i], "Serialized NPC IDs must be trimmed.");
            Assert.Less(StringComparer.OrdinalIgnoreCase.Compare(serializedIds[0], serializedIds[1]), 0);
            Assert.Less(StringComparer.OrdinalIgnoreCase.Compare(serializedIds[1], serializedIds[2]), 0);

            var cleanTarget = new GameSession();
            repo.DeserializeFromJson(cleanTarget, json);
            Assert.AreEqual(3, cleanTarget.CompletedNpcFirstConversationIds.Count);
            Assert.IsTrue(cleanTarget.HasCompletedNpcFirstConversation(apothecaryKey));
            Assert.IsTrue(cleanTarget.HasCompletedNpcFirstConversation(apothecaryKey.ToUpperInvariant()));
            Assert.IsTrue(cleanTarget.HasCompletedNpcFirstConversation(emporiumKey));
            Assert.IsTrue(cleanTarget.HasCompletedNpcFirstConversation("  " + forgeKey.ToUpperInvariant() + " "));
            Assert.IsFalse(cleanTarget.HasCompletedNpcFirstConversation(uncompletedKey));

            var dirtyTarget = new GameSession();
            Assert.IsTrue(dirtyTarget.MarkNpcFirstConversationCompleted("aurea_nexo:stale_npc_old"));
            Assert.IsTrue(dirtyTarget.MarkNpcFirstConversationCompleted(uncompletedKey));
            Assert.AreEqual(2, dirtyTarget.CompletedNpcFirstConversationIds.Count);

            repo.DeserializeFromJson(dirtyTarget, json);
            Assert.AreEqual(3, dirtyTarget.CompletedNpcFirstConversationIds.Count);
            Assert.IsTrue(dirtyTarget.HasCompletedNpcFirstConversation(apothecaryKey));
            Assert.IsTrue(dirtyTarget.HasCompletedNpcFirstConversation(emporiumKey));
            Assert.IsTrue(dirtyTarget.HasCompletedNpcFirstConversation(forgeKey));
            Assert.IsFalse(dirtyTarget.HasCompletedNpcFirstConversation("aurea_nexo:stale_npc_old"));
            Assert.IsFalse(dirtyTarget.HasCompletedNpcFirstConversation(uncompletedKey));
        }

        [Test]
        public void CompletedNpcFirstConversationIds_LegacyV6Json_ClearsDirtySession()
        {
            var repo = new LocalJsonSaveRepository("__memory__");
            var source = new GameSession();
            string apothecaryKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_Apothecary_Alchemist_NW");
            string forgeKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_ImperialForge_Smith_W");

            Assert.IsTrue(source.MarkNpcFirstConversationCompleted(apothecaryKey));
            string v8Json = repo.SerializeToJson(source);
            StringAssert.Contains("\"CompletedNpcFirstConversationIds\"", v8Json);

            string v6Json = Regex.Replace(v8Json, "\"Version\"\\s*:\\s*\\d+", "\"Version\": 6");
            v6Json = StripJsonField(v6Json, "CompletedNpcFirstConversationIds");
            StringAssert.Contains("\"Version\": 6", v6Json);
            StringAssert.DoesNotContain("\"CompletedNpcFirstConversationIds\"", v6Json);
            StringAssert.DoesNotContain(apothecaryKey, v6Json);

            var dirtySession = new GameSession();
            Assert.IsTrue(dirtySession.MarkNpcFirstConversationCompleted(apothecaryKey));
            Assert.IsTrue(dirtySession.MarkNpcFirstConversationCompleted(forgeKey));
            Assert.AreEqual(2, dirtySession.CompletedNpcFirstConversationIds.Count);

            Assert.DoesNotThrow(() => repo.DeserializeFromJson(dirtySession, v6Json));
            Assert.IsNotNull(dirtySession.CompletedNpcFirstConversationIds);
            Assert.AreEqual(0, dirtySession.CompletedNpcFirstConversationIds.Count);
            Assert.IsFalse(dirtySession.HasCompletedNpcFirstConversation(apothecaryKey));
            Assert.IsFalse(dirtySession.HasCompletedNpcFirstConversation(forgeKey));
        }

        [Test]
        public void CompletedNpcFirstConversationIds_ResetCampaignIdentityForNewGame_Clears()
        {
            var session = new GameSession();
            string apothecaryKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_Apothecary_Alchemist_NW");
            string docksKey = AureaNexoShopCatalog.GetNpcFirstConversationKey("Npc_ImperialDocks_Kora_S");

            Assert.IsTrue(session.MarkNpcFirstConversationCompleted(apothecaryKey));
            Assert.IsTrue(session.MarkNpcFirstConversationCompleted(docksKey));
            Assert.AreEqual(2, session.CompletedNpcFirstConversationIds.Count);

            session.ResetCampaignIdentityForNewGame();

            Assert.IsNotNull(session.CompletedNpcFirstConversationIds);
            Assert.AreEqual(0, session.CompletedNpcFirstConversationIds.Count);
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(apothecaryKey));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(apothecaryKey.ToUpperInvariant()));
            Assert.IsFalse(session.HasCompletedNpcFirstConversation(docksKey));
        }

        private static List<string> ExtractJsonStringArray(string json, string fieldName)
        {
            var result = new List<string>();
            if (string.IsNullOrEmpty(json)) return result;

            string arrayPattern = "\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*\\[([\\s\\S]*?)\\]";
            var match = Regex.Match(json, arrayPattern);
            Assert.IsTrue(match.Success, $"Expected JSON array field '{fieldName}' to be present.");

            var itemMatches = Regex.Matches(match.Groups[1].Value, "\"((?:\\\\.|[^\"\\\\])*)\"");
            for (int i = 0; i < itemMatches.Count; i++)
                result.Add(itemMatches[i].Groups[1].Value);

            return result;
        }

        private static string StripJsonField(string json, string fieldName)
        {
            if (string.IsNullOrEmpty(json)) return json;
            string pattern = ",?\\s*\"" + Regex.Escape(fieldName) + "\"\\s*:\\s*(\\[[\\s\\S]*?\\]|\"[^\"]*\"|true|false|-?\\d+(?:\\.\\d+)?)";
            string stripped = Regex.Replace(json, pattern, string.Empty);
            stripped = Regex.Replace(stripped, "\\{\\s*,", "{");
            stripped = Regex.Replace(stripped, ",\\s*\\}", "}");
            return stripped;
        }
    }
}
