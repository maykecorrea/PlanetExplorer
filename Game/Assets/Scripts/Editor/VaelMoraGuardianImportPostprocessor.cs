using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação do boss final da Fase 3 (Assets/Resources/Models/VaelMora/boss_guardiao_cristal.fbx):
    /// rig Legacy (componente Animation, padrão dos monstros), clipes com nome limpo e wrap correto,
    /// LOD0/LOD1/LOD2 pelo sufixo _LODn (LODGroup automático) e texturas PBR em Resources/Textures/VaelMora/Boss/.
    /// </summary>
    public sealed class VaelMoraGuardianImportPostprocessor : AssetPostprocessor
    {
        public const string ModelPath = "Assets/Resources/Models/VaelMora/boss_guardiao_cristal";
        public const string TextureFolder = "Assets/Resources/Textures/VaelMora/Boss/";
        private static readonly string[] Loops = { "Idle", "Walk", "Cast" };

        private bool IsModel => assetPath.Replace("\\", "/").StartsWith(ModelPath, StringComparison.OrdinalIgnoreCase);

        private void OnPreprocessModel()
        {
            if (!IsModel) return;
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
            im.animationCompression = ModelImporterAnimationCompression.KeyframeReductionAndCompression;
            im.skinWeights = ModelImporterSkinWeights.Standard;
        }

        private void OnPreprocessAnimation()
        {
            if (!IsModel) return;
            var im = (ModelImporter)assetImporter;
            var clips = im.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;
            for (int i = 0; i < clips.Length; i++)
            {
                string n = MonsterModelImportPostprocessor.CleanTakeName(clips[i].name);
                bool loop = Array.IndexOf(Loops, n) >= 0;
                clips[i].name = n;
                clips[i].loopTime = loop;
                clips[i].wrapMode = loop ? WrapMode.Loop : (n == "Death" ? WrapMode.ClampForever : WrapMode.Once);
            }
            im.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            string p = assetPath.Replace("\\", "/");
            if (!p.StartsWith(TextureFolder, StringComparison.OrdinalIgnoreCase)) return;
            var ti = (TextureImporter)assetImporter;
            string l = p.ToLowerInvariant();
            ti.textureType = l.Contains("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !(l.Contains("_normal") || l.Contains("_metalsmooth"));
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
        }
    }
}
