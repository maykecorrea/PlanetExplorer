using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Backend;
using PlanetDiscover.Core.Characters;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class UserTutorialOnceOnlyTests
    {
        [SetUp]
        public void SetUp()
        {
            UserTutorialRegistry.ResetForTests();
        }

        [TearDown]
        public void TearDown()
        {
            UserTutorialRegistry.ResetForTests();
        }

        [Test]
        public void AllNineTutorials_DefaultUnseen_MarkOnce_AndIsolateByAccountAndId()
        {
            UserTutorialId[] allIds = UserTutorialRegistry.AllIds;
            Assert.AreEqual(9, allIds.Length, "Expected exactly 9 registered user tutorials.");

            foreach (UserTutorialId id in allIds)
            {
                Assert.IsFalse(UserTutorialRegistry.HasSeen(id, "user_a"), $"Expected {id} unseen initially for user_a.");
                Assert.IsFalse(UserTutorialRegistry.HasSeen(id, "user_b"), $"Expected {id} unseen initially for user_b.");
            }

            var markedForA = new HashSet<UserTutorialId>();
            foreach (UserTutorialId id in allIds)
            {
                UserTutorialRegistry.MarkSeen(id, "user_a");
                UserTutorialRegistry.MarkSeen(id, "user_a");
                markedForA.Add(id);

                foreach (UserTutorialId candidate in allIds)
                {
                    bool expectedA = markedForA.Contains(candidate);
                    Assert.AreEqual(
                        expectedA,
                        UserTutorialRegistry.HasSeen(candidate, "user_a"),
                        $"After marking {id} for user_a, expected HasSeen({candidate}, user_a) == {expectedA}.");
                    Assert.IsFalse(
                        UserTutorialRegistry.HasSeen(candidate, "user_b"),
                        $"Marking {id} for user_a must never mark {candidate} for user_b.");
                }
            }
        }

        [Test]
        public void NormalizeAccountId_AndBuildPrefKey_ProduceStableSanitizedKeys()
        {
            Assert.AreEqual("default_acc", UserTutorialRegistry.NormalizeAccountId(null));
            Assert.AreEqual("default_acc", UserTutorialRegistry.NormalizeAccountId(""));
            Assert.AreEqual("default_acc", UserTutorialRegistry.NormalizeAccountId("   \t\r\n  "));

            string[] samples =
            {
                "  Alice.Smith+1@Example.Com  ",
                "User-One_42",
                "PLAYER #99 / BR:SP",
                "MiXeD__CaSe--01"
            };

            foreach (string raw in samples)
            {
                string normalized = UserTutorialRegistry.NormalizeAccountId(raw);
                Assert.IsNotEmpty(normalized);
                Assert.AreEqual(normalized, UserTutorialRegistry.NormalizeAccountId(raw), "Normalization must be deterministic.");
                foreach (char c in normalized)
                {
                    bool valid = (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '_' || c == '-';
                    Assert.IsTrue(valid, $"Unexpected character '{c}' in normalized account id '{normalized}'.");
                }
            }

            Assert.AreEqual("user-one_42", UserTutorialRegistry.NormalizeAccountId("User-One_42"));
            Assert.AreEqual("alice_smith_1_example_com", UserTutorialRegistry.NormalizeAccountId("  Alice.Smith+1@Example.Com  "));

            var keysForA = new HashSet<string>(StringComparer.Ordinal);
            foreach (UserTutorialId id in UserTutorialRegistry.AllIds)
            {
                string keyA = UserTutorialRegistry.BuildPrefKey("user_a", id);
                string keyAUpper = UserTutorialRegistry.BuildPrefKey("  USER_A ", id);
                string keyB = UserTutorialRegistry.BuildPrefKey("user_b", id);

                StringAssert.StartsWith(UserTutorialRegistry.PrefsKeyPrefix, keyA);
                Assert.AreEqual(keyA, keyAUpper, "Pref key must normalize case and surrounding whitespace.");
                Assert.AreNotEqual(keyA, keyB, $"Pref keys for user_a and user_b must differ for {id}.");
                Assert.IsTrue(keysForA.Add(keyA), $"Duplicate pref key detected for {id}: {keyA}");
            }

            Assert.AreEqual(9, keysForA.Count);
        }

        [Test]
        public void GameSession_MarkTutorialFinished_SurvivesNewGameHeroAndAvatarReset()
        {
            var session = new GameSession(7201)
            {
                ActiveAccountId = "acc_alpha"
            };

            session.MarkGameplayTutorialFinished(skipped: true);
            session.MarkTerraNovaRtsTutorialCompleted();

            Assert.IsTrue(session.Journey.GameplayTutorialFinished);
            Assert.IsTrue(session.Journey.GameplayTutorialSkipped);
            Assert.IsTrue(session.PlanetConquest.TerraNovaRtsTutorialCompleted);
            Assert.IsTrue(UserTutorialRegistry.HasSeen(UserTutorialId.GameplayIntro, "acc_alpha"));
            Assert.IsTrue(UserTutorialRegistry.HasSeen(UserTutorialId.TerraNovaRts, "acc_alpha"));
            Assert.IsFalse(UserTutorialRegistry.HasSeen(UserTutorialId.GameplayIntro, "acc_beta"));
            Assert.IsFalse(UserTutorialRegistry.HasSeen(UserTutorialId.TerraNovaRts, "acc_beta"));

            ActionResult heroResult = session.ConfigureNewGameHero("Nova", isFemale: true);
            Assert.IsTrue(heroResult.Ok, heroResult.Message);
            Assert.IsFalse(session.Journey.GameplayTutorialFinished, "New game hero reset must still reset per-save journey flag.");
            Assert.IsFalse(session.PlanetConquest.TerraNovaRtsTutorialCompleted, "New game hero reset must still reset per-save conquest flag.");
            Assert.IsTrue(UserTutorialRegistry.HasSeen(UserTutorialId.GameplayIntro, "acc_alpha"));
            Assert.IsTrue(UserTutorialRegistry.HasSeen(UserTutorialId.TerraNovaRts, "acc_alpha"));
            Assert.IsFalse(UserTutorialRegistry.HasSeen(UserTutorialId.GameplayIntro, "acc_beta"));
            Assert.IsFalse(UserTutorialRegistry.HasSeen(UserTutorialId.TerraNovaRts, "acc_beta"));

            session.MarkGameplayTutorialFinished(skipped: false);
            session.MarkTerraNovaRtsTutorialCompleted();
            Assert.IsTrue(session.Journey.GameplayTutorialFinished);
            Assert.IsTrue(session.PlanetConquest.TerraNovaRtsTutorialCompleted);

            var avatar = new AvatarCustomizationData
            {
                IsConfigured = true,
                BodyPresetId = "F02",
                GenderArchetype = AvatarGenderArchetype.Female,
                DisplayName = "Lyra",
                ArcanaClassId = AvatarCustomizationData.StarterClassSucateiro,
                CanonicalAllyId = AvatarCustomizationData.CanonicalAllyKael,
                PreferredSaveSlot = 1
            };
            ActionResult avatarResult = session.ConfigureNewGameAvatar(avatar);
            Assert.IsTrue(avatarResult.Ok, avatarResult.Message);
            Assert.IsFalse(session.Journey.GameplayTutorialFinished, "New game avatar reset must still reset per-save journey flag.");
            Assert.IsFalse(session.PlanetConquest.TerraNovaRtsTutorialCompleted, "New game avatar reset must still reset per-save conquest flag.");
            Assert.IsTrue(UserTutorialRegistry.HasSeen(UserTutorialId.GameplayIntro, "acc_alpha"));
            Assert.IsTrue(UserTutorialRegistry.HasSeen(UserTutorialId.TerraNovaRts, "acc_alpha"));
            Assert.IsFalse(UserTutorialRegistry.HasSeen(UserTutorialId.GameplayIntro, "acc_beta"));
            Assert.IsFalse(UserTutorialRegistry.HasSeen(UserTutorialId.TerraNovaRts, "acc_beta"));
        }

        [Test]
        public void GameSession_RestoreStates_PromoteLegacyFlagsIntoUserRegistry()
        {
            var session = new GameSession(7202)
            {
                ActiveAccountId = "legacy_user"
            };

            session.RestoreJourneyState(new PlayerJourneyProgressState
            {
                GameplayTutorialFinished = true,
                ShipDwarfWorkshopTutorialCompleted = true
            });
            session.RestoreChapter01TrilogyState(new Chapter01TrilogyProgressState
            {
                KoorDwarfShopTutorialCompleted = true,
                PartnerAiTutorialSeen = true
            });
            session.RestorePlanetConquestState(new PlanetConquestManager
            {
                TerraNovaRtsTutorialCompleted = true
            });

            UserTutorialId[] promoted =
            {
                UserTutorialId.GameplayIntro,
                UserTutorialId.ShipDwarfWorkshop,
                UserTutorialId.KoorDwarfShop,
                UserTutorialId.PartnerAi,
                UserTutorialId.TerraNovaRts
            };
            foreach (UserTutorialId id in promoted)
            {
                Assert.IsTrue(UserTutorialRegistry.HasSeen(id, "legacy_user"), $"Legacy flag for {id} must promote into legacy_user.");
                Assert.IsFalse(UserTutorialRegistry.HasSeen(id, "other_user"), $"Legacy flag for {id} must not leak into other_user.");
            }

            UserTutorialId[] untouched =
            {
                UserTutorialId.SpaceFlight,
                UserTutorialId.MotherShipPropulsion,
                UserTutorialId.LevelUpPoints,
                UserTutorialId.GlobalChat
            };
            foreach (UserTutorialId id in untouched)
            {
                Assert.IsFalse(UserTutorialRegistry.HasSeen(id, "legacy_user"), $"Unrelated tutorial {id} must remain unseen.");
            }
        }

        [Test]
        public void AllNineTutorials_WirePerUserPersistence_AndNeverResetOnReplay()
        {
            string persistence = ReadScript("Presentation/UI/UserTutorialPersistence.cs");
            StringAssert.Contains("PlayerPrefsUserTutorialStore", persistence);
            StringAssert.Contains("PD_Set_SpaceFlightTutorialSeen_v2", persistence);
            StringAssert.Contains("PD_HasSeenMotherShipPropulsionTutorial", persistence);
            StringAssert.Contains("pd_levelup_points_tutorial_seen_v1", persistence);
            StringAssert.Contains("pd_chat_tutorial_seen_v1", persistence);
            StringAssert.Contains("BeforeSceneLoad", persistence);

            string inputBindings = ReadScript("Presentation/Input/GameInputBindings.cs");
            StringAssert.Contains("UserTutorialPersistence.SetActiveAccount", inputBindings);

            string settingsManager = ReadScript("Presentation/GameSettingsManager.cs");
            StringAssert.Contains("UserTutorialPersistence", settingsManager);
            StringAssert.Contains("UserTutorialId.SpaceFlight", settingsManager);
            StringAssert.Contains("UserTutorialId.MotherShipPropulsion", settingsManager);
            StringAssert.Contains("UserTutorialPersistence.HasSeen(UserTutorialId.SpaceFlight)", settingsManager);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen(UserTutorialId.SpaceFlight)", settingsManager);
            StringAssert.Contains("UserTutorialPersistence.HasSeen(UserTutorialId.MotherShipPropulsion)", settingsManager);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen(UserTutorialId.MotherShipPropulsion)", settingsManager);

            string gameplayOverlay = ReadScript("Presentation/UI/GameplayTutorialOverlay.cs");
            string tryAutoStartBody = ExtractMethodBody(gameplayOverlay, "public bool TryAutoStart(");
            StringAssert.Contains("UserTutorialPersistence.HasSeen", tryAutoStartBody);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", tryAutoStartBody);
            StringAssert.Contains("UserTutorialId.GameplayIntro", tryAutoStartBody);
            string persistAndHideBody = ExtractMethodBody(gameplayOverlay, "private void PersistAndHide(");
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", persistAndHideBody);
            StringAssert.Contains("UserTutorialId.GameplayIntro", persistAndHideBody);

            string spaceFlightOverlay = ReadScript("Presentation/UI/SpaceFlightTutorialOverlay.cs");
            string showIfFirstTimeBody = ExtractMethodBody(spaceFlightOverlay, "public bool ShowIfFirstTime(");
            StringAssert.Contains("MarkSpaceFlightTutorialSeen", showIfFirstTimeBody);

            string settingsModal = ReadScript("Presentation/UI/SettingsModalPanel.cs");
            StringAssert.DoesNotContain("ResetSpaceFlightTutorial()", settingsModal, "Manual replay in settings must never reset SpaceFlight tutorial flag.");

            string motherShipModal = ReadScript("Presentation/UI/MotherShipQuantumAndCommsModal.cs");
            string maybeStartBody = ExtractMethodBody(motherShipModal, "private void MaybeStartFirstTimeTutorial(");
            StringAssert.Contains("MarkMotherShipPropulsionTutorialSeen", maybeStartBody);
            StringAssert.Contains("HasSeenMotherShipPropulsionTutorial", motherShipModal);

            string koorShop = ReadScript("Presentation/UI/KoorDwarfShopPanel.cs");
            StringAssert.Contains("UserTutorialPersistence.HasSeen", koorShop);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", koorShop);
            StringAssert.Contains("UserTutorialId.KoorDwarfShop", koorShop);
            StringAssert.Contains("Chapter01Trilogy.CompleteKoorDwarfShopTutorial", koorShop);
            string openShopTutorialBody = ExtractMethodBody(koorShop, "public void OpenShopTutorial(");
            StringAssert.Contains("_overrideShop != null", openShopTutorialBody);

            string shipDwarfTutorial = ReadScript("Presentation/UI/DwarfMerchantAndBlacksmithModal.ShipTutorial.cs");
            StringAssert.Contains("UserTutorialPersistence.HasSeen", shipDwarfTutorial);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", shipDwarfTutorial);
            StringAssert.Contains("UserTutorialId.ShipDwarfWorkshop", shipDwarfTutorial);

            string partyDirector = ReadScript("Presentation/Party/PartyCompanionDirector.cs");
            StringAssert.Contains("UserTutorialPersistence.HasSeen", partyDirector);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", partyDirector);
            StringAssert.Contains("UserTutorialId.PartnerAi", partyDirector);

            string squadLauncher = ReadScript("Presentation/SquadBattle/SquadBattleLauncher.cs");
            StringAssert.Contains("UserTutorialId.TerraNovaRts", squadLauncher);
            StringAssert.Contains("UserTutorialPersistence.HasSeen", squadLauncher);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", squadLauncher);

            string squadController = ReadScript("Presentation/SquadBattle/SquadBattleController.cs");
            StringAssert.Contains("UserTutorialId.TerraNovaRts", squadController);
            StringAssert.Contains("UserTutorialPersistence.MarkSeen", squadController);

            string globalChatTutorial = ReadScript("Presentation/UI/GlobalChatTutorial.cs");
            StringAssert.Contains("SeenPref", globalChatTutorial);
            StringAssert.Contains("UserTutorialPersistence", globalChatTutorial);
            StringAssert.Contains("UserTutorialId.GlobalChat", globalChatTutorial);

            string levelUpRules = ReadScript("Presentation/UI/LevelUpPointsTutorialRules.cs");
            StringAssert.Contains("SeenPref", levelUpRules);
            StringAssert.Contains("UserTutorialPersistence", levelUpRules);
            StringAssert.Contains("UserTutorialId.LevelUpPoints", levelUpRules);
        }

        private static string FindRepoRoot()
        {
            string[] seeds =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory,
                AppContext.BaseDirectory
            };

            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed))
                    continue;

                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (Directory.Exists(Path.Combine(dir.FullName, "Game", "Assets", "Scripts")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Could not locate repository root containing Game/Assets/Scripts.");
            return null;
        }

        private static string ReadScript(string relativeUnderScripts)
        {
            string fullPath = Path.Combine(FindRepoRoot(), "Game", "Assets", "Scripts", relativeUnderScripts);
            Assert.IsTrue(File.Exists(fullPath), "Missing script file: " + relativeUnderScripts);
            return File.ReadAllText(fullPath);
        }

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIndex = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIndex, 0, $"Method signature not found: {signatureMarker}");

            int braceStart = source.IndexOf('{', sigIndex);
            Assert.GreaterOrEqual(braceStart, 0, $"Opening brace not found for method: {signatureMarker}");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;

            for (int i = braceStart; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                        inLineComment = false;
                    continue;
                }

                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }

                if (inString)
                {
                    if (c == '\\')
                        i++;
                    else if (c == '"')
                        inString = false;
                    continue;
                }

                if (inChar)
                {
                    if (c == '\\')
                        i++;
                    else if (c == '\'')
                        inChar = false;
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (c == '"')
                {
                    inString = true;
                    continue;
                }

                if (c == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (c == '{')
                    depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(braceStart, i - braceStart + 1);
                }
            }

            Assert.Fail($"Closing brace not found for method: {signatureMarker}");
            return string.Empty;
        }
    }
}
