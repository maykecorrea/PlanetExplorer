using System;
using System.IO;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PlanetDiscover.Tests.EditMode
{
    /// <summary>
    /// Trava permanente (Core EditMode) para impedir regressões no pipeline CI Windows Unity 6:
    /// garante concurrency, timeout-minutes, leitura dinâmica da versão do Unity em ProjectVersion.txt,
    /// cache dividido de Library + ShaderCache antes da limpeza pré-publicação, versioning Custom,
    /// publicação atômica em draft com smoke gate JSON e ausência de Direct3D12 duplicando shaders no Linux.
    /// </summary>
    public sealed class CiBuildPipelineGuardTests
    {
        private static string FindRepoRoot()
        {
            string[] seeds = { Directory.GetCurrentDirectory(), AppContext.BaseDirectory };
            foreach (string seed in seeds)
            {
                if (string.IsNullOrWhiteSpace(seed)) continue;
                var dir = new DirectoryInfo(seed);
                while (dir != null)
                {
                    if (File.Exists(Path.Combine(dir.FullName, "Game", "ProjectSettings", "ProjectVersion.txt")) &&
                        File.Exists(Path.Combine(dir.FullName, ".github", "workflows", "build-windows.yml")))
                    {
                        return dir.FullName;
                    }
                    dir = dir.Parent;
                }
            }

            Assert.Fail("Não foi possível localizar a raiz do repositório (Game/ProjectSettings/ProjectVersion.txt).");
            return null;
        }

        [Test]
        public void BuildWindowsWorkflow_HasHardenedCachingConcurrencyAtomicPublishAndDynamicUnityVersion()
        {
            string root = FindRepoRoot();
            string yaml = File.ReadAllText(Path.Combine(root, ".github", "workflows", "build-windows.yml"));

            StringAssert.Contains("concurrency:", yaml);
            StringAssert.Contains("cancel-in-progress: false", yaml);
            StringAssert.Contains("timeout-minutes:", yaml);
            StringAssert.Contains("ProjectVersion.txt", yaml);
            StringAssert.Contains("versioning: Custom", yaml);
            StringAssert.Contains("allowDirtyBuild: true", yaml);
            StringAssert.DoesNotContain("UNITY_VERSION: 6000.", yaml, "UNITY_VERSION deve ser lida dinamicamente de ProjectVersion.txt.");

            int restoreLibIdx = yaml.IndexOf("      - name: Restore Library Cache", StringComparison.Ordinal);
            int saveLibIdx = yaml.IndexOf("      - name: Save Library Cache", StringComparison.Ordinal);
            int restoreShaderIdx = yaml.IndexOf("      - name: Restore ShaderCache", StringComparison.Ordinal);
            int buildIdx = yaml.IndexOf("      - name: Build\n", StringComparison.Ordinal);
            int saveShaderIdx = yaml.IndexOf("      - name: Save ShaderCache", StringComparison.Ordinal);
            int freeLibIdx = yaml.IndexOf("      - name: Free Library Before Publishing", StringComparison.Ordinal);

            Assert.Greater(restoreLibIdx, -1, "Passo Restore Library Cache obrigatório.");
            Assert.Greater(saveLibIdx, restoreLibIdx, "Save Library Cache deve vir após Restore Library Cache.");
            Assert.Greater(restoreShaderIdx, saveLibIdx, "Restore ShaderCache deve rodar após Pass 1/Save Library Cache.");
            Assert.Greater(buildIdx, restoreShaderIdx, "Build (Pass 2) deve rodar após Restore ShaderCache.");
            Assert.Greater(saveShaderIdx, buildIdx, "Save ShaderCache deve rodar após Build (Pass 2).");
            Assert.Greater(freeLibIdx, saveShaderIdx, "Free Library Before Publishing deve rodar somente após Save ShaderCache.");

            StringAssert.Contains("--draft", yaml, "Release versionada deve nascer em draft antes de verificar os packs.");
            StringAssert.Contains("--draft=false", yaml, "Release só deve ficar pública após upload + validação de tamanho.");
            StringAssert.Contains("Smoke Gate", yaml, "Publicação deve validar o manifest.v2.json público via HTTPS.");
        }

        [Test]
        public void WindowsStandaloneGraphicsConfig_UsesDirect3D11Only_AndStripsUnusedLightmapAndExpFog()
        {
            string root = FindRepoRoot();
            string projectSettings = File.ReadAllText(Path.Combine(root, "Game", "ProjectSettings", "ProjectSettings.asset"));
            var winApiMatch = Regex.Match(projectSettings, @"m_BuildTarget:\s*WindowsStandaloneSupport\s*\r?\n\s*m_APIs:\s*([0-9a-fA-F]+)");
            Assert.IsTrue(winApiMatch.Success, "WindowsStandaloneSupport m_APIs não encontrado em ProjectSettings.asset.");
            Assert.AreEqual("02000000", winApiMatch.Groups[1].Value.ToLowerInvariant(),
                "WindowsStandaloneSupport deve compilar apenas Direct3D11 (02000000) para evitar dobrar variantes DX11+DX12 no CI.");

            string desktopBuilder = File.ReadAllText(Path.Combine(root, "Game", "Assets", "Scripts", "Editor", "PlanetDiscoverDesktopBuilder.cs"));
            StringAssert.DoesNotContain("GraphicsDeviceType.Direct3D12", desktopBuilder,
                "PlanetDiscoverDesktopBuilder não deve reativar Direct3D12 em builds Windows.");
            StringAssert.DoesNotContain("6000.3.28f1", desktopBuilder,
                "PlanetDiscoverDesktopBuilder não deve citar versão antiga do Unity.");

            string graphicsSettings = File.ReadAllText(Path.Combine(root, "Game", "ProjectSettings", "GraphicsSettings.asset"));
            StringAssert.Contains("m_LightmapStripping: 1", graphicsSettings);
            StringAssert.Contains("m_FogStripping: 1", graphicsSettings);
            StringAssert.Contains("m_FogKeepLinear: 1", graphicsSettings);
            StringAssert.Contains("m_FogKeepExp: 0", graphicsSettings);
            StringAssert.Contains("m_FogKeepExp2: 1", graphicsSettings);

            string stripperPath = Path.Combine(root, "Game", "Assets", "Editor", "CiShaderVariantStripper.cs");
            Assert.IsTrue(File.Exists(stripperPath),
                "CiShaderVariantStripper.cs deve existir para remover variantes XR/lightmap/APV/DBuffer sem uso.");
            string stripperCode = File.ReadAllText(stripperPath);
            StringAssert.DoesNotContain("ShaderKeyword.GetKeywordName(", stripperCode,
                "Unity 6000.7+ removeu ShaderKeyword.GetKeywordName (error CS0619); use keywords[k].name.");
        }
    }
}
