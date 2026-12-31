using System.IO;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.ArchonBase;
using PlanetDiscover.Presentation.SquadBattle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Construtor de menu e batch para gerar/atualizar as cenas dedicadas
    /// <c>Scene_ArchonBase.unity</c> (Fortaleza Imperial Arconde) e
    /// <c>Scene_PlanetaryConquest.unity</c> (Conquista Planetaria RTS).
    /// </summary>
    public static class ArchonBaseAndConquestSceneBuilder
    {
        public const string ArchonBaseScenePath = "Assets/Scenes/Scene_ArchonBase.unity";
        public const string PlanetaryConquestScenePath = "Assets/Scenes/Scene_PlanetaryConquest.unity";

        [MenuItem("Planet Discover/Cenas/Construir Scene_ArchonBase")]
        public static void BuildArchonBaseSceneMenu()
        {
            BuildArchonBaseScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArchonBaseSceneBuilder] Scene_ArchonBase.unity construida com sucesso.");
        }

        [MenuItem("Planet Discover/Cenas/Construir Scene_PlanetaryConquest")]
        public static void BuildPlanetaryConquestSceneMenu()
        {
            BuildPlanetaryConquestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArchonBaseSceneBuilder] Scene_PlanetaryConquest.unity construida com sucesso.");
        }

        [MenuItem("Planet Discover/Cenas/Construir Base Archon + Conquista RTS")]
        public static void BuildBothScenesMenu()
        {
            BuildArchonBaseScene();
            BuildPlanetaryConquestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ArchonBaseSceneBuilder] Scene_ArchonBase e Scene_PlanetaryConquest construidas com sucesso.");
        }

        public static void BuildArchonBaseSceneBatch()
        {
            BuildArchonBaseScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildPlanetaryConquestSceneBatch()
        {
            BuildPlanetaryConquestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildAllBatch()
        {
            BuildArchonBaseScene();
            BuildPlanetaryConquestScene();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        private static void EnsureScenesDirectory()
        {
            string dir = Path.Combine(Application.dataPath, "Scenes");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
        }

        private static void BuildArchonBaseScene()
        {
            EnsureScenesDirectory();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.12f, 0.045f, 0.095f, 1f);
            RenderSettings.fogDensity = 0.0024f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.24f, 0.14f, 0.28f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.14f, 0.18f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.10f, 1f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(0f, 6.2f, -200f);
            camGo.transform.rotation = Quaternion.Euler(18f, 0f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.08f, 0.03f, 0.07f, 1f);
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 3600f;
            cam.fieldOfView = 60f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            var runtimeGo = new GameObject("ArchonBase_Runtime");
            var ctrl = runtimeGo.AddComponent<ArchonBaseRuntimeController>();
            ctrl.MainCamera = cam;
            ctrl.HeroMoveSpeed = 6.8f;
            ctrl.OrbitYawDegrees = 0f;
            ctrl.OrbitPitchDegrees = 18f;
            ctrl.OrbitDistanceMeters = 11.2f;

            EditorSceneManager.SaveScene(scene, ArchonBaseScenePath);
        }

        private static void BuildPlanetaryConquestScene()
        {
            EnsureScenesDirectory();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.05f, 0.07f, 0.11f, 1f);
            RenderSettings.fogStartDistance = 112f;
            RenderSettings.fogEndDistance = 265f;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.42f, 0.50f, 0.62f, 1f);
            RenderSettings.ambientEquatorColor = new Color(0.30f, 0.34f, 0.36f, 1f);
            RenderSettings.ambientGroundColor = new Color(0.14f, 0.13f, 0.14f, 1f);

            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            camGo.transform.position = new Vector3(24f, 34f, -12f);
            camGo.transform.rotation = Quaternion.Euler(46f, 32f, 0f);
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 1f);
            cam.nearClipPlane = 0.5f;
            cam.farClipPlane = 560f;
            cam.fieldOfView = 38f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;

            var bootGo = new GameObject("PlanetaryConquest_Bootstrap");
            var boot = bootGo.AddComponent<SquadBattleSceneBootstrap>();
            boot.AutoInitializeOnStart = true;
            boot.DefaultIsPlanetaryConquest = true;
            // Sincronizado com as constantes privadas de SquadBattleSceneBootstrap (DefaultTerraNovaPlanetId/Name, DefaultCommanderName).
            boot.DefaultPlanetId = "planet_terra_verde";
            boot.DefaultPlanetName = "Terra Nova";
            boot.DefaultPlanetTier = 1;
            boot.DefaultDifficulty = SquadAiDifficulty.Normal;
            boot.DefaultHeroName = "Comandante ANU";
            boot.DefaultInitialBonusSupply = 0;
            boot.DefaultIsSiegeDefense = false;
            boot.PlaceholderCamera = cam;

            EditorSceneManager.SaveScene(scene, PlanetaryConquestScenePath);
        }
    }
}
