using System;
using System.Collections.Generic;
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
    /// Builder Oficial das 6 cenas <c>.unity</c> dedicadas de Planetas Secretos:
    /// - <c>Scene_Secret_SantuarioEter.unity</c> (<c>planet_secret_aether</c>)
    /// - <c>Scene_Secret_OrbeObsidiana.unity</c> (<c>cosmos_planet_14</c>)
    /// - <c>Scene_Secret_NebulaDraconis.unity</c> (<c>cosmos_planet_17</c>)
    /// - <c>Scene_Secret_TalassaGelada.unity</c> (<c>cosmos_planet_18</c>, <c>GlacialSanctum</c>, <c>Phase8/ice_*</c>)
    /// - <c>Scene_Secret_ForjaEter.unity</c> (<c>cosmos_planet_19</c>)
    /// - <c>Scene_Secret_TronoEstrelas.unity</c> (<c>cosmos_planet_25</c>)
    /// Todos os parametros de <c>fogDensity</c>, <c>fogColor</c>, <c>ambient</c>, <c>backgroundColor</c> e
    /// <c>Main Camera</c> sao lidos 1:1 de <see cref="SecretPlanetSceneCatalog"/>.
    /// </summary>
    public static class SecretPlanetsSceneBuilder
    {
        public const string TalassaGeladaSceneAssetPath = "Assets/Scenes/" + SecretPlanetSceneCatalog.TalassaGeladaSceneName + ".unity";

        private const string ArchonBaseSceneAssetPath = "Assets/Scenes/Scene_ArchonBase.unity";
        private const float BootstrapCameraHeightY = 5.2f;
        private const float BootstrapCameraBackOffsetZ = 11f;

        private static readonly string[] ModelSearchExtensions = { ".fbx", ".prefab", ".obj" };

        private static readonly string[] TalassaGeladaPhase8IceModels =
        {
            "Models/EnvironmentKit/Phase8/ice_aurora_obelisk_beacon",
            "Models/EnvironmentKit/Phase8/ice_crystal_spire_cluster",
            "Models/EnvironmentKit/Phase8/ice_frozen_temple_ruin",
            "Models/EnvironmentKit/Phase8/ice_glacier_arch_cavern"
        };

        [MenuItem("Planet Discover/Planetas Secretos/Build All 6 Secret Planet Scenes")]
        public static void BuildAllSecretPlanetScenesMenu()
        {
            BuildAllSecretPlanetScenes();
        }

        [MenuItem("Planet Discover/Planetas Secretos/Build Talassa Gelada Scene")]
        public static void BuildTalassaGeladaSceneMenu()
        {
            BuildTalassaGeladaScene();
        }

        /// <summary>
        /// Metodo batch executavel via <c>-executeMethod PlanetDiscover.Editor.SecretPlanetsSceneBuilder.BuildAllSecretPlanetScenes</c>.
        /// Gera/atualiza todas as 6 cenas minimas bootstrap com <see cref="SecretPlanetSceneRuntimeController.DefaultPlanetId"/>,
        /// iluminacao/neblina/camera exatas de <see cref="SecretPlanetSceneCatalog"/> e registro no <see cref="EditorBuildSettings"/>.
        /// </summary>
        public static void BuildAllSecretPlanetScenes()
        {
            var specs = SecretPlanetSceneCatalog.GetAll();
            var builtPaths = new List<string>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                var spec = specs[i];
                if (spec == null) continue;
                BuildSecretPlanetSceneInternal(spec, updateBuildSettings: false);
                builtPaths.Add(spec.SceneAssetPath);
            }

            EnsureSecretScenesInBuildSettings(builtPaths);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[SecretPlanetsSceneBuilder] {builtPaths.Count}/{SecretPlanetSceneCatalog.SecretPlanetCount} cenas dedicadas de Planetas Secretos salvas e registradas no EditorBuildSettings.");
        }

        /// <summary>
        /// Gera/atualiza exclusivamente <c>Scene_Secret_TalassaGelada.unity</c> (<c>cosmos_planet_18</c>)
        /// e garante seu registro no <see cref="EditorBuildSettings"/> na ordem canonica do catalogo.
        /// </summary>
        public static void BuildTalassaGeladaScene()
        {
            if (!SecretPlanetSceneCatalog.TryGetByPlanetId(SecretPlanetSceneCatalog.TalassaGeladaPlanetId, out var spec) || spec == null)
            {
                Debug.LogError($"[SecretPlanetsSceneBuilder] Spec ausente em SecretPlanetSceneCatalog para {SecretPlanetSceneCatalog.TalassaGeladaPlanetId}.");
                return;
            }

            BuildSecretPlanetSceneInternal(spec, updateBuildSettings: false);
            EnsureSecretScenesInBuildSettings(GetCanonicalSecretSceneAssetPaths());
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
        }

        public static void BuildSecretPlanetScene(SecretPlanetSceneSpec spec)
        {
            BuildSecretPlanetSceneInternal(spec, updateBuildSettings: true);
        }

        public static Vector3 ComputeBootstrapCameraPosition(SecretPlanetSceneSpec spec)
        {
            if (spec == null) return new Vector3(0f, BootstrapCameraHeightY, -BootstrapCameraBackOffsetZ);
            return new Vector3(spec.SpawnX, BootstrapCameraHeightY, spec.SpawnZ - BootstrapCameraBackOffsetZ);
        }

        public static string[] GetCanonicalSecretSceneAssetPaths()
        {
            var specs = SecretPlanetSceneCatalog.GetAll();
            var paths = new List<string>(specs.Count);
            for (int i = 0; i < specs.Count; i++)
            {
                if (specs[i] != null && !string.IsNullOrWhiteSpace(specs[i].SceneAssetPath))
                    paths.Add(specs[i].SceneAssetPath);
            }
            return paths.ToArray();
        }

        private static void BuildSecretPlanetSceneInternal(SecretPlanetSceneSpec spec, bool updateBuildSettings)
        {
            if (spec == null) return;

            ValidateSpecResources(spec);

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
            camGo.transform.position = ComputeBootstrapCameraPosition(spec);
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

            if (updateBuildSettings)
            {
                EnsureSecretScenesInBuildSettings(new[] { spec.SceneAssetPath });
                AssetDatabase.SaveAssets();
            }

            Debug.Log(
                $"[SecretPlanetsSceneBuilder] Cena salva: {spec.SceneAssetPath} "
                + $"(DefaultPlanetId={spec.PlanetId}, atmo={spec.Atmosphere}, fogD={spec.FogDensity:0.####}, "
                + $"camPos=({camGo.transform.position.x:0.##},{camGo.transform.position.y:0.##},{camGo.transform.position.z:0.##}))");
        }

        private static void EnsureSecretScenesInBuildSettings(IReadOnlyList<string> orderedSecretPaths)
        {
            if (orderedSecretPaths == null || orderedSecretPaths.Count == 0) return;

            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool changed = false;
            int anchorIdx = -1;

            for (int i = 0; i < orderedSecretPaths.Count; i++)
            {
                string path = orderedSecretPaths[i];
                if (string.IsNullOrWhiteSpace(path)) continue;

                int existingIdx = FindSceneIndex(scenes, path);
                if (existingIdx >= 0)
                {
                    if (!scenes[existingIdx].enabled)
                    {
                        scenes[existingIdx].enabled = true;
                        changed = true;
                    }
                    anchorIdx = existingIdx;
                    continue;
                }

                // Ao inserir uma nova cena secreta (ex.: Scene_Secret_TalassaGelada.unity),
                // posiciona junto das demais cenas secretas na ordem exata do catalogo.
                if (anchorIdx >= 0)
                {
                    scenes.Insert(anchorIdx + 1, new EditorBuildSettingsScene(path, true));
                    anchorIdx++;
                }
                else
                {
                    int nextExistingIdx = FindNextExistingSecretIndex(scenes, orderedSecretPaths, i + 1);
                    if (nextExistingIdx >= 0)
                    {
                        scenes.Insert(nextExistingIdx, new EditorBuildSettingsScene(path, true));
                        anchorIdx = nextExistingIdx;
                    }
                    else
                    {
                        int archonIdx = FindSceneIndex(scenes, ArchonBaseSceneAssetPath);
                        if (archonIdx >= 0)
                        {
                            scenes.Insert(archonIdx, new EditorBuildSettingsScene(path, true));
                            anchorIdx = archonIdx;
                        }
                        else
                        {
                            scenes.Add(new EditorBuildSettingsScene(path, true));
                            anchorIdx = scenes.Count - 1;
                        }
                    }
                }
                changed = true;
            }

            if (changed)
            {
                EditorBuildSettings.scenes = scenes.ToArray();
            }
        }

        private static int FindSceneIndex(List<EditorBuildSettingsScene> scenes, string scenePath)
        {
            for (int i = 0; i < scenes.Count; i++)
            {
                if (string.Equals(scenes[i].path, scenePath, StringComparison.OrdinalIgnoreCase))
                    return i;
            }
            return -1;
        }

        private static int FindNextExistingSecretIndex(
            List<EditorBuildSettingsScene> scenes,
            IReadOnlyList<string> orderedSecretPaths,
            int startIndex)
        {
            for (int i = startIndex; i < orderedSecretPaths.Count; i++)
            {
                int found = FindSceneIndex(scenes, orderedSecretPaths[i]);
                if (found >= 0) return found;
            }
            return -1;
        }

        private static void ValidateSpecResources(SecretPlanetSceneSpec spec)
        {
            string resourcesRoot = Path.Combine(Application.dataPath, "Resources");
            if (!Directory.Exists(resourcesRoot)) return;

            CheckResourceModel(resourcesRoot, spec.SceneName, "ExteriorPlanetModelPath", spec.ExteriorPlanetModelPath);
            CheckResourceModel(resourcesRoot, spec.SceneName, "AltarModelPath", spec.AltarModelPath);
            CheckResourceModel(resourcesRoot, spec.SceneName, "GuardianModelPath", spec.GuardianModelPath);
            CheckResourceModel(resourcesRoot, spec.SceneName, "OrbitalPortalModelPath", spec.OrbitalPortalModelPath);
            if (spec.SupportsPlanetaryConquestRts)
                CheckResourceModel(resourcesRoot, spec.SceneName, "ConquestGateModelPath", spec.ConquestGateModelPath);

            if (spec.ScenicProps != null)
            {
                for (int i = 0; i < spec.ScenicProps.Count; i++)
                {
                    var prop = spec.ScenicProps[i];
                    CheckResourceModel(resourcesRoot, spec.SceneName, $"ScenicProps[{prop.PropId}]", prop.PrimaryModelPath);
                }
            }

            if (string.Equals(spec.PlanetId, SecretPlanetSceneCatalog.TalassaGeladaPlanetId, StringComparison.OrdinalIgnoreCase))
            {
                for (int i = 0; i < TalassaGeladaPhase8IceModels.Length; i++)
                {
                    CheckResourceModel(resourcesRoot, spec.SceneName, "Phase8IceFbx", TalassaGeladaPhase8IceModels[i]);
                }
            }
        }

        private static void CheckResourceModel(string resourcesRoot, string sceneName, string label, string resourcePathNoExt)
        {
            if (string.IsNullOrWhiteSpace(resourcePathNoExt))
            {
                Debug.LogWarning($"[SecretPlanetsSceneBuilder] {sceneName}: {label} esta vazio.");
                return;
            }

            string rel = resourcePathNoExt.Replace('/', Path.DirectorySeparatorChar);
            for (int i = 0; i < ModelSearchExtensions.Length; i++)
            {
                if (File.Exists(Path.Combine(resourcesRoot, rel + ModelSearchExtensions[i])))
                    return;
            }

            Debug.LogWarning($"[SecretPlanetsSceneBuilder] {sceneName}: modelo ausente em Resources para {label}: {resourcePathNoExt}");
        }
    }
}
