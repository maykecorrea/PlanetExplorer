using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação automática dos 4 pets (Assets/Resources/Models/Pets/pet_*.fbx):
    /// - Rig Legacy (componente Animation) para os cães, com clipes Idle/Walk/Run/Sniff em loop.
    /// - Atlas de cores em Resources/Textures/Pets sem mipmaps (evita sangrar cores da paleta).
    /// </summary>
    public class PetModelImportPostprocessor : AssetPostprocessor
    {
        private const string PetModelsFolder = "Assets/Resources/Models/Pets/";
        private const string PetTexturesFolder = "Assets/Resources/Textures/Pets/";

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
