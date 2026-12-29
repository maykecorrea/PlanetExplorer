using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda puro Core (sem referencias graficas) para o portal dourado AAA do Coletor Dourado,
    /// texturas RGBA em Resources/Textures/VFX/GoldenPortal e integracao de nivel/defesa/cooldown.
    /// </summary>
    public sealed class GoldenJackpotPortalVfxGuardTests
    {
        private const string PortalVfxRelPath = "Game/Assets/Scripts/Presentation/Vfx/GoldenJackpotPortalVfx.cs";
        private const string DirectorRelPath = "Game/Assets/Scripts/Presentation/Monsters/JackpotGoblinSceneDirector.cs";
        private const string ActorRelPath = "Game/Assets/Scripts/Presentation/Monsters/JackpotGoblinRuntimeActor.cs";
        private const string KharDunJackpotRelPath = "Game/Assets/Scripts/Presentation/KharDunWorldCombatController.Jackpot.cs";

        private const string GoldenPortalDirRelPath = "Game/Assets/Resources/Textures/VFX/GoldenPortal";
        private const string RingPngName = "tex_golden_portal_ring.png";
        private const string SparkPngName = "tex_golden_spark_star.png";

        private static readonly byte[] PngSignature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        private static readonly Regex ReGuid = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ReAlphaIsTransparencyOn = new Regex(@"^\s*alphaIsTransparency:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex ReRotateLocalZSelf = new Regex(@"\.Rotate\s*\(\s*0f?\s*,\s*0f?\s*,[^;]*Space\.Self\s*\)");
        private static readonly Regex ReEuler90X = new Regex(@"Quaternion\.Euler\s*\(\s*90f?\s*,\s*0f?\s*,\s*0f?\s*\)");
        private static readonly Regex ReHardcodedDef4 = new Regex(@"\bDef\s*=\s*4\s*[,;]");
        private static readonly Regex ReHardcodedDefense4 = new Regex(@"\bDefense\s*=>\s*4f?\s*;");

        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Nao foi possivel localizar a raiz do repositorio.");
            return null;
        }

        private static string ReadRepoFile(string relPath)
        {
            string full = Path.Combine(FindRepoRoot(), relPath);
            Assert.IsTrue(File.Exists(full), "Arquivo ausente: " + relPath);
            return File.ReadAllText(full);
        }

        private static string StripComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            bool inLineComment = false;
            bool inBlockComment = false;
            bool inString = false;
            bool inVerbatimString = false;
            bool inChar = false;

            for (int i = 0; i < src.Length; i++)
            {
                char c = src[i];
                char next = i + 1 < src.Length ? src[i + 1] : '\0';

                if (inLineComment)
                {
                    if (c == '\n')
                    {
                        inLineComment = false;
                        sb.Append('\n');
                    }
                    continue;
                }
                if (inBlockComment)
                {
                    if (c == '*' && next == '/')
                    {
                        inBlockComment = false;
                        i++;
                    }
                    else if (c == '\n')
                    {
                        sb.Append('\n');
                    }
                    continue;
                }
                if (inVerbatimString)
                {
                    sb.Append(c);
                    if (c == '"' && next == '"')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inVerbatimString = false;
                    }
                    continue;
                }
                if (inString)
                {
                    sb.Append(c);
                    if (c == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '"')
                    {
                        inString = false;
                    }
                    continue;
                }
                if (inChar)
                {
                    sb.Append(c);
                    if (c == '\\' && next != '\0')
                    {
                        sb.Append(next);
                        i++;
                    }
                    else if (c == '\'')
                    {
                        inChar = false;
                    }
                    continue;
                }

                if (c == '/' && next == '/')
                {
                    inLineComment = true;
                    i++;
                    continue;
                }
                if (c == '/' && next == '*')
                {
                    inBlockComment = true;
                    i++;
                    continue;
                }
                if (c == '@' && next == '"')
                {
                    inVerbatimString = true;
                    sb.Append(c);
                    sb.Append(next);
                    i++;
                    continue;
                }
                if (c == '"')
                {
                    inString = true;
                    sb.Append(c);
                    continue;
                }
                if (c == '\'')
                {
                    inChar = true;
                    sb.Append(c);
                    continue;
                }

                sb.Append(c);
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string code, string signaturePattern)
        {
            var m = Regex.Match(code, signaturePattern);
            Assert.IsTrue(m.Success, "Assinatura de metodo nao encontrada: " + signaturePattern);

            int braceStart = code.IndexOf('{', m.Index);
            Assert.Greater(braceStart, -1, "Chave de abertura nao encontrada para: " + signaturePattern);

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            bool inChar = false;
            for (int i = braceStart; i < code.Length; i++)
            {
                char c = code[i];
                char next = i + 1 < code.Length ? code[i + 1] : '\0';

                if (inVerbatim)
                {
                    if (c == '"' && next == '"') { i++; continue; }
                    if (c == '"') inVerbatim = false;
                    continue;
                }
                if (inString)
                {
                    if (c == '\\' && next != '\0') { i++; continue; }
                    if (c == '"') inString = false;
                    continue;
                }
                if (inChar)
                {
                    if (c == '\\' && next != '\0') { i++; continue; }
                    if (c == '\'') inChar = false;
                    continue;
                }
                if (c == '@' && next == '"') { inVerbatim = true; i++; continue; }
                if (c == '"') { inString = true; continue; }
                if (c == '\'') { inChar = true; continue; }

                if (c == '{') depth++;
                else if (c == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(braceStart, i - braceStart + 1);
                }
            }

            Assert.Fail("Chave de fechamento nao encontrada para: " + signaturePattern);
            return string.Empty;
        }

        private static uint ReadBigEndianUInt32(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24)
                 | ((uint)data[offset + 1] << 16)
                 | ((uint)data[offset + 2] << 8)
                 | data[offset + 3];
        }

        private static void AssertPngRgbaDimensions(string fullPath, int expectedWidth, int expectedHeight)
        {
            Assert.IsTrue(File.Exists(fullPath), "PNG ausente: " + fullPath);
            byte[] header = new byte[29];
            using (var fs = File.OpenRead(fullPath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(header.Length, read, "PNG truncado: " + fullPath);
            }

            for (int i = 0; i < PngSignature.Length; i++)
                Assert.AreEqual(PngSignature[i], header[i], "Assinatura PNG invalida em: " + fullPath);

            Assert.AreEqual((byte)'I', header[12], "Chunk IHDR ausente em: " + fullPath);
            Assert.AreEqual((byte)'H', header[13], "Chunk IHDR ausente em: " + fullPath);
            Assert.AreEqual((byte)'D', header[14], "Chunk IHDR ausente em: " + fullPath);
            Assert.AreEqual((byte)'R', header[15], "Chunk IHDR ausente em: " + fullPath);

            int width = (int)ReadBigEndianUInt32(header, 16);
            int height = (int)ReadBigEndianUInt32(header, 20);
            byte bitDepth = header[24];
            byte colorType = header[25];

            Assert.AreEqual(expectedWidth, width, "Largura invalida em: " + fullPath);
            Assert.AreEqual(expectedHeight, height, "Altura invalida em: " + fullPath);
            Assert.AreEqual(8, bitDepth, "Bit depth esperado 8 em: " + fullPath);
            Assert.AreEqual(6, colorType, "PNG precisa ser RGBA (colorType 6) em: " + fullPath);
        }

        private static string ReadMetaGuid(string metaFullPath)
        {
            Assert.IsTrue(File.Exists(metaFullPath), "Arquivo .meta ausente: " + metaFullPath);
            string head = ReadFileHead(metaFullPath, 512);
            var m = ReGuid.Match(head);
            Assert.IsTrue(m.Success, "GUID valido (32 hex minusculo) nao encontrado em: " + metaFullPath);
            return m.Groups[1].Value;
        }

        private static string ReadFileHead(string fullPath, int maxChars)
        {
            var buf = new char[maxChars];
            using (var reader = new StreamReader(fullPath, Encoding.UTF8, detectEncodingFromByteOrderMarks: true))
            {
                int n = reader.ReadBlock(buf, 0, buf.Length);
                return new string(buf, 0, n);
            }
        }

        [Test]
        public void GoldenJackpotPortalVfx_UsesRealShaderProperties_CustomTextures_AndCleansMaterials()
        {
            string code = StripComments(ReadRepoFile(PortalVfxRelPath));

            // Proibe regressao para cilindros primitivos ou propriedades inexistentes
            StringAssert.DoesNotContain("PrimitiveType.Cylinder", code,
                "GoldenJackpotPortalVfx nao deve usar PrimitiveType.Cylinder.");
            StringAssert.DoesNotContain("\"_PrimaryColor\"", code,
                "VFX_CosmicPortalVortex nao possui _PrimaryColor.");
            StringAssert.DoesNotContain("\"_SecondaryColor\"", code,
                "VFX_CosmicPortalVortex nao possui _SecondaryColor.");

            // Nenhum cilindro/camada vertical pre-rotacionada em 90 graus X pode girar em Space.Self no eixo Z
            var preRotatedVerticals = new HashSet<string>(StringComparer.Ordinal);
            foreach (Match m in Regex.Matches(code, @"(\w+)\.localRotation\s*=\s*" + ReEuler90X.ToString()))
            {
                string varName = m.Groups[1].Value;
                if (varName.IndexOf("ground", StringComparison.OrdinalIgnoreCase) < 0)
                    preRotatedVerticals.Add(varName);
            }
            foreach (Match m in Regex.Matches(code, @"(\w+)\s*=\s*(\w+)\.transform\s*;"))
            {
                if (preRotatedVerticals.Contains(m.Groups[2].Value))
                    preRotatedVerticals.Add(m.Groups[1].Value);
            }
            foreach (string v in preRotatedVerticals)
            {
                Assert.IsFalse(
                    Regex.IsMatch(code, @"\b" + Regex.Escape(v) + @"\s*" + ReRotateLocalZSelf.ToString()),
                    $"Camada vertical pre-rotacionada '{v}' nao pode usar Rotate(0, 0, ..., Space.Self).");
            }

            // Propriedades reais do shader VFX_CosmicPortalVortex
            string[] requiredProps =
            {
                "\"_DeepColor\"",
                "\"_SwirlPrimary\"",
                "\"_SwirlSecondary\"",
                "\"_RimGold\"",
                "\"_ArchMode\""
            };
            foreach (string prop in requiredProps)
                StringAssert.Contains(prop, code, "Propriedade real ausente em GoldenJackpotPortalVfx: " + prop);

            // Texturas RGBA exclusivas do portal dourado
            StringAssert.Contains("tex_golden_portal_ring", code,
                "GoldenJackpotPortalVfx precisa carregar tex_golden_portal_ring.");
            StringAssert.Contains("tex_golden_spark_star", code,
                "GoldenJackpotPortalVfx precisa carregar tex_golden_spark_star.");

            // Limpeza de materiais runtime em OnDestroy()
            string onDestroyBody = ExtractMethodBody(code, @"\bvoid\s+OnDestroy\s*\(\s*\)");
            StringAssert.Contains("Destroy(", onDestroyBody,
                "GoldenJackpotPortalVfx.OnDestroy() precisa destruir os materiais criados em runtime.");
            Assert.IsTrue(
                Regex.IsMatch(onDestroyBody, @"mat|Mat|Material", RegexOptions.IgnoreCase),
                "GoldenJackpotPortalVfx.OnDestroy() precisa iterar/destruir os materiais runtime rastreados.");
        }

        [Test]
        public void GoldenPortalTextures_HaveValidRgbaDimensions_AlphaIsTransparency_AndUniqueGuids()
        {
            string repoRoot = FindRepoRoot();
            string assetsDir = Path.Combine(repoRoot, "Game", "Assets");
            string portalDir = Path.Combine(repoRoot, GoldenPortalDirRelPath);
            string ringPath = Path.Combine(portalDir, RingPngName);
            string sparkPath = Path.Combine(portalDir, SparkPngName);

            AssertPngRgbaDimensions(ringPath, 1024, 1024);
            AssertPngRgbaDimensions(sparkPath, 256, 256);

            string ringMetaPath = ringPath + ".meta";
            string sparkMetaPath = sparkPath + ".meta";
            string ringMeta = ReadRepoFile(Path.Combine(GoldenPortalDirRelPath, RingPngName + ".meta"));
            string sparkMeta = ReadRepoFile(Path.Combine(GoldenPortalDirRelPath, SparkPngName + ".meta"));

            Assert.IsTrue(ReAlphaIsTransparencyOn.IsMatch(ringMeta),
                "tex_golden_portal_ring.png.meta precisa ter alphaIsTransparency: 1.");
            Assert.IsTrue(ReAlphaIsTransparencyOn.IsMatch(sparkMeta),
                "tex_golden_spark_star.png.meta precisa ter alphaIsTransparency: 1.");

            string ringGuid = ReadMetaGuid(ringMetaPath);
            string sparkGuid = ReadMetaGuid(sparkMetaPath);
            Assert.AreNotEqual(ringGuid, sparkGuid, "Os GUIDs das texturas do portal dourado nao podem coincidir.");

            var targets = new Dictionary<string, int>(StringComparer.Ordinal)
            {
                { ringGuid, 0 },
                { sparkGuid, 0 }
            };

            string folderMetaPath = portalDir + ".meta";
            Assert.IsTrue(File.Exists(folderMetaPath), "Folder meta ausente: " + GoldenPortalDirRelPath + ".meta");
            string folderGuid = ReadMetaGuid(folderMetaPath);
            Assert.AreNotEqual(folderGuid, ringGuid);
            Assert.AreNotEqual(folderGuid, sparkGuid);
            targets[folderGuid] = 0;

            foreach (string metaFile in Directory.EnumerateFiles(assetsDir, "*.meta", SearchOption.AllDirectories))
            {
                string head = ReadFileHead(metaFile, 256);
                var m = ReGuid.Match(head);
                if (!m.Success) continue;
                string g = m.Groups[1].Value;
                if (targets.ContainsKey(g))
                    targets[g]++;
            }

            foreach (var kv in targets)
                Assert.AreEqual(1, kv.Value, $"GUID {kv.Key} deve ser unico em Game/Assets/**/*.meta (ocorrencias={kv.Value}).");
        }

        [Test]
        public void JackpotGoblinSceneDirector_ResolvesSectorLevel_AndStampsCooldownAfterActorCheck()
        {
            string code = StripComments(ReadRepoFile(DirectorRelPath));

            StringAssert.Contains("ResolveSectorMonsterLevel(", code,
                "JackpotGoblinSceneDirector precisa chamar JackpotGoblinRules.ResolveSectorMonsterLevel.");
            StringAssert.Contains("ComputeGoblinLevelForSector(", code,
                "JackpotGoblinSceneDirector precisa chamar JackpotGoblinRules.ComputeGoblinLevelForSector.");

            string trySpawnBody = ExtractMethodBody(code, @"\bJackpotGoblinRuntimeActor\s+TrySpawnInActiveScene\s*\(");
            int spawnCallIdx = trySpawnBody.IndexOf("SpawnInScene(", StringComparison.Ordinal);
            Assert.Greater(spawnCallIdx, -1, "TrySpawnInActiveScene precisa chamar SpawnInScene.");

            var stampMatches = Regex.Matches(trySpawnBody, @"_lastGlobalSpawnUnscaledTime\s*=");
            Assert.Greater(stampMatches.Count, 0,
                "TrySpawnInActiveScene precisa atualizar _lastGlobalSpawnUnscaledTime quando um novo ator nasce.");

            foreach (Match sm in stampMatches)
            {
                Assert.Greater(sm.Index, spawnCallIdx,
                    "_lastGlobalSpawnUnscaledTime nao pode ser atualizado antes de SpawnInScene.");

                string between = trySpawnBody.Substring(spawnCallIdx, sm.Index - spawnCallIdx);
                bool checkedActor = Regex.IsMatch(between, @"\bactor\s*!=\s*null\b")
                                 || Regex.IsMatch(between, @"\bif\s*\(\s*actor\s*==\s*null\s*\)\s*return\b");
                Assert.IsTrue(checkedActor,
                    "_lastGlobalSpawnUnscaledTime so pode ser gravado apos verificar actor != null.");
            }
        }

        [Test]
        public void JackpotGoblinActorAndKharDunController_UseComputeDefenseForLevel()
        {
            string actorCode = StripComments(ReadRepoFile(ActorRelPath));
            StringAssert.Contains("ComputeDefenseForLevel(", actorCode,
                "JackpotGoblinRuntimeActor precisa usar JackpotGoblinRules.ComputeDefenseForLevel.");
            Assert.IsFalse(ReHardcodedDefense4.IsMatch(actorCode),
                "JackpotGoblinRuntimeActor nao pode manter Defense => 4f fixo.");

            string kdCode = StripComments(ReadRepoFile(KharDunJackpotRelPath));
            StringAssert.Contains("ComputeDefenseForLevel(", kdCode,
                "KharDunWorldCombatController.Jackpot precisa usar JackpotGoblinRules.ComputeDefenseForLevel.");
            Assert.IsFalse(ReHardcodedDef4.IsMatch(kdCode),
                "KharDunWorldCombatController.Jackpot nao pode manter Def = 4 fixo.");
        }
    }
}
