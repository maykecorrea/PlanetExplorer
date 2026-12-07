using UnityEditor;
using UnityEngine;

namespace PlanetDiscover.Editor
{
    /// <summary>
    /// Ícones de item (Resources/Textures/UI/Items): impede o "espremido" dos ícones.
    /// Com nPOTScale = ToNearest a Unity re-escala texturas não-potência-de-2 (ex.: 143×256 → 128×256), a largura/altura
    /// do Texture2D deixa de ser a real e o ScaleToFit desenha o ícone com a proporção errada. Aqui forçamos Non-Power-of-2 = None,
    /// teto de 512 px (arte grande do tooltip) e alpha como transparência (arte sem fundo, sem halo escuro nas bordas).
    /// </summary>
    public sealed class ItemIconImportGuard : AssetPostprocessor
    {
        public const string Root = "Assets/Resources/Textures/UI/Items/";

        private void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Root, System.StringComparison.OrdinalIgnoreCase)) return;
            if (!(assetImporter is TextureImporter ti) || ti.textureType != TextureImporterType.Default) return;
            ti.npotScale = TextureImporterNPOTScale.None;
            if (assetPath.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase)) ti.alphaIsTransparency = true;
            var def = ti.GetDefaultPlatformTextureSettings();
            if (def.maxTextureSize < 512)
            {
                def.maxTextureSize = 512;
                ti.SetPlatformTextureSettings(def);
            }
        }
    }
}
