using PlanetDiscover.Core.Combat;
using UnityEngine;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Paleta única das resistências elementais e dos números de dano flutuantes.
    /// Os 5 elementos do painel (Fogo, Gelo, Veneno, Raio, Cósmico) usam exatamente
    /// as cores que o painel de resistências já exibia; branco é exclusivo do dano físico.
    /// Cura e MP ficam em tons próprios, distintos do veneno e do gelo.
    /// </summary>
    public static class ElementalColorPalette
    {
        // Cores literais do painel "RESISTÊNCIAS ELEMENTAIS" (SplitCharacterModalPanel.Attributes).
        public const int FireRgb = 0xFF6B35;
        public const int IceRgb = 0x52D6FF;
        public const int PoisonRgb = 0x7AE552;
        public const int LightningRgb = 0xA77BFF;
        public const int CosmicRgb = 0xE255FF; // CosmicTheme.Magenta
        public const int HealRgb = 0x4DFFC6;   // menta brilhante, distinto de Poison 0x7AE552
        public const int ManaRgb = 0x4F9BFF;   // CosmicTheme.Mana
        public const int IncomingDamageRgb = 0xFF3B3B;     // vermelho vívido (dano recebido pelo jogador/aliados)
        public const int IncomingDamageCritRgb = 0xFF1424; // carmesim intenso (crítico recebido pelo jogador/aliados)

        public static readonly Color Fire = Hex(FireRgb);
        public static readonly Color Ice = Hex(IceRgb);
        public static readonly Color Poison = Hex(PoisonRgb);
        public static readonly Color Lightning = Hex(LightningRgb);
        public static readonly Color Cosmic = Hex(CosmicRgb);
        public static readonly Color Physical = Color.white;
        public static readonly Color Heal = Hex(HealRgb);
        public static readonly Color Mana = Hex(ManaRgb);
        public static readonly Color IncomingDamage = Hex(IncomingDamageRgb);
        public static readonly Color IncomingDamageCrit = Hex(IncomingDamageCritRgb);

        // Elementos extras do combate (não aparecem no painel de 5 resistências).
        public static readonly Color Water = new Color(0.12f, 0.65f, 0.88f, 1f);
        public static readonly Color Earth = new Color(0.78f, 0.55f, 0.25f, 1f);
        public static readonly Color Wind = new Color(0.52f, 0.94f, 0.76f, 1f);
        public static readonly Color Light = new Color(1.00f, 0.94f, 0.60f, 1f);
        public static readonly Color Dark = new Color(0.68f, 0.34f, 0.98f, 1f);
        public static readonly Color Dodge = new Color(0.82f, 0.86f, 0.92f, 1f);
        public static readonly Color Block = new Color(0.54f, 0.82f, 0.98f, 1f);
        public static readonly Color Status = new Color(0.91f, 0.85f, 0.63f, 1f); // âmbar, não magenta cósmico

        // Tipo de dano da skill (Físico/Mágico/Misto) — tokens únicos em PDDesignSystem.
        public static readonly Color TypePhysical = PlanetDiscover.Presentation.UI.PDDesignSystem.DamagePhysical;
        public static readonly Color TypeMagical = PlanetDiscover.Presentation.UI.PDDesignSystem.DamageMagical;
        public static readonly Color TypeMixed = PlanetDiscover.Presentation.UI.PDDesignSystem.DamageMixed;

        public static Color Hex(int rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        public static Color ForResistance(ElementalResistanceSlot slot)
        {
            switch (slot)
            {
                case ElementalResistanceSlot.Fire: return Fire;
                case ElementalResistanceSlot.Ice: return Ice;
                case ElementalResistanceSlot.Poison: return Poison;
                case ElementalResistanceSlot.Lightning: return Lightning;
                default: return Cosmic;
            }
        }

        public static Color ForElement(ElementType element)
        {
            switch (element)
            {
                case ElementType.Fire: return Fire;
                case ElementType.Ice: return Ice;
                case ElementType.Lightning: return Lightning;
                case ElementType.Water: return Water;
                case ElementType.Earth: return Earth;
                case ElementType.Wind: return Wind;
                case ElementType.Light: return Light;
                case ElementType.Dark: return Dark;
                case ElementType.Cosmic: return Cosmic;
                default: return Physical;
            }
        }

        public static Color ForPopupKind(DamagePopupKind kind)
        {
            switch (kind)
            {
                case DamagePopupKind.Physical: return Physical;
                case DamagePopupKind.Ice: return Ice;
                case DamagePopupKind.Lightning: return Lightning;
                case DamagePopupKind.Poison: return Poison;
                case DamagePopupKind.Fire: return Fire;
                case DamagePopupKind.Water: return Water;
                case DamagePopupKind.Earth: return Earth;
                case DamagePopupKind.Wind: return Wind;
                case DamagePopupKind.Light: return Light;
                case DamagePopupKind.Dark: return Dark;
                case DamagePopupKind.Cosmic: return Cosmic;
                case DamagePopupKind.Heal: return Heal;
                case DamagePopupKind.Mana: return Mana;
                case DamagePopupKind.Dodge: return Dodge;
                case DamagePopupKind.Block: return Block;
                case DamagePopupKind.Status: return Status;
                case DamagePopupKind.TypePhysical: return TypePhysical;
                case DamagePopupKind.TypeMagical: return TypeMagical;
                case DamagePopupKind.TypeMixed: return TypeMixed;
                case DamagePopupKind.IncomingEnemyDamage: return IncomingDamage;
                case DamagePopupKind.IncomingEnemyCrit: return IncomingDamageCrit;
                default: return Physical;
            }
        }

        /// <summary>Crítico: clareia o mesmo matiz (sem puxar para ouro). Físico já é branco e permanece branco.</summary>
        public static Color BrightenSameHue(Color color, float towardWhite)
        {
            if (towardWhite <= 0f) return color;
            Color c = Color.Lerp(color, Color.white, Mathf.Clamp01(towardWhite));
            c.a = color.a;
            return c;
        }
    }
}
