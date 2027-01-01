using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-C# EditMode regression suite (zero Unity engine or editor assembly references) verifying:
    /// 1) KharDunCaveEntryRules unlock sources (including live player squad fallback).
    /// 2) Auto-entry proximity radius, grace window, and safety gates.
    /// 3) Return exit hysteresis guard preventing immediate bounce-back into Cenario B.
    /// 4) Loot interactable priority protection at an unlocked Cenario A cave mouth.
    /// 5) Canonical socket and arch/VFX hit name matchers.
    /// 6) KharDunSceneRuntimeController partial wiring and zero forbidden Unicode icon/emoji glyphs.
    /// </summary>
    public sealed class KharDunCaveEntryLogicTests
    {
        private static readonly string[] CaveEntryScriptRelativePaths =
        {
            "Scripts/Core/Story/KharDunCaveEntryRules.cs",
            "Scripts/Presentation/KharDunSceneRuntimeController.CaveEntry.cs",
            "Scripts/Presentation/KharDunSceneRuntimeController.cs"
        };

        private static readonly Regex UnicodeEscapeRx = new Regex(
            @"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})",
            RegexOptions.Compiled);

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
                    while (i < len && source[i] != '\n') i++;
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

                        if (source[i] == '\n') sb.Append('\n');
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
                            if (source[i] == '"') { i++; break; }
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
                            if (source[i] == '"') { i++; break; }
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
                        if (source[i] == '\'') { i++; break; }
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

        private static List<string> ScanSourceFileForForbiddenStringGlyphs(string fullPath)
        {
            var violations = new List<string>();
            string fileName = Path.GetFileName(fullPath);
            string codeNoComments = StripCSharpComments(File.ReadAllText(fullPath, Encoding.UTF8));

            int lineNumber = 1;
            int i = 0;
            int len = codeNoComments.Length;

            while (i < len)
            {
                char ch = codeNoComments[i];
                if (ch == '\n')
                {
                    lineNumber++;
                    i++;
                    continue;
                }

                if (ch == '\'')
                {
                    i++;
                    while (i < len)
                    {
                        if (codeNoComments[i] == '\n') lineNumber++;
                        if (codeNoComments[i] == '\\' && i + 1 < len)
                        {
                            if (codeNoComments[i + 1] == '\n') lineNumber++;
                            i += 2;
                            continue;
                        }

                        if (codeNoComments[i] == '\'')
                        {
                            i++;
                            break;
                        }

                        i++;
                    }

                    continue;
                }

                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && codeNoComments[i - 1] == '@')
                        || (i >= 2 && ((codeNoComments[i - 2] == '@' && codeNoComments[i - 1] == '$')
                            || (codeNoComments[i - 2] == '$' && codeNoComments[i - 1] == '@')));
                    int startLine = lineNumber;
                    int bodyStart = i + 1;
                    i++;
                    while (i < len)
                    {
                        if (codeNoComments[i] == '\n') lineNumber++;
                        if (isVerbatim)
                        {
                            if (codeNoComments[i] == '"' && i + 1 < len && codeNoComments[i + 1] == '"')
                            {
                                i += 2;
                                continue;
                            }

                            if (codeNoComments[i] == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (codeNoComments[i] == '\\' && i + 1 < len)
                            {
                                if (codeNoComments[i + 1] == '\n') lineNumber++;
                                i += 2;
                                continue;
                            }

                            if (codeNoComments[i] == '"')
                            {
                                i++;
                                break;
                            }
                        }

                        i++;
                    }

                    int bodyLen = Math.Max(0, i - bodyStart - 1);
                    string body = bodyLen > 0 ? codeNoComments.Substring(bodyStart, bodyLen) : string.Empty;
                    string directHit = FindFirstForbiddenGlyph(body);
                    if (directHit != null)
                    {
                        violations.Add(fileName + ":" + startLine + " " + directHit);
                    }
                    else if (!isVerbatim)
                    {
                        foreach (Match m in UnicodeEscapeRx.Matches(body))
                        {
                            string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                            int cp = Convert.ToInt32(hex, 16);
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add(fileName + ":" + startLine + " escape U+" + cp.ToString("X4", CultureInfo.InvariantCulture));
                                break;
                            }
                        }
                    }

                    continue;
                }

                i++;
            }

            return violations;
        }

        [Test]
        public void CaveUnlocked_CoversAllUnlockSources_IncludingLivePlayerSquad()
        {
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveUnlocked(null, false, false));

            var fresh = new Chapter01TrilogyProgressState();
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveUnlocked(fresh, false, false));

            var byCaveFlag = new Chapter01TrilogyProgressState { CenarioBCaveUnlocked = true };
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(byCaveFlag, false, false));

            var byValeriusRecruited = new Chapter01TrilogyProgressState
            {
                CenarioBCaveUnlocked = false,
                ValeriusKorrRecruited = true
            };
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(byValeriusRecruited, false, false));

            var byPartyList = new Chapter01TrilogyProgressState
            {
                CenarioBCaveUnlocked = false,
                ValeriusKorrRecruited = false
            };
            byPartyList.PartyMemberIds.Add(PartyCompanionIds.ValeriusKorr);
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(byPartyList, false, false));

            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(fresh, true, false));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(null, true, false));

            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(fresh, false, true));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveUnlocked(null, false, true));
        }

        [Test]
        public void AutoEnterOnProximity_TriggersAtCaveMouth_AndRespectsAllSafetyGates()
        {
            const float grace = KharDunCaveEntryRules.ReturnGraceSeconds;

            Assert.IsTrue(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, 4.0f));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace + 1.0f, false, 5.2f));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, 0.0f));

            // Distance bounds and invalid values
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, 5.21f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, 6.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, -0.01f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, float.NaN));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, float.PositiveInfinity));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, false, float.NegativeInfinity));

            // Safety gates
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                false, false, false, false, false, false, true, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, true, false, false, false, false, true, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, true, false, false, false, true, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, true, false, false, true, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, true, false, true, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, true, true, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, false, grace, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace, true, 4.0f));

            // Scene grace timer bounds and invalid values
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, grace - 0.01f, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, 0.0f, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, float.NaN, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, float.PositiveInfinity, false, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, float.NegativeInfinity, false, 4.0f));
        }

        [Test]
        public void ReturnExitGuard_PreventsImmediateBounceBack_UntilHeroStepsOutsideRearmRadius()
        {
            Assert.IsTrue(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, 4.0f));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, 6.49f));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, float.NaN));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, float.PositiveInfinity));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, 6.5f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, 8.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldKeepReturnExitGuard(false, 1.0f));

            // Inside cave mouth after returning: guard holds and auto-enter stays blocked.
            bool guardWhileInside = KharDunCaveEntryRules.ShouldKeepReturnExitGuard(true, 4.5f);
            Assert.IsTrue(guardWhileInside);
            Assert.IsFalse(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, 5.0f, guardWhileInside, 4.5f));

            // Stepping out to rearm radius clears the guard; walking back in allows auto-enter.
            bool guardAfterExit = KharDunCaveEntryRules.ShouldKeepReturnExitGuard(guardWhileInside, 6.5f);
            Assert.IsFalse(guardAfterExit);
            Assert.IsTrue(KharDunCaveEntryRules.ShouldAutoEnterOnProximity(
                true, false, false, false, false, false, true, 5.0f, guardAfterExit, 4.5f));
        }

        [Test]
        public void LootPriority_DoesNotStealInteractPromptAtUnlockedCaveMouth_ButWorksElsewhere()
        {
            string[] caveSockets =
            {
                "Socket_CaveEntrance_Arch",
                "Trigger_ToCenarioB",
                "Socket_CaveEntrance_ToCenarioB"
            };

            for (int i = 0; i < caveSockets.Length; i++)
            {
                string socket = caveSockets[i];
                Assert.IsFalse(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, socket, 4.0f, 1.0f),
                    socket + " at 4.0m must not be stolen by loot at 1.0m.");
                Assert.IsFalse(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, socket, 6.8f, 1.0f),
                    socket + " at 6.8m must not be stolen by loot at 1.0m.");

                // Outside block radius -> closer loot can steal.
                Assert.IsTrue(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, socket, 6.9f, 1.0f),
                    socket + " at 6.9m should yield to loot at 1.0m.");
                Assert.IsTrue(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, socket, 8.0f, 1.0f),
                    socket + " at 8.0m should yield to loot at 1.0m.");

                // Cave locked / pending return / outside Cenario A -> closer loot can steal.
                Assert.IsTrue(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, false, socket, 4.0f, 1.0f),
                    socket + " when locked should yield to closer loot.");
                Assert.IsTrue(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(true, true, true, socket, 4.0f, 1.0f),
                    socket + " when pending return should yield to closer loot.");
                Assert.IsTrue(
                    KharDunCaveEntryRules.ShouldLootStealInteractable(false, false, true, socket, 4.0f, 1.0f),
                    socket + " outside Cenario A should yield to closer loot.");
            }

            // Non-cave targets follow standard closer-or-equal distance comparison.
            Assert.IsTrue(KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, "Socket_Chest_Mid", 4.0f, 1.0f));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, "Socket_Checkpoint_Juncao", 4.0f, 1.0f));
            Assert.IsTrue(KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, "Socket_Chest_Mid", 4.0f, 4.0f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, "Socket_Chest_Mid", 2.0f, 2.5f));
            Assert.IsFalse(KharDunCaveEntryRules.ShouldLootStealInteractable(true, false, true, "Socket_Checkpoint_Juncao", 3.0f, 5.0f));
        }

        [Test]
        public void CaveEntranceNameMatchers_RecognizeAllCanonicalSocketsAndArchProps()
        {
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceSocketName("Socket_CaveEntrance_Arch"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceSocketName("Trigger_ToCenarioB"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceSocketName("Socket_CaveEntrance_ToCenarioB"));

            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName("socket_caveentrance_arch"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName("cave_entrance_arch_khardun"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName("VFX_CaveEntrance_NeonPurpleRed"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName("Socket_Chest_Mid"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName("Socket_CrashedShip"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName(null));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceSocketName(string.Empty));

            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceHitName("Socket_CaveEntrance_Arch"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceHitName("Trigger_ToCenarioB"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceHitName("Socket_CaveEntrance_ToCenarioB"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceHitName("cave_entrance_arch_khardun"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceHitName("VFX_CaveEntrance_NeonPurpleRed"));
            Assert.IsTrue(KharDunCaveEntryRules.IsCaveEntranceHitName("vfx_caveentrance_neonpurplered"));

            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceHitName("Socket_Chest_Mid"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceHitName("Socket_CrashedShip"));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceHitName(null));
            Assert.IsFalse(KharDunCaveEntryRules.IsCaveEntranceHitName(string.Empty));
        }

        [Test]
        public void KharDunSceneRuntimeController_WiresCaveEntryPartialAndZeroForbiddenGlyphs()
        {
            string assetsRoot = ResolveGameAssetsRoot();

            string controllerPath = ResolveAssetPath(assetsRoot, "Scripts/Presentation/KharDunSceneRuntimeController.cs");
            string partialPath = ResolveAssetPath(assetsRoot, "Scripts/Presentation/KharDunSceneRuntimeController.CaveEntry.cs");
            string rulesPath = ResolveAssetPath(assetsRoot, "Scripts/Core/Story/KharDunCaveEntryRules.cs");

            Assert.IsTrue(File.Exists(controllerPath), "Missing file: " + controllerPath);
            Assert.IsTrue(File.Exists(partialPath), "Missing file: " + partialPath);
            Assert.IsTrue(File.Exists(rulesPath), "Missing file: " + rulesPath);

            string controllerCode = StripCSharpComments(File.ReadAllText(controllerPath, Encoding.UTF8));
            string partialCode = StripCSharpComments(File.ReadAllText(partialPath, Encoding.UTF8));

            string[] requiredControllerHooks =
            {
                "InitializeCaveEntryState",
                "TickCaveEntranceProximity",
                "ShouldLootStealInteractable",
                "ResolveVisiblePromptAnchor",
                "TryEnterCenarioBFromCenarioA",
                "TryHandleCenarioACaveClick"
            };

            for (int i = 0; i < requiredControllerHooks.Length; i++)
            {
                string hook = requiredControllerHooks[i];
                Assert.IsTrue(
                    Regex.IsMatch(controllerCode, @"\b" + Regex.Escape(hook) + @"\b"),
                    "KharDunSceneRuntimeController.cs must wire hook: " + hook);
            }

            string[] requiredPartialMembers =
            {
                "InitializeCaveEntryState",
                "TickCaveEntranceProximity",
                "ResolveVisiblePromptAnchor",
                "TryEnterCenarioBFromCenarioA",
                "TryHandleCenarioACaveClick",
                "RaycastNonAlloc"
            };

            for (int i = 0; i < requiredPartialMembers.Length; i++)
            {
                string member = requiredPartialMembers[i];
                Assert.IsTrue(
                    Regex.IsMatch(partialCode, @"\b" + Regex.Escape(member) + @"\b"),
                    "KharDunSceneRuntimeController.CaveEntry.cs must contain: " + member);
            }

            var glyphViolations = new List<string>();
            for (int i = 0; i < CaveEntryScriptRelativePaths.Length; i++)
            {
                string fullPath = ResolveAssetPath(assetsRoot, CaveEntryScriptRelativePaths[i]);
                Assert.IsTrue(File.Exists(fullPath), "Expected script missing: " + fullPath);
                glyphViolations.AddRange(ScanSourceFileForForbiddenStringGlyphs(fullPath));
            }

            Assert.IsEmpty(
                glyphViolations,
                "Forbidden Unicode emoji/icon glyphs found in cave entry scripts:\n"
                + string.Join("\n", glyphViolations));
        }
    }
}
