using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.UI;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure C# EditMode verification suite (zero engine or backend dependencies) guarding:
    /// 1) Roster cycling math, safe index recovery, and solo/empty handling.
    /// 2) Character display name sanitization and switch-notice deduplication rules.
    /// 3) Localized switch notice and [TAB] hint badge formatting across all GameLanguage values
    ///    with zero forbidden Unicode emoji/icon codepoints.
    /// 4) Source guards and pure-LF hygiene for SplitCharacterModalPanel.CharacterSwitchTab.cs
    ///    and SplitCharacterModalCharacterSwitchDriver.cs.
    /// </summary>
    [TestFixture]
    public sealed class InventoryCharacterSwitchTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        private static readonly string[] RequiredPartialTokens =
        {
            "tabKey.wasPressedThisFrame",
            "SelectRosterUnit",
            "ShowCharacterSelectedNotice",
            "ShowToast",
            "KeyCode.Tab",
            "StopPropagation",
            "PreventDefault",
            "TickCharacterSwitchBannerAndTabKey",
            "InventoryCharacterSwitchRules"
        };

        private static readonly string[] RequiredDriverTokens =
        {
            "RuntimeInitializeOnLoadMethod",
            "TickCharacterSwitchBannerAndTabKey",
            "DontDestroyOnLoad"
        };

        [Test]
        public void ResolveNextRosterIndex_ForwardCyclesAndWraps()
        {
            Assert.AreEqual(1, InventoryCharacterSwitchRules.ResolveNextRosterIndex(0, 3));
            Assert.AreEqual(2, InventoryCharacterSwitchRules.ResolveNextRosterIndex(1, 3, reverse: false));
            Assert.AreEqual(0, InventoryCharacterSwitchRules.ResolveNextRosterIndex(2, 3, reverse: false));
        }

        [Test]
        public void ResolveNextRosterIndex_ReverseCyclesAndWraps()
        {
            Assert.AreEqual(2, InventoryCharacterSwitchRules.ResolveNextRosterIndex(0, 3, reverse: true));
            Assert.AreEqual(1, InventoryCharacterSwitchRules.ResolveNextRosterIndex(2, 3, reverse: true));
            Assert.AreEqual(0, InventoryCharacterSwitchRules.ResolveNextRosterIndex(1, 3, reverse: true));
        }

        [Test]
        public void ResolveNextRosterIndex_SoloOrEmptyReturnsMinusOne()
        {
            int[] counts = { 0, 1, -2 };
            for (int i = 0; i < counts.Length; i++)
            {
                int count = counts[i];
                Assert.AreEqual(-1, InventoryCharacterSwitchRules.ResolveNextRosterIndex(0, count, reverse: false),
                    "Forward cycle must return -1 for rosterCount=" + count);
                Assert.AreEqual(-1, InventoryCharacterSwitchRules.ResolveNextRosterIndex(0, count, reverse: true),
                    "Reverse cycle must return -1 for rosterCount=" + count);
                Assert.AreEqual(-1, InventoryCharacterSwitchRules.ResolveNextRosterIndex(-1, count, reverse: false),
                    "Invalid index with small roster must still return -1 for rosterCount=" + count);
            }
        }

        [Test]
        public void ResolveNextRosterIndex_InvalidCurrentIndexRecoversSafely()
        {
            int[] counts = { 2, 3, 5 };
            for (int c = 0; c < counts.Length; c++)
            {
                int count = counts[c];
                int[] badIndices = { -1, -10, count, count + 7 };
                for (int i = 0; i < badIndices.Length; i++)
                {
                    int badIndex = badIndices[i];
                    Assert.AreEqual(0, InventoryCharacterSwitchRules.ResolveNextRosterIndex(badIndex, count, reverse: false),
                        "Forward out-of-range index " + badIndex + " must recover to 0 for count=" + count);
                    Assert.AreEqual(count - 1, InventoryCharacterSwitchRules.ResolveNextRosterIndex(badIndex, count, reverse: true),
                        "Reverse out-of-range index " + badIndex + " must recover to count-1 for count=" + count);
                }
            }
        }

        [Test]
        public void SanitizeCharacterDisplayName_FixesLegacyTyposAndHandlesBlank()
        {
            Assert.AreEqual("Korr", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("Koor"));
            Assert.AreEqual("Korr", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("  koor  "));
            Assert.AreEqual("Valerius Korr", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("Valerius Koor"));
            Assert.AreEqual("Valerius Korr", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("  valerius koor  "));
            Assert.AreEqual("Kael", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("  Kael  "));
            Assert.AreEqual("Her\u00F3i", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName(null));
            Assert.AreEqual("Her\u00F3i", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("   "));
            Assert.AreEqual("Aliado", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName(null, "  Aliado  "));
            Assert.AreEqual("Aliado", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("  ", "Aliado"));
            Assert.AreEqual("Her\u00F3i", InventoryCharacterSwitchRules.SanitizeCharacterDisplayName("", "   "));
        }

        [Test]
        public void ShouldEmitSwitchNotice_SkipsInitialOpenAndSameUnit()
        {
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice(null, "party_kael"));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("", "party_kael"));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("   ", "party_kael"));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("party_kael", null));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("party_kael", ""));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("party_kael", "   "));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice(null, null));

            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("party_kael", "party_kael"));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("party_kael", "PARTY_KAEL"));
            Assert.IsFalse(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("  party_kael  ", "PARTY_KAEL"));

            Assert.IsTrue(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("party_kael", "party_lyra"));
            Assert.IsTrue(InventoryCharacterSwitchRules.ShouldEmitSwitchNotice("hero_leader", "party_kael"));
        }

        [Test]
        public void FormatCharacterSelectedNotice_BrPtAndEn_CoversLeaderActiveReserve()
        {
            Assert.Greater(InventoryCharacterSwitchRules.NoticeDurationSeconds, 0f,
                "NoticeDurationSeconds must be positive.");

            // BR and PT
            GameLanguage[] ptLangs = { GameLanguage.BR, GameLanguage.PT };
            for (int i = 0; i < ptLangs.Length; i++)
            {
                GameLanguage lang = ptLangs[i];
                string leaderMsg = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Valerius Koor", 0, true, true, lang);
                StringAssert.Contains("Valerius Korr", leaderMsg);
                StringAssert.Contains("1", leaderMsg);
                StringAssert.Contains("L\u00EDder", leaderMsg);
                StringAssert.DoesNotContain("Reserva", leaderMsg);

                string activeMsg = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Kael", 7, true, false, lang);
                StringAssert.Contains("Kael", activeMsg);
                StringAssert.Contains("7", activeMsg);
                StringAssert.DoesNotContain("L\u00EDder", activeMsg);
                StringAssert.DoesNotContain("Reserva", activeMsg);

                string reserveMsg = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Lyra", -3, false, false, lang);
                StringAssert.Contains("Lyra", reserveMsg);
                StringAssert.Contains("1", reserveMsg);
                StringAssert.Contains("Reserva", reserveMsg);
                StringAssert.DoesNotContain("L\u00EDder", reserveMsg);
            }

            // EN
            string enLeader = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Valerius Koor", 0, true, true, GameLanguage.EN);
            StringAssert.Contains("Valerius Korr", enLeader);
            StringAssert.Contains("1", enLeader);
            StringAssert.Contains("Leader", enLeader);
            StringAssert.DoesNotContain("Reserve", enLeader);

            string enActive = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Kael", 12, true, false, GameLanguage.EN);
            StringAssert.Contains("Kael", enActive);
            StringAssert.Contains("12", enActive);
            StringAssert.DoesNotContain("Leader", enActive);
            StringAssert.DoesNotContain("Reserve", enActive);

            string enReserve = InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Lyra", -5, false, false, GameLanguage.EN);
            StringAssert.Contains("Lyra", enReserve);
            StringAssert.Contains("1", enReserve);
            StringAssert.Contains("Reserve", enReserve);
            StringAssert.DoesNotContain("Leader", enReserve);

            // All GameLanguage values covered for all three roles and free of forbidden glyphs.
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                string[] notices =
                {
                    InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Koor", 0, true, true, lang),
                    InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Kael", 5, true, false, lang),
                    InventoryCharacterSwitchRules.FormatCharacterSelectedNotice("Lyra", 9, false, false, lang)
                };
                string[] expectedNames = { "Korr", "Kael", "Lyra" };
                string[] expectedLevels = { "1", "5", "9" };

                for (int r = 0; r < notices.Length; r++)
                {
                    string notice = notices[r];
                    Assert.IsFalse(string.IsNullOrWhiteSpace(notice),
                        "Notice must not be empty for lang=" + lang + " roleIdx=" + r);
                    StringAssert.Contains(expectedNames[r], notice,
                        "Notice must contain sanitized character name for lang=" + lang + " roleIdx=" + r);
                    StringAssert.Contains(expectedLevels[r], notice,
                        "Notice must contain clamped level for lang=" + lang + " roleIdx=" + r);
                    Assert.IsNull(FindFirstForbiddenGlyph(notice),
                        "Notice contains forbidden Unicode glyph for lang=" + lang + " roleIdx=" + r + ": " + notice);
                }
            }
        }

        [Test]
        public void FormatTabHintBadge_ContainsTabTagForAllLanguages()
        {
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                GameLanguage lang = AllLanguages[i];
                string badge = InventoryCharacterSwitchRules.FormatTabHintBadge(lang);
                Assert.IsFalse(string.IsNullOrWhiteSpace(badge), "Badge must not be blank for lang=" + lang);
                StringAssert.Contains("[TAB]", badge, "Badge must contain [TAB] for lang=" + lang);
                Assert.IsNull(FindFirstForbiddenGlyph(badge),
                    "Badge contains forbidden Unicode glyph for lang=" + lang + ": " + badge);
            }
        }

        [Test]
        public void SourceGuards_CharacterSwitchPartialAndDriver_FollowContractsAndPureLf()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string partialRel = "Scripts/Presentation/UI/SplitCharacterModalPanel.CharacterSwitchTab.cs";
            string driverRel = "Scripts/Presentation/UI/SplitCharacterModalCharacterSwitchDriver.cs";

            string partialPath = ResolveAssetPath(assetsRoot, partialRel);
            string driverPath = ResolveAssetPath(assetsRoot, driverRel);
            Assert.IsTrue(File.Exists(partialPath), "Missing partial file: " + partialPath);
            Assert.IsTrue(File.Exists(driverPath), "Missing driver file: " + driverPath);

            AssertPureLfAndTrailingNewline(partialPath, partialRel);
            AssertPureLfAndTrailingNewline(driverPath, driverRel);

            string partialRaw = File.ReadAllText(partialPath, Encoding.UTF8);
            string driverRaw = File.ReadAllText(driverPath, Encoding.UTF8);
            Assert.IsNull(FindFirstForbiddenGlyph(partialRaw),
                partialRel + " contains forbidden Unicode emoji/icon glyph.");
            Assert.IsNull(FindFirstForbiddenGlyph(driverRaw),
                driverRel + " contains forbidden Unicode emoji/icon glyph.");

            string partialCode = StripCSharpComments(partialRaw);
            string driverCode = StripCSharpComments(driverRaw);

            for (int i = 0; i < RequiredPartialTokens.Length; i++)
            {
                string token = RequiredPartialTokens[i];
                Assert.IsTrue(partialCode.Contains(token),
                    partialRel + " must contain token: " + token);
            }

            Assert.IsFalse(partialCode.Contains("IsAutoLevelUpModalOpen"),
                partialRel + " must NOT reference IsAutoLevelUpModalOpen (resilient to peer refactor).");

            for (int i = 0; i < RequiredDriverTokens.Length; i++)
            {
                string token = RequiredDriverTokens[i];
                Assert.IsTrue(driverCode.Contains(token),
                    driverRel + " must contain token: " + token);
            }
        }

        private static void AssertPureLfAndTrailingNewline(string fullPath, string label)
        {
            byte[] bytes = File.ReadAllBytes(fullPath);
            int crCount = 0;
            for (int i = 0; i < bytes.Length; i++)
            {
                if (bytes[i] == (byte)'\r')
                {
                    crCount++;
                }
            }

            Assert.AreEqual(0, crCount, label + " must use pure LF (found " + crCount + " CR bytes).");
            Assert.IsTrue(bytes.Length > 0 && bytes[bytes.Length - 1] == (byte)'\n',
                label + " must end with a trailing LF newline.");
        }

        private static string ResolveGameAssetsRoot()
        {
            string[] startDirs =
            {
                Directory.GetCurrentDirectory(),
                AppDomain.CurrentDomain.BaseDirectory
            };

            for (int s = 0; s < startDirs.Length; s++)
            {
                string dir = startDirs[s];
                for (int depth = 0; depth < 8 && !string.IsNullOrEmpty(dir); depth++)
                {
                    string candidate = Path.Combine(dir, "Game", "Assets");
                    if (Directory.Exists(Path.Combine(candidate, "Scripts")))
                    {
                        return candidate;
                    }

                    string direct = Path.Combine(dir, "Assets");
                    if (Directory.Exists(Path.Combine(direct, "Scripts")))
                    {
                        return direct;
                    }

                    DirectoryInfo parent = Directory.GetParent(dir);
                    dir = parent != null ? parent.FullName : null;
                }
            }

            Assert.Fail("Could not locate Game/Assets directory from cwd or base directory.");
            return string.Empty;
        }

        private static string ResolveAssetPath(string assetsRoot, string relativeWithForwardSlashes)
        {
            return Path.Combine(assetsRoot, relativeWithForwardSlashes.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string StripCSharpComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int len = source.Length;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (ch == '/' && next == '/')
                {
                    i += 2;
                    while (i < len && source[i] != '\n')
                    {
                        i++;
                    }

                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    i += 2;
                    while (i < len)
                    {
                        if (source[i] == '*' && i + 1 < len && source[i + 1] == '/')
                        {
                            i += 2;
                            break;
                        }

                        if (source[i] == '\n')
                        {
                            sb.Append('\n');
                        }

                        i++;
                    }

                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$')
                            || (source[i - 2] == '$' && source[i - 1] == '@')));
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (isVerbatim)
                        {
                            if (source[i] == '"' && i + 1 < len && source[i + 1] == '"')
                            {
                                sb.Append("\"\"");
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }

                            i++;
                        }
                        else
                        {
                            if (source[i] == '\\' && i + 1 < len)
                            {
                                sb.Append(source[i]);
                                sb.Append(source[i + 1]);
                                i += 2;
                                continue;
                            }

                            sb.Append(source[i]);
                            if (source[i] == '"')
                            {
                                i++;
                                break;
                            }

                            i++;
                        }
                    }

                    continue;
                }

                if (ch == '\'')
                {
                    sb.Append(ch);
                    i++;
                    while (i < len)
                    {
                        if (source[i] == '\\' && i + 1 < len)
                        {
                            sb.Append(source[i]);
                            sb.Append(source[i + 1]);
                            i += 2;
                            continue;
                        }

                        sb.Append(source[i]);
                        if (source[i] == '\'')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }

                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            if (cp >= 0x1F000) return true;
            if (cp == 0xFE0F) return true;
            if (cp >= 0x2300 && cp <= 0x23FF) return true;
            if (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605) return true;
            if (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726) return true;
            if ((cp >= 0x27F0 && cp <= 0x27FF) || (cp >= 0x2900 && cp <= 0x2BFF)) return true;
            if (cp == 0x21BA || cp == 0x21BB || cp == 0x21C4 || cp == 0x21C5
                || cp == 0x2261 || cp == 0x2295 || cp == 0x25CE || cp == 0x25C8)
                return true;
            return false;
        }

        private static string FindFirstForbiddenGlyph(string text)
        {
            if (string.IsNullOrEmpty(text)) return null;
            for (int i = 0; i < text.Length; i++)
            {
                int cp = char.IsHighSurrogate(text, i) && i + 1 < text.Length && char.IsLowSurrogate(text, i + 1)
                    ? char.ConvertToUtf32(text, i++)
                    : text[i];
                if (IsForbiddenIconCodePoint(cp))
                {
                    return "U+" + cp.ToString("X4", CultureInfo.InvariantCulture);
                }
            }

            return null;
        }
    }
}
