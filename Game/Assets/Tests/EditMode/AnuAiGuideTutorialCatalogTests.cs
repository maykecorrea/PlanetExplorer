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

        private static void AssertNoSyraaPrefix(string value, string context)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Texto vazio em {context}");
            string trimmed = value.TrimStart();
            Assert.IsFalse(
                trimmed.StartsWith("SYRAA:", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRAA :", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("SYRAA\uFF1A", StringComparison.OrdinalIgnoreCase),
                $"Prefixo 'SYRAA:' proibido em fala de {context}: '{value}'");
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
                "gender: 'female'",
                "EXAVITQu4vr4xnSDxMaL");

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
    }
}
