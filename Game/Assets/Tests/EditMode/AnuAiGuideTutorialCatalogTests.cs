using System;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class AnuAiGuideTutorialCatalogTests
    {
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN,
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.CH,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.AR
        };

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

        private static void AssertCleanText(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Texto vazio em {context}");
            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value[i]) && i + 1 < value.Length
                    ? char.ConvertToUtf32(value[i], value[i + 1])
                    : value[i];
                if (char.IsHighSurrogate(value[i])) i++;
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo Unicode proibido U+{cp:X4} encontrado em {context}: '{value}'");
            }
        }

        private static readonly string[] ForbiddenLegacyGuideTokens =
        {
            "SYRAA",
            "forjada em cristal",
            "sua guia primordial",
            "votre guide primordiale",
            "Ur-Führerin",
            "مرشدتك"
        };

        private static void AssertNoSyraaPrefix(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Texto vazio em {context}");
            string trimmed = value.TrimStart();
            Assert.IsFalse(
                trimmed.StartsWith("SYRAA:", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRAA :", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRAA\uFF1A", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRAA \uFF1A", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRON:", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRON :", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRON\uFF1A", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRON \uFF1A", StringComparison.OrdinalIgnoreCase),
                $"Prefixo 'SYRAA:' ou 'SYRON:' proibido em fala de {context}: '{value}'");
        }

        private static void AssertNoLegacySyraaOrFeminineGuideText(string value, string context)
        {
            if (string.IsNullOrEmpty(value)) return;
            foreach (string token in ForbiddenLegacyGuideTokens)
            {
                Assert.IsFalse(
                    value.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0,
                    $"Token legado/feminino '{token}' proibido em {context}: '{value}'");
            }
        }

        private static int GetMinSpokenLength(GameLanguage lang)
        {
            return (lang == GameLanguage.CH || lang == GameLanguage.AR) ? 12 : 28;
        }

        private static void AssertFileContains(string path, params string[] expectedTokens)
        {
            Assert.IsTrue(File.Exists(path), $"Arquivo ausente para guarda estatica: {path}");
            string content = File.ReadAllText(path);
            foreach (string token in expectedTokens)
            {
                Assert.IsTrue(
                    content.IndexOf(token, StringComparison.Ordinal) >= 0,
                    $"Token obrigatorio '{token}' ausente em {path}");
            }
        }

        private static string ResolveResourcesDir()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources");
        }

        [Test]
        public void SpaceFlightTutorial_All8Steps_All7Languages_AreCompleteAndGlyphSafe()
        {
            Assert.AreEqual(8, AnuAiGuideTutorialCatalog.SpaceFlightStepCount);

            var audioIds = new HashSet<string>(StringComparer.Ordinal);
            int totalSpokenLines = 0;
            foreach (var lang in AllLanguages)
            {
                int minLen = GetMinSpokenLength(lang);
                var seenLines = new HashSet<string>(StringComparer.Ordinal);
                AssertCleanText(AnuAiGuideTutorialCatalog.GetGuideRoleTitle(lang), $"RoleTitle[{lang}]");

                var ui = AnuAiGuideTutorialCatalog.GetSpaceFlightUiText(lang);
                AssertCleanText(ui.HeaderKicker, $"Ui[{lang}].HeaderKicker");
                AssertCleanText(ui.HeaderTitle, $"Ui[{lang}].HeaderTitle");
                AssertCleanText(ui.StepWord, $"Ui[{lang}].StepWord");
                AssertCleanText(ui.PrevLabel, $"Ui[{lang}].PrevLabel");
                AssertCleanText(ui.NextLabel, $"Ui[{lang}].NextLabel");
                AssertCleanText(ui.SkipLabel, $"Ui[{lang}].SkipLabel");
                AssertCleanText(ui.LaunchLabel, $"Ui[{lang}].LaunchLabel");
                AssertCleanText(ui.OpenSettingsLabel, $"Ui[{lang}].OpenSettingsLabel");
                AssertCleanText(ui.ManualToggleShow, $"Ui[{lang}].ManualToggleShow");
                AssertCleanText(ui.ManualToggleHide, $"Ui[{lang}].ManualToggleHide");
                AssertCleanText(ui.ManeuverPendingLabel, $"Ui[{lang}].ManeuverPendingLabel");
                AssertCleanText(ui.ManeuverDoneLabel, $"Ui[{lang}].ManeuverDoneLabel");
                AssertCleanText(ui.SensHeader, $"Ui[{lang}].SensHeader");
                AssertCleanText(ui.PresetSmooth, $"Ui[{lang}].PresetSmooth");
                AssertCleanText(ui.PresetDefault, $"Ui[{lang}].PresetDefault");
                AssertCleanText(ui.PresetAgile, $"Ui[{lang}].PresetAgile");
                AssertCleanText(ui.PresetFighter, $"Ui[{lang}].PresetFighter");
                AssertCleanText(ui.VoiceHint, $"Ui[{lang}].VoiceHint");
                AssertCleanText(ui.Card1Title, $"Ui[{lang}].Card1Title");
                AssertCleanText(ui.Card1Body, $"Ui[{lang}].Card1Body");
                AssertCleanText(ui.Card2Title, $"Ui[{lang}].Card2Title");
                AssertCleanText(ui.Card2Body, $"Ui[{lang}].Card2Body");
                AssertCleanText(ui.Card3Title, $"Ui[{lang}].Card3Title");
                AssertCleanText(ui.Card3Body, $"Ui[{lang}].Card3Body");
                AssertCleanText(ui.Card4Title, $"Ui[{lang}].Card4Title");
                AssertCleanText(ui.Card4Body, $"Ui[{lang}].Card4Body");

                for (int i = 0; i < AnuAiGuideTutorialCatalog.SpaceFlightStepCount; i++)
                {
                    var step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(i, lang);
                    Assert.AreEqual(i, step.Index);
                    AssertCleanText(step.AudioId, $"Step[{i},{lang}].AudioId");
                    AssertCleanText(step.KeyBadge, $"Step[{i},{lang}].KeyBadge");
                    AssertCleanText(step.Title, $"Step[{i},{lang}].Title");
                    AssertCleanText(step.SpokenLine, $"Step[{i},{lang}].SpokenLine");
                    AssertNoSyraaPrefix(step.SpokenLine, $"SpaceFlight[{i},{lang}].SpokenLine");
                    Assert.GreaterOrEqual(step.SpokenLine.Length, minLen,
                        $"Fala curta demais em SpaceFlight[{i},{lang}]: len={step.SpokenLine.Length} < {minLen}");
                    Assert.IsTrue(seenLines.Add(step.SpokenLine),
                        $"Fala duplicada em SpaceFlight[{lang}] passo {i}: '{step.SpokenLine}'");
                    AssertCleanText(step.PracticeHint, $"Step[{i},{lang}].PracticeHint");
                    if (i < AnuAiGuideTutorialCatalog.SpaceFlightStepCount - 1)
                        AssertCleanText(step.CompletePraise, $"Step[{i},{lang}].CompletePraise");
                    if (lang == GameLanguage.BR)
                        Assert.IsTrue(audioIds.Add(step.AudioId), $"AudioId duplicado: {step.AudioId}");
                    totalSpokenLines++;
                }
            }

            Assert.AreEqual(AnuAiGuideTutorialCatalog.SpaceFlightStepCount, audioIds.Count);
            Assert.AreEqual(8 * 7, totalSpokenLines);
            Assert.AreEqual(AnuAiGuideExpression.Proud,
                AnuAiGuideTutorialCatalog.GetSpaceFlightStep(7, GameLanguage.BR).Expression);
            Assert.AreEqual(SpaceFlightTutorialTriggerKind.FreeCursor,
                AnuAiGuideTutorialCatalog.GetSpaceFlightStep(2, GameLanguage.EN).TriggerKind);
        }

        [Test]
        public void All6Tutorials_58Steps_All7Languages_Have406UniqueCompleteVoiceLines()
        {
            var expectedCounts = new Dictionary<AnuAiCompanionTutorialId, int>
            {
                { AnuAiCompanionTutorialId.Gameplay, 12 },
                { AnuAiCompanionTutorialId.GlobalChat, 13 },
                { AnuAiCompanionTutorialId.LevelUpPoints, 13 },
                { AnuAiCompanionTutorialId.PartnerAi, 7 },
                { AnuAiCompanionTutorialId.TerraNovaRts, 5 }
            };

            Assert.AreEqual(8, AnuAiGuideTutorialCatalog.SpaceFlightStepCount);

            var globalAudioIds = new HashSet<string>(StringComparer.Ordinal);
            int totalSteps = 0;
            int totalSpokenLines = 0;

            // SpaceFlight (8 steps)
            totalSteps += AnuAiGuideTutorialCatalog.SpaceFlightStepCount;
            foreach (var lang in AllLanguages)
            {
                int minLen = GetMinSpokenLength(lang);
                var seenLines = new HashSet<string>(StringComparer.Ordinal);
                for (int step = 0; step < AnuAiGuideTutorialCatalog.SpaceFlightStepCount; step++)
                {
                    var info = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(step, lang);
                    AssertCleanText(info.AudioId, $"SpaceFlight[{step},{lang}].AudioId");
                    AssertCleanText(info.SpokenLine, $"SpaceFlight[{step},{lang}].SpokenLine");
                    AssertNoSyraaPrefix(info.SpokenLine, $"SpaceFlight[{step},{lang}].SpokenLine");
                    Assert.GreaterOrEqual(info.SpokenLine.Length, minLen,
                        $"Fala curta demais em SpaceFlight[{step},{lang}]: len={info.SpokenLine.Length} < {minLen}");
                    Assert.IsTrue(seenLines.Add(info.SpokenLine),
                        $"Fala duplicada em SpaceFlight[{lang}] passo {step}");
                    if (lang == GameLanguage.BR)
                        Assert.IsTrue(globalAudioIds.Add(info.AudioId), $"AudioId global duplicado: {info.AudioId}");
                    totalSpokenLines++;
                }
            }

            // All 5 companion tutorials (12 + 13 + 13 + 7 + 5 = 50 steps)
            int companionStepsSum = 0;
            foreach (var kv in expectedCounts)
            {
                var id = kv.Key;
                int count = AnuAiGuideTutorialCatalog.GetCompanionStepCount(id);
                Assert.AreEqual(kv.Value, count, $"Contagem inesperada de passos para {id}");
                companionStepsSum += count;
                totalSteps += count;

                foreach (var lang in AllLanguages)
                {
                    int minLen = GetMinSpokenLength(lang);
                    var seenLines = new HashSet<string>(StringComparer.Ordinal);
                    for (int step = 0; step < count; step++)
                    {
                        var info = AnuAiGuideTutorialCatalog.GetCompanionLine(id, step, lang);
                        AssertCleanText(info.AudioId, $"Companion[{id},{step},{lang}].AudioId");
                        AssertCleanText(info.SpokenLine, $"Companion[{id},{step},{lang}].SpokenLine");
                        AssertNoSyraaPrefix(info.SpokenLine, $"Companion[{id},{step},{lang}].SpokenLine");
                        Assert.GreaterOrEqual(info.SpokenLine.Length, minLen,
                            $"Fala curta demais em Companion[{id},{step},{lang}]: len={info.SpokenLine.Length} < {minLen}");
                        Assert.IsTrue(seenLines.Add(info.SpokenLine),
                            $"Fala duplicada em Companion[{id},{lang}] passo {step}: '{info.SpokenLine}'");
                        if (lang == GameLanguage.BR)
                            Assert.IsTrue(globalAudioIds.Add(info.AudioId), $"AudioId global duplicado: {info.AudioId}");
                        totalSpokenLines++;
                    }
                }
            }

            Assert.AreEqual(50, companionStepsSum);
            Assert.AreEqual(58, totalSteps);
            Assert.AreEqual(58, globalAudioIds.Count);
            Assert.AreEqual(406, totalSpokenLines);
        }

        [Test]
        public void SyraaVoiceWiring_StaticGuard_ServerOverlaysAndClientService()
        {
            string resDir = ResolveResourcesDir();
            string assetsDir = Path.GetFullPath(Path.Combine(resDir, ".."));
            string repoRoot = Path.GetFullPath(Path.Combine(assetsDir, "..", ".."));

            AssertFileContains(
                Path.Combine(repoRoot, "Server", "elevenlabs_voice.mjs"),
                "syraa_anu_ai",
                "gender: 'male'",
                "JBFqnCBsd6RMkjVDRZzb");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Presentation", "Party", "PartnerAiTutorialOverlay.cs"),
                "playVoice: true",
                "StopVoiceAndReset()");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "GlobalChatTutorial.cs"),
                "playVoice: true",
                "StopVoiceAndReset()",
                "DetachFromPanelEvent");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "LevelUpPointsTutorial.cs"),
                "playVoice: true",
                "StopVoiceAndReset()",
                "DetachFromPanelEvent");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "GameplayTutorialOverlay.cs"),
                "StopVoiceAndReset()");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "SpaceFlightTutorialOverlay.cs"),
                "DetachFromPanelEvent");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Presentation", "SquadBattle", "TerraNovaRtsHudOverlay.cs"),
                "AnuAiCompanionTutorialId.TerraNovaRts",
                "VoiceLineService");

            AssertFileContains(
                Path.Combine(assetsDir, "Scripts", "Backend", "VoiceLineService.cs"),
                "SanitizeTextForSpeech",
                "\"syraa_anu_ai\"");
        }

        [Test]
        public void GuideIdentity_IsMaleSyron_AndAll7LanguagesHaveNoLegacySyraaOrFeminineCopy()
        {
            Assert.AreEqual("SYRON", AnuAiGuideTutorialCatalog.GuideName);

            foreach (var lang in AllLanguages)
            {
                AssertNoLegacySyraaOrFeminineGuideText(AnuAiGuideTutorialCatalog.GetGuideRoleTitle(lang), $"RoleTitle[{lang}]");

                var ui = AnuAiGuideTutorialCatalog.GetSpaceFlightUiText(lang);
                AssertNoLegacySyraaOrFeminineGuideText(ui.HeaderKicker, $"Ui[{lang}].HeaderKicker");
                AssertNoLegacySyraaOrFeminineGuideText(ui.HeaderTitle, $"Ui[{lang}].HeaderTitle");
                AssertNoLegacySyraaOrFeminineGuideText(ui.StepWord, $"Ui[{lang}].StepWord");
                AssertNoLegacySyraaOrFeminineGuideText(ui.PrevLabel, $"Ui[{lang}].PrevLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.NextLabel, $"Ui[{lang}].NextLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.SkipLabel, $"Ui[{lang}].SkipLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.LaunchLabel, $"Ui[{lang}].LaunchLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.OpenSettingsLabel, $"Ui[{lang}].OpenSettingsLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.ManualToggleShow, $"Ui[{lang}].ManualToggleShow");
                AssertNoLegacySyraaOrFeminineGuideText(ui.ManualToggleHide, $"Ui[{lang}].ManualToggleHide");
                AssertNoLegacySyraaOrFeminineGuideText(ui.ManeuverPendingLabel, $"Ui[{lang}].ManeuverPendingLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.ManeuverDoneLabel, $"Ui[{lang}].ManeuverDoneLabel");
                AssertNoLegacySyraaOrFeminineGuideText(ui.SensHeader, $"Ui[{lang}].SensHeader");
                AssertNoLegacySyraaOrFeminineGuideText(ui.PresetSmooth, $"Ui[{lang}].PresetSmooth");
                AssertNoLegacySyraaOrFeminineGuideText(ui.PresetDefault, $"Ui[{lang}].PresetDefault");
                AssertNoLegacySyraaOrFeminineGuideText(ui.PresetAgile, $"Ui[{lang}].PresetAgile");
                AssertNoLegacySyraaOrFeminineGuideText(ui.PresetFighter, $"Ui[{lang}].PresetFighter");
                AssertNoLegacySyraaOrFeminineGuideText(ui.VoiceHint, $"Ui[{lang}].VoiceHint");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card1Title, $"Ui[{lang}].Card1Title");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card1Body, $"Ui[{lang}].Card1Body");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card2Title, $"Ui[{lang}].Card2Title");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card2Body, $"Ui[{lang}].Card2Body");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card3Title, $"Ui[{lang}].Card3Title");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card3Body, $"Ui[{lang}].Card3Body");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card4Title, $"Ui[{lang}].Card4Title");
                AssertNoLegacySyraaOrFeminineGuideText(ui.Card4Body, $"Ui[{lang}].Card4Body");

                for (int i = 0; i < AnuAiGuideTutorialCatalog.SpaceFlightStepCount; i++)
                {
                    var step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(i, lang);
                    AssertNoLegacySyraaOrFeminineGuideText(step.KeyBadge, $"SpaceFlight[{i},{lang}].KeyBadge");
                    AssertNoLegacySyraaOrFeminineGuideText(step.Title, $"SpaceFlight[{i},{lang}].Title");
                    AssertNoLegacySyraaOrFeminineGuideText(step.SpokenLine, $"SpaceFlight[{i},{lang}].SpokenLine");
                    AssertNoLegacySyraaOrFeminineGuideText(step.PracticeHint, $"SpaceFlight[{i},{lang}].PracticeHint");
                    AssertNoLegacySyraaOrFeminineGuideText(step.CompletePraise, $"SpaceFlight[{i},{lang}].CompletePraise");
                }

                foreach (AnuAiCompanionTutorialId id in Enum.GetValues(typeof(AnuAiCompanionTutorialId)))
                {
                    int count = AnuAiGuideTutorialCatalog.GetCompanionStepCount(id);
                    for (int step = 0; step < count; step++)
                    {
                        var info = AnuAiGuideTutorialCatalog.GetCompanionLine(id, step, lang);
                        AssertNoLegacySyraaOrFeminineGuideText(info.SpokenLine, $"Companion[{id},{step},{lang}].SpokenLine");
                    }
                }
            }
        }

        [Test]
        public void SyraaPortraitPngs_ExistForAllThreeExpressions()
        {
            string resDir = ResolveResourcesDir();
            foreach (AnuAiGuideExpression expr in Enum.GetValues(typeof(AnuAiGuideExpression)))
            {
                string rel = AnuAiGuideTutorialCatalog.GetPortraitPath(expr);
                string pngPath = Path.Combine(resDir, rel.Replace('/', Path.DirectorySeparatorChar) + ".png");
                Assert.IsTrue(File.Exists(pngPath), $"Portrait PNG ausente: {pngPath}");
                Assert.IsTrue(File.Exists(pngPath + ".meta"), $"Portrait .meta ausente: {pngPath}.meta");
                Assert.Greater(new FileInfo(pngPath).Length, 50_000, $"Portrait PNG suspeitamente pequeno: {pngPath}");
            }
        }

        [Test]
        public void GlobalChat_EnterDoesNotOpenOrFocus_ButStillSendsWhenFocused_AndGuidesStayAccurate()
        {
            string resDir = ResolveResourcesDir();
            string assetsDir = Path.GetFullPath(Path.Combine(resDir, ".."));

            string overlayPath = Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "GlobalOnlineChatOverlay.cs");
            Assert.IsTrue(File.Exists(overlayPath), $"Arquivo ausente: {overlayPath}");
            string overlaySrc = File.ReadAllText(overlayPath);

            // Bloco Update() nao pode mais abrir/expandir/acordar/focar o chat com Enter
            int updateStart = overlaySrc.IndexOf("private void Update()", StringComparison.Ordinal);
            Assert.GreaterOrEqual(updateStart, 0, "Metodo Update() nao encontrado em GlobalOnlineChatOverlay.cs");
            int updateEnd = overlaySrc.IndexOf("private void UpdatePointerHoverFromMouse()", updateStart, StringComparison.Ordinal);
            Assert.Greater(updateEnd, updateStart, "Delimitador de Update() nao encontrado em GlobalOnlineChatOverlay.cs");
            string updateBody = overlaySrc.Substring(updateStart, updateEnd - updateStart);

            Assert.IsFalse(updateBody.Contains("enterKey"), "Update() nao pode mais abrir/focar o chat via enterKey.");
            Assert.IsFalse(updateBody.Contains("numpadEnterKey"), "Update() nao pode mais abrir/focar o chat via numpadEnterKey.");
            Assert.IsTrue(updateBody.Contains("_isInputFocused") && updateBody.Contains("escapeKey"),
                "Update() deve preservar ESC para sair do campo quando focado.");

            // Envio com Enter dentro do _inputField focado permanece intacto
            int keyDownStart = overlaySrc.IndexOf("_inputField.RegisterCallback<KeyDownEvent>", StringComparison.Ordinal);
            Assert.GreaterOrEqual(keyDownStart, 0, "Handler KeyDownEvent de _inputField nao encontrado.");
            string keyDownBody = overlaySrc.Substring(keyDownStart, Math.Min(600, overlaySrc.Length - keyDownStart));
            Assert.IsTrue(
                keyDownBody.Contains("KeyCode.Return") && keyDownBody.Contains("KeyCode.KeypadEnter") && keyDownBody.Contains("SubmitCurrentInput()"),
                "Enter/KeypadEnter dentro do campo focado deve continuar enviando a mensagem.");

            // Dicas de UI nao podem mais prometer Enter para abrir/digitar
            Assert.IsFalse(overlaySrc.Contains("[ENTER] Digitar"), "Dica '[ENTER] Digitar' deve ser removida.");
            Assert.IsFalse(overlaySrc.Contains("[ENTER] Type"), "Dica '[ENTER] Type' deve ser removida.");
            Assert.IsFalse(overlaySrc.Contains("Pressione ENTER ou clique abaixo"), "Empty state PT nao deve citar Enter para abrir/iniciar.");
            Assert.IsFalse(overlaySrc.Contains("Press ENTER or click below"), "Empty state EN nao deve citar Enter para abrir/iniciar.");

            string tutorialPath = Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "GlobalChatTutorialContent.cs");
            Assert.IsTrue(File.Exists(tutorialPath), $"Arquivo ausente: {tutorialPath}");
            string tutorialSrc = File.ReadAllText(tutorialPath);
            Assert.IsFalse(tutorialSrc.Contains("apertar [ENTER]"), "Tutorial PT nao deve citar acordar o chat com [ENTER].");
            Assert.IsFalse(tutorialSrc.Contains("or [ENTER]"), "Tutorial EN nao deve citar acordar o chat com [ENTER].");
            Assert.IsFalse(tutorialSrc.Contains("[ENTER] Digitar"), "Tutorial PT nao deve citar '[ENTER] Digitar'.");
            Assert.IsFalse(tutorialSrc.Contains("[ENTER] Type"), "Tutorial EN nao deve citar '[ENTER] Type'.");
            Assert.IsFalse(tutorialSrc.Contains("Aperte [ENTER] (ou clique no campo)"), "Tutorial PT passo 10 nao deve instruir abrir campo com Enter.");
            Assert.IsFalse(tutorialSrc.Contains("Press [ENTER] (or click the field)"), "Tutorial EN passo 10 nao deve instruir abrir campo com Enter.");
            Assert.IsFalse(tutorialSrc.Contains("[ENTER] digitar"), "Dica PT passo 10 nao deve instruir '[ENTER] digitar'.");
            Assert.IsFalse(tutorialSrc.Contains("[ENTER] type"), "Dica EN passo 10 nao deve instruir '[ENTER] type'.");
            Assert.IsTrue(tutorialSrc.Contains("[ENTER] enviar") && tutorialSrc.Contains("[ENTER] send"),
                "Tutorial deve continuar documentando [ENTER] para enviar.");

            // Todos os 7 idiomas em AnuAiGuideTutorialCatalog (passos 7, 8 e 10)
            foreach (var lang in AllLanguages)
            {
                string step7 = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.GlobalChat, 7, lang).SpokenLine;
                string step8 = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.GlobalChat, 8, lang).SpokenLine;
                string step10 = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.GlobalChat, 10, lang).SpokenLine;

                Assert.IsFalse(HasEnterWord(step7), $"GlobalChat[7,{lang}] nao deve dizer para acordar chat com Enter: '{step7}'");
                Assert.IsFalse(HasEnterWord(step8), $"GlobalChat[8,{lang}] nao deve dizer para pressionar Enter para digitar: '{step8}'");
                Assert.IsTrue(HasEnterWord(step10), $"GlobalChat[10,{lang}] deve continuar mencionando Enter para enviar: '{step10}'");
            }
        }

        private static bool HasEnterWord(string text)
        {
            if (string.IsNullOrEmpty(text)) return false;
            return text.IndexOf("Enter", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("Entrée", StringComparison.OrdinalIgnoreCase) >= 0
                || text.IndexOf("回车", StringComparison.Ordinal) >= 0;
        }

        [Test]
        public void Bestiary_BShortcutRemoved_ButUiAndApiAndSpaceTurboPreserved()
        {
            string resDir = ResolveResourcesDir();
            string assetsDir = Path.GetFullPath(Path.Combine(resDir, ".."));

            // GameplayTutorial passo 9 (todos os 7 idiomas) nao pode mais instruir tecla B para Bestiario
            foreach (var lang in AllLanguages)
            {
                string step9 = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.Gameplay, 9, lang).SpokenLine;
                Assert.IsFalse(System.Text.RegularExpressions.Regex.IsMatch(step9, @"(?<![A-Za-z])B(?![A-Za-z])"),
                    $"Gameplay[9,{lang}] nao deve citar tecla B para o Bestiario: '{step9}'");

                string lyceumBtn = PlanetDiscover.Core.AureaNexoLocalizationCatalog.GetLyceumOpenBestiaryButton(lang);
                Assert.IsFalse(lyceumBtn.Contains("[B]"),
                    $"LyceumOpenBestiaryButton[{lang}] nao deve conter [B]: '{lyceumBtn}'");
                Assert.IsFalse(string.IsNullOrWhiteSpace(lyceumBtn),
                    $"LyceumOpenBestiaryButton[{lang}] deve continuar preenchido.");
            }

            // Voo espacial preserva [B] para Turbo Ionico
            foreach (var lang in AllLanguages)
            {
                string spaceTurbo = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(3, lang).SpokenLine;
                Assert.IsTrue(spaceTurbo.Contains("B"), $"Voo espacial[{lang}] deve preservar Turbo Ionico na tecla B: '{spaceTurbo}'");
            }

            // EnglishTextCatalog nao traduz mais "Códice Bestiário [B]" com [B]
            Assert.AreEqual("Bestiary Codex", PlanetDiscover.Core.EnglishTextCatalog.Translate("Códice Bestiário"));
            StringAssert.Contains("The bestiary opens from the menu",
                PlanetDiscover.Core.EnglishTextCatalog.Translate(
                    "À direita ficam o Minimapa (N alterna / M expande) e as Crônicas de ANU (J). O bestiário abre pelo menu e Y controla a IA dos parceiros."));

            // TutorialKeyLabels espelha "Clique"
            Assert.AreEqual("Clique", PlanetDiscover.Core.Story.TutorialKeyLabels.GetDefault(PlanetDiscover.Core.Story.TutorialKeyAction.Bestiary));

            // Guardas estaticos em Presentation
            string routerSrc = File.ReadAllText(Path.Combine(assetsDir, "Scripts", "Presentation", "Input", "GameplayShortcutRouter.cs"));
            int pollStart = routerSrc.IndexOf("public static bool Poll(GameplayShortcutHost host)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(pollStart, 0);
            string pollBody = routerSrc.Substring(pollStart);
            Assert.IsFalse(pollBody.Contains("GameInputAction.Bestiary"), "Poll() nao deve mais acionar Bestiary pelo teclado.");
            Assert.IsTrue(routerSrc.Contains("case GameInputAction.Bestiary:\n                    host.ToggleBestiary?.Invoke();")
                || routerSrc.Contains("case GameInputAction.Bestiary:\r\n                    host.ToggleBestiary?.Invoke();"),
                "TryInvokeSafe deve preservar abertura do Bestiario pelo menu ATALHOS.");

            string settingsSrc = File.ReadAllText(Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "SettingsModalPanel.cs"));
            Assert.IsTrue(settingsSrc.Contains("InputBindingMap.SupportsKeyboardShortcut(action)"),
                "SettingsModalPanel deve impedir rebind de acoes sem atalho de teclado (Bestiary).");

            string tutorialOverlaySrc = File.ReadAllText(Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "GameplayTutorialOverlay.cs"));
            Assert.IsFalse(tutorialOverlaySrc.Contains("GameInputAction.Bestiary"),
                "GameplayTutorialOverlay nao deve mais avancar passo com GameInputAction.Bestiary.");

            string suiteSrc = File.ReadAllText(Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "ExclusiveUISuiteController.cs"));
            Assert.IsFalse(suiteSrc.Contains("BESTIÁRIO (B)"), "Dock nao deve mais rotular Bestiario com (B).");
            Assert.IsTrue(suiteSrc.Contains("AddDockButton(dock, \"BESTIÁRIO\", ExclusivePanelId.BestiaryCodex);"));
            Assert.IsTrue(suiteSrc.Contains("public void ToggleBestiaryCodex()"));
        }
    }
}
