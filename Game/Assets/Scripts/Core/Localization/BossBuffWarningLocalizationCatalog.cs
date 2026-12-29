using System.Collections.Generic;
using PlanetDiscover.Core.Items;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo dedicado de localização nos 7 idiomas oficiais do Planet Discover
    /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
    /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
    /// <see cref="GameLanguage.AR"/>) para o aviso pré-combate de buffs contra chefes e subchefes.
    /// 100% C# puro em <c>PlanetDiscover.Core</c> (zero referências a Unity e zero emojis/glifos proibidos).
    /// </summary>
    public static class BossBuffWarningLocalizationCatalog
    {
        private static readonly GameLanguage[] SupportedLanguages =
        {
            GameLanguage.BR,
            GameLanguage.PT,
            GameLanguage.EN,
            GameLanguage.FR,
            GameLanguage.AL,
            GameLanguage.CH,
            GameLanguage.AR
        };

        /// <summary>Todos os 7 idiomas suportados oficialmente pelo aviso de buffs de chefe.</summary>
        public static IReadOnlyList<GameLanguage> AllLanguages => SupportedLanguages;

        /// <summary>
        /// True para idiomas cujos glifos (CJK / Árabe) exigem fonte Unicode de fallback no renderizador.
        /// </summary>
        public static bool RequiresUnicodeFallbackFont(GameLanguage lang)
        {
            return lang == GameLanguage.CH || lang == GameLanguage.AR;
        }

        /// <summary>
        /// True para idiomas escritos da direita para a esquerda (Árabe).
        /// As strings permanecem em ordem lógica Unicode, sem inversão manual.
        /// </summary>
        public static bool IsRightToLeft(GameLanguage lang)
        {
            return lang == GameLanguage.AR;
        }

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

        /// <summary>Selo superior de categoria do aviso (chefe final ou subchefe).</summary>
        public static string GetKicker(GameLanguage lang, bool isFinalBoss)
        {
            if (isFinalBoss)
            {
                return Pick(
                    lang,
                    "ALERTA DE CHEFE",
                    "ALERTA DE CHEFE",
                    "BOSS ALERT",
                    "ALERTE DE BOSS",
                    "BOSS-WARNUNG",
                    "首领警报",
                    "تحذير زعيم");
            }

            return Pick(
                lang,
                "AMEAÇA DE SUBCHEFE",
                "AMEAÇA DE SUBCHEFE",
                "SUB-BOSS THREAT",
                "MENACE DE MINI-BOSS",
                "ZWISCHENBOSS-BEDROHUNG",
                "副首领威胁",
                "خطر زعيم فرعي");
        }

        /// <summary>Título principal de impacto do modal de preparação pré-chefe.</summary>
        public static string GetHeadline(GameLanguage lang)
        {
            return Pick(
                lang,
                "PREPARE-SE COM TODOS OS BUFFS",
                "PREPARE-SE COM TODOS OS BUFFS",
                "PREPARE WITH EVERY BUFF",
                "PRÉPAREZ-VOUS AVEC TOUS VOS BUFFS",
                "BEREITE DICH MIT ALLEN BUFFS VOR",
                "开启全部增益迎战强敌",
                "استعد بكافة التعزيزات");
        }

        /// <summary>
        /// Corpo principal do aviso: orienta o jogador a usar o máximo possível de poções de buff
        /// antes de enfrentar chefes, citando o nome do alvo e o nível (quando maior que 0).
        /// </summary>
        public static string GetWarningBody(GameLanguage lang, string bossName, int level, bool isFinalBoss)
        {
            string trimmedName = string.IsNullOrWhiteSpace(bossName) ? string.Empty : bossName.Trim();
            string target = trimmedName.Length > 0
                ? trimmedName
                : (isFinalBoss
                    ? Pick(lang, "o chefe", "o chefe", "the boss", "le boss", "der Boss", "首领", "الزعيم")
                    : Pick(lang, "o subchefe", "o subchefe", "the sub-boss", "le mini-boss", "der Zwischenboss", "副首领", "الزعيم الفرعي"));

            string levelBadge = GetLevelBadge(lang, level);
            string targetWithLevel = level > 0
                ? (lang == GameLanguage.CH ? $"{target}（{levelBadge}）" : $"{target} ({levelBadge})")
                : target;

            return Pick(
                lang,
                $"Você está prestes a enfrentar {targetWithLevel}. Use o máximo possível de poções de buff antes do combate para enfrentar os chefes com poder total.",
                $"Está prestes a enfrentar {targetWithLevel}. Utilize o máximo possível de poções de buff antes da batalha para combater os chefes com força máxima.",
                $"You are about to face {targetWithLevel}. Use as many buff potions as possible before engaging so you fight bosses at peak power.",
                $"Vous allez affronter {targetWithLevel}. Utilisez autant de potions de buff que possible avant le combat pour défier les boss à pleine puissance.",
                $"Vor dir wartet {targetWithLevel}. Nutze so viele Buff-Tränke wie möglich, um gegen Bosse mit voller Stärke zu kämpfen.",
                $"你即将迎战{targetWithLevel}。请尽量使用更多增益药水，以巅峰战力挑战各位首领。",
                $"أنت على وشك مواجهة {targetWithLevel}. استخدم أكبر عدد ممكن من جرعات التعزيز قبل القتال لمواجهة الزعماء بكامل قوتك.");
        }

        /// <summary>Selo curto de nível do chefe (vazio quando level &lt;= 0).</summary>
        public static string GetLevelBadge(GameLanguage lang, int level)
        {
            if (level <= 0)
                return string.Empty;

            return Pick(
                lang,
                $"NV. {level}",
                $"NV. {level}",
                $"LV. {level}",
                $"NIV. {level}",
                $"ST. {level}",
                $"等级 {level}",
                $"مستوى {level}");
        }

        /// <summary>Indicador numérico de quantos buffs estão ativos em relação ao total disponível.</summary>
        public static string GetBuffMeterLabel(GameLanguage lang, int activeCount, int totalCount)
        {
            int safeActive = activeCount < 0 ? 0 : activeCount;
            int safeTotal = totalCount < 0 ? 0 : totalCount;

            return Pick(
                lang,
                $"BUFFS ATIVOS: {safeActive} / {safeTotal}",
                $"BUFFS ATIVOS: {safeActive} / {safeTotal}",
                $"ACTIVE BUFFS: {safeActive} / {safeTotal}",
                $"BUFFS ACTIFS : {safeActive} / {safeTotal}",
                $"AKTIVE BUFFS: {safeActive} / {safeTotal}",
                $"已激活增益：{safeActive} / {safeTotal}",
                $"التعزيزات النشطة: {safeActive} / {safeTotal}");
        }

        /// <summary>Nome localizado de cada categoria canônica de <see cref="PotionBuffCategory"/>.</summary>
        public static string GetCategoryLabel(GameLanguage lang, PotionBuffCategory category)
        {
            switch (category)
            {
                case PotionBuffCategory.OffensivePhysical:
                    return Pick(lang, "Ataque Físico", "Ataque Físico", "Physical Attack", "Attaque Physique", "Physischer Angriff", "物理攻击", "الهجوم الجسدي");
                case PotionBuffCategory.OffensiveMagical:
                    return Pick(lang, "Poder Mágico", "Poder Mágico", "Magic Power", "Puissance Magique", "Magische Kraft", "魔法威力", "القوة السحرية");
                case PotionBuffCategory.DefensiveGuard:
                    return Pick(lang, "Defesa e Barreira", "Defesa e Barreira", "Defense & Guard", "Défense et Barrière", "Abwehr & Schild", "防御与护盾", "الدفاع والحماية");
                case PotionBuffCategory.AgilityHaste:
                    return Pick(lang, "Agilidade e Aceleração", "Agilidade e Aceleração", "Agility & Haste", "Agilité et Hâte", "Agilität & Eile", "敏捷与加速", "الرشاقة والسرعة");
                case PotionBuffCategory.PrecisionCritical:
                    return Pick(lang, "Precisão e Crítico", "Precisão e Crítico", "Precision & Critical", "Précision et Critique", "Präzision & Kritisch", "精准与暴击", "الدقة والضربة الحاسمة");
                case PotionBuffCategory.VitalityRegen:
                    return Pick(lang, "Vitalidade e Regeneração", "Vitalidade e Regeneração", "Vitality & Regen", "Vitalité et Régénération", "Vitalität & Regeneration", "生命与再生", "الحيوية والتجدد");
                case PotionBuffCategory.StatusImmunity:
                    return Pick(lang, "Purificação e Imunidade", "Purificação e Imunidade", "Cleanse & Immunity", "Purification et Immunité", "Läuterung & Immunität", "净化与免疫", "التطهير والمناعة");
                case PotionBuffCategory.ProgressionAndLoot:
                    return Pick(lang, "XP e Saques", "XP e Despojos", "XP & Loot", "EXP et Butin", "EP & Beute", "经验与战利品", "الخبرة والغنائم");
                case PotionBuffCategory.CosmicElixir:
                    return Pick(lang, "Elixir Cósmico", "Elixir Cósmico", "Cosmic Elixir", "Élixir Cosmique", "Kosmisches Elixier", "星宇灵药", "إكسير كوني");
                case PotionBuffCategory.ManaRegen:
                    return Pick(lang, "Regeneração de MP", "Regeneração de MP", "MP Regen", "Régénération de PM", "MP-Regeneration", "魔力再生", "تجدد الطاقة");
                case PotionBuffCategory.None:
                default:
                    return Pick(lang, "Buff Geral", "Buff Geral", "General Buff", "Buff Général", "Allgemeiner Buff", "通用增益", "تعزيز عام");
            }
        }

        /// <summary>Título da seção de poções de buff.</summary>
        public static string GetSectionReadyTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "POÇÕES DE BUFF",
                "POÇÕES DE BUFF",
                "BUFF POTIONS",
                "POTIONS DE BUFF",
                "BUFF-TRÄNKE",
                "增益药水",
                "جرعات التعزيز");
        }

        /// <summary>Título da seção opcional de comidas e bebidas de bônus.</summary>
        public static string GetSectionBonusFoodTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "COMIDAS E BEBIDAS BÔNUS",
                "REFEIÇÕES E BEBIDAS BÓNUS",
                "BONUS FOOD & DRINKS",
                "REPAS ET BOISSONS BONUS",
                "BONUS-SPEISEN & GETRÄNKE",
                "加成食物与饮品",
                "أطعمة ومشروبات إضافية");
        }

        /// <summary>Rótulo de status quando o efeito já está ativo.</summary>
        public static string GetStatusActive(GameLanguage lang)
        {
            return Pick(lang, "ATIVO", "ATIVO", "ACTIVE", "ACTIF", "AKTIV", "已激活", "نشط");
        }

        /// <summary>Rótulo de status quando a poção está pronta na mochila para uso imediato.</summary>
        public static string GetStatusReady(GameLanguage lang)
        {
            return Pick(lang, "PRONTA", "PRONTA", "READY", "PRÊTE", "BEREIT", "可用", "جاهزة");
        }

        /// <summary>Rótulo de status para consumíveis opcionais (comidas e bebidas).</summary>
        public static string GetStatusOptional(GameLanguage lang)
        {
            return Pick(lang, "OPCIONAL", "OPCIONAL", "OPTIONAL", "OPTIONNEL", "OPTIONAL", "可选", "اختياري");
        }

        /// <summary>Rótulo de status quando o jogador não possui nenhuma poção da categoria.</summary>
        public static string GetStatusMissing(GameLanguage lang)
        {
            return Pick(lang, "AUSENTE", "EM FALTA", "MISSING", "ABSENTE", "FEHLT", "缺失", "مفقودة");
        }

        /// <summary>Título exibido quando nenhuma poção de buff está disponível na mochila.</summary>
        public static string GetNoPotionsTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Nenhuma poção de buff na mochila",
                "Nenhuma poção de buff na mochila",
                "No buff potions in your bag",
                "Aucune potion de buff dans votre sac",
                "Keine Buff-Tränke im Beutel",
                "背包中暂无增益药水",
                "لا توجد جرعات تعزيز في حقيبتك");
        }

        /// <summary>
        /// Dica de obtenção quando faltam poções. No Cenário C de Khar-Dûn (<paramref name="isKoorCenarioC"/>),
        /// lembra explicitamente o jogador de comprar poções na Loja do Anão em Cidade do Koor.
        /// </summary>
        public static string GetNoPotionsHint(GameLanguage lang, bool isKoorCenarioC)
        {
            if (isKoorCenarioC)
            {
                return Pick(
                    lang,
                    "Você pode comprar poções de buff na Loja do Anão, na Cidade do Koor, antes de enfrentar o chefe.",
                    "Pode comprar poções de buff na Loja do Anão, na Cidade do Koor, antes de enfrentar o chefe.",
                    "You can buy buff potions from the Dwarf Shop in Koor City before facing the boss.",
                    "Vous pouvez acheter des potions de buff à la Boutique du Nain, dans la Cité de Koor, avant d'affronter le boss.",
                    "Du kannst vor dem Bosskampf Buff-Tränke im Zwergenladen in der Stadt Koor kaufen.",
                    "你可以在迎战首领前，前往科尔城的矮人商店购买增益药水。",
                    "يمكنك شراء جرعات التعزيز من متجر القزم في مدينة كور قبل مواجهة الزعيم.");
            }

            return Pick(
                lang,
                "Compre ou produza poções de buff no comércio local ou na Nave-Mãe e abra o inventário [I] para se preparar.",
                "Compre ou produza poções de buff no comércio local ou na Nave-Mãe e abra o inventário [I] para se preparar.",
                "Buy or craft buff potions from merchants or aboard the Mothership, and check your inventory [I] before engaging.",
                "Achetez ou fabriquez des potions de buff auprès des marchands ou sur le Vaisseau-Mère, puis vérifiez votre inventaire [I].",
                "Kaufe oder braue Buff-Tränke bei Händlern oder auf dem Mutterschiff und prüfe vor dem Kampf dein Inventar [I].",
                "请在商人处或母舰中购买、制作增益药水，并打开背包 [I] 做好战前准备。",
                "اشترِ أو اصنع جرعات التعزيز لدى التجار أو على متن السفينة الأم، وتفقد حقيبتك [I] قبل القتال.");
        }

        /// <summary>Rótulo do botão principal que ativa em lote todas as poções de buff disponíveis.</summary>
        public static string GetUseAllButtonLabel(GameLanguage lang, int count)
        {
            int safe = count < 0 ? 0 : count;
            return Pick(
                lang,
                $"USAR TODOS OS BUFFS ({safe})",
                $"UTILIZAR TODOS OS BUFFS ({safe})",
                $"USE ALL BUFFS ({safe})",
                $"UTILISER TOUS LES BUFFS ({safe})",
                $"ALLE BUFFS NUTZEN ({safe})",
                $"一键使用全部增益 ({safe})",
                $"استخدام كل التعزيزات ({safe})");
        }

        /// <summary>Rótulo exibido quando todos os buffs disponíveis já estão ativos.</summary>
        public static string GetAllBuffsActiveButtonLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "TODOS OS BUFFS ATIVOS",
                "TODOS OS BUFFS ATIVOS",
                "ALL BUFFS ACTIVE",
                "TOUS LES BUFFS ACTIFS",
                "ALLE BUFFS AKTIV",
                "全部增益已激活",
                "جميع التعزيزات نشطة");
        }

        /// <summary>Rótulo do botão para abrir o inventário.</summary>
        public static string GetOpenInventoryButtonLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "INVENTÁRIO [I]",
                "INVENTÁRIO [I]",
                "INVENTORY [I]",
                "INVENTAIRE [I]",
                "INVENTAR [I]",
                "背包 [I]",
                "الحقيبة [I]");
        }

        /// <summary>Rótulo do botão de confirmação para iniciar o confronto.</summary>
        public static string GetProceedButtonLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "ENFRENTAR CHEFE",
                "ENFRENTAR CHEFE",
                "FACE BOSS",
                "AFFRONTER LE BOSS",
                "BOSS BEKÄMPFEN",
                "迎战首领",
                "مواجهة الزعيم");
        }

        /// <summary>Texto da caixa de seleção para suprimir o aviso em futuros confrontos.</summary>
        public static string GetDontShowAgainLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Não mostrar este aviso novamente",
                "Não voltar a mostrar este aviso",
                "Don't show this warning again",
                "Ne plus afficher cet avertissement",
                "Diese Warnung nicht mehr anzeigen",
                "不再显示此提示",
                "عدم إظهار هذا التحذير مرة أخرى");
        }

        /// <summary>Lembrete breve sobre os atalhos rápidos de consumíveis (R / T / G / V / F4).</summary>
        public static string GetQuickSlotsHint(GameLanguage lang)
        {
            return Pick(
                lang,
                "Atalhos rápidos durante a luta: R / T / G / V / F4",
                "Atalhos rápidos em combate: R / T / G / V / F4",
                "Quick slots in combat: R / T / G / V / F4",
                "Raccourcis rapides en combat : R / T / G / V / F4",
                "Schnellzugriff im Kampf: R / T / G / V / F4",
                "战斗快捷栏：R / T / G / V / F4",
                "الاختصارات السريعة أثناء القتال: R / T / G / V / F4");
        }

        /// <summary>Mensagem rápida exibida após consumir várias poções de buff de uma só vez.</summary>
        public static string GetBatchUsedToast(GameLanguage lang, int count)
        {
            int safe = count < 0 ? 0 : count;
            string br = safe == 1 ? "1 poção de buff ativada!" : $"{safe} poções de buff ativadas!";
            string pt = safe == 1 ? "1 poção de buff ativada!" : $"{safe} poções de buff ativadas!";
            string en = safe == 1 ? "1 buff potion activated!" : $"{safe} buff potions activated!";
            string fr = safe == 1 ? "1 potion de buff activée !" : $"{safe} potions de buff activées !";
            string al = safe == 1 ? "1 Buff-Trank aktiviert!" : $"{safe} Buff-Tränke aktiviert!";
            string ch = $"已激活 {safe} 瓶增益药水！";
            string ar = safe == 1
                ? "تم تفعيل جرعة تعزيز واحدة!"
                : (safe == 2 ? "تم تفعيل جرعتي تعزيز!" : $"تم تفعيل {safe} من جرعات التعزيز!");

            return Pick(lang, br, pt, en, fr, al, ch, ar);
        }

        /// <summary>Mensagem rápida exibida após consumir um único item de buff.</summary>
        public static string GetSingleUsedToast(GameLanguage lang, string itemName)
        {
            string safeName = string.IsNullOrWhiteSpace(itemName)
                ? Pick(lang, "Poção", "Poção", "Potion", "Potion", "Trank", "药水", "الجرعة")
                : itemName.Trim();

            return Pick(
                lang,
                $"Buff ativado: {safeName}!",
                $"Buff ativado: {safeName}!",
                $"Buff activated: {safeName}!",
                $"Buff activé : {safeName} !",
                $"Buff aktiviert: {safeName}!",
                $"已激活增益：{safeName}！",
                $"تم تفعيل التعزيز: {safeName}!");
        }

        /// <summary>Etiqueta curta para comida sólida na seção bônus.</summary>
        public static string GetSolidFoodTag(GameLanguage lang)
        {
            return Pick(lang, "COMIDA", "REFEIÇÃO", "FOOD", "REPAS", "SPEISE", "食物", "طعام");
        }

        /// <summary>Etiqueta curta para bebida na seção bônus.</summary>
        public static string GetDrinkTag(GameLanguage lang)
        {
            return Pick(lang, "BEBIDA", "BEBIDA", "DRINK", "BOISSON", "GETRÄNK", "饮品", "مشروب");
        }

        /// <summary>Rótulo acessível do botão de fechar o aviso.</summary>
        public static string GetCloseAriaLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Fechar aviso",
                "Fechar aviso",
                "Close warning",
                "Fermer l'avertissement",
                "Warnung schließen",
                "关闭提示",
                "إغلاق التحذير");
        }
    }
}
