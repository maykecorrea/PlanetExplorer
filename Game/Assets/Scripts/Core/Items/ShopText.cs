using System;
using System.Collections.Generic;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core.Items
{
    /// <summary>
    /// Textos da Loja NPC 100% bilíngues (EN = 0, BR = 1): cada frase nasce já no idioma ativo,
    /// sem depender do tradutor palavra-a-palavra (que gerava frases PT/EN misturadas).
    /// </summary>
    public static class ShopText
    {
        private static string T(string pt, string en) => LocalizationCatalog.T(pt, en);
        public static bool IsPt => LocalizationCatalog.IsPortuguese(LocalizationCatalog.ActiveLanguage);

        // ---------- Moeda e números ----------
        public static string SovShort => T("Sob.", "Sov.");
        public static string SovereignsUpper => T("SOBERANOS", "SOVEREIGNS");
        public static string Amount(int n) => ShopLayoutMath.FormatAmount(n, IsPt);
        public static string Price(int n) => Amount(n) + " " + SovShort;
        public static string SignedGain(int n) => "+" + Price(n);

        // ---------- Abas / ferramentas ----------
        public static string CategoryLabel(ShopCategoryFilter f)
        {
            switch (f)
            {
                case ShopCategoryFilter.Consumables: return T("CONSUMÍVEIS", "CONSUMABLES");
                case ShopCategoryFilter.Materials: return T("MATERIAIS", "MATERIALS");
                case ShopCategoryFilter.Equipment: return T("EQUIPAMENTOS", "EQUIPMENT");
                case ShopCategoryFilter.Other: return T("OUTROS", "OTHER");
                default: return T("TODOS", "ALL");
            }
        }

        public static string SortLabel(ShopSortMode m)
        {
            string mode;
            switch (m)
            {
                case ShopSortMode.PriceAsc: mode = T("Preço ↑", "Price ↑"); break;
                case ShopSortMode.PriceDesc: mode = T("Preço ↓", "Price ↓"); break;
                case ShopSortMode.RarityDesc: mode = T("Raridade", "Rarity"); break;
                default: mode = T("Nome", "Name"); break;
            }
            return T("Ordenar: ", "Sort: ") + mode;
        }

        public static string SearchPlaceholder => T("Buscar item...", "Search item...");

        // ---------- Esquerda (medalhões) ----------
        public static string BuyTitle => T("COMPRAR", "BUY");
        public static string SellTitle => T("VENDER", "SELL");
        public static string BuyBackTitle => T("RECOMPRA", "BUY BACK");
        public static string CloseTitle => T("FECHAR", "CLOSE");
        public static string BackTitle => T("VOLTAR", "BACK");
        public static string ZeroInterestBadge => T("[0% JUROS]", "[0% MARKUP]");

        // ---------- Card ----------
        public static string ActionVerb(ShopModeTab mode)
        {
            switch (mode)
            {
                case ShopModeTab.Sell: return T("VENDER", "SELL");
                case ShopModeTab.BuyBack: return T("RECOMPRAR", "BUY BACK");
                default: return T("COMPRAR", "BUY");
            }
        }

        public static string SoldOut => T("ESGOTADO", "SOLD OUT");

        public static string StockLine(ShopModeTab mode, int available, int maxStock)
        {
            if (mode == ShopModeTab.Buy)
                return maxStock > 0
                    ? T("Estoque: ", "Stock: ") + available + "/" + maxStock
                    : T("Estoque: Ilimitado", "Stock: Unlimited");
            if (mode == ShopModeTab.Sell) return T("Na mochila: ×", "In backpack: ×") + available;
            return T("Disponível: ×", "Available: ×") + available;
        }

        public static string PriceCaption(ShopModeTab mode)
        {
            switch (mode)
            {
                case ShopModeTab.Sell: return T("VOCÊ RECEBE", "YOU RECEIVE");
                case ShopModeTab.BuyBack: return T("RECOMPRA", "BUY-BACK PRICE");
                default: return T("PREÇO ATUAL", "CURRENT PRICE");
            }
        }

        public static string OldPriceCaption => T("Preço", "Price");
        public static string SellBaseValue(int n) => T("Valor base: ", "Base value: ") + Price(n);
        public static string SoldFor(int n) => T("Vendido por: ", "Sold for: ") + Price(n);
        public static string BasePrice(int n) => T("Preço base: ", "Base price: ") + Price(n);

        public static string TotalCaption(ShopModeTab mode) =>
            mode == ShopModeTab.Sell ? T("Você recebe", "You receive") : "Total";

        public static string MaxChip => T("MÁX", "MAX");

        public static string OwnedChip(int n) => T("Mochila ×", "Owned ×") + n;

        // ---------- Observação de preço ----------
        public static string PriceNote(UniversalShopRowModel row, NpcMerchantShop shop, string markupReasonPt, string zeroMarkupReasonPt)
        {
            if (row.Mode == ShopModeTab.Sell) return T("Venda a 25%", "Sells at 25%");
            if (row.Mode == ShopModeTab.BuyBack) return T("+5% taxa de recompra", "+5% buy-back fee");

            int affDiscount = shop != null ? shop.AffinityDiscountPercent : 0;
            int affSurcharge = shop != null ? shop.AffinitySurchargePercent : 0;
            if (affSurcharge > 0 && shop != null && shop.BuyMarkupMultiplier <= 1.001f)
                return "+" + affSurcharge + "% " + T("Hostil Nv. ", "Hostile Lv. ") + shop.AffinityLevel;
            if (row.HasPriceMarkup)
                return "+" + row.MarkupOrDiscountPercent + "% " + MarkupReason(markupReasonPt);
            if (row.HasPriceDiscount)
                return "-" + Math.Abs(row.MarkupOrDiscountPercent) + "% " + T("Afinidade Nv. ", "Affinity Lv. ") + (shop != null ? shop.AffinityLevel : 2);
            if (shop != null && shop.BuyMarkupMultiplier <= 1.001f)
                return ZeroMarkupReason(zeroMarkupReasonPt);
            if (affDiscount > 0) return "-" + affDiscount + "% " + T("Afinidade", "Affinity");
            return T("Preço base", "Base price");
        }

        public static string MarkupReason(string pt)
        {
            switch (pt)
            {
                case "Juros de Escassez": return T(pt, "Scarcity Markup");
                case "Juros Locais": return T(pt, "Local Markup");
                case "Taxa Local": return T(pt, "Local Fee");
                default: return IsPt ? pt : LocalizationCatalog.TranslateText(pt);
            }
        }

        public static string ZeroMarkupReason(string pt)
        {
            switch (pt)
            {
                case "0% Juros · Nave-Mãe": return T(pt, "0% Markup · Mothership");
                case "0% Juros · Sala de Máquinas": return T(pt, "0% Markup · Engine Room");
                default: return IsPt ? pt : LocalizationCatalog.TranslateText(pt);
            }
        }

        // ---------- Raridade ----------
        public static string RarityLabel(EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return T("RARO", "RARE");
                case EquipmentRarityTier.Epic: return T("ÉPICO", "EPIC");
                case EquipmentRarityTier.Legendary: return T("LENDÁRIO", "LEGENDARY");
                case EquipmentRarityTier.UltraLegendary: return T("ULTRA LENDÁRIO", "ULTRA LEGENDARY");
                case EquipmentRarityTier.Unique: return T("ÚNICO", "UNIQUE");
                default: return T("COMUM", "COMMON");
            }
        }

        // ---------- Lista vazia ----------
        public static string EmptyList(ShopModeTab mode)
        {
            if (mode == ShopModeTab.Sell) return T("Nenhum item correspondente na mochila para vender.", "No matching item in your backpack to sell.");
            if (mode == ShopModeTab.BuyBack) return T("Nenhum item em recompra nesta visita.", "Nothing to buy back this visit.");
            return T("Nenhum item encontrado neste filtro.", "No items found for this filter.");
        }

        // ---------- Coluna direita ----------
        public static string BalanceCaption => T("SEU SALDO", "YOUR BALANCE");

        public static string AffinityTitle(int level) => T("AFINIDADE", "AFFINITY") + " · " + T("Nv. ", "Lv. ") + level;
        public static string AffinityHostile(int level) => T("AFINIDADE HOSTIL", "HOSTILE AFFINITY") + " · " + T("Nv. ", "Lv. ") + level;
        public static string AffinityMax(int level) => T("AFINIDADE MÁXIMA", "MAX AFFINITY") + " · " + T("Nv. ", "Lv. ") + level;
        public static string AffinityNextHint(int nextDiscount, int nextLevel) =>
            "+" + nextDiscount + T("% de desconto no Nv. ", "% discount at Lv. ") + nextLevel;
        public static string AffinityHostileHint(int surcharge) => "+" + surcharge + T("% mais caro", "% markup");
        public static string AffinityMaxHint(int discount) => "-" + discount + T("% de desconto", "% discount");

        public static string InspectorHint => T(
            "Passe o mouse ou clique em um item para ver detalhes, atributos, peso e efeitos.",
            "Hover or click an item to see its details, stats, weight and effects.");
        public static string StatsTitle => T("ATRIBUTOS E EFEITOS", "STATS & EFFECTS");
        public static string Weight(float kg) => T("Peso ", "Weight ") + kg.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture).Replace('.', IsPt ? ',' : '.') + "kg";
        public static string BaseValueCaption => T("VALOR BASE", "BASE VALUE");
        public static string CurrentPriceCaption => T("PREÇO ATUAL", "CURRENT PRICE");
        public static string InBackpackCaption => T("NA MOCHILA", "IN BACKPACK");

        // ---------- Rodapé ----------
        public static string Backpack(int used, int total) => T("Mochila: ", "Backpack: ") + used + "/" + total;
        public static string SellJunk => T("VENDER SUCATA", "SELL JUNK");
        public static string SellJunkCount(int qty, int gold) => SellJunk + " (" + qty + " · +" + Amount(gold) + ")";

        // ---------- Efeitos do item ----------
        public static string EffectHeal(int hp) => T("Recupera ", "Restores ") + hp + T(" PV instantaneamente.", " HP instantly.");
        public static string EffectMana(int mp) => T("Restaura ", "Restores ") + mp + T(" PM.", " MP.");
        public static string EffectCt(int pct) => T("Acelera Turno (+", "Speeds up turn (+") + pct + "% CT).";
        public static string EffectGemSlots(int n) => n + T(" Slot(s) de Gema", " Gem slot(s)");
        public static string StatAtk => T("ATQ", "ATK");
        public static string StatMag => T("MAG", "MAG");
        public static string StatDef => T("DEF", "DEF");
        public static string StatMDef => T("DEFM", "MDEF");

        /// <summary>Texto vindo dos dados (PT) para o idioma ativo; mantém o original em PT.</summary>
        public static string Data(string pt)
        {
            if (string.IsNullOrEmpty(pt)) return pt ?? string.Empty;
            return IsPt ? pt : LocalizationCatalog.TranslateText(pt);
        }

        // ---------- Falas do mercador (fonte PT → EN) ----------
        private static readonly Dictionary<string, string> QuotesEn = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["\"Suprimentos raros custam caro por aqui.\""] = "\"Rare supplies don't come cheap down here.\"",
            ["\"Subterrâneo perigoso... +50% nas poções e pago 25% no que você trouxer.\""] = "\"Dangerous depths... potions cost +50%, and I pay 25% for whatever you bring.\"",
            ["\"Guarde bem esse frasco — o subterrâneo não perdoa!\""] = "\"Keep that vial safe — the depths show no mercy!\"",
            ["\"Excelente escolha. Soberanos bem gastos, viajante!\""] = "\"Excellent choice. Sovereigns well spent, traveler!\"",
            ["\"Pago 25% limpo em Soberanos. Traz mais quando achar!\""] = "\"I pay a clean 25% in Sovereigns. Bring more when you find it!\"",
            ["\"Boa peça! Já entrou no meu baú de comércio.\""] = "\"Fine piece! It's already in my trade chest.\"",
            ["\"Na Sala de Máquinas é 0% de juros e estoque liberado!\""] = "\"In the Engine Room it's 0% markup and open stock!\"",
            ["\"Vendeu algo por engano? Eu seguro no Buy Back (+5%) até a Nave decolar.\""] = "\"Sold something by mistake? I'll hold it in Buy Back (+5%) until the ship takes off.\"",
            ["\"Equipamento de primeira direto da oficina da Nave-Mãe!\""] = "\"First-rate gear straight from the Mothership workshop!\"",
            ["\"Negócio fechado sem juros — parceria de tripulação!\""] = "\"Deal done with no markup — crew partnership!\"",
            ["\"Soberanos creditados! Se mudar de ideia, confira a aba Buy Back.\""] = "\"Sovereigns credited! If you change your mind, check the Buy Back tab.\"",
            ["\"Ótima venda! Mochila leve para a próxima expedição.\""] = "\"Great sale! Light pack for the next expedition.\"",
            ["\"Boa escolha, viajante! Vai salvar sua pele lá embaixo.\""] = "\"Good choice, traveler! It'll save your hide down there.\"",
            ["\"Qualidade de forja anã — pode confiar.\""] = "\"Dwarven forge quality — you can trust it.\"",
            ["\"Soberanos na mão e mochila mais leve. Negócio justo!\""] = "\"Sovereigns in hand and a lighter pack. Fair deal!\"",
            ["\"Compro tudo o que brilha ou presta para derreter.\""] = "\"I buy anything that shines or is worth melting down.\"",
            ["\"Soberanos curtos ou mochila lotada, viajante.\""] = "\"Short on Sovereigns or pack full, traveler.\"",
            ["\"Sem negócio enquanto não houver espaço ou ouro.\""] = "\"No deal until there's room or gold.\"",
            ["\"Negócio fechado!\""] = "\"Deal done!\"",
            ["\"Excelente escolha, viajante!\""] = "\"Excellent choice, traveler!\"",
            ["\"Sem negócio por enquanto.\""] = "\"No deal for now.\""
        };

        public static string Quote(string pt)
        {
            if (string.IsNullOrEmpty(pt)) return pt ?? string.Empty;
            if (IsPt) return pt;
            return QuotesEn.TryGetValue(pt, out var en) ? en : LocalizationCatalog.TranslateText(pt);
        }

        public static string JunkSoldQuote(int count, int earned) =>
            IsPt ? "\"Recolhi " + count + "x peças de sucata por +" + Amount(earned) + " Soberanos!\""
                 : "\"Collected " + count + "× scrap pieces for +" + Amount(earned) + " Sovereigns!\"";
    }
}
