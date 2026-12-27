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
            byte[] raw;
            using (var ms = new MemoryStream(compressed, 2, compressed.Length - 2))
            using (var ds = new DeflateStream(ms, CompressionMode.Decompress))
            using (var outMs = new MemoryStream(height * (stride + 1)))
            {
                ds.CopyTo(outMs);
                raw = outMs.ToArray();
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
    }
}
