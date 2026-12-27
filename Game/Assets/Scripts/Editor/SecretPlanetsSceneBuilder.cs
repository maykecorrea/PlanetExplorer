using System.IO;
using PlanetDiscover.Core.Cosmos;
using PlanetDiscover.Presentation.SecretPlanets;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Builder Oficial das 5 cenas <c>.unity</c> dedicadas de Planetas Secretos:
    /// - <c>Scene_Secret_SantuarioEter.unity</c> (<c>planet_secret_aether</c>)
    /// - <c>Scene_Secret_OrbeObsidiana.unity</c> (<c>cosmos_planet_14</c>)
    /// - <c>Scene_Secret_NebulaDraconis.unity</c> (<c>cosmos_planet_17</c>)
    /// - <c>Scene_Secret_ForjaEter.unity</c> (<c>cosmos_planet_19</c>)
    /// - <c>Scene_Secret_TronoEstrelas.unity</c> (<c>cosmos_planet_25</c>)
    /// </summary>
    public static class SecretPlanetsSceneBuilder
    {
        [MenuItem("Planet Discover/Planetas Secretos/Build All 5 Secret Planet Scenes")]
        public static void BuildAllSecretPlanetScenesMenu()
        {
            BuildAllSecretPlanetScenes();
        }

        /// <summary>
        /// Método batch executável via <c>-executeMethod PlanetDiscover.Editor.SecretPlanetsSceneBuilder.BuildAllSecretPlanetScenes</c>.
        /// Gera/atualiza todas as 5 cenas mínimas bootstrap com <see cref="SecretPlanetSceneRuntimeController.DefaultPlanetId"/> exato.
        /// </summary>
        public static void BuildAllSecretPlanetScenes()
        {
            var specs = SecretPlanetSceneCatalog.GetAll();
            for (int i = 0; i < specs.Count; i++)
            {
                BuildSecretPlanetScene(specs[i]);
            }
            AssetDatabase.Refresh();
            Debug.Log($"[SecretPlanetsSceneBuilder] {specs.Count} cenas dedicadas de Planetas Secretos salvas com sucesso.");
        }

        public static void BuildSecretPlanetScene(SecretPlanetSceneSpec spec)
        {
            if (spec == null) return;

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(spec.FogColor.R, spec.FogColor.G, spec.FogColor.B, spec.FogColor.A);
            RenderSettings.fogDensity = spec.FogDensity;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(spec.AmbientSkyColor.R, spec.AmbientSkyColor.G, spec.AmbientSkyColor.B, 1f);
            RenderSettings.ambientEquatorColor = new Color(spec.AmbientEquatorColor.R, spec.AmbientEquatorColor.G, spec.AmbientEquatorColor.B, 1f);
            RenderSettings.ambientGroundColor = new Color(spec.AmbientGroundColor.R, spec.AmbientGroundColor.G, spec.AmbientGroundColor.B, 1f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(spec.SkyColor.R, spec.SkyColor.G, spec.SkyColor.B, 1f);
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3600f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camGo.transform.position = new Vector3(spec.SpawnX, 5.2f, spec.SpawnZ - 11f);
            camGo.transform.rotation = Quaternion.Euler(18f, 0f, 0f);

            var runtimeGo = new GameObject($"{spec.SceneName}_Runtime");
            var ctrl = runtimeGo.AddComponent<SecretPlanetSceneRuntimeController>();
            ctrl.DefaultPlanetId = spec.PlanetId;
            ctrl.MainCamera = cam;
            ctrl.HeroMoveSpeed = 6.8f;
            ctrl.OrbitYawDegrees = 0f;
            ctrl.OrbitPitchDegrees = 18f;
            ctrl.OrbitDistanceMeters = 10.6f;

            string dir = Path.GetDirectoryName(spec.SceneAssetPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);
            EditorSceneManager.SaveScene(scene, spec.SceneAssetPath);
            Debug.Log($"[SecretPlanetsSceneBuilder] Cena salva: {spec.SceneAssetPath} (DefaultPlanetId={spec.PlanetId})");
        }
    }
}
