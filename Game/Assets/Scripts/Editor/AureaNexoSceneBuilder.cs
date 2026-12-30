using System.IO;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation.AureaNexo;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Builder Oficial da cena <b>Áurea-Nexo</b> (<c>Assets/Scenes/Scene_AureaNexo.unity</c>):
    /// - Configura texturas normais em <c>Resources/Textures/AureaNexo/</c>;
    /// - Instancia o mundo básico caminhável (<c>Models/AureaNexo/aurea_nexo_city_base.fbx</c>) com as 6 texturas PBR;
    /// - Anexa <see cref="AureaNexoRuntimeController"/> e registra a cena no <c>EditorBuildSettings</c>;
    /// - Fornece auditoria em 1 clique de todos os slots 3D Drop-In (Prédios, Naves, Tecnologias, NPCs, Props e Macros Orbitais).
    /// </summary>
    public static class AureaNexoSceneBuilder
    {
        [MenuItem("Planet Discover/Áurea-Nexo/Build Scene_AureaNexo")]
        public static void BuildAureaNexoSceneMenu()
        {
            BuildAureaNexoSceneInternal();
        }

        [MenuItem("Planet Discover/Áurea-Nexo/Audit Drop-In 3D Assets")]
        public static void AuditDropIn3DAssetsMenu()
        {
            var citySlots = AureaNexoWorldData.GetCityAssetSlots();
            var macroSlots = AureaNexoWorldData.GetOrbitalMacroAssetSlots();
            int cityFound = 0, macroFound = 0;
            foreach (var s in citySlots)
                if (Resources.Load<GameObject>(s.ResourcePath) != null || Resources.Load<GameObject>(s.FlatFallbackResourcePath) != null)
                    cityFound++;
            foreach (var s in macroSlots)
                if (Resources.Load<GameObject>(s.ResourcePath) != null || Resources.Load<GameObject>(s.FlatFallbackResourcePath) != null)
                    macroFound++;

            Debug.Log($"[Áurea-Nexo Drop-In Audit] Cidade Jogável: {cityFound}/{citySlots.Count} slots com 3D real | Vista Cósmica Macro: {macroFound}/{macroSlots.Count} slots com 3D real.\nConsulte docs/AUREA_NEXO_3D_ASSET_SPEC.md para os nomes exatos dos arquivos.");
        }

        public static void BuildAureaNexoSceneInternal()
        {
            ConfigureNormalMaps();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.30f, 0.44f);
            RenderSettings.ambientEquatorColor = new Color(0.20f, 0.22f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.08f, 0.14f, 0.20f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.075f, 0.105f, 0.165f);
            RenderSettings.fogDensity = 0.0012f;

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.012f, 0.018f, 0.040f, 1f);
            cam.fieldOfView = 56f;
            cam.nearClipPlane = 0.12f;
            cam.farClipPlane = 2600f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camGo.transform.position = new Vector3(0f, 5.5f, -34f);
            camGo.transform.LookAt(new Vector3(0f, 4f, 0f), Vector3.up);

            var sunGo = new GameObject("Sun_AureaNexo_Astral");
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1.00f, 0.94f, 0.84f);
            sun.intensity = 2.4f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.82f;
            sun.shadowBias = 0.04f;
            sun.shadowNormalBias = 0.35f;
            sunGo.transform.rotation = Quaternion.Euler(44f, -34f, 0f);

            var fillGo = new GameObject("Fill_AureaNexo_MoonSilver");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.84f, 0.88f, 1.00f);
            fill.intensity = 0.42f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(28f, 146f, 0f);

            UguiEventSystemBootstrap.Ensure();

            var loader = new AureaNexoAssetSlotLoader();
            var prefab = Resources.Load<GameObject>(AureaNexoWorldData.CityBaseModelPath);
            if (prefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab) ?? Object.Instantiate(prefab);
                inst.name = "aurea_nexo_city_base_World3D";
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;
                loader.BindManifestMaterials(inst, AureaNexoWorldData.CityBaseManifestPath);
            }

            var ctrlGo = new GameObject("AureaNexoRuntimeController");
            var ctrl = ctrlGo.AddComponent<AureaNexoRuntimeController>();
            ctrl.MainCamera = cam;

            Directory.CreateDirectory(Path.GetDirectoryName(AureaNexoWorldData.ScenePath) ?? "Assets/Scenes");
            EditorSceneManager.SaveScene(scene, AureaNexoWorldData.ScenePath);
            EnsureSceneInBuildSettings(AureaNexoWorldData.ScenePath);
            AssetDatabase.Refresh();
            Debug.Log($"[AureaNexoSceneBuilder] Cena salva e registrada: {AureaNexoWorldData.ScenePath}");
        }

        private static void ConfigureNormalMaps()
        {
            const string dir = "Assets/Resources/Textures/AureaNexo";
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*_normal.png", SearchOption.AllDirectories))
            {
                string assetPath = file.Replace('\\', '/');
                if (AssetImporter.GetAtPath(assetPath) is TextureImporter ti)
                {
                    bool changed = false;
                    if (ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                    if (ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                    if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                    if (changed) ti.SaveAndReimport();
                }
            }
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].path, scenePath, System.StringComparison.OrdinalIgnoreCase))
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found)
                scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
