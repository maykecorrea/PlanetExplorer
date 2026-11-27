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
            bool isTileableNoise = name.Contains("voronoi") || name.Contains("caustics") || name.Contains("smoke") || name.Contains("fluid") || (name.Contains("lightning") && !name.Contains("atlas"));
            bool isDesktopHiRes = name.Contains("atlas") || name.Contains("tactical_field_ring") || name.Contains("vortex_swirl") || name.Contains("sigil");

            imp.textureType = TextureImporterType.Default;
            imp.sRGBTexture = false; // Máscara linear para emissões HDR precisas
            imp.alphaIsTransparency = true;
            imp.mipmapEnabled = true;
            imp.maxTextureSize = isDesktopHiRes ? 1024 : 512;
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

            var fluidTex = Resources.Load<Texture2D>("Textures/VFX/vfx_03b_fluid_wisps");
            var lightTex = Resources.Load<Texture2D>("Textures/VFX/vfx_04_lightning_arc");
            var fieldRingTex = Resources.Load<Texture2D>("Textures/VFX/vfx_tactical_field_ring");
            var vortexSwirlTex = Resources.Load<Texture2D>("Textures/VFX/vfx_vortex_swirl");
            var lightningAtlasTex = Resources.Load<Texture2D>("Textures/VFX/vfx_fractal_lightning_atlas");

            CreateOrUpdateTemplate("Mat_VFX_TacticalGroundField_Template.mat", "PlanetDiscover/VFX/TacticalGroundField", mat =>
            {
                if (fieldRingTex != null) mat.SetTexture("_MainTex", fieldRingTex);
                else if (anuCircleTex != null) mat.SetTexture("_MainTex", anuCircleTex);
                if (vortexSwirlTex != null) mat.SetTexture("_NoiseTex", vortexSwirlTex);
                else if (fluidTex != null) mat.SetTexture("_NoiseTex", fluidTex);
                else if (voronoiTex != null) mat.SetTexture("_NoiseTex", voronoiTex);
                mat.SetColor("_Color", new Color(0.36f, 0.24f, 0.88f, 0.58f));
                mat.SetColor("_BorderColor", new Color(1.6f, 2.5f, 3.8f, 1f));
                mat.SetColor("_AccentColor", new Color(0.55f, 0.82f, 1.8f, 1f));
                mat.SetFloat("_EmissionPower", 2.6f);
                mat.SetFloat("_ExpandProgress", 1f);
                mat.SetFloat("_BorderWidth", 0.028f);
                mat.SetFloat("_InnerRingOffset", 0.055f);
                mat.SetFloat("_PulseWave", 0f);
                mat.SetFloat("_SpinSpeed", 0.32f);
                mat.SetFloat("_DepthFade", 0.45f);
                mat.SetFloat("_Alpha", 1f);
            });

            CreateOrUpdateTemplate("Mat_VFX_RefractionOrb_Template.mat", "PlanetDiscover/VFX/RefractionOrb", mat =>
            {
                if (vortexSwirlTex != null) mat.SetTexture("_NoiseTex", vortexSwirlTex);
                else if (causticsTex != null) mat.SetTexture("_NoiseTex", causticsTex);
                else if (fluidTex != null) mat.SetTexture("_NoiseTex", fluidTex);
                mat.SetColor("_Color", new Color(0.26f, 0.62f, 1.0f, 0.78f));
                mat.SetColor("_RimColor", new Color(1.8f, 2.8f, 4.0f, 1f));
                mat.SetFloat("_FresnelPower", 2.6f);
                mat.SetFloat("_RefractionStrength", 0.028f);
                mat.SetFloat("_EmissionPower", 2.6f);
                mat.SetFloat("_OverloadPulse", 0f);
                mat.SetVector("_ScrollSpeed", new Vector4(0.32f, 0.46f, -0.28f, 0.36f));
                mat.SetFloat("_Alpha", 0.88f);
            });

            CreateOrUpdateTemplate("Mat_VFX_FractalLightningArc_Template.mat", "PlanetDiscover/VFX/FractalLightningArc", mat =>
            {
                if (lightningAtlasTex != null) mat.SetTexture("_MainTex", lightningAtlasTex);
                if (lightTex != null) mat.SetTexture("_NoiseTex", lightTex);
                else if (voronoiTex != null) mat.SetTexture("_NoiseTex", voronoiTex);
                mat.SetColor("_Color", new Color(0.32f, 0.68f, 2.2f, 1f));
                mat.SetColor("_CoreColor", new Color(4.2f, 4.5f, 5.2f, 1f));
                mat.SetFloat("_CoreWidth", 0.22f);
                mat.SetFloat("_EmissionPower", 3.2f);
                mat.SetFloat("_FlickerHz", 22f);
                mat.SetFloat("_TravelStart", 0f);
                mat.SetFloat("_TravelEnd", 1f);
                mat.SetFloat("_UseFlipbook", 0f);
                mat.SetFloat("_FlipbookCols", 4f);
                mat.SetFloat("_FlipbookRows", 2f);
                mat.SetFloat("_FlipbookFps", 18f);
                mat.SetFloat("_Alpha", 1f);
            });

            CreateOrUpdateTemplate("Mat_VFX_StatusOverheadSigil_Template.mat", "PlanetDiscover/VFX/StatusOverheadSigil", mat =>
            {
                if (shockTex != null) mat.SetTexture("_MainTex", shockTex);
                if (smokeTex != null) mat.SetTexture("_NoiseTex", smokeTex);
                mat.SetColor("_Color", new Color(1.0f, 0.88f, 0.45f, 1f));
                mat.SetColor("_CoreColor", new Color(2.8f, 2.7f, 2.4f, 1f));
                mat.SetFloat("_EmissionPower", 2.6f);
                mat.SetFloat("_PulseSpeed", 3.2f);
                mat.SetFloat("_HaloStrength", 0.68f);
                mat.SetFloat("_Alpha", 1f);
            });

            CreateOrUpdateTemplate("Mat_VFX_RealityDistortionWave_Template.mat", "PlanetDiscover/VFX/RealityDistortionWave", mat =>
            {
                if (vortexSwirlTex != null) mat.SetTexture("_NoiseTex", vortexSwirlTex);
                else if (fluidTex != null) mat.SetTexture("_NoiseTex", fluidTex);
                mat.SetColor("_RimColor", new Color(1.6f, 1.85f, 2.4f, 1f));
                mat.SetColor("_InnerTint", new Color(0.45f, 0.72f, 1.15f, 0.35f));
                mat.SetFloat("_DistortionStrength", 0.065f);
                mat.SetFloat("_ChromaticSplit", 0.008f);
                mat.SetFloat("_RingRadius", 0.45f);
                mat.SetFloat("_RingThickness", 0.18f);
                mat.SetFloat("_RimEmission", 1.85f);
                mat.SetFloat("_Alpha", 1f);
            });

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[AAAVfxAssetSetupEditor] 9 Material Templates VFX URP Desktop AAA gerados com sucesso em Assets/Resources/VFX/Materials/!");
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
