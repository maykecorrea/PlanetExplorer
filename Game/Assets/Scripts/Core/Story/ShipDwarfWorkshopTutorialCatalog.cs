namespace PlanetDiscover.Core.Story
{
    public struct ShipDwarfTutorialStep
    {
        public int Index;
        public string Title;
        public string Body;
        public string HighlightTag;

        public ShipDwarfTutorialStep(int index, string title, string body, string highlightTag)
        {
            Index = index;
            Title = title;
            Body = body;
            HighlightTag = highlightTag;
        }
    }

    /// <summary>
    /// Catálogo puro-Core de localização nos 7 idiomas oficiais do Planet Discover
    /// (BR, PT, EN, FR, AL, CH, AR) para o tutorial da Oficina do Anão (Loja e Forja)
    /// a bordo da Nave-Mãe.
    /// Zero referências a Unity, zero emojis/glifos proibidos e árabe em ordem lógica Unicode.
    /// </summary>
    public static class ShipDwarfWorkshopTutorialCatalog
    {
        public const int StepCount = 4;
        public const string SpeakerName = "GURIM KORR";
        public const string PortraitResourcePath = "Textures/UI/panels/npc_dwarf_blacksmith_portrait";

        public static ShipDwarfTutorialStep GetStep(int index, GameLanguage lang)
        {
            int clamped = ClampStepIndex(index);
            switch (clamped)
            {
                case 0:
                    return new ShipDwarfTutorialStep(
                        0,
                        Pick(
                            lang,
                            "Bem-vindo à Oficina de Gurim Korr",
                            "Bem-vindo à Oficina de Gurim Korr",
                            "Welcome to Gurim Korr's Workshop",
                            "Bienvenue dans l'Atelier de Gurim Korr",
                            "Willkommen in Gurim Korrs Werkstatt",
                            "欢迎来到古林·科尔的工坊",
                            "مرحبًا بك في ورشة غوريم كور"),
                        Pick(
                            lang,
                            "Dentro da Nave-Mãe você tem acesso direto às câmaras de Loja e Forja com 0% de juros. Aproveite para reparar, comprar, vender ou recomprar itens entre expedições.",
                            "Dentro da Nave-Mãe tens acesso direto às câmaras de Loja e Forja com 0% de juros. Aproveita para reparar, comprar, vender ou recomprar itens entre expedições.",
                            "Inside the Mothership you have direct access to both the Shop and Forge chambers with 0% interest. Repair, buy, sell, or buy back gear conveniently between expeditions.",
                            "À bord du Vaisseau-Mère, vous accédez directement aux salles Boutique et Forge à 0 % d'intérêts. Réparez, achetez, vendez ou rachetez votre équipement entre deux expéditions.",
                            "An Bord des Mutterschiffs hast du direkten Zugang zu Laden und Schmiede mit 0% Zinsen. Repariere, kaufe, verkaufe oder kaufe Ausrüstung bequem zwischen Expeditionen zurück.",
                            "在母舰内部，你可以直接进入商店与锻造室，享受零利息交易。在两次远征之间，随时在此维修、购买、出售或回购装备。",
                            "داخل السفينة الأم يمكنك الوصول مباشرة إلى حجرتي المتجر والحدادة بفائدة 0%. أصلح العتاد أو اشتره أو بعه أو استعده بسهولة بين الرحلات."),
                        Pick(
                            lang,
                            "NAVE-MÃE · 0% JUROS",
                            "NAVE-MÃE · 0% JUROS",
                            "MOTHERSHIP · 0% INTEREST",
                            "VAISSEAU-MÈRE · 0 % INTÉRÊTS",
                            "MUTTERSCHIFF · 0% ZINSEN",
                            "母舰 · 零利息",
                            "السفينة الأم · فائدة 0%"));
                case 1:
                    return new ShipDwarfTutorialStep(
                        1,
                        Pick(
                            lang,
                            "Evolução Exclusiva no Anão",
                            "Evolução Exclusiva no Anão",
                            "Upgrades Only at the Dwarf",
                            "Améliorations Uniquement chez le Nain",
                            "Verbesserungen nur beim Zwerg",
                            "仅限矮人铁匠处强化",
                            "الترقية لدى القزم فقط"),
                        Pick(
                            lang,
                            "A evolução de armas e equipamentos não está mais disponível diretamente nas abas Inventário ou Equipamento. Traga seu arsenal aqui para a Forja do Anão sempre que quiser subir de nível!",
                            "A evolução de armas e equipamentos já não está disponível diretamente nos separadores Inventário ou Equipamento. Traz o teu arsenal aqui à Forja do Anão sempre que quiseres subir de nível!",
                            "Weapon and equipment upgrades are no longer available directly in the Inventory or Equipment tabs. Bring your gear here to the Dwarf's Forge whenever you want to level it up!",
                            "L'amélioration d'armes et d'équipements n'est plus disponible directement dans les onglets Inventaire ou Équipement. Apportez votre matériel ici à la Forge du Nain pour le faire progresser !",
                            "Waffen- und Ausrüstungsverbesserungen sind nicht mehr direkt in den Reitern Inventar oder Ausrüstung verfügbar. Bring deine Ausrüstung hierher in die Zwergenschmiede, um sie zu steigern!",
                            "背包和装备栏不再直接提供武器与装备强化功能。想要提升装备等级时，请把装备带到矮人铁匠的锻造室！",
                            "لم تعد ترقية الأسلحة والعتاد متاحة مباشرة في تبويبي الحقيبة أو العتاد. أحضر عتادك إلى حدادة القزم هنا متى أردت رفع مستواه!"),
                        Pick(
                            lang,
                            "EVOLUÇÃO EXCLUSIVA",
                            "EVOLUÇÃO EXCLUSIVA",
                            "FORGE EXCLUSIVE",
                            "FORGE EXCLUSIVE",
                            "NUR IN DER SCHMIEDE",
                            "锻造室专属",
                            "حصري لدى الحدادة"));
                case 2:
                    return new ShipDwarfTutorialStep(
                        2,
                        Pick(
                            lang,
                            "Sem Matéria Orgânica",
                            "Sem Matéria Orgânica",
                            "No Organic Matter Required",
                            "Aucune Matière Organique Requise",
                            "Keine Organische Materie Nötig",
                            "无需有机物材料",
                            "لا حاجة للمادة العضوية"),
                        Pick(
                            lang,
                            "Evoluir armas e equipamentos NÃO exige Matéria Orgânica! A Forja consome apenas Metais, Minerais e Cristal (Pó de Estrela), além de Soberanos (SOB) na bigorna.",
                            "Evoluir armas e equipamentos NÃO exige Matéria Orgânica! A Forja consome apenas Metais, Minerais e Cristal (Pó de Estrela), além de Soberanos (SOB) na bigorna.",
                            "Leveling up weapons and equipment does NOT require Organic Matter! The Forge uses only Metals, Minerals, and Crystal (Star Dust), plus Sovereigns (SOB) at the anvil.",
                            "Faire progresser les armes et équipements ne demande PAS de Matière Organique ! La Forge utilise uniquement des Métaux, des Minéraux et du Cristal (Poussière d'Étoile), ainsi que des Souverains (SOB) sur l'enclume.",
                            "Das Verbessern von Waffen und Ausrüstung benötigt KEINE Organische Materie! Die Schmiede verbraucht nur Metalle, Mineralien und Kristall (Sternenstaub) sowie Souveräne (SOB) am Amboss.",
                            "强化武器和装备不需要任何有机物！锻造仅消耗金属、矿物和水晶（星尘），以及铁砧费用所需的索布（SOB）。",
                            "ترقية الأسلحة والعتاد لا تتطلب أي مادة عضوية! تستهلك الحدادة فقط المعادن والخامات والبلور (غبار النجوم)، بالإضافة إلى عملات سوب على السندان."),
                        Pick(
                            lang,
                            "SEM ORGÂNICOS",
                            "SEM ORGÂNICOS",
                            "NO ORGANICS",
                            "SANS ORGANIQUE",
                            "OHNE ORGANIK",
                            "无需有机物",
                            "دون مواد عضوية"));
                default:
                    return new ShipDwarfTutorialStep(
                        3,
                        Pick(
                            lang,
                            "Fervor, Desmonte e Gemas",
                            "Fervor, Desmonte e Gemas",
                            "Fervor, Dismantle & Gem Sanctuary",
                            "Ferveur, Démontage et Gemmes",
                            "Eifer, Zerlegung & Edelsteine",
                            "热忱、分解与宝石圣殿",
                            "الحماسة والتفكيك وملاذ الجواهر"),
                        Pick(
                            lang,
                            "Cada tentativa falha acumula Fervor, aumentando a chance de sucesso na bigorna. O Desmonte recupera Metais e Minerais, e o Santuário das Gemas cuida dos engastes e fusões. Clique em ? quando quiser rever este tutorial!",
                            "Cada tentativa falhada acumula Fervor, aumentando a hipótese de sucesso na bigorna. O Desmonte recupera Metais e Minerais, e o Santuário das Gemas trata dos engastes e fusões. Clica em ? quando quiseres rever este tutorial!",
                            "Each failed attempt builds Fervor, raising your success chance at the anvil. Dismantle recovers Metals and Minerals, and the Gem Sanctuary handles sockets and fusions. Click ? anytime to replay this tutorial!",
                            "Chaque échec augmente la Ferveur et vos chances de réussite sur l'enclume. Le Démontage récupère des Métaux et des Minéraux, et le Sanctuaire des Gemmes gère sertissages et fusions. Cliquez sur ? à tout moment pour revoir ce tutoriel !",
                            "Jeder Fehlversuch baut Eifer auf und erhöht deine Erfolgschance am Amboss. Die Zerlegung gewinnt Metalle und Mineralien zurück, und das Edelstein-Heiligtum verwaltet Fassungen und Fusionen. Klicke jederzeit auf ?, um dieses Tutorial erneut anzusehen!",
                            "每次强化失败都会积攒热忱，提高铁砧成功率。分解可回收金属与矿物，宝石圣殿负责镶嵌与融合。随时点击 ? 即可重看本教程！",
                            "كل محاولة فاشلة تزيد الحماسة وترفع فرصة النجاح على السندان. يستعيد التفكيك المعادن والخامات، ويدير ملاذ الجواهر الترصيع والدمج. انقر على ? في أي وقت لإعادة عرض هذا الدليل!"),
                        Pick(
                            lang,
                            "FERVOR · DESMONTE · GEMAS",
                            "FERVOR · DESMONTE · GEMAS",
                            "FERVOR · DISMANTLE · GEMS",
                            "FERVEUR · DÉMONTAGE · GEMMES",
                            "EIFER · ZERLEGUNG · EDELSTEINE",
                            "热忱 · 分解 · 宝石",
                            "الحماسة · التفكيك · الجواهر"));
            }
        }

        public static string GetHeaderTitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Oficina de Gurim Korr",
                "Oficina de Gurim Korr",
                "Gurim Korr's Workshop",
                "Atelier de Gurim Korr",
                "Gurim Korrs Werkstatt",
                "古林·科尔的工坊",
                "ورشة غوريم كور");
        }

        public static string GetHeaderSubtitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Nave-Mãe · Loja e Forja · 0% Juros",
                "Nave-Mãe · Loja e Forja · 0% Juros",
                "Mothership · Shop & Forge · 0% Interest",
                "Vaisseau-Mère · Boutique et Forge · 0 % Intérêts",
                "Mutterschiff · Laden & Schmiede · 0% Zinsen",
                "母舰 · 商店与锻造 · 零利息",
                "السفينة الأم · المتجر والحدادة · فائدة 0%");
        }

        public static string GetZeroOrganicBadge(GameLanguage lang)
        {
            return Pick(
                lang,
                "Metal + Cristal · Sem Orgânicos",
                "Metal + Cristal · Sem Orgânicos",
                "Metal + Crystal · No Organics",
                "Métal + Cristal · Sans Organique",
                "Metall + Kristall · Ohne Organik",
                "金属 + 水晶 · 无需有机物",
                "معدن + بلور · دون مواد عضوية");
        }

        public static string GetDwarfOnlyUpgradeHint(GameLanguage lang)
        {
            return Pick(
                lang,
                "Evolução apenas no Anão Ferreiro",
                "Evolução apenas no Anão Ferreiro",
                "Upgrades only at the Dwarf Blacksmith",
                "Amélioration uniquement chez le Forgeron Nain",
                "Verbesserung nur beim Zwergenschmied",
                "仅限矮人铁匠处强化装备",
                "الترقية متاحة لدى الحداد القزم فقط");
        }

        public static string GetStepCounter(GameLanguage lang, int index)
        {
            _ = lang;
            return $"{ClampStepIndex(index) + 1}/{StepCount}";
        }

        public static string GetPrevLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Anterior",
                "Anterior",
                "Previous",
                "Précédent",
                "Zurück",
                "上一步",
                "السابق");
        }

        public static string GetNextLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Próximo",
                "Seguinte",
                "Next",
                "Suivant",
                "Weiter",
                "下一步",
                "التالي");
        }

        public static string GetSkipLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Pular",
                "Saltar",
                "Skip",
                "Passer",
                "Überspringen",
                "跳过",
                "تخطي");
        }

        public static string GetFinishLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Concluir",
                "Concluir",
                "Finish",
                "Terminer",
                "Abschließen",
                "完成",
                "إنهاء");
        }

        public static string GetReplayLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Tutorial",
                "Tutorial",
                "Tutorial",
                "Tutoriel",
                "Tutorial",
                "教程",
                "الدليل");
        }

        private static int ClampStepIndex(int index)
        {
            if (index < 0) return 0;
            if (index >= StepCount) return StepCount - 1;
            return index;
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
                default: return en;
            }
        }
    }
}
