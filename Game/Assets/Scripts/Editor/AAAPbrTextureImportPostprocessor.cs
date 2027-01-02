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
        private void OnPreprocessModel()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');
            var importer = assetImporter as ModelImporter;
            if (importer == null) return;

            // Garante que todos os prédios 3D e props de Stage01Props e Props exportados do Blender (Z-up)
            // tenham a conversão de eixo assada nos vértices (Y-up nativo Unity, rotação raiz 0,0,0 -> NUNCA tombam 90°!)
            if (normalized.Contains("Resources/Models/Stage01Props/") ||
                normalized.Contains("Resources/Models/Props/"))
            {
                importer.bakeAxisConversion = true;
            }
        }

        private void OnPreprocessTexture()
        {
            if (string.IsNullOrEmpty(assetPath)) return;
            string normalized = assetPath.Replace('\\', '/');

            var importer = (TextureImporter)assetImporter;

            // Ícones de status (fx_*.png, 128 px, usados em billboard no mundo): COM mipmaps + trilinear (escalam com a distância),
            // compressão normal com crunch (arquivos pequenos no WebGL).
            if (normalized.Contains("Resources/Textures/UI/StatusEffects/fx_"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 4;
                importer.maxTextureSize = 128;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.crunchedCompression = true;
                importer.compressionQuality = 80;
                return;
            }

            // Otimização automática para todas as texturas 2D de UI (Zero MipMap blur + Qualidade Máxima sem blocos Crunch)
            if (normalized.Contains("Resources/Textures/UI/"))
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = false;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.anisoLevel = 1;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;

                bool isProtagonistPortrait = normalized.Contains("/Portraits/hero_male") ||
                                             normalized.Contains("/Portraits/hero_female");

                if (normalized.Contains("/StatusEffects/") || normalized.Contains("/Items/") || normalized.Contains("/Bestiary/"))
                    importer.maxTextureSize = 256;
                else if (isProtagonistPortrait)
                    importer.maxTextureSize = 1024;
                else if (normalized.Contains("/Portraits/") || normalized.Contains("/Deities/"))
                    importer.maxTextureSize = 512;
                else if (normalized.Contains("/Loading/") || normalized.Contains("/PlanetaryConquest/"))
                    importer.maxTextureSize = 2048;
                else
                    importer.maxTextureSize = 1024;
                return;
            }

            if (normalized.Contains("Resources/Textures/Weapons/"))
            {
                bool isWeaponNormal = normalized.EndsWith("_normal.png", System.StringComparison.OrdinalIgnoreCase);
                bool isWeaponLinearData =
                    normalized.EndsWith("_metallic.png", System.StringComparison.OrdinalIgnoreCase) ||
                    normalized.EndsWith("_metallic_smoothness.png", System.StringComparison.OrdinalIgnoreCase) ||
                    normalized.EndsWith("_orm.png", System.StringComparison.OrdinalIgnoreCase);
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 1024;
                if (isWeaponNormal)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.sRGBTexture = false;
                    importer.textureCompression = TextureImporterCompression.CompressedHQ;
                    importer.crunchedCompression = false;
                    importer.compressionQuality = 100;
                }
                else
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = !isWeaponLinearData;
                    importer.textureCompression = TextureImporterCompression.Compressed;
                    importer.crunchedCompression = true;
                    importer.compressionQuality = 85;
                }
                return;
            }

            if (normalized.Contains("Resources/Textures/SquadBattle/Models/"))
            {
                bool isSquadNormal = normalized.EndsWith("_normal.png", System.StringComparison.OrdinalIgnoreCase);
                bool isSquadMetallicSmoothness = normalized.EndsWith("_metallic_smoothness.png", System.StringComparison.OrdinalIgnoreCase);
                bool isSquadEmissive = normalized.EndsWith("_emissive.png", System.StringComparison.OrdinalIgnoreCase);

                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.filterMode = FilterMode.Trilinear;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.crunchedCompression = false;
                importer.compressionQuality = 85;

                if (isSquadNormal)
                {
                    importer.textureType = TextureImporterType.NormalMap;
                    importer.sRGBTexture = false;
                    importer.anisoLevel = 8;
                    importer.maxTextureSize = 512;
                }
                else if (isSquadMetallicSmoothness)
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = false;
                    importer.anisoLevel = 4;
                    importer.maxTextureSize = 512;
                }
                else
                {
                    importer.textureType = TextureImporterType.Default;
                    importer.sRGBTexture = true;
                    importer.anisoLevel = 8;
                    importer.maxTextureSize = isSquadEmissive ? 512 : 1024;
                }
                return;
            }

            if (!normalized.Contains("Resources/Textures/PBR/")) return;

            bool isNormal = normalized.EndsWith("_normal.png", System.StringComparison.OrdinalIgnoreCase);
            bool isSky = normalized.Contains("/sky_");

            importer.mipmapEnabled = !isSky;
            importer.wrapMode = isSky ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = isSky ? 1 : 16;

            if (isNormal)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.maxTextureSize = 1024;
                importer.sRGBTexture = false;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;
            }
            else if (isSky)
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 2048;
                importer.sRGBTexture = true;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.crunchedCompression = false;
                importer.compressionQuality = 100;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
                importer.maxTextureSize = 2048;
                importer.sRGBTexture = true;
                importer.textureCompression = TextureImporterCompression.Compressed;
                importer.crunchedCompression = true;
                importer.compressionQuality = 85;
            }
        }
    }
}
