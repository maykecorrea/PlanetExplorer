using System.IO;
using PlanetDiscover.Presentation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace PlanetDiscover.Editor
{
    public static class PlanetDiscoverSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/PlanetDiscover.unity";
        private const string ResourcesDir = "Assets/Resources";
        private const string TemplateMatPath = "Assets/Resources/HD2D_LitTemplate.mat";
        private const string CutoutMatPath = "Assets/Resources/HD2D_SpriteCutoutTemplate.mat";
        private const string TransparentMatPath = "Assets/Resources/HD2D_TransparentTemplate.mat";
        private const string VolumeProfilePath = "Assets/Settings/HD2DVolumeProfile.asset";

        [MenuItem("Planet Discover/Setup HD-2D Scene & Settings")]
        public static void SetupSceneMenu()
        {
            BuildSceneCore();
            Debug.Log("[PlanetDiscover] Cena HD-2D e material URP configurados com sucesso!");
        }

        public static void BuildSceneBatch()
        {
            BuildSceneCore();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildWebGLBatch()
        {
            HeroModelAndAnimationImporter.SyncHeroV5RigAndPbrMaterials();
            BuildSceneCore();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string outDir = Path.Combine(projectRoot, "Builds", "WebGL");
            Directory.CreateDirectory(outDir);
            EditorUserBuildSettings.SetPlatformSettings("WebGL", "CodeOptimization", "buildtimes");
            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = outDir,
                target = BuildTarget.WebGL,
                options = BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(options);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                throw new System.Exception($"WebGL build failed: {report.summary.result} ({report.summary.totalErrors} errors)");
            }

            PatchWebGLResponsiveFullscreen(outDir);
        }

        private static void PatchWebGLResponsiveFullscreen(string outDir)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string tplDir = Path.Combine(Application.dataPath, "WebGLTemplates", "PlanetDiscoverAAA");
            string tplIndex = Path.Combine(tplDir, "index.html");
            string tplFavicon = Path.Combine(tplDir, "TemplateData", "favicon.svg");
            string bgSrc = Path.Combine(Application.dataPath, "Resources", "Textures", "UI", "panels", "bg_login_title.png");

            string outTemplateData = Path.Combine(outDir, "TemplateData");
            Directory.CreateDirectory(outTemplateData);

            if (File.Exists(tplIndex))
                File.Copy(tplIndex, Path.Combine(outDir, "index.html"), true);
            if (File.Exists(tplFavicon))
                File.Copy(tplFavicon, Path.Combine(outTemplateData, "favicon.svg"), true);
            if (File.Exists(bgSrc))
                File.Copy(bgSrc, Path.Combine(outTemplateData, "loading_bg.png"), true);
        }

        internal static void BuildSceneCore()
        {
            if (!Directory.Exists(ResourcesDir))
                Directory.CreateDirectory(ResourcesDir);

            // 1. Garante materiais template URP Lit (Opaque, AlphaTest Cutout e Transparent) em Resources
            var litShader = Shader.Find("Universal Render Pipeline/Lit");
            var litMat = AssetDatabase.LoadAssetAtPath<Material>(TemplateMatPath);
            if (litMat == null)
            {
                litMat = new Material(litShader);
                AssetDatabase.CreateAsset(litMat, TemplateMatPath);
            }

            // Template PBR dedicado com _NORMALMAP e _EMISSION ativos para impedir Shader Stripping no WebGL!
            const string pbrTemplatePath = "Assets/Resources/HD2D_PBRNormalTemplate.mat";
            var pbrMat = AssetDatabase.LoadAssetAtPath<Material>(pbrTemplatePath);
            if (pbrMat == null)
            {
                pbrMat = new Material(litShader);
                AssetDatabase.CreateAsset(pbrMat, pbrTemplatePath);
            }
            var sampleAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/PBR/mat_titanium_hull.jpg");
            var sampleNormal = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Resources/Textures/PBR/mat_titanium_hull_normal.png");
            if (sampleAlbedo != null) pbrMat.SetTexture("_BaseMap", sampleAlbedo);
            if (sampleNormal != null) pbrMat.SetTexture("_BumpMap", sampleNormal);
            pbrMat.SetFloat("_BumpScale", 1.0f);
            pbrMat.SetFloat("_Metallic", 0.5f);
            pbrMat.SetFloat("_Smoothness", 0.5f);
            pbrMat.EnableKeyword("_NORMALMAP");
            pbrMat.EnableKeyword("_EMISSION");
            pbrMat.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(pbrMat);

            var cutoutMat = AssetDatabase.LoadAssetAtPath<Material>(CutoutMatPath);
            if (cutoutMat == null)
            {
                cutoutMat = new Material(litShader);
                AssetDatabase.CreateAsset(cutoutMat, CutoutMatPath);
            }
            cutoutMat.SetFloat("_AlphaClip", 1f);
            cutoutMat.SetFloat("_Cutoff", 0.4f);
            cutoutMat.SetFloat("_Cull", 0f);
            cutoutMat.SetFloat("_Smoothness", 0.1f);
            cutoutMat.EnableKeyword("_ALPHATEST_ON");
            cutoutMat.SetOverrideTag("RenderType", "TransparentCutout");
            cutoutMat.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(cutoutMat);

            var transMat = AssetDatabase.LoadAssetAtPath<Material>(TransparentMatPath);
            if (transMat == null)
            {
                transMat = new Material(litShader);
                AssetDatabase.CreateAsset(transMat, TransparentMatPath);
            }
            transMat.SetFloat("_Surface", 1f);
            transMat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
            transMat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
            transMat.SetInt("_ZWrite", 0);
            transMat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            transMat.EnableKeyword("_EMISSION");
            transMat.SetOverrideTag("RenderType", "Transparent");
            transMat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(transMat);

            // 2. Garante VolumeProfile HD-2D salvo como asset
            var volProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(VolumeProfilePath);
            if (volProfile == null)
            {
                volProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(volProfile, VolumeProfilePath);
            }

            if (!volProfile.TryGet(out Tonemapping tm)) tm = volProfile.Add<Tonemapping>(true);
            tm.active = true;
            tm.mode.Override(TonemappingMode.ACES);

            if (!volProfile.TryGet(out Bloom bloom)) bloom = volProfile.Add<Bloom>(true);
            bloom.active = true;
            bloom.threshold.Override(1.42f);
            bloom.intensity.Override(0.24f);
            bloom.scatter.Override(0.44f);
            bloom.highQualityFiltering.Override(true);

            if (!volProfile.TryGet(out DepthOfField dof)) dof = volProfile.Add<DepthOfField>(true);
            dof.active = false;

            // VolumeProfile.Add<T>() só cria o componente em memória: sem AddObjectToAsset ele era salvo como
            // "- {fileID: 0}" no HD2DVolumeProfile.asset (3 componentes nulos). No build o perfil chegava sem
            // Tonemapping/Bloom e o VolumeProfileOverridesAnalytic do URP dava NullReferenceException no pós-build.
            foreach (var comp in volProfile.components)
            {
                if (comp != null && !AssetDatabase.Contains(comp))
                {
                    comp.name = comp.GetType().Name;
                    comp.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                    AssetDatabase.AddObjectToAsset(comp, volProfile);
                }
            }

            EditorUtility.SetDirty(volProfile);

            // Garante qualidade AAA Desktop no URP Pipeline Asset (RenderScale 1.0, MSAA 4x, Sombras 120m)
            if (GraphicsSettings.defaultRenderPipeline is UniversalRenderPipelineAsset urpAsset)
            {
                urpAsset.renderScale = 1.0f;
                urpAsset.msaaSampleCount = 4;
                urpAsset.shadowDistance = 120f;
                EditorUtility.SetDirty(urpAsset);
            }

            // 3. Cria cena principal PlanetDiscover.unity
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Câmera principal com Post-Processing URP + SMAA High + AudioListener habilitados
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.28f, 0.50f, 0.78f);
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            camData.antialiasingQuality = AntialiasingQuality.High;

            // Luz direcional solar com sombras suaves
            var lightGo = new GameObject("Directional Sun");
            var light = lightGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.shadows = LightShadows.Soft;
            light.intensity = 1.18f;
            lightGo.transform.rotation = Quaternion.Euler(50f, 42f, 0f);

            // Volume global de pós-processamento
            var volGo = new GameObject("HD2D_PostProcessVolume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.sharedProfile = volProfile;

            // Controlador principal do jogo
            var rootGo = new GameObject("GameRoot");
            rootGo.AddComponent<GameBootstrapController>();

            EditorSceneManager.SaveScene(scene, ScenePath);

            // 4. Registra cena nas Build Settings e configura nome do jogo
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene(ScenePath, true)
            };

            PlayerSettings.productName = "Planet Discover";
            PlayerSettings.companyName = "PlanetDiscoverStudio";
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Disabled;
            PlayerSettings.defaultWebScreenWidth = 1280;
            PlayerSettings.defaultWebScreenHeight = 720;
        }
    }
}
