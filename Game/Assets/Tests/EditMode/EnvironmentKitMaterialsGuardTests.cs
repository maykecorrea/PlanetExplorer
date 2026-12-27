using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda Core EditMode (puro C# / NUnit, sem dependência de UnityEngine) garantindo que:
    /// - Todos os 230 FBXs de Resources/Models/EnvironmentKit/Phase1..Phase10/ têm externalObjects válidos em .fbx.meta;
    /// - Todos os GUIDs de material resolvem para .mat existentes sob Resources/Materials/EnvironmentKit/;
    /// - Todos os .mat usam URP/Lit (933532a4fcc9baf4fa0491de14d08ed7), m_EnableInstancingVariants: 1 e (exceto vm_willow_tree
    ///   e sub-materiais sólidos intencionais) possuem _BaseMap apontando para textura existente;
    /// - Todos os _BumpMap, _MetallicGlossMap e _EmissionMap referenciados resolvem para arquivos existentes com as keywords
    ///   correspondentes (_NORMALMAP, _METALLICSPECGLOSSMAP, _EMISSION);
    /// - Nenhum mapa metálico dielétrico/natural tem R >= 250 (evita madeira/pedra/flora preta-cromada);
    /// - camp_supplies_khardun, wreckage_debris_03 e wreckage_debris_04 têm externalObjects válidos apontando para Prop_*.mat.
    /// </summary>
    public class EnvironmentKitMaterialsGuardTests
    {
        private const string UrpLitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7";

        private static readonly Regex ReGuid = new Regex(@"^guid:\s*([0-9a-f]{32})\s*$", RegexOptions.Multiline);
        private static readonly Regex ReExtMat = new Regex(
            @"-\s+first:\s*\r?\n\s+type:\s*UnityEngine:Material\s*\r?\n\s+assembly:\s*UnityEngine\.CoreModule\s*\r?\n\s+name:\s*(.+?)\s*\r?\n\s+second:\s*\{fileID:\s*2100000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*2\}",
            RegexOptions.Multiline);
        private static readonly Regex ReTexEnv = new Regex(
            @"-\s+(_\w+):\s*\r?\n\s+m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}",
            RegexOptions.Multiline);

        private static readonly HashSet<string> AllowedUntexturedSolidSubMaterials = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "vm_willow_tree__leaf",
            "vm_willow_tree__wood",
            "cav_bone_fossil_shrine__CavShrineFlame",
            "cav_floor_cracked_4m__CavFloorPuddle",
            "cav_timber_mine_brace__CavBraceLanternGlow",
            "kd_obelisk_xulazar__Orb_glow",
            "vm_ancient_rotunda__Texts",
            "vm_ancient_rotunda__Ornament",
            "nz_scifi_blast_gate__Screen.001",
            "nz_scifi_blast_gate__YellowButton",
            "nz_scifi_blast_gate__BlackScreen",
            "nz_scifi_blast_gate__BlackButton",
            "f9_obelisk_of_xulazar__Orb_glow",
        };

        private static readonly string[] DielectricMetallicPngChecks =
        {
            "Phase1/kd_dead_tree_trunk_metallic.png",
            "Phase1/kd_stone_fire_pit_metallic.png",
            "Phase1/kd_boulder_namaq_02_metallic.png",
            "Phase1/kd_boulder_namaq_05_metallic.png",
            "Phase1/kd_flower_gazania_metallic.png",
            "Phase1/kd_mushroom_cluster_metallic.png",
            "Phase1/kd_tree_stump_metallic.png",
            "Phase1/kd_mountain_cave_entrance_metallic.png",
            "Phase1/kd_sanctuary_braziers_1_stand_metallic.png",
            "Phase1/kd_obelisk_xulazar_0_lambert1_metallic.png",
            "Phase2/vm_fern_02_metallic.png",
            "Phase2/vm_wooden_pier_1_modular_wooden_pier__metallic.png",
            "Phase2/vm_jacaranda_tree_0_jacaranda_tree_branc_metallic.png",
            "Phase2/vm_jacaranda_tree_1_jacaranda_tree_leave_metallic.png",
            "Phase2/vm_jacaranda_tree_2_jacaranda_tree_trunk_metallic.png",
            "Phase2/vm_mossy_cliff_wall_metallic.png",
            "Phase2/vm_sailboat_wreck_0_sail_full_metallic.png",
            "Phase2/vm_rustic_lantern_1_wooden_lantern_01_gl_metallic.png",
            "Phase3/fx_industrial_tanks_kit_2_cables_metallic.png",
            "Phase3/fx_industrial_tanks_kit_5_paint_metallic.png",
            "Phase5/mv_quiver_tree_0_quiver_tree_01_tru_metallic.png",
            "Phase5/mv_quiver_tree_1_quiver_tree_01_lea_metallic.png",
            "Phase6/vy_moss_01_metallic.png",
            "Phase8/f8_sanctuary_stone_braziers_1_stand_metallic.png",
            "Phase9/f9_obelisk_of_xulazar_0_lambert1_metallic.png",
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
                if (Directory.Exists(full) && Directory.Exists(Path.Combine(full, "Resources", "Models", "EnvironmentKit")))
                    return full;
            }
            Assert.Fail("Não foi possível localizar Game/Assets/Resources/Models/EnvironmentKit.");
            return null;
        }

        private static Dictionary<string, string> BuildGuidMap(string rootDir)
        {
            var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string meta in Directory.EnumerateFiles(rootDir, "*.meta", SearchOption.AllDirectories))
            {
                string head;
                using (var sr = new StreamReader(meta))
                {
                    char[] buf = new char[512];
                    int read = sr.Read(buf, 0, buf.Length);
                    head = new string(buf, 0, read);
                }
                Match m = ReGuid.Match(head);
                if (m.Success)
                    map[m.Groups[1].Value] = meta.Substring(0, meta.Length - 5);
            }
            return map;
        }

        [Test]
        public void All230EnvironmentKitFbxs_HaveValidUrpMaterialRemapsAndTextures()
        {
            string assetsDir = ResolveGameAssetsDir();
            string envModelsDir = Path.Combine(assetsDir, "Resources", "Models", "EnvironmentKit");
            string envMatsDir = Path.Combine(assetsDir, "Resources", "Materials", "EnvironmentKit");
            string envTexDir = Path.Combine(assetsDir, "Resources", "Textures", "EnvironmentKit");

            Assert.IsTrue(Directory.Exists(envMatsDir), "Pasta Resources/Materials/EnvironmentKit deve existir.");

            var matGuidMap = BuildGuidMap(envMatsDir);
            var texGuidMap = BuildGuidMap(envTexDir);

            string[] fbxFiles = Directory.GetFiles(envModelsDir, "*.fbx", SearchOption.AllDirectories);
            Assert.AreEqual(230, fbxFiles.Length, "Esperados exatamente 230 FBXs em EnvironmentKit/Phase1..Phase10.");

            var errors = new List<string>();
            var checkedMats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string fbx in fbxFiles)
            {
                string metaPath = fbx + ".meta";
                if (!File.Exists(metaPath))
                {
                    errors.Add($"Sem .meta: {fbx}");
                    continue;
                }

                string metaTxt = File.ReadAllText(metaPath);
                if (metaTxt.Contains("externalObjects: {}"))
                {
                    errors.Add($"externalObjects vazio: {Path.GetRelativePath(assetsDir, fbx)}");
                    continue;
                }

                MatchCollection remaps = ReExtMat.Matches(metaTxt);
                if (remaps.Count == 0)
                {
                    errors.Add($"Nenhum remap UnityEngine:Material encontrado em: {Path.GetRelativePath(assetsDir, metaPath)}");
                    continue;
                }

                foreach (Match rm in remaps)
                {
                    string matGuid = rm.Groups[2].Value;
                    if (!matGuidMap.TryGetValue(matGuid, out string matPath) || !File.Exists(matPath))
                    {
                        errors.Add($"GUID de material inválido ({matGuid}) em {Path.GetRelativePath(assetsDir, metaPath)}");
                        continue;
                    }

                    if (!checkedMats.Add(matPath))
                        continue;

                    string matTxt = File.ReadAllText(matPath);
                    string matStem = Path.GetFileNameWithoutExtension(matPath);

                    if (!matTxt.Contains($"guid: {UrpLitShaderGuid}"))
                        errors.Add($"Shader não é URP/Lit: {Path.GetRelativePath(assetsDir, matPath)}");

                    if (!matTxt.Contains("m_EnableInstancingVariants: 1"))
                        errors.Add($"Instancing desabilitado: {Path.GetRelativePath(assetsDir, matPath)}");

                    var texMap = new Dictionary<string, string>(StringComparer.Ordinal);
                    foreach (Match tm in ReTexEnv.Matches(matTxt))
                        texMap[tm.Groups[1].Value] = tm.Groups[2].Value;

                    if (!texMap.ContainsKey("_BaseMap") && !AllowedUntexturedSolidSubMaterials.Contains(matStem))
                        errors.Add($"Material sem _BaseMap: {matStem}");

                    foreach (var kv in texMap)
                    {
                        if (!texGuidMap.TryGetValue(kv.Value, out string texPath) || !File.Exists(texPath))
                            errors.Add($"Textura {kv.Key} GUID ausente ({kv.Value}) em {matStem}");
                    }

                    if (texMap.ContainsKey("_BumpMap") && !matTxt.Contains("- _NORMALMAP"))
                        errors.Add($"Falta keyword _NORMALMAP em {matStem}");
                    if (texMap.ContainsKey("_MetallicGlossMap") && !matTxt.Contains("- _METALLICSPECGLOSSMAP"))
                        errors.Add($"Falta keyword _METALLICSPECGLOSSMAP em {matStem}");
                    if (texMap.ContainsKey("_EmissionMap") && !matTxt.Contains("- _EMISSION"))
                        errors.Add($"Falta keyword _EMISSION em {matStem}");
                }
            }

            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        [Test]
        public void KharDunCampAndWreckageFbxs_AreRemappedToExistingPropMaterials()
        {
            string assetsDir = ResolveGameAssetsDir();
            string kdMatsDir = Path.Combine(assetsDir, "Resources", "Materials", "KharDun");
            string kdModelsDir = Path.Combine(assetsDir, "Resources", "Models", "KharDun");
            var kdMatGuids = BuildGuidMap(kdMatsDir);

            (string fbx, string slot, string expectedMat)[] checks =
            {
                ("camp_supplies_khardun.fbx", "Material_0.002", "Prop_camp_supplies_khardun.mat"),
                ("wreckage_debris_03.fbx", "Material_0", "Prop_wreckage_debris_03.mat"),
                ("wreckage_debris_04.fbx", "Material_0.003", "Prop_wreckage_debris_04.mat"),
            };

            foreach (var c in checks)
            {
                string metaPath = Path.Combine(kdModelsDir, c.fbx + ".meta");
                Assert.IsTrue(File.Exists(metaPath), $"Falta {metaPath}");
                string metaTxt = File.ReadAllText(metaPath);
                MatchCollection matches = ReExtMat.Matches(metaTxt);
                Assert.Greater(matches.Count, 0, $"{c.fbx}.meta precisa ter externalObjects.");

                bool found = false;
                foreach (Match m in matches)
                {
                    if (m.Groups[1].Value.Trim() != c.slot) continue;
                    string g = m.Groups[2].Value;
                    Assert.IsTrue(kdMatGuids.TryGetValue(g, out string matPath), $"GUID {g} inválido em {c.fbx}.meta");
                    Assert.AreEqual(c.expectedMat, Path.GetFileName(matPath), $"Remap inesperado em {c.fbx}.meta");
                    found = true;
                }
                Assert.IsTrue(found, $"Slot '{c.slot}' não mapeado em {c.fbx}.meta");
            }
        }

        [Test]
        public void DielectricMetallicMaps_DoNotHaveFullMetallicRedChannel()
        {
            string assetsDir = ResolveGameAssetsDir();
            string envTexDir = Path.Combine(assetsDir, "Resources", "Textures", "EnvironmentKit");

            foreach (string rel in DielectricMetallicPngChecks)
            {
                string full = Path.Combine(envTexDir, rel);
                Assert.IsTrue(File.Exists(full), $"Falta mapa metálico: {rel}");
                byte maxR = ReadMaxRedChannelFromPng(full);
                Assert.Less(maxR, 250, $"Mapa metálico dielétrico não deve ter R>=250 (evita preto-cromado): {rel} (maxR={maxR})");
            }
        }

        [Test]
        public void EnvironmentKitMaterials_DoNotCombineTransparentSurfaceWithEmission()
        {
            string assetsDir = ResolveGameAssetsDir();
            string envMatsDir = Path.Combine(assetsDir, "Resources", "Materials", "EnvironmentKit");
            var offenders = new List<string>();

            foreach (string matPath in Directory.EnumerateFiles(envMatsDir, "*.mat", SearchOption.AllDirectories))
            {
                string txt = File.ReadAllText(matPath);
                bool isTransparent = Regex.IsMatch(txt, @"-\s+_Surface:\s*1(\.0+)?\b");
                bool hasEmission = txt.Contains("- _EMISSION");
                if (isTransparent && hasEmission)
                    offenders.Add(Path.GetRelativePath(assetsDir, matPath));
            }

            Assert.IsEmpty(offenders,
                "Materiais URP/Lit transparentes com _EMISSION viram paredes sólidas brancas (emissão ignora alpha):\n"
                + string.Join("\n", offenders));
        }

        [Test]
        public void XulazarObelisks_DoNotReferenceBrokenDioramaSlots()
        {
            string assetsDir = ResolveGameAssetsDir();
            string[] metaPaths =
            {
                Path.Combine(assetsDir, "Resources", "Models", "EnvironmentKit", "Phase1", "kd_obelisk_xulazar.fbx.meta"),
                Path.Combine(assetsDir, "Resources", "Models", "EnvironmentKit", "Phase9", "f9_obelisk_of_xulazar.fbx.meta"),
            };
            var expectedSlots = new HashSet<string>(StringComparer.Ordinal)
            {
                "lambert1", "Obelisk_m", "Rings_m", "Orb_glow"
            };
            var forbiddenSlots = new[] { "Lightrays_m", "Lotus_m", "Terrain_m", "Tree1_m", "Tree2_m", "lambert7" };

            foreach (string metaPath in metaPaths)
            {
                Assert.IsTrue(File.Exists(metaPath), $"Falta {metaPath}");
                string txt = File.ReadAllText(metaPath);
                var mapped = new HashSet<string>(StringComparer.Ordinal);
                foreach (Match m in ReExtMat.Matches(txt))
                    mapped.Add(m.Groups[1].Value.Trim());

                foreach (string bad in forbiddenSlots)
                    Assert.IsFalse(mapped.Contains(bad), $"Slot quebrado '{bad}' ainda presente em {Path.GetFileName(metaPath)}");

                CollectionAssert.AreEquivalent(expectedSlots, mapped,
                    $"Slots esperados em {Path.GetFileName(metaPath)} devem ser exatamente lambert1/Obelisk_m/Rings_m/Orb_glow.");
            }
        }

        private static byte ReadMaxRedChannelFromPng(string path)
        {
            byte[] data = File.ReadAllBytes(path);
            int pos = 8; // PNG signature
            int width = 0, height = 0;
            byte bitDepth = 0, colorType = 0;
            using var idat = new MemoryStream();

            while (pos + 8 <= data.Length)
            {
                int len = (data[pos] << 24) | (data[pos + 1] << 16) | (data[pos + 2] << 8) | data[pos + 3];
                string type = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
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
                pos += len + 4; // skip CRC
            }

            Assert.AreEqual(8, bitDepth, $"Bit depth inesperado ({bitDepth}) em {path}");
            int bpp = colorType == 6 ? 4 : (colorType == 2 ? 3 : (colorType == 4 ? 2 : 1));
            int stride = width * bpp;

            byte[] zlib = idat.ToArray();
            using var zms = new MemoryStream(zlib, 2, zlib.Length - 2);
            using var deflate = new DeflateStream(zms, CompressionMode.Decompress);
            byte[] prevRow = new byte[stride];
            byte[] curRow = new byte[stride];
            byte maxR = 0;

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

                for (int x = 0; x < stride; x += bpp)
                {
                    if (curRow[x] > maxR) maxR = curRow[x];
                }

                var tmp = prevRow;
                prevRow = curRow;
                curRow = tmp;
            }
            return maxR;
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
