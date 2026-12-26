using System;

namespace PlanetDiscover.Core.Story
{
    public enum AnuAiGuideExpression
    {
        Idle = 0,
        Tactical = 1,
        Proud = 2
    }

    public enum AnuAiCompanionTutorialId
    {
        Gameplay = 0,
        GlobalChat = 1,
        LevelUpPoints = 2,
        PartnerAi = 3
    }

    public enum SpaceFlightTutorialTriggerKind
    {
        None = 0,
        Flight6Dof = 1,
        FreeCursor = 2,
        Propulsion = 3,
        Arsenal = 4,
        Navigation = 5,
        FleetDock = 6
    }

    public readonly struct SpaceFlightTutorialStepCopy
    {
        public readonly int Index;
        public readonly string AudioId;
        public readonly AnuAiGuideExpression Expression;
        public readonly SpaceFlightTutorialTriggerKind TriggerKind;
        public readonly string KeyBadge;
        public readonly string Title;
        public readonly string SpokenLine;
        public readonly string PracticeHint;
        public readonly string CompletePraise;
        public readonly string IllustrationResourcePath;
        public readonly string IconResourcePath;

        public SpaceFlightTutorialStepCopy(
            int index,
            string audioId,
            AnuAiGuideExpression expression,
            SpaceFlightTutorialTriggerKind triggerKind,
            string keyBadge,
            string title,
            string spokenLine,
            string practiceHint,
            string completePraise,
            string illustrationResourcePath,
            string iconResourcePath)
        {
            Index = index;
            AudioId = audioId;
            Expression = expression;
            TriggerKind = triggerKind;
            KeyBadge = keyBadge;
            Title = title;
            SpokenLine = spokenLine;
            PracticeHint = practiceHint;
            CompletePraise = completePraise;
            IllustrationResourcePath = illustrationResourcePath;
            IconResourcePath = iconResourcePath;
        }
    }

    public readonly struct SpaceFlightTutorialUiText
    {
        public readonly string HeaderKicker;
        public readonly string HeaderTitle;
        public readonly string StepWord;
        public readonly string PrevLabel;
        public readonly string NextLabel;
        public readonly string SkipLabel;
        public readonly string LaunchLabel;
        public readonly string OpenSettingsLabel;
        public readonly string ManualToggleShow;
        public readonly string ManualToggleHide;
        public readonly string ManeuverPendingLabel;
        public readonly string ManeuverDoneLabel;
        public readonly string SensHeader;
        public readonly string PresetSmooth;
        public readonly string PresetDefault;
        public readonly string PresetAgile;
        public readonly string PresetFighter;
        public readonly string VoiceHint;
        public readonly string Card1Title;
        public readonly string Card1Body;
        public readonly string Card2Title;
        public readonly string Card2Body;
        public readonly string Card3Title;
        public readonly string Card3Body;
        public readonly string Card4Title;
        public readonly string Card4Body;

        public SpaceFlightTutorialUiText(
            string headerKicker,
            string headerTitle,
            string stepWord,
            string prevLabel,
            string nextLabel,
            string skipLabel,
            string launchLabel,
            string openSettingsLabel,
            string manualToggleShow,
            string manualToggleHide,
            string maneuverPendingLabel,
            string maneuverDoneLabel,
            string sensHeader,
            string presetSmooth,
            string presetDefault,
            string presetAgile,
            string presetFighter,
            string voiceHint,
            string card1Title,
            string card1Body,
            string card2Title,
            string card2Body,
            string card3Title,
            string card3Body,
            string card4Title,
            string card4Body)
        {
            HeaderKicker = headerKicker;
            HeaderTitle = headerTitle;
            StepWord = stepWord;
            PrevLabel = prevLabel;
            NextLabel = nextLabel;
            SkipLabel = skipLabel;
            LaunchLabel = launchLabel;
            OpenSettingsLabel = openSettingsLabel;
            ManualToggleShow = manualToggleShow;
            ManualToggleHide = manualToggleHide;
            ManeuverPendingLabel = maneuverPendingLabel;
            ManeuverDoneLabel = maneuverDoneLabel;
            SensHeader = sensHeader;
            PresetSmooth = presetSmooth;
            PresetDefault = presetDefault;
            PresetAgile = presetAgile;
            PresetFighter = presetFighter;
            VoiceHint = voiceHint;
            Card1Title = card1Title;
            Card1Body = card1Body;
            Card2Title = card2Title;
            Card2Body = card2Body;
            Card3Title = card3Title;
            Card3Body = card3Body;
            Card4Title = card4Title;
            Card4Body = card4Body;
        }
    }

    public readonly struct AnuAiGuideCompanionLine
    {
        public readonly AnuAiGuideExpression Expression;
        public readonly string SpokenLine;
        public readonly string AudioId;

        public AnuAiGuideCompanionLine(AnuAiGuideExpression expression, string spokenLine, string audioId)
        {
            Expression = expression;
            SpokenLine = spokenLine;
            AudioId = audioId;
        }
    }

    /// <summary>
    /// Catálogo central puro (Core) de SYRAA — IA Primordial de ANU, guia oficial de todos os tutoriais do jogo.
    /// Contém identidade visual, chaves de voz (<c>syraa_anu_ai</c>), 8 passos interativos do Modo Nave (Avião)
    /// e falas contextuais para os demais tutoriais nos 7 idiomas oficiais (BR, PT, EN, FR, AL, CH, AR).
    /// Zero emojis Unicode / glifos-tofu (compatível com NoBrokenUnicodeIconsInUiTests).
    /// </summary>
    public static class AnuAiGuideTutorialCatalog
    {
        public const string GuideId = "syraa_anu_ai";
        public const string GuideName = "SYRAA";
        public const int SpaceFlightStepCount = 8;

        public const string PortraitRoot = "Textures/UI/Tutorial/Guide/";
        public const string PortraitIdlePath = PortraitRoot + "syraa_anu_ai_idle";
        public const string PortraitTacticalPath = PortraitRoot + "syraa_anu_ai_tactical";
        public const string PortraitProudPath = PortraitRoot + "syraa_anu_ai_proud";

        private const string SpaceTexRoot = "Textures/UI/SpaceCombat/Tutorial/";
        private const string IconFlight = SpaceTexRoot + "icon_space_tut_flight6dof";
        private const string IconCursor = SpaceTexRoot + "icon_space_tut_cursor_unlock";
        private const string IconCombat = SpaceTexRoot + "icon_space_tut_combat_warp";
        private const string IconGear = SpaceTexRoot + "icon_space_tut_settings_gear";
        private const string IconTune = SpaceTexRoot + "icon_space_tut_quick_tune";
        private const string IconLaunch = SpaceTexRoot + "icon_space_tut_launch_thruster";

        private const string IllusFlight = SpaceTexRoot + "illus_space_tut_6dof_flight";
        private const string IllusCursor = SpaceTexRoot + "illus_space_tut_cursor_combat";
        private const string IllusWeapons = SpaceTexRoot + "illus_space_tut_weapons_warp";
        private const string IllusSens = SpaceTexRoot + "illus_space_tut_sensitivity_curve";

        public static string GetPortraitPath(AnuAiGuideExpression expression)
        {
            switch (expression)
            {
                case AnuAiGuideExpression.Tactical: return PortraitTacticalPath;
                case AnuAiGuideExpression.Proud: return PortraitProudPath;
                default: return PortraitIdlePath;
            }
        }

        public static string GetGuideRoleTitle(GameLanguage language)
        {
            switch (language)
            {
                case GameLanguage.BR:
                case GameLanguage.PT: return "IA PRIMORDIAL DE ANU";
                case GameLanguage.EN: return "PRIMORDIAL AI OF ANU";
                case GameLanguage.FR: return "IA PRIMORDIALE D'ANU";
                case GameLanguage.AL: return "UR-KI VON ANU";
                case GameLanguage.CH: return "阿努原初人工智能";
                case GameLanguage.AR: return "الذكاء البدائي لأنو";
                default: return "PRIMORDIAL AI OF ANU";
            }
        }

        private static string Pick(GameLanguage lang, string br, string pt, string en, string fr, string al, string ch, string ar)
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

        public static SpaceFlightTutorialUiText GetSpaceFlightUiText(GameLanguage lang)
        {
            return new SpaceFlightTutorialUiText(
                headerKicker: Pick(lang,
                    "SYRAA  ·  IA PRIMORDIAL DE ANU  ·  INSTRUÇÃO DE VOO",
                    "SYRAA  ·  IA PRIMORDIAL DE ANU  ·  INSTRUÇÃO DE VOO",
                    "SYRAA  ·  PRIMORDIAL AI OF ANU  ·  FLIGHT BRIEFING",
                    "SYRAA  ·  IA PRIMORDIALE D'ANU  ·  BRIEFING DE VOL",
                    "SYRAA  ·  UR-KI VON ANU  ·  FLUGEINWEISUNG",
                    "SYRAA  ·  阿努原初人工智能  ·  飞行简报",
                    "SYRAA  ·  الذكاء البدائي لأنو  ·  إيجاز الطيران"),
                headerTitle: Pick(lang,
                    "TUTORIAL COMPLETO DO MODO NAVE",
                    "TUTORIAL COMPLETO DO MODO NAVE",
                    "COMPLETE SPACE FLIGHT TUTORIAL",
                    "TUTORIEL COMPLET DE VOL SPATIAL",
                    "VOLLSTÄNDIGES RAUMFLUG-TUTORIAL",
                    "完整星际飞行教程",
                    "الدليل الكامل للطيران الفضائي"),
                stepWord: Pick(lang, "PASSO", "PASSO", "STEP", "ÉTAPE", "SCHRITT", "步骤", "خطوة"),
                prevLabel: Pick(lang, "ANTERIOR", "ANTERIOR", "PREVIOUS", "PRÉCÉDENT", "ZURÜCK", "上一步", "السابق"),
                nextLabel: Pick(lang, "PRÓXIMO", "SEGUINTE", "NEXT", "SUIVANT", "WEITER", "下一步", "التالي"),
                skipLabel: Pick(lang, "PULAR", "IGNORAR", "SKIP", "PASSER", "ÜBERSPRINGEN", "跳过", "تخطي"),
                launchLabel: Pick(lang,
                    "DECOLAR — PROTEGER A NAVE-MÃE!",
                    "DESCOLAR — PROTEGER A NAVE-MÃE!",
                    "LAUNCH — DEFEND THE MOTHERSHIP!",
                    "DÉCOLLER — PROTÉGER LE VAISSEAU-MÈRE !",
                    "STARTEN — MUTTERSCHIFF SCHÜTZEN!",
                    "起航 — 保卫母舰！",
                    "انطلق — احمِ السفينة الأم!"),
                openSettingsLabel: Pick(lang,
                    "CONFIGURAÇÕES [ESC]",
                    "DEFINIÇÕES [ESC]",
                    "SETTINGS [ESC]",
                    "PARAMÈTRES [ESC]",
                    "EINSTELLUNGEN [ESC]",
                    "设置 [ESC]",
                    "الإعدادات [ESC]"),
                manualToggleShow: Pick(lang,
                    "MANUAL COMPLETO 2×2",
                    "MANUAL COMPLETO 2×2",
                    "2×2 QUICK MANUAL",
                    "MANUEL 2×2",
                    "2×2 HANDBUCH",
                    "2×2 总览手册",
                    "الدليل الشامل 2×2"),
                manualToggleHide: Pick(lang,
                    "VOLTAR AO GUIA SYRAA",
                    "VOLTAR AO GUIA SYRAA",
                    "BACK TO SYRAA GUIDE",
                    "RETOUR AU GUIDE SYRAA",
                    "ZURÜCK ZU SYRAA",
                    "返回 SYRAA 引导",
                    "العودة إلى دليل SYRAA"),
                maneuverPendingLabel: Pick(lang,
                    "PRÁTICA AO VIVO: ",
                    "PRÁTICA AO VIVO: ",
                    "LIVE PRACTICE: ",
                    "EXERCICE EN DIRECT : ",
                    "LIVE-ÜBUNG: ",
                    "实时操作练习：",
                    "تدريب مباشر: "),
                maneuverDoneLabel: Pick(lang,
                    "✓ MANOBRA CONFIRMADA!",
                    "✓ MANOBRA CONFIRMADA!",
                    "✓ MANEUVER CONFIRMED!",
                    "✓ MANŒUVRE CONFIRMÉE !",
                    "✓ MANÖVER BESTÄTIGT!",
                    "✓ 机动操作已确认！",
                    "✓ تم تأكيد المناورة!"),
                sensHeader: Pick(lang,
                    "AJUSTE RÁPIDO  ·  SENSIBILIDADE & AGILIDADE DA NAVE",
                    "AJUSTE RÁPIDO  ·  SENSIBILIDADE E AGILIDADE DA NAVE",
                    "QUICK TUNE  ·  SHIP SENSITIVITY & TURN AGILITY",
                    "RÉGLAGE RAPIDE  ·  SENSIBILITÉ ET AGILITÉ",
                    "SCHNELLABSTIMMUNG  ·  EMPFINDLICHKEIT & WENDIGKEIT",
                    "快速调节  ·  飞船灵敏度与转向敏捷度",
                    "ضبط سريع  ·  حساسية السفينة ورشاقة الالتفاف"),
                presetSmooth: Pick(lang, "Suave (0,7×)", "Suave (0,7×)", "Smooth (0.7×)", "Doux (0,7×)", "Sanft (0,7×)", "柔和 (0.7×)", "سلس (0.7×)"),
                presetDefault: Pick(lang, "Padrão (1,0×)", "Padrão (1,0×)", "Default (1.0×)", "Défaut (1,0×)", "Standard (1,0×)", "默认 (1.0×)", "افتراضي (1.0×)"),
                presetAgile: Pick(lang, "Ágil (1,6×)", "Ágil (1,6×)", "Agile (1.6×)", "Agile (1,6×)", "Agil (1,6×)", "敏捷 (1.6×)", "رشيق (1.6×)"),
                presetFighter: Pick(lang, "Caça (2,3×)", "Caça (2,3×)", "Fighter (2.3×)", "Chasseur (2,3×)", "Jäger (2,3×)", "战机 (2.3×)", "مقاتلة (2.3×)"),
                voiceHint: Pick(lang,
                    "Transmissão neural ativa · [ENTER] Avançar · [←/→] Navegar",
                    "Transmissão neural ativa · [ENTER] Avançar · [←/→] Navegar",
                    "Neural link active · [ENTER] Next · [←/→] Navigate",
                    "Liaison neurale active · [ENTER] Suivant · [←/→] Naviguer",
                    "Neuronale Verbindung aktiv · [ENTER] Weiter · [←/→] Navigieren",
                    "神经链路已激活 · [ENTER] 下一步 · [←/→] 切换",
                    "الرابط العصبي نشط · [ENTER] التالي · [←/→] تنقل"),
                card1Title: Pick(lang,
                    "Pilotagem 6-DOF (Modo Nave)",
                    "Pilotagem 6-DOF (Modo Nave)",
                    "6-DOF Jet Piloting",
                    "Pilotage 6-DOF",
                    "6-DOF-Steuerung",
                    "六自由度飞行控制",
                    "القيادة السداسية 6-DOF"),
                card1Body: Pick(lang,
                    "Use o mouse para apontar o nariz, W/A/S/D para manobrar, Espaço/Ctrl para subir ou descer, Q/E para girar o casco, [B] para Turbo Iônico até 420 m/s e [X] para frear.",
                    "Use o rato para apontar o nariz, W/A/S/D para manobrar, Espaço/Ctrl para subir ou descer, Q/E para rodar o casco, [B] para Turbo Iónico até 420 m/s e [X] para travar.",
                    "Move the mouse to aim the nose, W/A/S/D to maneuver, Space/Ctrl to ascend or descend, Q/E to roll, [B] for Ion Turbo up to 420 m/s, and [X] to brake.",
                    "Déplacez la souris pour viser, WASD pour manœuvrer, Espace/Ctrl pour monter ou descendre, Q/E pour incliner, [B] pour le Turbo Ionique jusqu'à 420 m/s et [X] pour freiner.",
                    "Maus zum Lenken, W/A/S/D zum Manövrieren, Leertaste/Strg für Höhe, Q/E zum Rollen, [B] für Ionen-Turbo bis 420 m/s und [X] zum Bremsen.",
                    "移动鼠标控制机头方向，W/A/S/D 机动，空格/Ctrl 升降，Q/E 横滚，按 [B] 开启离子涡轮（最高 420 m/s），按 [X] 制动。",
                    "حرّك الفأرة لتوجيه مقدمة السفينة، W/A/S/D للمناورة، المسافة/Ctrl للارتفاع والهبوط، Q/E للدوران، [B] للتيربو الأيوني حتى 420 م/ث و[X] للمكابح."),
                card2Title: Pick(lang,
                    "Soltar o Cursor em Combate",
                    "Libertar o Cursor em Combate",
                    "Free Cursor in Combat",
                    "Libérer le Curseur",
                    "Cursor im Kampf freigeben",
                    "战斗中释放鼠标指针",
                    "تحرير المؤشر أثناء القتال"),
                card2Body: Pick(lang,
                    "Segure [SHIFT] (ou [ALT]) para liberar a setinha na tela — clique no Mapa Estelar, Skills, Chat ou Configurações sem disparar o laser por acidente.",
                    "Segure [SHIFT] (ou [ALT]) para libertar o ponteiro — clique no Mapa Estelar, Skills, Chat ou Definições sem disparar por acidente.",
                    "Hold [SHIFT] (or [ALT]) to safely unlock the cursor — click the Star Atlas, Skills, Chat, or Settings without firing weapons by mistake.",
                    "Maintenez [SHIFT] (ou [ALT]) pour libérer le pointeur et cliquer sur la Carte Stellaire, les Compétences ou le Chat sans tirer.",
                    "Halte [SHIFT] (oder [ALT]), um den Mauszeiger freizugeben und Sternenkarte, Fähigkeiten oder Chat sicher anzuklicken.",
                    "按住 [SHIFT]（或 [ALT]）安全解锁指针，可点击星图、技能、聊天或设置而不会误射激光。",
                    "اضغط مطولاً على [SHIFT] (أو [ALT]) لتحرير المؤشر والنقر على خريطة النجوم أو المهارات أو الدردشة دون إطلاق النار خطأً."),
                card3Title: Pick(lang,
                    "Combate, Frota & Dobra",
                    "Combate, Frota e Dobra",
                    "Combat, Fleet & Warp",
                    "Combat, Flotte & Hyperespace",
                    "Kampf, Flotte & Warp",
                    "战斗、舰队与跃迁",
                    "القتال والأسطول والقفز الكمي"),
                card3Body: Pick(lang,
                    "Clique/[1] Laser, [2] Mísseis, [3] Escudo, [4] Turbo, [5] IA Regen, [6]/[TAB] Dobra Quântica, [7]/[H] Minas, [R] trava alvo, [V] Mira IA, [F1-F3] frota e [F] atracar.",
                    "Clique/[1] Laser, [2] Mísseis, [3] Escudo, [4] Turbo, [5] IA Regen, [6]/[TAB] Dobra Quântica, [7]/[H] Minas, [R] fixa alvo, [V] Mira IA, [F1-F3] frota e [F] atracar.",
                    "Click/[1] Laser, [2] Missiles, [3] Shield, [4] Surge, [5] Regen AI, [6]/[TAB] Quantum Warp, [7]/[H] Mines, [R] lock target, [V] AI Aim, [F1-F3] fleet, [F] dock.",
                    "Clic/[1] Laser, [2] Missiles, [3] Bouclier, [4] Turbo, [5] IA Régén., [6]/[TAB] Hyperespace, [7]/[H] Mines, [R] verrouiller, [V] Visée IA, [F1-F3] flotte, [F] arrimer.",
                    "Klick/[1] Laser, [2] Raketen, [3] Schild, [4] Schub, [5] Regen-KI, [6]/[TAB] Warp, [7]/[H] Minen, [R] Ziel erfassen, [V] Ziel-KI, [F1-F3] Flotte, [F] andocken.",
                    "左键/[1] 激光，[2] 制导导弹，[3] 护盾，[4] 跃迁加速，[5] 再生AI，[6]/[TAB] 量子跃迁，[7]/[H] 太空雷，[R] 锁定，[V] AI 辅助瞄准，[F1-F3] 舰队指令，[F] 停靠。",
                    "النقر/[1] ليزر، [2] صواريخ، [3] درع، [4] اندفاع، [5] ذكاء تجديد، [6]/[TAB] قفز كمي، [7]/[H] ألغام، [R] تثبيت، [V] تصويب ذكي، [F1-F3] الأسطول، [F] رسو."),
                card4Title: Pick(lang,
                    "Sensibilidade Personalizável",
                    "Sensibilidade Personalizável",
                    "Customizable Sensitivity",
                    "Sensibilité Personnalisable",
                    "Anpassbare Empfindlichkeit",
                    "自定义飞行灵敏度",
                    "حساسية طيران قابلة للتخصيص"),
                card4Body: Pick(lang,
                    "Ajuste a resposta do volante abaixo em tempo real — ou altere quando quiser em Configurações ([ESC]) na aba Controles.",
                    "Ajuste a resposta da nave abaixo em tempo real — ou altere quando quiser em Definições ([ESC]) no separador Controlos.",
                    "Tune ship responsiveness live right below — or adjust it anytime in Settings ([ESC]) under the Controls tab.",
                    "Ajustez la réactivité ci-dessous en direct — ou à tout moment dans Paramètres ([ESC]) onglet Contrôles.",
                    "Stelle das Steuergefühl unten live ein — oder jederzeit unter Einstellungen ([ESC]) im Reiter Steuerung.",
                    "在下方实时调节操控响应曲线，或随时在设置（[ESC]）的控制标签中更改。",
                    "اضبط استجابة السفينة مباشرةً أدناه أو في أي وقت من الإعدادات ([ESC]) ضمن تبويب عناصر التحكم.")
            );
        }

        public static SpaceFlightTutorialStepCopy GetSpaceFlightStep(int index, GameLanguage lang)
        {
            if (index < 0) index = 0;
            if (index >= SpaceFlightStepCount) index = SpaceFlightStepCount - 1;

            switch (index)
            {
                case 0:
                    return new SpaceFlightTutorialStepCopy(
                        index: 0,
                        audioId: "syraa_space_01_welcome",
                        expression: AnuAiGuideExpression.Idle,
                        triggerKind: SpaceFlightTutorialTriggerKind.None,
                        keyBadge: Pick(lang, "SENSIBILIDADE · 0,3× – 3,0×", "SENSIBILIDADE · 0,3× – 3,0×", "SENSITIVITY · 0.3× – 3.0×", "SENSIBILITÉ · 0,3× – 3,0×", "EMPFINDLICHKEIT · 0,3× – 3,0×", "灵敏度 · 0.3× – 3.0×", "الحساسية · 0.3× – 3.0×"),
                        title: Pick(lang,
                            "Conexão Estabelecida — Calibração Neural",
                            "Ligação Estabelecida — Calibração Neural",
                            "Neural Link Online — Welcome Aboard",
                            "Liaison Neurale Active — Bienvenue",
                            "Neuronale Verbindung steht — Willkommen",
                            "神经链路已接通 — 欢迎登舰",
                            "تم الاتصال العصبي — أهلاً بك على المتن"),
                        spokenLine: Pick(lang,
                            "Eu sou SYRAA, a inteligência primordial forjada em cristal de ANU. É um prazer finalmente sentir você no comando desta ponte, Comandante. Antes de enfrentarmos o vácuo, vou guiar cada sistema da sua nave — começando pela sensibilidade de curva logo abaixo. Ajuste ao seu toque e, quando estiver pronto, avance.",
                            "Eu sou SYRAA, a inteligência primordial forjada em cristal de ANU. É um prazer finalmente sentir-te no comando desta ponte, Comandante. Antes de enfrentarmos o vazio, vou guiar cada sistema da tua nave — começando pela sensibilidade de curva logo abaixo. Ajusta ao teu toque e avança quando estiveres pronto.",
                            "I am SYRAA, the primordial crystal-forged AI of ANU. It is a rare pleasure to finally feel you commanding this bridge, Commander. Before we pierce the void, I will walk you through every ship system — starting with steering sensitivity right below. Tune it to your touch, then advance whenever you are ready.",
                            "Je suis SYRAA, l'intelligence primordiale de cristal forgée par ANU. Quel plaisir de vous sentir enfin aux commandes de cette passerelle, Commandant. Avant de plonger dans le vide, je vais vous guider sur chaque système du vaisseau — en commençant par la sensibilité juste en dessous.",
                            "Ich bin SYRAA, die kristallgeschmiedete Ur-KI von ANU. Es ist mir eine Freude, dich endlich auf dieser Brücke zu spüren, Kommandant. Bevor wir in die Leere vorstoßen, führe ich dich durch jedes System — beginnend mit der Steuerempfindlichkeit direkt hier unten.",
                            "我是 SYRAA，由阿努以源初水晶锻造的次世代人工智能。很高兴终于能在舰桥上感知到您的指挥，指挥官。在冲入深空之前，我将逐一为您讲解飞船的每一套系统——首先从下方的转向灵敏度校准开始。",
                            "أنا SYRAA، الذكاء الاصطناعي البدائي المصنوع من بلورات أنو. يسعدني أخيراً أن أشعر بقيادتك لهذا الجسر أيها القائد. قبل أن نخوض غمار الفراغ، سأرشدك عبر كل أنظمة السفينة — بدءاً من حساسية التوجيه أدناه."),
                        practiceHint: Pick(lang,
                            "Opcional: teste os botões Suave / Padrão / Ágil / Caça abaixo",
                            "Opcional: testa os botões Suave / Padrão / Ágil / Caça abaixo",
                            "Optional: test Smooth / Default / Agile / Fighter presets below",
                            "Optionnel : testez les préréglages juste en dessous",
                            "Optional: Teste die Voreinstellungen direkt darunter",
                            "可选：在下方试调柔和 / 默认 / 敏捷 / 战机预设",
                            "اختياري: جرّب أوضاع الحساسية الجاهزة أدناه"),
                        completePraise: Pick(lang,
                            "✓ Sensibilidade sincronizada com seus reflexos.",
                            "✓ Sensibilidade sincronizada com os teus reflexos.",
                            "✓ Sensitivity synced to your reflexes.",
                            "✓ Sensibilité synchronisée avec vos réflexes.",
                            "✓ Empfindlichkeit mit deinen Reflexen synchronisiert.",
                            "✓ 灵敏度已与您的反射神经完成同步。",
                            "✓ تمت مزامنة الحساسية مع استجابتك."),
                        illustrationResourcePath: IllusSens,
                        iconResourcePath: IconTune);

                case 1:
                    return new SpaceFlightTutorialStepCopy(
                        index: 1,
                        audioId: "syraa_space_02_6dof",
                        expression: AnuAiGuideExpression.Tactical,
                        triggerKind: SpaceFlightTutorialTriggerKind.Flight6Dof,
                        keyBadge: "MOUSE · W/A/S/D · SPACE/CTRL · Q/E",
                        title: Pick(lang,
                            "Dança em Seis Eixos (Voo 6-DOF)",
                            "Dança em Seis Eixos (Voo 6-DOF)",
                            "Six-Axis Dance (6-DOF Flight)",
                            "Danse à Six Axes (Vol 6-DOF)",
                            "Sechs-Achsen-Tanz (6-DOF-Flug)",
                            "六轴星海律动（6-DOF 飞行）",
                            "رقصة المحاور الستة (طيران 6-DOF)"),
                        spokenLine: Pick(lang,
                            "No espaço não existe cima nem baixo — existe apenas elegância e domínio. O mouse orienta o nariz da nave com precisão cirúrgica; W, A, S e D deslocam pelos propulsores; Espaço e Ctrl ajustam sua altitude; e Q ou E giram o casco como uma lâmina. Pressione qualquer uma dessas teclas agora para eu sentir o sincronismo.",
                            "No espaço não existe cima nem baixo — existe apenas elegância e domínio. O rato orienta o nariz da nave com precisão cirúrgica; W, A, S e D deslocam pelos propulsores; Espaço e Ctrl ajustam a altitude; e Q ou E rodam o casco como uma lâmina. Prime qualquer uma dessas teclas agora.",
                            "In deep space there is no up or down — only grace and total command. Your mouse guides the nose with surgical precision; W, A, S, and D fire your thrusters; Space and Ctrl shift altitude; and Q or E roll the hull like a blade. Press any flight key now so I can verify our link.",
                            "Dans l'espace, il n'y a ni haut ni bas — seulement la grâce et la maîtrise. La souris guide le nez avec précision ; ZQSD/WASD activent les propulseurs ; Espace et Ctrl ajustent l'altitude ; Q et E font pivoter la coque. Essayez une touche de vol maintenant.",
                            "Im All gibt es kein Oben oder Unten — nur Eleganz und Kontrolle. Die Maus lenkt die Nase präzise, W/A/S/D steuern die Düsen, Leertaste und Strg die Höhe, Q und E rollen den Rumpf. Drücke jetzt eine Flugtaste zur Bestätigung.",
                            "深空中没有上下之分，只有优雅与绝对掌控。鼠标精准引导机头，W/A/S/D 驱动推进器，空格与 Ctrl 调节高度，Q 与 E 令舰体如利刃般横滚。现在按下任意飞行键，让我确认同步状态。",
                            "في الفضاء لا يوجد أعلى أو أسفل — هناك الرشاقة والسيطرة الكاملة فقط. الفأرة توجه مقدمة السفينة بدقة جراحية، وW/A/S/D للدفع، والمسافة وCtrl للارتفاع، وQ أو E للدوران. اضغط أي مفتاح طيران الآن."),
                        practiceHint: Pick(lang,
                            "Pressione [W], [A], [S], [D], [Q], [E], [Espaço] ou [Ctrl]",
                            "Prime [W], [A], [S], [D], [Q], [E], [Espaço] ou [Ctrl]",
                            "Press [W], [A], [S], [D], [Q], [E], [Space] or [Ctrl]",
                            "Appuyez sur [W], [A], [S], [D], [Q], [E], [Espace] ou [Ctrl]",
                            "Drücke [W], [A], [S], [D], [Q], [E], [Leertaste] oder [Strg]",
                            "请按下 [W]、[A]、[S]、[D]、[Q]、[E]、[空格] 或 [Ctrl]",
                            "اضغط [W] أو [A] أو [S] أو [D] أو [Q] أو [E] أو [المسافة] أو [Ctrl]"),
                        completePraise: Pick(lang,
                            "✓ Excelente! Resposta vetorial de ANU em 100%.",
                            "✓ Excelente! Resposta vetorial de ANU a 100%.",
                            "✓ Excellent! ANU vector thrusters responding at 100%.",
                            "✓ Excellent ! Propulseurs vectoriels d'ANU à 100 %.",
                            "✓ Hervorragend! ANU-Vektordüsen reagieren zu 100 %.",
                            "✓ 非常出色！阿努矢量推进器响应率达到 100%。",
                            "✓ ممتاز! استجابة محركات أنو الموجهة 100%."),
                        illustrationResourcePath: IllusFlight,
                        iconResourcePath: IconFlight);

                case 2:
                    return new SpaceFlightTutorialStepCopy(
                        index: 2,
                        audioId: "syraa_space_03_cursor",
                        expression: AnuAiGuideExpression.Tactical,
                        triggerKind: SpaceFlightTutorialTriggerKind.FreeCursor,
                        keyBadge: "SHIFT / ALT + MOUSE",
                        title: Pick(lang,
                            "Libertar o Cursor sem Perder o Foco",
                            "Libertar o Cursor sem Perder o Foco",
                            "Unlock Your Cursor Safely",
                            "Libérer le Curseur en Sécurité",
                            "Mauszeiger sicher freigeben",
                            "安全释放鼠标指针",
                            "تحرير المؤشر بأمان"),
                        spokenLine: Pick(lang,
                            "Preste atenção neste segredo que salva muitas naves: durante o combate, a mira fica presa ao centro. Sempre que quiser clicar no Mapa Estelar, nas Skills, no Chat ou em Configurações sem disparar um laser acidental, basta segurar Shift ou Alt. Experimente segurar uma delas agora.",
                            "Presta atenção a este segredo que salva muitas naves: durante o combate, a mira fica presa ao centro. Sempre que quiseres clicar no Mapa Estelar, nas Skills, no Chat ou em Definições sem disparar um laser acidental, segura Shift ou Alt. Experimenta agora.",
                            "Remember this secret — it saves more hulls than armor plating: during flight your aim is locked to center. Whenever you want to click the Star Atlas, Skills, Chat, or Settings without accidentally firing a laser, hold Shift or Alt. Try tapping one now.",
                            "Retenez ce secret qui sauve bien des vaisseaux : en combat, la visée reste verrouillée au centre. Pour cliquer sur la Carte Stellaire, vos Compétences, le Chat ou les Paramètres sans tirer par accident, maintenez Shift ou Alt. Essayez maintenant.",
                            "Merke dir dieses Geheimnis — es rettet mehr Schiffe als Panzerung: Im Flug ist die Sicht zentriert. Halte Shift oder Alt, um Sternenkarte, Fähigkeiten, Chat oder Einstellungen sicher anzuklicken, ohne versehentlich zu feuern. Teste es jetzt.",
                            "请记住这个比装甲更能保命的诀窍：飞行中准星会锁定在画面中央。每当您想点击星图、技能、聊天或设置而又不想误射激光时，只需按住 Shift 或 Alt。现在试按一下。",
                            "تذكّر هذا السر الذي ينقذ السفن أكثر من الدروع: أثناء الطيران يبقى التصويب مثبتاً في المنتصف. كلما أردت النقر على خريطة النجوم أو المهارات أو الدردشة دون إطلاق الليزر خطأً، اضغط مطولاً على Shift أو Alt. جرّبه الآن."),
                        practiceHint: Pick(lang,
                            "Segure ou toque em [SHIFT] ou [ALT]",
                            "Segura ou toca em [SHIFT] ou [ALT]",
                            "Hold or tap [SHIFT] or [ALT]",
                            "Maintenez ou touchez [SHIFT] ou [ALT]",
                            "Halte oder tippe auf [SHIFT] oder [ALT]",
                            "按住或轻按 [SHIFT] 或 [ALT]",
                            "اضغط مطولاً أو انقر على [SHIFT] أو [ALT]"),
                        completePraise: Pick(lang,
                            "✓ Perfeito! Sua ponte agora alterna entre combate e painel com fluidez.",
                            "✓ Perfeito! A tua ponte alterna agora entre combate e painel com fluidez.",
                            "✓ Perfect! Your bridge shifts cleanly between combat and HUD control.",
                            "✓ Parfait ! Votre passerelle bascule sans effort entre combat et interface.",
                            "✓ Perfekt! Deine Brücke wechselt nahtlos zwischen Kampf und Konsole.",
                            "✓ 完美！您的舰桥现在能在战斗与界面操控间丝滑切换。",
                            "✓ رائع! ينتقل جسر القيادة بسلاسة بين القتال ولوحات التحكم."),
                        illustrationResourcePath: IllusCursor,
                        iconResourcePath: IconCursor);

                case 3:
                    return new SpaceFlightTutorialStepCopy(
                        index: 3,
                        audioId: "syraa_space_04_propulsion",
                        expression: AnuAiGuideExpression.Tactical,
                        triggerKind: SpaceFlightTutorialTriggerKind.Propulsion,
                        keyBadge: "B TURBO · X FREIO · U CONSOLE",
                        title: Pick(lang,
                            "Propulsão Progressiva, Turbo & Freio",
                            "Propulsão Progressiva, Turbo e Travão",
                            "Progressive Thrust, Boost & Brake",
                            "Propulsion Progressive, Turbo et Frein",
                            "Progressive Schubkraft, Turbo & Bremse",
                            "渐进推进、涡轮加速与制动",
                            "الدفع التدريجي والتيربو والمكابح"),
                        spokenLine: Pick(lang,
                            "Calibramos seus reatores para uma aceleração progressiva e gostosa de pilotar — você cruza até 240 metros por segundo e rompe os 420 com o Turbo Iônico na tecla B! Precisa cortar a inércia antes de atracar? Use X para frear. E aperte U quando quiser abrir o Console de Propulsão.",
                            "Calibrámos os teus reatores para uma aceleração progressiva e envolvente — navegas até 240 metros por segundo e rompes os 420 com o Turbo Iónico na tecla B! Precisas de travar a inércia antes de atracar? Usa X. E prime U para abrir a Consola de Propulsão.",
                            "I tuned your reactors for smooth, progressive thrust — cruising up to 240 meters per second and shattering 420 with Ion Turbo on [B]! Need to kill momentum before docking? Tap [X] to brake hard. Press [U] anytime for the Propulsion Console.",
                            "J'ai calibré vos réacteurs pour une poussée progressive et fluide — jusqu'à 240 m/s en croisière et 420 m/s avec le Turbo Ionique sur [B] ! Pour couper l'inertie avant l'arrimage, appuyez sur [X]. Touche [U] pour la Console de Propulsion.",
                            "Deine Reaktoren liefern nun geschmeidigen Schub — bis 240 m/s Reisegeschwindigkeit und 420 m/s mit Ionen-Turbo auf [B]! Zum Abbremsen vor dem Andocken [X] drücken. [U] öffnet die Antriebskonsole.",
                            "我已将您的反应堆调校为丝滑的渐进推进——巡航极速高达 240 米/秒，按下 [B] 开启离子涡轮更可突破 420 米/秒！停靠前需要紧急制动？按 [X] 即可。按 [U] 可随时打开推进控制台。",
                            "لقد ضبطتُ مفاعلاتك لدفع تدريجي وسلس — سرعة إبحار تصل إلى 240 متراً في الثانية وتصل إلى 420 بالتيربو الأيوني عبر [B]! أوقف القصور الذاتي قبل الرسو بالمفتاح [X]، وافتح وحدة الدفع بالمفتاح [U]."),
                        practiceHint: Pick(lang,
                            "Pressione [B] (Turbo), [X] (Freio) ou [U] (Propulsão)",
                            "Prime [B] (Turbo), [X] (Travão) ou [U] (Propulsão)",
                            "Press [B] (Boost), [X] (Brake) or [U] (Propulsion)",
                            "Appuyez sur [B] (Turbo), [X] (Frein) ou [U] (Propulsion)",
                            "Drücke [B] (Turbo), [X] (Bremse) oder [U] (Antrieb)",
                            "请按下 [B]（涡轮）、[X]（制动）或 [U]（推进台）",
                            "اضغط [B] (تيربو) أو [X] (مكابح) أو [U] (وحدة الدفع)"),
                        completePraise: Pick(lang,
                            "✓ Núcleos de dobra aquecidos e prontos para rugir!",
                            "✓ Núcleos de dobra aquecidos e prontos a rugir!",
                            "✓ Warp cores primed and eager to roar!",
                            "✓ Noyaux prêts à rugir entre les étoiles !",
                            "✓ Reaktorkerne sind vorgewärmt und startklar!",
                            "✓ 跃迁核心已预热完毕，随时准备咆哮！",
                            "✓ نوى القفز جاهزة للزئير بين النجوم!"),
                        illustrationResourcePath: IllusFlight,
                        iconResourcePath: IconLaunch);

                case 4:
                    return new SpaceFlightTutorialStepCopy(
                        index: 4,
                        audioId: "syraa_space_05_arsenal",
                        expression: AnuAiGuideExpression.Tactical,
                        triggerKind: SpaceFlightTutorialTriggerKind.Arsenal,
                        keyBadge: "CLIQUE / 1–7 · H",
                        title: Pick(lang,
                            "Arsenal da Nave & Defesas de Cristal",
                            "Arsenal da Nave e Defesas de Cristal",
                            "Ship Arsenal & Crystal Defenses",
                            "Arsenal du Vaisseau & Défenses",
                            "Schiffsarsenal & Kristallverteidigung",
                            "飞船武装与水晶防御阵列",
                            "ترسانة السفينة ودفاعات البلورات"),
                        spokenLine: Pick(lang,
                            "Agora, o meu favorito: poder de fogo. Clique esquerdo ou tecla 1 dispara seu Laser Contínuo; 2 lança Mísseis Guiados; 3 ergue o Escudo de Força; 4 ativa Sobrecarga de Turbo; 5 aciona a IA de Regeneração; 6 entra em Dobra Quântica; 7 arma uma Mina Espacial e H detona tudo em cadeia! Toque em qualquer número do arsenal para armar os sensores.",
                            "Agora, o meu favorito: poder de fogo. Clique esquerdo ou tecla 1 dispara o Laser Contínuo; 2 lança Mísseis Guiados; 3 ergue o Escudo de Força; 4 ativa Sobrecarga de Turbo; 5 aciona a IA de Regeneração; 6 entra em Dobra Quântica; 7 arma uma Mina Espacial e H detona em cadeia! Toca em qualquer tecla do arsenal.",
                            "Now for my favorite part: firepower. Left-click or [1] fires your Continuous Laser; [2] launches Guided Missiles; [3] raises your Force Shield; [4] fires Warp Surge; [5] engages Regen AI; [6] activates Quantum Warp; [7] drops a Space Mine and [H] detonates them all! Tap any arsenal key to arm the firing matrix.",
                            "Et maintenant, ma partie préférée : la puissance de feu. Clic gauche ou [1] tire le Laser Continu ; [2] lance les Missiles Guidés ; [3] lève le Bouclier ; [4] active le Turbo ; [5] active l'IA de Régénération ; [6] lance le Saut Quantique ; [7] pose une Mine et [H] la fait exploser !",
                            "Nun mein Lieblingsteil: Feuerkraft. Linksklick oder [1] feuert den Dauerlaser, [2] Lenkraketen, [3] Schutzschild, [4] Warpschub, [5] Regen-KI, [6] Quantensprung, [7] Weltraummine und [H] sprengt sie! Drücke eine Waffentaste.",
                            "现在是我最喜欢的部分：火力展示。左键或 [1] 持续激光；[2] 制导导弹；[3] 力场护盾；[4] 跃迁加速；[5] 再生 AI；[6] 量子跃迁；[7] 太空水雷，按 [H] 一键引爆！按下任意武装键即可校验。",
                            "والآن إلى جزئي المفضل: القوة النارية. النقر الأيسر أو [1] يطلق الليزر المستمر؛ [2] صواريخ موجهة؛ [3] درع القوة؛ [4] اندفاع التيربو؛ [5] ذكاء التجديد؛ [6] القفز الكمي؛ [7] لغم فضائي و[H] تفجيره! اضغط أي مفتاح سلاح الآن."),
                        practiceHint: Pick(lang,
                            "Pressione [1]–[7] ou [H]",
                            "Prime [1]–[7] ou [H]",
                            "Press [1]–[7] or [H]",
                            "Appuyez sur [1]–[7] ou [H]",
                            "Drücke [1]–[7] oder [H]",
                            "请按下 [1]–[7] 或 [H]",
                            "اضغط [1]–[7] أو [H]"),
                        completePraise: Pick(lang,
                            "✓ Matriz bélica calibrada. Os Arcontes vão lembrar desse som.",
                            "✓ Matriz bélica calibrada. Os Arcontes vão lembrar-se desse som.",
                            "✓ Weapons matrix calibrated. The Archons will remember that sound.",
                            "✓ Matrice d'armement calibrée. Les Archontes s'en souviendront.",
                            "✓ Waffenmatrix kalibriert. Die Archonten werden das bereuen.",
                            "✓ 武器矩阵校准完毕，执政官舰队会铭记这道回响。",
                            "✓ تمت معايرة مصفوفة الأسلحة. لن ينسى الأركون هذا الصوت."),
                        illustrationResourcePath: IllusWeapons,
                        iconResourcePath: IconCombat);

                case 5:
                    return new SpaceFlightTutorialStepCopy(
                        index: 5,
                        audioId: "syraa_space_06_navigation",
                        expression: AnuAiGuideExpression.Tactical,
                        triggerKind: SpaceFlightTutorialTriggerKind.Navigation,
                        keyBadge: "M · R · V · TAB",
                        title: Pick(lang,
                            "Atlas Estelar, Mira IA & Dobra Quântica",
                            "Atlas Estelar, Mira IA e Dobra Quântica",
                            "Star Atlas, AI Aim & Quantum Warp",
                            "Atlas Stellaire, Visée IA & Hyperespace",
                            "Sternenatlas, Ziel-KI & Quantensprung",
                            "星图、AI 瞄准与量子跃迁",
                            "أطلس النجوم والتصويب الذكي والقفز الكمي"),
                        spokenLine: Pick(lang,
                            "Perder-se na galáxia não combina com você. Use M para expandir o Atlas Estelar, R para travar no inimigo mais perigoso, V para ligar ou desligar minha Mira Assistida Inteligente, e TAB para rasgar o espaço em Dobra Quântica até qualquer planeta marcado. Teste uma dessas teclas de navegação.",
                            "Perder-se na galáxia não combina contigo. Usa M para expandir o Atlas Estelar, R para fixar o inimigo mais perigoso, V para ligar a minha Mira Assistida Inteligente e TAB para entrar em Dobra Quântica até qualquer planeta marcado. Testa uma destas teclas.",
                            "Getting lost does not suit you. Press [M] to expand the Star Atlas, [R] to lock the nearest threat, [V] to toggle my smart AI Aim Assist, and [TAB] to tear through space in Quantum Warp toward your selected planet. Try any navigation key now.",
                            "Se perdre ne vous ressemble pas. Utilisez [M] pour l'Atlas Stellaire, [R] pour verrouiller la cible, [V] pour activer mon Aide à la Visée IA et [TAB] pour le Saut Quantique vers la planète sélectionnée. Testez une touche maintenant.",
                            "Sich zu verirren passt nicht zu dir. [M] öffnet den Sternenatlas, [R] erfasst das nächste Ziel, [V] aktiviert meine Ziel-KI und [TAB] startet den Quantensprung zum gewählten Planeten. Teste jetzt eine Navigationstaste.",
                            "迷失星海可不符合您的风格。按 [M] 展开星图，[R] 锁定威胁目标，[V] 切换我的智能辅助瞄准，按 [TAB] 启动量子跃迁直达目标星球。现在试按任意导航键。",
                            "الضياع بين النجوم لا يليق بك. اضغط [M] لفتح أطلس النجوم، [R] لتثبيت أقرب تهديد، [V] لتفعيل التصويب الذكي، و[TAB] للقفز الكمي نحو الكوكب المحدد. جرّب أحد هذه المفاتيح الآن."),
                        practiceHint: Pick(lang,
                            "Pressione [M] (Mapa), [R] (Alvo), [V] (Mira IA) ou [TAB] (Dobra)",
                            "Prime [M] (Mapa), [R] (Alvo), [V] (Mira IA) ou [TAB] (Dobra)",
                            "Press [M] (Atlas), [R] (Lock), [V] (AI Aim) or [TAB] (Warp)",
                            "Appuyez sur [M] (Atlas), [R] (Cible), [V] (Visée IA) ou [TAB] (Saut)",
                            "Drücke [M] (Atlas), [R] (Ziel), [V] (Ziel-KI) oder [TAB] (Warp)",
                            "请按下 [M]（星图）、[R]（锁定）、[V]（AI瞄准）或 [TAB]（跃迁）",
                            "اضغط [M] (خريطة) أو [R] (تثبيت) أو [V] (تصويب ذكي) أو [TAB] (قفز)"),
                        completePraise: Pick(lang,
                            "✓ Sensores estelares travados! Você enxerga todo o setor com clareza.",
                            "✓ Sensores estelares fixados! Vês todo o setor com clareza.",
                            "✓ Stellar sensors locked! The entire sector is yours to read.",
                            "✓ Capteurs stellaires verrouillés ! Tout le secteur est limpide.",
                            "✓ Sternensensoren eingerastet! Der gesamte Sektor liegt klar vor dir.",
                            "✓ 星际传感器已锁定！整片星域尽收眼底。",
                            "✓ تم تثبيت المستشعرات النجمية! القطاع بأكمله واضح أمامك."),
                        illustrationResourcePath: IllusWeapons,
                        iconResourcePath: IconGear);

                case 6:
                    return new SpaceFlightTutorialStepCopy(
                        index: 6,
                        audioId: "syraa_space_07_fleet",
                        expression: AnuAiGuideExpression.Tactical,
                        triggerKind: SpaceFlightTutorialTriggerKind.FleetDock,
                        keyBadge: "F1 · F2 · F3 · F",
                        title: Pick(lang,
                            "Comandos da Frota Orbital & Atracagem",
                            "Comandos da Frota Orbital e Atracagem",
                            "Orbital Fleet Orders & Docking",
                            "Ordres de Flotte & Arrimage",
                            "Flottenbefehle & Andocken",
                            "轨道舰队指令与停靠",
                            "أوامر الأسطول المداري والرسو"),
                        spokenLine: Pick(lang,
                            "Você nunca voa sozinho. Com F1 sua escolta concentra fogo no seu alvo; com F2 forma um domo protetor ao seu redor; com F3 parte em caça livre. E quando chegar perto de um planeta ou da Nave-Mãe, aperte F para atracar ou embarcar com segurança. Teste um comando de frota agora.",
                            "Nunca voas sozinho. Com F1 a tua escolta concentra fogo no teu alvo; com F2 forma um domo protetor ao teu redor; com F3 parte em caça livre. E perto de um planeta ou da Nave-Mãe, prime F para atracar ou embarcar. Testa um comando agora.",
                            "You never fly alone. Press [F1] to focus your escorts on your target, [F2] to form a protective escort dome, or [F3] for free-hunt assault. When you approach a planet or the Mothership, press [F] to dock or board safely. Test one fleet order now.",
                            "Vous ne volez jamais seul. [F1] concentre le feu allié sur votre cible, [F2] forme un dôme d'escorte, et [F3] lance la chasse libre. Près d'une planète ou du Vaisseau-Mère, appuyez sur [F] pour vous arrimer.",
                            "Du fliegst niemals allein. [F1] bündelt das Feuer auf dein Ziel, [F2] bildet einen Schutzschirm, [F3] befiehlt freie Jagd. In der Nähe eines Planeten oder des Mutterschiffs drücke [F] zum Andocken.",
                            "您从不孤军奋战。按 [F1] 令护航舰队集火目标，[F2] 结成护盾阵列，[F3] 自由猎杀。靠近星球或母舰时，按 [F] 即可安全停靠或登舰。现在试按任意指令键。",
                            "أنت لا تطير وحدك أبداً. اضغط [F1] لتركيز نيران المرافقين، و[F2] لتشكيل قبة حماية، و[F3] للهجوم الحر. وعند الاقتراب من كوكب أو السفينة الأم اضغط [F] للرسو. جرّب أمراً الآن."),
                        practiceHint: Pick(lang,
                            "Pressione [F1], [F2], [F3] ou [F]",
                            "Prime [F1], [F2], [F3] ou [F]",
                            "Press [F1], [F2], [F3] or [F]",
                            "Appuyez sur [F1], [F2], [F3] ou [F]",
                            "Drücke [F1], [F2], [F3] oder [F]",
                            "请按下 [F1]、[F2]、[F3] 或 [F]",
                            "اضغط [F1] أو [F2] أو [F3] أو [F]"),
                        completePraise: Pick(lang,
                            "✓ Esquadrilha sincronizada e pronta para responder à sua voz!",
                            "✓ Esquadrilha sincronizada e pronta a responder à tua voz!",
                            "✓ Squadron synced and awaiting your command!",
                            "✓ Escadrille synchronisée et prête à obéir !",
                            "✓ Geschwader synchronisiert und einsatzbereit!",
                            "✓ 护航中队已同步完毕，静候您的号令！",
                            "✓ تمت مزامنة السرب وهو جاهز لتنفيذ أوامرك!"),
                        illustrationResourcePath: IllusCursor,
                        iconResourcePath: IconCursor);

                default:
                    return new SpaceFlightTutorialStepCopy(
                        index: 7,
                        audioId: "syraa_space_08_launch",
                        expression: AnuAiGuideExpression.Proud,
                        triggerKind: SpaceFlightTutorialTriggerKind.None,
                        keyBadge: Pick(lang, "ATO I  ·  PROTEGER A NAVE-MÃE", "ATO I  ·  PROTEGER A NAVE-MÃE", "ACT I  ·  PROTECT MOTHERSHIP", "ACTE I  ·  PROTÉGER VAISSEAU-MÈRE", "AKT I  ·  MUTTERSCHIFF SCHÜTZEN", "第一章  ·  保卫母舰", "الفصل الأول  ·  حماية السفينة الأم"),
                        title: Pick(lang,
                            "Pronto para Voar — Alerta Vermelho!",
                            "Pronto a Voar — Alerta Vermelho!",
                            "Cleared for Launch — Red Alert!",
                            "Prêt au Décollage — Alerte Rouge !",
                            "Startklar — Alarmstufe Rot!",
                            "准许起航 — 红色警报！",
                            "جاهز للإقلاع — إنذار أحمر!"),
                        spokenLine: Pick(lang,
                            "Você aprendeu rápido, Comandante... gostei de ver. Agora escute: meus sensores acabam de captar uma emboscada Arconte contra a nossa Nave-Mãe! Ao fechar este briefing, sua nave assumirá o combate imediatamente — derrube dez naves inimigas para salvar a arca e atracar em segurança. Estarei sempre no seu painel.",
                            "Aprendeste depressa, Comandante... gostei de ver. Agora ouve: os meus sensores acabam de detetar uma emboscada Arconte contra a nossa Nave-Mãe! Ao fechares este briefing, a tua nave entra logo em combate — abate dez naves inimigas para salvar a arca. Estarei sempre no teu painel.",
                            "You learn fast, Commander... I like that. Now listen closely: my sensors just caught an Archon ambush striking our Mothership! The moment you close this briefing, we drop straight into combat — destroy ten hostile ships to save the ark and dock safely. I will stay right here on your bridge.",
                            "Vous apprenez vite, Commandant... j'adore ça. Écoutez-moi : mes capteurs détectent une embuscade Archonte contre notre Vaisseau-Mère ! Dès que vous fermez ce briefing, nous entrons en combat — abattez dix vaisseaux ennemis pour sauver l'arche.",
                            "Du lernst schnell, Kommandant... das gefällt mir. Hör zu: Meine Sensoren melden einen Archon-Hinterhalt auf unser Mutterschiff! Sobald du dieses Briefing schließt, startet das Gefecht — schalte zehn feindliche Schiffe aus, um die Arche zu retten.",
                            "您学得真快，指挥官……我很欣赏。现在请听好：我的传感器刚刚捕捉到执政官舰队正在伏击我们的母舰！关闭简报后您将立刻投入战斗——击毁十艘敌舰以守护方舟并安全停靠。我会一直守在您的舰桥上。",
                            "أنت سريع التعلم أيها القائد... يعجبني ذلك. اسمعني الآن: رصدت مستشعراتي كميناً من أسطول الأركون يهاجم سفينتنا الأم! فور إغلاق هذا الإيجاز ستدخل المعركة — دمّر عشر سفن معادية لإنقاذ السفينة والرسو بأمان."),
                        practiceHint: Pick(lang,
                            "Clique em Decolar ou pressione [ENTER] para iniciar o Ato I!",
                            "Clica em Descolar ou prime [ENTER] para iniciar o Ato I!",
                            "Click Launch or press [ENTER] to begin Act I!",
                            "Cliquez sur Décoller ou appuyez sur [ENTER] pour l'Acte I !",
                            "Klicke auf Starten oder drücke [ENTER] für Akt I!",
                            "点击起航或按 [ENTER] 立刻开启第一章战斗！",
                            "انقر انطلق أو اضغط [ENTER] لبدء الفصل الأول!"),
                        completePraise: string.Empty,
                        illustrationResourcePath: IllusSens,
                        iconResourcePath: IconLaunch);
            }
        }

        /// <summary>
        /// Falas contextuais da guia SYRAA acopladas aos outros 4 tutoriais do jogo
        /// (Jogabilidade, Chat Global, Pontos de Nível e IA da Party) nos 7 idiomas oficiais.
        /// </summary>
        public static AnuAiGuideCompanionLine GetCompanionLine(
            AnuAiCompanionTutorialId tutorial,
            int stepIndex,
            GameLanguage lang)
        {
            switch (tutorial)
            {
                case AnuAiCompanionTutorialId.Gameplay:
                    if (stepIndex < 0) stepIndex = 0;
                    if (stepIndex >= 11)
                        return new AnuAiGuideCompanionLine(
                            AnuAiGuideExpression.Proud,
                            Pick(lang,
                                "Excelente instinto em campo! Todos os seus atalhos estão registrados aqui — volte quando quiser.",
                                "Excelente instinto em campo! Todos os teus atalhos estão registados aqui — volta quando quiseres.",
                                "Sharp field instincts! Every shortcut stays logged right here whenever you need a refresher.",
                                "Excellents réflexes ! Tous vos raccourcis restent enregistrés ici.",
                                "Starke Reflexe! Alle Kürzel bleiben hier gespeichert.",
                                "战场直觉非常敏锐！所有快捷键都已在此归档，随时可查。",
                                "حدسك الميداني حاد! ستظل كل الاختصارات محفوظة هنا متى احتجت إليها."),
                            "syraa_gp_summary");
                    AnuAiGuideExpression gpExpr = stepIndex == 0 ? AnuAiGuideExpression.Idle : AnuAiGuideExpression.Tactical;
                    string gpLine;
                    switch (stepIndex)
                    {
                        case 0:
                            gpLine = Pick(lang,
                                "Sou SYRAA, sua guia de ANU. Comece dando alguns passos com WASD ou as Setas.",
                                "Sou SYRAA, a tua guia de ANU. Começa por dar alguns passos com WASD ou as Setas.",
                                "I am SYRAA, your ANU guide. Start by taking a few steps with WASD or the Arrow keys.",
                                "Je suis SYRAA, votre guide d'ANU. Faites quelques pas avec WASD ou les flèches.",
                                "Ich bin SYRAA, deine ANU-Führerin. Mach ein paar Schritte mit WASD oder den Pfeilen.",
                                "我是 SYRAA，您的阿努向导。先用 WASD 或方向键走几步吧。",
                                "أنا SYRAA، مرشدة أنو. ابدأ ببعض الخطوات باستخدام WASD أو الأسهم.");
                            break;
                        case 1:
                            gpLine = Pick(lang,
                                "Gire a visão livremente em 360° segurando Ctrl + mouse, botão direito ou usando Q e E.",
                                "Roda a visão livremente em 360° segurando Ctrl + rato, botão direito ou Q e E.",
                                "Sweep the camera a full 360° by holding Ctrl + mouse, right-drag, or tapping Q and E.",
                                "Faites pivoter la caméra à 360° avec Ctrl + souris, clic droit ou Q/E.",
                                "Drehe die Kamera um 360° mit Strg + Maus, Rechtsklick oder Q/E.",
                                "按住 Ctrl 加鼠标、右键拖动或按 Q/E，即可 360° 自由旋转视角。",
                                "أدر الكاميرا بحرية 360° بالضغط على Ctrl + الفأرة أو السحب الأيمن أو Q وE.");
                            break;
                        case 2:
                            gpLine = Pick(lang,
                                "Aproxime com a roda do mouse, incline com Ctrl + mouse e aperte Home para centralizar.",
                                "Aproxima com a roda do rato, inclina com Ctrl + rato e prime Home para centrar.",
                                "Zoom with the wheel, tilt with Ctrl + mouse, and tap Home to reset behind your hero.",
                                "Zoomez à la molette, inclinez avec Ctrl + souris et appuyez sur Home pour recentrer.",
                                "Zoome mit dem Mausrad, neige mit Strg + Maus und drücke Pos1 zum Zentrieren.",
                                "滚轮缩放，Ctrl + 鼠标俯仰，按 Home 一键恢复默认视角。",
                                "قرّب بالعجلة، وأمل الكاميرا بـ Ctrl + الفأرة، واضغط Home لإعادتها.");
                            break;
                        case 3:
                            gpLine = Pick(lang,
                                "Segure Shift para ganhar fôlego e correr; Alt executa uma esquiva rápida.",
                                "Segura Shift para correr; Alt executa uma esquiva rápida.",
                                "Hold Shift to sprint forward; tap Alt for a crisp quick dodge.",
                                "Maintenez Shift pour courir ; Alt déclenche une esquive rapide.",
                                "Halte Shift zum Sprinten; Alt führt eine schnelle Rolle aus.",
                                "按住 Shift 奔跑提速，轻按 Alt 立即闪避。",
                                "اضغط مطولاً على Shift للجري، وAlt للمراوغة السريعة.");
                            break;
                        case 4:
                            gpLine = Pick(lang,
                                "Clique no inimigo, segure Espaço ou ative o medalhão AUTO ATAQUE à esquerda das skills.",
                                "Clica no inimigo, segura Espaço ou ativa o medalhão AUTO ATAQUE à esquerda das skills.",
                                "Click a foe, hold Space, or toggle the AUTO ATTACK medallion left of your skills.",
                                "Cliquez sur un ennemi, maintenez Espace ou activez le médaillon AUTO-ATTAQUE.",
                                "Klicke auf einen Gegner, halte Leertaste oder aktiviere AUTO-ANGRIFF links.",
                                "点击敌人、按住空格，或开启技能栏左侧的自动攻击徽章。",
                                "انقر على العدو، أو اضغط مطولاً على المسافة، أو فعّل شعار الهجوم التلقائي.");
                            break;
                        case 5:
                            gpLine = Pick(lang,
                                "Destaquei a barra de habilidades 1–8 e o Auto-Ataque logo abaixo. Botão direito no slot troca a magia!",
                                "Destaquei a barra de habilidades 1–8 e o Auto-Ataque em baixo. Botão direito no slot troca a magia!",
                                "I lit up skills 1–8 and Auto-Attack right below. Right-click any slot to swap its spell!",
                                "J'ai mis en avant les sorts 1–8 et l'Auto-Attaque. Clic droit sur un slot pour changer !",
                                "Unten leuchten Fertigkeiten 1–8 und Auto-Angriff. Rechtsklick tauscht einen Slot!",
                                "下方高亮的是 1–8 技能栏与自动攻击。右键任意格子可更换技能！",
                                "أضأتُ لك المهارات 1–8 والهجوم التلقائي بالأسفل. النقر الأيمن يبدّل المهارة!");
                            break;
                        case 6:
                            gpLine = Pick(lang,
                                "Suas 5 poções ficam ali embaixo, acima das skills: R, T, G, V e F4. Clique direito no slot para trocar!",
                                "As tuas 5 poções ficam ali em baixo, acima das skills: R, T, G, V e F4. Botão direito no slot troca!",
                                "Your 5 quick potions sit above the skills: R, T, G, V, and F4. Right-click a slot to swap!",
                                "Vos 5 potions rapides sont au-dessus des sorts : R, T, G, V et F4. Clic droit pour changer !",
                                "Deine 5 Trank-Slots liegen über den Skills: R, T, G, V und F4. Rechtsklick tauscht!",
                                "5 个快捷药水格就在技能栏上方：R、T、G、V、F4，旁边还有背包 [I]。右键格子即可换药！",
                                "جرعاتك الخمس السريعة فوق المهارات مباشرة: R وT وG وV وF4. انقر بزر الفأرة الأيمن للتبديل!");
                            break;
                        case 7:
                            gpLine = Pick(lang,
                                "Quando o aviso [F] aparecer acima da barra de vida, aperte F ou Enter para abrir ou conversar.",
                                "Quando o aviso [F] surgir acima da barra de vida, prime F ou Enter para interagir.",
                                "Whenever the [F] prompt rises above your health bars, press F or Enter to interact.",
                                "Quand l'icône [F] apparaît au-dessus de vos barres, appuyez sur F ou Entrée.",
                                "Sobald [F] über deinen Leisten erscheint, drücke F oder Enter zum Interagieren.",
                                "当血条上方出现 [F] 提示时，按 F 或回车即可互动。",
                                "عندما يظهر تنبيه [F] فوق شريط الصحة، اضغط F أو Enter للتفاعل.");
                            break;
                        case 8:
                            gpLine = Pick(lang,
                                "Clique no cartão do herói acima ou use I (Bolsa), C (Ficha), O (Equip.), K (Skills), P (Atrib.) e F6 (Clã).",
                                "Clica no cartão acima ou usa I (Bolsa), C (Ficha), O (Equip.), K (Skills), P (Atrib.) e F6 (Clã).",
                                "Click your hero card up left or tap I (Bag), C (Sheet), O (Gear), K (Skills), P (Stats), or F6 (Clan).",
                                "Cliquez en haut à gauche ou utilisez I, C, O, K, P et F6 (Clan).",
                                "Klicke oben links oder nutze I, C, O, K, P und F6 (Clan).",
                                "点击左上角英雄卡，或按 I 背包、C 角色、O 装备、K 技能、P 属性、F6 公会。",
                                "انقر بطاقة البطل بالأعلى أو استخدم I وC وO وK وP وF6 للعشيرة.");
                            break;
                        case 9:
                            gpLine = Pick(lang,
                                "À direita estão o Minimapa (N/M) e as Crônicas de ANU (J). Y ajusta a IA da equipe e B abre o Bestiário.",
                                "À direita tens o Minimapa (N/M) e as Crónicas de ANU (J). Y ajusta a IA e B abre o Bestiário.",
                                "On the right sit the Minimap (N/M) and ANU Chronicles (J). Y tunes party AI and B opens the Bestiary.",
                                "À droite : Minicarte (N/M) et Chroniques (J). Y règle l'IA et B ouvre le Bestiaire.",
                                "Rechts siehst du Minikarte (N/M) und Chroniken (J). Y steuert die KI, B das Bestiarium.",
                                "右侧是小地图（N/M）与阿努编年史（J），Y 调节队友 AI，B 打开图鉴。",
                                "على اليمين الخريطة المصغرة (N/M) والسجلات (J). Y لذكاء الفريق وB للوحوش.");
                            break;
                        default:
                            gpLine = Pick(lang,
                                "Último passo: aperte F5 quando quiser para abrir seus 4 slots de save manual e garantir seu progresso!",
                                "Último passo: prime F5 quando quiseres para abrir os 4 slots de gravação manual!",
                                "Final step: press F5 anytime to open your 4 manual save slots and lock in your progress!",
                                "Dernière étape : appuyez sur F5 pour ouvrir vos 4 emplacements de sauvegarde manuelle !",
                                "Letzter Schritt: Drücke F5 für deine 4 manuellen Speicherplätze!",
                                "最后一步：随时按 F5 打开 4 个手动存档槽，安心保存进度！",
                                "الخطوة الأخيرة: اضغط F5 في أي وقت لفتح 4 خانات حفظ يدوية وتأمين تقدمك!");
                            break;
                    }
                    return new AnuAiGuideCompanionLine(gpExpr, gpLine, $"syraa_gp_step_{stepIndex:00}");

                case AnuAiCompanionTutorialId.GlobalChat:
                    return new AnuAiGuideCompanionLine(
                        stepIndex >= 11 ? AnuAiGuideExpression.Proud : AnuAiGuideExpression.Idle,
                        Pick(lang,
                            "SYRAA: canal orbital de comunicação aberto — troque recursos, organize seu clã e fale com toda a galáxia.",
                            "SYRAA: canal orbital aberto — troca recursos, organiza o teu clã e fala com toda a galáxia.",
                            "SYRAA: orbital comms online — trade gear, coordinate your clan, and speak across the galaxy.",
                            "SYRAA : canal orbital ouvert — échangez, gérez votre clan et parlez à la galaxie.",
                            "SYRAA: Orbitaler Funk aktiv — handle, leite deinen Clan und sprich galaxieweit.",
                            "SYRAA：星际通讯频段已开启——自由交易、集结公会、畅联全星系。",
                            "SYRAA: قناة الاتصال المدارية مفتوحة — تاجر، نظّم عشيرتك وتواصل مع المجرة."),
                        $"syraa_chat_{Math.Max(0, stepIndex):00}");

                case AnuAiCompanionTutorialId.LevelUpPoints:
                    return new AnuAiGuideCompanionLine(
                        stepIndex == 0 ? AnuAiGuideExpression.Proud : AnuAiGuideExpression.Tactical,
                        Pick(lang,
                            stepIndex == 0
                                ? "SYRAA: energia ascendente detectada! Você subiu de nível — vamos lapidar seus atributos e magias."
                                : "SYRAA: cada ponto investido agora reescreve sua força em combate. Escolha com ousadia.",
                            stepIndex == 0
                                ? "SYRAA: energia ascendente detetada! Subiste de nível — vamos lapidar atributos e magias."
                                : "SYRAA: cada ponto investido reescreve a tua força em combate. Escolhe com ousadia.",
                            stepIndex == 0
                                ? "SYRAA: ascending energy detected! You leveled up — let's sculpt your stats and skills."
                                : "SYRAA: every point you spend right now reshapes your combat power. Choose boldly.",
                            stepIndex == 0
                                ? "SYRAA : montée en puissance détectée ! Sculptons vos attributs et vos sorts."
                                : "SYRAA : chaque point investi redéfinit votre puissance en combat.",
                            stepIndex == 0
                                ? "SYRAA: Aufstieg erkannt! Lass uns deine Attribute und Zauber formen."
                                : "SYRAA: Jeder investierte Punkt verändert deine Kampfkraft sofort.",
                            stepIndex == 0
                                ? "SYRAA：检测到跃升能量！您已升级——现在来雕琢您的属性与技能。"
                                : "SYRAA：您此刻分配的每一点都将重塑战斗潜能，请大胆抉择。",
                            stepIndex == 0
                                ? "SYRAA: تم رصد طاقة ارتقاء! لقد ارتفع مستواك — لنصقل خصائصك ومهاراتك."
                                : "SYRAA: كل نقطة تنفقها الآن تعيد تشكيل قوتك القتالية. اختر بجرأة."),
                        $"syraa_lvl_{Math.Max(0, stepIndex):00}");

                default: // PartnerAi
                    return new AnuAiGuideCompanionLine(
                        stepIndex == 0 || stepIndex >= 6 ? AnuAiGuideExpression.Proud : AnuAiGuideExpression.Tactical,
                        Pick(lang,
                            stepIndex == 0
                                ? "SYRAA: um novo aliado conectou-se ao seu núcleo! Vou ensinar como liderá-lo com perfeição."
                                : "SYRAA: aliados bem configurados dobram suas chances de vitória. Ajuste a IA do seu grupo aqui.",
                            stepIndex == 0
                                ? "SYRAA: um novo aliado ligou-se ao teu núcleo! Vou ensinar a liderá-lo com perfeição."
                                : "SYRAA: aliados bem configurados duplicam as tuas hipóteses de vitória.",
                            stepIndex == 0
                                ? "SYRAA: a new ally just synced to your core! Let me show you how to command them like a legend."
                                : "SYRAA: well-tuned allies double your odds of survival. Refine their combat AI right here.",
                            stepIndex == 0
                                ? "SYRAA : un nouvel allié vient de se synchroniser ! Apprenons à le diriger parfaitement."
                                : "SYRAA : une IA bien réglée double vos chances de victoire.",
                            stepIndex == 0
                                ? "SYRAA: Ein neuer Verbündeter ist synchronisiert! Ich zeige dir die optimale Führung."
                                : "SYRAA: Eine gut eingestellte KI verdoppelt deine Siegchancen.",
                            stepIndex == 0
                                ? "SYRAA：新伙伴已与您的核心同步！让我教您如何完美指挥队友。"
                                : "SYRAA：精心调校的伙伴 AI 能让您的胜率翻倍。",
                            stepIndex == 0
                                ? "SYRAA: تم ربط حليف جديد بنواتك! سأعلّمك كيف تقوده بإتقان."
                                : "SYRAA: ضبط ذكاء الحلفاء جيداً يضاعف فرص انتصارك."),
                        $"syraa_party_{Math.Max(0, stepIndex):00}");
            }
        }
    }
}
