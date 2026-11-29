using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Medidas compartilhadas do cartão de identidade e da barra da party no canto superior esquerdo.
    /// Escala 8/12/16. O cartão cabe no conteúdo (sem folga à direita do Nv. / dos minerais);
    /// as linhas da party têm a mesma largura, alinhadas à esquerda.
    /// </summary>
    public static class HudTopLeftLayout
    {
        public const float Space4 = 4f;
        public const float Space8 = 8f;
        public const float Space12 = 12f;
        public const float Space16 = 16f;

        public const float Margin = Space16;
        public const float Pad = Space8;
        public const float PortraitSize = 100f;
        public const float PortraitTextGap = Space8;
        public const float NameLevelGap = Space8;
        public const float LineGap = 2f;
        public const float StackGap = Space8;

        public const float NameFont = 16f;
        public const float LevelFont = 12f;
        public const float ClassFont = 12f;
        public const float CurrencyFont = 11f;

        public const float NameLineH = 22f;
        public const float ClassLineH = 18f;
        public const float CurrencyLineH = 16f;

        public const float CardHeight = Pad + PortraitSize + Pad;
        public const float TextLeft = Pad + PortraitSize + PortraitTextGap;
        public const float MinCardWidth = 300f;
        public const float MaxCardWidth = 520f;

        /// <summary>Largura atual do cartão (e da party), atualizada quando o texto muda.</summary>
        public static float CurrentCardWidth { get; private set; } = 360f;

        public static float PartyTop => Margin + CardHeight + StackGap;
        public static float PartyWidth => CurrentCardWidth;

        public static float WidthForTextColumn(float textWidth)
        {
            return Mathf.Clamp(TextLeft + Mathf.Max(0f, textWidth) + Pad, MinCardWidth, MaxCardWidth);
        }

        public static void SetCurrentCardWidth(float width)
        {
            CurrentCardWidth = Mathf.Clamp(width, MinCardWidth, MaxCardWidth);
        }

        public static float Preferred(Text text)
        {
            return text != null ? Mathf.Max(1f, text.preferredWidth) : 1f;
        }
    }
}
