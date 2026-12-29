using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Tipos de superfície da pele cósmica UI Toolkit (<see cref="CosmicSkin"/>). No uGUI o equivalente é <see cref="CosmicNeonStyle"/>.</summary>
    public enum CosmicSurface
    {
        Panel = 0,   // vidro cósmico: nebulosa + estrelas, borda neon com cometas, gemas nos chanfros
        Energy = 1,  // botão de ação: gradiente de energia, faixa de brilho correndo, pulso
        Badge = 2,   // chip / selo pequeno: vidro tingido pela cor de destaque
        Slot = 3,    // slot de item: brilho radial da raridade + borda pulsante
        Divider = 4  // filete neon com losango central
    }

    /// <summary>
    /// Design tokens do tema cósmico (docs: Game/Docs/UI_STYLE_PLAN.md). UM sistema neon só:
    /// paleta-base, espaçamento, chanfro e shader vêm de <see cref="CosmicNeonTheme"/> (feat/cosmic-neon-frame);
    /// aqui ficam só as extensões (ouro/raridade/energia, ícones reais) usadas por uGUI
    /// (<see cref="CosmicNeonGraphic"/> via <see cref="AddNeonBehind"/>) e UI Toolkit (<see cref="CosmicSkin"/>, <see cref="CosmicUi"/>).
    /// Folha única: Resources/UI/CosmicNeon.uss.
    /// Regra do Mayke: nada quadrado, plano, sem aura/energia/cosmos/magia.
    /// </summary>
    public static class CosmicTheme
    {
        /// <summary>Folha única do sistema neon (tokens + componentes pd-neon-* e pd-cosmic-*).</summary>
        public const string UssResource = CosmicNeonTheme.UssResource;

        // ── Cores ──────────────────────────────────────────────────────────────────
        public static readonly Color Void = Hex(0x000000);
        public static readonly Color GlassTop = new Color(0.020f, 0.020f, 0.020f, 0.94f);    // #050505
        public static readonly Color GlassBottom = new Color(0f, 0f, 0f, 0.97f);               // #000000
        public static readonly Color Cyan = CosmicNeonTheme.NeonCyan;
        public static readonly Color Violet = CosmicNeonTheme.NeonViolet;
        public static readonly Color Magenta = Hex(0xE255FF);
        public static readonly Color Gold = Hex(0xFFD36B);
        public static readonly Color GoldDeep = Hex(0xC98A1E);
        public static readonly Color Ember = Hex(0xFF7A3D);
        public static readonly Color Mana = Hex(0x4F9BFF);
        public static readonly Color Life = Hex(0xFF3B5C);
        public static readonly Color TextTitle = CosmicNeonTheme.TextTitle;
        public static readonly Color TextBody = CosmicNeonTheme.TextBody;
        public static readonly Color TextMuted = CosmicNeonTheme.TextMuted;
        public static readonly Color TextOnGold = Hex(0x1A1004);

        // ── Espaço (escala 8/12/16 + 4 para micro) ─────────────────────────────────
        public const float Space4 = 4f;
        public const float Space8 = CosmicNeonTheme.PadS;
        public const float Space12 = CosmicNeonTheme.PadM;
        public const float Space16 = CosmicNeonTheme.PadL;

        // ── Formas ─────────────────────────────────────────────────────────────────
        public const float ChamferPanel = CosmicNeonTheme.PanelChamfer;
        public const float ChamferButton = 10f;
        public const float ChamferBadge = 6f;
        public const float ChamferSlot = 12f;
        public const float BorderPanel = 1.35f;
        public const float BorderSmall = 1.1f;
        public const float GlowPanel = CosmicNeonTheme.PanelGlowPad;
        public const float GlowButton = 9f;
        public const float GlowBadge = 5f;
        public const float GlowSlot = 9f;

        // ── Tipografia (px no canvas 1920×1080) ────────────────────────────────────
        public const int FontTitle = 20;
        public const int FontName = 18;
        public const int FontBody = 13;
        public const int FontSmall = 11;
        public const int FontValue = 14;

        // ── Movimento ──────────────────────────────────────────────────────────────
        public const int RepaintMs = CosmicNeonFrameElement.RepaintIntervalMs;           // ~30 fps nas bordas animadas UITK
        public const float CometSpeed = 0.095f;    // fluxo contínuo mais suave ao redor da borda
        public const float EnterMs = 320f;         // entrada de painel (fade + desce + leve escala)
        public const float StaggerMs = 70f;        // atraso entre linhas na entrada

        // ── Ícones reais do projeto (nada gerado) ──────────────────────────────────
        public const string IconSovereigns = "Textures/UI/panels/loot_screen_04_icon_sovereign_coins";
        public const string IconMetals = "Textures/UI/panels/icon_resource_metal";
        public const string IconMinerals = "Textures/UI/panels/icon_resource_mineral";
        public const string IconOrganic = "Textures/UI/panels/icon_resource_organic";
        public const string IconCrystalDust = "Textures/UI/panels/icon_crystal_dust";
        public const string IconExperience = "Textures/UI/panels/icon_xp";
        public const string IconCosmicOurosEmblem = "Textures/UI/panels/icon_cosmic_ouros_emblem";
        public const string IconSovereignCoin3D = "Textures/UI/panels/icon_sovereign_coin_3d";

        /// <summary>Ícones com fundo preto opaco (sem alpha): mostrar dentro de medalhão redondo.</summary>
        public static bool IconHasOpaqueBackground(string path) => path == IconCrystalDust;

        private static readonly Dictionary<string, Texture2D> _icons = new Dictionary<string, Texture2D>();

        public static Texture2D LoadIcon(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (_icons.TryGetValue(path, out var t) && t != null) return t;
            t = Resources.Load<Texture2D>(path);
            _icons[path] = t;
            return t;
        }

        public static void ResetCachesForTests() => _icons.Clear();

        // ── Raridade (mesma ordem de EquipmentRarityTier) ──────────────────────────
        public static Color RarityColor(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.BossUnique: return Hex(BossUniqueItemRules.HexPrimary);
                case EquipmentRarityTier.Unique: return Hex(0xFFD23C);
                case EquipmentRarityTier.UltraLegendary: return Hex(0xFF8A3C);
                case EquipmentRarityTier.Legendary: return Hex(0xFFC44A);
                case EquipmentRarityTier.Epic: return Hex(0xC27BFF);
                case EquipmentRarityTier.Rare: return Hex(0x4FC8FF);
                default: return Hex(0xB9C9E0);
            }
        }

        public static Color Hex(int rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        /// <summary>Raio de brilho e chanfro padrão por superfície.</summary>
        public static float DefaultChamfer(CosmicSurface s)
        {
            switch (s)
            {
                case CosmicSurface.Energy: return ChamferButton;
                case CosmicSurface.Badge: return ChamferBadge;
                case CosmicSurface.Slot: return ChamferSlot;
                case CosmicSurface.Divider: return 0f;
                default: return ChamferPanel;
            }
        }

        public static float DefaultGlow(CosmicSurface s)
        {
            switch (s)
            {
                case CosmicSurface.Energy: return GlowButton;
                case CosmicSurface.Badge: return GlowBadge;
                case CosmicSurface.Slot: return GlowSlot;
                case CosmicSurface.Divider: return 6f;
                default: return GlowPanel;
            }
        }

        /// <summary>O shader neon único (UI/PD/CosmicNeon) está disponível?</summary>
        public static bool NeonAvailable => CosmicNeonTheme.SharedMaterial != null;

        /// <summary>uGUI: põe uma peça <see cref="CosmicNeonGraphic"/> esticada como PRIMEIRO filho (fundo) de <paramref name="parent"/>.
        /// Retorna null sem shader (quem chama decide o fallback).</summary>
        public static CosmicNeonGraphic AddNeonBehind(Transform parent, CosmicNeonStyle style, string name, float seed = 0f)
        {
            if (parent == null || !NeonAvailable) return null;
            var g = CosmicNeonGraphic.Create(parent, name, style, seed);
            var le = g.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            g.transform.SetAsFirstSibling();
            return g;
        }

        /// <summary>Chanfro nunca passa de ~35% do menor lado (badges pequenos continuam legíveis).</summary>
        public static float ClampChamfer(float chamfer, float width, float height)
        {
            return Mathf.Clamp(chamfer, 0f, Mathf.Max(0f, Mathf.Min(width, height) * 0.35f));
        }
    }
}
