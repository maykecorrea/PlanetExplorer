using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Navigation;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEngine;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guardas permanentes do redesign AAA do Minimapa e Mapa de Area de Khar-Dun:
    /// 1) Validacao pura C# / System.IO (ativos PNG + GUIDs + cantos transparentes, Unicode/shaders e contratos).
    /// 2) Testes Unity NUnit de paletas por bioma, cartografia chunked, POIs de Cratera da Nave e silhuetas/vinheta.
    /// </summary>
    public sealed class KharDunMinimapAaaTests
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly string[] RequiredMinimapPngs =
        {
            "minimap_compass_rose.png",
            "minimap_icon_ally.png",
            "minimap_icon_base_crest.png",
            "minimap_icon_boss_skull.png",
            "minimap_icon_chest.png",
            "minimap_icon_enemy.png",
            "minimap_icon_exit_portal.png",
            "minimap_icon_player_arrow.png",
            "minimap_icon_quest_star.png",
            "minimap_icon_waypoint.png",
            "minimap_route_chevron.png",
            "minimap_stamp_camp.png",
            "minimap_stamp_cave_gate.png",
            "minimap_stamp_crystal.png",
            "minimap_stamp_mesa.png",
            "minimap_stamp_oasis.png",
            "minimap_stamp_pillar.png",
            "minimap_stamp_ruin_tower.png",
            "minimap_stamp_ship.png",
            "minimap_stamp_statue.png",
            "minimap_stamp_tree.png"
        };

        private static readonly HashSet<string> ForbiddenBuiltInShaders = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Unlit/Transparent",
            "Unlit/Color",
            "Standard",
            "Particles/Standard Unlit"
        };

        private static readonly Regex MetaGuidRegex =
            new Regex(@"^guid:\s*([0-9a-fA-F]{32})\s*$", RegexOptions.Multiline | RegexOptions.Compiled);

        private static readonly Regex UnicodeEscapeRegex =
            new Regex(@"\\u([0-9a-fA-F]{4})|\\U([0-9a-fA-F]{8})", RegexOptions.Compiled);

        private static readonly Regex EnableAddBlendRegex =
            new Regex(@"EnableKeyword\s*\(\s*""_BLENDMODE_ADD""\s*\)", RegexOptions.Compiled);

        private static bool IsForbiddenIconCodePoint(int cp)
        {
            // Espelha NoBrokenUnicodeIconsInUiTests.IsForbiddenIconCodePoint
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

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                | (data[offset + 1] << 16)
                | (data[offset + 2] << 8)
                | data[offset + 3];
        }

        private static byte PaethPredictor(byte a, byte b, byte c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            return pb <= pc ? b : c;
        }

        private static void DecodePngRgba(byte[] pngBytes, out int width, out int height, out byte[] rgbaPixels)
        {
            width = 0;
            height = 0;
            rgbaPixels = null;

            Assert.GreaterOrEqual(pngBytes.Length, 33, "Arquivo PNG truncado antes do cabecalho IHDR.");
            for (int i = 0; i < PngSignature.Length; i++)
                Assert.AreEqual(PngSignature[i], pngBytes[i], "Assinatura PNG invalida.");

            bool sawIhdr = false;
            int bitDepth = 0;
            int colorType = 0;
            int compression = 0;
            int filter = 0;
            int interlace = 0;

            using (var idat = new MemoryStream())
            {
                int pos = 8;
                while (pos + 8 <= pngBytes.Length)
                {
                    int chunkLen = ReadBigEndianInt32(pngBytes, pos);
                    Assert.GreaterOrEqual(chunkLen, 0, "Chunk PNG com tamanho negativo.");
                    Assert.LessOrEqual(pos + 12 + chunkLen, pngBytes.Length, "Chunk PNG ultrapassa o fim do arquivo.");

                    string chunkType = System.Text.Encoding.ASCII.GetString(pngBytes, pos + 4, 4);
                    int dataOff = pos + 8;

                    if (chunkType == "IHDR")
                    {
                        Assert.AreEqual(13, chunkLen, "Chunk IHDR deve ter exatamente 13 bytes.");
                        width = ReadBigEndianInt32(pngBytes, dataOff);
                        height = ReadBigEndianInt32(pngBytes, dataOff + 4);
                        bitDepth = pngBytes[dataOff + 8];
                        colorType = pngBytes[dataOff + 9];
                        compression = pngBytes[dataOff + 10];
                        filter = pngBytes[dataOff + 11];
                        interlace = pngBytes[dataOff + 12];
                        sawIhdr = true;
                    }
                    else if (chunkType == "IDAT")
                    {
                        idat.Write(pngBytes, dataOff, chunkLen);
                    }
                    else if (chunkType == "IEND")
                    {
                        break;
                    }

                    pos += 12 + chunkLen;
                }

                Assert.IsTrue(sawIhdr, "Chunk IHDR ausente no PNG.");
                Assert.IsTrue(width >= 32 && width <= 1024, $"Largura PNG invalida: {width}.");
                Assert.IsTrue(height >= 32 && height <= 1024, $"Altura PNG invalida: {height}.");
                Assert.AreEqual(8, bitDepth, "PNG do minimapa deve usar 8 bits por canal.");
                Assert.AreEqual(6, colorType, "PNG do minimapa deve usar colorType 6 (RGBA).");
                Assert.AreEqual(0, compression, "Compressao PNG inesperada.");
                Assert.AreEqual(0, filter, "Filtro PNG inesperado.");
                Assert.AreEqual(0, interlace, "PNG do minimapa nao deve usar interlace.");

                byte[] zdata = idat.ToArray();
                Assert.Greater(zdata.Length, 2, "Chunk IDAT vazio ou truncado.");

                int stride = width * 4;
                int expectedRaw = height * (stride + 1);
                byte[] raw = new byte[expectedRaw];

                using (var zms = new MemoryStream(zdata, 2, zdata.Length - 2))
                using (var deflate = new DeflateStream(zms, CompressionMode.Decompress))
                {
                    int readTotal = 0;
                    while (readTotal < expectedRaw)
                    {
                        int n = deflate.Read(raw, readTotal, expectedRaw - readTotal);
                        if (n <= 0) break;
                        readTotal += n;
                    }
                    Assert.AreEqual(expectedRaw, readTotal, "Fluxo IDAT descomprimido com tamanho insuficiente.");
                }

                rgbaPixels = new byte[height * stride];
                for (int y = 0; y < height; y++)
                {
                    int srcRow = y * (stride + 1);
                    int dstRow = y * stride;
                    int ftype = raw[srcRow];
                    for (int x = 0; x < stride; x++)
                    {
                        byte filt = raw[srcRow + 1 + x];
                        byte a = x >= 4 ? rgbaPixels[dstRow + x - 4] : (byte)0;
                        byte b = y > 0 ? rgbaPixels[dstRow - stride + x] : (byte)0;
                        byte c = (x >= 4 && y > 0) ? rgbaPixels[dstRow - stride + x - 4] : (byte)0;
                        byte val;
                        switch (ftype)
                        {
                            case 0: val = filt; break;
                            case 1: val = (byte)(filt + a); break;
                            case 2: val = (byte)(filt + b); break;
                            case 3: val = (byte)(filt + ((a + b) >> 1)); break;
                            case 4: val = (byte)(filt + PaethPredictor(a, b, c)); break;
                            default:
                                Assert.Fail($"Filtro de scanline PNG nao suportado: {ftype}.");
                                return;
                        }
                        rgbaPixels[dstRow + x] = val;
                    }
                }
            }
        }

        private static string TryReadMetaGuid(string metaPath)
        {
            string head = File.ReadAllText(metaPath);
            Match m = MetaGuidRegex.Match(head);
            return m.Success ? m.Groups[1].Value.ToLowerInvariant() : null;
        }

        private static string StripCommentsAndScanLiterals(
            string src,
            string fileName,
            List<string> unicodeViolations,
            List<string> shaderViolations)
        {
            var codeOnly = new System.Text.StringBuilder(src.Length);
            int i = 0;
            int len = src.Length;
            int line = 1;

            while (i < len)
            {
                char ch = src[i];
                if (ch == '\n')
                {
                    line++;
                    codeOnly.Append('\n');
                    i++;
                    continue;
                }

                // Comentario de linha
                if (ch == '/' && i + 1 < len && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < len && src[i] != '\n') i++;
                    continue;
                }

                // Comentario de bloco
                if (ch == '/' && i + 1 < len && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < len && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n')
                        {
                            line++;
                            codeOnly.Append('\n');
                        }
                        i++;
                    }
                    i += 2;
                    continue;
                }

                // Literal de caractere
                if (ch == '\'')
                {
                    codeOnly.Append(ch);
                    i++;
                    while (i < len)
                    {
                        char cc = src[i];
                        codeOnly.Append(cc);
                        if (cc == '\\' && i + 1 < len)
                        {
                            codeOnly.Append(src[i + 1]);
                            i += 2;
                            continue;
                        }
                        if (cc == '\n') line++;
                        i++;
                        if (cc == '\'') break;
                    }
                    continue;
                }

                // Literal de string (normal, interpolada ou verbatim)
                if (ch == '"')
                {
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && ((src[i - 2] == '@' && src[i - 1] == '$') || (src[i - 2] == '$' && src[i - 1] == '@')));
                    int startLine = line;
                    var body = new System.Text.StringBuilder();
                    codeOnly.Append('"');
                    i++;

                    while (i < len)
                    {
                        char sc = src[i];
                        if (isVerbatim)
                        {
                            if (sc == '"' && i + 1 < len && src[i + 1] == '"')
                            {
                                body.Append('"');
                                codeOnly.Append("\"\"");
                                i += 2;
                                continue;
                            }
                            if (sc == '"')
                            {
                                codeOnly.Append('"');
                                i++;
                                break;
                            }
                            if (sc == '\n') line++;
                            body.Append(sc);
                            codeOnly.Append(sc);
                            i++;
                        }
                        else
                        {
                            if (sc == '\\' && i + 1 < len)
                            {
                                body.Append(sc);
                                body.Append(src[i + 1]);
                                codeOnly.Append(sc);
                                codeOnly.Append(src[i + 1]);
                                i += 2;
                                continue;
                            }
                            if (sc == '"')
                            {
                                codeOnly.Append('"');
                                i++;
                                break;
                            }
                            if (sc == '\n') line++;
                            body.Append(sc);
                            codeOnly.Append(sc);
                            i++;
                        }
                    }

                    string literal = body.ToString();
                    for (int k = 0; k < literal.Length; k++)
                    {
                        int cp = char.IsHighSurrogate(literal, k) && k + 1 < literal.Length && char.IsLowSurrogate(literal, k + 1)
                            ? char.ConvertToUtf32(literal, k++)
                            : literal[k];
                        if (IsForbiddenIconCodePoint(cp))
                        {
                            unicodeViolations?.Add($"{fileName}:{startLine} U+{cp:X4}");
                            break;
                        }
                    }

                    if (!isVerbatim && unicodeViolations != null)
                    {
                        foreach (Match m in UnicodeEscapeRegex.Matches(literal))
                        {
                            string hex = m.Groups[1].Success ? m.Groups[1].Value : m.Groups[2].Value;
                            int cp = Convert.ToInt32(hex, 16);
                            if (IsForbiddenIconCodePoint(cp))
                            {
                                unicodeViolations.Add($"{fileName}:{startLine} escape U+{cp:X4}");
                                break;
                            }
                        }
                    }

                    if (shaderViolations != null && ForbiddenBuiltInShaders.Contains(literal.Trim()))
                        shaderViolations.Add($"{fileName}:{startLine} shader \"{literal}\"");

                    continue;
                }

                codeOnly.Append(ch);
                i++;
            }

            return codeOnly.ToString();
        }

        private static string[] CollectMinimapAaaScriptFiles(string scriptsRoot)
        {
            var found = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string[] patterns = { "KharDunHudMinimap*.cs", "KharDunMap*.cs", "KharDunMinimapCrateraLandmarks.cs" };
            foreach (string pattern in patterns)
            {
                foreach (string file in Directory.GetFiles(scriptsRoot, pattern, SearchOption.AllDirectories))
                {
                    string norm = file.Replace('\\', '/');
                    if (norm.Contains("/Editor/")) continue;
                    found.Add(file);
                }
            }
            var sorted = new List<string>(found);
            sorted.Sort(StringComparer.OrdinalIgnoreCase);
            return sorted.ToArray();
        }

        private static string ExtractMethodBody(string code, string signatureRegex)
        {
            Match m = Regex.Match(code, signatureRegex);
            if (!m.Success) return null;
            int openBrace = code.IndexOf('{', m.Index + m.Length - 1);
            if (openBrace < 0) return null;
            int depth = 0;
            for (int i = openBrace; i < code.Length; i++)
            {
                if (code[i] == '{') depth++;
                else if (code[i] == '}')
                {
                    depth--;
                    if (depth == 0)
                        return code.Substring(openBrace, i - openBrace + 1);
                }
            }
            return null;
        }

        // =====================================================================
        // 1. Guardas Pure-C# / System.IO (rodam headless sem Unity)
        // =====================================================================

        [Test]
        public void MinimapNewAssets_AllExistWithUniqueMetaGuids_AndTransparentCorners()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string uiTexturesDir = Path.Combine(assetsRoot, "Resources", "Textures", "UI");
            string minimapDir = Path.Combine(uiTexturesDir, "Minimap");
            Assert.IsTrue(Directory.Exists(minimapDir), $"Pasta de ativos do minimapa ausente: '{minimapDir}'.");
            Assert.IsTrue(File.Exists(minimapDir + ".meta"), $"Meta da pasta Minimap ausente: '{minimapDir}.meta'.");

            string minimapMetaNorm = (minimapDir + ".meta").Replace('\\', '/');
            string minimapNormPrefix = minimapDir.Replace('\\', '/').TrimEnd('/') + "/";
            var externalGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string metaPath in Directory.GetFiles(uiTexturesDir, "*.meta", SearchOption.AllDirectories))
            {
                string norm = metaPath.Replace('\\', '/');
                if (string.Equals(norm, minimapMetaNorm, StringComparison.OrdinalIgnoreCase)) continue;
                if (norm.StartsWith(minimapNormPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                string g = TryReadMetaGuid(metaPath);
                if (!string.IsNullOrEmpty(g)) externalGuids.Add(g);
            }

            foreach (string requiredName in RequiredMinimapPngs)
            {
                string full = Path.Combine(minimapDir, requiredName);
                Assert.IsTrue(File.Exists(full), $"Ativo PNG obrigatorio do minimapa ausente: '{requiredName}'.");
            }

            string[] allPngs = Directory.GetFiles(minimapDir, "*.png", SearchOption.TopDirectoryOnly);
            Assert.GreaterOrEqual(allPngs.Length, RequiredMinimapPngs.Length, "Quantidade de PNGs do minimapa abaixo do esperado.");

            var seenMinimapGuids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string folderGuid = TryReadMetaGuid(minimapDir + ".meta");
            Assert.IsNotNull(folderGuid, "Meta da pasta Minimap precisa conter GUID valido de 32 hex.");
            Assert.IsFalse(externalGuids.Contains(folderGuid), $"GUID da pasta Minimap colide com outro ativo UI: {folderGuid}");
            seenMinimapGuids.Add(folderGuid);

            foreach (string pngPath in allPngs)
            {
                string fileName = Path.GetFileName(pngPath);
                string metaPath = pngPath + ".meta";
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente para '{fileName}'.");

                string guid = TryReadMetaGuid(metaPath);
                Assert.IsNotNull(guid, $"GUID invalido ou ausente em '{fileName}.meta'.");
                Assert.IsTrue(seenMinimapGuids.Add(guid), $"GUID duplicado dentro de Minimap/: '{fileName}.meta' ({guid}).");
                Assert.IsFalse(externalGuids.Contains(guid), $"GUID de '{fileName}.meta' colide com outro ativo em Textures/UI/: {guid}.");

                byte[] bytes = File.ReadAllBytes(pngPath);
                Assert.Greater(bytes.Length, 100, $"PNG '{fileName}' suspeitamente pequeno ({bytes.Length} bytes).");

                DecodePngRgba(bytes, out int w, out int h, out byte[] rgba);
                int stride = w * 4;
                Assert.AreEqual(0, rgba[3], $"Canto superior esquerdo opaco em '{fileName}'.");
                Assert.AreEqual(0, rgba[(w - 1) * 4 + 3], $"Canto superior direito opaco em '{fileName}'.");
                Assert.AreEqual(0, rgba[(h - 1) * stride + 3], $"Canto inferior esquerdo opaco em '{fileName}'.");
                Assert.AreEqual(0, rgba[(h - 1) * stride + (w - 1) * 4 + 3], $"Canto inferior direito opaco em '{fileName}'.");

                int opaquePixels = 0;
                for (int p = 3; p < rgba.Length; p += 4)
                    if (rgba[p] > 200) opaquePixels++;
                Assert.Greater(opaquePixels, 20, $"PNG '{fileName}' aparenta estar vazio (sem pixels opacos).");
            }
        }

        [Test]
        public void MinimapAaaScripts_ZeroForbiddenUnicode_AndZeroForbiddenShaders()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            Assert.IsTrue(Directory.Exists(scriptsRoot), $"Pasta de scripts ausente: '{scriptsRoot}'.");

            string[] files = CollectMinimapAaaScriptFiles(scriptsRoot);
            Assert.GreaterOrEqual(files.Length, 6, "Scripts AAA do minimapa nao encontrados em quantidade esperada.");

            var unicodeViolations = new List<string>();
            var shaderViolations = new List<string>();
            var blendViolations = new List<string>();

            foreach (string file in files)
            {
                string fileName = Path.GetFileName(file);
                string src = File.ReadAllText(file);
                string codeOnly = StripCommentsAndScanLiterals(src, fileName, unicodeViolations, shaderViolations);

                Match addBlend = EnableAddBlendRegex.Match(codeOnly);
                if (addBlend.Success)
                    blendViolations.Add($"{fileName}: EnableKeyword(\"_BLENDMODE_ADD\") proibido.");
            }

            Assert.IsEmpty(unicodeViolations,
                "Encontrados emojis/glifos Unicode proibidos nos scripts AAA do minimapa:\n"
                + string.Join("\n", unicodeViolations));
            Assert.IsEmpty(shaderViolations,
                "Encontrados shaders Built-In proibidos nos scripts AAA do minimapa:\n"
                + string.Join("\n", shaderViolations));
            Assert.IsEmpty(blendViolations,
                "Encontrado uso proibido de _BLENDMODE_ADD nos scripts AAA do minimapa:\n"
                + string.Join("\n", blendViolations));
        }

        [Test]
        public void MinimapAaaScripts_PreserveRequiredContractsAndReflectedField()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            string scriptsRoot = Path.Combine(assetsRoot, "Scripts");
            string mainPath = Path.Combine(scriptsRoot, "Presentation", "KharDunHudMinimap.cs");
            Assert.IsTrue(File.Exists(mainPath), $"Arquivo principal ausente: '{mainPath}'.");

            string[] minimapFiles = Directory.GetFiles(Path.Combine(scriptsRoot, "Presentation"), "KharDunHudMinimap*.cs", SearchOption.TopDirectoryOnly);
            Assert.IsNotEmpty(minimapFiles, "Nenhum script KharDunHudMinimap*.cs encontrado.");

            var combinedBuilder = new System.Text.StringBuilder();
            string mainCodeOnly = null;
            foreach (string file in minimapFiles)
            {
                string stripped = StripCommentsAndScanLiterals(File.ReadAllText(file), Path.GetFileName(file), null, null);
                combinedBuilder.Append('\n').Append(stripped);
                if (string.Equals(Path.GetFullPath(file), Path.GetFullPath(mainPath), StringComparison.OrdinalIgnoreCase))
                    mainCodeOnly = stripped;
            }
            string combined = combinedBuilder.ToString();
            Assert.IsNotNull(mainCodeOnly, "Falha ao ler KharDunHudMinimap.cs.");

            Assert.IsTrue(Regex.IsMatch(combined, @"\bprivate\s+bool\s+_beamingToShip\s*;"),
                "Campo privado refletido '_beamingToShip' (bool) deve ser preservado em KharDunHudMinimap.");

            StringAssert.Contains("\"Well\"", mainCodeOnly, "Hierarquia 'Well' deve permanecer intacta.");
            StringAssert.Contains("\"Mask\"", mainCodeOnly, "Hierarquia 'Mask' deve permanecer intacta.");
            StringAssert.Contains("new GameObject(\"Landmarks\"", mainCodeOnly, "Hierarquia 'Well/Mask/Landmarks' deve permanecer intacta.");
            StringAssert.Contains("maskGo.transform.SetParent(_well", mainCodeOnly, "'Mask' deve continuar filho direto de 'Well'.");
            StringAssert.Contains("lm.transform.SetParent(mask", mainCodeOnly, "'Landmarks' deve continuar filho direto de 'Mask'.");

            StringAssert.Contains("public static bool TryResolveMissionTarget(", mainCodeOnly,
                "Contrato TryResolveMissionTarget deve permanecer preservado.");
            StringAssert.Contains("public static string CompassArrowForLocalDirection(", mainCodeOnly,
                "Contrato CompassArrowForLocalDirection deve permanecer preservado.");
            StringAssert.Contains("public static string FormatMissionBanner(", mainCodeOnly,
                "Contrato FormatMissionBanner deve permanecer preservado.");

            StringAssert.Contains("\"KeyN\"", mainCodeOnly, "Keycap 'KeyN' deve continuar criado no minimapa.");
            Assert.IsTrue(Regex.IsMatch(combined, @"\b_keyNCap\b"),
                "Referencia '_keyNCap' deve existir para ocultar KeyN no mapa expandido.");
            Assert.IsTrue(Regex.IsMatch(combined, @"_keyNCap\s*\.\s*gameObject\s*\.\s*SetActive\s*\(\s*!expanded\s*\)"),
                "'_keyNCap' deve ser ocultado quando expanded == true (SetActive(!expanded)).");

            string sigBody = ExtractMethodBody(combined, @"\bprivate\s+int\s+Signature\s*\(\s*WalkGridNavGraph\s+\w+\s*\)");
            Assert.IsNotNull(sigBody, "Metodo Signature(WalkGridNavGraph) nao encontrado.");
            Assert.IsTrue(sigBody.Contains(".Elevation("),
                "Signature(WalkGridNavGraph) precisa incluir Elevation para disparar rebake quando o relevo mudar.");
        }

        // =====================================================================
        // 2. Testes Unity NUnit (paletas, cartografia, POIs e silhuetas)
        // =====================================================================

        [Test]
        public void ThemeCatalog_ResolvesDistinctPalettes_AndRespectsContrastInvariants()
        {
            foreach (KharDunMapBiomeId biomeId in Enum.GetValues(typeof(KharDunMapBiomeId)))
            {
                KharDunMapPalette p = KharDunMapThemeCatalog.Get(biomeId);
                Color32 voidDeep = p.VoidDeep;
                Color32 voidMid = p.VoidMid;
                Color32 floorLow = p.FloorLow;
                Color32 wallRim = p.WallRim;

                Assert.Less(voidDeep.r + voidDeep.g + voidDeep.b, 60,
                    $"Bioma {biomeId}: VoidDeep precisa permanecer escuro (< 60), atual {voidDeep.r + voidDeep.g + voidDeep.b}.");
                Assert.Less(voidMid.r + voidMid.g + voidMid.b, 60,
                    $"Bioma {biomeId}: VoidMid precisa permanecer escuro (< 60), atual {voidMid.r + voidMid.g + voidMid.b}.");
                Assert.Greater(floorLow.g + floorLow.b, voidMid.g + voidMid.b + 20,
                    $"Bioma {biomeId}: FloorLow (g+b={floorLow.g + floorLow.b}) deve destacar sobre VoidMid (g+b={voidMid.g + voidMid.b}).");
                Assert.Greater(wallRim.b, 180, $"Bioma {biomeId}: WallRim.b ({wallRim.b}) precisa ser > 180.");
                Assert.Greater(wallRim.g, 160, $"Bioma {biomeId}: WallRim.g ({wallRim.g}) precisa ser > 160.");
            }

            var cases = new (string title, bool isCave, KharDunMapBiomeId expected)[]
            {
                ("Cratera da Nave", false, KharDunMapBiomeId.KharDunCratera),
                ("Caverna dos 4 Pilares", true, KharDunMapBiomeId.KharDunCaverna),
                ("Vael-Mora", false, KharDunMapBiomeId.VaelMora),
                ("Ferrum-IX", false, KharDunMapBiomeId.FerrumIX),
                ("Nó-Zero", false, KharDunMapBiomeId.NoZero),
                ("Miragem de Vidro", false, KharDunMapBiomeId.MiragemDeVidro),
                ("Selva Vyr", false, KharDunMapBiomeId.SelvaVyr),
                ("Fenda dos Destroços", false, KharDunMapBiomeId.FendaDestrocos),
                ("Eclipse Perpétuo", false, KharDunMapBiomeId.EclipsePerpetuo),
                ("Mar de Névoa", false, KharDunMapBiomeId.MarDeNevoa),
                ("Coração de ANU", false, KharDunMapBiomeId.CoracaoAnu),
                ("Áurea-Nexo", false, KharDunMapBiomeId.AureaNexo),
                ("Fortaleza Arconde", false, KharDunMapBiomeId.ArchonBase),
                ("Mundo dos Sonhos", false, KharDunMapBiomeId.DreamWorld),
                ("Hangar 360", false, KharDunMapBiomeId.Hangar)
            };

            var resolvedIds = new HashSet<KharDunMapBiomeId>();
            var paletteKeys = new HashSet<string>();
            for (int i = 0; i < cases.Length; i++)
            {
                var c = cases[i];
                KharDunMapPalette p = KharDunMapThemeCatalog.Resolve(c.title, c.isCave);
                Assert.AreEqual(c.expected, p.BiomeId, $"Resolve('{c.title}', cave={c.isCave}) retornou bioma incorreto.");
                Assert.IsTrue(resolvedIds.Add(p.BiomeId), $"Bioma duplicado ao resolver '{c.title}'.");

                Color32 fl = p.FloorLow;
                Color32 fm = p.FloorMid;
                Color32 fh = p.FloorHigh;
                Color32 vm = p.VoidMid;
                Color32 ga = p.GoldAccent;
                paletteKeys.Add($"{fl.r},{fl.g},{fl.b}|{fm.r},{fm.g},{fm.b}|{fh.r},{fh.g},{fh.b}|{vm.r},{vm.g},{vm.b}|{ga.r},{ga.g},{ga.b}");
            }

            Assert.AreEqual(15, resolvedIds.Count, "Resolve precisa distinguir todos os 15 mundos/biomas nomeados.");
            Assert.AreEqual(15, paletteKeys.Count, "Os 15 mundos/biomas devem possuir paletas visuais distintas.");
        }

        [Test]
        public void Cartography_BakeRowsChunked_MatchesFullBake_AndHasSmoothReliefWithoutHatching()
        {
            var nav = new WalkGridNavGraph(24, 16, 3.2f, 0.45f,
                (x, y) => x >= 2 && x <= 21 && y >= 2 && y <= 13,
                (x, y) =>
                {
                    if (x >= 16 && x <= 19 && y >= 5 && y <= 9) return 5; // penhasco real (> MaxStepDelta)
                    if (x >= 8 && x <= 10 && y >= 6 && y <= 8) return 3;   // topo suave (delta 1 contra degrau 2)
                    if (x >= 7 && x <= 11 && y >= 5 && y <= 9) return 2;   // rampa suave (delta 1 contra piso 1)
                    return 1;
                });

            const int pad = 2;
            const int ppc = 8;
            int w = (nav.Width + 2 * pad) * ppc;
            int h = (nav.Height + 2 * pad) * ppc;

            Color32[] full = KharDunHudMinimap.BakeBase(nav, cave: false, pad, ppc);
            Color32[] sliced = new Color32[full.Length];
            for (int y = 0; y < h; y += 4)
                KharDunMapCartography.BakeRows(sliced, nav, false, pad, ppc, y, y + 4);

            Assert.AreEqual(full.Length, sliced.Length);
            for (int i = 0; i < full.Length; i++)
                Assert.IsTrue(full[i].Equals(sliced[i]), $"Pixel {i} divergiu entre BakeBase e BakeRows em fatias de 4 linhas (outdoor).");

            Color32 Pick(Color32[] buf, int gx, int gy, float fx, float fy)
            {
                int cyTex = (nav.Height - 1 - gy) + pad;
                int x = (gx + pad) * ppc + Mathf.Clamp(Mathf.FloorToInt(fx * ppc), 0, ppc - 1);
                int y = cyTex * ppc + Mathf.Clamp(Mathf.FloorToInt(fy * ppc), 0, ppc - 1);
                return buf[y * w + x];
            }

            Color32 voidC = Pick(full, 0, 0, 0.5f, 0.5f);
            Assert.Less(voidC.r + voidC.g + voidC.b, 60, "Centro do vazio precisa permanecer escuro (< 60).");

            Color32 gentleBorder = Pick(full, 7, 7, 0.05f, 0.5f);
            Color32 gentleInside = Pick(full, 7, 7, 0.50f, 0.5f);
            Assert.Less(Mathf.Abs(gentleBorder.b - gentleInside.b), 28,
                "Degrau suave andavel nao deve gerar linha dura fantasma.");

            Color32 cliffBorder = Pick(full, 16, 7, 0.05f, 0.5f);
            Assert.Greater(cliffBorder.b, 180, "Borda de penhasco real (> MaxStepDelta) deve manter realce (b > 180).");

            // Verifica variacao de luminancia no piso inclinado (hillshading + curvas de nivel, nunca chapado)
            float minLum = float.MaxValue;
            float maxLum = float.MinValue;
            var uniqueColors = new HashSet<int>();
            for (int gy = 5; gy <= 9; gy++)
            {
                for (int gx = 6; gx <= 11; gx++)
                {
                    int cyTex = (nav.Height - 1 - gy) + pad;
                    for (int sy = 1; sy < ppc - 1; sy++)
                    {
                        for (int sx = 1; sx < ppc - 1; sx++)
                        {
                            Color32 c = full[(cyTex * ppc + sy) * w + ((gx + pad) * ppc + sx)];
                            float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
                            if (lum < minLum) minLum = lum;
                            if (lum > maxLum) maxLum = lum;
                            uniqueColors.Add((c.r << 16) | (c.g << 8) | c.b);
                        }
                    }
                }
            }
            Assert.GreaterOrEqual(maxLum - minLum, 6f,
                "Piso inclinado deve exibir variacao de luminancia (contornos e sombreado), nao cor chapada.");
            Assert.GreaterOrEqual(uniqueColors.Count, 4,
                "Piso inclinado deve produzir multiplos tons suaves.");

            // Verifica ausencia do antigo hachurado diagonal (x + y) % 9 == 0 no vazio externo
            double diagSum = 0.0, nonDiagSum = 0.0;
            int diagCnt = 0, nonDiagCnt = 0;
            for (int py = 0; py < pad * ppc; py++)
            {
                for (int px = 0; px < pad * ppc; px++)
                {
                    Color32 c = full[py * w + px];
                    double lum = 0.299 * c.r + 0.587 * c.g + 0.114 * c.b;
                    if ((px + py) % 9 == 0) { diagSum += lum; diagCnt++; }
                    else { nonDiagSum += lum; nonDiagCnt++; }
                }
            }
            double diagMean = diagSum / Math.Max(1, diagCnt);
            double nonDiagMean = nonDiagSum / Math.Max(1, nonDiagCnt);
            Assert.Less(Math.Abs(diagMean - nonDiagMean), 4.0,
                "Vazio externo nao deve conter padrao de hachura diagonal modulo 9.");

            // Tambem valida modo caverna em fatias de 4 linhas
            Color32[] caveFull = KharDunHudMinimap.BakeBase(nav, cave: true, pad, ppc);
            Color32[] caveSliced = new Color32[caveFull.Length];
            for (int y = 0; y < h; y += 4)
                KharDunMapCartography.BakeRows(caveSliced, nav, true, pad, ppc, y, y + 4);
            for (int i = 0; i < caveFull.Length; i++)
                Assert.IsTrue(caveFull[i].Equals(caveSliced[i]), $"Pixel {i} divergiu entre BakeBase e BakeRows (cave).");

            Color32 caveVoid = Pick(caveFull, 0, 0, 0.5f, 0.5f);
            Color32 caveEdge = Pick(caveFull, 2, 8, 0.02f, 0.5f);
            Assert.Less(caveVoid.r + caveVoid.g + caveVoid.b, 60, "Vazio da caverna deve ser escuro (< 60).");
            Assert.Greater(caveEdge.b, 180, "Borda da caverna deve ter b > 180.");
            Assert.Greater(caveEdge.g, 160, "Borda da caverna deve ter g > 160.");
        }

        [Test]
        public void CrateraLandmarks_EmitsCorePoisWithinBounds_AndZoneSubLabels()
        {
            const float MaxWorldX = 230.4f;
            const float MaxWorldZ = 140.8f;

            var pois = new List<KharDunSpecialPoi>();
            KharDunMinimapCrateraLandmarks.CollectSpecialPois("Cratera da Nave", false, pois);
            int firstCount = pois.Count;
            KharDunMinimapCrateraLandmarks.CollectSpecialPois("Cratera da Nave", false, pois);
            Assert.AreEqual(firstCount, pois.Count, "CollectSpecialPois deve limpar a lista de entrada antes de preencher.");

            var seenKinds = new HashSet<KharDunSpecialPoiKind>();
            foreach (KharDunSpecialPoi poi in pois)
            {
                seenKinds.Add(poi.Kind);
                Assert.GreaterOrEqual(poi.WorldX, 0f, $"POI {poi.Kind} com WorldX negativo: {poi.WorldX}");
                Assert.LessOrEqual(poi.WorldX, MaxWorldX, $"POI {poi.Kind} fora do limite X ({MaxWorldX}): {poi.WorldX}");
                Assert.GreaterOrEqual(poi.WorldZ, 0f, $"POI {poi.Kind} com WorldZ negativo: {poi.WorldZ}");
                Assert.LessOrEqual(poi.WorldZ, MaxWorldZ, $"POI {poi.Kind} fora do limite Z ({MaxWorldZ}): {poi.WorldZ}");
                Assert.Greater(poi.WidthMeters, 0f, $"POI {poi.Kind} precisa de largura positiva.");
                Assert.Greater(poi.HeightMeters, 0f, $"POI {poi.Kind} precisa de altura positiva.");
            }

            foreach (KharDunSpecialPoiKind requiredKind in Enum.GetValues(typeof(KharDunSpecialPoiKind)))
                Assert.IsTrue(seenKinds.Contains(requiredKind), $"POI obrigatorio ausente em Cratera da Nave: {requiredKind}.");

            var subLabels = new List<KharDunZoneSubLabel>();
            KharDunMinimapCrateraLandmarks.CollectZoneSubLabels("Cratera da Nave", false, subLabels);
            int firstLabelCount = subLabels.Count;
            KharDunMinimapCrateraLandmarks.CollectZoneSubLabels("Cratera da Nave", false, subLabels);
            Assert.AreEqual(firstLabelCount, subLabels.Count, "CollectZoneSubLabels deve limpar a lista antes de preencher.");
            Assert.GreaterOrEqual(subLabels.Count, 5, "Cratera da Nave deve expor >= 5 sub-rotulos regionais.");

            foreach (KharDunZoneSubLabel lbl in subLabels)
            {
                Assert.IsFalse(string.IsNullOrWhiteSpace(lbl.Text), "Sub-rotulo regional nao pode ser vazio.");
                Assert.GreaterOrEqual(lbl.WorldX, 0f, $"Sub-rotulo '{lbl.Text}' com WorldX negativo: {lbl.WorldX}");
                Assert.LessOrEqual(lbl.WorldX, MaxWorldX, $"Sub-rotulo '{lbl.Text}' fora do limite X: {lbl.WorldX}");
                Assert.GreaterOrEqual(lbl.WorldZ, 0f, $"Sub-rotulo '{lbl.Text}' com WorldZ negativo: {lbl.WorldZ}");
                Assert.LessOrEqual(lbl.WorldZ, MaxWorldZ, $"Sub-rotulo '{lbl.Text}' fora do limite Z: {lbl.WorldZ}");
            }

            // Caverna deve limpar e nao vazar POIs da Cratera
            KharDunMinimapCrateraLandmarks.CollectSpecialPois("Caverna dos 4 Pilares", true, pois);
            foreach (KharDunSpecialPoi poi in pois)
                Assert.AreNotEqual(KharDunSpecialPoiKind.CrashedShip, poi.Kind, "Caverna nao deve exibir a Nave Acidentada da Cratera.");
        }

        [Test]
        public void Landmarks_UpgradedSilhouettes_AreHighRes128x128()
        {
            foreach (KharDunLandmarkKind kind in Enum.GetValues(typeof(KharDunLandmarkKind)))
            {
                Sprite sp = KharDunMapLandmarks.Silhouette(kind);
                Assert.IsNotNull(sp, $"Silhouette({kind}) retornou null.");
                Texture2D tex = sp.texture;
                Assert.IsNotNull(tex, $"Silhouette({kind}).texture retornou null.");
                Assert.AreEqual(128, tex.width, $"Silhouette({kind}) deve ter largura 128.");
                Assert.AreEqual(128, tex.height, $"Silhouette({kind}) deve ter altura 128.");
                Assert.AreEqual(TextureFormat.RGBA32, tex.format, $"Silhouette({kind}) deve usar RGBA32.");
                Assert.AreEqual(64f, sp.pivot.x, 0.5f, $"Silhouette({kind}) deve manter pivo X centralizado.");
                Assert.AreEqual(0f, sp.pivot.y, 0.5f, $"Silhouette({kind}) deve manter pivo Y na base.");

                Color32[] pixels = TryReadTexturePixels(tex);
                if (pixels != null)
                {
                    int opaqueCount = 0;
                    int transparentCount = 0;
                    for (int i = 0; i < pixels.Length; i++)
                    {
                        byte a = pixels[i].a;
                        if (a > 200) opaqueCount++;
                        else if (a == 0) transparentCount++;
                    }
                    Assert.Greater(opaqueCount, 100, $"Silhouette({kind}) precisa conter area solida visivel (alpha > 200).");
                    Assert.Greater(transparentCount, 100, $"Silhouette({kind}) precisa conter fundo transparente (alpha == 0).");
                }
            }

            Sprite vignette = KharDunMapLandmarks.Vignette();
            Assert.IsNotNull(vignette, "Vignette() retornou null.");
            Assert.IsNotNull(vignette.texture, "Vignette().texture retornou null.");
            Assert.AreEqual(256, vignette.texture.width, "Vignette() deve ter largura 256.");
            Assert.AreEqual(256, vignette.texture.height, "Vignette() deve ter altura 256.");
            Assert.AreEqual(TextureFormat.RGBA32, vignette.texture.format, "Vignette() deve usar RGBA32.");

            Color32[] vigPx = TryReadTexturePixels(vignette.texture);
            if (vigPx != null)
            {
                Color32 center = vigPx[(128 * 256) + 128];
                Color32 corner = vigPx[0];
                Assert.Less(center.a, 15, "Centro da vinheta deve permanecer praticamente transparente.");
                Assert.Greater(corner.a, center.a + 40, "Cantos da vinheta devem escurecer mais que o centro.");
            }
        }

        private static Color32[] TryReadTexturePixels(Texture2D tex)
        {
            if (tex == null) return null;
            if (tex.isReadable) return tex.GetPixels32();
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null) return null;

            RenderTexture prev = RenderTexture.active;
            RenderTexture rt = RenderTexture.GetTemporary(tex.width, tex.height, 0, RenderTextureFormat.ARGB32);
            Texture2D copy = null;
            try
            {
                Graphics.Blit(tex, rt);
                RenderTexture.active = rt;
                copy = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
                copy.ReadPixels(new Rect(0, 0, tex.width, tex.height), 0, 0);
                copy.Apply(false, false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
                if (copy != null) UnityEngine.Object.DestroyImmediate(copy);
            }
        }
    }
}
