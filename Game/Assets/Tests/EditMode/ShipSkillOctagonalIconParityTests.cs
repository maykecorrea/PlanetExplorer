using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using PlanetDiscover.Core.Cosmos;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Pure-Core EditMode parity guard verifying all 7 mothership flight skills share the
    /// crisp transparent octagonal gem icons (skill_space_*_oct.png) across Core loadout data,
    /// Resources assets/.meta, ShipEquipmentModal (C# + USS), and SpaceFlightHudOverlay
    /// (both wing dock slots and hover tooltip), without regressing the 53 square icons in
    /// ShipUniqueSkillCatalog.
    /// </summary>
    public sealed class ShipSkillOctagonalIconParityTests
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static readonly Dictionary<MothershipSkillId, string> ExpectedOctagonalPaths =
            new Dictionary<MothershipSkillId, string>
            {
                { MothershipSkillId.LaserTwin, "Textures/UI/SpaceCombat/skill_space_laser_twin_oct" },
                { MothershipSkillId.MissileSalvo, "Textures/UI/SpaceCombat/skill_space_missile_salvo_oct" },
                { MothershipSkillId.ForceFieldOvercharge, "Textures/UI/SpaceCombat/skill_space_force_field_oct" },
                { MothershipSkillId.WarpSurge, "Textures/UI/SpaceCombat/skill_space_warp_surge_oct" },
                { MothershipSkillId.RegenAiPulse, "Textures/UI/SpaceCombat/skill_space_regen_ai_oct" },
                { MothershipSkillId.QuantumWarp, "Textures/UI/SpaceCombat/skill_space_quantum_warp_oct" },
                { MothershipSkillId.CosmicMine, "Textures/UI/SpaceCombat/skill_space_cosmic_mine_oct" }
            };

        private static readonly string[] ExpectedShipUniqueLegacyNonOctIcons =
        {
            "skill_space_warp_surge",
            "skill_space_laser_twin",
            "skill_space_missile_salvo",
            "skill_space_force_field",
            "skill_space_regen_ai",
            "skill_space_cosmic_mine"
        };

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

        private static string ReadRepoAssetFile(params string[] relativeParts)
        {
            string path = ResolveGameAssetsRoot();
            for (int i = 0; i < relativeParts.Length; i++)
                path = Path.Combine(path, relativeParts[i]);
            Assert.IsTrue(File.Exists(path), $"Arquivo obrigatorio nao encontrado: {path}");
            return File.ReadAllText(path);
        }

        private static int ReadBigEndianInt32(byte[] data, int offset)
        {
            return (data[offset] << 24)
                | (data[offset + 1] << 16)
                | (data[offset + 2] << 8)
                | data[offset + 3];
        }

        private static void ReadPngIhdr(string pngPath, out int width, out int height, out byte bitDepth, out byte colorType)
        {
            byte[] header = new byte[33];
            using (var fs = new FileStream(pngPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                Assert.GreaterOrEqual(fs.Length, 33L, $"PNG truncado (<33 bytes): {pngPath}");
                int read = fs.Read(header, 0, 33);
                Assert.AreEqual(33, read, $"Falha ao ler cabecalho PNG: {pngPath}");
            }

            for (int i = 0; i < PngSignature.Length; i++)
            {
                Assert.AreEqual(PngSignature[i], header[i], $"Assinatura PNG invalida no byte {i}: {pngPath}");
            }

            int ihdrLen = ReadBigEndianInt32(header, 8);
            Assert.AreEqual(13, ihdrLen, $"Tamanho do chunk IHDR invalido em: {pngPath}");
            string chunkType = Encoding.ASCII.GetString(header, 12, 4);
            Assert.AreEqual("IHDR", chunkType, $"Primeiro chunk nao e IHDR em: {pngPath}");

            width = ReadBigEndianInt32(header, 16);
            height = ReadBigEndianInt32(header, 20);
            bitDepth = header[24];
            colorType = header[25];
        }

        private static string StripCSharpComments(string src)
        {
            var sb = new StringBuilder(src.Length);
            int i = 0;
            int n = src.Length;
            while (i < n)
            {
                char c = src[i];
                if (c == '/' && i + 1 < n && src[i + 1] == '/')
                {
                    i += 2;
                    while (i < n && src[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < n && src[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < n && !(src[i] == '*' && src[i + 1] == '/'))
                    {
                        if (src[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }
                if (c == '\'')
                {
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        sb.Append(src[i]);
                        if (src[i] == '\\' && i + 1 < n)
                        {
                            i++;
                            sb.Append(src[i]);
                            i++;
                            continue;
                        }
                        if (src[i] == '\'')
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }
                if (c == '"')
                {
                    bool isVerbatim = (i >= 1 && src[i - 1] == '@')
                        || (i >= 2 && src[i - 2] == '@' && src[i - 1] == '$');
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = src[i];
                        sb.Append(sc);
                        if (isVerbatim)
                        {
                            if (sc == '"' && i + 1 < n && src[i + 1] == '"')
                            {
                                sb.Append('"');
                                i += 2;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        else
                        {
                            if (sc == '\\' && i + 1 < n)
                            {
                                i++;
                                sb.Append(src[i]);
                                i++;
                                continue;
                            }
                            if (sc == '"')
                            {
                                i++;
                                break;
                            }
                        }
                        i++;
                    }
                    continue;
                }
                sb.Append(c);
                i++;
            }
            return sb.ToString();
        }

        private static string StripCssComments(string css)
        {
            return Regex.Replace(css, @"/\*[\s\S]*?\*/", string.Empty);
        }

        private static List<string> ExtractCssRuleBodies(string cssNoComments, string targetSelector)
        {
            var bodies = new List<string>();
            int idx = 0;
            int n = cssNoComments.Length;
            while (idx < n)
            {
                int open = cssNoComments.IndexOf('{', idx);
                if (open < 0) break;
                string selectorText = cssNoComments.Substring(idx, open - idx).Trim();
                int depth = 1;
                int close = open + 1;
                while (close < n && depth > 0)
                {
                    if (cssNoComments[close] == '{') depth++;
                    else if (cssNoComments[close] == '}') depth--;
                    close++;
                }
                Assert.AreEqual(0, depth, $"Chave nao fechada no USS proximo a seletor: {selectorText}");
                string body = cssNoComments.Substring(open + 1, close - open - 2);
                string[] selectors = selectorText.Split(',');
                for (int s = 0; s < selectors.Length; s++)
                {
                    string normalized = Regex.Replace(selectors[s].Trim(), @"\s+", " ");
                    if (string.Equals(normalized, targetSelector, StringComparison.Ordinal))
                        bodies.Add(body);
                }
                idx = close;
            }
            return bodies;
        }

        [Test]
        public void MothershipLoadout_All7Skills_PointToExactOctagonalIconPaths()
        {
            var skills = MothershipLoadoutSystem.GetAllSkills();
            Assert.IsNotNull(skills);
            Assert.AreEqual(7, skills.Count, "MothershipLoadoutSystem.GetAllSkills() deve retornar exatamente 7 skills.");

            var seen = new HashSet<MothershipSkillId>();
            for (int i = 0; i < skills.Count; i++)
            {
                var def = skills[i];
                Assert.IsNotNull(def, $"Definicao nula no indice {i}.");
                Assert.IsTrue(seen.Add(def.Id), $"Skill duplicada em GetAllSkills(): {def.Id}");
                Assert.IsTrue(ExpectedOctagonalPaths.TryGetValue(def.Id, out string expectedPath),
                    $"Skill inesperada em GetAllSkills(): {def.Id}");
                Assert.AreEqual(expectedPath, def.IconResourcePath,
                    $"Skill {def.Id} deve apontar para o icone octogonal exato de modo voo.");
            }

            Assert.AreEqual(ExpectedOctagonalPaths.Count, seen.Count,
                "Todas as 7 skills de combate espacial devem estar cobertas.");
        }

        [Test]
        public void OctagonalSkillIcons_All7PngsAndMetas_ExistWithValidHeadersAndAlphaTransparency()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var guids = new HashSet<string>(StringComparer.Ordinal);
            var guidRegex = new Regex(@"(?m)^guid:\s*([0-9a-f]{32})\s*$");
            var alphaRegex = new Regex(@"(?m)^\s*alphaIsTransparency:\s*1\s*$");

            foreach (var kv in ExpectedOctagonalPaths)
            {
                string relPng = kv.Value.Replace('/', Path.DirectorySeparatorChar) + ".png";
                string fullPng = Path.Combine(assetsRoot, "Resources", relPng);
                string fullMeta = fullPng + ".meta";

                Assert.IsTrue(File.Exists(fullPng), $"PNG octogonal ausente para {kv.Key}: {fullPng}");
                Assert.IsTrue(File.Exists(fullMeta), $"Arquivo .meta ausente para {kv.Key}: {fullMeta}");

                ReadPngIhdr(fullPng, out int width, out int height, out byte bitDepth, out byte colorType);
                Assert.GreaterOrEqual(width, 64, $"Largura invalida ({width}) em {relPng}");
                Assert.GreaterOrEqual(height, 64, $"Altura invalida ({height}) em {relPng}");
                Assert.AreEqual((byte)8, bitDepth, $"Bit depth inesperado ({bitDepth}) em {relPng}");
                Assert.AreEqual((byte)6, colorType, $"PNG octogonal precisa ser RGBA (colorType 6) em {relPng}");

                string metaText = File.ReadAllText(fullMeta);
                Assert.IsTrue(alphaRegex.IsMatch(metaText),
                    $"Meta de {relPng} deve conter alphaIsTransparency: 1.");

                Match gm = guidRegex.Match(metaText);
                Assert.IsTrue(gm.Success, $"Meta de {relPng} precisa de guid valido de 32 hex minusculos.");
                Assert.IsTrue(guids.Add(gm.Groups[1].Value),
                    $"GUID duplicado entre icones octogonais: {gm.Groups[1].Value}");
            }

            Assert.AreEqual(7, guids.Count);
        }

        [Test]
        public void ShipEquipmentModalView_UsesIconResourcePath_AndHasNoLegacyNonOctSkillSpaceLiterals()
        {
            string code = StripCSharpComments(ReadRepoAssetFile("Scripts", "Presentation", "UI", "ShipEquipmentModalView.cs"));

            MatchCollection loadCalls = Regex.Matches(code, @"LoadIcon\s*\(\s*\w+\.IconResourcePath\s*\)");
            Assert.GreaterOrEqual(loadCalls.Count, 2,
                "ShipEquipmentModalView.cs deve carregar IconResourcePath tanto nos cards da matriz quanto no inspetor.");

            MatchCollection skillLiterals = Regex.Matches(code, @"skill_space_[a-z0-9_]+");
            foreach (Match m in skillLiterals)
            {
                StringAssert.EndsWith("_oct", m.Value,
                    $"ShipEquipmentModalView.cs nao deve conter literal legado non-_oct: {m.Value}");
            }

            Match skImgMatch = Regex.Match(code, @"var\s+skImg\s*=\s*new\s+Image\s*\{[^}]*\}");
            Assert.IsTrue(skImgMatch.Success, "ShipEquipmentModalView.cs deve instanciar skImg nos cards de skill.");
            StringAssert.Contains("ScaleMode.ScaleToFit", skImgMatch.Value,
                "skImg nos cards de skill deve usar ScaleMode.ScaleToFit para preservar o octogono.");
            StringAssert.DoesNotContain("ScaleAndCrop", skImgMatch.Value,
                "skImg nao deve usar ScaleAndCrop (corta as quinas do octogono).");

            Match selImgMatch = Regex.Match(code, @"var\s+selImg\s*=\s*new\s+Image\s*\{[^}]*\}");
            Assert.IsTrue(selImgMatch.Success, "ShipEquipmentModalView.cs deve instanciar selImg no inspetor de skill.");
            StringAssert.Contains("ScaleMode.ScaleToFit", selImgMatch.Value,
                "selImg no inspetor de skill deve usar ScaleMode.ScaleToFit para preservar o octogono.");
            StringAssert.DoesNotContain("ScaleAndCrop", selImgMatch.Value,
                "selImg nao deve usar ScaleAndCrop (corta as quinas do octogono).");
        }

        [Test]
        public void SpaceFlightHudOverlay_ResolvesOctagonalIconsForWingSlotsAndTooltip_WithScaleToFit()
        {
            string code = StripCSharpComments(ReadRepoAssetFile("Scripts", "Presentation", "UI", "SpaceFlightHudOverlay.cs"));

            Match resolverMatch = Regex.Match(code,
                @"public\s+static\s+string\s+ResolveOctagonalSkillIconPath\s*\(\s*MothershipSkillId\s+\w+\s*\)\s*\{[\s\S]*?\n\s{8}\}");
            Assert.IsTrue(resolverMatch.Success,
                "SpaceFlightHudOverlay.cs precisa manter ResolveOctagonalSkillIconPath(MothershipSkillId).");
            string resolverBody = resolverMatch.Value;
            foreach (var kv in ExpectedOctagonalPaths)
            {
                string casePattern = $@"case\s+MothershipSkillId\.{kv.Key}\s*:\s*return\s+""{Regex.Escape(kv.Value)}""\s*;";
                Assert.IsTrue(Regex.IsMatch(resolverBody, casePattern),
                    $"ResolveOctagonalSkillIconPath deve mapear {kv.Key} para '{kv.Value}'.");
            }

            Assert.IsTrue(Regex.IsMatch(code,
                @"_tooltipIconImg\.image\s*=\s*LoadSpaceArt\s*\(\s*ResolveOctagonalSkillIconPath\s*\(\s*\w+\.Id\s*\)\s*\)"),
                "Tooltip de skill (_tooltipIconImg.image) deve usar LoadSpaceArt(ResolveOctagonalSkillIconPath(...)).");

            Assert.IsTrue(Regex.IsMatch(code,
                @"name\s*=\s*""SpaceSkillArt_""\s*\+\s*\w+\.Id[\s\S]{0,220}ResolveOctagonalSkillIconPath\s*\(\s*\w+\.Id\s*\)[\s\S]{0,160}ScaleMode\.ScaleToFit"),
                "Slots da asa (SpaceSkillArt_*) devem resolver icone via ResolveOctagonalSkillIconPath com ScaleMode.ScaleToFit.");

            Match tooltipInitMatch = Regex.Match(code, @"_tooltipIconImg\s*=\s*new\s+Image\s*\{[^}]*\}");
            Assert.IsTrue(tooltipInitMatch.Success,
                "SpaceFlightHudOverlay.cs deve inicializar _tooltipIconImg.");
            StringAssert.Contains("ScaleMode.ScaleToFit", tooltipInitMatch.Value,
                "_tooltipIconImg deve usar ScaleMode.ScaleToFit para nao cortar o octogono.");
            StringAssert.DoesNotContain("ScaleAndCrop", tooltipInitMatch.Value,
                "_tooltipIconImg nao deve usar ScaleAndCrop.");

            int tipStart = tooltipInitMatch.Index;
            int tipLen = Math.Min(900, code.Length - tipStart);
            string tooltipSetup = code.Substring(tipStart, tipLen);
            Assert.IsTrue(Regex.IsMatch(tooltipSetup, @"borderTopWidth\s*=\s*0f?\s*;"),
                "_tooltipIconImg deve remover borda superior quadrada (borderTopWidth = 0).");
            Assert.IsTrue(Regex.IsMatch(tooltipSetup, @"borderBottomWidth\s*=\s*0f?\s*;"),
                "_tooltipIconImg deve remover borda inferior quadrada (borderBottomWidth = 0).");
            Assert.IsTrue(Regex.IsMatch(tooltipSetup, @"borderLeftWidth\s*=\s*0f?\s*;"),
                "_tooltipIconImg deve remover borda esquerda quadrada (borderLeftWidth = 0).");
            Assert.IsTrue(Regex.IsMatch(tooltipSetup, @"borderRightWidth\s*=\s*0f?\s*;"),
                "_tooltipIconImg deve remover borda direita quadrada (borderRightWidth = 0).");
        }

        [Test]
        public void ShipEquipmentModalUss_RemovesSquareBorderAndDarkBoxOnSkillIconBoxes()
        {
            string css = StripCssComments(ReadRepoAssetFile("Resources", "UI", "ShipEquipmentModal.uss"));
            var transparentBgRegex = new Regex(@"background-color\s*:\s*(?:rgba\(\s*0\s*,\s*0\s*,\s*0\s*,\s*0(?:\.0+)?\s*\)|transparent)\s*;");
            var zeroBorderWidthRegex = new Regex(@"\bborder-width\s*:\s*0(?:px)?\s*;");

            string[] requiredSelectors =
            {
                ".shipmenu-backdrop .shipmenu-skill-icon-box",
                ".shipmenu-backdrop .shipmenu-skill-inspector-icon-box"
            };

            foreach (string selector in requiredSelectors)
            {
                var bodies = ExtractCssRuleBodies(css, selector);
                Assert.Greater(bodies.Count, 0, $"Seletor USS ausente: {selector}");
                string combined = string.Join("\n", bodies);
                Assert.IsTrue(zeroBorderWidthRegex.IsMatch(combined),
                    $"{selector} deve declarar 'border-width: 0;' para nao emoldurar o octogono com quadrado.");
                Assert.IsTrue(transparentBgRegex.IsMatch(combined),
                    $"{selector} deve usar fundo transparente para que o octogono flutue sem caixa escura.");
                StringAssert.DoesNotContain("rgba(4, 8, 20", combined,
                    $"{selector} nao deve manter caixa escura rgba(4, 8, 20, ...) atras do octogono.");
            }

            string[] modifierSelectors =
            {
                ".shipmenu-backdrop .shipmenu-skill-icon-box--weapon",
                ".shipmenu-backdrop .shipmenu-skill-icon-box--shield",
                ".shipmenu-backdrop .shipmenu-skill-icon-box--warp",
                ".shipmenu-backdrop .shipmenu-skill-icon-box--ai"
            };
            var transparentBorderColorRegex = new Regex(@"border-color\s*:\s*(?:rgba\(\s*0\s*,\s*0\s*,\s*0\s*,\s*0(?:\.0+)?\s*\)|transparent)\s*;");

            foreach (string selector in modifierSelectors)
            {
                var bodies = ExtractCssRuleBodies(css, selector);
                if (bodies.Count == 0) continue;
                string combined = string.Join("\n", bodies);
                Assert.IsTrue(zeroBorderWidthRegex.IsMatch(combined),
                    $"{selector} deve declarar 'border-width: 0;' para nao reativar borda quadrada.");
                Assert.IsTrue(transparentBorderColorRegex.IsMatch(combined),
                    $"{selector} deve usar border-color transparente.");
            }
        }

        [Test]
        public void ShipUniqueSkillCatalog_All53IconsRemainNonOctSquarePngs_ZeroRegression()
        {
            string assetsRoot = ResolveGameAssetsRoot();
            var ships = PlayableShipCatalog.GetAll();
            var uniquePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < ships.Count; i++)
            {
                var skills = ShipUniqueSkillCatalog.GetSkillsForShip(ships[i].ShipId);
                for (int s = 0; s < skills.Count; s++)
                {
                    string path = skills[s].IconResourcePath;
                    Assert.IsFalse(string.IsNullOrEmpty(path), $"IconResourcePath vazio em {skills[s].SkillId}");
                    Assert.IsFalse(path.EndsWith("_oct", StringComparison.OrdinalIgnoreCase),
                        $"ShipUniqueSkillCatalog nao deve trocar icone quadrado por _oct: {skills[s].SkillId} -> {path}");
                    Assert.IsTrue(uniquePaths.Add(path), $"Caminho de icone duplicado em ShipUniqueSkillCatalog: {path}");

                    string fullPng = Path.Combine(assetsRoot, "Resources", path.Replace('/', Path.DirectorySeparatorChar) + ".png");
                    string fullMeta = fullPng + ".meta";
                    Assert.IsTrue(File.Exists(fullPng), $"PNG ausente em ShipUniqueSkillCatalog: {path}");
                    Assert.IsTrue(File.Exists(fullMeta), $"Meta ausente em ShipUniqueSkillCatalog: {path}");

                    ReadPngIhdr(fullPng, out int w, out int h, out _, out _);
                    Assert.GreaterOrEqual(w, 256, $"Icone quadrado muito pequeno (<256px): {path} ({w}x{h})");
                    Assert.AreEqual(w, h, $"Icone de ShipUniqueSkillCatalog deve permanecer quadrado: {path} ({w}x{h})");
                }
            }

            Assert.AreEqual(53, uniquePaths.Count,
                "ShipUniqueSkillCatalog deve manter exatamente 53 icones unicos quadrados.");

            string catalogSrc = StripCSharpComments(ReadRepoAssetFile("Scripts", "Core", "Cosmos", "ShipUniqueSkillCatalog.cs"));
            StringAssert.DoesNotContain("_oct", catalogSrc,
                "ShipUniqueSkillCatalog.cs nao deve referenciar icones _oct.");
            foreach (string legacyKey in ExpectedShipUniqueLegacyNonOctIcons)
            {
                StringAssert.Contains($"\"{legacyKey}\"", catalogSrc,
                    $"ShipUniqueSkillCatalog.cs deve manter o icone legado quadrado '{legacyKey}' intacto.");
            }
        }
    }
}
