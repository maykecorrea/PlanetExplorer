using PlanetDiscover.Presentation.Party;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Estilo único para NOMES de personagens (heróis, party, cabeçalhos): fonte ornamental cósmica do projeto
    /// (Resources/Fonts/PlanetDiscoverCosmicTitle.ttf = Cinzel Decorative Bold, SIL OFL 1.1) em dourado neon,
    /// com contorno escuro e brilho dourado — legível e coerente com a UI neon-dourada.
    /// </summary>
    public static class CosmicNameStyle
    {
        public static readonly Color NameGold = new Color(1f, 0.90f, 0.58f, 1f);
        public static readonly Color NameOutline = new Color(0.06f, 0.035f, 0.01f, 1f);
        public static readonly Color NameGlow = new Color(1f, 0.74f, 0.22f, 0.85f);

        public static Font DisplayFont => PartyUiKit.TitleFont;

        /// <summary>Aplica a fonte de exibição, contorno e brilho a um label de nome.</summary>
        public static void Apply(Label label, float fontSize)
        {
            if (label == null) return;
            var f = DisplayFont;
            if (f != null) label.style.unityFontDefinition = new StyleFontDefinition(FontDefinition.FromFont(f));
            label.style.fontSize = fontSize;
            label.style.unityFontStyleAndWeight = FontStyle.Normal; // a fonte já é Bold nativa (sem negrito sintético borrado)
            label.style.color = NameGold;
            label.style.letterSpacing = Mathf.Max(0.5f, fontSize * 0.04f);
            label.style.unityTextOutlineWidth = Mathf.Clamp(fontSize * 0.045f, 0.6f, 1.6f);
            label.style.unityTextOutlineColor = NameOutline;
            label.style.textShadow = new TextShadow { offset = Vector2.zero, blurRadius = Mathf.Max(6f, fontSize * 0.5f), color = NameGlow };
        }
    }
}
