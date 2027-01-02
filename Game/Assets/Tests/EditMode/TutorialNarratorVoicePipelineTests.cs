using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode unit tests and source-level regression guards for the
    /// SYRON tutorial narrator voice pipeline across Core, Backend, Presentation, and Server.
    /// Zero external engine dependencies; pure LF; zero forbidden Unicode icon glyphs.
    /// </summary>
    public sealed class TutorialNarratorVoicePipelineTests
    {
        private const int ExpectedCatalogAudioIdCount = 62;
        private const int MaxExpectedExtractedErrorLength = 180;

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            for (int s = 0; s < seeds.Length; s++)
            {
                string dir = seeds[s];
                for (int depth = 0; depth < 10 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts"))
                        && Directory.Exists(Path.Combine(dir, "Server")))
                    {
                        return dir;
                    }

                    string directScripts = Path.Combine(dir, "Assets", "Scripts");
                    if (Directory.Exists(directScripts))
                    {
                        DirectoryInfo parent = Directory.GetParent(dir);
                        if (parent != null && Directory.Exists(Path.Combine(parent.FullName, "Server")))
                        {
                            return parent.FullName;
                        }
                    }

                    dir = Directory.GetParent(dir)?.FullName;
                }
            }

            Assert.Fail(
                $"Could not resolve repository root from AppContext.BaseDirectory='{AppContext.BaseDirectory}' " +
                $"or CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string ReadRepoFile(string relativePath)
        {
            string root = ResolveRepoRoot();
            string fullPath = Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Missing required file: {relativePath} ({fullPath})");
            return File.ReadAllText(fullPath);
        }

        private static string StripLineAndBlockComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int len = source.Length;
            int i = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            while (i < len)
            {
                char ch = source[i];
                char next = i + 1 < len ? source[i + 1] : '\0';

                if (inString)
                {
                    sb.Append(ch);
                    if (inVerbatim)
                    {
                        if (ch == '"' && next == '"')
                        {
                            sb.Append(next);
                            i += 2;
                            continue;
                        }

                        if (ch == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (ch == '\\' && i + 1 < len)
                        {
                            sb.Append(next);
                            i += 2;
                            continue;
                        }

                        if (ch == '"')
                        {
                            inString = false;
                        }
                    }

                    i++;
                    continue;
                }

                if (inChar)
                {
                    sb.Append(ch);
                    if (ch == '\\' && i + 1 < len)
                    {
                        sb.Append(next);
                        i += 2;
                        continue;
                    }

                    if (ch == '\'')
                    {
                        inChar = false;
                    }

                    i++;
                    continue;
                }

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
                    while (i + 1 < len && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n')
                        {
                            sb.Append('\n');
                        }

                        i++;
                    }

                    i = Math.Min(len, i + 2);
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    sb.Append(ch);
                    sb.Append(next);
                    i += 2;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = false;
                    sb.Append(ch);
                    i++;
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    sb.Append(ch);
                    i++;
                    continue;
                }

                sb.Append(ch);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string source, string signatureMarker, string label)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Method signature '{signatureMarker}' not found in {label}.");

            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Opening brace for '{signatureMarker}' not found in {label}.");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char ch = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (ch == '\n')
                    {
                        inLineComment = false;
                    }

                    continue;
                }

                if (inBlockComment)
                {
                    if (ch == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }

                    continue;
                }

                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"' && next == '"')
                        {
                            i++;
                            continue;
                        }

                        if (ch == '"')
                        {
                            inString = false;
                            inVerbatim = false;
                        }
                    }
                    else
                    {
                        if (ch == '\\')
                        {
                            i++;
                            continue;
                        }

                        if (ch == '"')
                        {
                            inString = false;
                        }
                    }

                    continue;
                }

                if (inChar)
                {
                    if (ch == '\\')
                    {
                        i++;
                        continue;
                    }

                    if (ch == '\'')
                    {
                        inChar = false;
                    }

                    continue;
                }

                if (ch == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }

                if (ch == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }

                if (ch == '@' && next == '"')
                {
                    inString = true;
                    inVerbatim = true;
                    i++;
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = false;
                    continue;
                }

                if (ch == '\'')
                {
                    inChar = true;
                    continue;
                }

                if (ch == '{')
                {
                    depth++;
                }
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                    {
                        return source.Substring(openBrace, i - openBrace + 1);
                    }
                }
            }

            Assert.Fail($"Closing brace for '{signatureMarker}' not found in {label}.");
            return string.Empty;
        }

        // ---------------------------------------------------------------------
        // 1. VoicePlaybackRules pure-Core unit tests
        // ---------------------------------------------------------------------

        [Test]
        public void VoicePlaybackRules_Constants_MatchHardenedDefaults()
        {
            Assert.AreEqual(15, VoicePlaybackRules.DefaultRequestTimeoutSeconds);
            Assert.AreEqual(0.01f, VoicePlaybackRules.MinValidClipLengthSeconds, 1e-6f);
        }

        [TestCase("audio/mpeg", VoiceAudioFormat.Mpeg)]
        [TestCase("audio/mpeg; charset=utf-8", VoiceAudioFormat.Mpeg)]
        [TestCase("AUDIO/MPEG ; charset=UTF-8", VoiceAudioFormat.Mpeg)]
        [TestCase("audio/wav", VoiceAudioFormat.Wav)]
        [TestCase("audio/x-wav", VoiceAudioFormat.Wav)]
        [TestCase("audio/wave", VoiceAudioFormat.Wav)]
        [TestCase("AUDIO/X-WAV; charset=binary", VoiceAudioFormat.Wav)]
        [TestCase("audio/ogg", VoiceAudioFormat.Ogg)]
        [TestCase("application/ogg", VoiceAudioFormat.Ogg)]
        [TestCase("application/ogg; codecs=opus", VoiceAudioFormat.Ogg)]
        [TestCase(null, VoiceAudioFormat.Mpeg)]
        [TestCase("", VoiceAudioFormat.Mpeg)]
        [TestCase("   ", VoiceAudioFormat.Mpeg)]
        [TestCase("audio/flac", VoiceAudioFormat.Mpeg)]
        [TestCase("application/octet-stream", VoiceAudioFormat.Mpeg)]
        public void ResolveAudioFormatFromContentType_CoversAllFormatsAndFallbacks(
            string contentType,
            VoiceAudioFormat expected)
        {
            Assert.AreEqual(expected, VoicePlaybackRules.ResolveAudioFormatFromContentType(contentType));
        }

        [Test]
        public void BuildCacheKey_IsDeterministicAndTrimmed()
        {
            string first = VoicePlaybackRules.BuildCacheKey("  syraa_anu_ai  ", "  Move with WASD.  ");
            string second = VoicePlaybackRules.BuildCacheKey("syraa_anu_ai", "Move with WASD.");

            Assert.AreEqual("syraa_anu_ai::Move with WASD.", first);
            Assert.AreEqual(first, second);
            Assert.AreEqual("::", VoicePlaybackRules.BuildCacheKey(null, null));
            Assert.AreEqual("syraa_anu_ai::", VoicePlaybackRules.BuildCacheKey("syraa_anu_ai", "   "));
            Assert.AreEqual("::Hello", VoicePlaybackRules.BuildCacheKey("", " Hello "));
        }

        [TestCase("Stopped", true)]
        [TestCase("stopped", true)]
        [TestCase("  Superseded  ", true)]
        [TestCase("SUPERSEDED", true)]
        [TestCase("Cancelled", true)]
        [TestCase("Canceled", true)]
        [TestCase("Destroyed", true)]
        [TestCase("Muted", false)]
        [TestCase("HTTP 503", false)]
        [TestCase("Timeout", false)]
        [TestCase("", false)]
        [TestCase("   ", false)]
        [TestCase(null, false)]
        public void IsIntentionalCancelReason_ClassifiesExpectedReasons(string reason, bool expected)
        {
            Assert.AreEqual(expected, VoicePlaybackRules.IsIntentionalCancelReason(reason));
        }

        [TestCase("Muted", true)]
        [TestCase("muted", true)]
        [TestCase("  MUTED  ", true)]
        [TestCase("Stopped", false)]
        [TestCase("Superseded", false)]
        [TestCase("Cancelled", false)]
        [TestCase("", false)]
        [TestCase("   ", false)]
        [TestCase(null, false)]
        public void IsMutedReason_ClassifiesMutedOnly(string reason, bool expected)
        {
            Assert.AreEqual(expected, VoicePlaybackRules.IsMutedReason(reason));
        }

        [Test]
        public void ShouldResetLatchOnFailure_HandlesTransientStaleMismatchCancelAndEmptyKey()
        {
            const string key = "syraa_anu_ai::line_1";

            // Matching generation and key + transient failure resets latch.
            Assert.IsTrue(VoicePlaybackRules.ShouldResetLatchOnFailure(
                key, key, activeGeneration: 4, failedGeneration: 4, isIntentionalCancel: false));

            // Stale generation never resets latch.
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                key, key, activeGeneration: 5, failedGeneration: 4, isIntentionalCancel: false));

            // Different key (or casing difference under Ordinal) never resets latch.
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                "syraa_anu_ai::line_2", key, activeGeneration: 4, failedGeneration: 4, isIntentionalCancel: false));
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                "SYRAA_ANU_AI::line_1", key, activeGeneration: 4, failedGeneration: 4, isIntentionalCancel: false));

            // Intentional cancel reasons ("Superseded", "Stopped") never reset latch.
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                key, key, activeGeneration: 4, failedGeneration: 4,
                isIntentionalCancel: VoicePlaybackRules.IsIntentionalCancelReason("Superseded")));
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                key, key, activeGeneration: 4, failedGeneration: 4,
                isIntentionalCancel: VoicePlaybackRules.IsIntentionalCancelReason("Stopped")));

            // Empty or null keys never reset latch.
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                "", "", activeGeneration: 4, failedGeneration: 4, isIntentionalCancel: false));
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                key, "", activeGeneration: 4, failedGeneration: 4, isIntentionalCancel: false));
            Assert.IsFalse(VoicePlaybackRules.ShouldResetLatchOnFailure(
                null, null, activeGeneration: 4, failedGeneration: 4, isIntentionalCancel: false));
        }

        [Test]
        public void ResolveEffectiveVolume_RespectsOverrideSwitchesChannelAndClamps()
        {
            Assert.AreEqual(0.35f, VoicePlaybackRules.ResolveEffectiveVolume(false, 0.35f, 0.80f, null), 1e-6f);
            Assert.AreEqual(0.80f, VoicePlaybackRules.ResolveEffectiveVolume(true, 0.35f, 0.80f, null), 1e-6f);
            Assert.AreEqual(0.62f, VoicePlaybackRules.ResolveEffectiveVolume(false, 0.10f, 0.90f, 0.62f), 1e-6f);
            Assert.AreEqual(0.15f, VoicePlaybackRules.ResolveEffectiveVolume(true, 0.10f, 0.90f, 0.15f), 1e-6f);

            // Clamping bounds [0, 1] including NaN and infinities.
            Assert.AreEqual(0f, VoicePlaybackRules.ResolveEffectiveVolume(false, -0.5f, 0.5f, null), 1e-6f);
            Assert.AreEqual(1f, VoicePlaybackRules.ResolveEffectiveVolume(true, 0.2f, 2.4f, null), 1e-6f);
            Assert.AreEqual(0f, VoicePlaybackRules.ResolveEffectiveVolume(false, 0.5f, 0.5f, -1.0f), 1e-6f);
            Assert.AreEqual(1f, VoicePlaybackRules.ResolveEffectiveVolume(false, 0.5f, 0.5f, 1.75f), 1e-6f);
            Assert.AreEqual(0f, VoicePlaybackRules.ResolveEffectiveVolume(false, float.NaN, 0.5f, null), 1e-6f);
            Assert.AreEqual(0f, VoicePlaybackRules.ResolveEffectiveVolume(false, 0.5f, 0.5f, float.NegativeInfinity), 1e-6f);
            Assert.AreEqual(1f, VoicePlaybackRules.ResolveEffectiveVolume(false, 0.5f, 0.5f, float.PositiveInfinity), 1e-6f);
        }

        [Test]
        public void ShouldPlayTutorialVoice_PreventsInitialMuteResumeMuteAndHandlesLangSwitch()
        {
            // Passo 1/11 regression: first paint at step 0 (Move) must play voice.
            Assert.IsTrue(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: false,
                paintedStep: 0,
                currentStep: 0,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: "br",
                currentLanguage: "br",
                confirmPromptVisible: false));

            // Same step, summary flag, and language after paint must not re-trigger.
            Assert.IsFalse(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: true,
                paintedStep: 0,
                currentStep: 0,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: "br",
                currentLanguage: "BR",
                confirmPromptVisible: false));

            // Step advance 0 -> 1 must trigger.
            Assert.IsTrue(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: true,
                paintedStep: 0,
                currentStep: 1,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: "br",
                currentLanguage: "br",
                confirmPromptVisible: false));

            // Summary flag toggle must trigger.
            Assert.IsTrue(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: true,
                paintedStep: 1,
                currentStep: 1,
                paintedSummaryOnly: false,
                summaryOnly: true,
                paintedLanguage: "br",
                currentLanguage: "br",
                confirmPromptVisible: false));

            // Passo 2/11 resume regression: after OnDisable/HideVisuals resets hasPainted=false, step 1 must replay.
            Assert.IsTrue(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: false,
                paintedStep: 1,
                currentStep: 1,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: "br",
                currentLanguage: "br",
                confirmPromptVisible: false));

            // Hot language switch br -> en must trigger.
            Assert.IsTrue(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: true,
                paintedStep: 1,
                currentStep: 1,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: "br",
                currentLanguage: "en",
                confirmPromptVisible: false));

            // Null vs empty language when painted matches.
            Assert.IsFalse(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: true,
                paintedStep: 2,
                currentStep: 2,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: null,
                currentLanguage: "",
                confirmPromptVisible: false));

            // Confirm prompt visible always suppresses narration.
            Assert.IsFalse(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: false,
                paintedStep: 0,
                currentStep: 0,
                paintedSummaryOnly: false,
                summaryOnly: false,
                paintedLanguage: "br",
                currentLanguage: "en",
                confirmPromptVisible: true));
            Assert.IsFalse(VoicePlaybackRules.ShouldPlayTutorialVoice(
                hasPainted: true,
                paintedStep: 0,
                currentStep: 1,
                paintedSummaryOnly: false,
                summaryOnly: true,
                paintedLanguage: "br",
                currentLanguage: "en",
                confirmPromptVisible: true));
        }

        [Test]
        public void ExtractServerErrorMessage_ParsesJsonHandlesFallbacksSanitizesAndTruncates()
        {
            // Both error and code fields extracted.
            Assert.AreEqual(
                "ElevenLabs key missing (voice_not_configured)",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "{\"error\":\"ElevenLabs key missing\",\"code\":\"voice_not_configured\"}",
                    503,
                    "Service Unavailable"));

            // Does not duplicate code when already present in error text.
            Assert.AreEqual(
                "Failed with voice_rate_limited",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "{\"error\":\"Failed with voice_rate_limited\",\"code\":\"voice_rate_limited\"}",
                    429,
                    "Too Many Requests"));

            // Single field fallbacks.
            Assert.AreEqual(
                "Upstream timeout",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "{\"error\":\"Upstream timeout\"}",
                    504,
                    "Gateway Timeout"));
            Assert.AreEqual(
                "voice_empty_audio",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "{\"code\":\"voice_empty_audio\"}",
                    502,
                    "Bad Gateway"));

            // Nested error/code keys must not shadow top-level fields or be read from inner objects/arrays.
            Assert.AreEqual(
                "HTTP 502: Bad Gateway",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "{\"details\":{\"error\":\"nested\",\"code\":\"nested_code\"},\"items\":[{\"error\":\"arr\"}]}",
                    502,
                    "Bad Gateway"));

            // Escaped JSON newlines/tabs and raw newlines are stripped into single line.
            string multiline = VoicePlaybackRules.ExtractServerErrorMessage(
                "{\"error\":\"Line 1\\nLine 2\\r\\n\\tLine 3\",\"code\":\"bad\\nreq\"}",
                400,
                "Bad\r\nRequest");
            Assert.IsFalse(multiline.Contains("\n"), $"Newline leaked in: '{multiline}'");
            Assert.IsFalse(multiline.Contains("\r"), $"CR leaked in: '{multiline}'");
            Assert.AreEqual("Line 1 Line 2 Line 3 (bad req)", multiline);

            // Unicode escape decoding.
            Assert.AreEqual(
                "Status: OK",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "{\"error\":\"Status\\u003a OK\"}",
                    500,
                    "Internal"));

            // HTML / empty / null / malformed JSON fallbacks.
            Assert.AreEqual(
                "HTTP 502: Bad Gateway",
                VoicePlaybackRules.ExtractServerErrorMessage(
                    "<html><body>502 Bad Gateway</body></html>",
                    502,
                    "Bad\nGateway"));
            Assert.AreEqual(
                "HTTP 503",
                VoicePlaybackRules.ExtractServerErrorMessage("", 503, ""));
            Assert.AreEqual(
                "HTTP 500: Server down",
                VoicePlaybackRules.ExtractServerErrorMessage(null, 500, "Server down"));
            Assert.AreEqual(
                "Connection reset",
                VoicePlaybackRules.ExtractServerErrorMessage("{\"error\":\"unterminated", 0, "Connection reset"));
            Assert.AreEqual(
                "Unknown error",
                VoicePlaybackRules.ExtractServerErrorMessage(null, 0, null));

            // Truncation to <= 180 chars with ellipsis.
            string longError = new string('x', 260);
            string truncated = VoicePlaybackRules.ExtractServerErrorMessage(
                "{\"error\":\"" + longError + "\"}",
                502,
                "Bad Gateway");
            Assert.AreEqual(MaxExpectedExtractedErrorLength, truncated.Length);
            Assert.IsTrue(truncated.EndsWith("...", StringComparison.Ordinal));
            Assert.IsFalse(truncated.Contains("\n"));
            Assert.IsFalse(truncated.Contains("\r"));
        }

        // ---------------------------------------------------------------------
        // 2. Source-level structural regression guards
        // ---------------------------------------------------------------------

        [Test]
        public void GameplayTutorialOverlay_GuardsFirstPaintHideVisualsAndLanguageSwitch()
        {
            string source = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/GameplayTutorialOverlay.cs");

            StringAssert.Contains("_hasPainted", source);
            StringAssert.Contains("_paintedLanguage", source);
            StringAssert.Contains("VoicePlaybackRules.ShouldPlayTutorialVoice", source);

            string hideVisualsBody = ExtractMethodBody(source, "void HideVisuals()", "GameplayTutorialOverlay.cs");
            StringAssert.Contains("_hasPainted = false", hideVisualsBody);
        }

        [Test]
        public void AnuAiGuidePresenterStrip_TracksRequestGenAndResetsLatchViaCoreRule()
        {
            string source = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/AnuAiGuidePresenterStrip.cs");

            StringAssert.Contains("_voiceRequestGen", source);
            StringAssert.Contains("onComplete", source);
            StringAssert.Contains("PlayLine(", source);
            StringAssert.Contains("VoicePlaybackRules.ShouldResetLatchOnFailure", source);
        }

        [Test]
        public void KoorDwarfShopPanel_And_TerraNovaRtsHudOverlay_UseShouldResetLatchOnFailure()
        {
            string koorSource = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/KoorDwarfShopPanel.cs");
            string rtsSource = ReadRepoFile("Game/Assets/Scripts/Presentation/SquadBattle/TerraNovaRtsHudOverlay.cs");

            StringAssert.Contains("VoicePlaybackRules.ShouldResetLatchOnFailure", koorSource);
            StringAssert.Contains("VoicePlaybackRules.ShouldResetLatchOnFailure", rtsSource);
        }

        [Test]
        public void VoiceLineService_HasPauseBypassTimeoutWarningsFormatVolumeAndGenerationBump()
        {
            string source = ReadRepoFile("Game/Assets/Scripts/Backend/VoiceLineService.cs");

            StringAssert.Contains("ignoreListenerPause = true", source);
            StringAssert.Contains("req.timeout", source);
            StringAssert.Contains("Debug.LogWarning", source);
            StringAssert.Contains("VoicePlaybackRules.ResolveAudioFormatFromContentType", source);
            StringAssert.Contains("VoicePlaybackRules.ResolveEffectiveVolume", source);
            StringAssert.Contains("RefreshActiveVolume()", source);

            string dropInBody = ExtractMethodBody(
                source,
                "bool PlayDropInClipIfPresent(",
                "VoiceLineService.cs");
            StringAssert.Contains("_playbackGeneration++", dropInBody);
        }

        [Test]
        public void ExclusiveUISuiteController_UsesEnsureGlobalInsteadOfAddComponent()
        {
            string source = ReadRepoFile("Game/Assets/Scripts/Presentation/UI/ExclusiveUISuiteController.cs");
            string codeOnly = StripLineAndBlockComments(source);

            StringAssert.DoesNotContain("AddComponent<VoiceLineService>()", codeOnly);
            StringAssert.Contains("VoiceLineService.EnsureGlobal()", codeOnly);
        }

        [Test]
        public void GameSettingsManager_RefreshesActiveVoiceVolume()
        {
            string source = ReadRepoFile("Game/Assets/Scripts/Presentation/GameSettingsManager.cs");

            StringAssert.Contains("RefreshActiveVolume()", source);
        }

        [Test]
        public void AnuAiGuideTutorialCatalog_HasExpectedGuideIdAnd62UniqueNonEmptyAudioIds()
        {
            Assert.AreEqual("syraa_anu_ai", AnuAiGuideTutorialCatalog.GuideId);

            GameLanguage[] languages = (GameLanguage[])Enum.GetValues(typeof(GameLanguage));
            AnuAiCompanionTutorialId[] tutorials =
                (AnuAiCompanionTutorialId[])Enum.GetValues(typeof(AnuAiCompanionTutorialId));

            HashSet<string> canonicalIds = null;

            for (int li = 0; li < languages.Length; li++)
            {
                GameLanguage lang = languages[li];
                var seen = new HashSet<string>(StringComparer.Ordinal);
                int totalForLang = 0;

                for (int i = 0; i < AnuAiGuideTutorialCatalog.SpaceFlightStepCount; i++)
                {
                    SpaceFlightTutorialStepCopy step = AnuAiGuideTutorialCatalog.GetSpaceFlightStep(i, lang);
                    Assert.IsFalse(
                        string.IsNullOrWhiteSpace(step.AudioId),
                        $"Empty SpaceFlight AudioId at step {i} for language {lang}.");
                    Assert.IsTrue(
                        seen.Add(step.AudioId),
                        $"Duplicate SpaceFlight AudioId '{step.AudioId}' at step {i} for language {lang}.");
                    totalForLang++;
                }

                for (int ti = 0; ti < tutorials.Length; ti++)
                {
                    AnuAiCompanionTutorialId tutorial = tutorials[ti];
                    int count = AnuAiGuideTutorialCatalog.GetCompanionStepCount(tutorial);
                    Assert.Greater(count, 0, $"Tutorial {tutorial} returned zero steps.");

                    for (int stepIdx = 0; stepIdx < count; stepIdx++)
                    {
                        AnuAiGuideCompanionLine line = AnuAiGuideTutorialCatalog.GetCompanionLine(tutorial, stepIdx, lang);
                        Assert.IsFalse(
                            string.IsNullOrWhiteSpace(line.AudioId),
                            $"Empty companion AudioId for {tutorial}[{stepIdx}] ({lang}).");
                        Assert.IsTrue(
                            seen.Add(line.AudioId),
                            $"Duplicate companion AudioId '{line.AudioId}' for {tutorial}[{stepIdx}] ({lang}).");
                        totalForLang++;
                    }
                }

                Assert.AreEqual(
                    ExpectedCatalogAudioIdCount,
                    totalForLang,
                    $"Expected exactly {ExpectedCatalogAudioIdCount} tutorial AudioIds for language {lang}.");
                Assert.AreEqual(
                    ExpectedCatalogAudioIdCount,
                    seen.Count,
                    $"Expected exactly {ExpectedCatalogAudioIdCount} unique tutorial AudioIds for language {lang}.");

                if (canonicalIds == null)
                {
                    canonicalIds = seen;
                }
                else
                {
                    Assert.IsTrue(
                        canonicalIds.SetEquals(seen),
                        $"AudioId set mismatch for language {lang} vs {languages[0]}.");
                }
            }
        }

        [Test]
        public void VoiceServerSources_ContainHardenedGuards()
        {
            string voiceModule = ReadRepoFile("Server/elevenlabs_voice.mjs");
            string serverEntry = ReadRepoFile("Server/server.mjs");

            StringAssert.Contains("voice_not_configured", voiceModule);
            StringAssert.Contains("AbortController", voiceModule);
            StringAssert.Contains("renameSync", voiceModule);
            StringAssert.Contains("isElevenLabsConfigured", voiceModule);

            StringAssert.Contains("isElevenLabsConfigured", serverEntry);
            StringAssert.Contains("console.error", serverEntry);
            StringAssert.Contains("allowAssetWrite: false", serverEntry);
        }
    }
}
