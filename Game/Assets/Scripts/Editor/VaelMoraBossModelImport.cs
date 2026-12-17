using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação dos modelos reais dos Guardiões da Fase 3 (Assets/Resources/Models/VaelMora/Bosses/*.fbx: Árvore Ancestral,
    /// Serpente Cósmica, Rei Glob, soldados lanceiro/mago): rig Legacy (componente Animation), LOD0/1/2 pelo sufixo _LODn,
    /// sem materiais embutidos (o runtime monta o URP Lit com as texturas de Resources/Textures/VaelMora/Bosses/), blend shapes
    /// só no Glob (Squash/Stretch/Inflate do corpo mole). Chamado de dentro do MonsterModelImportPostprocessor: um
    /// AssetPostprocessor novo mudaria o hash de importação e reimportaria o projeto inteiro.
    /// </summary>
    public static class VaelMoraBossModelImport
    {
        public const string ModelFolder = "Assets/Resources/Models/VaelMora/Bosses/";
        public const string TextureFolder = "Assets/Resources/Textures/VaelMora/Bosses/";
        /// <summary>Clipes em loop; Death e o Açoite (galho preso no chão) seguram o último quadro.</summary>
        public static readonly string[] Loops = { "Idle", "Walk", "Swim", "CerneAberto", "MarteloDown" };
        public static readonly string[] Holds = { "Death", "Acoite" };

        private static bool Under(string assetPath, string folder) => assetPath.Replace("\\", "/").StartsWith(folder, StringComparison.OrdinalIgnoreCase);

        public static bool PreprocessModel(string assetPath, AssetImporter assetImporter)
        {
            if (!Under(assetPath, ModelFolder)) return false;
            var im = (ModelImporter)assetImporter;
            im.bakeAxisConversion = false;
            im.animationType = ModelImporterAnimationType.Legacy;
            im.importAnimation = true;
            im.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            im.materialImportMode = ModelImporterMaterialImportMode.None;
            im.importCameras = false; im.importLights = false;
            im.isReadable = false;
            im.meshCompression = ModelImporterMeshCompression.Off;
            im.importBlendShapes = assetPath.IndexOf("rei_glob", StringComparison.OrdinalIgnoreCase) >= 0;
            im.optimizeMeshPolygons = true; im.optimizeMeshVertices = true;
            im.importNormals = ModelImporterNormals.Calculate;
            im.normalSmoothingAngle = 60f;
            im.animationCompression = ModelImporterAnimationCompression.KeyframeReductionAndCompression;
            im.skinWeights = ModelImporterSkinWeights.Standard;
            return true;
        }

        public static WrapMode WrapFor(string clip) => Array.IndexOf(Loops, clip) >= 0 ? WrapMode.Loop : Array.IndexOf(Holds, clip) >= 0 ? WrapMode.ClampForever : WrapMode.Once;

        public static bool PreprocessAnimation(string assetPath, AssetImporter assetImporter)
        {
            if (!Under(assetPath, ModelFolder)) return false;
            var im = (ModelImporter)assetImporter;
            var clips = im.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return true;
            for (int i = 0; i < clips.Length; i++)
            {
                string n = MonsterModelImportPostprocessor.CleanTakeName(clips[i].name);
                clips[i].name = n;
                clips[i].wrapMode = WrapFor(n);
                clips[i].loopTime = clips[i].wrapMode == WrapMode.Loop;
            }
            im.clipAnimations = clips;
            return true;
        }

        public static bool PreprocessTexture(string assetPath, AssetImporter assetImporter)
        {
            if (!Under(assetPath, TextureFolder)) return false;
            var ti = (TextureImporter)assetImporter;
            string l = assetPath.ToLowerInvariant();
            ti.textureType = l.Contains("_normal") ? TextureImporterType.NormalMap : TextureImporterType.Default;
            ti.sRGBTexture = !(l.Contains("_normal") || l.Contains("_metalsmooth"));
            ti.alphaSource = l.Contains("_metalsmooth") ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 2048;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            return true;
        }
    }
}
