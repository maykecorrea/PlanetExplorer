using System.Collections.Generic;
using PlanetDiscover.Core.Story;

namespace PlanetDiscover.Core
{
    /// <summary>
    /// Catálogo puro-Core de localização nos 7 idiomas oficiais do Planet Discover
    /// (<see cref="GameLanguage.BR"/>, <see cref="GameLanguage.PT"/>, <see cref="GameLanguage.EN"/>,
    /// <see cref="GameLanguage.FR"/>, <see cref="GameLanguage.AL"/>, <see cref="GameLanguage.CH"/>,
    /// <see cref="GameLanguage.AR"/>) para o diálogo emocional de evacuação entre Gurim Korr (O Anão)
    /// e o herói na Cidade do Koor (Cenário C de Khar-Dûn), bem como os textos da faixa de desabamento.
    /// Zero referências a Unity, zero emojis/glifos proibidos e árabe sempre em ordem lógica Unicode.
    /// </summary>
    public static class KoorDwarfEvacuationDialogueCatalog
    {
        public const string DwarfPortraitKey = "npc_koor_dwarf";
        public const string HeroPortraitKey = "hero";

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
                default: return br;
            }
        }

        private static string ResolveHeroName(GameLanguage lang, string heroDisplayName)
        {
            if (!string.IsNullOrWhiteSpace(heroDisplayName))
                return heroDisplayName.Trim();

            return Pick(
                lang,
                "Portador",
                "Portador",
                "Bearer",
                "Porteur",
                "Träger",
                "持有者",
                "الحامل");
        }

        /// <summary>Nome exibido para Gurim Korr (O Anão) no idioma informado.</summary>
        public static string GetDwarfSpeakerName(GameLanguage lang)
        {
            return Pick(
                lang,
                "Gurim Korr — O Anão",
                "Gurim Korr — O Anão",
                "Gurim Korr — The Dwarf",
                "Gurim Korr — Le Nain",
                "Gurim Korr — Der Zwerg",
                "古林·科尔 — 矮人",
                "غوريم كور — القزم");
        }

        /// <summary>
        /// Constrói os 6 turnos alternados (Anão / Herói / Anão / Herói / Anão / Herói) da conversa
        /// de evacuação da Cidade do Koor, com fallback localizado quando <paramref name="heroDisplayName"/> é nulo ou vazio.
        /// </summary>
        public static List<Chapter01DialogueLine> BuildDialogueLines(GameLanguage lang, string heroDisplayName)
        {
            string dwarfSpeaker = GetDwarfSpeakerName(lang);
            string hero = ResolveHeroName(lang, heroDisplayName);

            return new List<Chapter01DialogueLine>(6)
            {
                // Turno 1 — Anão: ofegante, profundamente grato pela escolha de salvar a vila
                new Chapter01DialogueLine
                {
                    Speaker = dwarfSpeaker,
                    PortraitKey = DwarfPortraitKey,
                    VideoCueId = string.Empty,
                    Text = Pick(
                        lang,
                        $"{hero}! Você voltou mesmo por nós... Obrigado, de coração! Quando a montanha rugiu e o teto começou a ceder, achei que ninguém escolheria salvar a mim e ao povo da Cidade do Koor.",
                        $"{hero}! Regressaste mesmo por nós... Obrigado, do fundo do coração! Quando a montanha rugiu e o teto começou a ruir, pensei que ninguém escolheria salvar-nos — nem a mim, nem ao povo da Cidade do Koor.",
                        $"{hero}! You actually came back for us... Thank you, from the bottom of my heart! When the mountain roared and the ceiling started to give way, I thought no one would choose to save me and the people of Koor City.",
                        $"{hero} ! Tu es vraiment revenu pour nous... Merci, du fond du cœur ! Quand la montagne a rugi et que la voûte a commencé à céder, je pensais que personne ne choisirait de nous sauver, moi et le peuple de la Cité de Koor.",
                        $"{hero}! Du bist wirklich für uns zurückgekommen... Danke, von ganzem Herzen! Als der Berg brüllte und die Decke nachgab, dachte ich, niemand würde sich entscheiden, mich und das Volk der Stadt Koor zu retten.",
                        $"{hero}！你真的回来救我们了……谢谢你，发自内心的感谢！山体咆哮、穹顶开始崩塌的时候，我以为不会有人愿意留下来救我和科尔城的百姓。",
                        $"{hero}! لقد عدت من أجلنا حقًا... شكرًا لك من أعماق قلبي! حين زأر الجبل وبدأ السقف ينهار، ظننت أن لا أحد سيختار إنقاذي وإنقاذ شعب مدينة كور.")
                },

                // Turno 2 — Herói: tranquiliza Gurim e pergunta se o povo está seguro
                new Chapter01DialogueLine
                {
                    Speaker = hero,
                    PortraitKey = HeroPortraitKey,
                    VideoCueId = string.Empty,
                    Text = Pick(
                        lang,
                        "Respira, Gurim. Eu nunca ia deixar você nem a vila para trás. Os mineiros e as famílias conseguiram sair em segurança?",
                        "Respira fundo, Gurim. Jamais vos deixaria para trás, nem a ti nem à vila. Os mineiros e as famílias já estão em segurança?",
                        "Breathe, Gurim. I was never going to leave you or the village behind. Did the miners and families make it to safety?",
                        "Respire, Gurim. Je n'aurais jamais abandonné le village ni ton peuple. Les mineurs et les familles sont-ils en sécurité ?",
                        "Atme durch, Gurim. Ich hätte dich und das Dorf niemals im Stich gelassen. Haben es die Bergleute und Familien in Sicherheit geschafft?",
                        "先喘口气，古林。我绝不会丢下你和整座村子。矿工和家人们都安全撤离了吗？",
                        "تنفّس يا غوريم. لم أكن لأتركك أو أترك القرية خلفنا أبدًا. هل وصل عمال المناجم والعائلات إلى برّ الأمان؟")
                },

                // Turno 3 — Anão: confirma evacuação rumo à galeria de refúgio e jura lealdade eterna
                new Chapter01DialogueLine
                {
                    Speaker = dwarfSpeaker,
                    PortraitKey = DwarfPortraitKey,
                    VideoCueId = string.Empty,
                    Text = Pick(
                        lang,
                        "Sim! Porque você derrotou o Colosso e voltou para nos buscar, todos os mineiros e famílias já seguiram para a galeria de refúgio. Escuta bem: Koor tem uma dívida eterna com você — minha forja e minha lealdade são suas para sempre!",
                        "Sim! Como derrotaste o Colosso e voltaste para nos buscar, todos os mineiros e famílias já seguiram para a galeria de refúgio. Ouve bem: Koor tem uma dívida eterna para contigo — a minha forja e a minha lealdade são tuas para sempre!",
                        "Yes! Because you defeated the Colossus and came back for us, every miner and family is already moving toward the refuge gallery. Hear me: Koor owes you an eternal debt — my forge and my loyalty are yours forever!",
                        "Oui ! Parce que tu as vaincu le Colosse et que tu es revenu pour nous, tous les mineurs et leurs familles avancent déjà vers la galerie de refuge. Écoute-moi : Koor a une dette éternelle envers toi — ma forge et ma loyauté t'appartiennent à jamais !",
                        "Ja! Weil du den Koloss bezwungen und zu uns zurückgekehrt bist, sind alle Bergleute und Familien bereits auf dem Weg zur Zufluchtsgalerie. Hör mir zu: Koor schuldet dir ewige Dankbarkeit — meine Schmiede und meine Treue gehören für immer dir!",
                        "是的！正因为你击败了巨像又折返回来救我们，所有矿工和家人都已经撤向避难长廊了。听好了：科尔永远欠你一份天大的人情——我的铁炉与忠诚，此生永远属于你！",
                        "نعم! لأنك هزمت العملاق وعدت إلينا، اتجه جميع عمال المناجم والعائلات بالفعل نحو ممر الملجأ. اسمعني جيدًا: لكور دَين أبدي في عنقك — حدادتي وولائي ملك لك إلى الأبد!")
                },

                // Turno 4 — Herói: lembra que ainda não acabou e urge a saída antes do colapso
                new Chapter01DialogueLine
                {
                    Speaker = hero,
                    PortraitKey = HeroPortraitKey,
                    VideoCueId = string.Empty,
                    Text = Pick(
                        lang,
                        "Guarda essa promessa para quando estivermos vivos lá fora! A caverna inteira está desabando — vamos sair daqui agora!",
                        "Guarda essa promessa para quando estivermos vivos cá fora! A caverna inteira está a ruir — temos de sair daqui já!",
                        "Save that oath until we're breathing outside! This whole cavern is coming down — let's get out before it buries us!",
                        "Garde ce serment pour quand nous serons dehors ! Toute la caverne s'effondre — sortons d'ici avant qu'elle ne nous ensevelisse !",
                        "Bewahr diesen Schwur auf, bis wir lebend draußen sind! Die ganze Höhle bricht zusammen — lass uns hier raus, bevor sie uns begräbt!",
                        "这份誓言留着等我们活着出去再说！整座洞穴都在塌陷——快在它压垮我们之前冲出去！",
                        "احتفظ بهذا العهد حتى نخرج أحياء إلى الخارج! الكهف بأكمله ينهار — لنخرج الآن قبل أن يدفننا!")
                },

                // Turno 5 — Anão: avisa que a saída da frente fechou e manda correr pela entrada original
                new Chapter01DialogueLine
                {
                    Speaker = dwarfSpeaker,
                    PortraitKey = DwarfPortraitKey,
                    VideoCueId = string.Empty,
                    Text = Pick(
                        lang,
                        $"A saída da frente desabou por inteiro! {hero}, corra agora pela entrada original antes que o tempo acabe! Eu sigo pelo túnel de fuga na retaguarda e encontro você lá fora, na sua nave!",
                        $"A saída da frente desabou por completo! {hero}, corre agora pela entrada original antes que o tempo se esgote! Eu protejo a retaguarda pelo túnel de fuga e encontro-te lá fora, junto à tua nave!",
                        $"The front exit collapsed completely! {hero}, sprint back through the original entrance before time runs out! I'll guard the rear through the escape tunnel and meet you outside at your ship!",
                        $"La sortie avant s'est totalement effondrée ! {hero}, fonce par l'entrée d'origine avant la fin du temps imparti ! Je ferme la marche par le tunnel de secours et je te retrouve dehors, près de ton vaisseau !",
                        $"Der vordere Ausgang ist völlig eingestürzt! {hero}, lauf sofort durch den ursprünglichen Eingang zurück, bevor die Zeit abläuft! Ich sichere die Nachhut durch den Fluchttunnel und treffe dich draußen an deinem Schiff!",
                        $"前方的出口已经彻底塌毁！{hero}，趁时间耗尽前立刻冲回最初的入口！我从逃生密道断后，我们就在外面、在你的飞船旁汇合！",
                        $"لقد انهار المخرج الأمامي بالكامل! يا {hero}، اركض فورًا عبر المدخل الأصلي قبل نفاد الوقت! سأحمي المؤخرة عبر نفق النجاة وألقاك في الخارج عند سفينتك!")
                },

                // Turno 6 — Herói: despedida curta e heroica
                new Chapter01DialogueLine
                {
                    Speaker = hero,
                    PortraitKey = HeroPortraitKey,
                    VideoCueId = string.Empty,
                    Text = Pick(
                        lang,
                        "Combinado! A gente se vê lá fora, Gurim!",
                        "Combinado! Vemo-nos cá fora, Gurim!",
                        "Count on it! See you on the outside, Gurim!",
                        "Compte sur moi ! À tout de suite dehors, Gurim !",
                        "Abgemacht! Wir sehen uns draußen, Gurim!",
                        "说定了！外面见，古林！",
                        "اتفقنا! أراك في الخارج يا غوريم!")
                }
            };
        }

        /// <summary>Selo curto exibido na faixa de desabamento enquanto o tempo está pausado no diálogo.</summary>
        public static string GetPausedBadgeLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "TEMPO PAUSADO",
                "TEMPO EM PAUSA",
                "TIME PAUSED",
                "TEMPS EN PAUSE",
                "ZEIT PAUSIERT",
                "倒计时已暂停",
                "الوقت متوقف مؤقتًا");
        }

        /// <summary>Subtítulo da faixa de desabamento enquanto o jogador conversa com Gurim Korr.</summary>
        public static string GetPausedBannerSubtitle(GameLanguage lang)
        {
            return Pick(
                lang,
                "Conversando com Gurim Korr — o tempo será retomado ao terminar.",
                "A falar com Gurim Korr — o tempo será retomado ao terminar.",
                "Speaking with Gurim Korr — the countdown resumes when you finish.",
                "Entretien avec Gurim Korr — le compte à rebours reprendra à la fin.",
                "Gespräch mit Gurim Korr — der Countdown läuft danach weiter.",
                "正在与古林·科尔对话——结束后将继续倒计时。",
                "جارٍ التحدث مع غوريم كور — سيُستأنف العد التنازلي عند الانتهاء.");
        }

        /// <summary>Kicker de alerta exibido na faixa superior durante a fuga da caverna.</summary>
        public static string GetEvacuationAlertKicker(GameLanguage lang)
        {
            return Pick(
                lang,
                "ALERTA DE DESABAMENTO",
                "ALERTA DE DERROCADA",
                "COLLAPSE ALERT",
                "ALERTE D'EFFONDREMENT",
                "EINSTURZWARNUNG",
                "塌陷警报",
                "تحذير من الانهيار");
        }

        /// <summary>Título principal da faixa superior com o cronômetro formatado e o estado de pausa.</summary>
        public static string GetEvacuationBannerTitle(GameLanguage lang, string formattedTimer, bool paused)
        {
            string timer = string.IsNullOrWhiteSpace(formattedTimer) ? "00:00" : formattedTimer.Trim();

            if (paused)
            {
                return Pick(
                    lang,
                    $"DESABAMENTO PAUSADO: {timer}",
                    $"DERROCADA EM PAUSA: {timer}",
                    $"COLLAPSE PAUSED: {timer}",
                    $"EFFONDREMENT EN PAUSE : {timer}",
                    $"EINSTURZ PAUSIERT: {timer}",
                    $"塌陷已暂停：{timer}",
                    $"الانهيار متوقف مؤقتًا: {timer}");
            }

            return Pick(
                lang,
                $"DESABAMENTO! SAIA DA CAVERNA: {timer}",
                $"DERROCADA! SAI DA CAVERNA: {timer}",
                $"COLLAPSE! LEAVE THE CAVERN: {timer}",
                $"EFFONDREMENT ! QUITTEZ LA CAVERNE : {timer}",
                $"EINSTURZ! VERLASS DIE HÖHLE: {timer}",
                $"洞穴塌陷！快撤离：{timer}",
                $"انهيار! اخرج من الكهف: {timer}");
        }

        /// <summary>Subtítulo de orientação da faixa superior (falar com o Anão ou correr pela entrada original).</summary>
        public static string GetEvacuationRunSubtitle(GameLanguage lang, bool awaitingDwarfTalk)
        {
            if (awaitingDwarfTalk)
            {
                return Pick(
                    lang,
                    "CORRA ATÉ A VILA DE KOOR E FALE COM O ANÃO — DEPOIS SAIA PELA ENTRADA!",
                    "CORRE ATÉ À VILA DE KOOR E FALA COM O ANÃO — DEPOIS SAI PELA ENTRADA!",
                    "RUN TO KOOR VILLAGE AND SPEAK WITH THE DWARF — THEN EXIT THROUGH THE ENTRANCE!",
                    "COUREZ AU VILLAGE DE KOOR PARLER AU NAIN — PUIS SORTEZ PAR L'ENTRÉE !",
                    "LAUF ZUM DORF KOOR UND SPRICH MIT DEM ZWERG — DANN DURCH DEN EINGANG RAUS!",
                    "赶往科尔村与矮人交谈——随后从原入口撤离！",
                    "اركض إلى قرية كور وتحدث مع القزم — ثم اخرج من المدخل الأصلي!");
            }

            return Pick(
                lang,
                "VOLTE PELO CAMINHO ORIGINAL (ENTRADA DA CAVERNA) — SIGA O MINIMAPA!",
                "REGRESSA PELO CAMINHO ORIGINAL (ENTRADA DA CAVERNA) — SEGUE O MINIMAPA!",
                "RETURN THROUGH THE ORIGINAL ENTRANCE — FOLLOW THE MINIMAP!",
                "REBROUSSEZ CHEMIN PAR L'ENTRÉE D'ORIGINE — SUIVEZ LA MINICARTE !",
                "LAUF DURCH DEN URSPRÜNGLICHEN EINGANG ZURÜCK — FOLGE DER MINIKARTE!",
                "沿原路返回洞穴入口——跟随小地图指引！",
                "عُد عبر المدخل الأصلي للكهف — اتبع الخريطة المصغرة!");
        }

        /// <summary>Aviso curto exibido imediatamente após encerrar o diálogo com Gurim Korr.</summary>
        public static string GetAfterTalkToast(GameLanguage lang)
        {
            return Pick(
                lang,
                "Evacuação iniciada! Corra pela entrada original da caverna antes que o tempo acabe!",
                "Evacuação iniciada! Corre pela entrada original da caverna antes que o tempo se esgote!",
                "Evacuation underway! Sprint back through the original cavern entrance before time runs out!",
                "Évacuation lancée ! Foncez vers l'entrée d'origine de la caverne avant la fin du temps !",
                "Evakuierung gestartet! Lauf durch den ursprünglichen Höhleneingang, bevor die Zeit abläuft!",
                "撤离开始！趁时间耗尽前立刻冲向洞穴原入口！",
                "بدأ الإخلاء! اركض نحو المدخل الأصلي للكهف قبل نفاد الوقت!");
        }

        /// <summary>Rótulo localizado do prompt de interação do Anão durante a evacuação.</summary>
        public static string GetDwarfInteractPromptLabel(GameLanguage lang)
        {
            return Pick(
                lang,
                "O Anão — EVACUAR A VILA DE KOOR AGORA!",
                "O Anão — EVACUAR A VILA DE KOOR JÁ!",
                "The Dwarf — EVACUATE KOOR VILLAGE NOW!",
                "Le Nain — ÉVACUER LE VILLAGE DE KOOR MAINTENANT !",
                "Der Zwerg — DORF KOOR SOFORT EVAKUIEREN!",
                "矮人 — 立即撤离科尔村！",
                "القزم — أخلِ قرية كور الآن!");
        }
    }
}
