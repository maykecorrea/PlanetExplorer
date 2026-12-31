using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Overlay dedicada do Modo RTS de Terra Nova (encaixada sobre o Canvas do SquadHud):
    /// - Barra de HP da Base Inimiga (Cidadela Arconde) no topo central
    /// - Contador de Matéria Orgânica
    /// - Tutorial interativo guiado em 4 passos (sem paredes de texto, destaque pulsante no botão-alvo)
    /// - Dock rápido de ações da Base (Colocar/Evoluir Base, Construir, Minerador, Soldado, Defesa),
    ///   Comandos exclusivos das Tropas (Atacar Base Inimiga / Defender Base / Seguir Herói)
    ///   e Toggle de Movimento Livre do Esquadrão de Heróis (WASD).
    /// </summary>
    public sealed class TerraNovaRtsHudOverlay : MonoBehaviour
    {
        public Action OnEstablishOrUpgradeBase;
        public Action OnTrainMinerRobot;
        public Action OnTrainSoldier;
        public Action OnUpgradeDefenseTower;
        public Action OnToggleHeroGuardStance;
        public Action OnTroopsAttackEnemyBase;
        public Action OnTroopsDefendBase;
        public Action OnTroopsFollowHero;
        public Action OnToggleHeroFreeMove;
        public Action OnSkipTutorial;
        public Action OnReplayTutorial;
        public Action<string> OnFreePlaceBuilding;

        public bool HeroGuardActive { get; set; }

        private const string InvulnerableOwnerId = "terra-nova-rts-tutorial";
        private const string PcRoot = "Textures/UI/PlanetaryConquest/";
        private const string CardSlotFramePath = PcRoot + "frame_conquest_card_slot";
        private const string PcIconsRoot = PcRoot + "Icons/";
        private const string IconUpgradePath = PcIconsRoot + "icon_pc_upgrade";
        private const string IconBuildPath = PcIconsRoot + "icon_pc_build";
        private const string IconWorkerPath = PcIconsRoot + "icon_pc_worker";
        private const string IconArmyPath = PcIconsRoot + "icon_pc_army";
        private const string IconAttackMovePath = PcIconsRoot + "icon_pc_attack_move";
        private const string IconHoldPath = PcIconsRoot + "icon_pc_hold";
        private const string IconRallyPath = PcIconsRoot + "icon_pc_rally";
        private const string IconCheckPath = PcIconsRoot + "icon_pc_check";
        private const string IconCrystalPath = PcIconsRoot + "icon_pc_crystal";
        private const string IconSupplyPath = PcIconsRoot + "icon_pc_supply";
        private const string IconClosePath = PcIconsRoot + "icon_pc_close";
        private const string IconStarPath = PcIconsRoot + "icon_pc_star";

        private static string LocKey(string key, string pt, string en) => ConquestLocalization.T(key, pt, en);
        private static string Pick7(GameLanguage lang, string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            switch (lang)
            {
                case GameLanguage.EN: return en;
                case GameLanguage.BR: return br;
                case GameLanguage.PT: return pt;
                case GameLanguage.CH: return ch;
                case GameLanguage.FR: return fr;
                case GameLanguage.AL: return al;
                case GameLanguage.AR: return ar;
                default: return br;
            }
        }
        private static string LocOr7(string key, string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            var lang = LocalizationCatalog.ActiveLanguage;
            const string sentinel = "\u0001";
            string resolved = ConquestLocalization.Get(lang, key, sentinel, sentinel);
            if (!string.Equals(resolved, sentinel, StringComparison.Ordinal))
                return resolved;
            return Pick7(lang, en, br, pt, ch, fr, al, ar);
        }
        private static string LocPt(string pt) => LocalizationCatalog.TranslateText(pt);

        private RectTransform _rootRt;
        private float _lastLayoutW = -1f;
        private float _lastLayoutH = -1f;
        private float _lastTutTopY = -138f;
        private float _lastTutMaxH = 380f;

        private SquadBattleSim _lastSim;
        private GameLanguage _builtLang = GameLanguage.BR;
        private bool _lastHeroFreeMoveEnabled;

        private RectTransform _enemyBarRoot;
        private Image _enemyHpFill;
        private Text _enemyHpText;
        private Text _enemyTitleText;
        private float _lastEnemyHp01 = 1f;
        private float _enemyHitFlash;

        private RectTransform _tutorialCard;
        private Text _tutTitle;
        private Text _tutBody;
        private Text _tutProgress;
        private Text _tutSkipTxt;
        private readonly Image[] _tutDots = new Image[4];
        private GameObject _tutSkipBtn;
        private GameObject _replayTutBtn;
        private RectTransform _replayTutBtnRt;
        private Text _replayTutTxt;
        private float _completionBannerTimer;
        private bool _wasTutorialActive;
        private int _lastSpokenRtsStep = -1;
        private GameLanguage _lastSpokenRtsLang = GameLanguage.BR;
        private bool _hasSpokenRtsLang;
        private bool _startedRtsVoice;
        private float _lastTutorialHeight = 204f;

        private RectTransform _dockRoot;
        private RectTransform _buildStrip;
        private bool _buildStripOpen;
        private readonly Dictionary<string, (Button btn, Image bg, Outline glow, Text txt)> _actionButtons =
            new Dictionary<string, (Button, Image, Outline, Text)>(StringComparer.Ordinal);
        private readonly Dictionary<string, RectTransform> _buildStripBtns =
            new Dictionary<string, RectTransform>(StringComparer.Ordinal);
        private readonly List<(Text txt, string id)> _buildStripLabels = new List<(Text, string)>();
        private Image _heroFreeMoveBg;
        private Image _heroFreeMoveIcon;
        private Text _heroFreeMoveTxt;
        private Image _guardIcon;

        private string _activeHighlightKey = "";
        private RectTransform _pointerBeaconRt;
        private Image _pointerBeaconImg;
        private Sprite _pointerBeaconSprite;
        private readonly List<Sprite> _createdSprites = new List<Sprite>();
        private static Sprite _cardSlotFrameSprite;
        private static bool _cardSlotFrameLoaded;
        private static Font _fallbackFont;
        private static Sprite _white;

        private static Font UiFont
        {
            get
            {
                var body = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
                if (body != null) return body;
                return _fallbackFont != null ? _fallbackFont : (_fallbackFont = Resources.Load<Font>("LegacyRuntime") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            }
        }
        private static Sprite WhiteSprite
        {
            get
            {
                if (_white != null) return _white;
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                t.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                t.Apply();
                _white = Sprite.Create(t, new Rect(0, 0, 2, 2), new Vector2(0.5f, 0.5f));
                return _white;
            }
        }
        private static Sprite CardSlotFrameSprite
        {
            get
            {
                if (_cardSlotFrameLoaded && _cardSlotFrameSprite != null) return _cardSlotFrameSprite;
                _cardSlotFrameLoaded = true;
                var tex = Resources.Load<Texture2D>(CardSlotFramePath);
                if (tex != null)
                {
                    _cardSlotFrameSprite = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f),
                        100f,
                        0,
                        SpriteMeshType.FullRect,
                        new Vector4(44f, 44f, 44f, 44f));
                }
                return _cardSlotFrameSprite;
            }
        }

        private static readonly Color BgObsidian = new Color(0.03f, 0.03f, 0.04f, 0.94f);
        private static readonly Color BtnObsidian = new Color(0.04f, 0.04f, 0.05f, 0.95f);
        private static readonly Color Gold = new Color(0.96f, 0.80f, 0.36f, 1f);
        private static readonly Color Emerald = new Color(0.32f, 0.92f, 0.58f, 1f);
        private static readonly Color Crimson = new Color(0.95f, 0.28f, 0.32f, 1f);
        private static readonly Color Cyan = new Color(0.45f, 0.88f, 1f, 1f);

        public static TerraNovaRtsHudOverlay Create(RectTransform hudRoot)
        {
            var go = new GameObject("TerraNovaRtsOverlay", typeof(RectTransform));
            go.transform.SetParent(hudRoot, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;

            var ov = go.AddComponent<TerraNovaRtsHudOverlay>();
            ov.BuildUi(rt);
            return ov;
        }

        public void SkipAll()
        {
            _wasTutorialActive = false;
            _completionBannerTimer = 0f;
            _activeHighlightKey = "";
            StopAndResetRtsVoice();
            if (_tutorialCard != null) _tutorialCard.gameObject.SetActive(false);
            HideAndResetPointerBeacon();
            if (OnSkipTutorial != null)
                OnSkipTutorial.Invoke();
            else
                _lastSim?.TerraNovaTutorial?.Skip();
        }

        public void ReplayTutorial()
        {
            _completionBannerTimer = 0f;
            _wasTutorialActive = true;
            _lastSpokenRtsStep = -1;
            _hasSpokenRtsLang = false;
            if (OnReplayTutorial != null)
                OnReplayTutorial.Invoke();
            else
                _lastSim?.TerraNovaTutorial?.ResetForReplay();
        }

        private static string FormatEnemyBaseTitle(string baseName) =>
            LocOr7("tn.hud.enemy_base_fmt", $"ENEMY BASE | {baseName}", $"BASE INIMIGA | {baseName}", $"BASE INIMIGA | {baseName}", $"敌方基地 | {baseName}", $"BASE ENNEMIE | {baseName}", $"FEINDBASIS | {baseName}", $"قاعدة العدو | {baseName}");

        private static string ReplayTutorialLabel() =>
            LocOr7("tn.hud.replay_tut", "Replay Tutorial", "Rever Tutorial", "Rever Tutorial", "重看教程", "Revoir tutoriel", "Tutorial neu", "إعادة الشرح");

        private static string BuildFreeMoveButtonText(bool enabled)
        {
            string label = enabled
                ? LocKey("hud.free_cam_on", "Câmera Livre: ON", "Free Cam: ON")
                : LocKey("hud.free_cam_off", "Câmera Livre: OFF", "Free Cam: OFF");
            return "[V] " + label;
        }

        private static string BuildStripLabelForId(string id)
        {
            switch (id)
            {
                case SquadCatalog.ExpMain:
                    return LocOr7("tn.hud.build_main", "Base (400)", "Base/Exp. (400)", "Base/Exp. (400)", "基地 (400)", "Base (400)", "Basis (400)", "قاعدة (400)");
                case SquadCatalog.ExpBarracks:
                    return LocOr7("tn.hud.build_barracks", "Barracks (150)", "Quartel (150)", "Quartel (150)", "兵营 (150)", "Caserne (150)", "Kaserne (150)", "ثكنة (150)");
                case SquadCatalog.ExpTower:
                    return LocOr7("tn.hud.build_tower", "Tower (120)", "Torre (120)", "Torre (120)", "防御塔 (120)", "Tour (120)", "Turm (120)", "برج (120)");
                case SquadCatalog.ExpSupply:
                    return LocOr7("tn.hud.build_supply_pylon", "Supply Pylon +8 (100)", "Pilar Supr. +8 (100)", "Pilar Supr. +8 (100)", "补给塔 +8 (100)", "Pylône +8 (100)", "Vers.-Pylon +8 (100)", "عمود إمداد +8 (100)");
                case SquadCatalog.ExpForge:
                    return LocOr7("tn.hud.build_forge", "Forge (150)", "Forja (150)", "Forja (150)", "锻炉 (150)", "Forge (150)", "Schmiede (150)", "مسبك (150)");
                default:
                    return LocOr7("tn.hud.build_refinery", "Refinery (160)", "Refinaria (160)", "Refinaria (160)", "精炼厂 (160)", "Raffinerie (160)", "Raffinerie (160)", "مصفاة (160)");
            }
        }

        private static string FormatAlignedTutorialInstruction(TerraNovaRtsTutorialState tut, GameLanguage lang)
        {
            string body = tut.StepInstruction ?? "";
            switch (tut.Step)
            {
                case TerraNovaTutorialStep.Step2_BuildMinersAndGather:
                    if (!ContainsAnyIgnoreCase(body, "unidades vivas", "living units", "living troops", "生物", "vivantes", "lebende", "الحية"))
                    {
                        body += Pick7(lang,
                            " Organic Matter trains living units, while mechanical units cost only Crystal and Metal.",
                            " Matéria Orgânica treina tropas e unidades vivas; unidades mecânicas usam apenas Cristal e Metal.",
                            " A Matéria Orgânica treina tropas e unidades vivas; as mecânicas usam apenas Cristal e Metal.",
                            " 有机质用于训练生物单位，机械单位仅消耗水晶与金属。",
                            " La Matière organique forme les unités vivantes ; les mécaniques coûtent seulement Cristal et Métal.",
                            " Organik bildet lebende Einheiten aus; mechanische kosten nur Kristall und Metall.",
                            " تُستخدم المادة العضوية لتدريب الوحدات الحية، بينما تستهلك الآلية البلورات والفلزات فقط.");
                    }
                    break;
                case TerraNovaTutorialStep.Step3_TrainSoldiers:
                    if (!ContainsAnyIgnoreCase(body, "Pilares de Suprimento", "Supply Pylons", "补给塔", "Pylônes de ravitaillement", "Versorgungspylone", "أعمدة الإمداد"))
                    {
                        body += Pick7(lang,
                            " Build Supply Pylons ([B]) when capped, and keep Organic Matter flowing for living troops.",
                            " Construa Pilares de Suprimento ([B]) ao atingir o limite e mantenha Matéria Orgânica para tropas vivas.",
                            " Construa Pilares de Suprimento ([B]) ao atingir o limite e mantenha Matéria Orgânica para tropas vivas.",
                            " 达到上限时请通过 [B] 建造补给塔，并保持有机质以训练生物部队。",
                            " Construisez des Pylônes de ravitaillement ([B]) au plafond et gardez de la Matière organique pour les troupes vivantes.",
                            " Baue Versorgungspylone ([B]) am Limit und halte Organik für lebende Truppen bereit.",
                            " ابنِ أعمدة الإمداد ([B]) عند بلوغ الحد وحافظ على المادة العضوية للوحدات الحية.");
                    }
                    break;
                case TerraNovaTutorialStep.Step4_CommandAttack:
                    if (!ContainsAnyIgnoreCase(body, "Terra Nova"))
                    {
                        body += Pick7(lang,
                            " Push toward the Archon Citadel on Terra Nova.",
                            " Avance contra a Cidadela Arconde em Terra Nova.",
                            " Avance contra a Cidadela Arconde em Terra Nova.",
                            " 向 Terra Nova 的执政官堡垒推进。",
                            " Avancez vers la Citadelle Archonte sur Terra Nova.",
                            " Stoße zur Archon-Zitadelle auf Terra Nova vor.",
                            " تقدّم نحو قلعة الأركون في Terra Nova.");
                    }
                    break;
            }
            return body;
        }

        private static bool ContainsAnyIgnoreCase(string source, params string[] terms)
        {
            if (string.IsNullOrEmpty(source) || terms == null) return false;
            for (int i = 0; i < terms.Length; i++)
            {
                if (!string.IsNullOrEmpty(terms[i]) && source.IndexOf(terms[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static string GetAlignedRtsVoiceLine(int stepIdx, GameLanguage lang, string catalogFallback)
        {
            switch (stepIdx)
            {
                case 0:
                    return Pick7(lang,
                        "Welcome to tactical command on Terra Nova, Commander! Enemy waves are held back while I guide you. First, click Place Base, or press B and place your Citadel to activate your Command Center.",
                        "Bem-vindo ao comando tático de Terra Nova! As ondas inimigas estão contidas enquanto eu guio você. Primeiro, clique em Colocar Base ou abra Construir em B e posicione sua Cidadela para ativar o Centro de Comando.",
                        "Bem-vindo ao comando tático de Terra Nova! As ondas inimigas estão contidas enquanto te guio. Primeiro, clica em Colocar Base ou abre Construir em B e posiciona a tua Cidadela para ativar o Centro de Comando.",
                        "欢迎来到 Terra Nova 战术指挥台！在我引导期间敌军波次已暂时冻结。首先点击放置基地，或按 B 放置堡垒以激活您的指挥中心。",
                        "Bienvenue au commandement tactique de Terra Nova ! Les vagues ennemies sont retenues pendant que je vous guide. Cliquez d'abord sur Placer base, ou ouvrez Construire avec B pour placer votre Citadelle.",
                        "Willkommen im taktischen Kommando von Terra Nova! Feindliche Wellen bleiben zurückgehalten, während ich dich anleite. Klicke zuerst auf Basis setzen oder drücke B, um deine Zitadelle zu platzieren.",
                        "مرحباً بك في القيادة التكتيكية على Terra Nova! الموجات المعادية متوقفة مؤقتاً أثناء إرشادي لك. أولاً انقر وضع القاعدة أو اضغط B لوضع القلعة وتفعيل مركز القيادة.");
                case 1:
                    return Pick7(lang,
                        "Command Center online! Now click Miner to build a collector and gather Crystal, Metal, and Organic Matter. Remember, Organic Matter is used to train your living troops and units.",
                        "Centro de Comando online! Agora clique em Minerador para construir um coletor e aguarde a entrega de Cristal, Metal e Matéria Orgânica. Lembre-se: Matéria Orgânica treina suas tropas e unidades vivas.",
                        "Centro de Comando online! Agora clica em Mineiro para construir um coletor e aguarda a entrega de Cristal, Metal e Matéria Orgânica. Lembra-te: a Matéria Orgânica treina as tuas tropas e unidades vivas.",
                        "指挥中心已上线！现在点击采矿机建造采集者，采集水晶、金属和有机质。记住，有机质用于训练您的生物部队与单位。",
                        "Centre de Commandement actif ! Cliquez sur Mineur pour construire un récolteur et livrer Cristal, Métal et Matière organique. La Matière organique sert à former vos unités vivantes.",
                        "Kommandozentrale online! Klicke auf Bergarbeiter, um einen Sammler zu bauen und Kristall, Metall sowie Organik zu liefern. Organik wird für deine lebenden Truppen und Einheiten benötigt.",
                        "مركز القيادة متصل! انقر الآن على عامل منجم لبناء حاصدة وجمع البلورات والفلزات والمادة العضوية. تذكّر أن المادة العضوية تُستخدم لتدريب وحداتك الحية.");
                case 2:
                    return Pick7(lang,
                        "Resources are flowing smoothly! Now click Soldier to recruit living troops from your Barracks using Organic Matter. Whenever you hit your cap, press B and build Supply Pylons.",
                        "Os recursos estão fluindo! Agora clique em Soldado para recrutar tropas vivas no Quartel usando Matéria Orgânica. Se atingir o limite, abra Construir em B e erga Pilares de Suprimento.",
                        "Os recursos estão a fluir! Agora clica em Soldado para recrutar tropas vivas no Quartel usando Matéria Orgânica. Se atingires o limite, abre Construir em B e ergue Pilares de Suprimento.",
                        "资源已源源不断！现在点击士兵，在兵营中使用有机质招募生物部队。达到补给上限时，按 B 建造补给塔即可扩容。",
                        "Les ressources arrivent ! Cliquez sur Soldat pour recruter des troupes vivantes dans la Caserne avec de la Matière organique. Au plafond, appuyez sur B et construisez des Pylônes de ravitaillement.",
                        "Die Ressourcen fließen! Klicke auf Soldat, um lebende Truppen mit Organik in der Kaserne auszubilden. Wenn du das Limit erreichst, drücke B und baue Versorgungspylone.",
                        "الموارد تتدفق بسلاسة! انقر الآن على الجندي لتجنيد قوات حية في الثكنات باستخدام المادة العضوية. وعند بلوغ الحد، اضغط B وابنِ أعمدة الإمداد.");
                case 3:
                    return Pick7(lang,
                        "Your squad is ready to roll! Click Attack Base to send your troops against the Archon Citadel on Terra Nova. Press V for free hero movement with WASD and G for Guard stance.",
                        "Seu esquadrão está pronto! Clique em Atacar Base para enviar suas tropas contra a Cidadela Arconde em Terra Nova. Use V para movimento livre dos heróis em WASD e G para postura de Defesa.",
                        "O teu esquadrão está pronto! Clica em Atacar Base para enviar as tuas tropas contra a Cidadela Arconde em Terra Nova. Usa V para movimento livre dos heróis em WASD e G para postura de Defesa.",
                        "您的小队已准备就绪！点击攻击基地，向 Terra Nova 的执政官堡垒发动进攻。按 V 启用英雄 WASD 自由移动，按 G 切换防御姿态。",
                        "Votre escouade est prête ! Cliquez sur Attaquer base pour lancer l'assaut sur la Citadelle Archonte sur Terra Nova. Utilisez V pour déplacer vos héros en WASD et G pour la posture Garde.",
                        "Dein Trupp ist einsatzbereit! Klicke auf Basis angreifen, um die Archon-Zitadelle auf Terra Nova anzugreifen. Nutze V für freie Heldensteuerung mit WASD und G für die Verteidigungshaltung.",
                        "فرقتك مستعدة! انقر مهاجمة القاعدة لإرسال قواتك نحو قلعة الأركون في Terra Nova. استخدم V لحركة الأبطال الحرة عبر WASD وG لوضعية الدفاع.");
                case 4:
                    return Pick7(lang,
                        "Live battlefield engaged! Keep expanding with Supply Pylons and shatter the Archon Citadel to conquer Terra Nova and unlock steady hourly income for your empire!",
                        "Batalha em tempo real ativa! Continue expandindo com Pilares de Suprimento e destrua a Cidadela Arconde para conquistar Terra Nova e liberar renda passiva por hora para o seu império!",
                        "Batalha em tempo real ativa! Continua a expandir com Pilares de Suprimento e destrói a Cidadela Arconde para conquistar Terra Nova e libertar rendimento passivo por hora para o teu império!",
                        "实时大战已打响！继续建造补给塔扩充兵力，摧毁执政官堡垒以征服 Terra Nova，为帝国解锁持续的每小时收益！",
                        "La bataille en temps réel est lancée ! Développez vos Pylônes de ravitaillement et détruisez la Citadelle Archonte pour conquérir Terra Nova et débloquer un revenu horaire permanent !",
                        "Die Echtzeitschlacht läuft! Baue weiter Versorgungspylone aus und zerstöre die Archon-Zitadelle, um Terra Nova zu erobern und stündliches Einkommen freizuschalten!",
                        "المعركة الفورية مشتعلة! واصل التوسع بأعمدة الإمداد ودمّر قلعة الأركون لفتح Terra Nova وإطلاق دخل ساعي ثابت لإمبراطوريتك!");
                default:
                    return catalogFallback;
            }
        }

        private void BuildUi(RectTransform root)
        {
            _rootRt = root;
            _builtLang = LocalizationCatalog.ActiveLanguage;

            // 1. Barra de HP da Base Inimiga (topo central abaixo da TacticalBar, acima do BiomeHazardBanner em -184px)
            _enemyBarRoot = MakePanel(root, "TerraNovaEnemyBaseBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(-94f, -138f), new Vector2(460f, 40f), BgObsidian);
            AddCardSlotFrame(_enemyBarRoot, 0.72f, new Color(1f, 0.44f, 0.48f, 1f));
            AddBorder(_enemyBarRoot.gameObject, new Color(0.92f, 0.28f, 0.34f, 0.90f));

            _enemyTitleText = MakeText(_enemyBarRoot, "Title",
                FormatEnemyBaseTitle(LocOr7("tn.hud.archon_citadel", "ARCHON CITADEL", "CIDADELA ARCONDE", "CIDADELA ARCONDE", "执政官堡垒", "CITADELLE ARCHONTE", "ARCHON-ZITADELLE", "قلعة الأركون")),
                13, TextAnchor.MiddleLeft,
                new Vector2(12f, -3f), new Vector2(290f, 18f), new Color(1f, 0.76f, 0.80f), FontStyle.Bold);
            _enemyTitleText.resizeTextForBestFit = true;
            _enemyTitleText.resizeTextMinSize = 10;
            _enemyTitleText.resizeTextMaxSize = 13;
            _enemyHpText = MakeText(_enemyBarRoot, "HpTxt", "2400 / 2400", 13, TextAnchor.MiddleRight,
                new Vector2(-12f, -3f), new Vector2(140f, 18f), Color.white, FontStyle.Bold, anchorRight: true);

            var hpBg = MakePanel(_enemyBarRoot, "HpBg",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(-24f, 12f), new Color(0.08f, 0.02f, 0.03f, 0.95f));
            var hpFillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            hpFillGo.transform.SetParent(hpBg, false);
            var hfrt = (RectTransform)hpFillGo.transform;
            hfrt.anchorMin = Vector2.zero; hfrt.anchorMax = Vector2.one;
            hfrt.offsetMin = Vector2.zero; hfrt.offsetMax = Vector2.zero;
            _enemyHpFill = hpFillGo.GetComponent<Image>();
            _enemyHpFill.sprite = WhiteSprite;
            _enemyHpFill.type = Image.Type.Filled;
            _enemyHpFill.fillMethod = Image.FillMethod.Horizontal;
            _enemyHpFill.color = Crimson;
            _enemyHpFill.fillAmount = 1f;

            // 2. Card do Tutorial Guiado Interativo (rail direito abaixo da TacticalBar em -138px, width 420px)
            _tutorialCard = MakePanel(root, "TerraNovaTutorialCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -138f), new Vector2(420f, 204f), BgObsidian);
            AddCardSlotFrame(_tutorialCard, 0.78f, Gold);
            AddBorder(_tutorialCard.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.85f));

            _tutTitle = MakeText(_tutorialCard, "TutTitle",
                LocOr7("tn.tut.step1.title", "STEP 1/4 | BUILD BASE", "PASSO 1/4 | MONTAR A BASE", "PASSO 1/4 | MONTAR A BASE", "步骤 1/4 | 建造基地", "ÉTAPE 1/4 | CONSTRUIRE LA BASE", "SCHRITT 1/4 | BASIS BAUEN", "خطوة 1/4 | بناء القاعدة"),
                14, TextAnchor.MiddleLeft,
                new Vector2(16f, -10f), new Vector2(310f, 24f), Gold, FontStyle.Bold);
            _tutTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutTitle.verticalOverflow = VerticalWrapMode.Overflow;

            var skipBtn = MakeButton(_tutorialCard, "SkipBtn", new Vector2(334f, -10f), new Vector2(70f, 24f),
                BtnObsidian, SkipAll);
            AddBorder(skipBtn.gameObject, new Color(0.75f, 0.80f, 0.90f, 0.55f));
            AddPngIcon((RectTransform)skipBtn.transform, "SkipIcon", IconClosePath, new Vector2(5f, -5f), 14f);
            _tutSkipTxt = MakeText((RectTransform)skipBtn.transform, "Txt",
                LocOr7("tn.hud.skip", "Skip", "Pular", "Ignorar", "跳过", "Passer", "Überspr.", "تخطي"),
                11, TextAnchor.MiddleCenter,
                new Vector2(19f, 0f), new Vector2(47f, 24f), new Color(0.88f, 0.92f, 0.98f), FontStyle.Bold);
            _tutSkipTxt.resizeTextForBestFit = true;
            _tutSkipTxt.resizeTextMinSize = 10;
            _tutSkipTxt.resizeTextMaxSize = 11;
            _tutSkipBtn = skipBtn.gameObject;

            _tutBody = MakeText(_tutorialCard, "TutBody", "", 13, TextAnchor.UpperLeft,
                new Vector2(16f, -42f), new Vector2(388f, 100f), new Color(0.92f, 0.95f, 1f), FontStyle.Normal);
            _tutBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutBody.verticalOverflow = VerticalWrapMode.Truncate;
            _tutBody.resizeTextForBestFit = true;
            _tutBody.resizeTextMinSize = 10;
            _tutBody.resizeTextMaxSize = 13;
            _tutBody.lineSpacing = 1.12f;

            _tutProgress = MakeText(_tutorialCard, "TutProg", "", 13, TextAnchor.MiddleLeft,
                new Vector2(16f, -152f), new Vector2(388f, 24f), Emerald, FontStyle.Bold);
            _tutProgress.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutProgress.verticalOverflow = VerticalWrapMode.Truncate;
            _tutProgress.resizeTextForBestFit = true;
            _tutProgress.resizeTextMinSize = 10;
            _tutProgress.resizeTextMaxSize = 13;

            for (int i = 0; i < 4; i++)
            {
                var dot = MakePanel(_tutorialCard, "Dot" + i,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f + i * 99f, 12f), new Vector2(91f, 7f), new Color(0.08f, 0.09f, 0.12f, 1f));
                _tutDots[i] = dot.GetComponent<Image>();
            }
            _tutorialCard.gameObject.SetActive(false);

            // Botao discreto Replay Tutorial (visivel no rail direito quando o card de tutorial esta fechado)
            var replayBtn = MakeButton(root, "TerraNovaReplayTutBtn", Vector2.zero, new Vector2(156f, 28f),
                BgObsidian, ReplayTutorial);
            _replayTutBtnRt = (RectTransform)replayBtn.transform;
            _replayTutBtnRt.anchorMin = new Vector2(1f, 1f);
            _replayTutBtnRt.anchorMax = new Vector2(1f, 1f);
            _replayTutBtnRt.pivot = new Vector2(1f, 1f);
            _replayTutBtnRt.anchoredPosition = new Vector2(-16f, -138f);
            AddCardSlotFrame(_replayTutBtnRt, 0.60f, Gold);
            AddBorder(replayBtn.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.72f));
            AddPngIcon(_replayTutBtnRt, "ReplayIcon", IconStarPath, new Vector2(7f, -6f), 16f);
            _replayTutTxt = MakeText(_replayTutBtnRt, "Txt", ReplayTutorialLabel(), 11, TextAnchor.MiddleCenter,
                new Vector2(26f, 0f), new Vector2(124f, 28f), Gold, FontStyle.Bold);
            _replayTutTxt.resizeTextForBestFit = true;
            _replayTutTxt.resizeTextMinSize = 10;
            _replayTutTxt.resizeTextMaxSize = 11;
            _replayTutBtn = replayBtn.gameObject;
            _replayTutBtn.SetActive(false);

            // 3. Dock Rapido de Acoes RTS (escalado e reposicionado responsivamente em ApplyResponsiveLayout)
            _dockRoot = MakePanel(root, "TerraNovaRtsDock",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-128f, 256f), new Vector2(1204f, 48f), BgObsidian);
            AddCardSlotFrame(_dockRoot, 0.68f, new Color(0.55f, 0.82f, 1f, 1f));
            AddBorder(_dockRoot.gameObject, new Color(0.45f, 0.78f, 1f, 0.68f));

            float x = 10f;
            AddDockAction("base", IconUpgradePath,
                LocOr7("tn.hud.place_base", "Place Base", "Colocar Base", "Colocar Base", "放置基地", "Placer base", "Basis setzen", "وضع القاعدة"),
                BtnObsidian, Gold, x, 130f, () => OnEstablishOrUpgradeBase?.Invoke()); x += 136f;
            AddDockAction("build", IconBuildPath,
                "[B] " + LocKey("cmd.build", "Construir", "Build"),
                BtnObsidian, Gold, x, 118f, ToggleBuildStrip); x += 124f;
            AddDockAction("miner", IconWorkerPath,
                LocOr7("tn.hud.miner", "Miner", "Minerador", "Mineiro", "采矿机", "Mineur", "Bergarbeiter", "عامل منجم"),
                BtnObsidian, Emerald, x, 110f, () => OnTrainMinerRobot?.Invoke()); x += 116f;
            AddDockAction("soldier", IconArmyPath,
                LocOr7("tn.hud.soldier", "Soldier", "Soldado", "Soldado", "士兵", "Soldat", "Soldat", "جندي"),
                BtnObsidian, Cyan, x, 106f, () => OnTrainSoldier?.Invoke()); x += 112f;
            AddDockAction("guard", IconHoldPath,
                "[G] " + LocKey("cmd.defend", "Defesa", "Defense"),
                BtnObsidian, new Color(0.85f, 0.90f, 1f), x, 116f, () =>
            {
                if (OnToggleHeroGuardStance != null) OnToggleHeroGuardStance.Invoke();
                else OnUpgradeDefenseTower?.Invoke();
            });
            _guardIcon = _actionButtons["guard"].btn.transform.Find("Icon")?.GetComponent<Image>();
            x += 122f;

            // Faixa retratil de Construcao Livre (sincronizada com escala/posicao do dock)
            _buildStrip = MakePanel(root, "TerraNovaBuildStrip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(-128f, 310f), new Vector2(1010f, 44f), BgObsidian);
            AddCardSlotFrame(_buildStrip, 0.72f, Gold);
            AddBorder(_buildStrip.gameObject, Gold);
            var buildItems = new (string id, string icon, Color txt)[]
            {
                (SquadCatalog.ExpMain, IconCrystalPath, Gold),
                (SquadCatalog.ExpBarracks, IconArmyPath, Cyan),
                (SquadCatalog.ExpTower, IconBuildPath, new Color(0.88f, 0.90f, 1f)),
                (SquadCatalog.ExpSupply, IconSupplyPath, Emerald),
                (SquadCatalog.ExpForge, IconUpgradePath, new Color(1f, 0.78f, 0.45f)),
                (SquadConquestCatalog.ExpMineRefinery, IconWorkerPath, new Color(0.65f, 0.96f, 0.85f)),
            };
            float bx = 8f;
            for (int bi = 0; bi < buildItems.Length; bi++)
            {
                var item = buildItems[bi];
                float bw = 160f;
                var bbtn = MakeButton(_buildStrip, "FreeBuild_" + item.id, new Vector2(bx, -5f), new Vector2(bw, 34f),
                    BtnObsidian, () =>
                    {
                        CloseBuildStrip();
                        OnFreePlaceBuilding?.Invoke(item.id);
                    });
                AddBorder(bbtn.gameObject, new Color(item.txt.r, item.txt.g, item.txt.b, 0.55f));
                AddPngIcon((RectTransform)bbtn.transform, "Icon", item.icon, new Vector2(7f, -8f), 18f);
                var blbl = MakeText((RectTransform)bbtn.transform, "Txt", BuildStripLabelForId(item.id), 11, TextAnchor.MiddleCenter,
                    new Vector2(26f, 0f), new Vector2(bw - 30f, 34f), item.txt, FontStyle.Bold);
                blbl.resizeTextForBestFit = true;
                blbl.resizeTextMinSize = 10;
                blbl.resizeTextMaxSize = 11;
                _buildStripLabels.Add((blbl, item.id));
                _buildStripBtns[item.id] = (RectTransform)bbtn.transform;
                bx += bw + 6f;
            }
            _buildStrip.gameObject.SetActive(false);

            MakePanel(_dockRoot, "Sep1", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x, 0f), new Vector2(2f, 30f), new Color(0.55f, 0.78f, 1f, 0.45f));
            x += 10f;

            AddDockAction("attack", IconAttackMovePath,
                LocOr7("tn.hud.attack_base", "Attack Base", "Atacar Base", "Atacar Base", "攻击基地", "Attaquer base", "Basis angreifen", "مهاجمة القاعدة"),
                new Color(0.14f, 0.04f, 0.05f, 0.96f), new Color(1f, 0.78f, 0.78f), x, 124f, () => OnTroopsAttackEnemyBase?.Invoke()); x += 130f;
            AddDockAction("defend", IconHoldPath,
                LocKey("cmd.defend", "Defender", "Defend"),
                BtnObsidian, new Color(0.76f, 0.92f, 1f), x, 108f, () => OnTroopsDefendBase?.Invoke()); x += 114f;
            AddDockAction("follow", IconRallyPath,
                LocOr7("tn.hud.follow_hero", "Follow Hero", "Seguir Herói", "Seguir Herói", "跟随英雄", "Suivre héros", "Held folgen", "مرافقة البطل"),
                BtnObsidian, new Color(0.92f, 0.80f, 1f), x, 124f, () => OnTroopsFollowHero?.Invoke()); x += 130f;

            // Toggle Camera / Movimento Livre dos Herois ([V] ON / OFF explicito)
            float freeW = Mathf.Max(164f, 1204f - x - 10f);
            var freeBtn = MakeButton(_dockRoot, "BtnHeroFreeMove", new Vector2(x, -6f), new Vector2(freeW, 36f),
                BtnObsidian, () => OnToggleHeroFreeMove?.Invoke());
            _heroFreeMoveBg = freeBtn.GetComponent<Image>();
            AddBorder(freeBtn.gameObject, Emerald);
            _heroFreeMoveIcon = AddPngIcon((RectTransform)freeBtn.transform, "Icon", IconCheckPath, new Vector2(7f, -9f), 18f);
            _heroFreeMoveTxt = MakeText((RectTransform)freeBtn.transform, "Txt",
                BuildFreeMoveButtonText(_lastHeroFreeMoveEnabled), 11, TextAnchor.MiddleCenter,
                new Vector2(27f, 0f), new Vector2(freeW - 31f, 36f), Emerald, FontStyle.Bold);
            _heroFreeMoveTxt.resizeTextForBestFit = true;
            _heroFreeMoveTxt.resizeTextMinSize = 10;
            _heroFreeMoveTxt.resizeTextMaxSize = 11;

            // Ponteiro dourado animado do tutorial (PNG real sem glifo Unicode)
            var beaconTex = Resources.Load<Texture2D>("Textures/UI/Tutorial/pointer_tutorial_beacon_aaa");
            if (beaconTex != null)
            {
                _pointerBeaconSprite = Sprite.Create(
                    beaconTex,
                    new Rect(0f, 0f, beaconTex.width, beaconTex.height),
                    new Vector2(0.5f, 0.5f));
                _createdSprites.Add(_pointerBeaconSprite);
                var beaconGo = new GameObject("TutPointerBeacon", typeof(RectTransform), typeof(Image));
                beaconGo.transform.SetParent(_dockRoot, false);
                _pointerBeaconRt = (RectTransform)beaconGo.transform;
                _pointerBeaconRt.anchorMin = new Vector2(0f, 1f);
                _pointerBeaconRt.anchorMax = new Vector2(0f, 1f);
                _pointerBeaconRt.pivot = new Vector2(0.5f, 0.5f);
                _pointerBeaconRt.sizeDelta = new Vector2(42f, 42f);
                _pointerBeaconRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
                _pointerBeaconImg = beaconGo.GetComponent<Image>();
                _pointerBeaconImg.sprite = _pointerBeaconSprite;
                _pointerBeaconImg.preserveAspect = true;
                _pointerBeaconImg.raycastTarget = false;
                _pointerBeaconImg.color = new Color(1f, 0.94f, 0.72f, 1f);
                beaconGo.SetActive(false);
            }

            ApplyResponsiveLayout(
                root.rect.width > 100f ? root.rect.width : 1920f,
                root.rect.height > 100f ? root.rect.height : 1080f);
        }

        private void ApplyResponsiveLayout(float rootW, float rootH)
        {
            if (rootW < 100f || rootH < 100f) return;
            _lastLayoutW = rootW;
            _lastLayoutH = rootH;

            float topScale = Mathf.Clamp((rootW - 16f) / 1540f, 0.58f, 1f);
            float availMid = Mathf.Max(420f, rootW - 712f);
            float cqScale = Mathf.Clamp(availMid / 1140f, 0.58f, 1f);
            float tacScale = Mathf.Clamp(availMid / 1248f, 0.58f, 1f);
            float botScale = Mathf.Clamp((rootW - 48f) / 1336f, 0.58f, 1f);

            float tacBottom = 4f + 46f * topScale + 4f + 38f * cqScale + 4f + 36f * tacScale;
            float tutTop = Mathf.Max(138f, tacBottom + 6f);
            _lastTutTopY = -tutTop;

            float dockBottomY = 12f + 224f * botScale + 20f;
            float dockScale;
            float dockX;
            if (rootW >= 1900f)
            {
                dockScale = 1f;
                dockX = -128f;
            }
            else
            {
                // Reserva o rail direito de _tooltip (460px + 12px margem + 16px folga) em 4:3/telas estreitas
                float maxDockRight = Mathf.Max(520f, rootW - 488f);
                float availDockW = Mathf.Max(420f, maxDockRight - 12f);
                dockScale = Mathf.Clamp(availDockW / 1204f, 0.54f, 1f);
                dockX = (12f + maxDockRight) * 0.5f - rootW * 0.5f;
            }

            if (_dockRoot != null)
            {
                _dockRoot.localScale = new Vector3(dockScale, dockScale, 1f);
                _dockRoot.anchoredPosition = new Vector2(dockX, dockBottomY);
            }
            if (_buildStrip != null)
            {
                _buildStrip.localScale = new Vector3(dockScale, dockScale, 1f);
                _buildStrip.anchoredPosition = new Vector2(dockX, dockBottomY + 48f * dockScale + 6f);
            }

            float dockTopFromTop = rootH - (dockBottomY + 48f * dockScale + 12f);
            _lastTutMaxH = Mathf.Max(120f, dockTopFromTop - tutTop);

            if (_tutorialCard != null)
                _tutorialCard.anchoredPosition = new Vector2(-16f, _lastTutTopY);
            if (_replayTutBtnRt != null)
                _replayTutBtnRt.anchoredPosition = new Vector2(-16f, _lastTutTopY);

            if (_enemyBarRoot != null)
            {
                float barW = Mathf.Min(460f, availMid);
                float centerAbsX = 260f + availMid * 0.5f;
                _enemyBarRoot.sizeDelta = new Vector2(barW, 40f);
                _enemyBarRoot.anchoredPosition = new Vector2(centerAbsX - rootW * 0.5f, _lastTutTopY);
            }

            LayoutTutorialCardHeight();
        }

        private void RebuildUiIfLanguageChanged()
        {
            if (_rootRt == null) return;
            var lang = LocalizationCatalog.ActiveLanguage;
            if (lang == _builtLang) return;
            RebuildUiForLanguageChange();
        }

        private void RebuildUiForLanguageChange()
        {
            if (_rootRt == null) return;
            bool keepBuildStripOpen = _buildStripOpen;
            bool keepHeroGuard = HeroGuardActive;
            bool keepWasTutActive = _wasTutorialActive;
            float keepBannerTimer = _completionBannerTimer;
            string keepHighlightKey = _activeHighlightKey;
            float keepLastEnemyHp01 = _lastEnemyHp01;
            float keepEnemyHitFlash = _enemyHitFlash;
            float keepLayoutW = _lastLayoutW;
            float keepLayoutH = _lastLayoutH;

            TeardownUi(releaseInvulnerability: false, destroyChildren: true);
            _lastLayoutW = -1f;
            _lastLayoutH = -1f;
            _lastTutorialHeight = 204f;

            BuildUi(_rootRt);

            _buildStripOpen = keepBuildStripOpen;
            if (_buildStrip != null) _buildStrip.gameObject.SetActive(_buildStripOpen);
            HeroGuardActive = keepHeroGuard;
            _wasTutorialActive = keepWasTutActive;
            _completionBannerTimer = keepBannerTimer;
            _activeHighlightKey = keepHighlightKey;
            _lastEnemyHp01 = keepLastEnemyHp01;
            _enemyHitFlash = keepEnemyHitFlash;

            if (_rootRt.rect.width <= 100f && keepLayoutW > 100f && keepLayoutH > 100f)
                ApplyResponsiveLayout(keepLayoutW, keepLayoutH);
        }

        private void TeardownUi(bool releaseInvulnerability, bool destroyChildren)
        {
            if (releaseInvulnerability)
                InvulnerabilityGuard.Release(InvulnerableOwnerId);
            StopAndResetRtsVoice();

            _actionButtons.Clear();
            _buildStripBtns.Clear();
            _buildStripLabels.Clear();
            for (int i = 0; i < _tutDots.Length; i++)
                _tutDots[i] = null;

            _enemyBarRoot = null;
            _enemyHpFill = null;
            _enemyHpText = null;
            _enemyTitleText = null;
            _tutorialCard = null;
            _tutTitle = null;
            _tutBody = null;
            _tutProgress = null;
            _tutSkipTxt = null;
            _tutSkipBtn = null;
            _replayTutBtn = null;
            _replayTutBtnRt = null;
            _replayTutTxt = null;
            _dockRoot = null;
            _buildStrip = null;
            _heroFreeMoveBg = null;
            _heroFreeMoveIcon = null;
            _heroFreeMoveTxt = null;
            _guardIcon = null;
            _pointerBeaconRt = null;
            _pointerBeaconImg = null;
            _pointerBeaconSprite = null;

            if (destroyChildren && _rootRt != null)
            {
                for (int i = _rootRt.childCount - 1; i >= 0; i--)
                {
                    var child = _rootRt.GetChild(i);
                    if (child == null) continue;
                    child.gameObject.SetActive(false);
                    child.SetParent(null, false);
                    DestroyObjectSafe(child.gameObject);
                }
            }

            for (int i = 0; i < _createdSprites.Count; i++)
                DestroyObjectSafe(_createdSprites[i]);
            _createdSprites.Clear();
        }

        private static void DestroyObjectSafe(UnityEngine.Object obj)
        {
            if (obj == null) return;
            if (Application.isPlaying)
                Destroy(obj);
            else
                DestroyImmediate(obj);
        }

        private void ToggleBuildStrip()
        {
            if (_buildStripOpen)
            {
                CloseBuildStrip();
                return;
            }
            _buildStripOpen = true;
            if (_buildStrip != null) _buildStrip.gameObject.SetActive(true);
            float t = Time.unscaledTime;
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 6.5f);
            UpdatePointerBeacon(t, pulse, ResolveActiveDockButton());
        }

        private void CloseBuildStrip()
        {
            _buildStripOpen = false;
            if (_buildStrip != null) _buildStrip.gameObject.SetActive(false);
            float t = Time.unscaledTime;
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 6.5f);
            UpdatePointerBeacon(t, pulse, ResolveActiveDockButton());
        }

        private void HideAndResetPointerBeacon()
        {
            if (_pointerBeaconRt == null) return;
            if (_dockRoot != null && _pointerBeaconRt.parent != _dockRoot)
            {
                _pointerBeaconRt.SetParent(_dockRoot, false);
                _pointerBeaconRt.anchorMin = new Vector2(0f, 1f);
                _pointerBeaconRt.anchorMax = new Vector2(0f, 1f);
                _pointerBeaconRt.pivot = new Vector2(0.5f, 0.5f);
            }
            _pointerBeaconRt.gameObject.SetActive(false);
        }

        private string ResolveEffectiveDockHighlightKey()
        {
            if (string.IsNullOrEmpty(_activeHighlightKey)) return "";
            if (_actionButtons.ContainsKey(_activeHighlightKey)) return _activeHighlightKey;
            bool stripVisible = _buildStripOpen && _buildStrip != null && _buildStrip.gameObject.activeInHierarchy;
            if (!stripVisible
                && !string.IsNullOrEmpty(ResolveBuildStripTargetId(_activeHighlightKey))
                && _actionButtons.ContainsKey("build"))
            {
                return "build";
            }
            return _activeHighlightKey;
        }

        private RectTransform ResolveActiveDockButton()
        {
            string key = ResolveEffectiveDockHighlightKey();
            if (string.IsNullOrEmpty(key)) return null;
            if (_actionButtons.TryGetValue(key, out var entry) && entry.btn != null)
                return entry.btn.transform as RectTransform;
            return null;
        }

        private void UpdatePointerBeacon(float unscaledTime, float pulse, RectTransform activeDockBtnRt)
        {
            if (_pointerBeaconRt == null) return;

            bool stripVisible = _buildStripOpen && _buildStrip != null && _buildStrip.gameObject.activeInHierarchy;
            RectTransform targetBtnRt = activeDockBtnRt;
            RectTransform targetParent = _dockRoot;

            if (stripVisible && !string.IsNullOrEmpty(_activeHighlightKey))
            {
                string stripTargetId = ResolveBuildStripTargetId(_activeHighlightKey);
                if (!string.IsNullOrEmpty(stripTargetId)
                    && _buildStripBtns.TryGetValue(stripTargetId, out var stripBtnRt)
                    && stripBtnRt != null
                    && stripBtnRt.gameObject.activeInHierarchy)
                {
                    targetBtnRt = stripBtnRt;
                    targetParent = _buildStrip;
                }
            }

            // Always return the beacon to _dockRoot when the build strip is closed/inactive so it is never trapped.
            RectTransform safeParent = targetParent != null ? targetParent : _dockRoot;
            if (safeParent != null && _pointerBeaconRt.parent != safeParent)
            {
                _pointerBeaconRt.SetParent(safeParent, false);
                _pointerBeaconRt.anchorMin = new Vector2(0f, 1f);
                _pointerBeaconRt.anchorMax = new Vector2(0f, 1f);
                _pointerBeaconRt.pivot = new Vector2(0.5f, 0.5f);
            }

            bool showBeacon = targetBtnRt != null
                && targetParent != null
                && targetParent.gameObject.activeInHierarchy
                && targetBtnRt.gameObject.activeInHierarchy;

            _pointerBeaconRt.gameObject.SetActive(showBeacon);
            if (!showBeacon) return;

            float bobY = Mathf.Sin(unscaledTime * 5.8f) * 4f;
            float targetX = targetBtnRt.anchoredPosition.x + targetBtnRt.sizeDelta.x * 0.5f;
            float targetY = targetBtnRt.anchoredPosition.y + 26f + bobY;
            _pointerBeaconRt.anchoredPosition = new Vector2(targetX, targetY);
            _pointerBeaconRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
            float scale = 0.96f + 0.08f * pulse;
            _pointerBeaconRt.localScale = new Vector3(scale, scale, 1f);
            if (_pointerBeaconImg != null)
                _pointerBeaconImg.color = Color.Lerp(Gold, new Color(1f, 0.97f, 0.84f, 1f), pulse);
            _pointerBeaconRt.SetAsLastSibling();
        }

        private void AddDockAction(string key, string iconPath, string label, Color bg, Color txtColor, float x, float w, Action onClick)
        {
            var btn = MakeButton(_dockRoot, "Dock_" + key, new Vector2(x, -6f), new Vector2(w, 36f), bg, onClick);
            var img = btn.GetComponent<Image>();
            var glow = btn.gameObject.AddComponent<Outline>();
            glow.effectColor = new Color(txtColor.r, txtColor.g, txtColor.b, 0.38f);
            glow.effectDistance = new Vector2(1.4f, -1.4f);
            AddPngIcon((RectTransform)btn.transform, "Icon", iconPath, new Vector2(7f, -8f), 20f);
            var txt = MakeText((RectTransform)btn.transform, "Txt", label, 12, TextAnchor.MiddleCenter,
                new Vector2(28f, 0f), new Vector2(w - 32f, 36f), txtColor, FontStyle.Bold);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 10;
            txt.resizeTextMaxSize = 12;
            _actionButtons[key] = (btn, img, glow, txt);
        }

        public void Refresh(
            SquadBattleSim sim,
            SquadFaction human,
            bool heroFreeMoveEnabled,
            float dt)
        {
            _lastSim = sim;
            _lastHeroFreeMoveEnabled = heroFreeMoveEnabled;
            RebuildUiIfLanguageChanged();
            if (_rootRt != null && _rootRt.rect.width > 100f && _rootRt.rect.height > 100f)
            {
                if (Mathf.Abs(_rootRt.rect.width - _lastLayoutW) > 1f || Mathf.Abs(_rootRt.rect.height - _lastLayoutH) > 1f)
                    ApplyResponsiveLayout(_rootRt.rect.width, _rootRt.rect.height);
            }
            if (sim == null)
            {
                InvulnerabilityGuard.Release(InvulnerableOwnerId);
                _wasTutorialActive = false;
                _completionBannerTimer = 0f;
                _activeHighlightKey = "";
                if (_enemyBarRoot != null) _enemyBarRoot.gameObject.SetActive(false);
                if (_tutorialCard != null) _tutorialCard.gameObject.SetActive(false);
                if (_replayTutBtn != null) _replayTutBtn.SetActive(false);
                HideAndResetPointerBeacon();
                StopAndResetRtsVoice();
                return;
            }

            // 1. Barra de HP da Base Inimiga
            var enemyBase = sim.GetEnemyMainBase(human);
            if (_enemyBarRoot != null)
            {
                bool showEnemy = enemyBase != null || sim.IsOver;
                _enemyBarRoot.gameObject.SetActive(showEnemy);
                if (enemyBase != null)
                {
                    float hp01 = enemyBase.Hp01;
                    if (hp01 < _lastEnemyHp01 - 0.001f) _enemyHitFlash = 0.45f;
                    _lastEnemyHp01 = hp01;
                    _enemyHitFlash = Mathf.Max(0f, _enemyHitFlash - dt);

                    _enemyHpFill.fillAmount = hp01;
                    _enemyHpFill.color = Color.Lerp(Crimson, new Color(1f, 0.85f, 0.35f), _enemyHitFlash * 1.4f);
                    _enemyHpText.text = $"{Mathf.CeilToInt(enemyBase.Hp)} / {Mathf.CeilToInt(enemyBase.MaxHp)}";
                    string baseName = LocPt(enemyBase.NamePt).ToUpperInvariant();
                    _enemyTitleText.text = FormatEnemyBaseTitle(baseName);
                }
                else if (sim.IsOver && sim.Winner == human)
                {
                    _enemyHpFill.fillAmount = 0f;
                    _enemyHpText.text = LocOr7("tn.hud.destroyed", "DESTROYED!", "DESTRUÍDA!", "DESTRUÍDA!", "已摧毁！", "DÉTRUITE !", "ZERSTÖRT!", "مدمرة!");
                    _enemyTitleText.text = FormatEnemyBaseTitle(LocKey("modal.conquered", "CONQUISTADA", "CONQUERED"));
                }
            }

            // 2. Estado visual de [G] Defesa e [V] Camera Livre (obsidiana + borda luminosa)
            if (_actionButtons.TryGetValue("guard", out var guardBtn))
            {
                guardBtn.bg.color = HeroGuardActive
                    ? new Color(0.04f, 0.14f, 0.11f, 0.96f)
                    : BtnObsidian;
                guardBtn.txt.color = HeroGuardActive ? Emerald : new Color(0.85f, 0.90f, 1f);
                if (_guardIcon != null) _guardIcon.color = HeroGuardActive ? Emerald : Color.white;
            }
            if (_heroFreeMoveBg != null && _heroFreeMoveTxt != null)
            {
                _heroFreeMoveBg.color = heroFreeMoveEnabled
                    ? new Color(0.04f, 0.14f, 0.09f, 0.96f)
                    : BtnObsidian;
                _heroFreeMoveTxt.color = heroFreeMoveEnabled ? Emerald : new Color(0.75f, 0.82f, 0.90f);
                if (_heroFreeMoveIcon != null) _heroFreeMoveIcon.gameObject.SetActive(heroFreeMoveEnabled);
                _heroFreeMoveTxt.text = BuildFreeMoveButtonText(heroFreeMoveEnabled);
            }

            // 3. Tutorial Interativo em 4 Passos (altura dinamica nao-truncante + botao Replay)
            var tut = sim.TerraNovaTutorial;
            bool showReplayBtn = false;
            InvulnerabilityGuard.SetActive(InvulnerableOwnerId, tut != null && tut.IsActive, InvulnerabilityReason.Tutorial);
            if (tut != null)
            {
                var lang = LocalizationCatalog.ActiveLanguage;
                bool wasSkipped = tut.Skipped || tut.WasSkipped;
                if (tut.IsActive)
                {
                    _wasTutorialActive = true;
                    _tutorialCard.gameObject.SetActive(true);
                    _tutSkipBtn.SetActive(true);
                    _tutTitle.text = tut.StepTitle;
                    _tutBody.text = FormatAlignedTutorialInstruction(tut, lang);
                    _tutProgress.text = tut.StepProgressText;
                    _activeHighlightKey = tut.HighlightedActionKey;
                    LayoutTutorialCardHeight();

                    int stepNum = tut.StepNumber;
                    for (int i = 0; i < 4; i++)
                    {
                        if (i + 1 < stepNum) _tutDots[i].color = Emerald;
                        else if (i + 1 == stepNum) _tutDots[i].color = Gold;
                        else _tutDots[i].color = new Color(0.08f, 0.09f, 0.12f, 1f);
                    }

                    int stepIdx = Mathf.Clamp(stepNum - 1, 0, 3);
                    if (_lastSpokenRtsStep != stepIdx || !_hasSpokenRtsLang || _lastSpokenRtsLang != lang)
                        SpeakRtsStep(stepIdx, lang);
                }
                else
                {
                    if (wasSkipped)
                    {
                        _wasTutorialActive = false;
                        _completionBannerTimer = 0f;
                        StopAndResetRtsVoice();
                    }
                    else if (_wasTutorialActive && tut.IsCompleted)
                    {
                        _wasTutorialActive = false;
                        _completionBannerTimer = 5.0f;
                        SpeakRtsStep(4, lang);
                    }
                    _activeHighlightKey = "";

                    if (!wasSkipped && _completionBannerTimer > 0f)
                    {
                        _completionBannerTimer -= dt;
                        _tutorialCard.gameObject.SetActive(true);
                        _tutSkipBtn.SetActive(false);
                        _tutTitle.text = LocOr7(
                            "tn.hud.battle_started",
                            "[RTS] BATTLE STARTED!",
                            "[RTS] BATALHA RTS INICIADA!",
                            "[RTS] BATALHA RTS INICIADA!",
                            "[RTS] 战斗开始！",
                            "[RTS] BATAILLE LANCÉE !",
                            "[RTS] SCHLACHT GESTARTET!",
                            "[RTS] بدأت المعركة!");
                        _tutBody.text = LocOr7(
                            "tn.hud.battle_started_body_tn",
                            "Your squads are engaged! Move Heroes freely (WASD), build Supply Pylons to expand your cap, use Organic Matter for living troops, and destroy the Archon Citadel to conquer Terra Nova.",
                            "Suas tropas estão em combate! Mova os Heróis (WASD), construa Pilares de Suprimento para expandir o limite, use Matéria Orgânica em tropas vivas e destrua a Cidadela Arconde para conquistar Terra Nova.",
                            "As suas tropas estão em combate! Mova os Heróis (WASD), construa Pilares de Suprimento para expandir o limite, use Matéria Orgânica em tropas vivas e destrua a Cidadela Arconde para conquistar Terra Nova.",
                            "你的小队已投入战斗！自由移动英雄（WASD），建造补给塔提高上限，使用有机质训练生物兵种，并摧毁执政官堡垒以征服 Terra Nova。",
                            "Vos escouades combattent ! Déplacez vos Héros (WASD), construisez des Pylônes de ravitaillement, utilisez la Matière organique pour les troupes vivantes et détruisez la Citadelle Archonte pour conquérir Terra Nova.",
                            "Deine Trupps kämpfen! Bewege Helden frei (WASD), baue Versorgungspylone, nutze Organik für lebende Truppen und zerstöre die Archon-Zitadelle, um Terra Nova zu erobern.",
                            "فرقك تخوض المعركة! حرّك الأبطال (WASD)، وابنِ أعمدة الإمداد، واستخدم المادة العضوية للوحدات الحية، ودمّر قلعة الأركون لفتح Terra Nova.");
                        _tutProgress.text = LocOr7(
                            "tn.hud.battle_started_goal_tn",
                            "Goal: Destroy the Archon Citadel on Terra Nova (NE)",
                            "Objetivo: Destruir a Cidadela Arconde em Terra Nova (NE)",
                            "Objetivo: Destruir a Cidadela Arconde em Terra Nova (NE)",
                            "目标：摧毁 Terra Nova 的执政官堡垒（东北）",
                            "Objectif : Détruire la Citadelle Archonte sur Terra Nova (NE)",
                            "Ziel: Archon-Zitadelle auf Terra Nova zerstören (NO)",
                            "الهدف: تدمير قلعة الأركون في Terra Nova (شمال شرق)");
                        LayoutTutorialCardHeight();
                        for (int i = 0; i < 4; i++) _tutDots[i].color = Emerald;

                        if (!_hasSpokenRtsLang || _lastSpokenRtsStep != 4 || _lastSpokenRtsLang != lang)
                            SpeakRtsStep(4, lang);
                    }
                    else
                    {
                        _tutorialCard.gameObject.SetActive(false);
                        showReplayBtn = !sim.IsOver;
                    }
                }
            }
            else
            {
                _wasTutorialActive = false;
                _completionBannerTimer = 0f;
                _activeHighlightKey = "";
                _tutorialCard.gameObject.SetActive(false);
                StopAndResetRtsVoice();
            }

            if (_replayTutBtn != null && _replayTutBtn.activeSelf != showReplayBtn)
                _replayTutBtn.SetActive(showReplayBtn);

            // 4. Pulso visual + ponteiro dourado animado (PNG real) acima do botao alvo (inclui estrutura dentro do build strip!)
            float t = Time.unscaledTime;
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 6.5f);
            float borderDist = 1.6f + 1.4f * pulse;
            string effectiveDockKey = ResolveEffectiveDockHighlightKey();
            RectTransform activeBtnRt = null;
            foreach (var kv in _actionButtons)
            {
                bool hi = !string.IsNullOrEmpty(effectiveDockKey) && kv.Key == effectiveDockKey;
                kv.Value.glow.effectColor = hi
                    ? new Color(Gold.r, Gold.g, Gold.b, pulse)
                    : new Color(kv.Value.txt.color.r, kv.Value.txt.color.g, kv.Value.txt.color.b, 0.34f);
                kv.Value.glow.effectDistance = hi ? new Vector2(borderDist, -borderDist) : new Vector2(1.4f, -1.4f);
                if (hi && kv.Value.btn != null)
                    activeBtnRt = kv.Value.btn.transform as RectTransform;
            }

            UpdatePointerBeacon(t, pulse, activeBtnRt);
        }

        private static string ResolveBuildStripTargetId(string highlightKey)
        {
            switch (highlightKey)
            {
                case "base": return SquadCatalog.ExpMain;
                case "miner": return SquadConquestCatalog.ExpMineRefinery;
                case "soldier": return SquadCatalog.ExpBarracks;
                case "tower": return SquadCatalog.ExpTower;
                case "supply": return SquadCatalog.ExpSupply;
                case "forge": return SquadCatalog.ExpForge;
                default: return null;
            }
        }

        private void LayoutTutorialCardHeight()
        {
            if (_tutorialCard == null || _tutBody == null || _tutProgress == null) return;
            const float cardWidth = 420f;
            const float bodyWidth = 388f;
            const float topPad = 10f;
            const float titleToBodyGap = 8f;
            const float bodyToProgressGap = 10f;
            const float progressToDotsGap = 10f;
            const float dotsHeight = 7f;
            const float bottomPad = 12f;

            float titleH = _tutTitle != null ? Mathf.Max(24f, Mathf.Ceil(_tutTitle.preferredHeight)) : 24f;
            float progH = Mathf.Max(22f, Mathf.Ceil(_tutProgress.preferredHeight));
            float fixedChrome = topPad + titleH + titleToBodyGap + bodyToProgressGap + progH + progressToDotsGap + dotsHeight + bottomPad;
            float maxBodyH = Mathf.Max(46f, _lastTutMaxH - fixedChrome);
            float bodyH = Mathf.Clamp(Mathf.Ceil(_tutBody.preferredHeight), 54f, maxBodyH);
            float targetH = Mathf.Clamp(fixedChrome + bodyH, 140f, Mathf.Max(140f, _lastTutMaxH));

            if (Mathf.Abs(targetH - _lastTutorialHeight) > 1f
                || Mathf.Abs(_tutBody.rectTransform.sizeDelta.y - bodyH) > 1f
                || Mathf.Abs(_tutProgress.rectTransform.sizeDelta.y - progH) > 1f)
            {
                _lastTutorialHeight = targetH;
                _tutorialCard.sizeDelta = new Vector2(cardWidth, targetH);
                if (_tutTitle != null)
                    _tutTitle.rectTransform.sizeDelta = new Vector2(310f, titleH);
                float bodyY = topPad + titleH + titleToBodyGap;
                _tutBody.rectTransform.anchoredPosition = new Vector2(16f, -bodyY);
                _tutBody.rectTransform.sizeDelta = new Vector2(bodyWidth, bodyH);
                float progY = bodyY + bodyH + bodyToProgressGap;
                _tutProgress.rectTransform.anchoredPosition = new Vector2(16f, -progY);
                _tutProgress.rectTransform.sizeDelta = new Vector2(bodyWidth, progH);
            }
        }

        private static void AddCardSlotFrame(Transform parent, float alpha, Color tint)
        {
            var frameSprite = CardSlotFrameSprite;
            if (frameSprite == null) return;
            var go = new GameObject("CardSlotFrame", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = frameSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(tint.r, tint.g, tint.b, alpha);
            img.raycastTarget = false;
        }

        private Image AddPngIcon(Transform parent, string name, string resourcePath, Vector2 topLeftPos, float size)
        {
            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            var sprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            _createdSprites.Add(sprite);
            img.sprite = sprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private void SpeakRtsStep(int stepIdx, GameLanguage lang)
        {
            var line = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.TerraNovaRts, stepIdx, lang);
            string spokenLine = GetAlignedRtsVoiceLine(stepIdx, lang, line.SpokenLine);
            _lastSpokenRtsStep = stepIdx;
            _lastSpokenRtsLang = lang;
            _hasSpokenRtsLang = true;
            var voiceSvc = VoiceLineService.EnsureGlobal();
            if (voiceSvc != null)
            {
                _startedRtsVoice = true;
                voiceSvc.PlayLine(AnuAiGuideTutorialCatalog.GuideId, spokenLine, line.AudioId);
            }
        }

        private void StopAndResetRtsVoice()
        {
            _lastSpokenRtsStep = -1;
            _hasSpokenRtsLang = false;
            if (_startedRtsVoice)
            {
                _startedRtsVoice = false;
                VoiceLineService.Instance?.Stop();
            }
        }

        private void OnDisable()
        {
            InvulnerabilityGuard.Release(InvulnerableOwnerId);
            StopAndResetRtsVoice();
        }

        private void OnDestroy()
        {
            TeardownUi(releaseInvulnerability: true, destroyChildren: false);
        }

        public bool IsPointerOver(Vector2 screen)
        {
            if (_dockRoot != null && _dockRoot.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_dockRoot, screen, null)) return true;
            if (_buildStrip != null && _buildStrip.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_buildStrip, screen, null)) return true;
            if (_tutorialCard != null && _tutorialCard.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_tutorialCard, screen, null)) return true;
            if (_replayTutBtnRt != null && _replayTutBtnRt.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_replayTutBtnRt, screen, null)) return true;
            if (_enemyBarRoot != null && _enemyBarRoot.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_enemyBarRoot, screen, null)) return true;
            return false;
        }

        // Helpers UI

        private static RectTransform MakePanel(RectTransform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 pivot, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot;
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.sprite = WhiteSprite; img.color = color;
            return rt;
        }

        private static Text MakeText(RectTransform parent, string name, string text, int size, TextAnchor align, Vector2 pos, Vector2 sz, Color color, FontStyle style, bool anchorRight = false, bool centered = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            if (centered)
            {
                rt.anchorMin = new Vector2(0.5f, 0.5f); rt.anchorMax = new Vector2(0.5f, 0.5f); rt.pivot = new Vector2(0.5f, 0.5f);
            }
            else if (anchorRight)
            {
                rt.anchorMin = new Vector2(1f, 1f); rt.anchorMax = new Vector2(1f, 1f); rt.pivot = new Vector2(1f, 1f);
            }
            else
            {
                rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            }
            rt.anchoredPosition = pos; rt.sizeDelta = sz;
            var t = go.GetComponent<Text>();
            t.font = UiFont; t.fontSize = size; t.alignment = align; t.color = color; t.fontStyle = style;
            t.text = text; t.raycastTarget = false;
            return t;
        }

        private static Button MakeButton(RectTransform parent, string name, Vector2 pos, Vector2 size, Color color, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.sprite = WhiteSprite; img.color = color;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }

        private static void AddBorder(GameObject go, Color c)
        {
            var ol = go.AddComponent<Outline>();
            ol.effectColor = c;
            ol.effectDistance = new Vector2(1.5f, -1.5f);
        }
    }
}
