using System;
using System.Collections.Generic;
using System.Text;
using PlanetDiscover.Core;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    public sealed class SquadCommandButton
    {
        public string Label;
        public string Hotkey;
        public string Tooltip;
        public string CostText;
        public string IconKey;
        public Texture Icon;
        public bool Enabled = true;
        public bool Highlight;
        public float Cooldown01;
        public float CooldownRemaining;
        public float CooldownDuration;
        public Func<float> CooldownRemainingGetter;
        public bool SupportsAutocast;
        public bool AutocastEnabled;
        public Action OnClick;
        public Action OnRightClick;
    }

    public sealed class SquadHeroCardData
    {
        public int EntityId;
        public string Name;
        public int Level;
        public float Hp01, Mp01, Xp01;
        public bool Dead;
        public float ReviveSeconds;
        public bool Selected;
        public Texture Portrait;
        public bool HasLevelUp;
        public bool HasSkillUnlock;
        public int EquippedGearCount;
    }

    /// <summary>Helper uGUI para diferenciar clique esquerdo (pular camera) e direito (cancelar) na Fila Global.</summary>
    public sealed class SquadGlobalQueueClickRelay : MonoBehaviour, IPointerClickHandler
    {
        public Action OnLeftClick;
        public Action OnRightClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData == null) return;
            if (eventData.button == PointerEventData.InputButton.Right)
                OnRightClick?.Invoke();
            else if (eventData.button == PointerEventData.InputButton.Left)
                OnLeftClick?.Invoke();
        }
    }

    /// <summary>Helper uGUI para capturar clique direito (toggle de Autocast) nos botoes do Cartao de Comando.</summary>
    public sealed class SquadCommandRightClickRelay : MonoBehaviour, IPointerClickHandler
    {
        public Action OnRightClick;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData != null && eventData.button == PointerEventData.InputButton.Right)
                OnRightClick?.Invoke();
        }
    }

    /// <summary>
    /// HUD RTS nivel WC3 / StarCraft 2 em uGUI: barra superior responsiva com Cristais/Metal/Organico/Suprimento/Upkeep,
    /// telemetria +/min, aviso pulsante de pop-cap, botao persistente de Under-Attack [Space],
    /// botao [F4/Z] ou [Z] Exercito, badge de ociosos [.], 6 botoes de conquista com contagem dinamica,
    /// barra tatica com 2 Reles, [O] Orbital, [A] Atq-Mover, [B] Construir, 10 grupos [1..9, 0],
    /// Barra Global de Producao 9-slice, ate 5 retratos de campeoes com glow de level-up, minimapa,
    /// selecao com badges/retratos/MP/paginacao 25+, fila local com % e tooltip, cartao de comando 4x3 paginado
    /// com pills de custo/mana e Autocast (clique direito), tooltips ricos e modais rolaveis com arte real.
    /// Zero emojis ou glifos Unicode quebrados.
    /// </summary>
    public sealed class SquadHud : MonoBehaviour
    {
        public const string PcIconsRoot = "Textures/UI/PlanetaryConquest/Icons/";
        private const string PcRoot = "Textures/UI/PlanetaryConquest/";
        private const string CardSlotFramePath = PcRoot + "frame_conquest_card_slot";
        private const string BgWarRoomPath = PcRoot + "bg_conquest_war_room";
        private const string BgVictoryPath = PcRoot + "bg_conquest_victory";
        private const string BgDefeatPath = PcRoot + "bg_conquest_defeat";
        private const string FrameAnuPath = PcRoot + "frame_conquest_modal_anu";
        private const string FrameArchonPath = PcRoot + "frame_conquest_modal_archon";

        public static readonly Color ObsidianFill = new Color(0.03f, 0.03f, 0.04f, 0.94f);
        public static readonly Color PanelColor = ObsidianFill;
        public static readonly Color FrameColor = new Color(0.55f, 0.82f, 1f, 0.62f);
        public static readonly Color GoldText = new Color(1f, 0.86f, 0.5f);

        private const int MaxHeroCards = 5;
        private const int ControlGroupCount = 10; // 1..9, 0
        private const int MultiCardsPerPage = 24;
        private const float RightRailReserve = 448f;
        private const float TopBarBaseWidth = 1716f;
        private const float ConquestBarBaseWidth = 1140f;
        private const float DefaultTacticalBarBaseWidth = 1248f;
        private const float CompactLayoutBreakpoint = 1435f;
        private const float HeroCardBaseWidth = 236f;
        private const float HeroCardBaseHeight = 62f;
        private const float HeroCardStepY = 68f;
        private static readonly float[] GameSpeedSteps = { 1f, 1.5f, 2f };

        private const string RadioPlayIconPath = "Textures/UI/Radio/radio_icon_play";
        private const string RadioPauseIconPath = "Textures/UI/Radio/radio_icon_pause";
        private const string AudioTabIconPath = "Textures/UI/Tabs/tab_settings_audio_icon";

        private enum SelectionMode { None, Single, Multi }

        private static GameLanguage ActiveLang => LocalizationCatalog.ActiveLanguage;
        private static string LocOr7(string key, string en, string br, string pt, string ch, string fr, string al, string ar)
        {
            var lang = ActiveLang;
            if (!string.IsNullOrEmpty(key))
            {
                const string sentinel = "\u0001";
                string resolved = ConquestLocalization.Get(lang, key, sentinel, sentinel);
                if (!string.Equals(resolved, sentinel, StringComparison.Ordinal))
                    return resolved;
            }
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
        private static string LocFormat7(string key, string en, string br, string pt, string ch, string fr, string al, string ar, params object[] args)
        {
            string pattern = LocOr7(key, en, br, pt, ch, fr, al, ar);
            if (args == null || args.Length == 0)
                return pattern;
            try
            {
                return string.Format(pattern, args);
            }
            catch (FormatException)
            {
                return pattern;
            }
        }

        private static readonly string[] VictoryKeywords =
        {
            "VICTORY", "VITÓRIA", "VITORIA", "VICTOIRE", "SIEG", "胜利", "انتصار", "النصر"
        };
        private static readonly string[] DefeatKeywords =
        {
            "DEFEAT", "DERROTA", "DÉFAITE", "DEFAITE", "NIEDERLAGE", "失败", "هزيمة"
        };
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN, GameLanguage.BR, GameLanguage.PT, GameLanguage.CH, GameLanguage.FR, GameLanguage.AL, GameLanguage.AR
        };

        public RectTransform Root { get; private set; }
        public RectTransform MinimapRect { get; private set; }
        public RawImage MinimapImage { get; private set; }
        public Action<int, bool> OnHeroCardClicked;     // id, double
        public Action<int> OnSelectionCardClicked;     // id
        public Action<int> OnQueueSlotClicked;          // index
        public Action OnIdleWorkerClicked;
        public Action OnSelectArmyClicked;
        public Action OnQuickBuildClicked;
        public Action OnMenuClicked;
        public Action<int> OnOpenConquestModal; // 0=Upgrades, 1=Classes, 2=Monsters/Ships, 3=Archon, 4=TechTree, 5=Bestiary
        public Action OnOrbitalStrikeClicked;
        public Action OnAttackMoveClicked;
        public Action<int> OnControlGroupClicked; // 1..9, 0
        public Action<SquadGlobalQueueItem> OnGlobalQueueLeftClicked;
        public Action<SquadGlobalQueueItem> OnGlobalQueueRightClicked;
        public Action OnUnderAttackJumpClicked;
        public Action<float> OnSpeedChanged;            // 1f, 1.5f, 2f
        public Action OnPauseToggled;
        public Action<float> OnMusicVolumeChanged;      // [0..1]

        public float CurrentGameSpeed => _currentGameSpeed;
        public bool IsGamePaused => _isGamePaused;
        public Slider MusicVolumeSlider => _musicVolumeSlider;

        private Font _font;
        private GameLanguage _lastLang;
        private int _totalGroundClasses;
        private float _lastLayoutW = -1f, _lastLayoutH = -1f;
        private float _lastTacBottom = 132f;
        private float _lastTacBaseWidth = DefaultTacticalBarBaseWidth;
        private float _lastTopH = 46f;
        private float _lastHeroScale = 1f;
        private float _lastBotScale = 1f;
        private int _lastActiveHeroCount = -1;

        private RectTransform _topBar, _bottomBar, _miniFrame, _selectionPanel, _commandCard;
        private RectTransform _organicHoverRect, _upkeepPanel;
        private Text _minerals, _metals, _organic, _supply, _upkeepTxt, _clock, _idleWorkers, _armyText, _waveBadge, _menuTxt, _quickBuildTxt;
        private Text _mineralsRate, _metalsRate, _organicRate;
        private float _economyRefreshTimer;
        private SquadEconomySnapshot _lastEconSnap;
        private Image _upkeepBg, _idleBg, _armyBg;
        private Outline _armyOutline;
        private RawImage _upkeepIcon;
        private Button _speedBtn, _pauseBtn, _musicBtn;
        private Image _speedBg, _pauseBg, _musicBg;
        private Outline _speedOutline, _pauseOutline, _musicOutline;
        private Text _speedTxt, _pauseTxt, _musicBtnTxt;
        private RawImage _pauseIcon;
        private float _currentGameSpeed = 1f;
        private bool _isGamePaused;
        private RectTransform _musicPopup;
        private Slider _musicVolumeSlider;
        private Text _musicPopupTitleTxt, _musicPopupPctTxt;
        private SquadRtsAudioRouter _audioRouter;
        private bool _applyingMusicVolume;
        private RectTransform _popCapWarnChip;
        private Image _popCapWarnBg;
        private Outline _popCapWarnOutline;
        private Text _popCapWarnTxt;
        private RectTransform _underAttackChip;
        private Image _underAttackBg;
        private Outline _underAttackOutline;
        private Text _underAttackTxt;
        private int _lastUnderAttackCount;
        private RectTransform _conquestBar;
        private readonly List<Text> _conquestBarBtnTexts = new List<Text>();
        private RectTransform _tacticalBar;
        private readonly List<Image> _relayBg = new List<Image>();
        private readonly List<Outline> _relayOutline = new List<Outline>();
        private readonly List<Text> _relayTxt = new List<Text>();
        private int _lastVisibleRelayCount = 2;
        private Button _orbitalBtn;
        private Image _orbitalBg;
        private Text _orbitalTxt;
        private Button _attackMoveBtn;
        private Image _attackMoveBg;
        private Text _attackMoveTxt;
        private Button _quickBuildBtn;
        private readonly Image[] _groupBg = new Image[ControlGroupCount];
        private readonly Outline[] _groupOutline = new Outline[ControlGroupCount];
        private readonly Text[] _groupTxt = new Text[ControlGroupCount];
        private RectTransform _hazardBanner;
        private Text _hazardBannerTxt;
        private Image _hazardBannerBorder;
        private Outline _hazardBannerOutline;
        private readonly List<Image> _minimapRelayDots = new List<Image>();

        // Cached state for live language switch refresh
        private bool _hasWaveState;
        private bool _lastWaveActive;
        private int _lastWaveNum;
        private float _lastWaveSec;
        private string _lastWaveLane = "";
        private bool _hasResourcesState;
        private int _lastMinerals, _lastMetals, _lastOrganic, _lastSupplyUsed, _lastSupplyCap, _lastIdleWorkers, _lastArmyCount;
        private float _lastSeconds, _lastUpkeepMult = 1f;
        private string _lastUpkeepBandLabel = "";
        private bool _hasTacticalState;
        private SquadBattleSim _lastTacticalSim;
        private SquadFaction _lastTacticalHuman;
        private SquadSelection _lastTacticalSel;
        private bool _lastAtkMoveActive, _lastOrbitalArmed;
        private bool _showingNothing;

        // Barra Global de Producao (SC2-style, ScrollRect + indicador +N de overflow)
        private RectTransform _globalQueueBar;
        private Text _globalQueueTitleTxt;
        private Text _globalQueueEmptyTxt;
        private GameObject _globalQueueOverflowPill;
        private Text _globalQueueOverflowTxt;
        private ScrollRect _globalQueueScroll;
        private RectTransform _globalQueueContent;
        private readonly List<(GameObject go, RectTransform rt, Image fill, Text label, SquadGlobalQueueClickRelay relay)> _globalQueueRows =
            new List<(GameObject, RectTransform, Image, Text, SquadGlobalQueueClickRelay)>();
        private readonly List<SquadGlobalQueueItem> _globalQueueItems = new List<SquadGlobalQueueItem>();

        private readonly List<Text> _alerts = new List<Text>();
        private readonly List<float> _alertTimes = new List<float>();
        private Text _centerHint;
        private RectTransform _selBox;

        // Command Card 4x3 + Paginacao + Autocast + Cost Pill
        private readonly Image[] _cmdBg = new Image[12];
        private readonly Outline[] _cmdOutline = new Outline[12];
        private readonly RawImage[] _cmdIcon = new RawImage[12];
        private readonly RawImage[] _cmdAutocastIcon = new RawImage[12];
        private readonly Image[] _cmdAutocastDot = new Image[12];
        private readonly GameObject[] _cmdCostPill = new GameObject[12];
        private readonly Image[] _cmdCostBg = new Image[12];
        private readonly Text[] _cmdCostTxt = new Text[12];
        private readonly Text[] _cmdLabel = new Text[12];
        private readonly Text[] _cmdKey = new Text[12];
        private readonly Image[] _cmdCd = new Image[12];
        private readonly Text[] _cmdCdText = new Text[12];
        private readonly Button[] _cmdBtn = new Button[12];
        private readonly SquadCommandRightClickRelay[] _cmdRightRelay = new SquadCommandRightClickRelay[12];
        private RectTransform _cmdPageBar;
        private Button _cmdPrevBtn, _cmdNextBtn;
        private Text _cmdPrevTxt, _cmdNextTxt, _cmdPageTxt;
        private int _cmdPage;
        private int _lastCmdCount;
        private string _lastCmdSignature = "";
        private int _lastCmdSelVersion = -1;
        private SelectionMode _lastSelectionMode = SelectionMode.None;
        private string _lastSingleKey = "";
        private int _lastMultiHash;
        private List<SquadCommandButton> _commands = new List<SquadCommandButton>();
        private RectTransform _tooltip;
        private Text _tooltipText;
        private string _lastTooltipText;
        private float _lastTooltipRootW, _lastTooltipRootH, _lastTooltipBaseY;

        // Selecao
        private RectTransform _singlePanel, _multiPanel, _selBadgeRow;
        private RawImage _portrait;
        private Text _portraitInitials, _selName, _selStats, _selHpText;
        private string _selStatsFullText = "";
        private bool _selStatsTruncated;
        private Image _selHpFill, _selMpFill, _selXpFill;
        private sealed class BadgeChipWidgets
        {
            public GameObject Go;
            public RectTransform Rt;
            public Image Bg;
            public Outline Outline;
            public RawImage Icon;
            public RectTransform IconRt;
            public Text Label;
            public RectTransform LabelRt;
        }
        private readonly List<BadgeChipWidgets> _badgePool = new List<BadgeChipWidgets>();
        private bool _hasBadgeCache;
        private SquadAltitudeLayer _lastBadgeLayer;
        private SquadUnitTags _lastBadgeTags;
        private SquadAttackType _lastBadgeAtk;
        private SquadArmorType _lastBadgeArm;
        private GameLanguage _lastBadgeLang;
        private readonly List<(Button btn, Image hp, Image mp, RawImage portrait, Text label, RectTransform labelRt, Image bg, Outline outline)> _multiCards =
            new List<(Button, Image, Image, RawImage, Text, RectTransform, Image, Outline)>();
        private readonly List<(int id, string label, float hp01, bool active)> _multiAllItems =
            new List<(int, string, float, bool)>();
        private Text _multiSummaryTxt;
        private Button _multiPrevBtn, _multiNextBtn;
        private Text _multiPageTxt;
        private int _multiPage;
        private readonly List<(Button btn, Image fill, Text label)> _queueSlots = new List<(Button, Image, Text)>();
        private readonly string[] _queueTooltips = new string[5];
        private readonly List<int> _multiIds = new List<int>();

        // Ate 5 campeoes com retratos RawImage e glow/badge de level-up
        private readonly List<(Button btn, RawImage portrait, Text initials, Text name, Image hp, Image mp, Image xp, Text level, Image frame, Outline outline, GameObject badgeGo, Text badgeTxt)> _heroCards =
            new List<(Button, RawImage, Text, Text, Image, Image, Image, Text, Image, Outline, GameObject, Text)>();
        private readonly List<int> _heroIds = new List<int>();
        private readonly Dictionary<int, int> _lastHeroLevels = new Dictionary<int, int>();
        private readonly Dictionary<int, float> _heroLevelUpGlowUntil = new Dictionary<int, float>();
        private readonly bool[] _heroCardGlowRequested = new bool[MaxHeroCards];
        private float _lastHeroClick;
        private int _lastHeroClickId;

        // Barras de vida
        private RectTransform _barsRoot;
        private readonly List<(RectTransform rt, Image fill, Image bg)> _barPool = new List<(RectTransform, Image, Image)>();
        private int _barsUsed;

        // Modais com arte/moldura real + corpo rolavel
        private RectTransform _modal;
        private RawImage _modalBgArt;
        private Image _modalFrameOverlay;
        private Text _modalTitle, _modalBody;
        private ScrollRect _modalBodyScroll;
        private RectTransform _modalButtons;

        // Cache de Transforms para IsPointerOverHud (zero alloc / zero Find por frame)
        private readonly List<RectTransform> _hudHitRects = new List<RectTransform>(18);
        private RectTransform _cachedTnDockRt, _cachedTnBuildStripRt, _cachedTnTutorialCardRt;
        private TerraNovaRtsHudOverlay _cachedTnOverlay;
        private float _tnLookupCooldown;

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture> CommandIconCache = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture> EntityPortraitCache = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> FrameSpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);

        public static SquadHud Create(Transform parent)
        {
            var go = new GameObject("SquadHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            var hud = go.AddComponent<SquadHud>();
            hud.Build();
            return hud;
        }

        // ── Construcao da UI ─────────────────────────────────────────

        private void Build()
        {
            _lastLang = ActiveLang;
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            Root = (RectTransform)transform;
            _barsRoot = NewRect("HealthBars", Root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Barra superior responsiva (base 1716px, escala suavemente em <1435px e 4:3)
            _topBar = Panel("TopBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(TopBarBaseWidth, 46f), new Vector2(0.5f, 1f));
            _topBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.45f, 0.78f, 1f, 0.45f);
            AddHudIcon(_topBar, "IconCrystal", PcIconsRoot + "icon_pc_crystal", new Vector2(12f, -12f), 22f);
            _minerals = Label(_topBar, "Minerals", "0", 16, TextAnchor.MiddleLeft, new Vector2(38f, -2f), new Vector2(102f, 24f), new Color(0.55f, 0.95f, 1f));
            _mineralsRate = Label(_topBar, "MineralsRate", "+0/m", 10, TextAnchor.MiddleLeft, new Vector2(38f, -25f), new Vector2(102f, 16f), new Color(0.42f, 0.86f, 0.96f));
            AddHudIcon(_topBar, "IconMetal", PcIconsRoot + "icon_pc_metal", new Vector2(144f, -12f), 22f);
            _metals = Label(_topBar, "Metals", "0", 16, TextAnchor.MiddleLeft, new Vector2(170f, -2f), new Vector2(92f, 24f), new Color(1f, 0.7f, 0.35f));
            _metalsRate = Label(_topBar, "MetalsRate", "+0/m", 10, TextAnchor.MiddleLeft, new Vector2(170f, -25f), new Vector2(92f, 16f), new Color(0.95f, 0.68f, 0.32f));
            _organicHoverRect = NewRect("OrganicHoverZone", _topBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(264f, -44f), new Vector2(388f, -2f));
            AddHudIcon(_topBar, "IconOrganic", PcIconsRoot + "icon_pc_organic", new Vector2(266f, -12f), 22f);
            _organic = Label(_topBar, "Organic", "0", 16, TextAnchor.MiddleLeft, new Vector2(292f, -2f), new Vector2(94f, 24f), new Color(0.45f, 0.98f, 0.65f));
            _organicRate = Label(_topBar, "OrganicRate", "+0/m", 10, TextAnchor.MiddleLeft, new Vector2(292f, -25f), new Vector2(94f, 16f), new Color(0.36f, 0.90f, 0.56f));
            _organicRate.resizeTextForBestFit = true; _organicRate.resizeTextMinSize = 8; _organicRate.resizeTextMaxSize = 10;
            AddHudIcon(_topBar, "IconSupply", PcIconsRoot + "icon_pc_supply", new Vector2(390f, -12f), 22f);
            _supply = Label(_topBar, "Supply", "0/0", 17, TextAnchor.MiddleLeft, new Vector2(416f, 0f), new Vector2(88f, 44f), Color.white);

            // Badge Upkeep (WC3 0-50 = 100%, 51-80 = 70%, 81+ = 40%) - obsidiana + borda luminosa
            var upPanel = Panel("UpkeepBadge", _topBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(508f, -7f), new Vector2(170f, 32f), new Vector2(0f, 1f));
            _upkeepPanel = upPanel;
            _upkeepBg = upPanel.GetComponent<Image>();
            _upkeepBg.color = ObsidianFill;
            upPanel.gameObject.AddComponent<Outline>().effectColor = new Color(0.32f, 0.92f, 0.56f, 0.85f);
            _upkeepIcon = AddHudIcon(upPanel, "IconUpkeep", PcIconsRoot + "icon_pc_upkeep_none", new Vector2(6f, -6f), 20f);
            _upkeepTxt = Label(upPanel, "UpkeepTxt", "100% " + UpkeepBandLoc(0), 11, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(138f, 32f), new Color(0.55f, 1f, 0.72f));
            _upkeepTxt.resizeTextForBestFit = true; _upkeepTxt.resizeTextMinSize = 9; _upkeepTxt.resizeTextMaxSize = 12;

            _clock = Label(_topBar, "Clock", "00:00:00", 15, TextAnchor.MiddleCenter, new Vector2(682f, 0f), new Vector2(90f, 44f), GoldText);
            _clock.fontStyle = FontStyle.Bold;
            _clock.resizeTextForBestFit = true; _clock.resizeTextMinSize = 11; _clock.resizeTextMaxSize = 15;
            AddHudIcon(_topBar, "IconWave", PcIconsRoot + "icon_pc_wave", new Vector2(776f, -13f), 20f);
            _waveBadge = Label(_topBar, "WaveBadge", "", 13, TextAnchor.MiddleLeft, new Vector2(800f, 0f), new Vector2(196f, 44f), new Color(0.65f, 1f, 0.85f));
            _waveBadge.resizeTextForBestFit = true; _waveBadge.resizeTextMinSize = 10; _waveBadge.resizeTextMaxSize = 13;

            var idleBtn = MakeButton(_topBar, "IdleWorkers", new Vector2(1002f, -4f), new Vector2(150f, 38f), () => OnIdleWorkerClicked?.Invoke());
            _idleBg = idleBtn.GetComponent<Image>();
            AddHudIcon((RectTransform)idleBtn.transform, "IconWorker", PcIconsRoot + "icon_pc_worker", new Vector2(6f, -9f), 20f);
            _idleWorkers = Label((RectTransform)idleBtn.transform, "Txt", IdleWorkersText(0), 13, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(120f, 38f), Color.white);
            _idleWorkers.resizeTextForBestFit = true; _idleWorkers.resizeTextMinSize = 10; _idleWorkers.resizeTextMaxSize = 13;

            var armyBtn = MakeButton(_topBar, "SelectArmy", new Vector2(1158f, -4f), new Vector2(178f, 38f), () => OnSelectArmyClicked?.Invoke());
            _armyBg = armyBtn.GetComponent<Image>();
            _armyBg.color = ObsidianFill;
            _armyOutline = armyBtn.GetComponent<Outline>();
            if (_armyOutline != null) _armyOutline.effectColor = new Color(0.40f, 0.86f, 1f, 0.72f);
            AddHudIcon((RectTransform)armyBtn.transform, "IconArmy", PcIconsRoot + "icon_pc_army", new Vector2(6f, -9f), 20f);
            _armyText = Label((RectTransform)armyBtn.transform, "Txt", ArmyCountText(0), 13, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(148f, 38f), new Color(0.84f, 0.96f, 1f));
            _armyText.resizeTextForBestFit = true; _armyText.resizeTextMinSize = 10; _armyText.resizeTextMaxSize = 13;

            // Velocidade RTS (1x / 1.5x / 2x) - ASCII nitido, zero emoji
            _speedBtn = MakeButton(_topBar, "SpeedToggle", new Vector2(1342f, -4f), new Vector2(62f, 38f), CycleGameSpeed);
            _speedBg = _speedBtn.GetComponent<Image>();
            _speedBg.color = ObsidianFill;
            _speedOutline = _speedBtn.GetComponent<Outline>();
            if (_speedOutline != null) _speedOutline.effectColor = new Color(0.45f, 0.86f, 1f, 0.78f);
            _speedTxt = Label((RectTransform)_speedBtn.transform, "Txt", "1x", 13, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(62f, 38f), new Color(0.76f, 0.95f, 1f));
            _speedTxt.fontStyle = FontStyle.Bold;

            // Botao Pausar/Retomar com icone PNG real + ASCII "II" / ">"
            _pauseBtn = MakeButton(_topBar, "PauseToggle", new Vector2(1410f, -4f), new Vector2(70f, 38f), TogglePauseFromHud);
            _pauseBg = _pauseBtn.GetComponent<Image>();
            _pauseBg.color = ObsidianFill;
            _pauseOutline = _pauseBtn.GetComponent<Outline>();
            if (_pauseOutline != null) _pauseOutline.effectColor = new Color(0.95f, 0.80f, 0.42f, 0.75f);
            _pauseIcon = AddHudIcon((RectTransform)_pauseBtn.transform, "IconPause", RadioPauseIconPath, new Vector2(8f, -11f), 16f);
            _pauseTxt = Label((RectTransform)_pauseBtn.transform, "Txt", "II", 13, TextAnchor.MiddleCenter,
                new Vector2(_pauseIcon != null && _pauseIcon.enabled ? 24f : 0f, 0f),
                new Vector2(_pauseIcon != null && _pauseIcon.enabled ? 40f : 70f, 38f), GoldText);
            _pauseTxt.fontStyle = FontStyle.Bold;

            // Botao compacto de Volume de Musica (abre slider popup sincronizado com GameSettingsManager + SquadRtsAudioRouter)
            _musicBtn = MakeButton(_topBar, "MusicVolBtn", new Vector2(1486f, -4f), new Vector2(68f, 38f), ToggleMusicVolumePopup);
            _musicBg = _musicBtn.GetComponent<Image>();
            _musicBg.color = ObsidianFill;
            _musicOutline = _musicBtn.GetComponent<Outline>();
            if (_musicOutline != null) _musicOutline.effectColor = new Color(0.45f, 0.82f, 1f, 0.65f);
            var musIcon = AddHudIcon((RectTransform)_musicBtn.transform, "IconMusic", AudioTabIconPath, new Vector2(6f, -11f), 16f);
            int initMusPct = Mathf.RoundToInt(Mathf.Clamp01(GameSettingsManager.MusicVolume) * 100f);
            _musicBtnTxt = Label((RectTransform)_musicBtn.transform, "Txt", initMusPct + "%", 11, TextAnchor.MiddleCenter,
                new Vector2(musIcon != null && musIcon.enabled ? 23f : 0f, 0f),
                new Vector2(musIcon != null && musIcon.enabled ? 41f : 68f, 38f), new Color(0.76f, 0.94f, 1f));
            _musicBtnTxt.fontStyle = FontStyle.Bold;
            _musicBtnTxt.resizeTextForBestFit = true; _musicBtnTxt.resizeTextMinSize = 9; _musicBtnTxt.resizeTextMaxSize = 11;

            var menuBtn = MakeButton(_topBar, "Menu", new Vector2(1560f, -4f), new Vector2(144f, 38f), () => OnMenuClicked?.Invoke());
            AddCardSlotFrame(menuBtn.transform, 0.55f);
            _menuTxt = Label((RectTransform)menuBtn.transform, "Txt", MenuButtonLabel(), 13, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(144f, 38f), GoldText);
            _menuTxt.resizeTextForBestFit = true; _menuTxt.resizeTextMinSize = 10; _menuTxt.resizeTextMaxSize = 13;

            // Faixa tatica de Conquista Planetaria (contagem dinamica de classes, 6 abas incl. Bestiario)
            _totalGroundClasses = ComputeDynamicGroundClassCount();
            _conquestBar = Panel("ConquestBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-94f, -54f), new Vector2(ConquestBarBaseWidth, 38f), new Vector2(0.5f, 1f));
            _conquestBar.GetComponent<Image>().color = ObsidianFill;
            _conquestBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.45f, 0.78f, 1f, 0.42f);
            _conquestBarBtnTexts.Add(AddConquestBarBtn(_conquestBar, "BtnUpgrades", 8f, 178f, PcIconsRoot + "icon_pc_upgrade", ConquestBarLabel(0, _totalGroundClasses), GoldText, () => OnOpenConquestModal?.Invoke(0)));
            _conquestBarBtnTexts.Add(AddConquestBarBtn(_conquestBar, "BtnClasses", 192f, 194f, PcIconsRoot + "icon_pc_army", ConquestBarLabel(1, _totalGroundClasses), new Color(0.55f, 0.95f, 1f), () => OnOpenConquestModal?.Invoke(1)));
            _conquestBarBtnTexts.Add(AddConquestBarBtn(_conquestBar, "BtnMonShips", 392f, 210f, PcIconsRoot + "icon_pc_air_unit", ConquestBarLabel(2, _totalGroundClasses), new Color(0.52f, 1f, 0.72f), () => OnOpenConquestModal?.Invoke(2)));
            _conquestBarBtnTexts.Add(AddConquestBarBtn(_conquestBar, "BtnTechTree", 608f, 178f, PcIconsRoot + "icon_pc_tech_tree", ConquestBarLabel(3, _totalGroundClasses), new Color(0.60f, 0.96f, 0.86f), () => OnOpenConquestModal?.Invoke(4)));
            _conquestBarBtnTexts.Add(AddConquestBarBtn(_conquestBar, "BtnArchon", 792f, 192f, PcIconsRoot + "icon_pc_archon_gate", ConquestBarLabel(4, _totalGroundClasses), new Color(1f, 0.56f, 0.74f), () => OnOpenConquestModal?.Invoke(3)));
            _conquestBarBtnTexts.Add(AddConquestBarBtn(_conquestBar, "BtnBestiary", 990f, 142f, PcIconsRoot + "icon_pc_warning", ConquestBarLabel(5, _totalGroundClasses), new Color(1f, 0.82f, 0.45f), () => OnOpenConquestModal?.Invoke(5)));

            // Barra Tatica RTS: Reles dinamicos (suporta 3+) + Orbital [O] + Atq-Mover [A] + Construir [B] + 10 Grupos [1..9, 0]
            _tacticalBar = Panel("TacticalBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-94f, -96f), new Vector2(DefaultTacticalBarBaseWidth, 36f), new Vector2(0.5f, 1f));
            _tacticalBar.GetComponent<Image>().color = ObsidianFill;
            _tacticalBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.45f, 0.78f, 1f, 0.42f);
            EnsureRelayChipCount(2);
            _orbitalBtn = MakeButton(_tacticalBar, "BtnOrbitalStrike", new Vector2(284f, -4f), new Vector2(172f, 28f), () => OnOrbitalStrikeClicked?.Invoke());
            _orbitalBg = _orbitalBtn.GetComponent<Image>();
            AddHudIcon((RectTransform)_orbitalBtn.transform, "IconOrbital", PcIconsRoot + "icon_pc_orbital", new Vector2(5f, -5f), 18f);
            _orbitalTxt = Label((RectTransform)_orbitalBtn.transform, "Txt", "[O] " + OrbitalWord(), 11, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(146f, 28f), new Color(0.45f, 0.96f, 1f));
            _orbitalTxt.resizeTextForBestFit = true; _orbitalTxt.resizeTextMinSize = 10; _orbitalTxt.resizeTextMaxSize = 11;

            _attackMoveBtn = MakeButton(_tacticalBar, "BtnAttackMove", new Vector2(462f, -4f), new Vector2(134f, 28f), () => OnAttackMoveClicked?.Invoke());
            _attackMoveBg = _attackMoveBtn.GetComponent<Image>();
            AddHudIcon((RectTransform)_attackMoveBtn.transform, "IconAtkMove", PcIconsRoot + "icon_pc_attack_move", new Vector2(5f, -5f), 18f);
            _attackMoveTxt = Label((RectTransform)_attackMoveBtn.transform, "Txt", AttackMoveBtnLabel(false), 11, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(110f, 28f), new Color(1f, 0.72f, 0.45f));
            _attackMoveTxt.resizeTextForBestFit = true; _attackMoveTxt.resizeTextMinSize = 10; _attackMoveTxt.resizeTextMaxSize = 11;

            _quickBuildBtn = MakeButton(_tacticalBar, "BtnQuickBuild", new Vector2(602f, -4f), new Vector2(136f, 28f), () => OnQuickBuildClicked?.Invoke());
            _quickBuildBtn.GetComponent<Image>().color = ObsidianFill;
            var qbOutline = _quickBuildBtn.GetComponent<Outline>();
            if (qbOutline != null) qbOutline.effectColor = new Color(0.42f, 0.95f, 0.60f, 0.72f);
            AddHudIcon((RectTransform)_quickBuildBtn.transform, "IconBuild", PcIconsRoot + "icon_pc_build", new Vector2(5f, -5f), 18f);
            _quickBuildTxt = Label((RectTransform)_quickBuildBtn.transform, "Txt", "[B] " + QuickBuildWord(), 11, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(112f, 28f), new Color(0.66f, 1f, 0.76f));
            _quickBuildTxt.resizeTextForBestFit = true; _quickBuildTxt.resizeTextMinSize = 10; _quickBuildTxt.resizeTextMaxSize = 11;

            for (int gi = 0; gi < ControlGroupCount; gi++)
            {
                int groupNum = gi < 9 ? gi + 1 : 0;
                var gb = MakeButton(_tacticalBar, "GroupChip" + groupNum, new Vector2(744f + gi * 50f, -4f), new Vector2(46f, 28f), () => OnControlGroupClicked?.Invoke(groupNum));
                _groupBg[gi] = gb.GetComponent<Image>();
                _groupOutline[gi] = gb.GetComponent<Outline>();
                _groupTxt[gi] = Label((RectTransform)gb.transform, "Txt", $"{groupNum}:0", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(46f, 28f), new Color(0.76f, 0.86f, 0.96f));
            }
            LayoutTacticalBar(2);

            // Popup compacto de volume de musica (aberto pelo botao MusicVolBtn no TopBar)
            BuildMusicVolumePopup();

            // Chips de status no canto direito livre (y=-54..-126, rigorosamente ACIMA do TerraNovaTutorialCard em -138px!)
            var uaBtn = MakeButton(Root, "UnderAttackChip", Vector2.zero, new Vector2(208f, 32f), () => OnUnderAttackJumpClicked?.Invoke());
            _underAttackChip = (RectTransform)uaBtn.transform;
            _underAttackChip.anchorMin = _underAttackChip.anchorMax = new Vector2(1f, 1f);
            _underAttackChip.pivot = new Vector2(1f, 1f);
            _underAttackChip.anchoredPosition = new Vector2(-16f, -54f);
            _underAttackBg = uaBtn.GetComponent<Image>();
            _underAttackBg.color = ObsidianFill;
            _underAttackOutline = uaBtn.GetComponent<Outline>();
            if (_underAttackOutline != null) _underAttackOutline.effectColor = new Color(1f, 0.30f, 0.34f, 0.95f);
            AddHudIcon(_underAttackChip, "IconWarn", PcIconsRoot + "icon_pc_warning", new Vector2(7f, -7f), 18f);
            _underAttackTxt = Label(_underAttackChip, "Txt", UnderAttackChipText(0), 11, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(176f, 32f), new Color(1f, 0.62f, 0.62f));
            _underAttackTxt.fontStyle = FontStyle.Bold;
            _underAttackTxt.resizeTextForBestFit = true; _underAttackTxt.resizeTextMinSize = 10; _underAttackTxt.resizeTextMaxSize = 11;
            _underAttackChip.gameObject.SetActive(false);

            _popCapWarnChip = Panel("PopCapWarnChip", Root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-232f, -54f), new Vector2(204f, 32f), new Vector2(1f, 1f));
            _popCapWarnBg = _popCapWarnChip.GetComponent<Image>();
            _popCapWarnBg.color = ObsidianFill;
            _popCapWarnOutline = _popCapWarnChip.gameObject.AddComponent<Outline>();
            _popCapWarnOutline.effectColor = new Color(1f, 0.62f, 0.22f, 0.95f);
            AddHudIcon(_popCapWarnChip, "IconSupplyWarn", PcIconsRoot + "icon_pc_supply", new Vector2(7f, -7f), 18f);
            _popCapWarnTxt = Label(_popCapWarnChip, "Txt", SupplyFullText(), 11, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(172f, 32f), new Color(1f, 0.78f, 0.42f));
            _popCapWarnTxt.fontStyle = FontStyle.Bold;
            _popCapWarnTxt.resizeTextForBestFit = true; _popCapWarnTxt.resizeTextMinSize = 10; _popCapWarnTxt.resizeTextMaxSize = 11;
            _popCapWarnChip.gameObject.SetActive(false);

            // Banner de alerta de Perigo de Bioma (abaixo de TerraNovaEnemyBaseBar em -138..-178)
            _hazardBanner = Panel("BiomeHazardBanner", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-94f, -184f), new Vector2(640f, 34f), new Vector2(0.5f, 1f));
            _hazardBannerBorder = _hazardBanner.GetComponent<Image>();
            _hazardBannerBorder.color = new Color(0.14f, 0.04f, 0.03f, 0.95f);
            _hazardBannerOutline = _hazardBanner.gameObject.AddComponent<Outline>();
            _hazardBannerOutline.effectColor = new Color(1f, 0.48f, 0.18f, 0.95f);
            AddHudIcon(_hazardBanner, "IconWarn", PcIconsRoot + "icon_pc_warning", new Vector2(10f, -6f), 22f);
            _hazardBannerTxt = Label(_hazardBanner, "Txt", "", 15, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(604f, 34f), new Color(1f, 0.86f, 0.56f));
            _hazardBanner.gameObject.SetActive(false);

            // Alertas (abaixo do BiomeHazardBanner e fora do rail do tutorial)
            for (int i = 0; i < 5; i++)
            {
                var t = Label(Root, "Alert" + i, "", 20, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1040f, 30f), GoldText);
                var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(-94f, -224f - i * 29f);
                t.resizeTextForBestFit = true; t.resizeTextMinSize = 11; t.resizeTextMaxSize = 20;
                t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                _alerts.Add(t); _alertTimes.Add(-99f);
            }
            _centerHint = Label(Root, "CenterHint", "", 20, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(960f, 34f), new Color(0.7f, 1f, 0.8f));
            { var rt = _centerHint.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(-40f, 362f); }
            _centerHint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

            // Painel inferior com arte AAA gerada (`bg_conquest_hud_bar`)
            _bottomBar = Panel("BottomBar", Root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 248f), new Vector2(0.5f, 0f));
            _bottomBar.offsetMin = new Vector2(0f, 0f); _bottomBar.offsetMax = new Vector2(0f, 248f);
            var hudBarTex = LoadTextureCached(PcRoot + "bg_conquest_hud_bar");
            if (hudBarTex != null)
            {
                var bgRaw = new GameObject("AaaDockBg", typeof(RectTransform), typeof(RawImage));
                bgRaw.transform.SetParent(_bottomBar, false);
                var brt = (RectTransform)bgRaw.transform;
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
                var ri = bgRaw.GetComponent<RawImage>();
                ri.texture = hudBarTex;
                ri.color = new Color(1f, 1f, 1f, 0.42f);
                ri.raycastTarget = false;
            }

            // Minimapa
            _miniFrame = Panel("MinimapFrame", _bottomBar, Vector2.zero, Vector2.zero, new Vector2(12f, 12f), new Vector2(224f, 224f), Vector2.zero);
            _miniFrame.GetComponent<Image>().color = FrameColor;
            var mini = new GameObject("Minimap", typeof(RectTransform), typeof(RawImage));
            mini.transform.SetParent(_miniFrame, false);
            MinimapRect = (RectTransform)mini.transform;
            MinimapRect.anchorMin = Vector2.zero; MinimapRect.anchorMax = Vector2.one; MinimapRect.offsetMin = new Vector2(3f, 3f); MinimapRect.offsetMax = new Vector2(-3f, -3f);
            MinimapImage = mini.GetComponent<RawImage>();

            // Selecao (centro) com faixa de badges Camada / Tags / Spell / Divine
            _selectionPanel = Panel("SelectionPanel", _bottomBar, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 12f), new Vector2(760f, 224f), new Vector2(0.5f, 0f));
            _selectionPanel.GetComponent<Image>().color = ObsidianFill;
            AddCardSlotFrame(_selectionPanel, 0.42f);
            _singlePanel = NewRect("Single", _selectionPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var portraitFrame = Panel("PortraitFrame", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(150f, 150f), new Vector2(0f, 1f));
            portraitFrame.GetComponent<Image>().color = FrameColor;
            var p = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            p.transform.SetParent(portraitFrame, false);
            var prt = (RectTransform)p.transform; prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(3, 3); prt.offsetMax = new Vector2(-3, -3);
            _portrait = p.GetComponent<RawImage>(); _portrait.color = new Color(0f, 0f, 0f);
            _portraitInitials = Label(portraitFrame, "Initials", "", 52, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(150f, 150f), new Color(1f, 1f, 1f, 0.85f));
            AddCardSlotFrame(portraitFrame, 0.65f);

            _selName = Label(_singlePanel, "Name", "", 21, TextAnchor.MiddleLeft, new Vector2(180f, -10f), new Vector2(560f, 28f), GoldText);
            _selName.resizeTextForBestFit = true;
            _selName.resizeTextMinSize = 13;
            _selName.resizeTextMaxSize = 21;
            _selHpText = Label(_singlePanel, "HpText", "", 14, TextAnchor.UpperLeft, new Vector2(180f, -38f), new Vector2(560f, 20f), Color.white);
            _selHpFill = Bar(_singlePanel, "Hp", new Vector2(180f, -60f), new Vector2(360f, 11f), new Color(0.3f, 0.95f, 0.4f));
            _selMpFill = Bar(_singlePanel, "Mp", new Vector2(180f, -74f), new Vector2(360f, 7f), new Color(0.35f, 0.6f, 1f));
            _selXpFill = Bar(_singlePanel, "Xp", new Vector2(180f, -84f), new Vector2(360f, 5f), new Color(0.75f, 0.5f, 1f));

            // Faixa de badges (Camada SOLO/AEREA/COSMICA, Tags SC2, Spell/Divine) com RectMask2D contra overflow horizontal
            _selBadgeRow = NewRect("SelectionBadges", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(180f, -116f), new Vector2(742f, -92f));
            _selBadgeRow.gameObject.AddComponent<RectMask2D>();
            var hlg = _selBadgeRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 3f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            // Resumo compacto de 2 linhas com detalhe completo via hover (_tooltip)
            _selStats = Label(_singlePanel, "Stats", "", 13, TextAnchor.UpperLeft, new Vector2(180f, -120f), new Vector2(560f, 40f), new Color(0.85f, 0.9f, 1f));
            _selStats.lineSpacing = 0.96f;
            _selStats.resizeTextForBestFit = true;
            _selStats.resizeTextMinSize = 10;
            _selStats.resizeTextMaxSize = 13;
            _selStats.verticalOverflow = VerticalWrapMode.Truncate;
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var b = MakeButton(_singlePanel, "Queue" + i, new Vector2(180f + i * 74f, -164f), new Vector2(68f, 50f), () => OnQueueSlotClicked?.Invoke(idx));
                var fill = Bar((RectTransform)b.transform, "Progress", new Vector2(4f, -40f), new Vector2(60f, 6f), new Color(0.4f, 1f, 0.6f));
                var lbl = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleCenter, new Vector2(2f, -1f), new Vector2(64f, 38f), Color.white);
                lbl.lineSpacing = 0.90f;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 10;
                lbl.resizeTextMaxSize = 11;
                _queueSlots.Add((b, fill, lbl));
            }

            // Painel multi-selecao: cabecalho + paginacao para 25+ unidades + retratos + barra de MP
            _multiPanel = NewRect("Multi", _selectionPanel, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _multiSummaryTxt = Label(_multiPanel, "MultiSummary", "", 11, TextAnchor.MiddleLeft, new Vector2(14f, -2f), new Vector2(540f, 20f), GoldText);
            _multiSummaryTxt.fontStyle = FontStyle.Bold;
            _multiSummaryTxt.resizeTextForBestFit = true; _multiSummaryTxt.resizeTextMinSize = 10; _multiSummaryTxt.resizeTextMaxSize = 11;
            _multiPrevBtn = MakeButton(_multiPanel, "MultiPrev", new Vector2(574f, -2f), new Vector2(44f, 19f), () => ChangeMultiPage(-1));
            var mpvTxt = Label((RectTransform)_multiPrevBtn.transform, "Txt", "<", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(44f, 19f), GoldText);
            mpvTxt.fontStyle = FontStyle.Bold;
            _multiPageTxt = Label(_multiPanel, "MultiPageLbl", "1 / 1", 10, TextAnchor.MiddleCenter, new Vector2(620f, -2f), new Vector2(80f, 19f), new Color(0.86f, 0.95f, 1f));
            _multiNextBtn = MakeButton(_multiPanel, "MultiNext", new Vector2(702f, -2f), new Vector2(44f, 19f), () => ChangeMultiPage(1));
            var mnxTxt = Label((RectTransform)_multiNextBtn.transform, "Txt", ">", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(44f, 19f), GoldText);
            mnxTxt.fontStyle = FontStyle.Bold;
            _multiPrevBtn.gameObject.SetActive(false);
            _multiNextBtn.gameObject.SetActive(false);
            _multiPageTxt.gameObject.SetActive(false);

            for (int i = 0; i < MultiCardsPerPage; i++)
            {
                int idx = i;
                var b = MakeButton(_multiPanel, "Card" + i, new Vector2(15f + (i % 8) * 92f, -24f - (i / 8) * 64f), new Vector2(86f, 60f), () => { if (idx < _multiIds.Count) OnSelectionCardClicked?.Invoke(_multiIds[idx]); });
                var bg = b.GetComponent<Image>();
                var ol = b.GetComponent<Outline>();
                var portGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
                portGo.transform.SetParent(b.transform, false);
                var mprt = (RectTransform)portGo.transform;
                mprt.anchorMin = mprt.anchorMax = new Vector2(0f, 1f);
                mprt.pivot = new Vector2(0f, 1f);
                mprt.anchoredPosition = new Vector2(3f, -3f);
                mprt.sizeDelta = new Vector2(30f, 32f);
                var mPort = portGo.GetComponent<RawImage>();
                mPort.raycastTarget = false;
                mPort.enabled = false;
                var lbl = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleCenter, new Vector2(3f, -2f), new Vector2(80f, 36f), Color.white);
                lbl.lineSpacing = 0.88f;
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 10;
                lbl.resizeTextMaxSize = 11;
                var hp = Bar((RectTransform)b.transform, "Hp", new Vector2(4f, -41f), new Vector2(78f, 6f), new Color(0.3f, 0.95f, 0.4f));
                var mp = Bar((RectTransform)b.transform, "Mp", new Vector2(4f, -49f), new Vector2(78f, 4f), new Color(0.35f, 0.65f, 1f));
                _multiCards.Add((b, hp, mp, mPort, lbl, lbl.rectTransform, bg, ol));
            }

            // Cartao de comando 4x3 (direita) com barra de paginacao (< 1/N >), cost pill e Autocast (clique direito)
            _commandCard = Panel("CommandCard", _bottomBar, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(4 * 84f + 16f, 3 * 72f + 8f), new Vector2(1f, 0f));
            _commandCard.GetComponent<Image>().color = ObsidianFill;
            AddCardSlotFrame(_commandCard, 0.42f);

            _cmdPageBar = Panel("CommandPageBar", _bottomBar, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 240f), new Vector2(4 * 84f + 16f, 24f), new Vector2(1f, 0f));
            _cmdPageBar.GetComponent<Image>().color = ObsidianFill;
            _cmdPageBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.55f, 0.82f, 1f, 0.65f);
            _cmdPrevBtn = MakeButton(_cmdPageBar, "CmdPrev", new Vector2(4f, -2f), new Vector2(78f, 20f), () => ChangeCommandPage(-1));
            _cmdPrevTxt = Label((RectTransform)_cmdPrevBtn.transform, "Txt", CmdPrevLabel(), 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(78f, 20f), GoldText);
            _cmdPrevTxt.resizeTextForBestFit = true; _cmdPrevTxt.resizeTextMinSize = 10; _cmdPrevTxt.resizeTextMaxSize = 10;
            _cmdPageTxt = Label(_cmdPageBar, "PageLbl", "1 / 1", 11, TextAnchor.MiddleCenter, new Vector2(84f, 0f), new Vector2(184f, 24f), new Color(0.86f, 0.95f, 1f));
            _cmdPageTxt.resizeTextForBestFit = true; _cmdPageTxt.resizeTextMinSize = 10; _cmdPageTxt.resizeTextMaxSize = 11;
            _cmdNextBtn = MakeButton(_cmdPageBar, "CmdNext", new Vector2(270f, -2f), new Vector2(78f, 20f), () => ChangeCommandPage(1));
            _cmdNextTxt = Label((RectTransform)_cmdNextBtn.transform, "Txt", CmdNextLabel(), 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(78f, 20f), GoldText);
            _cmdNextTxt.resizeTextForBestFit = true; _cmdNextTxt.resizeTextMinSize = 10; _cmdNextTxt.resizeTextMaxSize = 10;
            _cmdPageBar.gameObject.SetActive(false);

            for (int i = 0; i < 12; i++)
            {
                int idx = i;
                var b = MakeButton(_commandCard, "Cmd" + i, new Vector2(8f + (i % 4) * 84f, -6f - (i / 4) * 72f), new Vector2(78f, 66f), () => ClickCommand(idx));
                _cmdBtn[i] = b;
                _cmdBg[i] = b.GetComponent<Image>();
                _cmdOutline[i] = b.GetComponent<Outline>();
                AddCardSlotFrame(b.transform, 0.48f);
                _cmdRightRelay[i] = b.gameObject.AddComponent<SquadCommandRightClickRelay>();
                _cmdRightRelay[i].OnRightClick = () => RightClickCommand(idx);

                var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icon.transform.SetParent(b.transform, false);
                var irt = (RectTransform)icon.transform; irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(16f, 25f); irt.offsetMax = new Vector2(-16f, -4f);
                _cmdIcon[i] = icon.GetComponent<RawImage>(); _cmdIcon[i].raycastTarget = false;

                // Sweep radial de recarga ATRAS do rotulo, hotkey, cost pill e badge de autocast
                var cd = new GameObject("Cooldown", typeof(RectTransform), typeof(Image));
                cd.transform.SetParent(b.transform, false);
                var crt = (RectTransform)cd.transform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = new Vector2(2f, 2f); crt.offsetMax = new Vector2(-2f, -2f);
                _cmdCd[i] = cd.GetComponent<Image>(); _cmdCd[i].color = new Color(0f, 0f, 0f, 0.68f); _cmdCd[i].raycastTarget = false;
                _cmdCd[i].type = Image.Type.Filled; _cmdCd[i].fillMethod = Image.FillMethod.Radial360; _cmdCd[i].fillOrigin = 2; _cmdCd[i].fillClockwise = false; _cmdCd[i].sprite = WhiteSprite;
                _cmdCd[i].fillAmount = 0f;
                _cmdCd[i].enabled = false;

                // Faixa escura inferior (scrim) para alto contraste do rotulo sobre icones claros
                var scrimGo = new GameObject("LabelScrim", typeof(RectTransform), typeof(Image));
                scrimGo.transform.SetParent(b.transform, false);
                var srt = (RectTransform)scrimGo.transform;
                srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(1f, 0f);
                srt.pivot = new Vector2(0.5f, 0f);
                srt.offsetMin = new Vector2(2f, 2f); srt.offsetMax = new Vector2(-2f, 24f);
                var scrimImg = scrimGo.GetComponent<Image>();
                scrimImg.sprite = WhiteSprite;
                scrimImg.color = new Color(0f, 0f, 0f, 0.86f);
                scrimImg.raycastTarget = false;

                _cmdCdText[i] = Label((RectTransform)b.transform, "CooldownTxt", "", 15, TextAnchor.MiddleCenter, new Vector2(4f, -10f), new Vector2(70f, 26f), new Color(1f, 0.94f, 0.72f));
                _cmdCdText[i].fontStyle = FontStyle.Bold;
                var cdOutline = _cmdCdText[i].gameObject.AddComponent<Outline>();
                cdOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                cdOutline.effectDistance = new Vector2(1f, -1f);
                _cmdCdText[i].enabled = false;

                _cmdLabel[i] = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleCenter, new Vector2(2f, -42f), new Vector2(74f, 22f), Color.white);
                _cmdLabel[i].fontStyle = FontStyle.Bold;
                _cmdLabel[i].lineSpacing = 0.88f;
                _cmdLabel[i].resizeTextForBestFit = true;
                _cmdLabel[i].resizeTextMinSize = 10;
                _cmdLabel[i].resizeTextMaxSize = 11;
                var lblOutline = _cmdLabel[i].gameObject.AddComponent<Outline>();
                lblOutline.effectColor = new Color(0f, 0f, 0f, 0.94f);
                lblOutline.effectDistance = new Vector2(1f, -1f);

                _cmdKey[i] = Label((RectTransform)b.transform, "Key", "", 12, TextAnchor.UpperLeft, new Vector2(4f, -2f), new Vector2(24f, 15f), GoldText);
                _cmdKey[i].fontStyle = FontStyle.Bold;
                var keyOutline = _cmdKey[i].gameObject.AddComponent<Outline>();
                keyOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                keyOutline.effectDistance = new Vector2(1f, -1f);

                // Pill compacto de custo / mana / organico ACIMA do LabelScrim (zero sobreposicao com Hotkey ou Autocast)
                var costGo = new GameObject("CostPill", typeof(RectTransform), typeof(Image));
                costGo.transform.SetParent(b.transform, false);
                var costRt = (RectTransform)costGo.transform;
                costRt.anchorMin = costRt.anchorMax = new Vector2(1f, 0f);
                costRt.pivot = new Vector2(1f, 0f);
                costRt.anchoredPosition = new Vector2(-2f, 25f);
                costRt.sizeDelta = new Vector2(54f, 14f);
                _cmdCostBg[i] = costGo.GetComponent<Image>();
                _cmdCostBg[i].sprite = WhiteSprite;
                _cmdCostBg[i].color = new Color(0.02f, 0.02f, 0.04f, 0.95f);
                _cmdCostBg[i].raycastTarget = false;
                costGo.AddComponent<Outline>().effectColor = new Color(0.55f, 0.88f, 1f, 0.72f);
                _cmdCostTxt[i] = Label(costGo.transform, "Txt", "", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(54f, 14f), new Color(0.75f, 0.95f, 1f));
                _cmdCostTxt[i].fontStyle = FontStyle.Bold;
                _cmdCostTxt[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                _cmdCostTxt[i].resizeTextForBestFit = true;
                _cmdCostTxt[i].resizeTextMinSize = 8;
                _cmdCostTxt[i].resizeTextMaxSize = 10;
                _cmdCostPill[i] = costGo;
                costGo.SetActive(false);

                // Badge visual de Autocast no canto superior direito (sempre nitido acima do sweep de cooldown)
                var autoDotGo = new GameObject("AutocastBadge", typeof(RectTransform), typeof(Image));
                autoDotGo.transform.SetParent(b.transform, false);
                var adrt = (RectTransform)autoDotGo.transform;
                adrt.anchorMin = adrt.anchorMax = new Vector2(1f, 1f);
                adrt.pivot = new Vector2(1f, 1f);
                adrt.anchoredPosition = new Vector2(-3f, -3f);
                adrt.sizeDelta = new Vector2(18f, 18f);
                _cmdAutocastDot[i] = autoDotGo.GetComponent<Image>();
                _cmdAutocastDot[i].sprite = WhiteSprite;
                _cmdAutocastDot[i].raycastTarget = false;

                var autoIconGo = new GameObject("AutocastIcon", typeof(RectTransform), typeof(RawImage));
                autoIconGo.transform.SetParent(autoDotGo.transform, false);
                var airt = (RectTransform)autoIconGo.transform;
                airt.anchorMin = Vector2.zero; airt.anchorMax = Vector2.one;
                airt.offsetMin = Vector2.zero; airt.offsetMax = Vector2.zero;
                _cmdAutocastIcon[i] = autoIconGo.GetComponent<RawImage>();
                _cmdAutocastIcon[i].raycastTarget = false;
                autoDotGo.SetActive(false);
            }

            // Tooltip estilo WC3/SC2 com altura dinamica limitada a tela e rail do tutorial
            _tooltip = Panel("Tooltip", Root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 272f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            _tooltip.GetComponent<Image>().color = ObsidianFill;
            _tooltip.gameObject.AddComponent<Outline>().effectColor = new Color(0.95f, 0.78f, 0.36f, 0.80f);
            _tooltipText = Label(_tooltip, "Txt", "", 14, TextAnchor.UpperLeft, new Vector2(12f, -10f), new Vector2(436f, 100f), Color.white);
            _tooltipText.supportRichText = true;
            _tooltipText.resizeTextForBestFit = true;
            _tooltipText.resizeTextMinSize = 11;
            _tooltipText.resizeTextMaxSize = 14;
            _tooltipText.verticalOverflow = VerticalWrapMode.Truncate;
            _tooltip.gameObject.SetActive(false);

            // Campeoes (topo-esquerda: F1..F5 compactos de 62px com retrato RawImage e badge/glow de level-up)
            for (int i = 0; i < MaxHeroCards; i++)
            {
                var b = MakeButton(Root, "Hero" + i, Vector2.zero, new Vector2(236f, 62f), null);
                var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(12f, -58f - i * 68f);
                int idx = i;
                b.onClick.AddListener(() => ClickHero(idx));
                var frame = b.GetComponent<Image>();
                var hOutline = b.GetComponent<Outline>();
                AddCardSlotFrame(rt, 0.58f);

                var pf = Panel("HeroPortraitFrame", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(48f, 50f), new Vector2(0f, 1f));
                pf.GetComponent<Image>().color = new Color(0f, 0f, 0f, 1f);
                pf.gameObject.AddComponent<Outline>().effectColor = FrameColor;
                var portGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
                portGo.transform.SetParent(pf, false);
                var hprt = (RectTransform)portGo.transform; hprt.anchorMin = Vector2.zero; hprt.anchorMax = Vector2.one; hprt.offsetMin = new Vector2(1, 1); hprt.offsetMax = new Vector2(-1, -1);
                var hPort = portGo.GetComponent<RawImage>(); hPort.raycastTarget = false; hPort.color = new Color(0f, 0f, 0f, 1f);
                var hInit = Label(pf, "Initials", "", 16, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(48f, 50f), GoldText);

                var name = Label(rt, "Name", "", 12, TextAnchor.MiddleLeft, new Vector2(60f, -4f), new Vector2(134f, 22f), GoldText);
                name.lineSpacing = 0.88f;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 10;
                name.resizeTextMaxSize = 12;
                var lvl = Label(rt, "Level", "", 14, TextAnchor.MiddleRight, new Vector2(198f, -4f), new Vector2(32f, 22f), Color.white);
                lvl.fontStyle = FontStyle.Bold;
                lvl.resizeTextForBestFit = true;
                lvl.resizeTextMinSize = 10;
                lvl.resizeTextMaxSize = 14;
                var hp = Bar(rt, "Hp", new Vector2(60f, -29f), new Vector2(166f, 9f), new Color(0.3f, 0.95f, 0.4f));
                var mp = Bar(rt, "Mp", new Vector2(60f, -41f), new Vector2(166f, 6f), new Color(0.35f, 0.6f, 1f));
                var xp = Bar(rt, "Xp", new Vector2(60f, -50f), new Vector2(166f, 5f), new Color(0.75f, 0.5f, 1f));

                var lvBadgeGo = new GameObject("LevelUpBadge", typeof(RectTransform), typeof(Image));
                lvBadgeGo.transform.SetParent(rt, false);
                var lbrt = (RectTransform)lvBadgeGo.transform;
                lbrt.anchorMin = lbrt.anchorMax = new Vector2(1f, 1f);
                lbrt.pivot = new Vector2(1f, 1f);
                lbrt.anchoredPosition = new Vector2(-38f, -6f);
                lbrt.sizeDelta = new Vector2(44f, 16f);
                var lbBg = lvBadgeGo.GetComponent<Image>();
                lbBg.sprite = WhiteSprite;
                lbBg.color = ObsidianFill;
                lbBg.raycastTarget = false;
                lvBadgeGo.AddComponent<Outline>().effectColor = new Color(1f, 0.86f, 0.30f, 0.95f);
                AddHudIcon(lvBadgeGo.transform, "IconUp", PcIconsRoot + "icon_pc_upgrade", new Vector2(2f, -2f), 12f);
                var lbTxt = Label(lvBadgeGo.transform, "Txt", "LV+", 10, TextAnchor.MiddleCenter, new Vector2(14f, 0f), new Vector2(28f, 16f), GoldText);
                lbTxt.fontStyle = FontStyle.Bold;
                lvBadgeGo.SetActive(false);

                _heroCards.Add((b, hPort, hInit, name, hp, mp, xp, lvl, frame, hOutline, lvBadgeGo, lbTxt));
                _heroIds.Add(0);
            }

            // Barra Global de Producao (SC2-style, ScrollRect + RectMask2D + badge +N de overflow)
            _globalQueueBar = Panel("GlobalQueueBar", Root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -404f), new Vector2(236f, 236f), new Vector2(0f, 1f));
            _globalQueueBar.GetComponent<Image>().color = ObsidianFill;
            _globalQueueBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.38f, 0.80f, 0.96f, 0.65f);
            _globalQueueBar.gameObject.AddComponent<RectMask2D>();
            AddCardSlotFrame(_globalQueueBar, 0.56f);
            AddHudIcon(_globalQueueBar, "IconGlobalQueue", PcIconsRoot + "icon_pc_wave", new Vector2(8f, -5f), 18f);
            _globalQueueTitleTxt = Label(_globalQueueBar, "Title", GlobalQueueTitleText(), 10, TextAnchor.MiddleLeft, new Vector2(30f, -2f), new Vector2(160f, 22f), GoldText);
            _globalQueueTitleTxt.resizeTextForBestFit = true; _globalQueueTitleTxt.resizeTextMinSize = 9; _globalQueueTitleTxt.resizeTextMaxSize = 11;

            _globalQueueOverflowPill = new GameObject("OverflowPill", typeof(RectTransform), typeof(Image));
            _globalQueueOverflowPill.transform.SetParent(_globalQueueBar, false);
            var ovRt = (RectTransform)_globalQueueOverflowPill.transform;
            ovRt.anchorMin = ovRt.anchorMax = new Vector2(1f, 1f);
            ovRt.pivot = new Vector2(1f, 1f);
            ovRt.anchoredPosition = new Vector2(-6f, -5f);
            ovRt.sizeDelta = new Vector2(38f, 16f);
            var ovBg = _globalQueueOverflowPill.GetComponent<Image>();
            ovBg.sprite = WhiteSprite;
            ovBg.color = new Color(0.14f, 0.09f, 0.02f, 0.96f);
            ovBg.raycastTarget = false;
            _globalQueueOverflowPill.AddComponent<Outline>().effectColor = new Color(1f, 0.80f, 0.30f, 0.90f);
            _globalQueueOverflowTxt = Label(_globalQueueOverflowPill.transform, "Txt", "+0", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(38f, 16f), GoldText);
            _globalQueueOverflowTxt.fontStyle = FontStyle.Bold;
            _globalQueueOverflowTxt.resizeTextForBestFit = true; _globalQueueOverflowTxt.resizeTextMinSize = 9; _globalQueueOverflowTxt.resizeTextMaxSize = 10;
            _globalQueueOverflowPill.SetActive(false);

            _globalQueueEmptyTxt = Label(_globalQueueBar, "Empty", GlobalQueueEmptyText(), 12, TextAnchor.MiddleCenter, new Vector2(8f, -34f), new Vector2(220f, 34f), new Color(0.56f, 0.68f, 0.80f));
            _globalQueueEmptyTxt.resizeTextForBestFit = true; _globalQueueEmptyTxt.resizeTextMinSize = 10; _globalQueueEmptyTxt.resizeTextMaxSize = 12;

            var gqScrollGo = new GameObject("GlobalQueueScroll", typeof(RectTransform), typeof(ScrollRect));
            gqScrollGo.transform.SetParent(_globalQueueBar, false);
            var gqScrollRt = (RectTransform)gqScrollGo.transform;
            gqScrollRt.anchorMin = new Vector2(0f, 0f);
            gqScrollRt.anchorMax = new Vector2(1f, 1f);
            gqScrollRt.offsetMin = new Vector2(4f, 4f);
            gqScrollRt.offsetMax = new Vector2(-4f, -26f);

            var gqVpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            gqVpGo.transform.SetParent(gqScrollGo.transform, false);
            var gqVpRt = (RectTransform)gqVpGo.transform;
            gqVpRt.anchorMin = Vector2.zero; gqVpRt.anchorMax = Vector2.one;
            gqVpRt.offsetMin = Vector2.zero; gqVpRt.offsetMax = new Vector2(-10f, 0f);
            var gqVpImg = gqVpGo.GetComponent<Image>();
            gqVpImg.color = new Color(0f, 0f, 0f, 0.004f); // raycastable para scroll da roda do mouse

            var gqContentGo = new GameObject("Content", typeof(RectTransform));
            gqContentGo.transform.SetParent(gqVpGo.transform, false);
            _globalQueueContent = (RectTransform)gqContentGo.transform;
            _globalQueueContent.anchorMin = new Vector2(0f, 1f);
            _globalQueueContent.anchorMax = new Vector2(1f, 1f);
            _globalQueueContent.pivot = new Vector2(0.5f, 1f);
            _globalQueueContent.anchoredPosition = Vector2.zero;
            _globalQueueContent.sizeDelta = Vector2.zero;

            var gqSbGo = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            gqSbGo.transform.SetParent(gqScrollGo.transform, false);
            var gqSbRt = (RectTransform)gqSbGo.transform;
            gqSbRt.anchorMin = new Vector2(1f, 0f); gqSbRt.anchorMax = new Vector2(1f, 1f);
            gqSbRt.pivot = new Vector2(1f, 0.5f);
            gqSbRt.offsetMin = new Vector2(-7f, 2f); gqSbRt.offsetMax = new Vector2(-1f, -2f);
            var gqSbBg = gqSbGo.GetComponent<Image>();
            gqSbBg.sprite = WhiteSprite;
            gqSbBg.color = new Color(0.02f, 0.04f, 0.06f, 0.85f);
            var gqSlide = NewRect("SlidingArea", gqSbGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var gqHandleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            gqHandleGo.transform.SetParent(gqSlide, false);
            var gqHandleRt = (RectTransform)gqHandleGo.transform;
            gqHandleRt.anchorMin = Vector2.zero; gqHandleRt.anchorMax = Vector2.one;
            gqHandleRt.offsetMin = Vector2.zero; gqHandleRt.offsetMax = Vector2.zero;
            var gqHandleImg = gqHandleGo.GetComponent<Image>();
            gqHandleImg.sprite = WhiteSprite;
            gqHandleImg.color = new Color(0.45f, 0.84f, 1f, 0.78f);
            var gqSb = gqSbGo.GetComponent<Scrollbar>();
            gqSb.direction = Scrollbar.Direction.BottomToTop;
            gqSb.targetGraphic = gqHandleImg;
            gqSb.handleRect = gqHandleRt;

            _globalQueueScroll = gqScrollGo.GetComponent<ScrollRect>();
            _globalQueueScroll.viewport = gqVpRt;
            _globalQueueScroll.content = _globalQueueContent;
            _globalQueueScroll.horizontal = false;
            _globalQueueScroll.vertical = true;
            _globalQueueScroll.movementType = ScrollRect.MovementType.Clamped;
            _globalQueueScroll.scrollSensitivity = 26f;
            _globalQueueScroll.verticalScrollbar = gqSb;
            _globalQueueScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;
            _globalQueueScroll.onValueChanged.AddListener(_ => UpdateGlobalQueueOverflowBadge());

            EnsureGlobalQueueRows(6);

            // Caixa de selecao
            var box = new GameObject("SelectionBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(Root, false);
            _selBox = (RectTransform)box.transform;
            _selBox.anchorMin = _selBox.anchorMax = Vector2.zero; _selBox.pivot = Vector2.zero;
            var bimg = box.GetComponent<Image>(); bimg.color = new Color(0.3f, 1f, 0.5f, 0.12f); bimg.raycastTarget = false;
            box.AddComponent<Outline>().effectColor = new Color(0.4f, 1f, 0.6f, 0.9f);
            box.SetActive(false);

            // Modal com arte de fundo real, moldura 9-slice e corpo rolavel (ScrollRect)
            _modal = Panel("Modal", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 560f), new Vector2(0.5f, 0.5f));
            _modal.GetComponent<Image>().color = ObsidianFill;
            _modal.gameObject.AddComponent<Outline>().effectColor = FrameColor;

            var bgArtGo = new GameObject("ModalBgArt", typeof(RectTransform), typeof(RawImage));
            bgArtGo.transform.SetParent(_modal, false);
            var bgArtRt = (RectTransform)bgArtGo.transform;
            bgArtRt.anchorMin = Vector2.zero; bgArtRt.anchorMax = Vector2.one; bgArtRt.offsetMin = Vector2.zero; bgArtRt.offsetMax = Vector2.zero;
            _modalBgArt = bgArtGo.GetComponent<RawImage>();
            _modalBgArt.color = new Color(1f, 1f, 1f, 0.34f);
            _modalBgArt.raycastTarget = false;

            var frameGo = new GameObject("ModalFrameOverlay", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(_modal, false);
            var frt = (RectTransform)frameGo.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(-10f, -10f); frt.offsetMax = new Vector2(10f, 10f);
            _modalFrameOverlay = frameGo.GetComponent<Image>();
            _modalFrameOverlay.raycastTarget = false;
            _modalFrameOverlay.type = Image.Type.Sliced;
            _modalFrameOverlay.enabled = false;

            _modalTitle = Label(_modal, "Title", "", 36, TextAnchor.UpperCenter, Vector2.zero, Vector2.zero, GoldText);
            {
                var trt = _modalTitle.rectTransform;
                trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
                trt.pivot = new Vector2(0.5f, 1f);
                trt.offsetMin = new Vector2(40f, -82f); trt.offsetMax = new Vector2(-40f, -24f);
                _modalTitle.resizeTextForBestFit = true;
                _modalTitle.resizeTextMinSize = 20;
                _modalTitle.resizeTextMaxSize = 36;
            }
            _modalTitle.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);

            // Area rolavel do corpo do modal para evitar corte em textos longos ou telas menores
            var scrollGo = new GameObject("ModalBodyScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_modal, false);
            var scRt = (RectTransform)scrollGo.transform;
            scRt.anchorMin = new Vector2(0f, 0f); scRt.anchorMax = new Vector2(1f, 1f);
            scRt.offsetMin = new Vector2(48f, 104f); scRt.offsetMax = new Vector2(-48f, -92f);
            var scBg = scrollGo.GetComponent<Image>();
            scBg.sprite = WhiteSprite;
            scBg.color = new Color(0f, 0f, 0f, 0.24f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpRt = (RectTransform)viewportGo.transform;
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(8f, 6f); vpRt.offsetMax = new Vector2(-20f, -6f);

            var bodyGo = new GameObject("Body", typeof(RectTransform), typeof(Text), typeof(ContentSizeFitter));
            bodyGo.transform.SetParent(viewportGo.transform, false);
            var bodyRt = (RectTransform)bodyGo.transform;
            bodyRt.anchorMin = new Vector2(0f, 1f); bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.anchoredPosition = Vector2.zero;
            bodyRt.sizeDelta = new Vector2(0f, 0f);
            _modalBody = bodyGo.GetComponent<Text>();
            _modalBody.font = _font;
            _modalBody.fontSize = 17;
            _modalBody.alignment = TextAnchor.UpperLeft;
            _modalBody.color = Color.white;
            _modalBody.raycastTarget = false;
            _modalBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _modalBody.verticalOverflow = VerticalWrapMode.Overflow;
            _modalBody.lineSpacing = 1.15f;
            var bodyFitter = bodyGo.GetComponent<ContentSizeFitter>();
            bodyFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sbGo = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(scrollGo.transform, false);
            var sbRt = (RectTransform)sbGo.transform;
            sbRt.anchorMin = new Vector2(1f, 0f); sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-12f, 6f); sbRt.offsetMax = new Vector2(-4f, -6f);
            var sbTrack = sbGo.GetComponent<Image>();
            sbTrack.sprite = WhiteSprite;
            sbTrack.color = ObsidianFill;
            var slideArea = NewRect("SlidingArea", sbGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(slideArea, false);
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.anchorMin = Vector2.zero; handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero; handleRt.offsetMax = Vector2.zero;
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.sprite = WhiteSprite;
            handleImg.color = new Color(0.55f, 0.82f, 1f, 0.72f);
            var scrollbar = sbGo.GetComponent<Scrollbar>();
            scrollbar.direction = Scrollbar.Direction.BottomToTop;
            scrollbar.targetGraphic = handleImg;
            scrollbar.handleRect = handleRt;

            _modalBodyScroll = scrollGo.GetComponent<ScrollRect>();
            _modalBodyScroll.viewport = vpRt;
            _modalBodyScroll.content = bodyRt;
            _modalBodyScroll.horizontal = false;
            _modalBodyScroll.vertical = true;
            _modalBodyScroll.movementType = ScrollRect.MovementType.Clamped;
            _modalBodyScroll.scrollSensitivity = 28f;
            _modalBodyScroll.verticalScrollbar = scrollbar;
            _modalBodyScroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHideAndExpandViewport;

            _modalButtons = NewRect("Buttons", _modal, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 24f), new Vector2(0f, 94f));
            _modal.gameObject.SetActive(false);

            // Cache de RectTransforms fixos do HUD para IsPointerOverHud (zero alloc / zero Find por frame)
            _hudHitRects.Clear();
            _hudHitRects.Add(_bottomBar);
            _hudHitRects.Add(_cmdPageBar);
            _hudHitRects.Add(_topBar);
            _hudHitRects.Add(_conquestBar);
            _hudHitRects.Add(_tacticalBar);
            _hudHitRects.Add(_globalQueueBar);
            _hudHitRects.Add(_modal);
            for (int i = 0; i < _heroCards.Count; i++)
                _hudHitRects.Add((RectTransform)_heroCards[i].btn.transform);
            _hudHitRects.Add(_tooltip);
            _hudHitRects.Add(_underAttackChip);
            _hudHitRects.Add(_popCapWarnChip);
            if (_musicPopup != null) _hudHitRects.Add(_musicPopup);

            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            SetMusicVolumeDisplay(GameSettingsManager.MusicVolume);
            SetMatchClockControls(_currentGameSpeed, _isGamePaused);

            ApplyResponsiveLayout(Root.rect.width > 0f ? Root.rect.width : 1920f, Root.rect.height > 0f ? Root.rect.height : 1080f);
        }

        private void OnDestroy()
        {
            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
        }

        private void HandleSettingsChanged()
        {
            SetMusicVolumeDisplay(GameSettingsManager.MusicVolume);
        }

        public void SetAudioRouter(SquadRtsAudioRouter audioRouter)
        {
            _audioRouter = audioRouter;
        }

        public void SetMusicVolumeDisplay(float normalizedVolume)
        {
            float clamped = Mathf.Clamp01(normalizedVolume);
            int pct = Mathf.RoundToInt(clamped * 100f);
            if (_musicVolumeSlider != null)
                _musicVolumeSlider.SetValueWithoutNotify(clamped);
            if (_musicPopupPctTxt != null)
                _musicPopupPctTxt.text = pct + "%";
            if (_musicBtnTxt != null)
            {
                _musicBtnTxt.text = pct + "%";
                _musicBtnTxt.color = clamped <= 0.001f ? new Color(0.58f, 0.62f, 0.70f) : new Color(0.76f, 0.94f, 1f);
            }
            if (_musicOutline != null)
                _musicOutline.effectColor = clamped <= 0.001f
                    ? new Color(0.42f, 0.46f, 0.54f, 0.45f)
                    : new Color(0.45f, 0.82f, 1f, 0.68f);
        }

        public void ApplyMusicVolume(float normalizedVolume)
        {
            if (_applyingMusicVolume) return;
            _applyingMusicVolume = true;
            try
            {
                float clamped = Mathf.Clamp01(normalizedVolume);
                SetMusicVolumeDisplay(clamped);
                if (OnMusicVolumeChanged != null)
                {
                    OnMusicVolumeChanged.Invoke(clamped);
                }
                else
                {
                    var router = ResolveAudioRouter();
                    if (router != null)
                    {
                        router.SetMusicVolume(clamped);
                    }
                    else
                    {
                        GameSettingsManager.SetMusicVolume(clamped);
                    }
                }
            }
            finally
            {
                _applyingMusicVolume = false;
            }
        }

        private SquadRtsAudioRouter ResolveAudioRouter()
        {
            if (_audioRouter != null) return _audioRouter;
            var activeCtrl = SquadBattleController.Active;
            if (activeCtrl != null)
                _audioRouter = activeCtrl.GetComponent<SquadRtsAudioRouter>();
            if (_audioRouter == null)
                _audioRouter = GetComponentInParent<SquadRtsAudioRouter>();
            return _audioRouter;
        }

        private void ToggleMusicVolumePopup()
        {
            if (_musicPopup == null) return;
            bool next = !_musicPopup.gameObject.activeSelf;
            _musicPopup.gameObject.SetActive(next);
            if (next)
            {
                SetMusicVolumeDisplay(GameSettingsManager.MusicVolume);
                _musicPopup.SetAsLastSibling();
            }
        }

        private void BuildMusicVolumePopup()
        {
            _musicPopup = Panel("MusicVolumePopup", Root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-16f, -54f), new Vector2(248f, 52f), new Vector2(1f, 1f));
            _musicPopup.GetComponent<Image>().color = ObsidianFill;
            _musicPopup.gameObject.AddComponent<Outline>().effectColor = new Color(0.45f, 0.84f, 1f, 0.82f);
            AddCardSlotFrame(_musicPopup, 0.45f);
            AddHudIcon(_musicPopup, "IconMusic", AudioTabIconPath, new Vector2(10f, -17f), 18f);
            _musicPopupTitleTxt = Label(_musicPopup, "Title", MusicLabelText(), 11, TextAnchor.MiddleLeft, new Vector2(32f, -14f), new Vector2(56f, 24f), GoldText);
            _musicPopupTitleTxt.fontStyle = FontStyle.Bold;
            _musicPopupTitleTxt.resizeTextForBestFit = true; _musicPopupTitleTxt.resizeTextMinSize = 9; _musicPopupTitleTxt.resizeTextMaxSize = 11;

            var sliderGo = new GameObject("MusicSlider", typeof(RectTransform), typeof(Slider));
            sliderGo.transform.SetParent(_musicPopup, false);
            var srt = (RectTransform)sliderGo.transform;
            srt.anchorMin = srt.anchorMax = new Vector2(0f, 0.5f);
            srt.pivot = new Vector2(0f, 0.5f);
            srt.anchoredPosition = new Vector2(90f, 0f);
            srt.sizeDelta = new Vector2(110f, 22f);

            var bgGo = new GameObject("Background", typeof(RectTransform), typeof(Image));
            bgGo.transform.SetParent(sliderGo.transform, false);
            var bgRt = (RectTransform)bgGo.transform;
            bgRt.anchorMin = new Vector2(0f, 0.30f); bgRt.anchorMax = new Vector2(1f, 0.70f);
            bgRt.offsetMin = Vector2.zero; bgRt.offsetMax = Vector2.zero;
            var bgImg = bgGo.GetComponent<Image>();
            bgImg.sprite = WhiteSprite;
            bgImg.color = new Color(0.12f, 0.16f, 0.24f, 0.96f);

            var fillArea = NewRect("Fill Area", sliderGo.transform, new Vector2(0f, 0.30f), new Vector2(1f, 0.70f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillArea, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = WhiteSprite;
            fillImg.color = new Color(0.32f, 0.88f, 1f, 0.95f);

            var handleArea = NewRect("Handle Slide Area", sliderGo.transform, Vector2.zero, Vector2.one, new Vector2(5f, 0f), new Vector2(-5f, 0f));
            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(handleArea, false);
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.sizeDelta = new Vector2(12f, 18f);
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.sprite = WhiteSprite;
            handleImg.color = GoldText;

            _musicVolumeSlider = sliderGo.GetComponent<Slider>();
            _musicVolumeSlider.minValue = 0f;
            _musicVolumeSlider.maxValue = 1f;
            _musicVolumeSlider.fillRect = fillRt;
            _musicVolumeSlider.handleRect = handleRt;
            _musicVolumeSlider.targetGraphic = handleImg;
            _musicVolumeSlider.SetValueWithoutNotify(Mathf.Clamp01(GameSettingsManager.MusicVolume));
            _musicVolumeSlider.onValueChanged.AddListener(ApplyMusicVolume);

            int pct = Mathf.RoundToInt(Mathf.Clamp01(GameSettingsManager.MusicVolume) * 100f);
            _musicPopupPctTxt = Label(_musicPopup, "Pct", pct + "%", 11, TextAnchor.MiddleRight, new Vector2(204f, -14f), new Vector2(36f, 24f), new Color(0.84f, 0.96f, 1f));
            _musicPopupPctTxt.fontStyle = FontStyle.Bold;
            _musicPopup.gameObject.SetActive(false);
        }

        private void CycleGameSpeed()
        {
            int curIdx = 0;
            float bestDiff = float.MaxValue;
            for (int i = 0; i < GameSpeedSteps.Length; i++)
            {
                float d = Mathf.Abs(_currentGameSpeed - GameSpeedSteps[i]);
                if (d < bestDiff) { bestDiff = d; curIdx = i; }
            }
            float next = GameSpeedSteps[(curIdx + 1) % GameSpeedSteps.Length];
            SetMatchClockControls(next, _isGamePaused);
            if (OnSpeedChanged != null)
            {
                OnSpeedChanged.Invoke(next);
            }
            else if (SquadBattleController.Active != null && SquadBattleController.Active.Session != null)
            {
                SquadBattleController.Active.Session.TimeScale = next;
            }
        }

        private void TogglePauseFromHud()
        {
            if (OnPauseToggled != null)
            {
                OnPauseToggled.Invoke();
            }
            else
            {
                OnMenuClicked?.Invoke();
            }
        }

        public void SetMatchClockControls(float simTimeScale, bool isPaused)
        {
            float safeScale = (float.IsNaN(simTimeScale) || float.IsInfinity(simTimeScale) || simTimeScale <= 0f) ? 1f : simTimeScale;
            _currentGameSpeed = safeScale;
            _isGamePaused = isPaused;

            if (_speedTxt != null)
            {
                string lbl;
                Color txtCol, outCol, bgCol;
                if (safeScale >= 1.85f)
                {
                    lbl = "2x";
                    txtCol = new Color(1f, 0.72f, 0.36f);
                    outCol = new Color(1f, 0.56f, 0.22f, 0.92f);
                    bgCol = new Color(0.16f, 0.08f, 0.02f, 0.96f);
                }
                else if (safeScale >= 1.35f)
                {
                    lbl = "1.5x";
                    txtCol = GoldText;
                    outCol = new Color(0.96f, 0.80f, 0.32f, 0.88f);
                    bgCol = new Color(0.12f, 0.10f, 0.02f, 0.96f);
                }
                else
                {
                    lbl = "1x";
                    txtCol = new Color(0.76f, 0.95f, 1f);
                    outCol = new Color(0.45f, 0.86f, 1f, 0.78f);
                    bgCol = ObsidianFill;
                }
                _speedTxt.text = lbl;
                _speedTxt.color = txtCol;
                if (_speedOutline != null) _speedOutline.effectColor = outCol;
                if (_speedBg != null) _speedBg.color = bgCol;
            }

            if (_pauseTxt != null)
            {
                string iconPath = isPaused ? RadioPlayIconPath : RadioPauseIconPath;
                if (_pauseIcon != null)
                {
                    var pTex = LoadTextureCached(iconPath);
                    _pauseIcon.texture = pTex;
                    _pauseIcon.enabled = pTex != null;
                }
                bool hasIcon = _pauseIcon != null && _pauseIcon.enabled;
                _pauseTxt.rectTransform.anchoredPosition = new Vector2(hasIcon ? 24f : 0f, 0f);
                _pauseTxt.rectTransform.sizeDelta = new Vector2(hasIcon ? 40f : 70f, 38f);
                _pauseTxt.text = isPaused ? ">" : "II";
                _pauseTxt.color = isPaused ? new Color(1f, 0.58f, 0.42f) : GoldText;
                if (_pauseBg != null)
                    _pauseBg.color = isPaused ? new Color(0.18f, 0.06f, 0.03f, 0.96f) : ObsidianFill;
                if (_pauseOutline != null)
                    _pauseOutline.effectColor = isPaused
                        ? new Color(1f, 0.46f, 0.28f, 0.95f)
                        : new Color(0.95f, 0.80f, 0.42f, 0.75f);
            }
        }

        private void EnsureRelayChipCount(int count)
        {
            if (_tacticalBar == null) return;
            while (_relayBg.Count < count)
            {
                int ri = _relayBg.Count;
                var rPanel = Panel("RelayChip" + ri, _tacticalBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(8f + ri * 138f, -4f), new Vector2(132f, 28f), new Vector2(0f, 1f));
                var bg = rPanel.GetComponent<Image>();
                bg.color = ObsidianFill;
                var ol = rPanel.gameObject.AddComponent<Outline>();
                ol.effectColor = new Color(0.90f, 0.74f, 0.36f, 0.68f);
                var txt = Label(rPanel, "Txt", $"{RelayWord()} {RelayShortName(ri)}: {RelayOwnerNeutral()}", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(132f, 28f), GoldText);
                txt.resizeTextForBestFit = true; txt.resizeTextMinSize = 9; txt.resizeTextMaxSize = 11;
                _relayBg.Add(bg);
                _relayOutline.Add(ol);
                _relayTxt.Add(txt);
            }
        }

        private void LayoutTacticalBar(int visibleRelayCount)
        {
            if (_tacticalBar == null) return;
            int relCount = Mathf.Max(0, visibleRelayCount);
            _lastVisibleRelayCount = relCount;
            float chipW = relCount >= 3 ? 114f : 132f;
            float tx = 8f;
            for (int i = 0; i < _relayBg.Count; i++)
            {
                bool active = i < relCount;
                var bg = _relayBg[i];
                if (bg == null) continue;
                bg.gameObject.SetActive(active);
                if (!active) continue;
                var rt = bg.rectTransform;
                rt.anchoredPosition = new Vector2(tx, -4f);
                rt.sizeDelta = new Vector2(chipW, 28f);
                if (i < _relayTxt.Count && _relayTxt[i] != null)
                    _relayTxt[i].rectTransform.sizeDelta = new Vector2(chipW, 28f);
                tx += chipW + 6f;
            }
            if (_orbitalBtn != null)
            {
                ((RectTransform)_orbitalBtn.transform).anchoredPosition = new Vector2(tx, -4f);
                tx += 178f;
            }
            if (_attackMoveBtn != null)
            {
                ((RectTransform)_attackMoveBtn.transform).anchoredPosition = new Vector2(tx, -4f);
                tx += 140f;
            }
            if (_quickBuildBtn != null)
            {
                ((RectTransform)_quickBuildBtn.transform).anchoredPosition = new Vector2(tx, -4f);
                tx += 142f;
            }
            for (int gi = 0; gi < ControlGroupCount; gi++)
            {
                if (_groupBg[gi] != null)
                    _groupBg[gi].rectTransform.anchoredPosition = new Vector2(tx, -4f);
                tx += 50f;
            }
            float newBaseW = Mathf.Max(DefaultTacticalBarBaseWidth, tx + 4f);
            bool widthChanged = Mathf.Abs(newBaseW - _lastTacBaseWidth) > 0.5f;
            _lastTacBaseWidth = newBaseW;
            _tacticalBar.sizeDelta = new Vector2(newBaseW, 36f);
            if (widthChanged && _lastLayoutW > 100f && _lastLayoutH > 100f)
                ApplyResponsiveLayout(_lastLayoutW, _lastLayoutH);
        }

        private void EnsureGlobalQueueRows(int needed)
        {
            if (_globalQueueContent == null) return;
            while (_globalQueueRows.Count < needed)
            {
                int rowIdx = _globalQueueRows.Count;
                var rowGo = new GameObject("GQItem_" + rowIdx, typeof(RectTransform), typeof(Image), typeof(SquadGlobalQueueClickRelay));
                rowGo.transform.SetParent(_globalQueueContent, false);
                var rrt = (RectTransform)rowGo.transform;
                rrt.anchorMin = new Vector2(0f, 1f);
                rrt.anchorMax = new Vector2(1f, 1f);
                rrt.pivot = new Vector2(0.5f, 1f);
                rrt.anchoredPosition = new Vector2(0f, -2f - rowIdx * 34f);
                rrt.sizeDelta = new Vector2(-8f, 30f);
                var rbg = rowGo.GetComponent<Image>();
                rbg.sprite = WhiteSprite;
                rbg.color = ObsidianFill;
                rowGo.AddComponent<Outline>().effectColor = new Color(0.40f, 0.84f, 0.98f, 0.52f);
                var relay = rowGo.GetComponent<SquadGlobalQueueClickRelay>();
                relay.OnLeftClick = () =>
                {
                    if (rowIdx < _globalQueueItems.Count) OnGlobalQueueLeftClicked?.Invoke(_globalQueueItems[rowIdx]);
                };
                relay.OnRightClick = () =>
                {
                    if (rowIdx < _globalQueueItems.Count) OnGlobalQueueRightClicked?.Invoke(_globalQueueItems[rowIdx]);
                };
                var lbl = Label(rrt, "Lbl", "", 11, TextAnchor.MiddleLeft, new Vector2(6f, -1f), new Vector2(198f, 18f), Color.white);
                lbl.resizeTextForBestFit = true; lbl.resizeTextMinSize = 10; lbl.resizeTextMaxSize = 11;
                var fill = Bar(rrt, "Prog", new Vector2(6f, -21f), new Vector2(198f, 5f), new Color(0.32f, 0.96f, 0.64f));
                rowGo.SetActive(false);
                _globalQueueRows.Add((rowGo, rrt, fill, lbl, relay));
            }
        }

        private static int ComputeDynamicGroundClassCount()
        {
            SquadConquestCatalog.EnsureInitialized();
            int n = SquadConquestCatalog.AnuGroundClasses.Count + SquadConquestCatalog.AnuUniqueClasses.Count;
            if (SquadExpandedRosterCatalog.AnuTacticalUnits != null)
                n += SquadExpandedRosterCatalog.AnuTacticalUnits.Count;
            if (SquadExpandedRosterCatalog.LotDVerticalCombatUnits != null)
            {
                foreach (var u in SquadExpandedRosterCatalog.LotDVerticalCombatUnits)
                    if (u != null && u.Faction == SquadFaction.Expedition) n++;
            }
            return n;
        }

        private static Texture2D LoadTextureCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (TextureCache.TryGetValue(resourcePath, out var cached) && (ReferenceEquals(cached, null) || cached != null))
                return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            TextureCache[resourcePath] = tex;
            return tex;
        }

        private static Texture LoadCommandIconCached(string iconKey)
        {
            if (string.IsNullOrEmpty(iconKey)) return null;
            if (CommandIconCache.TryGetValue(iconKey, out var cached) && (ReferenceEquals(cached, null) || cached != null))
                return cached;
            var tex = SquadVisualKit.LoadIcon(iconKey);
            CommandIconCache[iconKey] = tex;
            return tex;
        }

        private static Sprite LoadSlicedFrameSprite(string resourcePath, Vector4 border)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (FrameSpriteCache.TryGetValue(resourcePath, out var cached) && cached != null)
                return cached;
            var tex = LoadTextureCached(resourcePath);
            if (tex == null) return null;
            var sprite = Sprite.Create(
                tex,
                new Rect(0f, 0f, tex.width, tex.height),
                new Vector2(0.5f, 0.5f),
                100f,
                0,
                SpriteMeshType.FullRect,
                border);
            FrameSpriteCache[resourcePath] = sprite;
            return sprite;
        }

        private static void AddCardSlotFrame(Transform parent, float alpha)
        {
            var frameSprite = LoadSlicedFrameSprite(CardSlotFramePath, new Vector4(44f, 44f, 44f, 44f));
            if (frameSprite == null) return;
            var go = new GameObject("CardSlotFrame", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = frameSprite;
            img.type = Image.Type.Sliced;
            img.color = new Color(1f, 1f, 1f, alpha);
            img.raycastTarget = false;
        }

        private static RawImage AddHudIcon(Transform parent, string name, string resourcePath, Vector2 pos, float size)
        {
            var tex = LoadTextureCached(resourcePath);
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = new Vector2(size, size);
            var ri = go.GetComponent<RawImage>();
            ri.texture = tex;
            ri.enabled = tex != null;
            ri.raycastTarget = false;
            return ri;
        }

        private static Sprite _white;
        private static Sprite WhiteSprite
        {
            get
            {
                if (_white != null) return _white;
                var t = Texture2D.whiteTexture;
                _white = Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f));
                return _white;
            }
        }

        private RectTransform NewRect(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.offsetMin = offMin; rt.offsetMax = offMax;
            return rt;
        }

        private RectTransform Panel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax; rt.pivot = pivot; rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.color = PanelColor; img.sprite = WhiteSprite;
            return rt;
        }

        private Text Label(Transform parent, string name, string text, int size, TextAnchor anchor, Vector2 pos, Vector2 boxSize, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = boxSize;
            var t = go.GetComponent<Text>();
            t.font = _font; t.fontSize = size; t.alignment = anchor; t.color = color; t.text = text; t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Truncate;
            return t;
        }

        private Image Bar(Transform parent, string name, Vector2 pos, Vector2 size, Color fill)
        {
            var bg = new GameObject(name + "Bg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var rt = (RectTransform)bg.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var bgi = bg.GetComponent<Image>(); bgi.color = new Color(0f, 0f, 0f, 0.7f); bgi.raycastTarget = false; bgi.sprite = WhiteSprite;
            var f = new GameObject(name, typeof(RectTransform), typeof(Image));
            f.transform.SetParent(bg.transform, false);
            var frt = (RectTransform)f.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(1, 1); frt.offsetMax = new Vector2(-1, -1);
            var img = f.GetComponent<Image>(); img.color = fill; img.raycastTarget = false; img.sprite = WhiteSprite;
            img.type = Image.Type.Filled; img.fillMethod = Image.FillMethod.Horizontal; img.fillAmount = 1f;
            return img;
        }

        private Button MakeButton(Transform parent, string name, Vector2 pos, Vector2 size, Action onClick)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var img = go.GetComponent<Image>(); img.color = ObsidianFill; img.sprite = WhiteSprite;
            go.AddComponent<Outline>().effectColor = new Color(0.45f, 0.80f, 1f, 0.50f);
            var b = go.GetComponent<Button>();
            var cb = b.colors; cb.highlightedColor = new Color(1.30f, 1.32f, 1.48f); cb.pressedColor = new Color(0.80f, 0.90f, 1f); b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        private static string UpkeepBandLoc(int band)
        {
            switch (band)
            {
                case 0: return LocOr7("hud.upkeep_none", "NONE", "LIVRE", "LIVRE", "无", "AUCUN", "KEINE", "بلا");
                case 1: return LocOr7("hud.upkeep_low", "LOW", "BAIXO", "BAIXO", "低", "BAS", "NIEDRIG", "منخفض");
                default: return LocOr7("hud.upkeep_high", "HIGH", "ALTO", "ALTO", "高", "ÉLEVÉ", "HOCH", "مرتفع");
            }
        }

        private static string MenuButtonLabel() =>
            LocOr7("hud.menu", "MENU [ESC]", "MENU [ESC]", "MENU [ESC]", "菜单 [ESC]", "MENU [ESC]", "MENÜ [ESC]", "القائمة [ESC]");

        private static string OrbitalWord() =>
            LocOr7("cmd.orbital", "Orbital", "Orbital", "Orbital", "轨道", "Orbital", "Orbital", "مداري").ToUpperInvariant();

        private static string QuickBuildWord() =>
            LocOr7("cmd.build", "Build", "Construir", "Construir", "建造", "Construire", "Bauen", "بناء").ToUpperInvariant();

        private static string IdleWorkersText(int n) =>
            LocFormat7("hud.idle_chip", "Idle: {0} [.]", "Ociosos: {0} [.]", "Ociosos: {0} [.]", "空闲：{0} [.]", "Inactifs : {0} [.]", "Untätig: {0} [.]", "خاملون: {0} [.]", n);

        private string ArmyCountText(int n)
        {
            string keyHint = _lastActiveHeroCount >= 4 ? "[Z]" : "[F4/Z]";
            return LocFormat7("hud.army_chip", "{0} Army: {1}", "{0} Exército: {1}", "{0} Exército: {1}", "{0} 军队：{1}", "{0} Armée : {1}", "{0} Armee: {1}", "{0} الجيش: {1}", keyHint, n);
        }

        private static string UnderAttackChipText(int count) =>
            count > 1
                ? LocFormat7("hud.under_attack_multi", "UNDER ATTACK ({0}) [Space]", "SOB ATAQUE ({0}) [Space]", "SOB ATAQUE ({0}) [Space]", "遭受攻击 ({0}) [Space]", "ATTAQUÉ ({0}) [Space]", "ANGRIFF ({0}) [Space]", "تحت الهجوم ({0}) [Space]", count)
                : LocOr7("hud.under_attack_chip", "UNDER ATTACK [Space]", "SOB ATAQUE [Space]", "SOB ATAQUE [Space]", "遭受攻击 [Space]", "ATTAQUÉ [Space]", "ANGRIFF [Space]", "تحت الهجوم [Space]");

        private static string SupplyFullText() =>
            LocOr7("hud.supply_full", "SUPPLY FULL!", "SUPRIMENTO CHEIO!", "SUPRIMENTO CHEIO!", "补给已满！", "RAVIT. PLEIN !", "VERSORGUNG VOLL!", "الإمداد ممتلئ!");

        private static string QueueCancelTooltipText(string itemName, int pct) =>
            LocFormat7("hud.queue_cancel_tip",
                "<b>{0}</b> ({1}%)\nClick to cancel and refund.",
                "<b>{0}</b> ({1}%)\nClique para cancelar e reembolsar.",
                "<b>{0}</b> ({1}%)\nClique para cancelar e reembolsar.",
                "<b>{0}</b> ({1}%)\n点击取消并返还资源。",
                "<b>{0}</b> ({1} %)\nCliquez pour annuler et rembourser.",
                "<b>{0}</b> ({1} %)\nKlicken zum Abbrechen & Erstatten.",
                "<b>{0}</b> ({1}%)\nانقر للإلغاء والاسترداد.",
                itemName, pct);

        private static string ConquestBarLabel(int idx, int totalGroundClasses)
        {
            switch (idx)
            {
                case 0: return "[U] " + LocOr7("modal.upgrades", "Upgrades", "Melhorias", "Melhorias", "升级项", "Améliorations", "Verbesserungen", "الترقيات").ToUpperInvariant();
                case 1: return LocFormat7("hud.bar_classes", "[T] CLASSES ({0})", "[T] CLASSES ({0})", "[T] CLASSES ({0})", "[T] 职业 ({0})", "[T] CLASSES ({0})", "[T] KLASSEN ({0})", "[T] الفئات ({0})", totalGroundClasses);
                case 2: return LocOr7("hud.bar_monships", "[N] MONSTERS/SHIPS", "[N] MONSTROS/NAVES", "[N] MONSTROS/NAVES", "[N] 怪物/星舰", "[N] MONSTRES/VAIS.", "[N] MONSTER/SCHIFFE", "[N] الوحوش/السفن");
                case 3: return LocOr7("hud.bar_techtree", "[K] TECH TREE", "[K] ÁRVORE TECH", "[K] ÁRVORE TECH", "[K] 科技树", "[K] ARBRE TECH", "[K] TECH-BAUM", "[K] شجرة التقنية");
                case 4: return "[I] " + LocOr7("archon.title", "Archon Base", "Base Arconde", "Base Arconde", "执政官基地", "Base Archonte", "Archon-Basis", "قاعدة الأركون").ToUpperInvariant();
                default: return LocOr7("hud.bar_bestiary", "[L] BESTIARY", "[L] BESTIÁRIO", "[L] BESTIÁRIO", "[L] 图鉴", "[L] BESTIAIRE", "[L] BESTIARIUM", "[L] سجل الوحوش");
            }
        }

        private static string RelayWord() => LocOr7("tactical.relay", "RELAY", "RELÉ", "RELÉ", "中继站", "RELAIS", "RELAIS", "مرحل");
        private static string RelayShortName(int index)
        {
            switch (index)
            {
                case 0: return LocOr7("tactical.alpha", "ALPHA", "ALFA", "ALFA", "阿尔法", "ALPHA", "ALPHA", "ألفا");
                case 1: return LocOr7("tactical.beta", "BETA", "BETA", "BETA", "贝塔", "BÊTA", "BETA", "بيتا");
                case 2: return LocOr7("tactical.gamma", "GAMMA", "GAMA", "GAMA", "伽马", "GAMMA", "GAMMA", "غاما");
                case 3: return LocOr7("tactical.delta", "DELTA", "DELTA", "DELTA", "德尔塔", "DELTA", "DELTA", "دلتا");
                default: return "#" + (index + 1);
            }
        }
        private static string MusicLabelText() => LocOr7("hud.music", "Music", "Música", "Música", "音乐", "Musique", "Musik", "الموسيقى");
        private static string RelayOwnerNeutral() => LocOr7("tactical.neutral", "NEUTRAL", "NEUTRO", "NEUTRO", "中立", "NEUTRE", "NEUTRAL", "محايد");
        private static string RelayOwnerContest() => LocOr7("tactical.contested", "CONTEST", "DISPUTA", "DISPUTA", "争夺中", "CONTESTÉ", "UMKÄMPFT", "متنازع");
        private static string RelayOwnerArchon() => LocOr7("tactical.archon", "ARCHON", "ARCONDE", "ARCONDE", "执政官", "ARCHONTE", "ARCHON", "أركون");

        private static string AttackMoveBtnLabel(bool active) => active
            ? LocOr7("tactical.atk_on", "[A] ATK: ON", "[A] ATQ: ATIVO", "[A] ATQ: ATIVO", "[A] 攻移：开", "[A] ATQ : ACTIF", "[A] ANGR: EIN", "[A] هجوم: تشغيل")
            : LocOr7("tactical.atk_move", "[A] ATK-MOVE", "[A] ATQ-MOVER", "[A] ATQ-MOVER", "[A] 移动攻击", "[A] ATQ-DÉPL.", "[A] ANGR-BEW.", "[A] هجوم وتحرك");

        private static string CmdPrevLabel() => "< " + LocOr7("hud.prev", "Prev", "Anterior", "Anterior", "上一个", "Préc.", "Zurück", "السابق").ToUpperInvariant();
        private static string CmdNextLabel() => LocOr7("hud.next", "Next", "Próximo", "Seguinte", "下一个", "Suiv.", "Weiter", "التالي").ToUpperInvariant() + " >";
        private static string GlobalQueueTitleText() => LocOr7(
            "hud.gq_title",
            "GLOBAL QUEUE (RMB=CANCEL)",
            "FILA GLOBAL (DIR=CANC.)",
            "FILA GLOBAL (DIR=CANC.)",
            "全局队列 (右键取消)",
            "FILE GLOBALE (CD=ANNUL.)",
            "GLOB. SCHLANGE (RM=ABBR.)",
            "قائمة الإنتاج (يمين=إلغاء)");
        private static string GlobalQueueEmptyText() => LocOr7(
            "hud.gq_empty",
            "No active orders.",
            "Nenhuma ordem ativa.",
            "Nenhuma ordem ativa.",
            "当前无进行中命令。",
            "Aucun ordre actif.",
            "Keine aktiven Befehle.",
            "لا توجد أوامر نشطة.");

        public void SetActiveHeroCount(int activeHeroCount)
        {
            int clamped = Mathf.Clamp(activeHeroCount, 0, MaxHeroCards);
            bool crossedF4 = (_lastActiveHeroCount >= 4) != (clamped >= 4);
            RepositionGlobalQueueBar(clamped);
            if (crossedF4 && _armyText != null)
                _armyText.text = ArmyCountText(_lastArmyCount);
        }

        private void RepositionGlobalQueueBar(int activeHeroCount)
        {
            if (_globalQueueBar == null) return;
            int clamped = Mathf.Clamp(activeHeroCount, 0, MaxHeroCards);
            _lastActiveHeroCount = clamped;
            float heroScale = _lastHeroScale > 0.1f ? _lastHeroScale : 1f;
            float topOffset = Mathf.Max(50f, _lastTopH + 8f);
            float y = -topOffset - clamped * HeroCardStepY * heroScale - (clamped > 0 ? 6f * heroScale : 0f);
            _globalQueueBar.localScale = new Vector3(heroScale, heroScale, 1f);
            _globalQueueBar.anchoredPosition = new Vector2(12f, y);
            ClampGlobalQueueHeight(_lastLayoutH > 100f ? _lastLayoutH : (Root != null && Root.rect.height > 100f ? Root.rect.height : 1080f));
        }

        private void ClampGlobalQueueHeight(float rootH)
        {
            if (_globalQueueBar == null) return;
            float heroScale = _lastHeroScale > 0.1f ? _lastHeroScale : 1f;
            float queueTop = Mathf.Abs(_globalQueueBar.anchoredPosition.y);
            float dockH = 24f + 224f * _lastBotScale + 6f;
            float availUnscaled = (rootH - queueTop - dockH) / heroScale;
            float maxH = Mathf.Max(64f, availUnscaled);
            float targetH = Mathf.Min(236f, maxH);
            _globalQueueBar.sizeDelta = new Vector2(HeroCardBaseWidth, targetH);
            ApplyGlobalQueueRowVisibility();
        }

        private void ApplyGlobalQueueRowVisibility()
        {
            if (_globalQueueBar == null) return;
            float barH = _globalQueueBar.sizeDelta.y;
            int count = _globalQueueItems.Count;
            bool hasAny = count > 0;
            if (_globalQueueEmptyTxt != null) _globalQueueEmptyTxt.gameObject.SetActive(!hasAny && barH >= 64f);
            if (_globalQueueScroll != null) _globalQueueScroll.gameObject.SetActive(hasAny);

            EnsureGlobalQueueRows(count);
            if (_globalQueueContent != null)
            {
                float contentH = Mathf.Max(0f, count * 34f + 4f);
                _globalQueueContent.sizeDelta = new Vector2(0f, contentH);
            }
            for (int i = 0; i < _globalQueueRows.Count; i++)
            {
                var row = _globalQueueRows[i];
                bool show = i < count;
                if (row.go.activeSelf != show) row.go.SetActive(show);
            }
            UpdateGlobalQueueOverflowBadge();
        }

        private void UpdateGlobalQueueOverflowBadge()
        {
            if (_globalQueueOverflowPill == null || _globalQueueOverflowTxt == null || _globalQueueBar == null) return;
            int count = _globalQueueItems.Count;
            float vpH = _globalQueueScroll != null && _globalQueueScroll.viewport != null && _globalQueueScroll.viewport.rect.height > 10f
                ? _globalQueueScroll.viewport.rect.height
                : Mathf.Max(0f, _globalQueueBar.sizeDelta.y - 30f);
            int visibleFit = Mathf.Max(0, Mathf.FloorToInt((vpH + 2f) / 34f));
            int hidden = Mathf.Max(0, count - visibleFit);
            bool showPill = hidden > 0;
            if (_globalQueueOverflowPill.activeSelf != showPill)
                _globalQueueOverflowPill.SetActive(showPill);
            if (showPill)
                _globalQueueOverflowTxt.text = $"+{hidden}";
        }

        private void ApplyResponsiveLayout(float rootW, float rootH)
        {
            if (rootW < 100f || rootH < 100f) return;
            _lastLayoutW = rootW;
            _lastLayoutH = rootH;

            bool compact = rootW < CompactLayoutBreakpoint;

            // TopBar: base 1716px, nunca corta em <1435px ou 4:3
            float topScale = Mathf.Clamp((rootW - 16f) / TopBarBaseWidth, 0.52f, 1f);
            if (_topBar != null)
            {
                _topBar.localScale = new Vector3(topScale, topScale, 1f);
                _topBar.anchoredPosition = new Vector2(0f, -4f);
            }
            float topH = 46f * topScale;
            _lastTopH = topH;

            // Escala suave dos Hero cards + GlobalQueue em telas <1435px ou baixas (<820px)
            float heroScale = (compact || rootH < 820f)
                ? Mathf.Clamp(Mathf.Min(rootW / CompactLayoutBreakpoint, rootH / 820f), 0.72f, 1f)
                : 1f;
            _lastHeroScale = heroScale;
            float heroTop = Mathf.Max(50f, topH + 8f);
            for (int hi = 0; hi < _heroCards.Count; hi++)
            {
                var hb = _heroCards[hi].btn;
                if (hb == null) continue;
                var hrt = (RectTransform)hb.transform;
                hrt.localScale = new Vector3(heroScale, heroScale, 1f);
                hrt.anchoredPosition = new Vector2(12f, -heroTop - hi * HeroCardStepY * heroScale);
            }

            // ConquestBar & TacticalBar: em >=1435px respeitam RightRailReserve; em <1435px usam faixa [heroLeft .. rootW-12] acima do tutorial (-138px)
            float heroLeftClear = 12f + HeroCardBaseWidth * heroScale + (compact ? 8f : 12f);
            float cqY = -4f - topH - 4f;
            float rightBound = compact ? (rootW - 12f) : (rootW - RightRailReserve);
            float availMid = Mathf.Max(360f, rightBound - heroLeftClear);
            float midCenterOffset = (heroLeftClear + rightBound - (compact ? 0f : 4f)) * 0.5f - rootW * 0.5f;

            float cqScale = Mathf.Clamp(availMid / ConquestBarBaseWidth, 0.42f, 1f);
            if (_conquestBar != null)
            {
                _conquestBar.localScale = new Vector3(cqScale, cqScale, 1f);
                _conquestBar.anchoredPosition = new Vector2(midCenterOffset, cqY);
            }
            float cqH = 38f * cqScale;

            float tacY = cqY - cqH - 4f;
            float tacBaseW = Mathf.Max(DefaultTacticalBarBaseWidth, _lastTacBaseWidth);
            float tacScale = Mathf.Clamp(availMid / tacBaseW, 0.42f, 1f);
            if (_tacticalBar != null)
            {
                _tacticalBar.localScale = new Vector3(tacScale, tacScale, 1f);
                _tacticalBar.anchoredPosition = new Vector2(midCenterOffset, tacY);
            }
            float tacH = 36f * tacScale;
            _lastTacBottom = Mathf.Abs(tacY) + tacH;

            // Popup de musica abaixo do TopBar
            if (_musicPopup != null)
                _musicPopup.anchoredPosition = new Vector2(-16f, -Mathf.Max(50f, topH + 8f));

            // Chips de status: >=1435px no canto direito acima do tutorial; <1435px abaixo da TacticalBar (sem colidir com tutorial se ativo)
            bool tutActive = _cachedTnTutorialCardRt != null && _cachedTnTutorialCardRt.gameObject.activeInHierarchy;
            float chipScale = compact ? Mathf.Clamp(rootW / CompactLayoutBreakpoint, 0.72f, 1f) : 1f;
            float chipY = compact ? -(_lastTacBottom + 4f) : -Mathf.Max(54f, topH + 8f);
            float uaRight = compact && tutActive ? -(RightRailReserve + 12f) : (compact ? -12f : -16f);
            float popRight = uaRight - (216f * chipScale);
            if (_underAttackChip != null)
            {
                _underAttackChip.localScale = new Vector3(chipScale, chipScale, 1f);
                _underAttackChip.anchoredPosition = new Vector2(uaRight, chipY);
            }
            if (_popCapWarnChip != null)
            {
                _popCapWarnChip.localScale = new Vector3(chipScale, chipScale, 1f);
                _popCapWarnChip.anchoredPosition = new Vector2(popRight, chipY);
            }

            // Hazard banner & Alertas alinhados no vao livre abaixo de TerraNovaEnemyBaseBar / chips
            float hazY = -Mathf.Max(compact ? 148f : 184f, _lastTacBottom + (compact ? 40f : 52f));
            float alertAvailW = compact ? Mathf.Max(320f, rootW - heroLeftClear - 16f) : availMid;
            if (_hazardBanner != null)
            {
                float hw = Mathf.Min(640f, alertAvailW);
                _hazardBanner.sizeDelta = new Vector2(hw, 34f);
                _hazardBanner.anchoredPosition = new Vector2(midCenterOffset, hazY);
            }
            float alertW = Mathf.Min(1040f, alertAvailW);
            float alertStartY = hazY - 40f;
            for (int i = 0; i < _alerts.Count; i++)
            {
                if (_alerts[i] == null) continue;
                var rt = _alerts[i].rectTransform;
                rt.sizeDelta = new Vector2(alertW, 30f);
                rt.anchoredPosition = new Vector2(midCenterOffset, alertStartY - i * 29f);
            }

            // BottomBar subpanels: untouched at 16:9 (>=1680px), cleanly separated at <1435px and 4:3
            float botScale = Mathf.Clamp((rootW - 48f) / 1336f, 0.48f, 1f);
            _lastBotScale = botScale;
            float dockHeight = 24f + 224f * botScale;
            if (_bottomBar != null)
            {
                _bottomBar.offsetMin = new Vector2(0f, 0f);
                _bottomBar.offsetMax = new Vector2(0f, dockHeight);
            }
            if (_miniFrame != null)
                _miniFrame.localScale = new Vector3(botScale, botScale, 1f);
            if (_commandCard != null)
                _commandCard.localScale = new Vector3(botScale, botScale, 1f);
            if (_cmdPageBar != null)
            {
                _cmdPageBar.localScale = new Vector3(botScale, botScale, 1f);
                _cmdPageBar.anchoredPosition = new Vector2(-12f, 12f + 224f * botScale + 4f);
            }
            if (_selectionPanel != null)
            {
                _selectionPanel.localScale = new Vector3(botScale, botScale, 1f);
                float selX;
                if (rootW >= 1680f)
                {
                    selX = -150f;
                }
                else
                {
                    float miniRight = 12f + 224f * botScale;
                    float cmdLeft = rootW - 12f - 352f * botScale;
                    selX = (miniRight + cmdLeft) * 0.5f - rootW * 0.5f;
                }
                _selectionPanel.anchoredPosition = new Vector2(selX, 12f);
            }

            if (_centerHint != null)
            {
                var crt = _centerHint.rectTransform;
                crt.sizeDelta = new Vector2(Mathf.Min(960f, rootW - 48f), 34f);
                float minHintY = dockHeight + 42f;
                float targetHintY = rootH >= 900f ? Mathf.Max(minHintY, 362f) : minHintY;
                crt.anchoredPosition = new Vector2(compact ? 0f : -40f, targetHintY);
            }

            // Reposiciona e limita GlobalQueueBar para nunca invadir MinimapFrame
            RepositionGlobalQueueBar(Mathf.Max(0, _lastActiveHeroCount));

            // Clamp modal footprint cleanly inside viewport at any aspect ratio
            if (_modal != null)
                _modal.sizeDelta = new Vector2(Mathf.Min(880f, rootW - 40f), Mathf.Min(560f, rootH - 40f));

            // Invalida cache de layout do tooltip para recomputar no proximo frame
            _lastTooltipRootW = -1f;
        }

        private void RefreshStaticLocalization()
        {
            _lastLang = ActiveLang;
            if (_menuTxt != null) _menuTxt.text = MenuButtonLabel();
            if (_quickBuildTxt != null) _quickBuildTxt.text = "[B] " + QuickBuildWord();
            if (_cmdPrevTxt != null) _cmdPrevTxt.text = CmdPrevLabel();
            if (_cmdNextTxt != null) _cmdNextTxt.text = CmdNextLabel();
            if (_globalQueueTitleTxt != null) _globalQueueTitleTxt.text = GlobalQueueTitleText();
            if (_globalQueueEmptyTxt != null) _globalQueueEmptyTxt.text = GlobalQueueEmptyText();
            if (_musicPopupTitleTxt != null) _musicPopupTitleTxt.text = MusicLabelText();
            if (_popCapWarnTxt != null) _popCapWarnTxt.text = SupplyFullText();
            if (_underAttackTxt != null) _underAttackTxt.text = UnderAttackChipText(_lastUnderAttackCount);
            for (int i = 0; i < _conquestBarBtnTexts.Count; i++)
                if (_conquestBarBtnTexts[i] != null) _conquestBarBtnTexts[i].text = ConquestBarLabel(i, _totalGroundClasses);
            _hasBadgeCache = false;
            _lastTooltipText = null;
            if (_hasWaveState)
                SetWaveStatus(_lastWaveActive, _lastWaveNum, _lastWaveSec, _lastWaveLane);
            if (_hasResourcesState)
                SetResources(_lastMinerals, _lastMetals, _lastOrganic, _lastSupplyUsed, _lastSupplyCap, _lastSeconds, _lastIdleWorkers, _lastArmyCount, _lastUpkeepMult, _lastUpkeepBandLabel);
            if (_hasTacticalState && _lastTacticalSim != null)
                SetTacticalStatus(_lastTacticalSim, _lastTacticalHuman, _lastTacticalSel, _lastAtkMoveActive, _lastOrbitalArmed);
            if (_globalQueueItems.Count > 0)
                RefreshGlobalQueueLabels();
            if (_showingNothing)
                ShowNothing();
            RenderCommandPage();
        }

        private Text AddConquestBarBtn(Transform parent, string name, float x, float width, string iconPath, string label, Color textColor, Action onClick)
        {
            var btn = MakeButton(parent, name, new Vector2(x, -4f), new Vector2(width, 30f), onClick);
            var ol = btn.GetComponent<Outline>();
            if (ol != null) ol.effectColor = new Color(textColor.r, textColor.g, textColor.b, 0.55f);
            AddCardSlotFrame(btn.transform, 0.45f);
            AddHudIcon((RectTransform)btn.transform, "Icon", iconPath, new Vector2(7f, -6f), 18f);
            var txt = Label((RectTransform)btn.transform, "Txt", label, 12, TextAnchor.MiddleCenter, new Vector2(24f, 0f), new Vector2(width - 28f, 30f), textColor);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 10;
            txt.resizeTextMaxSize = 12;
            return txt;
        }

        public void SetWaveStatus(bool active, int nextWaveNum, float secondsLeft, string laneLabel)
        {
            _hasWaveState = true;
            _lastWaveActive = active;
            _lastWaveNum = nextWaveNum;
            _lastWaveSec = secondsLeft;
            _lastWaveLane = laneLabel ?? "";
            if (_waveBadge == null) return;
            int sec = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft));
            _waveBadge.text = active
                ? $"{LocOr7("hud.wave", "Wave", "Onda", "Vaga", "波次", "Vague", "Welle", "موجة")} #{nextWaveNum} ({sec}s | {_lastWaveLane})"
                : LocOr7("hud.waves_manual", "Waves: Manual", "Ondas: Manual", "Vagas: Manual", "波次：手动", "Vagues : Manuel", "Wellen: Manuell", "الموجات: يدوي");
        }

        private static string ResolveLocalizedQueueItemName(SquadGlobalQueueItem item)
        {
            if (item == null) return "";
            if (!string.IsNullOrEmpty(item.ItemId))
            {
                string key = (item.IsUpgrade ? "upg." : "unit.") + item.ItemId;
                const string sentinel = "\u0001";
                string loc = ConquestLocalization.Get(ActiveLang, key, sentinel, sentinel);
                if (!string.Equals(loc, sentinel, StringComparison.Ordinal))
                    return loc;
            }
            if (!string.IsNullOrEmpty(item.ItemNamePt))
                return LocalizationCatalog.TranslateText(item.ItemNamePt, ActiveLang);
            return item.ItemId ?? "";
        }

        private void RefreshGlobalQueueLabels()
        {
            for (int i = 0; i < _globalQueueRows.Count && i < _globalQueueItems.Count; i++)
            {
                var item = _globalQueueItems[i];
                _globalQueueRows[i].label.text = $"{ResolveLocalizedQueueItemName(item)} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)";
            }
        }

        public void SetGlobalProductionQueue(List<SquadGlobalQueueItem> items)
        {
            _globalQueueItems.Clear();
            if (items != null) _globalQueueItems.AddRange(items);
            EnsureGlobalQueueRows(_globalQueueItems.Count);
            for (int i = 0; i < _globalQueueItems.Count; i++)
            {
                var row = _globalQueueRows[i];
                var item = _globalQueueItems[i];
                row.label.text = $"{ResolveLocalizedQueueItemName(item)} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)";
                row.fill.fillAmount = Mathf.Clamp01(item.Progress01);
            }
            ApplyGlobalQueueRowVisibility();
        }

        public void SetTacticalStatus(
            SquadBattleSim sim,
            SquadFaction human,
            SquadSelection selection,
            bool attackMoveActive,
            bool orbitalStrikeArmed)
        {
            if (sim == null) return;
            _hasTacticalState = true;
            _lastTacticalSim = sim;
            _lastTacticalHuman = human;
            _lastTacticalSel = selection;
            _lastAtkMoveActive = attackMoveActive;
            _lastOrbitalArmed = orbitalStrikeArmed;

            // Reseta paginacao de comandos e multi-selecao assim que a selecao muda
            if (selection != null && selection.Version != _lastCmdSelVersion)
            {
                _lastCmdSelVersion = selection.Version;
                _cmdPage = 0;
                _multiPage = 0;
                RenderCommandPage();
            }

            // Mantem botao de Pausa sincronizado quando a simulacao e pausada externamente (ex.: modal)
            if (OnPauseToggled == null && sim.Paused != _isGamePaused)
                SetMatchClockControls(_currentGameSpeed, sim.Paused);

            string relayWord = RelayWord();
            // 1. Indicadores dinamicos de Reles Taticos (suporta 2, 3, 4+ reles sem cortar!)
            int relayCount = sim.Relays != null ? sim.Relays.Count : 0;
            EnsureRelayChipCount(relayCount);
            if (relayCount != _lastVisibleRelayCount)
                LayoutTacticalBar(relayCount);
            for (int i = 0; i < _relayBg.Count; i++)
            {
                if (_relayBg[i] == null || _relayTxt[i] == null) continue;
                bool exists = i < relayCount;
                _relayBg[i].gameObject.SetActive(exists);
                if (!exists) continue;
                var r = sim.Relays[i];
                string shortName = RelayShortName(i);
                string ownerLabel;
                Color bg, txtCol, borderCol;
                if (r.Contested)
                {
                    ownerLabel = RelayOwnerContest();
                    bg = new Color(0.14f, 0.09f, 0.02f, 0.96f);
                    txtCol = new Color(1f, 0.85f, 0.42f);
                    borderCol = new Color(1f, 0.78f, 0.25f, 0.92f);
                }
                else if (r.Owner == human)
                {
                    ownerLabel = "ANU";
                    bg = new Color(0.03f, 0.12f, 0.09f, 0.96f);
                    txtCol = new Color(0.45f, 1f, 0.78f);
                    borderCol = new Color(0.32f, 0.96f, 0.68f, 0.88f);
                }
                else if (r.Owner != SquadFaction.Neutral)
                {
                    ownerLabel = RelayOwnerArchon();
                    bg = new Color(0.14f, 0.03f, 0.05f, 0.96f);
                    txtCol = new Color(1f, 0.56f, 0.62f);
                    borderCol = new Color(1f, 0.34f, 0.40f, 0.88f);
                }
                else
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(r.CaptureProgress01) * 100f);
                    ownerLabel = pct > 0 ? $"{pct}%" : RelayOwnerNeutral();
                    bg = ObsidianFill;
                    txtCol = GoldText;
                    borderCol = new Color(0.90f, 0.74f, 0.36f, 0.68f);
                }
                _relayBg[i].color = bg;
                var rol = i < _relayOutline.Count ? _relayOutline[i] : _relayBg[i].GetComponent<Outline>();
                if (rol != null) rol.effectColor = borderCol;
                _relayTxt[i].color = txtCol;
                _relayTxt[i].text = $"{relayWord} {shortName}: {ownerLabel}";
            }

            // 2. Botao/Cooldown de Ataque Orbital [O]
            if (_orbitalBg != null && _orbitalTxt != null)
            {
                bool ready = sim.CanCallOrbitalStrike(human);
                float rem = sim.GetOrbitalStrikeCooldownRemaining(human);
                string orbWord = OrbitalWord();
                var ool = _orbitalBg.GetComponent<Outline>();
                if (orbitalStrikeArmed)
                {
                    _orbitalBg.color = new Color(0.04f, 0.14f, 0.18f, 0.98f);
                    if (ool != null) ool.effectColor = new Color(1f, 0.92f, 0.45f, 0.98f);
                    _orbitalTxt.color = new Color(1f, 0.96f, 0.56f);
                    _orbitalTxt.text = LocOr7("tactical.orbital_targeting", "[O] TARGETING", "[O] MIRA ATIVA", "[O] MIRA ATIVA", "[O] 瞄准中", "[O] CIBLAGE", "[O] ZIELEN", "[O] تصويب");
                }
                else if (ready)
                {
                    _orbitalBg.color = ObsidianFill;
                    if (ool != null) ool.effectColor = new Color(0.45f, 0.96f, 1f, 0.85f);
                    _orbitalTxt.color = new Color(0.45f, 0.96f, 1f);
                    string readyWord = LocOr7("tactical.orbital_ready", "READY", "PRONTO", "PRONTO", "就绪", "PRÊT", "BEREIT", "جاهز");
                    _orbitalTxt.text = $"[O] {orbWord}: {readyWord}";
                }
                else
                {
                    _orbitalBg.color = ObsidianFill;
                    if (ool != null) ool.effectColor = new Color(0.45f, 0.52f, 0.65f, 0.42f);
                    _orbitalTxt.color = new Color(0.62f, 0.68f, 0.78f);
                    _orbitalTxt.text = $"[O] {orbWord}: {Mathf.CeilToInt(rem)}s";
                }
            }

            // 3. Indicador de modo Attack-Move [A]
            if (_attackMoveBg != null && _attackMoveTxt != null)
            {
                var aol = _attackMoveBg.GetComponent<Outline>();
                _attackMoveBg.color = attackMoveActive
                    ? new Color(0.18f, 0.05f, 0.04f, 0.98f)
                    : ObsidianFill;
                if (aol != null) aol.effectColor = attackMoveActive
                    ? new Color(1f, 0.62f, 0.28f, 0.98f)
                    : new Color(1f, 0.58f, 0.30f, 0.58f);
                _attackMoveTxt.color = attackMoveActive
                    ? new Color(1f, 0.92f, 0.62f)
                    : new Color(1f, 0.72f, 0.45f);
                _attackMoveTxt.text = AttackMoveBtnLabel(attackMoveActive);
            }

            // 4. 10 Badges de Grupos de Controle [1..9, 0] - obsidiana + borda luminosa
            if (selection != null)
            {
                for (int gi = 0; gi < ControlGroupCount; gi++)
                {
                    if (_groupBg[gi] == null || _groupTxt[gi] == null) continue;
                    int groupNum = gi < 9 ? gi + 1 : 0;
                    int cnt = selection.Group(groupNum).Count;
                    _groupBg[gi].color = ObsidianFill;
                    if (_groupOutline[gi] != null)
                        _groupOutline[gi].effectColor = cnt > 0
                            ? new Color(0.45f, 0.88f, 1f, 0.85f)
                            : new Color(0.32f, 0.40f, 0.52f, 0.36f);
                    _groupTxt[gi].color = cnt > 0 ? GoldText : new Color(0.55f, 0.62f, 0.74f);
                    _groupTxt[gi].text = $"{groupNum}:{cnt}";
                }
            }

            // 5. Chip persistente clicavel Under-Attack [Space]
            if (_underAttackChip != null && _underAttackTxt != null)
            {
                int recentAlerts = 0;
                if (sim.UnderAttackAlerts != null)
                {
                    for (int i = 0; i < sim.UnderAttackAlerts.Count; i++)
                    {
                        if (sim.Time - sim.UnderAttackAlerts[i].Time <= 35f)
                            recentAlerts++;
                    }
                }
                _lastUnderAttackCount = recentAlerts;
                bool showUa = recentAlerts > 0 && !sim.IsOver;
                if (_underAttackChip.gameObject.activeSelf != showUa)
                    _underAttackChip.gameObject.SetActive(showUa);
                if (showUa)
                    _underAttackTxt.text = UnderAttackChipText(recentAlerts);
            }

            // 6. Banner de alerta de Perigo de Bioma
            if (_hazardBanner != null && _hazardBannerTxt != null)
            {
                bool showHazard = sim.BiomeHazardTelegraphActive && sim.ActiveHazardKind != SquadBiomeHazardKind.None;
                _hazardBanner.gameObject.SetActive(showHazard);
                if (showHazard)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                    bool isCryo = sim.ActiveHazardKind == SquadBiomeHazardKind.CryoStorm;
                    _hazardBannerBorder.color = isCryo
                        ? Color.Lerp(new Color(0.03f, 0.08f, 0.14f, 0.94f), new Color(0.05f, 0.16f, 0.24f, 0.96f), pulse)
                        : Color.Lerp(new Color(0.14f, 0.04f, 0.03f, 0.94f), new Color(0.26f, 0.07f, 0.03f, 0.96f), pulse);
                    if (_hazardBannerOutline != null)
                        _hazardBannerOutline.effectColor = isCryo
                            ? new Color(0.38f, 0.88f, 1f, 0.95f)
                            : new Color(1f, 0.48f, 0.18f, 0.95f);
                    _hazardBannerTxt.color = isCryo
                        ? new Color(0.76f, 0.96f, 1f)
                        : new Color(1f, 0.86f, 0.56f);
                    string hName = HazardNameLoc(sim.ActiveHazardKind);
                    string tStr = sim.BiomeHazardTelegraphRemaining.ToString("0.0");
                    _hazardBannerTxt.text = LocFormat7(
                        "hazard.banner_fmt",
                        "[BIOME HAZARD] {0} in {1}s!",
                        "[PERIGO DE BIOMA] {0} em {1}s!",
                        "[PERIGO DE BIOMA] {0} em {1}s!",
                        "[生态危机] {0} 将在 {1}秒后袭来！",
                        "[DANGER BIOME] {0} dans {1}s !",
                        "[BIOM-GEFAHR] {0} in {1}s!",
                        "[خطر حيوي] {0} خلال {1}ث!",
                        hName, tStr);
                }
            }
        }

        public void SetMinimapRelays(IList<SquadControlRelay> relays, float worldSize, SquadFaction human)
        {
            if (MinimapRect == null || relays == null || worldSize <= 0.01f) return;
            while (_minimapRelayDots.Count < relays.Count)
            {
                var go = new GameObject("MiniRelay" + _minimapRelayDots.Count, typeof(RectTransform), typeof(Image));
                go.transform.SetParent(MinimapRect, false);
                var rt = (RectTransform)go.transform;
                rt.anchorMin = rt.anchorMax = Vector2.zero;
                rt.pivot = new Vector2(0.5f, 0.5f);
                rt.sizeDelta = new Vector2(10f, 10f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var img = go.GetComponent<Image>();
                img.sprite = WhiteSprite;
                img.raycastTarget = false;
                go.AddComponent<Outline>().effectColor = Color.black;
                _minimapRelayDots.Add(img);
            }
            for (int i = 0; i < _minimapRelayDots.Count; i++)
            {
                var dot = _minimapRelayDots[i];
                bool active = i < relays.Count;
                dot.gameObject.SetActive(active);
                if (!active) continue;
                var r = relays[i];
                float u = Mathf.Clamp01(r.Pos.X / worldSize);
                float v = Mathf.Clamp01(r.Pos.Z / worldSize);
                var rect = MinimapRect.rect;
                dot.rectTransform.anchoredPosition = new Vector2(u * rect.width, v * rect.height);
                if (r.Contested)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f);
                    dot.color = Color.Lerp(new Color(1f, 0.86f, 0.25f), Color.white, pulse);
                }
                else if (r.Owner == human) dot.color = new Color(0.28f, 1f, 0.72f);
                else if (r.Owner != SquadFaction.Neutral) dot.color = new Color(1f, 0.26f, 0.36f);
                else dot.color = new Color(1f, 0.82f, 0.30f);
            }
        }

        private static string HazardNameLoc(SquadBiomeHazardKind kind)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse:
                    return LocOr7("hazard.magma", "MAGMA PULSE", "PULSO DE MAGMA", "PULSO DE MAGMA", "岩浆脉冲", "IMPULSION MAGMA", "MAGMAPULS", "نبضة صهارة");
                case SquadBiomeHazardKind.IonicTide:
                    return LocOr7("hazard.ionic", "IONIC TIDE", "MARÉ IÔNICA", "MARÉ IÓNICA", "离子潮汐", "MARÉE IONIQUE", "IONENFLUT", "مد أيوني");
                case SquadBiomeHazardKind.SporeStorm:
                    return LocOr7("hazard.spore", "SPORE STORM", "TEMPESTADE DE ESPOROS", "TEMPESTADE DE ESPOROS", "孢子风暴", "TEMPÊTE DE SPORES", "SPORENSTURM", "عاصفة أبواغ");
                case SquadBiomeHazardKind.AetherFissure:
                    return LocOr7("hazard.aether", "AETHER FISSURE", "FISSURA DE ÉTER", "FISSURA DE ÉTER", "以太裂隙", "FISSURE D'ÉTHER", "ÄTHERRISS", "صدع الأثير");
                case SquadBiomeHazardKind.CryoStorm:
                    return LocOr7("hazard.cryo", "CRYO STORM", "TEMPESTADE CRIOGÊNICA", "TEMPESTADE CRIOGÉNICA", "冰霜风暴", "TEMPÊTE CRYO", "KRYOSTURM", "عاصفة جليدية");
                default:
                    // Note: catalog key "hazard.anomaly" is a full alert banner sentence, so use short 7-language name inline.
                    return LocOr7("", "ANOMALY", "ANOMALIA", "ANOMALIA", "异常事件", "ANOMALIE", "ANOMALIE", "شذوذ");
            }
        }

        // ── Atualizacao (retrocompativel + novo overload com Organic & Upkeep!) ───

        public void SetResources(int minerals, int metals, int supplyUsed, int supplyCap, float seconds, int idleWorkers, int armyCount = 0)
        {
            bool upkeepEnabled = _lastTacticalSim != null && _lastTacticalSim.UpkeepEnabled;
            float upkeepMult = SquadCombatRules.UpkeepMultiplier(supplyUsed, upkeepEnabled);
            int bandIdx = SquadTechTreeAndCounterRules.UpkeepBandIndexFor(supplyUsed, upkeepEnabled);
            string bandLabel = upkeepEnabled
                ? $"{UpkeepBandLoc(bandIdx)} ({SquadTechTreeAndCounterRules.UpkeepBandLabelFor(supplyUsed)})"
                : UpkeepBandLoc(0);
            SetResources(minerals, metals, 0, supplyUsed, supplyCap, seconds, idleWorkers, armyCount, upkeepMult, bandLabel);
        }

        public void SetResources(int minerals, int metals, int organic, int supplyUsed, int supplyCap, float seconds, int idleWorkers, int armyCount, float upkeepMultiplier, string upkeepBandLabel)
        {
            _hasResourcesState = true;
            _lastMinerals = minerals;
            _lastMetals = metals;
            _lastOrganic = organic;
            _lastSupplyUsed = supplyUsed;
            _lastSupplyCap = supplyCap;
            _lastSeconds = seconds;
            _lastIdleWorkers = idleWorkers;
            _lastArmyCount = armyCount;
            _lastUpkeepMult = upkeepMultiplier;
            _lastUpkeepBandLabel = upkeepBandLabel ?? "";

            if (_minerals != null) _minerals.text = minerals.ToString();
            if (_metals != null) _metals.text = metals.ToString();
            if (_organic != null) _organic.text = organic.ToString();
            bool popFull = supplyCap > 0 && supplyUsed >= supplyCap;
            if (_supply != null)
            {
                _supply.text = $"{supplyUsed}/{supplyCap}";
                _supply.color = popFull ? new Color(1f, 0.42f, 0.42f) : Color.white;
            }
            if (_popCapWarnChip != null && _popCapWarnChip.gameObject.activeSelf != popFull)
                _popCapWarnChip.gameObject.SetActive(popFull);

            // Upkeep badge WC3 (obsidiana + borda verde 100%, ambar 70%, vermelho 40%; honra upkeepBandLabel quando fornecido)
            if (_upkeepTxt != null && _upkeepBg != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(upkeepMultiplier) * 100f);
                bool upkeepEnabled = _lastTacticalSim != null
                    ? _lastTacticalSim.UpkeepEnabled
                    : !(supplyUsed > 50 && upkeepMultiplier >= 0.99f);
                string iconName;
                Color bgCol, txtCol, borderCol;
                int bandIdx;
                if (upkeepMultiplier >= 0.99f)
                {
                    bandIdx = 0;
                    iconName = "icon_pc_upkeep_none";
                    bgCol = ObsidianFill;
                    txtCol = new Color(0.55f, 1f, 0.72f);
                    borderCol = new Color(0.32f, 0.92f, 0.56f, 0.85f);
                }
                else if (upkeepMultiplier >= 0.65f)
                {
                    bandIdx = 1;
                    iconName = "icon_pc_upkeep_low";
                    bgCol = new Color(0.11f, 0.08f, 0.02f, 0.95f);
                    txtCol = new Color(1f, 0.85f, 0.42f);
                    borderCol = new Color(0.98f, 0.76f, 0.26f, 0.90f);
                }
                else
                {
                    bandIdx = 2;
                    iconName = "icon_pc_upkeep_high";
                    bgCol = new Color(0.14f, 0.03f, 0.04f, 0.95f);
                    txtCol = new Color(1f, 0.56f, 0.60f);
                    borderCol = new Color(0.98f, 0.36f, 0.40f, 0.95f);
                }
                _upkeepBg.color = bgCol;
                var ol = _upkeepBg.GetComponent<Outline>();
                if (ol != null) ol.effectColor = borderCol;
                _upkeepTxt.color = txtCol;
                if (!string.IsNullOrWhiteSpace(upkeepBandLabel))
                {
                    _upkeepTxt.text = $"{pct}% {upkeepBandLabel.Trim()}";
                }
                else
                {
                    string rangeLbl = upkeepEnabled ? $" ({SquadTechTreeAndCounterRules.UpkeepBandLabelFor(supplyUsed)})" : "";
                    _upkeepTxt.text = $"{pct}% {UpkeepBandLoc(bandIdx)}{rangeLbl}";
                }
                if (_upkeepIcon != null)
                {
                    var uTex = LoadTextureCached(PcIconsRoot + iconName);
                    _upkeepIcon.texture = uTex;
                    _upkeepIcon.enabled = uTex != null;
                }
            }

            int totalSec = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int hours = totalSec / 3600;
            int mins = (totalSec % 3600) / 60;
            int secs = totalSec % 60;
            if (_clock != null) _clock.text = $"{hours:00}:{mins:00}:{secs:00}";
            if (_idleWorkers != null)
            {
                _idleWorkers.text = IdleWorkersText(idleWorkers);
                _idleWorkers.color = idleWorkers > 0 ? new Color(1f, 0.90f, 0.45f) : new Color(0.68f, 0.74f, 0.82f);
            }
            if (_idleBg != null)
            {
                _idleBg.color = idleWorkers > 0 ? new Color(0.14f, 0.09f, 0.02f, 0.96f) : ObsidianFill;
                var iol = _idleBg.GetComponent<Outline>();
                if (iol != null) iol.effectColor = idleWorkers > 0 ? new Color(1f, 0.82f, 0.30f, 0.90f) : new Color(0.42f, 0.52f, 0.68f, 0.40f);
            }
            if (_armyText != null)
                _armyText.text = ArmyCountText(armyCount);
            if (_armyBg != null)
            {
                _armyBg.color = ObsidianFill;
                if (_armyOutline != null)
                    _armyOutline.effectColor = armyCount > 0 ? new Color(0.40f, 0.88f, 1f, 0.88f) : new Color(0.40f, 0.52f, 0.68f, 0.40f);
            }
        }

        public void PushAlert(string text, Color? color = null)
        {
            if (string.IsNullOrEmpty(text)) return;
            for (int i = _alerts.Count - 1; i > 0; i--) { _alerts[i].text = _alerts[i - 1].text; _alerts[i].color = _alerts[i - 1].color; _alertTimes[i] = _alertTimes[i - 1]; }
            _alerts[0].text = text; _alerts[0].color = color ?? GoldText; _alertTimes[0] = Time.unscaledTime;
        }

        public void SetCenterHint(string text) { _centerHint.text = text ?? ""; }

        public void SetSelectionBox(bool on, Vector2 a, Vector2 b)
        {
            _selBox.gameObject.SetActive(on);
            if (!on) return;
            float k = Root.rect.width / Mathf.Max(1f, Screen.width);
            var min = Vector2.Min(a, b) * k; var max = Vector2.Max(a, b) * k;
            _selBox.anchoredPosition = min; _selBox.sizeDelta = max - min;
        }

        // ── Command Card 4x3 Paginado + Autocast (clique direito) ────

        private static string BuildCommandSignature(List<SquadCommandButton> cmds)
        {
            if (cmds == null || cmds.Count == 0) return "";
            var sb = new StringBuilder(cmds.Count * 16);
            for (int i = 0; i < cmds.Count; i++)
            {
                var c = cmds[i];
                if (c == null) { sb.Append('|'); continue; }
                sb.Append(c.Label ?? "").Append('#').Append(c.Hotkey ?? "").Append('|');
            }
            return sb.ToString();
        }

        public void SetCommands(List<SquadCommandButton> cmds)
        {
            _commands = cmds ?? new List<SquadCommandButton>();
            string sig = BuildCommandSignature(_commands);
            if (_commands.Count != _lastCmdCount || !string.Equals(sig, _lastCmdSignature, StringComparison.Ordinal))
            {
                _cmdPage = 0;
                _lastCmdCount = _commands.Count;
                _lastCmdSignature = sig;
            }
            RenderCommandPage();
        }

        private void ChangeCommandPage(int delta)
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_commands.Count / 12f));
            _cmdPage = (_cmdPage + delta + totalPages) % totalPages;
            RenderCommandPage();
        }

        private void RenderCommandPage()
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_commands.Count / 12f));
            _cmdPage = Mathf.Clamp(_cmdPage, 0, totalPages - 1);
            int start = _cmdPage * 12;

            if (_cmdPageBar != null)
            {
                bool showPaging = totalPages > 1;
                _cmdPageBar.gameObject.SetActive(showPaging);
                if (showPaging && _cmdPageTxt != null)
                    _cmdPageTxt.text = LocOr7(
                        "",
                        $"PAGE {_cmdPage + 1} / {totalPages}  ({_commands.Count} cmds)",
                        $"PÁG. {_cmdPage + 1} / {totalPages}  ({_commands.Count} cmds)",
                        $"PÁG. {_cmdPage + 1} / {totalPages}  ({_commands.Count} cmds)",
                        $"第 {_cmdPage + 1} / {totalPages} 页 ({_commands.Count})",
                        $"PAGE {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"SEITE {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"صفحة {_cmdPage + 1} / {totalPages} ({_commands.Count})");
            }

            var autoOnTex = LoadTextureCached(PcIconsRoot + "icon_pc_autocast_on");
            var autoOffTex = LoadTextureCached(PcIconsRoot + "icon_pc_autocast_off");

            for (int i = 0; i < 12; i++)
            {
                int cmdIdx = start + i;
                var c = cmdIdx < _commands.Count ? _commands[cmdIdx] : null;
                _cmdBtn[i].gameObject.SetActive(c != null);
                if (c == null) continue;
                var icon = c.Icon != null ? c.Icon : LoadCommandIconCached(c.IconKey);
                _cmdIcon[i].texture = icon;
                _cmdIcon[i].enabled = icon != null;
                _cmdIcon[i].color = c.Enabled ? Color.white : new Color(0.35f, 0.35f, 0.35f);
                _cmdLabel[i].text = icon != null ? ShortLabel(c.Label) : c.Label;
                _cmdLabel[i].color = c.Enabled ? Color.white : new Color(0.55f, 0.58f, 0.64f);
                _cmdKey[i].text = c.Hotkey ?? "";

                // Obsidian fills + luminous outline accents
                if (c.Highlight)
                {
                    _cmdBg[i].color = new Color(0.05f, 0.14f, 0.08f, 0.96f);
                    if (_cmdOutline[i] != null) _cmdOutline[i].effectColor = new Color(0.38f, 0.96f, 0.62f, 0.92f);
                }
                else if (c.Enabled)
                {
                    _cmdBg[i].color = ObsidianFill;
                    if (_cmdOutline[i] != null) _cmdOutline[i].effectColor = new Color(0.45f, 0.80f, 1f, 0.58f);
                }
                else
                {
                    _cmdBg[i].color = new Color(0.02f, 0.02f, 0.03f, 0.92f);
                    if (_cmdOutline[i] != null) _cmdOutline[i].effectColor = new Color(0.30f, 0.34f, 0.42f, 0.32f);
                }

                ApplyCommandCooldownVisual(i, c);

                bool showAuto = c.SupportsAutocast;
                if (_cmdAutocastDot[i] != null)
                {
                    _cmdAutocastDot[i].gameObject.SetActive(showAuto);
                    if (showAuto)
                    {
                        var autoTex = c.AutocastEnabled ? autoOnTex : autoOffTex;
                        if (_cmdAutocastIcon[i] != null)
                        {
                            _cmdAutocastIcon[i].texture = autoTex;
                            _cmdAutocastIcon[i].enabled = autoTex != null;
                        }
                        _cmdAutocastDot[i].color = autoTex != null
                            ? Color.clear
                            : (c.AutocastEnabled ? new Color(0.20f, 0.95f, 0.52f, 0.95f) : new Color(0.45f, 0.48f, 0.54f, 0.90f));
                    }
                }

                // Compact non-overlapping cost / organic / mana pill above LabelScrim
                if (_cmdCostPill[i] != null && _cmdCostTxt[i] != null)
                {
                    string pillText = FormatCompactCostPill(c.CostText, out bool isMana, out bool hasOrganic);
                    if (string.IsNullOrEmpty(pillText) && !string.IsNullOrEmpty(c.Tooltip))
                    {
                        int manaCost = TryExtractManaFromTooltip(c.Tooltip);
                        if (manaCost > 0)
                        {
                            pillText = manaCost + "MP";
                            isMana = true;
                        }
                    }
                    bool showPill = !string.IsNullOrEmpty(pillText);
                    _cmdCostPill[i].SetActive(showPill);
                    if (showPill)
                    {
                        var prt = (RectTransform)_cmdCostPill[i].transform;
                        float pillW = Mathf.Clamp(pillText.Length * 6.2f + 10f, 24f, 74f);
                        prt.anchoredPosition = new Vector2(-2f, 25f);
                        prt.sizeDelta = new Vector2(pillW, 14f);
                        _cmdCostTxt[i].rectTransform.sizeDelta = new Vector2(pillW, 14f);
                        _cmdCostTxt[i].text = pillText;
                        Color accent = isMana
                            ? new Color(0.42f, 0.88f, 1f)
                            : (hasOrganic ? new Color(0.48f, 1f, 0.68f) : GoldText);
                        _cmdCostTxt[i].color = c.Enabled ? accent : new Color(0.65f, 0.52f, 0.48f);
                        var pol = _cmdCostPill[i].GetComponent<Outline>();
                        if (pol != null) pol.effectColor = new Color(accent.r, accent.g, accent.b, c.Enabled ? 0.78f : 0.35f);
                    }
                }
            }
        }

        private static string FormatCompactCostPill(string costText, out bool isMana, out bool hasOrganic)
        {
            isMana = false;
            hasOrganic = false;
            if (string.IsNullOrWhiteSpace(costText)) return "";

            bool hasMin = false, hasMet = false, hasOrg = false, hasSup = false, hasMana = false;
            int minVal = 0, metVal = 0, orgVal = 0, manaVal = 0;

            var segments = costText.Split(new[] { '|', ';', '\n', '\r', ',' }, StringSplitOptions.RemoveEmptyEntries);
            for (int si = 0; si < segments.Length; si++)
            {
                string seg = segments[si].Trim();
                if (seg.Length == 0) continue;
                string up = seg.ToUpperInvariant();
                if (!TryReadFirstInt(seg, out int num)) continue;

                if (up.Contains("MANA") || up.Contains("MP") || up.Contains("PM") || up.Contains("法力") || up.Contains("المانا"))
                {
                    hasMana = true;
                    manaVal = num;
                }
                else if (up.Contains("ORG") || up.Contains("MATÉRIA") || up.Contains("MATERIA") || up.Contains("BIOMASS") || up.Contains("BIO") || up.Contains("有机") || up.Contains("ORGANIQUE") || up.Contains("ORGANISCH") || up.Contains("عضوي"))
                {
                    hasOrg = true;
                    orgVal = num;
                }
                else if (up.Contains("SUP") || up.Contains("POP") || up.Contains("补给") || up.Contains("RAVIT") || up.Contains("VERS") || up.Contains("إمداد"))
                {
                    hasSup = true;
                }
                else if (up.Contains("MET") || up.Contains("METAL") || up.Contains("METAIS") || up.Contains("金属") || up.Contains("MÉTAUX") || up.Contains("معادن"))
                {
                    hasMet = true;
                    metVal = num;
                }
                else if (up.Contains("MIN") || up.Contains("CRIST") || up.Contains("CRYST") || up.Contains("矿物") || up.Contains("MINÉR") || up.Contains("بلورات"))
                {
                    hasMin = true;
                    minVal = num;
                }
            }

            if (hasMana && !hasMin && !hasMet && !hasOrg)
            {
                if (manaVal <= 0) return "";
                isMana = true;
                return manaVal + "MP";
            }
            if (hasOrg && orgVal > 0)
            {
                hasOrganic = true;
                return (hasMin ? minVal : 0) + "/" + (hasMet ? metVal : 0) + "/" + orgVal;
            }
            if (hasMet && metVal > 0)
                return (hasMin ? minVal : 0) + "/" + metVal;
            if (hasMin && minVal > 0)
                return minVal.ToString();

            // Fallback posicional ("100/50/25", "100/50", "50", "50MP")
            string fullUp = costText.Trim().ToUpperInvariant();
            bool anyManaWord = fullUp.Contains("MANA") || fullUp.Contains("MP") || fullUp.Contains("PM") || fullUp.Contains("法力") || fullUp.Contains("المانا");
            var nums = new List<string>(4);
            int curStart = -1;
            for (int i = 0; i <= costText.Length; i++)
            {
                bool digit = i < costText.Length && costText[i] >= '0' && costText[i] <= '9';
                if (digit && curStart < 0) curStart = i;
                else if (!digit && curStart >= 0)
                {
                    nums.Add(costText.Substring(curStart, i - curStart));
                    curStart = -1;
                }
            }
            if (nums.Count == 0) return "";
            if (anyManaWord && nums.Count == 1)
            {
                isMana = true;
                return nums[0] + "MP";
            }
            if (nums.Count >= 3 && !hasSup)
            {
                hasOrganic = true;
                return nums[0] + "/" + nums[1] + "/" + nums[2];
            }
            if (nums.Count >= 2)
                return nums[0] + "/" + nums[1];
            return nums[0];
        }

        private static bool TryReadFirstInt(string text, out int value)
        {
            value = 0;
            int start = -1;
            for (int i = 0; i <= text.Length; i++)
            {
                bool digit = i < text.Length && text[i] >= '0' && text[i] <= '9';
                if (digit && start < 0) start = i;
                else if (!digit && start >= 0)
                    return int.TryParse(text.Substring(start, i - start), out value);
            }
            return false;
        }

        private static bool IsWordLetterOrUnderscore(char c)
        {
            return char.IsLetter(c) || c == '_';
        }

        private static int TryExtractManaFromTooltip(string tooltip)
        {
            if (string.IsNullOrEmpty(tooltip)) return 0;
            string[] lines = tooltip.Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries);
            int checkLines = Math.Min(2, lines.Length);
            string[] tags = { "MANA", "MP", "PM", "法力", "المانا" };
            for (int li = 0; li < checkLines; li++)
            {
                string up = lines[li].ToUpperInvariant();
                for (int ti = 0; ti < tags.Length; ti++)
                {
                    string tag = tags[ti];
                    bool enforceWordBoundary = ti <= 2;
                    int searchFrom = 0;
                    while (searchFrom <= up.Length - tag.Length)
                    {
                        int idx = up.IndexOf(tag, searchFrom, StringComparison.Ordinal);
                        if (idx < 0) break;
                        searchFrom = idx + tag.Length;

                        if (enforceWordBoundary)
                        {
                            int afterTag = idx + tag.Length;
                            bool leftBlocked = idx > 0 && IsWordLetterOrUnderscore(up[idx - 1]);
                            bool rightBlocked = afterTag < up.Length && IsWordLetterOrUnderscore(up[afterTag]);
                            if (leftBlocked || rightBlocked) continue;
                        }

                        // Padrao "Mana 50" / "Mana: 50"
                        int p = idx + tag.Length;
                        while (p < up.Length && (up[p] == ' ' || up[p] == ':' || up[p] == '=')) p++;
                        if (p < up.Length && up[p] >= '0' && up[p] <= '9')
                        {
                            int end = p;
                            while (end < up.Length && up[end] >= '0' && up[end] <= '9') end++;
                            if (int.TryParse(up.Substring(p, end - p), out int afterVal) && afterVal > 0 && afterVal <= 9999)
                                return afterVal;
                        }

                        // Padrao "50MP" / "50 Mana" (ignora "+50" ou "-50")
                        int q = idx - 1;
                        while (q >= 0 && up[q] == ' ') q--;
                        if (q >= 0 && up[q] >= '0' && up[q] <= '9')
                        {
                            int start = q;
                            while (start >= 0 && up[start] >= '0' && up[start] <= '9') start--;
                            if (start >= 0 && (up[start] == '+' || up[start] == '-')) continue;
                            if (int.TryParse(up.Substring(start + 1, q - start), out int beforeVal) && beforeVal > 0 && beforeVal <= 9999)
                                return beforeVal;
                        }
                    }
                }
            }
            return 0;
        }

        private void ApplyCommandCooldownVisual(int slotIdx, SquadCommandButton c)
        {
            if (slotIdx < 0 || slotIdx >= 12) return;
            if (c == null)
            {
                if (_cmdCd[slotIdx] != null) { _cmdCd[slotIdx].fillAmount = 0f; _cmdCd[slotIdx].enabled = false; }
                if (_cmdCdText[slotIdx] != null) _cmdCdText[slotIdx].enabled = false;
                return;
            }
            float rem = c.CooldownRemainingGetter != null
                ? Mathf.Max(0f, c.CooldownRemainingGetter())
                : Mathf.Max(0f, c.CooldownRemaining);
            float fill = c.CooldownDuration > 0f
                ? Mathf.Clamp01(rem / c.CooldownDuration)
                : Mathf.Clamp01(c.Cooldown01);

            var cdImg = _cmdCd[slotIdx];
            if (cdImg != null)
            {
                cdImg.fillAmount = fill;
                cdImg.enabled = fill > 0.001f;
            }

            var cdTxt = _cmdCdText[slotIdx];
            if (cdTxt != null)
            {
                bool showNum = rem > 0.05f && fill > 0.001f;
                cdTxt.enabled = showNum;
                if (showNum)
                    cdTxt.text = rem >= 10f ? $"{Mathf.CeilToInt(rem)}s" : $"{rem:0.0}s";
            }
        }

        private static string ShortLabel(string s, int maxLen = 22)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string clean = s.Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length <= maxLen) return clean;

            string compact = clean
                .Replace(" de ", " ")
                .Replace(" do ", " ")
                .Replace(" da ", " ")
                .Replace(" dos ", " ")
                .Replace(" das ", " ")
                .Replace(" the ", " ")
                .Replace(" of ", " ");
            if (compact.Length <= maxLen) return compact;

            int cut = compact.LastIndexOf(' ', maxLen);
            if (cut >= Math.Min(7, maxLen)) return compact.Substring(0, cut).TrimEnd();
            return compact.Substring(0, Math.Max(1, maxLen - 1)).TrimEnd() + ".";
        }

        private void ClickCommand(int slot)
        {
            int idx = _cmdPage * 12 + slot;
            if (idx >= 0 && idx < _commands.Count && _commands[idx] != null && _commands[idx].Enabled)
                _commands[idx].OnClick?.Invoke();
        }

        private void RightClickCommand(int slot)
        {
            int idx = _cmdPage * 12 + slot;
            if (idx >= 0 && idx < _commands.Count && _commands[idx] != null && _commands[idx].OnRightClick != null)
                _commands[idx].OnRightClick.Invoke();
        }

        public void SetHeroCards(List<SquadHeroCardData> cards)
        {
            int activeCount = 0;
            float now = Time.unscaledTime;
            for (int i = 0; i < _heroCards.Count; i++)
            {
                var c = cards != null && i < cards.Count ? cards[i] : null;
                var hc = _heroCards[i];
                hc.btn.gameObject.SetActive(c != null);
                _heroCardGlowRequested[i] = false;
                if (c == null) { _heroIds[i] = 0; continue; }
                activeCount++;
                _heroIds[i] = c.EntityId;

                if (_lastHeroLevels.TryGetValue(c.EntityId, out int prevLv) && prevLv > 0 && c.Level > prevLv)
                    _heroLevelUpGlowUntil[c.EntityId] = now + 8f;
                _lastHeroLevels[c.EntityId] = c.Level;

                bool lvGlow = c.HasLevelUp || (_heroLevelUpGlowUntil.TryGetValue(c.EntityId, out float until) && now < until);
                bool showBadge = !c.Dead && (lvGlow || c.HasSkillUnlock || c.EquippedGearCount > 0);
                _heroCardGlowRequested[i] = !c.Dead && (lvGlow || c.HasSkillUnlock);
                if (hc.badgeGo != null)
                {
                    hc.badgeGo.SetActive(showBadge);
                    if (showBadge && hc.badgeTxt != null)
                        hc.badgeTxt.text = lvGlow ? "LV+" : (c.HasSkillUnlock ? "SKL+" : $"G{c.EquippedGearCount}");
                }

                hc.portrait.texture = c.Portrait;
                hc.portrait.color = c.Portrait != null ? (c.Dead ? new Color(0.5f, 0.4f, 0.4f, 0.9f) : Color.white) : new Color(0f, 0f, 0f, 1f);
                hc.initials.text = c.Portrait != null ? "" : MakeInitials(c.Name);
                hc.name.text = "F" + (i + 1) + " " + c.Name;
                hc.name.rectTransform.sizeDelta = new Vector2(showBadge ? 92f : 134f, 22f);
                hc.level.text = c.Dead ? Mathf.CeilToInt(c.ReviveSeconds) + "s" : c.Level.ToString();
                hc.level.color = c.Dead ? new Color(1f, 0.45f, 0.45f) : (lvGlow ? GoldText : Color.white);
                hc.level.rectTransform.anchoredPosition = new Vector2(c.Dead ? 194f : 198f, -4f);
                hc.level.rectTransform.sizeDelta = new Vector2(c.Dead ? 36f : 32f, 22f);
                // Nunca ocultar o badge de nivel do heroi mesmo com equipamento equipado, LV+ ou SKL+
                hc.level.gameObject.SetActive(true);
                hc.hp.fillAmount = c.Dead ? 0f : c.Hp01;
                hc.hp.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), c.Hp01);
                hc.mp.fillAmount = c.Mp01;
                hc.xp.fillAmount = c.Xp01;
                hc.frame.color = c.Selected ? new Color(0.05f, 0.14f, 0.09f, 0.96f) : c.Dead ? new Color(0.12f, 0.03f, 0.04f, 0.95f) : ObsidianFill;
                if (hc.outline != null && !_heroCardGlowRequested[i])
                    hc.outline.effectColor = c.Selected
                        ? new Color(0.35f, 0.96f, 0.60f, 0.92f)
                        : (c.Dead ? new Color(0.95f, 0.30f, 0.34f, 0.78f) : new Color(0.45f, 0.80f, 1f, 0.50f));
            }
            SetActiveHeroCount(activeCount);
        }

        private static string MakeInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "?";
            var p = name.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string a = p[0].Substring(0, 1);
            string b = p.Length > 1 ? p[p.Length - 1].Substring(0, 1) : "";
            return (a + b).ToUpperInvariant();
        }

        private void ClickHero(int i)
        {
            int id = _heroIds[i];
            if (id == 0) return;
            bool dbl = _lastHeroClickId == id && Time.unscaledTime - _lastHeroClick < 0.35f;
            _lastHeroClick = Time.unscaledTime; _lastHeroClickId = id;
            OnHeroCardClicked?.Invoke(id, dbl);
        }

        private static string CompactTwoLineStats(string raw, out bool truncated)
        {
            truncated = false;
            if (string.IsNullOrEmpty(raw)) return "";
            string normalized = raw.Replace("\r\n", "\n").Replace('\r', '\n');
            var parts = normalized.Split('\n');
            var lines = new List<string>(2);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (trimmed.Length == 0) continue;
                if (lines.Count < 2)
                    lines.Add(trimmed);
                else
                {
                    truncated = true;
                    break;
                }
            }
            if (lines.Count == 0) return "";
            if (lines.Count == 1) return lines[0];
            return truncated ? lines[0] + "\n" + lines[1] + " [+]" : lines[0] + "\n" + lines[1];
        }

        public void ShowSingle(string name, string initials, Texture portrait, float hp01, string hpText, float mp01, float xp01, string stats, List<(string label, float progress)> queue)
        {
            string key = name ?? "";
            if (_lastSelectionMode != SelectionMode.Single || !string.Equals(_lastSingleKey, key, StringComparison.Ordinal))
            {
                _lastSelectionMode = SelectionMode.Single;
                _lastSingleKey = key;
                _lastMultiHash = 0;
                _cmdPage = 0;
                _multiPage = 0;
                RenderCommandPage();
            }
            _showingNothing = false;
            _singlePanel.gameObject.SetActive(true); _multiPanel.gameObject.SetActive(false);
            _selName.text = name;
            _portrait.texture = portrait;
            _portrait.color = portrait != null ? Color.white : new Color(0f, 0f, 0f);
            _portraitInitials.text = portrait != null ? "" : initials;
            _selHpText.text = hpText;
            _selHpFill.transform.parent.gameObject.SetActive(true);
            _selHpFill.fillAmount = hp01;
            _selHpFill.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), hp01);
            _selMpFill.transform.parent.gameObject.SetActive(mp01 >= 0f); _selMpFill.fillAmount = Mathf.Max(0f, mp01);
            _selXpFill.transform.parent.gameObject.SetActive(xp01 >= 0f); _selXpFill.fillAmount = Mathf.Max(0f, xp01);

            _selStatsFullText = stats ?? "";
            _selStats.text = CompactTwoLineStats(_selStatsFullText, out _selStatsTruncated);
            _selStats.rectTransform.sizeDelta = new Vector2(560f, 40f);

            bool hasQueue = queue != null && queue.Count > 0;
            for (int i = 0; i < _queueSlots.Count; i++)
            {
                bool on = hasQueue && i < queue.Count;
                _queueSlots[i].btn.gameObject.SetActive(on);
                if (!on) { _queueTooltips[i] = null; continue; }
                string itemName = queue[i].label ?? "";
                int pct = Mathf.RoundToInt(Mathf.Clamp01(queue[i].progress) * 100f);
                _queueSlots[i].label.text = $"{ShortLabel(itemName, 11)}\n{pct}%";
                _queueSlots[i].fill.fillAmount = Mathf.Clamp01(queue[i].progress);
                _queueTooltips[i] = QueueCancelTooltipText(itemName, pct);
            }
        }

        public void SetSelectionBadges(SquadAltitudeLayer layer, SquadUnitTags tags, SquadAttackType atkType, SquadArmorType armType)
        {
            if (_selBadgeRow == null) return;
            if (layer == SquadAltitudeLayer.None)
            {
                ClearSelectionBadges();
                return;
            }
            GameLanguage lang = ActiveLang;
            if (_hasBadgeCache
                && _lastBadgeLayer == layer
                && _lastBadgeTags == tags
                && _lastBadgeAtk == atkType
                && _lastBadgeArm == armType
                && _lastBadgeLang == lang)
            {
                return;
            }

            _hasBadgeCache = true;
            _lastBadgeLayer = layer;
            _lastBadgeTags = tags;
            _lastBadgeAtk = atkType;
            _lastBadgeArm = armType;
            _lastBadgeLang = lang;

            const float maxRowWidth = 558f;
            const float chipSpacing = 3f;
            float usedWidth = 0f;
            int poolUsed = 0;

            void EmitChip(string iconPath, string text, Color bg, Color fg)
            {
                var tex = LoadTextureCached(iconPath);
                float lblW = Mathf.Max(28f, text.Length * 6.8f + 8f);
                var chip = GetOrCreateBadgeChip(poolUsed);
                if (chip.Label != null && chip.Label.font != null && chip.Label.cachedTextGeneratorForLayout != null)
                {
                    try
                    {
                        var genSettings = chip.Label.GetGenerationSettings(Vector2.zero);
                        genSettings.resizeTextForBestFit = false;
                        genSettings.fontSize = 10;
                        genSettings.fontStyle = FontStyle.Bold;
                        genSettings.horizontalOverflow = HorizontalWrapMode.Overflow;
                        genSettings.verticalOverflow = VerticalWrapMode.Overflow;
                        genSettings.richText = false;
                        float ppu = Mathf.Max(0.001f, chip.Label.pixelsPerUnit);
                        float prefW = chip.Label.cachedTextGeneratorForLayout.GetPreferredWidth(text, genSettings) / ppu;
                        if (prefW > 0.5f && !float.IsNaN(prefW) && !float.IsInfinity(prefW))
                            lblW = Mathf.Max(lblW, Mathf.Ceil(prefW) + 4f);
                    }
                    catch (Exception)
                    {
                        // Keep length-based fallback width when TextGenerator is unavailable.
                    }
                }
                float chromeW = tex != null ? 23f : 8f;
                float chipW = Mathf.Ceil(lblW + chromeW);
                if (chipW > maxRowWidth)
                {
                    chipW = maxRowWidth;
                    lblW = Mathf.Max(28f, chipW - chromeW);
                }
                float gap = poolUsed > 0 ? chipSpacing : 0f;
                if (poolUsed > 0 && usedWidth + gap + chipW > maxRowWidth) return;

                poolUsed++;
                chip.Go.SetActive(true);
                chip.Bg.color = bg;
                chip.Outline.effectColor = new Color(fg.r, fg.g, fg.b, 0.65f);

                bool hasIcon = tex != null;
                chip.Icon.gameObject.SetActive(hasIcon);
                if (hasIcon) chip.Icon.texture = tex;

                chip.Label.color = fg;
                chip.Label.text = text;
                chip.LabelRt.sizeDelta = new Vector2(lblW, 16f);
                chip.Rt.sizeDelta = new Vector2(chipW, 20f);
                usedWidth += gap + chipW;
            }

            // Camada vertical
            if (layer == SquadAltitudeLayer.Cosmic)
                EmitChip(PcIconsRoot + "icon_pc_layer_cosmic", LocOr7("layer.cosmic", "COSMIC", "CÓSMICA", "CÓSMICA", "宇宙", "COSMIQUE", "KOSMISCH", "كوني"), ObsidianFill, new Color(0.90f, 0.72f, 1f));
            else if (layer == SquadAltitudeLayer.Air)
                EmitChip(PcIconsRoot + "icon_pc_layer_air", LocOr7("layer.air", "AIR", "AÉREA", "AÉREA", "空中", "AIR", "LUFT", "جوي"), ObsidianFill, new Color(0.60f, 0.94f, 1f));
            else
                EmitChip(PcIconsRoot + "icon_pc_layer_ground", LocOr7("layer.ground", "GROUND", "SOLO", "SOLO", "地面", "SOL", "BODEN", "أرضي"), ObsidianFill, new Color(0.80f, 0.92f, 0.68f));

            // Novos tipos 7x7: Spell / Divine
            if (atkType == SquadAttackType.Spell)
                EmitChip(PcIconsRoot + "icon_pc_atk_spell", LocOr7("atk.spell", "SPELL ATK", "ATQ MAGIA", "ATQ MAGIA", "法术攻击", "ATQ SORT", "ZAUBERANGR.", "هجوم سحري"), ObsidianFill, new Color(0.82f, 0.68f, 1f));
            if (armType == SquadArmorType.Divine)
                EmitChip(PcIconsRoot + "icon_pc_arm_divine", LocOr7("arm.divine", "DIVINE ARM", "ARM DIVINA", "ARM DIVINA", "神圣护甲", "ARM. DIVINE", "GÖTTL. RÜST.", "درع إلهي"), ObsidianFill, GoldText);

            // Tags SC2 (max 5 e limitadas pela largura da barra)
            int added = 0;
            void TryTag(SquadUnitTags flag, string iconName, string key, string en, string br, string pt, string ch, string fr, string al, string ar)
            {
                if (added >= 5 || (tags & flag) == 0) return;
                EmitChip(PcIconsRoot + iconName, LocOr7(key, en, br, pt, ch, fr, al, ar), ObsidianFill, new Color(0.80f, 0.90f, 1f));
                added++;
            }

            TryTag(SquadUnitTags.Detector, "icon_pc_tag_detector", "tag.detector", "DETECTOR", "DETECTOR", "DETETOR", "探测", "DÉTECT.", "DETEKTOR", "كاشف");
            TryTag(SquadUnitTags.Cloaked, "icon_pc_tag_cloaked", "tag.cloaked", "CLOAKED", "FURTIVO", "FURTIVO", "隐身", "FURTIF", "GETARNT", "متخفّ");
            TryTag(SquadUnitTags.MagicImmune, "icon_pc_tag_magic_immune", "tag.magic_immune", "MAGIC IMM.", "IMUNE MAG.", "IMUNE MAG.", "魔免", "IMM. MAGIE", "MAGIEIMM.", "مناعة سحرية");
            TryTag(SquadUnitTags.Heroic, "icon_pc_tag_heroic", "tag.heroic", "HEROIC", "HERÓICO", "HEROICO", "英雄", "HÉROÏQUE", "HELDENH.", "بطولي");
            TryTag(SquadUnitTags.Massive, "icon_pc_tag_massive", "tag.massive", "MASSIVE", "MASSIVO", "MASSIVO", "巨型", "MASSIF", "MASSIV", "ضخم");
            TryTag(SquadUnitTags.Suicide, "icon_pc_tag_suicide", "tag.suicide", "SUICIDE", "SUICIDA", "SUICIDA", "自爆", "SUICIDE", "SELBSTZER.", "انتحاري");
            TryTag(SquadUnitTags.AirTransport, "icon_pc_tag_transport", "tag.transport", "TRANSP.", "TRANSP.", "TRANSP.", "运输", "TRANSP.", "TRANSP.", "نقل");
            TryTag(SquadUnitTags.Psionic, "icon_pc_tag_psionic", "tag.psionic", "PSIONIC", "PSIÔNICO", "PSIÓNICO", "灵能", "PSION.", "PSION.", "نفسي");
            TryTag(SquadUnitTags.Mechanical, "icon_pc_tag_mechanical", "tag.mechanical", "MECH.", "MEC.", "MEC.", "机械", "MÉCA.", "MECH.", "آلي");
            TryTag(SquadUnitTags.Biological, "icon_pc_tag_biological", "tag.biological", "BIO.", "BIO.", "BIO.", "生物", "BIO.", "BIO.", "حيوي");
            TryTag(SquadUnitTags.ArmoredTag, "icon_pc_tag_armored", "tag.armored", "ARMOR.", "BLIND.", "BLIND.", "重甲", "BLINDÉ", "GEPANZ.", "مدرّع");
            TryTag(SquadUnitTags.LightTag, "icon_pc_tag_light", "tag.light", "LIGHT", "LEVE", "LEVE", "轻甲", "LÉGER", "LEICHT", "خفيف");
            TryTag(SquadUnitTags.Structure, "icon_pc_tag_structure", "tag.structure", "STRUCT.", "ESTRUT.", "ESTRUT.", "建筑", "STRUCT.", "GEBÄUDE", "بناء");
            TryTag(SquadUnitTags.Summoned, "icon_pc_tag_summoned", "tag.summoned", "SUMMON.", "INVOC.", "INVOC.", "召唤", "INVOQ.", "BESCHW.", "مستدعى");
            TryTag(SquadUnitTags.Hover, "icon_pc_tag_hover", "tag.hover", "HOVER", "FLUTUA", "FLUTUA", "悬浮", "FLOTT.", "SCHWEB.", "طافٍ");

            for (int i = poolUsed; i < _badgePool.Count; i++)
                if (_badgePool[i].Go.activeSelf) _badgePool[i].Go.SetActive(false);
        }

        private void ClearSelectionBadges()
        {
            _hasBadgeCache = false;
            for (int i = 0; i < _badgePool.Count; i++)
                if (_badgePool[i].Go != null && _badgePool[i].Go.activeSelf)
                    _badgePool[i].Go.SetActive(false);
        }

        private BadgeChipWidgets GetOrCreateBadgeChip(int index)
        {
            while (_badgePool.Count <= index)
            {
                var go = new GameObject("BadgeChip_" + _badgePool.Count, typeof(RectTransform), typeof(Image), typeof(HorizontalLayoutGroup));
                go.transform.SetParent(_selBadgeRow, false);
                var img = go.GetComponent<Image>();
                img.sprite = WhiteSprite;
                img.raycastTarget = false;
                var outline = go.AddComponent<Outline>();

                var lg = go.GetComponent<HorizontalLayoutGroup>();
                lg.padding = new RectOffset(4, 4, 2, 2);
                lg.spacing = 3f;
                lg.childControlWidth = false;
                lg.childControlHeight = false;
                lg.childAlignment = TextAnchor.MiddleCenter;

                var ig = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                ig.transform.SetParent(go.transform, false);
                var irt = (RectTransform)ig.transform;
                irt.sizeDelta = new Vector2(12f, 12f);
                var ri = ig.GetComponent<RawImage>();
                ri.raycastTarget = false;

                var lgGo = new GameObject("Lbl", typeof(RectTransform), typeof(Text));
                lgGo.transform.SetParent(go.transform, false);
                var lrt = (RectTransform)lgGo.transform;
                var t = lgGo.GetComponent<Text>();
                t.font = _font;
                t.fontSize = 10;
                t.fontStyle = FontStyle.Bold;
                t.alignment = TextAnchor.MiddleCenter;
                t.raycastTarget = false;

                _badgePool.Add(new BadgeChipWidgets
                {
                    Go = go,
                    Rt = (RectTransform)go.transform,
                    Bg = img,
                    Outline = outline,
                    Icon = ri,
                    IconRt = irt,
                    Label = t,
                    LabelRt = lrt
                });
            }
            return _badgePool[index];
        }

        private static Texture ResolveEntityPortraitForMulti(SquadEntity en)
        {
            if (en == null) return null;
            string cacheKey = en.IsHero && en.Hero != null
                ? "hero:" + en.Hero.HeroId + ":" + en.Hero.ClassId
                : (en.Unit != null ? "u:" + en.Unit.Id : (en.Building != null ? "b:" + en.Building.Id : ""));
            if (!string.IsNullOrEmpty(cacheKey) && EntityPortraitCache.TryGetValue(cacheKey, out var cached) && (ReferenceEquals(cached, null) || cached != null))
                return cached;

            Texture result = null;
            if (en.Unit != null && !string.IsNullOrEmpty(en.Unit.PortraitPath))
                result = LoadTextureCached(en.Unit.PortraitPath);
            if (result == null && en.IsHero && en.Hero != null)
            {
                result = LoadTextureCached("Textures/UI/Professions/Cards/card_hero_" + en.Hero.HeroId)
                      ?? LoadTextureCached("Textures/UI/Professions/Cards/card_" + en.Hero.ClassId)
                      ?? LoadTextureCached("Textures/UI/PlanetaryConquest/Generals/" + en.Hero.HeroId)
                      ?? LoadTextureCached("Textures/UI/PlanetaryConquest/Generals/gen_archon_" + en.Hero.HeroId);
            }
            if (result == null && en.Building != null && !string.IsNullOrEmpty(en.Building.ThumbnailPath))
                result = LoadTextureCached(en.Building.ThumbnailPath);
            if (result == null && en.Unit != null && !string.IsNullOrEmpty(en.Unit.IconKey))
                result = LoadCommandIconCached(en.Unit.IconKey);
            if (result == null && en.Building != null && !string.IsNullOrEmpty(en.Building.IconKey))
                result = LoadCommandIconCached(en.Building.IconKey);

            if (!string.IsNullOrEmpty(cacheKey))
                EntityPortraitCache[cacheKey] = result;
            return result;
        }

        private void ChangeMultiPage(int delta)
        {
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_multiAllItems.Count / (float)MultiCardsPerPage));
            _multiPage = (_multiPage + delta + totalPages) % totalPages;
            RenderMultiPage();
        }

        public void ShowMulti(List<(int id, string label, float hp01, bool active)> items)
        {
            int hash = 17;
            if (items != null)
            {
                unchecked
                {
                    hash = hash * 31 + items.Count;
                    for (int i = 0; i < items.Count; i++)
                        hash = hash * 31 + items[i].id;
                }
            }
            if (_lastSelectionMode != SelectionMode.Multi || hash != _lastMultiHash)
            {
                _lastSelectionMode = SelectionMode.Multi;
                _lastMultiHash = hash;
                _lastSingleKey = "";
                _cmdPage = 0;
                _multiPage = 0;
                RenderCommandPage();
            }
            _showingNothing = false;
            _singlePanel.gameObject.SetActive(false); _multiPanel.gameObject.SetActive(true);
            _multiAllItems.Clear();
            if (items != null) _multiAllItems.AddRange(items);
            RenderMultiPage();
        }

        private void RenderMultiPage()
        {
            int total = _multiAllItems.Count;
            int totalPages = Mathf.Max(1, Mathf.CeilToInt(total / (float)MultiCardsPerPage));
            _multiPage = Mathf.Clamp(_multiPage, 0, totalPages - 1);
            int start = _multiPage * MultiCardsPerPage;
            int overflow = Mathf.Max(0, total - MultiCardsPerPage);

            if (_multiSummaryTxt != null)
            {
                string selWord = LocOr7("hud.selected", "Selected", "Selecionados", "Selecionados", "已选中", "Sélectionnés", "Ausgewählt", "محدد");
                _multiSummaryTxt.text = overflow > 0
                    ? LocFormat7("hud.multi_overflow", "{0}: {1}  (+{2} more)", "{0}: {1}  (+{2} extra)", "{0}: {1}  (+{2} extra)", "{0}：{1}（另 {2} 个）", "{0} : {1}  (+{2} autres)", "{0}: {1}  (+{2} weitere)", "{0}: {1}  (+{2} إضافية)", selWord, total, overflow)
                    : $"{selWord}: {total}";
            }
            bool showPaging = totalPages > 1;
            if (_multiPrevBtn != null) _multiPrevBtn.gameObject.SetActive(showPaging);
            if (_multiNextBtn != null) _multiNextBtn.gameObject.SetActive(showPaging);
            if (_multiPageTxt != null)
            {
                _multiPageTxt.gameObject.SetActive(showPaging);
                if (showPaging) _multiPageTxt.text = $"{_multiPage + 1} / {totalPages}";
            }

            _multiIds.Clear();
            for (int i = 0; i < _multiCards.Count; i++)
            {
                int itemIdx = start + i;
                bool on = itemIdx < total;
                var card = _multiCards[i];
                card.btn.gameObject.SetActive(on);
                if (!on) continue;
                var item = _multiAllItems[itemIdx];
                _multiIds.Add(item.id);

                SquadEntity ent = _lastTacticalSim?.Get(item.id);
                Texture port = ResolveEntityPortraitForMulti(ent);
                bool hasPort = port != null;
                card.portrait.texture = port;
                card.portrait.enabled = hasPort;
                if (hasPort)
                {
                    card.labelRt.anchoredPosition = new Vector2(35f, -2f);
                    card.labelRt.sizeDelta = new Vector2(48f, 36f);
                }
                else
                {
                    card.labelRt.anchoredPosition = new Vector2(3f, -2f);
                    card.labelRt.sizeDelta = new Vector2(80f, 36f);
                }
                card.label.text = ShortLabel(item.label, hasPort ? 12 : 16);
                card.hp.fillAmount = Mathf.Clamp01(item.hp01);
                card.hp.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), item.hp01);

                bool hasMp = ent != null && ent.MaxMana > 0f;
                card.mp.transform.parent.gameObject.SetActive(hasMp);
                if (hasMp) card.mp.fillAmount = Mathf.Clamp01(ent.Mana / ent.MaxMana);

                card.bg.color = item.active ? new Color(0.05f, 0.14f, 0.09f, 0.96f) : ObsidianFill;
                if (card.outline != null)
                    card.outline.effectColor = item.active
                        ? new Color(0.38f, 0.96f, 0.60f, 0.92f)
                        : new Color(0.45f, 0.80f, 1f, 0.45f);
            }
        }

        public void ShowNothing()
        {
            bool changed = _lastSelectionMode != SelectionMode.None;
            ClearSelectionBadges();
            string armyKey = _lastActiveHeroCount >= 4 ? "[Z]" : "[F4]/[Z]";
            ShowSingle(
                LocOr7("hud.exp_title", "ANU Expedition", "Expedição ANU", "Expedição ANU", "ANU 远征队", "Expédition ANU", "ANU-Expedition", "حملة ANU"),
                "ANU", null, 0f,
                LocOr7("hud.exp_prompt", "Select units: drag a box or click.", "Selecione unidades: arraste uma caixa ou clique.", "Selecione unidades: arraste uma caixa ou clique.", "选择单位：框选或点击。", "Sélectionnez des unités : glissez ou cliquez.", "Einheiten wählen: Rahmen ziehen oder klicken.", "اختر الوحدات: اسحب مربعا أو انقر."),
                -1f, -1f,
                LocOr7(
                    "",
                    $"Right-click: move/attack/gather. {armyKey} Army  [.] Idle  [B] Build  [U] Upgrades\n[T] Classes  [N] Monsters/Ships  [K] Tech Tree  [I] Archon  [L] Bestiary  [O] Orbital",
                    $"Botão direito: mover/atacar/coletar. {armyKey} Exército  [.] Ocioso  [B] Construir  [U] Upgrades\n[T] Classes  [N] Monstros/Naves  [K] Tech Tree  [I] Arconde  [L] Bestiário  [O] Orbital",
                    $"Botão direito: mover/atacar/recolher. {armyKey} Exército  [.] Ocioso  [B] Construir  [U] Melhorias\n[T] Classes  [N] Monstros/Naves  [K] Árvore Tech  [I] Arconde  [L] Bestiário  [O] Orbital",
                    $"右键：移动/攻击/采集。{armyKey} 军队  [.] 空闲  [B] 建造  [U] 升级\n[T] 职业  [N] 怪物/星舰  [K] 科技树  [I] 执政官  [L] 图鉴  [O] 轨道",
                    $"Clic droit : déplacer/attaquer/récolter. {armyKey} Armée  [.] Inactif  [B] Construire  [U] Amélior.\n[T] Classes  [N] Monstres/Vais.  [K] Arbre Tech  [I] Archonte  [L] Bestiaire  [O] Orbital",
                    $"Rechtsklick: bewegen/angreifen/sammeln. {armyKey} Armee  [.] Untätig  [B] Bauen  [U] Verbes.\n[T] Klassen  [N] Monster/Schiffe  [K] Tech-Baum  [I] Archon  [L] Bestiarium  [O] Orbital",
                    $"نقر يمين: تحرك/هجوم/جمع. {armyKey} الجيش  [.] خامل  [B] بناء  [U] ترقيات\n[T] فئات  [N] وحوش/سفن  [K] شجرة التقنية  [I] أركون  [L] سجل الوحوش  [O] مداري"),
                null);
            _lastSelectionMode = SelectionMode.None;
            _lastSingleKey = "";
            _lastMultiHash = 0;
            if (changed)
            {
                _cmdPage = 0;
                _multiPage = 0;
                RenderCommandPage();
            }
            _showingNothing = true;
            _selHpFill.transform.parent.gameObject.SetActive(false);
        }

        // Barras de vida flutuantes
        public void BeginBars() { _barsUsed = 0; }
        public void DrawBar(Vector2 screen, float width, float hp01, Color color)
        {
            if (_barsUsed >= _barPool.Count)
            {
                var bg = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                bg.transform.SetParent(_barsRoot, false);
                var rt = (RectTransform)bg.transform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
                var bgi = bg.GetComponent<Image>(); bgi.color = new Color(0f, 0f, 0f, 0.75f); bgi.raycastTarget = false; bgi.sprite = WhiteSprite;
                var f = new GameObject("Fill", typeof(RectTransform), typeof(Image));
                f.transform.SetParent(bg.transform, false);
                var frt = (RectTransform)f.transform; frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = new Vector2(1, 1); frt.offsetMax = new Vector2(-1, -1);
                var fi = f.GetComponent<Image>(); fi.raycastTarget = false; fi.sprite = WhiteSprite; fi.type = Image.Type.Filled; fi.fillMethod = Image.FillMethod.Horizontal;
                _barPool.Add((rt, fi, bgi));
            }
            var b = _barPool[_barsUsed++];
            b.rt.gameObject.SetActive(true);
            float k = Root.rect.width / Mathf.Max(1f, Screen.width);
            b.rt.anchoredPosition = screen * k;
            b.rt.sizeDelta = new Vector2(width, 7f);
            b.fill.fillAmount = hp01;
            b.fill.color = color;
        }
        public void EndBars() { for (int i = _barsUsed; i < _barPool.Count; i++) if (_barPool[i].rt.gameObject.activeSelf) _barPool[i].rt.gameObject.SetActive(false); }

        // Modais com arte real (bg_conquest_victory / defeat / war_room + frame_conquest_modal_anu/archon)
        public bool ModalOpen => _modal.gameObject.activeSelf;

        private static bool ContainsAnyIgnoreCase(string source, string[] terms)
        {
            if (string.IsNullOrEmpty(source) || terms == null) return false;
            for (int i = 0; i < terms.Length; i++)
            {
                if (!string.IsNullOrEmpty(terms[i]) && source.IndexOf(terms[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            }
            return false;
        }

        private static void DetectModalTheme(string title, string themeOverride, out bool isVictory, out bool isDefeat)
        {
            isVictory = false;
            isDefeat = false;
            if (!string.IsNullOrEmpty(themeOverride))
            {
                string ov = themeOverride.Trim();
                if (ov.IndexOf("defeat", StringComparison.OrdinalIgnoreCase) >= 0 || ov.IndexOf("loss", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isDefeat = true;
                    return;
                }
                if (ov.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 || ov.IndexOf("win", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isVictory = true;
                    return;
                }
                return;
            }

            if (string.IsNullOrEmpty(title)) return;
            if (ContainsAnyIgnoreCase(title, DefeatKeywords))
            {
                isDefeat = true;
                return;
            }
            if (ContainsAnyIgnoreCase(title, VictoryKeywords))
            {
                isVictory = true;
                return;
            }
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                string defWord = ConquestLocalization.Get(AllLanguages[i], "modal.defeat");
                if (!string.IsNullOrEmpty(defWord) && title.IndexOf(defWord, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isDefeat = true;
                    return;
                }
                string vicWord = ConquestLocalization.Get(AllLanguages[i], "modal.victory");
                if (!string.IsNullOrEmpty(vicWord) && title.IndexOf(vicWord, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    isVictory = true;
                    return;
                }
            }
        }

        public void ShowModal(string title, string body, params (string label, Action onClick)[] buttons)
        {
            DetectModalTheme(title, null, out bool isVictory, out bool isDefeat);
            string bgPath = isVictory ? BgVictoryPath : isDefeat ? BgDefeatPath : BgWarRoomPath;
            string framePath = isDefeat ? FrameArchonPath : FrameAnuPath;
            ShowModalThemed(title, body, bgPath, framePath, buttons);
        }

        public void ShowModal(string title, string body, bool isDefeat, params (string label, Action onClick)[] buttons)
        {
            string theme = isDefeat ? "defeat" : null;
            ShowModal(title, body, theme, buttons);
        }

        public void ShowModal(string title, string body, string themeOverride, params (string label, Action onClick)[] buttons)
        {
            DetectModalTheme(title, themeOverride, out bool isVictory, out bool isDefeat);
            string bgPath = isVictory ? BgVictoryPath : isDefeat ? BgDefeatPath : BgWarRoomPath;
            string framePath = isDefeat ? FrameArchonPath : FrameAnuPath;
            ShowModalThemed(title, body, bgPath, framePath, buttons);
        }

        public void ShowModalThemed(string title, string body, string bgResourcePath, string frameResourcePath, params (string label, Action onClick)[] buttons)
        {
            if (_musicPopup != null && _musicPopup.gameObject.activeSelf)
                _musicPopup.gameObject.SetActive(false);
            _modal.gameObject.SetActive(true);
            _modalTitle.text = title ?? "";
            _modalBody.text = body ?? "";

            if (Root != null && Root.rect.width > 100f && Root.rect.height > 100f)
                _modal.sizeDelta = new Vector2(Mathf.Min(880f, Root.rect.width - 40f), Mathf.Min(560f, Root.rect.height - 40f));

            if (_modalBodyScroll != null)
            {
                if (_modalBody != null)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_modalBody.rectTransform);
                _modalBodyScroll.verticalNormalizedPosition = 1f;
            }

            if (_modalBgArt != null)
            {
                var bgTex = LoadTextureCached(bgResourcePath) ?? LoadTextureCached(BgWarRoomPath);
                _modalBgArt.texture = bgTex;
                _modalBgArt.enabled = bgTex != null;
                _modalBgArt.color = bgTex != null ? new Color(1f, 1f, 1f, 0.40f) : Color.clear;
            }
            if (_modalFrameOverlay != null)
            {
                var border = new Vector4(88f, 88f, 88f, 88f);
                var frameSprite = LoadSlicedFrameSprite(frameResourcePath, border) ?? LoadSlicedFrameSprite(FrameAnuPath, border);
                _modalFrameOverlay.sprite = frameSprite;
                _modalFrameOverlay.enabled = frameSprite != null;
            }

            for (int i = _modalButtons.childCount - 1; i >= 0; i--) Destroy(_modalButtons.GetChild(i).gameObject);
            if (buttons == null || buttons.Length == 0) return;

            float modalW = Mathf.Max(360f, _modal.sizeDelta.x);
            float gap = 16f;
            float maxTotal = modalW - 48f;
            float desiredW = buttons.Length >= 4 ? 196f : 246f;
            float w = Mathf.Min(desiredW, (maxTotal - gap * (buttons.Length - 1)) / buttons.Length);
            w = Mathf.Max(90f, w);
            float total = buttons.Length * w + (buttons.Length - 1) * gap;
            float centerX = modalW * 0.5f;
            for (int i = 0; i < buttons.Length; i++)
            {
                var act = buttons[i].onClick;
                var b = MakeButton(_modalButtons, "Btn" + i, new Vector2(centerX - total * 0.5f + i * (w + gap), -10f), new Vector2(w, 56f), () => act?.Invoke());
                AddCardSlotFrame(b.transform, 0.58f);
                string btnIcon = PickModalButtonIcon(buttons[i].label);
                var iconRi = AddHudIcon((RectTransform)b.transform, "Icon", btnIcon, new Vector2(12f, -18f), 20f);
                bool hasIcon = iconRi != null && iconRi.enabled;
                var lbl = Label((RectTransform)b.transform, "Txt", buttons[i].label, 15, TextAnchor.MiddleCenter,
                    new Vector2(hasIcon ? 30f : 4f, 0f), new Vector2(w - (hasIcon ? 38f : 8f), 56f), GoldText);
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 10;
                lbl.resizeTextMaxSize = 15;
            }
        }

        private static string PickModalButtonIcon(string label)
        {
            string up = (label ?? "").ToUpperInvariant();
            if (up.Contains("SAIR") || up.Contains("FECHAR") || up.Contains("CANCEL") || up.Contains("CLOSE") || up.Contains("VOLTAR") || up.Contains("EXIT")
                || up.Contains("RENDER") || up.Contains("SURRENDER") || up.Contains("ABANDON") || up.Contains("AUFGEB") || up.Contains("SCHLIESS") || up.Contains("FERMER") || up.Contains("关闭") || up.Contains("取消") || up.Contains("إغلاق") || up.Contains("إلغاء"))
                return PcIconsRoot + "icon_pc_close";
            if (up.Contains("ARCONDE") || up.Contains("ARCHON") || up.Contains("执政官") || up.Contains("الأركون"))
                return PcIconsRoot + "icon_pc_archon_gate";
            if (up.Contains("CONTINU") || up.Contains("CONFIR") || up.Contains("RETOM") || up.Contains("OK") || up.Contains("RESUME") || up.Contains("YES")
                || up.Contains("RETRY") || up.Contains("REMATCH") || up.Contains("REVANCH") || up.Contains("DESFORRA") || up.Contains("继续") || up.Contains("确认") || up.Contains("重试") || up.Contains("متابعة") || up.Contains("تأكيد"))
                return PcIconsRoot + "icon_pc_check";
            return PcIconsRoot + "icon_pc_star";
        }

        public void HideModal() { _modal.gameObject.SetActive(false); }

        private void EnsureTerraNovaOverlayCache(float dt)
        {
            bool needOverlay = _cachedTnOverlay == null || !_cachedTnOverlay;
            bool needTut = _cachedTnTutorialCardRt == null || !_cachedTnTutorialCardRt;
            if (!needOverlay && !needTut) return;

            _tnLookupCooldown -= dt;
            if (_tnLookupCooldown > 0f) return;
            _tnLookupCooldown = 0.5f;

            if (Root == null) return;
            var tnTransform = Root.Find("TerraNovaRtsOverlay");
            if (tnTransform == null) return;
            if (needOverlay)
                _cachedTnOverlay = tnTransform.GetComponent<TerraNovaRtsHudOverlay>();
            if (_cachedTnDockRt == null || !_cachedTnDockRt)
                _cachedTnDockRt = tnTransform.Find("TerraNovaRtsDock") as RectTransform;
            if (_cachedTnBuildStripRt == null || !_cachedTnBuildStripRt)
                _cachedTnBuildStripRt = tnTransform.Find("TerraNovaBuildStrip") as RectTransform;
            if (needTut)
                _cachedTnTutorialCardRt = tnTransform.Find("TerraNovaTutorialCard") as RectTransform;
        }

        private void RefreshEconomyTelemetry()
        {
            if (_lastTacticalSim == null || (_mineralsRate == null && _metalsRate == null && _organicRate == null)) return;
            var econ = SquadTechTreeAndCounterRules.ComputeEconomy(_lastTacticalSim, _lastTacticalHuman);
            if (econ == null) return;
            _lastEconSnap = econ;
            if (_mineralsRate != null) _mineralsRate.text = $"+{econ.MineralsPerMin}/m";
            if (_metalsRate != null) _metalsRate.text = $"+{econ.MetalsPerMin}/m";
            if (_organicRate != null)
            {
                _organicRate.text = econ.ActiveOrganicMiners > 0
                    ? $"+{econ.OrganicPerMin}/m ({econ.ActiveOrganicMiners})"
                    : $"+{econ.OrganicPerMin}/m";
            }
            if (_hasResourcesState && _upkeepTxt != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(econ.UpkeepMultiplier) * 100f);
                bool keepCallerLabel = !string.IsNullOrWhiteSpace(_lastUpkeepBandLabel) && econ.SupplyUsed == _lastSupplyUsed;
                if (keepCallerLabel)
                    _upkeepTxt.text = $"{pct}% {_lastUpkeepBandLabel.Trim()}";
                else
                {
                    string rangeLbl = econ.UpkeepEnabled ? $" ({econ.UpkeepBandLabel})" : "";
                    _upkeepTxt.text = $"{pct}% {UpkeepBandLoc(econ.UpkeepBandIndex)}{rangeLbl}";
                }
            }
        }

        private bool _lastCompactTutActive;

        public bool IsPointerOverHud(Vector2 screen)
        {
            for (int i = 0; i < _hudHitRects.Count; i++)
            {
                var rt = _hudHitRects[i];
                if (rt == null || !rt.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null)) return true;
            }
            if (_cachedTnDockRt != null && _cachedTnDockRt.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_cachedTnDockRt, screen, null)) return true;
            if (_cachedTnBuildStripRt != null && _cachedTnBuildStripRt.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_cachedTnBuildStripRt, screen, null)) return true;
            if (_cachedTnTutorialCardRt != null && _cachedTnTutorialCardRt.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_cachedTnTutorialCardRt, screen, null)) return true;
            if (_cachedTnOverlay != null && _cachedTnOverlay.IsPointerOver(screen)) return true;
            return false;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            float now = Time.unscaledTime;

            if (_lastLang != ActiveLang)
                RefreshStaticLocalization();

            if (Root != null && Root.rect.width > 100f && Root.rect.height > 100f)
            {
                if (Mathf.Abs(Root.rect.width - _lastLayoutW) > 1f || Mathf.Abs(Root.rect.height - _lastLayoutH) > 1f)
                    ApplyResponsiveLayout(Root.rect.width, Root.rect.height);
            }

            EnsureTerraNovaOverlayCache(dt);

            if (_lastLayoutW > 100f && _lastLayoutW < CompactLayoutBreakpoint)
            {
                bool curTutActive = _cachedTnTutorialCardRt != null && _cachedTnTutorialCardRt.gameObject.activeInHierarchy;
                if (curTutActive != _lastCompactTutActive)
                {
                    _lastCompactTutActive = curTutActive;
                    ApplyResponsiveLayout(_lastLayoutW, _lastLayoutH);
                }
            }

            if (OnSpeedChanged == null && SquadBattleController.Active != null && SquadBattleController.Active.Session != null)
            {
                float ts = SquadBattleController.Active.Session.TimeScale;
                if (Mathf.Abs(ts - _currentGameSpeed) > 0.01f)
                    SetMatchClockControls(ts, _isGamePaused);
            }

            // Telemetria +/min atualizada a cada 0.5s (sem alocar por frame)
            _economyRefreshTimer -= dt;
            if (_economyRefreshTimer <= 0f)
            {
                _economyRefreshTimer = 0.5f;
                RefreshEconomyTelemetry();
            }

            // Pulso visual em aviso de Supply Full, Under-Attack e cards de herois com level-up
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 6.8f);
            if (_popCapWarnChip != null && _popCapWarnChip.gameObject.activeSelf && _popCapWarnOutline != null)
            {
                _popCapWarnOutline.effectColor = Color.Lerp(new Color(0.95f, 0.32f, 0.16f, 0.72f), new Color(1f, 0.82f, 0.30f, 1f), pulse);
                if (_popCapWarnBg != null)
                    _popCapWarnBg.color = Color.Lerp(ObsidianFill, new Color(0.18f, 0.06f, 0.02f, 0.96f), pulse * 0.65f);
            }
            if (_underAttackChip != null && _underAttackChip.gameObject.activeSelf && _underAttackOutline != null)
            {
                _underAttackOutline.effectColor = Color.Lerp(new Color(0.85f, 0.18f, 0.22f, 0.75f), new Color(1f, 0.55f, 0.42f, 1f), pulse);
                if (_underAttackBg != null)
                    _underAttackBg.color = Color.Lerp(ObsidianFill, new Color(0.20f, 0.03f, 0.04f, 0.96f), pulse * 0.75f);
            }
            for (int hi = 0; hi < _heroCards.Count; hi++)
            {
                if (!_heroCardGlowRequested[hi]) continue;
                var hc = _heroCards[hi];
                if (hc.btn == null || !hc.btn.gameObject.activeSelf) continue;
                if (hc.outline != null)
                    hc.outline.effectColor = Color.Lerp(new Color(0.88f, 0.64f, 0.18f, 0.75f), new Color(1f, 0.95f, 0.58f, 1f), pulse);
            }

            for (int i = 0; i < _alerts.Count; i++)
            {
                float age = now - _alertTimes[i];
                var c = _alerts[i].color; c.a = Mathf.Clamp01(1f - (age - 4f) / 1.5f); _alerts[i].color = c;
            }

            // Sweep radial e contagem de recarga suaves a cada frame
            int start = _cmdPage * 12;
            for (int i = 0; i < 12; i++)
            {
                int cmdIdx = start + i;
                if (cmdIdx >= _commands.Count) { ApplyCommandCooldownVisual(i, null); continue; }
                var c = _commands[cmdIdx];
                if (c != null && _cmdBtn[i].gameObject.activeInHierarchy)
                    ApplyCommandCooldownVisual(i, c);
            }

            // Dica sob o mouse (Command Card, Fila Local Queue0..4, TopBar Organic/Upkeep/Speed/Pause/Music, _selStats truncado)
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            var mp = mouse.position.ReadValue();
            string tip = null;

            for (int i = 0; i < 12; i++)
            {
                int cmdIdx = start + i;
                if (cmdIdx >= _commands.Count) break;
                if (_commands[cmdIdx] == null || !_cmdBtn[i].gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_cmdBtn[i].transform, mp, null))
                {
                    var c = _commands[cmdIdx];
                    string autoHint = "";
                    if (c.SupportsAutocast)
                    {
                        string autoTxt = c.AutocastEnabled
                            ? LocOr7("cmd.autocast_on", "Autocast: ON", "Auto-Conjurar: ATIVO", "Auto-Conjurar: ATIVO", "自动施法：开", "Lancement auto : ACTIVÉ", "Auto-Wirken: EIN", "إلقاء تلقائي: تشغيل")
                            : LocOr7("cmd.autocast_off", "Autocast: OFF", "Auto-Conjurar: DESATIVADO", "Auto-Conjurar: DESATIVADO", "自动施法：关", "Lancement auto : DÉSACTIVÉ", "Auto-Wirken: AUS", "إلقاء تلقائي: إيقاف");
                        string toggleHint = LocOr7("cmd.autocast_toggle_hint", "Right-click to toggle", "Clique dir. alterna", "Clique dir. alterna", "右键切换", "Clic droit pour basculer", "Rechtsklick zum Umschalten", "نقرة يمين للتبديل");
                        string colorTag = c.AutocastEnabled ? "#8f8" : "#aaa";
                        autoHint = $"\n<color={colorTag}>{autoTxt} ({toggleHint})</color>";
                    }
                    tip = "<b>" + c.Label + "</b>" + (string.IsNullOrEmpty(c.Hotkey) ? "" : "  [" + c.Hotkey + "]") +
                          (string.IsNullOrEmpty(c.CostText) ? "" : "\n<color=#9ef>" + c.CostText + "</color>") +
                          (string.IsNullOrEmpty(c.Tooltip) ? "" : "\n" + c.Tooltip) + autoHint;
                    break;
                }
            }

            if (tip == null && _singlePanel != null && _singlePanel.gameObject.activeInHierarchy)
            {
                for (int i = 0; i < _queueSlots.Count; i++)
                {
                    if (_queueSlots[i].btn == null || !_queueSlots[i].btn.gameObject.activeInHierarchy) continue;
                    if (!string.IsNullOrEmpty(_queueTooltips[i]) &&
                        RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_queueSlots[i].btn.transform, mp, null))
                    {
                        tip = _queueTooltips[i];
                        break;
                    }
                }
            }

            if (tip == null && _selStatsTruncated && _selStats != null && _selStats.gameObject.activeInHierarchy &&
                !string.IsNullOrEmpty(_selStatsFullText) &&
                RectTransformUtility.RectangleContainsScreenPoint(_selStats.rectTransform, mp, null))
            {
                tip = _selStatsFullText;
            }

            if (tip == null && _organicHoverRect != null && _organicHoverRect.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_organicHoverRect, mp, null))
            {
                if (_lastEconSnap != null)
                {
                    tip = LocOr7(
                        "hud.org_tip",
                        $"<b>Organic Matter</b>\nStored: {_lastEconSnap.OrganicStored}   Rate: +{_lastEconSnap.OrganicPerMin}/min\nMiners: {_lastEconSnap.ActiveOrganicMiners}   Living troops: {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost} org)\nQueued organic cost: {_lastEconSnap.OrganicQueuedCost}",
                        $"<b>Matéria Orgânica</b>\nEstoque: {_lastEconSnap.OrganicStored}   Taxa: +{_lastEconSnap.OrganicPerMin}/min\nColetores: {_lastEconSnap.ActiveOrganicMiners}   Tropas vivas: {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost} org)\nCusto orgânico em fila: {_lastEconSnap.OrganicQueuedCost}",
                        $"<b>Matéria Orgânica</b>\nEstoque: {_lastEconSnap.OrganicStored}   Taxa: +{_lastEconSnap.OrganicPerMin}/min\nColetores: {_lastEconSnap.ActiveOrganicMiners}   Tropas vivas: {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost} org)\nCusto orgânico em fila: {_lastEconSnap.OrganicQueuedCost}",
                        $"<b>有机质</b>\n库存: {_lastEconSnap.OrganicStored}   速率: +{_lastEconSnap.OrganicPerMin}/分钟\n采集者: {_lastEconSnap.ActiveOrganicMiners}   存活部队: {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost})\n队列有机消耗: {_lastEconSnap.OrganicQueuedCost}",
                        $"<b>Matière Organique</b>\nStock : {_lastEconSnap.OrganicStored}   Taux : +{_lastEconSnap.OrganicPerMin}/min\nRécolteurs : {_lastEconSnap.ActiveOrganicMiners}   Troupes vivantes : {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost})\nEn file : {_lastEconSnap.OrganicQueuedCost}",
                        $"<b>Organische Materie</b>\nVorrat: {_lastEconSnap.OrganicStored}   Rate: +{_lastEconSnap.OrganicPerMin}/min\nSammler: {_lastEconSnap.ActiveOrganicMiners}   Lebende Truppen: {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost})\nIn Warteschlange: {_lastEconSnap.OrganicQueuedCost}",
                        $"<b>المادة العضوية</b>\nالمخزون: {_lastEconSnap.OrganicStored}   المعدل: +{_lastEconSnap.OrganicPerMin}/د\nالجامعون: {_lastEconSnap.ActiveOrganicMiners}   القوات الحية: {_lastEconSnap.OrganicLivingTroopCount} ({_lastEconSnap.OrganicLivingTroopCost})\nفي القائمة: {_lastEconSnap.OrganicQueuedCost}");
                }
            }

            if (tip == null && _upkeepPanel != null && _upkeepPanel.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint(_upkeepPanel, mp, null))
            {
                if (_lastEconSnap != null)
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(_lastEconSnap.UpkeepMultiplier) * 100f);
                    string state = _lastEconSnap.UpkeepEnabled
                        ? LocOr7("", "ON", "ATIVO", "ATIVO", "开", "ACTIF", "EIN", "تشغيل")
                        : LocOr7("", "OFF", "DESATIVADO", "DESATIVADO", "关", "DÉSACTIVÉ", "AUS", "إيقاف");
                    tip = LocFormat7(
                        "hud.upkeep_tip",
                        "<b>Upkeep ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nMiners: {6}  |  Idle: {7}",
                        "<b>Upkeep ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nColetores: {6}  |  Ociosos: {7}",
                        "<b>Manutenção ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nTrabalhadores: {6}  |  Ociosos: {7}",
                        "<b>维护 ({0})</b>: {1}% [{2}]\n+{3}/m 矿  |  +{4}/m 金  |  +{5}/m 有机\n工人: {6}  |  空闲: {7}",
                        "<b>Entretien ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Mét  |  +{5}/m Org\nOuvriers : {6}  |  Inactifs : {7}",
                        "<b>Unterhalt ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nSammler: {6}  |  Untätig: {7}",
                        "<b>الصيانة ({0})</b>: {1}% [{2}]\n+{3}/m معادن  |  +{4}/m فلزات  |  +{5}/m عضوي\nالعمال: {6}  |  خاملون: {7}",
                        state, pct, _lastEconSnap.UpkeepBandLabel,
                        _lastEconSnap.MineralsPerMin, _lastEconSnap.MetalsPerMin, _lastEconSnap.OrganicPerMin,
                        _lastEconSnap.ActiveMiners, _lastEconSnap.IdleWorkers);
                }
            }

            if (tip == null && _speedBtn != null && _speedBtn.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_speedBtn.transform, mp, null))
            {
                tip = LocOr7("hud.speed_tip",
                    $"<b>Match Speed ({_currentGameSpeed:0.#}x)</b>\nClick to cycle: 1x / 1.5x / 2x",
                    $"<b>Velocidade ({_currentGameSpeed:0.#}x)</b>\nClique para alternar: 1x / 1.5x / 2x",
                    $"<b>Velocidade ({_currentGameSpeed:0.#}x)</b>\nClique para alternar: 1x / 1.5x / 2x",
                    $"<b>游戏速度 ({_currentGameSpeed:0.#}x)</b>\n点击切换: 1x / 1.5x / 2x",
                    $"<b>Vitesse ({_currentGameSpeed:0.#}x)</b>\nCliquer pour changer : 1x / 1.5x / 2x",
                    $"<b>Spieltempo ({_currentGameSpeed:0.#}x)</b>\nKlicken zum Wechseln: 1x / 1.5x / 2x",
                    $"<b>سرعة المباراة ({_currentGameSpeed:0.#}x)</b>\nانقر للتبديل: 1x / 1.5x / 2x");
            }

            if (tip == null && _pauseBtn != null && _pauseBtn.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_pauseBtn.transform, mp, null))
            {
                tip = _isGamePaused
                    ? LocOr7("hud.resume_tip", "<b>Paused</b>\nClick to resume.", "<b>Pausado</b>\nClique para retomar.", "<b>Pausado</b>\nClique para retomar.", "<b>已暂停</b>\n点击继续。", "<b>En pause</b>\nCliquer pour reprendre.", "<b>Pausiert</b>\nKlicken zum Fortsetzen.", "<b>متوقف</b>\nانقر للمتابعة.")
                    : LocOr7("hud.pause_tip", "<b>Pause</b>\nClick to pause match.", "<b>Pausar</b>\nClique para pausar a partida.", "<b>Pausar</b>\nClique para pausar a partida.", "<b>暂停</b>\n点击暂停比赛。", "<b>Pause</b>\nCliquer pour mettre en pause.", "<b>Pause</b>\nKlicken zum Pausieren.", "<b>إيقاف مؤقت</b>\nانقر لإيقاف المباراة.");
            }

            if (tip == null && _musicBtn != null && _musicBtn.gameObject.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_musicBtn.transform, mp, null))
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(GameSettingsManager.MusicVolume) * 100f);
                tip = $"<b>{MusicLabelText()}</b>: {pct}%";
            }

            if (tip == null && _globalQueueOverflowPill != null && _globalQueueOverflowPill.activeInHierarchy &&
                RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_globalQueueOverflowPill.transform, mp, null))
            {
                tip = LocOr7("hud.gq_scroll_tip",
                    $"<b>Global Queue ({_globalQueueItems.Count})</b>\nScroll to view all orders. Right-click to cancel.",
                    $"<b>Fila Global ({_globalQueueItems.Count})</b>\nRole para ver todas as ordens. Dir. cancela.",
                    $"<b>Fila Global ({_globalQueueItems.Count})</b>\nRole para ver todas as ordens. Dir. cancela.",
                    $"<b>全局队列 ({_globalQueueItems.Count})</b>\n滚动查看全部命令。右键取消。",
                    $"<b>File Globale ({_globalQueueItems.Count})</b>\nDéfilez pour tout voir. Clic droit annule.",
                    $"<b>Glob. Schlange ({_globalQueueItems.Count})</b>\nScrollen für alle Befehle. Rechtsklick abbricht.",
                    $"<b>قائمة الإنتاج ({_globalQueueItems.Count})</b>\nمرر لعرض الكل. نقر يمين للإلغاء.");
            }

            bool showTip = tip != null;
            if (_tooltip.gameObject.activeSelf != showTip) _tooltip.gameObject.SetActive(showTip);
            if (!showTip)
            {
                _lastTooltipText = null;
                return;
            }

            float rootW = Root != null && Root.rect.width > 0f ? Root.rect.width : 1920f;
            float rootH = Root != null && Root.rect.height > 0f ? Root.rect.height : 1080f;
            float baseY = 12f + 224f * _lastBotScale + (_cmdPageBar != null && _cmdPageBar.gameObject.activeSelf ? 32f : 8f);
            bool tutActive = _cachedTnTutorialCardRt != null && _cachedTnTutorialCardRt.gameObject.activeInHierarchy;
            float tutBottom = tutActive
                ? (Mathf.Abs(_cachedTnTutorialCardRt.anchoredPosition.y) + _cachedTnTutorialCardRt.sizeDelta.y)
                : 0f;
            float topClear = Mathf.Max(148f, _lastTacBottom + 14f);
            float availBelowTut = tutActive ? (rootH - baseY - (tutBottom + 12f)) : (rootH - baseY - topClear);
            bool shiftLeftOfTut = tutActive && availBelowTut < 150f && rootW > 960f;
            float tipRightX = shiftLeftOfTut ? -(RightRailReserve + 4f) : -12f;
            if (shiftLeftOfTut && _cachedTnDockRt != null && _cachedTnDockRt.gameObject.activeInHierarchy)
            {
                float dockTop = _cachedTnDockRt.anchoredPosition.y + _cachedTnDockRt.sizeDelta.y * _cachedTnDockRt.localScale.y + 8f;
                if (dockTop > baseY) baseY = dockTop;
            }
            float maxPanelH = shiftLeftOfTut
                ? Mathf.Max(140f, rootH - baseY - topClear)
                : Mathf.Max(120f, availBelowTut);

            bool textChanged = !string.Equals(tip, _lastTooltipText, StringComparison.Ordinal);
            bool boundsChanged = Mathf.Abs(rootW - _lastTooltipRootW) > 0.5f
                || Mathf.Abs(rootH - _lastTooltipRootH) > 0.5f
                || Mathf.Abs(baseY - _lastTooltipBaseY) > 0.5f
                || Mathf.Abs(_tooltip.anchoredPosition.x - tipRightX) > 0.5f;
            if (textChanged || boundsChanged)
            {
                _lastTooltipText = tip;
                _lastTooltipRootW = rootW;
                _lastTooltipRootH = rootH;
                _lastTooltipBaseY = baseY;
                _tooltipText.supportRichText = true;
                _tooltipText.text = tip;

                float panelW = Mathf.Min(460f, Mathf.Max(260f, rootW - (shiftLeftOfTut ? RightRailReserve + 280f : 24f)));
                float textW = panelW - 24f;
                var genSettings = _tooltipText.GetGenerationSettings(new Vector2(textW, 0f));
                genSettings.resizeTextForBestFit = false;
                genSettings.fontSize = 14;
                float ppu = Mathf.Max(0.001f, _tooltipText.pixelsPerUnit);
                float prefH = Mathf.Ceil(_tooltipText.cachedTextGeneratorForLayout.GetPreferredHeight(tip, genSettings) / ppu);
                float panelH = Mathf.Clamp(prefH + 24f, 64f, maxPanelH);
                _tooltip.anchoredPosition = new Vector2(tipRightX, baseY);
                _tooltip.sizeDelta = new Vector2(panelW, panelH);
                _tooltipText.rectTransform.sizeDelta = new Vector2(textW, Mathf.Max(40f, panelH - 20f));
            }
        }
    }
}
