using System.Collections.Generic;
using PlanetDiscover.Core.Items;
using UnityEngine;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>Tipos de superfície do tema cósmico. Mesmos valores no shader UI/PD/CosmicAura (uv3.x).</summary>
    public enum CosmicSurface
    {
        Panel = 0,   // vidro cósmico: nebulosa + estrelas, borda neon com cometas, gemas nos chanfros
        Energy = 1,  // botão de ação: gradiente de energia, faixa de brilho correndo, pulso
        Badge = 2,   // chip / selo pequeno: vidro tingido pela cor de destaque
        Slot = 3,    // slot de item: brilho radial da raridade + borda pulsante
        Divider = 4  // filete neon com losango central
    }

    /// <summary>
    /// Design tokens do tema cósmico (docs: Game/Docs/UI_STYLE_PLAN.md). Fonte única para uGUI
    /// (<see cref="CosmicAuraGraphic"/>), UI Toolkit (<see cref="CosmicAuraFrame"/>, <see cref="CosmicUi"/>)
    /// e a folha Resources/UI/CosmicTheme.uss (mesmos hex).
    /// Regra do Mayke: nada quadrado, plano, sem aura/energia/cosmos/magia.
    /// </summary>
    public static class CosmicTheme
    {
        public const string UssResource = "UI/CosmicTheme";
        public const string ShaderResource = "Shaders/UI/UI_CosmicAura";
        public const string ShaderName = "UI/PD/CosmicAura";

        // ── Cores ──────────────────────────────────────────────────────────────────
        public static readonly Color Void = Hex(0x04060F);
        public static readonly Color GlassTop = new Color(0.075f, 0.086f, 0.196f, 0.90f);    // #131632
        public static readonly Color GlassBottom = new Color(0.024f, 0.031f, 0.090f, 0.94f); // #060817
        public static readonly Color Cyan = Hex(0x36E0FF);
        public static readonly Color Violet = Hex(0x8A5CFF);
        public static readonly Color Magenta = Hex(0xE255FF);
        public static readonly Color Gold = Hex(0xFFD36B);
        public static readonly Color GoldDeep = Hex(0xC98A1E);
        public static readonly Color Ember = Hex(0xFF7A3D);
        public static readonly Color Mana = Hex(0x4F9BFF);
        public static readonly Color Life = Hex(0xFF3B5C);
        public static readonly Color TextTitle = Hex(0xEAF7FF);
        public static readonly Color TextBody = Hex(0xC4D2EC);
        public static readonly Color TextMuted = Hex(0x8A97B8);
        public static readonly Color TextOnGold = Hex(0x1A1004);

        // ── Espaço (escala 8/12/16 + 4 para micro) ─────────────────────────────────
        public const float Space4 = 4f;
        public const float Space8 = 8f;
        public const float Space12 = 12f;
        public const float Space16 = 16f;

        // ── Formas ─────────────────────────────────────────────────────────────────
        public const float ChamferPanel = 14f;
        public const float ChamferButton = 10f;
        public const float ChamferBadge = 6f;
        public const float ChamferSlot = 12f;
        public const float BorderPanel = 1.6f;
        public const float BorderSmall = 1.2f;
        public const float GlowPanel = 18f;
        public const float GlowButton = 14f;
        public const float GlowBadge = 8f;
        public const float GlowSlot = 14f;

        // ── Tipografia (px no canvas 1920×1080) ────────────────────────────────────
        public const int FontTitle = 20;
        public const int FontName = 18;
        public const int FontBody = 13;
        public const int FontSmall = 11;
        public const int FontValue = 14;

        // ── Movimento ──────────────────────────────────────────────────────────────
        public const int RepaintMs = 33;           // ~30 fps nas bordas animadas UITK
        public const float CometSpeed = 0.12f;     // voltas por segundo do cometa da borda
        public const float EnterMs = 320f;         // entrada de painel (fade + desce + leve escala)
        public const float StaggerMs = 70f;        // atraso entre linhas na entrada

        // ── Ícones reais do projeto (nada gerado) ──────────────────────────────────
        public const string IconSovereigns = "Textures/UI/panels/loot_screen_04_icon_sovereign_coins";
        public const string IconMetals = "Textures/UI/panels/icon_resource_metal";
        public const string IconMinerals = "Textures/UI/panels/icon_resource_mineral";
        public const string IconCrystalDust = "Textures/UI/panels/icon_crystal_dust";
        public const string IconExperience = "Textures/UI/panels/icon_xp";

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

        /// <summary>Chanfro nunca passa de ~35% do menor lado (badges pequenos continuam legíveis).</summary>
        public static float ClampChamfer(float chamfer, float width, float height)
        {
            return Mathf.Clamp(chamfer, 0f, Mathf.Max(0f, Mathf.Min(width, height) * 0.35f));
        }
    }
}
