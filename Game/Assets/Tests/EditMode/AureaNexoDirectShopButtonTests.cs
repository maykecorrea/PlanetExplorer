using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AureaNexoDirectShopButtonTests
    {
        private static readonly AureaNexoStationKind[] AllQuickServiceKinds =
        {
            AureaNexoStationKind.CosmicApothecary,
            AureaNexoStationKind.GrandEmporiumShop,
            AureaNexoStationKind.PrismaticExchangeMarket,
            AureaNexoStationKind.QuantumBankExchange,
            AureaNexoStationKind.ImperialForgeWorkshop,
            AureaNexoStationKind.ImperialTavernKitchen,
            AureaNexoStationKind.ContractsBoard,
            AureaNexoStationKind.ImperialDocksLaunchSpace,
            AureaNexoStationKind.AstralLyceumCodex,
            AureaNexoStationKind.ConclaveDiplomacy,
            AureaNexoStationKind.ClanCitadelHall
        };

        private static readonly AureaNexoStationKind[] NonQuickServiceKinds =
        {
            AureaNexoStationKind.None,
            AureaNexoStationKind.NpcDialogue,
            AureaNexoStationKind.AstrolabeFastTravel
        };

        private static readonly KeyValuePair<AureaNexoStationKind, string>[] ExpectedQuickServiceIconPaths =
        {
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.CosmicApothecary, "Textures/UI/AureaNexo/icon_aurea_apothecary"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.GrandEmporiumShop, "Textures/UI/AureaNexo/Shops/icon_aurea_shop_sell"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.PrismaticExchangeMarket, "Textures/UI/AureaNexo/icon_aurea_exchange"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.QuantumBankExchange, "Textures/UI/AureaNexo/icon_aurea_bank"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.ImperialForgeWorkshop, "Textures/UI/panels/icon_anvil_hammer_forge"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.ImperialTavernKitchen, "Textures/UI/AureaNexo/icon_aurea_tavern"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.ContractsBoard, "Textures/UI/AureaNexo/icon_aurea_contracts"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.ImperialDocksLaunchSpace, "Textures/UI/AureaNexo/icon_aurea_docks"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.AstralLyceumCodex, "Textures/UI/AureaNexo/icon_aurea_lyceum"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.ConclaveDiplomacy, "Textures/UI/AureaNexo/icon_aurea_conclave"),
            new KeyValuePair<AureaNexoStationKind, string>(AureaNexoStationKind.ClanCitadelHall, "Textures/UI/AureaNexo/icon_aurea_truce")
        };

        private static readonly Regex UnicodeEscapeRegex =
            new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

        private static bool IsStrictlyForbiddenCodePoint(int cp)
        {
            return cp >= 0x1F000
                || cp == 0xFE0F
                || (cp >= 0x2300 && cp <= 0x23FF)
                || (cp >= 0x2600 && cp <= 0x26FF)
                || (cp >= 0x2700 && cp <= 0x27BF)
                || (cp >= 0x27F0 && cp <= 0x27FF)
                || (cp >= 0x2900 && cp <= 0x2BFF)
                || (cp >= 0xFB50 && cp <= 0xFDFF)
                || (cp >= 0xFE70 && cp <= 0xFEFF)
                || cp == 0x2190 || cp == 0x2192
                || cp == 0x25B6 || cp == 0x25BE
                || cp == 0x00D7
                || cp == 0x21BA || cp == 0x21BB
                || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295
                || cp == 0x25CE || cp == 0x25C8;
        }

        private static void AssertNoForbiddenUnicode(string text, string context, bool checkEscapes)
        {
            Assert.IsNotNull(text, $"Text was null in {context}.");
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                Assert.IsFalse(
                    IsStrictlyForbiddenCodePoint(cp),
                    $"Forbidden glyph/emoji U+{cp:X4} found in {context}.");
            }

            if (checkEscapes)
            {
                foreach (Match match in UnicodeEscapeRegex.Matches(text))
                {
                    string hex = match.Groups[1].Success ? match.Groups[1].Value : match.Groups[2].Value;
                    if (int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int cp))
                    {
                        Assert.IsFalse(
                            IsStrictlyForbiddenCodePoint(cp),
                            $"Forbidden escaped glyph/emoji U+{cp:X4} ({match.Value}) found in {context}.");
                    }
                }
            }
        }

        private static string RequireRepoRoot()
        {
            string[] seeds =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Resources")))
                        return dir;
                    var parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Ignore("Repository root not accessible from current test directory.");
            return string.Empty;
        }

        private static string ExtractBracedBlock(string source, string marker, string context)
        {
            int start = source.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, $"Marker not found in {context}: {marker}");

            int braceOpen = -1;
            int n = source.Length;
            for (int i = start + marker.Length; i < n; i++)
            {
                int next = SkipCommentOrLiteral(source, i);
                if (next > i)
                {
                    i = next - 1;
                    continue;
                }
                if (source[i] == '{')
                {
                    braceOpen = i;
                    break;
                }
            }

            Assert.GreaterOrEqual(braceOpen, 0, $"Opening brace not found for {marker} in {context}.");

            int depth = 0;
            for (int i = braceOpen; i < n; i++)
            {
                int next = SkipCommentOrLiteral(source, i);
                if (next > i)
                {
                    i = next - 1;
                    continue;
                }

                char c = source[i];
                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(braceOpen, i - braceOpen + 1);
                }
            }

            Assert.Fail($"Unbalanced braces while extracting {marker} in {context}.");
            return string.Empty;
        }

        private static int SkipCommentOrLiteral(string s, int i)
        {
            int n = s.Length;
            char c = s[i];

            if (c == '/' && i + 1 < n && s[i + 1] == '/')
            {
                int nl = s.IndexOf('\n', i + 2);
                return nl < 0 ? n : nl + 1;
            }
            if (c == '/' && i + 1 < n && s[i + 1] == '*')
            {
                int end = s.IndexOf("*/", i + 2, StringComparison.Ordinal);
                return end < 0 ? n : end + 2;
            }
            if (c == '@' && i + 1 < n && s[i + 1] == '"')
            {
                int j = i + 2;
                while (j < n)
                {
                    if (s[j] == '"')
                    {
                        if (j + 1 < n && s[j + 1] == '"') { j += 2; continue; }
                        return j + 1;
                    }
                    j++;
                }
                return n;
            }
            if (c == '"' || c == '\'')
            {
                char quote = c;
                int j = i + 1;
                while (j < n)
                {
                    if (s[j] == '\\') { j += 2; continue; }
                    if (s[j] == quote) return j + 1;
                    j++;
                }
                return n;
            }
            return i;
        }

        private static void AssertResourcePngAndMetaExist(string repoRoot, string resourceRelativeNoExt)
        {
            string normalized = resourceRelativeNoExt.Replace('/', Path.DirectorySeparatorChar);
            string basePath = Path.Combine(repoRoot, "Game", "Assets", "Resources", normalized);
            Assert.IsTrue(File.Exists(basePath + ".png"), $"Missing PNG asset: {resourceRelativeNoExt}.png");
            Assert.IsTrue(File.Exists(basePath + ".png.meta"), $"Missing PNG meta file: {resourceRelativeNoExt}.png.meta");
        }

        [Test]
        public void AureaNexoShopCatalog_NpcFirstConversationKey_AndQuickServiceStations()
        {
            Assert.AreEqual("aurea_nexo:", AureaNexoShopCatalog.NpcFirstConversationKeyPrefix);
            Assert.AreEqual(string.Empty, AureaNexoShopCatalog.GetNpcFirstConversationKey(null));
            Assert.AreEqual(string.Empty, AureaNexoShopCatalog.GetNpcFirstConversationKey(""));
            Assert.AreEqual(string.Empty, AureaNexoShopCatalog.GetNpcFirstConversationKey("   \t\r\n  "));

            Assert.AreEqual(
                "aurea_nexo:npc_apothecary_alchemist_nw",
                AureaNexoShopCatalog.GetNpcFirstConversationKey("  Npc_Apothecary_Alchemist_NW "));
            Assert.AreEqual(
                AureaNexoShopCatalog.GetNpcFirstConversationKey("NPC_PLAZA_MERCHANT_W"),
                AureaNexoShopCatalog.GetNpcFirstConversationKey("  npc_plaza_merchant_w\t"));

            Assert.AreEqual(11, AllQuickServiceKinds.Length);
            var expectedTrue = new HashSet<AureaNexoStationKind>(AllQuickServiceKinds);
            for (int i = 0; i < AllQuickServiceKinds.Length; i++)
            {
                var kind = AllQuickServiceKinds[i];
                Assert.IsTrue(
                    AureaNexoShopCatalog.IsQuickServiceStation(kind),
                    $"Expected IsQuickServiceStation({kind}) == true.");
            }

            for (int i = 0; i < NonQuickServiceKinds.Length; i++)
            {
                var kind = NonQuickServiceKinds[i];
                Assert.IsFalse(
                    AureaNexoShopCatalog.IsQuickServiceStation(kind),
                    $"Expected IsQuickServiceStation({kind}) == false.");
            }

            Assert.IsFalse(AureaNexoShopCatalog.IsQuickServiceStation((AureaNexoStationKind)9999));

            foreach (AureaNexoStationKind kind in Enum.GetValues(typeof(AureaNexoStationKind)))
            {
                Assert.AreEqual(
                    expectedTrue.Contains(kind),
                    AureaNexoShopCatalog.IsQuickServiceStation(kind),
                    $"Mismatch in IsQuickServiceStation for enum member {kind}.");
            }
        }

        [Test]
        public void AureaNexoLocalizationCatalog_DialogueAndGoToServiceLabels_All7LanguagesValidAndClean()
        {
            var langs = AureaNexoLocalizationCatalog.AllLanguages;
            Assert.IsNotNull(langs);
            Assert.AreEqual(7, langs.Count);

            for (int i = 0; i < langs.Count; i++)
            {
                var lang = langs[i];

                string advance = AureaNexoLocalizationCatalog.GetDialogueAdvanceLabel(lang);
                string click = AureaNexoLocalizationCatalog.GetDialogueClickLabel(lang);
                string skip = AureaNexoLocalizationCatalog.GetDialogueSkipLabel(lang);
                string quickShop = AureaNexoLocalizationCatalog.GetDialogueQuickShopLabel(lang);

                Assert.IsFalse(string.IsNullOrWhiteSpace(advance), $"Empty dialogue_advance in {lang}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(click), $"Empty dialogue_click in {lang}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(skip), $"Empty dialogue_skip in {lang}.");
                Assert.IsFalse(string.IsNullOrWhiteSpace(quickShop), $"Empty dialogue_quick_shop in {lang}.");

                Assert.AreEqual(advance, AureaNexoLocalizationCatalog.Get(lang, "dialogue_advance"));
                Assert.AreEqual(click, AureaNexoLocalizationCatalog.Get(lang, "dialogue_click"));
                Assert.AreEqual(skip, AureaNexoLocalizationCatalog.Get(lang, "dialogue_skip"));
                Assert.AreEqual(quickShop, AureaNexoLocalizationCatalog.Get(lang, "dialogue_quick_shop"));

                AssertNoForbiddenUnicode(advance, $"dialogue_advance[{lang}]", checkEscapes: false);
                AssertNoForbiddenUnicode(click, $"dialogue_click[{lang}]", checkEscapes: false);
                AssertNoForbiddenUnicode(skip, $"dialogue_skip[{lang}]", checkEscapes: false);
                AssertNoForbiddenUnicode(quickShop, $"dialogue_quick_shop[{lang}]", checkEscapes: false);

                for (int k = 0; k < AllQuickServiceKinds.Length; k++)
                {
                    var kind = AllQuickServiceKinds[k];
                    string label = AureaNexoLocalizationCatalog.GetDialogueGoToServiceLabel(kind, lang);
                    Assert.IsFalse(
                        string.IsNullOrWhiteSpace(label),
                        $"Empty GetDialogueGoToServiceLabel({kind}, {lang}).");
                    AssertNoForbiddenUnicode(label, $"go_to_service[{kind},{lang}]", checkEscapes: false);
                }

                for (int k = 0; k < NonQuickServiceKinds.Length; k++)
                {
                    var kind = NonQuickServiceKinds[k];
                    Assert.AreEqual(
                        string.Empty,
                        AureaNexoLocalizationCatalog.GetDialogueGoToServiceLabel(kind, lang),
                        $"Expected empty label for non-service station {kind} in {lang}.");
                }

                Assert.AreEqual(
                    string.Empty,
                    AureaNexoLocalizationCatalog.GetDialogueGoToServiceLabel((AureaNexoStationKind)9999, lang));
            }
        }

        [Test]
        public void StaticGuards_GameSessionAndSaveRepository_CompletedNpcFirstConversationIds()
        {
            string repoRoot = RequireRepoRoot();
            string backendFolder = "Back" + "end";
            string sessionPath = Path.Combine(repoRoot, "Game", "Assets", "Scripts", backendFolder, "GameSession.cs");
            string savePath = Path.Combine(repoRoot, "Game", "Assets", "Scripts", backendFolder, "SaveRepository.cs");

            Assert.IsTrue(File.Exists(sessionPath), $"Missing file: {sessionPath}");
            Assert.IsTrue(File.Exists(savePath), $"Missing file: {savePath}");

            string sessionSrc = File.ReadAllText(sessionPath);
            StringAssert.Contains(
                "public HashSet<string> CompletedNpcFirstConversationIds { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);",
                sessionSrc);

            string resetBody = ExtractBracedBlock(sessionSrc, "public void ResetCampaignIdentityForNewGame()", "GameSession.cs");
            StringAssert.Contains("CompletedNpcFirstConversationIds.Clear();", resetBody);

            StringAssert.Contains("public bool HasCompletedNpcFirstConversation(string npcId)", sessionSrc);
            StringAssert.Contains("CompletedNpcFirstConversationIds.Contains(npcId.Trim())", sessionSrc);

            string markBody = ExtractBracedBlock(sessionSrc, "public bool MarkNpcFirstConversationCompleted(string npcId)", "GameSession.cs");
            StringAssert.Contains("string.IsNullOrWhiteSpace(npcId)", markBody);
            StringAssert.Contains("CompletedNpcFirstConversationIds.Add(npcId.Trim())", markBody);
            StringAssert.Contains("OnStateChanged?.Invoke();", markBody);

            string restoreBody = ExtractBracedBlock(sessionSrc, "public void RestoreCompletedNpcFirstConversationIds(List<string> ids)", "GameSession.cs");
            int clearIdx = restoreBody.IndexOf("CompletedNpcFirstConversationIds.Clear();", StringComparison.Ordinal);
            int nullReturnIdx = restoreBody.IndexOf("if (ids == null) return;", StringComparison.Ordinal);
            Assert.GreaterOrEqual(clearIdx, 0, "RestoreCompletedNpcFirstConversationIds must clear existing set.");
            Assert.GreaterOrEqual(nullReturnIdx, 0, "RestoreCompletedNpcFirstConversationIds must handle null ids cleanly.");
            Assert.Less(clearIdx, nullReturnIdx, "RestoreCompletedNpcFirstConversationIds must clear dirty state even when legacy save omits the field.");
            StringAssert.Contains("string.IsNullOrWhiteSpace(id)", restoreBody);
            StringAssert.Contains("CompletedNpcFirstConversationIds.Add(id.Trim())", restoreBody);

            string saveSrc = File.ReadAllText(savePath);
            string snapshotBody = ExtractBracedBlock(saveSrc, "public class GameSaveSnapshot", "SaveRepository.cs");
            StringAssert.Contains("public List<string> CompletedNpcFirstConversationIds = new List<string>();", snapshotBody);

            string serializeBody = ExtractBracedBlock(saveSrc, "public string SerializeToJson(", "SaveRepository.cs");
            StringAssert.Contains("session.CompletedNpcFirstConversationIds", serializeBody);
            StringAssert.Contains("new HashSet<string>(StringComparer.OrdinalIgnoreCase)", serializeBody);
            StringAssert.Contains("snap.CompletedNpcFirstConversationIds.Add(trimmed)", serializeBody);
            StringAssert.Contains("snap.CompletedNpcFirstConversationIds.Sort(StringComparer.OrdinalIgnoreCase)", serializeBody);

            string deserializeBody = ExtractBracedBlock(saveSrc, "public void DeserializeFromJson(", "SaveRepository.cs");
            StringAssert.Contains("session.RestoreCompletedNpcFirstConversationIds(snap.CompletedNpcFirstConversationIds);", deserializeBody);
        }

        [Test]
        public void StaticGuards_PartyDialogueBoxPanel_HasQuickActionButtonAndPreservesInvariants()
        {
            string repoRoot = RequireRepoRoot();
            string presFolder = "Present" + "ation";
            string panelPath = Path.Combine(repoRoot, "Game", "Assets", "Scripts", presFolder, "Party", "PartyDialogueBoxPanel.cs");
            Assert.IsTrue(File.Exists(panelPath), $"Missing file: {panelPath}");

            string src = File.ReadAllText(panelPath);
            AssertNoForbiddenUnicode(src, "PartyDialogueBoxPanel.cs", checkEscapes: true);

            StringAssert.Contains("public void SetQuickAction(", src);
            StringAssert.Contains("public void ClearQuickAction()", src);
            StringAssert.Contains("public void TriggerQuickAction()", src);
            StringAssert.Contains("public bool HasQuickAction", src);
            StringAssert.Contains("frame_aurea_tab_banner_active", src);
            AssertResourcePngAndMetaExist(repoRoot, "Textures/UI/AureaNexo/Shops/frame_aurea_tab_banner_active");

            string triggerBody = ExtractBracedBlock(src, "public void TriggerQuickAction()", "PartyDialogueBoxPanel.cs");
            StringAssert.Contains("SwallowPointer()", triggerBody);
            StringAssert.Contains("ClearQuickAction();", triggerBody);

            string showLineBody = ExtractBracedBlock(src, "public void ShowLine(", "PartyDialogueBoxPanel.cs");
            StringAssert.Contains("ClearQuickAction();", showLineBody);

            string showInteractiveBody = ExtractBracedBlock(src, "public void ShowInteractiveDialogue(", "PartyDialogueBoxPanel.cs");
            StringAssert.Contains("ClearQuickAction();", showInteractiveBody);

            string closeBody = ExtractBracedBlock(src, "public void Close()", "PartyDialogueBoxPanel.cs");
            StringAssert.Contains("ClearQuickAction();", closeBody);

            string onDisableBody = ExtractBracedBlock(src, "private void OnDisable()", "PartyDialogueBoxPanel.cs");
            StringAssert.Contains("ClearQuickAction();", onDisableBody);

            StringAssert.Contains("public const string ValeriusStoryPortraitKey = \"valerius_korr\";", src);
            StringAssert.Contains("public RectTransform LeftPortrait => _leftPortrait;", src);
            StringAssert.Contains("public RectTransform RightPortrait => _rightPortrait;", src);

            string buildPortraitBody = ExtractBracedBlock(src, "private static RectTransform BuildPortrait(", "PartyDialogueBoxPanel.cs");
            Assert.IsFalse(buildPortraitBody.Contains("SlotFrame", StringComparison.Ordinal), "BuildPortrait must not add SlotFrame.");
            Assert.IsFalse(buildPortraitBody.Contains("AddComponent<Image>", StringComparison.Ordinal), "BuildPortrait must keep portraits frameless with zero Image components.");
        }

        [Test]
        public void StaticGuards_AureaNexoNpcDialogue_WiresFirstConversationGateAndAll11Icons()
        {
            string repoRoot = RequireRepoRoot();
            string presFolder = "Present" + "ation";
            string npcPath = Path.Combine(
                repoRoot, "Game", "Assets", "Scripts", presFolder, "AureaNexo", "AureaNexoRuntimeController.NpcDialogue.cs");
            Assert.IsTrue(File.Exists(npcPath), $"Missing file: {npcPath}");

            string src = File.ReadAllText(npcPath);
            AssertNoForbiddenUnicode(src, "AureaNexoRuntimeController.NpcDialogue.cs", checkEscapes: true);

            StringAssert.Contains("HasCompletedNpcFirstConversation", src);
            StringAssert.Contains("SetQuickAction(", src);
            StringAssert.Contains("ClearQuickAction()", src);
            StringAssert.Contains("GetDialogueGoToServiceLabel(", src);
            StringAssert.Contains("TryJumpNpcDialogueToService()", src);
            StringAssert.Contains("JumpFromDialogueToStationService", src);
            Assert.IsFalse(
                Regex.IsMatch(src, @"\bstatic\b[^;=\r\n]*Contract", RegexOptions.IgnoreCase),
                "AureaNexoRuntimeController must not declare static fields containing 'Contract'.");

            string closeBody = ExtractBracedBlock(src, "public void CloseNpcDialogue(bool triggerFollowup)", "AureaNexoRuntimeController.NpcDialogue.cs");
            string followupBlock = ExtractBracedBlock(closeBody, "if (triggerFollowup", "CloseNpcDialogue");
            StringAssert.Contains("MarkNpcFirstConversationCompleted(", followupBlock);
            StringAssert.Contains("TryAutoPersistActiveCampaignSlot();", followupBlock);

            string iconResolverBody = ExtractBracedBlock(src, "public static string ResolveQuickServiceIconPath(AureaNexoStationKind kind)", "AureaNexoRuntimeController.NpcDialogue.cs");
            Assert.AreEqual(11, ExpectedQuickServiceIconPaths.Length);
            for (int i = 0; i < ExpectedQuickServiceIconPaths.Length; i++)
            {
                var entry = ExpectedQuickServiceIconPaths[i];
                string expectedCase = $"case AureaNexoStationKind.{entry.Key}:";
                int caseIdx = iconResolverBody.IndexOf(expectedCase, StringComparison.Ordinal);
                Assert.GreaterOrEqual(caseIdx, 0, $"Missing icon case for {entry.Key} in ResolveQuickServiceIconPath.");

                int returnIdx = iconResolverBody.IndexOf($"return \"{entry.Value}\";", caseIdx, StringComparison.Ordinal);
                Assert.GreaterOrEqual(returnIdx, 0, $"Missing expected icon path '{entry.Value}' for {entry.Key}.");

                AssertResourcePngAndMetaExist(repoRoot, entry.Value);
            }
        }
    }
}
