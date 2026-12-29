namespace PlanetDiscover.Core.Story
{
    public enum KoorDwarfShopTutorialTarget
    {
        FirstItemOrBuy = 0,
        SellMedallion = 1,
        SellJunkButton = 2,
        BalanceAndAffinity = 3
    }

    public readonly struct KoorDwarfShopTutorialStepInfo
    {
        public readonly int StepIndex;
        public readonly KoorDwarfShopTutorialTarget Target;
        public readonly string AudioId;
        public readonly string Title;
        public readonly string Body;
        public readonly string ActionTip;
        public readonly string SpokenLine;

        public KoorDwarfShopTutorialStepInfo(
            int stepIndex,
            KoorDwarfShopTutorialTarget target,
            string audioId,
            string title,
            string body,
            string actionTip,
            string spokenLine)
        {
            StepIndex = stepIndex;
            Target = target;
            AudioId = audioId;
            Title = title;
            Body = body;
            ActionTip = actionTip;
            SpokenLine = spokenLine;
        }
    }

    /// <summary>
    /// Catálogo puro-Core de localização nos 7 idiomas oficiais do Planet Discover
    /// (BR, PT, EN, FR, AL, CH, AR) para o tutorial guiado da loja do anão mercador
    /// Gurim Korr na Cidade do Koor.
    /// Zero referências a Unity, zero emojis/glifos proibidos e árabe em ordem lógica Unicode.
    /// </summary>
    public static class KoorDwarfShopTutorialCatalog
    {
        public const int StepCount = 4;
        public const string VoiceCharacterId = "merchant";
        public const string SpeakerName = "GURIM KORR";
        public const string PortraitResourcePath = "Textures/UI/panels/npc_dwarf_blacksmith_portrait";
        public const string ReplayIconResourcePath = "Textures/UI/Tutorial/icon_tut_audio_replay";

        public static KoorDwarfShopTutorialStepInfo GetStep(int stepIndex, GameLanguage lang)
        {
            int clamped = ClampStepIndex(stepIndex);
            switch (clamped)
            {
                case 0:
                    return new KoorDwarfShopTutorialStepInfo(
                        0,
                        KoorDwarfShopTutorialTarget.FirstItemOrBuy,
                        "vo_koor_shop_tut_01_buy",
                        Pick(
                            lang,
                            "Inspecionar & Comprar",
                            "Inspecionar e Comprar",
                            "Inspect & Buy",
                            "Inspecter et Acheter",
                            "Prüfen & Kaufen",
                            "查看与购买",
                            "الفحص والشراء"),
                        Pick(
                            lang,
                            "Clique no item destacado para ver os atributos à direita ou compre direto aqui.",
                            "Clica no item destacado para veres os atributos à direita ou compra direto aqui.",
                            "Click the highlighted item to inspect its stats or buy it directly here.",
                            "Cliquez sur l'objet en surbrillance pour voir ses stats à droite ou l'acheter ici.",
                            "Klicke auf den markierten Gegenstand, um seine Werte zu prüfen oder ihn direkt zu kaufen.",
                            "点击高亮物品在右侧查看属性，或直接在此购买。",
                            "انقر على العنصر المظلل لفحص خصائصه على اليمين أو شرائه مباشرة هنا."),
                        Pick(
                            lang,
                            "> PRATIQUE: Clique no item ou em COMPRAR",
                            "> PRATICA: Clica no item ou em COMPRAR",
                            "> TRY IT: Click the item or BUY",
                            "> ESSAYEZ : Cliquez sur l'objet ou ACHETER",
                            "> PROBIERE ES: Klicke auf den Gegenstand oder KAUFEN",
                            "> 试试看：点击物品或“购买”",
                            "> جرب: انقر على العنصر أو شراء"),
                        Pick(
                            lang,
                            "Ah, chega mais, forasteiro! Clica nesse item brilhando pra conferir os atributos ali à direita, ou já leva direto pra mochila!",
                            "Ah, chega mais, forasteiro! Clica nesse item a brilhar para veres os atributos à direita, ou leva-o já para a mochila!",
                            "Ha, step right up, traveler! Click that glowing item to check its stats on the right, or snag it straight into your pack!",
                            "Ha, approche, voyageur ! Clique sur cet objet qui brille pour voir ses attributs à droite, ou mets-le vite dans ton sac !",
                            "Ha, tritt näher, Reisender! Klicke auf das leuchtende Stück, um seine Werte rechts zu prüfen, oder pack es dir direkt ein!",
                            "哈哈，过来吧，旅人！点一下那件发光的货色，去右边看看属性，或者直接收进背包！",
                            "هاه، اقترب أيها المسافر! انقر على هذه القطعة المتوهجة لترى خصائصها على اليمين، أو خذها مباشرة إلى حقيبتك!"));
                case 1:
                    return new KoorDwarfShopTutorialStepInfo(
                        1,
                        KoorDwarfShopTutorialTarget.SellMedallion,
                        "vo_koor_shop_tut_02_sell",
                        Pick(
                            lang,
                            "Trocar para Vender",
                            "Mudar para Vender",
                            "Switch to Sell",
                            "Passer en Vente",
                            "Zu Verkaufen wechseln",
                            "切换到出售",
                            "التبديل إلى البيع"),
                        Pick(
                            lang,
                            "Converta equipamentos sobrando e espólios da mochila em SOB.",
                            "Converte equipamentos sobrantes e espólios da mochila em SOB.",
                            "Turn spare gear and loot from your backpack into SOB.",
                            "Convertissez votre équipement en trop et votre butin en SOB.",
                            "Verwandle überzählige Ausrüstung und Beute aus dem Rucksack in SOB.",
                            "将背包里多余的装备和战利品兑换成索布。",
                            "حوّل العتاد الفائض والغنائم من حقيبتك إلى عملات سوب."),
                        Pick(
                            lang,
                            "> PRATIQUE: Clique em VENDER (ou aperte E)",
                            "> PRATICA: Clica em VENDER (ou prime E)",
                            "> TRY IT: Click SELL (or press E)",
                            "> ESSAYEZ : Cliquez sur VENDRE (ou appuyez sur E)",
                            "> PROBIERE ES: Klicke auf VERKAUFEN (oder drücke E)",
                            "> 试试看：点击“出售”（或按 E 键）",
                            "> جرب: انقر على بيع (أو اضغط E)"),
                        Pick(
                            lang,
                            "Mochila pesada de espólio? Clica ali em Vender, ou aperta E, e transforma o que sobrou em bons Soberanos!",
                            "Mochila pesada de espólio? Clica ali em Vender, ou prime E, e transforma o que sobra em bons Soberanos!",
                            "Pack weighed down with loot? Hit Sell over there, or press E, and turn that spare gear into gleaming Sovereigns!",
                            "Le sac plein de butin ? Clique sur Vendre là-bas, ou appuie sur E, et change ce surplus en bons Souverains !",
                            "Rucksack voller Beute? Klick drüben auf Verkaufen, oder drück E, und mach den Rest zu blanken Souveränen!",
                            "背包被战利品压沉了吧？点那边的出售，或者按 E，把多余装备换成亮晶晶的索布！",
                            "حقيبتك مثقلة بالغنائم؟ اضغط على بيع هناك، أو اضغط E، وحوّل العتاد الفائض إلى عملات سوب لامعة!"));
                case 2:
                    return new KoorDwarfShopTutorialStepInfo(
                        2,
                        KoorDwarfShopTutorialTarget.SellJunkButton,
                        "vo_koor_shop_tut_03_junk",
                        Pick(
                            lang,
                            "Vender Sucata em 1 Clique",
                            "Vender Sucata num Clique",
                            "Sell Junk in 1 Click",
                            "Vendre la Ferraille en 1 Clic",
                            "Plunder mit 1 Klick verkaufen",
                            "一键出售杂物",
                            "بيع الخردة بنقرة واحدة"),
                        Pick(
                            lang,
                            "Limpe todos os itens descartáveis de uma vez para manter a mochila leve.",
                            "Limpa todos os itens descartáveis de uma vez para manteres a mochila leve.",
                            "Clear all disposable junk at once to keep your backpack light.",
                            "Débarrassez-vous de toute la ferraille d'un coup pour alléger votre sac.",
                            "Räume allen entbehrlichen Plunder auf einmal weg, damit dein Rucksack leicht bleibt.",
                            "一次性清空所有无用杂物，让背包保持轻便。",
                            "تخلّص من جميع الأغراض غير المفيدة دفعة واحدة لإبقاء حقيبتك خفيفة."),
                        Pick(
                            lang,
                            "> PRATIQUE: Clique em VENDER SUCATA",
                            "> PRATICA: Clica em VENDER SUCATA",
                            "> TRY IT: Click SELL JUNK",
                            "> ESSAYEZ : Cliquez sur VENDRE LA FERRAILLE",
                            "> PROBIERE ES: Klicke auf PLUNDER VERKAUFEN",
                            "> 试试看：点击“出售杂物”",
                            "> جرب: انقر على بيع الخردة"),
                        Pick(
                            lang,
                            "Sem paciência pra vender bugiganga uma por uma? Aperta Vender Sucata e limpa tudo num golpe só, rápido como martelo na bigorna!",
                            "Sem paciência para vender bugiganga uma a uma? Carrega em Vender Sucata e limpa tudo num golpe só, rápido como martelo na bigorna!",
                            "No patience for peddling scraps one by one? Hit Sell Junk and clear it all in one swing, quick as a hammer on the anvil!",
                            "Pas envie de brader ta ferraille pièce par pièce ? Clique sur Vendre la ferraille et balaie tout d'un coup, aussi sec qu'un marteau sur l'enclume !",
                            "Keine Geduld, jeden Fetzen einzeln loszuwerden? Klick auf Plunder verkaufen und feg alles auf einen Schlag weg, wie der Hammer auf dem Amboss!",
                            "没耐性一件件卖破烂？点一下出售杂物，一锤子清光，跟打铁一样痛快！",
                            "لا صبر لديك لبيع الخردة قطعة بقطعة؟ انقر على بيع الخردة ونظّف كل شيء بضربة واحدة، أسرع من المطرقة على السندان!"));
                default:
                    return new KoorDwarfShopTutorialStepInfo(
                        3,
                        KoorDwarfShopTutorialTarget.BalanceAndAffinity,
                        "vo_koor_shop_tut_04_affinity",
                        Pick(
                            lang,
                            "Saldo & Afinidade",
                            "Saldo e Afinidade",
                            "Balance & Affinity",
                            "Solde et Affinité",
                            "Guthaben & Zuneigung",
                            "余额与好感度",
                            "الرصيد والألفة"),
                        Pick(
                            lang,
                            "Cada negócio sobe sua Afinidade com Gurim Korr e libera descontos permanentes.",
                            "Cada negócio aumenta a tua Afinidade com Gurim Korr e liberta descontos permanentes.",
                            "Every trade raises your Affinity with Gurim Korr for permanent discounts.",
                            "Chaque échange augmente votre Affinité avec Gurim Korr pour des remises permanentes.",
                            "Jeder Handel steigert deine Zuneigung zu Gurim Korr und schaltet dauerhafte Rabatte frei.",
                            "每次交易都会提升你与古林·科尔的好感度，解锁永久折扣。",
                            "كل صفقة ترفع ألفتك مع غوريم كور وتفتح لك خصومات دائمة."),
                        Pick(
                            lang,
                            "> Tudo pronto! Equipe-se para o Colosso Subterrâneo.",
                            "> Tudo pronto! Equipa-te para o Colosso Subterrâneo.",
                            "> All set! Gear up for the Subterranean Colossus.",
                            "> Tout est prêt ! Équipez-vous pour le Colosse Souterrain.",
                            "> Alles bereit! Rüste dich für den Unterirdischen Koloss.",
                            "> 一切就绪！为地下巨像做好装备吧。",
                            "> كل شيء جاهز! تسلّح لمواجهة العملاق الجوفي."),
                        Pick(
                            lang,
                            "Cada troca aqui aumenta sua afinidade com o velho Gurim Korr e garante descontos pra vida toda! Agora se equipa bem pro Colosso Subterrâneo!",
                            "Cada negócio aqui aumenta a tua afinidade com o velho Gurim Korr e garante descontos para a vida toda! Agora equipa-te bem para o Colosso Subterrâneo!",
                            "Every deal raises your standing with old Gurim Korr and earns discounts for life! Now gear up proper for that Subterranean Colossus!",
                            "Chaque affaire renforce ton lien avec le vieux Gurim Korr et t'offre des remises à vie ! Maintenant, équipe-toi bien pour le Colosse Souterrain !",
                            "Jedes Geschäft stärkt dein Ansehen beim alten Gurim Korr und bringt dir Rabatte fürs Leben! Jetzt rüste dich ordentlich für den Unterirdischen Koloss!",
                            "每笔买卖都会提升你跟老古林·科尔的交情，享受一辈子的折扣！快挑好装备去对付地下巨像吧！",
                            "كل صفقة هنا تعزز مكانتك لدى العجوز غوريم كور وتمنحك خصومات مدى الحياة! والآن تجهّز جيدًا لمواجهة العملاق الجوفي!"));
            }
        }

        public static string GetAudioId(int stepIndex)
        {
            int clamped = ClampStepIndex(stepIndex);
            switch (clamped)
            {
                case 0: return "vo_koor_shop_tut_01_buy";
                case 1: return "vo_koor_shop_tut_02_sell";
                case 2: return "vo_koor_shop_tut_03_junk";
                default: return "vo_koor_shop_tut_04_affinity";
            }
        }

        public static string GetKicker(GameLanguage lang)
        {
            return Pick(
                lang,
                "GUIA DA LOJA",
                "GUIA DA LOJA",
                "SHOP GUIDE",
                "GUIDE DE LA BOUTIQUE",
                "LADENFÜHRER",
                "商店指南",
                "دليل المتجر");
        }

        public static string GetSpeakerRole(GameLanguage lang)
        {
            return Pick(
                lang,
                "Anão Mercador",
                "Anão Mercador",
                "Dwarf Merchant",
                "Marchand Nain",
                "Zwergenhändler",
                "矮人商人",
                "تاجر قزم");
        }

        public static string GetReplayTooltip(GameLanguage lang)
        {
            return Pick(
                lang,
                "Clique para ouvir Gurim Korr novamente",
                "Clique para ouvir Gurim Korr novamente",
                "Click to hear Gurim Korr again",
                "Cliquez pour réécouter Gurim Korr",
                "Klicken, um Gurim Korr erneut zu hören",
                "点击重听古林·科尔的语音",
                "انقر لإعادة سماع غوريم كور");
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

        public static string GetBackLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "Voltar",
                "Voltar",
                "Back",
                "Retour",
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

        public static string GetStartLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "COMEÇAR!",
                "COMEÇAR!",
                "LET'S SHOP!",
                "C'EST PARTI !",
                "LOS GEHT'S!",
                "开始吧！",
                "لنبدأ!");
        }

        public static string GetLanguageSuffix(GameLanguage lang)
        {
            switch (lang)
            {
                case GameLanguage.BR: return "_br";
                case GameLanguage.PT: return "_pt";
                case GameLanguage.EN: return "_en";
                case GameLanguage.FR: return "_fr";
                case GameLanguage.AL: return "_al";
                case GameLanguage.CH: return "_ch";
                case GameLanguage.AR: return "_ar";
                default: return "_en";
            }
        }

        private static int ClampStepIndex(int stepIndex)
        {
            if (stepIndex < 0) return 0;
            if (stepIndex >= StepCount) return StepCount - 1;
            return stepIndex;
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
