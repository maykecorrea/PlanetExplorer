using System;
using System.Collections.Generic;
using System.IO;
using PlanetDiscover.Core.World;
using PlanetDiscover.Presentation;
using PlanetDiscover.Presentation.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Builder Oficial 3D AAA do Hangar Espacial 360° (<c>Assets/Scenes/Scene_Hangar_360.unity</c>):
    /// - Configura automaticamente mapas normais (<c>*_normal.png</c>) em <c>Resources/Textures/Hangar/</c>
    ///   e transparência alfa dos sprites de UI em <c>Resources/Textures/UI/Hangar/</c>.
    /// - Instancia o modelo completo fechado em 360° (<c>Models/Hangar/hangar_360_interior.fbx</c>) com
    ///   materiais URP PBR persistidos em <c>Resources/Materials/Hangar/</c>, colisores e câmera orbital 360°.
    /// - Adiciona <see cref="HangarInteriorRuntimeController"/> e registra a cena no <c>EditorBuildSettings</c>.
    /// </summary>
    public static class HangarSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Scene_Hangar_360.unity";
        private const string MaterialsDir = "Assets/Resources/Materials/Hangar";

        [Serializable]
        private sealed class HangarMatManifestEntry
        {
            public string name;
            public string materialName;
            public string albedo;
            public string normal;
            public string metallicMap;
            public string emissive;
            public float[] baseColor;
            public float metallic;
            public float smoothness;
            public float alpha;
            public string blendMode;
            public float[] emissionColor;
            public float emissionStrength;
        }

        [Serializable]
        private sealed class HangarMatManifestDoc
        {
            public string roomKey;
            public int materialCount;
            public HangarMatManifestEntry[] items;
        }

        [MenuItem("Planet Discover/Scenes/Build Hangar 360 Scene")]
        public static void BuildHangar360SceneMenu()
        {
            BuildHangar360SceneInternal();
        }

        public static void BuildHangar360SceneBatch()
        {
            BuildHangar360SceneInternal();
            Debug.Log("[HangarSceneBuilder] BUILD_HANGAR_360_OK");
            if (Application.isBatchMode)
                EditorApplication.Exit(0);
        }

        public static void BuildHangar360SceneInternal()
        {
            Directory.CreateDirectory(MaterialsDir);
            ConfigureHangarNormalMaps();
            ConfigureHangarUiTextures();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.20f, 0.23f, 0.28f);
            RenderSettings.fog = false;

            // Câmera principal (posição inicial olhando Norte para o Caça, Forja, Mesa Tática e Comporta)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f, 1f);
            cam.fieldOfView = 52f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 120f;
            camGo.AddComponent<AudioListener>();
            var urpCam = camGo.AddComponent<UniversalAdditionalCameraData>();
            urpCam.renderPostProcessing = true;
            camGo.transform.position = new Vector3(0f, 2.49f, 12.15f);
            camGo.transform.LookAt(new Vector3(0f, 1.55f, HangarInteriorGridData.HeroRunwaySpawnZ), Vector3.up);

            UguiEventSystemBootstrap.Ensure();

            // Instancia modelo completo 360° do Hangar + materiais URP
            var prefab = Resources.Load<GameObject>(HangarInteriorGridData.ModelResourcePath);
            if (prefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
                if (inst == null) inst = UnityEngine.Object.Instantiate(prefab);
                inst.name = "hangar_360_interior_Room3D";
                inst.transform.position = Vector3.zero;
                inst.transform.rotation = Quaternion.identity;

                var matMap = LoadOrBuildHangarMaterials();
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    var shared = r.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        if (shared[i] == null) continue;
                        string clean = shared[i].name.Replace(" (Instance)", "").Trim();
                        int dot = clean.IndexOf('.');
                        string baseClean = dot > 0 ? clean.Substring(0, dot) : clean;
                        if ((matMap.TryGetValue(clean, out var m) || matMap.TryGetValue(baseClean, out m)) && m != null)
                        {
                            shared[i] = m;
                            changed = true;
                        }
                    }
                    if (changed) r.sharedMaterials = shared;
                    r.shadowCastingMode = ShadowCastingMode.On;
                    r.receiveShadows = true;
                }

                foreach (var mf in inst.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh != null && mf.gameObject.GetComponent<Collider>() == null)
                        mf.gameObject.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                }
            }
            else
            {
                Debug.LogWarning($"[HangarSceneBuilder] FBX ausente em Resources/{HangarInteriorGridData.ModelResourcePath}");
            }

            // Controlador Runtime do Hangar 360°
            var ctrlGo = new GameObject("Hangar360_Runtime");
            var ctrl = ctrlGo.AddComponent<HangarInteriorRuntimeController>();
            ctrl.HangarCamera = cam;

            EnsureSceneInBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveScene(scene, ScenePath);
            Debug.Log($"[HangarSceneBuilder] Cena 360° AAA salva em {ScenePath}.");
        }

        private static Dictionary<string, Material> LoadOrBuildHangarMaterials()
        {
            var dict = new Dictionary<string, Material>(StringComparer.OrdinalIgnoreCase);
            string jsonPath = Path.Combine(Application.dataPath, "Resources", "Textures", "Hangar", "hangar_360_interior_materials.json");
            if (!File.Exists(jsonPath)) return dict;

            var doc = JsonUtility.FromJson<HangarMatManifestDoc>(File.ReadAllText(jsonPath));
            if (doc?.items == null) return dict;

            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            foreach (var e in doc.items)
            {
                string key = !string.IsNullOrEmpty(e.materialName) ? e.materialName : e.name;
                if (string.IsNullOrEmpty(key)) continue;

                string matPath = $"{MaterialsDir}/{key}.mat";
                var existing = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                var mat = existing != null ? existing : new Material(urpLit) { name = key };
                mat.shader = urpLit;
                mat.enableInstancing = true;

                float alpha = e.alpha > 0.001f ? Mathf.Clamp01(e.alpha) : 1f;
                Texture2D alb = LoadTex(e.albedo);
                Texture2D nrm = LoadTex(e.normal);
                Texture2D met = LoadTex(e.metallicMap);
                Texture2D emi = LoadTex(e.emissive);

                if (alb != null)
                {
                    if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", alb);
                    mat.mainTexture = alb;
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
                }
                else if (e.baseColor != null && e.baseColor.Length >= 3)
                {
                    Color bc = new Color(e.baseColor[0], e.baseColor[1], e.baseColor[2], alpha);
                    if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", bc);
                    mat.color = bc;
                }

                if (nrm != null && mat.HasProperty("_BumpMap"))
                {
                    mat.EnableKeyword("_NORMALMAP");
                    mat.SetTexture("_BumpMap", nrm);
                }

                if (met != null && mat.HasProperty("_MetallicGlossMap"))
                {
                    mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                    mat.SetTexture("_MetallicGlossMap", met);
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", 1f);
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness > 0.05f ? e.smoothness : 0.65f));
                }
                else
                {
                    if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", Mathf.Clamp01(e.metallic));
                    if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", Mathf.Clamp01(e.smoothness));
                }

                if (emi != null && mat.HasProperty("_EmissionMap"))
                {
                    mat.EnableKeyword("_EMISSION");
                    mat.SetTexture("_EmissionMap", emi);
                    float emiScale = Mathf.Clamp(e.emissionStrength > 0.05f ? e.emissionStrength * 0.55f : 1.15f, 0.55f, 2.8f);
                    mat.SetColor("_EmissionColor", Color.white * emiScale);
                }
                else if (e.emissionStrength > 0.01f && e.emissionColor != null && e.emissionColor.Length >= 3 && mat.HasProperty("_EmissionColor"))
                {
                    mat.EnableKeyword("_EMISSION");
                    float emiScale = Mathf.Clamp(e.emissionStrength * 0.48f, 0.40f, 2.6f);
                    mat.SetColor("_EmissionColor", new Color(e.emissionColor[0], e.emissionColor[1], e.emissionColor[2]) * emiScale);
                }

                if (existing == null) AssetDatabase.CreateAsset(mat, matPath);
                else EditorUtility.SetDirty(mat);
                dict[key] = mat;
            }
            return dict;
        }

        private static Texture2D LoadTex(string rel)
        {
            if (string.IsNullOrEmpty(rel)) return null;
            string norm = rel.Replace('\\', '/').TrimStart('/');
            string path = $"Assets/Resources/{norm}.png";
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path) ?? Resources.Load<Texture2D>(norm);
        }

        private static void ConfigureHangarNormalMaps()
        {
            string dir = Path.Combine(Application.dataPath, "Resources", "Textures", "Hangar");
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*_normal.png", SearchOption.AllDirectories))
            {
                string rel = "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (imp != null && imp.textureType != TextureImporterType.NormalMap)
                {
                    imp.textureType = TextureImporterType.NormalMap;
                    imp.SaveAndReimport();
                }
            }
        }

        private static void ConfigureHangarUiTextures()
        {
            string dir = Path.Combine(Application.dataPath, "Resources", "Textures", "UI", "Hangar");
            if (!Directory.Exists(dir)) return;
            foreach (string file in Directory.GetFiles(dir, "*.png", SearchOption.AllDirectories))
            {
                string rel = "Assets" + file.Substring(Application.dataPath.Length).Replace('\\', '/');
                var imp = AssetImporter.GetAtPath(rel) as TextureImporter;
                if (imp == null) continue;
                bool changed = false;
                if (!imp.alphaIsTransparency) { imp.alphaIsTransparency = true; changed = true; }
                if (imp.mipmapEnabled) { imp.mipmapEnabled = false; changed = true; }
                if (changed) imp.SaveAndReimport();
            }
        }

        private static void EnsureSceneInBuildSettings(string scenePath)
        {
            var list = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            int idx = list.FindIndex(s => string.Equals(s.path, scenePath, StringComparison.OrdinalIgnoreCase));
            if (idx < 0)
            {
                list.Add(new EditorBuildSettingsScene(scenePath, true));
                EditorBuildSettings.scenes = list.ToArray();
            }
            else if (!list[idx].enabled)
            {
                list[idx].enabled = true;
                EditorBuildSettings.scenes = list.ToArray();
            }
        }
    }
}
