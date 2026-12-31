using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Market
{
    /// <summary>
    /// Catalogo puro de localizacao (7 idiomas oficiais: EN, BR, PT, CH, FR, AL, AR)
    /// para o Mercado Global entre jogadores.
    /// Zero dependencias de UnityEngine/UnityEditor e zero emojis/glifos Unicode proibidos.
    /// </summary>
    public static class GlobalMarketLocalization
    {
        private const int LangCount = 7;

        private static readonly Dictionary<string, string[]> Table = BuildTable();
        private static readonly IReadOnlyCollection<string> CachedKeys = BuildSortedKeys(Table);

        /// <summary>Total de chaves registradas no catalogo do Mercado Global.</summary>
        public static int KeyCount => Table.Count;

        /// <summary>Colecao somente leitura e ordenada de todas as chaves registradas.</summary>
        public static IReadOnlyCollection<string> AllKeys => CachedKeys;

        /// <summary>
        /// Obtem a traducao de <paramref name="key"/> para <paramref name="lang"/>.
        /// Nunca retorna nulo ou string vazia.
        /// </summary>
        public static string Get(GameLanguage lang, string key, string fallbackPt = null, string fallbackEn = null)
        {
            bool preferPt = lang == GameLanguage.BR || lang == GameLanguage.PT;

            if (string.IsNullOrEmpty(key))
                return PickNonEmptyFallback(preferPt, fallbackPt, fallbackEn, "?");

            if (Table.TryGetValue(key, out string[] row) && row != null && row.Length == LangCount)
            {
                int idx = ToIndex(lang);
                string direct = row[idx];
                if (!string.IsNullOrEmpty(direct))
                    return direct;

                if (preferPt)
                {
                    if (!string.IsNullOrEmpty(row[1])) return row[1];
                    if (!string.IsNullOrEmpty(row[0])) return row[0];
                }
                else
                {
                    if (!string.IsNullOrEmpty(row[0])) return row[0];
                    if (!string.IsNullOrEmpty(row[1])) return row[1];
                }
            }

            return PickNonEmptyFallback(preferPt, fallbackPt, fallbackEn, key);
        }

        /// <summary>Obtem a traducao usando <see cref="LocalizationCatalog.ActiveLanguage"/>.</summary>
        public static string T(string key, string fallbackPt = null, string fallbackEn = null)
        {
            return Get(LocalizationCatalog.ActiveLanguage, key, fallbackPt, fallbackEn);
        }

        /// <summary>Formata a traducao usando <see cref="LocalizationCatalog.ActiveLanguage"/> de forma segura.</summary>
        public static string Format(string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            return FormatLang(LocalizationCatalog.ActiveLanguage, key, fallbackPt, fallbackEn, args);
        }

        /// <summary>Formata a traducao para <paramref name="lang"/> protegendo contra excecoes de formato.</summary>
        public static string FormatLang(GameLanguage lang, string key, string fallbackPt, string fallbackEn, params object[] args)
        {
            string pattern = Get(lang, key, fallbackPt, fallbackEn);
            if (args == null || args.Length == 0)
                return pattern;

            try
            {
                return string.Format(CultureInfo.InvariantCulture, pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        public static string CategoryLabel(MarketCategory category)
        {
            return GetCategoryLabel(category, LocalizationCatalog.ActiveLanguage);
        }

        public static string GetCategoryLabel(MarketCategory category, GameLanguage lang)
        {
            return Get(lang, "market.cat." + GlobalMarketRules.ToServerCategory(category));
        }

        public static string SortLabel(MarketSortMode sort)
        {
            return GetSortLabel(sort, LocalizationCatalog.ActiveLanguage);
        }

        public static string GetSortLabel(MarketSortMode sort, GameLanguage lang)
        {
            return Get(lang, "market.sort." + GlobalMarketRules.ToServerSort(sort));
        }

        public static string QualityLabel(ItemQuality quality)
        {
            return GetQualityLabel(quality, LocalizationCatalog.ActiveLanguage);
        }

        public static string GetQualityLabel(ItemQuality quality, GameLanguage lang)
        {
            switch (quality)
            {
                case ItemQuality.Silver: return Get(lang, "market.quality.silver");
                case ItemQuality.Gold: return Get(lang, "market.quality.gold");
                case ItemQuality.Cosmic: return Get(lang, "market.quality.cosmic");
                default: return Get(lang, "market.quality.normal");
            }
        }

        public static string MailboxKindLabel(MarketMailboxKind kind)
        {
            return GetMailboxKindLabel(kind, LocalizationCatalog.ActiveLanguage);
        }

        public static string GetMailboxKindLabel(MarketMailboxKind kind, GameLanguage lang)
        {
            return Get(lang, "market.mail.kind." + GlobalMarketRules.ToServerMailboxKind(kind));
        }

        public static string StatusLabel(MarketListingStatus status)
        {
            return GetStatusLabel(status, LocalizationCatalog.ActiveLanguage);
        }

        public static string GetStatusLabel(MarketListingStatus status, GameLanguage lang)
        {
            return Get(lang, "market.listing.status." + GlobalMarketRules.ToServerStatus(status));
        }

        public static string SlotFilterLabel(MarketEquipSlotFilter filter)
        {
            return SlotFilterLabel(LocalizationCatalog.ActiveLanguage, filter);
        }

        public static string SlotFilterLabel(GameLanguage lang, MarketEquipSlotFilter filter)
        {
            return Get(lang, "market.slot." + GlobalMarketRules.ToServerSlotFilter(filter));
        }

        public static string EquipSlotLabel(EquipmentSlot slot)
        {
            return EquipSlotLabel(LocalizationCatalog.ActiveLanguage, slot);
        }

        public static string EquipSlotLabel(GameLanguage lang, EquipmentSlot slot)
        {
            switch (slot)
            {
                case EquipmentSlot.Weapon: return Get(lang, "market.equip_slot.weapon");
                case EquipmentSlot.Shield: return Get(lang, "market.equip_slot.shield");
                case EquipmentSlot.Armor: return Get(lang, "market.equip_slot.armor");
                case EquipmentSlot.Headpiece: return Get(lang, "market.equip_slot.headpiece");
                case EquipmentSlot.Gloves: return Get(lang, "market.equip_slot.gloves");
                case EquipmentSlot.LegShinKnee: return Get(lang, "market.equip_slot.legs");
                case EquipmentSlot.Feet: return Get(lang, "market.equip_slot.feet");
                case EquipmentSlot.Forearm: return Get(lang, "market.equip_slot.forearm");
                case EquipmentSlot.Arm: return Get(lang, "market.equip_slot.arm");
                case EquipmentSlot.HiddenWeapon: return Get(lang, "market.equip_slot.hidden_weapon");
                case EquipmentSlot.Ring:
                case EquipmentSlot.Ring2:
                    return Get(lang, "market.equip_slot.ring");
                case EquipmentSlot.Necklace: return Get(lang, "market.equip_slot.necklace");
                default: return Get(lang, "market.cat.other");
            }
        }

        public static string RarityTierLabel(EquipmentRarityTier tier)
        {
            return RarityTierLabel(LocalizationCatalog.ActiveLanguage, tier);
        }

        public static string RarityTierLabel(GameLanguage lang, EquipmentRarityTier tier)
        {
            switch (tier)
            {
                case EquipmentRarityTier.Rare: return Get(lang, "market.rarity.rare");
                case EquipmentRarityTier.Epic: return Get(lang, "market.rarity.epic");
                case EquipmentRarityTier.Legendary: return Get(lang, "market.rarity.legendary");
                case EquipmentRarityTier.UltraLegendary: return Get(lang, "market.rarity.ultra");
                case EquipmentRarityTier.Unique: return Get(lang, "market.rarity.unique");
                case EquipmentRarityTier.BossUnique: return Get(lang, "market.rarity.boss_unique");
                default: return Get(lang, "market.rarity.normal");
            }
        }

        public static string RankLabel(MerchantRankTier tier)
        {
            return GetRankLabel(tier, LocalizationCatalog.ActiveLanguage);
        }

        public static string RankLabel(GameLanguage lang, MerchantRankTier tier)
        {
            return GetRankLabel(tier, lang);
        }

        public static string GetRankLabel(MerchantRankTier tier, GameLanguage lang)
        {
            switch (tier)
            {
                case MerchantRankTier.Silver: return Get(lang, "market.rank.silver");
                case MerchantRankTier.Gold: return Get(lang, "market.rank.gold");
                case MerchantRankTier.Platinum: return Get(lang, "market.rank.platinum");
                case MerchantRankTier.Sovereign: return Get(lang, "market.rank.sovereign");
                default: return Get(lang, "market.rank.bronze");
            }
        }

        public static string DealLabel(MarketDealSignal signal)
        {
            return GetDealLabel(signal, LocalizationCatalog.ActiveLanguage);
        }

        public static string DealLabel(GameLanguage lang, MarketDealSignal signal)
        {
            return GetDealLabel(signal, lang);
        }

        public static string GetDealLabel(MarketDealSignal signal, GameLanguage lang)
        {
            switch (signal)
            {
                case MarketDealSignal.HotDeal: return Get(lang, "market.deal.hot");
                case MarketDealSignal.GoodPrice: return Get(lang, "market.deal.good");
                case MarketDealSignal.Fair: return Get(lang, "market.deal.fair");
                case MarketDealSignal.Above: return Get(lang, "market.deal.above");
                default: return string.Empty;
            }
        }

        private static int ToIndex(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.EN: return 0;
                case GameLanguage.BR: return 1;
                case GameLanguage.PT: return 2;
                case GameLanguage.CH: return 3;
                case GameLanguage.FR: return 4;
                case GameLanguage.AL: return 5;
                case GameLanguage.AR: return 6;
                default: return 1;
            }
        }

        private static string PickNonEmptyFallback(bool preferPt, string fallbackPt, string fallbackEn, string lastResort)
        {
            if (preferPt)
            {
                if (!string.IsNullOrEmpty(fallbackPt)) return fallbackPt;
                if (!string.IsNullOrEmpty(fallbackEn)) return fallbackEn;
            }
            else
            {
                if (!string.IsNullOrEmpty(fallbackEn)) return fallbackEn;
                if (!string.IsNullOrEmpty(fallbackPt)) return fallbackPt;
            }
            return string.IsNullOrEmpty(lastResort) ? "?" : lastResort;
        }

        private static IReadOnlyCollection<string> BuildSortedKeys(Dictionary<string, string[]> table)
        {
            var keys = new string[table.Count];
            table.Keys.CopyTo(keys, 0);
            Array.Sort(keys, StringComparer.Ordinal);
            return new ReadOnlyCollection<string>(keys);
        }

        private static void Add(
            Dictionary<string, string[]> d,
            string key,
            string en,
            string br,
            string pt,
            string ch,
            string fr,
            string al,
            string ar)
        {
            d[key] = new string[LangCount] { en, br, pt, ch, fr, al, ar };
        }

        private static Dictionary<string, string[]> BuildTable()
        {
            var d = new Dictionary<string, string[]>(384, StringComparer.Ordinal);

            // Titulo, cabecalho, ponto de entrada e redirecionamento
            Add(d, "market.title",
                "Global Market", "Mercado Global", "Mercado Global", "全球市场", "Marché Mondial", "Globaler Markt", "السوق العالمية");
            Add(d, "market.subtitle",
                "Interstellar Exchange · 5% Fee", "Bolsa Interestelar · Taxa 5%", "Bolsa Interestelar · Taxa 5%", "星际交易所 · 5% 手续费", "Bourse Interstellaire · Taxe 5%", "Interstellare Börse · 5% Gebühr", "بورصة بين النجوم · رسوم 5%");
            Add(d, "market.btn.open",
                "Global Market", "Mercado Global", "Mercado Global", "全球市场", "Marché Mondial", "Globaler Markt", "السوق العالمية");
            Add(d, "market.btn.close",
                "Close", "Fechar", "Fechar", "关闭", "Fermer", "Schließen", "إغلاق");
            Add(d, "market.btn.refresh",
                "Refresh", "Atualizar", "Atualizar", "刷新", "Actualiser", "Aktualisieren", "تحديث");
            Add(d, "market.redirect.notice",
                "Trading moved to the Global Market.", "As negociações agora acontecem no Mercado Global.", "As negociações agora ocorrem no Mercado Global.", "交易已迁移至全球市场。", "Les échanges se font désormais au Marché Mondial.", "Der Handel findet nun im Globalen Markt statt.", "تم نقل التداول إلى السوق العالمية.");
            Add(d, "market.status.online",
                "ONLINE", "ONLINE", "ONLINE", "在线", "EN LIGNE", "ONLINE", "متصل");
            Add(d, "market.status.local",
                "LOCAL", "LOCAL", "LOCAL", "本地", "LOCAL", "LOKAL", "محلي");
            Add(d, "market.balance.fmt",
                "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB");
            Add(d, "market.seller.npc",
                "Aurea Consortium", "Consórcio Áurea", "Consórcio Áurea", "奥蕾亚商联", "Consortium Aurea", "Aurea-Konsortium", "اتحاد أوريا");

            // Abas principais
            Add(d, "market.tab.buy",
                "Buy", "Comprar", "Comprar", "购买", "Acheter", "Kaufen", "شراء");
            Add(d, "market.tab.sell",
                "Sell", "Vender", "Vender", "出售", "Vendre", "Verkaufen", "بيع");
            Add(d, "market.tab.mine",
                "My Listings", "Meus Anúncios", "Os Meus Anúncios", "我的上架", "Mes Annonces", "Meine Angebote", "إعلاناتي");

            // Categorias (9)
            Add(d, "market.cat.all",
                "All", "Todos", "Todos", "全部", "Tout", "Alle", "الكل");
            Add(d, "market.cat.equipment",
                "Equipment", "Equipamentos", "Equipamento", "装备", "Équipement", "Ausrüstung", "معدات");
            Add(d, "market.cat.potions",
                "Potions", "Poções", "Poções", "药水", "Potions", "Tränke", "جرعات");
            Add(d, "market.cat.minerals",
                "Minerals", "Minérios", "Minérios", "矿物", "Minerais", "Erze", "معادن");
            Add(d, "market.cat.gems",
                "Gems", "Gemas", "Gemas", "宝石", "Gemmes", "Edelsteine", "أحجار كريمة");
            Add(d, "market.cat.food",
                "Food", "Comida", "Comida", "食物", "Nourriture", "Nahrung", "طعام");
            Add(d, "market.cat.materials",
                "Materials", "Materiais", "Materiais", "材料", "Matériaux", "Materialien", "مواد");
            Add(d, "market.cat.blueprints",
                "Blueprints", "Blueprints", "Projetos", "蓝图", "Plans", "Baupläne", "مخططات");
            Add(d, "market.cat.other",
                "Other", "Outros", "Outros", "其他", "Autres", "Sonstiges", "أخرى");

            // Ordenacoes (3)
            Add(d, "market.sort.price_asc",
                "Lowest Price", "Menor Preço", "Menor Preço", "最低价", "Prix croissant", "Niedrigster Preis", "الأقل سعرا");
            Add(d, "market.sort.price_desc",
                "Highest Price", "Maior Preço", "Maior Preço", "最高价", "Prix décroissant", "Höchster Preis", "الأعلى سعرا");
            Add(d, "market.sort.newest",
                "Newest", "Mais Recentes", "Mais Recentes", "最新上架", "Plus récents", "Neueste", "الأحدث");

            // Qualidades (4)
            Add(d, "market.quality.normal",
                "Normal", "Normal", "Normal", "普通", "Normal", "Normal", "عادي");
            Add(d, "market.quality.silver",
                "Silver", "Prata", "Prata", "白银", "Argent", "Silber", "فضي");
            Add(d, "market.quality.gold",
                "Gold", "Ouro", "Ouro", "黄金", "Or", "Gold", "ذهبي");
            Add(d, "market.quality.cosmic",
                "Cosmic", "Cósmico", "Cósmico", "星穹", "Cosmique", "Kosmisch", "كوني");

            // Status de anuncio (4)
            Add(d, "market.listing.status.active",
                "Active", "Ativo", "Ativo", "在售", "Actif", "Aktiv", "نشط");
            Add(d, "market.listing.status.sold",
                "Sold", "Vendido", "Vendido", "已售", "Vendu", "Verkauft", "مباع");
            Add(d, "market.listing.status.cancelled",
                "Cancelled", "Cancelado", "Cancelado", "已取消", "Annulé", "Storniert", "ملغى");
            Add(d, "market.listing.status.expired",
                "Expired", "Expirado", "Expirado", "已过期", "Expiré", "Abgelaufen", "منتهي");

            // Busca, tabela e estados vazios
            Add(d, "market.search.placeholder",
                "Search item or seller...", "Buscar item ou vendedor...", "Procurar item ou vendedor...", "搜索物品或卖家...", "Rechercher un objet ou vendeur...", "Gegenstand oder Verkäufer suchen...", "ابحث عن عنصر أو بائع...");
            Add(d, "market.search.clear",
                "Clear", "Limpar", "Limpar", "清除", "Effacer", "Leeren", "مسح");
            Add(d, "market.browse.col_item",
                "Item", "Item", "Item", "物品", "Objet", "Gegenstand", "العنصر");
            Add(d, "market.browse.col_qty",
                "Qty", "Qtd", "Qtd", "数量", "Qté", "Menge", "الكمية");
            Add(d, "market.browse.col_unit",
                "Unit", "Unit.", "Unit.", "单价", "Unit.", "Stück", "الوحدة");
            Add(d, "market.browse.col_total",
                "Total", "Total", "Total", "总价", "Total", "Gesamt", "الإجمالي");
            Add(d, "market.browse.btn_buy",
                "Buy", "Comprar", "Comprar", "购买", "Acheter", "Kaufen", "شراء");
            Add(d, "market.browse.seller_fmt",
                "Seller: {0}", "Vendedor: {0}", "Vendedor: {0}", "卖家：{0}", "Vendeur : {0}", "Verkäufer: {0}", "البائع: {0}");
            Add(d, "market.browse.stock_fmt",
                "x{0:N0}", "x{0:N0}", "x{0:N0}", "x{0:N0}", "x{0:N0}", "x{0:N0}", "x{0:N0}");
            Add(d, "market.browse.unit_fmt",
                "{0:N0} SOB/u", "{0:N0} SOB/u", "{0:N0} SOB/u", "{0:N0} SOB/个", "{0:N0} SOB/u", "{0:N0} SOB/Stk", "{0:N0} SOB/وحدة");
            Add(d, "market.browse.total_fmt",
                "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB", "{0:N0} SOB");
            Add(d, "market.browse.active_count_fmt",
                "{0:N0} active listings", "{0:N0} anúncios ativos", "{0:N0} anúncios ativos", "{0:N0} 条在售", "{0:N0} annonces actives", "{0:N0} aktive Angebote", "{0:N0} إعلان نشط");
            Add(d, "market.browse.own_tag",
                "Yours", "Seu", "Seu", "我的", "Votre", "Eigen", "لك");

            Add(d, "market.empty.listings",
                "No active listings right now.", "Nenhum anúncio ativo no momento.", "Sem anúncios ativos de momento.", "当前暂无在售商品。", "Aucune annonce active pour le moment.", "Derzeit keine aktiven Angebote.", "لا توجد إعلانات نشطة حاليا.");
            Add(d, "market.empty.listings_filtered",
                "No listings match this filter.", "Nenhum anúncio corresponde ao filtro.", "Nenhum anúncio corresponde ao filtro.", "没有符合筛选条件的商品。", "Aucune annonce ne correspond au filtre.", "Keine Angebote für diesen Filter.", "لا توجد إعلانات تطابق هذا المرشح.");
            Add(d, "market.empty.bag_sellable",
                "No tradable items in your inventory.", "Nenhum item negociável na sua mochila.", "Sem itens negociáveis no inventário.", "背包中没有可交易的物品。", "Aucun objet échangeable dans l'inventaire.", "Keine handelbaren Gegenstände im Inventar.", "لا توجد عناصر قابلة للتداول في حقيبتك.");
            Add(d, "market.empty.my_listings",
                "You have no active listings.", "Você não possui anúncios ativos.", "Não tem anúncios ativos.", "您还没有上架任何商品。", "Vous n'avez aucune annonce active.", "Du hast keine aktiven Angebote.", "ليس لديك إعلانات نشطة.");
            Add(d, "market.empty.mailbox",
                "Your market mailbox is empty.", "Seu correio do mercado está vazio.", "O seu correio do mercado está vazio.", "您的市场邮箱为空。", "Votre messagerie du marché est vide.", "Dein Marktpostfach ist leer.", "بريد السوق فارغ.");
            Add(d, "market.empty.sales",
                "No recent sales recorded yet.", "Nenhuma venda recente registrada.", "Ainda sem vendas recentes.", "暂无近期成交记录。", "Aucune vente récente enregistrée.", "Noch keine kürzlichen Verkäufe.", "لا توجد مبيعات حديثة بعد.");
            Add(d, "market.empty.select_item",
                "Select an item from your bag to create a listing.", "Selecione um item da mochila para anunciar.", "Selecione um item da mochila para anunciar.", "请从背包中选择要上架的物品。", "Sélectionnez un objet du sac à mettre en vente.", "Wähle einen Gegenstand aus deiner Tasche.", "اختر عنصرا من حقيبتك لعرضه للبيع.");

            // Quick-buy popover
            Add(d, "market.quickbuy.title",
                "Quick Purchase", "Compra Rápida", "Compra Rápida", "快速购买", "Achat Rapide", "Schnellkauf", "شراء سريع");
            Add(d, "market.quickbuy.quantity",
                "Quantity", "Quantidade", "Quantidade", "数量", "Quantité", "Menge", "الكمية");
            Add(d, "market.quickbuy.qty_1",
                "1", "1", "1", "1", "1", "1", "1");
            Add(d, "market.quickbuy.qty_10",
                "10", "10", "10", "10", "10", "10", "10");
            Add(d, "market.quickbuy.qty_half",
                "50%", "50%", "50%", "一半", "50%", "50%", "50%");
            Add(d, "market.quickbuy.qty_max",
                "Max", "Máx", "Máx", "最大", "Max", "Max", "أقصى");
            Add(d, "market.quickbuy.unit_price",
                "Unit Price", "Preço Unitário", "Preço Unitário", "单价", "Prix Unitaire", "Stückpreis", "سعر الوحدة");
            Add(d, "market.quickbuy.subtotal",
                "Subtotal", "Subtotal", "Subtotal", "小计", "Sous-total", "Zwischensumme", "المجموع الفرعي");
            Add(d, "market.quickbuy.fee_note",
                "Fee paid by seller (5%)", "Taxa paga pelo vendedor (5%)", "Taxa paga pelo vendedor (5%)", "5% 手续费由卖家承担", "Taxe payée par le vendeur (5%)", "Gebühr trägt der Verkäufer (5%)", "يتحمل البائع الرسوم (5%)");
            Add(d, "market.quickbuy.total",
                "Total Due", "Total a Pagar", "Total a Pagar", "应付总额", "Total à Payer", "Gesamtbetrag", "المبلغ المستحق");
            Add(d, "market.quickbuy.balance_after",
                "Balance After", "Saldo Restante", "Saldo Restante", "购买后余额", "Solde Restant", "Restguthaben", "الرصيد المتبقي");
            Add(d, "market.quickbuy.overflow_note",
                "If your bag is full, items go to the market mailbox.", "Se a mochila estiver cheia, o item vai para o correio do mercado.", "Se a mochila estiver cheia, o item vai para o correio do mercado.", "若背包已满，物品将送入市场邮箱。", "Si le sac est plein, l'objet part dans la messagerie du marché.", "Ist die Tasche voll, geht der Gegenstand ins Marktpostfach.", "إذا امتلأت الحقيبة فسيصل العنصر إلى بريد السوق.");
            Add(d, "market.quickbuy.confirm",
                "Confirm Buy", "Confirmar Compra", "Confirmar Compra", "确认购买", "Confirmer", "Kauf bestätigen", "تأكيد الشراء");
            Add(d, "market.quickbuy.cancel",
                "Cancel", "Cancelar", "Cancelar", "取消", "Annuler", "Abbrechen", "إلغاء");

            // Compositor de venda (Sell)
            Add(d, "market.sell.bag_title",
                "Tradable Items", "Itens Negociáveis", "Itens Negociáveis", "可交易物品", "Objets Échangeables", "Handelbare Items", "عناصر قابلة للتداول");
            Add(d, "market.sell.form_title",
                "Create Listing", "Criar Anúncio", "Criar Anúncio", "创建上架", "Créer une Annonce", "Angebot erstellen", "إنشاء إعلان");
            Add(d, "market.sell.available_fmt",
                "Owned: {0:N0}", "Disponível: {0:N0}", "Disponível: {0:N0}", "持有：{0:N0}", "Disponible : {0:N0}", "Verfügbar: {0:N0}", "المتاح: {0:N0}");
            Add(d, "market.sell.avg_price",
                "Avg Price", "Preço Médio", "Preço Médio", "均价", "Prix Moyen", "Durchschnitt", "متوسط السعر");
            Add(d, "market.sell.min_active",
                "Lowest Active", "Menor Ativo", "Menor Ativo", "当前最低", "Plus Bas Actif", "Tiefstangebot", "أقل عرض نشط");
            Add(d, "market.sell.recent_sales_fmt",
                "{0:N0} sales", "{0:N0} vendas", "{0:N0} vendas", "{0:N0} 笔成交", "{0:N0} ventes", "{0:N0} Verkäufe", "{0:N0} مبيعات");
            Add(d, "market.sell.no_stats",
                "No market history yet", "Sem histórico de vendas ainda", "Ainda sem histórico de vendas", "暂无历史成交", "Aucun historique pour l'instant", "Noch keine Verkaufsdaten", "لا يوجد سجل مبيعات بعد");
            Add(d, "market.sell.use_suggested",
                "Use Suggested", "Usar Sugerido", "Usar Sugerido", "使用建议价", "Prix Suggéré", "Vorschlag nutzen", "استخدام السعر المقترح");
            Add(d, "market.sell.quantity",
                "Quantity", "Quantidade", "Quantidade", "数量", "Quantité", "Menge", "الكمية");
            Add(d, "market.sell.qty_1",
                "1", "1", "1", "1", "1", "1", "1");
            Add(d, "market.sell.qty_half",
                "50%", "50%", "50%", "一半", "50%", "50%", "50%");
            Add(d, "market.sell.qty_max",
                "Max", "Máx", "Máx", "最大", "Max", "Max", "أقصى");
            Add(d, "market.sell.unit_price",
                "Unit Price (SOB)", "Preço Unitário (SOB)", "Preço Unitário (SOB)", "单价 (SOB)", "Prix Unitaire (SOB)", "Stückpreis (SOB)", "سعر الوحدة (SOB)");
            Add(d, "market.sell.price_minus_10",
                "-10%", "-10%", "-10%", "-10%", "-10%", "-10%", "-10%");
            Add(d, "market.sell.price_minus_1",
                "-1", "-1", "-1", "-1", "-1", "-1", "-1");
            Add(d, "market.sell.price_plus_1",
                "+1", "+1", "+1", "+1", "+1", "+1", "+1");
            Add(d, "market.sell.price_plus_10",
                "+10%", "+10%", "+10%", "+10%", "+10%", "+10%", "+10%");
            Add(d, "market.sell.subtotal",
                "Gross Subtotal", "Subtotal Bruto", "Subtotal Bruto", "总销售额", "Sous-total Brut", "Bruttosumme", "الإجمالي قبل الرسوم");
            Add(d, "market.sell.tax_fmt",
                "Market Fee ({0:0}%)", "Taxa do Mercado ({0:0}%)", "Taxa do Mercado ({0:0}%)", "市场手续费 ({0:0}%)", "Taxe du Marché ({0:0}%)", "Marktgebühr ({0:0}%)", "رسوم السوق ({0:0}%)");
            Add(d, "market.sell.net",
                "Net Proceeds", "Você Recebe", "Recebe Líquido", "实际到手", "Gain Net", "Nettoerlös", "صافي العائد");
            Add(d, "market.sell.active_slots_fmt",
                "Slots: {0}/{1}", "Vagas: {0}/{1}", "Vagas: {0}/{1}", "栏位：{0}/{1}", "Emplacements : {0}/{1}", "Plätze: {0}/{1}", "الفتحات: {0}/{1}");
            Add(d, "market.sell.btn_list",
                "List on Market", "Anunciar no Mercado", "Anunciar no Mercado", "上架出售", "Mettre en Vente", "Einstellen", "عرض في السوق");
            Add(d, "market.sell.dual_resource_note",
                "Synced with Base Mine reserves.", "Sincronizado com as reservas da Mina da Base.", "Sincronizado com as reservas da Mina da Base.", "与基地矿场储备同步扣除。", "Synchronisé avec les réserves de la Mine.", "Mit den Minenvorräten synchronisiert.", "متزامن مع مخزون منجم القاعدة.");
            Add(d, "market.sell.protected_badge",
                "Bound", "Vinculado", "Vinculado", "已绑定", "Lié", "Gebunden", "مقيد");
            Add(d, "market.sell.expiry_note",
                "Listings stay active for 7 days.", "Anúncios permanecem ativos por 7 dias.", "Anúncios ficam ativos por 7 dias.", "上架有效期为 7 天。", "Les annonces restent actives 7 jours.", "Angebote bleiben 7 Tage aktiv.", "تبقى الإعلانات نشطة لمدة 7 أيام.");

            // Meus anuncios, correio e vendas recentes
            Add(d, "market.mine.listings_title",
                "Active Listings", "Anúncios Ativos", "Anúncios Ativos", "在售列表", "Annonces Actives", "Aktive Angebote", "الإعلانات النشطة");
            Add(d, "market.mine.mailbox_title",
                "Market Mailbox", "Correio do Mercado", "Correio do Mercado", "市场邮箱", "Messagerie du Marché", "Marktpostfach", "بريد السوق");
            Add(d, "market.mine.sales_title",
                "Recent Sales", "Vendas Recentes", "Vendas Recentes", "近期成交", "Ventes Récentes", "Letzte Verkäufe", "المبيعات الأخيرة");
            Add(d, "market.mine.cancel",
                "Cancel", "Cancelar", "Cancelar", "下架", "Annuler", "Abbrechen", "إلغاء");
            Add(d, "market.mine.claim",
                "Claim", "Resgatar", "Resgatar", "领取", "Récupérer", "Abholen", "استلام");
            Add(d, "market.mine.claim_all",
                "Claim All", "Resgatar Tudo", "Resgatar Tudo", "全部领取", "Tout Récupérer", "Alles abholen", "استلام الكل");
            Add(d, "market.mine.claimed",
                "Claimed", "Resgatado", "Resgatado", "已领取", "Récupéré", "Abgeholt", "تم الاستلام");
            Add(d, "market.mine.pending_fmt",
                "{0:N0} pending", "{0:N0} pendentes", "{0:N0} pendentes", "{0:N0} 待领取", "{0:N0} en attente", "{0:N0} offen", "{0:N0} معلق");
            Add(d, "market.mine.remaining_fmt",
                "{0:N0} / {1:N0} left", "{0:N0} / {1:N0} rest.", "{0:N0} / {1:N0} rest.", "剩余 {0:N0} / {1:N0}", "{0:N0} / {1:N0} rest.", "{0:N0} / {1:N0} übrig", "متبقي {0:N0} / {1:N0}");
            Add(d, "market.mine.sold_label",
                "Sold", "Vendeu", "Vendeu", "售出", "Vendu", "Verkauft", "تم البيع");
            Add(d, "market.mine.bought_label",
                "Bought", "Comprou", "Comprou", "购入", "Acheté", "Gekauft", "تم الشراء");

            // Tipos de correio
            Add(d, "market.mail.kind.proceeds",
                "Sale Proceeds", "Lucro da Venda", "Lucro da Venda", "出售收益", "Produit de Vente", "Verkaufserlös", "عائد البيع");
            Add(d, "market.mail.kind.item_return",
                "Returned Item", "Item Devolvido", "Item Devolvido", "退回物品", "Objet Retourné", "Rückgabe", "عنصر مسترجع");
            Add(d, "market.mail.kind.purchase_overflow",
                "Purchased Item", "Compra Entregue", "Compra Entregue", "购买物品", "Achat Livré", "Gekauftes Item", "عنصر مشترى");
            Add(d, "market.mail.proceeds_fmt",
                "+{0:N0} SOB", "+{0:N0} SOB", "+{0:N0} SOB", "+{0:N0} SOB", "+{0:N0} SOB", "+{0:N0} SOB", "+{0:N0} SOB");
            Add(d, "market.mail.item_fmt",
                "{0} x{1:N0}", "{0} x{1:N0}", "{0} x{1:N0}", "{0} x{1:N0}", "{0} x{1:N0}", "{0} x{1:N0}", "{0} x{1:N0}");
            Add(d, "market.mail.note_expired",
                "Listing expired - item returned.", "Anúncio expirado - item devolvido.", "Anúncio expirado - item devolvido.", "上架已过期 - 物品已退回。", "Annonce expirée - objet retourné.", "Angebot abgelaufen - Gegenstand zurückgegeben.", "انتهت صلاحية الإعلان - تم إرجاع العنصر.");
            Add(d, "market.mail.note_cancelled",
                "Listing cancelled - item returned.", "Anúncio cancelado - item devolvido.", "Anúncio cancelado - item devolvido.", "上架已取消 - 物品已退回。", "Annonce annulée - objet retourné.", "Angebot storniert - Gegenstand zurückgegeben.", "تم إلغاء الإعلان - تم إرجاع العنصر.");
            Add(d, "market.mail.note_sold_fee_fmt",
                "Sale complete (5% fee: {0} SOB).", "Venda concluída (taxa 5%: {0} SOB).", "Venda concluída (taxa 5%: {0} SOB).", "出售完成（5% 手续费：{0} SOB）。", "Vente terminée (taxe 5% : {0} SOB).", "Verkauf abgeschlossen (5% Gebühr: {0} SOB).", "اكتمل البيع (رسوم 5%: {0} SOB).");
            Add(d, "market.mail.note_sold_exempt",
                "Sale complete (fee exempt).", "Venda concluída (isento de taxa).", "Venda concluída (isento de taxa).", "出售完成（免手续费）。", "Vente terminée (exonéré de taxe).", "Verkauf abgeschlossen (gebührenfrei).", "اكتمل البيع (معفى من الرسوم).");

            // Erros (market.err.*)
            Add(d, "market.err.invalid_item",
                "Invalid item.", "Item inválido.", "Item inválido.", "无效物品。", "Objet invalide.", "Ungültiger Gegenstand.", "عنصر غير صالح.");
            Add(d, "market.err.historical_or_pet",
                "Historical items and Pets cannot be traded on the market.", "Itens históricos e Pets não podem ser negociados no mercado.", "Itens históricos e Pets não podem ser negociados no mercado.", "历史物品与宠物无法在市场交易。", "Les objets historiques et familiers ne sont pas échangeables.", "Historische Items und Haustiere sind nicht handelbar.", "لا يمكن تداول العناصر التاريخية أو المرافقين في السوق.");
            Add(d, "market.err.backpack_bound",
                "Medical backpacks are bound and cannot be listed.", "Mochilas médicas são vinculadas e não podem ser anunciadas.", "Mochilas médicas são vinculadas e não podem ser anunciadas.", "医疗背包已绑定，无法上架。", "Les sacs médicaux sont liés et ne peuvent être mis en vente.", "Medizinische Rucksäcke sind gebunden.", "الحقائب الطبية مقيدة ولا يمكن عرضها.");
            Add(d, "market.err.insufficient_item",
                "You do not have enough of this item.", "Quantidade insuficiente deste item.", "Quantidade insuficiente deste item.", "物品数量不足。", "Quantité d'objet insuffisante.", "Nicht genügend Gegenstände vorhanden.", "ليس لديك كمية كافية من هذا العنصر.");
            Add(d, "market.err.insufficient_sob",
                "Not enough Sovereigns (SOB).", "Soberanos (SOB) insuficientes.", "Soberanos (SOB) insuficientes.", "主权币 (SOB) 不足。", "Souverains (SOB) insuffisants.", "Nicht genug Souveräne (SOB).", "عملات السيادة (SOB) غير كافية.");
            Add(d, "market.err.invalid_quantity",
                "Enter a valid quantity (1 to 9999).", "Informe uma quantidade válida (1 a 9999).", "Indique uma quantidade válida (1 a 9999).", "请输入有效数量 (1 至 9999)。", "Entrez une quantité valide (1 à 9999).", "Gültige Menge eingeben (1 bis 9999).", "أدخل كمية صالحة (1 إلى 9999).");
            Add(d, "market.err.invalid_price",
                "Enter a valid unit price in SOB.", "Informe um preço unitário válido em SOB.", "Indique um preço unitário válido em SOB.", "请输入有效的 SOB 单价。", "Entrez un prix unitaire valide en SOB.", "Gültigen Stückpreis in SOB eingeben.", "أدخل سعر وحدة صالحا بعملة SOB.");
            Add(d, "market.err.listing_limit",
                "Active listing limit reached (max 30).", "Limite de anúncios ativos atingido (máx. 30).", "Limite de anúncios ativos atingido (máx. 30).", "已达在售上限（最多 30 条）。", "Limite d'annonces actives atteinte (max. 30).", "Angebotslimit erreicht (max. 30).", "تم بلوغ حد الإعلانات النشطة (30 كحد أقصى).");
            Add(d, "market.err.listing_not_found",
                "Listing not found.", "Anúncio não encontrado.", "Anúncio não encontrado.", "未找到该上架。", "Annonce introuvable.", "Angebot nicht gefunden.", "لم يتم العثور على الإعلان.");
            Add(d, "market.err.listing_not_active",
                "This listing is no longer active.", "Este anúncio não está mais ativo.", "Este anúncio já não está ativo.", "该上架已失效。", "Cette annonce n'est plus active.", "Dieses Angebot ist nicht mehr aktiv.", "هذا الإعلان لم يعد نشطا.");
            Add(d, "market.err.cannot_buy_own",
                "You cannot buy your own listing.", "Você não pode comprar o próprio anúncio.", "Não pode comprar o seu próprio anúncio.", "不能购买自己上架的商品。", "Vous ne pouvez pas acheter votre propre annonce.", "Du kannst dein eigenes Angebot nicht kaufen.", "لا يمكنك شراء إعلانك الخاص.");
            Add(d, "market.err.insufficient_quantity",
                "Not enough stock remaining in this listing.", "Estoque restante insuficiente neste anúncio.", "Stock restante insuficiente neste anúncio.", "该上架剩余数量不足。", "Stock restant insuffisant pour cette annonce.", "Nicht genügend Bestand im Angebot.", "الكمية المتبقية غير كافية في هذا الإعلان.");
            Add(d, "market.err.not_owner",
                "You do not own this listing.", "Você não é o dono deste anúncio.", "Não é o proprietário deste anúncio.", "您不是该上架的所有者。", "Vous n'êtes pas propriétaire de cette annonce.", "Dieses Angebot gehört dir nicht.", "أنت لست مالك هذا الإعلان.");
            Add(d, "market.err.already_claimed",
                "This mail entry was already claimed.", "Este item do correio já foi resgatado.", "Este item do correio já foi resgatado.", "该邮件奖励已被领取。", "Cet élément a déjà été récupéré.", "Dieser Postfach-Eintrag wurde bereits abgeholt.", "تم استلام هذا العنصر مسبقا.");
            Add(d, "market.err.auth_required",
                "Sign in to trade online.", "Faça login para negociar online.", "Inicie sessão para negociar online.", "请登录后进行在线交易。", "Connectez-vous pour échanger en ligne.", "Melde dich für Online-Handel an.", "سجل الدخول للتداول عبر الإنترنت.");
            Add(d, "market.err.rate_limited",
                "Too many requests. Wait a moment.", "Muitas ações seguidas. Aguarde um instante.", "Demasiadas ações seguidas. Aguarde um momento.", "操作过于频繁，请稍候再试。", "Trop de requêtes. Patientez un instant.", "Zu viele Anfragen. Kurz warten.", "طلبات كثيرة جدا. انتظر لحظة.");
            Add(d, "market.err.network",
                "Market server unavailable. Showing local mode.", "Servidor do mercado indisponível. Exibindo modo local.", "Servidor do mercado indisponível. A mostrar modo local.", "市场服务器不可用，已切换至本地模式。", "Serveur du marché indisponible. Mode local actif.", "Marktserver nicht erreichbar. Lokalmodus aktiv.", "خادم السوق غير متاح. تم تفعيل الوضع المحلي.");
            Add(d, "market.err.bag_full_mailbox",
                "Bag is full. Item kept in market mailbox.", "Mochila cheia. Item mantido no correio do mercado.", "Mochila cheia. Item mantido no correio do mercado.", "背包已满，物品已保留在市场邮箱。", "Sac plein. Objet conservé dans la messagerie.", "Tasche voll. Item bleibt im Marktpostfach.", "الحقيبة ممتلئة. تم حفظ العنصر في بريد السوق.");
            Add(d, "market.err.generic",
                "Operation failed.", "Não foi possível concluir a operação.", "Não foi possível concluir a operação.", "操作失败。", "L'opération a échoué.", "Vorgang fehlgeschlagen.", "تعذر إتمام العملية.");
            Add(d, "market.err.invalid_category",
                "Invalid market category.", "Categoria de mercado inválida.", "Categoria de mercado inválida.", "无效的市场分类。", "Catégorie de marché invalide.", "Ungültige Marktkategorie.", "فئة سوق غير صالحة.");
            Add(d, "market.err.invalid_slot",
                "Invalid equipment slot filter.", "Filtro de slot de equipamento inválido.", "Filtro de slot de equipamento inválido.", "无效的装备栏位筛选。", "Filtre d'emplacement d'équipement invalide.", "Ungültiger Ausrüstungsplatz-Filter.", "مرشح خانة معدات غير صالح.");
            Add(d, "market.err.invalid_account",
                "Invalid account.", "Conta inválida.", "Conta inválida.", "无效账号。", "Compte invalide.", "Ungültiges Konto.", "حساب غير صالح.");
            Add(d, "market.err.invalid_payload",
                "Invalid listing data.", "Dados do anúncio inválidos.", "Dados do anúncio inválidos.", "上架数据无效。", "Données de l'annonce invalides.", "Ungültige Angebotsdaten.", "بيانات الإعلان غير صالحة.");
            Add(d, "market.err.invalid_quality",
                "Invalid item quality.", "Qualidade de item inválida.", "Qualidade de item inválida.", "物品品质无效。", "Qualité d'objet invalide.", "Ungültige Gegenstandsqualität.", "جودة العنصر غير صالحة.");
            Add(d, "market.err.mail_not_found",
                "Mailbox entry not found.", "Correspondência não encontrada.", "Correspondência não encontrada.", "未找到该邮件记录。", "Élément de messagerie introuvable.", "Postfach-Eintrag nicht gefunden.", "لم يتم العثور على رسالة البريد.");
            Add(d, "market.err.too_large",
                "Request payload is too large.", "Dados enviados excedem o limite permitido.", "Os dados enviados excedem o limite permitido.", "请求数据过大。", "La requête est trop volumineuse.", "Anfrage ist zu groß.", "حجم الطلب كبير جدا.");
            Add(d, "market.err.invalid_json",
                "Malformed request data.", "Formato de dados inválido.", "Formato de dados inválido.", "请求数据格式错误。", "Format de données invalide.", "Ungültiges Datenformat.", "تنسيق البيانات غير صالح.");
            Add(d, "market.err.invalid_id",
                "Invalid identifier.", "Identificador inválido.", "Identificador inválido.", "无效的标识符。", "Identifiant invalide.", "Ungültige Kennung.", "معرف غير صالح.");
            Add(d, "market.err.not_found",
                "Market route not found.", "Recurso do mercado não encontrado.", "Recurso do mercado não encontrado.", "未找到该市场接口。", "Ressource du marché introuvable.", "Marktressource nicht gefunden.", "لم يتم العثور على مورد السوق.");
            Add(d, "market.err.invalid_action",
                "Invalid market action.", "Ação de mercado inválida.", "Ação de mercado inválida.", "无效的市场操作。", "Action de marché invalide.", "Ungültige Marktaktion.", "إجراء سوق غير صالح.");
            Add(d, "market.err.invalid_mission",
                "Invalid market mission.", "Missão do mercado inválida.", "Missão do mercado inválida.", "无效的市场任务。", "Mission du marché invalide.", "Ungültige Marktmission.", "مهمة سوق غير صالحة.");
            Add(d, "market.err.mission_not_completed",
                "Mission is not completed yet.", "Esta missão ainda não foi concluída.", "Esta missão ainda não foi concluída.", "该任务尚未完成。", "Cette mission n'est pas encore terminée.", "Diese Mission ist noch nicht abgeschlossen.", "هذه المهمة لم تكتمل بعد.");

            // Mensagens / Toasts (market.msg.*)
            Add(d, "market.msg.listed",
                "Listed {0} x{1:N0} for {2:N0} SOB each.", "Anunciado: {0} x{1:N0} por {2:N0} SOB cada.", "Anunciado: {0} x{1:N0} por {2:N0} SOB cada.", "已上架 {0} x{1:N0}，单价 {2:N0} SOB。", "En vente : {0} x{1:N0} à {2:N0} SOB l'unité.", "Eingestellt: {0} x{1:N0} für je {2:N0} SOB.", "تم عرض {0} x{1:N0} بسعر {2:N0} SOB لكل وحدة.");
            Add(d, "market.msg.bought",
                "Purchased {0} x{1:N0} for {2:N0} SOB.", "Comprou {0} x{1:N0} por {2:N0} SOB.", "Comprou {0} x{1:N0} por {2:N0} SOB.", "已购买 {0} x{1:N0}，花费 {2:N0} SOB。", "Acheté : {0} x{1:N0} pour {2:N0} SOB.", "Gekauft: {0} x{1:N0} für {2:N0} SOB.", "تم شراء {0} x{1:N0} مقابل {2:N0} SOB.");
            Add(d, "market.msg.bought_overflow",
                "Purchased {0} x{1:N0}. Delivered to market mailbox.", "Comprou {0} x{1:N0}. Enviado ao correio do mercado.", "Comprou {0} x{1:N0}. Enviado para o correio do mercado.", "已购买 {0} x{1:N0}，已送达市场邮箱。", "Acheté : {0} x{1:N0}. Livré dans la messagerie.", "Gekauft: {0} x{1:N0}. Ins Marktpostfach geliefert.", "تم شراء {0} x{1:N0} وإرساله لبريد السوق.");
            Add(d, "market.msg.cancelled",
                "Listing cancelled. Item sent to mailbox.", "Anúncio cancelado. Item enviado ao correio.", "Anúncio cancelado. Item enviado para o correio.", "已下架，物品已退回市场邮箱。", "Annonce annulée. Objet envoyé à la messagerie.", "Angebot storniert. Item ins Postfach gesendet.", "تم إلغاء الإعلان وإرسال العنصر للبريد.");
            Add(d, "market.msg.claimed_sob",
                "Claimed +{0:N0} SOB.", "Resgatado: +{0:N0} SOB.", "Resgatado: +{0:N0} SOB.", "已领取 +{0:N0} SOB。", "Récupéré : +{0:N0} SOB.", "Abgeholt: +{0:N0} SOB.", "تم استلام +{0:N0} SOB.");
            Add(d, "market.msg.claimed_item",
                "Claimed {0} x{1:N0}.", "Resgatado: {0} x{1:N0}.", "Resgatado: {0} x{1:N0}.", "已领取 {0} x{1:N0}。", "Récupéré : {0} x{1:N0}.", "Abgeholt: {0} x{1:N0}.", "تم استلام {0} x{1:N0}.");
            Add(d, "market.msg.claimed_all",
                "Claimed {0:N0} mailbox entries.", "Resgatados {0:N0} itens do correio.", "Resgatados {0:N0} itens do correio.", "已领取 {0:N0} 项邮件内容。", "{0:N0} éléments de messagerie récupérés.", "{0:N0} Postfach-Einträge abgeholt.", "تم استلام {0:N0} عناصر من البريد.");
            Add(d, "market.msg.refreshed",
                "Market refreshed.", "Mercado atualizado.", "Mercado atualizado.", "市场已刷新。", "Marché actualisé.", "Markt aktualisiert.", "تم تحديث السوق.");
            Add(d, "market.msg.offline_mode",
                "Running in local simulated market mode.", "Operando em modo de mercado local simulado.", "A operar em modo de mercado local simulado.", "当前为本地模拟市场模式。", "Mode marché local simulé actif.", "Lokaler Markt-Simulationsmodus aktiv.", "يعمل السوق في الوضع المحلي المحاكى.");
            Add(d, "market.msg.redirected_from_exchange",
                "Redirected from legacy exchange to Global Market.", "Redirecionado da bolsa antiga para o Mercado Global.", "Redirecionado da bolsa antiga para o Mercado Global.", "已从旧交易所跳转至全球市场。", "Redirigé de l'ancienne bourse vers le Marché Mondial.", "Von der alten Börse zum Globalen Markt weitergeleitet.", "تم التحويل من البورصة القديمة إلى السوق العالمية.");
            Add(d, "market.msg.nothing_to_claim",
                "Nothing to claim in mailbox.", "Nada para resgatar no correio.", "Nada para resgatar no correio.", "邮箱中暂无可领取内容。", "Rien à récupérer dans la messagerie.", "Nichts im Postfach abzuholen.", "لا يوجد ما يمكن استلامه في البريد.");

            // Sub-filtros de slot de equipamentos (6)
            Add(d, "market.slot.all",
                "All", "Todos", "Todos", "全部", "Tous", "Alle", "الكل");
            Add(d, "market.slot.weapons",
                "Weapons", "Armas", "Armas", "武器", "Armes", "Waffen", "أسلحة");
            Add(d, "market.slot.shields",
                "Shields", "Escudos", "Escudos", "盾牌", "Boucliers", "Schilde", "دروع");
            Add(d, "market.slot.armor",
                "Armor", "Armaduras", "Armaduras", "护甲", "Armures", "Rüstungen", "دروع جسد");
            Add(d, "market.slot.accessories",
                "Accessories", "Acessórios", "Acessórios", "防具配件", "Accessoires", "Zubehör", "إكسسوارات");
            Add(d, "market.slot.jewelry",
                "Jewelry", "Joias", "Joias", "饰品", "Bijoux", "Schmuck", "مجوهرات");

            // Nomes de slots de equipamento (12)
            Add(d, "market.equip_slot.weapon",
                "Weapon", "Arma", "Arma", "武器", "Arme", "Waffe", "سلاح");
            Add(d, "market.equip_slot.shield",
                "Shield", "Escudo", "Escudo", "盾牌", "Bouclier", "Schild", "ترس");
            Add(d, "market.equip_slot.armor",
                "Armor", "Armadura", "Armadura", "护甲", "Armure", "Rüstung", "درع");
            Add(d, "market.equip_slot.headpiece",
                "Headpiece", "Elmo", "Elmo", "头饰", "Casque", "Kopfbedeckung", "خوذة");
            Add(d, "market.equip_slot.gloves",
                "Gloves", "Luvas", "Luvas", "手套", "Gants", "Handschuhe", "قفازات");
            Add(d, "market.equip_slot.legs",
                "Legs", "Pernas", "Pernas", "护腿", "Jambières", "Beinschutz", "واقي الساق");
            Add(d, "market.equip_slot.feet",
                "Feet", "Botas", "Botas", "靴子", "Bottes", "Stiefel", "أحذية");
            Add(d, "market.equip_slot.forearm",
                "Forearm", "Antebraço", "Antebraço", "护腕", "Avant-bras", "Unterarm", "ساعد");
            Add(d, "market.equip_slot.arm",
                "Arm", "Braço", "Braço", "护臂", "Bras", "Armschutz", "ذراع");
            Add(d, "market.equip_slot.hidden_weapon",
                "Hidden Weapon", "Arma Oculta", "Arma Oculta", "暗器", "Arme Cachée", "Versteckte Waffe", "سلاح مخفي");
            Add(d, "market.equip_slot.ring",
                "Ring", "Anel", "Anel", "戒指", "Anneau", "Ring", "خاتم");
            Add(d, "market.equip_slot.necklace",
                "Necklace", "Colar", "Colar", "项链", "Collier", "Halskette", "قلادة");

            // Raridades de equipamento (7)
            Add(d, "market.rarity.normal",
                "Normal", "Normal", "Normal", "普通", "Normal", "Normal", "عادي");
            Add(d, "market.rarity.rare",
                "Rare", "Raro", "Raro", "稀有", "Rare", "Selten", "نادر");
            Add(d, "market.rarity.epic",
                "Epic", "Épico", "Épico", "史诗", "Épique", "Episch", "ملحمي");
            Add(d, "market.rarity.legendary",
                "Legendary", "Lendário", "Lendário", "传说", "Légendaire", "Legendär", "أسطوري");
            Add(d, "market.rarity.ultra",
                "Ultra Legendary", "Ultra Lendário", "Ultra Lendário", "超传说", "Ultra Légendaire", "Ultra-Legendär", "فائق الأسطورة");
            Add(d, "market.rarity.unique",
                "Unique", "Único", "Único", "唯一", "Unique", "Einzigartig", "فريد");
            Add(d, "market.rarity.boss_unique",
                "Boss Unique", "Único de Chefe", "Único de Chefe", "首领专属", "Unique de Boss", "Boss-Einzigartig", "فريد الزعيم");

            // Rotulos de inspecao e comparacao de equipamento (18)
            Add(d, "market.equip.level_fmt",
                "Lv. {0}", "Nv. {0}", "Nv. {0}", "等级 {0}", "Niv. {0}", "St. {0}", "مستوى {0}");
            Add(d, "market.equip.sockets_fmt",
                "{0} sockets", "{0} engastes", "{0} engastes", "{0} 宝石孔", "{0} chasses", "{0} Fassungen", "{0} مقابس");
            Add(d, "market.equip.equipped_copy_hint",
                "Equipped", "Equipado", "Equipado", "已装备", "Équipé", "Ausgerüstet", "مجهز");
            Add(d, "market.equip.inspect",
                "Inspect", "Inspecionar", "Inspecionar", "检视", "Inspecter", "Prüfen", "فحص");
            Add(d, "market.equip.view_2d",
                "2D Icon", "Ícone 2D", "Ícone 2D", "2D 图标", "Icône 2D", "2D-Symbol", "أيقونة 2D");
            Add(d, "market.equip.view_3d",
                "3D View", "Modelo 3D", "Modelo 3D", "3D 预览", "Vue 3D", "3D-Ansicht", "عرض 3D");
            Add(d, "market.equip.compare_title",
                "Compare vs Equipped", "Comparar com Equipado", "Comparar com Equipado", "与当前装备对比", "Comparer à l'équipé", "Vergleich mit Ausrüstung", "مقارنة بالمجهز");
            Add(d, "market.equip.compare_better",
                "Upgrade", "Superior", "Superior", "提升", "Amélioration", "Verbesserung", "أفضل");
            Add(d, "market.equip.compare_worse",
                "Downgrade", "Inferior", "Inferior", "降低", "Inférieur", "Schwächer", "أقل");
            Add(d, "market.equip.compare_equal",
                "Equivalent", "Equivalente", "Equivalente", "持平", "Équivalent", "Gleichwertig", "مكافئ");
            Add(d, "market.equip.compare_empty_slot",
                "Empty Slot", "Slot Vazio", "Slot Vazio", "空栏位", "Emplacement vide", "Leerer Platz", "خانة فارغة");
            Add(d, "market.equip.two_handed",
                "Two-Handed", "Duas Mãos", "Duas Mãos", "双手", "Deux mains", "Zweihändig", "بيدين");
            Add(d, "market.equip.weight_fmt",
                "{0:0.#} kg", "{0:0.#} kg", "{0:0.#} kg", "{0:0.#} kg", "{0:0.#} kg", "{0:0.#} kg", "{0:0.#} كجم");
            Add(d, "market.equip.no_stats",
                "No attribute bonuses", "Sem bônus de atributos", "Sem bónus de atributos", "无属性加成", "Aucun bonus d'attribut", "Keine Attributboni", "لا توجد مكافآت سمات");
            Add(d, "market.equip.passive_label",
                "Passive", "Passiva", "Passiva", "被动", "Passif", "Passiv", "سلبي");
            Add(d, "market.equip.buy_selected",
                "Buy Item", "Comprar Item", "Comprar Item", "购买装备", "Acheter l'objet", "Gegenstand kaufen", "شراء العنصر");
            Add(d, "market.equip.slot_label",
                "Slot", "Slot", "Slot", "部位", "Emplacement", "Platz", "الخانة");
            Add(d, "market.equip.rarity_label",
                "Rarity", "Raridade", "Raridade", "稀有度", "Rareté", "Seltenheit", "الندرة");

            // Rotulos compactos de atributos (13)
            Add(d, "market.stat.atk",
                "ATK", "ATK", "ATK", "攻击", "ATK", "ANG", "هجوم");
            Add(d, "market.stat.mag",
                "MAG", "MAG", "MAG", "魔攻", "MAG", "MAG", "سحر");
            Add(d, "market.stat.def",
                "DEF", "DEF", "DEF", "防御", "DEF", "VER", "دفاع");
            Add(d, "market.stat.mdef",
                "MDEF", "MDEF", "MDEF", "魔防", "MDEF", "MVER", "دفاع سحري");
            Add(d, "market.stat.hp",
                "HP", "HP", "HP", "生命", "PV", "LP", "صحة");
            Add(d, "market.stat.mp",
                "MP", "MP", "MP", "法力", "PM", "MP", "طاقة");
            Add(d, "market.stat.str",
                "STR", "FOR", "FOR", "力量", "FOR", "STR", "قوة");
            Add(d, "market.stat.int",
                "INT", "INT", "INT", "智力", "INT", "INT", "ذكاء");
            Add(d, "market.stat.dex",
                "DEX", "DES", "DES", "敏捷", "DEX", "GES", "براعة");
            Add(d, "market.stat.sta",
                "STA", "VIT", "VIT", "体力", "END", "AUS", "تحمل");
            Add(d, "market.stat.spd",
                "SPD", "VEL", "VEL", "速度", "VIT", "TEM", "سرعة");
            Add(d, "market.stat.crit",
                "CRIT", "CRIT", "CRIT", "暴击", "CRIT", "KRIT", "حرج");
            Add(d, "market.stat.hit",
                "HIT", "HIT", "HIT", "命中", "PRÉ", "TRF", "دقة");

            // Patentes de mercador (9)
            Add(d, "market.rank.label",
                "MERCHANT RANK", "PATENTE DE MERCADOR", "PATENTE DE MERCADOR", "商人等级", "RANG DE MARCHAND", "HÄNDLERRANG", "رتبة التاجر");
            Add(d, "market.rank.xp_fmt",
                "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP", "{0} / {1} XP");
            Add(d, "market.rank.xp_max_fmt",
                "{0} XP MAX", "{0} XP MÁX", "{0} XP MÁX", "{0} XP 满级", "{0} XP MAX", "{0} XP MAX", "{0} XP أقصى");
            Add(d, "market.rank.streak_fmt",
                "{0}d streak", "{0}d seq.", "{0}d seguidos", "连续 {0} 天", "{0}j consécutifs", "{0}T-Serie", "سلسلة {0} يوم");
            Add(d, "market.rank.bronze",
                "Bronze Trader", "Mercador Bronze", "Mercador Bronze", "青铜商贩", "Marchand de Bronze", "Bronzehändler", "تاجر برونزي");
            Add(d, "market.rank.silver",
                "Silver Broker", "Corretor Prata", "Corretor Prata", "白银经纪", "Courtier d'Argent", "Silbermakler", "وسيط فضي");
            Add(d, "market.rank.gold",
                "Golden Guild", "Guilda de Ouro", "Guilda de Ouro", "黄金商会", "Guilde d'Or", "Goldgilde", "نقابة الذهب");
            Add(d, "market.rank.platinum",
                "Platinum Archon", "Arconte Platina", "Arconte Platina", "铂金执政官", "Archonte de Platine", "Platin-Archon", "أركون بلاتيني");
            Add(d, "market.rank.sovereign",
                "Sovereign Merchant", "Mercador Soberano", "Mercador Soberano", "主权巨商", "Marchand Souverain", "Souveräner Händler", "التاجر السيادي");

            // Sinais de oferta (7)
            Add(d, "market.deal.hot",
                "HOT DEAL", "OFERTA QUENTE", "OFERTA QUENTE", "超值热卖", "OFFRE EN OR", "TOP-ANGEBOT", "صفقة ساخنة");
            Add(d, "market.deal.good",
                "GOOD PRICE", "BOM PREÇO", "BOM PREÇO", "实惠价格", "BON PRIX", "GUTER PREIS", "سعر جيد");
            Add(d, "market.deal.fair",
                "FAIR PRICE", "PREÇO JUSTO", "PREÇO JUSTO", "公道价格", "PRIX JUSTE", "FAIRER PREIS", "سعر عادل");
            Add(d, "market.deal.above",
                "ABOVE AVG", "ACIMA DA MÉDIA", "ACIMA DA MÉDIA", "高于均价", "AU-DESSUS MOY.", "ÜBER SCHNITT", "فوق المتوسط");
            Add(d, "market.deal.discount_fmt",
                "-{0}%", "-{0}%", "-{0}%", "-{0}%", "-{0}%", "-{0}%", "-{0}%");
            Add(d, "market.deal.markup_fmt",
                "+{0}%", "+{0}%", "+{0}%", "+{0}%", "+{0}%", "+{0}%", "+{0}%");
            Add(d, "market.deal.filter_hot",
                "Hot Deals", "Ofertas", "Ofertas", "超值特惠", "Bons Plans", "Angebote", "العروض");

            // Oferta em destaque (3)
            Add(d, "market.featured.title",
                "SPOTLIGHT OFFER", "OFERTA EM DESTAQUE", "OFERTA EM DESTAQUE", "精选推荐", "OFFRE VEDETTE", "HIGHLIGHT-ANGEBOT", "عرض مميز");
            Add(d, "market.featured.badge",
                "FEATURED", "DESTAQUE", "DESTAQUE", "精选", "À LA UNE", "HIGHLIGHT", "مميز");
            Add(d, "market.featured.avg_fmt",
                "Avg {0} SOB", "Média {0} SOB", "Média {0} SOB", "均价 {0} SOB", "Moy. {0} SOB", "Schnitt {0} SOB", "متوسط {0} SOB");

            // Missoes diarias do mercado (12 + 16 = 28)
            Add(d, "market.mission.btn",
                "Missions", "Missões", "Missões", "任务", "Missions", "Missionen", "المهام");
            Add(d, "market.mission.title",
                "DAILY TRADING CHALLENGES", "DESAFIOS DIÁRIOS DO MERCADO", "DESAFIOS DIÁRIOS DO MERCADO", "每日交易挑战", "DÉFIS QUOTIDIENS DU MARCHÉ", "TÄGLICHE HANDELSAUFGABEN", "تحديات التداول اليومية");
            Add(d, "market.mission.subtitle",
                "Earn merchant XP and prestige badges (cosmetic only)", "Ganhe XP de mercador e insígnias de prestígio (cosmético)", "Ganhe XP de mercador e insígnias de prestígio (cosmético)", "赢取商人经验与声望徽章（仅限外观荣誉）", "Gagnez de l'XP de marchand et des insignes de prestige (cosmétique)", "Verdiene Händler-XP und Prestige-Abzeichen (nur kosmetisch)", "اكسب خبرة التاجر وشارات الهيبة (تجميلي فقط)");
            Add(d, "market.mission.reward_xp_fmt",
                "+{0} XP", "+{0} XP", "+{0} XP", "+{0} XP", "+{0} XP", "+{0} XP", "+{0} XP");
            Add(d, "market.mission.claim",
                "Claim XP", "Resgatar XP", "Resgatar XP", "领取 XP", "Récupérer XP", "XP abholen", "استلام XP");
            Add(d, "market.mission.claimed",
                "Completed", "Concluída", "Concluída", "已完成", "Terminée", "Abgeschlossen", "مكتملة");
            Add(d, "market.mission.in_progress",
                "In progress", "Em andamento", "Em curso", "进行中", "En cours", "In Arbeit", "قيد التنفيذ");
            Add(d, "market.mission.progress_fmt",
                "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}", "{0} / {1}");
            Add(d, "market.mission.reset_note",
                "Resets daily at 00:00 UTC", "Renova diariamente às 00:00 UTC", "Renova diariamente às 00:00 UTC", "每日 00:00 UTC 重置", "Réinitialisation chaque jour à 00:00 UTC", "Täglicher Reset um 00:00 UTC", "يتجدد يوميا الساعة 00:00 UTC");
            Add(d, "market.mission.claimed_toast",
                "Mission completed! +{0} Merchant XP", "Missão concluída! +{0} XP de Mercador", "Missão concluída! +{0} XP de Mercador", "任务完成！+{0} 商人经验", "Mission terminée ! +{0} XP de Marchand", "Mission abgeschlossen! +{0} Händler-XP", "اكتملت المهمة! +{0} خبرة تاجر");
            Add(d, "market.mission.track_label",
                "RANK PROGRESSION", "EVOLUÇÃO DE PATENTE", "EVOLUÇÃO DE PATENTE", "等级晋升进度", "PROGRESSION DE RANG", "RANGFORTSCHRITT", "تقدم الرتبة");
            Add(d, "market.mission.cosmetic_note",
                "Prestige ranks celebrate your trading mastery. Market fee stays 5%.", "Patentes celebram seu domínio no comércio. A taxa segue em 5%.", "As patentes celebram o seu domínio no comércio. A taxa mantém-se em 5%.", "声望等级仅代表您的交易成就，市场手续费保持 5%。", "Les rangs célèbrent votre maîtrise du commerce. La taxe reste à 5%.", "Ränge würdigen dein Handelsgeschick. Die Marktgebühr bleibt bei 5%.", "تحتفي الرتب بإتقانك للتجارة. تبقى رسوم السوق 5%.");

            Add(d, "market.mission.list_2.title",
                "Open the Stall", "Abrir a Banca", "Abrir a Banca", "开张上架", "Ouvrir l'Étal", "Stand eröffnen", "فتح المنصة");
            Add(d, "market.mission.list_2.desc",
                "List 2 items on the Global Market.", "Anuncie 2 itens no Mercado Global.", "Anuncie 2 itens no Mercado Global.", "在全球市场上架 2 件物品。", "Mettez 2 objets en vente au Marché Mondial.", "Stelle 2 Gegenstände im Globalen Markt ein.", "اعرض عنصرين في السوق العالمية.");
            Add(d, "market.mission.buy_1.title",
                "Smart Acquisition", "Aquisição Inteligente", "Aquisição Inteligente", "精准采购", "Acquisition Avisée", "Kluger Einkauf", "اقتناء ذكي");
            Add(d, "market.mission.buy_1.desc",
                "Buy 1 item from any listing.", "Compre 1 item em qualquer anúncio.", "Compre 1 item de qualquer anúncio.", "从任意在售商品中购买 1 件物品。", "Achetez 1 objet parmi les annonces.", "Kaufe 1 Gegenstand aus einem Angebot.", "اشتر عنصرا واحدا من أي إعلان.");
            Add(d, "market.mission.buy_deal.title",
                "Bargain Hunter", "Caçador de Ofertas", "Caçador de Ofertas", "捡漏达人", "Chasseur de Bonnes Affaires", "Schnäppchenjäger", "صائد الصفقات");
            Add(d, "market.mission.buy_deal.desc",
                "Buy 1 Good Price or Hot Deal listing.", "Compre 1 anúncio de Bom Preço ou Oferta Quente.", "Compre 1 anúncio de Bom Preço ou Oferta Quente.", "购买 1 件实惠价格或超值热卖商品。", "Achetez 1 annonce Bon Prix ou Offre en Or.", "Kaufe 1 Angebot mit Gutem Preis oder Top-Angebot.", "اشتر إعلانا بسعر جيد أو صفقة ساخنة.");
            Add(d, "market.mission.sell_1.title",
                "First Closing", "Venda Fechada", "Venda Concluída", "成交一单", "Vente Conclue", "Erster Abschluss", "إتمام بيع");
            Add(d, "market.mission.sell_1.desc",
                "Complete 1 sale to another player.", "Conclua 1 venda para outro jogador.", "Conclua 1 venda a outro jogador.", "向其他玩家完成 1 笔出售。", "Finalisez 1 vente auprès d'un autre joueur.", "Schließe 1 Verkauf an einen anderen Spieler ab.", "أتمم عملية بيع واحدة للاعب آخر.");
            Add(d, "market.mission.equip_trade.title",
                "Arms & Relics", "Armas e Relíquias", "Armas e Relíquias", "装备贸易", "Armes et Reliques", "Waffen & Relikte", "أسلحة وآثار");
            Add(d, "market.mission.equip_trade.desc",
                "List or buy 1 piece of equipment.", "Anuncie ou compre 1 equipamento.", "Anuncie ou compre 1 equipamento.", "上架或购买 1 件装备。", "Mettez en vente ou achetez 1 équipement.", "Stelle 1 Ausrüstungsstück ein oder kaufe es.", "اعرض أو اشتر قطعة معدات واحدة.");
            Add(d, "market.mission.volume_500.title",
                "Heavy Ledger", "Livro Movimentado", "Registo Movimentado", "大额流水", "Grand Volume", "Hoher Umsatz", "سجل نشط");
            Add(d, "market.mission.volume_500.desc",
                "Trade 500 SOB in total volume.", "Movimente 500 SOB em trocas.", "Movimente 500 SOB em negociações.", "累计交易额达到 500 SOB。", "Atteignez 500 SOB de volume d'échange.", "Erreiche 500 SOB Handelsvolumen.", "تداول بإجمالي 500 SOB.");
            Add(d, "market.mission.list_3.title",
                "Stock the Showcase", "Abastecer a Vitrine", "Abastecer a Montra", "充实货架", "Garnir la Vitrine", "Auslage füllen", "ملء الواجهة");
            Add(d, "market.mission.list_3.desc",
                "List 3 items on the Global Market.", "Anuncie 3 itens no Mercado Global.", "Anuncie 3 itens no Mercado Global.", "在全球市场上架 3 件物品。", "Mettez 3 objets en vente au Marché Mondial.", "Stelle 3 Gegenstände im Globalen Markt ein.", "اعرض 3 عناصر في السوق العالمية.");
            Add(d, "market.mission.trade_2.title",
                "Active Broker", "Corretor Ativo", "Corretor Ativo", "活跃经纪", "Courtier Actif", "Aktiver Makler", "وسيط نشط");
            Add(d, "market.mission.trade_2.desc",
                "Complete 2 purchases or sales.", "Conclua 2 compras ou vendas.", "Conclua 2 compras ou vendas.", "完成 2 笔购买或出售。", "Finalisez 2 achats ou ventes.", "Schließe 2 Käufe oder Verkäufe ab.", "أتمم عمليتي شراء أو بيع.");

            // KPIs, UI e dicas de estado vazio (14)
            Add(d, "market.kpi.volume",
                "VOLUME", "VOLUME", "VOLUME", "交易额", "VOLUME", "UMSATZ", "الحجم");
            Add(d, "market.kpi.sales",
                "SALES", "VENDAS", "VENDAS", "售出", "VENTES", "VERKÄUFE", "المبيعات");
            Add(d, "market.kpi.purchases",
                "PURCHASES", "COMPRAS", "COMPRAS", "购入", "ACHATS", "KÄUFE", "المشتريات");
            Add(d, "market.kpi.deals",
                "HOT DEALS", "OFERTAS", "OFERTAS", "热卖", "BONS PLANS", "ANGEBOTE", "العروض");
            Add(d, "market.kpi.claims",
                "CLAIMS", "RESGATES", "RESGATES", "待领", "RETRAITS", "ABHOLEN", "للاستلام");
            Add(d, "market.kpi.active",
                "ACTIVE", "ATIVOS", "ATIVOS", "在售", "ACTIFS", "AKTIV", "النشطة");

            Add(d, "market.ui.categories",
                "CATEGORIES", "CATEGORIAS", "CATEGORIAS", "分类", "CATÉGORIES", "KATEGORIEN", "الفئات");
            Add(d, "market.ui.clear_filters",
                "Clear Filters", "Limpar Filtros", "Limpar Filtros", "清除筛选", "Effacer les filtres", "Filter leeren", "مسح المرشحات");
            Add(d, "market.ui.price_pos_fmt",
                "Your price vs market: {0}", "Seu preço vs mercado: {0}", "O seu preço vs mercado: {0}", "您的定价对比市场：{0}", "Votre prix vs marché : {0}", "Dein Preis vs. Markt: {0}", "سعرك مقابل السوق: {0}");
            Add(d, "market.ui.expires_in_days_fmt",
                "{0}d left", "{0}d rest.", "{0}d rest.", "剩余 {0} 天", "{0}j rest.", "{0}T übrig", "متبقي {0} يوم");
            Add(d, "market.ui.expires_in_hours_fmt",
                "{0}h left", "{0}h rest.", "{0}h rest.", "剩余 {0} 小时", "{0}h rest.", "{0}h übrig", "متبقي {0} ساعة");

            Add(d, "market.empty.hint_browse",
                "Try clearing search or switching categories.", "Tente limpar a busca ou trocar de categoria.", "Tente limpar a pesquisa ou mudar de categoria.", "请尝试清除搜索条件或切换其他分类。", "Essayez d'effacer la recherche ou de changer de catégorie.", "Leere die Suche oder wähle eine andere Kategorie.", "حاول مسح البحث أو تبديل الفئة.");
            Add(d, "market.empty.hint_sell",
                "Select an item from your bag on the left to price and list it.", "Selecione um item da mochila à esquerda para precificar e anunciar.", "Selecione um item do inventário à esquerda para definir preço e anunciar.", "从左侧背包中选择物品以设定价格并上架。", "Sélectionnez un objet du sac à gauche pour fixer son prix et le mettre en vente.", "Wähle links einen Gegenstand aus deiner Tasche, um ihn zu bepreisen und einzustellen.", "اختر عنصرا من حقيبتك على اليسار لتسعيره وعرضه للبيع.");
            Add(d, "market.empty.hint_mail",
                "Proceeds from sales and expired returns arrive here safely.", "Ganhos de vendas e devoluções chegam aqui com segurança.", "Receitas de vendas e devoluções chegam aqui em segurança.", "出售收益与过期退回物品都会安全送达此处。", "Les gains de ventes et les retours expirés arrivent ici en toute sécurité.", "Verkaufserlöse und abgelaufene Rückgaben landen sicher hier.", "تصل عائدات المبيعات والمرتجعات المنتهية إلى هنا بأمان.");

            // Paginacao (4)
            Add(d, "market.page.prev",
                "Prev", "Anterior", "Anterior", "上一页", "Préc.", "Zurück", "السابق");
            Add(d, "market.page.next",
                "Next", "Próxima", "Próxima", "下一页", "Suiv.", "Weiter", "التالي");
            Add(d, "market.page.indicator_fmt",
                "Page {0} / {1}", "Página {0} / {1}", "Página {0} / {1}", "第 {0} / {1} 页", "Page {0} / {1}", "Seite {0} / {1}", "صفحة {0} / {1}");
            Add(d, "market.page.range_fmt",
                "{0}-{1} of {2}", "{0}-{1} de {2}", "{0}-{1} de {2}", "第 {0}-{1} 项，共 {2} 项", "{0}-{1} sur {2}", "{0}-{1} von {2}", "{0}-{1} من {2}");

            // Grafico de historico de precos (10)
            Add(d, "market.chart.title",
                "Price History", "Histórico de Preços", "Histórico de Preços", "价格走势", "Historique des Prix", "Preisverlauf", "سجل الأسعار");
            Add(d, "market.chart.empty",
                "No price history yet.", "Sem histórico de preços ainda.", "Ainda sem histórico de preços.", "暂无价格历史。", "Aucun historique de prix.", "Noch kein Preisverlauf.", "لا يوجد سجل أسعار بعد.");
            Add(d, "market.chart.min",
                "Min", "Mín", "Mín", "最低", "Min", "Min", "الأدنى");
            Add(d, "market.chart.avg",
                "Avg", "Méd", "Méd", "均价", "Moy", "Schnitt", "المتوسط");
            Add(d, "market.chart.max",
                "Max", "Máx", "Máx", "最高", "Max", "Max", "الأعلى");
            Add(d, "market.chart.vol",
                "Vol", "Vol", "Vol", "成交量", "Vol", "Vol", "الحجم");
            Add(d, "market.chart.trend_up",
                "Rising", "Alta", "Alta", "上涨", "Hausse", "Steigend", "صعود");
            Add(d, "market.chart.trend_down",
                "Falling", "Queda", "Queda", "下跌", "Baisse", "Fallend", "هبوط");
            Add(d, "market.chart.trend_flat",
                "Stable", "Estável", "Estável", "平稳", "Stable", "Stabil", "مستقر");
            Add(d, "market.chart.samples",
                "Samples", "Amostras", "Amostras", "样本", "Échantillons", "Proben", "عينات");

            // Leiloes (26)
            Add(d, "market.tab.auctions",
                "Auctions", "Leilões", "Leilões", "拍卖", "Enchères", "Auktionen", "مزادات");
            Add(d, "market.auction.title",
                "Auctions", "Leilões", "Leilões", "拍卖行", "Enchères", "Auktionen", "المزادات");
            Add(d, "market.auction.empty",
                "No active auctions right now.", "Nenhum leilão ativo no momento.", "Sem leilões ativos de momento.", "当前暂无进行中的拍卖。", "Aucune enchère active pour le moment.", "Derzeit keine aktiven Auktionen.", "لا توجد مزادات نشطة حاليا.");
            Add(d, "market.auction.create",
                "Create Auction", "Criar Leilão", "Criar Leilão", "创建拍卖", "Créer une Enchère", "Auktion erstellen", "إنشاء مزاد");
            Add(d, "market.auction.start_bid",
                "Starting Bid", "Lance Inicial", "Licitação Inicial", "起拍价", "Mise de Départ", "Startgebot", "سعر البداية");
            Add(d, "market.auction.min_inc",
                "Min Increment", "Incremento Mín.", "Incremento Mín.", "最小加价", "Incrément Min.", "Mindesterhöhung", "أقل زيادة");
            Add(d, "market.auction.buyout",
                "Buyout Price", "Compra Imediata", "Compra Imediata", "一口价", "Achat Immédiat", "Sofortkaufpreis", "سعر الشراء الفوري");
            Add(d, "market.auction.duration_h",
                "Duration (h)", "Duração (h)", "Duração (h)", "时长 (小时)", "Durée (h)", "Dauer (Std.)", "المدة (س)");
            Add(d, "market.auction.current_bid",
                "Current Bid", "Lance Atual", "Licitação Atual", "当前出价", "Enchère Actuelle", "Aktuelles Gebot", "المزايدة الحالية");
            Add(d, "market.auction.no_bids",
                "No bids yet", "Sem lances", "Sem licitações", "暂无出价", "Aucune enchère", "Noch keine Gebote", "لا توجد مزايدات");
            Add(d, "market.auction.bid_btn",
                "Place Bid", "Dar Lance", "Licitar", "出价", "Enchérir", "Bieten", "تقديم مزايدة");
            Add(d, "market.auction.bid_hint",
                "Min next bid", "Lance mín. seguinte", "Licitação mín. seguinte", "最低下次出价", "Enchère min. suivante", "Nächstes Mindestgebot", "الحد الأدنى للمزايدة التالية");
            Add(d, "market.auction.buyout_btn",
                "Buyout", "Comprar Já", "Comprar Já", "一口价购买", "Achat Immédiat", "Sofortkauf", "شراء فوري");
            Add(d, "market.auction.cancel_btn",
                "Cancel", "Cancelar", "Cancelar", "取消", "Annuler", "Abbrechen", "إلغاء");
            Add(d, "market.auction.ends_in",
                "Ends in", "Termina em", "Termina em", "剩余时间", "Fin dans", "Endet in", "ينتهي خلال");
            Add(d, "market.auction.ended",
                "Ended", "Encerrado", "Terminado", "已结束", "Terminée", "Beendet", "انتهى");
            Add(d, "market.auction.soft_close_note",
                "Late bids (under 2m) extend the timer by 2m.", "Lances nos 2m finais estendem o leilão em 2m.", "Licitações nos 2m finais estendem o leilão em 2m.", "最后 2 分钟出价将自动延长 2 分钟。", "Les enchères des 2 dernières min ajoutent 2 min.", "Gebote in den letzten 2 Min. verlängern um 2 Min.", "المزايدة في آخر دقيقتين تمدد الوقت دقيقتين.");
            Add(d, "market.auction.your_bid",
                "Your Bid", "Seu Lance", "A Sua Licitação", "我的出价", "Votre Enchère", "Dein Gebot", "مزايدتك");
            Add(d, "market.auction.outbid_refund_note",
                "Outbid amounts refund to your market mailbox.", "Lances superados voltam ao correio do mercado.", "Licitações ultrapassadas voltam ao correio do mercado.", "被超越的出价将退回市场邮箱。", "Les enchères dépassées reviennent dans la messagerie.", "Überbotene Gebote gehen ins Marktpostfach zurück.", "تسترد المزايدات المتجاوزة إلى بريد السوق.");
            Add(d, "market.auction.seller_fee_note",
                "5% fee applies to seller upon settlement.", "Taxa de 5% aplicada ao vendedor no encerramento.", "Taxa de 5% aplicada ao vendedor no fecho.", "结算时向卖家收取 5% 手续费。", "Taxe de 5% appliquée au vendeur à la clôture.", "5% Gebühr für den Verkäufer bei Abschluss.", "تطبق رسوم 5% على البائع عند التسوية.");
            Add(d, "market.auction.bid_ok",
                "Bid placed.", "Lance registrado.", "Licitação registada.", "出价成功。", "Enchère placée.", "Gebot abgegeben.", "تم تقديم المزايدة.");
            Add(d, "market.auction.buyout_ok",
                "Buyout complete. Check your market mailbox.", "Compra imediata concluída. Confira o correio.", "Compra imediata concluída. Verifique o correio.", "一口价购买成功，请查收市场邮箱。", "Achat immédiat effectué. Vérifiez la messagerie.", "Sofortkauf abgeschlossen. Prüfe dein Postfach.", "تم الشراء الفوري. تحقق من بريد السوق.");
            Add(d, "market.auction.created_ok",
                "Auction created.", "Leilão criado.", "Leilão criado.", "拍卖已创建。", "Enchère créée.", "Auktion erstellt.", "تم إنشاء المزاد.");
            Add(d, "market.auction.cancelled_ok",
                "Auction cancelled. Item sent to mailbox.", "Leilão cancelado. Item enviado ao correio.", "Leilão cancelado. Item enviado para o correio.", "拍卖已取消，物品已退回邮箱。", "Enchère annulée. Objet envoyé à la messagerie.", "Auktion storniert. Item ins Postfach gesendet.", "تم إلغاء المزاد وإرسال العنصر للبريد.");
            Add(d, "market.auction.mail_won",
                "Auction won - item delivered.", "Leilão vencido - item entregue.", "Leilão vencido - item entregue.", "竞拍获胜 - 物品已送达。", "Enchère remportée - objet livré.", "Auktion gewonnen - Gegenstand geliefert.", "فزت بالمزاد - تم تسليم العنصر.");
            Add(d, "market.auction.mail_refund",
                "Outbid - bid refunded.", "Lance superado - valor devolvido.", "Licitação ultrapassada - valor devolvido.", "出价被超越 - 已退款。", "Enchère dépassée - montant remboursé.", "Überboten - Gebot erstattet.", "تم تجاوز مزايدتك - تم استرداد المبلغ.");

            // Ordens de compra (16)
            Add(d, "market.tab.orders",
                "Buy Orders", "Ordens", "Ordens", "求购", "Ordres", "Kauforder", "طلبات شراء");
            Add(d, "market.order.title",
                "Buy Orders", "Ordens de Compra", "Ordens de Compra", "求购单", "Ordres d'Achat", "Kaufaufträge", "طلبات الشراء");
            Add(d, "market.order.empty",
                "No active buy orders right now.", "Nenhuma ordem de compra ativa.", "Sem ordens de compra ativas.", "当前暂无求购单。", "Aucun ordre d'achat actif.", "Derzeit keine aktiven Kaufaufträge.", "لا توجد طلبات شراء نشطة.");
            Add(d, "market.order.create",
                "Place Order", "Criar Ordem", "Criar Ordem", "发布求购", "Créer un Ordre", "Auftrag erstellen", "إنشاء طلب");
            Add(d, "market.order.unit_offer",
                "Unit Offer", "Oferta Unit.", "Oferta Unit.", "求购单价", "Offre Unit.", "Stückgebot", "عرض الوحدة");
            Add(d, "market.order.qty",
                "Quantity", "Quantidade", "Quantidade", "数量", "Quantité", "Menge", "الكمية");
            Add(d, "market.order.escrow_total",
                "Escrow Total", "Total em Custódia", "Total em Custódia", "托管总额", "Total Bloqué", "Treuhandbetrag", "إجمالي الضمان");
            Add(d, "market.order.remaining",
                "Remaining", "Restante", "Restante", "剩余", "Restant", "Offen", "المتبقي");
            Add(d, "market.order.fulfill_btn",
                "Fulfill", "Atender", "Atender", "供货", "Honorer", "Erfüllen", "تلبية");
            Add(d, "market.order.fulfill_qty",
                "Fill Qty", "Qtd. a Vender", "Qtd. a Vender", "供货数量", "Qté à Fournir", "Liefermenge", "كمية البيع");
            Add(d, "market.order.cancel_btn",
                "Cancel", "Cancelar", "Cancelar", "取消", "Annuler", "Abbrechen", "إلغاء");
            Add(d, "market.order.created_ok",
                "Buy order created. SOB held in escrow.", "Ordem criada. SOB retido em custódia.", "Ordem criada. SOB retido em custódia.", "求购已发布，SOB 已托管。", "Ordre créé. SOB bloqué en garantie.", "Kaufauftrag erstellt. SOB hinterlegt.", "تم إنشاء الطلب وحجز SOB في الضمان.");
            Add(d, "market.order.fulfilled_ok",
                "Buy order fulfilled.", "Ordem atendida com sucesso.", "Ordem atendida com sucesso.", "求购供货完成。", "Ordre honoré.", "Kaufauftrag erfüllt.", "تمت تلبية طلب الشراء.");
            Add(d, "market.order.cancelled_ok",
                "Order cancelled. Escrow refunded to mailbox.", "Ordem cancelada. Custódia devolvida ao correio.", "Ordem cancelada. Custódia devolvida ao correio.", "求购已取消，托管已退回邮箱。", "Ordre annulé. Garantie renvoyée à la messagerie.", "Auftrag storniert. Betrag ins Postfach erstattet.", "تم إلغاء الطلب واسترداد الضمان للبريد.");
            Add(d, "market.order.mail_refund",
                "Buy order escrow refunded.", "Custódia da ordem devolvida.", "Custódia da ordem devolvida.", "求购托管资金已退回。", "Garantie d'ordre remboursée.", "Treuhandbetrag erstattet.", "تم استرداد ضمان طلب الشراء.");
            Add(d, "market.order.fee_note",
                "5% fee deducted from seller proceeds.", "Taxa de 5% descontada do vendedor.", "Taxa de 5% descontada ao vendedor.", "卖家收益扣除 5% 手续费。", "Taxe de 5% déduite du gain vendeur.", "5% Gebühr vom Verkäufererlös abgezogen.", "تخصم رسوم 5% من عائد البائع.");

            // Tipos de correio estendidos (3)
            Add(d, "market.mail.kind.bid_refund",
                "Bid Refund", "Lance Devolvido", "Licitação Devolvida", "出价退款", "Mise Remboursée", "Gebotserstattung", "استرداد مزايدة");
            Add(d, "market.mail.kind.auction_won",
                "Auction Won", "Leilão Vencido", "Leilão Vencido", "竞拍获胜", "Enchère Remportée", "Auktion Gewonnen", "فوز بالمزاد");
            Add(d, "market.mail.kind.order_refund",
                "Order Refund", "Estorno de Ordem", "Estorno de Ordem", "求购退款", "Remboursement d'Ordre", "Auftragserstattung", "استرداد طلب");

            // Lista de desejos (8)
            Add(d, "market.wish.filter_chip",
                "Wishlist", "Desejos", "Desejos", "心愿单", "Favoris", "Wunschliste", "المفضلة");
            Add(d, "market.wish.add",
                "Add to Wishlist", "Adicionar aos Desejos", "Adicionar aos Desejos", "加入心愿单", "Ajouter aux Favoris", "Zur Wunschliste", "إضافة للمفضلة");
            Add(d, "market.wish.remove",
                "Remove from Wishlist", "Remover dos Desejos", "Remover dos Desejos", "移出心愿单", "Retirer des Favoris", "Von Wunschliste entfernen", "إزالة من المفضلة");
            Add(d, "market.wish.added_ok",
                "Added to wishlist.", "Adicionado aos desejos.", "Adicionado aos desejos.", "已加入心愿单。", "Ajouté aux favoris.", "Zur Wunschliste hinzugefügt.", "تمت الإضافة للمفضلة.");
            Add(d, "market.wish.removed_ok",
                "Removed from wishlist.", "Removido dos desejos.", "Removido dos desejos.", "已移出心愿单。", "Retiré des favoris.", "Von der Wunschliste entfernt.", "تمت الإزالة من المفضلة.");
            Add(d, "market.wish.full",
                "Wishlist is full (max 50).", "Lista de desejos cheia (máx. 50).", "Lista de desejos cheia (máx. 50).", "心愿单已满（最多 50 项）。", "Favoris pleins (max. 50).", "Wunschliste voll (max. 50).", "قائمة المفضلة ممتلئة (50 كحد أقصى).");
            Add(d, "market.wish.match_badge",
                "MATCH", "NO ALVO", "NO ALVO", "匹配", "TROUVÉ", "TREFFER", "مطابق");
            Add(d, "market.wish.empty",
                "Your wishlist is empty.", "Sua lista de desejos está vazia.", "A sua lista de desejos está vazia.", "您的心愿单为空。", "Votre liste de favoris est vide.", "Deine Wunschliste ist leer.", "قائمة المفضلة فارغة.");

            // Notificacoes e SSE (11)
            Add(d, "market.notif.title",
                "Notifications", "Notificações", "Notificações", "通知", "Notifications", "Benachrichtigungen", "الإشعارات");
            Add(d, "market.notif.empty",
                "No notifications yet.", "Sem notificações no momento.", "Sem notificações de momento.", "暂无通知。", "Aucune notification.", "Noch keine Meldungen.", "لا توجد إشعارات بعد.");
            Add(d, "market.notif.mark_read",
                "Mark Read", "Marcar Lidas", "Marcar Lidas", "全部已读", "Tout Lire", "Gelesen", "تحديد كمقروء");
            Add(d, "market.notif.live_sse",
                "LIVE", "AO VIVO", "EM DIRETO", "实时", "EN DIRECT", "LIVE", "مباشر");
            Add(d, "market.notif.polling",
                "SYNC", "SYNC", "SYNC", "同步", "SYNC", "SYNC", "مزامنة");
            Add(d, "market.notif.offline",
                "LOCAL", "LOCAL", "LOCAL", "本地", "LOCAL", "LOKAL", "محلي");
            Add(d, "market.notif.sale",
                "Listing sold", "Anúncio vendido", "Anúncio vendido", "商品已售出", "Annonce vendue", "Angebot verkauft", "تم بيع الإعلان");
            Add(d, "market.notif.bid",
                "New auction bid", "Novo lance no leilão", "Nova licitação no leilão", "拍卖有新出价", "Nouvelle enchère", "Neues Auktionsgebot", "مزايدة جديدة");
            Add(d, "market.notif.outbid",
                "You were outbid", "Seu lance foi superado", "A sua licitação foi ultrapassada", "您的出价已被超越", "Enchère dépassée", "Du wurdest überboten", "تم تجاوز مزايدتك");
            Add(d, "market.notif.order_filled",
                "Buy order filled", "Ordem de compra atendida", "Ordem de compra atendida", "求购单已成交", "Ordre d'achat honoré", "Kaufauftrag erfüllt", "تم تنفيذ طلب الشراء");
            Add(d, "market.notif.wish_match",
                "Wishlist match", "Item desejado disponível", "Item desejado disponível", "心愿单商品上架", "Favori disponible", "Wunschlisten-Treffer", "توفر عنصر مفضل");

            // Links no chat (2)
            Add(d, "market.chat.open_tooltip",
                "Click to open in Global Market", "Clique para abrir no Mercado Global", "Clique para abrir no Mercado Global", "点击在全球市场中打开", "Cliquer pour ouvrir au Marché Mondial", "Klicken für Globalen Markt", "انقر للفتح في السوق العالمية");
            Add(d, "market.chat.opened_item",
                "Opened item in Global Market.", "Item aberto no Mercado Global.", "Item aberto no Mercado Global.", "已在全球市场中打开物品。", "Objet ouvert au Marché Mondial.", "Item im Globalen Markt geöffnet.", "تم فتح العنصر في السوق العالمية.");

            // Codigos de erro estendidos (11)
            Add(d, "market.err.auction_not_found",
                "Auction not found.", "Leilão não encontrado.", "Leilão não encontrado.", "未找到该拍卖。", "Enchère introuvable.", "Auktion nicht gefunden.", "لم يتم العثور على المزاد.");
            Add(d, "market.err.auction_ended",
                "This auction has already ended.", "Este leilão já foi encerrado.", "Este leilão já terminou.", "该拍卖已结束。", "Cette enchère est terminée.", "Diese Auktion ist beendet.", "انتهى هذا المزاد بالفعل.");
            Add(d, "market.err.bid_too_low",
                "Bid is below the minimum required.", "Lance abaixo do valor mínimo exigido.", "Licitação abaixo do mínimo exigido.", "出价低于最低要求。", "Enchère inférieure au minimum requis.", "Gebot liegt unter dem Minimum.", "المزايدة أقل من الحد الأدنى المطلوب.");
            Add(d, "market.err.auction_has_bids",
                "Cannot cancel an auction with active bids.", "Não é possível cancelar leilão com lances.", "Não é possível cancelar leilão com licitações.", "已有出价的拍卖无法取消。", "Impossible d'annuler une enchère avec des mises.", "Auktion mit Geboten nicht stornierbar.", "لا يمكن إلغاء مزاد به مزايدات.");
            Add(d, "market.err.buyout_disabled",
                "Buyout is not enabled for this auction.", "Compra imediata indisponível neste leilão.", "Compra imediata indisponível neste leilão.", "该拍卖未启用一口价。", "Achat immédiat désactivé pour cette enchère.", "Sofortkauf ist hier nicht aktiv.", "الشراء الفوري غير مفعل لهذا المزاد.");
            Add(d, "market.err.order_not_found",
                "Buy order not found.", "Ordem de compra não encontrada.", "Ordem de compra não encontrada.", "未找到该求购单。", "Ordre d'achat introuvable.", "Kaufauftrag nicht gefunden.", "لم يتم العثور على طلب الشراء.");
            Add(d, "market.err.order_closed",
                "This buy order is no longer active.", "Esta ordem de compra não está mais ativa.", "Esta ordem de compra já não está ativa.", "该求购单已失效。", "Cet ordre d'achat n'est plus actif.", "Dieser Kaufauftrag ist nicht mehr aktiv.", "طلب الشراء لم يعد نشطا.");
            Add(d, "market.err.wishlist_full",
                "Wishlist limit reached (max 50).", "Limite da lista de desejos atingido (máx. 50).", "Limite da lista de desejos atingido (máx. 50).", "已达心愿单上限（最多 50 项）。", "Limite de favoris atteinte (max. 50).", "Wunschlisten-Limit erreicht (max. 50).", "تم بلوغ حد المفضلة (50 كحد أقصى).");
            Add(d, "market.err.too_many_streams",
                "Too many live connections open (max 3).", "Muitas conexões ao vivo abertas (máx. 3).", "Demasiadas ligações em direto abertas (máx. 3).", "实时连接数已达上限（最多 3 个）。", "Trop de connexions actives (max. 3).", "Zu viele Live-Verbindungen (max. 3).", "اتصالات مباشرة كثيرة جدا (3 كحد أقصى).");
            Add(d, "market.err.own_order",
                "You cannot fulfill your own buy order.", "Você não pode atender a própria ordem.", "Não pode atender a sua própria ordem.", "不能向自己的求购单供货。", "Vous ne pouvez pas honorer votre propre ordre.", "Du kannst deinen eigenen Auftrag nicht erfüllen.", "لا يمكنك تلبية طلب الشراء الخاص بك.");
            Add(d, "market.err.own_auction",
                "You cannot bid on your own auction.", "Você não pode dar lance no próprio leilão.", "Não pode licitar no seu próprio leilão.", "不能对自己的拍卖出价。", "Vous ne pouvez pas enchérir sur votre propre enchère.", "Du kannst nicht auf deine eigene Auktion bieten.", "لا يمكنك المزايدة على مزادك الخاص.");

            return d;
        }
    }
}
