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
        PartnerAi = 3,
        TerraNovaRts = 4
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
    /// Catálogo central puro (Core) de SYRON — IA Primordial de ANU, guia oficial de todos os tutoriais do jogo.
    /// Contém identidade visual, chaves de voz (<c>syraa_anu_ai</c>), 8 passos interativos do Modo Nave (Avião)
    /// e falas contextuais para os demais tutoriais nos 7 idiomas oficiais (BR, PT, EN, FR, AL, CH, AR).
    /// Zero emojis Unicode / glifos-tofu (compatível com NoBrokenUnicodeIconsInUiTests).
    /// </summary>
    public static class AnuAiGuideTutorialCatalog
    {
        public const string GuideId = "syraa_anu_ai";
        public const string GuideName = "SYRON";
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
                    "SYRON  ·  IA PRIMORDIAL DE ANU  ·  INSTRUÇÃO DE VOO",
                    "SYRON  ·  IA PRIMORDIAL DE ANU  ·  INSTRUÇÃO DE VOO",
                    "SYRON  ·  PRIMORDIAL AI OF ANU  ·  FLIGHT BRIEFING",
                    "SYRON  ·  IA PRIMORDIALE D'ANU  ·  BRIEFING DE VOL",
                    "SYRON  ·  UR-KI VON ANU  ·  FLUGEINWEISUNG",
                    "SYRON  ·  阿努原初人工智能  ·  飞行简报",
                    "SYRON  ·  الذكاء البدائي لأنو  ·  إيجاز الطيران"),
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
                    "VOLTAR AO GUIA SYRON",
                    "VOLTAR AO GUIA SYRON",
                    "BACK TO SYRON GUIDE",
                    "RETOUR AU GUIDE SYRON",
                    "ZURÜCK ZU SYRON",
                    "返回 SYRON 引导",
                    "العودة إلى دليل SYRON"),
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
                            "Eu sou SYRON, o oráculo primordial forjado em cristal de ANU. É um prazer finalmente sentir você no comando desta ponte, Comandante. Antes de enfrentarmos o vácuo, vou guiar cada sistema da sua nave — começando pela sensibilidade de curva logo abaixo. Ajuste ao seu toque e, quando estiver pronto, avance.",
                            "Eu sou SYRON, o oráculo primordial forjado em cristal de ANU. É um prazer finalmente sentir-te no comando desta ponte, Comandante. Antes de enfrentarmos o vazio, vou guiar cada sistema da tua nave — começando pela sensibilidade de curva logo abaixo. Ajusta ao teu toque e avança quando estiveres pronto.",
                            "I am SYRON, the primordial crystal-forged AI of ANU. It is a rare pleasure to finally feel you commanding this bridge, Commander. Before we pierce the void, I will walk you through every ship system — starting with steering sensitivity right below. Tune it to your touch, then advance whenever you are ready.",
                            "Je suis SYRON, l'oracle primordial forgé en cristal par ANU. Quel plaisir de vous sentir enfin aux commandes de cette passerelle, Commandant. Avant de plonger dans le vide, je vais vous guider sur chaque système du vaisseau — en commençant par la sensibilité juste en dessous.",
                            "Ich bin SYRON, der kristallgeschmiedete Ur-Mentor von ANU. Es ist mir eine Freude, dich endlich auf dieser Brücke zu spüren, Kommandant. Bevor wir in die Leere vorstoßen, führe ich dich durch jedes System — beginnend mit der Steuerempfindlichkeit direkt hier unten.",
                            "我是 SYRON，由阿努以源初水晶锻造的次世代人工智能。很高兴终于能在舰桥上感知到您的指挥，指挥官。在冲入深空之前，我将逐一为您讲解飞船的每一套系统——首先从下方的转向灵敏度校准开始。",
                            "أنا SYRON، الذكاء الاصطناعي البدائي المصنوع من بلورات أنو. يسعدني أخيراً أن أشعر بقيادتك لهذا الجسر أيها القائد. قبل أن نخوض غمار الفراغ، سأرشدك عبر كل أنظمة السفينة — بدءاً من حساسية التوجيه أدناه."),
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
                            "I tuned your reactors for smooth, progressive thrust — cruising up to 240 meters per second and shattering 420 with Ion Turbo on key B! Need to kill momentum before docking? Tap X to brake hard. Press U anytime for the Propulsion Console.",
                            "J'ai calibré vos réacteurs pour une poussée progressive et fluide — jusqu'à 240 mètres par seconde en croisière et 420 avec le Turbo Ionique sur B ! Pour couper l'inertie avant l'arrimage, appuyez sur X. Touche U pour la Console de Propulsion.",
                            "Deine Reaktoren liefern nun geschmeidigen Schub — bis 240 Meter pro Sekunde Reisegeschwindigkeit und 420 mit Ionen-Turbo auf B! Zum Abbremsen vor dem Andocken X drücken. U öffnet die Antriebskonsole.",
                            "我已将您的反应堆调校为丝滑的渐进推进——巡航极速高达 240 米每秒，按下 B 开启离子涡轮更可突破 420 米每秒！停靠前需要紧急制动？按 X 即可。按 U 可随时打开推进控制台。",
                            "لقد ضبطتُ مفاعلاتك لدفع تدريجي وسلس — سرعة إبحار تصل إلى 240 متراً في الثانية وتصل إلى 420 بالتيربو الأيوني عبر B! أوقف القصور الذاتي قبل الرسو بالمفتاح X، وافتح وحدة الدفع بالمفتاح U."),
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
                            "Now for my favorite part: firepower. Left-click or 1 fires your Continuous Laser; 2 launches Guided Missiles; 3 raises your Force Shield; 4 fires Warp Surge; 5 engages Regen AI; 6 activates Quantum Warp; 7 drops a Space Mine and H detonates them all! Tap any arsenal key to arm the firing matrix.",
                            "Et maintenant, ma partie préférée : la puissance de feu. Clic gauche ou 1 tire le Laser Continu ; 2 lance les Missiles Guidés ; 3 lève le Bouclier ; 4 active le Turbo ; 5 active l'IA de Régénération ; 6 lance le Saut Quantique ; 7 pose une Mine et H la fait exploser !",
                            "Nun mein Lieblingsteil: Feuerkraft. Linksklick oder 1 feuert den Dauerlaser, 2 Lenkraketen, 3 Schutzschild, 4 Warpschub, 5 Regen-KI, 6 Quantensprung, 7 Weltraummine und H sprengt sie! Drücke eine Waffentaste.",
                            "现在是我最喜欢的部分：火力展示。左键或 1 持续激光；2 制导导弹；3 力场护盾；4 跃迁加速；5 再生 AI；6 量子跃迁；7 太空水雷，按 H 一键引爆！按下任意武装键即可校验。",
                            "والآن إلى جزئي المفضل: القوة النارية. النقر الأيسر أو 1 يطلق الليزر المستمر؛ 2 صواريخ موجهة؛ 3 درع القوة؛ 4 اندفاع التيربو؛ 5 ذكاء التجديد؛ 6 القفز الكمي؛ 7 لغم فضائي وH تفجيره! اضغط أي مفتاح سلاح الآن."),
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
                            "Getting lost does not suit you. Press M to expand the Star Atlas, R to lock the nearest threat, V to toggle my smart AI Aim Assist, and TAB to tear through space in Quantum Warp toward your selected planet. Try any navigation key now.",
                            "Se perdre ne vous ressemble pas. Utilisez M pour l'Atlas Stellaire, R pour verrouiller la cible, V pour activer mon Aide à la Visée IA et TAB pour le Saut Quantique vers la planète sélectionnée. Testez une touche maintenant.",
                            "Sich zu verirren passt nicht zu dir. M öffnet den Sternenatlas, R erfasst das nächste Ziel, V aktiviert meine Ziel-KI und TAB startet den Quantensprung zum gewählten Planeten. Teste jetzt eine Navigationstaste.",
                            "迷失星海可不符合您的风格。按 M 展开星图，R 锁定威胁目标，V 切换我的智能辅助瞄准，按 TAB 启动量子跃迁直达目标星球。现在试按任意导航键。",
                            "الضياع بين النجوم لا يليق بك. اضغط M لفتح أطلس النجوم، R لتثبيت أقرب تهديد، V لتفعيل التصويب الذكي، وTAB للقفز الكمي نحو الكوكب المحدد. جرّب أحد هذه المفاتيح الآن."),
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
                            "You never fly alone. Press F1 to focus your escorts on your target, F2 to form a protective escort dome, or F3 for free-hunt assault. When you approach a planet or the Mothership, press F to dock or board safely. Test one fleet order now.",
                            "Vous ne volez jamais seul. F1 concentre le feu allié sur votre cible, F2 forme un dôme d'escorte, et F3 lance la chasse libre. Près d'une planète ou du Vaisseau-Mère, appuyez sur F pour vous arrimer.",
                            "Du fliegst niemals allein. F1 bündelt das Feuer auf dein Ziel, F2 bildet einen Schutzschirm, F3 befiehlt freie Jagd. In der Nähe eines Planeten oder des Mutterschiffs drücke F zum Andocken.",
                            "您从不孤军奋战。按 F1 令护航舰队集火目标，F2 结成护盾阵列，F3 自由猎杀。靠近星球或母舰时，按 F 即可安全停靠或登舰。现在试按任意指令键。",
                            "أنت لا تطير وحدك أبداً. اضغط F1 لتركيز نيران المرافقين، وF2 لتشكيل قبة حماية، وF3 للهجوم الحر. وعند الاقتراب من كوكب أو السفينة الأم اضغط F للرسو. جرّب أمراً الآن."),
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
        /// Quantidade oficial de passos de cada tutorial acompanhado pelo guia SYRON.
        /// </summary>
        public static int GetCompanionStepCount(AnuAiCompanionTutorialId tutorial)
        {
            switch (tutorial)
            {
                case AnuAiCompanionTutorialId.Gameplay: return 12;
                case AnuAiCompanionTutorialId.GlobalChat: return 13;
                case AnuAiCompanionTutorialId.LevelUpPoints: return 17;
                case AnuAiCompanionTutorialId.PartnerAi: return 7;
                case AnuAiCompanionTutorialId.TerraNovaRts: return 5;
                default: return 0;
            }
        }

        /// <summary>
        /// Falas contextuais do guia SYRON acopladas aos 5 tutoriais acompanhados do jogo
        /// (Jogabilidade, Chat Global, Pontos de Nível, IA da Party e Terra Nova RTS) nos 7 idiomas oficiais.
        /// Zero prefixo "SYRON:", zero colchetes de atalho e zero duplicatas dentro do mesmo tutorial e idioma.
        /// </summary>
        public static AnuAiGuideCompanionLine GetCompanionLine(
            AnuAiCompanionTutorialId tutorial,
            int stepIndex,
            GameLanguage lang)
        {
            int count = GetCompanionStepCount(tutorial);
            if (count > 0)
            {
                if (stepIndex < 0) stepIndex = 0;
                if (stepIndex >= count) stepIndex = count - 1;
            }
            else
            {
                stepIndex = 0;
            }

            switch (tutorial)
            {
                case AnuAiCompanionTutorialId.Gameplay:
                    return GetGameplayCompanionLine(stepIndex, lang);
                case AnuAiCompanionTutorialId.GlobalChat:
                    return GetGlobalChatCompanionLine(stepIndex, lang);
                case AnuAiCompanionTutorialId.LevelUpPoints:
                    return GetLevelUpPointsCompanionLine(stepIndex, lang);
                case AnuAiCompanionTutorialId.PartnerAi:
                    return GetPartnerAiCompanionLine(stepIndex, lang);
                case AnuAiCompanionTutorialId.TerraNovaRts:
                    return GetTerraNovaRtsCompanionLine(stepIndex, lang);
                default:
                    return GetPartnerAiCompanionLine(0, lang);
            }
        }

        private static AnuAiGuideCompanionLine GetGameplayCompanionLine(int stepIndex, GameLanguage lang)
        {
            AnuAiGuideExpression expr = stepIndex == 0
                ? AnuAiGuideExpression.Idle
                : (stepIndex >= 11 ? AnuAiGuideExpression.Proud : AnuAiGuideExpression.Tactical);
            string audioId = stepIndex >= 11 ? "syraa_gp_summary" : $"syraa_gp_step_{stepIndex:00}";
            string line;

            switch (stepIndex)
            {
                case 0:
                    line = Pick(lang,
                        "Eu sou SYRON, seu guia primordial de ANU. Comece dando alguns passos com as teclas WASD ou as Setas — aqui a movimentação é direta no teclado ou no analógico do controle, sem clique no chão. Quando quiser acelerar, segure Shift para correr e use Alt para esquivar.",
                        "Eu sou SYRON, o teu guia primordial de ANU. Começa por dar alguns passos com as teclas WASD ou as Setas — aqui o movimento faz-se diretamente no teclado ou no analógico, sem clique no chão. Quando quiseres acelerar, segura Shift para correr e usa Alt para esquivar.",
                        "I am SYRON, your primordial ANU guide. Start by taking a few steps with WASD or the Arrow keys — movement works strictly with keys or the controller stick, never clicking the ground. Hold Shift to sprint faster and press Alt to dodge.",
                        "Je suis SYRON, votre guide primordial d'ANU. Commencez par faire quelques pas avec WASD ou les flèches directionnelles — le déplacement se fait uniquement au clavier ou au stick, sans clic au sol. Maintenez Shift pour courir et appuyez sur Alt pour esquiver.",
                        "Ich bin SYRON, dein Ur-Mentor von ANU. Beginne mit ein paar Schritten über WASD oder die Pfeiltasten — bewegt wird ausschließlich per Tastatur oder Stick, nicht per Bodenklick. Halte Shift zum Sprinten und drücke Alt zum Ausweichen.",
                        "我是 SYRON，您的阿努原初向导。先用 WASD 或方向键走几步吧——这里只能用键盘或手柄摇杆移动，无法点击地面行走。按住 Shift 可以疾跑，按下 Alt 可以快速闪避。",
                        "أنا SYRON، مرشدك البدائي من أنو. ابدأ ببعض الخطوات باستخدام مفاتيح WASD أو الأسهم، فالحركة هنا بالمفاتيح أو عصا التحكم فقط دون النقر على الأرض. اضغط مطولاً على Shift للجري واضغط Alt للمراوغة.");
                    break;
                case 1:
                    line = Pick(lang,
                        "Agora teste a câmera ao redor do herói: segure Ctrl e mova o mouse, arraste com o botão direito ou use as teclas Q e E para girar em trezentos e sessenta graus. No controle, o analógico direito e o botão do meio também giram a visão.",
                        "Agora testa a câmara à volta do herói: segura Ctrl e move o rato, arrasta com o botão direito ou usa as teclas Q e E para rodar em trezentos e sessenta graus. No comando, o analógico direito e o botão do meio também rodam a visão.",
                        "Now orbit the camera around your hero: hold Ctrl and move the mouse, drag with the right mouse button, or press Q and E to rotate a full three hundred and sixty degrees. On a controller, the right stick and middle-mouse drag rotate too.",
                        "Faites maintenant pivoter la caméra autour de votre héros : maintenez Ctrl en bougeant la souris, maintenez le clic droit ou appuyez sur Q et E pour tourner à trois cent soixante degrés. À la manette, le stick droit et le clic molette pivotent aussi.",
                        "Drehe jetzt die Kamera um deinen Helden: Halte Strg und bewege die Maus, ziehe mit der rechten Maustaste oder nutze Q und E für volle dreihundertsechzig Grad. Mit dem Controller drehen auch der rechte Stick und die mittlere Maustaste.",
                        "现在来旋转视角：按住 Ctrl 移动鼠标、按住鼠标右键拖动，或按 Q 和 E 即可围绕英雄进行三百六十度自由旋转。手柄右摇杆和鼠标中键拖动同样可以转动镜头。",
                        "الآن جرّب تدوير الكاميرا حول البطل: اضغط مطولاً على Ctrl مع تحريك الفأرة، أو اسحب بزر الفأرة الأيمن، أو استخدم Q وE للدوران بزاوية ثلاثمئة وستين درجة. في يد التحكم تدير العصا اليمنى والزر الأوسط الكاميرا أيضاً.");
                    break;
                case 2:
                    line = Pick(lang,
                        "Role a roda do mouse para aproximar ou afastar a câmera. Segure Ctrl com o mouse ou arraste o botão direito para cima e para baixo para inclinar o ângulo, e aperte Home para voltar à visão padrão. No controle, clique no analógico direito para centralizar.",
                        "Roda a roda do rato para aproximar ou afastar a câmara. Segura Ctrl com o rato ou arrasta o botão direito para cima e para baixo para inclinar o ângulo, e prime Home para voltar à visão padrão. No comando, clica no analógico direito para centrar.",
                        "Scroll the mouse wheel to zoom closer or farther out. Hold Ctrl with the mouse or right-drag up and down to tilt the angle, and press Home to snap back to the default view. On a controller, click the right stick to reset the camera.",
                        "Faites défiler la molette pour zoomer ou dézoomer. Maintenez Ctrl avec la souris ou glissez le clic droit vers le haut ou le bas pour incliner l'angle, puis appuyez sur Home pour retrouver la vue par défaut. À la manette, cliquez sur le stick droit.",
                        "Scrolle mit dem Mausrad zum Heran- oder Herauszoomen. Halte Strg mit der Maus oder ziehe rechts hoch und runter zum Neigen, und drücke Pos1 für den Standardwinkel. Am Controller setzt ein Klick auf den rechten Stick die Kamera zurück.",
                        "滚动鼠标滚轮可以拉近或拉远镜头。按住 Ctrl 加鼠标或右键上下拖动可调节俯仰角，按 Home 键即可恢复默认背后视角。手柄按下右摇杆同样能重置镜头。",
                        "مرّر عجلة الفأرة للتقريب أو الإبعاد. اضغط مطولاً على Ctrl مع الفأرة أو اسحب الزر الأيمن للأعلى والأسفل لإمالة الزاوية، واضغط Home للعودة للمنظور الافتراضي. في يد التحكم انقر العصا اليمنى لإعادة الضبط.");
                    break;
                case 3:
                    line = Pick(lang,
                        "Em campo aberto, velocidade salva vidas. Segure Shift enquanto caminha para correr mais rápido, e toque em Alt para dar uma esquiva ágil longe dos golpes inimigos. E lembre-se: Ctrl com o mouse continua girando a câmera a qualquer instante.",
                        "Em campo aberto, a velocidade salva vidas. Segura Shift enquanto caminhas para correr mais depressa, e toca em Alt para dar uma esquiva ágil longe dos golpes inimigos. E lembra-te: Ctrl com o rato continua a rodar a câmara a qualquer momento.",
                        "In open terrain, speed saves lives. Hold Shift while walking to run faster, and tap Alt for a brisk dodge away from incoming strikes. Remember that holding Ctrl with the mouse keeps orbiting the camera whenever you need.",
                        "En terrain ouvert, la vitesse sauve la vie. Maintenez Shift en marchant pour courir plus vite, et appuyez sur Alt pour effectuer une esquive rapide face aux coups ennemis. Ctrl avec la souris reste disponible pour ajuster la caméra.",
                        "Auf offenem Feld rettet Tempo Leben. Halte Shift beim Gehen, um schneller zu rennen, und tippe Alt für eine flotte Ausweichrolle weg von feindlichen Angriffen. Strg mit der Maus dreht die Kamera weiterhin jederzeit.",
                        "在开阔地带，速度就是生存关键。行走时按住 Shift 可以疾跑加速，轻按 Alt 能施展迅速闪避躲开攻击。随时配合 Ctrl 加鼠标依然可以自由调整视角。",
                        "في الساحات المفتوحة السرعة تنقذ حياتك. اضغط مطولاً على Shift أثناء المشي للجري السريع، وانقر Alt لتنفيذ مراوغة خاطفة بعيداً عن ضربات العدو. ولا تنسَ أن Ctrl مع الفأرة يواصل تدوير الكاميرا دائماً.");
                    break;
                case 4:
                    line = Pick(lang,
                        "Hora de lutar! Clique em um inimigo ou aperte Espaço para atacar. Você pode segurar Espaço ou ligar o medalhão Auto Ataque à esquerda das habilidades para bater continuamente. E use Caps Lock ou o botão Mouse 4 para trocar de alvo rapidamente.",
                        "Hora de lutar! Clica num inimigo ou prime Espaço para atacar. Podes segurar Espaço ou ligar o medalhão Auto Ataque à esquerda das habilidades para atacar continuamente. Usa Caps Lock ou o botão Mouse 4 para trocar de alvo depressa.",
                        "Time to fight! Click an enemy or press Space to attack. Hold Space or toggle the Auto Attack medallion left of your skills to strike continuously. Press Caps Lock or Mouse 4 anytime to cycle to the nearest target.",
                        "À l'attaque ! Cliquez sur un ennemi ou appuyez sur Espace pour frapper. Maintenez Espace ou activez le médaillon Auto-Attaque à gauche des compétences pour attaquer en continu. Appuyez sur Verr Maj ou Bouton Souris 4 pour changer de cible.",
                        "Zeit für den Kampf! Klicke einen Gegner an oder drücke Leertaste zum Angreifen. Halte Leertaste oder aktiviere das Auto-Angriff-Medaillon links neben den Fertigkeiten für Dauerangriffe. Feststelltaste oder Maustaste 4 wechselt das Ziel.",
                        "战斗开始！点击敌人或按空格键即可攻击。按住空格键，或开启技能栏左侧的自动攻击徽章，就能持续作战。按 Caps Lock 或鼠标侧键 4 可以快速切换最近的目标。",
                        "حان وقت القتال! انقر على عدو أو اضغط المسافة للهجوم. يمكنك الضغط مطولاً على المسافة أو تفعيل شعار الهجوم التلقائي يسار المهارات للقتال المستمر. واستخدم Caps Lock أو زر الفأرة الرابع لتبديل الهدف.");
                    break;
                case 5:
                    line = Pick(lang,
                        "Use as teclas de 1 a 8 para lançar as habilidades da barra inferior. Um clique direito curto no mundo dispara a segunda habilidade. Quer reorganizar? Clique com o botão direito em qualquer slot da barra para trocar a magia equipada.",
                        "Usa as teclas de 1 a 8 para lançar as habilidades da barra inferior. Um clique direito curto no mundo dispara a segunda habilidade. Queres reorganizar? Clica com o botão direito em qualquer slot da barra para trocar a magia equipada.",
                        "Use keys 1 through 8 to cast skills from the bottom bar. A quick right-click in the world fires skill 2 directly. Want to rearrange things? Right-click any slot along the bottom bar to swap its assigned skill.",
                        "Utilisez les touches 1 à 8 pour lancer les compétences de la barre inférieure. Un clic droit bref dans le monde active directement la compétence 2. Pour réorganiser, faites un clic droit sur n'importe quel emplacement de la barre.",
                        "Nutze die Tasten 1 bis 8 für die Fertigkeiten in der unteren Leiste. Ein kurzer Rechtsklick in die Spielwelt löst Fertigkeit 2 aus. Zum Umbelegen klicke einfach mit der rechten Maustaste auf einen beliebigen Leistenplatz.",
                        "使用数字键 1 到 8 施放底部技能栏的技能。在场景中短按右键可直接施放 2 号技能。想调整布局？右键点击技能栏中的任意格子，即可更换已装配的技能。",
                        "استخدم المفاتيح من 1 إلى 8 لإطلاق مهارات الشريط السفلي. النقر الأيمن القصير في العالم يُطلق المهارة الثانية مباشرة. لإعادة الترتيب، انقر بالزر الأيمن على أي خانة في الشريط لتبديل المهارة.");
                    break;
                case 6:
                    line = Pick(lang,
                        "Logo acima das habilidades ficam seus cinco atalhos rápidos de poção: R, T, G, V e F4. Clique em um slot para beber na hora, ou com o botão direito para trocar o frasco. Pelo Inventário na tecla I, você também escolhe Uso Rápido em qualquer poção, e a bolsa fica bem ao lado.",
                        "Logo acima das habilidades ficam os teus cinco atalhos rápidos de poção: R, T, G, V e F4. Clica num slot para beber na hora, ou com o botão direito para trocar o frasco. No Inventário na tecla I, também podes escolher Uso Rápido em qualquer poção, e a bolsa fica mesmo ao lado.",
                        "Right above your skills sit five quick potion slots bound to R, T, G, V, and F4. Click a slot to drink immediately, or right-click it to swap the item. Inside your Inventory on key I, you can also send any potion to Quick Use, and the bag button sits right beside them.",
                        "Juste au-dessus de vos compétences se trouvent cinq emplacements rapides de potions : R, T, G, V et F4. Cliquez pour boire immédiatement, ou clic droit pour changer la fiole. Dans l'Inventaire sur I, l'option Utilisation Rapide permet aussi de les placer.",
                        "Direkt über deinen Fertigkeiten liegen fünf Schnelltrankplätze: R, T, G, V und F4. Ein Klick trinkt sofort, ein Rechtsklick tauscht den Trank. Im Inventar auf Taste I kannst du Tränke ebenfalls dem Schnellzugriff zuweisen.",
                        "技能栏正上方有五个快捷药水格，对应按键 R、T、G、V 和 F4。左键点击立即饮用，右键点击即可更换物品。打开背包 I 后，也可以通过快捷使用选项放入，背包按钮就在旁边。",
                        "فوق مهاراتك مباشرة توجد خمس خانات سريعة للجرعات: R وT وG وV وF4. انقر للشرب فوراً، أو انقر بالزر الأيمن لتبديل الجرعة. ومن الحقيبة بالمفتاح I يمكنك أيضاً إرسال أي جرعة للاستخدام السريع.");
                    break;
                case 7:
                    line = Pick(lang,
                        "Aproxime-se de baús, moradores, portais, pilares ou checkpoints. Sempre que algo puder ser ativado, o aviso da tecla F sobe acima das suas barras de vida e mana — basta apertar F ou Enter para interagir e colher recompensas.",
                        "Aproxima-te de baús, habitantes, portais, pilares ou checkpoints. Sempre que algo puder ser ativado, o aviso da tecla F surge acima das tuas barras de vida e mana — basta premir F ou Enter para interagir e recolher recompensas.",
                        "Step close to chests, NPCs, portals, pillars, or checkpoints. Whenever something interactive is within reach, the F prompt rises right above your health and mana bars — just press F or Enter to interact and claim what awaits.",
                        "Approchez-vous des coffres, personnages, portails, piliers ou points de contrôle. Dès qu'un élément est à portée, l'invite F apparaît au-dessus de vos barres de vie et de mana — appuyez sur F ou Entrée pour interagir.",
                        "Geh nah an Truhen, NPCs, Portale, Säulen oder Checkpoints heran. Sobald etwas erreichbar ist, erscheint der Hinweis F über deinen Lebens- und Manaleisten — drücke einfach F oder Enter zum Interagieren.",
                        "靠近宝箱、NPC、传送门、石柱或检查点时，只要进入可互动范围，血量与法力条上方就会出现 F 提示。按下 F 或回车键即可轻松互动并领取奖励。",
                        "اقترب من الصناديق أو الشخصيات أو البوابات أو الأعمدة أو نقاط الحفظ. كلما كان هناك عنصر متاح للتفاعل، يظهر تنبيه F فوق شريطَي الصحة والمانا، فاضغط F أو Enter للتفاعل.");
                    break;
                case 8:
                    line = Pick(lang,
                        "Clique no cartão do herói no topo esquerdo ou use as teclas rápidas: I abre o Inventário dez por oito, C a Ficha, O os Equipamentos, K a Árvore de Habilidades, P os Atributos e F6 o painel de Clã. Lá dentro, Q e E trocam de aba e o botão direito equipa ou usa itens.",
                        "Clica no cartão do herói no topo esquerdo ou usa as teclas rápidas: I abre o Inventário dez por oito, C a Ficha, O os Equipamentos, K a Árvore de Habilidades, P os Atributos e F6 o painel de Clã. Lá dentro, Q e E trocam de separador e o botão direito equipa ou usa itens.",
                        "Click your hero card at the top left or use the quick keys: I opens your ten-by-eight Inventory, C the Hero Sheet, O Equipment, K Skills, P Attributes, and F6 your Clan panel. Inside, Q and E switch tabs and right-click uses or equips items.",
                        "Cliquez sur la carte de votre héros en haut à gauche ou utilisez : I pour l'Inventaire dix par huit, C la Fiche, O l'Équipement, K les Compétences, P les Attributs et F6 le Clan. À l'intérieur, Q et E changent d'onglet et le clic droit équipe ou utilise.",
                        "Klicke oben links auf deine Heldenkarte oder nutze: I für das Zehn-mal-Acht-Inventar, C den Heldenbogen, O Ausrüstung, K Fertigkeiten, P Attribute und F6 den Clan. Darin wechseln Q und E die Reiter, und Rechtsklick rüstet aus.",
                        "点击左上角的英雄卡片，或使用快捷键：I 打开十乘八背包，C 角色面板，O 装备，K 技能树，P 属性，F6 公会面板。在面板内可用 Q 和 E 切换分页，右键点击即可使用或穿戴物品。",
                        "انقر بطاقة البطل أعلى اليسار أو استخدم المفاتيح السريعة: I للحقيبة، C لصحيفة البطل، O للعتاد، K للمهارات، P للخصائص، وF6 للعشيرة. بالداخل يبدّل Q وE التبويبات والنقر الأيمن يستخدم أو يجهز العناصر.");
                    break;
                case 9:
                    line = Pick(lang,
                        "No lado direito ficam o Minimapa — N alterna e M expande — e as Crônicas de ANU na tecla J. O Bestiário pode ser aberto pelo menu, Y ajusta a inteligência dos parceiros e Esc abre as Configurações ou fecha o painel aberto. Lá você revê este guia quando quiser.",
                        "No lado direito ficam o Minimapa — N alterna e M expande — e as Crónicas de ANU na tecla J. O Bestiário pode ser aberto pelo menu, Y ajusta a inteligência dos parceiros e Esc abre as Definições ou fecha o painel aberto. Lá podes rever este guia quando quiseres.",
                        "On the right sit the Minimap — N toggles it and M expands it — alongside ANU Chronicles on J. You can open the Bestiary from the menu, press Y to tune partner AI, and Esc to open Settings or close active panels. You can always replay this guide from Settings.",
                        "Sur la droite se trouvent la Minicarte — N l'affiche et M l'agrandit — ainsi que les Chroniques d'ANU sur J. Le Bestiaire s'ouvre depuis le menu, Y gère l'IA des alliés et Échap ouvre les Paramètres ou ferme le panneau actif.",
                        "Rechts findest du die Minikarte — N schaltet um und M vergrößert — sowie die Chroniken von ANU auf J. Das Bestiarium öffnest du über das Menü, Y steuert die Partner-KI und Esc öffnet Einstellungen oder schließt geöffnete Fenster.",
                        "画面右侧是小地图（按 N 开关，按 M 展开）以及阿努编年史（按 J）。怪物图鉴可在菜单中打开，按 Y 调整伙伴 AI，按 Esc 打开设置或关闭当前面板，随时可在设置中重温本教程。",
                        "على اليمين تجد الخريطة المصغرة (N للتبديل وM للتوسيع) وسجلات أنو على J. يمكنك فتح موسوعة الوحوش من القائمة، وY لضبط ذكاء الرفاق، وEsc للإعدادات أو إغلاق النافذة المفتوحة حيث يمكنك إعادة الدليل.");
                    break;
                case 10:
                    line = Pick(lang,
                        "Último passo prático: aperte F5 a qualquer momento para abrir seus quatro slots de salvamento manual e proteger sua jornada. E sempre que ativar um Monólito de Checkpoint no mapa, seu ponto de retorno também é salvo automaticamente.",
                        "Último passo prático: prime F5 a qualquer momento para abrir os teus quatro slots de gravação manual e proteger a tua jornada. E sempre que ativares um Monólito de Checkpoint no mapa, o teu ponto de retorno também fica guardado automaticamente.",
                        "One last practical step: press F5 anytime to open your four manual save slots and keep your progress safe. Whenever you activate a Checkpoint Monolith on the map, your return point is also saved automatically.",
                        "Dernière étape pratique : appuyez sur F5 à tout moment pour ouvrir vos quatre emplacements de sauvegarde manuelle. Activer un Monolithe de Contrôle sur la carte sauvegarde aussi automatiquement votre point de retour.",
                        "Letzter praktischer Schritt: Drücke jederzeit F5 für deine vier manuellen Speicherplätze und sichere deinen Fortschritt. Jeder aktivierte Checkpoint-Monolith auf der Karte speichert deinen Rückkehrpunkt zusätzlich automatisch.",
                        "最后一步非常实用：随时按 F5 打开四个手动存档槽，安心保存您的冒险进度。此外，激活地图上的检查点石碑也会自动保存您的重生返回点。",
                        "آخر خطوة عملية: اضغط F5 في أي وقت لفتح أربع خانات للحفظ اليدوي وحماية تقدمك. كما أن تفعيل مسلات نقاط الحفظ في الخريطة يحفظ نقطة عودتك تلقائياً.");
                    break;
                default:
                    line = Pick(lang,
                        "Você já domina o essencial e mandou muito bem! Todos os atalhos de teclado e controle ficam reunidos neste cartão final. Se precisar relembrar alguma coisa depois, basta abrir Configurações e escolher Rever tutorial e atalhos.",
                        "Já dominas o essencial e estiveste muito bem! Todos os atalhos de teclado e comando ficam reunidos neste cartão final. Se precisares de relembrar algo mais tarde, basta abrir Definições e escolher Rever tutorial e atalhos.",
                        "You have mastered the essentials, and you did wonderfully! Every keyboard and controller shortcut stays collected right here on this summary card. Whenever you want a refresher later, open Settings and select Review tutorial and shortcuts.",
                        "Vous maîtrisez déjà l'essentiel, bravo ! Tous les raccourcis clavier et manette restent rassemblés ici. Si vous souhaitez les revoir plus tard, ouvrez simplement les Paramètres puis Revoir le tutoriel et les raccourcis.",
                        "Du beherrschst bereits alle Grundlagen — wirklich stark gemacht! Alle Tastatur- und Controller-Kürzel bleiben hier übersichtlich gespeichert. Zum Nachschlagen öffne später einfach die Einstellungen und wähle Tutorial und Kürzel ansehen.",
                        "您已经掌握了全部基础操作，表现非常出色！所有键盘与手柄快捷键都已汇总在这张总结卡片上。日后若想温故知新，只需打开设置并点击重温教程与快捷键即可。",
                        "لقد أتقنتَ الأساسيات وأدّيتَ ببراعة! ستبقى جميع اختصارات لوحة المفاتيح ويد التحكم مجمّعة هنا. متى احتجت لمراجعتها لاحقاً، افتح الإعدادات واختر مراجعة الدليل والاختصارات.");
                    break;
            }

            return new AnuAiGuideCompanionLine(expr, line, audioId);
        }

        private static AnuAiGuideCompanionLine GetGlobalChatCompanionLine(int stepIndex, GameLanguage lang)
        {
            AnuAiGuideExpression expr = stepIndex == 0
                ? AnuAiGuideExpression.Idle
                : (stepIndex >= 12 ? AnuAiGuideExpression.Proud : AnuAiGuideExpression.Tactical);
            string line;

            switch (stepIndex)
            {
                case 0:
                    line = Pick(lang,
                        "Este é o seu rádio com a galáxia! Na janela de chat você conversa com outros exploradores, anuncia itens para vender e fala em privado com o seu Clã. Vou apresentar cada pedaço dela com calma, e você pode pular este guia quando quiser.",
                        "Este é o teu rádio com a galáxia! Na janela de chat conversas com outros exploradores, anuncias itens para vender e falas em privado com o teu Clã. Vou apresentar cada parte com calma, e podes ignorar este guia quando quiseres.",
                        "This is your radio to the galaxy! Inside this chat window you can talk with other explorers, advertise items for sale, and speak privately with your Clan. I will introduce each part step by step, and you can skip anytime.",
                        "Voici votre radio vers la galaxie ! Dans cette fenêtre de chat, vous discutez avec les autres explorateurs, proposez vos objets à vendre et parlez en privé avec votre Clan. Je vais vous présenter chaque élément, étape par étape.",
                        "Das ist dein Funkgerät zur Galaxie! In diesem Chatfenster sprichst du mit anderen Entdeckern, bietest Gegenstände zum Verkauf an und redest privat mit deinem Clan. Ich stelle dir jeden Bereich Schritt für Schritt vor.",
                        "这就是您通往星海的无线电台！在聊天窗口中，您可以与其他探索者畅聊、发布出售物品，还能与公会成员私密沟通。我会逐一为您讲解，您随时可以跳过。",
                        "هذا هو جهاز الإرسال الخاص بك نحو المجرة! من خلال نافذة الدردشة هذه تتحدث مع المستكشفين الآخرين وتعرض العناصر للبيع وتتواصل سراً مع عشيرتك. سأشرح لك كل جزء خطوة بخطوة.");
                    break;
                case 1:
                    line = Pick(lang,
                        "Quer deixar a tela mais limpa? Segure e arraste a alça de pontinhos, ou as áreas vazias do cabeçalho e da faixa de título, para posicionar o chat onde preferir. A posição fica salva, e dois cliques rápidos devolvem tudo ao canto original.",
                        "Queres deixar o ecrã mais limpo? Segura e arrasta a pega de pontinhos, ou as áreas vazias do cabeçalho e da faixa de título, para colocar o chat onde preferires. A posição fica guardada, e dois cliques rápidos devolvem tudo ao canto original.",
                        "Want a cleaner layout? Hold and drag the dotted handle, or any empty area on the header and title strip, to place the chat wherever you like. Your position saves automatically, and double-clicking resets it back to its original corner.",
                        "Envie de dégager l'écran ? Maintenez et faites glisser la poignée pointillée, ou les zones vides de l'en-tête et du titre, pour placer le chat où vous voulez. La position est mémorisée et un double-clic le replace au coin d'origine.",
                        "Möchtest du das Bild freier halten? Ziehe den gepunkteten Griff oder leere Bereiche der Kopf- und Titelleiste, um den Chat beliebig zu verschieben. Die Position wird gespeichert und ein Doppelklick setzt ihn zurück.",
                        "想让画面更清爽？按住拖动虚点手柄或标题栏的空白区域，即可将聊天窗移到任意位置。位置会自动保存，双击这些区域可一键复位到原始角落。",
                        "هل تريد ترتيب الشاشة؟ اسحب المقبض المنقّط أو المساحات الفارغة في الرأس وشريط العنوان لنقل الدردشة أينما تشاء. يُحفظ الموقع تلقائياً، والنقر المزدوج يعيدها لزاويتها الأصلية.");
                    break;
                case 2:
                    line = Pick(lang,
                        "Você tem três canais nas abas: Chat é o global, que todos veem; Trade é o mercado espacial; e Clan é exclusivo do seu Clã. Quando chega mensagem num canal fechado, o número aparece ao lado do nome, e clicar numa aba também reabre o chat minimizado.",
                        "Tens três canais nos separadores: Chat é o global, que todos veem; Trade é o mercado espacial; e Clan é exclusivo do teu Clã. Quando chega mensagem num canal que não estás a ver, o número surge ao lado do nome, e clicar num separador também reabre o chat minimizado.",
                        "You have three channel tabs: Chat is global so every explorer sees it, Trade is the cosmic market, and Clan is private to your Clan. Unread counts appear beside the tab name, and clicking a tab also reopens a minimized chat.",
                        "Vous disposez de trois onglets : Chat est global et visible par tous, Trade est le marché cosmique, et Clan est privé à votre Clan. Les messages non lus s'affichent à côté de l'onglet, et un clic rouvre aussi le chat réduit.",
                        "Du hast drei Kanalreiter: Chat ist global für alle sichtbar, Trade ist der kosmische Markt und Clan gehört privat deinem Clan. Ungelesene Nachrichten erscheinen als Zahl am Reiter, und ein Klick öffnet auch den minimierten Chat.",
                        "您有三个频道标签：Chat 是全服探索者都能看到的世界频道，Trade 是宇宙交易市场，Clan 是公会专属私密频道。有未读消息时标签旁会显示数量，点击标签还能重新展开已收起的聊天窗。",
                        "لديك ثلاثة تبويبات للقنوات: Chat عالمي يراه الجميع، وTrade هو السوق الكوني، وClan قناة خاصة بعشيرتك. يظهر عدد الرسائل غير المقروءة بجانب التبويب، والنقر عليه يعيد فتح الدردشة المصغّرة أيضاً.");
                    break;
                case 3:
                    line = Pick(lang,
                        "Na aba Trade aparece a barra do mercado cósmico! O botão mais Item escolhe um item da sua mochila — cada clique passa ao próximo. Ao lado você define o preço em Soberanos, e o botão limpar remove a escolha. Ao enviar, é só um anúncio: a troca você combina diretamente com o comprador.",
                        "No separador Trade aparece a barra do mercado cósmico! O botão mais Item escolhe um item da tua mochila — cada clique passa ao próximo. Ao lado defines o preço em Soberanos, e o botão limpar remove a escolha. Ao enviar, é um anúncio: o acerto combinas diretamente com o outro jogador.",
                        "The cosmic market bar appears exclusively on the Trade tab! Click the plus Item button to cycle items from your bag, enter your price in Sovereigns beside it, and hit clear to remove it. Sending posts an advert only, so you arrange the actual handoff directly with the buyer.",
                        "La barre du marché cosmique apparaît uniquement dans l'onglet Trade ! Le bouton plus Item parcourt les objets de votre sac, vous fixez ensuite le prix en Souverains et effacez si besoin. L'envoi publie une annonce : l'échange se conclut directement avec l'acheteur.",
                        "Die Markt-Leiste erscheint nur im Trade-Reiter! Der Knopf plus Item wählt einen Gegenstand aus deinem Rucksack, daneben legst du den Preis in Souveränen fest und löschst ihn bei Bedarf. Gesendet wird nur eine Anzeige — den Handel vereinbarst du direkt mit dem Käufer.",
                        "Trade 交易标签页会显示专属市场栏！点击添加物品按钮可循环挑选背包里的物品，在旁边填写主权币价格，不需要时可点清除。发送的是交易公告，实际交割需与对方玩家自行约定。",
                        "يظهر شريط السوق الكوني حصراً في تبويب Trade! اختر عنصراً من حقيبتك بزر إضافة عنصر، وحدّد السعر بعملة السيادة بجانبه، وأزله عند الحاجة. الإرسال مجرد إعلان، ويتم الاتفاق والتسليم مباشرة مع اللاعب الآخر.");
                    break;
                case 4:
                    line = Pick(lang,
                        "O canal Clan é totalmente privado: só os membros do seu Clã conseguem ler e escrever aqui. Se você ainda não faz parte de um Clã, aparece o botão Abrir Quartel de Clãs para fundar ou entrar em um. Já com Clã, o título exibe a tag e o nome dele.",
                        "O canal Clan é totalmente privado: só os membros do teu Clã conseguem ler e escrever aqui. Se ainda não fazes parte de um Clã, surge o botão Abrir Quartel de Clãs para fundar ou entrar num. Já com Clã, o título mostra a tag e o nome.",
                        "The Clan channel is strictly private: only your Clan members can read and post here. If you have not joined a Clan yet, an Open Clan HQ button replaces the feed so you can found or join one. Once inside a Clan, the title displays its tag and name.",
                        "Le canal Clan est strictement privé : seuls vos membres peuvent y lire et écrire. Sans Clan, le bouton Ouvrir le Quartier des Clans remplace les messages pour en fonder ou en rejoindre un. Avec un Clan, le titre affiche son tag et son nom.",
                        "Der Clan-Kanal ist streng privat: Nur Clan-Mitglieder können hier lesen und schreiben. Ohne Clan erscheint der Knopf Clan-Hauptquartier öffnen zum Gründen oder Beitreten. Mit Clan zeigt der Titel dessen Tag und Namen.",
                        "Clan 频道完全私密，只有公会成员能够阅读和发言。若您尚未加入公会，聊天区会显示打开公会总部按钮，方便您创建或加入公会。加入后，标题栏会显示公会标签和名称。",
                        "قناة Clan خاصة تماماً؛ لا يقرأ ولا يكتب فيها إلا أعضاء عشيرتك. إن لم تكن ضمن عشيرة بعد، سيظهر زر فتح مقر العشائر لتأسيس عشيرة أو الانضمام إليها. ومع وجود عشيرة يظهر شعارها واسمها.");
                    break;
                case 5:
                    line = Pick(lang,
                        "O botão Clã abre o Quartel de Clãs a qualquer instante. Lá você pesquisa e entra em um Clã, funda o seu próprio, confere convites e gerencia os membros. Ele exibe o emblema e a tag quando você tem Clã, e fecha facilmente com Esc ou no botão Fechar.",
                        "O botão Clã abre o Quartel de Clãs a qualquer momento. Lá pesquisas e entras num Clã, fundas o teu próprio, vês convites e geres os membros. Mostra o emblema e a tag quando tens Clã, e fecha facilmente com Esc ou no botão Fechar.",
                        "The Clan button opens Clan HQ whenever you need it. Search for and join a Clan, found your own, review invitations, and track members and management. It shows your Clan emblem and tag once you belong to one, and closes with Esc or the Close button.",
                        "Le bouton Clan ouvre le Quartier des Clans à tout moment. Recherchez ou rejoignez un Clan, fondez le vôtre, consultez les invitations et gérez vos membres. Il affiche votre emblème et tag une fois membre, et se ferme avec Échap ou Fermer.",
                        "Die Clan-Schaltfläche öffnet jederzeit das Clan-Hauptquartier. Suche und tritt einem Clan bei, gründe deinen eigenen, prüfe Einladungen und verwalte Mitglieder. Mit Clan zeigt sie Emblem und Tag, und Esc oder Schließen beendet sie.",
                        "Clã 按钮可随时打开公会总部。在那里您可以搜索并加入公会、创建自己的公会、查看邀请并管理成员。加入公会后会显示徽章和标签，按 Esc 或关闭按钮即可退出。",
                        "يفتح زر العشيرة مقر العشائر في أي وقت، حيث تبحث عن عشيرة وتنضم إليها أو تؤسس عشيرتك وتتابع الدعوات وتدير الأعضاء. يعرض الشعار والوسم عند الانضمام ويُغلق بـ Esc أو زر الإغلاق.");
                    break;
                case 6:
                    line = Pick(lang,
                        "Fique de olho na etiqueta de conexão no topo. Quando mostra ponto verde e o número online, você está ligado ao servidor e todos os jogadores conectados veem suas mensagens. Se aparecer Local com ponto dourado, não há conexão no momento e o chat fica só no seu computador — mas ele tenta reconectar sozinho.",
                        "Fica atento à etiqueta de ligação no topo. Quando mostra ponto verde e o número online, estás ligado ao servidor e todos os jogadores conectados veem as tuas mensagens. Se aparecer Local com ponto dourado, não há ligação agora e o chat fica só neste computador — mas ele tenta religar sozinho.",
                        "Keep an eye on the connection tag at the top. A green dot with an online count means you are connected to the server and other players see your messages. Local with a gold dot means offline mode on this computer only, though the chat keeps retrying automatically.",
                        "Gardez un œil sur l'étiquette de connexion en haut. Un point vert avec le nombre en ligne indique une liaison active au serveur. Local avec un point doré signifie que le chat reste hors ligne sur votre ordinateur, mais il tente de se reconnecter seul.",
                        "Achte auf das Verbindungslabel oben. Ein grüner Punkt mit Spielerzahl bedeutet aktive Serververbindung. Lokal mit goldenem Punkt heißt Offline-Modus nur auf diesem Rechner — der Chat versucht jedoch automatisch, sich wieder zu verbinden.",
                        "请留意顶部的连接状态标签。绿点加在线人数表示已成功连接服务器，全服玩家都能看到您的发言；金点显示 Local 表示当前离线，消息仅在本机可见，但游戏会自动尝试重新连接。",
                        "راقب شارة الاتصال بالأعلى: النقطة الخضراء مع عدد المتصلين تعني أنك متصل بالخادم وتصل رسائلك للجميع. أما Local بالنقطة الذهبية فتعني وضع عدم الاتصال على جهازك فقط مع محاولات إعادة اتصال تلقائية.");
                    break;
                case 7:
                    line = Pick(lang,
                        "Estes dois botões cuidam do espaço na tela: o primeiro alterna entre o tamanho padrão e a janela ampliada, e o segundo esconde o chat em um pequeno ícone móvel que você clica para abrir ou arrasta para mover. Quando fica aberto sem uso, o chat sem fundo esmaece sozinho e volta ao passar o mouse ou clicar nele.",
                        "Estes dois botões cuidam do espaço no ecrã: o primeiro alterna entre o tamanho padrão e a janela ampliada, e o segundo esconde o chat num pequeno ícone móvel que clicas para abrir ou arrastas para mover. Quando fica aberto sem uso, o chat sem fundo desvanece sozinho e volta ao passar o rato ou clicar nele.",
                        "These two buttons manage screen space: the first toggles between default and enlarged size, and the second hides the chat into a compact movable icon you can click to reopen or drag anywhere. When idle, the frameless chat fades out automatically and wakes on hover or click.",
                        "Ces deux boutons gèrent l'espace à l'écran : le premier agrandit ou réduit la fenêtre, et le second masque le chat en une petite icône mobile à cliquer ou déplacer. Inactif, le chat sans cadre s'efface en fondu et réapparaît au survol ou au clic.",
                        "Diese zwei Knöpfe sparen Platz: Der erste schaltet zwischen normaler und vergrößerter Ansicht um, der zweite minimiert den Chat auf ein bewegliches Symbol. Im Leerlauf blendet sich der rahmenlose Chat sanft aus und erwacht bei Mauskontakt oder Klick.",
                        "这两个按钮方便您管理屏幕空间：第一个在默认大小与放大窗口间切换，第二个把聊天窗收起为可拖动的小图标，点击即可重新打开。闲置时无边框聊天窗会自动淡出，移入鼠标或点击即可唤醒。",
                        "هذان الزران يتحكمان في المساحة: الأول يبدّل بين الحجم العادي والمكبّر، والثاني يخفي الدردشة في أيقونة صغيرة قابلة للسحب والنقر. وعند الخمول تتلاشى النافذة تلقائياً وتعود عند تمرير الفأرة أو النقر عليها.");
                    break;
                case 8:
                    line = Pick(lang,
                        "A faixa de título sempre informa em qual canal você está falando e lembra de clicar no campo abaixo para digitar — e na aba Trade ela avisa para anexar um item logo abaixo. Você também pode segurar e arrastar essa faixa para mover a janela.",
                        "A faixa de título informa sempre em que canal estás a falar e lembra de clicar no campo abaixo para escrever — e no separador Trade avisa para anexar um item logo abaixo. Também podes segurar e arrastar esta faixa para mover a janela.",
                        "The title strip always tells you which channel you are in and reminds you to click the field below to type — switching to an item-attachment hint on the Trade tab. You can also drag right on this strip to reposition the window.",
                        "La barre de titre indique toujours votre canal actif et vous rappelle de cliquer dans le champ pour écrire — ou comment joindre un objet dans l'onglet Trade. Vous pouvez aussi la saisir pour déplacer toute la fenêtre.",
                        "Die Titelleiste zeigt stets deinen aktiven Kanal und erinnert daran, unten ins Feld zu klicken — im Trade-Reiter erscheint stattdessen der Hinweis zum Anhängen von Items. Du kannst die Leiste ebenfalls zum Verschieben ziehen.",
                        "标题条会随时显示您所在的当前频道，并提醒您点击下方输入框发言；切换到 Trade 交易频道时还会提示您在下方附加物品。您也可以直接拖动这条标题栏来移动窗口。",
                        "يوضح لك شريط العنوان دائماً القناة النشطة ويذكّرك بالنقر على الحقل بالأسفل للكتابة، ويتحوّل في تبويب Trade لتنبيه إرفاق عنصر بالأسفل. كما يمكنك سحبه لتحريك النافذة.");
                    break;
                case 9:
                    line = Pick(lang,
                        "Cada linha do histórico traz o horário, a tag do Clã e o nome de quem falou. Avisos do Sistema vêm do próprio jogo, e anúncios do Trade mostram uma etiqueta de item com o preço em Soberanos. Role a roda do mouse para ler mensagens antigas; novas mensagens levam você de volta ao final.",
                        "Cada linha do histórico traz a hora, a tag do Clã e o nome de quem falou. Avisos do Sistema vêm do próprio jogo, e anúncios do Trade mostram uma etiqueta de item com o preço em Soberanos. Roda a roda do rato para ler mensagens antigas; novas mensagens levam-te de volta ao fim.",
                        "Every line in the feed displays the time, Clan tag, and sender name. System entries are notices from the game itself, and Trade posts highlight an item tag with its Sovereign price. Scroll the mouse wheel to inspect older messages; incoming lines return you to the bottom.",
                        "Chaque message affiche l'heure, le tag du Clan et le nom de l'auteur. Les alertes Système viennent du jeu, et les offres Trade présentent une étiquette d'objet avec son prix en Souverains. Utilisez la molette pour remonter l'historique.",
                        "Jede Nachricht zeigt Uhrzeit, Clan-Tag und Namen. Systemmeldungen stammen direkt vom Spiel, und Trade-Einträge heben Gegenstand und Preis in Souveränen hervor. Scrolle mit dem Mausrad durch ältere Zeilen; neue bringen dich wieder nach unten.",
                        "每条消息都会显示时间、公会标签和发送者名称。系统消息来自游戏官方提示，交易消息会以标签展示物品与主权币价格。使用鼠标滚轮可以向上翻看历史记录，有新消息时会自动回到最新一条。",
                        "تعرض كل رسالة الوقت ووسم العشيرة واسم المرسل. رسائل النظام تأتي من اللعبة نفسها، وإعلانات Trade تعرض وسم العنصر وسعره بالسيادة. مرّر عجلة الفأرة لتصفح السجل وتعود القائمة للأسفل عند وصول رسالة جديدة.");
                    break;
                case 10:
                    line = Pick(lang,
                        "Para escrever, clique no campo de texto, digite até duzentos e oitenta caracteres e aperte Enter — ou clique em Enviar. Esc cancela sem mandar nada. Enquanto você digita, os atalhos do jogo ficam travados para não disparar nenhuma magia sem querer.",
                        "Para escrever, clica no campo de texto, escreve até duzentos e oitenta caracteres e prime Enter — ou clica em Enviar. Esc cancela sem mandar nada. Enquanto escreves, os atalhos do jogo ficam bloqueados para não disparar magias sem querer.",
                        "To write a message, click the input box, type up to two hundred and eighty characters, and press Enter — or click Send. Esc exits without posting. While you type, game hotkeys stay safely locked so no abilities fire by accident.",
                        "Pour écrire, cliquez dans la zone, tapez jusqu'à deux cent quatre-vingts caractères et validez avec Entrée ou Envoyer. Échap quitte sans envoyer. Pendant la saisie, les raccourcis du jeu sont verrouillés pour éviter tout geste involontaire.",
                        "Zum Schreiben klicke ins Eingabefeld, tippe bis zu zweihundertachtzig Zeichen und sende mit Enter oder Senden. Esc bricht ohne Versand ab. Beim Tippen bleiben Spieltasten sicher gesperrt, damit nichts versehentlich auslöst.",
                        "发言只需点击输入框，输入最多两百八十个字符，再按回车或点击发送即可。按 Esc 可取消并退出输入。打字期间游戏快捷键会自动锁定，避免误触技能。",
                        "للكتابة انقر خانة النص، اكتب حتى مئتين وثمانين حرفاً، ثم اضغط Enter أو انقر إرسال. المفتاح Esc يخرج دون إرسال، وتُقفل اختصارات اللعبة أثناء الكتابة لمنع تفعيل المهارات خطأً.");
                    break;
                case 11:
                    line = Pick(lang,
                        "Dica rápida de teclado: use os comandos barra chat, barra trade ou barra clan para trocar de canal sem o mouse — e se digitar a frase logo depois, ela já vai direto para aquele canal, como barra trade Vendo Katana. Também funcionam barra global, all, t, comercio, cla, c e g. E barra ajuda reabre este guia.",
                        "Dica rápida de teclado: usa os comandos barra chat, barra trade ou barra clan para mudar de canal sem o rato — e se escreveres a frase logo a seguir, ela vai direto para esse canal, como barra trade Vendo Katana. Também funcionam barra global, all, t, comercio, cla, c e g. E barra ajuda reabre este guia.",
                        "Quick keyboard shortcut: type slash chat, slash trade, or slash clan to switch channels without touching the mouse — add your message right after to post straight there, such as slash trade Selling Katana. Aliases like global, all, t, comercio, cla, c, and g work too, and slash ajuda replays this guide.",
                        "Astuce rapide au clavier : tapez slash chat, slash trade ou slash clan pour changer de canal sans la souris — ajoutez un texte à la suite pour l'y envoyer directement, comme slash trade Vends Katana. Les raccourcis global, all, t, comercio, cla, c et g fonctionnent aussi, ainsi que slash ajuda.",
                        "Schneller Tastentipp: Nutze Schrägstrich chat, trade oder clan zum Kanalwechsel ohne Maus — schreibst du direkt einen Text dahinter, landet er sofort dort, etwa trade Verkaufe Katana. Auch global, all, t, comercio, cla, c und g funktionieren, und ajuda öffnet dieses Tutorial erneut.",
                        "键盘快捷指令：输入斜杠 chat、trade 或 clan 可直接切换频道；在指令后紧接文字还能直接发到对应频道，例如 trade 出售武士刀。也支持 global、all、t、comercio、cla、c、g，输入 ajuda 即可重看引导。",
                        "اختصار سريع للوحة المفاتيح: اكتب شرطة مائلة مع chat أو trade أو clan للتبديل دون فأرة، وإضافة النص بعدها يرسله مباشرة لتلك القناة مثل trade أبيع كاتانا. وتعمل أيضاً global وall وt وcomercio وcla وc وg، وajuda لإعادة هذا الدليل.");
                    break;
                default:
                    line = Pick(lang,
                        "Tudo pronto para se comunicar entre as estrelas! Este botão de interrogação e o comando barra ajuda abrem este guia de novo sempre que você precisar. Bom papo e ótimos negócios, explorador!",
                        "Tudo pronto para comunicares entre as estrelas! Este botão de interrogação e o comando barra ajuda abrem este guia de novo sempre que precisares. Bom papo e ótimos negócios, explorador!",
                        "You are all set to talk across the stars! This question-mark button and the slash ajuda command reopen this guide whenever you need it. Enjoy the conversation and happy trading, explorer!",
                        "Vous êtes prêt à échanger à travers les étoiles ! Ce bouton point d'interrogation et la commande slash ajuda rouvrent ce guide à tout moment. Bonnes discussions et bonnes affaires, explorateur !",
                        "Du bist bestens bereit für Gespräche zwischen den Sternen! Dieses Fragezeichen und der Befehl ajuda öffnen das Tutorial jederzeit wieder. Viel Spaß beim Chatten und Handeln, Entdecker!",
                        "一切就绪，尽情跨越星海交流吧！这个问号按钮和斜杠 ajuda 指令随时都能重新打开本教程。祝您畅聊愉快、交易顺利，探索者！",
                        "أنت جاهز الآن للتواصل عبر النجوم! يعيد زر علامة الاستفهام هذا وأمر ajuda فتح الدليل متى احتجت إليه. محادثات ممتعة وصفقات موفقة أيها المستكشف!");
                    break;
            }

            return new AnuAiGuideCompanionLine(expr, line, $"syraa_chat_{stepIndex:00}");
        }

        private static AnuAiGuideCompanionLine GetLevelUpPointsCompanionLine(int stepIndex, GameLanguage lang)
        {
            AnuAiGuideExpression expr = stepIndex == 0 || stepIndex >= 16
                ? AnuAiGuideExpression.Proud
                : AnuAiGuideExpression.Tactical;
            string line;

            switch (stepIndex)
            {
                case 0:
                    line = Pick(lang,
                        "Parabéns pela evolução! A energia ascendente de ANU acabou de fortalecer seu núcleo. A cada nível você recebe pontos para moldar seu herói exatamente do seu jeito. Este é um guia rápido e obrigatório na sua primeira subida de nível, e depois você pode revê-lo quando quiser em Configurações.",
                        "Parabéns pela evolução! A energia ascendente de ANU acabou de fortalecer o teu núcleo. A cada nível recebes pontos para moldar o teu herói exatamente à tua maneira. Este é um guia rápido e obrigatório na tua primeira subida de nível, e depois podes revê-lo quando quiseres em Definições.",
                        "Congratulations on leveling up! Ascending ANU energy just surged through your core. Every new level grants points to shape your hero exactly your way. This is a quick mandatory walkthrough on your first level-up, and you can replay it anytime in Settings.",
                        "Félicitations pour cette montée de niveau ! L'énergie ascendante d'ANU vient de renforcer votre noyau. Chaque niveau vous offre des points pour façonner votre héros à votre image. Ce guide rapide est obligatoire lors de votre première montée de niveau, et vous pourrez le revoir à tout moment dans les Paramètres.",
                        "Glückwunsch zum Stufenaufstieg! Aufsteigende ANU-Energie durchströmt deinen Kern. Jede Stufe schenkt dir Punkte, um deinen Helden ganz nach deinem Stil zu formen. Dieser kurze Rundgang ist beim ersten Stufenaufstieg Pflicht und kann später jederzeit in den Einstellungen erneut angesehen werden.",
                        "恭喜您成功升级！阿努的跃升能量刚刚强化了您的核心。每升一级您都会获得点数，自由塑造专属英雄。这是您首次升级时的快速必看引导，日后随时可在设置中重温。",
                        "تهانينا على ارتفاع مستواك! لقد عززت طاقة أنو الصاعدة نواتك للتو. يمنحك كل مستوى نقاطاً لتشكيل بطلك بالطريقة التي تحبها. هذه جولة سريعة وإلزامية عند أول ارتفاع للمستوى، ويمكنك إعادتها في أي وقت من الإعدادات.");
                    break;
                case 1:
                    line = Pick(lang,
                        "Existem dois tipos de pontos para cuidar: Atributos, que você ganha três a cada nível e investe na aba Nível em Força, Vitalidade, Destreza e outros; e Skills, que são os pontos JP conquistados em combate para aprender e evoluir habilidades na aba Magias.",
                        "Existem dois tipos de pontos: Atributos, dos quais ganhas três a cada nível para investir no separador Nível em Força, Vitalidade, Destreza e outros; e Skills, os pontos JP ganhos em combate para aprender e evoluir habilidades no separador Magias.",
                        "There are two kinds of points to master: Attributes give you three points every level to spend in the Level tab on Strength, Stamina, Dexterity, and more. Skills use JP earned in combat, spent in the Skills tab to learn and upgrade abilities.",
                        "Vous gérez deux types de points : les Attributs, trois par niveau, à répartir dans l'onglet Niveau entre Force, Vitalité, Dextérité et autres ; et les Compétences, des points JP gagnés au combat pour apprendre et améliorer vos sorts dans l'onglet Magies.",
                        "Es gibt zwei Arten von Punkten: Attribute bringen drei Punkte pro Stufe für Kraft, Vitalität, Geschick und mehr im Reiter Stufe. Fertigkeiten nutzen im Kampf verdiente JP, um im Reiter Magie Fähigkeiten zu lernen und auszubauen.",
                        "这里有两种点数需要关注：属性点每升一级获得三点，在等级标签页分配给力量、体力、敏捷等属性；技能点即 JP，通过战斗获得，用于在技能标签页学习并升级各类招式。",
                        "هناك نوعان من النقاط: نقاط الخصائص وتحصل على ثلاث منها كل مستوى لإنفاقها في تبويب المستوى على القوة والحيوية والرشاقة وغيرها، ونقاط المهارة JP التي تكسبها في القتال لتعلّم المهارات وترقيتها.");
                    break;
                case 2:
                    line = Pick(lang,
                        "Aperte C ou P para abrir a Ficha do herói direto na aba Nível, e K para ir direto à árvore de habilidades. Apertar a mesma tecla de novo fecha o painel. Vou abrir a sua ficha agora mesmo para seguirmos juntos.",
                        "Prime C ou P para abrir a Ficha do herói direto no separador Nível, e K para ir direto à árvore de habilidades. Premir a mesma tecla de novo fecha o painel. Vou abrir a tua ficha agora mesmo para seguirmos juntos.",
                        "Press C or P to open your Hero Sheet right on the Level tab, and press K to jump straight into the skill tree. Pressing the same key again closes it. I will open your sheet for you right now so we can go through it together.",
                        "Appuyez sur C ou P pour ouvrir la Fiche du héros sur l'onglet Niveau, et sur K pour accéder directement à l'arbre de compétences. Une nouvelle pression referme le panneau. Je l'ouvre maintenant pour vous guider.",
                        "Drücke C oder P, um deinen Heldenbogen direkt im Reiter Stufe zu öffnen, und K für den Fertigkeitsbaum. Erneutes Drücken schließt ihn wieder. Ich öffne den Bogen jetzt gleich für dich.",
                        "按 C 或 P 可直接打开角色面板的等级标签页，按 K 可直达技能树，再按一次即可关闭。现在我先为您打开面板，一起逐步查看。",
                        "اضغط C أو P لفتح صحيفة البطل مباشرة في تبويب المستوى، واضغط K للانتقال إلى شجرة المهارات. الضغط مجدداً يغلق اللوحة. سأفتح الصحيفة لك الآن لنكمل معاً.");
                    break;
                case 3:
                    line = Pick(lang,
                        "Esta é a aba Nível! É aqui que os pontos de atributo ganham forma e são distribuídos entre os oito atributos fundamentais do seu herói. Você pode voltar aqui a qualquer momento usando C ou P.",
                        "Este é o separador Nível! É aqui que os pontos de atributo ganham forma e são distribuídos entre os oito atributos fundamentais do teu herói. Podes voltar aqui a qualquer momento com C ou P.",
                        "This is the Level tab! Right here is where you distribute attribute points across your hero's eight core stats. You can return to this page anytime with key C or P.",
                        "Voici l'onglet Niveau ! C'est ici que vous répartissez vos points entre les huit attributs fondamentaux de votre héros. Vous pouvez y revenir à tout moment avec les touches C ou P.",
                        "Das ist der Reiter Stufe! Genau hier verteilst du deine Punkte auf die acht Grundattribute deines Helden. Über die Tasten C oder P gelangst du jederzeit hierher zurück.",
                        "这就是等级标签页！您可以将属性点分配到英雄的八项核心属性之中。以后随时按 C 或 P 都可以回到这里。",
                        "هذا هو تبويب المستوى! هنا توزّع نقاط الخصائص بين خصائص بطلك الثماني الأساسية، ويمكنك العودة إليه متى شئت عبر C أو P.");
                    break;
                case 4:
                    line = Pick(lang,
                        "Repare neste escudo: ele mostra quantos pontos de atributo ainda restam para gastar. Quando está dourado, você ainda tem pontos livres; quando zera, ele fica azul. Lembre-se de que cada nível rende mais três pontos.",
                        "Repara neste escudo: ele mostra quantos pontos de atributo ainda restam para gastar. Quando está dourado, ainda tens pontos livres; quando chega a zero, fica azul. Lembra-te de que cada nível rende mais três pontos.",
                        "Notice this shield crest: it tracks how many attribute points you still have left to spend. Gold means unspent points are waiting; once you hit zero it turns blue. Remember every new level grants three fresh points.",
                        "Observez cet écusson : il affiche combien de points d'attribut il vous reste à dépenser. Doré, vous avez encore des points disponibles ; à zéro, il devient bleu. Chaque niveau vous en octroie trois nouveaux.",
                        "Achte auf dieses Wappen: Es zeigt deine noch verfügbaren Attributpunkte. Golden bedeutet freie Punkte; bei null färbt es sich blau. Jede Stufe bringt dir drei weitere Punkte.",
                        "请看这个盾牌徽章：它会显示您还剩下多少属性点未分配。金色代表仍有可用点数，归零后就会变成蓝色。别忘了每升一级都会再增加三点。",
                        "انتبه إلى هذا الدرع: إنه يوضح عدد نقاط الخصائص المتبقية لديك. الذهبي يعني أن هناك نقاطاً جاهزة للتوزيع، وعند الصفر يصبح أزرق. كل مستوى يمنحك ثلاث نقاط إضافية.");
                    break;
                case 5:
                    line = Pick(lang,
                        "Clique no botão de soma ao lado de qualquer atributo para investir um ponto — ou segure Shift e clique para colocar até cinco de uma vez. Se mudar de ideia antes de salvar, o botão menos um desfaz sem custo.",
                        "Clica no botão de soma ao lado de qualquer atributo para investir um ponto — ou segura Shift e clica para colocar até cinco de uma vez. Se mudares de ideia antes de guardar, o botão menos um desfaz sem custo.",
                        "Click the plus button beside any attribute to invest one point — or hold Shift and click to put in up to five at once. If you change your mind before saving, the minus-one button undoes unsaved points right away.",
                        "Cliquez sur le bouton plus à côté d'un attribut pour investir un point, ou maintenez Shift en cliquant pour en placer jusqu'à cinq d'un coup. Avant d'enregistrer, le bouton moins un annule vos choix sans risque.",
                        "Klicke auf das Plus neben einem Attribut für einen Punkt, oder halte Shift beim Klicken für bis zu fünf auf einmal. Vor dem Speichern nimmt die Minus-Eins-Taste nicht gespeicherte Punkte wieder zurück.",
                        "点击任意属性旁的加号即可投入一点；按住 Shift 点击可一次投入最多五点。在点击保存之前，使用减一按钮就能随时撤回尚未保存的点数。",
                        "انقر زر الجمع بجانب أي خاصية لاستثمار نقطة واحدة، أو اضغط مطولاً على Shift مع النقر لوضع حتى خمس نقاط دفعة واحدة. قبل الحفظ، يلغي زر ناقص واحد التعديلات غير المحفوظة.");
                    break;
                case 6:
                    line = Pick(lang,
                        "Cada atributo molda seu estilo: Força dá mais dois de dano físico e dois quilos e meio de carga; Inteligência dá mais dois de dano mágico e quatro de mana; Destreza aumenta velocidade de ataque e crítico a cada dois pontos; Vitalidade soma oito de vida, um de defesa física e carga; Darma eleva crítico e taxa de queda; Resistência protege contra elementos; Sabedoria acelera a regeneração de mana; e Velocidade melhora movimento, estudo arcano, coleta e fazenda.",
                        "Cada atributo molda o teu estilo: Força dá mais dois de dano físico e dois quilos e meio de carga; Inteligência dá mais dois de dano mágico e quatro de mana; Destreza aumenta velocidade de ataque e crítico a cada dois pontos; Vitalidade soma oito de vida, um de defesa física e carga; Darma eleva crítico e queda bónus; Resistência protege contra elementos; Sabedoria acelera regeneração de mana; e Velocidade melhora movimento, estudo arcano, recolha e quinta.",
                        "Here is what every point delivers: Strength adds two physical damage and two point five kilos of carry weight; Intelligence adds two magic damage and four mana; Dexterity boosts attack speed and crit every two points; Stamina grants eight health, one physical defense, and carry weight; Dharma boosts crit and bonus drops; Resistance adds elemental defense; Wisdom restores mana per second; and Speed improves movement, arcane study, gathering, and farming.",
                        "Chaque point compte : Force ajoute deux dégâts physiques et de la capacité de port ; Intelligence deux dégâts magiques et quatre de mana ; Dextérité vitesse d'attaque et critique tous les deux points ; Vitalité huit points de vie, un de défense et de port ; Dharma critique et butin bonus ; Résistance protection élémentaire ; Sagesse régénération de mana ; Vitesse déplacement, étude arcanique, récolte et culture.",
                        "Jeder Punkt wirkt spürbar: Kraft gibt zwei physischen Schaden und Traglast; Intelligenz zwei Magieschaden und vier Mana; Geschick Angriffstempo und Krit alle zwei Punkte; Vitalität acht Leben, einen Rüstungswert und Traglast; Dharma Krit und Beutebonus; Widerstand Elementarschutz; Weisheit Manaregeneration; Tempo steigert Bewegung, Arkanstudium, Sammeln und Farmen.",
                        "每一点属性都切实有用：力量增加两点物理伤害与负重，智力增加两点魔法伤害与四点法力，敏捷提升攻速并每两点增加暴击，体力增加八点生命、一点物防与负重，达摩提升暴击与额外掉落，抗性提供元素减伤，智慧加速回蓝，速度强化移速、奥术研习、采集与农场效率。",
                        "كل نقطة تصنع فرقاً واضحاً: القوة تضيف ضرراً جسدياً وقدرة حمل، والذكاء ضرراً سحرياً وأربع نقاط مانا، والرشاقة سرعة هجوم وضربة حرجة كل نقطتين، والحيوية ثماني نقاط صحة ودفاعاً وحملاً، والدارما حرجة وغنائم إضافية، والمقاومة دفاعاً عنصرياً، والحكمة استعادة المانا، والسرعة تحسّن الحركة والدراسة والجمع والزراعة.");
                    break;
                case 7:
                    line = Pick(lang,
                        "Não se esqueça desta etapa: depois de distribuir, clique em Salvar Pontos para confirmar de verdade. Se fechar a ficha sem salvar, os pontos voltam intactos para você redistribuir. Depois de salvos, somente a Poção do Esquecimento permite redefini-los.",
                        "Não te esqueças desta etapa: depois de distribuir, clica em Guardar Pontos para confirmar a sério. Se fechares a ficha sem guardar, os pontos voltam intactos para redistribuíres. Depois de guardados, apenas a Poção do Esquecimento permite redefini-los.",
                        "Do not miss this crucial step: once your points are placed, click Save Points to lock them in. If you close the sheet without saving, your points return safely to redistribute. After saving, only the Potion of Oblivion can reset them.",
                        "N'oubliez surtout pas cette étape : une fois vos points placés, cliquez sur Sauvegarder les Points pour valider. Fermer sans sauvegarder rend vos points intacts. Une fois enregistrés, seule la Potion d'Oubli permet de les réinitialiser.",
                        "Vergiss diesen wichtigen Schritt nicht: Klicke nach dem Verteilen auf Punkte speichern, um sie zu bestätigen. Schließt du ohne Speichern, bekommst du sie unversehrt zurück. Einmal gespeichert, setzt sie nur der Trank des Vergessens zurück.",
                        "请务必记住这一步：分配完成后必须点击保存点数才会正式生效。若未保存就关闭面板，点数会完整退还给您重新分配；一旦保存，就只能使用遗忘药水来重置了。",
                        "لا تنسَ هذه الخطوة المهمة: بعد توزيع النقاط انقر حفظ النقاط لتأكيدها فعلياً. إن أغلقت الصحيفة دون حفظ، تعود النقاط إليك لإعادة التوزيع، أما بعد الحفظ فلا يعيد ضبطها سوى جرعة النسيان.");
                    break;
                case 8:
                    line = Pick(lang,
                        "Agora vamos à aba Magias! Aqui mora a árvore de habilidades da sua classe, onde você investe os pontos JP ganhos em batalha para liberar e fortalecer técnicas ativas e passivas. O atalho direto é a tecla K.",
                        "Agora vamos ao separador Magias! Aqui está a árvore de habilidades da tua classe, onde investes os pontos JP ganhos em batalha para libertar e fortalecer técnicas ativas e passivas. O atalho direto é a tecla K.",
                        "Now onto the Skills tab! This holds your class skill tree, where you invest combat JP to unlock and upgrade both active abilities and passives. Key K opens this tree directly anytime.",
                        "Passons maintenant à l'onglet Magies ! Voici l'arbre de compétences de votre classe, où vous dépensez les JP gagnés au combat pour débloquer et renforcer vos sorts actifs et passifs. La touche K y mène directement.",
                        "Nun zum Reiter Magie! Hier liegt der Fertigkeitsbaum deiner Klasse, in dem du deine im Kampf gesammelten JP für aktive Fähigkeiten und Passive ausgibst. Taste K führt dich direkt hierher.",
                        "现在来到技能标签页！这里是您职业的技能树，消耗战斗中积累的 JP 即可解锁并强化主动招式与被动天赋。今后按 K 键就能直达这里。",
                        "والآن إلى تبويب المهارات! هنا شجرة مهارات فئتك، حيث تنفق نقاط JP المكتسبة من القتال لفتح وترقية المهارات النشطة والسلبيات. المفتاح K يفتحها مباشرة.");
                    break;
                case 9:
                    line = Pick(lang,
                        "Olhe para o topo da árvore: o selo dourado informa quantos pontos JP você tem disponíveis agora, e o selo ao lado mostra quanto já investiu nessa jornada. Para conseguir ainda mais JP, continue vencendo inimigos pelo caminho.",
                        "Olha para o topo da árvore: o selo dourado informa quantos pontos JP tens disponíveis agora, e o selo ao lado mostra quanto já investiste nessa jornada. Para conseguires ainda mais JP, continua a vencer inimigos pelo caminho.",
                        "Look at the badges along the top: the gold badge shows how many JP you can spend right now, and the badge beside it displays how much you have already upgraded across the tree. Keep defeating enemies to gather even more JP.",
                        "Regardez en haut de l'arbre : le sceau doré indique vos JP disponibles, et celui d'à côté montre ce que vous avez déjà investi. Continuez à vaincre des ennemis pour accumuler davantage de JP.",
                        "Schau nach oben: Das goldene Abzeichen zeigt deine verfügbaren JP, und das Abzeichen daneben weist deine bisherigen Investitionen aus. Besiege weiter Gegner, um noch mehr JP zu sammeln.",
                        "请看树状图顶部：金色徽章显示您当前可用的 JP 数量，旁边的徽章记录了您已经投入的升级总量。不断击败敌人就能赢取更多 JP。",
                        "انظر إلى أعلى الشجرة: الشارة الذهبية تعرض نقاط JP المتاحة حالياً، والشارة بجانبها توضح مقدار ما طورته بالفعل. استمر في هزيمة الأعداء لجمع المزيد من JP.");
                    break;
                case 10:
                    line = Pick(lang,
                        "Para aprender ou melhorar uma magia, clique nela na árvore, aperte o botão Aprender ou Evoluir e confirme — o custo em JP aparece logo ali. Dois cliques rápidos no ícone evoluem direto, e habilidades bloqueadas indicam exatamente o que falta.",
                        "Para aprender ou melhorar uma magia, clica nela na árvore, prime o botão Aprender ou Evoluir e confirma — o custo em JP aparece logo ali. Dois cliques rápidos no ícone evoluem direto, e habilidades bloqueadas indicam exatamente o que falta.",
                        "To learn or upgrade a skill, click it in the tree, press Learn or Upgrade, and confirm — the JP cost is listed right on the button. Double-clicking an icon upgrades it straightaway, and locked abilities clearly show their requirement.",
                        "Pour apprendre ou améliorer une compétence, cliquez dessus, appuyez sur Apprendre ou Améliorer et confirmez — le coût en JP s'affiche sur le bouton. Un double-clic sur l'icône améliore directement, et les sorts verrouillés montrent leur condition.",
                        "Zum Lernen oder Verbessern klicke eine Fertigkeit an, drücke Lernen oder Verbessern und bestätige — die JP-Kosten stehen direkt auf dem Knopf. Ein Doppelklick aufs Symbol wertet sofort auf, und gesperrte Fähigkeiten zeigen ihre Voraussetzung.",
                        "想学习或升级技能时，点击树中技能并按下学习或升级按钮确认即可，所需 JP 会直接显示在按钮上。双击图标可直接升级，未解锁的技能会明确列出前置条件。",
                        "لتعلّم مهارة أو ترقيتها، انقر عليها في الشجرة ثم اضغط زر تعلّم أو ترقية وأكّد — وتظهر تكلفة JP مباشرة على الزر. النقر المزدوج على الأيقونة يرقيها فوراً، وتعرض المهارات المقفلة شرط فتحها.");
                    break;
                case 11:
                    line = Pick(lang,
                        "Toda habilidade recém-aprendida entra automaticamente no próximo espaço livre da sua barra rápida, nas teclas de 1 a 8. Se preferir outra posição, clique com o botão direito na habilidade aprendida e escolha o atalho ideal.",
                        "Toda a habilidade recém-aprendida entra automaticamente no próximo espaço livre da tua barra rápida, nas teclas de 1 a 8. Se preferires outra posição, clica com o botão direito na habilidade aprendida e escolhe o atalho ideal.",
                        "Every newly learned ability automatically slots into the next open space on your hotbar for keys 1 through 8. If you prefer a different key, right-click the learned skill and bind it to whichever slot suits you best.",
                        "Chaque compétence apprise se place automatiquement dans le prochain emplacement libre de votre barre, touches 1 à 8. Pour choisir une autre place, faites un clic droit sur la compétence apprise et sélectionnez son raccourci.",
                        "Jede neu erlernte Fähigkeit rutscht automatisch in den nächsten freien Platz deiner Aktionsleiste für Tasten 1 bis 8. Für einen anderen Platz klicke rechts auf die gelernte Fertigkeit und wähle die gewünschte Taste.",
                        "每当学会新技能，它都会自动填入底部 1 到 8 号快捷栏的下一个空位。如果想换到指定按键，只需右键点击已学会的技能，就能自由选择目标槽位。",
                        "تدخل كل مهارة متعلمة حديثاً تلقائياً في أول خانة فارغة بشريط المهارات من 1 إلى 8. وإن أردت مكاناً آخر، انقر بالزر الأيمن على المهارة المتعلمة واختر الاختصار المناسب.");
                    break;
                case 12:
                    line = Pick(lang,
                        "Agora conheça a Auto Evolução! Ela vem desativada por padrão, no modo Manual, para que você controle cada ponto se preferir. Quando quiser automação, clique no botão Auto Evolução no topo direito da Ficha para abrir os Pilares de Anu.",
                        "Agora conhece a Auto Evolução! Ela vem desativada por padrão, em modo Manual, para que controles cada ponto se preferires. Quando quiseres automação, clica no botão Auto Evolução no topo direito da Ficha para abrir os Pilares de Anu.",
                        "Now meet Auto Evolution! It starts disabled by default in Manual mode, so you stay in full charge of every point if you wish. Whenever you want automatic growth, click the Auto Evolution button at the top right of the Sheet to open the Pillars of Anu.",
                        "Découvrez maintenant l'Auto Évolution ! Elle commence désactivée par défaut, en mode Manuel, afin que vous contrôliez chaque point librement. Lorsque vous souhaitez automatiser la progression, cliquez sur le bouton Auto Évolution en haut à droite de la Fiche pour ouvrir les Piliers d'Anu.",
                        "Lerne nun die Auto-Entwicklung kennen! Sie ist standardmäßig deaktiviert und steht auf Manuell, damit du jeden Punkt selbst bestimmen kannst. Möchtest du automatischen Fortschritt, klicke oben rechts im Heldenbogen auf Auto-Entwicklung, um die Säulen von Anu zu öffnen.",
                        "现在来认识自动升级！它默认处于关闭状态，也就是手动模式，让您自由掌控每一点成长。若想开启自动分配，只需点击角色面板右上角的自动升级按钮，即可打开阿努之柱。",
                        "تعرّف الآن على التطور التلقائي! يبدأ معطلاً افتراضياً في الوضع اليدوي لتتحكم في كل نقطة بحرية إن رغبت. ومتى أردت التطوير الآلي، انقر زر التطور التلقائي أعلى يمين الصحيفة لفتح أعمدة أنو.");
                    break;
                case 13:
                    line = Pick(lang,
                        "Dentro dos Pilares de Anu existem três destinos automáticos: 1º Agressivo, focado em dano, crítico e ataques supremos; 2º Equilibrado, versátil entre ataque, vida, velocidade, resistência e toda a árvore de magias; e 3º Defensivo, priorizando vitalidade, escudos, curas e proteção do grupo.",
                        "Nos Pilares de Anu existem três destinos automáticos: 1º Agressivo, focado em dano, crítico e ataques supremos; 2º Equilibrado, versátil entre ataque, vida, velocidade, resistência e toda a árvore de magias; e 3º Defensivo, dando prioridade a vitalidade, escudos, curas e proteção do grupo.",
                        "Inside the Pillars of Anu sit three automatic destinies: 1st Aggressive, focused on offense, critical hits, and high-impact active attacks; 2nd Balanced, blending attack, stamina, speed, resistance, and the full skill constellation; and 3rd Defensive, prioritizing vitality, elemental resistance, shields, heals, and party protection.",
                        "Les Piliers d'Anu offrent trois destinées automatiques : 1er Agressif, axé sur l'offensive, les critiques et les attaques actives puissantes ; 2e Équilibré, polyvalent entre attaque, vitalité, dextérité, sagesse, résistance et toute la constellation ; et 3e Défensif, privilégiant vitalité, boucliers, soins et protection.",
                        "In den Säulen von Anu warten drei automatische Pfade: 1. Aggressiv für Schaden, Krit und starke Aktivangriffe; 2. Ausgewogen als vielseitige Mischung aus Angriff, Vitalität, Geschick, Weisheit, Widerstand und dem gesamten Fertigkeitsbaum; sowie 3. Defensiv für Lebenspunkte, Schilde, Heilung und Gruppenschutz.",
                        "阿努之柱提供三条自动成长路线：第一进攻，专注高伤害、暴击与强力主动技及终极技；第二均衡，兼顾攻击、体力、速度、抗性与整棵技能星图；第三防御，优先提升生命防御、元素抗性、护盾、治疗与团队保护。",
                        "تضم أعمدة أنو ثلاثة مسارات تلقائية: الأول هجومي يركز على الضرر والضربات الحرجة والمهارات الهجومية القوية، والثاني متوازن يجمع بين الهجوم والحيوية والسرعة والمقاومة وشجرة المهارات كاملة، والثالث دفاعي يمنح الأولوية للصحة والدروع والشفاء وحماية الفريق.");
                    break;
                case 14:
                    line = Pick(lang,
                        "Mudou de ideia ou quer ajustar sua build à mão? Você pode desligar a Auto Evolução a qualquer momento usando o botão Desligar Auto Evolução e voltar para o controle Manual na hora, sem perder os pontos que já foram investidos.",
                        "Mudaste de ideias ou queres ajustar a build manualmente? Podes desligar a Auto Evolução a qualquer momento com o botão Desligar Auto Evolução e regressar de imediato ao controlo Manual, sem perder os pontos já investidos.",
                        "Changed your mind or want to fine-tune your build by hand? You can turn Auto Evolution off anytime with the Disable Auto Evolution button and return straight to Manual control, keeping every point already invested intact.",
                        "Envie de changer d'avis ou d'ajuster votre héros à la main ? Vous pouvez couper l'Auto Évolution à tout moment grâce au bouton Désactiver Auto Évolution et revenir aussitôt en contrôle Manuel, sans perdre les points déjà placés.",
                        "Hast du es dir anders überlegt oder willst deinen Helden selbst abstimmen? Du kannst die Auto-Entwicklung jederzeit über den Knopf Auto-Entwicklung deaktivieren ausschalten und sofort zur manuellen Kontrolle zurückkehren, ohne investierte Punkte zu verlieren.",
                        "改变主意或想亲自微调加点方案了吗？您随时可以点击关闭自动升级按钮，立刻切回手动控制模式，已投入的点数不会有任何损失。",
                        "هل غيّرت رأيك أو ترغب في ضبط بطلك يدوياً؟ يمكنك إيقاف التطور التلقائي في أي وقت عبر زر تعطيل التطور التلقائي والعودة فوراً للتحكم اليدوي دون فقدان أي نقاط تم إنفاقها.");
                    break;
                case 15:
                    line = Pick(lang,
                        "Para ativar um pilar, basta escolhê-lo neste painel. Se preferir continuar no controle Manual agora, apenas mantenha essa opção e avance para a próxima etapa; depois de concluir o guia, Fechar ou Esc sai livremente sem alterar nada e você distribui seus atributos e magias por conta própria.",
                        "Para ativares um pilar, basta escolhê-lo neste painel. Se preferires continuar em controlo Manual por agora, apenas mantém essa opção e avança para a próxima etapa; depois de concluíres o guia, Fechar ou Esc sai livremente sem alterar nada e distribuis os teus atributos e magias por conta própria.",
                        "To activate a pillar, simply pick one on this panel. If you would rather stay in Manual mode for now, simply leave it selected and advance to the next step; after finishing the guide, Close or Esc exits freely without changing anything, and you can distribute your attributes and skills yourself.",
                        "Pour activer un pilier, sélectionnez-le simplement dans ce panneau. Si vous préférez rester en mode Manuel pour l'instant, laissez-le tel quel et passez à l'étape suivante ; une fois le guide terminé, Fermer ou Échap permet de quitter librement sans rien modifier, puis de répartir vous-même vos attributs et magies.",
                        "Um eine Säule zu aktivieren, wähle sie einfach in diesem Fenster aus. Wenn du vorerst im Modus Manuell bleiben möchtest, belasse es dabei und gehe zum nächsten Schritt weiter; nach Abschluss des Leitfadens kannst du das Fenster mit Schließen oder Esc frei verlassen, ohne etwas zu ändern, und Attribute sowie Magie selbst verteilen.",
                        "想要启用某条路线，直接在此面板中选择对应之柱即可。如果现在仍想保持手动模式，保持当前设置并继续前往下一步即可；引导结束后，点击关闭或按 Esc 即可自由退出且不做任何更改，再由您亲自规划属性与技能。",
                        "لتفعيل أحد الأعمدة يكفي اختياره من هذه اللوحة. أما إن فضّلت البقاء في الوضع اليدوي الآن، فاتركه كما هو وانتقل إلى الخطوة التالية؛ وبعد إنهاء الدليل يمكنك استخدام إغلاق أو Esc للخروج بحرية دون تغيير أي شيء وتوزيع خصائصك ومهاراتك بنفسك.");
                    break;
                default:
                    line = Pick(lang,
                        "Pronto, herói! Agora você domina Status, Magias e Auto Evolução. Pontos não gastos ficam sempre guardados em segurança: use C para os atributos, K para as habilidades ou abra a Auto Evolução quando quiser escolher um dos Pilares de Anu. Para rever este guia depois, acesse Configurações e toque em Rever guia de pontos. Boa jornada!",
                        "Pronto, herói! Agora dominas Status, Magias e Auto Evolução. Pontos por gastar ficam sempre guardados em segurança: usa C para os atributos, K para as habilidades ou abre a Auto Evolução quando quiseres escolher um dos Pilares de Anu. Para rever este guia depois, abre Definições e toca em Rever guia de pontos. Boa jornada!",
                        "All set, hero! You now command Status, Skills, and Auto Evolution. Any unspent points stay safely saved: press C for attributes, K for skills, or open Auto Evolution anytime to choose one of the Pillars of Anu. To replay this guide later, open Settings and choose Replay points guide. Safe travels!",
                        "Tout est prêt, héros ! Vous maîtrisez désormais Statut, Magies et Auto Évolution. Vos points non dépensés restent soigneusement gardés : ouvrez les attributs avec C, les compétences avec K ou l'Auto Évolution pour choisir un Pilier d'Anu. Pour revoir ce guide, allez dans Paramètres puis Revoir le guide des points. Bon voyage !",
                        "Alles startklar, Held! Du beherrschst nun Status, Magie und Auto-Entwicklung. Nicht ausgegebene Punkte bleiben sicher verwahrt: C öffnet Attribute, K Fertigkeiten und die Auto-Entwicklung führt zu den Säulen von Anu. In den Einstellungen kannst du den Punkte-Leitfaden jederzeit erneut ansehen. Gute Reise!",
                        "全部掌握啦，英雄！您如今已精通状态、技能与自动升级。未使用的点数都会安全保留：随时按 C 查看属性、按 K 打开技能树，或开启自动升级选择阿努之柱。若想重新观看，可在设置中点击重温加点引导。祝您旅途顺利！",
                        "كل شيء جاهز أيها البطل! أصبحت الآن تتقن الحالة والمهارات والتطور التلقائي. تبقى النقاط غير المنفقة محفوظة بأمان: اضغط C للخصائص وK للمهارات أو افتح التطور التلقائي لاختيار أحد أعمدة أنو. ولإعادة هذا الدليل افتح الإعدادات واختر إعادة دليل النقاط. رحلة موفقة!");
                    break;
            }

            return new AnuAiGuideCompanionLine(expr, line, $"syraa_lvl_{stepIndex:00}");
        }

        private static AnuAiGuideCompanionLine GetPartnerAiCompanionLine(int stepIndex, GameLanguage lang)
        {
            AnuAiGuideExpression expr = stepIndex == 0 || stepIndex >= 6
                ? AnuAiGuideExpression.Proud
                : AnuAiGuideExpression.Tactical;
            string line;

            switch (stepIndex)
            {
                case 0:
                    line = Pick(lang,
                        "Um novo aliado acabou de se conectar ao seu núcleo! Ele acompanha você por todo o mapa, luta ao seu lado e se aproxima se ficar para trás. Aperte TAB a qualquer momento para assumir o controle direto de outro herói da equipe.",
                        "Um novo aliado acabou de se ligar ao teu núcleo! Ele acompanha-te por todo o mapa, luta ao teu lado e aproxima-se se ficar para trás. Prime TAB a qualquer momento para assumires o controlo direto de outro herói da equipa.",
                        "A new ally just synced to your core! They follow you across every map, fight right beside you, and catch up if left behind. Press TAB anytime to take direct control of another hero in your party.",
                        "Un nouvel allié vient de se synchroniser à votre noyau ! Il vous suit sur chaque carte, combat à vos côtés et vous rejoint s'il prend du retard. Appuyez sur TAB à tout moment pour prendre le contrôle direct d'un autre héros du groupe.",
                        "Ein neuer Verbündeter hat sich mit deinem Kern synchronisiert! Er folgt dir über jede Karte, kämpft an deiner Seite und holt auf, falls er zurückbleibt. Drücke jederzeit TAB, um direkt einen anderen Helden deiner Gruppe zu steuern.",
                        "一位新伙伴刚刚与您的核心完成同步！他会随您走遍每张地图、并肩作战，掉队时也会自动跟上。随时按 TAB 键，即可直接切换并亲自操控队伍里的另一位英雄。",
                        "لقد ارتبط حليف جديد بنواتك للتو! إنه يرافقك في كل خريطة ويقاتل بجانبك ويلحق بك إن تأخر. اضغط TAB في أي وقت لتتولى التحكم المباشر ببطل آخر في فريقك.");
                    break;
                case 1:
                    line = Pick(lang,
                        "Vamos ajustar o cérebro tático da sua equipe! Aperte Y ou clique no retrato do parceiro logo abaixo do seu cartão no topo esquerdo para abrir o Controle da IA. Lá você acompanha vida, mana e decide como cada aliado age em batalha.",
                        "Vamos ajustar o cérebro tático da tua equipa! Prime Y ou clica no retrato do parceiro logo abaixo do teu cartão no topo esquerdo para abrir o Controlo da IA. Lá acompanhas vida, mana e decides como cada aliado age em batalha.",
                        "Let us open your party's tactical brain! Press Y or click your partner's portrait right beneath your hero card on the top left to open AI Control. From there you track health and mana and decide how every ally fights.",
                        "Ouvrons le cerveau tactique de votre groupe ! Appuyez sur Y ou cliquez sur le portrait de votre allié juste sous votre carte en haut à gauche pour afficher le Contrôle de l'IA. Vous y suivez leurs barres de vie et de mana et réglez leur comportement.",
                        "Öffnen wir das taktische Herz deiner Gruppe! Drücke Y oder klicke oben links unter deiner Karte auf das Partnerporträt für die KI-Steuerung. Dort behältst du Leben und Mana im Blick und bestimmst das Kampfverhalten jedes Verbündeten.",
                        "现在来打开队伍的战术核心！按 Y 键或点击左上角英雄卡片下方的伙伴头像，即可打开 AI 控制面板。在那里您可以监控生命与法力，并定制每位队友的战斗行为。",
                        "لنفتح العقل التكتيكي لفريقك! اضغط Y أو انقر صورة رفيقك أسفل بطاقة البطل أعلى اليسار لفتح لوحة التحكم بالذكاء الاصطناعي. هناك تتابع الصحة والمانا وتخصّص أسلوب قتال كل حليف.");
                    break;
                case 2:
                    line = Pick(lang,
                        "No painel da IA você define o modo de cada companheiro: Agressivo ataca inimigos próximos, Defensivo protege o grupo, Passivo apenas revida e Seguir evita lutar. Também dá para priorizar o alvo, guardar a Suprema para chefes e escolher o percentual de vida para beber poções automaticamente.",
                        "No painel da IA defines o modo de cada companheiro: Agressivo ataca inimigos próximos, Defensivo protege o grupo, Passivo apenas revida e Seguir evita lutar. Também podes priorizar o alvo, guardar a Suprema para chefes e escolher a percentagem de vida para beber poções automaticamente.",
                        "Inside the AI Panel you set each ally's behavior: Aggressive engages nearby foes, Defensive protects the party, Passive only counters, and Follow avoids fighting. You can also set target priority, hold Ultimates for bosses, and choose the health percentage for auto-potions.",
                        "Dans le panneau IA, choisissez le mode de chaque allié : Agressif engage les ennemis proches, Défensif protège l'équipe, Passif riposte seulement et Suivre évite le combat. Vous réglez aussi la cible prioritaire, la réserve d'Ultimes pour les boss et le seuil de potion automatique.",
                        "Im KI-Fenster wählst du das Verhalten: Aggressiv greift nahe Gegner an, Defensiv schützt die Gruppe, Passiv kontert nur und Folgen meidet Kämpfe. Zudem legst du Zielpriorität fest, sparst Ultimates für Bosse und bestimmst den Lebenswert für automatische Tränke.",
                        "在 AI 面板中，您可以选择队友的行动模式：进攻主动攻击附近敌人，防御保护队伍，被动只作反击，跟随则避开战斗。还可以设定集火目标、为首领保留终极技能，并设置自动喝药水的血量百分比。",
                        "في لوحة الذكاء الاصطناعي تختار نمط كل رفيق: هجومي يهاجم الأعداء القريبين، دفاعي يحمي الفريق، سلبي يرد فقط، واتباع يتجنب القتال. ويمكنك أيضاً تحديد أولوية الهدف وحفظ المهارة القصوى للزعماء ونسبة الصحة لشرب الجرعات تلقائياً.");
                    break;
                case 3:
                    line = Pick(lang,
                        "Para equipar seu parceiro, abra a Ficha do Personagem com a tecla I — ou O direto em Equipamentos — e clique no nome do parceiro na barra do grupo Party no topo. Depois abra a aba Equipamentos para equipar armas, armaduras, anéis e encaixar Gemas nos onze espaços!",
                        "Para equipares o teu parceiro, abre a Ficha do Personagem com a tecla I — ou O direto em Equipamentos — e clica no nome do parceiro na barra do grupo Party no topo. Depois abre o separador Equipamentos para equipar armas, armaduras, anéis e encaixar Gemas nos onze espaços!",
                        "To gear up your companion, open the Character Sheet with key I — or key O straight to Equipment — and click your partner's name in the Party bar along the top. Then open the Equip tab to fit weapons, armor, rings, and socket Gems across all eleven slots!",
                        "Pour équiper votre partenaire, ouvrez la Fiche du Personnage avec la touche I — ou O directement sur l'Équipement — et cliquez sur le nom de votre allié dans la barre Party en haut. Ouvrez ensuite l'onglet Équipement pour placer armes, armures, anneaux et Gemmes dans les onze emplacements !",
                        "Um deinen Begleiter auszurüsten, öffne den Charakterbogen mit Taste I — oder O direkt zur Ausrüstung — und klicke oben in der Party-Leiste auf den Namen deines Partners. Öffne dann den Reiter Ausrüstung, um Waffen, Rüstung, Ringe und Edelsteine in alle elf Plätze einzusetzen!",
                        "要为伙伴更换装备，请按 I 打开角色面板（或按 O 直达装备页），点击顶部队伍栏 PARTY 中的伙伴名字，再切换到装备分页，就能为全部十一个槽位穿戴武器、护甲、戒指并镶嵌宝石！",
                        "لتجهيز رفيقك، افتح صحيفة الشخصية بالمفتاح I أو O مباشرة للعتاد، وانقر اسم رفيقك في شريط الفريق PARTY بالأعلى. ثم افتح تبويب التجهيز لتركيب الأسلحة والدروع والخواتم وترصيع الجواهر في جميع الخانات الإحدى عشرة!");
                    break;
                case 4:
                    line = Pick(lang,
                        "Dentro da Ficha em I ou C, clique no botão Auto Evolução no canto superior direito para escolher um dos três destinos automáticos: Agressivo, Equilibrado ou Defensivo. Se preferir total controle, mantenha Manual para distribuir cada ponto na aba Nível com P.",
                        "Dentro da Ficha em I ou C, clica no botão Auto Evolução no canto superior direito para escolher um dos três destinos automáticos: Agressivo, Equilibrado ou Defensivo. Se preferires controlo total, mantém Manual para distribuir cada ponto no separador Nível com P.",
                        "Inside the Character Sheet on I or C, click the Auto Evolution button at the top right to pick Aggressive, Balanced, or Defensive automatic level-ups. Or leave it on Manual if you prefer placing every attribute point yourself in the Level tab on P.",
                        "Dans la Fiche accessible avec I ou C, cliquez sur le bouton Auto Évolution en haut à droite pour choisir un profil automatique : Agressif, Équilibré ou Défensif. Sinon, laissez-le en Manuel pour répartir vos points vous-même dans l'onglet Niveau avec P.",
                        "Im Charakterbogen auf I oder C klickst du oben rechts auf Auto-Entwicklung, um zwischen Aggressiv, Ausgewogen oder Defensiv zu wählen. Oder lass es auf Manuell, wenn du im Reiter Stufe auf P jeden Punkt selbst verteilen willst.",
                        "在 I 或 C 打开的角色面板右上角，点击自动升级按钮即可为伙伴选择进攻、均衡或防御三种自动加点路线；若想亲自掌控，也可保持手动模式，按 P 在等级页自由分配属性点。",
                        "داخل صحيفة الشخصية عبر I أو C، انقر زر التطور التلقائي أعلى اليمين لاختيار التوزيع الهجومي أو المتوازن أو الدفاعي تلقائياً، أو أبقِه يدوياً لتوزيع النقاط بنفسك في تبويب المستوى عبر P.");
                    break;
                case 5:
                    line = Pick(lang,
                        "Abra a aba Magias com K — ou por dentro da Ficha — e gaste JP para habilitar novas habilidades para qualquer herói da equipe. A primeira magia ativa aprendida entra direto na barra, e o clique direito ou duplo clique posiciona em qualquer um dos oito slots de 1 a 8!",
                        "Abre o separador Magias com K — ou por dentro da Ficha — e gasta JP para habilitar novas habilidades para qualquer herói da equipa. A primeira magia ativa aprendida entra direto na barra, e o clique direito ou duplo clique posiciona em qualquer um dos oito slots de 1 a 8!",
                        "Open the Skills tab with K — or through the Sheet — and spend JP to unlock new abilities for any hero in your party. The first active skill you learn auto-equips to an empty hotbar slot, and right-clicking or double-clicking binds any of the eight slots from 1 to 8!",
                        "Ouvrez l'onglet Magies avec K — ou via la Fiche — et dépensez vos JP pour débloquer des compétences pour n'importe quel héros du groupe. Le premier sort actif appris s'équipe automatiquement, et un clic droit ou double-clic choisit n'importe quel emplacement de 1 à 8 !",
                        "Öffne den Reiter Magie mit K — oder über den Bogen — und nutze JP, um neue Fertigkeiten für jeden Gruppenhelden freizuschalten. Der erste erlernte aktive Zauber landet automatisch in der Leiste, und Rechts- oder Doppelklick belegt jeden der acht Plätze von 1 bis 8!",
                        "按 K 打开技能页（或从角色面板进入），消耗 JP 即可为队伍中任意英雄解锁新技能。学会的第一个主动技能会自动放入空栏位，右键或双击还能自由绑定 1 到 8 号任意快捷格！",
                        "افتح تبويب المهارات بـ K أو عبر الصحيفة، وأنفق JP لفتح مهارات جديدة لأي بطل في الفريق. تدخل أول مهارة نشطة تتعلمها تلقائياً للشريط، والنقر الأيمن أو المزدوج يضعها في أي خانة من 1 إلى 8!");
                    break;
                default:
                    line = Pick(lang,
                        "Lutem unidos e ficarão imbatíveis! Cada batalha em grupo gera experiência de Afinidade para todos os membros ativos ao mesmo tempo, liberando bônus permanentes de cinco até vinte e cinco por cento. Volte ao Controle da IA em Y, à Ficha em I ou troque de herói com TAB quando quiser!",
                        "Lutem unidos e ficarão imbatíveis! Cada batalha em grupo gera experiência de Afinidade para todos os membros ativos ao mesmo tempo, libertando bónus permanentes de cinco até vinte e cinco por cento. Volta ao Controlo da IA em Y, à Ficha em I ou troca de herói com TAB quando quiseres!",
                        "Fight as one and you will be unstoppable! Every battle together grants Affinity XP to all active party members simultaneously, unlocking permanent combat bonuses from five up to twenty-five percent. Revisit AI Control on Y, the Sheet on I, or swap heroes with TAB anytime!",
                        "Combattez ensemble et vous serez invincibles ! Chaque bataille offre de l'XP d'Affinité à tous les membres actifs en même temps, débloquant des bonus permanents de cinq à vingt-cinq pour cent. Retrouvez l'IA sur Y, la Fiche sur I ou changez de héros avec TAB !",
                        "Kämpft gemeinsam und ihr seid unaufhaltsam! Jeder Kampf schenkt allen aktiven Mitgliedern gleichzeitig Affinitäts-EP und schaltet dauerhafte Kampfboni von fünf bis fünfundzwanzig Prozent frei. Y öffnet die KI, I den Bogen und TAB wechselt den Helden!",
                        "并肩作战将所向披靡！每场团队战斗都会同时为所有参战成员积累羁绊经验，解锁百分之五到百分之二十五的永久战斗加成。随时按 Y 调整 AI、按 I 整理装备，或按 TAB 切换英雄！",
                        "قاتلوا معاً وستصبحون لا تُقهرون! تمنح كل معركة جماعية خبرة الألفة لجميع الأعضاء النشطين معاً، وتفتح مكافآت قتال دائمة من خمسة إلى خمسة وعشرين بالمئة. عُد للذكاء عبر Y وللصحيفة عبر I وبدّل البطل بـ TAB متى شئت!");
                    break;
            }

            return new AnuAiGuideCompanionLine(expr, line, $"syraa_party_{stepIndex:00}");
        }

        private static AnuAiGuideCompanionLine GetTerraNovaRtsCompanionLine(int stepIndex, GameLanguage lang)
        {
            AnuAiGuideExpression expr = stepIndex == 0
                ? AnuAiGuideExpression.Idle
                : (stepIndex >= 4 ? AnuAiGuideExpression.Proud : AnuAiGuideExpression.Tactical);
            string line;

            switch (stepIndex)
            {
                case 0:
                    line = Pick(lang,
                        "Bem-vindo ao comando tático de Terra Nova! As ondas inimigas estão contidas enquanto eu guio você. Primeiro, clique no botão Base mais para ativar seu Centro de Comando e liberar toda a produção.",
                        "Bem-vindo ao comando tático de Terra Nova! As ondas inimigas estão contidas enquanto te guio. Primeiro, clica no botão Base mais para ativar o teu Centro de Comando e libertar toda a produção.",
                        "Welcome to tactical command on Terra Nova, Commander! Enemy waves are held back while I guide you. First, click the Upgrade Base button to activate your Command Center and unlock production.",
                        "Bienvenue au commandement tactique de Terra Nova ! Les vagues ennemies sont retenues pendant que je vous guide. Cliquez d'abord sur le bouton Base pour activer votre Centre de Commandement et débloquer la production.",
                        "Willkommen im taktischen Kommando von Terra Nova! Feindliche Wellen bleiben zurückgehalten, während ich dich anleite. Klicke zuerst auf Base ausbauen, um deine Kommandozentrale zu aktivieren und die Produktion zu starten.",
                        "欢迎来到新星战场的战术指挥台！在我引导期间敌军波次已暂时冻结。首先点击基地升级按钮，激活您的指挥中心并开启生产线。",
                        "مرحباً بك في القيادة التكتيكية على تيرا نوفا! الموجات المعادية متوقفة مؤقتاً أثناء إرشادي لك. أولاً انقر زر تطوير القاعدة لتفعيل مركز القيادة وفتح الإنتاج.");
                    break;
                case 1:
                    line = Pick(lang,
                        "Centro de Comando online! Agora clique no botão Minerador para construir um robô de mineração e aguarde enquanto ele recolhe e entrega Minerais e Matéria Orgânica na sua base.",
                        "Centro de Comando online! Agora clica no botão Minerador para construir um robô de mineração e aguarda enquanto ele recolhe e entrega Minerais e Matéria Orgânica na tua base.",
                        "Command Center online! Now click the Miner button to build one mining robot, then wait as it gathers and delivers both Minerals and Organic Matter to your base.",
                        "Centre de Commandement actif ! Cliquez maintenant sur le bouton Mineur pour construire un robot extracteur, puis attendez qu'il rapporte des Minéraux et de la Matière Organique à votre base.",
                        "Kommandozentrale ist online! Klicke nun auf Bergbauroboter, um einen Roboter zu bauen, und warte, bis er Mineralien und organische Materie zu deiner Basis liefert.",
                        "指挥中心已上线！现在点击采矿机按钮建造一台采矿机器人，等待它将矿物与有机质运送回基地。",
                        "مركز القيادة متصل! انقر الآن زر المنقّب لبناء روبوت تعدين واحد، ثم انتظر حتى يوصل المعادن والمادة العضوية إلى قاعدتك.");
                    break;
                case 2:
                    line = Pick(lang,
                        "Os recursos estão fluindo! Agora clique no botão Soldado para recrutar suas tropas de linha de frente no Quartel e formar a primeira força de assalto.",
                        "Os recursos estão a fluir! Agora clica no botão Soldado para recrutar as tuas tropas da linha da frente no Quartel e formar a primeira força de assalto.",
                        "Resources are flowing smoothly! Now click the Soldier button to recruit frontline troops from your Barracks and assemble your first strike squad.",
                        "Les ressources arrivent ! Cliquez maintenant sur le bouton Soldat pour recruter des troupes de première ligne dans la Caserne et former votre première escouade.",
                        "Die Ressourcen fließen! Klicke jetzt auf Soldat, um Fronttruppen in der Kaserne auszubilden und deinen ersten Stoßtrupp aufzustellen.",
                        "资源已经源源不断！现在点击士兵按钮，在兵营中招募前线部队，组建您的第一支突击小队。",
                        "الموارد تتدفق بسلاسة! انقر الآن زر الجندي لتجنيد قوات الخط الأمامي في الثكنات وتشكيل فرقة الهجوم الأولى.");
                    break;
                case 3:
                    line = Pick(lang,
                        "Seu esquadrão está pronto para avançar! Clique no botão Atacar Base para enviar suas tropas contra o inimigo. E lembre-se: seus heróis mantêm movimento livre em WASD para liderar o ataque!",
                        "O teu esquadrão está pronto para avançar! Clica no botão Atacar Base para enviar as tuas tropas contra o inimigo. E lembra-te: os teus heróis mantêm movimento livre em WASD para liderar o ataque!",
                        "Your squad is ready to roll! Click the Attack Base button to send your troops marching against the enemy. Remember, your heroes keep full free WASD movement so you can lead the charge yourself!",
                        "Votre escouade est prête ! Cliquez sur le bouton Attaquer la Base pour lancer vos troupes contre l'ennemi. Vos héros conservent leur déplacement libre en WASD pour mener l'assaut !",
                        "Dein Trupp ist einsatzbereit! Klicke auf Basis angreifen, um deine Truppen loszuschicken. Deine Helden behalten volle freie WASD-Bewegung, damit du den Angriff anführen kannst!",
                        "您的小队已经整装待发！点击进攻基地按钮即可命令部队推进。同时您的英雄依然可以用 WASD 自由移动，亲自率队冲锋！",
                        "فرقتك مستعدة للتقدم! انقر زر مهاجمة القاعدة لإرسال قواتك نحو العدو، وتذكّر أن أبطالك يحتفظون بحرية الحركة عبر WASD لقيادة الهجوم بنفسك!");
                    break;
                default:
                    line = Pick(lang,
                        "Batalha em tempo real ativa! Agora destrua a Cidadela Arconte inimiga para conquistar Terra Nova, expulsar a invasão e liberar renda passiva por hora para o seu império!",
                        "Batalha em tempo real ativa! Agora destrói a Cidadela Arconte inimiga para conquistar Terra Nova, expulsar a invasão e libertar rendimento passivo por hora para o teu império!",
                        "Live battlefield engaged! Now shatter the enemy Archon Citadel to conquer Terra Nova, drive back the invasion, and unlock steady hourly income for your empire!",
                        "La bataille en temps réel est lancée ! Détruisez la Citadelle Archonte ennemie pour conquérir Terra Nova et débloquer un revenu horaire permanent pour votre empire !",
                        "Die Echtzeitschlacht läuft! Zerstöre nun die feindliche Archon-Zitadelle, um Terra Nova zu erobern und ein stündliches Einkommen für dein Imperium freizuschalten!",
                        "实时大战已全面打响！现在摧毁敌方的执政官堡垒，征服新星战场，为您的帝国解锁持续的每小时收益！",
                        "المعركة الفورية مشتعلة الآن! دمّر قلعة الأركون المعادية لفتح تيرا نوفا وإطلاق دخل ساعي ثابت لإمبراطوريتك!");
                    break;
            }

            return new AnuAiGuideCompanionLine(expr, line, $"syraa_rts_{stepIndex:00}");
        }
    }
}
