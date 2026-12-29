using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    public sealed class KharDunCavernWallSeamlessTests
    {
        private static readonly byte[] PngSignature = { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };

        private static string ResolveAssetsRoot()
        {
            string dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "Game", "Assets");
                if (Directory.Exists(candidate))
                    return candidate;

                string direct = Path.Combine(dir, "Assets");
                if (Directory.Exists(Path.Combine(direct, "Scripts", "Core")))
                    return direct;

                dir = Path.GetDirectoryName(dir);
            }

            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return string.Empty;
        }

        private static string ReadAssetText(params string[] relativeSegments)
        {
            string assetsRoot = ResolveAssetsRoot();
            string[] all = new string[relativeSegments.Length + 1];
            all[0] = assetsRoot;
            Array.Copy(relativeSegments, 0, all, 1, relativeSegments.Length);
            string fullPath = Path.Combine(all);
            Assert.IsTrue(File.Exists(fullPath), $"Arquivo ausente: {fullPath}");
            return File.ReadAllText(fullPath);
        }

        private static string StripComments(string source)
        {
            var sb = new StringBuilder(source.Length);
            int i = 0;
            int n = source.Length;

            while (i < n)
            {
                char c = source[i];
                char next = i + 1 < n ? source[i + 1] : '\0';

                if (c == '/' && next == '/')
                {
                    i += 2;
                    while (i < n && source[i] != '\n')
                        i++;
                    continue;
                }

                if (c == '/' && next == '*')
                {
                    sb.Append(' ');
                    i += 2;
                    while (i + 1 < n && !(source[i] == '*' && source[i + 1] == '/'))
                    {
                        if (source[i] == '\n') sb.Append('\n');
                        i++;
                    }
                    i += 2;
                    continue;
                }

                if ((c == '@' && next == '"') ||
                    ((c == '$' && next == '@' || c == '@' && next == '$') && i + 2 < n && source[i + 2] == '"'))
                {
                    int start = i;
                    i += (c == '@') && next == '"' ? 2 : 3;
                    sb.Append(source, start, i - start);
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '"')
                        {
                            if (i < n && source[i] == '"')
                            {
                                sb.Append('"');
                                i++;
                            }
                            else
                            {
                                break;
                            }
                        }
                    }
                    continue;
                }

                if (c == '"' || c == '\'')
                {
                    char quote = c;
                    sb.Append(c);
                    i++;
                    while (i < n)
                    {
                        char sc = source[i];
                        sb.Append(sc);
                        i++;
                        if (sc == '\\' && i < n)
                        {
                            sb.Append(source[i]);
                            i++;
                            continue;
                        }
                        if (sc == quote)
                            break;
                    }
                    continue;
                }

                sb.Append(c);
                i++;
            }

            return sb.ToString();
        }

        private static string ExtractMethodBody(string codeNoComments, string methodSignaturePattern)
        {
            Match m = Regex.Match(codeNoComments, methodSignaturePattern, RegexOptions.Singleline);
            Assert.IsTrue(m.Success, $"Metodo nao encontrado para o padrao: {methodSignaturePattern}");

            int braceStart = codeNoComments.IndexOf('{', m.Index);
            Assert.GreaterOrEqual(braceStart, 0, $"Corpo '{{' ausente para: {methodSignaturePattern}");

            return ExtractBraceBlock(codeNoComments, braceStart);
        }

        private static string ExtractBraceBlock(string codeNoComments, int openBraceIndex)
        {
            int depth = 0;
            int i = openBraceIndex;
            int n = codeNoComments.Length;
            while (i < n)
            {
                char ch = codeNoComments[i];
                if (ch == '"' || ch == '\'')
                {
                    char quote = ch;
                    i++;
                    while (i < n)
                    {
                        if (codeNoComments[i] == '\\')
                        {
                            i += 2;
                            continue;
                        }
                        if (codeNoComments[i] == quote)
                        {
                            i++;
                            break;
                        }
                        i++;
                    }
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return codeNoComments.Substring(openBraceIndex, i - openBraceIndex + 1);
                }
                i++;
            }

            Assert.Fail("Chave de fechamento '}' nao encontrada ao extrair bloco.");
            return string.Empty;
        }

        private static string ExtractEnclosingMethodBody(string codeNoComments, int targetIndex)
        {
            int depth = 0;
            int start = -1;
            for (int i = targetIndex; i >= 0; i--)
            {
                char ch = codeNoComments[i];
                if (ch == '}') depth++;
                else if (ch == '{')
                {
                    if (depth == 0)
                    {
                        int prefixStart = Math.Max(0, i - 240);
                        string prefix = codeNoComments.Substring(prefixStart, i - prefixStart);
                        if (Regex.IsMatch(prefix, @"\b(?:void|bool|int|float|string|Material|Mesh|IEnumerator|List|Renderer|GameObject)\b[^{};]*\)\s*$"))
                        {
                            start = i;
                            break;
                        }
                    }
                    else
                    {
                        depth--;
                    }
                }
            }

            Assert.GreaterOrEqual(start, 0, "Nao foi possivel localizar o metodo que envolve o trecho alvo.");
            return ExtractBraceBlock(codeNoComments, start);
        }

        private static uint ReadBigEndianUInt32(byte[] data, int offset)
        {
            return ((uint)data[offset] << 24) |
                   ((uint)data[offset + 1] << 16) |
                   ((uint)data[offset + 2] << 8) |
                   data[offset + 3];
        }

        private static float ParseInvariantFloat(string value)
        {
            return float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
        }

        [Test]
        public void CavernWallAaaShader_Exists_IsSrpBatcherSafe_AndHasTriplanarAndOwnDepthPasses()
        {
            string raw = ReadAssetText("Resources", "Shaders", "Environment", "PD_KharDunCavernWallAAA.shader");
            string shader = StripComments(raw);

            Assert.IsTrue(
                Regex.IsMatch(shader, @"Shader\s+""PlanetDiscover/KharDun/CavernWallAAA"""),
                "PD_KharDunCavernWallAAA.shader deve declarar Shader \"PlanetDiscover/KharDun/CavernWallAAA\".");

            Assert.IsTrue(
                Regex.IsMatch(shader, @"CBUFFER_START\s*\(\s*UnityPerMaterial\s*\)"),
                "PD_KharDunCavernWallAAA.shader deve declarar CBUFFER_START(UnityPerMaterial) para SRP Batcher.");

            Assert.IsFalse(
                Regex.IsMatch(shader, @"\bUsePass\b"),
                "PD_KharDunCavernWallAAA.shader nao deve usar UsePass (passes proprios garantem SRP Batcher).");

            Assert.IsTrue(Regex.IsMatch(shader, @"\bForwardLit\b"),
                "PD_KharDunCavernWallAAA.shader deve declarar o pass ForwardLit.");
            Assert.IsTrue(Regex.IsMatch(shader, @"\bShadowCaster\b"),
                "PD_KharDunCavernWallAAA.shader deve declarar o pass ShadowCaster.");
            Assert.IsTrue(Regex.IsMatch(shader, @"\bDepthOnly\b"),
                "PD_KharDunCavernWallAAA.shader deve declarar o pass DepthOnly.");
            Assert.IsTrue(Regex.IsMatch(shader, @"\bDepthNormals\b"),
                "PD_KharDunCavernWallAAA.shader deve declarar o pass DepthNormals.");

            Assert.IsTrue(Regex.IsMatch(shader, @"\bpositionWS\b", RegexOptions.IgnoreCase),
                "PD_KharDunCavernWallAAA.shader deve usar positionWS para triplanar em world-space.");
            Assert.IsTrue(Regex.IsMatch(shader, @"\bnormalWS\b", RegexOptions.IgnoreCase),
                "PD_KharDunCavernWallAAA.shader deve usar normalWS para pesos triplanares em world-space.");

            Assert.IsTrue(Regex.IsMatch(shader, @"\b_AmbientFloorColor\b"),
                "PD_KharDunCavernWallAAA.shader deve expor _AmbientFloorColor.");
            Assert.IsTrue(Regex.IsMatch(shader, @"\b_FloorAOStrength\b"),
                "PD_KharDunCavernWallAAA.shader deve expor _FloorAOStrength.");
        }

        [Test]
        public void WallStrataPbrTextures_ExistWithNonZeroSize_AndValidPngSignature()
        {
            string assetsRoot = ResolveAssetsRoot();
            string[] fileNames =
            {
                "khardun_cavern_wall_strata_albedo.png",
                "khardun_cavern_wall_strata_normal.png",
                "khardun_cavern_wall_strata_emissive.png"
            };

            for (int i = 0; i < fileNames.Length; i++)
            {
                string fileName = fileNames[i];
                string texPath = Path.Combine(assetsRoot, "Resources", "Textures", "KharDun", fileName);
                string metaPath = texPath + ".meta";

                Assert.IsTrue(File.Exists(texPath), $"Textura ausente: {texPath}");
                Assert.IsTrue(File.Exists(metaPath), $"Meta ausente: {metaPath}");

                var texInfo = new FileInfo(texPath);
                var metaInfo = new FileInfo(metaPath);
                Assert.Greater(texInfo.Length, 0L, $"Textura vazia: {fileName}");
                Assert.Greater(metaInfo.Length, 0L, $"Meta vazio: {fileName}.meta");

                byte[] header = new byte[24];
                using (var fs = File.OpenRead(texPath))
                {
                    int read = fs.Read(header, 0, header.Length);
                    Assert.AreEqual(24, read, $"Cabecalho PNG truncado em {fileName}.");
                }

                for (int b = 0; b < PngSignature.Length; b++)
                    Assert.AreEqual(PngSignature[b], header[b], $"Assinatura PNG invalida em {fileName} (byte {b}).");

                string chunkType = Encoding.ASCII.GetString(header, 12, 4);
                Assert.AreEqual("IHDR", chunkType, $"Chunk IHDR ausente em {fileName}.");

                uint width = ReadBigEndianUInt32(header, 16);
                uint height = ReadBigEndianUInt32(header, 20);
                Assert.GreaterOrEqual(width, 512u, $"Largura insuficiente em {fileName}: {width}px.");
                Assert.GreaterOrEqual(height, 512u, $"Altura insuficiente em {fileName}: {height}px.");
            }
        }

        [Test]
        public void EnclosureController_EmitsChunkBoundaryCaps_PerVertexUvs_AndSmoothNormals()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunCavernEnclosureController.cs"));

            Assert.IsTrue(Regex.IsMatch(code, @"\bx\s*==\s*x0\b"),
                "BuildCliffChunkMesh deve emitir tampa de borda do chunk para x == x0.");
            Assert.IsTrue(Regex.IsMatch(code, @"\bx\s*==\s*x1\b"),
                "BuildCliffChunkMesh deve emitir tampa de borda do chunk para x == x1.");
            Assert.IsTrue(Regex.IsMatch(code, @"\by\s*==\s*y0\b"),
                "BuildCliffChunkMesh deve emitir tampa de borda do chunk para y == y0.");
            Assert.IsTrue(Regex.IsMatch(code, @"\by\s*==\s*y1\b"),
                "BuildCliffChunkMesh deve emitir tampa de borda do chunk para y == y1.");

            string addQuadBody = ExtractMethodBody(code, @"\bvoid\s+AddQuad\s*\([^)]*bool\s+isHorizontal\s*\)\s*\{");
            Assert.IsFalse(
                Regex.IsMatch(addQuadBody, @"float\s+u0\s*=\s*\(\s*v0\.x\s*\+\s*v0\.z\s*\)\s*\*\s*uvScale\s*;"),
                "AddQuad nao deve mais calcular u0 apenas a partir de v0.");
            Assert.IsFalse(
                Regex.IsMatch(addQuadBody, @"float\s+u1\s*=\s*\(\s*v3\.x\s*\+\s*v3\.z\s*\)\s*\*\s*uvScale\s*;"),
                "AddQuad nao deve mais calcular u1 apenas a partir de v3.");
            Assert.IsFalse(
                Regex.IsMatch(addQuadBody, @"new\s+Vector2\s*\(\s*u0\s*,\s*v1\.y"),
                "AddQuad nao deve reutilizar u0 de v0 para o vertice v1.");
            Assert.IsFalse(
                Regex.IsMatch(addQuadBody, @"new\s+Vector2\s*\(\s*u1\s*,\s*v2\.y"),
                "AddQuad nao deve reutilizar u1 de v3 para o vertice v2.");

            Match elseMatch = Regex.Match(addQuadBody, @"\belse\b\s*\{");
            Assert.IsTrue(elseMatch.Success, "AddQuad deve conter ramo vertical 'else' para calculo de UV por vertice.");
            string verticalUvBlock = ExtractBraceBlock(addQuadBody, addQuadBody.IndexOf('{', elseMatch.Index));
            Assert.IsTrue(Regex.IsMatch(verticalUvBlock, @"\bv0\.(?:x|z)\b|\(\s*v0\b"),
                "Calculo vertical de UV em AddQuad deve considerar o proprio vertice v0.");
            Assert.IsTrue(Regex.IsMatch(verticalUvBlock, @"\bv1\.(?:x|z)\b|\(\s*v1\b"),
                "Calculo vertical de UV em AddQuad deve considerar o proprio vertice v1.");
            Assert.IsTrue(Regex.IsMatch(verticalUvBlock, @"\bv2\.(?:x|z)\b|\(\s*v2\b"),
                "Calculo vertical de UV em AddQuad deve considerar o proprio vertice v2.");
            Assert.IsTrue(Regex.IsMatch(verticalUvBlock, @"\bv3\.(?:x|z)\b|\(\s*v3\b"),
                "Calculo vertical de UV em AddQuad deve considerar o proprio vertice v3.");

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bSmoothSharedPositionNormals\b") ||
                (Regex.IsMatch(code, @"\bRecalculateNormals\s*\(") &&
                 Regex.IsMatch(code, @"RoundToInt|Quantize|shared\w*normal", RegexOptions.IgnoreCase)),
                "KharDunCavernEnclosureController.cs deve suavizar normais de vertices compartilhados (SmoothSharedPositionNormals).");

            Assert.IsTrue(
                Regex.IsMatch(code, @"PlanetDiscover/KharDun/CavernWallAAA|PD_KharDunCavernWallAAA"),
                "CreateCavernCliffMaterial deve carregar o shader CavernWallAAA.");

            Match westCall = Regex.Match(code, @"CreateTiledWallSlab\s*\([^;]*""OuterCliff_West""[^;]*;");
            Match eastCall = Regex.Match(code, @"CreateTiledWallSlab\s*\([^;]*""OuterCliff_East""[^;]*;");
            Assert.IsTrue(westCall.Success, "Chamada CreateTiledWallSlab para OuterCliff_West nao encontrada.");
            Assert.IsTrue(eastCall.Success, "Chamada CreateTiledWallSlab para OuterCliff_East nao encontrada.");

            string overlapPattern = @"mapH\s*\+\s*pad\s*\*\s*2(?:\.0+)?f?\s*\+\s*thick\s*\*\s*2(?:\.0+)?f?";
            Assert.IsTrue(Regex.IsMatch(westCall.Value, overlapPattern),
                "OuterCliff_West deve sobrepor os cantos com mapH + pad * 2f + thick * 2f.");
            Assert.IsTrue(Regex.IsMatch(eastCall.Value, overlapPattern),
                "OuterCliff_East deve sobrepor os cantos com mapH + pad * 2f + thick * 2f.");
        }

        [Test]
        public void EnclosureController_TightensOccluderFader_AndHidesBrokenCenarioBLegacyWallRenderers()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunCavernEnclosureController.cs"));

            string registerBody = ExtractMethodBody(code, @"\bvoid\s+RegisterWithOccluderFader\s*\([^)]*\)\s*\{");
            Assert.IsFalse(
                Regex.IsMatch(registerBody, @"Mathf\.Max\s*\(\s*fader\.CastRadius\s*,"),
                "RegisterWithOccluderFader nao deve inflar fader.CastRadius com Mathf.Max.");

            var castRadii = new List<float>();
            foreach (Match m in Regex.Matches(registerBody, @"fader\.CastRadius\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;"))
                castRadii.Add(ParseInvariantFloat(m.Groups[1].Value));
            foreach (Match m in Regex.Matches(registerBody, @"Mathf\.Min\s*\(\s*fader\.CastRadius\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)"))
                castRadii.Add(ParseInvariantFloat(m.Groups[1].Value));

            Assert.Greater(castRadii.Count, 0, "RegisterWithOccluderFader deve ajustar fader.CastRadius explicitamente.");
            for (int i = 0; i < castRadii.Count; i++)
            {
                Assert.LessOrEqual(castRadii[i], 0.45f,
                    $"fader.CastRadius em RegisterWithOccluderFader deve ser <= 0.45f (encontrado {castRadii[i]}f).");
            }

            Match cavBMatch = Regex.Match(code, @"CavB_CavernWall");
            Assert.IsTrue(cavBMatch.Success,
                "KharDunCavernEnclosureController.cs deve tratar os renderers legados CavB_CavernWall no Cenario B.");
            Assert.IsTrue(Regex.IsMatch(code, @"Edge_cave_wall"),
                "KharDunCavernEnclosureController.cs deve tratar os renderers legados Edge_cave_wall no Cenario B.");

            string legacyBody = ExtractEnclosingMethodBody(code, cavBMatch.Index);
            Assert.IsTrue(Regex.IsMatch(legacyBody, @"Edge_cave_wall"),
                "O mesmo fluxo de limpeza do Cenario B deve tratar CavB_CavernWall e Edge_cave_wall.");
            Assert.IsTrue(Regex.IsMatch(legacyBody, @"\b(?:Mesh)?Renderer\b"),
                "Limpeza do Cenario B deve atuar sobre MeshRenderer/Renderer.");
            Assert.IsTrue(Regex.IsMatch(legacyBody, @"\.enabled\s*=\s*false\b"),
                "Limpeza do Cenario B deve desabilitar renderers via enabled = false.");
            Assert.IsFalse(
                Regex.IsMatch(legacyBody, @"\bDestroy(?:Immediate)?\s*\([^)]*(?:[Cc]ol|CavB_CavernWall|Edge_cave_wall|wall|Wall)"),
                "Limpeza do Cenario B nao deve destruir colliders nem GameObjects das paredes legadas.");
        }

        [Test]
        public void EdgeOccluderFader_PullsRayBackFromHeroShoulder_AndKeepsLayer2()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunEdgeOccluderFader.cs"));

            Assert.IsTrue(
                Regex.IsMatch(code, @"\bconst\s+int\s+OccluderLayer\s*=\s*2\s*;"),
                "KharDunEdgeOccluderFader deve manter OccluderLayer = 2 (Ignore Raycast).");

            Match radiusMatch = Regex.Match(code, @"\bpublic\s+float\s+CastRadius\s*=\s*(\d+(?:\.\d+)?)\s*f?\s*;");
            Assert.IsTrue(radiusMatch.Success, "Campo public float CastRadius nao encontrado em KharDunEdgeOccluderFader.");
            float castRadius = ParseInvariantFloat(radiusMatch.Groups[1].Value);
            Assert.Greater(castRadius, 0f, "CastRadius deve ser positivo.");
            Assert.LessOrEqual(castRadius, 0.42f, $"CastRadius deve ser <= 0.42f (encontrado {castRadius}f).");

            string collectBody = ExtractMethodBody(code, @"\bvoid\s+CollectOccluders\s*\([^)]*\)\s*\{");
            Match pullbackMatch = Regex.Match(collectBody, @"\bdist\s*-\s*(\d+(?:\.\d+)?)\s*f?");
            Assert.IsTrue(pullbackMatch.Success,
                "CollectOccluders deve recuar o comprimento do raio (dist - X) a partir do ombro do heroi.");
            float pullback = ParseInvariantFloat(pullbackMatch.Groups[1].Value);
            Assert.GreaterOrEqual(pullback, 1.0f,
                $"Recuo do raio em CollectOccluders deve ser >= 1.0f (encontrado {pullback}f).");
        }

        [Test]
        public void CenarioCExpansionBuilder_NormalizesMetallicWallStoneMaterials()
        {
            string code = StripComments(ReadAssetText("Scripts", "Presentation", "Environment", "KharDunCenarioCExpansionBuilder.cs"));

            Assert.IsTrue(Regex.IsMatch(code, @"cav_wall_(?:straight|corner)_4m"),
                "KharDunCenarioCExpansionBuilder.cs deve referenciar modulos cav_wall_{straight,corner}_4m.");

            Match disableKeywordMatch = Regex.Match(code, @"\bDisableKeyword\s*\(\s*""_METALLICSPECGLOSSMAP""\s*\)");
            Assert.IsTrue(disableKeywordMatch.Success,
                "KharDunCenarioCExpansionBuilder.cs deve desabilitar _METALLICSPECGLOSSMAP ao normalizar materiais de pedra de parede.");

            string normalizeBody = ExtractEnclosingMethodBody(code, disableKeywordMatch.Index);
            Assert.IsTrue(Regex.IsMatch(normalizeBody, @"""_Metallic"""),
                "Helper de normalizacao de pedra deve ajustar _Metallic.");
            Assert.IsTrue(Regex.IsMatch(normalizeBody, @"""_Smoothness"""),
                "Helper de normalizacao de pedra deve ajustar _Smoothness.");

            foreach (Match m in Regex.Matches(normalizeBody, @"""_Metallic""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)"))
            {
                float metallic = ParseInvariantFloat(m.Groups[1].Value);
                Assert.LessOrEqual(metallic, 0.15f,
                    $"_Metallic normalizado para pedra de caverna deve ser <= 0.15f (encontrado {metallic}f).");
            }

            foreach (Match m in Regex.Matches(normalizeBody, @"""_Smoothness""\s*,\s*(\d+(?:\.\d+)?)\s*f?\s*\)"))
            {
                float smoothness = ParseInvariantFloat(m.Groups[1].Value);
                Assert.LessOrEqual(smoothness, 0.45f,
                    $"_Smoothness normalizado para pedra de caverna deve ser <= 0.45f (encontrado {smoothness}f).");
            }

            Assert.IsTrue(
                Regex.IsMatch(code, @"Normalize\w*(?:Cavern|Wall|Stone|Material)\w*\s*\("),
                "KharDunCenarioCExpansionBuilder.cs deve definir e invocar helper de normalizacao de material de parede.");
        }
    }
}
