using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Contratos estaticos e de assets para a prioridade da Radio Cosmica e
    /// ambiencias urbanas puras (Aurea-Nexo e Porto Livre de ANU).
    /// </summary>
    public sealed class MainCityRadioAndAmbienceTests
    {
        private static string ResolveRepoRoot()
        {
            if (!string.IsNullOrEmpty(Application.dataPath))
            {
                DirectoryInfo gameDir = Directory.GetParent(Application.dataPath);
                DirectoryInfo repoDir = gameDir?.Parent;
                if (repoDir != null && Directory.Exists(Path.Combine(repoDir.FullName, "Game", "Assets", "Scripts")))
                    return repoDir.FullName;
            }

            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                if (Directory.Exists(Path.Combine(dir, "Game", "Assets", "Scripts")))
                    return dir;
                if (Directory.Exists(Path.Combine(dir, "Assets", "Scripts")))
                    return Directory.GetParent(dir)?.FullName ?? dir;
                dir = Directory.GetParent(dir)?.FullName;
            }

            return Directory.GetCurrentDirectory();
        }

        private static string AssetsRoot
        {
            get
            {
                if (!string.IsNullOrEmpty(Application.dataPath) &&
                    Directory.Exists(Path.Combine(Application.dataPath, "Scripts")))
                {
                    return Application.dataPath;
                }

                return Path.Combine(ResolveRepoRoot(), "Game", "Assets");
            }
        }

        private static string ResolveAssetPath(string relativeAssetPath)
        {
            return Path.Combine(AssetsRoot, relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
        }

        private static string ReadAssetText(string relativeAssetPath)
        {
            string fullPath = ResolveAssetPath(relativeAssetPath);
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo esperado ausente: {relativeAssetPath}");
            return File.ReadAllText(fullPath);
        }

        private static string ExtractBraceBlock(string source, string anchorPattern)
        {
            Match match = Regex.Match(source, anchorPattern);
            Assert.IsTrue(match.Success, $"Bloco esperado nao encontrado: {anchorPattern}");

            int openIndex = source.IndexOf('{', match.Index + match.Length);
            Assert.GreaterOrEqual(openIndex, 0, $"Chave de abertura ausente apos: {anchorPattern}");

            int depth = 0;
            bool inString = false;
            bool inChar = false;
            bool inLineComment = false;
            bool inBlockComment = false;

            for (int i = openIndex; i < source.Length; i++)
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
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    continue;
                }

                if (inString)
                {
                    if (c == '\\') { i++; continue; }
                    if (c == '"') inString = false;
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
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{')
                {
                    depth++;
                }
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openIndex, i - openIndex + 1);
                }
            }

            Assert.Fail($"Bloco sem chave de fechamento apos: {anchorPattern}");
            return string.Empty;
        }

        [Test]
        public void CityAmbienceRecipe_HasNoMusicalPadsOrInstruments()
        {
            string scriptPath = Path.Combine(ResolveRepoRoot(), "tools", "mystic_audio", "build_mystic_audio_library.py");
            if (!File.Exists(scriptPath))
            {
                Assert.Ignore("tools/mystic_audio/build_mystic_audio_library.py unavailable in this build.");
                return;
            }

            string script = File.ReadAllText(scriptPath);
            string[] cityLoops = { "amb_aurea_nexo_loop", "amb_porto_livre_anu_loop" };
            string[] forbiddenTokens = { "strings_warm", "celesta_chime", "harp_cmaj9", "pad_newage", "flute_d5" };

            foreach (string loopName in cityLoops)
            {
                Match tupleMatch = Regex.Match(
                    script,
                    @"\(\s*""" + Regex.Escape(loopName) + @"""[^)]*\)",
                    RegexOptions.Singleline);
                Assert.IsTrue(tupleMatch.Success, $"Receita ausente em build_mystic_audio_library.py: {loopName}");

                string recipeTuple = tupleMatch.Value;
                foreach (string token in forbiddenTokens)
                {
                    Assert.IsFalse(
                        recipeTuple.IndexOf(token, StringComparison.OrdinalIgnoreCase) >= 0,
                        $"Ambiencia urbana '{loopName}' nao pode conter camada musical '{token}': {recipeTuple}");
                }
            }
        }

        [Test]
        public void CityAmbienceOggs_ExistAndHaveValidMetas()
        {
            string[] relativeOggs =
            {
                "Resources/Audio/SFX/ambience/amb_aurea_nexo_loop.ogg",
                "Resources/Audio/SFX/ambience/amb_porto_livre_anu_loop.ogg"
            };

            foreach (string relOgg in relativeOggs)
            {
                string oggPath = ResolveAssetPath(relOgg);
                string metaPath = oggPath + ".meta";

                Assert.IsTrue(File.Exists(oggPath), $"OGG de ambiencia ausente: {relOgg}");
                Assert.Greater(new FileInfo(oggPath).Length, 1024L, $"OGG de ambiencia vazio ou truncado: {relOgg}");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente para ambiencia: {relOgg}.meta");

                string meta = File.ReadAllText(metaPath);
                Assert.IsTrue(
                    Regex.IsMatch(meta, @"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline),
                    $"Meta sem GUID 32-hex valido: {relOgg}.meta");
            }
        }

        [Test]
        public void GameAudioManager_HasRadioPriorityContracts()
        {
            string source = ReadAssetText("Scripts/Presentation/Audio/GameAudioManager.cs");

            Assert.IsTrue(
                Regex.IsMatch(source, @"\bbool\s+HasActiveAudioOrVideoBgm\b"),
                "GameAudioManager.cs deve expor a propriedade bool HasActiveAudioOrVideoBgm.");

            string catalogBlock = ExtractBraceBlock(source, @"\bOfficialRadioCatalog\s*=");
            StringAssert.Contains(
                "\"bgm_selva_vyr\"",
                catalogBlock,
                "OfficialRadioCatalog deve registrar bgm_selva_vyr.");

            string noneBranch = ExtractBraceBlock(source, @"if\s*\(\s*track\s*==\s*GameBgmTrack\.None\s*\)\s*(?=\{)");
            Assert.IsTrue(
                Regex.IsMatch(noneBranch, @"\bIsManualTrackOverrideActive\s*=\s*false\s*;"),
                "O branch track == GameBgmTrack.None deve resetar IsManualTrackOverrideActive = false.");
        }

        [Test]
        public void MainCityAndCoastalCapital_MountRadioWithoutCuttingActiveTrack()
        {
            string[] controllers =
            {
                "Scripts/Presentation/AureaNexo/AureaNexoRuntimeController.UnifiedHud.cs",
                "Scripts/Presentation/CoracaoAnu/PortoLivreAnuRuntimeController.cs"
            };

            foreach (string relPath in controllers)
            {
                string source = ReadAssetText(relPath);
                StringAssert.Contains(
                    "BgmMusicPlayerOverlay.Ensure(bgm)",
                    source,
                    $"{relPath} deve montar a Radio via BgmMusicPlayerOverlay.Ensure(bgm).");
                StringAssert.Contains(
                    "!bgm.IsManualTrackOverrideActive",
                    source,
                    $"{relPath} deve respeitar !bgm.IsManualTrackOverrideActive antes de tocar a faixa padrao.");
            }
        }

        [Test]
        public void GameBootstrapController_DoesNotSpamPlayBgmEveryFrame()
        {
            string source = ReadAssetText("Scripts/Presentation/GameBootstrapController.cs");

            StringAssert.Contains(
                "_lastAutoRequestedBgmTrack",
                source,
                "GameBootstrapController.cs deve rastrear _lastAutoRequestedBgmTrack para evitar chamadas repetidas por frame.");
            StringAssert.Contains(
                "!AudioManager.IsManualTrackOverrideActive",
                source,
                "GameBootstrapController.cs deve checar !AudioManager.IsManualTrackOverrideActive antes de chamar PlayBgm.");
        }

        [Test]
        public void SelvaVyr_DoesNotHijackManualRadio()
        {
            string source = ReadAssetText("Scripts/Presentation/SelvaVyr/SelvaVyrRuntimeController.UnifiedHud.cs");
            StringAssert.DoesNotContain(
                "SelectPlayerTrack(",
                source,
                "SelvaVyrRuntimeController.UnifiedHud.cs nao deve chamar SelectPlayerTrack( e sequestrar a Radio manual.");
        }
    }
}
