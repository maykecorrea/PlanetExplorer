using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class KoorDwarfEvacuationDialogueTests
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

        private static readonly Regex StandaloneEcoRegex = new Regex(@"\bECO\b", RegexOptions.IgnoreCase | RegexOptions.Compiled);
        private static readonly Regex UnicodeEscapeRegex = new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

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

        private static bool IsArabicPresentationForm(int cp)
        {
            return (cp >= 0xFB50 && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF);
        }

        private static void AssertCleanUiText(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Texto vazio em {context}.");
            Assert.IsFalse(StandaloneEcoRegex.IsMatch(value), $"Texto contem palavra isolada ECO em {context}: '{value}'.");
            StringAssert.DoesNotContain("{heroName}", value, $"Placeholder {{heroName}} nao interpolado em {context}.");
            StringAssert.DoesNotContain("{formattedTimer}", value, $"Placeholder {{formattedTimer}} nao interpolado em {context}.");
            StringAssert.DoesNotContain("{timer}", value, $"Placeholder {{timer}} nao interpolado em {context}.");

            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp), $"Glifo/emoji Unicode proibido U+{cp:X4} em {context}: '{value}'.");
                Assert.IsFalse(IsArabicPresentationForm(cp), $"Arabic Presentation Form proibida U+{cp:X4} em {context}: '{value}'.");
            }
        }

        private static string ResolveGameAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts"))) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets");
        }

        private static List<string> FindForbiddenUnicodeViolationsInScript(string filePath)
        {
            var violations = new List<string>();
            string[] lines = File.ReadAllLines(filePath);
            string fileName = Path.GetFileName(filePath);

            for (int lineIdx = 0; lineIdx < lines.Length; lineIdx++)
            {
                string line = lines[lineIdx];
                string trimmed = line.TrimStart();
                if (trimmed.StartsWith("//", StringComparison.Ordinal) || trimmed.StartsWith("*", StringComparison.Ordinal))
                    continue;

                int i = 0;
                int len = line.Length;
                while (i < len)
                {
                    if (i + 1 < len && line[i] == '/' && line[i + 1] == '/') break;
                    if (line[i] == '\'')
                    {
                        i += (i + 1 < len && line[i + 1] == '\\') ? 4 : 3;
                        continue;
                    }
                    if (line[i] == '"')
                    {
                        bool isVerbatim = (i >= 1 && line[i - 1] == '@')
                            || (i >= 2 && ((line[i - 2] == '@' && line[i - 1] == '$') || (line[i - 2] == '$' && line[i - 1] == '@')));
                        int j = i + 1;
                        while (j < len)
                        {
                            if (isVerbatim)
                            {
                                if (j + 1 < len && line[j] == '"' && line[j + 1] == '"') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            else
                            {
                                if (line[j] == '\\') { j += 2; continue; }
                                if (line[j] == '"') { j++; break; }
                            }
                            j++;
                        }
                        string body = j > i + 1 ? line.Substring(i + 1, Math.Max(0, j - i - 2)) : string.Empty;
                        for (int k = 0; k < body.Length; k++)
                        {
                            int cp = char.IsHighSurrogate(body, k) && k + 1 < body.Length && char.IsLowSurrogate(body, k + 1)
                                ? char.ConvertToUtf32(body, k++)
                                : body[k];
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} U+{cp:X4}");
                                break;
                            }
                        }
                        foreach (Match m in UnicodeEscapeRegex.Matches(body))
                        {
                            string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                            int escCp = Convert.ToInt32(hex, 16);
                            if (IsForbiddenIconCodePoint(escCp))
                            {
                                violations.Add($"{fileName}:{lineIdx + 1} escape U+{escCp:X4}");
                                break;
                            }
                        }
                        i = j;
                        continue;
                    }
                    i++;
                }
            }
            return violations;
        }

        private static bool ContainsAny(string text, params string[] terms)
        {
            foreach (string term in terms)
            {
                if (text.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        [Test]
        public void Catalog_BuildDialogueLines_All7Languages_SixAlternatingTurns_LocalizedGratitude_CleanText()
        {
            Assert.AreEqual("npc_koor_dwarf", KoorDwarfEvacuationDialogueCatalog.DwarfPortraitKey);
            Assert.AreEqual("hero", KoorDwarfEvacuationDialogueCatalog.HeroPortraitKey);

            var expectedPortraits = new[]
            {
                "npc_koor_dwarf", "hero",
                "npc_koor_dwarf", "hero",
                "npc_koor_dwarf", "hero"
            };

            var turn0Texts = new HashSet<string>(StringComparer.Ordinal);
            var fullScripts = new HashSet<string>(StringComparer.Ordinal);

            foreach (GameLanguage lang in AllLanguages)
            {
                const string heroName = "Lyra";
                var lines = KoorDwarfEvacuationDialogueCatalog.BuildDialogueLines(lang, heroName);
                Assert.NotNull(lines, $"Lista nula em {lang}.");
                Assert.AreEqual(6, lines.Count, $"Esperados exatamente 6 turnos em {lang}.");

                string dwarfSpeaker = KoorDwarfEvacuationDialogueCatalog.GetDwarfSpeakerName(lang);
                AssertCleanUiText(dwarfSpeaker, $"GetDwarfSpeakerName({lang})");

                string combinedScript = string.Empty;
                for (int i = 0; i < lines.Count; i++)
                {
                    var line = lines[i];
                    Assert.NotNull(line, $"Linha {i} nula em {lang}.");
                    Assert.AreEqual(expectedPortraits[i], line.PortraitKey, $"PortraitKey incorreto no turno {i} ({lang}).");
                    AssertCleanUiText(line.Speaker, $"Speaker[{i}] ({lang})");
                    AssertCleanUiText(line.Text, $"Text[{i}] ({lang})");

                    bool isDwarf = (i % 2) == 0;
                    Assert.AreEqual(isDwarf ? dwarfSpeaker : heroName, line.Speaker, $"Speaker incorreto no turno {i} ({lang}).");
                    combinedScript += line.Text + "\n";
                }

                StringAssert.Contains(heroName, lines[0].Text, $"Turno 1 deve interpolar heroName em {lang}.");
                StringAssert.Contains(heroName, lines[4].Text, $"Turno 5 deve interpolar heroName em {lang}.");

                Assert.IsTrue(turn0Texts.Add(lines[0].Text), $"Turno 1 duplicado entre idiomas ({lang}).");
                Assert.IsTrue(fullScripts.Add(combinedScript), $"Roteiro duplicado entre idiomas ({lang}).");

                string dwarfCombined = lines[0].Text + " " + lines[2].Text + " " + lines[4].Text;
                switch (lang)
                {
                    case GameLanguage.BR:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "obrigad", "salvou", "salvar"), $"BR sem gratidao esperada: {dwarfCombined}");
                        break;
                    case GameLanguage.PT:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "obrigad", "salvou", "salvar"), $"PT sem gratidao esperada: {dwarfCombined}");
                        break;
                    case GameLanguage.EN:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "thank"), $"EN sem gratidao esperada: {dwarfCombined}");
                        break;
                    case GameLanguage.FR:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "merci"), $"FR sem gratidao esperada: {dwarfCombined}");
                        break;
                    case GameLanguage.AL:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "danke"), $"AL sem gratidao esperada: {dwarfCombined}");
                        break;
                    case GameLanguage.CH:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "谢谢", "感谢"), $"CH sem gratidao esperada: {dwarfCombined}");
                        break;
                    case GameLanguage.AR:
                        Assert.IsTrue(ContainsAny(dwarfCombined, "شكر"), $"AR sem gratidao esperada: {dwarfCombined}");
                        break;
                }
            }

            Assert.AreEqual(7, turn0Texts.Count);
            Assert.AreEqual(7, fullScripts.Count);
        }

        [Test]
        public void Catalog_BuildDialogueLines_HandlesNullBlankAndTrimmedHeroName_AcrossAll7Languages()
        {
            foreach (GameLanguage lang in AllLanguages)
            {
                var fromNull = KoorDwarfEvacuationDialogueCatalog.BuildDialogueLines(lang, null);
                var fromBlank = KoorDwarfEvacuationDialogueCatalog.BuildDialogueLines(lang, "   ");
                var fromPadded = KoorDwarfEvacuationDialogueCatalog.BuildDialogueLines(lang, "  Kael  ");

                Assert.AreEqual(6, fromNull.Count);
                Assert.AreEqual(6, fromBlank.Count);
                Assert.AreEqual(6, fromPadded.Count);

                string fallbackHero = fromNull[1].Speaker;
                AssertCleanUiText(fallbackHero, $"FallbackHero({lang})");
                Assert.AreEqual(fallbackHero, fromBlank[1].Speaker, $"Fallback null/blank divergiu em {lang}.");
                Assert.AreEqual(fallbackHero, fromNull[3].Speaker);
                Assert.AreEqual(fallbackHero, fromNull[5].Speaker);
                StringAssert.Contains(fallbackHero, fromNull[0].Text, $"Fallback ausente no turno 1 ({lang}).");
                StringAssert.Contains(fallbackHero, fromNull[4].Text, $"Fallback ausente no turno 5 ({lang}).");
                Assert.AreEqual(fromNull[0].Text, fromBlank[0].Text);

                Assert.AreEqual("Kael", fromPadded[1].Speaker, $"heroName deveria ter Trim em {lang}.");
                StringAssert.Contains("Kael", fromPadded[0].Text);
                StringAssert.DoesNotContain("  Kael  ", fromPadded[0].Text);
            }
        }

        [Test]
        public void Catalog_AllUiHelperMethods_AreNonEmptyDistinctEcoFreeAndGlyphClean()
        {
            var dwarfNames = new HashSet<string>(StringComparer.Ordinal);
            var pausedBadges = new HashSet<string>(StringComparer.Ordinal);
            var pausedSubtitles = new HashSet<string>(StringComparer.Ordinal);
            var alertKickers = new HashSet<string>(StringComparer.Ordinal);
            var titlePausedSet = new HashSet<string>(StringComparer.Ordinal);
            var titleRunningSet = new HashSet<string>(StringComparer.Ordinal);
            var subAwaitSet = new HashSet<string>(StringComparer.Ordinal);
            var subRunSet = new HashSet<string>(StringComparer.Ordinal);
            var afterTalkSet = new HashSet<string>(StringComparer.Ordinal);
            var promptSet = new HashSet<string>(StringComparer.Ordinal);

            foreach (GameLanguage lang in AllLanguages)
            {
                string dwarfName = KoorDwarfEvacuationDialogueCatalog.GetDwarfSpeakerName(lang);
                string badge = KoorDwarfEvacuationDialogueCatalog.GetPausedBadgeLabel(lang);
                string pausedSub = KoorDwarfEvacuationDialogueCatalog.GetPausedBannerSubtitle(lang);
                string kicker = KoorDwarfEvacuationDialogueCatalog.GetEvacuationAlertKicker(lang);
                string titlePaused = KoorDwarfEvacuationDialogueCatalog.GetEvacuationBannerTitle(lang, "01:48", true);
                string titleRunning = KoorDwarfEvacuationDialogueCatalog.GetEvacuationBannerTitle(lang, "01:48", false);
                string titleFallback = KoorDwarfEvacuationDialogueCatalog.GetEvacuationBannerTitle(lang, "  ", false);
                string subAwait = KoorDwarfEvacuationDialogueCatalog.GetEvacuationRunSubtitle(lang, true);
                string subRun = KoorDwarfEvacuationDialogueCatalog.GetEvacuationRunSubtitle(lang, false);
                string toast = KoorDwarfEvacuationDialogueCatalog.GetAfterTalkToast(lang);
                string prompt = KoorDwarfEvacuationDialogueCatalog.GetDwarfInteractPromptLabel(lang);

                AssertCleanUiText(dwarfName, $"GetDwarfSpeakerName({lang})");
                AssertCleanUiText(badge, $"GetPausedBadgeLabel({lang})");
                AssertCleanUiText(pausedSub, $"GetPausedBannerSubtitle({lang})");
                AssertCleanUiText(kicker, $"GetEvacuationAlertKicker({lang})");
                AssertCleanUiText(titlePaused, $"GetEvacuationBannerTitle({lang}, paused:true)");
                AssertCleanUiText(titleRunning, $"GetEvacuationBannerTitle({lang}, paused:false)");
                AssertCleanUiText(titleFallback, $"GetEvacuationBannerTitle({lang}, blank)");
                AssertCleanUiText(subAwait, $"GetEvacuationRunSubtitle({lang}, awaiting:true)");
                AssertCleanUiText(subRun, $"GetEvacuationRunSubtitle({lang}, awaiting:false)");
                AssertCleanUiText(toast, $"GetAfterTalkToast({lang})");
                AssertCleanUiText(prompt, $"GetDwarfInteractPromptLabel({lang})");

                StringAssert.Contains("01:48", titlePaused);
                StringAssert.Contains("01:48", titleRunning);
                StringAssert.Contains("00:00", titleFallback);
                Assert.AreNotEqual(titlePaused, titleRunning, $"Titulo pausado e ativo devem diferir em {lang}.");
                Assert.AreNotEqual(subAwait, subRun, $"Subtitulo awaiting e run devem diferir em {lang}.");

                dwarfNames.Add(dwarfName);
                Assert.IsTrue(pausedBadges.Add(badge), $"GetPausedBadgeLabel duplicado em {lang}.");
                Assert.IsTrue(pausedSubtitles.Add(pausedSub), $"GetPausedBannerSubtitle duplicado em {lang}.");
                Assert.IsTrue(alertKickers.Add(kicker), $"GetEvacuationAlertKicker duplicado em {lang}.");
                Assert.IsTrue(titlePausedSet.Add(titlePaused), $"GetEvacuationBannerTitle(true) duplicado em {lang}.");
                Assert.IsTrue(titleRunningSet.Add(titleRunning), $"GetEvacuationBannerTitle(false) duplicado em {lang}.");
                Assert.IsTrue(subAwaitSet.Add(subAwait), $"GetEvacuationRunSubtitle(true) duplicado em {lang}.");
                Assert.IsTrue(subRunSet.Add(subRun), $"GetEvacuationRunSubtitle(false) duplicado em {lang}.");
                Assert.IsTrue(afterTalkSet.Add(toast), $"GetAfterTalkToast duplicado em {lang}.");
                Assert.IsTrue(promptSet.Add(prompt), $"GetDwarfInteractPromptLabel duplicado em {lang}.");
            }

            Assert.GreaterOrEqual(dwarfNames.Count, 6, "Nomes do Anao devem ser distintos nos idiomas (BR/PT podem coincidir).");
            Assert.AreEqual(7, pausedBadges.Count);
            Assert.AreEqual(7, pausedSubtitles.Count);
            Assert.AreEqual(7, alertKickers.Count);
            Assert.AreEqual(7, titlePausedSet.Count);
            Assert.AreEqual(7, titleRunningSet.Count);
            Assert.AreEqual(7, subAwaitSet.Count);
            Assert.AreEqual(7, subRunSet.Count);
            Assert.AreEqual(7, afterTalkSet.Count);
            Assert.AreEqual(7, promptSet.Count);
        }

        [Test]
        public void ValeriusEncounterDialogue_RoleOf_ClassifiesAll7LanguageDwarfAndHeroTurns()
        {
            foreach (GameLanguage lang in AllLanguages)
            {
                var lines = KoorDwarfEvacuationDialogueCatalog.BuildDialogueLines(lang, "Aria");
                Assert.AreEqual(6, lines.Count);

                Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(lines[0]), $"Turno 0 deveria ser Mentor em {lang}.");
                Assert.AreEqual(EncounterSpeakerRole.Hero, ValeriusEncounterDialogue.RoleOf(lines[1]), $"Turno 1 deveria ser Hero em {lang}.");
                Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(lines[2]), $"Turno 2 deveria ser Mentor em {lang}.");
                Assert.AreEqual(EncounterSpeakerRole.Hero, ValeriusEncounterDialogue.RoleOf(lines[3]), $"Turno 3 deveria ser Hero em {lang}.");
                Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(lines[4]), $"Turno 4 deveria ser Mentor em {lang}.");
                Assert.AreEqual(EncounterSpeakerRole.Hero, ValeriusEncounterDialogue.RoleOf(lines[5]), $"Turno 5 deveria ser Hero em {lang}.");
            }

            Assert.AreEqual(EncounterSpeakerRole.Narrator, ValeriusEncounterDialogue.RoleOf(null));
            Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(new Chapter01DialogueLine { Speaker = "Valerius Korr" }));
            Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(new Chapter01DialogueLine { Speaker = "Gurim Korr" }));
            Assert.AreEqual(EncounterSpeakerRole.Narrator, ValeriusEncounterDialogue.RoleOf(new Chapter01DialogueLine { Speaker = "Crônicas de ANU" }));
            Assert.AreEqual(EncounterSpeakerRole.Narrator, ValeriusEncounterDialogue.RoleOf(new Chapter01DialogueLine { PortraitKey = "narrator", Speaker = "Anything" }));
            Assert.AreEqual(EncounterSpeakerRole.Mentor, ValeriusEncounterDialogue.RoleOf(new Chapter01DialogueLine { PortraitKey = "npc_koor_dwarf", Speaker = "Unknown Localized" }));
            Assert.AreEqual(EncounterSpeakerRole.Hero, ValeriusEncounterDialogue.RoleOf(new Chapter01DialogueLine { PortraitKey = "hero", Speaker = "Custom Name" }));
        }

        [Test]
        public void CenarioCBossDilemma_PauseDuringDwarfDialogue_PreservesRemainingSecondsAndResumesCleanly()
        {
            var state = new KharDunCenarioCBossDilemmaState();
            state.OnEnterBossArena();
            state.OnBossDefeated();
            state.OnTremorVideoFinishedStartCollapse();
            state.OnTremorVideoFinished();

            Assert.IsTrue(state.TryChooseOption(CenarioCDilemmaChoice.SaveCidadeDoKoor, out string chooseMsg));
            Assert.IsFalse(string.IsNullOrWhiteSpace(chooseMsg));
            Assert.IsTrue(state.AwaitingDwarfEvacuationTalk);
            Assert.IsFalse(state.DwarfEvacuationTalked);
            Assert.IsTrue(state.EvacuationCountdownActive);
            Assert.AreEqual(120.0f, state.RemainingEvacuationSeconds, 0.001f);

            // Jogador corre 12s ate o Anao
            Assert.IsFalse(state.TickEvacuationEscape(12.0f));
            Assert.AreEqual(108.0f, state.RemainingEvacuationSeconds, 0.001f);

            // Durante o dialogo nao chamamos TickEvacuationEscape (e ticks nao-positivos sao no-op)
            Assert.IsFalse(state.TickEvacuationEscape(0.0f));
            Assert.IsFalse(state.TickEvacuationEscape(-3.5f));
            Assert.AreEqual(108.0f, state.RemainingEvacuationSeconds, 0.001f);
            Assert.IsTrue(state.AwaitingDwarfEvacuationTalk);
            Assert.IsFalse(state.DwarfEvacuationTalked);

            // Ao terminar o dialogo: inicia evacuacao mantendo os exatos 108.0s restantes
            Assert.IsTrue(state.TryStartDwarfEvacuationCountdown(out string talkMsg));
            Assert.IsFalse(string.IsNullOrWhiteSpace(talkMsg));
            Assert.AreEqual(108.0f, state.RemainingEvacuationSeconds, 0.001f);
            Assert.IsTrue(state.DwarfEvacuationTalked);
            Assert.IsFalse(state.AwaitingDwarfEvacuationTalk);
            Assert.IsTrue(state.EvacuationCountdownActive);
            Assert.IsTrue(state.IsCavernCollapsing);

            // Chamada repetida nao reseta nem altera estado
            Assert.IsFalse(state.TryStartDwarfEvacuationCountdown(out _));
            Assert.AreEqual(108.0f, state.RemainingEvacuationSeconds, 0.001f);

            // Retoma contagem e desconta mais 8s -> 100.0s
            Assert.IsFalse(state.TickEvacuationEscape(8.0f));
            Assert.AreEqual(100.0f, state.RemainingEvacuationSeconds, 0.001f);

            // Esgotar os 100s restantes dispara TimedOutDeath
            Assert.IsTrue(state.TickEvacuationEscape(100.0f));
            Assert.AreEqual(0.0f, state.RemainingEvacuationSeconds, 0.001f);
            Assert.AreEqual(CenarioCBossSequencePhase.TimedOutDeath, state.Phase);
            Assert.IsFalse(state.EvacuationCountdownActive);
            Assert.IsFalse(state.BossDefeated);
        }

        [Test]
        public void StaticGuards_TouchedEvacuationFiles_HaveCleanUnicodeAndRequiredWiring()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");

            string catalogPath = Path.Combine(scriptsRoot, "Core", "Localization", "KoorDwarfEvacuationDialogueCatalog.cs");
            string rolePath = Path.Combine(scriptsRoot, "Core", "Story", "ValeriusEncounterDialogue.cs");
            string balloonPath = Path.Combine(scriptsRoot, "Presentation", "SpeechBalloonDialogueOverlay.cs");
            string rocksPath = Path.Combine(scriptsRoot, "Presentation", "World", "CavernCollapseFallingRocksController.cs");
            string evacHudPath = Path.Combine(scriptsRoot, "Presentation", "CenarioCSlowMoDilemmaOverlay.cs");
            string jackpotPath = Path.Combine(scriptsRoot, "Presentation", "UI", "JackpotCollectorBannerHud.cs");
            string runtimePath = Path.Combine(scriptsRoot, "Presentation", "KharDunSceneRuntimeController.cs");
            string voicePath = Path.Combine(scriptsRoot, "Backend", "VoiceLineService.cs");

            string[] allFiles =
            {
                catalogPath, rolePath, balloonPath, rocksPath,
                evacHudPath, jackpotPath, runtimePath, voicePath
            };

            var violations = new List<string>();
            foreach (string file in allFiles)
            {
                Assert.IsTrue(File.Exists(file), $"Arquivo esperado ausente: {file}");
                violations.AddRange(FindForbiddenUnicodeViolationsInScript(file));
            }
            Assert.IsEmpty(violations,
                "Encontrados emojis/escapes Unicode proibidos nos arquivos de evacuacao:\n" + string.Join("\n", violations));

            string rocksSrc = File.ReadAllText(rocksPath);
            StringAssert.Contains("SetPaused", rocksSrc);
            StringAssert.Contains("IsPaused", rocksSrc);

            string evacHudSrc = File.ReadAllText(evacHudPath);
            StringAssert.Contains("IsAnyEvacuationHudVisible", evacHudSrc);
            StringAssert.Contains("bool paused", evacHudSrc);

            string jackpotSrc = File.ReadAllText(jackpotPath);
            StringAssert.Contains("IsAnyEvacuationHudVisible", jackpotSrc);
            StringAssert.Contains("AnyActive", jackpotSrc);

            string runtimeSrc = File.ReadAllText(runtimePath);
            StringAssert.Contains("StartDwarfEvacuationGratitudeDialogue", runtimeSrc);
            StringAssert.Contains("CancelGlobalShake", runtimeSrc);
            StringAssert.Contains("SetPaused(true)", runtimeSrc);
            StringAssert.Contains("SetPaused(false)", runtimeSrc);
        }
    }
}
