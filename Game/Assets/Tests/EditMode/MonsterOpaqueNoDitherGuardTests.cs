using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Guarda Core EditMode (puro C# / NUnit, sem dependencia de UnityEngine) contra regressao
    /// de monstros pontilhados / dithered / metallic sRGB:
    /// 1) Todos os 4 URP *_RPAsset.asset com m_EnableLODCrossFade: 0 e QualitySettings.asset sem enableLODCrossFade: 1.
    /// 2) Materiais Mat_monster_*.mat e Prop_monster_*.mat em Materials/{KharDun,Monsters,Fase2}/
    ///    usando URP/Lit opaco (_AlphaClip: 0, _AlphaToMask: 0, _Surface: 0), pulando apenas submateriais
    ///    em_/magma/glow/rim/fire/smoke.
    /// 3) Todos os *_metallic_smoothness.png.meta em Textures/{KharDun,Monsters,Fase2}/ com sRGBTexture: 0.
    /// 4) Prop_monster_devorador_crosta.mat com _MetallicGlossMap apontando para 4f5d56511321ccb5764ccb51369ccb7f
    ///    e KharDunMonsterReadability.cs desativando LOD_FADE_CROSSFADE e criando PD_MonsterRim separado.
    /// </summary>
    public class MonsterOpaqueNoDitherGuardTests
    {
        private const string UrpLitShaderGuid = "933532a4fcc9baf4fa0491de14d08ed7";
        private const string DevoradorCrostaMetallicGuid = "4f5d56511321ccb5764ccb51369ccb7f";

        private static readonly string[] TargetFolders = { "KharDun", "Monsters", "Fase2" };
        private static readonly string[] SkipSubmaterialTokens = { "em_", "magma", "glow", "rim", "fire", "smoke" };

        private static readonly Regex ReShaderGuid = new Regex(@"m_Shader:\s*\{[^}]*guid:\s*([0-9a-f]{32})\b[^}]*\}");
        private static readonly Regex ReLodCrossFadeAsset = new Regex(@"m_EnableLODCrossFade:\s*(\d+)");
        private static readonly Regex ReLodCrossFadeQualityOn = new Regex(@"\benableLODCrossFade:\s*1\b");
        private static readonly Regex ReLodCrossFadeQualityOff = new Regex(@"\benableLODCrossFade:\s*0\b");
        private static readonly Regex ReSrgbOn = new Regex(@"\bsRGBTexture:\s*1\b");
        private static readonly Regex ReSrgbOff = new Regex(@"\bsRGBTexture:\s*0\b");
        private static readonly Regex ReMetallicGlossMap = new Regex(
            @"-\s*_MetallicGlossMap:\s*\r?\n\s*m_Texture:\s*\{fileID:\s*2800000,\s*guid:\s*([0-9a-f]{32}),\s*type:\s*3\}",
            RegexOptions.Multiline);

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
                if (Directory.Exists(full) && Directory.Exists(Path.Combine(full, "Settings"))
                    && Directory.Exists(Path.Combine(full, "Resources", "Materials", "KharDun")))
                    return full;
            }
            Assert.Fail("Nao foi possivel localizar Game/Assets.");
            return null;
        }

        private static bool ShouldSkipSubmaterial(string filePath)
        {
            string stem = Path.GetFileNameWithoutExtension(filePath).ToLowerInvariant();
            for (int i = 0; i < SkipSubmaterialTokens.Length; i++)
                if (stem.Contains(SkipSubmaterialTokens[i])) return true;
            return false;
        }

        private static bool TryReadFloatProperty(string matText, string propName, out float value)
        {
            var m = Regex.Match(matText, @"-\s*" + Regex.Escape(propName) + @":\s*([-+]?[0-9]*\.?[0-9]+)");
            if (!m.Success)
            {
                value = float.NaN;
                return false;
            }
            return float.TryParse(m.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }

        [Test]
        public void Guard1_UrpAndQualityAssets_DisableLodCrossFade()
        {
            string assetsDir = ResolveGameAssetsDir();
            string settingsDir = Path.Combine(assetsDir, "Settings");
            string[] rpAssets = Directory.GetFiles(settingsDir, "*_RPAsset.asset", SearchOption.TopDirectoryOnly);
            Array.Sort(rpAssets, StringComparer.OrdinalIgnoreCase);

            Assert.AreEqual(4, rpAssets.Length, "Esperados exatamente 4 *_RPAsset.asset em Game/Assets/Settings/.");
            var violations = new List<string>();
            for (int i = 0; i < rpAssets.Length; i++)
            {
                string text = File.ReadAllText(rpAssets[i]);
                var matches = ReLodCrossFadeAsset.Matches(text);
                if (matches.Count == 0)
                {
                    violations.Add(Path.GetFileName(rpAssets[i]) + ": m_EnableLODCrossFade ausente");
                    continue;
                }
                for (int j = 0; j < matches.Count; j++)
                {
                    if (matches[j].Groups[1].Value != "0")
                        violations.Add(Path.GetFileName(rpAssets[i]) + ": m_EnableLODCrossFade=" + matches[j].Groups[1].Value);
                }
            }

            string gameDir = Path.GetFullPath(Path.Combine(assetsDir, ".."));
            string qualityPath = Path.Combine(gameDir, "ProjectSettings", "QualitySettings.asset");
            Assert.IsTrue(File.Exists(qualityPath), "Ausente: " + qualityPath);
            string qualityText = File.ReadAllText(qualityPath);
            int enabledCount = ReLodCrossFadeQualityOn.Matches(qualityText).Count;
            int disabledCount = ReLodCrossFadeQualityOff.Matches(qualityText).Count;
            if (enabledCount > 0)
                violations.Add("QualitySettings.asset: enableLODCrossFade: 1 encontrado " + enabledCount + " vez(es)");
            if (disabledCount == 0)
                violations.Add("QualitySettings.asset: nenhuma ocorrencia de enableLODCrossFade: 0");

            Assert.IsEmpty(violations, "LOD CrossFade ativo em:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Guard2_MonsterMaterials_UseOpaqueUrpLitWithoutAlphaClipOrToMask()
        {
            string assetsDir = ResolveGameAssetsDir();
            var violations = new List<string>();
            int checkedCount = 0;

            for (int d = 0; d < TargetFolders.Length; d++)
            {
                string dir = Path.Combine(assetsDir, "Resources", "Materials", TargetFolders[d]);
                if (!Directory.Exists(dir)) continue;

                var files = new List<string>();
                files.AddRange(Directory.GetFiles(dir, "Mat_monster_*.mat", SearchOption.AllDirectories));
                files.AddRange(Directory.GetFiles(dir, "Prop_monster_*.mat", SearchOption.AllDirectories));
                files.Sort(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < files.Count; i++)
                {
                    string path = files[i];
                    if (ShouldSkipSubmaterial(path)) continue;
                    checkedCount++;
                    string rel = Path.GetFileName(dir) + "/" + Path.GetFileName(path);
                    string text = File.ReadAllText(path);

                    var sh = ReShaderGuid.Match(text);
                    if (!sh.Success || !string.Equals(sh.Groups[1].Value, UrpLitShaderGuid, StringComparison.OrdinalIgnoreCase))
                        violations.Add(rel + ": shader nao e URP/Lit (" + (sh.Success ? sh.Groups[1].Value : "ausente") + ")");

                    if (!TryReadFloatProperty(text, "_AlphaClip", out float alphaClip) || Math.Abs(alphaClip) > 1e-5f)
                        violations.Add(rel + ": _AlphaClip=" + alphaClip);
                    if (!TryReadFloatProperty(text, "_AlphaToMask", out float alphaToMask) || Math.Abs(alphaToMask) > 1e-5f)
                        violations.Add(rel + ": _AlphaToMask=" + alphaToMask);
                    if (!TryReadFloatProperty(text, "_Surface", out float surface) || Math.Abs(surface) > 1e-5f)
                        violations.Add(rel + ": _Surface=" + surface);
                }
            }

            Assert.GreaterOrEqual(checkedCount, 19, "Poucos materiais de monstro encontrados para validar.");
            Assert.IsEmpty(violations, "Materiais de monstro fora do padrao opaco URP/Lit:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Guard3_MonsterMetallicSmoothnessMetas_AreLinearNotSrgb()
        {
            string assetsDir = ResolveGameAssetsDir();
            var violations = new List<string>();
            int checkedCount = 0;

            for (int d = 0; d < TargetFolders.Length; d++)
            {
                string dir = Path.Combine(assetsDir, "Resources", "Textures", TargetFolders[d]);
                if (!Directory.Exists(dir)) continue;

                string[] metas = Directory.GetFiles(dir, "*_metallic_smoothness.png.meta", SearchOption.AllDirectories);
                Array.Sort(metas, StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < metas.Length; i++)
                {
                    checkedCount++;
                    string rel = Path.GetFileName(dir) + "/" + Path.GetFileName(metas[i]);
                    string text = File.ReadAllText(metas[i]);
                    if (ReSrgbOn.IsMatch(text))
                        violations.Add(rel + ": sRGBTexture: 1");
                    else if (!ReSrgbOff.IsMatch(text))
                        violations.Add(rel + ": sRGBTexture: 0 ausente");
                }
            }

            Assert.GreaterOrEqual(checkedCount, 27, "Esperados ao menos 27 *_metallic_smoothness.png.meta em KharDun/Monsters/Fase2.");
            Assert.IsEmpty(violations, "Mapas metallic_smoothness marcados como sRGB:\n" + string.Join("\n", violations));
        }

        [Test]
        public void Guard4_DevoradorCrostaPropAndReadability_WireMetallicMapDisableCrossFadeAndSeparateRim()
        {
            string assetsDir = ResolveGameAssetsDir();

            string propPath = Path.Combine(assetsDir, "Resources", "Materials", "KharDun", "Prop_monster_devorador_crosta.mat");
            Assert.IsTrue(File.Exists(propPath), "Ausente: " + propPath);
            string propText = File.ReadAllText(propPath);
            var mgm = ReMetallicGlossMap.Match(propText);
            Assert.IsTrue(mgm.Success, "Prop_monster_devorador_crosta.mat precisa referenciar _MetallicGlossMap valido.");
            Assert.AreEqual(DevoradorCrostaMetallicGuid, mgm.Groups[1].Value,
                "Prop_monster_devorador_crosta.mat precisa apontar _MetallicGlossMap para o GUID de monster_devorador_crosta_metallic_smoothness.png.");

            string readabilityPath = Path.Combine(assetsDir, "Scripts", "Presentation", "KharDunMonsterReadability.cs");
            Assert.IsTrue(File.Exists(readabilityPath), "Ausente: " + readabilityPath);
            string code = File.ReadAllText(readabilityPath);

            StringAssert.Contains("DisableKeyword(\"LOD_FADE_CROSSFADE\")", code,
                "KharDunMonsterReadability.cs precisa desativar LOD_FADE_CROSSFADE.");
            StringAssert.Contains("public const string RimCopyName = \"PD_MonsterRim\";", code,
                "KharDunMonsterReadability.cs precisa manter RimCopyName = \"PD_MonsterRim\".");
            StringAssert.Contains("new GameObject(RimCopyName)", code,
                "KharDunMonsterReadability.cs precisa criar o GameObject filho separado PD_MonsterRim.");
            StringAssert.Contains("MonsterRimFollow", code,
                "KharDunMonsterReadability.cs precisa acoplar MonsterRimFollow no rim shell separado.");

            int addRimStart = code.IndexOf("private static void AddRim(Renderer r, Material rim)", StringComparison.Ordinal);
            Assert.GreaterOrEqual(addRimStart, 0, "Metodo AddRim(Renderer, Material) nao encontrado.");
            int addRimEnd = code.IndexOf("public static float TextureLuminance", addRimStart, StringComparison.Ordinal);
            Assert.Greater(addRimEnd, addRimStart, "Fim do metodo AddRim nao encontrado.");
            string addRimBody = code.Substring(addRimStart, addRimEnd - addRimStart);
            Assert.IsFalse(addRimBody.Contains("r.sharedMaterials ="),
                "AddRim nao pode anexar o rim shell ao array r.sharedMaterials do renderer opaco.");
        }
    }
}
