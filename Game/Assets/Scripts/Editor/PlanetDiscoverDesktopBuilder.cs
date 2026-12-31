using System;
using System.IO;
using PlanetDiscover.Backend;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.Rendering;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Pipeline oficial de compilação Desktop AAA Instalável / Steam do Planet Discover:
    /// - Windows x64 (DirectX 11, LZ4HC fast load, FullScreenWindow nativo)
    /// - Linux x64 / Steam Deck (Vulkan / OpenGLCore, LZ4HC)
    /// Mantém 100% da qualidade gráfica URP HDR FP16, Sombras 4K, SSAO DepthNormals e Skybox 360°.
    /// </summary>
    public static class PlanetDiscoverDesktopBuilder
    {
        private const string ScenePath = "Assets/Scenes/PlanetDiscover.unity";
        private const string AppIconAssetPath = "Assets/Resources/Textures/UI/app_icon.png";

        [MenuItem("Planet Discover/Build Desktop/Windows x64 (Steam & Instalador AAA)")]
        public static void BuildWindows64Menu()
        {
            BuildWindows64Batch();
        }

        [MenuItem("Planet Discover/Build Desktop/Linux x64 (Steam Deck & PC)")]
        public static void BuildLinux64Menu()
        {
            BuildLinux64Batch();
        }

        public static void BuildWindows64Batch()
        {
            PrepareDesktopProjectSettings(BuildTarget.StandaloneWindows64);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            // PD_BUILD_OUT: pasta de saída opcional (igual ao Linux; QA builda numa cópia e entrega em outro lugar).
            string envOutWin = Environment.GetEnvironmentVariable("PD_BUILD_OUT");
            string outDir = string.IsNullOrWhiteSpace(envOutWin) ? Path.Combine(projectRoot, "Builds", "Windows64") : Path.GetFullPath(envOutWin);
            Directory.CreateDirectory(outDir);
            string exePath = Path.Combine(outDir, "Planet Discover.exe");

            string[] buildScenes = CollectAllPlayableBuildScenes();

            var options = new BuildPlayerOptions
            {
                scenes = buildScenes,
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.CompressWithLz4HC
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Windows x64 build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            }

            WriteDesktopCompanionFiles(outDir, "steam-win64");
            Debug.Log($"[PlanetDiscoverDesktopBuilder] Build Windows x64 concluído com sucesso em: {exePath} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
        }

        public static void BuildLinux64Batch()
        {
            if (!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone, BuildTarget.StandaloneLinux64))
            {
                throw new Exception("Módulo 'Linux Build Support (Mono)' não está instalado nesta versão da Unity. Instale pelo Unity Hub -> Add Modules -> Linux Build Support e execute novamente.");
            }

            PrepareDesktopProjectSettings(BuildTarget.StandaloneLinux64);

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            // PD_BUILD_OUT: pasta de saída opcional (QA builda numa cópia e entrega em outro lugar).
            // PD_BUILD_DEV=1: Development Build (habilita o overlay de navegação F9 e logs de dev).
            string envOut = Environment.GetEnvironmentVariable("PD_BUILD_OUT");
            bool devBuild = Environment.GetEnvironmentVariable("PD_BUILD_DEV") == "1";
            string outDir = string.IsNullOrWhiteSpace(envOut) ? Path.Combine(projectRoot, "Builds", "Linux64") : Path.GetFullPath(envOut);
            Directory.CreateDirectory(outDir);
            string binPath = Path.Combine(outDir, "PlanetDiscover.x86_64");

            string[] buildScenes = CollectAllPlayableBuildScenes();

            var buildOpts = BuildOptions.CompressWithLz4HC;
            if (devBuild) buildOpts |= BuildOptions.Development;
            var options = new BuildPlayerOptions
            {
                scenes = buildScenes,
                locationPathName = binPath,
                target = BuildTarget.StandaloneLinux64,
                options = buildOpts
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new Exception($"Linux x64 build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            }

            WriteDesktopCompanionFiles(outDir, "steam-linux64");
            Debug.Log($"[PlanetDiscoverDesktopBuilder] Build Linux x64 concluído com sucesso em: {binPath} ({report.summary.totalSize / (1024f * 1024f):F1} MB)");
        }

        private static void PrepareDesktopProjectSettings(BuildTarget target)
        {
            HeroModelAndAnimationImporter.SyncHeroV5RigAndPbrMaterials();
            PlanetDiscoverSceneBuilder.BuildSceneCore();
            AssetDatabase.SaveAssets(); // grava o HD2DVolumeProfile (sub-assets Tonemapping/Bloom/DoF) antes do build

            PlayerSettings.productName = "Planet Discover";
            PlayerSettings.companyName = "PlanetDiscoverStudio";
            PlayerSettings.bundleVersion = BackendEndpointConfig.CurrentClientVersion;
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone, "com.planetdiscoverstudio.planetdiscover");

            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultIsNativeResolution = true;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.allowFullscreenSwitch = true;
            PlayerSettings.runInBackground = true;
            PlayerSettings.visibleInBackground = true;
            PlayerSettings.useFlipModelSwapchain = true;
            PlayerSettings.gpuSkinning = true;
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);

            // Configura APIs gráficas nativas AAA por plataforma
            PlayerSettings.SetUseDefaultGraphicsAPIs(target, false);
            if (target == BuildTarget.StandaloneWindows64)
            {
                // Direct3D11 apenas: evita dobrar variantes de shader (dx11+dx12) no cross-compile Linux do CI
                // e casa com o último build estável publicado (D3D11 roda nativamente em 100% das GPUs Win10/11).
                PlayerSettings.SetGraphicsAPIs(target, new[]
                {
                    GraphicsDeviceType.Direct3D11
                });
            }
            else if (target == BuildTarget.StandaloneLinux64)
            {
                PlayerSettings.SetGraphicsAPIs(target, new[]
                {
                    GraphicsDeviceType.Vulkan,
                    GraphicsDeviceType.OpenGLCore
                });
            }

            // Aplica o ícone oficial do jogo no executável
            var appIcon = AssetDatabase.LoadAssetAtPath<Texture2D>(AppIconAssetPath);
            if (appIcon != null)
            {
                PlayerSettings.SetIcons(NamedBuildTarget.Standalone, new[] { appIcon }, IconKind.Any);
            }

            // Garante qualidade PC_Ultra ativa como padrão Standalone (evita fixar index 1, que agora é PC_Low)
            int ultraIdx = Array.IndexOf(QualitySettings.names, "PC_Ultra");
            if (ultraIdx < 0 && QualitySettings.names.Length > 0)
                ultraIdx = QualitySettings.names.Length - 1;
            if (ultraIdx >= 0)
                QualitySettings.SetQualityLevel(ultraIdx, true);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static readonly string[] OfficialPlayableScenePaths =
        {
            ScenePath,
            "Assets/Scenes/Scene_KharDun_CenarioA.unity",
            "Assets/Scenes/Scene_KharDun_CenarioB.unity",
            "Assets/Scenes/Scene_KharDun_CenarioC.unity",
            "Assets/Scenes/Scene_MotherShip_Base.unity",
            "Assets/Scenes/Scene_VaelMora.unity",
            "Assets/Scenes/Scene_DreamWorld.unity", // Mundo dos Sonhos (feat/dream-world): DreamWorldDirector carrega pelo nome
            "Assets/Scenes/Scene_Hangar_360.unity",
            "Assets/Scenes/Scene_AureaNexo.unity",
            "Assets/Scenes/Scene_FerrumIX.unity",       // 3ª Fase · Capítulo III: Ferrum-IX (Fornalha Industrial)
            "Assets/Scenes/Scene_NoZero.unity",         // 4ª Fase · Capítulo IV: Nó-Zero (Megaestrutura dos Loops)
            "Assets/Scenes/Scene_MiragemDeVidro.unity", // 5ª Fase · Capítulo V: Miragem de Vidro (Oráculo Silencioso)
            "Assets/Scenes/Scene_SelvaVyr.unity",       // 6ª Fase · Capítulo VI: Selva Venenosa de Vyr (Copa-Mãe)
            "Assets/Scenes/Scene_FendaDestrocos.unity", // 7ª Fase · Capítulo VII: Fenda dos Destroços (Kieran Ashvale)
            "Assets/Scenes/Scene_EclipsePerpetuo.unity",// 8ª Fase · Capítulo VIII: Santuário do Eclipse Perpétuo (Selene & Noxian)
            "Assets/Scenes/Scene_MarDeNevoa.unity",     // 9ª Fase · Capítulo IX: Mar de Névoa Ômega (Darian Locke)
            "Assets/Scenes/Scene_CoracaoAnu.unity",     // 10ª Fase · Capítulo X: Coração Estilhaçado de ANU (Malakor)
            "Assets/Scenes/Scene_PortoLivreAnu.unity",  // Epílogo · Porto Livre de ANU (Praça do Monumento & 22 Divindades)
            "Assets/Scenes/Scene_Secret_SantuarioEter.unity",    // Planeta Secreto · Santuário do Éter (arconte_eter)
            "Assets/Scenes/Scene_Secret_OrbeObsidiana.unity",    // Planeta Secreto · Orbe de Obsidiana (cosmos_planet_14)
            "Assets/Scenes/Scene_Secret_NebulaDraconis.unity",   // Planeta Secreto · Nébula Draconis (cosmos_planet_17)
            "Assets/Scenes/Scene_Secret_TalassaGelada.unity",    // Planeta Secreto · Tálassa Gelada (cosmos_planet_18)
            "Assets/Scenes/Scene_Secret_ForjaEter.unity",        // Planeta Secreto · Forja de Éter (cosmos_planet_19)
            "Assets/Scenes/Scene_Secret_TronoEstrelas.unity",    // Planeta Secreto · Trono das Estrelas (cosmos_planet_25)
            "Assets/Scenes/Scene_ArchonBase.unity",              // Fortaleza Imperial Arconde (Hub RTS 1000×1000m)
            "Assets/Scenes/Scene_PlanetaryConquest.unity"        // Cena dedicada de Conquista Planetária RTS (aditiva / standalone)
        };

        public static string[] EnsureAllPlayableScenesInBuildSettings()
        {
            return CollectAllPlayableBuildScenes();
        }

        private static string[] CollectAllPlayableBuildScenes()
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;

            var scenes = new System.Collections.Generic.List<string>(OfficialPlayableScenePaths.Length);
            for (int i = 0; i < OfficialPlayableScenePaths.Length; i++)
            {
                string candidate = OfficialPlayableScenePaths[i];
                if (File.Exists(Path.Combine(projectRoot, candidate)))
                    scenes.Add(candidate);
                else
                    Debug.LogWarning($"[PlanetDiscoverDesktopBuilder] Cena oficial ausente em disco: {candidate}");
            }

            var editorList = new EditorBuildSettingsScene[scenes.Count];
            for (int i = 0; i < scenes.Count; i++)
                editorList[i] = new EditorBuildSettingsScene(scenes[i], true);
            EditorBuildSettings.scenes = editorList;
            Debug.Log($"[PlanetDiscoverDesktopBuilder] {scenes.Count}/{OfficialPlayableScenePaths.Length} cenas incluídas no Build Desktop AAA: {string.Join(", ", scenes)}");
            return scenes.ToArray();
        }

        private static void WriteDesktopCompanionFiles(string outDir, string channel)
        {
            string cfgPath = Path.Combine(outDir, "server_config.json");
            string json = "{\n"
                + $"  \"apiBaseUrl\": \"{BackendEndpointConfig.DefaultProductionApiUrl}\",\n"
                + $"  \"distributionChannel\": \"{channel}\",\n"
                + $"  \"clientVersion\": \"{BackendEndpointConfig.CurrentClientVersion}\"\n"
                + "}\n";
            File.WriteAllText(cfgPath, json);
        }
    }
}
