using System;
using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Importação automática AAA dos 11 planetas 3D originais (Assets/Resources/Models/Planets/planet_1..11.fbx)
    /// e das texturas PBR 2K reutilizáveis em Assets/Resources/Textures/Planets/
    /// (*_albedo.png, *_normal.png, *_emissive.png, planet_clouds_realistic.png).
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
            importer.meshCompression = ModelImporterMeshCompression.Low;
        }

        private void OnPreprocessTexture()
        {
            string norm = assetPath.Replace("\\", "/");
            if (!norm.StartsWith(PlanetTexturesFolder, StringComparison.OrdinalIgnoreCase)) return;

            var importer = (TextureImporter)assetImporter;
            bool isSecretPack = norm.IndexOf("/SecretPlanet/", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isNormal = norm.EndsWith("_normal.png", StringComparison.OrdinalIgnoreCase);
            bool isLinearMask = norm.EndsWith("_mask.png", StringComparison.OrdinalIgnoreCase)
                             || norm.EndsWith("_ao_cavity.png", StringComparison.OrdinalIgnoreCase);
            bool isTransparentVfx = norm.EndsWith("_ribbon.png", StringComparison.OrdinalIgnoreCase)
                                 || norm.EndsWith("_ring.png", StringComparison.OrdinalIgnoreCase)
                                 || norm.EndsWith("planet_clouds_realistic.png", StringComparison.OrdinalIgnoreCase);
            bool isLegacyTex = norm.EndsWith("_tex.png", StringComparison.OrdinalIgnoreCase);

            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 16;
            importer.wrapModeU = TextureWrapMode.Repeat;
            importer.wrapModeV = isSecretPack ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = isLegacyTex ? 2048 : 4096;

            if (isNormal)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.sRGBTexture = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;
                // Equirectangular / triplanar normal maps wrap cleanly in U and V
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Repeat;
            }
            else if (isLinearMask)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = false;
                importer.alphaIsTransparency = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Repeat;
            }
            else if (isTransparentVfx)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;
                importer.wrapModeU = TextureWrapMode.Repeat;
                importer.wrapModeV = TextureWrapMode.Clamp;
            }
            else
            {
                // 4K UHD AAA planet albedo & emissive: BC7 HQ compression, zero lossy Crunch artifacts!
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;
            }
        }
    }
}
