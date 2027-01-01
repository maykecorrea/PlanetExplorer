using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação automática de todos os pets (Assets/Resources/Models/Pets/pet_*.fbx):
    /// - Rig Legacy (componente Animation) com clipes Idle/Walk/Run/Sniff/Idle2 em loop e Action em Once.
    /// - Atlas de cores em Resources/Textures/Pets sem mipmaps (evita sangrar cores da paleta) e PBR linear/sRGB.
    /// </summary>
    public class PetModelImportPostprocessor : AssetPostprocessor
    {
        private const string PetModelsFolder = "Assets/Resources/Models/Pets/";
        private const string PetTexturesFolder = "Assets/Resources/Textures/Pets/";
        private const string PetPbrTexturesFolder = "Assets/Resources/Textures/Pets/PBR/";

        private static readonly string[] LoopClips = { "Idle", "Walk", "Run", "Sniff", "Idle2" };

        private void OnPreprocessModel()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(PetModelsFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.Legacy;
            importer.importAnimation = true;
            importer.generateAnimations = ModelImporterGenerateAnimations.GenerateAnimations;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importCameras = false;
            importer.importLights = false;
            importer.isReadable = false;
        }

        private void OnPreprocessAnimation()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(PetModelsFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;
            var clips = importer.defaultClipAnimations;
            if (clips == null || clips.Length == 0) return;

            for (int i = 0; i < clips.Length; i++)
            {
                string shortName = PetClipShortName(clips[i].name);
                bool loop = Array.IndexOf(LoopClips, shortName) >= 0;
                clips[i].name = shortName;
                clips[i].loopTime = loop;
                clips[i].wrapMode = loop ? WrapMode.Loop : WrapMode.Once;
            }
            importer.clipAnimations = clips;
        }

        private void OnPreprocessTexture()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(PetTexturesFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (TextureImporter)assetImporter;
            if (norm.StartsWith(PetPbrTexturesFolder, StringComparison.OrdinalIgnoreCase))
            {
                string lower = norm.ToLowerInvariant();
                if (lower.EndsWith("_normal.png"))
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.sRGBTexture = false;
                }
                else if (lower.EndsWith("_metallic.png"))
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false;
                }
                else
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = true;
                }
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Bilinear;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.maxTextureSize = 512;
                importer.textureCompression = TextureImporterCompression.Compressed;
                return;
            }

            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }

        public static string PetClipShortName(string takeName)
        {
            if (string.IsNullOrEmpty(takeName)) return takeName;
            int bar = takeName.LastIndexOf('|');
            return bar >= 0 ? takeName.Substring(bar + 1) : takeName;
        }
    }
}
