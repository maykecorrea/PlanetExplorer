using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda Core EditMode (puro C# / NUnit, sem dependencia de UnityEngine) cobrindo:
    /// - Todos os 169 FBXs de monstros/bosses em Resources/Models/ com .fbx.meta GUIDs validos e unicos;
    /// - Zero sufixos ".001" em externalObjects de qualquer .fbx.meta de monstro/boss
    ///   (exceto allowlist explicita dos 4 slots nativos legados dos 3 FBXs classicos
    ///   preservados bit-a-bit por causa de MonsterStrideTable.cs);
    /// - Os 6 monstros reconstruidos de Fase2/ e os 4 monstros Grupo 3B de KharDun/:
    ///   &lt; 4.5 MB, externalObjects apontando para Mat_&lt;stem&gt;.mat URP/Lit nativo
    ///   (instancing, _AlphaClip: 0, _Surface: 0, _NORMALMAP, _METALLICSPECGLOSSMAP)
    ///   e GUIDs exatos de _BaseMap, _BumpMap e _MetallicGlossMap;
    /// - Os 2 monstros soldados Grupo 3C de KharDun/ (&lt; 4.5 MB e .fbx.meta GUID valido).
    /// </summary>
    public class AllMonstersMeshIntegrityGuardTests
    {
        private const string UrpLitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7";
        private const long MaxRepairedFbxBytes = (long)(4.5 * 1024 * 1024);
        private const int ExpectedTotalMonsterFbxCount = 169; // 158 anteriores + 5 novos VaelMora/boss_*.fbx + 2 EclipsePerpetuo/Bosses + 4 EclipsePerpetuo/Monsters

        private static readonly Regex ReGuid = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ReExtMat = new Regex(
            @"-\s+first:\s*\r?\n\s+type:\s*UnityEngine:Material\s*\r?\n\s+assembly:\s*UnityEngine\.CoreModule\s*\r?\n\s+name:\s*(.+?)\s*\r?\n\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*2\}",
            RegexOptions.Multiline);
        private static readonly Regex ReTexEnv = new Regex(
            @"-\s+(_\w+):\s*\r?\n\s+m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}",
            RegexOptions.Multiline);

        private static readonly string[] FullMonsterDirs =
        {
            "EclipsePerpetuo/Bosses",
            "EclipsePerpetuo/Monsters",
            "Fase2",
            "FerrumIX/Bosses",
            "FerrumIX/Monsters",
            "MiragemDeVidro/Bosses",
            "Monsters",
            "NoZero/Bosses",
            "NoZero/Monsters",
            "PlanetaryMonsters",
            "SelvaVyr/Bosses",
            "SpaceMonsters",
            "StrategicMiniBosses",
            "VaelMora/Bosses",
            "VaelMora/Mobs",
        };

        private static readonly string[] Fase2ReconstructedStems =
        {
            "monster_f2_colosso_dourado",
            "monster_f2_general_carapaca",
            "monster_f2_guerreiro_arvore",
            "monster_f2_mago_arvore",
            "monster_f2_robo_sentinela",
            "monster_f2_soldado_serpente",
        };

        private static readonly string[] KharDunGroup3BStems =
        {
            "cavern_stone_monster",
            "monster_besta_crosta",
            "monster_devorador_crosta",
            "monster_olho_cosmico",
        };

        private static readonly string[] KharDunGroup3CStems =
        {
            "boss_colosso_subterraneo",
            "monster_colosso_pedra_general",
        };

        // Allowlist explicita apenas para os 4 nomes de slots nativos legados dos 3 FBXs classicos
        // preservados bit-a-bit por causa de MonsterStrideTable.cs. Qualquer outro ".001" nos demais
        // 166 monstros (ou qualquer "Mat_*") continua sendo rejeitado.
        private static readonly Dictionary<string, HashSet<string>> LegacyNative001SlotAllowlist =
            new Dictionary<string, HashSet<string>>(StringComparer.Ordinal)
            {
                ["Monsters/monster_carnivore_plant.fbx"] = new HashSet<string>(StringComparer.Ordinal)
                {
                    "Floor Wood.001",
                },
                ["Monsters/monster_iron_general.fbx"] = new HashSet<string>(StringComparer.Ordinal)
                {
                    "defaultMat.001",
                },
                ["Monsters/monster_obsidian_hound.fbx"] = new HashSet<string>(StringComparer.Ordinal)
                {
                    "Default OBJ.001",
                    "Material.001",
                },
            };

        private static bool IsAllowedLegacy001Slot(string relFbxPath, string matName)
        {
            if (matName.StartsWith("Mat_", StringComparison.OrdinalIgnoreCase))
                return false;
            HashSet<string> allowed;
            return LegacyNative001SlotAllowlist.TryGetValue(relFbxPath, out allowed)
                && allowed.Contains(matName);
        }

        private static string ResolveGameAssetsDir()
        {
            string[] candidates =
            {
                Path.Combine("Game", "Assets"),
                "Assets",
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "Game", "Assets"),
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "..", "..", "..", "Game", "Assets"),
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                string full = Path.GetFullPath(candidates[i]);
                if (Directory.Exists(full) && Directory.Exists(Path.Combine(full, "Resources", "Models", "KharDun")))
                    return full;
            }
            Assert.Fail("Nao foi possivel localizar Game/Assets/Resources/Models/KharDun.");
            return null;
        }

        private static string ReadGuidFromMeta(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), "Meta ausente: " + metaPath);
            string head;
            using (var sr = new StreamReader(metaPath))
            {
                char[] buf = new char[512];
                int read = sr.Read(buf, 0, buf.Length);
                head = new string(buf, 0, read);
            }
            Match m = ReGuid.Match(head);
            Assert.IsTrue(m.Success, "GUID invalido ou ausente em: " + metaPath);
            return m.Groups[1].Value;
        }

        private static List<string> DiscoverAllMonsterFbxPaths(string modelsRoot)
        {
            var found = new List<string>();
            for (int i = 0; i < FullMonsterDirs.Length; i++)
            {
                string relDir = FullMonsterDirs[i];
                string absDir = Path.Combine(modelsRoot, relDir.Replace('/', Path.DirectorySeparatorChar));
                Assert.IsTrue(Directory.Exists(absDir), "Pasta de monstros ausente: " + absDir);
                string[] files = Directory.GetFiles(absDir, "*.fbx", SearchOption.TopDirectoryOnly);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);
                for (int j = 0; j < files.Length; j++)
                    found.Add(relDir + "/" + Path.GetFileName(files[j]));
            }

            string kharDunDir = Path.Combine(modelsRoot, "KharDun");
            string[] kdFiles = Directory.GetFiles(kharDunDir, "*.fbx", SearchOption.TopDirectoryOnly);
            Array.Sort(kdFiles, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < kdFiles.Length; i++)
            {
                string fn = Path.GetFileName(kdFiles[i]);
                if (fn.StartsWith("monster_", StringComparison.Ordinal) ||
                    fn.StartsWith("boss_", StringComparison.Ordinal) ||
                    fn.StartsWith("khardun_scout_", StringComparison.Ordinal) ||
                    string.Equals(fn, "cavern_stone_monster.fbx", StringComparison.Ordinal))
                {
                    found.Add("KharDun/" + fn);
                }
            }

            string vaelMoraDir = Path.Combine(modelsRoot, "VaelMora");
            string[] vmFiles = Directory.GetFiles(vaelMoraDir, "*.fbx", SearchOption.TopDirectoryOnly);
            Array.Sort(vmFiles, StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < vmFiles.Length; i++)
            {
                string fn = Path.GetFileName(vmFiles[i]);
                if (fn.StartsWith("boss_", StringComparison.Ordinal) ||
                    fn.StartsWith("monster_", StringComparison.Ordinal) ||
                    fn.StartsWith("mob_", StringComparison.Ordinal))
                {
                    found.Add("VaelMora/" + fn);
                }
            }

            found.Sort(StringComparer.Ordinal);
            return found;
        }

        private static void ValidateReconstructedGroup(string assetsDir, string folder, string[] stems, List<string> errors)
        {
            string modelsDir = Path.Combine(assetsDir, "Resources", "Models", folder);
            string matsDir = Path.Combine(assetsDir, "Resources", "Materials", folder);
            string texDir = Path.Combine(assetsDir, "Resources", "Textures", folder);

            (string slot, string suffix)[] expectedTextures =
            {
                ("_BaseMap", "_albedo.png"),
                ("_BumpMap", "_normal.png"),
                ("_MetallicGlossMap", "_metallic_smoothness.png"),
            };

            for (int i = 0; i < stems.Length; i++)
            {
                string stem = stems[i];
                string label = folder + "/" + stem;
                string fbxPath = Path.Combine(modelsDir, stem + ".fbx");
                string fbxMetaPath = fbxPath + ".meta";
                string matPath = Path.Combine(matsDir, "Mat_" + stem + ".mat");
                string matMetaPath = matPath + ".meta";

                if (!File.Exists(fbxPath))
                {
                    errors.Add(label + ": FBX ausente");
                    continue;
                }

                long sizeBytes = new FileInfo(fbxPath).Length;
                if (sizeBytes >= MaxRepairedFbxBytes)
                {
                    errors.Add(label + ": FBX acima do limite (" + (sizeBytes / (1024.0 * 1024.0)).ToString("F2") + " MB >= 4.50 MB)");
                }

                if (!File.Exists(fbxMetaPath) || !File.Exists(matPath) || !File.Exists(matMetaPath))
                {
                    errors.Add(label + ": .fbx.meta, Mat_" + stem + ".mat ou .mat.meta ausente");
                    continue;
                }

                string expectedMatGuid = ReadGuidFromMeta(matMetaPath);
                string fbxMetaTxt = File.ReadAllText(fbxMetaPath);
                if (fbxMetaTxt.IndexOf("externalObjects: {}", StringComparison.Ordinal) >= 0)
                {
                    errors.Add(label + ": externalObjects vazio em .fbx.meta");
                    continue;
                }

                MatchCollection remaps = ReExtMat.Matches(fbxMetaTxt);
                bool mappedToExpectedMat = false;
                for (int r = 0; r < remaps.Count; r++)
                {
                    if (remaps[r].Groups[1].Value.IndexOf(".001", StringComparison.Ordinal) >= 0)
                        errors.Add(label + ": sufixo .001 proibido em externalObjects: " + remaps[r].Groups[1].Value);
                    if (string.Equals(remaps[r].Groups[2].Value, expectedMatGuid, StringComparison.OrdinalIgnoreCase))
                        mappedToExpectedMat = true;
                }
                if (!mappedToExpectedMat)
                {
                    errors.Add(label + ": .fbx.meta nao remapeia nenhum slot para Mat_" + stem + ".mat (" + expectedMatGuid + ")");
                }

                string matTxt = File.ReadAllText(matPath);
                if (matTxt.IndexOf("guid: " + UrpLitShaderGuid, StringComparison.Ordinal) < 0)
                    errors.Add(label + ": Mat_" + stem + ".mat nao usa URP/Lit (" + UrpLitShaderGuid + ")");
                if (matTxt.IndexOf("m_EnableInstancingVariants: 1", StringComparison.Ordinal) < 0)
                    errors.Add(label + ": Mat_" + stem + ".mat sem m_EnableInstancingVariants: 1");
                if (!Regex.IsMatch(matTxt, @"^\s*-\s*_AlphaClip:\s*0\s*$", RegexOptions.Multiline))
                    errors.Add(label + ": Mat_" + stem + ".mat sem _AlphaClip: 0");
                if (!Regex.IsMatch(matTxt, @"^\s*-\s*_Surface:\s*0\s*$", RegexOptions.Multiline))
                    errors.Add(label + ": Mat_" + stem + ".mat sem _Surface: 0");
                if (matTxt.IndexOf("- _NORMALMAP", StringComparison.Ordinal) < 0)
                    errors.Add(label + ": Mat_" + stem + ".mat sem keyword _NORMALMAP");
                if (matTxt.IndexOf("- _METALLICSPECGLOSSMAP", StringComparison.Ordinal) < 0)
                    errors.Add(label + ": Mat_" + stem + ".mat sem keyword _METALLICSPECGLOSSMAP");

                var texMap = new Dictionary<string, string>(StringComparer.Ordinal);
                MatchCollection texMatches = ReTexEnv.Matches(matTxt);
                for (int t = 0; t < texMatches.Count; t++)
                    texMap[texMatches[t].Groups[1].Value] = texMatches[t].Groups[2].Value;

                for (int t = 0; t < expectedTextures.Length; t++)
                {
                    string slot = expectedTextures[t].slot;
                    string suffix = expectedTextures[t].suffix;
                    string texPath = Path.Combine(texDir, stem + suffix);
                    string texMeta = texPath + ".meta";
                    if (!File.Exists(texPath) || !File.Exists(texMeta))
                    {
                        errors.Add(label + ": textura ou .meta ausente (" + stem + suffix + ")");
                        continue;
                    }
                    string expectedTexGuid = ReadGuidFromMeta(texMeta);
                    string boundGuid;
                    if (!texMap.TryGetValue(slot, out boundGuid))
                    {
                        errors.Add(label + ": Mat_" + stem + ".mat sem slot " + slot);
                    }
                    else if (!string.Equals(boundGuid, expectedTexGuid, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add(label + ": slot " + slot + " aponta para GUID " + boundGuid + ", esperado " + expectedTexGuid);
                    }
                }
            }
        }

        [Test]
        public void All142MonstersAndBosses_ExistWithValidUniqueMetaGuids_AndZero001ExternalObjects()
        {
            string assetsDir = ResolveGameAssetsDir();
            string modelsRoot = Path.Combine(assetsDir, "Resources", "Models");
            List<string> relPaths = DiscoverAllMonsterFbxPaths(modelsRoot);

            Assert.AreEqual(
                ExpectedTotalMonsterFbxCount,
                relPaths.Count,
                "Quantidade esperada de FBXs de monstros/bosses divergiu: " + relPaths.Count);

            var errors = new List<string>();
            var seenGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < relPaths.Count; i++)
            {
                string rel = relPaths[i];
                string absFbx = Path.Combine(modelsRoot, rel.Replace('/', Path.DirectorySeparatorChar));
                string absMeta = absFbx + ".meta";

                if (!File.Exists(absFbx))
                {
                    errors.Add(rel + ": FBX ausente");
                    continue;
                }
                if (!File.Exists(absMeta))
                {
                    errors.Add(rel + ": .fbx.meta ausente");
                    continue;
                }

                string guid = ReadGuidFromMeta(absMeta);
                string prev;
                if (seenGuids.TryGetValue(guid, out prev))
                    errors.Add(rel + ": GUID duplicado com " + prev + " (" + guid + ")");
                else
                    seenGuids[guid] = rel;

                string metaTxt = File.ReadAllText(absMeta);
                MatchCollection remaps = ReExtMat.Matches(metaTxt);
                for (int r = 0; r < remaps.Count; r++)
                {
                    string matName = remaps[r].Groups[1].Value;
                    if (matName.IndexOf(".001", StringComparison.Ordinal) >= 0
                        && !IsAllowedLegacy001Slot(rel, matName))
                    {
                        errors.Add(rel + ": sufixo .001 em externalObjects: " + matName);
                    }
                }
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void Fase2AndKharDunGroup3B_ReconstructedMonsters_HaveNativeUrpMaterialsAndPbrTextures()
        {
            string assetsDir = ResolveGameAssetsDir();
            var errors = new List<string>();

            ValidateReconstructedGroup(assetsDir, "Fase2", Fase2ReconstructedStems, errors);
            ValidateReconstructedGroup(assetsDir, "KharDun", KharDunGroup3BStems, errors);

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void KharDunGroup3C_WeldedMonsters_AreCompactWithValidMetaGuids()
        {
            string assetsDir = ResolveGameAssetsDir();
            string modelsDir = Path.Combine(assetsDir, "Resources", "Models", "KharDun");
            var errors = new List<string>();

            for (int i = 0; i < KharDunGroup3CStems.Length; i++)
            {
                string stem = KharDunGroup3CStems[i];
                string fbxPath = Path.Combine(modelsDir, stem + ".fbx");
                string metaPath = fbxPath + ".meta";

                if (!File.Exists(fbxPath))
                {
                    errors.Add("KharDun/" + stem + ": FBX ausente");
                    continue;
                }
                long sizeBytes = new FileInfo(fbxPath).Length;
                if (sizeBytes >= MaxRepairedFbxBytes)
                {
                    errors.Add("KharDun/" + stem + ": FBX acima do limite (" + (sizeBytes / (1024.0 * 1024.0)).ToString("F2") + " MB >= 4.50 MB)");
                }
                if (!File.Exists(metaPath))
                {
                    errors.Add("KharDun/" + stem + ": .fbx.meta ausente");
                    continue;
                }
                ReadGuidFromMeta(metaPath);
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
