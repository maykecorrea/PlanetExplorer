using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Aplica as molduras 2D oficiais (as mesmas do cartão de login) em cartões, botões e keycaps.
    /// Classes USS reutilizáveis pela HUD: <c>pd-frame-card</c>, <c>pd-frame-btn-gold</c>,
    /// <c>pd-frame-btn-ghost</c>, <c>pd-frame-keycap</c>, <c>pd-has-art-bg</c>.
    /// </summary>
    public static class PdOrnateFrameStyle
    {
        public const string CardArt = "frame_login_glass_card";
        public const string GoldButtonArt = "btn_login_gold_primary";
        public const string GhostButtonArt = "input_login_field_bar";
        public const string KeycapArt = "frame_card_slot";

        // Fatias em pixels da textura, para preservar os ornamentos dos cantos ao redimensionar.
        public const int CardSliceLeft = 88;
        public const int CardSliceRight = 88;
        public const int CardSliceTop = 96;
        public const int CardSliceBottom = 80;
        public const int CardPadX = 72;
        public const int CardPadTop = 92;
        public const int CardPadBottom = 88;
        public const int ButtonHeight = 60;
        public const int ButtonFontSize = 16;
        public const int KeycapSize = 70;
        public const int KeycapFontSize = 17;
        public const int PadGlyphSize = 50;
        public const int PadGlyphFontSize = 14;
        public const int SummaryKeycapSize = 34;
        public const int SummaryKeycapFontSize = 16;
        public const int SummaryPadGlyphSize = 28;
        public const int SummaryPadGlyphFontSize = 12;

        public const int GoldBtnSliceLeft = 160;
        public const int GoldBtnSliceRight = 160;
        public const int GoldBtnSliceTop = 80;
        public const int GoldBtnSliceBottom = 80;

        public const int GhostBtnSliceLeft = 90;
        public const int GhostBtnSliceRight = 90;
        public const int GhostBtnSliceTop = 40;
        public const int GhostBtnSliceBottom = 40;

        public const int KeycapSlice = 48;

        public static void ApplyCard(VisualElement el, Texture2D tex)
        {
            if (el == null || tex == null) return;
            el.AddToClassList("pd-frame-card");
            el.AddToClassList("pd-has-art-bg");
            ApplySliced(el, tex, CardSliceLeft, CardSliceRight, CardSliceTop, CardSliceBottom);
            el.style.paddingLeft = CardPadX;
            el.style.paddingRight = CardPadX;
            el.style.paddingTop = CardPadTop;
            el.style.paddingBottom = CardPadBottom;
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderLeftWidth = 0;
            el.style.borderRightWidth = 0;
            el.style.backgroundColor = Color.clear;
        }

        public static void ApplyGoldButton(Button btn, Texture2D tex)
        {
            if (btn == null || tex == null) return;
            btn.AddToClassList("pd-frame-btn-gold");
            btn.AddToClassList("pd-has-art-bg");
            // Mesmo tratamento do login: estica a placa de ouro (9-slice estoura em botões compactos).
            ApplyStretched(btn, tex);
            StyleFramedButton(btn, PDDesignSystem.GoldTextDark, ButtonHeight);
        }

        public static void ApplyGhostButton(Button btn, Texture2D tex)
        {
            if (btn == null || tex == null) return;
            btn.AddToClassList("pd-frame-btn-ghost");
            btn.AddToClassList("pd-has-art-bg");
            ApplyStretched(btn, tex);
            StyleFramedButton(btn, PDDesignSystem.GoldTitle, ButtonHeight);
        }

        public static void ApplyPadGlyph(VisualElement el, Texture2D tex)
        {
            ApplyKeycap(el, tex, PadGlyphSize, PadGlyphFontSize);
            if (el == null) return;
            el.AddToClassList("pd-keycap-pad");
            el.AddToClassList("pd-tut-pad-glyph");
            el.style.opacity = 0.78f;
        }

        public static void ApplyKeycap(VisualElement el, Texture2D tex, int size = 0, int fontSize = 0)
        {
            if (el == null || tex == null) return;
            if (size <= 0) size = KeycapSize;
            if (fontSize <= 0) fontSize = KeycapFontSize;
            el.AddToClassList("pd-frame-keycap");
            el.AddToClassList("pd-has-art-bg");
            // frame_card_slot é quadrado: estica de forma uniforme.
            ApplyStretched(el, tex);
            el.style.backgroundColor = Color.clear;
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderLeftWidth = 0;
            el.style.borderRightWidth = 0;
            el.style.fontSize = fontSize;
            string labelText = (el as Label)?.text ?? "";
            int minW = size;
            if (labelText.Length > 2)
            {
                int perChar = size <= SummaryKeycapSize ? 8 : Mathf.Max(12, fontSize - 3);
                int pad = size <= SummaryKeycapSize ? 16 : 28;
                minW = Mathf.Max(size, labelText.Length * perChar + pad);
            }
            el.style.minWidth = minW;
            el.style.width = StyleKeyword.Auto;
            el.style.flexShrink = 0;
            el.style.height = size;
            el.style.minHeight = size;
            el.style.paddingLeft = 8;
            el.style.paddingRight = 8;
            el.style.paddingTop = 0;
            el.style.paddingBottom = 0;
            el.style.unityTextAlign = TextAnchor.MiddleCenter;
            el.style.whiteSpace = WhiteSpace.NoWrap;
            el.style.overflow = Overflow.Visible;
        }

        public static void ApplyStretched(VisualElement el, Texture2D tex)
        {
            if (el == null || tex == null) return;
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.backgroundColor = Color.clear;
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            el.style.unitySliceLeft = 0;
            el.style.unitySliceRight = 0;
            el.style.unitySliceTop = 0;
            el.style.unitySliceBottom = 0;
        }

        public static void ApplySliced(
            VisualElement el, Texture2D tex,
            int sliceL, int sliceR, int sliceT, int sliceB)
        {
            el.style.backgroundImage = new StyleBackground(tex);
            el.style.backgroundColor = Color.clear;
            el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            el.style.unitySliceLeft = sliceL;
            el.style.unitySliceRight = sliceR;
            el.style.unitySliceTop = sliceT;
            el.style.unitySliceBottom = sliceB;
        }

        private static void StyleFramedButton(Button btn, Color label, float height)
        {
            // Remove classes de botão chapado com background-color/borda para nunca vazar nos cantos chanfrados da arte 2D
            btn.RemoveFromClassList("pd-btn-gold");
            btn.RemoveFromClassList("pd-btn-ghost");
            btn.RemoveFromClassList("pd-btn-primary");
            btn.RemoveFromClassList("pd-btn-secondary");
            btn.RemoveFromClassList("pd-btn-sapphire");
            btn.RemoveFromClassList("pd-btn-neutral");
            btn.RemoveFromClassList("pd-btn-danger");

            btn.style.backgroundColor = Color.clear;
            btn.style.unityBackgroundImageTintColor = Color.white;
            btn.style.borderTopWidth = 0;
            btn.style.borderBottomWidth = 0;
            btn.style.borderLeftWidth = 0;
            btn.style.borderRightWidth = 0;
            btn.style.borderTopColor = Color.clear;
            btn.style.borderBottomColor = Color.clear;
            btn.style.borderLeftColor = Color.clear;
            btn.style.borderRightColor = Color.clear;
            btn.style.borderTopLeftRadius = 0;
            btn.style.borderTopRightRadius = 0;
            btn.style.borderBottomLeftRadius = 0;
            btn.style.borderBottomRightRadius = 0;
            btn.style.height = height;
            btn.style.minHeight = height;
            btn.style.minWidth = 150;
            btn.style.fontSize = ButtonFontSize;
            btn.style.paddingLeft = 28;
            btn.style.paddingRight = 28;
            btn.style.paddingTop = 0;
            btn.style.paddingBottom = 0;
            btn.style.marginTop = 0;
            btn.style.marginBottom = 0;
            btn.style.color = label;
            btn.style.unityTextAlign = TextAnchor.MiddleCenter;
            btn.style.unityFontStyleAndWeight = FontStyle.Bold;
            btn.style.whiteSpace = WhiteSpace.NoWrap;
            btn.style.overflow = Overflow.Hidden;
        }
    }
}
