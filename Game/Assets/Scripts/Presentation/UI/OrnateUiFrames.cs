using PlanetDiscover.Core.Items;
using UnityEngine;
using UnityEngine.UIElements;

namespace PlanetDiscover.Presentation.UI
{
    /// <summary>
    /// Molduras ornamentadas reutilizáveis (login, HUD, loot feed).
    /// Usa a arte 2D já existente em Resources/Textures/UI — as mesmas do cartão de login
    /// e dos slots de despojos. O worker que reframes o HUD em fix/login-text-center
    /// deve reutilizar estas constantes, as classes USS <c>pd-ornate-*</c> e estes Apply*.
    /// </summary>
    public static class OrnateUiFrames
    {
        // Barra fina do campo de login (ouro + gema ciano nas pontas).
        public const string SlimRowArtName = "input_login_field_bar";
        public const string SlimRowResourcePath = "Textures/UI/Login/input_login_field_bar";
        public const string SlimRowUssClass = "pd-ornate-row";

        public const string ItemSlotUssClass = "pd-ornate-item-slot";
        public const string ItemSlotGlowUssClass = "pd-ornate-slot-glow";
        public const string ItemSlotCommonArt = "loot_slot_tier1_common";
        public const string ItemSlotRareArt = "loot_slot_tier2_rare";
        public const string ItemSlotEpicArt = "loot_slot_tier3_epic";
        public const string ItemSlotLegendaryArt = "loot_slot_tier4_legendary";
        public const string ItemSlotCommonPath = "Textures/UI/panels/loot_slot_tier1_common";
        public const string ItemSlotRarePath = "Textures/UI/panels/loot_slot_tier2_rare";
        public const string ItemSlotEpicPath = "Textures/UI/panels/loot_slot_tier3_epic";
        public const string ItemSlotLegendaryPath = "Textures/UI/panels/loot_slot_tier4_legendary";

        /// <summary>
        /// Ícone de XP em Resources/Textures/UI/panels/icon_xp.
        /// <see cref="Load"/> já resolve este path (com cache). Se a textura não
        /// carregar, o chamador deve usar o placeholder dele; não substituir por
        /// pot_xp_boost (poção) nem por loot_screen_05 (cristal de alma da vitória).
        /// </summary>
        public const string ExperienceIconResourcePath = "Textures/UI/panels/icon_xp";

        public const float SlimRowHeight = 44f;
        /// <summary>
        /// Borda interna da gema ciano na arte 1301 px, quando a barra é esticada
        /// na largura do feed (380): 76/1301 * 380 ≈ 22 px.
        /// </summary>
        public const float SlimRowArtSourceWidth = 1301f;
        public const float SlimRowGemInnerSourcePx = 76f;
        public const float SlimRowGemClearance = 8f;
        public const float SlimRowPadLeft = 30f;
        public const float SlimRowPadRight = 30f;
        public static float SlimRowGemInset(float rowWidth) =>
            rowWidth * (SlimRowGemInnerSourcePx / SlimRowArtSourceWidth);

        public static float SlimRowPaddingForWidth(float rowWidth) =>
            SlimRowGemInset(rowWidth) + SlimRowGemClearance;

        public const float ItemSlotSize = 34f;
        public const float ItemSlotIconInset = 2f;   // ~6% de folga; a arte preenche o slot
        public const float ItemSlotGlowInset = 5f;

        private static readonly Texture2D[] Cache = new Texture2D[8];
        private static readonly string[] CacheKeys =
        {
            SlimRowResourcePath,
            ItemSlotCommonPath,
            ItemSlotRarePath,
            ItemSlotEpicPath,
            ItemSlotLegendaryPath,
            ExperienceIconResourcePath
        };

        public static string ItemSlotArtName(EquipmentRarityTier tier)
        {
            return tier switch
            {
                EquipmentRarityTier.Unique         => ItemSlotLegendaryArt,
                EquipmentRarityTier.UltraLegendary => ItemSlotLegendaryArt,
                EquipmentRarityTier.Legendary      => ItemSlotLegendaryArt,
                EquipmentRarityTier.Epic           => ItemSlotEpicArt,
                EquipmentRarityTier.Rare           => ItemSlotRareArt,
                _                                  => ItemSlotCommonArt
            };
        }

        public static string ItemSlotResourcePathFor(EquipmentRarityTier tier)
        {
            return tier switch
            {
                EquipmentRarityTier.Unique         => ItemSlotLegendaryPath,
                EquipmentRarityTier.UltraLegendary => ItemSlotLegendaryPath,
                EquipmentRarityTier.Legendary      => ItemSlotLegendaryPath,
                EquipmentRarityTier.Epic           => ItemSlotEpicPath,
                EquipmentRarityTier.Rare           => ItemSlotRarePath,
                _                                  => ItemSlotCommonPath
            };
        }

        public static string ItemSlotRarityUssClass(EquipmentRarityTier tier)
        {
            return tier switch
            {
                EquipmentRarityTier.Unique         => "pd-ornate-item-slot--legendary",
                EquipmentRarityTier.UltraLegendary => "pd-ornate-item-slot--legendary",
                EquipmentRarityTier.Legendary      => "pd-ornate-item-slot--legendary",
                EquipmentRarityTier.Epic           => "pd-ornate-item-slot--epic",
                EquipmentRarityTier.Rare           => "pd-ornate-item-slot--rare",
                _                                  => "pd-ornate-item-slot--common"
            };
        }

        public static Texture2D Load(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            for (int i = 0; i < CacheKeys.Length; i++)
            {
                if (CacheKeys[i] != resourcePath) continue;
                if (Cache[i] == null) Cache[i] = Resources.Load<Texture2D>(resourcePath);
                return Cache[i];
            }
            return Resources.Load<Texture2D>(resourcePath);
        }

        public static void ApplySlimRowFrame(VisualElement el)
        {
            if (el == null) return;
            el.AddToClassList(SlimRowUssClass);
            el.AddToClassList("pd-loot-feed-row");
            var tex = Load(SlimRowResourcePath);
            if (tex != null)
            {
                el.style.backgroundImage = new StyleBackground(tex);
                el.style.backgroundColor = Color.clear;
                el.style.backgroundSize = new BackgroundSize(Length.Percent(100), Length.Percent(100));
            }
            else
            {
                el.style.backgroundColor = new Color(0.045f, 0.075f, 0.145f, 0.96f);
            }
            el.style.borderTopWidth = 0;
            el.style.borderBottomWidth = 0;
            el.style.borderLeftWidth = 0;
            el.style.borderRightWidth = 0;
            el.style.borderTopLeftRadius = 0;
            el.style.borderTopRightRadius = 0;
            el.style.borderBottomLeftRadius = 0;
            el.style.borderBottomRightRadius = 0;
            el.style.paddingLeft = SlimRowPadLeft;
            el.style.paddingRight = SlimRowPadRight;
            el.style.paddingTop = 0;
            el.style.paddingBottom = 0;
            el.style.height = SlimRowHeight;
        }

        public static void ApplyItemSlotFrame(VisualElement slot, VisualElement glow, EquipmentRarityTier tier, Color rarityGlow)
        {
            if (slot == null) return;
            slot.AddToClassList(ItemSlotUssClass);
            slot.RemoveFromClassList("pd-ornate-item-slot--common");
            slot.RemoveFromClassList("pd-ornate-item-slot--rare");
            slot.RemoveFromClassList("pd-ornate-item-slot--epic");
            slot.RemoveFromClassList("pd-ornate-item-slot--legendary");
            slot.AddToClassList(ItemSlotRarityUssClass(tier));

            var tex = Load(ItemSlotResourcePathFor(tier));
            if (tex != null)
            {
                slot.style.backgroundImage = new StyleBackground(tex);
                slot.style.backgroundColor = Color.clear;
                slot.style.unityBackgroundScaleMode = ScaleMode.ScaleToFit;
            }
            else
            {
                slot.style.backgroundImage = StyleKeyword.None;
                slot.style.backgroundColor = new Color(0.03f, 0.04f, 0.07f, 0.95f);
            }
            slot.style.borderTopWidth = 0;
            slot.style.borderBottomWidth = 0;
            slot.style.borderLeftWidth = 0;
            slot.style.borderRightWidth = 0;

            if (glow == null) return;
            glow.AddToClassList(ItemSlotGlowUssClass);
            glow.style.backgroundColor = Color.clear;   // sem placa/disco preenchido atrás da arte; fica só o anel fino de raridade
            glow.style.borderTopColor = new Color(rarityGlow.r, rarityGlow.g, rarityGlow.b, 0.70f);
            glow.style.borderBottomColor = new Color(rarityGlow.r, rarityGlow.g, rarityGlow.b, 0.70f);
            glow.style.borderLeftColor = new Color(rarityGlow.r, rarityGlow.g, rarityGlow.b, 0.70f);
            glow.style.borderRightColor = new Color(rarityGlow.r, rarityGlow.g, rarityGlow.b, 0.70f);
        }

        public static void ResetTextureCacheForTests()
        {
            for (int i = 0; i < Cache.Length; i++) Cache[i] = null;
        }
    }
}
