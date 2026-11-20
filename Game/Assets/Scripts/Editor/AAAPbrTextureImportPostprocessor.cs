using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Garante importação AAA automática para todas as texturas PBR em Assets/Resources/Textures/PBR/:
    /// - Qualquer arquivo *_normal.png é marcado automaticamente como TextureImporterType.NormalMap
    /// - Anisotropic Filtering 8x, Trilinear, MipMaps ativados e Repeat Seamless
    /// - Resolução ideal para AAA em WebGL (1024px Albedo / 512px Normal) com compressão de alta qualidade!
    /// </summary>
    public class AAAPbrTextureImportPostprocessor : AssetPostprocessor
    {
        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            if (!normalized.Contains("Resources/Textures/PBR/")) return;

            var importer = (TextureImporter)assetImporter;
            bool isNormal = normalized.EndsWith("_normal.png", System.StringComparison.OrdinalIgnoreCase);
            bool isSky = normalized.Contains("/sky_");

            importer.mipmapEnabled = !isSky;
            importer.wrapMode = isSky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = isSky ? 1 : 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;

            if (isNormal)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.maxTextureSize = 512;
                importer.sRGBTexture = false;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 1024;
                importer.sRGBTexture = true;
            }
        }
    }
}
