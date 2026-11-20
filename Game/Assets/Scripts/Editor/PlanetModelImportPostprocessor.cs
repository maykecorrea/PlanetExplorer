using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação automática dos 11 planetas 3D (Assets/Resources/Models/Planets/planet_1..11.fbx)
    /// e seus atlas de textura em Assets/Resources/Textures/Planets/.
    /// </summary>
    public class PlanetModelImportPostprocessor : AssetPostprocessor
    {
        private const string PlanetModelsFolder = "Assets/Resources/Models/Planets/";
        private const string PlanetTexturesFolder = "Assets/Resources/Textures/Planets/";

        private void OnPreprocessModel()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(PlanetModelsFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (ModelImporter)assetImporter;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importAnimation = false;
            importer.importCameras = false;
            importer.importLights = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.isReadable = false;
        }

        private void OnPreprocessTexture()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(PlanetTexturesFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (TextureImporter)assetImporter;
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 512;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
