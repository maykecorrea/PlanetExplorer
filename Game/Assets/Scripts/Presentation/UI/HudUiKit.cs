using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Utilidades compartilhadas do HUD uGUI.
    /// - <see cref="WhiteSprite"/>: Image do tipo Filled só respeita fillAmount quando tem sprite (sem sprite o uGUI desenha
    ///   o retângulo inteiro). Usa a textura branca embutida do Unity — nenhuma arte nova.
    /// - <see cref="CheapMotion"/>: modo leve (PD_LOWSPEC=1 / -pd-lowspec / render por software) → animações mais baratas.
    /// - Molduras 2D já importadas em Resources/Textures/UI: sempre via RawImage + Texture2D (as texturas não são
    ///   readable e não têm spriteBorder; Sprite.Create é inseguro, exceto o sprite branco embutido acima).
    /// </summary>
    public static class HudUiKit
    {
        public const string TexLoginFieldBar = "Textures/UI/Login/input_login_field_bar";
        public const string TexLoginGoldButton = "Textures/UI/Login/btn_login_gold_primary";
        public const string TexLoginGlassCard = "Textures/UI/Login/frame_login_glass_card";
        public const string TexPrimary9Slice = "Textures/UI/panels/btn_primary_9slice";
        public const string TexPanelMain = "Textures/UI/panels/frame_panel_main";
        public const string TexCardSlot = "Textures/UI/panels/frame_card_slot";

        /// <summary>Padding normalizado L, B, R, T da janela interna da barra de campo do login (1301×200).</summary>
        public static readonly Vector4 InsetLoginFieldBar = new Vector4(0.06f, 0.16f, 0.06f, 0.16f);
        public static readonly Vector4 InsetPanelMain = new Vector4(0.055f, 0.11f, 0.055f, 0.11f);
        public static readonly Vector4 InsetCardSlot = new Vector4(0.090f, 0.090f, 0.088f, 0.090f);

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

        public static Texture2D LoadTexture(string resourcePath)
        {
            return string.IsNullOrEmpty(resourcePath) ? null : Resources.Load<Texture2D>(resourcePath);
        }

        /// <summary>
        /// Aplica a moldura como RawImage em tela cheia do pai. Não usa Sprite.Create.
        /// Devolve null se o pai for nulo; a textura pode ser null se ainda não estiver no projeto.
        /// </summary>
        public static RawImage AddFrame(Transform parent, string resourcePath)
        {
            if (parent == null) return null;
            var tex = LoadTexture(resourcePath);
            var go = new GameObject("FrameArt", typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            go.transform.SetAsFirstSibling();
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var raw = go.GetComponent<RawImage>();
            raw.texture = tex;
            raw.color = Color.white;
            raw.raycastTarget = false;
            return raw;
        }

        /// <summary>
        /// Ancora o filho na janela interna da moldura (L,B,R,T em frações). Independente do tamanho do pai.
        /// </summary>
        public static void PadWithNormalizedInsets(RectTransform rt, Vector4 insetLbrt)
        {
            if (rt == null) return;
            rt.anchorMin = new Vector2(insetLbrt.x, insetLbrt.y);
            rt.anchorMax = new Vector2(1f - insetLbrt.z, 1f - insetLbrt.w);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.pivot = new Vector2(0.5f, 0.5f);
        }

        public static void HideImageIfPresent(GameObject go)
        {
            if (go == null) return;
            var img = go.GetComponent<Image>();
            if (img == null) return;
            img.color = new Color(0f, 0f, 0f, 0f);
        }
    }
}
