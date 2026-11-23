using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Configurador automático do Pipeline VFX 3D AAA (WebGL2-Safe):
    /// 1. Importa as 14 texturas Flow 512x512 em Resources/Textures/VFX/ como máscaras limpas (Repeat p/ ruídos, Clamp p/ decals/bursts).
    /// 2. Importa os 10 meshes modulares Blender em Resources/Models/VFX/ sem materiais duplicados.
    /// 3. Gera os 4 Material Templates em Resources/VFX/Materials/ vinculando os 4 Master Shaders HLSL URP (anti-stripping WebGL!).
    /// </summary>
    public sealed class AAAVfxAssetSetupEditor : AssetPostprocessor
    {
        private const string VfxTexPrefix = "Assets/Resources/Textures/VFX/";
        private const string VfxModelPrefix = "Assets/Resources/Models/VFX/";
        private const string VfxMatDir = "Assets/Resources/VFX/Materials";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(VfxTexPrefix, StringComparison.OrdinalIgnoreCase))
                return;

            var imp = (TextureImporter)assetImporter;
            string name = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool isTileableNoise = name.Contains("voronoi") || name.Contains("caustics") || name.Contains("smoke") || name.Contains("fluid") || name.Contains("lightning");

            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false; // Máscara linear para emissões HDR precisas
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = 512;
            imp.wrapMode = isTileableNoise ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            imp.filterMode = FilterMode.Bilinear;
            imp.textureCompression = TextureImporterCompression.Compressed;
        }

        private void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(VfxModelPrefix, StringComparison.OrdinalIgnoreCase))
                return;

            var imp = (ModelImporter)assetImporter;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.importAnimation = false;
            imp.importCameras = false;
            imp.importLights = false;
            imp.isReadable = false;
            imp.meshCompression = ModelImporterMeshCompression.Medium;
            imp.optimizeMeshPolygons = true;
            imp.optimizeMeshVertices = true;
            imp.importNormals = ModelImporterNormals.Import;
        }

        [MenuItem("Planet Discover/VFX AAA/Gerar 4 Material Templates URP (Anti-Stripping WebGL)")]
        public static void GenerateAAAVfxMaterialTemplates()
        {
            if (!AssetDatabase.IsValidFolder("Assets/Resources/VFX"))
                AssetDatabase.CreateFolder("Assets/Resources", "VFX");
            if (!AssetDatabase.IsValidFolder(VfxMatDir))
                AssetDatabase.CreateFolder("Assets/Resources/VFX", "Materials");

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

            var slashTex = Resources.Load<Texture2D>("Textures/VFX/vfx_01_slash_brush");
            var voronoiTex = Resources.Load<Texture2D>("Textures/VFX/vfx_02_voronoi_energy");
            var causticsTex = Resources.Load<Texture2D>("Textures/VFX/vfx_02b_caustics_fine");
            var smokeTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03_smoke_dissolve");
            var anuCircleTex = Resources.Load<Texture2D>("Textures/VFX/vfx_05_anu_circle");
            var shockTex = Resources.Load<Texture2D>("Textures/VFX/vfx_07_impact_star");

            CreateOrUpdateTemplate("Mat_VFX_ErosionSlash_Template.mat", "PlanetDiscover/VFX/ErosionSlash", mat =>
            {
                if (slashTex != null) mat.SetTexture("_MainTex", slashTex);
                if (smokeTex != null) mat.SetTexture("_NoiseTex", smokeTex);
                mat.SetColor("_Color", new Color(0.32f, 0.90f, 1.0f, 1f));
                mat.SetColor("_CoreColor", new Color(3.0f, 3.0f, 3.2f, 1f));
                mat.SetFloat("_EmissionPower", 2.8f);
                mat.SetFloat("_Dissolve", 0f);
                mat.SetFloat("_EdgeSoftness", 0.14f);
                mat.SetVector("_PanSpeed", new Vector4(0f, 0f, 0.75f, 0.30f));
                mat.SetVector("_NoiseScale", new Vector4(2.2f, 2.2f, 0f, 0f));
                mat.SetFloat("_Alpha", 1f);
            });

            CreateOrUpdateTemplate("Mat_VFX_EnergyFresnel_Template.mat", "PlanetDiscover/VFX/EnergyFresnel", mat =>
            {
                if (causticsTex != null) mat.SetTexture("_NoiseTex", causticsTex);
                else if (voronoiTex != null) mat.SetTexture("_NoiseTex", voronoiTex);
                mat.SetColor("_Color", new Color(0.28f, 0.85f, 1.0f, 1f));
                mat.SetColor("_RimColor", new Color(2.4f, 2.7f, 3.2f, 1f));
                mat.SetFloat("_FresnelPower", 2.4f);
                mat.SetFloat("_EmissionPower", 2.4f);
                mat.SetVector("_ScrollSpeed", new Vector4(0.24f, 0.38f, -0.20f, 0.30f));
                mat.SetVector("_Tiling", new Vector4(2.4f, 2.4f, 0f, 0f));
                mat.SetFloat("_Alpha", 0.90f);
            });

            CreateOrUpdateTemplate("Mat_VFX_GroundRuneDecal_Template.mat", "PlanetDiscover/VFX/GroundRuneDecal", mat =>
            {
                if (anuCircleTex != null) mat.SetTexture("_MainTex", anuCircleTex);
                if (voronoiTex != null) mat.SetTexture("_NoiseTex", voronoiTex);
                mat.SetColor("_Color", new Color(1.0f, 0.84f, 0.32f, 1f));
                mat.SetColor("_AccentColor", new Color(2.8f, 2.4f, 1.6f, 1f));
                mat.SetFloat("_EmissionPower", 2.6f);
                mat.SetFloat("_SpinSpeed", 0.70f);
                mat.SetFloat("_PulseSpeed", 3.2f);
                mat.SetFloat("_Dissolve", 0f);
                mat.SetFloat("_Alpha", 1f);
            });

            CreateOrUpdateTemplate("Mat_VFX_ShockwaveRing_Template.mat", "PlanetDiscover/VFX/ShockwaveRing", mat =>
            {
                if (shockTex != null) mat.SetTexture("_MainTex", shockTex);
                if (voronoiTex != null) mat.SetTexture("_NoiseTex", voronoiTex);
                mat.SetColor("_Color", new Color(1.0f, 0.88f, 0.45f, 1f));
                mat.SetColor("_CoreColor", new Color(3.6f, 3.6f, 3.6f, 1f));
                mat.SetFloat("_EmissionPower", 3.2f);
                mat.SetFloat("_DistortStrength", 0.035f);
                mat.SetFloat("_Dissolve", 0f);
                mat.SetFloat("_Alpha", 1f);
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AAAVfxAssetSetupEditor] 4 Material Templates VFX URP gerados com sucesso em Assets/Resources/VFX/Materials/!");
        }

        private static void CreateOrUpdateTemplate(string fileName, string shaderName, Action<Material> configure)
        {
            Shader sh = Shader.Find(shaderName);
            if (sh == null)
            {
                Debug.LogError($"[AAAVfxAssetSetupEditor] Shader '{shaderName}' nao encontrado! Verifique compilacao HLSL.");
                return;
            }

            string path = $"{VfxMatDir}/{fileName}";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(sh);
                configure?.Invoke(mat);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = sh;
                configure?.Invoke(mat);
                EditorUtility.SetDirty(mat);
            }
        }
    }
}
