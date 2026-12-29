using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guardas puras de Core EditMode (zero UnityEngine, zero Backend, zero Presentation)
    /// para integridade de clipes em .fbx.meta (StrategicMiniBosses e Khar-Dun) e
    /// nao-regressao dos drivers de animacao de monstros.
    /// </summary>
    public sealed class MonsterAllAnimationsAuditTests
    {
        private static readonly string[] StrategicMiniBossIds =
        {
            "mb_cao_basalto_magma",
            "mb_cerbero_ossario",
            "mb_devorador_fauces",
            "mb_escorpiao_carmesim",
        };

        private static readonly string[] StrategicMiniBossClips =
        {
            "Spawn",
            "Idle",
            "Walk",
            "Attack",
            "Defend",
            "CastMagic",
            "Skill",
            "Death",
        };

        private static readonly string[] KharDun12EmbeddedClipIds =
        {
            "monster_cavaleiro_espectral",
            "monster_juggernaut_blindado",
            "monster_golem_cogumelo",
            "monster_sapo_automato",
            "monster_dragaozinho_cristal",
            "monster_escorpiao_cristal",
            "monster_garca_mecanica",
            "monster_planta_carnivora",
            "monster_vespa_mecanica",
            "monster_olho_cosmico",
            "boss_colosso_subterraneo",
            "boss_colosso_caranguejo_cosmico",
        };

        private sealed class MetaClipEntry
        {
            public string Name;
            public string TakeName;
            public int LoopTime;
        }

        private static string ResolveRepoRoot()
        {
            string[] seeds = { AppContext.BaseDirectory, Directory.GetCurrentDirectory() };
            foreach (string seed in seeds)
            {
                string dir = seed;
                for (int depth = 0; depth < 12 && !string.IsNullOrEmpty(dir); depth++)
                {
                    if (Directory.Exists(Path.Combine(dir, "Game", "Assets")))
                        return dir;
                    dir = Directory.GetParent(dir)?.FullName;
                }
            }
            Assert.Fail($"Nao foi possivel localizar a raiz do repositorio a partir de AppContext.BaseDirectory='{AppContext.BaseDirectory}' ou CWD='{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static List<MetaClipEntry> ParseClipAnimations(string metaContent, string metaPath, out bool isEmptyInline)
        {
            isEmptyInline = false;
            var entries = new List<MetaClipEntry>();
            string[] lines = metaContent.Replace("\r\n", "\n").Split('\n');

            int clipHeaderIdx = -1;
            int headerIndent = 0;
            for (int i = 0; i < lines.Length; i++)
            {
                Match m = Regex.Match(lines[i], @"^(\s*)clipAnimations:\s*(.*)$");
                if (m.Success)
                {
                    clipHeaderIdx = i;
                    headerIndent = m.Groups[1].Value.Length;
                    if (Regex.IsMatch(m.Groups[2].Value.Trim(), @"^\[\s*\]$"))
                    {
                        isEmptyInline = true;
                        return entries;
                    }
                    break;
                }
            }

            Assert.GreaterOrEqual(clipHeaderIdx, 0, $"Secao 'clipAnimations:' ausente em {metaPath}.");

            MetaClipEntry current = null;
            for (int i = clipHeaderIdx + 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrWhiteSpace(line)) continue;

                int indent = 0;
                while (indent < line.Length && line[indent] == ' ') indent++;
                string trimmed = line.Substring(indent);

                bool isItemStart = indent == headerIndent && trimmed.StartsWith("- ", StringComparison.Ordinal);
                if (indent <= headerIndent && !isItemStart)
                    break;

                if (isItemStart)
                {
                    current = new MetaClipEntry { LoopTime = -1 };
                    entries.Add(current);
                    trimmed = trimmed.Substring(2).Trim();
                }

                if (current == null) continue;

                Match kv = Regex.Match(trimmed, @"^([A-Za-z0-9_]+):\s*(.*)$");
                if (!kv.Success) continue;

                string key = kv.Groups[1].Value;
                string val = kv.Groups[2].Value.Trim();
                if (key == "name") current.Name = val;
                else if (key == "takeName") current.TakeName = val;
                else if (key == "loopTime" && int.TryParse(val, out int lt)) current.LoopTime = lt;
            }

            return entries;
        }

        private static string ExtractBracedBlock(string source, int openBraceIndex, string contextLabel)
        {
            Assert.GreaterOrEqual(openBraceIndex, 0, $"Chave de abertura nao encontrada para {contextLabel}.");
            Assert.AreEqual('{', source[openBraceIndex], $"Esperada '{{' para {contextLabel}.");

            int depth = 0;
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inChar = false;

            for (int i = openBraceIndex; i < source.Length; i++)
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

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return source.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
            }

            Assert.Fail($"Bloco desbalanceado para {contextLabel}.");
            return string.Empty;
        }

        private static string ExtractMethodBody(string source, string signaturePattern, string contextLabel)
        {
            Match m = Regex.Match(source, signaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Assinatura nao encontrada para {contextLabel}: {signaturePattern}");
            int openBrace = source.IndexOf('{', m.Index + m.Length - 1);
            return ExtractBracedBlock(source, openBrace, contextLabel);
        }

        [Test]
        public void StrategicMiniBosses_MetaTakeNames_HaveNoBogusArmaturePrefix()
        {
            string root = ResolveRepoRoot();
            string dir = Path.Combine(root, "Game", "Assets", "Resources", "Models", "StrategicMiniBosses");

            foreach (string id in StrategicMiniBossIds)
            {
                string metaPath = Path.Combine(dir, $"{id}.fbx.meta");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {metaPath}");

                string text = File.ReadAllText(metaPath);
                Assert.IsFalse(
                    Regex.IsMatch(text, @"(?m)^\s*takeName:\s*mb_"),
                    $"{id}.fbx.meta ainda contem prefixo invalido 'takeName: mb_'.");

                List<MetaClipEntry> clips = ParseClipAnimations(text, metaPath, out bool isEmptyInline);
                Assert.IsFalse(isEmptyInline, $"{id}.fbx.meta nao pode ter 'clipAnimations: []'.");
                Assert.AreEqual(StrategicMiniBossClips.Length, clips.Count,
                    $"{id}.fbx.meta deve conter exatamente {StrategicMiniBossClips.Length} clipes.");

                var byName = new Dictionary<string, MetaClipEntry>(StringComparer.Ordinal);
                foreach (MetaClipEntry clip in clips)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(clip.Name), $"{id}.fbx.meta tem clipe sem 'name'.");
                    Assert.IsTrue(byName.TryAdd(clip.Name, clip), $"{id}.fbx.meta tem clipe duplicado '{clip.Name}'.");
                }

                foreach (string expectedClip in StrategicMiniBossClips)
                {
                    Assert.IsTrue(byName.TryGetValue(expectedClip, out MetaClipEntry entry),
                        $"{id}.fbx.meta esta sem o clipe '{expectedClip}'.");
                    Assert.AreEqual(expectedClip, entry.TakeName,
                        $"{id}.fbx.meta clipe '{expectedClip}' deve ter takeName='{expectedClip}' (atual: '{entry.TakeName}').");

                    int expectedLoop = (expectedClip == "Idle" || expectedClip == "Walk") ? 1 : 0;
                    Assert.AreEqual(expectedLoop, entry.LoopTime,
                        $"{id}.fbx.meta clipe '{expectedClip}' deve ter loopTime={expectedLoop} (atual: {entry.LoopTime}).");
                }
            }
        }

        [Test]
        public void KharDunCustomMonsters_All12EmbeddedClipMetas_HaveExplicitLoopingClips()
        {
            string root = ResolveRepoRoot();
            string dir = Path.Combine(root, "Game", "Assets", "Resources", "Models", "KharDun");

            var expectedLoopClips = new[] { "idle", "walk" };
            var expectedOneShotClips = new[] { "attack", "hit", "death" };

            foreach (string id in KharDun12EmbeddedClipIds)
            {
                string metaPath = Path.Combine(dir, $"{id}.fbx.meta");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {metaPath}");

                string text = File.ReadAllText(metaPath);
                Assert.IsTrue(
                    Regex.IsMatch(text, @"(?m)^\s*meshCompression:\s*0\s*$"),
                    $"{id}.fbx.meta precisa manter meshCompression: 0.");

                List<MetaClipEntry> clips = ParseClipAnimations(text, metaPath, out bool isEmptyInline);
                Assert.IsFalse(isEmptyInline, $"{id}.fbx.meta nao pode ter 'clipAnimations: []'.");
                Assert.GreaterOrEqual(clips.Count, 5, $"{id}.fbx.meta precisa declarar os clipes explicitos.");

                var byLowerName = new Dictionary<string, MetaClipEntry>(StringComparer.OrdinalIgnoreCase);
                foreach (MetaClipEntry clip in clips)
                {
                    Assert.IsFalse(string.IsNullOrWhiteSpace(clip.Name), $"{id}.fbx.meta tem clipe sem 'name'.");
                    Assert.IsFalse(string.IsNullOrWhiteSpace(clip.TakeName), $"{id}.fbx.meta clipe '{clip.Name}' sem 'takeName'.");
                    Assert.IsTrue(byLowerName.TryAdd(clip.Name, clip), $"{id}.fbx.meta tem clipe duplicado '{clip.Name}'.");
                }

                foreach (string loopName in expectedLoopClips)
                {
                    Assert.IsTrue(byLowerName.TryGetValue(loopName, out MetaClipEntry entry),
                        $"{id}.fbx.meta esta sem o clipe de loop '{loopName}'.");
                    Assert.AreEqual(1, entry.LoopTime,
                        $"{id}.fbx.meta clipe '{loopName}' deve ter loopTime: 1 (atual: {entry.LoopTime}).");
                }

                foreach (string shotName in expectedOneShotClips)
                {
                    Assert.IsTrue(byLowerName.TryGetValue(shotName, out MetaClipEntry entry),
                        $"{id}.fbx.meta esta sem o clipe one-shot '{shotName}'.");
                    Assert.AreEqual(0, entry.LoopTime,
                        $"{id}.fbx.meta clipe '{shotName}' deve ter loopTime: 0 (atual: {entry.LoopTime}).");
                }
            }
        }

        [Test]
        public void MonsterAnimationDrivers_RegressionSourceGuards()
        {
            // 1. Regra pura: WalkPlaybackRate retorna 0f quando parado.
            Assert.AreEqual(0f, KharDunCustomMonsterClipRules.WalkPlaybackRate(0f, 4.6f), 1e-6f,
                "WalkPlaybackRate(0f, 4.6f) deve retornar 0f para evitar patinagem parado.");
            Assert.AreEqual(0f, KharDunCustomMonsterClipRules.WalkPlaybackRate(0.05f, 4.6f), 1e-6f,
                "WalkPlaybackRate abaixo/igual ao limiar parado (0.05f) deve retornar 0f.");
            Assert.Greater(KharDunCustomMonsterClipRules.WalkPlaybackRate(4.6f, 4.6f), 0.7f,
                "WalkPlaybackRate em velocidade nominal deve manter taxa positiva.");

            string root = ResolveRepoRoot();

            // 2. KharDunLavaWolfAnimator.cs: nao forca want = "Idle" incondicionalmente quando _deathT >= 0f.
            string lavaWolfPath = Path.Combine(root, "Game", "Assets", "Scripts", "Presentation", "KharDunLavaWolfAnimator.cs");
            string lavaWolfSrc = File.ReadAllText(lavaWolfPath);
            string driveSkeletalBody = ExtractMethodBody(lavaWolfSrc, @"private\s+void\s+DriveSkeletalClips\s*\([^)]*\)\s*\{", "KharDunLavaWolfAnimator.DriveSkeletalClips");
            Assert.IsFalse(
                Regex.IsMatch(driveSkeletalBody, @"if\s*\(\s*_deathT\s*>=\s*0f\s*\)\s*want\s*=\s*""Idle""\s*;"),
                "KharDunLavaWolfAnimator.DriveSkeletalClips nao deve forcar want = \"Idle\" incondicionalmente quando _deathT >= 0f.");
            Assert.IsTrue(
                Regex.IsMatch(driveSkeletalBody, @"FindClipState\s*\(\s*""Death""\s*\)"),
                "KharDunLavaWolfAnimator.DriveSkeletalClips deve buscar o clipe real \"Death\" quando _deathT >= 0f.");

            // 3. PlanetaryMonsterAnimationDriver.cs: usa GetComponentInChildren<Animator>(true).
            string pmPath = Path.Combine(root, "Game", "Assets", "Scripts", "Presentation", "Combat", "PlanetaryMonsterAnimationDriver.cs");
            string pmSrc = File.ReadAllText(pmPath);
            StringAssert.Contains("GetComponentInChildren<Animator>(true)", pmSrc,
                "PlanetaryMonsterAnimationDriver deve reutilizar Animator em filhos via GetComponentInChildren<Animator>(true).");
            StringAssert.DoesNotContain("_modelRoot.GetComponent<Animator>()", pmSrc,
                "PlanetaryMonsterAnimationDriver nao deve usar _modelRoot.GetComponent<Animator>().");

            // 4. SpaceMonsterAnimationDriver.cs: shrink de morte (0.28f) so roda quando falta clipe real de Death.
            string smPath = Path.Combine(root, "Game", "Assets", "Scripts", "Presentation", "Cosmos", "SpaceMonsterAnimationDriver.cs");
            string smSrc = File.ReadAllText(smPath);
            Match deathBranch = Regex.Match(smSrc, @"if\s*\(\s*_currentState\s*==\s*SpaceMonsterAnimState\.Death\s*\)\s*\{");
            Assert.IsTrue(deathBranch.Success, "Bloco SpaceMonsterAnimState.Death nao encontrado em SpaceMonsterAnimationDriver.cs.");
            string deathBlock = ExtractBracedBlock(smSrc, deathBranch.Index + deathBranch.Length - 1, "SpaceMonsterAnimationDriver Death branch");
            Match missingClipGuard = Regex.Match(deathBlock, @"if\s*\(\s*!hasRealDeathClip\s*\)\s*\{");
            Assert.IsTrue(missingClipGuard.Success,
                "SpaceMonsterAnimationDriver deve proteger o encolhimento de morte atras de '!hasRealDeathClip'.");
            string guardedDeathBlock = ExtractBracedBlock(deathBlock, missingClipGuard.Index + missingClipGuard.Length - 1, "SpaceMonsterAnimationDriver !hasRealDeathClip");
            StringAssert.Contains("0.28f", guardedDeathBlock,
                "O fallback de encolhimento 0.28f deve ficar dentro do guarda '!hasRealDeathClip'.");
            string unguardedDeathRemainder = deathBlock.Remove(missingClipGuard.Index, missingClipGuard.Length - 1 + guardedDeathBlock.Length);
            StringAssert.DoesNotContain("0.28f", unguardedDeathRemainder,
                "SpaceMonsterAnimationDriver nao deve aplicar encolhimento 0.28f fora do guarda de clipe ausente.");

            // 5. MonsterAnimationController.cs: PlayClipInternal reseta speed = 1f.
            string macPath = Path.Combine(root, "Game", "Assets", "Scripts", "Presentation", "MonsterAnimationController.cs");
            string macSrc = File.ReadAllText(macPath);
            string playClipBody = ExtractMethodBody(macSrc, @"private\s+void\s+PlayClipInternal\s*\([^)]*\)\s*\{", "MonsterAnimationController.PlayClipInternal");
            Assert.IsTrue(
                Regex.IsMatch(playClipBody, @"\bst\.speed\s*=\s*1f\s*;"),
                "MonsterAnimationController.PlayClipInternal deve resetar st.speed = 1f.");

            // 6. VaelMoraMobRig.cs: PlayDeath() limpa _hitT e _recoilT usando o sentinela inativo (-1f).
            string vmPath = Path.Combine(root, "Game", "Assets", "Scripts", "Presentation", "VaelMora", "VaelMoraMobRig.cs");
            string vmSrc = File.ReadAllText(vmPath);
            string playDeathBody = ExtractMethodBody(vmSrc, @"public\s+void\s+PlayDeath\s*\(\s*\)\s*\{", "VaelMoraMobRig.PlayDeath");
            Assert.IsTrue(
                Regex.IsMatch(playDeathBody, @"\b_hitT\s*=\s*-1f\s*;"),
                "VaelMoraMobRig.PlayDeath deve limpar _hitT com o sentinela inativo -1f (nao 0f, que reativa o timer >= 0f).");
            Assert.IsTrue(
                Regex.IsMatch(playDeathBody, @"\b_recoilT\s*=\s*-1f\s*;"),
                "VaelMoraMobRig.PlayDeath deve limpar _recoilT com o sentinela inativo -1f (nao 0f, que reativa o timer >= 0f).");
        }
    }
}
