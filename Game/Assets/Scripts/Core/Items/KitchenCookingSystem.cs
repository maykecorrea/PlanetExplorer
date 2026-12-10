using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    public enum KitchenLocation
    {
        MotherShipGalley = 0,
        PlanetaryBase = 1
    }

    public enum KitchenRecipeCategory
    {
        All = 0,
        CombatBuff = 1,
        SpecialBanquet = 2
    }

    public sealed class KitchenRecipeInfo
    {
        public CraftingRecipe Recipe;
        public ItemDefinition ResultDef;
        public KitchenRecipeCategory Category;
        public string RoleTagPt;
        public string RoleTagEn;
        public string BuffSummaryPt;
        public string BuffSummaryEn;
    }

    public sealed class KitchenPantryOffer
    {
        public string ItemId;
        public string Name;
        public int UnitPriceSovereigns;
        public string SourceHintPt;
        public string SourceHintEn;
        public string ThumbnailPath;
    }

    public readonly struct KitchenCookResult
    {
        public readonly bool Ok;
        public readonly int CookedCount;
        public readonly string ResultItemId;
        public readonly string ResultName;
        public readonly string Message;

        public KitchenCookResult(bool ok, int cookedCount, string resultItemId, string resultName, string message)
        {
            Ok = ok;
            CookedCount = cookedCount;
            ResultItemId = resultItemId ?? "";
            ResultName = resultName ?? "";
            Message = message ?? "";
        }

        public static KitchenCookResult Fail(string message) =>
            new KitchenCookResult(false, 0, "", "", message);
    }

    /// <summary>
    /// Sistema unificado de Cozinha &amp; Culinária Cósmica (C# puro · Core · zero UnityEngine).
    /// Compartilhado de forma 100% idêntica entre a Cozinha da Nave-Mãe (Deck 3) e a Cozinha da Base Planetária (Terra Nova).
    ///
    /// Regras oficiais:
    /// - Reutiliza o catálogo oficial de receitas culinárias de <see cref="CraftingEngine.Recipes"/> (7 pratos de buff + 3 banquetes especiais).
    /// - Tanto a Nave-Mãe quanto a Base Planetária têm estrutura completa para preparar todos os pratos (incluindo Especiais).
    /// - Permite cozinhar em lote (×1 / ×3 / ×5 / Máx), cozinhar e servir imediatamente a qualquer membro do esquadrão,
    ///   servir pratos já prontos da bolsa e reabastecer ingredientes frescos na Despensa (com taxa de suprimento +35%,
    ///   sempre anti-exploit frente ao preço de venda, incentivando o cultivo gratuito na Base).
    /// </summary>
    public static class KitchenCookingSystem
    {
        /// <summary>Acréscimo logístico sobre o preço base na Despensa (mantém a fazenda na Base mais lucrativa e evita exploit de ouro).</summary>
        public const float PantrySupplyMarkup = 1.35f;

        private static readonly string[] PantryIngredientOrder =
        {
            "crop_turnip",
            "crop_moonwheat",
            "crop_solarpepper",
            "crop_crystalberry",
            "prod_milk",
            "prod_egg",
            "prod_wool",
            "res_organic",
            "res_minerals"
        };

        private static List<KitchenRecipeInfo> _cachedRecipes;
        private static List<KitchenPantryOffer> _cachedPantry;

        public static IReadOnlyList<KitchenRecipeInfo> GetAllRecipes()
        {
            if (_cachedRecipes != null)
                return _cachedRecipes;

            var list = new List<KitchenRecipeInfo>(12);
            foreach (var r in CraftingEngine.Recipes)
            {
                if (r == null) continue;
                var def = ItemCatalog.Get(r.ResultItemId);
                if (def == null || def.Category != ItemCategory.Food) continue;

                ResolveRoleTag(def, out string rolePt, out string roleEn);
                list.Add(new KitchenRecipeInfo
                {
                    Recipe = r,
                    ResultDef = def,
                    Category = def.IsSpecialFood ? KitchenRecipeCategory.SpecialBanquet : KitchenRecipeCategory.CombatBuff,
                    RoleTagPt = rolePt,
                    RoleTagEn = roleEn,
                    BuffSummaryPt = FormatBuffSummary(def, english: false),
                    BuffSummaryEn = FormatBuffSummary(def, english: true)
                });
            }

            _cachedRecipes = list;
            return _cachedRecipes;
        }

        public static KitchenRecipeInfo GetRecipe(string recipeId)
        {
            if (string.IsNullOrEmpty(recipeId)) return null;
            var all = GetAllRecipes();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].Recipe.RecipeId, recipeId, StringComparison.OrdinalIgnoreCase))
                    return all[i];
            }
            return null;
        }

        public static List<KitchenRecipeInfo> GetFilteredRecipes(
            KitchenRecipeCategory category,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley,
            bool onlyCookable = false)
        {
            var all = GetAllRecipes();
            var filtered = new List<KitchenRecipeInfo>(all.Count);
            for (int i = 0; i < all.Count; i++)
            {
                var info = all[i];
                if (category != KitchenRecipeCategory.All && info.Category != category)
                    continue;
                if (onlyCookable && !CanCook(info.Recipe.RecipeId, inv, armoryLevel, location, 1))
                    continue;
                filtered.Add(info);
            }
            return filtered;
        }

        public static IReadOnlyList<KitchenPantryOffer> GetPantryOffers()
        {
            if (_cachedPantry != null)
                return _cachedPantry;

            var list = new List<KitchenPantryOffer>(PantryIngredientOrder.Length);
            for (int i = 0; i < PantryIngredientOrder.Length; i++)
            {
                string id = PantryIngredientOrder[i];
                var def = ItemCatalog.Get(id);
                if (def == null) continue;
                int unitPrice = Math.Max(def.BasePrice, (int)Math.Ceiling(def.BasePrice * PantrySupplyMarkup));
                ResolveIngredientSourceHint(def, out string hintPt, out string hintEn);
                list.Add(new KitchenPantryOffer
                {
                    ItemId = id,
                    Name = def.Name,
                    UnitPriceSovereigns = unitPrice,
                    SourceHintPt = hintPt,
                    SourceHintEn = hintEn,
                    ThumbnailPath = GetIngredientThumbnailPath(id)
                });
            }

            _cachedPantry = list;
            return _cachedPantry;
        }

        public static KitchenPantryOffer GetPantryOffer(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return null;
            var all = GetPantryOffers();
            for (int i = 0; i < all.Count; i++)
            {
                if (string.Equals(all[i].ItemId, itemId, StringComparison.OrdinalIgnoreCase))
                    return all[i];
            }
            return null;
        }

        public static string GetIngredientThumbnailPath(string itemId)
        {
            if (string.IsNullOrEmpty(itemId)) return ItemDefinition.DefaultWhiteMockPath;
            switch (itemId)
            {
                case "res_organic":  return "Textures/HUD/icon_res_organic";
                case "res_minerals": return "Textures/HUD/icon_res_minerals";
                case "res_metals":   return "Textures/HUD/icon_res_metals";
                default:
                    var def = ItemCatalog.Get(itemId);
                    return def != null ? def.GetThumbnailResourcePath() : "Textures/UI/Items/" + itemId;
            }
        }

        public static string GetLocationTitle(KitchenLocation location, bool english = false)
        {
            if (location == KitchenLocation.PlanetaryBase)
                return english ? "BASE KITCHEN · TERRA NOVA" : "COZINHA DA BASE · TERRA NOVA";
            return english ? "MOTHERSHIP GALLEY · DECK 3" : "COZINHA DA NAVE-MÃE · DECK 3";
        }

        public static string GetLocationSubtitle(KitchenLocation location, bool english = false)
        {
            if (location == KitchenLocation.PlanetaryBase)
            {
                return english
                    ? "Planetary Base culinary station — identical recipes & special banquets shared with the Mothership."
                    : "Estação culinária da Base Planetária — mesmas receitas e banquetes especiais da Nave-Mãe.";
            }
            return english
                ? "Mothership Deck 3 culinary station — prepare buff dishes and special banquets shared with your Base."
                : "Estação culinária do Deck 3 — prepare pratos de buff e banquetes especiais (mesmo sistema da Base).";
        }

        /// <summary>
        /// Quantidade máxima de execuções desta receita possíveis agora (considerando ingredientes e nível de cozinha).
        /// </summary>
        public static int GetMaxCookableQuantity(
            string recipeId,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley)
        {
            if (inv == null) return 0;
            var info = GetRecipe(recipeId);
            if (info == null || info.Recipe == null) return 0;
            int effectiveLevel = Math.Max(1, armoryLevel);
            if (effectiveLevel < info.Recipe.RequiredArmoryLevel) return 0;
            if (info.Recipe.Ingredients == null || info.Recipe.Ingredients.Count == 0) return 0;

            int maxByIngredients = int.MaxValue;
            for (int i = 0; i < info.Recipe.Ingredients.Count; i++)
            {
                var ing = info.Recipe.Ingredients[i];
                if (ing == null || ing.Quantity <= 0) continue;
                int have = inv.GetCount(ing.ItemId);
                int possible = have / ing.Quantity;
                if (possible < maxByIngredients)
                    maxByIngredients = possible;
            }

            if (maxByIngredients == int.MaxValue || maxByIngredients <= 0)
                return 0;

            return Math.Min(maxByIngredients, 99);
        }

        public static bool CanCook(
            string recipeId,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley,
            int quantity = 1)
        {
            if (quantity <= 0) return false;
            return GetMaxCookableQuantity(recipeId, inv, armoryLevel, location) >= quantity;
        }

        /// <summary>
        /// Prepara 1..N porções de uma receita culinária usando a lógica oficial do <see cref="CraftingEngine"/>.
        /// Tanto <see cref="KitchenLocation.MotherShipGalley"/> quanto <see cref="KitchenLocation.PlanetaryBase"/>
        /// autorizam todas as receitas culinárias (incluindo Banquetes Especiais).
        /// </summary>
        public static KitchenCookResult Cook(
            string recipeId,
            int quantity,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley)
        {
            if (inv == null)
                return KitchenCookResult.Fail(LocalizationCatalog.T("Inventário indisponível.", "Inventory unavailable."));

            var info = GetRecipe(recipeId);
            if (info == null || info.Recipe == null || info.ResultDef == null)
                return KitchenCookResult.Fail(LocalizationCatalog.T("Receita culinária não encontrada.", "Culinary recipe not found."));

            int targetQty = Math.Max(1, Math.Min(quantity, 99));
            int effectiveLevel = Math.Max(1, armoryLevel);

            // Cozinha da Nave-Mãe e Cozinha da Base compartilham a mesma autorização culinária completa.
            string kitchenPlanetContext = CraftingEngine.MainBasePlanetId;

            int cookedBatches = 0;
            int producedItems = 0;
            string lastError = "";

            for (int i = 0; i < targetQty; i++)
            {
                if (!CraftingEngine.Craft(info.Recipe.RecipeId, inv, effectiveLevel, kitchenPlanetContext, out string stepMsg))
                {
                    lastError = stepMsg;
                    break;
                }
                cookedBatches++;
                producedItems += Math.Max(1, info.Recipe.ResultQuantity);
            }

            if (cookedBatches <= 0)
            {
                return KitchenCookResult.Fail(string.IsNullOrEmpty(lastError)
                    ? LocalizationCatalog.T("Ingredientes insuficientes para cozinhar este prato.", "Not enough ingredients to cook this dish.")
                    : lastError);
            }

            string msg = cookedBatches < targetQty && !string.IsNullOrEmpty(lastError)
                ? LocalizationCatalog.T(
                    $"Preparado {producedItems}x {info.ResultDef.Name} (parou em {cookedBatches}/{targetQty}: {lastError}).",
                    $"Cooked {producedItems}x {info.ResultDef.Name} (stopped at {cookedBatches}/{targetQty}: {lastError}).")
                : LocalizationCatalog.T(
                    $"Preparado {producedItems}x {info.ResultDef.Name} na cozinha!",
                    $"Cooked {producedItems}x {info.ResultDef.Name} in the kitchen!");

            return new KitchenCookResult(true, producedItems, info.ResultDef.Id, info.ResultDef.Name, msg);
        }

        /// <summary>
        /// Prepara 1 porção e serve imediatamente para um membro vivo do esquadrão.
        /// Verifica antes se o herói já possui o mesmo buff de comida para não desperdiçar ingredientes.
        /// </summary>
        public static KitchenCookResult CookAndServe(
            string recipeId,
            CombatUnitState targetUnit,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley)
        {
            if (targetUnit == null || !targetUnit.IsAlive)
                return KitchenCookResult.Fail(LocalizationCatalog.T("Selecione um membro vivo do grupo.", "Select an alive squad member."));

            var info = GetRecipe(recipeId);
            if (info == null || info.ResultDef == null)
                return KitchenCookResult.Fail(LocalizationCatalog.T("Receita culinária não encontrada.", "Culinary recipe not found."));

            if (HasConflictingActiveFoodBuff(targetUnit, info.ResultDef, out var existing))
            {
                return KitchenCookResult.Fail(LocalizationCatalog.T(
                    $"{targetUnit.DisplayNameWithStars} já está sob efeito de {existing.Name}.",
                    $"{targetUnit.DisplayNameWithStars} already has the food buff {existing.Name}."));
            }

            var cooked = Cook(recipeId, 1, inv, armoryLevel, location);
            if (!cooked.Ok)
                return cooked;

            if (!ConsumableAndFoodRules.EatBuffFood(targetUnit, info.ResultDef.Id, inv, out string eatMsg))
            {
                return new KitchenCookResult(true, cooked.CookedCount, info.ResultDef.Id, info.ResultDef.Name,
                    LocalizationCatalog.T(
                        $"Prato preparado na bolsa, mas não pôde ser servido: {eatMsg}",
                        $"Dish cooked into inventory, but could not be served: {eatMsg}"));
            }

            return new KitchenCookResult(true, cooked.CookedCount, info.ResultDef.Id, info.ResultDef.Name, eatMsg);
        }

        /// <summary>
        /// Serve um alimento já pronto no inventário diretamente na cozinha.
        /// </summary>
        public static bool ServeFromInventory(string foodItemId, CombatUnitState targetUnit, InventorySystem inv, out string message)
        {
            return ConsumableAndFoodRules.EatBuffFood(targetUnit, foodItemId, inv, out message);
        }

        /// <summary>
        /// Reabastece ingredientes crus na Despensa da Cozinha usando Soberanos.
        /// </summary>
        public static bool BuyPantryIngredient(string itemId, int quantity, InventorySystem inv, out string message)
        {
            if (inv == null)
            {
                message = LocalizationCatalog.T("Inventário indisponível.", "Inventory unavailable.");
                return false;
            }

            var offer = GetPantryOffer(itemId);
            if (offer == null)
            {
                message = LocalizationCatalog.T("Ingrediente não disponível na despensa.", "Ingredient not available in the pantry.");
                return false;
            }

            int qty = Math.Max(1, Math.Min(quantity, 50));
            int totalCost = offer.UnitPriceSovereigns * qty;
            if (inv.Gold < totalCost)
            {
                message = LocalizationCatalog.T(
                    $"Soberanos insuficientes ({totalCost:N0} necessários).",
                    $"Not enough Sovereigns ({totalCost:N0} required).");
                return false;
            }

            if (!inv.AddItem(offer.ItemId, qty))
            {
                message = LocalizationCatalog.T("Inventário cheio — libere espaço antes de comprar.", "Inventory full — free up space first.");
                return false;
            }

            inv.Gold -= totalCost;
            message = LocalizationCatalog.T(
                $"Comprado {qty}x {offer.Name} na despensa (-{totalCost:N0} Sob.).",
                $"Purchased {qty}x {offer.Name} from pantry (-{totalCost:N0} Sov.).");
            return true;
        }

        public static bool HasConflictingActiveFoodBuff(CombatUnitState unit, ItemDefinition foodDef, out ActiveFoodBuff existing)
        {
            existing = null;
            if (unit?.ActiveFoodBuffs == null || foodDef == null)
                return false;

            for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
            {
                var b = unit.ActiveFoodBuffs[i];
                if (b == null) continue;
                if (string.Equals(b.FoodId, foodDef.Id, StringComparison.OrdinalIgnoreCase) ||
                    (foodDef.IsSpecialFood && b.IsSpecialFood))
                {
                    existing = b;
                    return true;
                }
            }
            return false;
        }

        public static int CountTotalCookedMealsInInventory(InventorySystem inv)
        {
            if (inv == null) return 0;
            int total = 0;
            var all = GetAllRecipes();
            for (int i = 0; i < all.Count; i++)
                total += inv.GetCount(all[i].ResultDef.Id);
            return total;
        }

        public static string FormatBuffSummary(ItemDefinition def, bool english = false)
        {
            if (def == null) return "";
            var parts = new List<string>(8);
            if (def.BuffAtk > 0) parts.Add(english ? $"+{def.BuffAtk} ATK" : $"+{def.BuffAtk} ATQ");
            if (def.BuffMag > 0) parts.Add($"+{def.BuffMag} MAG");
            if (def.BuffDef > 0) parts.Add($"+{def.BuffDef} DEF");
            if (def.BuffSpeed > 0) parts.Add(english ? $"+{def.BuffSpeed} SPD" : $"+{def.BuffSpeed} VEL");
            if (def.BuffMaxHp > 0) parts.Add(english ? $"+{def.BuffMaxHp} Max HP" : $"+{def.BuffMaxHp} HP Máx");
            if (def.BuffMaxMp > 0) parts.Add(english ? $"+{def.BuffMaxMp} Max MP" : $"+{def.BuffMaxMp} MP Máx");
            if (def.BuffCritChance > 0f) parts.Add(english ? $"+{(int)Math.Round(def.BuffCritChance * 100f)}% Crit" : $"+{(int)Math.Round(def.BuffCritChance * 100f)}% Crít");
            if (def.BuffHitChance > 0f) parts.Add(english ? $"+{(int)Math.Round(def.BuffHitChance * 100f)}% Hit" : $"+{(int)Math.Round(def.BuffHitChance * 100f)}% Acerto");
            if (def.HealHp > 0) parts.Add(english ? $"Restores {def.HealHp} HP" : $"Cura {def.HealHp} HP");
            if (def.BuffDurationCombats > 0)
                parts.Add(english ? $"{def.BuffDurationCombats} combats" : $"{def.BuffDurationCombats} combates");
            return string.Join(" · ", parts);
        }

        private static void ResolveRoleTag(ItemDefinition def, out string pt, out string en)
        {
            if (def.IsSpecialFood)
            {
                pt = "BANQUETE ESPECIAL";
                en = "SPECIAL BANQUET";
                return;
            }
            if (def.BuffAtk > 0) { pt = "FORÇA · ATQ"; en = "STRENGTH · ATK"; return; }
            if (def.BuffMag > 0) { pt = "ARCANO · MAG"; en = "ARCANE · MAG"; return; }
            if (def.BuffMaxHp > 0) { pt = "VITALIDADE · HP"; en = "VITALITY · HP"; return; }
            if (def.BuffMaxMp > 0) { pt = "SABEDORIA · MP"; en = "WISDOM · MP"; return; }
            if (def.BuffDef > 0) { pt = "DEFESA · DEF"; en = "DEFENSE · DEF"; return; }
            if (def.BuffSpeed > 0) { pt = "AGILIDADE · VEL"; en = "AGILITY · SPD"; return; }
            if (def.BuffCritChance > 0f) { pt = "PRECISÃO · CRÍT"; en = "PRECISION · CRIT"; return; }
            pt = "CULINÁRIA";
            en = "CULINARY";
        }

        private static void ResolveIngredientSourceHint(ItemDefinition def, out string pt, out string en)
        {
            switch (def.Category)
            {
                case ItemCategory.Crop:
                    pt = "Cultivo na Fazenda da Base";
                    en = "Grown at the Base Farm";
                    return;
                case ItemCategory.AnimalProduct:
                    pt = "Produção do Celeiro da Base";
                    en = "Base Barn Livestock";
                    return;
                default:
                    pt = "Coleta & Mineração Planetária";
                    en = "Planetary Gathering & Mining";
                    return;
            }
        }
    }
}
