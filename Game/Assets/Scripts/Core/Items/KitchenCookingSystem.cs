using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Combat;

namespace PlanetDiscover.Core.Items
{
    public enum KitchenLocation
    {
        MotherShipGalley = 0,
        PlanetaryBase = 1,
        AureaNexoTavern = 2
    }

    public enum KitchenRecipeCategory
    {
        All = 0,
        CombatBuff = 1,
        SpecialBanquet = 2,
        Beverage = 3
    }

    /// <summary>
    /// Desfecho qualitativo de um preparo na Cozinha Cósmica:
    /// - Failure: sobrecarga térmica / prato queimado (ingredientes consumidos, nada gerado).
    /// - Success: preparo padrão bem-sucedido.
    /// - GreatSuccess: Obra-Prima culinária — gera o alimento de NÍVEL SUPERIOR (★ Superior / ★ Obra-Prima).
    /// </summary>
    public enum KitchenCookOutcome
    {
        None = 0,
        Failure = 1,
        Success = 2,
        GreatSuccess = 3
    }

    public sealed class KitchenRecipeInfo
    {
        public CraftingRecipe Recipe;
        public ItemDefinition ResultDef;
        public ItemDefinition SuperiorResultDef;
        public KitchenRecipeCategory Category;
        public string RoleTagPt;
        public string RoleTagEn;
        public string BuffSummaryPt;
        public string BuffSummaryEn;
        public string SuperiorBuffSummaryPt;
        public string SuperiorBuffSummaryEn;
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

        public readonly KitchenCookOutcome Outcome;
        public readonly int AttemptedCount;
        public readonly int NormalProducedCount;
        public readonly int SuperiorProducedCount;
        public readonly int FailedCount;
        public readonly string SuperiorItemId;
        public readonly string SuperiorItemName;
        public readonly string ServedToUnitName;
        public readonly string ServedItemId;
        public readonly bool ServedWasSuperior;
        public readonly bool IsQualityFailure;

        public KitchenCookResult(bool ok, int cookedCount, string resultItemId, string resultName, string message)
            : this(
                ok,
                cookedCount,
                resultItemId,
                resultName,
                message,
                ok ? KitchenCookOutcome.Success : KitchenCookOutcome.None,
                ok ? Math.Max(1, cookedCount) : 0,
                ok ? cookedCount : 0,
                0,
                0,
                "",
                "",
                "",
                "",
                false,
                false)
        {
        }

        public KitchenCookResult(
            bool ok,
            int cookedCount,
            string resultItemId,
            string resultName,
            string message,
            KitchenCookOutcome outcome,
            int attemptedCount,
            int normalProducedCount,
            int superiorProducedCount,
            int failedCount,
            string superiorItemId,
            string superiorItemName,
            string servedToUnitName = "",
            string servedItemId = "",
            bool servedWasSuperior = false,
            bool isQualityFailure = false)
        {
            Ok = ok;
            CookedCount = cookedCount;
            ResultItemId = resultItemId ?? "";
            ResultName = resultName ?? "";
            Message = message ?? "";
            Outcome = outcome;
            AttemptedCount = attemptedCount;
            NormalProducedCount = normalProducedCount;
            SuperiorProducedCount = superiorProducedCount;
            FailedCount = failedCount;
            SuperiorItemId = superiorItemId ?? "";
            SuperiorItemName = superiorItemName ?? "";
            ServedToUnitName = servedToUnitName ?? "";
            ServedItemId = servedItemId ?? "";
            ServedWasSuperior = servedWasSuperior;
            IsQualityFailure = isQualityFailure;
        }

        public static KitchenCookResult Fail(string message) =>
            new KitchenCookResult(false, 0, "", "", message);
    }

    /// <summary>
    /// Sistema unificado de Cozinha &amp; Culinária Cósmica (C# puro · Core · zero UnityEngine).
    /// Compartilhado de forma 100% idêntica entre a Cozinha da Nave-Mãe (Deck 3), a Cozinha da Base Planetária (Terra Nova) e a Taverna Imperial (Áurea-Nexo).
    ///
    /// Regras oficiais:
    /// - Reutiliza o catálogo oficial de receitas culinárias de <see cref="CraftingEngine.Recipes"/> (7 pratos de buff + 3 banquetes especiais + 10 bebidas artesanais/especiais).
    /// - Cada preparo qualitativo (<see cref="CookWithOutcome"/>) pode gerar:
    ///     1) Falha (prato queimado / infusão perdida por instabilidade térmica);
    ///     2) Sucesso (alimento ou bebida padrão pronta);
    ///     3) Grande Sucesso (Obra-Prima / ★ Reserva — gera a versão de NÍVEL SUPERIOR <c>*_superior</c> com raridade +1, buffs ~+50% e +5 min de duração).
    /// - A melhoria do Laboratório/Cozinha reduz a chance de falha e amplia a taxa de Grande Sucesso.
    /// - Despensa integrada com taxa logística +35% anti-exploit, incentivando o cultivo gratuito na Base.
    /// </summary>
    public static class KitchenCookingSystem
    {
        /// <summary>Acréscimo logístico sobre o preço base na Despensa (mantém a fazenda na Base mais lucrativa e evita exploit de ouro).</summary>
        public const float PantrySupplyMarkup = 1.35f;

        /// <summary>Quantidade máxima permitida por compra única na Despensa da Cozinha.</summary>
        public const int MaxPantryPurchaseQuantity = 50;

        private static readonly string[] PantryIngredientOrder =
        {
            "drink_purified_water",
            "drink_astral_spring_water",
            "drink_electrolyte_flask",
            "drink_solar_nectar",
            "drink_cosmic_espresso",
            "food_reactor_biscuit",
            "food_travel_ration",
            "food_dried_starfruit",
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

        private static readonly object RngLock = new object();
        private static readonly Random SharedRng = new Random();

        private static List<KitchenRecipeInfo> _cachedRecipes;
        private static List<KitchenPantryOffer> _cachedPantry;

        private static float NextRoll01()
        {
            lock (RngLock)
            {
                return (float)SharedRng.NextDouble();
            }
        }

        public static ItemDefinition GetSuperiorDef(string baseFoodId)
        {
            if (string.IsNullOrEmpty(baseFoodId)) return null;
            return ItemCatalog.Get(ItemCatalog.GetSuperiorFoodId(baseFoodId));
        }

        public static IReadOnlyList<KitchenRecipeInfo> GetAllRecipes()
        {
            if (_cachedRecipes != null)
                return _cachedRecipes;

            var list = new List<KitchenRecipeInfo>(24);
            foreach (var r in CraftingEngine.Recipes)
            {
                if (r == null) continue;
                var def = ItemCatalog.Get(r.ResultItemId);
                if (def == null || def.Category != ItemCategory.Food) continue;

                var supDef = GetSuperiorDef(def.Id);
                ResolveRoleTag(def, out string rolePt, out string roleEn);
                KitchenRecipeCategory cat = (def.IsDrink && def.Id.StartsWith("drink_", StringComparison.Ordinal))
                    ? KitchenRecipeCategory.Beverage
                    : (def.IsSpecialFood ? KitchenRecipeCategory.SpecialBanquet : KitchenRecipeCategory.CombatBuff);
                list.Add(new KitchenRecipeInfo
                {
                    Recipe = r,
                    ResultDef = def,
                    SuperiorResultDef = supDef,
                    Category = cat,
                    RoleTagPt = rolePt,
                    RoleTagEn = roleEn,
                    BuffSummaryPt = FormatBuffSummary(def, english: false),
                    BuffSummaryEn = FormatBuffSummary(def, english: true),
                    SuperiorBuffSummaryPt = supDef != null ? FormatBuffSummary(supDef, english: false) : "",
                    SuperiorBuffSummaryEn = supDef != null ? FormatBuffSummary(supDef, english: true) : ""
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

        /// <summary>
        /// Calcula as taxas oficiais de Falha, Sucesso e Grande Sucesso (Nível Superior ★) para uma receita,
        /// escalando positivamente conforme o nível da Cozinha/Laboratório.
        /// </summary>
        public static void GetCookingOdds(
            string recipeId,
            int armoryLevel,
            out float failureChance,
            out float successChance,
            out float greatSuccessChance)
        {
            var info = GetRecipe(recipeId);
            bool isSpecial = info != null && info.Category == KitchenRecipeCategory.SpecialBanquet;
            int bonusLevels = Math.Max(0, armoryLevel - 1);

            float baseFail = isSpecial ? 0.18f : 0.12f;
            float baseGreat = isSpecial ? 0.22f : 0.20f;

            failureChance = Math.Max(0.04f, baseFail - bonusLevels * 0.02f);
            greatSuccessChance = Math.Min(0.45f, baseGreat + bonusLevels * 0.035f);
            successChance = Math.Max(0.10f, 1.0f - failureChance - greatSuccessChance);
        }

        public static void GetOwnedCountsForRecipe(string recipeId, InventorySystem inv, out int normalCount, out int superiorCount)
        {
            normalCount = 0;
            superiorCount = 0;
            if (inv == null) return;
            var info = GetRecipe(recipeId);
            if (info == null || info.ResultDef == null) return;
            normalCount = inv.GetCount(info.ResultDef.Id);
            if (info.SuperiorResultDef != null)
                superiorCount = inv.GetCount(info.SuperiorResultDef.Id);
        }

        public static string GetLocationTitle(KitchenLocation location, bool english = false)
        {
            if (location == KitchenLocation.PlanetaryBase)
                return english ? "BASE CULINARY LAB · TERRA NOVA" : "ESTAÇÃO CULINÁRIA DA BASE · TERRA NOVA";
            if (location == KitchenLocation.AureaNexoTavern)
                return english ? "IMPERIAL COSMIC KITCHEN · TAVERN & GALLEY" : "COZINHA CÓSMICA IMPERIAL · TAVERNA & GALÉ";
            return english ? "MOTHERSHIP GALLEY · DECK 3" : "COZINHA DA NAVE-MÃE · DECK 3";
        }

        public static string GetLocationSubtitle(KitchenLocation location, bool english = false)
        {
            if (location == KitchenLocation.PlanetaryBase)
            {
                return english
                    ? "Planetary Base Kitchen · Craft combat buff dishes, special banquets, and Superior ★ masterpieces."
                    : "Cozinha da Base · Prepare pratos de buff, banquetes especiais e obras-primas ★ Superior.";
            }
            if (location == KitchenLocation.AureaNexoTavern)
            {
                return english
                    ? "Imperial Tavern Galley · Craft combat buff dishes, special banquets, and Superior ★ masterpieces."
                    : "Taverna Imperial · Prepare pratos de buff, banquetes especiais e obras-primas ★ Superior.";
            }
            return english
                ? "Deck 3 Orbital Galley · Craft combat buff dishes, special banquets, and Superior ★ masterpieces."
                : "Cozinha Orbital · Prepare pratos de buff, banquetes especiais e obras-primas ★ Superior.";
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
        /// Prepara 1..N porções de forma determinística usando <see cref="CraftingEngine"/> (compatibilidade com fluxos legados/testes).
        /// Para o preparo completo com rolagem de Sucesso, Grande Sucesso (Nível Superior ★) e Falha, use <see cref="CookWithOutcome"/>.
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
        /// Prepara 1..N porções com rolagem qualitativa AAA por porção:
        /// - Falha (queima por sobrecarga térmica, ingredientes consumidos);
        /// - Sucesso (gera o prato padrão);
        /// - Grande Sucesso (gera o prato de NÍVEL SUPERIOR <c>*_superior</c> com raridade +1 e atributos ampliados!).
        /// </summary>
        public static KitchenCookResult CookWithOutcome(
            string recipeId,
            int quantity,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley,
            Func<float> rng01 = null)
        {
            if (inv == null)
                return KitchenCookResult.Fail(LocalizationCatalog.T("Inventário indisponível.", "Inventory unavailable."));

            var info = GetRecipe(recipeId);
            if (info == null || info.Recipe == null || info.ResultDef == null)
                return KitchenCookResult.Fail(LocalizationCatalog.T("Receita culinária não encontrada.", "Culinary recipe not found."));

            int targetQty = Math.Max(1, Math.Min(quantity, 99));
            int effectiveLevel = Math.Max(1, armoryLevel);
            if (effectiveLevel < info.Recipe.RequiredArmoryLevel)
            {
                return KitchenCookResult.Fail(LocalizationCatalog.T(
                    $"Requer Estação Culinária Nível {info.Recipe.RequiredArmoryLevel}.",
                    $"Requires Culinary Station Level {info.Recipe.RequiredArmoryLevel}."));
            }

            GetCookingOdds(recipeId, effectiveLevel, out float failChance, out _, out float greatChance);
            var superiorDef = info.SuperiorResultDef ?? GetSuperiorDef(info.ResultDef.Id);
            int qtyPerCraft = Math.Max(1, info.Recipe.ResultQuantity);

            int attempted = 0;
            int normalProduced = 0;
            int superiorProduced = 0;
            int failed = 0;
            string stopReason = "";

            for (int step = 0; step < targetQty; step++)
            {
                if (!HasAllIngredients(info.Recipe, inv))
                {
                    stopReason = LocalizationCatalog.T("Ingredientes insuficientes.", "Not enough ingredients.");
                    break;
                }

                // Verifica espaço/peso/grade (incluindo banquetes 2x1 e possível resultado Superior ★)
                // ANTES de consumir ingredientes ou rolar RNG — nunca queima ingredientes se a bolsa não comporta o prato.
                bool checkSuperior = superiorDef != null && greatChance > 0f;
                if (!CanReceiveCookOutput(inv, info.Recipe, info.ResultDef, superiorDef, qtyPerCraft, checkSuperior))
                {
                    stopReason = LocalizationCatalog.T("Inventário cheio — libere espaço na bolsa.", "Inventory full — free up bag space.");
                    break;
                }

                // Consome os ingredientes da porção antes da rolagem
                ConsumeIngredients(info.Recipe, inv);

                float roll = rng01 != null ? rng01() : NextRoll01();
                if (roll < 0f) roll = 0f;
                if (roll >= 1f) roll = 0.99999f;

                if (roll < failChance)
                {
                    attempted++;
                    failed++;
                    continue;
                }

                bool isGreat = superiorDef != null && roll >= (1.0f - greatChance);
                string grantId = isGreat ? superiorDef.Id : info.ResultDef.Id;

                if (!inv.AddItem(grantId, qtyPerCraft))
                {
                    // Guarda defensiva contra corrida (ex.: auto-claim de OverflowMailbox durante RemoveItem):
                    // devolve ingredientes à bolsa ou à caixa de transbordo sem jamais perder itens.
                    int overflowBefore = inv.GetOverflowQuantity();
                    RefundIngredients(info.Recipe, inv);
                    bool sentToOverflow = inv.GetOverflowQuantity() > overflowBefore;
                    stopReason = sentToOverflow
                        ? LocalizationCatalog.T(
                            "Inventário cheio — ingredientes devolvidos à caixa de transbordo.",
                            "Inventory full — ingredients returned to overflow mailbox.")
                        : LocalizationCatalog.T(
                            "Inventário cheio — libere espaço na bolsa.",
                            "Inventory full — free up bag space.");
                    break;
                }

                attempted++;
                if (isGreat) superiorProduced += qtyPerCraft;
                else normalProduced += qtyPerCraft;
            }

            if (attempted == 0)
            {
                return KitchenCookResult.Fail(string.IsNullOrEmpty(stopReason)
                    ? LocalizationCatalog.T("Ingredientes insuficientes para cozinhar este prato.", "Not enough ingredients to cook this dish.")
                    : stopReason);
            }

            int totalProduced = normalProduced + superiorProduced;
            string supId = superiorDef != null ? superiorDef.Id : "";
            string supName = superiorDef != null ? superiorDef.Name : "";
            bool stoppedEarly = attempted < targetQty && !string.IsNullOrEmpty(stopReason);
            string stopSuffix = stoppedEarly
                ? LocalizationCatalog.T(
                    $" (parou em {attempted}/{targetQty}: {stopReason})",
                    $" (stopped at {attempted}/{targetQty}: {stopReason})")
                : "";

            if (superiorProduced > 0)
            {
                string msg;
                if (normalProduced > 0)
                {
                    msg = failed > 0
                        ? LocalizationCatalog.T(
                            $"GRANDE SUCESSO! Criado {superiorProduced}x {supName} + {normalProduced}x {info.ResultDef.Name} ({failed} porção(ões) queimada(s)).{stopSuffix}",
                            $"GREAT SUCCESS! Crafted {superiorProduced}x {supName} + {normalProduced}x {info.ResultDef.Name} ({failed} portion(s) burned).{stopSuffix}")
                        : LocalizationCatalog.T(
                            $"GRANDE SUCESSO! Criado {superiorProduced}x {supName} + {normalProduced}x {info.ResultDef.Name}!{stopSuffix}",
                            $"GREAT SUCCESS! Crafted {superiorProduced}x {supName} + {normalProduced}x {info.ResultDef.Name}!{stopSuffix}");
                }
                else
                {
                    msg = failed > 0
                        ? LocalizationCatalog.T(
                            $"GRANDE SUCESSO! Obra-prima culinária: {superiorProduced}x {supName} ({failed} porção(ões) queimada(s)).{stopSuffix}",
                            $"GREAT SUCCESS! Culinary masterpiece: {superiorProduced}x {supName} ({failed} portion(s) burned).{stopSuffix}")
                        : LocalizationCatalog.T(
                            $"GRANDE SUCESSO! Obra-prima culinária: {superiorProduced}x {supName}!{stopSuffix}",
                            $"GREAT SUCCESS! Culinary masterpiece: {superiorProduced}x {supName}!{stopSuffix}");
                }

                return new KitchenCookResult(
                    ok: true,
                    cookedCount: totalProduced,
                    resultItemId: info.ResultDef.Id,
                    resultName: info.ResultDef.Name,
                    message: msg,
                    outcome: KitchenCookOutcome.GreatSuccess,
                    attemptedCount: attempted,
                    normalProducedCount: normalProduced,
                    superiorProducedCount: superiorProduced,
                    failedCount: failed,
                    superiorItemId: supId,
                    superiorItemName: supName);
            }

            if (normalProduced > 0)
            {
                string msg = failed > 0
                    ? LocalizationCatalog.T(
                        $"Preparo concluído: {normalProduced}x {info.ResultDef.Name} ({failed} porção(ões) queimada(s)).{stopSuffix}",
                        $"Cooking complete: {normalProduced}x {info.ResultDef.Name} ({failed} portion(s) burned).{stopSuffix}")
                    : LocalizationCatalog.T(
                        $"Sucesso culinário! Preparado {normalProduced}x {info.ResultDef.Name}.{stopSuffix}",
                        $"Culinary success! Crafted {normalProduced}x {info.ResultDef.Name}.{stopSuffix}");

                return new KitchenCookResult(
                    ok: true,
                    cookedCount: totalProduced,
                    resultItemId: info.ResultDef.Id,
                    resultName: info.ResultDef.Name,
                    message: msg,
                    outcome: KitchenCookOutcome.Success,
                    attemptedCount: attempted,
                    normalProducedCount: normalProduced,
                    superiorProducedCount: 0,
                    failedCount: failed,
                    superiorItemId: supId,
                    superiorItemName: supName);
            }

            string failMsg = LocalizationCatalog.T(
                $"Falha no preparo! Instabilidade térmica queimou {failed}x {info.ResultDef.Name} — os ingredientes foram perdidos.{stopSuffix}",
                $"Cooking failed! Thermal instability burned {failed}x {info.ResultDef.Name} — ingredients were lost.{stopSuffix}");

            return new KitchenCookResult(
                ok: false,
                cookedCount: 0,
                resultItemId: info.ResultDef.Id,
                resultName: info.ResultDef.Name,
                message: failMsg,
                outcome: KitchenCookOutcome.Failure,
                attemptedCount: attempted,
                normalProducedCount: 0,
                superiorProducedCount: 0,
                failedCount: failed,
                superiorItemId: supId,
                superiorItemName: supName,
                isQualityFailure: true);
        }

        private static bool CanReceiveCookOutput(
            InventorySystem inv,
            CraftingRecipe recipe,
            ItemDefinition normalDef,
            ItemDefinition superiorDef,
            int qtyPerCraft,
            bool checkSuperior)
        {
            if (inv == null || normalDef == null || qtyPerCraft <= 0)
                return false;
            if (inv.InfiniteBackpack)
                return true;

            inv.EnsureGridSynchronized();
            bool hasOverflow = inv.OverflowMailbox != null && inv.OverflowMailbox.Count > 0;

            int count = inv.Stacks != null ? inv.Stacks.Count : 0;
            var simQty = new int[count];
            var simId = new string[count];
            var simQuality = new ItemQuality[count];
            var simW = new int[count];
            var simH = new int[count];
            var simX = new int[count];
            var simY = new int[count];

            double totalWeight = 0d;
            var simZeroSpace = new bool[count];
            for (int i = 0; i < count; i++)
            {
                var s = inv.Stacks[i];
                if (s == null || s.Quantity <= 0) continue;
                simQty[i] = s.Quantity;
                simId[i] = s.ItemId;
                simQuality[i] = s.Quality;

                string cleanId = string.IsNullOrWhiteSpace(s.ItemId) ? string.Empty : s.ItemId.Trim();
                var def = !string.IsNullOrEmpty(cleanId)
                    ? (ItemCatalog.Get(cleanId) ?? ItemCatalog.Get(cleanId.ToLowerInvariant()))
                    : null;
                bool skipsZeroSpace = def != null
                    && (HistoricalItemRules.IsPet(def)
                        || HistoricalItemRules.IsHistorical(def)
                        || InventorySystem.IsFarmItem(def));
                simZeroSpace[i] = skipsZeroSpace;
                if (!skipsZeroSpace)
                {
                    double unitW = def != null ? Math.Max(0d, (double)def.Weight) : 0.25d;
                    totalWeight += unitW * (long)s.Quantity;
                }

                if (inv.GridPlacements != null && i < inv.GridPlacements.Count && inv.GridPlacements[i] != null)
                {
                    var p = inv.GridPlacements[i];
                    simX[i] = p.GridX;
                    simY[i] = p.GridY;
                    simW[i] = Math.Max(1, p.Width);
                    simH[i] = Math.Max(1, p.Height);
                }
                else
                {
                    simX[i] = -1;
                    simY[i] = -1;
                    simW[i] = def != null ? Math.Max(1, def.GridWidth) : 1;
                    simH[i] = def != null ? Math.Max(1, def.GridHeight) : 1;
                }
            }

            // Se não há itens pendentes em OverflowMailbox, simula o espaço/peso liberado pelo consumo dos ingredientes
            // (de trás para frente, espelhando InventorySystem.RemoveItem). Caso contrário, permanece conservador.
            if (!hasOverflow && recipe?.Ingredients != null)
            {
                for (int r = 0; r < recipe.Ingredients.Count; r++)
                {
                    var ing = recipe.Ingredients[r];
                    if (ing == null || ing.Quantity <= 0 || string.IsNullOrEmpty(ing.ItemId)) continue;
                    string cleanIngId = ing.ItemId.Trim();
                    var ingDef = ItemCatalog.Get(cleanIngId) ?? ItemCatalog.Get(cleanIngId.ToLowerInvariant());
                    bool skipsWeight = ingDef != null
                        && (HistoricalItemRules.IsPet(ingDef)
                            || HistoricalItemRules.IsHistorical(ingDef)
                            || InventorySystem.IsFarmItem(ingDef));
                    double unitW = ingDef != null ? Math.Max(0d, (double)ingDef.Weight) : 0.25d;

                    int remaining = ing.Quantity;
                    for (int i = count - 1; i >= 0 && remaining > 0; i--)
                    {
                        if (simQty[i] <= 0 || simId[i] != ing.ItemId) continue;
                        int take = Math.Min(remaining, simQty[i]);
                        simQty[i] -= take;
                        remaining -= take;
                        if (!skipsWeight)
                            totalWeight -= unitW * (long)take;
                    }
                }
            }

            if (totalWeight < 0d) totalWeight = 0d;
            double roundedWeight = Math.Round(totalWeight, 2);

            int liveStackCount = 0;
            int rows = inv.EffectiveGridRows;
            var occupied = new bool[InventorySystem.GridColumns, rows];
            for (int i = 0; i < count; i++)
            {
                if (simQty[i] <= 0 || simZeroSpace[i]) continue;
                liveStackCount++;
                if (simX[i] < 0 || simY[i] < 0) continue;
                MarkOccupiedMatrix(occupied, simX[i], simY[i], simW[i], simH[i]);
            }

            if (!CanFitItemIntoSimulatedBag(inv, normalDef, qtyPerCraft, roundedWeight, liveStackCount, simId, simQuality, simQty, count, occupied))
                return false;

            if (checkSuperior && superiorDef != null &&
                !CanFitItemIntoSimulatedBag(inv, superiorDef, qtyPerCraft, roundedWeight, liveStackCount, simId, simQuality, simQty, count, occupied))
                return false;

            return true;
        }

        private static bool CanFitItemIntoSimulatedBag(
            InventorySystem inv,
            ItemDefinition def,
            int qty,
            double currentWeight,
            int liveStackCount,
            string[] simId,
            ItemQuality[] simQuality,
            int[] simQty,
            int count,
            bool[,] occupied)
        {
            if (def == null || qty <= 0) return false;
            if (HistoricalItemRules.IsPet(def)
                || HistoricalItemRules.IsHistorical(def)
                || InventorySystem.IsFarmItem(def))
                return true;

            double addedWeight = (double)Math.Max(0f, def.Weight) * (long)qty;
            if (currentWeight + addedWeight > (double)inv.MaxWeight + 0.0001d)
                return false;

            int maxStack = Math.Max(1, def.MaxStack);
            long remaining = qty;
            for (int i = 0; i < count && remaining > 0; i++)
            {
                if (simQty[i] <= 0) continue;
                if (simId[i] == def.Id && simQuality[i] == ItemQuality.Normal && simQty[i] < maxStack)
                {
                    long room = (long)maxStack - simQty[i];
                    remaining -= Math.Min(remaining, room);
                }
            }

            if (remaining <= 0)
                return true;

            long stacksNeeded = (remaining + (long)maxStack - 1L) / maxStack;
            if ((long)liveStackCount + stacksNeeded > inv.MaxSlots)
                return false;

            int itemW = Math.Max(1, def.GridWidth);
            int itemH = Math.Max(1, def.GridHeight);
            bool[,] work = stacksNeeded > 1 ? (bool[,])occupied.Clone() : occupied;
            for (long s = 0; s < stacksNeeded; s++)
            {
                if (!TryFindOpenRect(work, itemW, itemH, out int gx, out int gy))
                    return false;
                if (stacksNeeded > 1)
                    MarkOccupiedMatrix(work, gx, gy, itemW, itemH);
            }

            return true;
        }

        private static bool TryFindOpenRect(bool[,] matrix, int w, int h, out int x, out int y)
        {
            int cols = matrix.GetLength(0);
            int rows = matrix.GetLength(1);
            for (int gy = 0; gy <= rows - h; gy++)
            {
                for (int gx = 0; gx <= cols - w; gx++)
                {
                    bool free = true;
                    for (int dy = 0; dy < h && free; dy++)
                    {
                        for (int dx = 0; dx < w; dx++)
                        {
                            if (matrix[gx + dx, gy + dy])
                            {
                                free = false;
                                break;
                            }
                        }
                    }
                    if (free)
                    {
                        x = gx;
                        y = gy;
                        return true;
                    }
                }
            }
            x = -1;
            y = -1;
            return false;
        }

        private static void MarkOccupiedMatrix(bool[,] matrix, int gx, int gy, int w, int h)
        {
            int cols = matrix.GetLength(0);
            int rows = matrix.GetLength(1);
            for (int dy = 0; dy < h; dy++)
            {
                int py = gy + dy;
                if (py < 0 || py >= rows) continue;
                for (int dx = 0; dx < w; dx++)
                {
                    int px = gx + dx;
                    if (px < 0 || px >= cols) continue;
                    matrix[px, py] = true;
                }
            }
        }

        private static bool HasAllIngredients(CraftingRecipe recipe, InventorySystem inv)
        {
            if (recipe?.Ingredients == null || inv == null) return false;
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                var ing = recipe.Ingredients[i];
                if (ing != null && ing.Quantity > 0 && inv.GetCount(ing.ItemId) < ing.Quantity)
                    return false;
            }
            return true;
        }

        private static void ConsumeIngredients(CraftingRecipe recipe, InventorySystem inv)
        {
            if (recipe?.Ingredients == null || inv == null) return;
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                var ing = recipe.Ingredients[i];
                if (ing != null && ing.Quantity > 0)
                    inv.RemoveItem(ing.ItemId, ing.Quantity);
            }
        }

        private static void RefundIngredients(CraftingRecipe recipe, InventorySystem inv)
        {
            if (recipe?.Ingredients == null || inv == null) return;
            for (int i = 0; i < recipe.Ingredients.Count; i++)
            {
                var ing = recipe.Ingredients[i];
                if (ing == null || ing.Quantity <= 0 || string.IsNullOrEmpty(ing.ItemId)) continue;
                if (inv.AddItem(ing.ItemId, ing.Quantity)) continue;

                // Se a bolsa encheu entre o consumo e o reembolso (ex.: auto-claim de OverflowMailbox),
                // devolve o máximo que couber e envia o excedente para OverflowMailbox sem jamais perder itens.
                int remaining = ing.Quantity;
                if (remaining > 1)
                {
                    while (remaining > 0 && inv.AddItem(ing.ItemId, 1))
                        remaining--;
                }

                if (remaining > 0)
                    EnqueueOverflow(inv, ing.ItemId, ItemQuality.Normal, remaining);
            }
        }

        private static void EnqueueOverflow(InventorySystem inv, string itemId, ItemQuality quality, int quantity)
        {
            if (inv == null || string.IsNullOrEmpty(itemId) || quantity <= 0) return;
            if (inv.OverflowMailbox == null)
                inv.OverflowMailbox = new List<ItemStack>();

            for (int i = 0; i < inv.OverflowMailbox.Count; i++)
            {
                var entry = inv.OverflowMailbox[i];
                if (entry != null && entry.ItemId == itemId && entry.Quality == quality &&
                    (long)entry.Quantity + quantity <= int.MaxValue)
                {
                    entry.Quantity += quantity;
                    return;
                }
            }

            inv.OverflowMailbox.Add(new ItemStack
            {
                ItemId = itemId,
                Quality = quality,
                Quantity = quantity
            });
        }

        /// <summary>
        /// Prepara 1 porção de forma determinística e serve imediatamente ao membro vivo do esquadrão (fluxo legado/testes).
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
        /// Prepara 1 porção com rolagem qualitativa (Falha / Sucesso / Grande Sucesso ★) e serve imediatamente ao herói escolhido!
        /// Se rolar Grande Sucesso, serve o prato de NÍVEL SUPERIOR direto para o herói!
        /// </summary>
        public static KitchenCookResult CookAndServeWithOutcome(
            string recipeId,
            CombatUnitState targetUnit,
            InventorySystem inv,
            int armoryLevel = 1,
            KitchenLocation location = KitchenLocation.MotherShipGalley,
            Func<float> rng01 = null)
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

            var cooked = CookWithOutcome(recipeId, 1, inv, armoryLevel, location, rng01);
            if (!cooked.Ok)
                return cooked;

            bool gotSuperior = cooked.Outcome == KitchenCookOutcome.GreatSuccess && !string.IsNullOrEmpty(cooked.SuperiorItemId);
            string serveItemId = gotSuperior ? cooked.SuperiorItemId : info.ResultDef.Id;

            if (!ConsumableAndFoodRules.EatBuffFood(targetUnit, serveItemId, inv, out string eatMsg))
            {
                return new KitchenCookResult(
                    ok: true,
                    cookedCount: cooked.CookedCount,
                    resultItemId: cooked.ResultItemId,
                    resultName: cooked.ResultName,
                    message: LocalizationCatalog.T(
                        $"Prato preparado na bolsa, mas não pôde ser servido: {eatMsg}",
                        $"Dish cooked into inventory, but could not be served: {eatMsg}"),
                    outcome: cooked.Outcome,
                    attemptedCount: cooked.AttemptedCount,
                    normalProducedCount: cooked.NormalProducedCount,
                    superiorProducedCount: cooked.SuperiorProducedCount,
                    failedCount: cooked.FailedCount,
                    superiorItemId: cooked.SuperiorItemId,
                    superiorItemName: cooked.SuperiorItemName);
            }

            string finalMsg = gotSuperior
                ? LocalizationCatalog.T(
                    $"GRANDE SUCESSO! {cooked.SuperiorItemName} servido imediatamente para {targetUnit.Name}!",
                    $"GREAT SUCCESS! {cooked.SuperiorItemName} served immediately to {targetUnit.Name}!")
                : eatMsg;

            return new KitchenCookResult(
                ok: true,
                cookedCount: cooked.CookedCount,
                resultItemId: cooked.ResultItemId,
                resultName: cooked.ResultName,
                message: finalMsg,
                outcome: cooked.Outcome,
                attemptedCount: cooked.AttemptedCount,
                normalProducedCount: cooked.NormalProducedCount,
                superiorProducedCount: cooked.SuperiorProducedCount,
                failedCount: cooked.FailedCount,
                superiorItemId: cooked.SuperiorItemId,
                superiorItemName: cooked.SuperiorItemName,
                servedToUnitName: targetUnit.Name,
                servedItemId: serveItemId,
                servedWasSuperior: gotSuperior);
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

            if (quantity <= 0)
            {
                message = LocalizationCatalog.T(
                    "Quantidade inválida — informe ao menos 1 unidade.",
                    "Invalid quantity — specify at least 1 unit.");
                return false;
            }

            int qty = Math.Min(quantity, MaxPantryPurchaseQuantity);
            long totalCostLong = (long)offer.UnitPriceSovereigns * qty;
            if (totalCostLong <= 0 || totalCostLong > int.MaxValue)
            {
                message = LocalizationCatalog.T(
                    "Quantidade inválida (valor total excede o limite seguro).",
                    "Invalid quantity (total cost exceeds safe limit).");
                return false;
            }
            int totalCost = (int)totalCostLong;
            if (inv.Gold < totalCost)
            {
                message = LocalizationCatalog.T(
                    $"SOB insuficientes ({totalCost:N0} necessários).",
                    $"Not enough SOB ({totalCost:N0} required).");
                return false;
            }

            if (!inv.AddItem(offer.ItemId, qty))
            {
                message = LocalizationCatalog.T("Inventário cheio — libere espaço antes de comprar.", "Inventory full — free up space first.");
                return false;
            }

            inv.Gold -= totalCost;
            message = LocalizationCatalog.T(
                $"Comprado {qty}x {offer.Name} na despensa (-{totalCost:N0} SOB).",
                $"Purchased {qty}x {offer.Name} from pantry (-{totalCost:N0} SOB).");
            return true;
        }

        public static bool HasConflictingActiveFoodBuff(CombatUnitState unit, ItemDefinition foodDef, out ActiveFoodBuff existing)
        {
            existing = null;
            if (unit?.ActiveFoodBuffs == null || foodDef == null || foodDef.Category != ItemCategory.Food)
                return false;

            bool grantsCombatBuff = foodDef.BuffAtk != 0 || foodDef.BuffMag != 0 || foodDef.BuffDef != 0 || foodDef.BuffSpeed != 0
                                    || foodDef.BuffMaxHp != 0 || foodDef.BuffMaxMp != 0
                                    || foodDef.BuffCritChance > 0f || foodDef.BuffHitChance > 0f;
            if (!grantsCombatBuff)
                return false;

            string targetFamily = ItemCatalog.GetBaseFoodFamilyId(foodDef.Id);
            for (int i = 0; i < unit.ActiveFoodBuffs.Count; i++)
            {
                var b = unit.ActiveFoodBuffs[i];
                if (b == null || b.RemainingSeconds <= 0f) continue;
                bool sameFamily = !string.IsNullOrEmpty(targetFamily) &&
                    string.Equals(ItemCatalog.GetBaseFoodFamilyId(b.FoodId), targetFamily, StringComparison.OrdinalIgnoreCase);
                bool specialConflict = foodDef.IsSpecialFood && b.IsSpecialFood && b.IsDrink == foodDef.IsDrink;
                if (sameFamily || specialConflict)
                {
                    // Permite sobrepor buff normal da mesma comida/bebida se estivermos servindo explicitamente a versão Superior ★
                    // (nunca permite substituir um Especial A diferente por um Especial Superior B).
                    if (foodDef.IsSuperiorQuality && sameFamily && !ItemCatalog.IsSuperiorFoodId(b.FoodId))
                        continue;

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
            {
                total += inv.GetCount(all[i].ResultDef.Id);
                if (all[i].SuperiorResultDef != null)
                    total += inv.GetCount(all[i].SuperiorResultDef.Id);
            }
            return total;
        }

        public static string FormatBuffSummary(ItemDefinition def, bool english = false)
        {
            if (def == null) return "";
            var parts = new List<string>(10);
            if (def.BuffAtk > 0) parts.Add(english ? $"+{def.BuffAtk} ATK" : $"+{def.BuffAtk} ATQ");
            if (def.BuffMag > 0) parts.Add($"+{def.BuffMag} MAG");
            if (def.BuffDef > 0) parts.Add($"+{def.BuffDef} DEF");
            if (def.BuffSpeed > 0) parts.Add(english ? $"+{def.BuffSpeed} SPD" : $"+{def.BuffSpeed} VEL");
            if (def.BuffMaxHp > 0) parts.Add(english ? $"+{def.BuffMaxHp} Max HP" : $"+{def.BuffMaxHp} HP Máx");
            if (def.BuffMaxMp > 0) parts.Add(english ? $"+{def.BuffMaxMp} Max MP" : $"+{def.BuffMaxMp} MP Máx");
            if (def.BuffCritChance > 0f) parts.Add(english ? $"+{(int)Math.Round(def.BuffCritChance * 100f)}% Crit" : $"+{(int)Math.Round(def.BuffCritChance * 100f)}% Crít");
            if (def.BuffHitChance > 0f) parts.Add(english ? $"+{(int)Math.Round(def.BuffHitChance * 100f)}% Hit" : $"+{(int)Math.Round(def.BuffHitChance * 100f)}% Acerto");
            if (def.IsDrink && def.CtBoost > 0.5f) parts.Add($"+{def.CtBoost:0}% CT");
            if (def.HealHp > 0) parts.Add(english ? $"Restores {def.HealHp} HP" : $"Cura {def.HealHp} HP");
            if (def.BuffDurationSeconds > 0f)
                parts.Add(PotionBuffSystem.FormatDurationLabel(def.BuffDurationSeconds, english));
            return string.Join(" · ", parts);
        }

        public static string FormatCombatStatsOnly(ItemDefinition def, bool english = false)
        {
            if (def == null) return "";
            var parts = new List<string>(10);
            if (def.BuffAtk > 0) parts.Add(english ? $"+{def.BuffAtk} ATK" : $"+{def.BuffAtk} ATQ");
            if (def.BuffMag > 0) parts.Add($"+{def.BuffMag} MAG");
            if (def.BuffDef > 0) parts.Add($"+{def.BuffDef} DEF");
            if (def.BuffSpeed > 0) parts.Add(english ? $"+{def.BuffSpeed} SPD" : $"+{def.BuffSpeed} VEL");
            if (def.BuffMaxHp > 0) parts.Add(english ? $"+{def.BuffMaxHp} Max HP" : $"+{def.BuffMaxHp} HP Máx");
            if (def.BuffMaxMp > 0) parts.Add(english ? $"+{def.BuffMaxMp} Max MP" : $"+{def.BuffMaxMp} MP Máx");
            if (def.BuffCritChance > 0f) parts.Add(english ? $"+{(int)Math.Round(def.BuffCritChance * 100f)}% Crit" : $"+{(int)Math.Round(def.BuffCritChance * 100f)}% Crít");
            if (def.BuffHitChance > 0f) parts.Add(english ? $"+{(int)Math.Round(def.BuffHitChance * 100f)}% Hit" : $"+{(int)Math.Round(def.BuffHitChance * 100f)}% Acerto");
            if (def.IsDrink && def.CtBoost > 0.5f) parts.Add($"+{def.CtBoost:0}% CT");
            return string.Join(" · ", parts);
        }

        public static string FormatNutritionSummary(ItemDefinition def, bool english = false)
        {
            if (def == null) return "";
            SurvivalNeedsSystem.ResolveNutritionValues(def, out float h, out float t);
            var parts = new List<string>(5);
            if (h > 0f) parts.Add(english ? $"+{Math.Round(h)} Hunger" : $"+{Math.Round(h)} Fome");
            if (t > 0f) parts.Add(english ? $"+{Math.Round(t)} Thirst" : $"+{Math.Round(t)} Sede");
            if (def.IsDrink)
            {
                string drinkExtras = DrinkAndHydrationSystem.FormatDrinkExtrasSummary(def, english);
                if (!string.IsNullOrEmpty(drinkExtras))
                    parts.Add(drinkExtras);
            }
            return string.Join(" · ", parts);
        }

        private static void ResolveRoleTag(ItemDefinition def, out string pt, out string en)
        {
            if (def.IsDrink && def.Id != null && def.Id.StartsWith("drink_", StringComparison.Ordinal))
            {
                if (def.IsSpecialFood)
                {
                    pt = "ELIXIR REAL · BEBIDA";
                    en = "ROYAL ELIXIR · DRINK";
                    return;
                }
                pt = DrinkAndHydrationSystem.GetBeverageKindLabel(def.BeverageKind, english: false).ToUpperInvariant();
                en = DrinkAndHydrationSystem.GetBeverageKindLabel(def.BeverageKind, english: true).ToUpperInvariant();
                return;
            }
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
                    pt = "Cultivo na Fazenda da Base Planetária";
                    en = "Grown at the Planetary Base Farm";
                    return;
                case ItemCategory.AnimalProduct:
                    pt = "Produção do Celeiro da Base";
                    en = "Base Barn Livestock";
                    return;
                case ItemCategory.Food:
                    pt = def.IsDrink
                        ? "Hidratação essencial para a tripulação"
                        : "Ração imediata contra Fome em missão";
                    en = def.IsDrink
                        ? "Essential crew hydration supply"
                        : "Instant ration against Hunger on missions";
                    return;
                default:
                    pt = "Coleta & Mineração Planetária";
                    en = "Planetary Gathering & Mining";
                    return;
            }
        }
    }
}
