using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class KoorDwarfShopTutorialVoiceTests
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

        private static readonly Regex UnicodeEscapeRegex = new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);
        private static readonly Regex MetaGuidRegex = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline | RegexOptions.Compiled);
        private static readonly Regex AnyMetaGuidRegex = new Regex(@"^guid:\s*([0-9a-fA-F]+)\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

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

        private static bool ContainsArabicScriptChar(string value)
        {
            if (string.IsNullOrEmpty(value)) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c >= '\u0600' && c <= '\u06FF')
                    return true;
            }
            return false;
        }

        private static void AssertCleanUiText(string value, string context, bool requireArabicScript = false)
        {
            Assert.IsFalse(string.IsNullOrWhiteSpace(value), $"Texto vazio em {context}.");

            for (int i = 0; i < value.Length; i++)
            {
                int cp = char.IsHighSurrogate(value, i) && i + 1 < value.Length && char.IsLowSurrogate(value, i + 1)
                    ? char.ConvertToUtf32(value, i++)
                    : value[i];
                Assert.IsFalse(IsForbiddenIconCodePoint(cp),
                    $"Glifo/emoji Unicode proibido U+{cp:X4} em {context}: '{value}'.");
                Assert.IsFalse(IsArabicPresentationForm(cp),
                    $"Arabic Presentation Form proibida U+{cp:X4} em {context}: '{value}'.");
            }

            if (requireArabicScript)
            {
                Assert.IsTrue(ContainsArabicScriptChar(value),
                    $"Texto arabe deve conter caracteres do bloco U+0600..U+06FF em ordem logica em {context}: '{value}'.");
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

        private static string ResolveRepoRoot()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            return Path.GetFullPath(Path.Combine(assetsRoot, "..", ".."));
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

        private static string ExtractMethodBody(string source, string signatureMarker)
        {
            int sigIdx = source.IndexOf(signatureMarker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(sigIdx, 0, $"Metodo nao encontrado: '{signatureMarker}'.");
            int openBrace = source.IndexOf('{', sigIdx);
            Assert.GreaterOrEqual(openBrace, 0, $"Chave de abertura nao encontrada para: '{signatureMarker}'.");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;

            for (int i = openBrace; i < source.Length; i++)
            {
                char c = source[i];
                char next = i + 1 < source.Length ? source[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n') inLineComment = false;
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/') { inBlockComment = false; i++; }
                    continue;
                }
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (c == '"' && next == '"') { i++; continue; }
                        if (c == '"') { inString = false; inVerbatim = false; }
                    }
                    else
                    {
                        if (c == '\\') { i++; continue; }
                        if (c == '"') inString = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }

                if (c == '/' && next == '/') { inLineComment = true; i++; continue; }
                if (c == '/' && next == '*') { inBlockComment = true; i++; continue; }
                if (c == '\'') { inChar = true; continue; }
                if (c == '"')
                {
                    inString = true;
                    inVerbatim = (i >= 1 && source[i - 1] == '@')
                        || (i >= 2 && ((source[i - 2] == '@' && source[i - 1] == '$') || (source[i - 2] == '$' && source[i - 1] == '@')));
                    continue;
                }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBrace, i - openBrace + 1);
                }
            }

            Assert.Fail($"Chave de fechamento nao encontrada para: '{signatureMarker}'.");
            return string.Empty;
        }

        private static string ExtractYamlOverrideBlock(string metaContent, string platformName)
        {
            string marker = $"    {platformName}:";
            int start = metaContent.IndexOf(marker, StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0, $"Bloco override '{platformName}:' ausente no .ogg.meta.");

            string[] lines = metaContent.Substring(start).Replace("\r\n", "\n").Split('\n');
            var sb = new StringBuilder();
            sb.AppendLine(lines[0]);
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (line.Length > 0 && !line.StartsWith("      ", StringComparison.Ordinal))
                    break;
                sb.AppendLine(line);
            }
            return sb.ToString();
        }

        [Test]
        public void Catalog_All4Steps_All7Languages_AreCompleteDistinctAndGlyphSafe()
        {
            Assert.AreEqual(4, KoorDwarfShopTutorialCatalog.StepCount);

            var audioIds = new HashSet<string>(StringComparer.Ordinal);
            var spokenByStep = new Dictionary<int, HashSet<string>>();
            for (int s = 0; s < KoorDwarfShopTutorialCatalog.StepCount; s++)
                spokenByStep[s] = new HashSet<string>(StringComparer.Ordinal);

            foreach (GameLanguage lang in AllLanguages)
            {
                bool isArabic = lang == GameLanguage.AR;
                int minSpokenLen = (lang == GameLanguage.CH || lang == GameLanguage.AR) ? 20 : 40;

                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetKicker(lang), $"GetKicker({lang})", isArabic);
                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetSpeakerRole(lang), $"GetSpeakerRole({lang})", isArabic);
                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetReplayTooltip(lang), $"GetReplayTooltip({lang})", isArabic);
                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetSkipLabel(lang), $"GetSkipLabel({lang})", isArabic);
                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetBackLabel(lang), $"GetBackLabel({lang})", isArabic);
                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetNextLabel(lang), $"GetNextLabel({lang})", isArabic);
                AssertCleanUiText(KoorDwarfShopTutorialCatalog.GetStartLabel(lang), $"GetStartLabel({lang})", isArabic);

                var spokenPerLang = new HashSet<string>(StringComparer.Ordinal);
                var titlesPerLang = new HashSet<string>(StringComparer.Ordinal);

                for (int i = 0; i < KoorDwarfShopTutorialCatalog.StepCount; i++)
                {
                    KoorDwarfShopTutorialStepInfo step = KoorDwarfShopTutorialCatalog.GetStep(i, lang);
                    Assert.AreEqual(i, step.StepIndex, $"StepIndex incorreto em ({i}, {lang}).");
                    Assert.AreEqual(KoorDwarfShopTutorialCatalog.GetAudioId(i), step.AudioId,
                        $"AudioId divergiu de GetAudioId({i}) em {lang}.");

                    AssertCleanUiText(step.AudioId, $"Step[{i},{lang}].AudioId");
                    AssertCleanUiText(step.Title, $"Step[{i},{lang}].Title", isArabic);
                    AssertCleanUiText(step.Body, $"Step[{i},{lang}].Body", isArabic);
                    AssertCleanUiText(step.ActionTip, $"Step[{i},{lang}].ActionTip", isArabic);
                    AssertCleanUiText(step.SpokenLine, $"Step[{i},{lang}].SpokenLine", isArabic);

                    Assert.GreaterOrEqual(step.SpokenLine.Length, minSpokenLen,
                        $"SpokenLine curta demais em Step[{i},{lang}]: len={step.SpokenLine.Length} < {minSpokenLen}.");
                    Assert.IsTrue(spokenPerLang.Add(step.SpokenLine),
                        $"SpokenLine duplicada entre passos em {lang}, passo {i}: '{step.SpokenLine}'.");
                    Assert.IsTrue(titlesPerLang.Add(step.Title),
                        $"Title duplicado entre passos em {lang}, passo {i}: '{step.Title}'.");
                    Assert.IsTrue(spokenByStep[i].Add(step.SpokenLine),
                        $"SpokenLine duplicada entre idiomas no passo {i} ({lang}): '{step.SpokenLine}'.");

                    if (lang == GameLanguage.BR)
                        Assert.IsTrue(audioIds.Add(step.AudioId), $"AudioId duplicado: {step.AudioId}.");
                }

                Assert.AreEqual(4, spokenPerLang.Count);
                Assert.AreEqual(4, titlesPerLang.Count);
            }

            Assert.AreEqual(4, audioIds.Count);
            for (int s = 0; s < KoorDwarfShopTutorialCatalog.StepCount; s++)
                Assert.AreEqual(7, spokenByStep[s].Count, $"Passo {s} deve ter 7 SpokenLines distintas entre idiomas.");
        }

        [Test]
        public void Catalog_ClampingAndVoiceMetadata_MatchContract()
        {
            Assert.AreEqual(4, KoorDwarfShopTutorialCatalog.StepCount);
            Assert.AreEqual("merchant", KoorDwarfShopTutorialCatalog.VoiceCharacterId);
            Assert.AreEqual("GURIM KORR", KoorDwarfShopTutorialCatalog.SpeakerName);
            Assert.AreEqual("Textures/UI/panels/npc_dwarf_blacksmith_portrait", KoorDwarfShopTutorialCatalog.PortraitResourcePath);
            Assert.AreEqual("Textures/UI/Tutorial/icon_tut_audio_replay", KoorDwarfShopTutorialCatalog.ReplayIconResourcePath);

            Assert.AreEqual("vo_koor_shop_tut_01_buy", KoorDwarfShopTutorialCatalog.GetAudioId(0));
            Assert.AreEqual("vo_koor_shop_tut_02_sell", KoorDwarfShopTutorialCatalog.GetAudioId(1));
            Assert.AreEqual("vo_koor_shop_tut_03_junk", KoorDwarfShopTutorialCatalog.GetAudioId(2));
            Assert.AreEqual("vo_koor_shop_tut_04_affinity", KoorDwarfShopTutorialCatalog.GetAudioId(3));
            Assert.AreEqual(KoorDwarfShopTutorialCatalog.GetAudioId(0), KoorDwarfShopTutorialCatalog.GetAudioId(-1));
            Assert.AreEqual(KoorDwarfShopTutorialCatalog.GetAudioId(3), KoorDwarfShopTutorialCatalog.GetAudioId(99));

            Assert.AreEqual("_br", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.BR));
            Assert.AreEqual("_pt", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.PT));
            Assert.AreEqual("_en", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.EN));
            Assert.AreEqual("_fr", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.FR));
            Assert.AreEqual("_al", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.AL));
            Assert.AreEqual("_ch", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.CH));
            Assert.AreEqual("_ar", KoorDwarfShopTutorialCatalog.GetLanguageSuffix(GameLanguage.AR));

            var expectedTargets = new[]
            {
                KoorDwarfShopTutorialTarget.FirstItemOrBuy,
                KoorDwarfShopTutorialTarget.SellMedallion,
                KoorDwarfShopTutorialTarget.SellJunkButton,
                KoorDwarfShopTutorialTarget.BalanceAndAffinity
            };
            for (int i = 0; i < expectedTargets.Length; i++)
                Assert.AreEqual(expectedTargets[i], KoorDwarfShopTutorialCatalog.GetStep(i, GameLanguage.EN).Target);

            foreach (GameLanguage lang in AllLanguages)
            {
                var step0 = KoorDwarfShopTutorialCatalog.GetStep(0, lang);
                var clampedLow = KoorDwarfShopTutorialCatalog.GetStep(-1, lang);
                Assert.AreEqual(step0.StepIndex, clampedLow.StepIndex);
                Assert.AreEqual(step0.Target, clampedLow.Target);
                Assert.AreEqual(step0.AudioId, clampedLow.AudioId);
                Assert.AreEqual(step0.SpokenLine, clampedLow.SpokenLine);

                var step3 = KoorDwarfShopTutorialCatalog.GetStep(3, lang);
                var clampedHigh = KoorDwarfShopTutorialCatalog.GetStep(99, lang);
                Assert.AreEqual(step3.StepIndex, clampedHigh.StepIndex);
                Assert.AreEqual(step3.Target, clampedHigh.Target);
                Assert.AreEqual(step3.AudioId, clampedHigh.AudioId);
                Assert.AreEqual(step3.SpokenLine, clampedHigh.SpokenLine);
            }
        }

        [Test]
        public void AudioAssets_All28OggClipsAndMetas_ExistAreValidOggAndMatchPostprocessor()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string voicesDir = Path.Combine(assetsRoot, "Resources", "Audio", "Voices");
            Assert.IsTrue(Directory.Exists(voicesDir), $"Diretorio de vozes ausente: {voicesDir}");

            var expectedMetaFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tutorialGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            int verifiedCount = 0;

            for (int i = 0; i < KoorDwarfShopTutorialCatalog.StepCount; i++)
            {
                string audioId = KoorDwarfShopTutorialCatalog.GetAudioId(i);
                foreach (GameLanguage lang in AllLanguages)
                {
                    string suffix = KoorDwarfShopTutorialCatalog.GetLanguageSuffix(lang);
                    string fileName = $"{audioId}{suffix}.ogg";
                    string oggPath = Path.Combine(voicesDir, fileName);
                    string metaPath = oggPath + ".meta";

                    Assert.IsTrue(File.Exists(oggPath), $"Audio OGG ausente: {fileName}");
                    var info = new FileInfo(oggPath);
                    Assert.GreaterOrEqual(info.Length, 10 * 1024L,
                        $"Audio OGG pequeno demais ({info.Length} bytes < 10240): {fileName}");

                    byte[] header = new byte[4];
                    using (var fs = File.OpenRead(oggPath))
                    {
                        int read = fs.Read(header, 0, header.Length);
                        Assert.AreEqual(4, read, $"Nao foi possivel ler cabecalho de {fileName}");
                    }
                    Assert.AreEqual("OggS", Encoding.ASCII.GetString(header),
                        $"Cabecalho magico OggS invalido em {fileName}");

                    Assert.IsTrue(File.Exists(metaPath), $"Meta ausente para audio: {fileName}.meta");
                    expectedMetaFiles.Add(Path.GetFullPath(metaPath));

                    string meta = File.ReadAllText(metaPath).Replace("\r\n", "\n");
                    Match guidMatch = MetaGuidRegex.Match(meta);
                    Assert.IsTrue(guidMatch.Success, $"GUID 32-hex lowercase invalido/ausente em {fileName}.meta");
                    string guid = guidMatch.Groups[1].Value;
                    Assert.IsTrue(tutorialGuids.Add(guid), $"GUID duplicado entre audios do tutorial ({guid}): {fileName}.meta");

                    StringAssert.Contains("fileFormatVersion: 2", meta, $"{fileName}.meta sem fileFormatVersion: 2");
                    StringAssert.Contains("AudioImporter:", meta, $"{fileName}.meta sem AudioImporter:");
                    StringAssert.Contains("serializedVersion: 8", meta, $"{fileName}.meta sem serializedVersion: 8");
                    StringAssert.Contains("forceToMono: 1", meta, $"{fileName}.meta sem forceToMono: 1");
                    StringAssert.Contains("normalize: 1", meta, $"{fileName}.meta sem normalize: 1");
                    StringAssert.Contains("loadInBackground: 0", meta, $"{fileName}.meta sem loadInBackground: 0");
                    StringAssert.Contains("3D: 0", meta, $"{fileName}.meta sem 3D: 0");

                    string standaloneBlock = ExtractYamlOverrideBlock(meta, "Standalone");
                    StringAssert.Contains("compressionFormat: 1", standaloneBlock, $"{fileName}.meta Standalone sem compressionFormat: 1");
                    StringAssert.Contains("quality: 0.85", standaloneBlock, $"{fileName}.meta Standalone sem quality: 0.85");

                    string webglBlock = ExtractYamlOverrideBlock(meta, "WebGL");
                    StringAssert.Contains("compressionFormat: 7", webglBlock, $"{fileName}.meta WebGL sem compressionFormat: 7");
                    StringAssert.Contains("sampleRateSetting: 2", webglBlock, $"{fileName}.meta WebGL sem sampleRateSetting: 2");

                    verifiedCount++;
                }
            }

            Assert.AreEqual(28, verifiedCount);
            Assert.AreEqual(28, tutorialGuids.Count);

            foreach (string otherMeta in Directory.GetFiles(voicesDir, "*.meta", SearchOption.TopDirectoryOnly))
            {
                if (expectedMetaFiles.Contains(Path.GetFullPath(otherMeta)))
                    continue;
                string otherContent = File.ReadAllText(otherMeta);
                Match m = AnyMetaGuidRegex.Match(otherContent);
                if (m.Success)
                {
                    Assert.IsFalse(tutorialGuids.Contains(m.Groups[1].Value),
                        $"Colisao de GUID entre tutorial e '{Path.GetFileName(otherMeta)}': {m.Groups[1].Value}");
                }
            }
        }

        [Test]
        public void StaticGuards_KoorDwarfShopPanel_WiresVoiceLifecycleSafely()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string panelPath = Path.Combine(assetsRoot, "Scripts", "Presentation", "UI", "KoorDwarfShopPanel.cs");
            Assert.IsTrue(File.Exists(panelPath), $"KoorDwarfShopPanel.cs ausente: {panelPath}");

            string src = File.ReadAllText(panelPath);

            StringAssert.Contains("KoorDwarfShopTutorialCatalog", src);
            StringAssert.Contains("VoiceLineService.EnsureGlobal", src);
            StringAssert.Contains("PlayLine(", src);
            StringAssert.Contains("StopShopTutorialVoice()", src);
            StringAssert.Contains("VoiceLineService.Instance?.Stop()", src);
            StringAssert.Contains("RefreshShopTutorialContent(bool playVoice = false)", src);
            StringAssert.Contains("RefreshShopTutorialContent(playVoice: false)", src);
            StringAssert.Contains("RefreshShopTutorialContent(playVoice: true)", src);
            StringAssert.Contains("ReplayCurrentTutorialVoice", src);
            StringAssert.Contains("KoorShopTutorialReplayBtn", src);
            Assert.IsTrue(
                src.Contains("icon_tut_audio_replay", StringComparison.Ordinal)
                || src.Contains("ReplayIconResourcePath", StringComparison.Ordinal),
                "KoorDwarfShopPanel.cs deve referenciar icon_tut_audio_replay / ReplayIconResourcePath.");
            Assert.IsTrue(
                src.Contains("npc_dwarf_blacksmith_portrait", StringComparison.Ordinal)
                || src.Contains("PortraitResourcePath", StringComparison.Ordinal),
                "KoorDwarfShopPanel.cs deve referenciar npc_dwarf_blacksmith_portrait / PortraitResourcePath.");

            string rebuildBody = ExtractMethodBody(src, "private void RebuildShopView()");
            StringAssert.Contains("RefreshShopTutorialContent(playVoice: false)", rebuildBody,
                "RebuildShopView() deve chamar RefreshShopTutorialContent(playVoice: false) para nao reiniciar a voz.");
            StringAssert.DoesNotContain("RefreshShopTutorialContent(playVoice: true)", rebuildBody,
                "RebuildShopView() nao pode reiniciar a voz com playVoice: true.");

            string hideBody = ExtractMethodBody(src, "private void HideShopTutorialVisual()");
            StringAssert.Contains("StopShopTutorialVoice()", hideBody,
                "HideShopTutorialVisual() deve chamar StopShopTutorialVoice().");

            string destroyBody = ExtractMethodBody(src, "private void OnDestroy()");
            StringAssert.Contains("StopShopTutorialVoice()", destroyBody,
                "OnDestroy() deve chamar StopShopTutorialVoice().");

            StringAssert.DoesNotContain("CreatePrimitive", src,
                "KoorDwarfShopPanel.cs nao pode usar CreatePrimitive.");
            StringAssert.DoesNotContain("0.035f, 0.085f, 0.135f", src,
                "KoorDwarfShopPanel.cs nao pode usar o antigo fundo azul-marinho (0.035f, 0.085f, 0.135f); use obsidiana.");

            List<string> violations = FindForbiddenUnicodeViolationsInScript(panelPath);
            Assert.IsEmpty(violations,
                "KoorDwarfShopPanel.cs contem emojis/glifos Unicode proibidos:\n" + string.Join("\n", violations));
        }

        [Test]
        public void StaticGuards_VoiceLineServiceAndServer_HonorVolumeAndDwarfAliases()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string repoRoot = ResolveRepoRoot();

            string voiceServicePath = Path.Combine(assetsRoot, "Scripts", "Backend", "VoiceLineService.cs");
            Assert.IsTrue(File.Exists(voiceServicePath), $"VoiceLineService.cs ausente: {voiceServicePath}");
            string voiceSrc = File.ReadAllText(voiceServicePath);
            string coroutineBody = ExtractMethodBody(voiceSrc, "private IEnumerator RequestAndPlayCoroutine(");
            StringAssert.Contains("PlayClip(clip, volume);", coroutineBody,
                "RequestAndPlayCoroutine deve chamar PlayClip(clip, volume); respeitando o volume do chamador.");
            StringAssert.DoesNotContain("PlayClip(clip, VoiceVolume);", coroutineBody,
                "RequestAndPlayCoroutine nao deve fixar VoiceVolume.");

            string serverVoicePath = Path.Combine(repoRoot, "Server", "elevenlabs_voice.mjs");
            Assert.IsTrue(File.Exists(serverVoicePath), $"Server/elevenlabs_voice.mjs ausente: {serverVoicePath}");
            string serverSrc = File.ReadAllText(serverVoicePath);
            StringAssert.Contains("'koor_dwarf'", serverSrc);
            StringAssert.Contains("'gurim_korr'", serverSrc);
            StringAssert.Contains("'merchant'", serverSrc);
            StringAssert.Contains("'N2lVS1w4EtoT3dr4eOWO'", serverSrc);
        }

        [Test]
        public void StaticGuards_UiAssets_PortraitAndReplayIconExist()
        {
            string resourcesRoot = Path.Combine(ResolveGameAssetsRoot(), "Resources");
            string[] requiredRelPaths =
            {
                KoorDwarfShopTutorialCatalog.PortraitResourcePath + ".png",
                KoorDwarfShopTutorialCatalog.ReplayIconResourcePath + ".png"
            };

            foreach (string rel in requiredRelPaths)
            {
                string fullPath = Path.Combine(resourcesRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(File.Exists(fullPath), $"Asset PNG obrigatorio ausente: {rel}");
                Assert.IsTrue(File.Exists(fullPath + ".meta"), $"Arquivo .meta obrigatorio ausente: {rel}.meta");
                Assert.GreaterOrEqual(new FileInfo(fullPath).Length, 1024L, $"PNG suspeitamente pequeno: {rel}");

                byte[] header = new byte[4];
                using (var fs = File.OpenRead(fullPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(4, read, $"Cabecalho PNG incompleto: {rel}");
                }
                Assert.AreEqual(0x89, header[0], $"Assinatura PNG invalida em {rel}");
                Assert.AreEqual(0x50, header[1], $"Assinatura PNG invalida em {rel}");
                Assert.AreEqual(0x4E, header[2], $"Assinatura PNG invalida em {rel}");
                Assert.AreEqual(0x47, header[3], $"Assinatura PNG invalida em {rel}");

                string meta = File.ReadAllText(fullPath + ".meta");
                Assert.IsTrue(MetaGuidRegex.IsMatch(meta), $"GUID 32-hex lowercase invalido em {rel}.meta");
            }
        }
    }
}
