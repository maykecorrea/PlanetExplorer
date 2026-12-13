using System.Collections.Generic;

namespace PlanetDiscover.Core.Items
{
    public class CraftingIngredient
    {
        public string ItemId;
        public int Quantity;
    }

    public class CraftingRecipe
    {
        public string RecipeId;
        public string ResultItemId;
        public int ResultQuantity;
        public int RequiredArmoryLevel;
        public bool RequiresMainBasePlanet;
        public List<CraftingIngredient> Ingredients;
    }

    public static class CraftingEngine
    {
        public const string MainBasePlanetId = "planet_terra_verde";

        public static readonly List<CraftingRecipe> Recipes = new List<CraftingRecipe>
        {
            // --- POÇÕES & SUPRIMENTOS ---
            new CraftingRecipe
            {
                RecipeId = "craft_heal_potion",
                ResultItemId = "pot_heal",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 2 },
                    new CraftingIngredient { ItemId = "drop_slime", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_heal_potion_high",
                ResultItemId = "pot_heal_high",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 },
                    new CraftingIngredient { ItemId = "drop_slime", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ct_elixir",
                ResultItemId = "pot_ct",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "drop_magma", Quantity = 1 }
                }
            },
            // --- ALQUIMIA DE POÇÕES DE BUFF ---
            new CraftingRecipe
            {
                RecipeId = "craft_pot_fury_t1",
                ResultItemId = "pot_fury_t1",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_arcane_t1",
                ResultItemId = "pot_arcane_t1",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_moonwheat", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_iron_t1",
                ResultItemId = "pot_iron_t1",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_vital_regen",
                ResultItemId = "pot_vital_regen",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_haste_t1",
                ResultItemId = "pot_haste_t1",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_crit_t1",
                ResultItemId = "pot_crit_t1",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_solarpepper", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_panacea",
                ResultItemId = "pot_panacea",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_xp_boost",
                ResultItemId = "pot_xp_boost",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_crystal_luck",
                ResultItemId = "pot_crystal_luck",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "ore_crystal", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_pot_supreme_anu",
                ResultItemId = "pot_supreme_anu",
                ResultQuantity = 1,
                RequiredArmoryLevel = 3,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 2 },
                    new CraftingIngredient { ItemId = "ore_crystal", Quantity = 2 },
                    new CraftingIngredient { ItemId = "drop_void", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_fertilizer",
                ResultItemId = "item_fertilizer",
                ResultQuantity = 3,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 },
                    new CraftingIngredient { ItemId = "drop_slime", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_warp_fuel",
                ResultItemId = "item_warp_fuel",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "ore_crystal", Quantity = 1 },
                    new CraftingIngredient { ItemId = "ore_iron", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_warp_fuel_resources",
                ResultItemId = "item_warp_fuel",
                ResultQuantity = 2,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_fertilizer_organic",
                ResultItemId = "item_fertilizer",
                ResultQuantity = 3,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 }
                }
            },

            // --- MOCHILAS MÉDICAS (20 / 50 / 150) ---
            new CraftingRecipe
            {
                RecipeId = "craft_backpack_t1",
                ResultItemId = "eq_backpack_t1",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_backpack_t2",
                ResultItemId = "eq_backpack_t2",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 4 },
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_backpack_t3",
                ResultItemId = "eq_backpack_t3",
                ResultQuantity = 1,
                RequiredArmoryLevel = 3,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 6 },
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 5 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 5 },
                    new CraftingIngredient { ItemId = "ore_crystal", Quantity = 2 }
                }
            },

            // --- ARMAS & ESCUDO ---
            new CraftingRecipe
            {
                RecipeId = "craft_sword_iron",
                ResultItemId = "eq_sword_iron",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_plasma_blade",
                ResultItemId = "eq_plasmablade",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "ore_iron", Quantity = 3 },
                    new CraftingIngredient { ItemId = "drop_magma", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_axe_plasma",
                ResultItemId = "eq_axe_plasma",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 4 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_shield_aegis",
                ResultItemId = "eq_shield_aegis",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_aether_staff",
                ResultItemId = "eq_aetherstaff",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "ore_crystal", Quantity = 2 },
                    new CraftingIngredient { ItemId = "drop_void", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_bow_cosmic",
                ResultItemId = "eq_bow_cosmic",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_rifle_pulse",
                ResultItemId = "eq_rifle_pulse",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 4 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 3 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_dual_pistols",
                ResultItemId = "eq_dual_pistols",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_spellbook_void",
                ResultItemId = "eq_spellbook_void",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 3 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_antimatter_orb",
                ResultItemId = "eq_antimatter_orb",
                ResultQuantity = 1,
                RequiredArmoryLevel = 3,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 5 },
                    new CraftingIngredient { ItemId = "ore_crystal", Quantity = 2 }
                }
            },

            // --- ARMADURAS (CORPO, OMBRO, ANTEBRAÇO, BRAÇO, PERNA/CANELEIRA/JOELHO, PÉS) ---
            new CraftingRecipe
            {
                RecipeId = "craft_exoarmor_resources",
                ResultItemId = "eq_exoarmor",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_shoulder_pauldron",
                ResultItemId = "eq_shoulder_pauldron",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_forearm_bracer",
                ResultItemId = "eq_forearm_bracer",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_arm_vambrace",
                ResultItemId = "eq_arm_vambrace",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_leg_greaves",
                ResultItemId = "eq_leg_greaves",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_feet_boots",
                ResultItemId = "eq_feet_boots",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },

            // --- ACESSÓRIOS (CABEÇA, COLAR, ANEL, ARMA OCULTA) ---
            new CraftingRecipe
            {
                RecipeId = "craft_head_cocar_tech",
                ResultItemId = "eq_head_cocar_tech",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_necklace_crystal",
                ResultItemId = "eq_necklace_crystal",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ring_aether",
                ResultItemId = "eq_ring_aether",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_hidden_blade",
                ResultItemId = "eq_hidden_blade",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 3 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },

            // --- COMIDAS DE BUFF (1 POR STATUS) ---
            new CraftingRecipe
            {
                RecipeId = "cook_atk_steak",
                ResultItemId = "food_atk_steak",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_int_elixir_soup",
                ResultItemId = "food_int_elixir_soup",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_hp_pie",
                ResultItemId = "food_hp_pie",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_moonwheat", Quantity = 2 },
                    new CraftingIngredient { ItemId = "prod_egg", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_mp_tea",
                ResultItemId = "food_mp_tea",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 },
                    new CraftingIngredient { ItemId = "prod_wool", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_def_fondue",
                ResultItemId = "food_def_fondue",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 2 },
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_spd_pepper",
                ResultItemId = "food_spd_pepper",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_solarpepper", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_crit_omelet",
                ResultItemId = "food_crit_omelet",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "prod_egg", Quantity = 2 },
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 }
                }
            },

            // --- COMIDAS ESPECIAIS (APENAS NO PLANETA BASE PRINCIPAL!) ---
            new CraftingRecipe
            {
                RecipeId = "cook_special_tupa_feast",
                ResultItemId = "food_special_tupa_feast",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 2 },
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_special_aether_ambrosia",
                ResultItemId = "food_special_aether_ambrosia",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "prod_egg", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "cook_special_titan_ration",
                ResultItemId = "food_special_titan_ration",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "crop_moonwheat", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_solarpepper", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 }
                }
            },

            // --- BEBIDAS ARTESANAIS, CAFÉS, ENERGÉTICOS, INFUSÕES & ELIXIRES (COZINHA / BAR CÓSMICO) ---
            new CraftingRecipe
            {
                RecipeId = "brew_cryo_mineral_tonic",
                ResultItemId = "drink_cryo_mineral_tonic",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 2 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_starfruit_juice",
                ResultItemId = "drink_starfruit_juice",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_galactic_milkshake",
                ResultItemId = "drink_galactic_milkshake",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_cosmic_espresso",
                ResultItemId = "drink_cosmic_espresso",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_plasma_energy",
                ResultItemId = "drink_plasma_energy",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_solarpepper", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_lunar_herbal_infusion",
                ResultItemId = "drink_lunar_herbal_infusion",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_moonwheat", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_koor_spiced_ale",
                ResultItemId = "drink_koor_spiced_ale",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_moonwheat", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_nebula_cider",
                ResultItemId = "drink_nebula_cider",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_turnip", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_void_lotus_elixir",
                ResultItemId = "drink_void_lotus_elixir",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 2 },
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "crop_solarpepper", Quantity = 1 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "brew_anu_royal_mead",
                ResultItemId = "drink_anu_royal_mead",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "drink_purified_water", Quantity = 2 },
                    new CraftingIngredient { ItemId = "crop_crystalberry", Quantity = 1 },
                    new CraftingIngredient { ItemId = "prod_milk", Quantity = 1 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 1 }
                }
            },

            // --- EQUIPAMENTOS DE NAVE (HANGAR / FORJA) ---
            new CraftingRecipe
            {
                RecipeId = "craft_ship_twin_laser",
                ResultItemId = "ship_wpn_twin_laser",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 6 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 4 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ship_heavy_torpedo",
                ResultItemId = "ship_wpn_heavy_torpedo",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 10 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 6 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ship_rail_missiles",
                ResultItemId = "ship_wpn_rail_missiles",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 9 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 9 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ship_titanium_plate",
                ResultItemId = "ship_arm_titanium_plate",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 8 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 2 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ship_deflector_hull",
                ResultItemId = "ship_arm_deflector_hull",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 12 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 8 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ship_ion_thruster",
                ResultItemId = "ship_mod_ion_thruster",
                ResultQuantity = 1,
                RequiredArmoryLevel = 1,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 5 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 6 }
                }
            },
            new CraftingRecipe
            {
                RecipeId = "craft_ship_marshal_radar",
                ResultItemId = "ship_mod_marshal_radar",
                ResultQuantity = 1,
                RequiredArmoryLevel = 2,
                RequiresMainBasePlanet = true,
                Ingredients = new List<CraftingIngredient>
                {
                    new CraftingIngredient { ItemId = "res_metals", Quantity = 7 },
                    new CraftingIngredient { ItemId = "res_minerals", Quantity = 9 },
                    new CraftingIngredient { ItemId = "res_organic", Quantity = 3 }
                }
            }
        };

        public static bool CanCraft(CraftingRecipe recipe, InventorySystem inv, int armoryLevel, string currentPlanetId = MainBasePlanetId)
        {
            if (recipe == null || armoryLevel < recipe.RequiredArmoryLevel)
                return false;

            if (recipe.RequiresMainBasePlanet && currentPlanetId != MainBasePlanetId)
                return false;

            foreach (var ing in recipe.Ingredients)
            {
                if (inv.GetCount(ing.ItemId) < ing.Quantity)
                    return false;
            }
            return true;
        }

        public static bool Craft(string recipeId, InventorySystem inv, int armoryLevel, out string reason)
        {
            return Craft(recipeId, inv, armoryLevel, MainBasePlanetId, out reason);
        }

        public static bool Craft(string recipeId, InventorySystem inv, int armoryLevel, string currentPlanetId, out string reason)
        {
            var recipe = Recipes.Find(r => r.RecipeId == recipeId);
            if (recipe == null)
            {
                reason = "Receita desconhecida.";
                return false;
            }

            if (recipe.RequiresMainBasePlanet && currentPlanetId != MainBasePlanetId)
            {
                reason = "Comidas Especiais só podem ser fabricadas na Base Principal (Terra Nova)!";
                return false;
            }

            if (armoryLevel < recipe.RequiredArmoryLevel)
            {
                reason = $"Requer Forja/Lab Nível {recipe.RequiredArmoryLevel}.";
                return false;
            }

            foreach (var ing in recipe.Ingredients)
            {
                if (inv.GetCount(ing.ItemId) < ing.Quantity)
                {
                    var item = ItemCatalog.Get(ing.ItemId);
                    reason = $"Falta ingrediente: {item?.Name ?? ing.ItemId}.";
                    return false;
                }
            }

            foreach (var ing in recipe.Ingredients)
                inv.RemoveItem(ing.ItemId, ing.Quantity);

            if (!inv.AddItem(recipe.ResultItemId, recipe.ResultQuantity))
            {
                foreach (var ing in recipe.Ingredients)
                    inv.AddItem(ing.ItemId, ing.Quantity);
                reason = "Inventário cheio.";
                return false;
            }

            var resDef = ItemCatalog.Get(recipe.ResultItemId);
            reason = $"Fabricado {recipe.ResultQuantity}x {resDef?.Name ?? recipe.ResultItemId}.";
            return true;
        }
    }
}
