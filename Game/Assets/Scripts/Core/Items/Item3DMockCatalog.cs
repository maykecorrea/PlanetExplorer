using System;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Silhueta 3D procedural usada automaticamente para qualquer item do catálogo que ainda não tenha
    /// um arquivo <c>.fbx/.glb/.prefab</c> próprio em <c>Resources/Models/</c>.
    /// C# puro (zero UnityEngine) — compartilhado pelo Visualizador 3D de UI e pelos Drops 3D no chão.
    /// </summary>
    public enum Item3DMockShape
    {
        GenericCrate = 0,
        WeaponBlade = 1,
        WeaponHeavy = 2,
        WeaponRanged = 3,
        WeaponArcane = 4,
        Shield = 5,
        ArmorChest = 6,
        ArmorHelmet = 7,
        ArmorGloves = 8,
        ArmorLegs = 9,
        ArmorBoots = 10,
        JewelryRing = 11,
        JewelryNecklace = 12,
        Backpack = 13,
        ShipModule = 14,
        PetCompanion = 15,
        PotionFlask = 16,
        FoodDish = 17,
        GemCrystal = 18,
        OreIngot = 19,
        SeedPouch = 20,
        MonsterTrophy = 21
    }

    public readonly struct Item3DMockPalette
    {
        public readonly uint PrimaryRgb;
        public readonly uint TrimRgb;
        public readonly uint EmissiveRgb;
        public readonly float Metallic;
        public readonly float Smoothness;

        public Item3DMockPalette(uint primaryRgb, uint trimRgb, uint emissiveRgb, float metallic, float smoothness)
        {
            PrimaryRgb = primaryRgb;
            TrimRgb = trimRgb;
            EmissiveRgb = emissiveRgb;
            Metallic = metallic;
            Smoothness = smoothness;
        }
    }

    /// <summary>
    /// Regras determinísticas de forma e paleta PBR para os mocks 3D universais de itens.
    /// </summary>
    public static class Item3DMockCatalog
    {
        public static Item3DMockShape ResolveMockShape(ItemDefinition def, string fallbackItemId = null)
        {
            string id = (def != null && !string.IsNullOrWhiteSpace(def.Id) ? def.Id : fallbackItemId ?? string.Empty)
                .Trim()
                .ToLowerInvariant();

            if (def != null)
            {
                // 1) Equipamentos por slot / tipo de arma
                switch (def.EquipSlot)
                {
                    case EquipmentSlot.Shield:
                        return Item3DMockShape.Shield;
                    case EquipmentSlot.Weapon:
                    case EquipmentSlot.HiddenWeapon:
                        return ResolveWeaponShape(def.WeaponKind, id);
                    case EquipmentSlot.Armor:
                        return Item3DMockShape.ArmorChest;
                    case EquipmentSlot.Headpiece:
                        return Item3DMockShape.ArmorHelmet;
                    case EquipmentSlot.Gloves:
                    case EquipmentSlot.Forearm:
                    case EquipmentSlot.Arm:
                        return Item3DMockShape.ArmorGloves;
                    case EquipmentSlot.LegShinKnee:
                        return Item3DMockShape.ArmorLegs;
                    case EquipmentSlot.Feet:
                        return Item3DMockShape.ArmorBoots;
                    case EquipmentSlot.Ring:
                    case EquipmentSlot.Ring2:
                        return Item3DMockShape.JewelryRing;
                    case EquipmentSlot.Necklace:
                    case EquipmentSlot.Accessory:
                        return Item3DMockShape.JewelryNecklace;
                    case EquipmentSlot.Backpack:
                        return Item3DMockShape.Backpack;
                    case EquipmentSlot.ShipWeapon:
                    case EquipmentSlot.ShipArmor:
                    case EquipmentSlot.ShipModule:
                    case EquipmentSlot.ShipRegenAi:
                        return Item3DMockShape.ShipModule;
                    case EquipmentSlot.Pet:
                        return Item3DMockShape.PetCompanion;
                }

                // 2) IDs específicos de gemas / cristais / relíquias / blueprints holográficos
                if (IsCrystalOrGemId(id) || id.StartsWith("bp_ship_", StringComparison.Ordinal))
                    return Item3DMockShape.GemCrystal;

                // 3) Demais categorias de item
                switch (def.Category)
                {
                    case ItemCategory.Consumable:
                        if (id.StartsWith("food_", StringComparison.Ordinal) || id.StartsWith("dish_", StringComparison.Ordinal))
                            return Item3DMockShape.FoodDish;
                        return Item3DMockShape.PotionFlask;
                    case ItemCategory.Food:
                        return def.IsDrink ? Item3DMockShape.PotionFlask : Item3DMockShape.FoodDish;
                    case ItemCategory.ShipPart:
                        return Item3DMockShape.ShipModule;
                    case ItemCategory.Ore:
                        return Item3DMockShape.OreIngot;
                    case ItemCategory.Seed:
                    case ItemCategory.Crop:
                        return Item3DMockShape.SeedPouch;
                    case ItemCategory.MonsterDrop:
                    case ItemCategory.AnimalProduct:
                        return Item3DMockShape.MonsterTrophy;
                }
            }

            // Heurística por prefixo caso seja chamado apenas por ID
            if (id.StartsWith("pot_", StringComparison.Ordinal) || id.StartsWith("drink_", StringComparison.Ordinal))
                return Item3DMockShape.PotionFlask;
            if (id.StartsWith("food_", StringComparison.Ordinal) || id.StartsWith("dish_", StringComparison.Ordinal))
                return Item3DMockShape.FoodDish;
            if (IsCrystalOrGemId(id))
                return Item3DMockShape.GemCrystal;
            if (id.StartsWith("arm_", StringComparison.Ordinal) || id.StartsWith("eq_t", StringComparison.Ordinal))
                return Item3DMockShape.ArmorChest;
            if (id.StartsWith("elm_", StringComparison.Ordinal))
                return Item3DMockShape.ArmorHelmet;
            if (id.StartsWith("luv_", StringComparison.Ordinal))
                return Item3DMockShape.ArmorGloves;
            if (id.StartsWith("cal_", StringComparison.Ordinal))
                return Item3DMockShape.ArmorLegs;
            if (id.StartsWith("bot_", StringComparison.Ordinal))
                return Item3DMockShape.ArmorBoots;
            if (id.StartsWith("anl_", StringComparison.Ordinal) || id.StartsWith("ane_", StringComparison.Ordinal) || id.StartsWith("ring_", StringComparison.Ordinal))
                return Item3DMockShape.JewelryRing;
            if (id.StartsWith("col_", StringComparison.Ordinal) || id.StartsWith("neck_", StringComparison.Ordinal))
                return Item3DMockShape.JewelryNecklace;
            if (id.StartsWith("esc_", StringComparison.Ordinal) || id.StartsWith("shd_", StringComparison.Ordinal))
                return Item3DMockShape.Shield;
            if (id.StartsWith("ship_", StringComparison.Ordinal))
                return Item3DMockShape.ShipModule;
            if (id.StartsWith("pet_", StringComparison.Ordinal))
                return Item3DMockShape.PetCompanion;
            if (id.StartsWith("seed_", StringComparison.Ordinal) || id.StartsWith("crop_", StringComparison.Ordinal))
                return Item3DMockShape.SeedPouch;
            if (id.StartsWith("res_", StringComparison.Ordinal) || id.StartsWith("ore_", StringComparison.Ordinal))
                return Item3DMockShape.OreIngot;

            return Item3DMockShape.GenericCrate;
        }

        private static Item3DMockShape ResolveWeaponShape(WeaponKind kind, string id)
        {
            switch (kind)
            {
                case WeaponKind.Shield:
                    return Item3DMockShape.Shield;
                case WeaponKind.Axe:
                case WeaponKind.Scythe:
                case WeaponKind.Trident:
                case WeaponKind.AnchorBlade:
                    return Item3DMockShape.WeaponHeavy;
                case WeaponKind.Bow:
                case WeaponKind.Rifle:
                case WeaponKind.DualPistols:
                    return Item3DMockShape.WeaponRanged;
                case WeaponKind.Staff:
                case WeaponKind.Spellbook:
                case WeaponKind.AntimatterOrb:
                case WeaponKind.WarFans:
                case WeaponKind.Chakram:
                case WeaponKind.Whip:
                    return Item3DMockShape.WeaponArcane;
                default:
                    if (id.Contains("bow") || id.Contains("arco") || id.Contains("rifle") || id.Contains("pistola"))
                        return Item3DMockShape.WeaponRanged;
                    if (id.Contains("cajado") || id.Contains("staff") || id.Contains("grimorio") || id.Contains("orbe"))
                        return Item3DMockShape.WeaponArcane;
                    if (id.Contains("machado") || id.Contains("axe") || id.Contains("foice") || id.Contains("marreta"))
                        return Item3DMockShape.WeaponHeavy;
                    return Item3DMockShape.WeaponBlade;
            }
        }

        private static bool IsCrystalOrGemId(string id)
        {
            if (string.IsNullOrEmpty(id)) return false;
            return id.StartsWith("gem_", StringComparison.Ordinal)
                || id.StartsWith("cristal_", StringComparison.Ordinal)
                || id.StartsWith("crystal_", StringComparison.Ordinal)
                || id.Contains("gema_")
                || id.Contains("destiny_crystal")
                || id.Contains("genesis_crystal")
                || id.StartsWith("relic_", StringComparison.Ordinal);
        }

        public static Item3DMockPalette ResolvePalette(ItemDefinition def, Item3DMockShape shape, string fallbackItemId = null)
        {
            string id = (def != null && !string.IsNullOrWhiteSpace(def.Id) ? def.Id : fallbackItemId ?? string.Empty)
                .Trim()
                .ToLowerInvariant();

            // Cores semânticas para poções, bebidas e gemas
            if (shape == Item3DMockShape.PotionFlask)
            {
                if ((def != null && def.HealHp > 0 && def.RestoreMp <= 0) || id.Contains("heal") || id.Contains("vida") || id.Contains("fury"))
                    return new Item3DMockPalette(0xC92B44, 0xD8B464, 0xFF4762, 0.25f, 0.85f);
                if ((def != null && def.RestoreMp > 0 && def.HealHp <= 0) || id.Contains("mana") || id.Contains("arcane") || id.Contains("water"))
                    return new Item3DMockPalette(0x2478E0, 0xA8C8EC, 0x45B7FF, 0.25f, 0.88f);
                if (id.Contains("regen") || id.Contains("panacea") || id.Contains("luck") || id.Contains("haste"))
                    return new Item3DMockPalette(0x28B572, 0xD8C078, 0x4DF59E, 0.25f, 0.85f);
                if (id.Contains("xp") || id.Contains("elixir"))
                    return new Item3DMockPalette(0xD8982A, 0xFFF0B0, 0xFFC94A, 0.35f, 0.88f);
                return new Item3DMockPalette(0x7844CC, 0xC8B8E8, 0xB878FF, 0.25f, 0.85f);
            }

            if (shape == Item3DMockShape.GemCrystal)
            {
                if (id.Contains("rubi") || id.Contains("ruby") || id.Contains("fogo"))
                    return new Item3DMockPalette(0xD82848, 0xFF90A4, 0xFF3A5E, 0.20f, 0.94f);
                if (id.Contains("safira") || id.Contains("sapphire") || id.Contains("ciano"))
                    return new Item3DMockPalette(0x2482F0, 0x8ED8FF, 0x42C8FF, 0.20f, 0.94f);
                if (id.Contains("esmeralda") || id.Contains("emerald") || id.Contains("genese"))
                    return new Item3DMockPalette(0x22BA68, 0x8CF5B6, 0x3DF58C, 0.20f, 0.94f);
                if (id.Contains("ametista") || id.Contains("amethyst"))
                    return new Item3DMockPalette(0x8842E6, 0xD6A6FF, 0xB86BFF, 0.20f, 0.94f);
                if (id.Contains("diamante") || id.Contains("diamond"))
                    return new Item3DMockPalette(0xD4ECFF, 0xFFFFFF, 0x8CE2FF, 0.30f, 0.96f);
                if (id.Contains("opala") || id.Contains("opal") || id.Contains("solar") || id.Contains("destino"))
                    return new Item3DMockPalette(0xF0A82E, 0xFFF0B8, 0xFFD254, 0.28f, 0.94f);
            }

            if (shape == Item3DMockShape.FoodDish)
                return new Item3DMockPalette(0xC87A42, 0xE6D8C0, 0xE89A52, 0.12f, 0.45f);
            if (shape == Item3DMockShape.SeedPouch)
                return new Item3DMockPalette(0x7B5A38, 0x48B862, 0x5CE07A, 0.08f, 0.35f);
            if (shape == Item3DMockShape.OreIngot)
                return new Item3DMockPalette(0x6E7F94, 0x4CE0FF, 0x38C6FF, 0.78f, 0.74f);
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return new Item3DMockPalette(BossUniqueItemRules.HexPrimary, BossUniqueItemRules.HexGold, BossUniqueItemRules.HexGlow, 0.86f, 0.90f);

            if (shape == Item3DMockShape.MonsterTrophy)
                return new Item3DMockPalette(0x5A3F72, 0xC88A52, 0xAA64F5, 0.35f, 0.62f);

            // Equipamentos & demais itens: paleta guiada pela Raridade (Tier 1..6 + BossUnique)
            EquipmentRarityTier tier = def != null ? def.RarityTier : EquipmentRarityTier.Normal;
            switch (tier)
            {
                case EquipmentRarityTier.BossUnique:
                    return new Item3DMockPalette(BossUniqueItemRules.HexPrimary, BossUniqueItemRules.HexGold, BossUniqueItemRules.HexGlow, 0.86f, 0.90f);
                case EquipmentRarityTier.Unique:
                    return new Item3DMockPalette(0xD8A028, 0xFFF2C2, 0xFFD852, 0.85f, 0.86f);
                case EquipmentRarityTier.UltraLegendary:
                    return new Item3DMockPalette(0xC85422, 0xFFB870, 0xFF7B38, 0.80f, 0.82f);
                case EquipmentRarityTier.Legendary:
                    return new Item3DMockPalette(0xBA8626, 0xFFE296, 0xFFC242, 0.78f, 0.80f);
                case EquipmentRarityTier.Epic:
                    return new Item3DMockPalette(0x5C3498, 0xC9A4FF, 0xA45EFF, 0.72f, 0.76f);
                case EquipmentRarityTier.Rare:
                    return new Item3DMockPalette(0x28629E, 0x8AE6FF, 0x38C8FF, 0.72f, 0.74f);
                default:
                    return new Item3DMockPalette(0x5A6678, 0xB8C6D8, 0x56A8D8, 0.65f, 0.66f);
            }
        }
    }
}
