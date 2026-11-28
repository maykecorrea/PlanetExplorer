using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Utilidades compartilhadas do HUD uGUI.
    /// - <see cref="WhiteSprite"/>: Image do tipo Filled só respeita fillAmount quando tem sprite (sem sprite o uGUI desenha
    ///   o retângulo inteiro). Usa a textura branca embutida do Unity — nenhuma arte nova.
    /// - <see cref="CheapMotion"/>: modo leve (PD_LOWSPEC=1 / -pd-lowspec / render por software) → animações mais baratas.
    /// </summary>
    public static class HudUiKit
    {
        private static Sprite _whiteSprite;

        public static Sprite WhiteSprite
        {
            get
            {
                if (_whiteSprite == null)
                {
                    var tex = Texture2D.whiteTexture;
                    _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    _whiteSprite.name = "PD_HudWhiteSprite";
                }
                return _whiteSprite;
            }
        }

        public static bool CheapMotion => PerformanceProfile.IsLowSpec;
    }
}
