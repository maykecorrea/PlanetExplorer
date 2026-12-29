using System;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (Core EditMode) garantindo que o brilho da aura e das moedas SOB no chao
    /// permaneca suave e dourado-quente (sem estouro HDR branco), preservando a hierarquia de 5
    /// camadas, o silencio de SFX de drop e o shader compartilhado usado por SkillWorldVfx.
    /// </summary>
    public sealed class SobCoinGlowBalanceGuardTests
    {
        private const string WorldLootDropPath = "Game/Assets/Scripts/Presentation/World/WorldLootDrop3D.cs";
        private const string ItemMockFactoryPath = "Game/Assets/Scripts/Presentation/UI/Item3DMockFactory.cs";
        private const string SobAuraShaderPath = "Game/Assets/Resources/Shaders/VFX/VFX_SobCoinRadiantAura.shader";
        private const string SkillWorldVfxPath = "Game/Assets/Scripts/Presentation/SkillWorldVfx.cs";

        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")))
                        return dir.FullName;
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Nao foi possivel localizar a raiz do repositorio.");
            return null;
        }

        private static string Read(string relPath)
            => File.ReadAllText(Path.Combine(FindRepoRoot(), relPath));

        private static string StripCommentsPreservingStrings(string src)
        {
            return Regex.Replace(
                src,
                @"@""(?:""""|[^""])*""|""(?:\\.|[^""\\])*""|//[^\r\n]*|/\*[\s\S]*?\*/",
                match => match.Value.StartsWith("/", StringComparison.Ordinal) ? string.Empty : match.Value);
        }

        private static string ExtractMethodBody(string src, string signature)
        {
            int start = src.IndexOf(signature, StringComparison.Ordinal);
            Assert.Greater(start, -1, $"Assinatura nao encontrada: {signature}");
            int braceOpen = src.IndexOf('{', start);
            Assert.Greater(braceOpen, -1, $"Chave de abertura nao encontrada para: {signature}");

            int depth = 0;
            bool inString = false;
            bool inVerbatim = false;
            for (int i = braceOpen; i < src.Length; i++)
            {
                char ch = src[i];
                if (inString)
                {
                    if (inVerbatim)
                    {
                        if (ch == '"')
                        {
                            if (i + 1 < src.Length && src[i + 1] == '"') i++;
                            else { inString = false; inVerbatim = false; }
                        }
                    }
                    else if (ch == '\\')
                    {
                        i++;
                    }
                    else if (ch == '"')
                    {
                        inString = false;
                    }
                    continue;
                }

                if (ch == '"')
                {
                    inString = true;
                    inVerbatim = i > 0 && src[i - 1] == '@';
                    continue;
                }

                if (ch == '{') depth++;
                else if (ch == '}')
                {
                    depth--;
                    if (depth == 0)
                        return src.Substring(braceOpen, i - braceOpen + 1);
                }
            }

            Assert.Fail($"Chaves desbalanceadas para: {signature}");
            return string.Empty;
        }

        private static float ParseFloatConstant(string src, string constName)
        {
            string pattern = $@"\bpublic\s+const\s+float\s+{Regex.Escape(constName)}\s*=\s*(-?[0-9]+(?:\.[0-9]+)?)f?\s*;";
            Match m = Regex.Match(src, pattern);
            Assert.IsTrue(m.Success, $"Constante 'public const float {constName}' nao encontrada em WorldLootDrop3D.cs.");
            return float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
        }

        private static void AssertConstantRange(
            string fullSrc,
            string buildBody,
            string minName,
            string maxName,
            float upperBound)
        {
            float minVal = ParseFloatConstant(fullSrc, minName);
            float maxVal = ParseFloatConstant(fullSrc, maxName);

            Assert.Greater(minVal, 0f, $"{minName} deve ser maior que 0.");
            Assert.GreaterOrEqual(maxVal, minVal, $"{maxName} ({maxVal}) deve ser >= {minName} ({minVal}).");
            Assert.LessOrEqual(maxVal, upperBound, $"{maxName} ({maxVal}) excede o limite suave ({upperBound}).");
            StringAssert.Contains(minName, buildBody, $"BuildSobWhiteGoldAuraVfx deve usar {minName}.");
            StringAssert.Contains(maxName, buildBody, $"BuildSobWhiteGoldAuraVfx deve usar {maxName}.");
        }

        private static void AssertNonHdrColor(string fullSrc, string methodBody, string propFieldName, string shaderPropName)
        {
            string propDeclPattern = $@"\b{Regex.Escape(propFieldName)}\s*=\s*Shader\.PropertyToID\(\s*""{Regex.Escape(shaderPropName)}""\s*\)";
            Assert.IsTrue(
                Regex.IsMatch(fullSrc, propDeclPattern),
                $"Mapeamento {propFieldName} -> \"{shaderPropName}\" nao encontrado em WorldLootDrop3D.cs.");

            string setColorPattern =
                $@"mat\.SetColor\(\s*(?:{Regex.Escape(propFieldName)}|""{Regex.Escape(shaderPropName)}"")\s*,\s*new\s+Color\(\s*(-?[0-9]+(?:\.[0-9]+)?)f?\s*,\s*(-?[0-9]+(?:\.[0-9]+)?)f?\s*,\s*(-?[0-9]+(?:\.[0-9]+)?)f?(?:\s*,\s*-?[0-9]+(?:\.[0-9]+)?f?)?\s*\)\s*\)";
            Match m = Regex.Match(methodBody, setColorPattern);
            Assert.IsTrue(m.Success, $"SetColor para {shaderPropName} nao encontrado em CreateSobAuraMaterial.");

            float r = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
            float g = float.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            float b = float.Parse(m.Groups[3].Value, CultureInfo.InvariantCulture);

            Assert.GreaterOrEqual(r, 0f, $"{shaderPropName}.r nao pode ser negativo.");
            Assert.GreaterOrEqual(g, 0f, $"{shaderPropName}.g nao pode ser negativo.");
            Assert.GreaterOrEqual(b, 0f, $"{shaderPropName}.b nao pode ser negativo.");
            Assert.LessOrEqual(r, 1.0f, $"{shaderPropName}.r ({r}) nao deve estourar HDR acima de 1.0.");
            Assert.LessOrEqual(g, 1.0f, $"{shaderPropName}.g ({g}) nao deve estourar HDR acima de 1.0.");
            Assert.LessOrEqual(b, 1.0f, $"{shaderPropName}.b ({b}) nao deve estourar HDR acima de 1.0.");
        }

        [Test]
        public void SobAuraConstants_StaySoftAndNonBlinding()
        {
            string src = StripCommentsPreservingStrings(Read(WorldLootDropPath));
            string buildBody = ExtractMethodBody(src, "private void BuildSobWhiteGoldAuraVfx(");

            AssertConstantRange(src, buildBody, "SobAuraGroundIntensityMin", "SobAuraGroundIntensityMax", 0.45f);
            AssertConstantRange(src, buildBody, "SobAuraInnerIntensityMin", "SobAuraInnerIntensityMax", 0.35f);
            AssertConstantRange(src, buildBody, "SobAuraOuterIntensityMin", "SobAuraOuterIntensityMax", 0.25f);
            AssertConstantRange(src, buildBody, "SobAuraSparkIntensityMin", "SobAuraSparkIntensityMax", 0.55f);
            AssertConstantRange(src, buildBody, "SobAuraInnerHeightMin", "SobAuraInnerHeightMax", 0.90f);
            AssertConstantRange(src, buildBody, "SobAuraLightIntensityMin", "SobAuraLightIntensityMax", 0.60f);
            AssertConstantRange(src, buildBody, "SobAuraLightRangeMin", "SobAuraLightRangeMax", 2.40f);
        }

        [Test]
        public void SobAuraColorsAndGeometry_StayWithinWarmGoldNonHdrBounds()
        {
            string src = StripCommentsPreservingStrings(Read(WorldLootDropPath));
            string matBody = ExtractMethodBody(src, "private Material CreateSobAuraMaterial(");
            string buildBody = ExtractMethodBody(src, "private void BuildSobWhiteGoldAuraVfx(");

            AssertNonHdrColor(src, matBody, "PropCoreColor", "_CoreColor");
            AssertNonHdrColor(src, matBody, "PropGoldColor", "_GoldColor");
            AssertNonHdrColor(src, matBody, "PropRimColor", "_RimColor");

            string[] requiredChildren =
            {
                "SobAuraGroundHalo",
                "SobAuraInnerWhiteVeil",
                "SobAuraOuterGoldVeil",
                "SobAuraSparkleMotes",
                "LootGlowLight"
            };
            foreach (string childName in requiredChildren)
            {
                StringAssert.Contains(
                    $"\"{childName}\"",
                    buildBody,
                    $"BuildSobWhiteGoldAuraVfx deve preservar o objeto filho '{childName}'.");
            }

            StringAssert.Contains("HasSobRadiantAura", src, "WorldLootDrop3D deve preservar HasSobRadiantAura.");
            StringAssert.Contains("SobAuraShaderName", src, "WorldLootDrop3D deve preservar SobAuraShaderName.");

            string[] forbiddenSfxTokens =
            {
                "RaiseLootDrop",
                "RaisePickup",
                "UiSovereignsCoin",
                "PlaySfxGlobal",
                "PlaySfx("
            };
            foreach (string token in forbiddenSfxTokens)
            {
                StringAssert.DoesNotContain(
                    token,
                    src,
                    $"WorldLootDrop3D.cs nao deve conter '{token}'.");
            }
        }

        [Test]
        public void SobCoinMaterialEmission_IsTonedDown()
        {
            string src = StripCommentsPreservingStrings(Read(ItemMockFactoryPath));
            Match sigMatch = Regex.Match(
                src,
                @"public\s+static\s+GameObject\s+BuildSobCoinPileVisual\([^)]*out\s+List<Transform>\s+waveTransforms[^)]*\)");
            Assert.IsTrue(sigMatch.Success, "Assinatura de 5 parametros de BuildSobCoinPileVisual nao encontrada.");
            string buildBody = ExtractMethodBody(src, sigMatch.Value);

            MatchCollection emissionMatches = Regex.Matches(
                buildBody,
                @"\bemissionIntensity\s*:\s*(-?[0-9]+(?:\.[0-9]+)?)f?");
            Assert.GreaterOrEqual(
                emissionMatches.Count,
                2,
                "BuildSobCoinPileVisual deve conter ao menos 2 chamadas com emissionIntensity para sob_coin.");

            foreach (Match m in emissionMatches)
            {
                float emission = float.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                Assert.GreaterOrEqual(emission, 0f, "emissionIntensity de sob_coin nao pode ser negativo.");
                Assert.LessOrEqual(
                    emission,
                    0.55f,
                    $"emissionIntensity de sob_coin ({emission}) excede o limite suave (0.55f).");
            }

            string mockCoinBody = ExtractMethodBody(src, "public static GameObject CreateSingleMockSobCoin(");
            Match matCoreMatch = Regex.Match(
                mockCoinBody,
                @"\bmatCore\s*=\s*GetSharedMaterial\([^,]+,[^,]+,[^,]+,[^,]+,\s*(-?[0-9]+(?:\.[0-9]+)?)f?\s*\)");
            Assert.IsTrue(matCoreMatch.Success, "Declaracao de matCore com emissivo nao encontrada em CreateSingleMockSobCoin.");

            float matCoreEmission = float.Parse(matCoreMatch.Groups[1].Value, CultureInfo.InvariantCulture);
            Assert.GreaterOrEqual(matCoreEmission, 0f, "Emissivo de matCore nao pode ser negativo.");
            Assert.LessOrEqual(
                matCoreEmission,
                0.50f,
                $"Emissivo de matCore ({matCoreEmission}) excede o limite suave (0.50f).");
        }

        [Test]
        public void SharedSobAuraShader_RemainsIntactForSkillWorldVfx()
        {
            string shaderFullPath = Path.Combine(FindRepoRoot(), SobAuraShaderPath);
            Assert.IsTrue(File.Exists(shaderFullPath), $"Shader compartilhado ausente: {SobAuraShaderPath}");

            string shaderSrc = File.ReadAllText(shaderFullPath);
            StringAssert.Contains("\"PlanetDiscover/VFX/SobCoinRadiantAura\"", shaderSrc);
            StringAssert.Contains("_LayerKind", shaderSrc);
            StringAssert.Contains("_Intensity", shaderSrc);
            StringAssert.Contains("_Fade", shaderSrc);

            string skillVfxSrc = StripCommentsPreservingStrings(Read(SkillWorldVfxPath));
            StringAssert.Contains("SobCoinRadiantAura", skillVfxSrc, "SkillWorldVfx.cs deve continuar referenciando SobCoinRadiantAura.");
            StringAssert.Contains("\"PlanetDiscover/VFX/SobCoinRadiantAura\"", skillVfxSrc);
            StringAssert.Contains("\"Shaders/VFX/VFX_SobCoinRadiantAura\"", skillVfxSrc);
        }
    }
}
