using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação do boss final da Fase 3 (Assets/Resources/Models/VaelMora/boss_guardiao_cristal.fbx):
    /// rig Legacy (componente Animation, padrão dos monstros), clipes com nome limpo e wrap correto,
    /// LOD0/LOD1/LOD2 pelo sufixo _LODn (LODGroup automático) e texturas PBR em Resources/Textures/VaelMora/Boss/.
    /// Chamado de dentro do MonsterModelImportPostprocessor (um AssetPostprocessor novo mudaria o hash de
    /// importação e reimportaria todas as texturas/modelos do projeto).
    /// </summary>
    public static class VaelMoraGuardianImportPostprocessor
    {
        public const string ModelPath = "Assets/Resources/Models/VaelMora/boss_guardiao_cristal";
        public const string TextureFolder = "Assets/Resources/Textures/VaelMora/Boss/";
        public const string UiFolder = "Assets/Resources/Textures/VaelMora/UI/";
        private static readonly string[] Loops = { "Idle", "Walk", "Cast" };

        private static bool IsModel(string assetPath) => assetPath.Replace("\\", "/").StartsWith(ModelPath, StringComparison.OrdinalIgnoreCase);

        public static bool PreprocessModel(string assetPath, AssetImporter assetImporter)
        {
            if (!IsModel(assetPath)) return false;
            var im = (ModelImporter)assetImporter;
            im.bakeAxisConversion = false;
            im.animationType = ModelImporterAnimationType.Legacy;
            im.importAnimation = true;
            im.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            im.materialImportMode = ModelImporterMaterialImportMode.None;
            im.importCameras = false; im.importLights = false;
            im.isReadable = false;
            im.meshCompression = ModelImporterMeshCompression.Off;
            im.importBlendShapes = false;
            im.optimizeMeshPolygons = true; im.optimizeMeshVertices = true;
            im.importNormals = ModelImporterNormals.Calculate;
            im.normalSmoothingAngle = 60f;
            im.animationCompression = ModelImporterAnimationCompression.KeyframeReductionAndCompression;
            im.skinWeights = ModelImporterSkinWeights.Standard;
            return true;
        }

        public static bool PreprocessAnimation(string assetPath, AssetImporter assetImporter)
        {
            if (!IsModel(assetPath)) return false;
            var im = (ModelImporter)assetImporter;
            var clips = im.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return true;
            for (int i = 0; i < clips.Length; i++)
            {
                string n = MonsterModelImportPostprocessor.CleanTakeName(clips[i].name);
                bool loop = Array.IndexOf(Loops, n) >= 0;
                clips[i].name = n;
                clips[i].loopTime = loop;
                clips[i].wrapMode = loop ? WrapMode.Loop : (n == "Death" ? WrapMode.ClampForever : WrapMode.Once);
            }
            im.clipAnimations = clips;
            return true;
        }

        public static bool PreprocessTexture(string assetPath, AssetImporter assetImporter)
        {
            string p = assetPath.Replace("\\", "/");
            var ti = (TextureImporter)assetImporter;
            if (p.StartsWith(UiFolder, StringComparison.OrdinalIgnoreCase))
            {   // arte de HUD do Mayke: sem redimensionar NPOT (9-slice exato), sem mip, alpha limpo
                ti.textureType = TextureImporterType.Default; ti.npotScale = TextureImporterNPOTScale.None; ti.mipmapEnabled = false;
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.sRGBTexture = true;
                ti.maxTextureSize = 2048; ti.textureCompression = TextureImporterCompression.Uncompressed;
                return true;
            }
            if (!p.StartsWith(TextureFolder, StringComparison.OrdinalIgnoreCase)) return false;
            string l = p.ToLowerInvariant();
            ti.textureType = l.Contains("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !(l.Contains("_normal") || l.Contains("_metalsmooth"));
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            return true;
        }
    }
}
