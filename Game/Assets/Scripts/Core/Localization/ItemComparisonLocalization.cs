using System;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catálogo puro de localização nos 7 idiomas oficiais (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>,
    /// <see cref="GameLanguage.EN"/>, <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>,
    /// <see cref="GameLanguage.CH"/>, <see cref="GameLanguage.AR"/>) para os 3 tipos de comparação de equipamento
    /// (Melhor / Igual / Pior), filtros da barra superior, tooltips de badge e faixas de veredito.
    /// 100% C# 9.0 puro em <c>PlanetDiscover.Core.Localization</c> (sem dependências externas, zero emojis/glifos proibidos
    /// e zero Arabic Presentation Forms).
    /// </summary>
    public static class ItemComparisonLocalization
    {
        public const string IconBetterPath = "Textures/UI/Items/icon_equip_compare_up";
        public const string IconWorsePath = "Textures/UI/Items/icon_equip_compare_down";
        public const string IconEqualPath = "Textures/UI/Items/icon_equip_compare_equal";

        private const string IconFilterAllPath = "Textures/UI/Tutorial/icon_tut_manual_grid";

        private static string Pick(
            GameLanguage lang,
            string br,
            string pt,
            string en,
            string fr,
            string al,
            string ch,
            string ar)
        {
            switch (lang)
            {
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.EN: return en;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.CH: return ch;
                case GameLanguage.AR: return ar;
                default:              return br;
            }
        }

        /// <summary>Resolve o caminho Resources do ícone PNG correspondente ao tipo de comparação.</summary>
        public static string ResolveComparisonIconResourcePath(ItemComparisonType type)
        {
            switch (type)
            {
                case ItemComparisonType.Better: return IconBetterPath;
                case ItemComparisonType.Worse:  return IconWorsePath;
                case ItemComparisonType.Equal:  return IconEqualPath;
                default:                        return null;
            }
        }

        /// <summary>Resolve o caminho Resources do ícone PNG correspondente ao filtro de comparação do inventário.</summary>
        public static string ResolveComparisonFilterIconResourcePath(InventoryComparisonFilter filter)
        {
            switch (filter)
            {
                case InventoryComparisonFilter.Better: return IconBetterPath;
                case InventoryComparisonFilter.Worse:  return IconWorsePath;
                case InventoryComparisonFilter.Equal:  return IconEqualPath;
                case InventoryComparisonFilter.All:
                default:                               return IconFilterAllPath;
            }
        }

        /// <summary>Título compacto exibido à esquerda da barra de filtro de comparação na mochila.</summary>
        public static string GetComparisonBarTitle(GameLanguage lang) => Pick(
            lang,
            "Comparação:",
            "Comparação:",
            "Compare:",
            "Comparaison :",
            "Vergleich:",
            "对比:",
            "المقارنة:");

        /// <summary>Rótulo curto em maiúsculas para Melhor, Igual ou Pior no idioma ativo.</summary>
        public static string GetComparisonTypeShortLabel(ItemComparisonType type, GameLanguage lang)
        {
            switch (type)
            {
                case ItemComparisonType.Better:
                    return Pick(lang, "MELHOR", "MELHOR", "BETTER", "MEILLEUR", "BESSER", "更强", "أفضل");
                case ItemComparisonType.Equal:
                    return Pick(lang, "IGUAL", "IGUAL", "EQUAL", "ÉGAL", "GLEICH", "同等", "متساو");
                case ItemComparisonType.Worse:
                    return Pick(lang, "PIOR", "PIOR", "WORSE", "PIRE", "SCHLECHTER", "较弱", "أضعف");
                default:
                    return string.Empty;
            }
        }

        /// <summary>Rótulo curto do botão de filtro de comparação (Todos / Melhor / Igual / Pior).</summary>
        public static string GetComparisonFilterLabel(InventoryComparisonFilter filter, GameLanguage lang)
        {
            switch (filter)
            {
                case InventoryComparisonFilter.Better:
                    return GetComparisonTypeShortLabel(ItemComparisonType.Better, lang);
                case InventoryComparisonFilter.Equal:
                    return GetComparisonTypeShortLabel(ItemComparisonType.Equal, lang);
                case InventoryComparisonFilter.Worse:
                    return GetComparisonTypeShortLabel(ItemComparisonType.Worse, lang);
                case InventoryComparisonFilter.All:
                default:
                    return Pick(lang, "TODOS", "TODOS", "ALL", "TOUS", "ALLE", "全部", "الكل");
            }
        }

        /// <summary>Tooltip explicativo dos botões de filtro de comparação incluindo a contagem atual.</summary>
        public static string GetComparisonFilterTooltip(InventoryComparisonFilter filter, int count, GameLanguage lang)
        {
            int safeCount = count < 0 ? 0 : count;
            switch (filter)
            {
                case InventoryComparisonFilter.Better:
                    return Pick(
                        lang,
                        $"Filtrar equipamentos melhores que o item equipado ({safeCount})",
                        $"Filtrar equipamentos melhores do que o item equipado ({safeCount})",
                        $"Filter equipment better than currently equipped ({safeCount})",
                        $"Filtrer les équipements meilleurs que l'objet équipé ({safeCount})",
                        $"Ausrüstung filtern, die besser als aktuell ausgerüstet ist ({safeCount})",
                        $"筛选优于当前装备的物品（{safeCount} 件）",
                        $"تصفية العتاد الأفضل من المجهز حاليا ({safeCount})");
                case InventoryComparisonFilter.Equal:
                    return Pick(
                        lang,
                        $"Filtrar equipamentos iguais ou equivalentes ao item equipado ({safeCount})",
                        $"Filtrar equipamentos iguais ou equivalentes ao item equipado ({safeCount})",
                        $"Filter equipment equal or equivalent to currently equipped ({safeCount})",
                        $"Filtrer les équipements égaux ou équivalents à l'objet équipé ({safeCount})",
                        $"Ausrüstung filtern, die gleichwertig mit aktuell ausgerüsteter ist ({safeCount})",
                        $"筛选与当前装备同等或可平替的物品（{safeCount} 件）",
                        $"تصفية العتاد المساوي أو المكافئ للمجهز حاليا ({safeCount})");
                case InventoryComparisonFilter.Worse:
                    return Pick(
                        lang,
                        $"Filtrar equipamentos piores que o item equipado ({safeCount})",
                        $"Filtrar equipamentos piores do que o item equipado ({safeCount})",
                        $"Filter equipment worse than currently equipped ({safeCount})",
                        $"Filtrer les équipements pires que l'objet équipé ({safeCount})",
                        $"Ausrüstung filtern, die schlechter als aktuell ausgerüstet ist ({safeCount})",
                        $"筛选弱于当前装备的物品（{safeCount} 件）",
                        $"تصفية العتاد الأضعف من المجهز حاليا ({safeCount})");
                case InventoryComparisonFilter.All:
                default:
                    return Pick(
                        lang,
                        $"Exibir todos os equipamentos comparáveis na mochila ({safeCount})",
                        $"Mostrar todos os equipamentos comparáveis na mochila ({safeCount})",
                        $"Show all comparable equipment items in bag ({safeCount})",
                        $"Afficher tous les équipements comparables du sac ({safeCount})",
                        $"Alle vergleichbaren Ausrüstungsgegenstände im Rucksack anzeigen ({safeCount})",
                        $"显示背包中所有可对比装备（{safeCount} 件）",
                        $"عرض جميع قطع العتاد القابلة للمقارنة في الحقيبة ({safeCount})");
            }
        }

        /// <summary>Tooltip exibido sobre o selo de comparação (Melhor / Igual / Pior) nas miniaturas de equipamento.</summary>
        public static string GetBadgeTooltip(ItemComparisonType type, GameLanguage lang)
        {
            switch (type)
            {
                case ItemComparisonType.Better:
                    return Pick(
                        lang,
                        "Melhor que o item equipado",
                        "Melhor do que o item equipado",
                        "Better than equipped item",
                        "Meilleur que l'objet équipé",
                        "Besser als der ausgerüstete Gegenstand",
                        "优于当前装备物品",
                        "أفضل من العنصر المجهز");
                case ItemComparisonType.Equal:
                    return Pick(
                        lang,
                        "Igual ao item equipado",
                        "Igual ao item equipado",
                        "Equal to equipped item",
                        "Égal à l'objet équipé",
                        "Gleichwertig mit dem ausgerüsteten Gegenstand",
                        "与当前装备物品同等",
                        "مساو للعنصر المجهز");
                case ItemComparisonType.Worse:
                    return Pick(
                        lang,
                        "Pior que o item equipado",
                        "Pior do que o item equipado",
                        "Worse than equipped item",
                        "Pire que l'objet équipé",
                        "Schlechter als der ausgerüstete Gegenstand",
                        "弱于当前装备物品",
                        "أضعف من العنصر المجهز");
                default:
                    return string.Empty;
            }
        }

        /// <summary>Rótulo localizado da faixa de veredito para tooltips e inspetores de comparação.</summary>
        public static string GetVerdictBannerLabel(ItemHoverComparisonReport report, GameLanguage lang)
        {
            if (report == null)
                return string.Empty;

            switch (report.Verdict)
            {
                case ItemComparisonVerdict.EmptySlotEquip:
                    return Pick(
                        lang,
                        "✦ ESPAÇO VAZIO — PRONTO PARA EQUIPAR",
                        "✦ ESPAÇO VAZIO — PRONTO PARA EQUIPAR",
                        "✦ EMPTY SLOT — READY TO EQUIP",
                        "✦ EMPLACEMENT VIDE — PRÊT À ÉQUIPER",
                        "✦ LEERER PLATZ — BEREIT ZUM AUSRÜSTEN",
                        "✦ 空槽位 — 可直接装备",
                        "✦ خانة فارغة — جاهز للتجهيز");

                case ItemComparisonVerdict.Upgrade:
                    return Pick(
                        lang,
                        "▲ MELHOR QUE O EQUIPADO",
                        "▲ MELHOR DO QUE O EQUIPADO",
                        "▲ BETTER THAN EQUIPPED",
                        "▲ MEILLEUR QUE L'ÉQUIPÉ",
                        "▲ BESSER ALS AKTUELL AUSGERÜSTET",
                        "▲ 优于当前装备",
                        "▲ أفضل من المجهز حاليا");

                case ItemComparisonVerdict.Downgrade:
                    return Pick(
                        lang,
                        "▼ PIOR QUE O EQUIPADO",
                        "▼ PIOR DO QUE O EQUIPADO",
                        "▼ WORSE THAN EQUIPPED",
                        "▼ PIRE QUE L'ÉQUIPÉ",
                        "▼ SCHLECHTER ALS AKTUELL AUSGERÜSTET",
                        "▼ 弱于当前装备",
                        "▼ أضعف من المجهز حاليا");

                case ItemComparisonVerdict.Sidegrade:
                    if (report.IsExactStatMatch)
                    {
                        return Pick(
                            lang,
                            "= IGUAL AO EQUIPADO ATUAL",
                            "= IGUAL AO EQUIPADO ATUAL",
                            "= EQUAL TO CURRENTLY EQUIPPED",
                            "= ÉGAL À L'ÉQUIPÉ ACTUEL",
                            "= GLEICH WIE AKTUELL AUSGERÜSTET",
                            "= 与当前装备相同",
                            "= مطابق للمجهز حاليا");
                    }

                    return Pick(
                        lang,
                        "= IGUAL / TROCA TÁTICA",
                        "= IGUAL / TROCA TÁTICA",
                        "= EQUAL / TACTICAL SWAP",
                        "= ÉGAL / ÉCHANGE TACTIQUE",
                        "= GLEICHWERTIG / TAKTISCHER WECHSEL",
                        "= 同等 / 战术替换",
                        "= متساو / تبديل تكتيكي");

                case ItemComparisonVerdict.NotEquippable:
                default:
                    return ResolveNotEquippableBannerLabel(report, lang);
            }
        }

        private static string ResolveNotEquippableBannerLabel(ItemHoverComparisonReport report, GameLanguage lang)
        {
            string rawLabel = report.VerdictLabel ?? string.Empty;
            bool isHistorical = rawLabel.IndexOf("HISTÓRICO", StringComparison.OrdinalIgnoreCase) >= 0
                || rawLabel.IndexOf("HISTORICAL", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isConsumable = !isHistorical && (
                rawLabel.IndexOf("CONSUMÍVEL", StringComparison.OrdinalIgnoreCase) >= 0
                || rawLabel.IndexOf("CONSUMABLE", StringComparison.OrdinalIgnoreCase) >= 0);

            if (!isHistorical && !isConsumable && !string.IsNullOrEmpty(report.CandidateItemId))
            {
                ItemDefinition candidate = ItemCatalog.Get(report.CandidateItemId);
                if (candidate != null)
                {
                    if (candidate.IsHistorical)
                        isHistorical = true;
                    else if (candidate.IsMedicalSupply || PotionBuffSystem.IsBuffPotion(candidate.Id))
                        isConsumable = true;
                }
            }

            if (isHistorical)
            {
                return Pick(
                    lang,
                    "ITEM HISTÓRICO · 0 KG · 0 ESPAÇOS",
                    "ITEM HISTÓRICO · 0 KG · 0 ESPAÇOS",
                    "HISTORICAL ITEM · 0 KG · 0 SLOTS",
                    "OBJET HISTORIQUE · 0 KG · 0 EMPLACEMENTS",
                    "HISTORISCHER GEGENSTAND · 0 KG · 0 PLÄTZE",
                    "历史物品 · 0 KG · 0 格",
                    "عنصر تاريخي · 0 كجم · 0 خانات");
            }

            if (isConsumable)
            {
                return Pick(
                    lang,
                    "CONSUMÍVEL (CLIQUE DIREITO OU 2× PARA DETALHES)",
                    "CONSUMÍVEL (CLIQUE COM O BOTÃO DIREITO OU 2× PARA DETALHES)",
                    "CONSUMABLE (RIGHT-CLICK OR 2× FOR DETAILS)",
                    "CONSOMMABLE (CLIC DROIT OU 2× POUR DÉTAILS)",
                    "VERBRAUCHSGUT (RECHTSKLICK ODER 2× FÜR DETAILS)",
                    "消耗品（右键或双击查看详情）",
                    "مستهلك (انقر يمينا أو نقرا مزدوجا للتفاصيل)");
            }

            return Pick(
                lang,
                "ITEM / RECURSO NA BOLSA",
                "ITEM / RECURSO NA BOLSA",
                "BAG ITEM / RESOURCE",
                "OBJET / RESSOURCE DANS LE SAC",
                "GEGENSTAND / RESSOURCE IM RUCKSACK",
                "背包物品 / 资源",
                "عنصر / مورد في الحقيبة");
        }

        /// <summary>Linha indicando o item atualmente equipado no slot comparado ou espaço vazio.</summary>
        public static string GetCurrentlyEquippedLine(
            ItemHoverComparisonReport report,
            string equippedDisplayName,
            GameLanguage lang)
        {
            string resolvedName = null;
            if (report != null)
            {
                if (report.HasEquippedItem)
                {
                    if (!string.IsNullOrWhiteSpace(equippedDisplayName))
                        resolvedName = equippedDisplayName.Trim();
                    else if (!string.IsNullOrWhiteSpace(report.EquippedName))
                        resolvedName = report.EquippedName.Trim();
                    else if (!string.IsNullOrWhiteSpace(report.EquippedItemId))
                        resolvedName = report.EquippedItemId.Trim();
                }
            }
            else if (!string.IsNullOrWhiteSpace(equippedDisplayName))
            {
                resolvedName = equippedDisplayName.Trim();
            }

            if (string.IsNullOrEmpty(resolvedName))
            {
                return Pick(
                    lang,
                    "Equipado atual: Espaço vazio",
                    "Equipado atual: Espaço vazio",
                    "Currently equipped: Empty slot",
                    "Équipé actuellement : Emplacement vide",
                    "Aktuell ausgerüstet: Leerer Platz",
                    "当前装备：空槽位",
                    "المجهز حاليا: خانة فارغة");
            }

            return Pick(
                lang,
                $"Equipado atual: {resolvedName}",
                $"Equipado atual: {resolvedName}",
                $"Currently equipped: {resolvedName}",
                $"Équipé actuellement : {resolvedName}",
                $"Aktuell ausgerüstet: {resolvedName}",
                $"当前装备：{resolvedName}",
                $"المجهز حاليا: {resolvedName}");
        }

        /// <summary>Texto da faixa de filtro de comparação ativo na grade do inventário.</summary>
        public static string GetActiveComparisonFilterBannerText(
            InventoryComparisonFilter filter,
            int matchCount,
            int totalCount,
            GameLanguage lang)
        {
            int safeMatch = matchCount < 0 ? 0 : matchCount;
            int safeTotal = totalCount < 0 ? 0 : totalCount;
            string filterName = GetComparisonFilterLabel(filter, lang);
            bool zeroWithItems = safeMatch == 0 && safeTotal > 0;

            switch (lang)
            {
                case GameLanguage.BR:
                case GameLanguage.PT:
                    if (zeroWithItems)
                        return safeTotal == 1
                            ? $"COMPARAÇÃO: {filterName} (0) · 1 item atenuado"
                            : $"COMPARAÇÃO: {filterName} (0) · {safeTotal} itens atenuados";
                    return $"COMPARAÇÃO: {filterName} ({safeMatch}) · Outros itens atenuados";

                case GameLanguage.EN:
                    if (zeroWithItems)
                        return safeTotal == 1
                            ? $"COMPARE FILTER: {filterName} (0) · 1 item dimmed"
                            : $"COMPARE FILTER: {filterName} (0) · {safeTotal} items dimmed";
                    return $"COMPARE FILTER: {filterName} ({safeMatch}) · Other items dimmed";

                case GameLanguage.FR:
                    if (zeroWithItems)
                        return safeTotal == 1
                            ? $"COMPARAISON : {filterName} (0) · 1 objet atténué"
                            : $"COMPARAISON : {filterName} (0) · {safeTotal} objets atténués";
                    return $"COMPARAISON : {filterName} ({safeMatch}) · Autres objets atténués";

                case GameLanguage.AL:
                    if (zeroWithItems)
                        return safeTotal == 1
                            ? $"VERGLEICH: {filterName} (0) · 1 Gegenstand gedimmt"
                            : $"VERGLEICH: {filterName} (0) · {safeTotal} Gegenstände gedimmt";
                    return $"VERGLEICH: {filterName} ({safeMatch}) · Andere gedimmt";

                case GameLanguage.CH:
                    return zeroWithItems
                        ? $"对比筛选: {filterName} (0) · {safeTotal} 件物品已变暗"
                        : $"对比筛选: {filterName} ({safeMatch}) · 其他物品已变暗";

                case GameLanguage.AR:
                    return zeroWithItems
                        ? $"تصفية المقارنة: {filterName} (0) · {safeTotal} عناصر باهتة"
                        : $"تصفية المقارنة: {filterName} ({safeMatch}) · العناصر الأخرى باهتة";

                default:
                    return GetActiveComparisonFilterBannerText(filter, matchCount, totalCount, GameLanguage.BR);
            }
        }
    }
}
