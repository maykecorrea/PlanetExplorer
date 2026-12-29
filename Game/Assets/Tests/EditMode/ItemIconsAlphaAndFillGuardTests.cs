using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (Core EditMode): impede que ícones 2D de itens (<c>Resources/Textures/UI/Items/</c> e
    /// <c>Resources/Textures/UI/SpaceCombat/gear_ship_*.png</c>) voltem a ter fundo opaco (caixas pretas/cinzas),
    /// <c>alphaIsTransparency: 0</c> no <c>.meta</c> ou preenchimento pequeno demais (&lt; 88% do eixo maior).
    /// </summary>
    public sealed class ItemIconsAlphaAndFillGuardTests
    {
        private static string ResolveUiTexturesRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int depth = 0; depth < 6 && !string.IsNullOrEmpty(dir); depth++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets", "Resources", "Textures", "UI");
                if (Directory.Exists(candidate)) return candidate;
                string direct = Path.Combine(dir, "Assets", "Resources", "Textures", "UI");
                if (Directory.Exists(direct)) return direct;
                dir = Directory.GetParent(dir)?.FullName;
            }
            return Path.Combine(Directory.GetCurrentDirectory(), "Game", "Assets", "Resources", "Textures", "UI");
        }

        private static uint ReadBE32(byte[] buf, int off) =>
            ((uint)buf[off] << 24) | ((uint)buf[off + 1] << 16) | ((uint)buf[off + 2] << 8) | buf[off + 3];

        private static byte Paeth(byte a, byte b, byte c)
        {
            int p = a + b - c;
            int pa = Math.Abs(p - a);
            int pb = Math.Abs(p - b);
            int pc = Math.Abs(p - c);
            if (pa <= pb && pa <= pc) return a;
            return pb <= pc ? b : c;
        }

        private struct PngAlphaStats
        {
            public int Width;
            public int Height;
            public byte ColorType;
            public bool HasAlphaChannel;
            public float OpaqueBorderFraction;
            public float LongestAxisFill;
        }

        private static PngAlphaStats InspectPngAlpha(string path)
        {
            byte[] unusedRgba;
            return InspectPngAlpha(path, false, out unusedRgba);
        }

        private static PngAlphaStats InspectPngAlpha(string path, bool decodeRgbaBytes, out byte[] rgbaBytes)
        {
            rgbaBytes = null;
            byte[] data = File.ReadAllBytes(path);
            Assert.GreaterOrEqual(data.Length, 33, $"PNG truncado: {path}");
            Assert.AreEqual(0x89, data[0], $"Assinatura PNG inválida: {path}");
            Assert.AreEqual((byte)'P', data[1]);
            Assert.AreEqual((byte)'N', data[2]);
            Assert.AreEqual((byte)'G', data[3]);

            int width = 0, height = 0;
            byte bitDepth = 0, colorType = 0, interlace = 0;
            bool hasTrns = false;
            var idat = new MemoryStream();

            int pos = 8;
            while (pos + 12 <= data.Length)
            {
                int len = (int)ReadBE32(data, pos);
                string ctype = System.Text.Encoding.ASCII.GetString(data, pos + 4, 4);
                int dataOff = pos + 8;
                if (ctype == "IHDR")
                {
                    width = (int)ReadBE32(data, dataOff);
                    height = (int)ReadBE32(data, dataOff + 4);
                    bitDepth = data[dataOff + 8];
                    colorType = data[dataOff + 9];
                    interlace = data[dataOff + 12];
                }
                else if (ctype == "IDAT")
                {
                    idat.Write(data, dataOff, len);
                }
                else if (ctype == "tRNS")
                {
                    hasTrns = true;
                }
                else if (ctype == "IEND")
                {
                    break;
                }
                pos = dataOff + len + 4;
            }

            var stats = new PngAlphaStats
            {
                Width = width,
                Height = height,
                ColorType = colorType,
                HasAlphaChannel = colorType == 6 || colorType == 4 || hasTrns
            };

            if (!stats.HasAlphaChannel || bitDepth != 8 || interlace != 0 || (colorType != 6 && colorType != 4))
            {
                stats.OpaqueBorderFraction = 1f;
                stats.LongestAxisFill = 1f;
                return stats;
            }

            int bpp = colorType == 6 ? 4 : 2;
            int stride = width * bpp;
            byte[] compressed = idat.ToArray();
            Assert.GreaterOrEqual(compressed.Length, 3, $"Stream IDAT inválido em {path}");
            byte[] raw;
            using (var ms = new MemoryStream(compressed, 2, compressed.Length - 2))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            using (var outMs = new MemoryStream(height * (stride + 1)))
            {
                ds.CopyTo(outMs);
                raw = outMs.ToArray();
            }

            if (decodeRgbaBytes && colorType == 6 && width > 0 && height > 0)
            {
                rgbaBytes = new byte[width * height * 4];
            }

            byte[] prev = new byte[stride];
            byte[] curr = new byte[stride];

            int borderTotal = 0, borderOpaque = 0;
            int x0 = width, y0 = height, x1 = -1, y1 = -1;

            for (int y = 0; y < height; y++)
            {
                int rowOff = y * (stride + 1);
                byte filter = raw[rowOff];
                for (int i = 0; i < stride; i++)
                {
                    byte x = raw[rowOff + 1 + i];
                    byte a = i >= bpp ? curr[i - bpp] : (byte)0;
                    byte b = prev[i];
                    byte c = i >= bpp ? prev[i - bpp] : (byte)0;
                    byte val;
                    switch (filter)
                    {
                        case 0: val = x; break;
                        case 1: val = (byte)(x + a); break;
                        case 2: val = (byte)(x + b); break;
                        case 3: val = (byte)(x + ((a + b) >> 1)); break;
                        case 4: val = (byte)(x + Paeth(a, b, c)); break;
                        default: throw new InvalidDataException($"Filtro PNG desconhecido {filter} em {path}");
                    }
                    curr[i] = val;
                }

                if (rgbaBytes != null)
                {
                    Buffer.BlockCopy(curr, 0, rgbaBytes, y * stride, stride);
                }

                bool isTopOrBot = y < 4 || y >= height - 4;
                for (int px = 0; px < width; px++)
                {
                    byte alpha = curr[px * bpp + (bpp - 1)];
                    if (isTopOrBot || px < 4 || px >= width - 4)
                    {
                        borderTotal++;
                        if (alpha > 20) borderOpaque++;
                    }
                    if (alpha > 16)
                    {
                        if (px < x0) x0 = px;
                        if (px > x1) x1 = px;
                        if (y < y0) y0 = y;
                        if (y > y1) y1 = y;
                    }
                }

                var tmp = prev;
                prev = curr;
                curr = tmp;
            }

            stats.OpaqueBorderFraction = borderTotal > 0 ? (float)borderOpaque / borderTotal : 1f;
            stats.LongestAxisFill = x1 >= 0
                ? Math.Max(x1 - x0 + 1, y1 - y0 + 1) / (float)Math.Max(width, height)
                : 0f;
            return stats;
        }

        private static bool IsTieredArmorIconFileName(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            if (string.Equals(fileName, "eq_t4_escudo_lendario.png", StringComparison.OrdinalIgnoreCase))
                return false;
            if (!fileName.StartsWith("eq_t", StringComparison.OrdinalIgnoreCase) || fileName.Length < 6)
                return false;
            char tierDigit = fileName[4];
            if (tierDigit < '1' || tierDigit > '6' || fileName[5] != '_')
                return false;
            return fileName.IndexOf("_hv_", StringComparison.OrdinalIgnoreCase) >= 0
                || fileName.IndexOf("_md_", StringComparison.OrdinalIgnoreCase) >= 0
                || fileName.IndexOf("_lt_", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private static int CountInteriorAlphaHoles(byte[] rgba, int width, int height)
        {
            int total = width * height;
            if (total <= 0) return 0;

            bool[] exterior = new bool[total];
            int[] queue = new int[total];
            int head = 0;
            int tail = 0;

            for (int x = 0; x < width; x++)
            {
                int topIdx = x;
                if (!exterior[topIdx] && rgba[topIdx * 4 + 3] < 64)
                {
                    exterior[topIdx] = true;
                    queue[tail++] = topIdx;
                }

                int botIdx = (height - 1) * width + x;
                if (!exterior[botIdx] && rgba[botIdx * 4 + 3] < 64)
                {
                    exterior[botIdx] = true;
                    queue[tail++] = botIdx;
                }
            }

            for (int y = 0; y < height; y++)
            {
                int leftIdx = y * width;
                if (!exterior[leftIdx] && rgba[leftIdx * 4 + 3] < 64)
                {
                    exterior[leftIdx] = true;
                    queue[tail++] = leftIdx;
                }

                int rightIdx = y * width + (width - 1);
                if (!exterior[rightIdx] && rgba[rightIdx * 4 + 3] < 64)
                {
                    exterior[rightIdx] = true;
                    queue[tail++] = rightIdx;
                }
            }

            while (head < tail)
            {
                int cur = queue[head++];
                int cx = cur % width;
                int cy = cur / width;

                if (cx > 0)
                {
                    int next = cur - 1;
                    if (!exterior[next] && rgba[next * 4 + 3] < 64)
                    {
                        exterior[next] = true;
                        queue[tail++] = next;
                    }
                }
                if (cx + 1 < width)
                {
                    int next = cur + 1;
                    if (!exterior[next] && rgba[next * 4 + 3] < 64)
                    {
                        exterior[next] = true;
                        queue[tail++] = next;
                    }
                }
                if (cy > 0)
                {
                    int next = cur - width;
                    if (!exterior[next] && rgba[next * 4 + 3] < 64)
                    {
                        exterior[next] = true;
                        queue[tail++] = next;
                    }
                }
                if (cy + 1 < height)
                {
                    int next = cur + width;
                    if (!exterior[next] && rgba[next * 4 + 3] < 64)
                    {
                        exterior[next] = true;
                        queue[tail++] = next;
                    }
                }
            }

            int holes = 0;
            for (int i = 0; i < total; i++)
            {
                if (!exterior[i] && rgba[i * 4 + 3] < 64)
                    holes++;
            }
            return holes;
        }

        private static int CountBrightCutoutFringePixels(byte[] rgba, int width, int height)
        {
            int count = 0;
            for (int y = 0; y < height; y++)
            {
                int rowBase = y * width;
                for (int x = 0; x < width; x++)
                {
                    int idx = rowBase + x;
                    int off = idx * 4;
                    byte a = rgba[off + 3];
                    if (a < 11 || a > 219) continue;

                    int rgbSum = rgba[off] + rgba[off + 1] + rgba[off + 2];
                    if (rgbSum <= 195 * 3) continue;

                    bool touchesTransparent =
                        (x > 0 && rgba[(idx - 1) * 4 + 3] < 15) ||
                        (x + 1 < width && rgba[(idx + 1) * 4 + 3] < 15) ||
                        (y > 0 && rgba[(idx - width) * 4 + 3] < 15) ||
                        (y + 1 < height && rgba[(idx + width) * 4 + 3] < 15);

                    if (touchesTransparent)
                        count++;
                }
            }
            return count;
        }

        [Test]
        public void AllItemAndShipGearIcons_HaveTransparentAlpha_FullBleedFill_AndValidMeta()
        {
            string uiRoot = ResolveUiTexturesRoot();
            string itemsRoot = Path.Combine(uiRoot, "Items");
            string spaceRoot = Path.Combine(uiRoot, "SpaceCombat");

            Assert.IsTrue(Directory.Exists(itemsRoot), $"Diretório ausente: {itemsRoot}");
            Assert.IsTrue(Directory.Exists(spaceRoot), $"Diretório ausente: {spaceRoot}");

            var files = new List<string>(Directory.GetFiles(itemsRoot, "*.png", SearchOption.AllDirectories));
            foreach (string f in Directory.GetFiles(spaceRoot, "gear_ship_*.png", SearchOption.TopDirectoryOnly))
                files.Add(f);
            files.Sort(StringComparer.OrdinalIgnoreCase);

            Assert.GreaterOrEqual(files.Count, 499, $"Esperado >= 499 ícones de item + gear_ship, encontrado {files.Count}.");

            var errors = new List<string>();
            foreach (string path in files)
            {
                string rel = Path.GetRelativePath(uiRoot, path).Replace('\\', '/');
                var st = InspectPngAlpha(path);

                if (!st.HasAlphaChannel || st.OpaqueBorderFraction > 0.35f)
                    errors.Add($"{rel}: fundo opaco (colorType={st.ColorType}, opaqueBorder={st.OpaqueBorderFraction:P0})");
                else if (st.LongestAxisFill < 0.88f)
                    errors.Add($"{rel}: preenchimento baixo ({st.LongestAxisFill:P1} < 88%)");

                string metaPath = path + ".meta";
                if (!File.Exists(metaPath))
                    errors.Add($"{rel}: .meta ausente");
                else if (File.ReadAllText(metaPath).Contains("alphaIsTransparency: 0"))
                    errors.Add($"{rel}.meta: alphaIsTransparency: 0 (deve ser 1)");
            }

            Assert.IsEmpty(errors,
                $"Erros de 2D/transparência encontrados ({errors.Count}/{files.Count}):\n" + string.Join("\n", errors));
        }

        [Test]
        public void TieredArmors_HaveNoInteriorAlphaHoles_OrBrightCutoutFringe()
        {
            string uiRoot = ResolveUiTexturesRoot();
            string itemsRoot = Path.Combine(uiRoot, "Items");
            Assert.IsTrue(Directory.Exists(itemsRoot), $"Diretório ausente: {itemsRoot}");

            string fortalezaPath = Path.Combine(itemsRoot, "eq_t3_hv_fortaleza.png");
            Assert.IsTrue(File.Exists(fortalezaPath), $"Ícone obrigatório ausente: {fortalezaPath}");

            var armorFiles = new List<string>();
            foreach (string f in Directory.GetFiles(itemsRoot, "eq_t*.png", SearchOption.AllDirectories))
            {
                if (IsTieredArmorIconFileName(Path.GetFileName(f)))
                    armorFiles.Add(f);
            }
            armorFiles.Sort(StringComparer.OrdinalIgnoreCase);

            Assert.AreEqual(36, armorFiles.Count,
                $"Esperado 36 ícones de armadura tiered (eq_t1..eq_t6 _hv_/_md_/_lt_), encontrado {armorFiles.Count}.");

            var errors = new List<string>();
            bool fortalezaChecked = false;
            PngAlphaStats fortalezaStats = default(PngAlphaStats);

            foreach (string path in armorFiles)
            {
                string fileName = Path.GetFileName(path);
                string rel = Path.GetRelativePath(uiRoot, path).Replace('\\', '/');
                byte[] rgba;
                PngAlphaStats st = InspectPngAlpha(path, true, out rgba);

                if (st.ColorType != 6 || rgba == null || st.Width <= 0 || st.Height <= 0)
                {
                    errors.Add($"{rel}: esperado PNG RGBA colorType=6 (atual colorType={st.ColorType}, {st.Width}x{st.Height})");
                    continue;
                }

                var fileIssues = new List<string>();
                int holes = CountInteriorAlphaHoles(rgba, st.Width, st.Height);
                if (holes != 0)
                    fileIssues.Add($"{holes} buraco(s) interno(s) transparente(s) (alpha < 64) isolado(s) da borda");

                int brightFringe = CountBrightCutoutFringePixels(rgba, st.Width, st.Height);
                if (brightFringe > 2)
                    fileIssues.Add($"{brightFringe} pixel(is) de franja brilhante de recorte (alpha 11..219, avgRGB > 195 junto a alpha < 15; limite <= 2)");

                if (fileIssues.Count > 0)
                    errors.Add($"{rel}: " + string.Join("; ", fileIssues));

                if (string.Equals(fileName, "eq_t3_hv_fortaleza.png", StringComparison.OrdinalIgnoreCase))
                {
                    fortalezaChecked = true;
                    fortalezaStats = st;
                }
            }

            Assert.IsTrue(fortalezaChecked, "eq_t3_hv_fortaleza.png não foi incluído na varredura das 36 armaduras.");
            Assert.AreEqual(6, (int)fortalezaStats.ColorType,
                $"eq_t3_hv_fortaleza.png deve ser RGBA (colorType=6), atual={fortalezaStats.ColorType}.");
            Assert.LessOrEqual(fortalezaStats.OpaqueBorderFraction, 0.05f,
                $"eq_t3_hv_fortaleza.png: OpaqueBorderFraction ({fortalezaStats.OpaqueBorderFraction:P2}) deve ser <= 5%.");
            Assert.GreaterOrEqual(fortalezaStats.LongestAxisFill, 0.90f,
                $"eq_t3_hv_fortaleza.png: LongestAxisFill ({fortalezaStats.LongestAxisFill:P2}) deve ser >= 90%.");

            Assert.IsEmpty(errors,
                $"Falhas de recorte/alfa em armaduras tiered ({errors.Count}/36):\n" + string.Join("\n", errors));
        }
    }
}
