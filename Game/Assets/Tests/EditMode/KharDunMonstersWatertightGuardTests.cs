using System;
using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda Core EditMode (puro C# / NUnit, sem dependência de UnityEngine) garantindo que os
    /// 10 monstros legados de Khar-Dûn reconstruídos como malhas estanque (watertight AAA):
    /// - Existem em Resources/Models/KharDun/ e têm tamanho &lt; 4.5 MB (proteção contra regressão de
    ///   111k–281k vértices soltos / decimação corrompida);
    /// - Têm externalObjects válidos em .fbx.meta apontando para Resources/Materials/KharDun/Mat_&lt;name&gt;.mat;
    /// - Usam shader URP/Lit (933532a4fcc9baf4fa0491de14d08ed7), m_EnableInstancingVariants: 1,
    ///   keywords _NORMALMAP e _METALLICSPECGLOSSMAP, e vinculam _BaseMap, _BumpMap e _MetallicGlossMap
    ///   aos GUIDs exatos de Resources/Textures/KharDun/&lt;name&gt;_{albedo,normal,metallic_smoothness}.png.
    /// </summary>
    public class KharDunMonstersWatertightGuardTests
    {
        private const string UrpLitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7";
        private const long MaxRepairedFbxBytes = (long)(4.5 * 1024 * 1024);

        private static readonly Regex ReGuid = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ReExtMat = new Regex(
            @"-\s+first:\s*\r?\n\s+type:\s*UnityEngine:Material\s*\r?\n\s+assembly:\s*UnityEngine\.CoreModule\s*\r?\n\s+name:\s*(.+?)\s*\r?\n\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*2\}",
            RegexOptions.Multiline);
        private static readonly Regex ReTexEnv = new Regex(
            @"-\s+(_\w+):\s*\r?\n\s+m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}",
            RegexOptions.Multiline);

        private static readonly string[] RepairedMonsterStems =
        {
            "monster_garca_mecanica",
            "monster_cavaleiro_espectral",
            "monster_dragao_tres_cabecas",
            "monster_dragaozinho_cristal",
            "monster_escorpiao_cristal",
            "monster_golem_cogumelo",
            "monster_juggernaut_blindado",
            "monster_planta_carnivora",
            "monster_sapo_automato",
            "monster_vespa_mecanica",
        };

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
            Assert.Fail("Não foi possível localizar Game/Assets/Resources/Models/KharDun.");
            return null;
        }

        private static string ReadGuidFromMeta(string metaPath)
        {
            Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {metaPath}");
            string head;
            using (var sr = new StreamReader(metaPath))
            {
                char[] buf = new char[512];
                int read = sr.Read(buf, 0, buf.Length);
                head = new string(buf, 0, read);
            }
            Match m = ReGuid.Match(head);
            Assert.IsTrue(m.Success, $"GUID inválido ou ausente em: {metaPath}");
            return m.Groups[1].Value;
        }

        [Test]
        public void All10RepairedKharDunMonsters_AreCompactHaveValidUrpMaterialsAndExactPbrTextures()
        {
            string assetsDir = ResolveGameAssetsDir();
            string modelsDir = Path.Combine(assetsDir, "Resources", "Models", "KharDun");
            string matsDir = Path.Combine(assetsDir, "Resources", "Materials", "KharDun");
            string texDir = Path.Combine(assetsDir, "Resources", "Textures", "KharDun");

            var errors = new List<string>();

            foreach (string stem in RepairedMonsterStems)
            {
                string fbxPath = Path.Combine(modelsDir, $"{stem}.fbx");
                string fbxMetaPath = fbxPath + ".meta";
                string matPath = Path.Combine(matsDir, $"Mat_{stem}.mat");
                string matMetaPath = matPath + ".meta";

                if (!File.Exists(fbxPath))
                {
                    errors.Add($"{stem}: FBX ausente");
                    continue;
                }

                long sizeBytes = new FileInfo(fbxPath).Length;
                if (sizeBytes >= MaxRepairedFbxBytes)
                {
                    errors.Add($"{stem}: FBX acima do limite ({sizeBytes / (1024.0 * 1024.0):F2} MB >= 4.50 MB) — possível regressão de vértices soltos.");
                }

                if (!File.Exists(fbxMetaPath) || !File.Exists(matPath) || !File.Exists(matMetaPath))
                {
                    errors.Add($"{stem}: .fbx.meta, Mat_{stem}.mat ou .mat.meta ausente");
                    continue;
                }

                string expectedMatGuid = ReadGuidFromMeta(matMetaPath);
                string fbxMetaTxt = File.ReadAllText(fbxMetaPath);
                if (fbxMetaTxt.Contains("externalObjects: {}"))
                {
                    errors.Add($"{stem}: externalObjects vazio em .fbx.meta");
                    continue;
                }

                MatchCollection remaps = ReExtMat.Matches(fbxMetaTxt);
                bool mappedToExpectedMat = false;
                foreach (Match rm in remaps)
                {
                    if (string.Equals(rm.Groups[2].Value, expectedMatGuid, StringComparison.OrdinalIgnoreCase))
                    {
                        mappedToExpectedMat = true;
                        break;
                    }
                }
                if (!mappedToExpectedMat)
                {
                    errors.Add($"{stem}: .fbx.meta não remapeia nenhum slot para Mat_{stem}.mat ({expectedMatGuid})");
                }

                string matTxt = File.ReadAllText(matPath);
                if (!matTxt.Contains($"guid: {UrpLitShaderGuid}"))
                    errors.Add($"{stem}: Mat_{stem}.mat não usa URP/Lit ({UrpLitShaderGuid})");
                if (!matTxt.Contains("m_EnableInstancingVariants: 1"))
                    errors.Add($"{stem}: Mat_{stem}.mat sem m_EnableInstancingVariants: 1");
                if (!matTxt.Contains("- _NORMALMAP"))
                    errors.Add($"{stem}: Mat_{stem}.mat sem keyword _NORMALMAP");
                if (!matTxt.Contains("- _METALLICSPECGLOSSMAP"))
                    errors.Add($"{stem}: Mat_{stem}.mat sem keyword _METALLICSPECGLOSSMAP");

                var texMap = new Dictionary<string, string>(StringComparer.Ordinal);
                foreach (Match tm in ReTexEnv.Matches(matTxt))
                    texMap[tm.Groups[1].Value] = tm.Groups[2].Value;

                (string slot, string suffix)[] expectedTextures =
                {
                    ("_BaseMap", "_albedo.png"),
                    ("_BumpMap", "_normal.png"),
                    ("_MetallicGlossMap", "_metallic_smoothness.png"),
                };
                foreach (var (slot, suffix) in expectedTextures)
                {
                    string texMeta = Path.Combine(texDir, stem + suffix + ".meta");
                    if (!File.Exists(texMeta))
                    {
                        errors.Add($"{stem}: textura meta ausente ({stem}{suffix}.meta)");
                        continue;
                    }
                    string expectedTexGuid = ReadGuidFromMeta(texMeta);
                    if (!texMap.TryGetValue(slot, out string boundGuid))
                    {
                        errors.Add($"{stem}: Mat_{stem}.mat sem slot {slot}");
                    }
                    else if (!string.Equals(boundGuid, expectedTexGuid, StringComparison.OrdinalIgnoreCase))
                    {
                        errors.Add($"{stem}: slot {slot} aponta para GUID {boundGuid}, esperado {expectedTexGuid} ({stem}{suffix})");
                    }
                }
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
