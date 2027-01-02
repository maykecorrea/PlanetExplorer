using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.World;

namespace PlanetDiscover.Core.Items
{
    public enum ItemCategory
    {
        Seed = 0,
        Crop = 1,
        AnimalProduct = 2,
        Ore = 3,
        MonsterDrop = 4,
        Consumable = 5,
        Equipment = 6,
        ShipPart = 7,
        Food = 8
    }

    public enum ItemQuality
    {
        Normal = 0,
        Silver = 1,
        Gold = 2,
        Cosmic = 3
    }

    public enum EquipmentSlot
    {
        None = 0,
        Weapon = 1,        // Mão Principal (Espada, Machado, Cajado, Arco, Rifle, Pistolas Duplas, Livro, Orbe)
        Armor = 2,         // Corpo / Peitoral
        Accessory = 3,     // Acessório genérico (legado)
        Shield = 4,        // Escudo / Mão Secundária
        Forearm = 6,       // Antebraço
        Arm = 7,           // Braço
        LegShinKnee = 8,   // Perna / Caneleira / Joelho
        Feet = 9,          // Pés / Botas
        Headpiece = 10,    // Adereço de Cabeça (ex: Cocar Cósmico)
        Necklace = 11,     // Colar
        Ring = 12,         // Anel
        HiddenWeapon = 13, // Arma Oculta
        Backpack = 14,     // Mochila de Itens de Cura (Nv 1=20, Nv 2=50, Nv 3=150)
        ShipWeapon = 15,   // Arma Orbital da Nave (Canhão Laser, Torpedo, Míssil Guiado)
        ShipArmor = 16,    // Campo de Força / Escudo & Blindagem da Nave (Defesa)
        ShipModule = 17,   // Motor de Dobra / Propulsor & Velocidade da Nave
        Pet = 18,          // Pet Companheiro (1 equipado por vez: concede status passivos + anda 24h atrás do herói)
        Ring2 = 19,        // Anel 2 (segundo slot de anel)
        Gloves = 20,       // Luvas / Manoplas
        ShipRegenAi = 21   // IA Regenerativa da Nave (Regeneração Passiva de Vida & Energia/Força de Ataque)
    }

    /// <summary>
    /// Escala oficial de Raridade dos Equipamentos e Relíquias de Planet Discover:
    /// 1 = Normal | 2 = Raro | 3 = Épico | 4 = Lendário | 5 = Ultra Lendário | 6 = Únicas | 7 = Único de Chefe (exclusivo de Bosses, nunca vendido em lojas)
    /// </summary>
    public enum EquipmentRarityTier
    {
        Normal = 1,
        Rare = 2,
        Epic = 3,
        Legendary = 4,
        UltraLegendary = 5,
        Unique = 6,
        BossUnique = 7
    }

    public enum WeaponCombatCategory
    {
        None = 0,
        OneHandMelee = 1,   // Arma de 1 Mão Perto
        OneHandRanged = 2,  // Arma de 1 Mão Longe
        TwoHandMelee = 3,   // Arma de 2 Mãos Perto
        TwoHandRanged = 4,  // Arma de 2 Mãos Longe
        ShieldOffHand = 5,  // Escudo / Mão Secundária
        TwoHandShield = 6   // Escudo Colossal de 2 Mãos (ocupa ambas as mãos)
    }

    public enum ArmorWeightClass
    {
        None = 0,
        Heavy = 1,   // Pesado: +HP, +DEF/MDEF, peso alto
        Medium = 2,  // Médio: balanceado
        Light = 3    // Leve: muito dano/crítico/velocidade, pouca defesa
    }

    public enum WeaponKind
    {
        None = 0,
        Sword = 1,         // Espada
        Axe = 2,           // Machado
        Shield = 3,        // Escudo
        Staff = 4,         // Cajado
        Bow = 5,           // Arco & Flecha
        Rifle = 6,         // Rifle / Canhão
        DualPistols = 7,   // Pistolas Duplas
        Spellbook = 8,     // Livro de Magia
        AntimatterOrb = 9, // Orbe de Antimatéria / Astrolábio
        HiddenBlade = 10,  // Arma Oculta
        Scythe = 11,       // Foice
        Whip = 12,         // Chicote
        Trident = 13,      // Tridente
        WarFans = 14,      // Leques de Combate
        Chakram = 15,      // Meia-Lua / Arremesso
        Rapier = 16,       // Rapieira Neural
        AnchorBlade = 17   // Âncora Dimensional
    }

    public class ItemDefinition
    {
        public const string DefaultWhiteMockPath = "Textures/UI/Mocks/item_mock_white";

        public string Id;
        public string Name;
        public string Description;
        public ItemCategory Category;
        public int BasePrice;
        public int MaxStack = 99;
        public PlanetBiome OriginBiome = PlanetBiome.Temperate;

        // Inventário em Grade Tetris (R10): Peso, dimensões em células, nível requerido, gemas e miniatura
        public float Weight = 0.25f;
        public int GridWidth = 1;
        public int GridHeight = 1;
        public int RequiredLevel = 1;
        public int GemSlots = 0;
        public string ThumbnailResourcePath;

        public string GetThumbnailResourcePath() =>
            string.IsNullOrEmpty(ThumbnailResourcePath) ? DefaultWhiteMockPath : ThumbnailResourcePath;

        // Se for semente
        public string PlantsCropId;

        // Se for consumível de cura/suporte
        public int HealHp;
        public int RestoreMp;
        public float CtBoost;
        public bool IsMedicalSupply; // Entra na capacidade da Mochila de Cura (20 / 50 / 150)
        public bool DisallowQuickUse; // Bloqueia atalhos da Barra de Uso Rápido (ex.: Poção do Esquecimento)
        public bool IsExtremelyRare; // Ex: Poção de Mana Estelar
        public bool IsStoryBound;    // Camada HISTÓRICO / ÚNICO (HistoricalItemRules): nunca vendido, listado em loja nem descartado
        public bool IsBossExclusive; // Camada ÚNICO DE CHEFE (BossUniqueItemRules): nunca vendido em lojas e exclusivo de Chefes
        public string BossSourceSpeciesId; // SpeciesId do Chefe dono deste drop exclusivo (quando aplicável)

        /// <summary>Indica se o item pode ser anexado aos slots de Uso Rápido (R/T/G/V).</summary>
        public bool CanAssignToQuickUse => !DisallowQuickUse;

        /// <summary>Item histórico (camada HISTÓRICO / ÚNICO).</summary>
        public bool IsHistorical => IsStoryBound;
        /// <summary>Item exclusivo de Chefe (tier ÚNICO DE CHEFE / BossUnique).</summary>
        public bool IsBossUnique => BossUniqueItemRules.IsBossExclusive(this);
        /// <summary>Histórico ou Pet: não vende, não descarta, não aparece em loja (regra de dado — UIs herdam).</summary>
        public bool IsSellProtected => HistoricalItemRules.IsProtected(this);
        public bool CanSell => HistoricalItemRules.CanSell(this) && EquipSlot != EquipmentSlot.Backpack;
        public bool CanDiscard => HistoricalItemRules.CanDiscard(this);
        /// <summary>Pode aparecer à venda na vitrine/compra de qualquer loja NPC?</summary>
        public bool CanBeSoldByShop => HistoricalItemRules.CanListInShop(this) && BossUniqueItemRules.CanAppearInShopForSale(this);

        // Se for equipamento / arma / armadura / acessório / mochila
        public EquipmentSlot EquipSlot = EquipmentSlot.None;
        public EquipmentRarityTier RarityTier = EquipmentRarityTier.Normal;
        public ArmorWeightClass WeightClass = ArmorWeightClass.None;
        public WeaponKind WeaponKind = WeaponKind.None;
        public WeaponCombatCategory WeaponCategory = WeaponCombatCategory.None;
        public string VisualAssetId;      // Nome do .fbx/prefab em Resources/Models/Weapons/<VisualAssetId> ou Equipment/
        public string ResourceModelPath;  // Caminho completo em Resources (ex: "Models/Weapons/wpn_leg_paladina_solar")
        public string OwnerHeroOrClassId; // Preenchido em Armas Únicas (Tier 6) de Heróis Lendários / Classes
        public string SpecialEffect;      // Passiva / Efeito especial do equipamento
        public string UniqueArmorAbilityId;   // Habilidade única exclusiva de cada armadura Pesada/Média/Leve (T1..T6)
        public string UniqueArmorAbilityName; // Nome da habilidade única da armadura
        public string ArmorSetId;             // ID canônico do Conjunto de Armadura (set_t1..set_t6) para bônus reais 2p/3p/5p
        public float BonusElementalResistPercent; // Anel de Proteção: resistência a todos elementos (0.05..0.42)
        public float BonusDebuffResistPercent;    // Anel de Proteção: resistência a debuffs (0.08..0.70)
        public float BonusAttackSpeedPercent;     // Anéis de Atributo: bônus de Attack Speed (0.04..0.35)
        public string BoostedSkillId;             // Colar de Habilidade: ID da skill potencializada
        public float BoostedSkillPowerBonusPercent; // Colar de Habilidade: +8% (T1) .. +70% (T6) na skill alvo
        public bool AttachToBothSides;    // Ex: Pistolas Duplas, Braçadeiras, Caneleiras, Botas, Leques
        public bool IsTwoHanded;          // Armas de 2 mãos (Rifle, Arco, Foices, Espadões, Tridente, Âncora)
        public int BonusAtk;
        public int BonusMag; // Poder Mágico / Inteligência
        public int BonusDef;
        public int BonusMDef;
        public int BonusStr;
        public int BonusInt;
        public int BonusDex;
        public int BonusSta;
        public int BonusSpeed;
        public int BonusMaxHp;
        public int BonusMaxMp;
        public float BonusCritChance; // ex: 0.08f = +8% crit
        public float BonusHitChance;  // ex: 0.05f = +5% acerto
        public int BonusRange;        // Alcance extra (ex: Arco, Rifle, Pistolas Duplas, Cajado, Orbe)
        public int BonusJump;
        public int BackpackTier;      // 1, 2 ou 3
        public int BackpackCapacity;  // 20, 50 ou 150

        // Atributos exclusivos de equipamentos da Nave-Mãe (Armas, Campo de Força, Motor de Dobra e IA Regenerativa)
        public float ShipShieldBonus;        // Campo de Força (Escudo Máximo)
        public float ShipWarpSpeedBonus;     // Motor de Dobra (Velocidade de Deslocamento m/s)
        public float ShipHullRegenPerSec;    // IA Regenerativa (Regeneração passiva de Casco HP/s)
        public float ShipEnergyRegenPerSec;  // IA Regenerativa (Regeneração passiva de Energia/Força de Ataque/s)
        public float ShipMaxEnergyBonus;     // Energia/Força Máxima para disparos e skills da nave

        public string GetVisualAssetId() => string.IsNullOrEmpty(VisualAssetId) ? Id : VisualAssetId;

        // Se for Comida ou Bebida (Buff de status, Comida Especial, Nível Superior ou Sobrevivência: Fome & Sede)
        public bool IsSpecialFood;
        public bool IsSuperiorQuality;
        public bool IsDrink;
        public BeverageKind BeverageKind = BeverageKind.None;
        public DrinkCleanseMode DrinkCleanse = DrinkCleanseMode.None;
        public float HydrationDrainReduction; // Ex.: 0.35f = reduz drenagem de Sede em 35% enquanto o Escudo estiver ativo
        public float HydrationShieldHours;    // Duração do Escudo de Hidratação em horas cósmicas do Sol Central
        public float RestoreHunger;
        public float RestoreThirst;
        public int BuffAtk;
        public int BuffMag;
        public int BuffDef;
        public int BuffSpeed;
        public int BuffMaxHp;
        public int BuffMaxMp;
        public float BuffCritChance;
        public float BuffHitChance;
        public float BuffDurationSeconds = 600f;
    }

    public static class ItemCatalog
    {
        public const string SuperiorFoodSuffix = "_superior";

        private static readonly Dictionary<string, ItemDefinition> Items = new Dictionary<string, ItemDefinition>();

        public static bool IsSuperiorFoodId(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) &&
                   itemId.EndsWith(SuperiorFoodSuffix, StringComparison.OrdinalIgnoreCase);
        }

        public static string GetSuperiorFoodId(string baseFoodId)
        {
            if (string.IsNullOrEmpty(baseFoodId)) return "";
            return IsSuperiorFoodId(baseFoodId) ? baseFoodId : baseFoodId + SuperiorFoodSuffix;
        }

        public static string GetBaseFoodFamilyId(string foodId)
        {
            if (string.IsNullOrEmpty(foodId)) return "";
            return IsSuperiorFoodId(foodId)
                ? foodId.Substring(0, foodId.Length - SuperiorFoodSuffix.Length)
                : foodId;
        }

        static ItemCatalog()
        {
            RegisterSeedsAndCrops();
            RegisterAnimalProductsAndOres();
            RegisterConsumablesAndManaItems();
            RegisterBuffPotionsAndElixirs();
            RegisterWeaponsAndShields();
            RegisterArmorsAndAccessories();
            RegisterBackpacks();
            RegisterBuffFoodsAndSpecialMeals();
            RegisterShipEquipments();
            RegisterCompanionPets();
        }

        private static void RegisterSeedsAndCrops()
        {
            Add(new ItemDefinition { Id = "seed_turnip", Name = "Semente de Nabo", Category = ItemCategory.Seed, BasePrice = 15, PlantsCropId = "turnip", Weight = 0.10f, ThumbnailResourcePath = "Textures/UI/Items/seed_turnip" });
            Add(new ItemDefinition { Id = "crop_turnip", Name = "Nabo Estelar", Category = ItemCategory.Crop, BasePrice = 42, OriginBiome = PlanetBiome.Temperate, Weight = 0.20f });

            Add(new ItemDefinition { Id = "seed_moonwheat", Name = "Semente de Trigo Lunar", Category = ItemCategory.Seed, BasePrice = 28, PlantsCropId = "moonwheat", Weight = 0.10f, ThumbnailResourcePath = "Textures/UI/Items/seed_moonwheat" });
            Add(new ItemDefinition { Id = "crop_moonwheat", Name = "Trigo Lunar", Category = ItemCategory.Crop, BasePrice = 85, OriginBiome = PlanetBiome.Oceanic, Weight = 0.20f });

            Add(new ItemDefinition { Id = "seed_solarpepper", Name = "Semente de Pimenta Solar", Category = ItemCategory.Seed, BasePrice = 45, PlantsCropId = "solarpepper", Weight = 0.10f, ThumbnailResourcePath = "Textures/UI/Items/seed_solarpepper" });
            Add(new ItemDefinition { Id = "crop_solarpepper", Name = "Pimenta Solar", Category = ItemCategory.Crop, BasePrice = 140, OriginBiome = PlanetBiome.Volcanic, Weight = 0.20f });

            Add(new ItemDefinition { Id = "seed_crystalberry", Name = "Semente de Fruta-Cristal", Category = ItemCategory.Seed, BasePrice = 70, PlantsCropId = "crystalberry", Weight = 0.10f, ThumbnailResourcePath = "Textures/UI/Items/seed_crystalberry" });
            Add(new ItemDefinition { Id = "crop_crystalberry", Name = "Fruta-Cristal", Category = ItemCategory.Crop, BasePrice = 220, OriginBiome = PlanetBiome.Crystalline, Weight = 0.20f });
        }

        private static void RegisterAnimalProductsAndOres()
        {
            Add(new ItemDefinition { Id = "prod_milk", Name = "Leite Galáctico", Category = ItemCategory.AnimalProduct, BasePrice = 75, OriginBiome = PlanetBiome.Temperate, Weight = 0.35f });
            Add(new ItemDefinition { Id = "prod_egg", Name = "Ovo de Cristal", Category = ItemCategory.AnimalProduct, BasePrice = 65, OriginBiome = PlanetBiome.Crystalline, Weight = 0.25f });
            Add(new ItemDefinition { Id = "prod_wool", Name = "Bio-Lã Nebulosa", Category = ItemCategory.AnimalProduct, BasePrice = 110, OriginBiome = PlanetBiome.Arid, Weight = 0.30f });

            Add(new ItemDefinition { Id = "ore_iron", Name = "Minério de Ferro", Category = ItemCategory.Ore, BasePrice = 35, OriginBiome = PlanetBiome.Temperate, Weight = 0.40f });
            Add(new ItemDefinition { Id = "ore_crystal", Name = "Cristal Aether", Category = ItemCategory.Ore, BasePrice = 95, OriginBiome = PlanetBiome.Crystalline, Weight = 0.40f });
            Add(new ItemDefinition { Id = "ore_meteor", Name = "Fragmento Meteórico", Category = ItemCategory.Ore, BasePrice = 180, OriginBiome = PlanetBiome.Volcanic, Weight = 0.45f });

            // Os 3 Tipos Principais de Recursos do Sistema de Mineração Planetária
            Add(new ItemDefinition { Id = "res_metals", Name = "Metais", Category = ItemCategory.Ore, BasePrice = 50, OriginBiome = PlanetBiome.Volcanic, Weight = 0.20f, ThumbnailResourcePath = "Textures/UI/Items/res_metals" });
            Add(new ItemDefinition { Id = "res_organic", Name = "Matéria Orgânica", Category = ItemCategory.Ore, BasePrice = 45, OriginBiome = PlanetBiome.Temperate, Weight = 0.20f, ThumbnailResourcePath = "Textures/UI/Items/res_organic" });
            Add(new ItemDefinition { Id = "res_minerals", Name = "Minerais", Category = ItemCategory.Ore, BasePrice = 60, OriginBiome = PlanetBiome.Crystalline, Weight = 0.20f, ThumbnailResourcePath = "Textures/UI/Items/res_minerals" });

            Add(new ItemDefinition { Id = "drop_slime", Name = "Gel Biológico", Category = ItemCategory.MonsterDrop, BasePrice = 30, Weight = 0.30f });
            Add(new ItemDefinition { Id = "drop_magma", Name = "Núcleo Ígneo", Category = ItemCategory.MonsterDrop, BasePrice = 90, Weight = 0.30f });
            Add(new ItemDefinition { Id = "drop_void", Name = "Essência do Vazio", Category = ItemCategory.MonsterDrop, BasePrice = 190, Weight = 0.30f });
        }

        private static void RegisterConsumablesAndManaItems()
        {
            Add(new ItemDefinition
            {
                Id = "item_fertilizer",
                Name = "Adubo Bio-Ativo",
                Description = "Adubo orgânico de bioengenharia para fertilizar os canteiros da Fazenda (+30% de qualidade na colheita, até +50%).",
                Category = ItemCategory.Consumable,
                BasePrice = 25,
                Weight = 0.25f,
                DisallowQuickUse = true
            });
            Add(new ItemDefinition
            {
                Id = "item_medkit",
                Name = "Tônico Animal",
                Description = "Tônico veterinário concentrado para tratar animais doentes no Celeiro da Fazenda.",
                Category = ItemCategory.Consumable,
                BasePrice = 40,
                Weight = 0.25f,
                DisallowQuickUse = true
            });
            Add(new ItemDefinition
            {
                Id = "item_animal_feed",
                Name = "Ração Espacial",
                Description = "Ração balanceada para alimentar os animais do Celeiro e abastecer a colônia.",
                Category = ItemCategory.Consumable,
                BasePrice = 12,
                Weight = 0.25f,
                DisallowQuickUse = true
            });
            Add(new ItemDefinition
            {
                Id = "item_warp_fuel",
                Name = "Célula de Dobra",
                Description = "Célula energética de dobra espacial para saltos e propulsão da Nave-Mãe.",
                Category = ItemCategory.Consumable,
                BasePrice = 60,
                Weight = 0.25f,
                DisallowQuickUse = true
            });

            // Cura de HP contínua em %/s — 6 Tiers (T1: 3.5% HP/s por 10s = 35% HP -> T6: 14.5% HP/s por 15s = 217.5% HP; apenas Vida!)
            var t1Heal = CombatEarlyGameBalanceSystem.HealingPotionTiers[0];
            Add(new ItemDefinition
            {
                Id = "pot_heal",
                Name = "Poção de Vida Inicial (T1)",
                Description = $"Recupera +{t1Heal.HealPercentPerSecond * 100f:0.#}% HP/s por {t1Heal.DurationSeconds:0}s ({t1Heal.TotalPercentRestored * 100f:0.#}% HP).",
                Category = ItemCategory.Consumable,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 35,
                HealHp = 12,
                IsMedicalSupply = true,
                ThumbnailResourcePath = "Textures/UI/Items/pot_heal",
                Weight = 0.20f
            });
            for (int pt = 1; pt < CombatEarlyGameBalanceSystem.HealingPotionTiers.Length; pt++)
            {
                var spec = CombatEarlyGameBalanceSystem.HealingPotionTiers[pt];
                Add(new ItemDefinition
                {
                    Id = spec.ItemId,
                    Name = spec.DisplayName,
                    Description = $"Recupera +{spec.HealPercentPerSecond * 100f:0.#}% HP/s por {spec.DurationSeconds:0}s ({spec.TotalPercentRestored * 100f:0.#}% HP).",
                    Category = ItemCategory.Consumable,
                    RarityTier = (EquipmentRarityTier)spec.Tier,
                    BasePrice = spec.BasePrice,
                    HealHp = Math.Max(15, spec.Tier * 25),
                    IsMedicalSupply = true,
                    ThumbnailResourcePath = "Textures/UI/Items/" + spec.ItemId,
                    Weight = 0.20f + pt * 0.03f
                });
            }
            var t3Heal = CombatEarlyGameBalanceSystem.HealingPotionTiers[2];
            Add(new ItemDefinition
            {
                Id = "pot_heal_high",
                Name = "Mega-Poção Bio-Celular",
                Description = $"Recupera +{t3Heal.HealPercentPerSecond * 100f:0.#}% HP/s por {t3Heal.DurationSeconds:0}s ({t3Heal.TotalPercentRestored * 100f:0.#}% HP).",
                Category = ItemCategory.Consumable,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 160,
                HealHp = 150,
                IsMedicalSupply = true,
                ThumbnailResourcePath = "Textures/UI/Items/pot_heal_high",
                Weight = 0.30f
            });

            // Poção de Mana Inicial (T1 — recupera % MP/s igual à Poção de Vida T1: 3.5%/s por 10s = 35% MP)
            var t1Mana = CombatEarlyGameBalanceSystem.ManaPotionTiers[0];
            Add(new ItemDefinition
            {
                Id = "pot_mana",
                Name = "Poção de Mana Inicial (T1)",
                Description = $"Recupera +{t1Mana.ManaPercentPerSecond * 100f:0.#}% MP/s por {t1Mana.DurationSeconds:0}s ({t1Mana.TotalManaPercentRestored * 100f:0.#}% MP).",
                Category = ItemCategory.Consumable,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = t1Mana.BasePrice,
                MaxStack = 20,
                RestoreMp = 15,
                IsMedicalSupply = true,
                ThumbnailResourcePath = "Textures/UI/Items/pot_mana",
                Weight = 0.22f
            });

            // Poção de Mana Estelar [Rara] (T4 — recupera % MP/s igual à curva T4 de Vida: 8.5%/s por 12s = 102% MP)
            var rareMana = CombatEarlyGameBalanceSystem.ManaPotionTiers[1];
            Add(new ItemDefinition
            {
                Id = "pot_mana_rare",
                Name = "Poção de Mana Estelar [Rara]",
                Description = $"Elixir raríssimo. Recupera +{rareMana.ManaPercentPerSecond * 100f:0.#}% MP/s por {rareMana.DurationSeconds:0}s ({rareMana.TotalManaPercentRestored * 100f:0.#}% MP).",
                Category = ItemCategory.Consumable,
                BasePrice = rareMana.BasePrice,
                MaxStack = 20,
                RestoreMp = 50,
                IsMedicalSupply = true,
                IsExtremelyRare = true,
                ThumbnailResourcePath = "Textures/UI/Items/pot_mana_rare",
                Weight = 0.35f,
                RequiredLevel = 2
            });

            Add(new ItemDefinition
            {
                Id = "pot_ct",
                Name = "Elixir Acelerador CT",
                Description = "Acelera a barra CT em +45% (não recupera MP).",
                Category = ItemCategory.Consumable,
                BasePrice = 110,
                CtBoost = 45f,
                IsMedicalSupply = true,
                ThumbnailResourcePath = "Textures/UI/Items/pot_ct",
                Weight = 0.30f
            });
        }

        private static void RegisterBuffPotionsAndElixirs()
        {
            void AddPot(string id, string name, string desc, int price, int healHp = 0, float ctBoost = 0f, bool rare = false, float weight = 0.25f, int reqLv = 1)
            {
                Add(new ItemDefinition
                {
                    Id = id,
                    Name = name,
                    Description = desc,
                    Category = ItemCategory.Consumable,
                    BasePrice = price,
                    MaxStack = rare ? 20 : 99,
                    HealHp = healHp,
                    CtBoost = ctBoost,
                    IsMedicalSupply = true,
                    IsExtremelyRare = rare,
                    Weight = weight,
                    GridWidth = 1,
                    GridHeight = 1,
                    RequiredLevel = reqLv,
                    ThumbnailResourcePath = "Textures/UI/Items/" + id
                });
            }

            AddPot("pot_fury_t1", "Poção de Fúria Cinética", "+8 ATQ e +12% ATQ físico por 5 min.", 95, weight: 0.25f, reqLv: 1);
            AddPot("pot_fury_t2", "Elixir de Fúria Solar", "+18 ATQ, +22% ATQ físico e +5% Crítico por 10 min.", 260, weight: 0.30f, reqLv: 3);
            AddPot("pot_arcane_t1", "Tônico de Foco Arcano", "+8 MAG, +12% MAG e +15 MP Máx por 5 min.", 95, weight: 0.25f, reqLv: 1);
            AddPot("pot_arcane_t2", "Elixir de Supernova Mental", "+18 MAG, +24% MAG, +30 MP Máx + Super-Sintonia por 10 min.", 270, weight: 0.30f, reqLv: 3);
            AddPot("pot_iron_t1", "Soro Pele de Titânio", "+8 DEF, -12% Dano Recebido + Campo Físico por 5 min.", 90, weight: 0.25f, reqLv: 1);
            AddPot("pot_aegis_t2", "Elixir Aegis Duplo", "+16 DEF, -20% Dano Recebido + Campo Físico e Campo Arcano por 10 min.", 265, weight: 0.30f, reqLv: 3);
            AddPot("pot_reflect_veil", "Frasco Espelho de Fase", "+10 DEF, +10 MAG + Espelho de Fase por 10 min.", 220, weight: 0.25f, reqLv: 2);
            AddPot("pot_haste_t1", "Poção de Reflexos Quânticos", "+4 VEL, +18% de Aceleração, +1 Movimento + Aceleração por 5 min.", 140, ctBoost: 25f, weight: 0.25f, reqLv: 1);
            AddPot("pot_crit_t1", "Elixir Olho de Águia", "+15% Crítico, +25% Dano Crítico e +10% Precisão por 5 min.", 165, weight: 0.25f, reqLv: 2);
            AddPot("pot_vital_regen", "Soro Bio-Regenerativo", "+45 HP Máx, cura 40 HP, +6 HP/seg + Nanoregeneração por 5 min.", 130, healHp: 40, weight: 0.25f, reqLv: 1);
            AddPot("pot_panacea", "Panacéia Estelar", "Purifica todos os efeitos negativos + Imunidade a Efeitos Negativos por 5 min.", 180, healHp: 35, weight: 0.25f, reqLv: 2);
            AddPot("pot_phoenix_serum", "Soro Fênix de ANU", "Revive aliado caído (50% HP) ou aplica Backup Vital preventivo + 30 HP Máx por 10 min.", 320, healHp: 60, weight: 0.30f, reqLv: 3);
            AddPot("pot_xp_boost", "Tônico Neural de Sabedoria", "+50% XP e +50% JP por 15 min.", 290, weight: 0.30f, reqLv: 2);
            AddPot("pot_crystal_luck", "Elixir Ressonância de Cristal", "+40% Pó de Estrela e +35% SOB por 15 min.", 310, weight: 0.30f, reqLv: 2);
            AddPot("pot_supreme_anu", "Elixir Supremo da Borboleta de ANU", "Bônus Supremo multi-atributo + Aceleração + Nanoregeneração + 25% XP/JP/Cristal por 15 min!", 950, healHp: 100, rare: true, weight: 0.40f, reqLv: 5);

            Add(new ItemDefinition
            {
                Id = "pot_oblivion",
                Name = "Poção do Esquecimento",
                Description = "Reinicia todos os atributos salvos de um herói para o valor base (10), devolvendo 100% dos pontos investidos para redistribuir.",
                Category = ItemCategory.Consumable,
                BasePrice = 450,
                MaxStack = 20,
                IsMedicalSupply = true,
                DisallowQuickUse = true,
                IsExtremelyRare = true,
                Weight = 0.25f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 1,
                ThumbnailResourcePath = "Textures/UI/Items/pot_oblivion"
            });
        }

        private static void RegisterWeaponsAndShields()
        {
            // 1. ESPADA
            Add(new ItemDefinition
            {
                Id = "eq_sword_iron",
                Name = "Espada de Liga Orbital",
                Description = "Espada equilibrada da Nave-Mãe.",
                Category = ItemCategory.Equipment,
                BasePrice = 140,
                MaxStack = 1,
                Weight = 4.5f,
                GridWidth = 1,
                GridHeight = 3,
                RequiredLevel = 1,
                GemSlots = 1,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Sword,
                ResourceModelPath = "Models/Weapons/w1m_t1_lamina_titanio",
                BonusAtk = 10,
                BonusHitChance = 0.04f
            });
            Add(new ItemDefinition
            {
                Id = "eq_plasmablade",
                Name = "Lâmina de Plasma",
                Description = "Espada de plasma de alta precisão e corte rápido.",
                Category = ItemCategory.Equipment,
                BasePrice = 260,
                MaxStack = 1,
                Weight = 5.0f,
                GridWidth = 1,
                GridHeight = 3,
                RequiredLevel = 3,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Sword,
                ResourceModelPath = "Models/Weapons/w1m_t2_sabre_foton",
                BonusAtk = 14,
                BonusSpeed = 1,
                BonusHitChance = 0.05f
            });

            // 2. MACHADO
            Add(new ItemDefinition
            {
                Id = "eq_axe_plasma",
                Name = "Machado Fendedor Cósmico",
                Description = "Machado pesado de alto impacto físico e dano crítico brutal.",
                Category = ItemCategory.Equipment,
                BasePrice = 290,
                MaxStack = 1,
                Weight = 7.5f,
                GridWidth = 2,
                GridHeight = 3,
                RequiredLevel = 4,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Axe,
                ResourceModelPath = "Models/Weapons/w2m_t3_machado_plasma",
                BonusAtk = 20,
                BonusSpeed = -1,
                BonusCritChance = 0.10f
            });

            // 3. ESCUDO
            Add(new ItemDefinition
            {
                Id = "eq_shield_aegis",
                Name = "Escudo Aegis da Nave-Mãe",
                Description = "Escudo de mão secundária com placa de reentrada reforçada.",
                Category = ItemCategory.Equipment,
                BasePrice = 210,
                MaxStack = 1,
                Weight = 6.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Shield,
                WeaponKind = WeaponKind.Shield,
                WeaponCategory = WeaponCombatCategory.ShieldOffHand,
                VisualAssetId = "eq_shield_aegis",
                ResourceModelPath = "Models/Weapons/eq_shield_aegis",
                ThumbnailResourcePath = "Textures/UI/Items/eq_shield_aegis",
                BonusDef = 11,
                BonusMaxHp = 25
            });

            // 4. CAJADO
            Add(new ItemDefinition
            {
                Id = "eq_aetherstaff",
                Name = "Cajado Aether",
                Description = "Cajado canalizador com núcleo de cristal; amplia Poder Mágico e alcance.",
                Category = ItemCategory.Equipment,
                BasePrice = 280,
                MaxStack = 1,
                Weight = 4.5f,
                GridWidth = 1,
                GridHeight = 3,
                RequiredLevel = 3,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Staff,
                ResourceModelPath = "Models/Weapons/w2r_t2_cajado_eter",
                BonusMag = 16,
                BonusMaxMp = 12,
                BonusRange = 2
            });

            // 5. ARCO & FLECHA
            Add(new ItemDefinition
            {
                Id = "eq_bow_cosmic",
                Name = "Arco Composto & Flechas de Quartzo",
                Description = "Arco de longo alcance com flechas energizadas.",
                Category = ItemCategory.Equipment,
                BasePrice = 250,
                MaxStack = 1,
                Weight = 4.5f,
                GridWidth = 2,
                GridHeight = 3,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Bow,
                IsTwoHanded = true,
                ResourceModelPath = "Models/Weapons/w2r_t1_arco_composto",
                BonusAtk = 13,
                BonusSpeed = 2,
                BonusHitChance = 0.06f,
                BonusRange = 3
            });

            // 6. RIFLE
            Add(new ItemDefinition
            {
                Id = "eq_rifle_pulse",
                Name = "Rifle de Pulso Tático",
                Description = "Rifle de precisão extrema a longa distância com alto crítico.",
                Category = ItemCategory.Equipment,
                BasePrice = 340,
                MaxStack = 1,
                Weight = 8.0f,
                GridWidth = 2,
                GridHeight = 3,
                RequiredLevel = 5,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Rifle,
                IsTwoHanded = true,
                ResourceModelPath = "Models/Weapons/w2r_t3_rifle_pulso_pesado",
                BonusAtk = 17,
                BonusCritChance = 0.12f,
                BonusHitChance = 0.08f,
                BonusRange = 4
            });

            // 7. PISTOLAS DUPLAS
            Add(new ItemDefinition
            {
                Id = "eq_dual_pistols",
                Name = "Pistolas Duplas de Plasma",
                Description = "Par de pistolas ágeis que aumentam muito a velocidade e crítico.",
                Category = ItemCategory.Equipment,
                BasePrice = 310,
                MaxStack = 1,
                Weight = 4.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 4,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.DualPistols,
                AttachToBothSides = true,
                IsTwoHanded = true,
                ResourceModelPath = "Models/Weapons/w1r_t3_pistolas_quanticas",
                BonusAtk = 12,
                BonusSpeed = 3,
                BonusCritChance = 0.08f,
                BonusRange = 2
            });

            // 8. LIVRO DE MAGIA
            Add(new ItemDefinition
            {
                Id = "eq_spellbook_void",
                Name = "Grimório Estelar do Vazio",
                Description = "Livro de Magia arcana que eleva muito a Inteligência (Poder Mágico) e MP.",
                Category = ItemCategory.Equipment,
                BasePrice = 330,
                MaxStack = 1,
                Weight = 3.5f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 4,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.Spellbook,
                ResourceModelPath = "Models/Weapons/w1r_t4_grimorio_singular",
                BonusMag = 20,
                BonusMaxMp = 20,
                BonusHitChance = 0.06f,
                BonusRange = 2
            });

            // 9. ORBE DE ANTIMATÉRIA
            Add(new ItemDefinition
            {
                Id = "eq_antimatter_orb",
                Name = "Orbe de Antimatéria",
                Description = "Relíquia cósmica de dano mágico colossal, alcance e crítico arcano.",
                Category = ItemCategory.Equipment,
                BasePrice = 420,
                MaxStack = 1,
                Weight = 4.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 6,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.Weapon,
                WeaponKind = WeaponKind.AntimatterOrb,
                ResourceModelPath = "Models/Weapons/w1r_t2_orbe_safira",
                BonusMag = 25,
                BonusMaxMp = 24,
                BonusCritChance = 0.10f,
                BonusDef = -2,
                BonusRange = 3
            });
        }

        private static void RegisterArmorsAndAccessories()
        {
            // ARMADURAS (Corpo, Antebraço, Braço, Perna/Caneleira/Joelho, Pés)
            Add(new ItemDefinition
            {
                Id = "eq_exoarmor",
                ResourceModelPath = "Models/Equipment/eq_t1_md_explorador", // DS-198: 3D real compatível (antes caía no mock procedural)
                Name = "Exoesqueleto Tático (Corpo)",
                Description = "Armadura peitoral recuperada da Nave-Mãe.",
                Category = ItemCategory.Equipment,
                BasePrice = 240,
                MaxStack = 1,
                Weight = 10.0f,
                GridWidth = 2,
                GridHeight = 3,
                RequiredLevel = 2,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.Armor,
                BonusDef = 12,
                BonusMaxHp = 25
            });
            Add(new ItemDefinition
            {
                Id = "eq_forearm_bracer",
                Name = "Braçadeira Ciber-Tática (Antebraço)",
                Description = "Antebraço com computador de punho e bobinas estabilizadoras.",
                Category = ItemCategory.Equipment,
                BasePrice = 145,
                MaxStack = 1,
                Weight = 3.0f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 1,
                GemSlots = 1,
                EquipSlot = EquipmentSlot.Forearm,
                AttachToBothSides = true,
                BonusDef = 4,
                BonusMag = 4,
                BonusHitChance = 0.04f
            });
            Add(new ItemDefinition
            {
                Id = "eq_arm_vambrace",
                Name = "Guarda-Braço Blindado (Braço)",
                Description = "Revestimento articulado para braço superior.",
                Category = ItemCategory.Equipment,
                BasePrice = 140,
                MaxStack = 1,
                Weight = 3.5f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 1,
                GemSlots = 1,
                EquipSlot = EquipmentSlot.Arm,
                AttachToBothSides = true,
                BonusDef = 5,
                BonusAtk = 2,
                BonusMaxHp = 10
            });
            Add(new ItemDefinition
            {
                Id = "eq_leg_greaves",
                ResourceModelPath = "Models/Equipment/cal_t2_hv_colosso", // DS-198: 3D real compatível (antes caía no mock procedural)
                Name = "Caneleira & Joelheira Híbrida (Perna)",
                Description = "Proteção de perna, canela e joelho que facilita escalada.",
                Category = ItemCategory.Equipment,
                BasePrice = 165,
                MaxStack = 1,
                Weight = 5.5f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.LegShinKnee,
                AttachToBothSides = true,
                BonusDef = 7,
                BonusJump = 1
            });
            Add(new ItemDefinition
            {
                Id = "eq_feet_boots",
                ResourceModelPath = "Models/Equipment/bot_t1_md_explorador", // DS-198: 3D real compatível (antes caía no mock procedural)
                Name = "Botas Propulsoras (Pés)",
                Description = "Botas leves de explorador que aumentam agilidade e defesa.",
                Category = ItemCategory.Equipment,
                BasePrice = 175,
                MaxStack = 1,
                Weight = 4.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Feet,
                AttachToBothSides = true,
                BonusDef = 4,
                BonusSpeed = 2
            });

            // ACESSÓRIOS (Adereço de Cabeça, Colar, Anel, Arma Oculta)
            Add(new ItemDefinition
            {
                Id = "eq_head_cocar_tech",
                ResourceModelPath = "Models/Equipment/elm_t4_coroa_estelar", // DS-198: 3D real compatível (antes caía no mock procedural)
                Name = "Cocar Cósmico Tupã (Cabeça)",
                Description = "Adereço sagrado cyberpunk que amplia Poder Mágico, Sabedoria e Crítico.",
                Category = ItemCategory.Equipment,
                BasePrice = 380,
                VisualAssetId = "cosmic_cocar_headpiece",
                MaxStack = 1,
                Weight = 3.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 3,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.Headpiece,
                BonusMag = 10,
                BonusMaxMp = 16,
                BonusDef = 4,
                BonusCritChance = 0.06f
            });
            Add(new ItemDefinition
            {
                Id = "eq_necklace_crystal",
                Name = "Colar de Cristal Aether (Colar)",
                Description = "Amuleto de cristal nativo que eleva Inteligência e Mana máxima.",
                Category = ItemCategory.Equipment,
                BasePrice = 220,
                MaxStack = 1,
                Weight = 0.8f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Necklace,
                BonusMag = 7,
                BonusMaxMp = 15,
                BonusMaxHp = 15
            });
            Add(new ItemDefinition
            {
                Id = "eq_ring_aether",
                Name = "Anel Solar de Precisão (Anel)",
                Description = "Anel energético que aumenta velocidade, ataque e chance crítica.",
                Category = ItemCategory.Equipment,
                BasePrice = 210,
                MaxStack = 1,
                Weight = 0.4f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.Ring,
                BonusAtk = 4,
                BonusMag = 4,
                BonusSpeed = 1,
                BonusCritChance = 0.05f
            });
            Add(new ItemDefinition
            {
                Id = "eq_hidden_blade",
                Name = "Lâmina Oculta Retrátil (Arma Oculta)",
                Description = "Arma oculta de punho: bônus letal em flanco, costas e crítico.",
                Category = ItemCategory.Equipment,
                BasePrice = 320,
                MaxStack = 1,
                Weight = 2.5f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 3,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.HiddenWeapon,
                WeaponKind = WeaponKind.HiddenBlade,
                ResourceModelPath = "Models/Weapons/w1m_t1_adaga_obsidiana",
                BonusAtk = 9,
                BonusSpeed = 2,
                BonusCritChance = 0.12f
            });
        }

        private static void RegisterCompanionPets()
        {
            // 4 Pets Companheiros equipáveis (1 por vez no slot Pet): concedem bônus passivos e seguem o herói 24h no Mapa Mundo!
            Add(new ItemDefinition
            {
                Id = "pet_partoralemao",
                Name = "Pastor Alemão Tático (Pet)",
                Description = "Companheiro guardião leal: anda atrás do herói 24h e concede bônus passivos de Ataque, Defesa, HP e Crítico.",
                Category = ItemCategory.Equipment,
                BasePrice = 450,
                MaxStack = 1,
                Weight = 0f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 1,
                EquipSlot = EquipmentSlot.Pet,
                VisualAssetId = "partoralemao",
                ResourceModelPath = "Models/Pets/pet_partoralemao",
                BonusAtk = 8,
                BonusDef = 6,
                BonusMaxHp = 35,
                BonusCritChance = 0.06f
            });
            Add(new ItemDefinition
            {
                Id = "pet_pug",
                Name = "Pug Espacial (Pet)",
                Description = "Companheiro místico ágil: anda atrás do herói 24h e concede bônus passivos de Magia, Mana, Velocidade e Crítico.",
                Category = ItemCategory.Equipment,
                BasePrice = 450,
                MaxStack = 1,
                Weight = 0f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 1,
                EquipSlot = EquipmentSlot.Pet,
                VisualAssetId = "pug",
                ResourceModelPath = "Models/Pets/pet_pug",
                BonusMag = 8,
                BonusMaxMp = 20,
                BonusSpeed = 3,
                BonusCritChance = 0.08f
            });
            Add(new ItemDefinition
            {
                Id = "pet_roundrover",
                Name = "Round Rover Explorador (Pet)",
                Description = "Companheiro robótico blindado com farol noturno: concede bônus passivos de Defesa, HP, Acerto e Alcance.",
                Category = ItemCategory.Equipment,
                BasePrice = 520,
                MaxStack = 1,
                Weight = 0f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 1,
                EquipSlot = EquipmentSlot.Pet,
                VisualAssetId = "roundrover",
                ResourceModelPath = "Models/Pets/pet_roundrover",
                BonusDef = 12,
                BonusMaxHp = 50,
                BonusHitChance = 0.08f,
                BonusRange = 1
            });
            Add(new ItemDefinition
            {
                Id = "pet_spacesgip",
                Name = "Nave-Abelha Orbital (Pet)",
                Description = "Drone aéreo companheiro que paira atrás do herói 24h: concede bônus passivos de Ataque, Magia, Velocidade, Alcance e Acerto.",
                Category = ItemCategory.Equipment,
                BasePrice = 600,
                MaxStack = 1,
                Weight = 0f,
                GridWidth = 2,
                GridHeight = 1,
                RequiredLevel = 1,
                EquipSlot = EquipmentSlot.Pet,
                VisualAssetId = "spacesgip",
                ResourceModelPath = "Models/Pets/pet_spacesgip",
                BonusAtk = 7,
                BonusMag = 7,
                BonusSpeed = 4,
                BonusRange = 1,
                BonusHitChance = 0.10f
            });

            // 60 novos Pets Companheiros (T1 Normal .. T6 Único, 10 por tier) com ícones 2D, modelos 3D PBR e passivas únicas!
            ExpandedPetCatalog.RegisterAll(Add);
        }

        private static void RegisterBackpacks()
        {
            // Mochila 1 = 20 itens de cura, Mochila 2 = 50, Mochila 3 = 150
            Add(new ItemDefinition
            {
                Id = "eq_backpack_t1",
                Name = "Mochila Médica Nível 1 (20 slots)",
                Description = "Compartimento tático inicial com espaço para 20 itens de cura.",
                Category = ItemCategory.Equipment,
                BasePrice = 10000,
                MaxStack = 1,
                Weight = 3.5f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 1,
                GemSlots = 0,
                EquipSlot = EquipmentSlot.Backpack,
                BackpackTier = 1,
                BackpackCapacity = 20
            });
            Add(new ItemDefinition
            {
                Id = "eq_backpack_t2",
                Name = "Mochila Médica Nível 2 (50 slots)",
                Description = "Mochila expandida com compartimento térmico para 50 itens de cura.",
                Category = ItemCategory.Equipment,
                BasePrice = 25000,
                MaxStack = 1,
                Weight = 4.5f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 2,
                GemSlots = 1,
                EquipSlot = EquipmentSlot.Backpack,
                BackpackTier = 2,
                BackpackCapacity = 50
            });
            Add(new ItemDefinition
            {
                Id = "eq_backpack_t3",
                Name = "Mochila Médica Nível 3 (150 slots)",
                Description = "Mochila de expedição orbital com capacidade máxima para 150 itens de cura.",
                Category = ItemCategory.Equipment,
                BasePrice = 85000,
                MaxStack = 1,
                Weight = 5.5f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 4,
                GemSlots = 1,
                EquipSlot = EquipmentSlot.Backpack,
                BackpackTier = 3,
                BackpackCapacity = 150
            });
        }

        private static void RegisterBuffFoodsAndSpecialMeals()
        {
            // PROVISÕES BÁSICAS DE SOBREVIVÊNCIA (FOME & SEDE — Low-Lvl, Comuns + 1 Raro)
            Add(new ItemDefinition
            {
                Id = "food_reactor_biscuit",
                Name = "Biscoito Energético de Nave",
                Description = "Provisão comum de expedição. Restaura +45 Fome e +8 HP.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 16,
                Weight = 0.20f,
                HealHp = 8,
                RestoreHunger = 45f,
                RestoreThirst = 0f,
                BuffDurationSeconds = 0f
            });
            Add(new ItemDefinition
            {
                Id = "food_travel_ration",
                Name = "Ração de Viagem Comum",
                Description = "Ração selada para longas marchas. Restaura +55 Fome e +12 HP.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 22,
                Weight = 0.25f,
                HealHp = 12,
                RestoreHunger = 55f,
                RestoreThirst = 5f,
                BuffDurationSeconds = 0f
            });
            Add(new ItemDefinition
            {
                Id = "food_dried_starfruit",
                Name = "Frutas Estelares Secas",
                Description = "Lanche leve e suculento. Restaura +42 Fome, +28 Sede e +14 HP.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 28,
                Weight = 0.22f,
                HealHp = 14,
                RestoreHunger = 42f,
                RestoreThirst = 28f,
                BuffDurationSeconds = 0f
            });
            Add(new ItemDefinition
            {
                Id = "drink_purified_water",
                Name = "Água Purificada do Reator",
                Description = "Água filtrada de sobrevivência. Restaura +55 Sede e ativa Escudo de Hidratação (-20% sede por 4h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 18,
                Weight = 0.22f,
                IsDrink = true,
                BeverageKind = BeverageKind.PureWater,
                HydrationDrainReduction = 0.20f,
                HydrationShieldHours = 4f,
                RestoreHunger = 0f,
                RestoreThirst = 55f,
                BuffDurationSeconds = 0f
            });
            Add(new ItemDefinition
            {
                Id = "drink_astral_spring_water",
                Name = "Água Cristalina de Nascente Astral",
                Description = "Água mineral estelar de alta pureza. Restaura +80 Sede, +12 HP, limpa Lentidão/Sono e ativa Escudo (-35% sede por 8h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 24,
                Weight = 0.22f,
                IsDrink = true,
                BeverageKind = BeverageKind.PureWater,
                DrinkCleanse = DrinkCleanseMode.MinorFatigue,
                HydrationDrainReduction = 0.35f,
                HydrationShieldHours = 8f,
                HealHp = 12,
                RestoreHunger = 0f,
                RestoreThirst = 80f,
                BuffDurationSeconds = 0f
            });
            Add(new ItemDefinition
            {
                Id = "drink_electrolyte_flask",
                Name = "Cantil de Eletrólitos Estelares",
                Description = "Bebida isotônica de expedição. Restaura +68 Sede, +6 HP, +10% CT e ativa Escudo (-30% sede por 6h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 26,
                Weight = 0.24f,
                IsDrink = true,
                BeverageKind = BeverageKind.PureWater,
                HydrationDrainReduction = 0.30f,
                HydrationShieldHours = 6f,
                HealHp = 6,
                CtBoost = 10f,
                RestoreHunger = 0f,
                RestoreThirst = 68f,
                BuffDurationSeconds = 0f
            });
            Add(new ItemDefinition
            {
                Id = "drink_solar_nectar",
                Name = "Néctar Hidratante Solar",
                Description = "Néctar doce de frutos cósmicos: +4% Crít e +5% Acerto por 10 min. Restaura +78 Sede, +12 Fome, +10 HP e Escudo (-25% sede por 6h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 34,
                Weight = 0.25f,
                IsDrink = true,
                BeverageKind = BeverageKind.NaturalJuice,
                HydrationDrainReduction = 0.25f,
                HydrationShieldHours = 6f,
                HealHp = 10,
                RestoreHunger = 12f,
                RestoreThirst = 78f,
                BuffCritChance = 0.04f,
                BuffHitChance = 0.05f,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "drink_cryo_mineral_tonic",
                Name = "Tônico Mineral Criogênico [Raro]",
                Description = "Hidratação criogênica rara: +5 DEF e +35 HP Máx por 15 min, limpa Queimadura/Veneno, +100 Sede, +18 Fome, +25 HP e Escudo (-45% sede por 10h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Rare,
                RequiredLevel = 3,
                BasePrice = 58,
                Weight = 0.25f,
                IsDrink = true,
                BeverageKind = BeverageKind.PureWater,
                DrinkCleanse = DrinkCleanseMode.ThermalAndVenom,
                HydrationDrainReduction = 0.45f,
                HydrationShieldHours = 10f,
                HealHp = 25,
                RestoreHunger = 18f,
                RestoreThirst = 100f,
                BuffDef = 5,
                BuffMaxHp = 35,
                BuffDurationSeconds = 900f
            });

            // BEBIDAS ARTESANAIS, CAFÉS, ENERGÉTICOS, INFUSÕES & TAVERNA CÓSMICA (Empilham com comida sólida!)
            Add(new ItemDefinition
            {
                Id = "drink_starfruit_juice",
                Name = "Suco Gelado de Fruta-Cristal",
                Description = "Suco cristalino revigorante: +7 MAG e +15 MP Máx por 10 min. Restaura +82 Sede, +16 Fome, +22 HP e Escudo (-30% sede por 7h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 92,
                Weight = 0.26f,
                IsDrink = true,
                BeverageKind = BeverageKind.NaturalJuice,
                HydrationDrainReduction = 0.30f,
                HydrationShieldHours = 7f,
                HealHp = 22,
                RestoreHunger = 16f,
                RestoreThirst = 82f,
                BuffMag = 7,
                BuffMaxMp = 15,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "drink_galactic_milkshake",
                Name = "Vitamina Cremosa de Leite Galáctico",
                Description = "Bebida láctea nutritiva: +40 HP Máx e +5 DEF por 10 min. Restaura +72 Sede, +35 Fome, +32 HP e Escudo (-25% sede por 6h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 84,
                Weight = 0.30f,
                IsDrink = true,
                BeverageKind = BeverageKind.NaturalJuice,
                HydrationDrainReduction = 0.25f,
                HydrationShieldHours = 6f,
                HealHp = 32,
                RestoreHunger = 35f,
                RestoreThirst = 72f,
                BuffMaxHp = 40,
                BuffDef = 5,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "drink_cosmic_espresso",
                Name = "Café Espresso de Grãos Cósmicos",
                Description = "Estimulante aromático: +3 VEL e +6% Acerto por 10 min, +22% CT imediato, limpa Lentidão/Sono, +50 Sede e Escudo (-15% sede por 5h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 68,
                Weight = 0.20f,
                IsDrink = true,
                BeverageKind = BeverageKind.StimulantBrew,
                DrinkCleanse = DrinkCleanseMode.MinorFatigue,
                HydrationDrainReduction = 0.15f,
                HydrationShieldHours = 5f,
                CtBoost = 22f,
                RestoreHunger = 5f,
                RestoreThirst = 50f,
                BuffSpeed = 3,
                BuffHitChance = 0.06f,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "drink_plasma_energy",
                Name = "Energético de Plasma Solar [Raro]",
                Description = "Cápsula pressurizada de alta voltagem: +4 VEL, +8 ATQ e +8% Crít por 15 min, +35% CT imediato, +65 Sede, +15 HP e Escudo (-25% sede por 6h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Rare,
                RequiredLevel = 2,
                BasePrice = 135,
                Weight = 0.24f,
                IsDrink = true,
                BeverageKind = BeverageKind.StimulantBrew,
                HydrationDrainReduction = 0.25f,
                HydrationShieldHours = 6f,
                HealHp = 15,
                CtBoost = 35f,
                RestoreHunger = 0f,
                RestoreThirst = 65f,
                BuffSpeed = 4,
                BuffAtk = 8,
                BuffCritChance = 0.08f,
                BuffDurationSeconds = 900f
            });
            Add(new ItemDefinition
            {
                Id = "drink_lunar_herbal_infusion",
                Name = "Infusão Herbal de Trigo Lunar",
                Description = "Infusão purificadora: +8 MAG, +22 MP Máx e +4 DEF por 10 min, limpa Veneno/Silêncio/Cegueira, +86 Sede, +10 Fome, +18 HP e Escudo (-35% sede por 8h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 96,
                Weight = 0.25f,
                IsDrink = true,
                BeverageKind = BeverageKind.ArcaneInfusion,
                DrinkCleanse = DrinkCleanseMode.MindAndVenom,
                HydrationDrainReduction = 0.35f,
                HydrationShieldHours = 8f,
                HealHp = 18,
                RestoreHunger = 10f,
                RestoreThirst = 86f,
                BuffMag = 8,
                BuffMaxMp = 22,
                BuffDef = 4,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "drink_koor_spiced_ale",
                Name = "Cerveja Especiada das Forjas de Koor",
                Description = "Receita tradicional dos anões de Koor: +9 ATQ, +6 DEF e +25 HP Máx por 10 min. Restaura +75 Sede, +15 Fome, +24 HP e Escudo (-30% sede por 8h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 105,
                Weight = 0.35f,
                IsDrink = true,
                BeverageKind = BeverageKind.TavernElixir,
                HydrationDrainReduction = 0.30f,
                HydrationShieldHours = 8f,
                HealHp = 24,
                RestoreHunger = 15f,
                RestoreThirst = 75f,
                BuffAtk = 9,
                BuffDef = 6,
                BuffMaxHp = 25,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "drink_nebula_cider",
                Name = "Cidra Espumante de Nebulosa [Raro]",
                Description = "Espumante estrelado de precisão: +10% Crít, +8% Acerto e +2 VEL por 15 min, +15% CT, +90 Sede, +14 Fome, +28 HP e Escudo (-35% sede por 9h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Rare,
                RequiredLevel = 2,
                BasePrice = 145,
                Weight = 0.28f,
                IsDrink = true,
                BeverageKind = BeverageKind.TavernElixir,
                HydrationDrainReduction = 0.35f,
                HydrationShieldHours = 9f,
                HealHp = 28,
                CtBoost = 15f,
                RestoreHunger = 14f,
                RestoreThirst = 90f,
                BuffCritChance = 0.10f,
                BuffHitChance = 0.08f,
                BuffSpeed = 2,
                BuffDurationSeconds = 900f
            });
            Add(new ItemDefinition
            {
                Id = "drink_void_lotus_elixir",
                Name = "Infusão de Lótus do Vazio [Especial]",
                Description = "Elixir líquido arcano especial (empilha com banquetes!): +14 MAG, +35 MP Máx, +8 DEF e +8% Crít por 20 min, purifica todos os debuffs, +100 Sede, +25 Fome, +45 HP e Escudo (-50% sede por 14h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Epic,
                RequiredLevel = 3,
                BasePrice = 390,
                Weight = 0.35f,
                IsDrink = true,
                IsSpecialFood = true,
                BeverageKind = BeverageKind.ArcaneInfusion,
                DrinkCleanse = DrinkCleanseMode.FullPurify,
                HydrationDrainReduction = 0.50f,
                HydrationShieldHours = 14f,
                HealHp = 45,
                RestoreHunger = 25f,
                RestoreThirst = 100f,
                BuffMag = 14,
                BuffMaxMp = 35,
                BuffDef = 8,
                BuffCritChance = 0.08f,
                BuffDurationSeconds = 1200f
            });
            Add(new ItemDefinition
            {
                Id = "drink_anu_royal_mead",
                Name = "Hidromel Real de ANU [Especial]",
                Description = "Néctar real soberano (empilha com banquetes!): +12 ATQ, +10 MAG, +8 DEF, +3 VEL e +55 HP Máx por 20 min, +25% CT, purifica todos os debuffs, +100 Sede, +35 Fome, +60 HP e Escudo (-55% sede por 16h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Epic,
                RequiredLevel = 3,
                BasePrice = 420,
                Weight = 0.40f,
                IsDrink = true,
                IsSpecialFood = true,
                BeverageKind = BeverageKind.TavernElixir,
                DrinkCleanse = DrinkCleanseMode.FullPurify,
                HydrationDrainReduction = 0.55f,
                HydrationShieldHours = 16f,
                HealHp = 60,
                CtBoost = 25f,
                RestoreHunger = 35f,
                RestoreThirst = 100f,
                BuffAtk = 12,
                BuffMag = 10,
                BuffDef = 8,
                BuffSpeed = 3,
                BuffMaxHp = 55,
                BuffDurationSeconds = 1200f
            });

            // 1 COMIDA PARA CADA STATUS (Buffs + Nutrição/Hidratação)
            Add(new ItemDefinition
            {
                Id = "food_atk_steak",
                Name = "Bife Tostado de Nabo Estelar",
                Description = "Bônus de Força (+8 ATQ) por 10 min. Restaura +65 Fome e +10 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 70,
                Weight = 0.35f,
                HealHp = 20,
                RestoreHunger = 65f,
                RestoreThirst = 10f,
                BuffAtk = 8,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "food_int_elixir_soup",
                Name = "Caldo Místico de Fruta-Cristal",
                Description = "Bônus de Inteligência / Poder Mágico (+10 MAG) por 10 min. Restaura +48 Fome e +62 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 95,
                Weight = 0.35f,
                HealHp = 20,
                RestoreHunger = 48f,
                RestoreThirst = 62f,
                BuffMag = 10,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "food_hp_pie",
                Name = "Torta Vital de Trigo Lunar",
                Description = "Bônus de Vitalidade (+45 HP Máx) por 10 min. Restaura +70 Fome e +12 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 85,
                Weight = 0.35f,
                HealHp = 35,
                RestoreHunger = 70f,
                RestoreThirst = 12f,
                BuffMaxHp = 45,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "food_mp_tea",
                Name = "Chá Nebuloso de Sabedoria",
                Description = "Bônus de Sabedoria (+25 Mana Máxima) por 10 min. Restaura +20 Fome, +75 Sede e Escudo (-30% sede por 7h).",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 90,
                Weight = 0.35f,
                IsDrink = true,
                BeverageKind = BeverageKind.ArcaneInfusion,
                HydrationDrainReduction = 0.30f,
                HydrationShieldHours = 7f,
                HealHp = 15,
                RestoreHunger = 20f,
                RestoreThirst = 75f,
                BuffMaxMp = 25,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "food_def_fondue",
                Name = "Fondue Cremoso Galáctico",
                Description = "Bônus de Resistência (+7 DEF) por 10 min. Restaura +62 Fome e +20 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 80,
                Weight = 0.35f,
                HealHp = 25,
                RestoreHunger = 62f,
                RestoreThirst = 20f,
                BuffDef = 7,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "food_spd_pepper",
                Name = "Espetinho Picante Solar",
                Description = "Bônus de Agilidade (+3 Velocidade / CT mais rápido) por 10 min. Restaura +58 Fome.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 90,
                Weight = 0.35f,
                HealHp = 15,
                RestoreHunger = 58f,
                RestoreThirst = 5f,
                BuffSpeed = 3,
                BuffDurationSeconds = 600f
            });
            Add(new ItemDefinition
            {
                Id = "food_crit_omelet",
                Name = "Omelete de Ovo de Cristal",
                Description = "Bônus de Precisão (+12% Crítico e +8% Acerto) por 10 min. Restaura +60 Fome e +15 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Normal,
                RequiredLevel = 1,
                BasePrice = 88,
                Weight = 0.35f,
                HealHp = 20,
                RestoreHunger = 60f,
                RestoreThirst = 15f,
                BuffCritChance = 0.12f,
                BuffHitChance = 0.08f,
                BuffDurationSeconds = 600f
            });

            // COMIDAS ESPECIAIS (Banquetes lendários da Cozinha Unificada — Nave-Mãe & Base Planetária)
            Add(new ItemDefinition
            {
                Id = "food_special_tupa_feast",
                Name = "Banquete Cósmico de Tupã [Especial]",
                Description = "Banquete cósmico completo: +12 ATQ, +12 MAG, +8 DEF, +3 VEL, +60 HP Máx, +30 MP Máx e +10% Crítico por 20 min. Restaura +100 Fome e +85 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 450,
                Weight = 0.60f,
                GridWidth = 2,
                GridHeight = 1,
                HealHp = 80,
                RestoreHunger = 100f,
                RestoreThirst = 85f,
                IsSpecialFood = true,
                BuffAtk = 12,
                BuffMag = 12,
                BuffDef = 8,
                BuffSpeed = 3,
                BuffMaxHp = 60,
                BuffMaxMp = 30,
                BuffCritChance = 0.10f,
                BuffHitChance = 0.06f,
                BuffDurationSeconds = 1200f
            });
            Add(new ItemDefinition
            {
                Id = "food_special_aether_ambrosia",
                Name = "Ambrosia de Aether [Especial]",
                Description = "Elixir gastronômico arcano: +18 MAG, +40 MP Máx, +6 DEF e +10% Crítico por 20 min. Restaura +80 Fome e +100 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 380,
                Weight = 0.60f,
                GridWidth = 2,
                GridHeight = 1,
                HealHp = 50,
                RestoreHunger = 80f,
                RestoreThirst = 100f,
                IsSpecialFood = true,
                BuffMag = 18,
                BuffMaxMp = 40,
                BuffDef = 6,
                BuffCritChance = 0.10f,
                BuffDurationSeconds = 1200f
            });
            Add(new ItemDefinition
            {
                Id = "food_special_titan_ration",
                Name = "Ração de Guerra dos Exilados [Especial]",
                Description = "Ração tática de alto vigor: +15 ATQ, +10 DEF, +80 HP Máx e +3 VEL por 20 min. Restaura +100 Fome e +75 Sede.",
                Category = ItemCategory.Food,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 360,
                Weight = 0.60f,
                GridWidth = 2,
                GridHeight = 1,
                HealHp = 90,
                RestoreHunger = 100f,
                RestoreThirst = 75f,
                IsSpecialFood = true,
                BuffAtk = 15,
                BuffDef = 10,
                BuffMaxHp = 80,
                BuffSpeed = 3,
                BuffDurationSeconds = 1200f
            });

            RegisterSuperiorFoodVariants();
        }

        /// <summary>
        /// Registra automaticamente a versão de NÍVEL SUPERIOR (★ Superior / ★ Reserva / ★ Obra-Prima) de cada prato culinário
        /// e bebida artesanal para recompensas de GRANDE SUCESSO na Cozinha: +1 grau de raridade, +50% nos buffs principais,
        /// Escudo de Hidratação fortalecido, cura/nutrição aprimoradas e +5 min de duração.
        /// </summary>
        private static void RegisterSuperiorFoodVariants()
        {
            string[] baseIds =
            {
                "food_atk_steak",
                "food_int_elixir_soup",
                "food_hp_pie",
                "food_mp_tea",
                "food_def_fondue",
                "food_spd_pepper",
                "food_crit_omelet",
                "food_special_tupa_feast",
                "food_special_aether_ambrosia",
                "food_special_titan_ration",
                // 10 Bebidas Artesanais & Especiais da Cozinha / Bar Cósmico
                "drink_cryo_mineral_tonic",
                "drink_starfruit_juice",
                "drink_galactic_milkshake",
                "drink_cosmic_espresso",
                "drink_plasma_energy",
                "drink_lunar_herbal_infusion",
                "drink_koor_spiced_ale",
                "drink_nebula_cider",
                "drink_void_lotus_elixir",
                "drink_anu_royal_mead"
            };

            for (int i = 0; i < baseIds.Length; i++)
            {
                if (!Items.TryGetValue(baseIds[i], out var b) || b == null) continue;

                int supAtk = ScaleSuperiorStat(b.BuffAtk, 1.50f, 3);
                int supMag = ScaleSuperiorStat(b.BuffMag, 1.50f, 3);
                int supDef = ScaleSuperiorStat(b.BuffDef, 1.50f, 3);
                int supSpd = ScaleSuperiorStat(b.BuffSpeed, 1.50f, 2);
                int supHp = ScaleSuperiorStat(b.BuffMaxHp, 1.50f, 20);
                int supMp = ScaleSuperiorStat(b.BuffMaxMp, 1.50f, 12);
                float supCrit = b.BuffCritChance > 0f ? Math.Min(0.45f, b.BuffCritChance + 0.05f) : 0f;
                float supHit = b.BuffHitChance > 0f ? Math.Min(0.40f, b.BuffHitChance + 0.04f) : 0f;
                int supHeal = b.HealHp > 0 ? (int)Math.Ceiling(b.HealHp * 1.60f) : 0;
                float supCt = b.CtBoost > 0f ? Math.Min(65f, (float)Math.Ceiling(b.CtBoost * 1.35f)) : 0f;
                float supHunger = b.RestoreHunger > 0f ? Math.Min(100f, b.RestoreHunger + 25f) : 0f;
                float supThirst = b.RestoreThirst > 0f ? Math.Min(100f, b.RestoreThirst + 20f) : 0f;
                float supShieldRed = b.IsDrink ? Math.Min(DrinkAndHydrationSystem.MaxHydrationDrainReduction, (b.HydrationDrainReduction > 0f ? b.HydrationDrainReduction : 0.25f) + 0.10f) : 0f;
                float supShieldHrs = b.IsDrink ? Math.Min(DrinkAndHydrationSystem.MaxHydrationShieldHours, (b.HydrationShieldHours > 0f ? b.HydrationShieldHours : 5f) + 4f) : 0f;
                float supDurationSeconds = Math.Max(900f, b.BuffDurationSeconds + 300f);
                int supMins = Math.Max(1, (int)Math.Round(supDurationSeconds / 60f));

                string cleanBaseName = b.Name.Replace(" [Especial]", "").Replace(" [Raro]", "").Trim();
                string supName = b.IsSpecialFood
                    ? cleanBaseName + " ★ Obra-Prima"
                    : (b.IsDrink && b.Id.StartsWith("drink_", StringComparison.Ordinal)
                        ? cleanBaseName + " ★ Reserva"
                        : cleanBaseName + " ★ Superior");

                EquipmentRarityTier supRarity = b.IsSpecialFood
                    ? EquipmentRarityTier.Legendary
                    : (b.RarityTier >= EquipmentRarityTier.Rare ? EquipmentRarityTier.Epic : EquipmentRarityTier.Rare);

                var statSummary = new List<string>(10);
                if (supAtk > 0) statSummary.Add($"+{supAtk} ATQ");
                if (supMag > 0) statSummary.Add($"+{supMag} MAG");
                if (supDef > 0) statSummary.Add($"+{supDef} DEF");
                if (supSpd > 0) statSummary.Add($"+{supSpd} VEL");
                if (supHp > 0) statSummary.Add($"+{supHp} HP Máx");
                if (supMp > 0) statSummary.Add($"+{supMp} MP Máx");
                if (supCrit > 0f) statSummary.Add($"+{(int)Math.Round(supCrit * 100f)}% Crít");
                if (supHit > 0f) statSummary.Add($"+{(int)Math.Round(supHit * 100f)}% Acerto");
                if (supCt > 0f) statSummary.Add($"+{supCt:0}% CT");

                string shieldSuffix = b.IsDrink && supShieldRed > 0f
                    ? $" · Escudo (-{(int)Math.Round(supShieldRed * 100f)}% sede · {supShieldHrs:0}h)"
                    : "";
                string desc = $"[Nível Superior — Grande Sucesso] {string.Join(", ", statSummary)} por {supMins} min · Cura {supHeal} HP · +{Math.Round(supHunger)} Fome / +{Math.Round(supThirst)} Sede{shieldSuffix}.";

                Add(new ItemDefinition
                {
                    Id = GetSuperiorFoodId(b.Id),
                    Name = supName,
                    Description = desc,
                    Category = ItemCategory.Food,
                    RarityTier = supRarity,
                    RequiredLevel = b.RequiredLevel,
                    BasePrice = (int)Math.Ceiling(b.BasePrice * 1.40f),
                    Weight = b.Weight,
                    GridWidth = b.GridWidth,
                    GridHeight = b.GridHeight,
                    ThumbnailResourcePath = b.GetThumbnailResourcePath(),
                    IsSpecialFood = b.IsSpecialFood,
                    IsSuperiorQuality = true,
                    IsDrink = b.IsDrink,
                    BeverageKind = b.BeverageKind,
                    DrinkCleanse = b.DrinkCleanse,
                    HydrationDrainReduction = supShieldRed,
                    HydrationShieldHours = supShieldHrs,
                    HealHp = supHeal,
                    CtBoost = supCt,
                    RestoreHunger = supHunger,
                    RestoreThirst = supThirst,
                    BuffAtk = supAtk,
                    BuffMag = supMag,
                    BuffDef = supDef,
                    BuffSpeed = supSpd,
                    BuffMaxHp = supHp,
                    BuffMaxMp = supMp,
                    BuffCritChance = supCrit,
                    BuffHitChance = supHit,
                    BuffDurationSeconds = supDurationSeconds
                });
            }
        }

        private static int ScaleSuperiorStat(int baseVal, float mult, int minAdd)
        {
            if (baseVal <= 0) return 0;
            return Math.Max(baseVal + minAdd, (int)Math.Ceiling(baseVal * mult));
        }

        private static void RegisterShipEquipments()
        {
            // ==================== 1. ARMAS DA NAVE (LASER & MÍSSIL -> ATAQUE) ====================
            Add(new ItemDefinition
            {
                Id = "ship_wpn_twin_laser",
                Name = "Canhão Laser Duplo [Nave]",
                Description = "Armamento laser rápido: +14 ATQ, +2 Velocidade e +15 Energia Máx.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 240,
                MaxStack = 20,
                Weight = 10.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 1,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.ShipWeapon,
                ThumbnailResourcePath = "Textures/UI/Items/ship_wpn_twin_laser",
                BonusAtk = 14,
                BonusSpeed = 2,
                ShipMaxEnergyBonus = 15f
            });
            Add(new ItemDefinition
            {
                Id = "ship_wpn_heavy_torpedo",
                Name = "Lançador de Torpedos Pesados [Nave]",
                Description = "Mísseis de alto impacto orbital: +24 ATQ, +5% Crítico e +20 Energia Máx.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Rare,
                BasePrice = 340,
                MaxStack = 20,
                Weight = 12.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 2,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.ShipWeapon,
                ThumbnailResourcePath = "Textures/UI/Items/ship_wpn_heavy_torpedo",
                BonusAtk = 24,
                BonusCritChance = 0.05f,
                ShipMaxEnergyBonus = 20f
            });
            Add(new ItemDefinition
            {
                Id = "ship_wpn_rail_missiles",
                Name = "Bateria de Mísseis Railgun [Nave]",
                Description = "Salva guiada de longo alcance: +20 ATQ, +12% Precisão, +10% Crítico e +25 Energia Máx.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 380,
                MaxStack = 20,
                Weight = 11.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 3,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.ShipWeapon,
                ThumbnailResourcePath = "Textures/UI/Items/ship_wpn_rail_missiles",
                BonusAtk = 20,
                BonusHitChance = 0.12f,
                BonusCritChance = 0.10f,
                ShipMaxEnergyBonus = 25f
            });
            Add(new ItemDefinition
            {
                Id = "ship_wpn_nova_plasma_cannon",
                Name = "Canhão Laser & Míssil Supernova [Nave]",
                Description = "Artilharia híbrida de elite da Nave-Mãe: +36 ATQ, +14% Crítico e +35 Energia Máx.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Legendary,
                BasePrice = 620,
                MaxStack = 20,
                Weight = 13.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 5,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.ShipWeapon,
                ThumbnailResourcePath = "Textures/UI/SpaceCombat/gear_ship_weapon_supernova",
                BonusAtk = 36,
                BonusCritChance = 0.14f,
                BonusHitChance = 0.10f,
                ShipMaxEnergyBonus = 35f
            });

            // ==================== 2. CAMPO DE FORÇA / ESCUDO DA NAVE (-> DEFESA) ====================
            Add(new ItemDefinition
            {
                Id = "ship_arm_titanium_plate",
                Name = "Campo de Força Titânio Mk.I [Nave]",
                Description = "Barreira defensiva + blindagem: +110 HP Máx, +10 DEF e +65 Escudo.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 280,
                MaxStack = 20,
                Weight = 12.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 1,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.ShipArmor,
                ThumbnailResourcePath = "Textures/UI/Items/ship_arm_titanium_plate",
                BonusMaxHp = 110,
                BonusDef = 10,
                ShipShieldBonus = 65f
            });
            Add(new ItemDefinition
            {
                Id = "ship_arm_deflector_hull",
                Name = "Escudo Defletor Aether Mk.II [Nave]",
                Description = "Campo de força energético avançado: +180 HP Máx, +16 DEF e +130 Escudo.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Rare,
                BasePrice = 440,
                MaxStack = 20,
                Weight = 14.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 3,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.ShipArmor,
                ThumbnailResourcePath = "Textures/UI/Items/ship_arm_deflector_hull",
                BonusMaxHp = 180,
                BonusDef = 16,
                ShipShieldBonus = 130f
            });
            Add(new ItemDefinition
            {
                Id = "ship_shield_aegis_prism",
                Name = "Campo de Força Prisma Aegis [Nave]",
                Description = "Domo defletor prismático soberano: +240 HP Máx, +24 DEF e +210 Escudo.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Legendary,
                BasePrice = 680,
                MaxStack = 20,
                Weight = 15.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 5,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.ShipArmor,
                ThumbnailResourcePath = "Textures/UI/SpaceCombat/gear_ship_shield_prism",
                BonusMaxHp = 240,
                BonusDef = 24,
                ShipShieldBonus = 210f
            });

            // ==================== 3. MOTOR DE DOBRA DA NAVE (-> VELOCIDADE DE DESLOCAMENTO) ====================
            Add(new ItemDefinition
            {
                Id = "ship_mod_ion_thruster",
                Name = "Motor de Dobra Iônico Mk.I [Nave]",
                Description = "Impulsiona velocidade de cruzeiro e dobra: +5 Velocidade, +22 m/s Voo e +8% Precisão.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 260,
                MaxStack = 20,
                Weight = 8.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 1,
                GemSlots = 1,
                EquipSlot = EquipmentSlot.ShipModule,
                ThumbnailResourcePath = "Textures/UI/Items/ship_mod_ion_thruster",
                BonusSpeed = 5,
                BonusHitChance = 0.08f,
                ShipWarpSpeedBonus = 22f
            });
            Add(new ItemDefinition
            {
                Id = "ship_mod_marshal_radar",
                Name = "Motor & Navegação Marechal Mk.II [Nave]",
                Description = "Dobra tática com mira assistida: +10 ATQ, +12% Crítico, +10% Precisão e +30 m/s Voo.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 420,
                MaxStack = 20,
                Weight = 9.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 3,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.ShipModule,
                ThumbnailResourcePath = "Textures/UI/Items/ship_mod_marshal_radar",
                BonusAtk = 10,
                BonusSpeed = 6,
                BonusCritChance = 0.12f,
                BonusHitChance = 0.10f,
                ShipWarpSpeedBonus = 30f
            });
            Add(new ItemDefinition
            {
                Id = "ship_warp_tachyon_core",
                Name = "Motor de Dobra Táquion Soberano [Nave]",
                Description = "Dobra hiper-espacial de ponta: +10 Velocidade, +48 m/s Voo e aceleração estelar extrema.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Legendary,
                BasePrice = 640,
                MaxStack = 20,
                Weight = 9.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 5,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.ShipModule,
                ThumbnailResourcePath = "Textures/UI/SpaceCombat/gear_ship_warp_tachyon",
                BonusSpeed = 10,
                BonusHitChance = 0.10f,
                ShipWarpSpeedBonus = 48f
            });

            // ==================== 4. IA REGENERATIVA DA NAVE (-> REGEN PASSIVA VIDA & FORÇA DE ATAQUE) ====================
            Add(new ItemDefinition
            {
                Id = "ship_ai_nanite_v1",
                Name = "IA Regenerativa Nanita Mk.I [Nave]",
                Description = "Auto-reparo de casco e recarga de força para ataques: +6 HP/s, +9 Energia/s e +30 Energia Máx.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Normal,
                BasePrice = 280,
                MaxStack = 20,
                Weight = 6.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 1,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.ShipRegenAi,
                ThumbnailResourcePath = "Textures/UI/SpaceCombat/gear_ship_regen_ai",
                ShipHullRegenPerSec = 6f,
                ShipEnergyRegenPerSec = 9f,
                ShipMaxEnergyBonus = 30f
            });
            Add(new ItemDefinition
            {
                Id = "ship_ai_aether_core_v2",
                Name = "IA Regenerativa Núcleo Aether Mk.II [Nave]",
                Description = "Matriz bio-quântica contínua: +12 HP/s, +16 Energia/s, +60 Energia Máx e +6 ATQ.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Epic,
                BasePrice = 480,
                MaxStack = 20,
                Weight = 7.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 3,
                GemSlots = 2,
                EquipSlot = EquipmentSlot.ShipRegenAi,
                ThumbnailResourcePath = "Textures/UI/SpaceCombat/gear_ship_regen_aether_v2",
                BonusAtk = 6,
                ShipHullRegenPerSec = 12f,
                ShipEnergyRegenPerSec = 16f,
                ShipMaxEnergyBonus = 60f
            });
            Add(new ItemDefinition
            {
                Id = "ship_ai_sovereign_singularity",
                Name = "IA Regenerativa Singularidade de ANU [Nave]",
                Description = "Consciência estelar suprema: +20 HP/s, +26 Energia/s, +100 Energia Máx, +12 ATQ e +8 DEF.",
                Category = ItemCategory.ShipPart,
                RarityTier = EquipmentRarityTier.Legendary,
                BasePrice = 760,
                MaxStack = 20,
                Weight = 8.0f,
                GridWidth = 2,
                GridHeight = 2,
                RequiredLevel = 5,
                GemSlots = 3,
                EquipSlot = EquipmentSlot.ShipRegenAi,
                ThumbnailResourcePath = "Textures/UI/SpaceCombat/gear_ship_regen_singularity",
                BonusAtk = 12,
                BonusDef = 8,
                ShipHullRegenPerSec = 20f,
                ShipEnergyRegenPerSec = 26f,
                ShipMaxEnergyBonus = 100f
            });

            // ==================== 5. PROJETOS (BLUEPRINTS) DA FORJA ESPACIAL (DROP DE MONSTROS, BOSSES & ÓRBITA) ====================
            AddShipBlueprint("bp_ship_wpn_heavy_torpedo", "Blueprint: Torpedos Pesados [Nave]",
                "Projeto holográfico raro. Decodifique na Forja Espacial do Hangar para liberar a fabricação do Lançador de Torpedos Pesados.",
                EquipmentRarityTier.Rare, 320, "Textures/UI/ShipForge/icon_blueprint_rare");
            AddShipBlueprint("bp_ship_arm_deflector_hull", "Blueprint: Escudo Defletor Aether Mk.II [Nave]",
                "Projeto holográfico raro. Decodifique na Forja Espacial do Hangar para liberar a fabricação do Escudo Defletor Aether Mk.II.",
                EquipmentRarityTier.Rare, 340, "Textures/UI/ShipForge/icon_blueprint_rare");

            AddShipBlueprint("bp_ship_wpn_rail_missiles", "Blueprint: Mísseis Railgun [Nave]",
                "Projeto holográfico épico. Decodifique na Forja Espacial do Hangar para liberar a fabricação da Bateria de Mísseis Railgun.",
                EquipmentRarityTier.Epic, 580, "Textures/UI/ShipForge/icon_blueprint_epic");
            AddShipBlueprint("bp_ship_mod_marshal_radar", "Blueprint: Motor & Radar Marechal Mk.II [Nave]",
                "Projeto holográfico épico. Decodifique na Forja Espacial do Hangar para liberar a fabricação do Motor & Navegação Marechal Mk.II.",
                EquipmentRarityTier.Epic, 600, "Textures/UI/ShipForge/icon_blueprint_epic");
            AddShipBlueprint("bp_ship_ai_aether_core_v2", "Blueprint: IA Núcleo Aether Mk.II [Nave]",
                "Projeto holográfico épico. Decodifique na Forja Espacial do Hangar para liberar a fabricação da IA Regenerativa Núcleo Aether Mk.II.",
                EquipmentRarityTier.Epic, 640, "Textures/UI/ShipForge/icon_blueprint_epic");

            AddShipBlueprint("bp_ship_wpn_nova_plasma_cannon", "Blueprint: Canhão Supernova [Nave]",
                "Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar o Canhão Laser & Míssil Supernova.",
                EquipmentRarityTier.Legendary, 1150, "Textures/UI/ShipForge/icon_blueprint_legendary");
            AddShipBlueprint("bp_ship_shield_aegis_prism", "Blueprint: Campo Prisma Aegis [Nave]",
                "Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar o Campo de Força Prisma Aegis.",
                EquipmentRarityTier.Legendary, 1200, "Textures/UI/ShipForge/icon_blueprint_legendary");
            AddShipBlueprint("bp_ship_warp_tachyon_core", "Blueprint: Motor Táquion Soberano [Nave]",
                "Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar o Motor de Dobra Táquion Soberano.",
                EquipmentRarityTier.Legendary, 1180, "Textures/UI/ShipForge/icon_blueprint_legendary");
            AddShipBlueprint("bp_ship_ai_sovereign_singularity", "Blueprint: IA Singularidade de ANU [Nave]",
                "Projeto mestre lendário. Decodifique na Forja Espacial do Hangar para forjar a IA Regenerativa Singularidade de ANU.",
                EquipmentRarityTier.Legendary, 1320, "Textures/UI/ShipForge/icon_blueprint_legendary");

            // 7 Fragmentos dos Cristais do Destino + Anel que Conecta as Dimensões (Grupo A)
            Add(new ItemDefinition { Id = "frag_01_materia", Name = "Fragmento 1 — Cristal da Matéria (Khar-Dûn)", Description = "Primeiro fragmento da Espada do Destino: obsidiana e ouro com relâmpagos prateados.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_01" });
            Add(new ItemDefinition { Id = "frag_02_vida", Name = "Fragmento 2 — Cristal da Chama Solar (Vael-Mora)", Description = "Segundo fragmento da Espada do Destino: núcleo solar rubi em astrolábio octogonal de ouro.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_02" });
            Add(new ItemDefinition { Id = "frag_03_energia", Name = "Fragmento 3 — Cristal Cinético (Ferrum-IX)", Description = "Terceiro fragmento da Espada do Destino: pilar cinético de cristal ciano sobre base dourada.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_03" });
            Add(new ItemDefinition { Id = "frag_04_mente", Name = "Fragmento 4 — Cristal da Memória (Nó-Zero)", Description = "Quarto fragmento da Espada do Destino: prisma de cristal suspenso em anéis de ouro, guardião da memória.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_04" });
            Add(new ItemDefinition { Id = "frag_05_tempo", Name = "Fragmento 5 — Cristal do Futuro (Miragem de Vidro)", Description = "Quinto fragmento da Espada do Destino: obelisco de ametista com constelações e 3º Olho.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_05" });
            Add(new ItemDefinition { Id = "frag_06_espaco", Name = "Fragmento 6 — Cristal da Adaptação (Selva de Vyr)", Description = "Sexto fragmento da Espada do Destino: bio-cristal esmeralda com a Árvore da Vida dourada.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_06" });
            Add(new ItemDefinition { Id = "frag_07_convergencia", Name = "Fragmento 7 — Cristal da Penumbra (Santuário do Eclipse)", Description = "Sétimo fragmento da Espada do Destino: crescentes gêmeos de Luz Solar e Vazio Violeta.", Category = ItemCategory.Ore, BasePrice = 1000, MaxStack = 1, ResourceModelPath = "Models/Crystals/cristal_destino_07" });
            Add(new ItemDefinition
            {
                Id = "wpn_espada_do_destino",
                Name = "Espada do Destino",
                Description = "Lâmina soberana alada de ANU empunhada pelo protagonista desde a queda em Khar-Dûn. Canaliza os 7 Fragmentos dos Cristais do Destino.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Weapon,
                RarityTier = EquipmentRarityTier.Rare,
                WeaponKind = WeaponKind.Sword,
                WeaponCategory = WeaponCombatCategory.OneHandMelee,
                IsTwoHanded = false,
                VisualAssetId = "wpn_t4_espada_2m",
                ResourceModelPath = "Models/Weapons/wpn_t4_espada_2m",
                ThumbnailResourcePath = "Textures/UI/Items/wpn_espada_do_destino",
                BasePrice = 1200,
                MaxStack = 1,
                Weight = 0f,
                RequiredLevel = 1,
                GemSlots = 2,
                BonusAtk = 108,
                BonusMag = 68,
                BonusDef = 20,
                BonusSpeed = 4,
                BonusStr = 6,
                BonusInt = 4,
                BonusCritChance = 0.15f,
                BonusHitChance = 0.12f,
                SpecialEffect = "Lâmina Real de ANU · +5% Crítico"
            });
            Add(new ItemDefinition
            {
                Id = "eq_escudo_do_destino",
                Name = "Escudo do Destino",
                Description = "Égide espiral de nácar real de ANU empunhada pelo protagonista desde a queda em Khar-Dûn. Protege o portador em combate próximo.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Shield,
                RarityTier = EquipmentRarityTier.Rare,
                WeaponKind = WeaponKind.Shield,
                WeaponCategory = WeaponCombatCategory.ShieldOffHand,
                IsTwoHanded = false,
                VisualAssetId = "eq_escudo_do_destino",
                ResourceModelPath = "Models/Weapons/eq_escudo_do_destino",
                ThumbnailResourcePath = "Textures/UI/Items/eq_escudo_do_destino",
                GridWidth = 2,
                GridHeight = 2,
                BasePrice = 1100,
                MaxStack = 1,
                Weight = 3.6f,
                RequiredLevel = 1,
                GemSlots = 2,
                BonusDef = 12,
                BonusMDef = 8,
                BonusMaxHp = 35,
                BonusSta = 2,
                SpecialEffect = "Égide Real de ANU · Defesa Frontal"
            });
            Add(new ItemDefinition
            {
                Id = "relic_dimensional_ring",
                Name = "Anel que Conecta as Dimensões [Relíquia Real de ANU]",
                Description = "Relíquia soberana herdada do Grande Rei de ANU; armazena e sincroniza as 22 Classes Arcanas.",
                Category = ItemCategory.Equipment,
                EquipSlot = EquipmentSlot.Ring,
                BasePrice = 2500,
                MaxStack = 1,
                Weight = 0f,
                BonusAtk = 12,
                BonusMag = 12,
                BonusDef = 10,
                BonusSpeed = 3,
                BonusMaxHp = 50,
                BonusMaxMp = 30
            });

            // Catálogo Completo Oficial dos 6 Tiers (Normal=1 .. Únicas=6) + 9 Armas Únicas 3D + 6 Ultra Lendárias 3D
            SixTierEquipmentCatalog.RegisterAll(Add);

            // 36 Armaduras (6 por Tier: 2 Pesadas + 2 Médias + 2 Leves c/ Habilidades Únicas) + 30 Anéis (Proteção + 4 Atributos c/ Attack Speed)
            TieredGearAndJewelrySystem.RegisterCoreArmorsAndRings(Add);

            // 36 Gemas Oficiais (6 famílias: Rubi, Safira, Esmeralda, Diamante, Ametista, Opala × 6 Tiers T1..T6)
            GemSocketCatalog.RegisterAll36Gems(Add);

            // Vael-Mora (3ª fase): chaves, Memória Intacta de ANU, drops dos 3 Guardiões, amuleto do labirinto
            PlanetDiscover.Core.VaelMora.VaelMoraItemCatalog.RegisterAll(Add);

            // Relíquia do 1º Boss (feat/boss-genese): Cristal da Gênese Viva → skill Raízes da Gênese + gancho de Vael-Mora
            Add(GenesisRootsSkill.BuildRelicItem());

            // Relíquias narrativas históricas dos Capítulos VII e IX (Codex)
            Add(new ItemDefinition
            {
                Id = "relic_mapa_eclipse",
                Name = "Mapa do Santuário do Eclipse",
                Description = "Mapa estelar cifrado entregue por Kieran Ashvale na Fenda dos Destroços; revela a rota orbital para o Santuário do Eclipse Perpétuo.",
                Category = ItemCategory.Ore,
                BasePrice = 0,
                MaxStack = 1,
                Weight = 0f,
                IsStoryBound = true,
                ThumbnailResourcePath = "Textures/UI/Items/frag_07_convergencia"
            });
            Add(new ItemDefinition
            {
                Id = "relic_sextante_vivo",
                Name = "Sextante Vivo",
                Description = "Instrumento gravitacional de Darian Locke forjado no Mar de Névoa Ômega; abre a passagem pela tempestade iônica até o Coração de ANU.",
                Category = ItemCategory.Ore,
                BasePrice = 0,
                MaxStack = 1,
                Weight = 0f,
                IsStoryBound = true,
                ThumbnailResourcePath = "Textures/UI/Items/relic_dimensional_ring"
            });

            // 7 Cristais do Destino como gemas únicas (encaixes do destino da Espada do Destino) — DestinyCrystalGems.cs
            DestinyCrystalGems.RegisterAll(Add);

            // Tier dedicada ÚNICO DE CHEFE (BossUnique): relíquias e equipamentos exclusivos de Chefes (nunca à venda em lojas)
            BossUniqueItemRules.RegisterCuratedBossUniqueItems(Add);
        }

        private static void Add(ItemDefinition def)
        {
            HistoricalItemRules.ApplyFlags(def);
            BossUniqueItemRules.ApplyFlags(def);
            if (HistoricalItemRules.IsPet(def))
            {
                def.Weight = 0f;
                def.MaxStack = 1;
            }
            if (string.IsNullOrEmpty(def.ThumbnailResourcePath))
                def.ThumbnailResourcePath = "Textures/UI/Items/" + def.Id;

            // Equipamento NUNCA empilha: cada peça tem seus próprios encaixes de gema/qualidade e ocupa a grade sozinha
            // (eq_exoarmor & cia estavam com MaxStack 5-10 por engano). Saves antigos com pilha > 1 continuam válidos.
            if (def.Category == ItemCategory.Equipment || def.EquipSlot != EquipmentSlot.None)
                def.MaxStack = 1;

            if (string.IsNullOrEmpty(def.ArmorSetId) && ArmorSetCatalog.IsArmorSetSlot(def.EquipSlot))
                def.ArmorSetId = ArmorSetCatalog.ResolveArmorSetId(def);

            // Regra oficial do Inventário 10x8 (estilo Champions of Norrath):
            // 1º Armas de 1 mão ocupam EXATAMENTE 1x1 (1 quadrado).
            // 2º Armas de 2 mãos ocupam EXATAMENTE 1x2 (1 largura x 2 altura).
            if (def.EquipSlot == EquipmentSlot.Weapon)
            {
                bool isTwoHandedWeapon = def.IsTwoHanded
                    || def.WeaponCategory == WeaponCombatCategory.TwoHandMelee
                    || def.WeaponCategory == WeaponCombatCategory.TwoHandRanged
                    || def.WeaponKind == WeaponKind.Bow
                    || def.WeaponKind == WeaponKind.Rifle
                    || def.WeaponKind == WeaponKind.Staff
                    || def.WeaponKind == WeaponKind.Scythe
                    || def.WeaponKind == WeaponKind.Trident
                    || def.WeaponKind == WeaponKind.AnchorBlade
                    || (def.WeaponKind == WeaponKind.Axe && def.WeaponCategory != WeaponCombatCategory.OneHandMelee);
                def.IsTwoHanded = isTwoHandedWeapon;
                def.GridWidth = 1;
                def.GridHeight = isTwoHandedWeapon ? 2 : 1;
            }

            Items[def.Id] = def;
        }

        public static ItemDefinition Get(string itemId)
        {
            if (itemId == null) return null;
            if (Items.TryGetValue(itemId, out var def)) return def;

            // Resolução sob demanda dos Colares de Habilidade (neck_{skillId}_t1..t6) sem dependência circular!
            var neck = TieredGearAndJewelrySystem.TryBuildSkillNecklaceOnDemand(itemId);
            if (neck != null)
            {
                Add(neck);
                return neck;
            }
            return null;
        }

        public static void EnsureAllSkillNecklacesLoaded()
        {
            TieredGearAndJewelrySystem.EnsureAllSkillNecklacesRegistered(Add);
        }

        public static IEnumerable<ItemDefinition> All => Items.Values;

        private static void AddShipBlueprint(string id, string name, string desc, EquipmentRarityTier rarity, int basePrice, string thumbPath)
        {
            Add(new ItemDefinition
            {
                Id = id,
                Name = name,
                Description = desc,
                Category = ItemCategory.MonsterDrop,
                RarityTier = rarity,
                BasePrice = basePrice,
                MaxStack = 20,
                Weight = 0.10f,
                GridWidth = 1,
                GridHeight = 1,
                RequiredLevel = 1,
                ThumbnailResourcePath = thumbPath,
                ResourceModelPath = "Models/Blueprints/" + id
            });
        }

        public static float QualityPriceMultiplier(ItemQuality quality)
        {
            switch (quality)
            {
                case ItemQuality.Silver: return 1.25f;
                case ItemQuality.Gold: return 1.60f;
                case ItemQuality.Cosmic: return 2.20f;
                default: return 1.0f;
            }
        }
    }
}
