using System;
using System.Collections.Generic;
using PlanetDiscover.Backend;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Audio;
using PlanetDiscover.Core.Combat;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Core.Story;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Overlay dedicada do Modo RTS de Terra Nova (encaixada sobre o Canvas do SquadHud):
    /// - Barra de HP da Base Inimiga (Cidadela Arconde) no topo central com ghost fill de dano e divisoes 25/50/75%
    /// - Tutorial interativo guiado em 4 passos (pills numeradas/checadas em Obsidian-Gold, destaque pulsante no botao-alvo)
    /// - Dock rapido de acoes da Base (Colocar/Evoluir Base, Constr. Rap., Minerador, Soldado, Guarda do Heroi),
    ///   Comandos exclusivos das Tropas (Atacar Base Inimiga / Defender Base / Seguir Heroi)
    ///   e Toggle de Movimento Livre do Esquadrao de Herois (WASD).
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
        public bool MatchPaused { get; set; }

        private const string InvulnerableOwnerId = "terra-nova-rts-tutorial";
        private const string HudFramesRoot = "Textures/UI/ConquestHud/Frames/";
        private const string HudIconsRoot = "Textures/UI/ConquestHud/Icons/";
        private const string FrameGlassPanelPath = HudFramesRoot + "frame_pc_glass_panel_9s";
        private const string FrameBtnGoldPath = HudFramesRoot + "frame_pc_btn_gold_9s";
        private const string FrameBtnCrimsonPath = HudFramesRoot + "frame_pc_btn_crimson_9s";
        private const string IconCloseXPath = HudIconsRoot + "icon_pc_close_x";

        private const string PcRoot = "Textures/UI/PlanetaryConquest/";
        private const string PcIconsRoot = PcRoot + "Icons/";
        private const string PcModulesRoot = PcRoot + "Modules/";

        private const string IconBuildPath = PcIconsRoot + "icon_pc_build";
        private const string IconWorkerPath = PcIconsRoot + "icon_pc_worker";
        private const string IconArmyPath = PcIconsRoot + "icon_pc_army";
        private const string IconAttackMovePath = PcIconsRoot + "icon_pc_attack_move";
        private const string IconShieldPath = PcIconsRoot + "icon_pc_cmd_shield";
        private const string IconPatrolPath = PcIconsRoot + "icon_pc_patrol";
        private const string IconRallyPath = PcIconsRoot + "icon_pc_rally";
        private const string IconMovePath = PcIconsRoot + "icon_pc_move";
        private const string IconCheckPath = PcIconsRoot + "icon_pc_check";
        private const string IconCrystalPath = PcIconsRoot + "icon_pc_crystal";
        private const string IconMetalPath = PcIconsRoot + "icon_pc_metal";
        private const string IconStarPath = PcIconsRoot + "icon_pc_star";

        private const string IconModAnuCitadelPath = PcModulesRoot + "icon_mod_anu_citadel";
        private const string IconModAnuBarracksPath = PcModulesRoot + "icon_mod_barracks_classes";
        private const string IconModAnuTurretPath = PcModulesRoot + "icon_mod_anu_defense_turret";
        private const string IconModAnuSupplyPath = PcModulesRoot + "icon_mod_anu_supply_pylon";
        private const string IconModAnuForgePath = PcModulesRoot + "icon_mod_anu_forge";
        private const string IconModAnuRefineryPath = PcModulesRoot + "icon_mod_harvester_mine";
        private const string IconModArchonCitadelPath = PcModulesRoot + "icon_mod_archon_citadel";
        private const string PointerBeaconPath = "Textures/UI/Tutorial/pointer_tutorial_beacon_aaa";

        private static readonly Vector4 GlassPanelBorder = new Vector4(112f, 112f, 112f, 112f);
        private static readonly Vector4 BtnGoldBorder = new Vector4(78f, 28f, 78f, 28f);
        private static readonly Vector4 BtnCrimsonBorder = new Vector4(94f, 30f, 94f, 30f);

        private const float DockWidth = SquadHudLayoutMetrics.TerraNovaDockBaseWidth;       // 1204f
        private const float DockHeight = SquadHudLayoutMetrics.TerraNovaDockBaseHeight;     // 48f
        private const float BuildStripWidth = SquadHudLayoutMetrics.TerraNovaBuildStripBaseWidth;   // 1010f
        private const float BuildStripHeight = SquadHudLayoutMetrics.TerraNovaBuildStripBaseHeight; // 44f
        private const float EnemyBarHeight = SquadHudLayoutMetrics.TerraNovaEnemyBarHeight;         // 40f

        private const float GhostHoldSeconds = 0.24f;
        private const float GhostDrainSpeed = 0.55f;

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

        private sealed class BuildCardEntry
        {
            public string Id;
            public RectTransform Rect;
            public Button Btn;
            public Image Bg;
            public Image Icon;
            public Outline Glow;
            public Text NameTxt;
            public Color BaseAccent;
            public Image CrystalIcon;
            public Text CrystalTxt;
            public Image MetalIcon;
            public Text MetalTxt;
            public GameObject BadgeRoot;
            public Image BadgeBg;
            public Outline BadgeOutline;
            public Text BadgeTxt;
            public bool LastAffordable = true;
        }

        private sealed class DockActionEntry
        {
            public Button Btn;
            public Image Bg;
            public Image Icon;
            public Outline Glow;
            public Text Txt;
            public Color BaseTint;
            public Color BaseTextColor;
            public bool PersistentBorder;
        }

        private RectTransform _rootRt;
        private float _lastLayoutW = -1f;
        private float _lastLayoutH = -1f;
        private int _lastRelayCount = -1;
        private int _lastHeroCount = -1;
        private float _lastTutWidth = 420f;
        private float _lastTutTopY = -92f;
        private float _lastTutMaxH = 380f;

        private SquadBattleSim _lastSim;
        private SquadFaction _lastHuman = SquadFaction.Expedition;
        private GameLanguage _builtLang = GameLanguage.BR;
        private bool _lastHeroFreeMoveEnabled;

        private RectTransform _enemyBarRoot;
        private Image _enemyBarFrame;
        private Image _enemyHpGhostFill;
        private Image _enemyHpFill;
        private Text _enemyHpText;
        private Text _enemyTitleText;
        private float _lastEnemyHp01 = 1f;
        private float _enemyHpGhost01 = 1f;
        private float _enemyGhostHoldTimer;
        private float _enemyHitFlash;

        private RectTransform _tutorialCard;
        private Image _tutorialCardFrame;
        private Text _tutTitle;
        private RectTransform _tutBodyClipRt;
        private Text _tutBody;
        private Text _tutProgress;
        private Text _tutSkipTxt;
        private GameObject _tutSkipBtn;
        private GameObject _tutContinueBtn;
        private RectTransform _tutContinueRt;
        private Text _tutContinueTxt;
        private readonly Image[] _tutDots = new Image[4];
        private readonly Outline[] _tutDotBorders = new Outline[4];
        private readonly Text[] _tutDotLabels = new Text[4];
        private readonly Image[] _tutDotChecks = new Image[4];
        private GameObject _replayTutBtn;
        private RectTransform _replayTutBtnRt;
        private Text _replayTutTxt;
        private float _completionBannerTimer;
        private bool _wasTutorialActive;
        private int _lastSpokenRtsStep = -1;
        private GameLanguage _lastSpokenRtsLang = GameLanguage.BR;
        private bool _hasSpokenRtsLang;
        private bool _startedRtsVoice;
        private int _rtsVoiceRequestGen;
        private string _lastRtsVoiceKey = string.Empty;
        private string _failedRtsVoiceKey = string.Empty;
        private int _failedRtsStep = -1;
        private GameLanguage _failedRtsLang = GameLanguage.BR;
        private float _lastTutorialHeight = 224f;
        private bool _lastTutorialContinueVisible;
        private bool _lastTutorialSkipVisible = true;

        private RectTransform _dockRoot;
        private Image _dockFrame;
        private RectTransform _buildStrip;
        private Image _buildStripFrame;
        private GameObject _buildStripHeader;
        private Text _buildStripHeaderTxt;
        private bool _buildStripOpen;

        private readonly Dictionary<string, DockActionEntry> _actionButtons =
            new Dictionary<string, DockActionEntry>(StringComparer.Ordinal);
        private readonly Dictionary<string, BuildCardEntry> _buildStripCards =
            new Dictionary<string, BuildCardEntry>(StringComparer.Ordinal);
        private readonly List<BuildCardEntry> _buildStripOrder = new List<BuildCardEntry>();

        private string _activeHighlightKey = "";
        private RectTransform _pointerBeaconRt;
        private Image _pointerBeaconImg;

        private static readonly Dictionary<string, Sprite> _spriteCache =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static readonly Dictionary<string, Sprite> _slicedSpriteCache =
            new Dictionary<string, Sprite>(StringComparer.Ordinal);
        private static Font _fallbackFont;
        private static Sprite _white;

        // Obsidian-Gold AAA Palette
        private static readonly Color BgObsidian = new Color(0.031f, 0.031f, 0.027f, 0.92f);
        private static readonly Color Gold = new Color(0.847f, 0.706f, 0.424f, 1f);
        private static readonly Color GoldBright = new Color(0.98f, 0.86f, 0.50f, 1f);
        private static readonly Color Emerald = new Color(0.28f, 0.90f, 0.58f, 1f);
        private static readonly Color Crimson = new Color(1f, 0.302f, 0.369f, 1f);
        private static readonly Color Cyan = new Color(0.345f, 0.847f, 1f, 1f);
        private static readonly Color SlateDim = new Color(0.38f, 0.44f, 0.54f, 0.56f);
        private static readonly Color TextIvory = new Color(0.93f, 0.94f, 0.96f, 1f);
        private static readonly Color TextMuted = new Color(0.62f, 0.68f, 0.76f, 1f);
        private static readonly Color GoldBtnTint = new Color(1f, 0.92f, 0.76f, 0.98f);
        private static readonly Color NeutralBtnTint = new Color(0.74f, 0.79f, 0.86f, 0.96f);
        private static readonly Color CrimsonBtnTint = new Color(1f, 0.84f, 0.86f, 0.98f);
        private static readonly Color ActiveEmeraldTint = new Color(0.56f, 1f, 0.78f, 0.98f);
        private static readonly Color InactiveSlateTint = new Color(0.46f, 0.50f, 0.58f, 0.92f);

        private static Font UiFont
        {
            get
            {
                var body = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
                if (body != null) return body;
                return _fallbackFont != null ? _fallbackFont : (_fallbackFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));
            }
        }

        private static Font HeaderFont
        {
            get
            {
                var title = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
                if (title != null) return title;
                return UiFont;
            }
        }

        private static Sprite WhiteSprite
        {
            get
            {
                if (_white != null) return _white;
                var tex = Texture2D.whiteTexture;
                _white = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f));
                return _white;
            }
        }

        private static Sprite LoadCachedSprite(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_spriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;

            var sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite == null)
            {
                var tex = Resources.Load<Texture2D>(resourcePath);
                if (tex != null)
                {
                    sprite = Sprite.Create(
                        tex,
                        new Rect(0f, 0f, tex.width, tex.height),
                        new Vector2(0.5f, 0.5f));
                }
            }
            if (sprite != null)
                _spriteCache[resourcePath] = sprite;
            return sprite;
        }

        private static Sprite LoadCachedSlicedSprite(string resourcePath, Vector4 fallbackBorder)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_slicedSpriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;

            var sprite = Resources.Load<Sprite>(resourcePath);
            if (sprite != null && sprite.border.sqrMagnitude > 0.01f)
            {
                _slicedSpriteCache[resourcePath] = sprite;
                return sprite;
            }

            var tex = Resources.Load<Texture2D>(resourcePath);
            if (tex != null)
            {
                sprite = Sprite.Create(
                    tex,
                    new Rect(0f, 0f, tex.width, tex.height),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect,
                    fallbackBorder);
                _slicedSpriteCache[resourcePath] = sprite;
                return sprite;
            }

            if (sprite != null)
                _slicedSpriteCache[resourcePath] = sprite;
            return sprite;
        }

        private static float ComputeSlicePpu(float w, float h, Vector4 border, float maxVertFrac = 0.29f, float maxHorizFrac = 0.28f)
        {
            float borderY = Mathf.Max(border.y, border.w);
            float borderX = Mathf.Max(border.x, border.z);
            float allowedV = Mathf.Max(6f, h * maxVertFrac);
            float allowedH = Mathf.Max(8f, w * maxHorizFrac);
            return Mathf.Clamp(Mathf.Max(borderY / allowedV, borderX / allowedH), 1f, 14f);
        }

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

        public void DismissCompletionBanner()
        {
            _completionBannerTimer = 0f;
            if (_tutorialCard != null) _tutorialCard.gameObject.SetActive(false);
            HideAndResetPointerBeacon();
            if (_replayTutBtn != null && _lastSim != null && !_lastSim.IsOver)
                _replayTutBtn.SetActive(true);
        }

        public void ReplayTutorial()
        {
            _completionBannerTimer = 0f;
            _wasTutorialActive = true;
            _rtsVoiceRequestGen++;
            _lastSpokenRtsStep = -1;
            _hasSpokenRtsLang = false;
            _lastRtsVoiceKey = string.Empty;
            _failedRtsVoiceKey = string.Empty;
            _failedRtsStep = -1;
            if (OnReplayTutorial != null)
                OnReplayTutorial.Invoke();
            else
                _lastSim?.TerraNovaTutorial?.ResetForReplay();
        }

        private static string FormatEnemyBaseTitle(string baseName)
        {
            string fmt = LocOr7(
                "tn.hud.enemy_base_fmt",
                "ENEMY BASE | {0}",
                "BASE INIMIGA | {0}",
                "BASE INIMIGA | {0}",
                "敌方基地 | {0}",
                "BASE ENNEMIE | {0}",
                "FEINDBASIS | {0}",
                "قاعدة العدو | {0}");
            string safeName = baseName ?? "";
            try { return string.Format(fmt, safeName); }
            catch (FormatException) { return fmt.Replace("{0}", safeName); }
        }

        private static string ReplayTutorialLabel() =>
            LocOr7("tn.hud.replay_tut", "Replay Tutorial", "Rever Tutorial", "Rever Tutorial", "重看教程", "Revoir tutoriel", "Tutorial neu", "إعادة الشرح");

        private static string QuickBuildLabel() =>
            LocOr7("tn.hud.quick_build", "Quick Build", "Constr. Ráp.", "Constr. Ráp.", "快捷建造", "Constr. rap.", "Schnellbau", "بناء سريع");

        private static string QuickBuildHeaderText() =>
            LocOr7("tn.hud.quick_build_hdr", "QUICK BUILD  |  [B] BUILD MENU", "CONSTR. RÁPIDA  |  [B] MENU CONSTRUIR", "CONSTR. RÁPIDA  |  [B] MENU CONSTRUIR", "快捷建造  |  [B] 建造菜单", "CONSTR. RAPIDE  |  [B] MENU CONSTRUIRE", "SCHNELLBAU  |  [B] BAUMENÜ", "بناء سريع  |  [B] قائمة البناء");

        private static string HeroGuardLabel() =>
            "[G] " + LocOr7("tn.hud.hero_guard", "Guard", "Guarda", "Guarda", "守卫", "Garde", "Wache", "حراسة");

        private static string DefendBaseLabel() =>
            LocOr7("tn.hud.defend_base", "Defend Base", "Def. Base", "Def. Base", "守卫基地", "Déf. base", "Basis vert.", "دفاع القاعدة");

        private static string ContinueLabel() =>
            LocKey("hud.continue", "Continuar", "Continue");

        private static string BuildFreeMoveButtonText(bool enabled)
        {
            string label = enabled
                ? LocKey("hud.free_move_on", "Movimento do Herói (WASD): ATIVO", "Hero Free Move (WASD): ON")
                : LocKey("hud.free_move_off", "Movimento do Herói (WASD): DESATIVADO", "Hero Free Move (WASD): OFF");
            return "[V] " + label;
        }

        private static string StripTrailingCostParen(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            int idx = raw.LastIndexOf('(');
            int fullIdx = raw.LastIndexOf('\uFF08');
            if (fullIdx > idx) idx = fullIdx;
            if (idx > 0)
                return raw.Substring(0, idx).Trim();
            return raw.Trim();
        }

        private static string BuildStripShortNameForId(string id)
        {
            string raw;
            switch (id)
            {
                case SquadCatalog.ExpMain:
                    raw = LocOr7("tn.hud.build_main", "Base", "Base/Exp.", "Base/Exp.", "基地", "Base", "Basis", "قاعدة");
                    break;
                case SquadCatalog.ExpBarracks:
                    raw = LocOr7("tn.hud.build_barracks", "Barracks", "Quartel", "Quartel", "兵营", "Caserne", "Kaserne", "ثكنة");
                    break;
                case SquadCatalog.ExpTower:
                    raw = LocOr7("tn.hud.build_tower", "Tower", "Torre", "Torre", "防御塔", "Tour", "Turm", "برج");
                    break;
                case SquadCatalog.ExpSupply:
                    raw = LocOr7("tn.hud.build_supply_pylon", "Supply Pylon +8", "Pilar Supr. +8", "Pilar Supr. +8", "补给塔 +8", "Pylône +8", "Vers.-Pylon +8", "عمود إمداد +8");
                    break;
                case SquadCatalog.ExpForge:
                    raw = LocOr7("tn.hud.build_forge", "Forge", "Forja", "Forja", "锻炉", "Forge", "Schmiede", "مسبك");
                    break;
                default:
                    raw = LocOr7("tn.hud.build_refinery", "Refinery", "Refinaria", "Refinaria", "精炼厂", "Raffinerie", "Raffinerie", "مصفاة");
                    break;
            }
            string stripped = StripTrailingCostParen(raw);
            if (id == SquadCatalog.ExpSupply)
            {
                var def = SquadCatalog.Building(id);
                if (def != null && def.SupplyProvided > 0 && !stripped.Contains("+"))
                    stripped += $" +{def.SupplyProvided}";
            }
            return stripped;
        }

        private static string TrainHintBadgeText() =>
            LocOr7("tn.hud.badge_train", "TRAIN", "TREINO", "TREINO", "训练", "FORMER", "TRAIN.", "تدريب");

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

            // 1. Barra de HP da Base Inimiga (topo central posicionada por SquadHudLayoutMetrics)
            _enemyBarRoot = MakePanel(root, "TerraNovaEnemyBaseBar",
                new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -92f), new Vector2(460f, EnemyBarHeight), BgObsidian);
            _enemyBarFrame = AddGlassPanelFrame(_enemyBarRoot, new Color(1f, 0.44f, 0.48f, 0.92f), 460f, EnemyBarHeight);

            AddPngIcon(_enemyBarRoot, "CitadelIcon", IconModArchonCitadelPath, new Vector2(9f, -6f), 28f);

            _enemyTitleText = MakeText(_enemyBarRoot, "Title",
                FormatEnemyBaseTitle(LocOr7("tn.hud.archon_citadel", "ARCHON CITADEL", "CIDADELA ARCONDE", "CIDADELA ARCONDE", "执政官堡垒", "CITADELLE ARCHONTE", "ARCHON-ZITADELLE", "قلعة الأركون")),
                12, TextAnchor.MiddleLeft,
                new Vector2(42f, -4f), new Vector2(256f, 17f), new Color(1f, 0.80f, 0.83f), FontStyle.Bold, useHeaderFont: true);
            _enemyTitleText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _enemyTitleText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _enemyTitleText.rectTransform.pivot = new Vector2(0f, 1f);
            _enemyTitleText.rectTransform.offsetMin = new Vector2(42f, -21f);
            _enemyTitleText.rectTransform.offsetMax = new Vector2(-140f, -4f);
            _enemyTitleText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _enemyTitleText.verticalOverflow = VerticalWrapMode.Overflow;
            _enemyTitleText.resizeTextForBestFit = true;
            _enemyTitleText.resizeTextMinSize = 10;
            _enemyTitleText.resizeTextMaxSize = 12;

            _enemyHpText = MakeText(_enemyBarRoot, "HpTxt", "2400 / 2400 (100%)", 11, TextAnchor.MiddleRight,
                new Vector2(-12f, -4f), new Vector2(124f, 17f), Color.white, FontStyle.Bold, anchorRight: true);
            _enemyHpText.horizontalOverflow = HorizontalWrapMode.Wrap;
            _enemyHpText.verticalOverflow = VerticalWrapMode.Overflow;
            _enemyHpText.resizeTextForBestFit = true;
            _enemyHpText.resizeTextMinSize = 9;
            _enemyHpText.resizeTextMaxSize = 11;

            var hpBg = MakePanel(_enemyBarRoot, "HpBg",
                new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(15f, 6f), new Vector2(-54f, 11f), new Color(0.06f, 0.02f, 0.03f, 0.96f));
            var hpTrackOutline = hpBg.gameObject.AddComponent<Outline>();
            hpTrackOutline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.30f);
            hpTrackOutline.effectDistance = new Vector2(1f, -1f);

            var ghostGo = new GameObject("GhostFill", typeof(RectTransform), typeof(Image));
            ghostGo.transform.SetParent(hpBg, false);
            var grt = (RectTransform)ghostGo.transform;
            grt.anchorMin = Vector2.zero; grt.anchorMax = Vector2.one;
            grt.offsetMin = Vector2.zero; grt.offsetMax = Vector2.zero;
            _enemyHpGhostFill = ghostGo.GetComponent<Image>();
            _enemyHpGhostFill.sprite = WhiteSprite;
            _enemyHpGhostFill.type = Image.Type.Filled;
            _enemyHpGhostFill.fillMethod = Image.FillMethod.Horizontal;
            _enemyHpGhostFill.color = new Color(1f, 0.90f, 0.62f, 0.90f);
            _enemyHpGhostFill.fillAmount = 1f;
            _enemyHpGhostFill.raycastTarget = false;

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
            _enemyHpFill.raycastTarget = false;

            for (int tick = 1; tick <= 3; tick++)
            {
                float norm = tick * 0.25f;
                var tickGo = new GameObject("Tick_" + (tick * 25), typeof(RectTransform), typeof(Image));
                tickGo.transform.SetParent(hpBg, false);
                var trt = (RectTransform)tickGo.transform;
                trt.anchorMin = new Vector2(norm, 0f);
                trt.anchorMax = new Vector2(norm, 1f);
                trt.pivot = new Vector2(0.5f, 0.5f);
                trt.sizeDelta = new Vector2(1.5f, 0f);
                trt.anchoredPosition = Vector2.zero;
                var tImg = tickGo.GetComponent<Image>();
                tImg.sprite = WhiteSprite;
                tImg.color = new Color(0.031f, 0.031f, 0.027f, 0.78f);
                tImg.raycastTarget = false;
            }

            // 2. Card do Tutorial Guiado Interativo (rail direito abaixo da TacticalBar)
            _tutorialCard = MakePanel(root, "TerraNovaTutorialCard",
                new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f),
                new Vector2(-16f, -92f), new Vector2(420f, 224f), BgObsidian);
            _tutorialCardFrame = AddGlassPanelFrame(_tutorialCard, new Color(Gold.r, Gold.g, Gold.b, 0.94f), 420f, 224f);

            _tutTitle = MakeText(_tutorialCard, "TutTitle",
                LocOr7("tn.tut.step1.title", "STEP 1/4 | BUILD BASE", "PASSO 1/4 | MONTAR A BASE", "PASSO 1/4 | MONTAR A BASE", "步骤 1/4 | 建造基地", "ÉTAPE 1/4 | CONSTRUIRE LA BASE", "SCHRITT 1/4 | BASIS BAUEN", "خطوة 1/4 | بناء القاعدة"),
                13, TextAnchor.MiddleLeft,
                new Vector2(16f, -11f), new Vector2(304f, 24f), GoldBright, FontStyle.Bold, useHeaderFont: true);
            _tutTitle.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutTitle.verticalOverflow = VerticalWrapMode.Overflow;
            _tutTitle.resizeTextForBestFit = true;
            _tutTitle.resizeTextMinSize = 10;
            _tutTitle.resizeTextMaxSize = 14;

            var skipBtn = MakeSlicedButton(_tutorialCard, "SkipBtn", FrameBtnGoldPath, BtnGoldBorder,
                new Vector2(0f, 0f), new Vector2(78f, 24f), new Color(0.68f, 0.74f, 0.84f, 0.94f), SkipAll);
            var skipRt = (RectTransform)skipBtn.transform;
            skipRt.anchorMin = new Vector2(1f, 1f);
            skipRt.anchorMax = new Vector2(1f, 1f);
            skipRt.pivot = new Vector2(1f, 1f);
            skipRt.anchoredPosition = new Vector2(-14f, -11f);
            // Icon 14px at x=6 -> ends at 20; 6px gap -> text starts at x=26, w=46, 6px right pad
            AddPngIcon(skipRt, "SkipIcon", IconCloseXPath, new Vector2(6f, -5f), 14f, TextIvory);
            _tutSkipTxt = MakeText(skipRt, "Txt",
                LocOr7("tn.hud.skip", "Skip", "Pular", "Ignorar", "跳过", "Passer", "Überspr.", "تخطي"),
                11, TextAnchor.MiddleCenter,
                new Vector2(26f, 0f), new Vector2(46f, 24f), TextIvory, FontStyle.Bold);
            _tutSkipTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutSkipTxt.verticalOverflow = VerticalWrapMode.Overflow;
            _tutSkipTxt.resizeTextForBestFit = true;
            _tutSkipTxt.resizeTextMinSize = 10;
            _tutSkipTxt.resizeTextMaxSize = 11;
            _tutSkipBtn = skipBtn.gameObject;

            var headerDiv = MakePanel(_tutorialCard, "HeaderDivider",
                new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -39f), new Vector2(-32f, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.36f));
            headerDiv.GetComponent<Image>().raycastTarget = false;

            var tutBodyClipGo = new GameObject("TutBodyClip", typeof(RectTransform), typeof(RectMask2D));
            tutBodyClipGo.transform.SetParent(_tutorialCard, false);
            _tutBodyClipRt = (RectTransform)tutBodyClipGo.transform;
            _tutBodyClipRt.anchorMin = new Vector2(0f, 1f);
            _tutBodyClipRt.anchorMax = new Vector2(0f, 1f);
            _tutBodyClipRt.pivot = new Vector2(0f, 1f);
            _tutBodyClipRt.anchoredPosition = new Vector2(16f, -46f);
            _tutBodyClipRt.sizeDelta = new Vector2(388f, 100f);

            _tutBody = MakeText(_tutBodyClipRt, "TutBody", "", 13, TextAnchor.UpperLeft,
                Vector2.zero, Vector2.zero, TextIvory, FontStyle.Normal);
            _tutBody.rectTransform.anchorMin = Vector2.zero;
            _tutBody.rectTransform.anchorMax = Vector2.one;
            _tutBody.rectTransform.offsetMin = Vector2.zero;
            _tutBody.rectTransform.offsetMax = Vector2.zero;
            _tutBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutBody.verticalOverflow = VerticalWrapMode.Overflow;
            _tutBody.resizeTextForBestFit = true;
            _tutBody.resizeTextMinSize = 9;
            _tutBody.resizeTextMaxSize = 13;
            _tutBody.lineSpacing = 1.12f;

            _tutProgress = MakeText(_tutorialCard, "TutProg", "", 12, TextAnchor.MiddleLeft,
                new Vector2(16f, -154f), new Vector2(388f, 22f), Emerald, FontStyle.Bold);
            _tutProgress.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutProgress.verticalOverflow = VerticalWrapMode.Overflow;
            _tutProgress.resizeTextForBestFit = true;
            _tutProgress.resizeTextMinSize = 10;
            _tutProgress.resizeTextMaxSize = 13;

            var contBtn = MakeSlicedButton(_tutorialCard, "ContinueBtn", FrameBtnGoldPath, BtnGoldBorder,
                new Vector2(0f, 0f), new Vector2(142f, 28f), GoldBtnTint, DismissCompletionBanner);
            _tutContinueRt = (RectTransform)contBtn.transform;
            _tutContinueRt.anchorMin = new Vector2(0.5f, 0f);
            _tutContinueRt.anchorMax = new Vector2(0.5f, 0f);
            _tutContinueRt.pivot = new Vector2(0.5f, 0f);
            _tutContinueRt.anchoredPosition = new Vector2(0f, 40f);
            AddPngIcon(_tutContinueRt, "CheckIcon", IconCheckPath, new Vector2(12f, -7f), 14f, GoldBright);
            _tutContinueTxt = MakeText(_tutContinueRt, "Txt", ContinueLabel(), 12, TextAnchor.MiddleCenter,
                new Vector2(32f, 0f), new Vector2(98f, 28f), GoldBright, FontStyle.Bold);
            _tutContinueTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _tutContinueTxt.verticalOverflow = VerticalWrapMode.Overflow;
            _tutContinueTxt.resizeTextForBestFit = true;
            _tutContinueTxt.resizeTextMinSize = 10;
            _tutContinueTxt.resizeTextMaxSize = 12;
            _tutContinueBtn = contBtn.gameObject;
            _tutContinueBtn.SetActive(false);

            // 4 Segmented Obsidian-Gold Step Pills (numbered / check icon when done)
            for (int i = 0; i < 4; i++)
            {
                var pill = MakePanel(_tutorialCard, "Dot" + i,
                    new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(0f, 0f),
                    new Vector2(16f + i * 99f, 12f), new Vector2(91f, 20f), new Color(0.078f, 0.071f, 0.055f, 0.96f));
                var pillImg = pill.GetComponent<Image>();
                pillImg.raycastTarget = false;
                var border = pill.gameObject.AddComponent<Outline>();
                border.effectColor = SlateDim;
                border.effectDistance = new Vector2(1f, -1f);

                var lbl = MakeText(pill, "Num", (i + 1).ToString(), 11, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.zero, TextMuted, FontStyle.Bold, centered: true);
                lbl.rectTransform.anchorMin = Vector2.zero;
                lbl.rectTransform.anchorMax = Vector2.one;
                lbl.rectTransform.offsetMin = Vector2.zero;
                lbl.rectTransform.offsetMax = Vector2.zero;
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.verticalOverflow = VerticalWrapMode.Overflow;

                var chk = AddPngIconCentered(pill, "Check", IconCheckPath, 14f, Emerald);
                if (chk != null) chk.gameObject.SetActive(false);

                _tutDots[i] = pillImg;
                _tutDotBorders[i] = border;
                _tutDotLabels[i] = lbl;
                _tutDotChecks[i] = chk;
            }
            _tutorialCard.gameObject.SetActive(false);

            // Botao discreto Replay Tutorial (visivel no rail direito quando o card de tutorial esta fechado)
            var replayBtn = MakeSlicedButton(root, "TerraNovaReplayTutBtn", FrameBtnGoldPath, BtnGoldBorder,
                Vector2.zero, new Vector2(162f, 30f), GoldBtnTint, ReplayTutorial);
            _replayTutBtnRt = (RectTransform)replayBtn.transform;
            _replayTutBtnRt.anchorMin = new Vector2(1f, 1f);
            _replayTutBtnRt.anchorMax = new Vector2(1f, 1f);
            _replayTutBtnRt.pivot = new Vector2(1f, 1f);
            _replayTutBtnRt.anchoredPosition = new Vector2(-16f, -92f);
            AddPngIcon(_replayTutBtnRt, "ReplayIcon", IconStarPath, new Vector2(9f, -7f), 16f, GoldBright);
            _replayTutTxt = MakeText(_replayTutBtnRt, "Txt", ReplayTutorialLabel(), 11, TextAnchor.MiddleCenter,
                new Vector2(30f, 0f), new Vector2(122f, 30f), GoldBright, FontStyle.Bold);
            _replayTutTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _replayTutTxt.verticalOverflow = VerticalWrapMode.Overflow;
            _replayTutTxt.resizeTextForBestFit = true;
            _replayTutTxt.resizeTextMinSize = 10;
            _replayTutTxt.resizeTextMaxSize = 11;
            _replayTutBtn = replayBtn.gameObject;
            _replayTutBtn.SetActive(false);

            // 3. Dock Rapido de Acoes RTS (1204 x 48, espelhado 1:1 com SquadHudLayoutMetrics)
            _dockRoot = MakePanel(root, "TerraNovaRtsDock",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 224f), new Vector2(DockWidth, DockHeight), BgObsidian);
            _dockFrame = AddGlassPanelFrame(_dockRoot, new Color(Gold.r, Gold.g, Gold.b, 0.90f), DockWidth, DockHeight);

            float x = 10f;
            AddDockAction("base", FrameBtnGoldPath, BtnGoldBorder, GoldBtnTint, IconModAnuCitadelPath,
                LocOr7("tn.hud.place_base", "Place Base", "Colocar Base", "Colocar Base", "放置基地", "Placer base", "Basis setzen", "وضع القاعدة"),
                GoldBright, x, 126f, () => OnEstablishOrUpgradeBase?.Invoke()); x += 132f;
            AddDockAction("build", FrameBtnGoldPath, BtnGoldBorder, GoldBtnTint, IconBuildPath,
                QuickBuildLabel(),
                GoldBright, x, 120f, ToggleBuildStrip); x += 126f;
            AddDockAction("miner", FrameBtnGoldPath, BtnGoldBorder, NeutralBtnTint, IconWorkerPath,
                LocOr7("tn.hud.miner", "Miner", "Minerador", "Mineiro", "采矿机", "Mineur", "Bergarbeiter", "عامل منجم"),
                Emerald, x, 108f, () => OnTrainMinerRobot?.Invoke()); x += 114f;
            AddDockAction("soldier", FrameBtnGoldPath, BtnGoldBorder, NeutralBtnTint, IconArmyPath,
                LocOr7("tn.hud.soldier", "Soldier", "Soldado", "Soldado", "士兵", "Soldat", "Soldat", "جندي"),
                Cyan, x, 104f, () => OnTrainSoldier?.Invoke()); x += 110f;
            AddDockAction("guard", FrameBtnGoldPath, BtnGoldBorder, NeutralBtnTint, IconShieldPath,
                HeroGuardLabel(),
                new Color(0.84f, 0.90f, 0.98f), x, 108f, () => OnToggleHeroGuardStance?.Invoke(), persistentBorder: true);
            x += 116f;

            // Separador vertical dourado
            var sep = MakePanel(_dockRoot, "Sep1", new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(x + 1f, 0f), new Vector2(1.5f, 28f), new Color(Gold.r, Gold.g, Gold.b, 0.44f));
            sep.GetComponent<Image>().raycastTarget = false;
            x += 10f;

            AddDockAction("attack", FrameBtnCrimsonPath, BtnCrimsonBorder, CrimsonBtnTint, IconAttackMovePath,
                LocOr7("tn.hud.attack_base", "Attack Base", "Atacar Base", "Atacar Base", "攻击基地", "Attaquer base", "Basis angreifen", "مهاجمة القاعدة"),
                new Color(1f, 0.84f, 0.85f), x, 122f, () => OnTroopsAttackEnemyBase?.Invoke()); x += 128f;
            AddDockAction("defend", FrameBtnGoldPath, BtnGoldBorder, NeutralBtnTint, IconPatrolPath,
                DefendBaseLabel(),
                Cyan, x, 114f, () => OnTroopsDefendBase?.Invoke()); x += 120f;
            AddDockAction("follow", FrameBtnGoldPath, BtnGoldBorder, NeutralBtnTint, IconRallyPath,
                LocOr7("tn.hud.follow_hero", "Follow Hero", "Seguir Herói", "Seguir Herói", "跟随英雄", "Suivre héros", "Held folgen", "مرافقة البطل"),
                new Color(0.92f, 0.82f, 1f), x, 116f, () => OnTroopsFollowHero?.Invoke()); x += 122f;

            // Toggle Movimento Livre dos Herois ([V] WASD ON/OFF) registrado em _actionButtons["free_move"]
            float freeW = Mathf.Max(164f, DockWidth - x - 10f); // 206f exact (988..1194, 10px right pad)
            AddDockAction("free_move", FrameBtnGoldPath, BtnGoldBorder, InactiveSlateTint, IconMovePath,
                BuildFreeMoveButtonText(_lastHeroFreeMoveEnabled),
                TextMuted, x, freeW, () => OnToggleHeroFreeMove?.Invoke(),
                iconSize: 18f, fontSize: 10, maxFontSize: 11, allowWrap: true, persistentBorder: true, customName: "BtnHeroFreeMove");

            // Faixa retratil de Construcao Rapida (1010 x 44, padding simetrico 8px L/R, 6 cards de 159x32 com gap 8px)
            _buildStrip = MakePanel(root, "TerraNovaBuildStrip",
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 280f), new Vector2(BuildStripWidth, BuildStripHeight), BgObsidian);
            _buildStripFrame = AddGlassPanelFrame(_buildStrip, new Color(Gold.r, Gold.g, Gold.b, 0.92f), BuildStripWidth, BuildStripHeight);

            // Lifted to y=16 so it sits cleanly above the StepBadge band (y=-4..+11) of cards 0 and 1.
            var stripHeaderRt = MakePanel(_buildStrip, "QuickBuildHeader",
                new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 0f),
                new Vector2(8f, 16f), new Vector2(320f, 18f), new Color(0.031f, 0.031f, 0.027f, 0.90f));
            var hdrImg = stripHeaderRt.GetComponent<Image>();
            hdrImg.raycastTarget = false;
            var hdrOutline = stripHeaderRt.gameObject.AddComponent<Outline>();
            hdrOutline.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.45f);
            hdrOutline.effectDistance = new Vector2(1f, -1f);
            _buildStripHeader = stripHeaderRt.gameObject;
            _buildStripHeaderTxt = MakeText(stripHeaderRt, "Txt", QuickBuildHeaderText(), 10, TextAnchor.MiddleCenter,
                Vector2.zero, Vector2.zero, Gold, FontStyle.Bold, centered: true);
            _buildStripHeaderTxt.rectTransform.anchorMin = Vector2.zero;
            _buildStripHeaderTxt.rectTransform.anchorMax = Vector2.one;
            _buildStripHeaderTxt.rectTransform.offsetMin = new Vector2(6f, 0f);
            _buildStripHeaderTxt.rectTransform.offsetMax = new Vector2(-6f, 0f);
            _buildStripHeaderTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _buildStripHeaderTxt.verticalOverflow = VerticalWrapMode.Overflow;
            _buildStripHeaderTxt.resizeTextForBestFit = true;
            _buildStripHeaderTxt.resizeTextMinSize = 9;
            _buildStripHeaderTxt.resizeTextMaxSize = 10;

            var buildItems = new (string id, string icon, Color accent)[]
            {
                (SquadCatalog.ExpMain, IconModAnuCitadelPath, GoldBright),
                (SquadCatalog.ExpBarracks, IconModAnuBarracksPath, Cyan),
                (SquadCatalog.ExpTower, IconModAnuTurretPath, new Color(0.88f, 0.92f, 1f)),
                (SquadCatalog.ExpSupply, IconModAnuSupplyPath, Emerald),
                (SquadCatalog.ExpForge, IconModAnuForgePath, new Color(1f, 0.78f, 0.45f)),
                (SquadConquestCatalog.ExpMineRefinery, IconModAnuRefineryPath, new Color(0.65f, 0.96f, 0.85f)),
            };

            const float padX = 8f;
            const float gapX = 8f;
            const float cardW = 159f; // 8 + 6*159 + 5*8 + 8 = 1010 exact
            const float cardH = 32f;
            for (int bi = 0; bi < buildItems.Length; bi++)
            {
                var item = buildItems[bi];
                float bx = padX + bi * (cardW + gapX);
                var bbtn = MakeSlicedButton(_buildStrip, "FreeBuild_" + item.id, FrameBtnGoldPath, BtnGoldBorder,
                    new Vector2(bx, -6f), new Vector2(cardW, cardH), NeutralBtnTint, () =>
                    {
                        CloseBuildStrip();
                        OnFreePlaceBuilding?.Invoke(item.id);
                    });
                var brt = (RectTransform)bbtn.transform;
                var bgImg = bbtn.GetComponent<Image>();
                var glow = bbtn.gameObject.AddComponent<Outline>();
                glow.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.85f);
                glow.effectDistance = new Vector2(1.5f, -1.5f);
                glow.enabled = false;

                // Visual quick-slot badge [1..6] (nao intercepta Digit1..6 de grupos de controle!)
                var keyChip = MakePanel(brt, "KeyChip",
                    new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(4f, 0f), new Vector2(15f, 16f), new Color(0.055f, 0.047f, 0.035f, 0.94f));
                keyChip.GetComponent<Image>().raycastTarget = false;
                var kOl = keyChip.gameObject.AddComponent<Outline>();
                kOl.effectColor = new Color(Gold.r, Gold.g, Gold.b, 0.65f);
                kOl.effectDistance = new Vector2(1f, -1f);
                var kTxt = MakeText(keyChip, "K", (bi + 1).ToString(), 10, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.zero, GoldBright, FontStyle.Bold, centered: true);
                kTxt.rectTransform.anchorMin = Vector2.zero;
                kTxt.rectTransform.anchorMax = Vector2.one;
                kTxt.rectTransform.offsetMin = Vector2.zero;
                kTxt.rectTransform.offsetMax = Vector2.zero;
                kTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
                kTxt.verticalOverflow = VerticalWrapMode.Overflow;

                var iconImg = AddPngIcon(brt, "Icon", item.icon, new Vector2(22f, -4f), 24f);

                var nameTxt = MakeText(brt, "Txt", BuildStripShortNameForId(item.id), 11, TextAnchor.MiddleLeft,
                    new Vector2(49f, -1f), new Vector2(cardW - 55f, 15f), item.accent, FontStyle.Bold);
                nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                nameTxt.verticalOverflow = VerticalWrapMode.Overflow;
                nameTxt.resizeTextForBestFit = true;
                nameTxt.resizeTextMinSize = 10;
                nameTxt.resizeTextMaxSize = 11;

                var cIcon = AddPngIcon(brt, "CrystalIcon", IconCrystalPath, new Vector2(49f, -18f), 11f);
                var cTxt = MakeText(brt, "CrystalCost", "0", 10, TextAnchor.MiddleLeft,
                    new Vector2(61f, -16f), new Vector2(34f, 14f), Cyan, FontStyle.Bold);
                cTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                cTxt.verticalOverflow = VerticalWrapMode.Overflow;
                cTxt.resizeTextForBestFit = true;
                cTxt.resizeTextMinSize = 8;
                cTxt.resizeTextMaxSize = 10;

                var mIcon = AddPngIcon(brt, "MetalIcon", IconMetalPath, new Vector2(100f, -18f), 11f);
                var mTxt = MakeText(brt, "MetalCost", "0", 10, TextAnchor.MiddleLeft,
                    new Vector2(113f, -16f), new Vector2(41f, 14f), new Color(0.86f, 0.90f, 0.96f), FontStyle.Bold);
                mTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
                mTxt.verticalOverflow = VerticalWrapMode.Overflow;
                mTxt.resizeTextForBestFit = true;
                mTxt.resizeTextMinSize = 8;
                mTxt.resizeTextMaxSize = 10;

                // Micro-badge contextual (ex.: "1/2" na Refinaria no Passo 2, ou "TREINO" no Quartel apos construir)
                var badgeRt = MakePanel(brt, "StepBadge",
                    new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f),
                    new Vector2(-2f, 2f), new Vector2(46f, 15f), new Color(0.08f, 0.06f, 0.02f, 0.95f));
                badgeRt.GetComponent<Image>().raycastTarget = false;
                var bOl = badgeRt.gameObject.AddComponent<Outline>();
                bOl.effectColor = GoldBright;
                bOl.effectDistance = new Vector2(1f, -1f);
                var bTxt = MakeText(badgeRt, "Txt", "", 10, TextAnchor.MiddleCenter,
                    Vector2.zero, Vector2.zero, GoldBright, FontStyle.Bold, centered: true);
                bTxt.rectTransform.anchorMin = Vector2.zero;
                bTxt.rectTransform.anchorMax = Vector2.one;
                bTxt.rectTransform.offsetMin = new Vector2(2f, 0f);
                bTxt.rectTransform.offsetMax = new Vector2(-2f, 0f);
                bTxt.horizontalOverflow = HorizontalWrapMode.Overflow;
                bTxt.verticalOverflow = VerticalWrapMode.Overflow;
                badgeRt.gameObject.SetActive(false);

                var entry = new BuildCardEntry
                {
                    Id = item.id,
                    Rect = brt,
                    Btn = bbtn,
                    Bg = bgImg,
                    Icon = iconImg,
                    Glow = glow,
                    NameTxt = nameTxt,
                    BaseAccent = item.accent,
                    CrystalIcon = cIcon,
                    CrystalTxt = cTxt,
                    MetalIcon = mIcon,
                    MetalTxt = mTxt,
                    BadgeRoot = badgeRt.gameObject,
                    BadgeBg = badgeRt.GetComponent<Image>(),
                    BadgeOutline = bOl,
                    BadgeTxt = bTxt,
                    LastAffordable = true
                };
                _buildStripCards[item.id] = entry;
                _buildStripOrder.Add(entry);
            }
            UpdateBuildStripCostsAndAffordability(_lastSim, _lastHuman);
            _buildStrip.gameObject.SetActive(false);

            // Ponteiro dourado animado do tutorial (PNG real sem glifo Unicode, escala compensada em tela)
            var beaconSprite = LoadCachedSprite(PointerBeaconPath);
            if (beaconSprite != null)
            {
                var beaconGo = new GameObject("TutPointerBeacon", typeof(RectTransform), typeof(Image));
                beaconGo.transform.SetParent(_dockRoot, false);
                _pointerBeaconRt = (RectTransform)beaconGo.transform;
                _pointerBeaconRt.anchorMin = new Vector2(0f, 1f);
                _pointerBeaconRt.anchorMax = new Vector2(0f, 1f);
                _pointerBeaconRt.pivot = new Vector2(0.5f, 0.5f);
                _pointerBeaconRt.sizeDelta = new Vector2(40f, 40f);
                _pointerBeaconRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
                _pointerBeaconImg = beaconGo.GetComponent<Image>();
                _pointerBeaconImg.sprite = beaconSprite;
                _pointerBeaconImg.preserveAspect = true;
                _pointerBeaconImg.raycastTarget = false;
                _pointerBeaconImg.color = GoldBright;
                beaconGo.SetActive(false);
            }

            ApplyResponsiveLayout(
                root.rect.width > 100f ? root.rect.width : SquadHudLayoutMetrics.ReferenceWidth,
                root.rect.height > 100f ? root.rect.height : SquadHudLayoutMetrics.ReferenceHeight,
                _lastSim,
                _lastHuman);
        }

        private void ApplyResponsiveLayout(float rootW, float rootH, SquadBattleSim sim, SquadFaction human)
        {
            if (rootW < 100f || rootH < 100f) return;

            int relayCount = sim != null && sim.Relays != null ? sim.Relays.Count : 0;
            int heroCount = sim != null ? CountHumanHeroes(sim, human) : 3;

            _lastLayoutW = rootW;
            _lastLayoutH = rootH;
            _lastRelayCount = relayCount;
            _lastHeroCount = heroCount;

            // Sempre reserva GlobalQueueBar (visivel no rail esquerdo) e calcula com BuildStrip aberto para
            // garantir coordenadas estaveis sem salto visual quando o jogador abre/fecha a faixa.
            var metrics = SquadHudLayoutMetrics.Compute(
                rootW, rootH, relayCount, heroCount,
                hasGlobalQueue: true,
                isTerraNovaActive: true,
                isBuildStripOpen: true);

            // 1. Dock (1204 x 48 escalado uniformemente dentro de metrics.TerraNovaDock)
            if (_dockRoot != null && !metrics.TerraNovaDock.IsEmpty)
            {
                float dockScale = Mathf.Clamp(metrics.TerraNovaDockScale, 0.35f, 1f);
                _dockRoot.sizeDelta = new Vector2(DockWidth, DockHeight);
                _dockRoot.localScale = new Vector3(dockScale, dockScale, 1f);
                _dockRoot.anchoredPosition = new Vector2(
                    metrics.TerraNovaDock.ToCenterOffsetX(rootW),
                    metrics.TerraNovaDock.ToBottomLeftY(rootH));
                UpdateGlassFramePpu(_dockFrame, DockWidth, DockHeight);
            }

            // 2. BuildStrip (1010 x 44 escalado uniformemente dentro de metrics.TerraNovaBuildStrip)
            if (_buildStrip != null && !metrics.TerraNovaBuildStrip.IsEmpty)
            {
                float stripScale = Mathf.Clamp(metrics.TerraNovaBuildStripScale, 0.35f, 1f);
                _buildStrip.sizeDelta = new Vector2(BuildStripWidth, BuildStripHeight);
                _buildStrip.localScale = new Vector3(stripScale, stripScale, 1f);
                _buildStrip.anchoredPosition = new Vector2(
                    metrics.TerraNovaBuildStrip.ToCenterOffsetX(rootW),
                    metrics.TerraNovaBuildStrip.ToBottomLeftY(rootH));
                UpdateGlassFramePpu(_buildStripFrame, BuildStripWidth, BuildStripHeight);
            }

            // 3. EnemyBar (topo central livre de TacticalBar e rails laterais)
            if (_enemyBarRoot != null && !metrics.TerraNovaEnemyBar.IsEmpty)
            {
                float barW = Mathf.Max(320f, metrics.TerraNovaEnemyBar.Width);
                float barH = metrics.TerraNovaEnemyBar.Height;
                _enemyBarRoot.sizeDelta = new Vector2(barW, barH);
                _enemyBarRoot.anchoredPosition = new Vector2(
                    metrics.TerraNovaEnemyBar.ToCenterOffsetX(rootW),
                    metrics.TerraNovaEnemyBar.ToAnchoredTopY());
                UpdateGlassFramePpu(_enemyBarFrame, barW, barH);
            }

            // 4. TutorialCard & ReplayBtn no rail direito (sem invadir EnemyBar, Dock, BuildStrip ou CommandIsland)
            float topAnchorBottom = !metrics.TacticalBar.IsEmpty ? metrics.TacticalBar.Bottom : metrics.TopBar.Bottom;
            float tutTop = topAnchorBottom + SquadHudLayoutMetrics.EnemyBarTopGap;
            _lastTutTopY = -tutTop;

            float enemyRight = !metrics.TerraNovaEnemyBar.IsEmpty ? metrics.TerraNovaEnemyBar.Right : rootW * 0.5f;
            float tutWidth = Mathf.Clamp(rootW - 16f - (enemyRight + 16f), 280f, 420f);
            _lastTutWidth = tutWidth;
            float tutLeft = (rootW - 16f) - tutWidth;

            float tutBottomLimit = metrics.CommandIsland.Top - SquadHudLayoutMetrics.SafeGap;
            if (!metrics.TerraNovaDock.IsEmpty && tutLeft < metrics.TerraNovaDock.Right + 8f)
                tutBottomLimit = Mathf.Min(tutBottomLimit, metrics.TerraNovaDock.Top - SquadHudLayoutMetrics.SafeGap);
            if (!metrics.TerraNovaBuildStrip.IsEmpty && tutLeft < metrics.TerraNovaBuildStrip.Right + 8f)
                tutBottomLimit = Mathf.Min(tutBottomLimit, metrics.TerraNovaBuildStrip.Top - SquadHudLayoutMetrics.SafeGap);
            _lastTutMaxH = Mathf.Max(140f, tutBottomLimit - tutTop);

            if (_tutorialCard != null)
            {
                _tutorialCard.anchoredPosition = new Vector2(-16f, _lastTutTopY);
                LayoutTutorialCardHeight(force: true, skipVisible: _lastTutorialSkipVisible, continueVisible: _lastTutorialContinueVisible);
            }
            if (_replayTutBtnRt != null)
                _replayTutBtnRt.anchoredPosition = new Vector2(-16f, _lastTutTopY);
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
            float keepGhost01 = _enemyHpGhost01;
            float keepGhostHold = _enemyGhostHoldTimer;
            float keepEnemyHitFlash = _enemyHitFlash;
            float keepLayoutW = _lastLayoutW;
            float keepLayoutH = _lastLayoutH;
            SquadBattleSim keepSim = _lastSim;
            SquadFaction keepHuman = _lastHuman;

            TeardownUi(releaseInvulnerability: false, destroyChildren: true);
            _lastLayoutW = -1f;
            _lastLayoutH = -1f;
            _lastRelayCount = -1;
            _lastHeroCount = -1;
            _lastTutorialHeight = 224f;
            _lastSim = keepSim;
            _lastHuman = keepHuman;

            BuildUi(_rootRt);

            _buildStripOpen = keepBuildStripOpen;
            if (_buildStrip != null) _buildStrip.gameObject.SetActive(_buildStripOpen);
            HeroGuardActive = keepHeroGuard;
            _wasTutorialActive = keepWasTutActive;
            _completionBannerTimer = keepBannerTimer;
            _activeHighlightKey = keepHighlightKey;
            _lastEnemyHp01 = keepLastEnemyHp01;
            _enemyHpGhost01 = keepGhost01;
            _enemyGhostHoldTimer = keepGhostHold;
            _enemyHitFlash = keepEnemyHitFlash;

            if (_rootRt.rect.width <= 100f && keepLayoutW > 100f && keepLayoutH > 100f)
                ApplyResponsiveLayout(keepLayoutW, keepLayoutH, keepSim, keepHuman);
        }

        private void TeardownUi(bool releaseInvulnerability, bool destroyChildren)
        {
            if (releaseInvulnerability)
                InvulnerabilityGuard.Release(InvulnerableOwnerId);
            StopAndResetRtsVoice();

            _actionButtons.Clear();
            _buildStripCards.Clear();
            _buildStripOrder.Clear();
            for (int i = 0; i < 4; i++)
            {
                _tutDots[i] = null;
                _tutDotBorders[i] = null;
                _tutDotLabels[i] = null;
                _tutDotChecks[i] = null;
            }

            _enemyBarRoot = null;
            _enemyBarFrame = null;
            _enemyHpGhostFill = null;
            _enemyHpFill = null;
            _enemyHpText = null;
            _enemyTitleText = null;
            _tutorialCard = null;
            _tutorialCardFrame = null;
            _tutTitle = null;
            _tutBodyClipRt = null;
            _tutBody = null;
            _tutProgress = null;
            _tutSkipTxt = null;
            _tutSkipBtn = null;
            _tutContinueBtn = null;
            _tutContinueRt = null;
            _tutContinueTxt = null;
            _replayTutBtn = null;
            _replayTutBtnRt = null;
            _replayTutTxt = null;
            _dockRoot = null;
            _dockFrame = null;
            _buildStrip = null;
            _buildStripFrame = null;
            _buildStripHeader = null;
            _buildStripHeaderTxt = null;
            _pointerBeaconRt = null;
            _pointerBeaconImg = null;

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
            UpdateBuildStripCostsAndAffordability(_lastSim, _lastHuman);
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
            bool stripVisible = _buildStripOpen && _buildStrip != null && _buildStrip.gameObject.activeInHierarchy;
            string stripTarget = ResolveBuildStripTargetId(_activeHighlightKey, _lastSim, _lastHuman);
            if (!stripVisible && !string.IsNullOrEmpty(stripTarget))
            {
                // Passo 1 ("base"): botao direto "base" ja cria a cidadela; Passos 2/3 usam "miner"/"soldier" no dock.
                if (_actionButtons.ContainsKey(_activeHighlightKey))
                    return _activeHighlightKey;
                if (_actionButtons.ContainsKey("build"))
                    return "build";
            }
            if (_actionButtons.ContainsKey(_activeHighlightKey)) return _activeHighlightKey;
            return _activeHighlightKey;
        }

        private RectTransform ResolveActiveDockButton()
        {
            string key = ResolveEffectiveDockHighlightKey();
            if (string.IsNullOrEmpty(key)) return null;
            if (_actionButtons.TryGetValue(key, out var entry) && entry.Btn != null)
                return entry.Btn.transform as RectTransform;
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
                string stripTargetId = ResolveBuildStripTargetId(_activeHighlightKey, _lastSim, _lastHuman);
                if (!string.IsNullOrEmpty(stripTargetId)
                    && _buildStripCards.TryGetValue(stripTargetId, out var stripCard)
                    && stripCard.Rect != null
                    && stripCard.Rect.gameObject.activeInHierarchy)
                {
                    targetBtnRt = stripCard.Rect;
                    targetParent = _buildStrip;
                }
            }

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

            // Compensa a escala do dock/buildStrip para o ponteiro manter tamanho legivel constante na tela.
            float parentScale = Mathf.Max(0.35f, safeParent != null ? safeParent.localScale.x : 1f);
            float invScale = Mathf.Clamp(1f / parentScale, 0.9f, 2.1f);
            float bobY = Mathf.Sin(unscaledTime * 5.8f) * 4f * invScale;
            float offsetY = (safeParent == _buildStrip ? 44f : 26f) * invScale;
            float targetX = targetBtnRt.anchoredPosition.x + targetBtnRt.sizeDelta.x * 0.5f;
            float targetY = targetBtnRt.anchoredPosition.y + offsetY + bobY;
            _pointerBeaconRt.anchoredPosition = new Vector2(targetX, targetY);
            _pointerBeaconRt.localRotation = Quaternion.Euler(0f, 0f, -90f);
            float scale = (0.94f + 0.08f * pulse) * invScale;
            _pointerBeaconRt.localScale = new Vector3(scale, scale, 1f);
            if (_pointerBeaconImg != null)
                _pointerBeaconImg.color = Color.Lerp(Gold, new Color(1f, 0.97f, 0.84f, 1f), pulse);
            _pointerBeaconRt.SetAsLastSibling();
        }

        private void AddDockAction(
            string key,
            string framePath,
            Vector4 frameBorder,
            Color tint,
            string iconPath,
            string label,
            Color txtColor,
            float x,
            float w,
            Action onClick,
            float iconSize = 20f,
            int fontSize = 11,
            int maxFontSize = 12,
            bool allowWrap = true,
            bool persistentBorder = false,
            string customName = null)
        {
            var btn = MakeSlicedButton(_dockRoot, customName ?? ("Dock_" + key), framePath, frameBorder,
                new Vector2(x, -6f), new Vector2(w, 36f), tint, onClick);
            var img = btn.GetComponent<Image>();
            var glow = btn.gameObject.AddComponent<Outline>();
            glow.effectColor = persistentBorder ? SlateDim : new Color(Gold.r, Gold.g, Gold.b, 0.85f);
            glow.effectDistance = persistentBorder ? new Vector2(1.2f, -1.2f) : new Vector2(1.6f, -1.6f);
            glow.enabled = persistentBorder;

            float iconTop = -(36f - iconSize) * 0.5f;
            var iconImg = AddPngIcon((RectTransform)btn.transform, "Icon", iconPath, new Vector2(7f, iconTop), iconSize);
            float txtLeft = 7f + iconSize + 5f; // >=5px gap
            var txt = MakeText((RectTransform)btn.transform, "Txt", label, fontSize, TextAnchor.MiddleCenter,
                new Vector2(txtLeft, 0f), new Vector2(Mathf.Max(20f, w - txtLeft - 6f), 36f), txtColor, FontStyle.Bold);
            txt.horizontalOverflow = allowWrap ? HorizontalWrapMode.Wrap : HorizontalWrapMode.Overflow;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 10;
            txt.resizeTextMaxSize = maxFontSize;

            _actionButtons[key] = new DockActionEntry
            {
                Btn = btn,
                Bg = img,
                Icon = iconImg,
                Glow = glow,
                Txt = txt,
                BaseTint = tint,
                BaseTextColor = txtColor,
                PersistentBorder = persistentBorder
            };
        }

        private void UpdateBuildStripCostsAndAffordability(SquadBattleSim sim, SquadFaction human)
        {
            SquadPlayerState p = sim != null ? sim.Player(human) : null;
            var tut = sim?.TerraNovaTutorial;
            bool step2Active = tut != null && tut.IsActive && tut.Step == TerraNovaTutorialStep.Step2_BuildMinersAndGather;
            bool step3Active = tut != null && tut.IsActive && tut.Step == TerraNovaTutorialStep.Step3_TrainSoldiers;
            bool hasBarracks = sim != null && HasBuildingId(sim, human, SquadCatalog.ExpBarracks);
            bool hasRefinery = sim != null && HasBuildingId(sim, human, SquadConquestCatalog.ExpMineRefinery);
            string stripHighlightId = _buildStripOpen && !string.IsNullOrEmpty(_activeHighlightKey)
                ? ResolveBuildStripTargetId(_activeHighlightKey, sim, human)
                : null;

            for (int i = 0; i < _buildStripOrder.Count; i++)
            {
                var card = _buildStripOrder[i];
                var def = SquadCatalog.Building(card.Id);
                int costMin = def != null ? def.CostMinerals : 0;
                int costMet = def != null ? def.CostMetals : 0;
                bool affordable = p == null || (p.Minerals >= costMin && p.Metals >= costMet);
                card.LastAffordable = affordable;

                if (card.CrystalTxt != null)
                {
                    card.CrystalTxt.text = costMin.ToString();
                    card.CrystalTxt.color = (p != null && p.Minerals < costMin) ? Crimson : Cyan;
                }
                if (card.MetalIcon != null) card.MetalIcon.gameObject.SetActive(costMet > 0);
                if (card.MetalTxt != null)
                {
                    card.MetalTxt.gameObject.SetActive(costMet > 0);
                    if (costMet > 0)
                    {
                        card.MetalTxt.text = costMet.ToString();
                        card.MetalTxt.color = (p != null && p.Metals < costMet) ? Crimson : new Color(0.86f, 0.90f, 0.96f);
                    }
                }

                float dim = affordable ? 1f : 0.48f;
                if (card.Bg != null)
                {
                    Color tint = affordable ? NeutralBtnTint : new Color(0.40f, 0.42f, 0.46f, 0.72f);
                    card.Bg.color = tint;
                }
                if (card.Icon != null)
                    card.Icon.color = new Color(1f, 1f, 1f, affordable ? 1f : 0.45f);
                if (card.CrystalIcon != null)
                    card.CrystalIcon.color = new Color(1f, 1f, 1f, affordable ? 1f : 0.55f);
                if (card.MetalIcon != null)
                    card.MetalIcon.color = new Color(1f, 1f, 1f, affordable ? 1f : 0.55f);
                if (card.NameTxt != null)
                    card.NameTxt.color = new Color(card.BaseAccent.r, card.BaseAccent.g, card.BaseAccent.b, dim);

                // Micro-badge contextual (1/2 na Refinaria no Passo 2; TREINO no Quartel quando ja construido no Passo 3)
                string badgeLabel = null;
                Color badgeColor = GoldBright;
                if (step2Active && card.Id == SquadConquestCatalog.ExpMineRefinery && !hasRefinery)
                {
                    badgeLabel = tut.MinersCompletedInStep >= 1 ? "2/2" : "1/2";
                    badgeColor = GoldBright;
                }
                else if (step3Active && card.Id == SquadCatalog.ExpBarracks && hasBarracks)
                {
                    badgeLabel = TrainHintBadgeText();
                    badgeColor = Emerald;
                }

                if (card.BadgeRoot != null)
                {
                    bool showBadge = !string.IsNullOrEmpty(badgeLabel);
                    card.BadgeRoot.SetActive(showBadge);
                    if (showBadge && card.BadgeTxt != null)
                    {
                        card.BadgeTxt.text = badgeLabel;
                        card.BadgeTxt.color = badgeColor;
                    }
                    if (showBadge && card.BadgeOutline != null)
                        card.BadgeOutline.effectColor = badgeColor;
                }

                if (card.Glow != null)
                {
                    bool hi = !string.IsNullOrEmpty(stripHighlightId) && card.Id == stripHighlightId;
                    card.Glow.enabled = hi;
                }
            }
        }

        public void Refresh(
            SquadBattleSim sim,
            SquadFaction human,
            bool heroFreeMoveEnabled,
            float dt)
        {
            Refresh(sim, human, heroFreeMoveEnabled, dt, sim != null && sim.Paused);
        }

        public void Refresh(
            SquadBattleSim sim,
            SquadFaction human,
            bool heroFreeMoveEnabled,
            float dt,
            bool matchPaused)
        {
            _lastSim = sim;
            _lastHuman = human;
            _lastHeroFreeMoveEnabled = heroFreeMoveEnabled;
            bool isPaused = matchPaused || MatchPaused || (sim != null && sim.Paused);

            RebuildUiIfLanguageChanged();
            if (_rootRt != null && _rootRt.rect.width > 100f && _rootRt.rect.height > 100f)
            {
                int relayCount = sim != null && sim.Relays != null ? sim.Relays.Count : 0;
                int heroCount = sim != null ? CountHumanHeroes(sim, human) : 3;
                if (Mathf.Abs(_rootRt.rect.width - _lastLayoutW) > 1f
                    || Mathf.Abs(_rootRt.rect.height - _lastLayoutH) > 1f
                    || relayCount != _lastRelayCount
                    || heroCount != _lastHeroCount)
                {
                    ApplyResponsiveLayout(_rootRt.rect.width, _rootRt.rect.height, sim, human);
                }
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

            // 1. Barra de HP da Base Inimiga (nunca exibe estado obsoleto se derrota sem base inimiga)
            var enemyBase = sim.GetEnemyMainBase(human);
            if (_enemyBarRoot != null)
            {
                bool showEnemy = enemyBase != null || (sim.IsOver && sim.Winner == human);
                _enemyBarRoot.gameObject.SetActive(showEnemy);
                if (enemyBase != null)
                {
                    float hp01 = Mathf.Clamp01(enemyBase.Hp01);
                    if (hp01 < _lastEnemyHp01 - 0.001f)
                    {
                        _enemyHitFlash = 0.45f;
                        _enemyGhostHoldTimer = GhostHoldSeconds;
                        if (_enemyHpGhost01 < _lastEnemyHp01)
                            _enemyHpGhost01 = _lastEnemyHp01;
                    }
                    else if (hp01 > _enemyHpGhost01)
                    {
                        _enemyHpGhost01 = hp01;
                    }
                    _lastEnemyHp01 = hp01;

                    if (!isPaused && dt > 0f)
                    {
                        _enemyHitFlash = Mathf.Max(0f, _enemyHitFlash - dt);
                        if (_enemyGhostHoldTimer > 0f)
                            _enemyGhostHoldTimer = Mathf.Max(0f, _enemyGhostHoldTimer - dt);
                        else if (_enemyHpGhost01 > hp01)
                            _enemyHpGhost01 = Mathf.Max(hp01, _enemyHpGhost01 - GhostDrainSpeed * dt);
                    }

                    if (_enemyHpGhostFill != null)
                        _enemyHpGhostFill.fillAmount = Mathf.Max(hp01, _enemyHpGhost01);
                    if (_enemyHpFill != null)
                    {
                        _enemyHpFill.fillAmount = hp01;
                        _enemyHpFill.color = Color.Lerp(Crimson, new Color(1f, 0.85f, 0.35f), _enemyHitFlash * 1.4f);
                    }
                    int pct = Mathf.RoundToInt(hp01 * 100f);
                    _enemyHpText.text = $"{Mathf.CeilToInt(enemyBase.Hp)} / {Mathf.CeilToInt(enemyBase.MaxHp)} ({pct}%)";
                    string baseName = LocPt(enemyBase.NamePt).ToUpperInvariant();
                    _enemyTitleText.text = FormatEnemyBaseTitle(baseName);
                }
                else if (sim.IsOver && sim.Winner == human)
                {
                    if (!isPaused && dt > 0f && _enemyHpGhost01 > 0f)
                        _enemyHpGhost01 = Mathf.Max(0f, _enemyHpGhost01 - GhostDrainSpeed * dt);
                    if (_enemyHpGhostFill != null) _enemyHpGhostFill.fillAmount = _enemyHpGhost01;
                    if (_enemyHpFill != null) _enemyHpFill.fillAmount = 0f;
                    _enemyHpText.text = LocOr7("tn.hud.destroyed", "DESTROYED!", "DESTRUÍDA!", "DESTRUÍDA!", "已摧毁！", "DÉTRUITE !", "ZERSTÖRT!", "مدمرة!");
                    _enemyTitleText.text = FormatEnemyBaseTitle(LocKey("modal.conquered", "CONQUISTADA", "CONQUERED"));
                }
            }

            // 2. Estado visual de [G] Guarda e [V] Movimento Livre do Heroi (WASD)
            if (_actionButtons.TryGetValue("guard", out var guardBtn))
            {
                guardBtn.Bg.color = HeroGuardActive ? ActiveEmeraldTint : guardBtn.BaseTint;
                guardBtn.Txt.color = HeroGuardActive ? Emerald : guardBtn.BaseTextColor;
                if (guardBtn.Icon != null)
                    guardBtn.Icon.color = HeroGuardActive ? Emerald : new Color(0.86f, 0.90f, 0.98f);
                if (guardBtn.Glow != null)
                    guardBtn.Glow.effectColor = HeroGuardActive ? Emerald : SlateDim;
            }
            if (_actionButtons.TryGetValue("free_move", out var freeBtn))
            {
                freeBtn.Bg.color = heroFreeMoveEnabled ? ActiveEmeraldTint : InactiveSlateTint;
                freeBtn.Txt.color = heroFreeMoveEnabled ? Emerald : TextMuted;
                freeBtn.Txt.text = BuildFreeMoveButtonText(heroFreeMoveEnabled);
                if (freeBtn.Icon != null)
                {
                    freeBtn.Icon.gameObject.SetActive(true);
                    var targetIcon = LoadCachedSprite(heroFreeMoveEnabled ? IconCheckPath : IconMovePath);
                    if (targetIcon != null && freeBtn.Icon.sprite != targetIcon)
                        freeBtn.Icon.sprite = targetIcon;
                    freeBtn.Icon.color = heroFreeMoveEnabled ? Emerald : new Color(0.58f, 0.64f, 0.74f, 0.88f);
                }
                if (freeBtn.Glow != null)
                    freeBtn.Glow.effectColor = heroFreeMoveEnabled ? Emerald : SlateDim;
            }

            // Atualiza custos e acessibilidade da faixa de construcao enquanto estiver aberta
            if (_buildStripOpen && _buildStrip != null && _buildStrip.gameObject.activeInHierarchy)
                UpdateBuildStripCostsAndAffordability(sim, human);

            // 3. Tutorial Interativo em 4 Passos (altura dinamica + pills numeradas/checadas + botao Continue + pause gate)
            float t = Time.unscaledTime;
            float pulse = 0.55f + 0.45f * Mathf.Sin(t * 6.5f);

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
                    if (_tutContinueBtn != null) _tutContinueBtn.SetActive(false);
                    _tutTitle.text = tut.StepTitle;
                    _tutBody.text = FormatAlignedTutorialInstruction(tut, lang);
                    _tutProgress.text = tut.StepProgressText;
                    _activeHighlightKey = tut.HighlightedActionKey;
                    LayoutTutorialCardHeight(force: false, skipVisible: true, continueVisible: false);

                    int stepNum = tut.StepNumber;
                    ApplyTutorialPillVisuals(stepNum, allDone: false, pulse: pulse);

                    int stepIdx = Mathf.Clamp(stepNum - 1, 0, 3);
                    if (ShouldSpeakRtsStep(stepIdx, lang))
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
                        if (!isPaused && dt > 0f)
                            _completionBannerTimer -= dt;

                        if (_completionBannerTimer <= 0f)
                        {
                            _completionBannerTimer = 0f;
                            _tutorialCard.gameObject.SetActive(false);
                            showReplayBtn = !sim.IsOver;
                        }
                        else
                        {
                            _tutorialCard.gameObject.SetActive(true);
                            _tutSkipBtn.SetActive(false);
                            if (_tutContinueBtn != null) _tutContinueBtn.SetActive(true);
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
                            LayoutTutorialCardHeight(force: false, skipVisible: false, continueVisible: true);
                            ApplyTutorialPillVisuals(4, allDone: true, pulse: pulse);

                            if (ShouldSpeakRtsStep(4, lang))
                                SpeakRtsStep(4, lang);
                        }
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

            // 4. Pulso visual + ponteiro dourado animado (PNG real) acima do botao alvo
            float borderDist = 1.6f + 1.4f * pulse;
            string effectiveDockKey = ResolveEffectiveDockHighlightKey();
            RectTransform activeBtnRt = null;
            foreach (var kv in _actionButtons)
            {
                var entry = kv.Value;
                bool hi = !string.IsNullOrEmpty(effectiveDockKey) && kv.Key == effectiveDockKey;
                if (entry.Glow != null)
                {
                    if (hi)
                    {
                        entry.Glow.enabled = true;
                        entry.Glow.effectColor = new Color(GoldBright.r, GoldBright.g, GoldBright.b, pulse);
                        entry.Glow.effectDistance = new Vector2(borderDist, -borderDist);
                    }
                    else if (entry.PersistentBorder)
                    {
                        entry.Glow.enabled = true;
                        entry.Glow.effectDistance = new Vector2(1.2f, -1.2f);
                    }
                    else
                    {
                        entry.Glow.enabled = false;
                    }
                }
                if (hi && entry.Btn != null)
                    activeBtnRt = entry.Btn.transform as RectTransform;
            }

            if (_buildStripOpen && !string.IsNullOrEmpty(_activeHighlightKey))
            {
                string stripTargetId = ResolveBuildStripTargetId(_activeHighlightKey, sim, human);
                if (!string.IsNullOrEmpty(stripTargetId) && _buildStripCards.TryGetValue(stripTargetId, out var hiCard) && hiCard.Glow != null)
                {
                    hiCard.Glow.enabled = true;
                    hiCard.Glow.effectColor = new Color(GoldBright.r, GoldBright.g, GoldBright.b, pulse);
                    hiCard.Glow.effectDistance = new Vector2(borderDist, -borderDist);
                }
            }

            UpdatePointerBeacon(t, pulse, activeBtnRt);
        }

        private void ApplyTutorialPillVisuals(int stepNum, bool allDone, float pulse)
        {
            for (int i = 0; i < 4; i++)
            {
                if (_tutDots[i] == null) continue;
                bool done = allDone || (i + 1 < stepNum);
                bool active = !allDone && (i + 1 == stepNum);
                if (done)
                {
                    _tutDots[i].color = new Color(0.118f, 0.196f, 0.141f, 0.96f);
                    if (_tutDotBorders[i] != null) _tutDotBorders[i].effectColor = Emerald;
                    if (_tutDotLabels[i] != null) _tutDotLabels[i].gameObject.SetActive(false);
                    if (_tutDotChecks[i] != null)
                    {
                        _tutDotChecks[i].gameObject.SetActive(true);
                        _tutDotChecks[i].color = Emerald;
                    }
                }
                else if (active)
                {
                    _tutDots[i].color = Color.Lerp(new Color(0.58f, 0.44f, 0.16f, 0.98f), GoldBright, 0.35f + 0.35f * pulse);
                    if (_tutDotBorders[i] != null)
                        _tutDotBorders[i].effectColor = Color.Lerp(Gold, GoldBright, pulse);
                    if (_tutDotLabels[i] != null)
                    {
                        _tutDotLabels[i].gameObject.SetActive(true);
                        _tutDotLabels[i].color = new Color(0.06f, 0.04f, 0.02f, 1f);
                    }
                    if (_tutDotChecks[i] != null) _tutDotChecks[i].gameObject.SetActive(false);
                }
                else
                {
                    _tutDots[i].color = new Color(0.055f, 0.047f, 0.035f, 0.95f);
                    if (_tutDotBorders[i] != null) _tutDotBorders[i].effectColor = SlateDim;
                    if (_tutDotLabels[i] != null)
                    {
                        _tutDotLabels[i].gameObject.SetActive(true);
                        _tutDotLabels[i].color = TextMuted;
                    }
                    if (_tutDotChecks[i] != null) _tutDotChecks[i].gameObject.SetActive(false);
                }
            }
        }

        private static string ResolveBuildStripTargetId(string highlightKey, SquadBattleSim sim, SquadFaction human)
        {
            switch (highlightKey)
            {
                case "base":
                    return SquadCatalog.ExpMain;
                case "miner":
                    if (sim != null)
                    {
                        if (!HasBuildingId(sim, human, SquadCatalog.ExpMain))
                            return SquadCatalog.ExpMain;
                        if (CountHumanWorkers(sim, human) == 0)
                            return SquadCatalog.ExpMain;
                        if (!HasBuildingId(sim, human, SquadConquestCatalog.ExpMineRefinery))
                            return SquadConquestCatalog.ExpMineRefinery;
                        return null;
                    }
                    return SquadConquestCatalog.ExpMineRefinery;
                case "soldier":
                    // Aponta para o Quartel apenas enquanto nao estiver construido; depois aponta de volta ao botao de treino.
                    if (sim != null && HasBuildingId(sim, human, SquadCatalog.ExpBarracks))
                        return null;
                    return SquadCatalog.ExpBarracks;
                case "tower":
                    return SquadCatalog.ExpTower;
                case "supply":
                    return SquadCatalog.ExpSupply;
                case "forge":
                    return SquadCatalog.ExpForge;
                default:
                    return null;
            }
        }

        private static bool HasBuildingId(SquadBattleSim sim, SquadFaction faction, string defId)
        {
            if (sim == null || string.IsNullOrEmpty(defId)) return false;
            var entities = sim.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (e != null && e.Alive && e.Faction == faction && e.IsBuilding && e.DefId == defId)
                    return true;
            }
            return false;
        }

        private static int CountHumanWorkers(SquadBattleSim sim, SquadFaction faction)
        {
            if (sim == null) return 0;
            int count = 0;
            var entities = sim.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (e != null && e.Alive && e.Faction == faction && e.IsWorker)
                    count++;
            }
            return count;
        }

        private static int CountHumanHeroes(SquadBattleSim sim, SquadFaction faction)
        {
            if (sim == null) return 0;
            int count = 0;
            var entities = sim.Entities;
            for (int i = 0; i < entities.Count; i++)
            {
                var e = entities[i];
                if (e != null && e.Faction == faction && e.IsHero && (e.Alive || e.HeroDead))
                    count++;
            }
            return Mathf.Min(count, SquadHudLayoutMetrics.MaxHeroCards);
        }

        private void LayoutTutorialCardHeight()
        {
            LayoutTutorialCardHeight(force: false, skipVisible: _lastTutorialSkipVisible, continueVisible: _lastTutorialContinueVisible);
        }

        private void LayoutTutorialCardHeight(bool force, bool skipVisible, bool continueVisible)
        {
            if (_tutorialCard == null || _tutBody == null || _tutProgress == null) return;

            float cardWidth = Mathf.Clamp(_lastTutWidth, 280f, 420f);
            float innerWidth = cardWidth - 32f;
            float titleWidth = skipVisible ? Mathf.Max(140f, innerWidth - 88f) : innerWidth;

            const float topPad = 11f;
            const float dividerGap = 8f;
            const float bodyToProgressGap = 8f;
            const float progressToBottomChromeGap = 10f;
            const float continueBtnH = 28f;
            const float continueToPillsGap = 8f;
            const float pillsHeight = 20f;
            const float bottomPad = 12f;

            if (_tutTitle != null)
                _tutTitle.rectTransform.sizeDelta = new Vector2(titleWidth, _tutTitle.rectTransform.sizeDelta.y);
            if (_tutBodyClipRt != null)
                _tutBodyClipRt.sizeDelta = new Vector2(innerWidth, _tutBodyClipRt.sizeDelta.y);
            else
                _tutBody.rectTransform.sizeDelta = new Vector2(innerWidth, _tutBody.rectTransform.sizeDelta.y);
            _tutProgress.rectTransform.sizeDelta = new Vector2(innerWidth, _tutProgress.rectTransform.sizeDelta.y);

            float titleH = _tutTitle != null ? Mathf.Max(24f, Mathf.Ceil(_tutTitle.preferredHeight)) : 24f;
            float progH = Mathf.Max(22f, Mathf.Ceil(_tutProgress.preferredHeight));
            float bottomChromeH = pillsHeight + bottomPad + (continueVisible ? (continueBtnH + continueToPillsGap) : 0f);
            float fixedChrome = topPad + titleH + dividerGap + bodyToProgressGap + progH + progressToBottomChromeGap + bottomChromeH;
            float maxBodyH = Mathf.Max(46f, _lastTutMaxH - fixedChrome);
            float bodyH = Mathf.Clamp(Mathf.Ceil(_tutBody.preferredHeight), 46f, maxBodyH);
            float targetH = Mathf.Clamp(fixedChrome + bodyH, 160f, Mathf.Max(160f, _lastTutMaxH));

            float currentBodyH = _tutBodyClipRt != null ? _tutBodyClipRt.sizeDelta.y : _tutBody.rectTransform.sizeDelta.y;
            bool layoutChanged = force
                || skipVisible != _lastTutorialSkipVisible
                || continueVisible != _lastTutorialContinueVisible
                || Mathf.Abs(_tutorialCard.sizeDelta.x - cardWidth) > 1f
                || Mathf.Abs(targetH - _lastTutorialHeight) > 1f
                || Mathf.Abs(currentBodyH - bodyH) > 1f
                || Mathf.Abs(_tutProgress.rectTransform.sizeDelta.y - progH) > 1f;

            if (!layoutChanged) return;

            _lastTutorialSkipVisible = skipVisible;
            _lastTutorialContinueVisible = continueVisible;
            _lastTutorialHeight = targetH;

            _tutorialCard.sizeDelta = new Vector2(cardWidth, targetH);
            UpdateGlassFramePpu(_tutorialCardFrame, cardWidth, targetH);

            if (_tutTitle != null)
            {
                _tutTitle.rectTransform.anchoredPosition = new Vector2(16f, -topPad);
                _tutTitle.rectTransform.sizeDelta = new Vector2(titleWidth, titleH);
            }

            var divider = _tutorialCard.Find("HeaderDivider") as RectTransform;
            if (divider != null)
                divider.anchoredPosition = new Vector2(0f, -(topPad + titleH + 3f));

            float bodyY = topPad + titleH + dividerGap;
            if (_tutBodyClipRt != null)
            {
                _tutBodyClipRt.anchoredPosition = new Vector2(16f, -bodyY);
                _tutBodyClipRt.sizeDelta = new Vector2(innerWidth, bodyH);
                _tutBody.rectTransform.anchorMin = Vector2.zero;
                _tutBody.rectTransform.anchorMax = Vector2.one;
                _tutBody.rectTransform.offsetMin = Vector2.zero;
                _tutBody.rectTransform.offsetMax = Vector2.zero;
            }
            else
            {
                _tutBody.rectTransform.anchoredPosition = new Vector2(16f, -bodyY);
                _tutBody.rectTransform.sizeDelta = new Vector2(innerWidth, bodyH);
            }

            float progY = bodyY + bodyH + bodyToProgressGap;
            _tutProgress.rectTransform.anchoredPosition = new Vector2(16f, -progY);
            _tutProgress.rectTransform.sizeDelta = new Vector2(innerWidth, progH);

            // Redistribui as 4 pills simetricamente pela largura interna atual
            const float pillGap = 8f;
            float pillW = Mathf.Max(40f, (innerWidth - pillGap * 3f) / 4f);
            for (int i = 0; i < 4; i++)
            {
                if (_tutDots[i] == null) continue;
                var prt = _tutDots[i].rectTransform;
                prt.anchoredPosition = new Vector2(16f + i * (pillW + pillGap), bottomPad);
                prt.sizeDelta = new Vector2(pillW, pillsHeight);
            }
            if (_tutContinueRt != null)
                _tutContinueRt.anchoredPosition = new Vector2(0f, bottomPad + pillsHeight + continueToPillsGap);
        }

        private static Image AddGlassPanelFrame(Transform parent, Color tint, float w, float h)
        {
            var frameSprite = LoadCachedSlicedSprite(FrameGlassPanelPath, GlassPanelBorder);
            if (frameSprite == null) return null;
            var go = new GameObject("CardFrame", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = frameSprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ComputeSlicePpu(w, h, GlassPanelBorder);
            img.color = tint;
            img.raycastTarget = false;
            return img;
        }

        private static void UpdateGlassFramePpu(Image frameImg, float w, float h)
        {
            if (frameImg == null) return;
            frameImg.pixelsPerUnitMultiplier = ComputeSlicePpu(w, h, GlassPanelBorder);
        }

        private static Image AddPngIcon(Transform parent, string name, string resourcePath, Vector2 topLeftPos, float size, Color? tint = null)
        {
            var sprite = LoadCachedSprite(resourcePath);
            if (sprite == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = topLeftPos;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint ?? Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private static Image AddPngIconCentered(Transform parent, string name, string resourcePath, float size, Color? tint = null)
        {
            var sprite = LoadCachedSprite(resourcePath);
            if (sprite == null) return null;
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(size, size);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = tint ?? Color.white;
            img.preserveAspect = true;
            img.raycastTarget = false;
            return img;
        }

        private bool ShouldSpeakRtsStep(int stepIdx, GameLanguage lang)
        {
            if (_hasSpokenRtsLang && _lastSpokenRtsStep == stepIdx && _lastSpokenRtsLang == lang)
                return false;
            if (_failedRtsStep == stepIdx && _failedRtsLang == lang && !string.IsNullOrEmpty(_failedRtsVoiceKey))
                return false;
            return true;
        }

        private void SpeakRtsStep(int stepIdx, GameLanguage lang)
        {
            var line = AnuAiGuideTutorialCatalog.GetCompanionLine(AnuAiCompanionTutorialId.TerraNovaRts, stepIdx, lang);
            string spokenLine = GetAlignedRtsVoiceLine(stepIdx, lang, line.SpokenLine);
            string expectedKey = $"{lang}:{stepIdx}:{line.AudioId}";
            var voiceSvc = VoiceLineService.EnsureGlobal();
            if (voiceSvc != null)
            {
                _lastSpokenRtsStep = stepIdx;
                _lastSpokenRtsLang = lang;
                _hasSpokenRtsLang = true;
                _lastRtsVoiceKey = expectedKey;
                _failedRtsVoiceKey = string.Empty;
                _failedRtsStep = -1;
                _startedRtsVoice = true;
                int reqGen = ++_rtsVoiceRequestGen;
                voiceSvc.PlayLine(
                    AnuAiGuideTutorialCatalog.GuideId,
                    spokenLine,
                    line.AudioId,
                    onComplete: (ok, err) =>
                    {
                        if (reqGen != _rtsVoiceRequestGen) return;
                        if (!ok && VoicePlaybackRules.ShouldResetLatchOnFailure(
                                _lastRtsVoiceKey,
                                expectedKey,
                                _rtsVoiceRequestGen,
                                reqGen,
                                VoicePlaybackRules.IsIntentionalCancelReason(err)))
                        {
                            _lastRtsVoiceKey = string.Empty;
                            _lastSpokenRtsStep = -1;
                            _hasSpokenRtsLang = false;
                            _startedRtsVoice = false;
                            _failedRtsVoiceKey = expectedKey;
                            _failedRtsStep = stepIdx;
                            _failedRtsLang = lang;
                        }
                    });
            }
        }

        private void StopAndResetRtsVoice()
        {
            _rtsVoiceRequestGen++;
            _lastSpokenRtsStep = -1;
            _hasSpokenRtsLang = false;
            _lastRtsVoiceKey = string.Empty;
            _failedRtsVoiceKey = string.Empty;
            _failedRtsStep = -1;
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

        private static Text MakeText(
            RectTransform parent,
            string name,
            string text,
            int size,
            TextAnchor align,
            Vector2 pos,
            Vector2 sz,
            Color color,
            FontStyle style,
            bool anchorRight = false,
            bool centered = false,
            bool useHeaderFont = false)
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
            t.font = useHeaderFont ? HeaderFont : UiFont;
            t.fontSize = size;
            t.alignment = align;
            t.color = color;
            t.fontStyle = style;
            t.text = text;
            t.raycastTarget = false;
            return t;
        }

        private static Button MakeSlicedButton(
            RectTransform parent,
            string name,
            string framePath,
            Vector4 fallbackBorder,
            Vector2 pos,
            Vector2 size,
            Color color,
            Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f); rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>();
            var sprite = LoadCachedSlicedSprite(framePath, fallbackBorder);
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = ComputeSlicePpu(size.x, size.y, fallbackBorder);
            }
            else
            {
                img.sprite = WhiteSprite;
            }
            img.color = color;
            var btn = go.GetComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btn;
        }
    }
}
