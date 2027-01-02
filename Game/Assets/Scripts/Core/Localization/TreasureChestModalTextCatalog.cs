using System;
using System.Globalization;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core.Localization
{
    /// <summary>
    /// Catálogo dedicado de localização nos 7 idiomas oficiais do Planet Discover
    /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
    /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
    /// <see cref="GameLanguage.AR"/>) para o modal de saque de Baú do Tesouro e Super Baú.
    /// 100% C# puro em <c>PlanetDiscover.Core.Localization</c> (zero dependências de UnityEngine,
    /// zero emojis/glifos proibidos e ordem lógica Unicode para Árabe).
    /// </summary>
    public static class TreasureChestModalTextCatalog
    {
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

        private static string FormatChanceNumber(double chancePercent, GameLanguage lang)
        {
            double rounded = Math.Round(chancePercent, 1, MidpointRounding.AwayFromZero);
            string formatted = Math.Abs(rounded - Math.Round(rounded)) < 0.001
                ? rounded.ToString("0", CultureInfo.InvariantCulture)
                : rounded.ToString("0.#", CultureInfo.InvariantCulture);

            if (lang == GameLanguage.BR || lang == GameLanguage.PT || lang == GameLanguage.FR || lang == GameLanguage.AL)
                return formatted.Replace('.', ',');

            return formatted;
        }

        /// <summary>Título padrão para baú do tesouro comum.</summary>
        public static string CommonChestTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Baú do Tesouro",
                "Baú do Tesouro",
                "Treasure Chest",
                "Coffre au Trésor",
                "Schatztruhe",
                "宝箱",
                "صندوق الكنز");
        }

        /// <summary>Título padrão para Super Baú do Tesouro.</summary>
        public static string SuperChestTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Super Baú do Tesouro",
                "Super Baú do Tesouro",
                "Super Treasure Chest",
                "Super Coffre au Trésor",
                "Super-Schatztruhe",
                "超级宝箱",
                "صندوق الكنز الفائق");
        }

        /// <summary>Título de Super Baú associado ao nome limpo de um inimigo (ou título padrão se vazio).</summary>
        public static string SuperChestNamedTitle(GameLanguage lang, string cleanEnemyName)
        {
            string name = string.IsNullOrWhiteSpace(cleanEnemyName) ? string.Empty : cleanEnemyName.Trim();
            if (name.Length == 0)
                return SuperChestTitle(lang);

            return Pick(
                lang,
                $"Super Baú — {name}",
                $"Super Baú — {name}",
                $"Super Chest — {name}",
                $"Super Coffre — {name}",
                $"Super-Truhe — {name}",
                $"超级宝箱 — {name}",
                $"صندوق فائق — {name}");
        }

        /// <summary>Etiqueta curta de destaque para Super Baú.</summary>
        public static string SuperChestTag(GameLanguage lang)
        {
            return Pick(
                lang,
                "SUPER BAÚ",
                "SUPER BAÚ",
                "SUPER CHEST",
                "SUPER COFFRE",
                "SUPER-TRUHE",
                "超级宝箱",
                "صندوق فائق");
        }

        /// <summary>Etiqueta curta de destaque para baú comum.</summary>
        public static string CommonChestTag(GameLanguage lang)
        {
            return Pick(
                lang,
                "TESOURO",
                "TESOURO",
                "TREASURE",
                "TRÉSOR",
                "SCHATZ",
                "宝藏",
                "كنز");
        }

        /// <summary>Rótulo de origem para recompensa de Mini-Chefe.</summary>
        public static string SourceMiniBoss(GameLanguage lang)
        {
            return Pick(
                lang,
                "Recompensa de Mini-Chefe",
                "Recompensa de Mini-Chefe",
                "Mini-Boss Reward",
                "Récompense de Mini-Boss",
                "Mini-Boss-Belohnung",
                "副首领奖励",
                "مكافأة الزعيم الفرعي");
        }

        /// <summary>Rótulo de origem para recompensa de Chefe.</summary>
        public static string SourceBoss(GameLanguage lang)
        {
            return Pick(
                lang,
                "Recompensa de Chefe",
                "Recompensa de Chefe",
                "Boss Reward",
                "Récompense de Boss",
                "Boss-Belohnung",
                "首领奖励",
                "مكافأة الزعيم");
        }

        /// <summary>Rótulo de origem para recompensa de General.</summary>
        public static string SourceGeneral(GameLanguage lang)
        {
            return Pick(
                lang,
                "Recompensa de General",
                "Recompensa de General",
                "General Reward",
                "Récompense de Général",
                "General-Belohnung",
                "将军奖励",
                "مكافأة القائد");
        }

        /// <summary>Rótulo de origem para baú ancestral/relíquia.</summary>
        public static string SourceRelic(GameLanguage lang)
        {
            return Pick(
                lang,
                "Baú Ancestral",
                "Baú Ancestral",
                "Ancient Chest",
                "Coffre Ancien",
                "Uralte Truhe",
                "远古宝箱",
                "صندوق أثري");
        }

        /// <summary>Rótulo do botão principal de confirmação e fechamento do modal.</summary>
        public static string CollectCta(GameLanguage lang)
        {
            return Pick(
                lang,
                "COLETAR E CONTINUAR",
                "RECOLHER E CONTINUAR",
                "COLLECT AND CONTINUE",
                "RÉCUPÉRER ET CONTINUER",
                "EINSAMMELN & WEITER",
                "领取并继续",
                "جمع ومتابعة");
        }

        /// <summary>Rótulo do botão principal quando existem outros baús aguardando na fila.</summary>
        public static string CollectAndNextCta(GameLanguage lang, int remaining)
        {
            if (remaining <= 0)
                return CollectCta(lang);

            return Pick(
                lang,
                $"COLETAR E VER PRÓXIMO ({remaining})",
                $"RECOLHER E VER SEGUINTE ({remaining})",
                $"COLLECT & VIEW NEXT ({remaining})",
                $"RÉCUPÉRER ET SUIVANT ({remaining})",
                $"EINSAMMELN & NÄCHSTE ({remaining})",
                $"领取并查看下一个 ({remaining})",
                $"جمع وعرض التالي ({remaining})");
        }

        /// <summary>Tooltip do botão de fechar o modal.</summary>
        public static string CloseTooltip(GameLanguage lang)
        {
            return Pick(
                lang,
                "Fechar (Esc)",
                "Fechar (Esc)",
                "Close (Esc)",
                "Fermer (Échap)",
                "Schließen (Esc)",
                "关闭 (Esc)",
                "إغلاق (Esc)");
        }

        /// <summary>Indicador compacto de quantos baús ainda estão na fila após o atual.</summary>
        public static string QueuedCountLabel(GameLanguage lang, int count)
        {
            int safe = count < 0 ? 0 : count;
            string br = safe == 1 ? "+1 baú na fila" : $"+{safe} baús na fila";
            string pt = safe == 1 ? "+1 baú em fila" : $"+{safe} baús em fila";
            string en = safe == 1 ? "+1 chest queued" : $"+{safe} chests queued";
            string fr = safe == 1 ? "+1 coffre en attente" : $"+{safe} coffres en attente";
            string al = safe == 1 ? "+1 Truhe in Warteschlange" : $"+{safe} Truhen in Warteschlange";
            string ch = $"队列中还有 {safe} 个宝箱";
            int arMod100 = safe % 100;
            string ar = safe == 1
                ? "+1 صندوق في الانتظار"
                : (safe == 2
                    ? "+صندوقان في الانتظار"
                    : (arMod100 >= 3 && arMod100 <= 10
                        ? $"+{safe} صناديق في الانتظار"
                        : (arMod100 >= 11 && arMod100 <= 99
                            ? $"+{safe} صندوقًا في الانتظار"
                            : $"+{safe} صندوق في الانتظار")));

            return Pick(lang, br, pt, en, fr, al, ch, ar);
        }

        /// <summary>Subtítulo explicativo exibido em Super Baús.</summary>
        public static string SubtitleSuper(GameLanguage lang)
        {
            return Pick(
                lang,
                "Chance triplicada de itens raros ou superiores, mais bônus de SOB e Pó de Estrela.",
                "Probabilidade triplicada de itens raros ou superiores, mais bónus de SOB e Pó de Estrela.",
                "Tripled chance for rare or higher items, plus bonus SOB and Star Dust.",
                "Chances triplées d'objets rares ou supérieurs, plus un bonus de SOB et Poussière d'Étoile.",
                "Verdreifachte Chance auf seltene oder bessere Gegenstände sowie Bonus-SOB und Sternenstaub.",
                "稀有及以上物品掉落概率提升至3倍，并附带额外SOB与星尘奖励。",
                "فرصة مضاعفة ثلاث مرات للعناصر النادرة أو الأعلى، مع مكافأة إضافية من SOB وغبار النجوم.");
        }

        /// <summary>Subtítulo explicativo exibido em baús comuns.</summary>
        public static string SubtitleCommon(GameLanguage lang)
        {
            return Pick(
                lang,
                "Recompensas enviadas diretamente para a sua mochila.",
                "Recompensas enviadas diretamente para a sua mochila.",
                "Rewards sent directly to your bag.",
                "Récompenses envoyées directement dans votre sac.",
                "Belohnungen wurden direkt in deinen Beutel gesendet.",
                "奖励已直接发放至你的背包。",
                "تم إرسال المكافآت مباشرة إلى حقيبتك.");
        }

        /// <summary>Subtítulo exibido quando um ou mais itens não couberam na mochila.</summary>
        public static string SubtitleOverflow(GameLanguage lang, int count)
        {
            int safe = count < 0 ? 0 : count;
            string br = safe == 1
                ? "1 item não coube na mochila. Veja o aviso abaixo."
                : $"{safe} itens não couberam na mochila. Veja o aviso abaixo.";
            string pt = safe == 1
                ? "1 item não coube na mochila. Veja o aviso abaixo."
                : $"{safe} itens não couberam na mochila. Veja o aviso abaixo.";
            string en = safe == 1
                ? "1 item did not fit in your bag. See the notice below."
                : $"{safe} items did not fit in your bag. See the notice below.";
            string fr = safe == 1
                ? "1 objet n'a pas tenu dans votre sac. Voir l'avertissement ci-dessous."
                : $"{safe} objets n'ont pas tenu dans votre sac. Voir l'avertissement ci-dessous.";
            string al = safe == 1
                ? "1 Gegenstand passte nicht in deinen Beutel. Siehe Hinweis unten."
                : $"{safe} Gegenstände passten nicht in deinen Beutel. Siehe Hinweis unten.";
            string ch = $"有 {safe} 件物品无法放入背包，请查看下方提示。";
            int arMod100 = safe % 100;
            string ar = safe == 1
                ? "لم يتسع عنصر واحد في الحقيبة. راجع التنبيه أدناه."
                : (safe == 2
                    ? "لم يتسع عنصران في الحقيبة. راجع التنبيه أدناه."
                    : (arMod100 >= 3 && arMod100 <= 10
                        ? $"لم تتسع {safe} عناصر في الحقيبة. راجع التنبيه أدناه."
                        : (arMod100 >= 11 && arMod100 <= 99
                            ? $"لم يتسع {safe} عنصرًا في الحقيبة. راجع التنبيه أدناه."
                            : $"لم يتسع {safe} عنصر في الحقيبة. راجع التنبيه أدناه.")));

            return Pick(lang, br, pt, en, fr, al, ch, ar);
        }

        /// <summary>Título do banner de alerta quando a mochila está cheia.</summary>
        public static string OverflowWarningTitle(GameLanguage lang, int count)
        {
            int safe = count < 0 ? 0 : count;
            string br = safe == 1
                ? "Mochila cheia: 1 item não coletado"
                : $"Mochila cheia: {safe} itens não coletados";
            string pt = safe == 1
                ? "Mochila cheia: 1 item não recolhido"
                : $"Mochila cheia: {safe} itens não recolhidos";
            string en = safe == 1
                ? "Bag full: 1 item not collected"
                : $"Bag full: {safe} items not collected";
            string fr = safe == 1
                ? "Sac plein : 1 objet non récupéré"
                : $"Sac plein : {safe} objets non récupérés";
            string al = safe == 1
                ? "Beutel voll: 1 Gegenstand nicht eingesammelt"
                : $"Beutel voll: {safe} Gegenstände nicht eingesammelt";
            string ch = $"背包已满：{safe} 件物品未收取";
            int arMod100 = safe % 100;
            string ar = safe == 1
                ? "الحقيبة ممتلئة: لم يتم جمع عنصر واحد"
                : (safe == 2
                    ? "الحقيبة ممتلئة: لم يتم جمع عنصرين"
                    : (arMod100 >= 3 && arMod100 <= 10
                        ? $"الحقيبة ممتلئة: لم يتم جمع {safe} عناصر"
                        : (arMod100 >= 11 && arMod100 <= 99
                            ? $"الحقيبة ممتلئة: لم يتم جمع {safe} عنصرًا"
                            : $"الحقيبة ممتلئة: لم يتم جمع {safe} عنصر")));

            return Pick(lang, br, pt, en, fr, al, ch, ar);
        }

        /// <summary>Corpo orientativo do banner de alerta quando a mochila está cheia.</summary>
        public static string OverflowWarningBody(GameLanguage lang)
        {
            return Pick(
                lang,
                "Libere espaço na mochila para evitar perder recompensas de novos baús.",
                "Liberte espaço na mochila para evitar perder recompensas de novos baús.",
                "Free up space in your bag to avoid losing rewards from future chests.",
                "Libérez de la place dans votre sac pour éviter de perdre les récompenses des prochains coffres.",
                "Schaffe Platz in deinem Beutel, um keine Belohnungen aus neuen Truhen zu verlieren.",
                "请清理背包空间，以免错过后续宝箱的奖励。",
                "أفرغ مساحة في حقيبتك لتجنب فقدان مكافآت الصناديق الجديدة.");
        }

        /// <summary>Nome universal da moeda Soberano ("SOB") nos 7 idiomas.</summary>
        public static string CurrencySobName(GameLanguage lang)
        {
            return Pick(lang, "SOB", "SOB", "SOB", "SOB", "SOB", "SOB", "SOB");
        }

        /// <summary>Nome localizado da moeda Pó de Estrela.</summary>
        public static string CurrencyDustName(GameLanguage lang)
        {
            return Pick(
                lang,
                "Pó de Estrela",
                "Pó de Estrela",
                "Star Dust",
                "Poussière d'Étoile",
                "Sternenstaub",
                "星尘",
                "غبار النجوم");
        }

        /// <summary>Dica discreta de rodapé confirmando envio para a mochila.</summary>
        public static string FooterHintSentToBag(GameLanguage lang)
        {
            return Pick(
                lang,
                "Enviado para a mochila",
                "Enviado para a mochila",
                "Sent to bag",
                "Envoyé dans le sac",
                "In den Beutel gesendet",
                "已送入背包",
                "تم الإرسال إلى الحقيبة");
        }

        /// <summary>Dica discreta de atalhos de teclado no rodapé do modal.</summary>
        public static string FooterHintKeys(GameLanguage lang)
        {
            return Pick(
                lang,
                "Esc ou Enter para fechar",
                "Esc ou Enter para fechar",
                "Esc or Enter to close",
                "Échap ou Entrée pour fermer",
                "Esc oder Enter zum Schließen",
                "按 Esc 或 Enter 关闭",
                "اضغط Esc أو Enter للإغلاق");
        }

        /// <summary>Contador de recompensas exibidas no baú.</summary>
        public static string ItemsCountLabel(GameLanguage lang, int count)
        {
            int safe = count < 0 ? 0 : count;
            string br = safe == 1 ? "1 recompensa" : $"{safe} recompensas";
            string pt = safe == 1 ? "1 recompensa" : $"{safe} recompensas";
            string en = safe == 1 ? "1 reward" : $"{safe} rewards";
            string fr = safe == 1 ? "1 récompense" : $"{safe} récompenses";
            string al = safe == 1 ? "1 Belohnung" : $"{safe} Belohnungen";
            string ch = $"{safe} 项奖励";
            int arMod100 = safe % 100;
            string ar = safe == 1
                ? "مكافأة واحدة"
                : (safe == 2
                    ? "مكافأتان"
                    : (arMod100 >= 3 && arMod100 <= 10
                        ? $"{safe} مكافآت"
                        : $"{safe} مكافأة"));

            return Pick(lang, br, pt, en, fr, al, ch, ar);
        }

        /// <summary>
        /// Chip amigável de probabilidade da faixa sorteada. Evita rótulos técnicos confusos
        /// como "75% · 3x SUPER" e a tautologia "Loot Comum · Comum" (retorna vazio para
        /// faixas comuns com chance >= 50%).
        /// </summary>
        public static string ChanceChip(GameLanguage lang, double chancePercent, bool isSuper)
        {
            if (double.IsNaN(chancePercent) || double.IsInfinity(chancePercent) || chancePercent <= 0.0)
                return string.Empty;

            if (chancePercent >= 99.95)
            {
                return Pick(
                    lang,
                    "Garantido",
                    "Garantido",
                    "Guaranteed",
                    "Garanti",
                    "Garantiert",
                    "必得",
                    "مضمون");
            }

            if (!isSuper && chancePercent >= 50.0)
                return string.Empty;

            double rounded = Math.Round(chancePercent, 1, MidpointRounding.AwayFromZero);
            string pct = FormatChanceNumber(chancePercent, lang);

            if (isSuper && chancePercent <= 15.05 && Math.Abs(rounded - 6.7) >= 0.001)
            {
                return Pick(
                    lang,
                    $"{pct}% (3x)",
                    $"{pct}% (3x)",
                    $"{pct}% (3x)",
                    $"{pct} % (3x)",
                    $"{pct} % (3x)",
                    $"{pct}% (3倍)",
                    $"{pct}% (3x)");
            }

            return Pick(
                lang,
                $"Chance {pct}%",
                $"Chance {pct}%",
                $"Chance {pct}%",
                $"Chance {pct} %",
                $"Chance {pct} %",
                $"概率 {pct}%",
                $"فرصة {pct}%");
        }

        /// <summary>Nome limpo da faixa de recompensa do baú.</summary>
        public static string BracketLabel(TreasureChestRewardTier bracket, bool isSuper, GameLanguage lang)
        {
            switch (bracket)
            {
                case TreasureChestRewardTier.LegendaryJackpot:
                    return Pick(
                        lang,
                        "Jackpot Lendário",
                        "Jackpot Lendário",
                        "Legendary Jackpot",
                        "Jackpot Légendaire",
                        "Legendärer Jackpot",
                        "传说头奖",
                        "الجائزة الأسطورية");
                case TreasureChestRewardTier.Epic:
                    return Pick(
                        lang,
                        "Tesouro Épico",
                        "Tesouro Épico",
                        "Epic Treasure",
                        "Trésor Épique",
                        "Epischer Schatz",
                        "史诗宝藏",
                        "كنز ملحمي");
                case TreasureChestRewardTier.Rare:
                    return Pick(
                        lang,
                        "Tesouro Raro",
                        "Tesouro Raro",
                        "Rare Treasure",
                        "Trésor Rare",
                        "Seltener Schatz",
                        "稀有宝藏",
                        "كنز نادر");
                case TreasureChestRewardTier.Normal:
                    if (isSuper)
                    {
                        return Pick(
                            lang,
                            "Super Tesouro",
                            "Super Tesouro",
                            "Super Treasure",
                            "Super Trésor",
                            "Superschatz",
                            "超级宝藏",
                            "كنز فائق");
                    }
                    return Pick(
                        lang,
                        "Tesouro Padrão",
                        "Tesouro Padrão",
                        "Standard Treasure",
                        "Trésor Standard",
                        "Standardschatz",
                        "标准宝藏",
                        "كنز قياسي");
                case TreasureChestRewardTier.CommonLoot:
                default:
                    if (isSuper)
                    {
                        return Pick(
                            lang,
                            "Extra Comum",
                            "Extra Comum",
                            "Common Bonus",
                            "Bonus Commun",
                            "Gewöhnlicher Bonus",
                            "普通额外奖励",
                            "مكافأة عادية");
                    }
                    return Pick(
                        lang,
                        "Loot Comum",
                        "Loot Comum",
                        "Common Loot",
                        "Butin Commun",
                        "Gewöhnliche Beute",
                        "普通战利品",
                        "غنائم عادية");
            }
        }

        /// <summary>Nome localizado da raridade do equipamento.</summary>
        public static string RarityName(EquipmentRarityTier rarity, GameLanguage lang)
        {
            switch (rarity)
            {
                case EquipmentRarityTier.Rare:
                    return Pick(lang, "Raro", "Raro", "Rare", "Rare", "Selten", "稀有", "نادر");
                case EquipmentRarityTier.Epic:
                    return Pick(lang, "Épico", "Épico", "Epic", "Épique", "Episch", "史诗", "ملحمي");
                case EquipmentRarityTier.Legendary:
                    return Pick(lang, "Lendário", "Lendário", "Legendary", "Légendaire", "Legendär", "传说", "أسطوري");
                case EquipmentRarityTier.UltraLegendary:
                    return Pick(lang, "Ultralendário", "Ultralendário", "Ultra Legendary", "Ultralégendaire", "Ultralegendär", "超传说", "فائق الأسطورية");
                case EquipmentRarityTier.Unique:
                    return Pick(lang, "Único", "Único", "Unique", "Unique", "Einzigartig", "独特", "فريد");
                case EquipmentRarityTier.BossUnique:
                    return Pick(lang, "Único de Chefe", "Único de Chefe", "Boss Unique", "Unique de Boss", "Boss-Unikat", "首领专属", "فريد للزعيم");
                case EquipmentRarityTier.Normal:
                default:
                    return Pick(lang, "Normal", "Normal", "Normal", "Normal", "Normal", "普通", "عادي");
            }
        }

        /// <summary>Selo curto de Tier e raridade (ex.: "TIER 3 · ÉPICO").</summary>
        public static string TierLabel(int tier, string rarityName, GameLanguage lang)
        {
            string rarity = string.IsNullOrWhiteSpace(rarityName) ? string.Empty : rarityName.Trim();
            string rarityUpper = lang == GameLanguage.CH || lang == GameLanguage.AR
                ? rarity
                : rarity.ToUpperInvariant();

            if (tier <= 0)
                return rarityUpper;

            if (rarityUpper.Length == 0)
            {
                return Pick(
                    lang,
                    $"TIER {tier}",
                    $"TIER {tier}",
                    $"TIER {tier}",
                    $"TIER {tier}",
                    $"TIER {tier}",
                    $"等阶 {tier}",
                    $"الفئة {tier}");
            }

            return Pick(
                lang,
                $"TIER {tier} · {rarityUpper}",
                $"TIER {tier} · {rarityUpper}",
                $"TIER {tier} · {rarityUpper}",
                $"TIER {tier} · {rarityUpper}",
                $"TIER {tier} · {rarityUpper}",
                $"等阶 {tier} · {rarityUpper}",
                $"الفئة {tier} · {rarityUpper}");
        }

        /// <summary>Rótulo de valor de venda em SOB no tooltip/detalhe do item.</summary>
        public static string SellValueLabel(GameLanguage lang, string formattedPrice)
        {
            string price = string.IsNullOrWhiteSpace(formattedPrice) ? "0" : formattedPrice.Trim();
            return Pick(
                lang,
                $"Venda: {price} SOB",
                $"Venda: {price} SOB",
                $"Sell: {price} SOB",
                $"Vente : {price} SOB",
                $"Verkauf: {price} SOB",
                $"售价：{price} SOB",
                $"البيع: {price} SOB");
        }

        /// <summary>Rótulo de peso em kg no tooltip/detalhe do item.</summary>
        public static string WeightLabel(GameLanguage lang, string formattedKg)
        {
            string kg = string.IsNullOrWhiteSpace(formattedKg) ? "0" : formattedKg.Trim();
            return Pick(
                lang,
                $"Peso: {kg} kg",
                $"Peso: {kg} kg",
                $"Weight: {kg} kg",
                $"Poids : {kg} kg",
                $"Gewicht: {kg} kg",
                $"重量：{kg} kg",
                $"الوزن: {kg} kg");
        }

        /// <summary>Cabeçalho da seção de comparação com o equipamento atualmente equipado.</summary>
        public static string EquippedComparisonHeader(GameLanguage lang)
        {
            return Pick(
                lang,
                "Comparação com equipado",
                "Comparação com equipado",
                "Compared to equipped",
                "Comparaison avec équipé",
                "Vergleich mit angelegt",
                "与已装备对比",
                "مقارنة بالمجهز");
        }

        /// <summary>Dica breve para incentivar o hover nos cartões de recompensa.</summary>
        public static string NoEquippedHint(GameLanguage lang)
        {
            return Pick(
                lang,
                "Passe o mouse para ver detalhes",
                "Passe o rato para ver detalhes",
                "Hover for details",
                "Survolez pour les détails",
                "Für Details drüberfahren",
                "悬停查看详情",
                "مرر المؤشر لعرض التفاصيل");
        }

        /// <summary>Mensagem exibida quando o baú não contém itens adicionais além de moedas.</summary>
        public static string EmptyChestMessage(GameLanguage lang)
        {
            return Pick(
                lang,
                "Este baú não continha itens adicionais.",
                "Este baú não continha itens adicionais.",
                "This chest contained no additional items.",
                "Ce coffre ne contenait aucun objet supplémentaire.",
                "Diese Truhe enthielt keine weiteren Gegenstände.",
                "此宝箱没有包含额外物品。",
                "لا يحتوي هذا الصندوق على عناصر إضافية.");
        }

        /// <summary>Nome localizado da categoria canônica de item.</summary>
        public static string CategoryLabel(string categoryKey, GameLanguage lang)
        {
            string key = string.IsNullOrWhiteSpace(categoryKey)
                ? string.Empty
                : categoryKey.Trim().ToLowerInvariant();

            switch (key)
            {
                case "weapon":
                    return Pick(lang, "Arma", "Arma", "Weapon", "Arme", "Waffe", "武器", "سلاح");
                case "armor":
                    return Pick(lang, "Armadura", "Armadura", "Armor", "Armure", "Rüstung", "护甲", "درع");
                case "helmet":
                    return Pick(lang, "Elmo", "Elmo", "Helmet", "Casque", "Helm", "头盔", "خوذة");
                case "boots":
                    return Pick(lang, "Botas", "Botas", "Boots", "Bottes", "Stiefel", "靴子", "حذاء");
                case "gloves":
                    return Pick(lang, "Luvas", "Luvas", "Gloves", "Gants", "Handschuhe", "手套", "قفازات");
                case "pants":
                    return Pick(lang, "Calças", "Calças", "Pants", "Pantalon", "Hose", "护腿", "سروال");
                case "shield":
                    return Pick(lang, "Escudo", "Escudo", "Shield", "Bouclier", "Schild", "盾牌", "ترس");
                case "ring":
                    return Pick(lang, "Anel", "Anel", "Ring", "Anneau", "Ring", "戒指", "خاتم");
                case "necklace":
                    return Pick(lang, "Colar", "Colar", "Necklace", "Collier", "Halskette", "项链", "قلادة");
                case "gem":
                    return Pick(lang, "Gema", "Gema", "Gem", "Gemme", "Edelstein", "宝石", "جوهرة");
                case "consumable":
                    return Pick(lang, "Consumível", "Consumível", "Consumable", "Consommable", "Verbrauchsgut", "消耗品", "مستهلك");
                case "potion":
                    return Pick(lang, "Poção", "Poção", "Potion", "Potion", "Trank", "药水", "جرعة");
                case "food":
                    return Pick(lang, "Comida", "Comida", "Food", "Nourriture", "Nahrung", "食物", "طعام");
                case "ore":
                    return Pick(lang, "Minério", "Minério", "Ore", "Minerai", "Erz", "矿石", "خام");
                case "resource":
                    return Pick(lang, "Recurso", "Recurso", "Resource", "Ressource", "Ressource", "资源", "مورد");
                case "material":
                    return Pick(lang, "Material", "Material", "Material", "Matériau", "Material", "材料", "مادة");
                case "seed":
                    return Pick(lang, "Semente", "Semente", "Seed", "Graine", "Saat", "种子", "بذرة");
                case "crop":
                    return Pick(lang, "Colheita", "Colheita", "Crop", "Récolte", "Ernte", "作物", "محصول");
                case "animal_product":
                    return Pick(lang, "Produto Animal", "Produto Animal", "Animal Product", "Produit Animal", "Tierprodukt", "畜产", "منتج حيواني");
                case "monster_drop":
                    return Pick(lang, "Drop de Monstro", "Drop de Monstro", "Monster Drop", "Butin de Monstre", "Monsterbeute", "怪物掉落", "غنائم وحش");
                case "pet":
                    return Pick(lang, "Pet", "Pet", "Pet", "Familier", "Begleiter", "宠物", "مرافق");
                case "ship_part":
                    return Pick(lang, "Peça de Nave", "Peça de Nave", "Ship Part", "Pièce de Vaisseau", "Schiffsteil", "飞船部件", "قطعة سفينة");
                case "relic":
                    return Pick(lang, "Relíquia", "Relíquia", "Relic", "Relique", "Relikt", "遗物", "أثر");
                case "generic":
                default:
                    return Pick(lang, "Item", "Item", "Item", "Objet", "Gegenstand", "物品", "عنصر");
            }
        }
    }
}
