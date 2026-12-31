using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda puro-Core EditMode (zero dependencia direta de runtime grafico, compativel com
    /// run_core_editmode.py e Unity EditMode) para os 36 modelos 3D AAA de Gemas engastaveis
    /// e os 9 Blueprints holograficos da Forja Espacial.
    /// </summary>
    public class GemsAndBlueprints3DAssetsTests
    {
        private const string UrpLitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7";

        private static readonly string[] GemFamilies =
        {
            "rubi", "safira", "esmeralda", "diamante", "ametista", "opala"
        };

        private static readonly string[] BlueprintIds =
        {
            "bp_ship_wpn_heavy_torpedo",
            "bp_ship_arm_deflector_hull",
            "bp_ship_wpn_rail_missiles",
            "bp_ship_mod_marshal_radar",
            "bp_ship_ai_aether_core_v2",
            "bp_ship_wpn_nova_plasma_cannon",
            "bp_ship_shield_aegis_prism",
            "bp_ship_warp_tachyon_core",
            "bp_ship_ai_sovereign_singularity",
        };

        private static readonly string[] MetallicTrimSubstrings =
        {
            "trim_gold", "trim_bronze", "trim_silver", "trim_obsidian"
        };

        private static readonly Regex ReGuid = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ReAnyGuidLine = new Regex(@"^guid:\s*(\S+)\s*$", RegexOptions.Multiline);
        private static readonly Regex ReLowerHex32 = new Regex(@"^[0-9a-f]{32}$");
        private static readonly Regex ReBakeAxisZero = new Regex(@"\bbakeAxisConversion:\s*0\b");
        private static readonly Regex ReExtMat = new Regex(
            @"-\s+first:\s*\r?\n\s+type:\s*UnityEngine:Material\s*\r?\n\s+assembly:\s*UnityEngine\.CoreModule\s*\r?\n\s+name:\s*(.+?)\s*\r?\n\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*2\}",
            RegexOptions.Multiline);
        private static readonly Regex ReTexEnv = new Regex(
            @"-\s+(_\w+):\s*\r?\n\s+m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}",
            RegexOptions.Multiline);

        private static IEnumerable<string> EnumerateAllGemIds()
        {
            for (int f = 0; f < GemFamilies.Length; f++)
            {
                for (int t = 1; t <= 6; t++)
                    yield return $"gem_{GemFamilies[f]}_t{t}";
            }
        }

        private static IEnumerable<string> EnumerateAll45Ids()
        {
            foreach (string id in EnumerateAllGemIds())
                yield return id;
            for (int i = 0; i < BlueprintIds.Length; i++)
                yield return BlueprintIds[i];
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
                if (Directory.Exists(full) && Directory.Exists(Path.Combine(full, "Resources")))
                    return full;
            }

            Assert.Fail("Nao foi possivel localizar a pasta Game/Assets/Resources.");
            return null;
        }

        private static Dictionary<string, string> BuildGuidMap(string rootDir)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!Directory.Exists(rootDir))
                return map;

            foreach (string meta in Directory.EnumerateFiles(rootDir, "*.meta", SearchOption.AllDirectories))
            {
                string head = ReadFileHead(meta, 512);
                Match m = ReGuid.Match(head);
                if (m.Success)
                    map[m.Groups[1].Value] = meta.Substring(0, meta.Length - 5);
            }
            return map;
        }

        private static string ReadFileHead(string path, int maxChars)
        {
            using (var sr = new StreamReader(path))
            {
                char[] buf = new char[maxChars];
                int read = sr.Read(buf, 0, buf.Length);
                return new string(buf, 0, read);
            }
        }

        private static void ValidateCategoryAssets(
            string category,
            string expectedModelPrefix,
            IReadOnlyList<string> ids,
            string texturePrefixFormat,
            List<string> errors)
        {
            string assetsDir = ResolveGameAssetsDir();
            string resDir = Path.Combine(assetsDir, "Resources");
            string modelsDir = Path.Combine(resDir, "Models", category);
            string matsDir = Path.Combine(resDir, "Materials", category);
            string texDir = Path.Combine(resDir, "Textures", category);

            if (!Directory.Exists(modelsDir))
                errors.Add($"Pasta ausente: {Path.GetRelativePath(assetsDir, modelsDir)}");
            if (!Directory.Exists(matsDir))
                errors.Add($"Pasta ausente: {Path.GetRelativePath(assetsDir, matsDir)}");
            if (!Directory.Exists(texDir))
                errors.Add($"Pasta ausente: {Path.GetRelativePath(assetsDir, texDir)}");

            var matGuidMap = BuildGuidMap(matsDir);
            var texGuidMap = BuildGuidMap(texDir);
            var checkedMats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ids.Count; i++)
            {
                string id = ids[i];
                var def = ItemCatalog.Get(id);
                if (def == null)
                {
                    errors.Add($"Item ausente no ItemCatalog: {id}");
                }
                else
                {
                    string expectedPath = expectedModelPrefix + id;
                    if (!string.Equals(def.ResourceModelPath, expectedPath, StringComparison.Ordinal))
                        errors.Add($"ResourceModelPath invalido para {id}: esperado '{expectedPath}', obtido '{def.ResourceModelPath}'");
                }

                string fbxPath = Path.Combine(modelsDir, id + ".fbx");
                string fbxMetaPath = fbxPath + ".meta";
                if (!File.Exists(fbxPath) || new FileInfo(fbxPath).Length <= 0)
                {
                    errors.Add($"FBX ausente ou vazio: Resources/Models/{category}/{id}.fbx");
                }

                if (!File.Exists(fbxMetaPath))
                {
                    errors.Add($"Meta FBX ausente: Resources/Models/{category}/{id}.fbx.meta");
                }
                else
                {
                    string metaTxt = File.ReadAllText(fbxMetaPath);
                    if (!ReBakeAxisZero.IsMatch(metaTxt))
                        errors.Add($"bakeAxisConversion deve ser 0 em: Resources/Models/{category}/{id}.fbx.meta");

                    if (metaTxt.Contains("externalObjects: {}"))
                    {
                        errors.Add($"externalObjects vazio em: Resources/Models/{category}/{id}.fbx.meta");
                    }
                    else
                    {
                        MatchCollection remaps = ReExtMat.Matches(metaTxt);
                        if (remaps.Count == 0)
                        {
                            errors.Add($"Nenhum remap de material em: Resources/Models/{category}/{id}.fbx.meta");
                        }
                        else
                        {
                            foreach (Match rm in remaps)
                            {
                                string matGuid = rm.Groups[2].Value;
                                if (!matGuidMap.TryGetValue(matGuid, out string matPath) || !File.Exists(matPath))
                                {
                                    errors.Add($"GUID de material ({matGuid}) nao encontrado em Materials/{category}/ para {id}");
                                    continue;
                                }

                                if (checkedMats.Add(matPath))
                                    ValidateMaterialAndLinkedTextures(assetsDir, category, matPath, texGuidMap, errors);
                            }
                        }
                    }
                }

                string texStem = string.Format(texturePrefixFormat, id);
                string[] requiredSuffixes = { "_albedo.png", "_normal.png", "_metallic.png", "_emissive.png" };
                for (int s = 0; s < requiredSuffixes.Length; s++)
                {
                    string suffix = requiredSuffixes[s];
                    string pngPath = Path.Combine(texDir, texStem + suffix);
                    string pngMetaPath = pngPath + ".meta";
                    if (!File.Exists(pngPath) || new FileInfo(pngPath).Length <= 0)
                        errors.Add($"Textura PBR ausente ou vazia: Resources/Textures/{category}/{texStem}{suffix}");

                    if (!File.Exists(pngMetaPath))
                    {
                        errors.Add($"Meta de textura ausente: Resources/Textures/{category}/{texStem}{suffix}.meta");
                    }
                    else
                    {
                        string texMetaTxt = File.ReadAllText(pngMetaPath);
                        if (suffix == "_normal.png")
                        {
                            if (!Regex.IsMatch(texMetaTxt, @"\btextureType:\s*1\b"))
                                errors.Add($"Normal map sem textureType: 1 em {category}/{texStem}{suffix}.meta");
                            if (!Regex.IsMatch(texMetaTxt, @"\bsRGBTexture:\s*0\b"))
                                errors.Add($"Normal map sem sRGBTexture: 0 em {category}/{texStem}{suffix}.meta");
                        }
                        else if (suffix == "_metallic.png")
                        {
                            if (!Regex.IsMatch(texMetaTxt, @"\bsRGBTexture:\s*0\b"))
                                errors.Add($"Mapa metalico sem sRGBTexture: 0 em {category}/{texStem}{suffix}.meta");
                        }
                        else
                        {
                            if (!Regex.IsMatch(texMetaTxt, @"\bsRGBTexture:\s*1\b"))
                                errors.Add($"Mapa sRGB sem sRGBTexture: 1 em {category}/{texStem}{suffix}.meta");
                        }
                    }
                }
            }
        }

        private static void ValidateMaterialAndLinkedTextures(
            string assetsDir,
            string category,
            string matPath,
            Dictionary<string, string> texGuidMap,
            List<string> errors)
        {
            string relMat = Path.GetRelativePath(assetsDir, matPath);
            string matTxt = File.ReadAllText(matPath);
            string matStem = Path.GetFileNameWithoutExtension(matPath);

            if (!matTxt.Contains($"guid: {UrpLitShaderGuid}"))
                errors.Add($"Material nao usa URP/Lit ({UrpLitShaderGuid}): {relMat}");

            if (!matTxt.Contains("m_EnableInstancingVariants: 1"))
                errors.Add($"Material sem m_EnableInstancingVariants: 1: {relMat}");

            var texMap = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (Match tm in ReTexEnv.Matches(matTxt))
                texMap[tm.Groups[1].Value] = tm.Groups[2].Value;

            foreach (var kv in texMap)
            {
                if (!texGuidMap.TryGetValue(kv.Value, out string texPath) || !File.Exists(texPath))
                {
                    errors.Add($"Textura {kv.Key} GUID invalido ({kv.Value}) em {matStem} ({category})");
                    continue;
                }

                string texMetaPath = texPath + ".meta";
                if (!File.Exists(texMetaPath))
                {
                    errors.Add($"Meta ausente para textura referenciada por {matStem}: {Path.GetFileName(texPath)}");
                    continue;
                }

                string texMetaTxt = File.ReadAllText(texMetaPath);
                if (texPath.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (!Regex.IsMatch(texMetaTxt, @"\btextureType:\s*1\b"))
                        errors.Add($"_normal.png.meta sem textureType: 1: {Path.GetRelativePath(assetsDir, texMetaPath)}");
                    if (!Regex.IsMatch(texMetaTxt, @"\bsRGBTexture:\s*0\b"))
                        errors.Add($"_normal.png.meta sem sRGBTexture: 0: {Path.GetRelativePath(assetsDir, texMetaPath)}");
                }
                else if (texPath.EndsWith("_metallic.png", StringComparison.OrdinalIgnoreCase))
                {
                    if (!Regex.IsMatch(texMetaTxt, @"\bsRGBTexture:\s*0\b"))
                        errors.Add($"_metallic.png.meta sem sRGBTexture: 0: {Path.GetRelativePath(assetsDir, texMetaPath)}");
                }
            }

            if (texMap.ContainsKey("_BumpMap") && !matTxt.Contains("- _NORMALMAP"))
                errors.Add($"Material {matStem} com _BumpMap sem keyword _NORMALMAP.");
            if (texMap.ContainsKey("_MetallicGlossMap") && !matTxt.Contains("- _METALLICSPECGLOSSMAP"))
                errors.Add($"Material {matStem} com _MetallicGlossMap sem keyword _METALLICSPECGLOSSMAP.");
            if (texMap.ContainsKey("_EmissionMap") && !matTxt.Contains("- _EMISSION"))
                errors.Add($"Material {matStem} com _EmissionMap sem keyword _EMISSION.");
        }

        [Test]
        public void All36Gems_ExistInCatalog_AndHaveValidFbxMetaMaterialsAndPbrTextures()
        {
            var gemIds = new List<string>(EnumerateAllGemIds());
            Assert.AreEqual(36, gemIds.Count, "Devem ser exatamente 36 Gemas (6 familias x 6 tiers).");

            var errors = new List<string>();
            ValidateCategoryAssets("Gems", "Models/Gems/", gemIds, "{0}", errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void All9ShipBlueprints_ExistInCatalog_AndHaveValidFbxMetaMaterialsAndHoloPbrTextures()
        {
            Assert.AreEqual(9, BlueprintIds.Length, "Devem ser exatamente 9 Blueprints de nave (bp_ship_*).");

            var errors = new List<string>();
            ValidateCategoryAssets("Blueprints", "Models/Blueprints/", BlueprintIds, "{0}_holo", errors);
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void DielectricMetallicMaps_InGemsAndBlueprints_AreStrictlyZeroRgb()
        {
            string assetsDir = ResolveGameAssetsDir();
            string[] dirs =
            {
                Path.Combine(assetsDir, "Resources", "Textures", "Gems"),
                Path.Combine(assetsDir, "Resources", "Textures", "Blueprints"),
            };

            int checkedCount = 0;
            var errors = new List<string>();

            for (int d = 0; d < dirs.Length; d++)
            {
                if (!Directory.Exists(dirs[d]))
                {
                    errors.Add($"Diretorio ausente: {Path.GetRelativePath(assetsDir, dirs[d])}");
                    continue;
                }

                string[] metallicFiles = Directory.GetFiles(dirs[d], "*_metallic.png", SearchOption.AllDirectories);
                Array.Sort(metallicFiles, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < metallicFiles.Length; i++)
                {
                    string file = metallicFiles[i];
                    string name = Path.GetFileName(file);
                    if (IsMetallicTrimTexture(name))
                        continue;

                    checkedCount++;
                    string violation = FindFirstNonZeroRgbInPng(file);
                    if (violation != null)
                        errors.Add($"{Path.GetRelativePath(assetsDir, file)}: {violation}");
                }
            }

            Assert.Greater(checkedCount, 0, "Nenhum mapa *_metallic.png dieletrico encontrado em Textures/{Gems,Blueprints}.");
            Assert.IsEmpty(errors, "Mapas metalicos dieletricos (cristais/rocha/hologramas) devem ter R==0 && G==0 && B==0:\n" + string.Join("\n", errors));
        }

        [Test]
        public void GemsAndBlueprints_AllFilesHaveMeta_AndAllGuidsAreUniqueLowercaseHex32()
        {
            string assetsDir = ResolveGameAssetsDir();
            string resDir = Path.Combine(assetsDir, "Resources");
            string[] folders =
            {
                Path.Combine(resDir, "Models", "Gems"),
                Path.Combine(resDir, "Models", "Blueprints"),
                Path.Combine(resDir, "Materials", "Gems"),
                Path.Combine(resDir, "Materials", "Blueprints"),
                Path.Combine(resDir, "Textures", "Gems"),
                Path.Combine(resDir, "Textures", "Blueprints"),
            };

            var seenGuids = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var errors = new List<string>();

            for (int i = 0; i < folders.Length; i++)
            {
                string folder = folders[i];
                if (!Directory.Exists(folder))
                {
                    errors.Add($"Pasta ausente: {Path.GetRelativePath(assetsDir, folder)}");
                    continue;
                }

                string folderMeta = folder + ".meta";
                RegisterMetaGuid(assetsDir, folderMeta, seenGuids, errors);

                foreach (string entry in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    if (entry.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                        RegisterMetaGuid(assetsDir, entry, seenGuids, errors);
                    else if (!File.Exists(entry + ".meta"))
                        errors.Add($"Arquivo sem .meta: {Path.GetRelativePath(assetsDir, entry)}");
                }
            }

            Assert.Greater(seenGuids.Count, 0, "Nenhum GUID encontrado em Gems/Blueprints.");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void Item3DModelResolver_AndShipForgeBlueprintMockShapeContract_AreValid()
        {
            // Contrato de ShipForgeAndBlueprintDropTests: todo bp_ship_* preserva GemCrystal como mock shape.
            for (int i = 0; i < BlueprintIds.Length; i++)
            {
                var bpDef = ItemCatalog.Get(BlueprintIds[i]);
                Assert.IsNotNull(bpDef, $"Blueprint ausente no ItemCatalog: {BlueprintIds[i]}");
                Assert.AreEqual(Item3DMockShape.GemCrystal, Item3DMockCatalog.ResolveMockShape(bpDef),
                    $"Blueprint {BlueprintIds[i]} deve manter Item3DMockShape.GemCrystal.");
            }

            string assetsDir = ResolveGameAssetsDir();
            string resolverPath = Path.Combine(assetsDir, "Scripts", "Presentation", "UI", "Item3DModelResolver.cs");
            Assert.IsTrue(File.Exists(resolverPath), $"Arquivo ausente: {resolverPath}");

            string src = File.ReadAllText(resolverPath);
            int methodStart = src.IndexOf("public static List<string> BuildCandidatePaths(", StringComparison.Ordinal);
            Assert.GreaterOrEqual(methodStart, 0, "BuildCandidatePaths nao encontrado em Item3DModelResolver.cs");

            int nextMethod = src.IndexOf("public static string StripDiacritics(", methodStart, StringComparison.Ordinal);
            Assert.Greater(nextMethod, methodStart, "Delimitador de fim de BuildCandidatePaths nao encontrado.");
            string body = src.Substring(methodStart, nextMethod - methodStart);

            string[] prefixes = { "cleanId", "asciiId", "vis" };
            for (int i = 0; i < prefixes.Length; i++)
            {
                string p = prefixes[i];
                int idxItems = body.IndexOf($"Add(\"Models/Items/\" + {p});", StringComparison.Ordinal);
                int idxGems = body.IndexOf($"Add(\"Models/Gems/\" + {p});", StringComparison.Ordinal);
                int idxBp = body.IndexOf($"Add(\"Models/Blueprints/\" + {p});", StringComparison.Ordinal);

                Assert.GreaterOrEqual(idxItems, 0, $"BuildCandidatePaths deve incluir Models/Items/ + {p}.");
                Assert.GreaterOrEqual(idxGems, 0, $"BuildCandidatePaths deve incluir Models/Gems/ + {p}.");
                Assert.GreaterOrEqual(idxBp, 0, $"BuildCandidatePaths deve incluir Models/Blueprints/ + {p}.");
                Assert.Greater(idxGems, idxItems, $"Models/Gems/ + {p} deve aparecer APOS Models/Items/ + {p}.");
                Assert.Greater(idxBp, idxItems, $"Models/Blueprints/ + {p} deve aparecer APOS Models/Items/ + {p}.");
            }
        }

        [Test]
        public void Item3DModelResolver_TryResolve_ReturnsRealAssetsForAll45Ids_InUnity()
        {
            Type resolverType = FindLoadedType("PlanetDiscover.Presentation.UI.Item3DModelResolver");
            if (resolverType == null)
            {
                // Execucao pura-Core (run_core_editmode.py) sem Assembly-CSharp carregado:
                // valida que todos os 45 IDs existem no catalogo com ResourceModelPath pronto para Unity.
                int count = 0;
                foreach (string id in EnumerateAll45Ids())
                {
                    var def = ItemCatalog.Get(id);
                    Assert.IsNotNull(def, $"Item ausente no ItemCatalog: {id}");
                    string expected = id.StartsWith("bp_ship_", StringComparison.Ordinal)
                        ? "Models/Blueprints/" + id
                        : "Models/Gems/" + id;
                    Assert.AreEqual(expected, def.ResourceModelPath, $"ResourceModelPath inesperado para {id}.");
                    count++;
                }
                Assert.AreEqual(45, count);
                return;
            }

            Type resolvedType = FindLoadedType("PlanetDiscover.Presentation.UI.ResolvedItem3DModel");
            Assert.IsNotNull(resolvedType, "ResolvedItem3DModel nao encontrado no runtime.");

            MethodInfo tryResolve = resolverType.GetMethod(
                "TryResolve",
                BindingFlags.Public | BindingFlags.Static,
                null,
                new[] { typeof(string), resolvedType.MakeByRefType() },
                null);
            Assert.IsNotNull(tryResolve, "Item3DModelResolver.TryResolve(string, out ResolvedItem3DModel) nao encontrado.");

            PropertyInfo hasRealAssetProp = resolvedType.GetProperty("HasRealAsset", BindingFlags.Public | BindingFlags.Instance);
            FieldInfo isMockField = resolvedType.GetField("IsProceduralMock", BindingFlags.Public | BindingFlags.Instance);
            FieldInfo resourcePathField = resolvedType.GetField("ResourcePath", BindingFlags.Public | BindingFlags.Instance);
            Assert.IsNotNull(hasRealAssetProp);
            Assert.IsNotNull(isMockField);
            Assert.IsNotNull(resourcePathField);

            var errors = new List<string>();
            foreach (string id in EnumerateAll45Ids())
            {
                object[] args = { id, null };
                bool ok = (bool)tryResolve.Invoke(null, args);
                if (!ok)
                {
                    errors.Add($"TryResolve retornou false para {id}");
                    continue;
                }

                object resolved = args[1];
                bool hasReal = (bool)hasRealAssetProp.GetValue(resolved, null);
                bool isMock = (bool)isMockField.GetValue(resolved);
                string resourcePath = resourcePathField.GetValue(resolved) as string ?? "";
                string expected = id.StartsWith("bp_ship_", StringComparison.Ordinal)
                    ? "Models/Blueprints/" + id
                    : "Models/Gems/" + id;

                if (!hasReal || isMock)
                    errors.Add($"{id} nao resolveu para asset real (HasRealAsset={hasReal}, IsProceduralMock={isMock}, Path='{resourcePath}')");
                else if (!string.Equals(resourcePath, expected, StringComparison.Ordinal))
                    errors.Add($"{id} resolveu para '{resourcePath}', esperado '{expected}'");
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        private static bool IsMetallicTrimTexture(string fileName)
        {
            for (int i = 0; i < MetallicTrimSubstrings.Length; i++)
            {
                if (fileName.IndexOf(MetallicTrimSubstrings[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void RegisterMetaGuid(
            string assetsDir,
            string metaPath,
            Dictionary<string, string> seenGuids,
            List<string> errors)
        {
            string rel = Path.GetRelativePath(assetsDir, metaPath);
            if (!File.Exists(metaPath))
            {
                errors.Add($"Meta ausente: {rel}");
                return;
            }

            string head = ReadFileHead(metaPath, 512);
            Match m = ReAnyGuidLine.Match(head);
            if (!m.Success)
            {
                errors.Add($"GUID ausente em: {rel}");
                return;
            }

            string guid = m.Groups[1].Value;
            if (!ReLowerHex32.IsMatch(guid))
            {
                errors.Add($"GUID deve ser 32-hex minusculo em {rel}: '{guid}'");
                return;
            }

            if (seenGuids.TryGetValue(guid, out string other))
                errors.Add($"GUID duplicado '{guid}' entre '{other}' e '{rel}'");
            else
                seenGuids[guid] = rel;
        }

        private static Type FindLoadedType(string fullName)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type t = assemblies[i].GetType(fullName, throwOnError: false);
                if (t != null)
                    return t;
            }
            return null;
        }

        private static string FindFirstNonZeroRgbInPng(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            if (data.Length < 8 || data[0] != 0x89 || data[1] != 0x50 || data[2] != 0x4E || data[3] != 0x47)
                return "assinatura PNG invalida";

            int pos = 8;
            int width = 0, height = 0;
            byte bitDepth = 0, colorType = 0;
            using var idat = new MemoryStream();

            while (pos + 8 <= data.Length)
            {
                int len = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                string type = Encoding.ASCII.GetString(data, pos + 4, 4);
                pos += 8;
                if (type == "IHDR")
                {
                    width = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                    height = (data[pos + 4] << 24) | (data[pos + 5] << 16) | (data[pos + 6] << 8) | data[pos + 7];
                    bitDepth = data[pos + 8];
                    colorType = data[pos + 9];
                }
                else if (type == "IDAT")
                {
                    idat.Write(data, pos, len);
                }
                else if (type == "IEND")
                {
                    break;
                }
                pos += len + 4;
            }

            if (bitDepth != 8)
                return $"bitDepth inesperado ({bitDepth})";

            int bpp = colorType == 6 ? 4 : (colorType == 2 ? 3 : (colorType == 4 ? 2 : 1));
            int stride = width * bpp;
            byte[] zlib = idat.ToArray();
            using var zms = new MemoryStream(zlib, 2, zlib.Length - 2);
            using var deflate = new DeflateStream(zms, CompressionMode.Decompress);
            byte[] prevRow = new byte[stride];
            byte[] curRow = new byte[stride];

            for (int y = 0; y < height; y++)
            {
                int filter = deflate.ReadByte();
                int got = 0;
                while (got < stride)
                {
                    int n = deflate.Read(curRow, got, stride - got);
                    if (n <= 0) break;
                    got += n;
                }

                for (int x = 0; x < stride; x++)
                {
                    byte a = x >= bpp ? curRow[x - bpp] : (byte)0;
                    byte b = prevRow[x];
                    byte c = x >= bpp ? prevRow[x - bpp] : (byte)0;
                    byte raw = curRow[x];
                    switch (filter)
                    {
                        case 1: curRow[x] = (byte)(raw + a); break;
                        case 2: curRow[x] = (byte)(raw + b); break;
                        case 3: curRow[x] = (byte)(raw + ((a + b) >> 1)); break;
                        case 4: curRow[x] = (byte)(raw + Paeth(a, b, c)); break;
                    }
                }

                for (int px = 0; px < width; px++)
                {
                    int o = px * bpp;
                    byte r = curRow[o];
                    byte g = (colorType == 2 || colorType == 6) ? curRow[o + 1] : r;
                    byte bl = (colorType == 2 || colorType == 6) ? curRow[o + 2] : r;
                    if (r != 0 || g != 0 || bl != 0)
                        return $"pixel ({px},{y}) tem RGB=({r},{g},{bl}) != (0,0,0)";
                }

                var tmp = prevRow;
                prevRow = curRow;
                curRow = tmp;
            }

            return null;
        }

        private static byte Paeth(byte a, byte b, byte c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            if (pb <= pc) return b;
            return c;
        }
    }
}
