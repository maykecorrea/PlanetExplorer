using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Monsters;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guardas EditMode puro-Core (zero UnityEngine, zero Backend, zero Presentation) para os assets
    /// e wiring do Batch B: amuleto arc_18_espectro_fase, 5 retratos do Bestiario, 61/61 mapas emissivos
    /// de pets PBR, 3 normal maps Archon re-bakeados, 3 sets PBR de naves inimigas e 2 sets PBR de naves Armada.
    /// </summary>
    [TestFixture]
    public sealed class BatchBPendingAssetsTests
    {
        private const int ArchonNormalMinBytes = 200_000;

        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Regex GuidRegex = new Regex(@"^guid:\s*[0-9a-f]{32}\s*$", RegexOptions.Multiline);
        private static readonly Regex TextureType1Regex = new Regex(@"^\s*textureType:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex Srgb0Regex = new Regex(@"^\s*sRGBTexture:\s*0\s*$", RegexOptions.Multiline);
        private static readonly Regex Srgb1Regex = new Regex(@"^\s*sRGBTexture:\s*1\s*$", RegexOptions.Multiline);
        private static readonly Regex WrapU0Regex = new Regex(@"^\s*wrapU:\s*0\s*$", RegexOptions.Multiline);
        private static readonly Regex WrapV0Regex = new Regex(@"^\s*wrapV:\s*0\s*$", RegexOptions.Multiline);

        private static readonly string[] BestiarySpeciesIds =
        {
            "monster_besouro_cristal_filhote",
            "monster_besouro_cristal_alfa",
            "khardun_crystal_scorpion",
            "khardun_garca_mecanica",
            "khardun_cavaleiro_espectral",
        };

        private static readonly string[] BatchBPetEmissiveFiles =
        {
            "pet_t1_siri_salino_emissive.png",
            "pet_t2_mariposa_fosforo_emissive.png",
            "pet_t2_quelonio_coral_emissive.png",
            "pet_t2_raposa_espelho_emissive.png",
            "pet_t2_vespa_prisma_emissive.png",
            "pet_t4_enguia_aurora_emissive.png",
            "pet_t5_calice_alvorada_emissive.png",
            "pet_t5_esfinge_silica_emissive.png",
        };

        private static readonly string[] ArchonNormalFiles =
        {
            "archon_monster_abyss_pit_normal.png",
            "archon_cathedral_citadel_normal.png",
            "archon_barricade_normal.png",
        };

        private static readonly string[] EnemyShipIds =
        {
            "enemy_archon_cruiser",
            "enemy_leviathan_dreadnought",
            "enemy_void_interceptor",
        };

        private static readonly string[] EnemyShipMapSuffixes =
        {
            "_albedo",
            "_normal",
            "_metallic_smoothness",
            "_emissive",
        };

        private static readonly string[] ArmadaShipIds =
        {
            "ship_anu_railgun_destroyer",
            "ship_archon_void_scythe",
        };

        private static readonly string[] ArmadaShipMapSuffixes =
        {
            "_albedo",
            "_normal",
            "_metallic",
            "_emissive",
        };

        [Test]
        public void AmuletArc18EspectroFase_AssetExists_AndResolvesWithoutArcDeathFallback()
        {
            string root = ResolveRepoRoot();
            string pngPath = AssertAssetAndMeta(
                root,
                "Game/Assets/Resources/Textures/UI/Items/Amulets/neck_arc_18_espectro_fase_t6.png");
            AssertPngSignature(pngPath);

            string resolved = TieredGearAndJewelrySystem.ResolveSkillAmuletTexturePath("arc_18_espectro_fase");
            Assert.AreEqual(
                "Textures/UI/Items/Amulets/neck_arc_18_espectro_fase_t6",
                resolved,
                "arc_18_espectro_fase deve resolver para a arte dedicada sem fallback.");

            string src = ReadNormalized(root, "Game", "Assets", "Scripts", "Core", "Items", "TieredGearAndJewelrySystem.cs");
            Assert.IsFalse(
                Regex.IsMatch(src, @"\[\s*""arc_18_espectro_fase""\s*\]\s*=\s*""arc_death"""),
                "TieredGearAndJewelrySystem.cs nao deve mais mapear arc_18_espectro_fase para arc_death.");
        }

        [Test]
        public void BestiaryBatchBPortraits_Exist_AndCodexHasNoFallbackOverride()
        {
            string root = ResolveRepoRoot();
            string codexSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Core", "Monsters", "MonsterBestiaryCodex.cs");
            int methodIdx = codexSrc.IndexOf("public static string ResolvePortraitFallbackPath(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodIdx, 0, "Metodo ResolvePortraitFallbackPath nao encontrado em MonsterBestiaryCodex.cs.");
            int openBrace = codexSrc.IndexOf('{', methodIdx);
            string methodBody = ExtractBracedBlock(codexSrc, openBrace, "ResolvePortraitFallbackPath");

            foreach (string speciesId in BestiarySpeciesIds)
            {
                string pngPath = AssertAssetAndMeta(
                    root,
                    $"Game/Assets/Resources/Textures/UI/Bestiary/{speciesId}.png");
                AssertPngSignature(pngPath);

                string fallback = MonsterBestiaryCodex.ResolvePortraitFallbackPath(speciesId);
                Assert.IsTrue(
                    string.IsNullOrEmpty(fallback),
                    $"MonsterBestiaryCodex.ResolvePortraitFallbackPath('{speciesId}') ainda retornou fallback '{fallback}'.");

                Assert.IsFalse(
                    methodBody.Contains($"\"{speciesId}\"", StringComparison.OrdinalIgnoreCase),
                    $"ResolvePortraitFallbackPath ainda referencia '{speciesId}' explicitamente.");
            }
        }

        [Test]
        public void PetPbrEmissives_BatchBAndAllAlbedos_HaveMatchingMaps()
        {
            string root = ResolveRepoRoot();
            string petsDir = Path.Combine(root, "Game", "Assets", "Resources", "Textures", "Pets", "PBR");
            Assert.IsTrue(Directory.Exists(petsDir), $"Diretorio ausente: {petsDir}");

            foreach (string fileName in BatchBPetEmissiveFiles)
            {
                string pngPath = AssertAssetAndMeta(root, $"Game/Assets/Resources/Textures/Pets/PBR/{fileName}");
                AssertPngSignature(pngPath);
            }

            string[] albedoFiles = Directory.GetFiles(petsDir, "*_albedo.png", SearchOption.TopDirectoryOnly);
            Array.Sort(albedoFiles, StringComparer.OrdinalIgnoreCase);
            Assert.GreaterOrEqual(
                albedoFiles.Length,
                61,
                "Esperados pelo menos 61 arquivos *_albedo.png em Resources/Textures/Pets/PBR/.");

            var missing = new List<string>();
            foreach (string albedoPath in albedoFiles)
            {
                string albedoName = Path.GetFileName(albedoPath);
                string emissiveName = albedoName.Substring(0, albedoName.Length - "_albedo.png".Length) + "_emissive.png";
                string emissivePath = Path.Combine(petsDir, emissiveName);
                string metaPath = emissivePath + ".meta";

                if (!File.Exists(emissivePath) || new FileInfo(emissivePath).Length == 0)
                {
                    missing.Add(emissiveName + " (png ausente ou vazio)");
                    continue;
                }
                if (!File.Exists(metaPath) || !GuidRegex.IsMatch(File.ReadAllText(metaPath)))
                {
                    missing.Add(emissiveName + " (.meta ausente ou guid invalido)");
                    continue;
                }
                AssertPngSignature(emissivePath);
            }

            Assert.IsEmpty(
                missing,
                $"Pets com *_emissive.png ausente/invalido ({missing.Count}/{albedoFiles.Length}): {string.Join(", ", missing)}");
        }

        [Test]
        public void ArchonNormalMaps_AreNonTrivialAndPreserveLinearNormalImporterSettings()
        {
            string root = ResolveRepoRoot();
            foreach (string fileName in ArchonNormalFiles)
            {
                string relPath = $"Game/Assets/Resources/Textures/SquadBattle/Models/{fileName}";
                string pngPath = AssertAssetAndMeta(root, relPath);
                AssertPngSignature(pngPath);

                long sizeBytes = new FileInfo(pngPath).Length;
                Assert.Greater(
                    sizeBytes,
                    ArchonNormalMinBytes,
                    $"{relPath} deve ter > {ArchonNormalMinBytes} bytes (atual: {sizeBytes}).");

                string meta = File.ReadAllText(pngPath + ".meta").Replace("\r\n", "\n");
                Assert.IsTrue(TextureType1Regex.IsMatch(meta), $"{relPath}.meta deve manter textureType: 1.");
                Assert.IsTrue(Srgb0Regex.IsMatch(meta), $"{relPath}.meta deve manter sRGBTexture: 0.");
            }
        }

        [Test]
        public void EnemyShipPbrSets_ExistWithRepeatWrap_AndSpaceControllerLoadsEnemiesFolder()
        {
            string root = ResolveRepoRoot();
            string folderMetaPath = Path.Combine(root, "Game", "Assets", "Resources", "Textures", "Ships", "Enemies.meta");
            Assert.IsTrue(File.Exists(folderMetaPath), $"Meta de pasta ausente: {folderMetaPath}");
            Assert.IsTrue(
                GuidRegex.IsMatch(File.ReadAllText(folderMetaPath).Replace("\r\n", "\n")),
                "Enemies.meta deve conter guid valido de 32 hex minusculos.");

            int checkedCount = 0;
            foreach (string shipId in EnemyShipIds)
            {
                foreach (string suffix in EnemyShipMapSuffixes)
                {
                    string relPath = $"Game/Assets/Resources/Textures/Ships/Enemies/{shipId}{suffix}.png";
                    string pngPath = AssertAssetAndMeta(root, relPath);
                    AssertPngSignature(pngPath);

                    string meta = File.ReadAllText(pngPath + ".meta").Replace("\r\n", "\n");
                    Assert.IsTrue(WrapU0Regex.IsMatch(meta), $"{relPath}.meta deve usar wrapU: 0 (Repeat).");
                    Assert.IsTrue(WrapV0Regex.IsMatch(meta), $"{relPath}.meta deve usar wrapV: 0 (Repeat).");

                    if (suffix == "_normal")
                    {
                        Assert.IsTrue(TextureType1Regex.IsMatch(meta), $"{relPath}.meta deve usar textureType: 1.");
                        Assert.IsTrue(Srgb0Regex.IsMatch(meta), $"{relPath}.meta deve usar sRGBTexture: 0.");
                    }
                    else if (suffix == "_metallic_smoothness")
                    {
                        Assert.IsTrue(Srgb0Regex.IsMatch(meta), $"{relPath}.meta deve usar sRGBTexture: 0.");
                    }
                    else
                    {
                        Assert.IsTrue(Srgb1Regex.IsMatch(meta), $"{relPath}.meta deve usar sRGBTexture: 1.");
                    }

                    checkedCount++;
                }
            }

            Assert.AreEqual(12, checkedCount, "Esperados 12 mapas PBR de naves inimigas (3 x 4).");

            string ctrlSrc = ReadNormalized(
                root,
                "Game",
                "Assets",
                "Scripts",
                "Presentation",
                "SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs");
            Assert.IsTrue(
                ctrlSrc.Contains("Textures/Ships/Enemies/", StringComparison.Ordinal),
                "SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs deve carregar de Textures/Ships/Enemies/.");
            Assert.IsTrue(
                ctrlSrc.Contains("TextureWrapMode.Repeat", StringComparison.Ordinal),
                "SpaceFlightWorld3DController.EnemyGuardsAndPlanetEntry.cs deve definir TextureWrapMode.Repeat.");
        }

        [Test]
        public void ArmadaShipPbrSets_Exist_AndPlayableShipCatalogSetsPbrTexturePrefix()
        {
            string root = ResolveRepoRoot();
            string catalogSrc = ReadNormalized(root, "Game", "Assets", "Scripts", "Core", "Cosmos", "PlayableShipCatalog.cs");

            int checkedCount = 0;
            foreach (string shipId in ArmadaShipIds)
            {
                string expectedPrefix = $"Textures/Ships/Armada/{shipId}";
                PlayableShipDefinition def = PlayableShipCatalog.TryGetExact(shipId);
                Assert.IsNotNull(def, $"PlayableShipCatalog.TryGetExact('{shipId}') retornou null.");
                Assert.AreEqual(
                    expectedPrefix,
                    def.PbrTexturePrefix,
                    $"PbrTexturePrefix incorreto para '{shipId}'.");

                Assert.IsTrue(
                    catalogSrc.Contains($"PbrTexturePrefix = \"{expectedPrefix}\"", StringComparison.Ordinal),
                    $"PlayableShipCatalog.cs deve conter PbrTexturePrefix = \"{expectedPrefix}\".");

                foreach (string suffix in ArmadaShipMapSuffixes)
                {
                    string relPath = $"Game/Assets/Resources/Textures/Ships/Armada/{shipId}{suffix}.png";
                    string pngPath = AssertAssetAndMeta(root, relPath);
                    AssertPngSignature(pngPath);

                    string meta = File.ReadAllText(pngPath + ".meta").Replace("\r\n", "\n");
                    if (suffix == "_normal")
                    {
                        Assert.IsTrue(TextureType1Regex.IsMatch(meta), $"{relPath}.meta deve usar textureType: 1.");
                        Assert.IsTrue(Srgb0Regex.IsMatch(meta), $"{relPath}.meta deve usar sRGBTexture: 0.");
                    }
                    else if (suffix == "_metallic")
                    {
                        Assert.IsTrue(Srgb0Regex.IsMatch(meta), $"{relPath}.meta deve usar sRGBTexture: 0.");
                    }
                    else
                    {
                        Assert.IsTrue(Srgb1Regex.IsMatch(meta), $"{relPath}.meta deve usar sRGBTexture: 1.");
                    }

                    checkedCount++;
                }
            }

            Assert.AreEqual(8, checkedCount, "Esperados 8 mapas PBR das naves Armada (2 x 4).");
        }

        private static string AssertAssetAndMeta(string repoRoot, string relativeAssetPath)
        {
            string fullPath = Path.Combine(repoRoot, relativeAssetPath.Replace('/', Path.DirectorySeparatorChar));
            Assert.IsTrue(File.Exists(fullPath), $"Asset ausente: {relativeAssetPath}");
            Assert.Greater(new FileInfo(fullPath).Length, 0L, $"Asset vazio: {relativeAssetPath}");

            string metaPath = fullPath + ".meta";
            Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {relativeAssetPath}.meta");
            string metaText = File.ReadAllText(metaPath).Replace("\r\n", "\n");
            Assert.IsTrue(
                GuidRegex.IsMatch(metaText),
                $"Meta sem guid valido de 32 hex minusculos: {relativeAssetPath}.meta");
            return fullPath;
        }

        private static void AssertPngSignature(string fullPath)
        {
            byte[] header = new byte[PngSignature.Length];
            using (var fs = File.OpenRead(fullPath))
            {
                int read = fs.Read(header, 0, header.Length);
                Assert.AreEqual(PngSignature.Length, read, $"Arquivo PNG truncado: {fullPath}");
            }
            for (int i = 0; i < PngSignature.Length; i++)
            {
                Assert.AreEqual(PngSignature[i], header[i], $"Assinatura PNG invalida em {fullPath} (byte {i}).");
            }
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

            Assert.Fail($"Nao foi possivel localizar a raiz do repositorio a partir de '{AppContext.BaseDirectory}' ou '{Directory.GetCurrentDirectory()}'.");
            return string.Empty;
        }

        private static string ReadNormalized(string root, params string[] relParts)
        {
            string full = root;
            for (int i = 0; i < relParts.Length; i++)
                full = Path.Combine(full, relParts[i]);
            Assert.IsTrue(File.Exists(full), $"Arquivo ausente: {full}");
            return File.ReadAllText(full).Replace("\r\n", "\n");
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

            Assert.Fail($"Chave de fechamento nao encontrada para {contextLabel}.");
            return string.Empty;
        }
    }
}
