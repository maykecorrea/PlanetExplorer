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
        public bool IsBuildItem;
        public string BuildingId;
        public int CostMinerals;
        public int CostMetals;
        public int SupplyProvided;
        public int FootprintTiles;
        public string MissingReqLabel;
        public bool CanAffordMinerals;
        public bool CanAffordMetals;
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

    /// <summary>Helper uGUI de hover (escala sutil + realce dourado na borda) em tempo nao escalado.</summary>
    public sealed class SquadUiHoverEffect : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public float HoverScale = 1.055f;
        public float LerpSpeed = 16f;
        public Outline TargetOutline;
        public Color HoverOutlineColor = new Color(1.00f, 0.88f, 0.54f, 0.98f);
        public bool EnableOutlineHighlight;

        private bool _hovered;
        private Color _baseOutlineColor;
        private bool _hasBaseColor;
        private Vector3 _baseScale = Vector3.one;
        private bool _hasBaseScale;

        public void SetBaseScale(Vector3 scale)
        {
            _baseScale = scale;
            _hasBaseScale = true;
            if (!_hovered)
                transform.localScale = scale;
        }

        private void OnEnable()
        {
            if (!_hasBaseScale)
            {
                _baseScale = transform.localScale;
                _hasBaseScale = true;
            }
            _hovered = false;
            transform.localScale = _baseScale;
        }

        private void OnDisable()
        {
            _hovered = false;
            if (_hasBaseScale)
                transform.localScale = _baseScale;
            if (EnableOutlineHighlight && _hasBaseColor && TargetOutline != null)
                TargetOutline.effectColor = _baseOutlineColor;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (!_hasBaseScale)
            {
                _baseScale = transform.localScale;
                _hasBaseScale = true;
            }
            _hovered = true;
            if (EnableOutlineHighlight && TargetOutline != null)
            {
                _baseOutlineColor = TargetOutline.effectColor;
                _hasBaseColor = true;
                TargetOutline.effectColor = HoverOutlineColor;
            }
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            _hovered = false;
            if (EnableOutlineHighlight && _hasBaseColor && TargetOutline != null)
            {
                TargetOutline.effectColor = _baseOutlineColor;
                _hasBaseColor = false;
            }
        }

        private void Update()
        {
            if (!_hasBaseScale) return;
            Vector3 target = _hovered ? _baseScale * HoverScale : _baseScale;
            if ((transform.localScale - target).sqrMagnitude < 0.000004f)
            {
                transform.localScale = target;
                return;
            }
            float t = 1f - Mathf.Exp(-LerpSpeed * Time.unscaledDeltaTime);
            transform.localScale = Vector3.Lerp(transform.localScale, target, t);
        }
    }

    /// <summary>
    /// HUD RTS Obsidian-Gold AAA em uGUI guiado por SquadHudLayoutMetrics:
    /// - 3 ilhas flutuantes modulares (MinimapIsland, SelectionIsland, CommandIsland) sem faixa inferior bloqueando cliques;
    /// - TopBar agrupado com divisores dourados e tooltips ricos + 1 Barra Tatica unificada fina (y=52, h=34);
    /// - Molduras 9-slice reais de ConquestHud/Frames e icones PNG de ConquestHud/Icons (zero emojis/glifos quebrados);
    /// - Cartao de comando 4x3 com icones 42x42 quadrados (preserveAspect), Autocast glow, cooldown limpo e hover sutil;
    /// - Painel de selecao com grade de telemetria (DMG/ARM/RNG/SPD), icones nas filas e cards multi-selecao compactos;
    /// - 4 botoes PNG no minimapa + overlay frustum 60 FPS, tooltips ricos posicionados junto ao cursor, toasts e modais com scrim/close/KPIs.
    /// </summary>
    public sealed partial class SquadHud : MonoBehaviour
    {
        public const string PcIconsRoot = "Textures/UI/PlanetaryConquest/Icons/";
        private const string PcRoot = "Textures/UI/PlanetaryConquest/";
        private const string ConquestHudFramesRoot = "Textures/UI/ConquestHud/Frames/";
        private const string ConquestHudIconsRoot = "Textures/UI/ConquestHud/Icons/";

        private const string FrameGlassPanelPath = ConquestHudFramesRoot + "frame_pc_glass_panel_9s";
        private const string FrameMinimapPath = ConquestHudFramesRoot + "frame_pc_minimap_9s";
        private const string FrameBtnGoldPath = ConquestHudFramesRoot + "frame_pc_btn_gold_9s";
        private const string FrameBtnCrimsonPath = ConquestHudFramesRoot + "frame_pc_btn_crimson_9s";

        private const string CardSlotFramePath = PcRoot + "frame_conquest_card_slot";
        private const string BgWarRoomPath = PcRoot + "bg_conquest_war_room";
        private const string BgVictoryPath = PcRoot + "bg_conquest_victory";
        private const string BgDefeatPath = PcRoot + "bg_conquest_defeat";
        private const string FrameAnuPath = PcRoot + "frame_conquest_modal_anu";
        private const string FrameArchonPath = PcRoot + "frame_conquest_modal_archon";

        // PR-A spriteBorder exact values from .meta files
        private static readonly Vector4 GlassPanelBorder = new Vector4(112f, 112f, 112f, 112f);
        private static readonly Vector4 MinimapFrameBorder = new Vector4(96f, 96f, 96f, 96f);
        private static readonly Vector4 BtnGoldBorder = new Vector4(78f, 28f, 78f, 28f);
        private static readonly Vector4 BtnCrimsonBorder = new Vector4(94f, 30f, 94f, 30f);
        private static readonly Vector4 CardSlotBorder = new Vector4(134f, 134f, 134f, 134f);
        private static readonly Vector4 ModalAnuBorder = new Vector4(240f, 240f, 240f, 240f);
        private static readonly Vector4 ModalArchonBorder = new Vector4(256f, 250f, 256f, 250f);

        private const string IconBestiaryPath = ConquestHudIconsRoot + "icon_pc_bestiary";
        private const string IconPausePath = ConquestHudIconsRoot + "icon_pc_pause";
        private const string IconSettingsPath = ConquestHudIconsRoot + "icon_pc_settings";
        private const string IconSpeed1xPath = ConquestHudIconsRoot + "icon_pc_speed_1x";
        private const string IconSpeedFastPath = ConquestHudIconsRoot + "icon_pc_speed_fast";
        private const string IconPingPath = ConquestHudIconsRoot + "icon_pc_ping";
        private const string IconCenterCamPath = ConquestHudIconsRoot + "icon_pc_center_cam";
        private const string IconLockCamPath = ConquestHudIconsRoot + "icon_pc_lock_cam";
        private const string IconIdleWorkerPath = ConquestHudIconsRoot + "icon_pc_idle_worker";
        private const string IconCloseXPath = ConquestHudIconsRoot + "icon_pc_close_x";

        private const string RadioPlayIconPath = "Textures/UI/Radio/radio_icon_play";
        private const string AudioTabIconPath = "Textures/UI/Tabs/tab_settings_audio_icon";

        // Paleta Obsidian-Gold AAA (#0E0C09 90% glass + champagne gold #D8B46C + cyan #58D8FF + crimson #FF4D5E)
        public static readonly Color ObsidianFill = new Color(0.055f, 0.047f, 0.035f, 0.90f);
        public static readonly Color PanelColor = ObsidianFill;
        public static readonly Color FrameColor = new Color(0.847f, 0.706f, 0.424f, 0.78f);
        public static readonly Color GoldText = new Color(0.949f, 0.847f, 0.561f, 1f);

        private static readonly Color ObsidianDeep = new Color(0.031f, 0.031f, 0.027f, 0.96f);
        private static readonly Color ObsidianSlot = new Color(0.078f, 0.071f, 0.055f, 0.94f);
        private static readonly Color ObsidianActive = new Color(0.078f, 0.125f, 0.075f, 0.96f);
        private static readonly Color ObsidianDanger = new Color(0.165f, 0.039f, 0.055f, 0.96f);
        private static readonly Color ObsidianAmber = new Color(0.141f, 0.098f, 0.031f, 0.96f);
        private static readonly Color GoldBorder = new Color(0.847f, 0.706f, 0.424f, 0.76f);
        private static readonly Color GoldBorderDim = new Color(0.58f, 0.48f, 0.30f, 0.38f);
        private static readonly Color GoldBorderBright = new Color(1.00f, 0.88f, 0.54f, 0.98f);
        private static readonly Color HairlineGold = new Color(0.847f, 0.706f, 0.424f, 0.30f);
        private static readonly Color CyanTelemetry = new Color(0.345f, 0.847f, 1.00f, 1f);
        private static readonly Color CrimsonDanger = new Color(1.00f, 0.302f, 0.369f, 1f);
        private static readonly Color EmeraldActive = new Color(0.30f, 0.95f, 0.62f, 1f);
        private static readonly Color IvoryText = new Color(0.93f, 0.92f, 0.89f, 1f);
        private static readonly Color MutedSlate = new Color(0.59f, 0.64f, 0.72f, 1f);
        private static readonly Color ModalScrimColor = new Color(0.031f, 0.031f, 0.027f, 0.74f);

        private const int MaxHeroCards = SquadHudLayoutMetrics.MaxHeroCards;
        private const int ControlGroupCount = 10; // 1..9, 0
        private const int MultiCardsPerPage = 24;
        private const float TopBarBaseWidth = SquadHudLayoutMetrics.TopBarMaxWidth;
        private const float TopBarBaseHeight = SquadHudLayoutMetrics.TopBarHeight;
        private const float TacticalBaseHeight = SquadHudLayoutMetrics.TacticalBarHeight;
        private const float HeroCardBaseWidth = SquadHudLayoutMetrics.LeftRailWidth;
        private const float HeroCardBaseHeight = SquadHudLayoutMetrics.HeroCardHeightBase;
        private const float HeroCardBaseGap = SquadHudLayoutMetrics.HeroCardGapBase;
        private const float SelectionInnerBaseW = SquadHudLayoutMetrics.SelectionMaxWidth;
        private const float SelectionInnerBaseH = SquadHudLayoutMetrics.SelectionIslandHeight;
        private const float CommandIslandW = SquadHudLayoutMetrics.CommandIslandWidth;
        private const float CommandIslandH = SquadHudLayoutMetrics.CommandIslandHeight;
        private const float CommandPageBarH = 24f;
        private static readonly float[] GameSpeedSteps = { 1f, 1.5f, 2f };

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
            if (args == null || args.Length == 0) return pattern;
            try { return string.Format(pattern, args); }
            catch (FormatException) { return pattern; }
        }

        private static readonly string[] VictoryKeywords =
        {
            "VICTORY", "VITÓRIA", "VITORIA", "VICTOIRE", "SIEG", "胜利", "انتصار", "النصر"
        };
        private static readonly string[] DefeatKeywords =
        {
            "DEFEAT", "DERROTA", "DÉFAITE", "DEFAITE", "NIEDERLAGE", "失败", "هزيمة"
        };
        private static readonly string[] DrawKeywords =
        {
            "DRAW", "EMPATE", "平局", "ÉGALITÉ", "EGALITE", "UNENTSCHIEDEN", "تعادل"
        };
        private static readonly GameLanguage[] AllLanguages =
        {
            GameLanguage.EN, GameLanguage.BR, GameLanguage.PT, GameLanguage.CH, GameLanguage.FR, GameLanguage.AL, GameLanguage.AR
        };

        // ── API publica existente (100% preservada) ──────────────────────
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
        private bool ClassicModalOpen => _modal != null && _modal.gameObject.activeSelf;
        public bool ModalOpen => ClassicModalOpen || IsEndScreenOpen;
        public bool IsEndScreenOpen => _endScreen != null && _endScreen.IsOpen;

        // ── Novos hooks publicos aditivos (safe no-op se nao vinculados) ──
        public float TacticalBottom => _lastTacBottom;
        public float BottomBarHeight => _lastBottomBarHeight;
        public Rect SelectionIslandRect => _selectionIslandRect;
        public float GlobalQueueRight => _globalQueueRight;
        public float CommandPageBarTop => _commandPageBarTop;
        public RectTransform ModalSettingsContainer { get; private set; }
        public Action OnMinimapPingClicked;
        public Action OnMinimapCenterBaseClicked;
        public Action OnMinimapCameraLockToggled;
        public Action OnMinimapGridToggled;
        public Action OnModalClosedByUser;
        public bool IsMinimapCameraLocked { get; private set; }
        public bool IsMinimapGridVisible { get; private set; } = true;

        private Font _font;
        private Font _titleFont;
        private GameLanguage _lastLang;
        private int _totalGroundClasses;
        private float _lastLayoutW = -1f, _lastLayoutH = -1f;
        private float _lastTacBottom = SquadTopHudRules.ShowTacticalBar
            ? SquadHudLayoutMetrics.TacticalBarTop + SquadHudLayoutMetrics.TacticalBarHeight
            : SquadHudLayoutMetrics.TopEdgeMargin + SquadTopHudRules.TopBarHeight;
        private float _lastTopChromeBottom = SquadHudLayoutMetrics.TopEdgeMargin + SquadTopHudRules.TopBarHeight;
        private float _lastTopAvailW = SquadTopHudRules.TopBarMaxWidth;
        private float _lastBottomBarHeight = SquadHudLayoutMetrics.OuterMargin + SquadHudLayoutMetrics.MinimapInnerSizeNormal + SquadHudLayoutMetrics.MinimapBezel * 2f;
        private Rect _selectionIslandRect;
        private float _globalQueueRight;
        private float _commandPageBarTop;
        private float _lastTacNaturalW = SquadHudLayoutMetrics.TacticalBarBaseWidth;
        // layout scale cached via _lastTopH
        private float _lastTopH = TopBarBaseHeight;
        private bool _lastShowWaveBadge;
        private bool _lastShowIdleWorkersChip;
        private float _lastHeroScale = 1f;
        private int _lastActiveHeroCount = -1;
        private int _lastVisibleRelayCount = 2;

        // TopBar & Unified TacticalBar
        private RectTransform _topBar, _tacticalBar;
        private RectTransform _topDivRes, _topDivWave, _topDivCtrl;
        private RawImage _iconCrystal, _iconMetal, _iconOrganic, _iconSupply, _iconWave;
        private RectTransform _crystalHoverRect, _metalHoverRect, _organicHoverRect, _supplyHoverRect, _upkeepPanel;
        private RectTransform _clockHoverRect, _waveHoverRect;
        private Button _idleBtn, _armyBtn, _menuBtn;
        private Text _minerals, _metals, _organic, _supply, _upkeepTxt, _clock, _idleWorkers, _armyText, _waveBadge, _menuTxt;
        private Text _mineralsRate, _metalsRate, _organicRate;
        private float _economyRefreshTimer;
        private SquadEconomySnapshot _lastEconSnap;
        private Image _upkeepBg, _idleBg, _armyBg;
        private Outline _upkeepOutline, _idleOutline, _armyOutline;
        private RawImage _upkeepIcon;
        private Button _speedBtn, _pauseBtn, _musicBtn;
        private Image _speedBg, _pauseBg, _musicBg;
        private Outline _speedOutline, _pauseOutline, _musicOutline;
        private Text _speedTxt, _pauseTxt, _musicBtnTxt;
        private RawImage _speedIcon, _pauseIcon;
        private float _currentGameSpeed = 1f;
        private bool _isGamePaused;
        private RectTransform _musicPopup;
        private Slider _musicVolumeSlider;
        private Text _musicPopupTitleTxt, _musicPopupPctTxt;
        private SquadRtsAudioRouter _audioRouter;
        private bool _applyingMusicVolume;

        // Status chips
        private RectTransform _popCapWarnChip, _underAttackChip;
        private Image _popCapWarnBg, _underAttackBg;
        private Outline _popCapWarnOutline, _underAttackOutline;
        private Text _popCapWarnTxt, _underAttackTxt;
        private int _lastUnderAttackCount;

        // TacticalBar controls (merged Conquest + Tactical)
        private readonly List<Image> _relayBg = new List<Image>();
        private readonly List<Outline> _relayOutline = new List<Outline>();
        private readonly List<Text> _relayTxt = new List<Text>();
        private RectTransform _tacDiv1, _tacDiv2, _tacDiv3;
        private Button _orbitalBtn, _attackMoveBtn, _quickBuildBtn;
        private Image _orbitalBg, _attackMoveBg, _quickBuildBg;
        private Outline _orbitalOutline, _attackMoveOutline, _quickBuildOutline;
        private Text _orbitalTxt, _attackMoveTxt, _quickBuildTxt;
        private readonly Button[] _conquestTabBtns = new Button[6];
        private readonly int[] _conquestTabModalIdx = { 0, 1, 2, 4, 3, 5 };
        private readonly List<Text> _conquestBarBtnTexts = new List<Text>(6);
        private readonly Image[] _groupBg = new Image[ControlGroupCount];
        private readonly Outline[] _groupOutline = new Outline[ControlGroupCount];
        private readonly Text[] _groupTxt = new Text[ControlGroupCount];
        private readonly Button[] _groupBtn = new Button[ControlGroupCount];

        // Hazard banner & Toast alerts & CenterHint
        private RectTransform _hazardBanner;
        private Text _hazardBannerTxt;
        private Image _hazardBannerBorder;
        private Outline _hazardBannerOutline;
        private sealed class ToastAlertWidgets
        {
            public GameObject Go;
            public RectTransform Rt;
            public CanvasGroup Group;
            public Image Stripe;
            public RawImage Icon;
            public Text Label;
            public float SpawnTime = -99f;
            public string RawText = "";
            public Color AccentColor = GoldText;
        }
        private readonly List<ToastAlertWidgets> _alertToasts = new List<ToastAlertWidgets>(SquadTopHudRules.MaxVisibleAlerts);
        private RectTransform _centerHintPill;
        private CanvasGroup _centerHintGroup;
        private Text _centerHint;
        private float _centerHintExpireAt;
        private float _lastCenterOffsetX;
        private float _lastCenterAvailW = 640f;
        private float _lastCenterHintW = 620f;
        private float _lastTopStackBaseY = SquadHudLayoutMetrics.TopEdgeMargin + SquadTopHudRules.TopBarHeight + SquadHudLayoutMetrics.CenterHintGap;
        private RectTransform _selBox;

        // 3 Floating Bottom Islands
        private RectTransform _miniFrame, _selectionPanel, _selectionInner, _commandCard, _cmdPageBar;
        private readonly List<Image> _minimapRelayDots = new List<Image>();
        private RectTransform _minimapGridOverlay;
        private RectTransform _minimapFrustumOverlay;
        private readonly Image[] _minimapFrustumEdges = new Image[4];
        private Button _miniGridBtn, _miniPingBtn, _miniCamLockBtn, _miniHomeBtn;
        private Image _miniGridBtnBg, _miniCamLockBtnBg;
        private Outline _miniGridBtnOutline, _miniCamLockBtnOutline;
        private readonly RectTransform[] _miniCtrlRects = new RectTransform[4];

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

        // Barra Global de Producao
        private RectTransform _globalQueueBar;
        private Text _globalQueueTitleTxt, _globalQueueEmptyTxt;
        private GameObject _globalQueueOverflowPill;
        private Text _globalQueueOverflowTxt;
        private ScrollRect _globalQueueScroll;
        private RectTransform _globalQueueContent;
        private sealed class GlobalQueueRowWidgets
        {
            public GameObject Go;
            public RectTransform Rt;
            public RawImage Icon;
            public Image Fill;
            public Text Label;
            public SquadGlobalQueueClickRelay Relay;
        }
        private readonly List<GlobalQueueRowWidgets> _globalQueueRows = new List<GlobalQueueRowWidgets>();
        private readonly List<SquadGlobalQueueItem> _globalQueueItems = new List<SquadGlobalQueueItem>();

        // Command Card 4x3 + Paginacao + Autocast + Cost Pill + Hover
        private readonly Image[] _cmdBg = new Image[12];
        private readonly Outline[] _cmdOutline = new Outline[12];
        private readonly GameObject[] _cmdAutocastRing = new GameObject[12];
        private readonly RawImage[] _cmdIcon = new RawImage[12];
        private readonly RawImage[] _cmdAutocastIcon = new RawImage[12];
        private readonly Image[] _cmdAutocastDot = new Image[12];
        private readonly GameObject[] _cmdCostPill = new GameObject[12];
        private readonly Image[] _cmdCostBg = new Image[12];
        private readonly Text[] _cmdCostTxt = new Text[12];
        private readonly Text[] _cmdLabel = new Text[12];
        private readonly GameObject[] _cmdKeyChip = new GameObject[12];
        private readonly Text[] _cmdKey = new Text[12];
        private readonly Image[] _cmdCd = new Image[12];
        private readonly Text[] _cmdCdText = new Text[12];
        private readonly Button[] _cmdBtn = new Button[12];
        private readonly SquadCommandRightClickRelay[] _cmdRightRelay = new SquadCommandRightClickRelay[12];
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

        // Rich structured tooltip
        private RectTransform _tooltip;
        private RawImage _tooltipIcon;
        private RectTransform _tooltipIconRt;
        private Text _tooltipTitle;
        private Image _tooltipDivider;
        private Text _tooltipText;
        private string _lastTooltipKey;
        private float _lastTooltipRootW, _lastTooltipRootH;
        private RectTransform _tooltipAnchorRt;

        // Selection panel (Single + 2x2 Telemetry Grid + Queue PNGs + Multi)
        private RectTransform _singlePanel, _multiPanel, _selBadgeRow, _telemetryGrid;
        private Image _telemetryDivider;
        private readonly Text[] _telLabel = new Text[4];
        private readonly Text[] _telValue = new Text[4];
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
        private readonly List<(Button btn, Image hp, Image mp, RawImage portrait, GameObject portBackdrop, Text label, RectTransform labelRt, Image bg, Outline outline)> _multiCards =
            new List<(Button, Image, Image, RawImage, GameObject, Text, RectTransform, Image, Outline)>();
        private readonly List<(int id, string label, float hp01, bool active)> _multiAllItems =
            new List<(int, string, float, bool)>();
        private Text _multiSummaryTxt;
        private Button _multiPrevBtn, _multiNextBtn;
        private Text _multiPageTxt;
        private int _multiPage;
        private sealed class QueueSlotWidgets
        {
            public Button Btn;
            public RawImage Icon;
            public Image Fill;
            public Text Label;
        }
        private readonly List<QueueSlotWidgets> _queueSlots = new List<QueueSlotWidgets>(5);
        private readonly string[] _queueTooltips = new string[5];
        private readonly List<int> _multiIds = new List<int>();

        // Hero Cards (F1..F5)
        private readonly List<(Button btn, RawImage portrait, Text initials, Text name, Image hp, Image mp, Image xp, Text level, Image frame, Outline outline, GameObject badgeGo, Text badgeTxt)> _heroCards =
            new List<(Button, RawImage, Text, Text, Image, Image, Image, Text, Image, Outline, GameObject, Text)>();
        private readonly string[] _heroTooltips = new string[MaxHeroCards];
        private readonly List<int> _heroIds = new List<int>();
        private readonly Dictionary<int, int> _lastHeroLevels = new Dictionary<int, int>();
        private readonly Dictionary<int, float> _heroLevelUpGlowUntil = new Dictionary<int, float>();
        private readonly bool[] _heroCardGlowRequested = new bool[MaxHeroCards];
        private float _lastHeroClick;
        private int _lastHeroClickId;

        // Barras de vida flutuantes
        private RectTransform _barsRoot;
        private readonly List<(RectTransform rt, Image fill, Image bg)> _barPool = new List<(RectTransform, Image, Image)>();
        private int _barsUsed;

        // Modais com scrim, close X, container de settings embutido, KPIs e reward emphasis
        private RectTransform _modalScrim;
        private Button _modalScrimBtn;
        private RectTransform _modal;
        private RawImage _modalBgArt;
        private Image _modalFrameOverlay;
        private Image _modalTitleDivider;
        private Button _modalCloseBtn;
        private Text _modalTitle, _modalBody;
        private RectTransform _modalBodyScrollRt;
        private ScrollRect _modalBodyScroll;
        private RectTransform _modalKpiStrip;
        private RectTransform _modalRewardStrip;
        private Text _modalRewardTxt;
        private RectTransform _modalButtons;
        private bool _modalAllowBackdropClose = true;
        private bool _lastModalHasSettings;
        private Vector4 _currentModalFrameBorder = ModalAnuBorder;
        private SquadEndScreenView _endScreen;

        // Cache de Transforms para IsPointerOverHud
        private readonly List<RectTransform> _hudHitRects = new List<RectTransform>(24);
        private RectTransform _cachedTnDockRt, _cachedTnBuildStripRt, _cachedTnTutorialCardRt;
        private TerraNovaRtsHudOverlay _cachedTnOverlay;
        private float _tnLookupCooldown;
        private bool _lastCompactTutActive;

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture> CommandIconCache = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture> EntityPortraitCache = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Sprite> FrameSpriteCache = new Dictionary<string, Sprite>(StringComparer.OrdinalIgnoreCase);
        private static Texture2D _gridIconTex;
        private static Sprite _white;

        public static SquadHud Create(Transform parent)
        {
            var go = new GameObject("SquadHud", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            var scaler = go.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(SquadHudLayoutMetrics.ReferenceWidth, SquadHudLayoutMetrics.ReferenceHeight);
            scaler.matchWidthOrHeight = SquadHudLayoutMetrics.MatchWidthOrHeight;
            var hud = go.AddComponent<SquadHud>();
            hud.Build();
            return hud;
        }

        // ── Construcao da UI ─────────────────────────────────────────────

        private void Build()
        {
            _lastLang = ActiveLang;
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            _titleFont = PlanetDiscover.Presentation.Party.PartyUiKit.TitleFont;
            Root = (RectTransform)transform;
            _barsRoot = NewRect("HealthBars", Root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            BuildTopBar();
            BuildUnifiedTacticalBar();
            BuildMusicVolumePopup();
            BuildStatusChipsAndToasts();
            BuildMinimapIsland();
            BuildSelectionIsland();
            BuildCommandIsland();
            BuildBuildPalette();
            BuildHeroCards();
            BuildGlobalQueueBar();
            BuildSelectionBox();
            BuildTooltip();
            BuildModal();
            _endScreen = SquadEndScreenView.Create(Root.transform, _titleFont, _font);

            // Cache de RectTransforms fixos das 3 ilhas e barras (SEM _bottomBar — cliques nos vaos passam direto para o mundo!)
            _hudHitRects.Clear();
            _hudHitRects.Add(_miniFrame);
            _hudHitRects.Add(_selectionPanel);
            _hudHitRects.Add(_commandCard);
            _hudHitRects.Add(_cmdPageBar);
            _hudHitRects.Add(_topBar);
            if (SquadTopHudRules.ShowTacticalBar && _tacticalBar != null)
                _hudHitRects.Add(_tacticalBar);
            _hudHitRects.Add(_globalQueueBar);
            _hudHitRects.Add(_modalScrim);
            _hudHitRects.Add(_modal);
            if (_endScreen != null && _endScreen.transform is RectTransform endScreenRt)
                _hudHitRects.Add(endScreenRt);
            for (int i = 0; i < _heroCards.Count; i++)
                _hudHitRects.Add((RectTransform)_heroCards[i].btn.transform);
            _hudHitRects.Add(_tooltip);
            _hudHitRects.Add(_underAttackChip);
            if (SquadTopHudRules.ShowPopCapWarnChip && _popCapWarnChip != null)
                _hudHitRects.Add(_popCapWarnChip);
            if (SquadTopHudRules.ShowMusicVolumeButton && _musicPopup != null)
                _hudHitRects.Add(_musicPopup);

            GameSettingsManager.OnSettingsChanged -= HandleSettingsChanged;
            GameSettingsManager.OnSettingsChanged += HandleSettingsChanged;
            SetMusicVolumeDisplay(GameSettingsManager.MusicVolume);
            SetMatchClockControls(_currentGameSpeed, _isGamePaused);

            ApplyResponsiveLayout(
                Root.rect.width > 0f ? Root.rect.width : SquadHudLayoutMetrics.ReferenceWidth,
                Root.rect.height > 0f ? Root.rect.height : SquadHudLayoutMetrics.ReferenceHeight);
        }

        private void BuildTopBar()
        {
            float initialW = SquadTopHudRules.ComputeTopBarContentWidth(false, false);
            _topBar = Panel("TopBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -SquadHudLayoutMetrics.TopEdgeMargin),
                new Vector2(initialW, SquadTopHudRules.TopBarHeight), new Vector2(0.5f, 1f));
            _topBar.GetComponent<Image>().color = new Color(0.031f, 0.031f, 0.035f, 0.94f);
            Color hairlineBorder = new Color(0.847f, 0.706f, 0.424f, 0.45f);
            AddBorderEdge(_topBar, "BorderTop", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -1f), Vector2.zero, hairlineBorder);
            AddBorderEdge(_topBar, "BorderBottom", new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 1f), hairlineBorder);
            AddBorderEdge(_topBar, "BorderLeft", new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(1f, 0f), hairlineBorder);
            AddBorderEdge(_topBar, "BorderRight", new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(-1f, 0f), Vector2.zero, hairlineBorder);

            float barH = SquadTopHudRules.TopBarHeight;
            float x = SquadTopHudRules.TopBarCompactPadX;

            // Grupo 1: Recursos essenciais (sem sub-taxas /m na barra; taxas completas ficam no tooltip)
            _crystalHoverRect = NewTopZone("CrystalZone", _topBar, x, SquadTopHudRules.TopBarCrystalWidth);
            _iconCrystal = AddHudIcon(_topBar, "IconCrystal", PcIconsRoot + "icon_pc_crystal", new Vector2(x + 2f, -11f), 20f, preserveAspect: true);
            _minerals = Label(_topBar, "Minerals", "0", 15, TextAnchor.MiddleLeft, new Vector2(x + 26f, 0f), new Vector2(SquadTopHudRules.TopBarCrystalWidth - 26f, barH), CyanTelemetry);
            _minerals.fontStyle = FontStyle.Bold;
            SetBestFit(_minerals, 10, 15);
            _mineralsRate = Label(_topBar, "MineralsRate", "+0/m", 11, TextAnchor.MiddleLeft, new Vector2(x + 26f, -24f), new Vector2(SquadTopHudRules.TopBarCrystalWidth - 26f, 16f), new Color(0.45f, 0.86f, 0.96f));
            SetBestFit(_mineralsRate, 10, 11);
            _mineralsRate.gameObject.SetActive(SquadTopHudRules.ShowSubRatesInTopBar);
            x += SquadTopHudRules.TopBarCrystalWidth + SquadTopHudRules.TopBarItemGap;

            _metalHoverRect = NewTopZone("MetalZone", _topBar, x, SquadTopHudRules.TopBarMetalWidth);
            _iconMetal = AddHudIcon(_topBar, "IconMetal", PcIconsRoot + "icon_pc_metal", new Vector2(x + 2f, -11f), 20f, preserveAspect: true);
            _metals = Label(_topBar, "Metals", "0", 15, TextAnchor.MiddleLeft, new Vector2(x + 26f, 0f), new Vector2(SquadTopHudRules.TopBarMetalWidth - 26f, barH), new Color(1f, 0.74f, 0.38f));
            _metals.fontStyle = FontStyle.Bold;
            SetBestFit(_metals, 10, 15);
            _metalsRate = Label(_topBar, "MetalsRate", "+0/m", 11, TextAnchor.MiddleLeft, new Vector2(x + 26f, -24f), new Vector2(SquadTopHudRules.TopBarMetalWidth - 26f, 16f), new Color(0.95f, 0.68f, 0.34f));
            SetBestFit(_metalsRate, 10, 11);
            _metalsRate.gameObject.SetActive(SquadTopHudRules.ShowSubRatesInTopBar);
            x += SquadTopHudRules.TopBarMetalWidth + SquadTopHudRules.TopBarItemGap;

            _organicHoverRect = NewTopZone("OrganicHoverZone", _topBar, x, SquadTopHudRules.TopBarOrganicWidth);
            _iconOrganic = AddHudIcon(_topBar, "IconOrganic", PcIconsRoot + "icon_pc_organic", new Vector2(x + 2f, -11f), 20f, preserveAspect: true);
            _organic = Label(_topBar, "Organic", "0", 15, TextAnchor.MiddleLeft, new Vector2(x + 26f, 0f), new Vector2(SquadTopHudRules.TopBarOrganicWidth - 26f, barH), new Color(0.48f, 0.96f, 0.68f));
            _organic.fontStyle = FontStyle.Bold;
            SetBestFit(_organic, 10, 15);
            _organicRate = Label(_topBar, "OrganicRate", "+0/m", 11, TextAnchor.MiddleLeft, new Vector2(x + 26f, -24f), new Vector2(SquadTopHudRules.TopBarOrganicWidth - 26f, 16f), new Color(0.38f, 0.88f, 0.58f));
            SetBestFit(_organicRate, 10, 11);
            _organicRate.gameObject.SetActive(SquadTopHudRules.ShowSubRatesInTopBar);
            x += SquadTopHudRules.TopBarOrganicWidth;

            _topDivRes = AddVerticalHairline(_topBar, "DivRes", x + 6f, -10f, 22f);
            x += SquadTopHudRules.TopBarDividerSlotWidth;

            // Grupo 2: Suprimento (info de Upkeep preservada no tooltip do Supply)
            _supplyHoverRect = NewTopZone("SupplyZone", _topBar, x, SquadTopHudRules.TopBarSupplyWidth);
            _iconSupply = AddHudIcon(_topBar, "IconSupply", PcIconsRoot + "icon_pc_supply", new Vector2(x + 2f, -11f), 20f, preserveAspect: true);
            _supply = Label(_topBar, "Supply", "0/0", 15, TextAnchor.MiddleLeft, new Vector2(x + 26f, 0f), new Vector2(SquadTopHudRules.TopBarSupplyWidth - 26f, barH), IvoryText);
            _supply.fontStyle = FontStyle.Bold;
            SetBestFit(_supply, 10, 15);
            x += SquadTopHudRules.TopBarSupplyWidth;

            var upPanel = Panel("UpkeepBadge", _topBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(x, -6f), new Vector2(168f, 30f), new Vector2(0f, 1f));
            _upkeepPanel = upPanel;
            _upkeepBg = upPanel.GetComponent<Image>();
            _upkeepBg.color = ObsidianDeep;
            _upkeepOutline = upPanel.gameObject.AddComponent<Outline>();
            _upkeepOutline.effectColor = new Color(0.32f, 0.92f, 0.56f, 0.80f);
            _upkeepIcon = AddHudIcon(upPanel, "IconUpkeep", PcIconsRoot + "icon_pc_upkeep_none", new Vector2(6f, -5f), 20f);
            _upkeepTxt = Label(upPanel, "UpkeepTxt", "100% " + UpkeepBandLoc(0), 11, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(136f, 30f), new Color(0.55f, 1f, 0.72f));
            _upkeepTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_upkeepTxt, 10, 12);
            upPanel.gameObject.SetActive(SquadTopHudRules.ShowUpkeepBadge);

            // Clutter oculto (preserva campos para compatibilidade zero risco)
            _clockHoverRect = NewTopZone("ClockZone", _topBar, x, 92f);
            _clock = Label(_topBar, "Clock", "00:00:00", 15, TextAnchor.MiddleCenter, new Vector2(x, 0f), new Vector2(92f, barH), GoldText);
            _clock.fontStyle = FontStyle.Bold;
            SetBestFit(_clock, 11, 15);
            _clockHoverRect.gameObject.SetActive(SquadTopHudRules.ShowClockInTopBar);
            _clock.gameObject.SetActive(SquadTopHudRules.ShowClockInTopBar);

            // Divisor opcional entre Supply e chips contextuais (Wave / IdleWorkers)
            _topDivWave = AddVerticalHairline(_topBar, "DivWave", x + 6f, -10f, 22f);
            _topDivWave.gameObject.SetActive(false);

            // Chip contextual: Wave (oculto quando AutoWavesEnabled == false)
            _waveHoverRect = NewTopZone("WaveZone", _topBar, x, SquadTopHudRules.TopBarWaveWidth);
            _iconWave = AddHudIcon(_topBar, "IconWave", PcIconsRoot + "icon_pc_wave", new Vector2(x + 2f, -12f), 18f, preserveAspect: true);
            _waveBadge = Label(_topBar, "WaveBadge", "", 12, TextAnchor.MiddleLeft, new Vector2(x + 24f, 0f), new Vector2(SquadTopHudRules.TopBarWaveWidth - 26f, barH), new Color(0.68f, 0.98f, 0.86f));
            _waveBadge.fontStyle = FontStyle.Bold;
            SetBestFit(_waveBadge, 10, 12);
            _waveHoverRect.gameObject.SetActive(false);
            _iconWave.gameObject.SetActive(false);
            _waveBadge.gameObject.SetActive(false);

            // Chip contextual: Operarios ociosos (oculto quando idleCount == 0)
            _idleBtn = MakeButton(_topBar, "IdleWorkers", new Vector2(x, -6f), new Vector2(SquadTopHudRules.TopBarIdleWorkersWidth, 30f), () => OnIdleWorkerClicked?.Invoke());
            _idleBg = _idleBtn.GetComponent<Image>();
            _idleOutline = _idleBtn.GetComponent<Outline>();
            AddHudIcon((RectTransform)_idleBtn.transform, "IconWorker", IconIdleWorkerPath, new Vector2(6f, -6f), 18f, preserveAspect: true);
            _idleWorkers = Label((RectTransform)_idleBtn.transform, "Txt", "0", 12, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(SquadTopHudRules.TopBarIdleWorkersWidth - 32f, 30f), IvoryText);
            _idleWorkers.fontStyle = FontStyle.Bold;
            SetBestFit(_idleWorkers, 10, 13);
            _idleBtn.gameObject.SetActive(false);

            // Botao Exercito oculto (hotkeys Z/F4 permanecem ativas em Input.cs)
            _armyBtn = MakeButton(_topBar, "SelectArmy", new Vector2(x, -6f), new Vector2(174f, 30f), () => OnSelectArmyClicked?.Invoke());
            _armyBg = _armyBtn.GetComponent<Image>();
            _armyOutline = _armyBtn.GetComponent<Outline>();
            if (_armyOutline != null) _armyOutline.effectColor = GoldBorder;
            AddHudIcon((RectTransform)_armyBtn.transform, "IconArmy", PcIconsRoot + "icon_pc_army", new Vector2(6f, -5f), 20f, preserveAspect: true);
            _armyText = Label((RectTransform)_armyBtn.transform, "Txt", ArmyCountText(0), 12, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(142f, 30f), IvoryText);
            SetBestFit(_armyText, 10, 12);
            _armyBtn.gameObject.SetActive(SquadTopHudRules.ShowSelectArmyButton);

            _topDivCtrl = AddVerticalHairline(_topBar, "DivCtrl", x + 6f, -10f, 22f);

            // Grupo final: Velocidade compacta + Menu
            _speedBtn = MakeButton(_topBar, "SpeedToggle", new Vector2(x, -6f), new Vector2(SquadTopHudRules.TopBarSpeedWidth, 30f), CycleGameSpeed);
            _speedBg = _speedBtn.GetComponent<Image>();
            _speedOutline = _speedBtn.GetComponent<Outline>();
            _speedIcon = AddHudIcon((RectTransform)_speedBtn.transform, "IconSpeed", IconSpeed1xPath, new Vector2(5f, -7f), 16f, preserveAspect: true);
            _speedTxt = Label((RectTransform)_speedBtn.transform, "Txt", "1x", 12, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(SquadTopHudRules.TopBarSpeedWidth - 26f, 30f), CyanTelemetry);
            _speedTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_speedTxt, 10, 12);

            _pauseBtn = MakeButton(_topBar, "PauseToggle", new Vector2(x, -6f), new Vector2(62f, 30f), TogglePauseFromHud);
            _pauseBg = _pauseBtn.GetComponent<Image>();
            _pauseOutline = _pauseBtn.GetComponent<Outline>();
            _pauseIcon = AddHudIcon((RectTransform)_pauseBtn.transform, "IconPause", IconPausePath, new Vector2(22f, -6f), 18f, preserveAspect: true);
            bool hasPauseIcon = _pauseIcon != null && _pauseIcon.enabled;
            _pauseTxt = Label((RectTransform)_pauseBtn.transform, "Txt", "II", 12, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(62f, 30f), GoldText);
            _pauseTxt.fontStyle = FontStyle.Bold;
            _pauseTxt.enabled = !hasPauseIcon;
            SetBestFit(_pauseTxt, 10, 12);
            _pauseBtn.gameObject.SetActive(SquadTopHudRules.ShowPauseButton);

            _musicBtn = MakeButton(_topBar, "MusicVolBtn", new Vector2(x, -6f), new Vector2(72f, 30f), ToggleMusicVolumePopup);
            _musicBg = _musicBtn.GetComponent<Image>();
            _musicOutline = _musicBtn.GetComponent<Outline>();
            var musIcon = AddHudIcon((RectTransform)_musicBtn.transform, "IconMusic", AudioTabIconPath, new Vector2(6f, -7f), 16f, preserveAspect: true);
            int initMusPct = Mathf.RoundToInt(Mathf.Clamp01(GameSettingsManager.MusicVolume) * 100f);
            bool hasMusIcon = musIcon != null && musIcon.enabled;
            _musicBtnTxt = Label((RectTransform)_musicBtn.transform, "Txt", initMusPct + "%", 11, TextAnchor.MiddleCenter,
                new Vector2(hasMusIcon ? 24f : 0f, 0f),
                new Vector2(hasMusIcon ? 44f : 72f, 30f), IvoryText);
            _musicBtnTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_musicBtnTxt, 10, 11);
            _musicBtn.gameObject.SetActive(SquadTopHudRules.ShowMusicVolumeButton);

            float menuW = SquadTopHudRules.TopBarMenuWidth;
            _menuBtn = MakeButton(_topBar, "Menu", new Vector2(x, -6f), new Vector2(menuW, 30f), () => OnMenuClicked?.Invoke());
            ApplyGoldButtonFrame(_menuBtn, menuW, 30f);
            var setIcon = AddHudIcon((RectTransform)_menuBtn.transform, "IconMenu", IconSettingsPath, new Vector2(10f, -7f), 16f, preserveAspect: true);
            bool hasSetIcon = setIcon != null && setIcon.enabled;
            _menuTxt = Label((RectTransform)_menuBtn.transform, "Txt", MenuButtonCompactLabel(), 12, TextAnchor.MiddleCenter,
                new Vector2(hasSetIcon ? 30f : 4f, 0f),
                new Vector2(menuW - (hasSetIcon ? 38f : 8f), 30f), GoldText);
            _menuTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_menuTxt, 10, 12);

            LayoutTopBarCompact();
        }

        private void LayoutTopBarCompact()
        {
            if (_topBar == null) return;
            bool showWave = _lastShowWaveBadge;
            bool showIdle = _lastShowIdleWorkersChip;
            float x = SquadTopHudRules.TopBarCompactPadX;

            PositionTopZone(_crystalHoverRect, _iconCrystal, _minerals, _mineralsRate, x, SquadTopHudRules.TopBarCrystalWidth, 26f);
            x += SquadTopHudRules.TopBarCrystalWidth + SquadTopHudRules.TopBarItemGap;

            PositionTopZone(_metalHoverRect, _iconMetal, _metals, _metalsRate, x, SquadTopHudRules.TopBarMetalWidth, 26f);
            x += SquadTopHudRules.TopBarMetalWidth + SquadTopHudRules.TopBarItemGap;

            PositionTopZone(_organicHoverRect, _iconOrganic, _organic, _organicRate, x, SquadTopHudRules.TopBarOrganicWidth, 26f);
            x += SquadTopHudRules.TopBarOrganicWidth;

            if (_topDivRes != null)
                _topDivRes.anchoredPosition = new Vector2(x + 6f, -10f);
            x += SquadTopHudRules.TopBarDividerSlotWidth;

            PositionTopZone(_supplyHoverRect, _iconSupply, _supply, null, x, SquadTopHudRules.TopBarSupplyWidth, 26f);
            x += SquadTopHudRules.TopBarSupplyWidth;

            bool showMidDiv = showWave || showIdle;
            if (_topDivWave != null)
            {
                if (_topDivWave.gameObject.activeSelf != showMidDiv)
                    _topDivWave.gameObject.SetActive(showMidDiv);
                if (showMidDiv)
                    _topDivWave.anchoredPosition = new Vector2(x + 6f, -10f);
            }
            if (showMidDiv)
                x += SquadTopHudRules.TopBarDividerSlotWidth;

            if (_waveHoverRect != null && _waveHoverRect.gameObject.activeSelf != showWave)
                _waveHoverRect.gameObject.SetActive(showWave);
            if (_iconWave != null && _iconWave.gameObject.activeSelf != showWave)
                _iconWave.gameObject.SetActive(showWave);
            if (_waveBadge != null && _waveBadge.gameObject.activeSelf != showWave)
                _waveBadge.gameObject.SetActive(showWave);
            if (showWave)
            {
                PositionTopZone(_waveHoverRect, _iconWave, _waveBadge, null, x, SquadTopHudRules.TopBarWaveWidth, 24f);
                x += SquadTopHudRules.TopBarWaveWidth + SquadTopHudRules.TopBarItemGap;
            }

            if (_idleBtn != null)
            {
                if (_idleBtn.gameObject.activeSelf != showIdle)
                    _idleBtn.gameObject.SetActive(showIdle);
                if (showIdle)
                {
                    ((RectTransform)_idleBtn.transform).anchoredPosition = new Vector2(x, -6f);
                    x += SquadTopHudRules.TopBarIdleWorkersWidth + SquadTopHudRules.TopBarItemGap;
                }
            }

            if (_topDivCtrl != null)
                _topDivCtrl.anchoredPosition = new Vector2(x + 6f, -10f);
            x += SquadTopHudRules.TopBarDividerSlotWidth;

            if (_speedBtn != null)
                ((RectTransform)_speedBtn.transform).anchoredPosition = new Vector2(x, -6f);
            x += SquadTopHudRules.TopBarSpeedWidth + SquadTopHudRules.TopBarItemGap;

            if (_menuBtn != null)
                ((RectTransform)_menuBtn.transform).anchoredPosition = new Vector2(x, -6f);

            float targetW = SquadTopHudRules.ComputeTopBarContentWidth(showWave, showIdle);
            _topBar.sizeDelta = new Vector2(targetW, SquadTopHudRules.TopBarHeight);
            float availW = _lastTopAvailW > 1f ? _lastTopAvailW : SquadTopHudRules.TopBarMaxWidth;
            float topScale = Mathf.Clamp(availW / Mathf.Max(1f, targetW), 0.52f, 1f);
            _topBar.localScale = new Vector3(topScale, topScale, 1f);
        }

        private static void PositionTopZone(RectTransform hoverRect, RawImage icon, Text valueLabel, Text rateLabel, float x, float width, float textOffsetX)
        {
            if (hoverRect != null)
            {
                hoverRect.anchoredPosition = new Vector2(x, -2f);
                hoverRect.sizeDelta = new Vector2(width, SquadTopHudRules.TopBarHeight - 4f);
            }
            if (icon != null)
                icon.rectTransform.anchoredPosition = new Vector2(x + 2f, -(SquadTopHudRules.TopBarHeight - icon.rectTransform.sizeDelta.y) * 0.5f);
            if (valueLabel != null)
            {
                valueLabel.rectTransform.anchoredPosition = new Vector2(x + textOffsetX, 0f);
                valueLabel.rectTransform.sizeDelta = new Vector2(Mathf.Max(20f, width - textOffsetX), SquadTopHudRules.TopBarHeight);
            }
            if (rateLabel != null)
            {
                rateLabel.rectTransform.anchoredPosition = new Vector2(x + textOffsetX, -24f);
                rateLabel.rectTransform.sizeDelta = new Vector2(Mathf.Max(20f, width - textOffsetX), 16f);
            }
        }

        private void BuildUnifiedTacticalBar()
        {
            _totalGroundClasses = ComputeDynamicGroundClassCount();
            _tacticalBar = GlassPanel("TacticalBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -SquadHudLayoutMetrics.TacticalBarTop),
                new Vector2(SquadHudLayoutMetrics.TacticalBarBaseWidth, TacticalBaseHeight), new Vector2(0.5f, 1f),
                targetCornerPx: 11f, fallbackOutline: GoldBorder);

            if (!SquadTopHudRules.ShowTacticalBar)
            {
                _tacticalBar.gameObject.SetActive(false);
                return;
            }

            EnsureRelayChipCount(2);

            _tacDiv1 = AddVerticalHairline(_tacticalBar, "DivRelays", 0f, -7f, 20f);

            _orbitalBtn = MakeButton(_tacticalBar, "BtnOrbitalStrike", new Vector2(0f, -4f), new Vector2(114f, 26f), () => OnOrbitalStrikeClicked?.Invoke());
            _orbitalBg = _orbitalBtn.GetComponent<Image>();
            _orbitalOutline = _orbitalBtn.GetComponent<Outline>();
            AddHudIcon((RectTransform)_orbitalBtn.transform, "IconOrbital", PcIconsRoot + "icon_pc_orbital", new Vector2(4f, -5f), 16f, preserveAspect: true);
            _orbitalTxt = Label((RectTransform)_orbitalBtn.transform, "Txt", "[O] " + OrbitalWord(), 10, TextAnchor.MiddleCenter, new Vector2(21f, 0f), new Vector2(90f, 26f), CyanTelemetry);
            _orbitalTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_orbitalTxt, 10, 11);

            _attackMoveBtn = MakeButton(_tacticalBar, "BtnAttackMove", new Vector2(0f, -4f), new Vector2(98f, 26f), () => OnAttackMoveClicked?.Invoke());
            _attackMoveBg = _attackMoveBtn.GetComponent<Image>();
            _attackMoveOutline = _attackMoveBtn.GetComponent<Outline>();
            AddHudIcon((RectTransform)_attackMoveBtn.transform, "IconAtkMove", PcIconsRoot + "icon_pc_attack_move", new Vector2(4f, -5f), 16f, preserveAspect: true);
            _attackMoveTxt = Label((RectTransform)_attackMoveBtn.transform, "Txt", AttackMoveBtnLabel(false), 10, TextAnchor.MiddleCenter, new Vector2(21f, 0f), new Vector2(74f, 26f), new Color(1f, 0.76f, 0.48f));
            _attackMoveTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_attackMoveTxt, 10, 10);

            _quickBuildBtn = MakeButton(_tacticalBar, "BtnQuickBuild", new Vector2(0f, -4f), new Vector2(112f, 26f), () => OnQuickBuildClicked?.Invoke());
            _quickBuildBg = _quickBuildBtn.GetComponent<Image>();
            _quickBuildBg.color = ObsidianDeep;
            _quickBuildOutline = _quickBuildBtn.GetComponent<Outline>();
            if (_quickBuildOutline != null) _quickBuildOutline.effectColor = new Color(0.42f, 0.92f, 0.62f, 0.72f);
            AddHudIcon((RectTransform)_quickBuildBtn.transform, "IconBuild", PcIconsRoot + "icon_pc_build", new Vector2(4f, -5f), 16f, preserveAspect: true);
            _quickBuildTxt = Label((RectTransform)_quickBuildBtn.transform, "Txt", "[B] " + QuickBuildWord(), 10, TextAnchor.MiddleCenter, new Vector2(21f, 0f), new Vector2(88f, 26f), new Color(0.68f, 1f, 0.78f));
            _quickBuildTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_quickBuildTxt, 10, 10);

            _tacDiv2 = AddVerticalHairline(_tacticalBar, "DivConquest", 0f, -7f, 20f);

            // 6 icon+hotkey pills compactos (incl. Bestiario com icon_pc_bestiary!) — tooltip mostra nome completo localizado
            string[] cqNames = { "BtnUpgrades", "BtnClasses", "BtnMonShips", "BtnTechTree", "BtnArchon", "BtnBestiary" };
            string[] cqKeys = { "U", "T", "N", "K", "I", "L" };
            string[] cqIcons =
            {
                PcIconsRoot + "icon_pc_upgrade",
                PcIconsRoot + "icon_pc_army",
                PcIconsRoot + "icon_pc_air_unit",
                PcIconsRoot + "icon_pc_tech_tree",
                PcIconsRoot + "icon_pc_archon_gate",
                IconBestiaryPath
            };
            Color[] cqColors =
            {
                GoldText,
                CyanTelemetry,
                new Color(0.52f, 0.98f, 0.72f),
                new Color(0.62f, 0.95f, 0.88f),
                CrimsonDanger,
                new Color(1f, 0.82f, 0.45f)
            };
            for (int ci = 0; ci < 6; ci++)
            {
                int modalIdx = _conquestTabModalIdx[ci];
                var btn = MakeButton(_tacticalBar, cqNames[ci], new Vector2(0f, -4f), new Vector2(44f, 26f), () => OnOpenConquestModal?.Invoke(modalIdx));
                var ol = btn.GetComponent<Outline>();
                if (ol != null) ol.effectColor = new Color(cqColors[ci].r, cqColors[ci].g, cqColors[ci].b, 0.62f);
                AddHudIcon((RectTransform)btn.transform, "Icon", cqIcons[ci], new Vector2(4f, -5f), 16f, preserveAspect: true);
                var keyLbl = Label((RectTransform)btn.transform, "Txt", cqKeys[ci], 10, TextAnchor.MiddleCenter, new Vector2(21f, 0f), new Vector2(21f, 26f), cqColors[ci]);
                keyLbl.fontStyle = FontStyle.Bold;
                SetBestFit(keyLbl, 10, 11);
                AddHoverEffect(btn.gameObject, ol, new Color(cqColors[ci].r, cqColors[ci].g, cqColors[ci].b, 1f), 1.06f);
                _conquestTabBtns[ci] = btn;
                _conquestBarBtnTexts.Add(keyLbl);
            }

            _tacDiv3 = AddVerticalHairline(_tacticalBar, "DivGroups", 0f, -7f, 20f);

            for (int gi = 0; gi < ControlGroupCount; gi++)
            {
                int groupNum = gi < 9 ? gi + 1 : 0;
                var gb = MakeButton(_tacticalBar, "GroupChip" + groupNum, new Vector2(0f, -4f), new Vector2(32f, 26f), () => OnControlGroupClicked?.Invoke(groupNum));
                _groupBtn[gi] = gb;
                _groupBg[gi] = gb.GetComponent<Image>();
                _groupOutline[gi] = gb.GetComponent<Outline>();
                _groupTxt[gi] = Label((RectTransform)gb.transform, "Txt", $"{groupNum}:0", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(32f, 26f), MutedSlate);
                _groupTxt[gi].fontStyle = FontStyle.Bold;
                SetBestFit(_groupTxt[gi], 10, 10);
            }

            LayoutTacticalBar(2);
        }

        private void BuildStatusChipsAndToasts()
        {
            var uaBtn = MakeButton(Root, "UnderAttackChip", Vector2.zero, new Vector2(214f, 30f), () => OnUnderAttackJumpClicked?.Invoke());
            _underAttackChip = (RectTransform)uaBtn.transform;
            _underAttackChip.anchorMin = _underAttackChip.anchorMax = new Vector2(1f, 1f);
            _underAttackChip.pivot = new Vector2(1f, 1f);
            _underAttackChip.anchoredPosition = new Vector2(-12f, -(_lastTopChromeBottom + 8f));
            _underAttackBg = uaBtn.GetComponent<Image>();
            _underAttackBg.color = ObsidianDanger;
            _underAttackOutline = uaBtn.GetComponent<Outline>();
            if (_underAttackOutline != null) _underAttackOutline.effectColor = CrimsonDanger;
            AddHudIcon(_underAttackChip, "IconWarn", PcIconsRoot + "icon_pc_warning", new Vector2(7f, -6f), 18f, preserveAspect: true);
            _underAttackTxt = Label(_underAttackChip, "Txt", UnderAttackChipText(0), 11, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(180f, 30f), new Color(1f, 0.72f, 0.74f));
            _underAttackTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_underAttackTxt, 10, 11);
            _underAttackChip.gameObject.SetActive(false);

            _popCapWarnChip = Panel("PopCapWarnChip", Root, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-234f, -(_lastTopChromeBottom + 8f)), new Vector2(198f, 30f), new Vector2(1f, 1f));
            _popCapWarnBg = _popCapWarnChip.GetComponent<Image>();
            _popCapWarnBg.color = ObsidianAmber;
            _popCapWarnOutline = _popCapWarnChip.gameObject.AddComponent<Outline>();
            _popCapWarnOutline.effectColor = new Color(1f, 0.68f, 0.28f, 0.92f);
            AddHudIcon(_popCapWarnChip, "IconSupplyWarn", PcIconsRoot + "icon_pc_supply", new Vector2(7f, -6f), 18f, preserveAspect: true);
            _popCapWarnTxt = Label(_popCapWarnChip, "Txt", SupplyFullText(), 11, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(164f, 30f), GoldText);
            _popCapWarnTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_popCapWarnTxt, 10, 11);
            _popCapWarnChip.gameObject.SetActive(false);

            // Banner de Perigo de Bioma
            _hazardBanner = GlassPanel("BiomeHazardBanner", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -_lastTopStackBaseY), new Vector2(600f, 34f), new Vector2(0.5f, 1f),
                targetCornerPx: 11f, fallbackOutline: new Color(1f, 0.48f, 0.18f, 0.92f));
            _hazardBannerBorder = _hazardBanner.GetComponent<Image>();
            _hazardBannerOutline = _hazardBanner.GetComponent<Outline>();
            AddHudIcon(_hazardBanner, "IconWarn", PcIconsRoot + "icon_pc_warning", new Vector2(10f, -6f), 22f, preserveAspect: true);
            _hazardBannerTxt = Label(_hazardBanner, "Txt", "", 14, TextAnchor.MiddleCenter, new Vector2(34f, 0f), new Vector2(556f, 34f), GoldText, useTitleFont: true);
            SetBestFit(_hazardBannerTxt, 10, 14);
            _hazardBanner.gameObject.SetActive(false);

            // Toasts limitados a SquadTopHudRules.MaxVisibleAlerts
            for (int i = 0; i < SquadTopHudRules.MaxVisibleAlerts; i++)
            {
                var toastRt = Panel("Alert" + i, Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                    new Vector2(0f, -_lastTopStackBaseY - i * 32f), new Vector2(640f, 28f), new Vector2(0.5f, 1f));
                var bg = toastRt.GetComponent<Image>();
                bg.color = new Color(0.055f, 0.047f, 0.035f, 0.90f);
                bg.raycastTarget = false;
                toastRt.gameObject.AddComponent<Outline>().effectColor = GoldBorderDim;
                var cg = toastRt.gameObject.AddComponent<CanvasGroup>();
                cg.alpha = 0f;
                cg.blocksRaycasts = false;
                cg.interactable = false;

                var stripe = NewRect("Stripe", toastRt, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f));
                var stripeImg = stripe.gameObject.AddComponent<Image>();
                stripeImg.sprite = WhiteSprite;
                stripeImg.color = GoldText;
                stripeImg.raycastTarget = false;

                var icon = AddHudIcon(toastRt, "Icon", PcIconsRoot + "icon_pc_star", new Vector2(10f, -6f), 16f, preserveAspect: true);
                var lbl = Label(toastRt, "Txt", "", 13, TextAnchor.MiddleLeft, new Vector2(32f, 0f), new Vector2(598f, 28f), GoldText);
                SetBestFit(lbl, 10, 13);

                toastRt.gameObject.SetActive(false);
                _alertToasts.Add(new ToastAlertWidgets
                {
                    Go = toastRt.gameObject,
                    Rt = toastRt,
                    Group = cg,
                    Stripe = stripeImg,
                    Icon = icon,
                    Label = lbl
                });
            }

            // CenterHint toast pill (com auto-fade)
            _centerHintPill = Panel("CenterHintPill", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -_lastTopStackBaseY), new Vector2(620f, 32f), new Vector2(0.5f, 1f));
            var chImg = _centerHintPill.GetComponent<Image>();
            chImg.color = new Color(0.055f, 0.047f, 0.035f, 0.90f);
            chImg.raycastTarget = false;
            _centerHintPill.gameObject.AddComponent<Outline>().effectColor = GoldBorder;
            _centerHintGroup = _centerHintPill.gameObject.AddComponent<CanvasGroup>();
            _centerHintGroup.blocksRaycasts = false;
            _centerHintGroup.interactable = false;
            var chStripe = NewRect("Stripe", _centerHintPill, new Vector2(0f, 0f), new Vector2(0f, 1f), Vector2.zero, new Vector2(4f, 0f));
            var chStripeImg = chStripe.gameObject.AddComponent<Image>();
            chStripeImg.sprite = WhiteSprite;
            chStripeImg.color = EmeraldActive;
            chStripeImg.raycastTarget = false;
            _centerHint = Label(_centerHintPill, "CenterHint", "", 13, TextAnchor.MiddleCenter, new Vector2(12f, 0f), new Vector2(596f, 32f), new Color(0.76f, 0.98f, 0.84f));
            SetBestFit(_centerHint, 10, 13);
            _centerHintPill.gameObject.SetActive(false);
        }

        private void BuildMinimapIsland()
        {
            float inner = SquadHudLayoutMetrics.MinimapInnerSizeNormal;
            float bezel = SquadHudLayoutMetrics.MinimapBezel;
            float outer = inner + bezel * 2f;

            _miniFrame = Panel("MinimapIsland", Root, Vector2.zero, Vector2.zero,
                new Vector2(SquadHudLayoutMetrics.OuterMargin, SquadHudLayoutMetrics.OuterMargin),
                new Vector2(outer, outer), Vector2.zero);
            _miniFrame.GetComponent<Image>().color = ObsidianDeep;
            AddSlicedFrameOverlay(_miniFrame, "MinimapBezel", FrameMinimapPath, MinimapFrameBorder, 28f, outer, outer, 0.98f, fallbackOutline: GoldBorder);

            var miniGo = new GameObject("Minimap", typeof(RectTransform), typeof(RawImage), typeof(RectMask2D));
            miniGo.transform.SetParent(_miniFrame, false);
            MinimapRect = (RectTransform)miniGo.transform;
            MinimapRect.anchorMin = Vector2.zero; MinimapRect.anchorMax = Vector2.one;
            MinimapRect.offsetMin = new Vector2(bezel, bezel); MinimapRect.offsetMax = new Vector2(-bezel, -bezel);
            MinimapImage = miniGo.GetComponent<RawImage>();
            MinimapImage.color = Color.white;

            // Grade tatica sutil 3x3 (ativavel pelo botao Grid)
            _minimapGridOverlay = NewRect("MinimapGridOverlay", MinimapRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            for (int i = 1; i <= 2; i++)
            {
                float frac = i / 3f;
                var vLine = NewRect("GridV" + i, _minimapGridOverlay, new Vector2(frac, 0f), new Vector2(frac, 1f), new Vector2(-0.5f, 0f), new Vector2(0.5f, 0f));
                var vImg = vLine.gameObject.AddComponent<Image>();
                vImg.sprite = WhiteSprite; vImg.color = new Color(0.85f, 0.71f, 0.42f, 0.24f); vImg.raycastTarget = false;
                var hLine = NewRect("GridH" + i, _minimapGridOverlay, new Vector2(0f, frac), new Vector2(1f, frac), new Vector2(0f, -0.5f), new Vector2(0f, 0.5f));
                var hImg = hLine.gameObject.AddComponent<Image>();
                hImg.sprite = WhiteSprite; hImg.color = new Color(0.85f, 0.71f, 0.42f, 0.24f); hImg.raycastTarget = false;
            }
            _minimapGridOverlay.gameObject.SetActive(IsMinimapGridVisible);

            // Overlay frustum 60 FPS (4 arestas rotacionaveis para qualquer yaw de camera!)
            _minimapFrustumOverlay = NewRect("MinimapFrustumOverlay", MinimapRect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            for (int e = 0; e < 4; e++)
            {
                var eg = new GameObject("FrustumEdge" + e, typeof(RectTransform), typeof(Image));
                eg.transform.SetParent(_minimapFrustumOverlay, false);
                var ert = (RectTransform)eg.transform;
                ert.anchorMin = ert.anchorMax = Vector2.zero;
                ert.pivot = new Vector2(0f, 0.5f);
                ert.sizeDelta = new Vector2(0f, 1.8f);
                var ei = eg.GetComponent<Image>();
                ei.sprite = WhiteSprite;
                ei.color = new Color(1f, 0.94f, 0.74f, 0.96f);
                ei.raycastTarget = false;
                var eol = eg.AddComponent<Outline>();
                eol.effectColor = new Color(0f, 0f, 0f, 0.85f);
                eol.effectDistance = new Vector2(0.8f, -0.8f);
                _minimapFrustumEdges[e] = ei;
            }
            _minimapFrustumOverlay.gameObject.SetActive(false);

            // 4 botoes PNG nos cantos da moldura do minimapa (Ping, Home/Base, Cam Lock, Grid)
            _miniGridBtn = MakeMinimapCornerButton("MiniBtnGrid", _miniFrame, new Vector2(0f, 1f), new Vector2(4f, -4f), GetProceduralGridIcon(), () =>
            {
                SetMinimapGridVisible(!IsMinimapGridVisible);
                OnMinimapGridToggled?.Invoke();
            }, out _miniGridBtnBg, out _miniGridBtnOutline);
            _miniPingBtn = MakeMinimapCornerButton("MiniBtnPing", _miniFrame, new Vector2(1f, 1f), new Vector2(-4f, -4f), LoadTextureCached(IconPingPath), () =>
            {
                OnMinimapPingClicked?.Invoke();
            }, out _, out _);
            _miniCamLockBtn = MakeMinimapCornerButton("MiniBtnCamLock", _miniFrame, new Vector2(0f, 0f), new Vector2(4f, 4f), LoadTextureCached(IconLockCamPath), () =>
            {
                SetMinimapCameraLocked(!IsMinimapCameraLocked);
                OnMinimapCameraLockToggled?.Invoke();
            }, out _miniCamLockBtnBg, out _miniCamLockBtnOutline);
            _miniHomeBtn = MakeMinimapCornerButton("MiniBtnHome", _miniFrame, new Vector2(1f, 0f), new Vector2(-4f, 4f), LoadTextureCached(IconCenterCamPath), () =>
            {
                OnMinimapCenterBaseClicked?.Invoke();
            }, out _, out _);

            _miniCtrlRects[0] = (RectTransform)_miniGridBtn.transform;
            _miniCtrlRects[1] = (RectTransform)_miniPingBtn.transform;
            _miniCtrlRects[2] = (RectTransform)_miniCamLockBtn.transform;
            _miniCtrlRects[3] = (RectTransform)_miniHomeBtn.transform;

            SetMinimapGridVisible(IsMinimapGridVisible);
            SetMinimapCameraLocked(IsMinimapCameraLocked);
        }

        private Button MakeMinimapCornerButton(string name, Transform parent, Vector2 cornerAnchor, Vector2 insetPos, Texture tex, Action onClick, out Image bg, out Outline ol)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = cornerAnchor;
            rt.pivot = cornerAnchor;
            rt.anchoredPosition = insetPos;
            rt.sizeDelta = new Vector2(22f, 22f);
            bg = go.GetComponent<Image>();
            bg.sprite = WhiteSprite;
            bg.color = ObsidianDeep;
            ol = go.AddComponent<Outline>();
            ol.effectColor = GoldBorder;
            var btn = go.GetComponent<Button>();
            var cb = btn.colors;
            cb.highlightedColor = new Color(1.30f, 1.24f, 1.05f);
            cb.pressedColor = new Color(0.85f, 0.78f, 0.62f);
            btn.colors = cb;
            if (onClick != null) btn.onClick.AddListener(() => onClick());

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(go.transform, false);
            var irt = (RectTransform)iconGo.transform;
            irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 0.5f);
            irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(14f, 14f);
            var ri = iconGo.GetComponent<RawImage>();
            ri.texture = tex;
            ri.enabled = tex != null;
            ri.raycastTarget = false;
            ri.color = IvoryText;
            FitRawImageInBox(ri, tex, 14f, 14f);

            AddHoverEffect(go, ol, GoldBorderBright, 1.10f);
            return btn;
        }

        private void BuildSelectionIsland()
        {
            _selectionPanel = GlassPanel("SelectionIsland", Root, Vector2.zero, Vector2.zero,
                new Vector2(260f, SquadHudLayoutMetrics.OuterMargin),
                new Vector2(SelectionInnerBaseW, SelectionInnerBaseH), Vector2.zero,
                targetCornerPx: 20f, fallbackOutline: GoldBorder);

            _selectionInner = NewRect("SelectionInner", _selectionPanel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            _selectionInner.pivot = new Vector2(0.5f, 0.5f);
            _selectionInner.sizeDelta = new Vector2(SelectionInnerBaseW, SelectionInnerBaseH);

            // SINGLE SELECTION
            _singlePanel = NewRect("Single", _selectionInner, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            var portraitFrame = Panel("PortraitFrame", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -12f), new Vector2(144f, 144f), new Vector2(0f, 1f));
            portraitFrame.GetComponent<Image>().color = ObsidianDeep;
            AddSlicedFrameOverlay(portraitFrame, "PortraitSlotFrame", CardSlotFramePath, CardSlotBorder, 20f, 144f, 144f, 0.72f, fallbackOutline: GoldBorder);
            var p = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            p.transform.SetParent(portraitFrame, false);
            var prt = (RectTransform)p.transform;
            prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one;
            prt.offsetMin = new Vector2(5f, 5f); prt.offsetMax = new Vector2(-5f, -5f);
            _portrait = p.GetComponent<RawImage>();
            _portrait.color = Color.black;
            _portrait.raycastTarget = false;
            _portraitInitials = Label(portraitFrame, "Initials", "", 24, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(144f, 144f), new Color(0.847f, 0.706f, 0.424f, 0.78f), useTitleFont: true);

            // Coluna central (x=168..548, w=380)
            _selName = Label(_singlePanel, "Name", "", 18, TextAnchor.MiddleLeft, new Vector2(168f, -10f), new Vector2(380f, 26f), GoldText, useTitleFont: true);
            SetBestFit(_selName, 12, 18);
            _selHpText = Label(_singlePanel, "HpText", "", 12, TextAnchor.MiddleLeft, new Vector2(168f, -36f), new Vector2(380f, 18f), IvoryText);
            SetBestFit(_selHpText, 10, 12);
            _selHpFill = Bar(_singlePanel, "Hp", new Vector2(168f, -56f), new Vector2(376f, 10f), new Color(0.28f, 0.92f, 0.46f));
            _selMpFill = Bar(_singlePanel, "Mp", new Vector2(168f, -68f), new Vector2(376f, 6f), CyanTelemetry);
            _selXpFill = Bar(_singlePanel, "Xp", new Vector2(168f, -76f), new Vector2(376f, 5f), new Color(0.76f, 0.56f, 1f));

            // Faixa de badges (Camada / Tags / Spell / Divine)
            _selBadgeRow = NewRect("SelectionBadges", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(168f, -107f), new Vector2(548f, -85f));
            _selBadgeRow.gameObject.AddComponent<RectMask2D>();
            var hlg = _selBadgeRow.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 3f;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childAlignment = TextAnchor.MiddleLeft;

            // Resumo compacto de 2 linhas (hover revela completo no tooltip)
            var statsMask = NewRect("StatsMask", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(168f, -144f), new Vector2(548f, -109f));
            statsMask.gameObject.AddComponent<RectMask2D>();
            _selStats = Label(statsMask, "Stats", "", 11, TextAnchor.UpperLeft, Vector2.zero, new Vector2(380f, 35f), new Color(0.84f, 0.88f, 0.94f));
            _selStats.lineSpacing = 0.95f;
            SetBestFit(_selStats, 10, 11);

            // Fila local Queue0..4 com icone PNG real da unidade/tech!
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var b = MakeButton(_singlePanel, "Queue" + i, new Vector2(168f + i * 76f, -148f), new Vector2(72f, 44f), () => OnQueueSlotClicked?.Invoke(idx));
                var ol = b.GetComponent<Outline>();
                if (ol != null) ol.effectColor = GoldBorder;
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(b.transform, false);
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 1f);
                irt.pivot = new Vector2(0f, 1f);
                irt.anchoredPosition = new Vector2(4f, -4f);
                irt.sizeDelta = new Vector2(24f, 24f);
                var ri = iconGo.GetComponent<RawImage>();
                ri.raycastTarget = false;
                // aspect preservado via FitRawImageInBox em ShowSingle

                var lbl = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleLeft, new Vector2(31f, -2f), new Vector2(38f, 28f), IvoryText);
                lbl.lineSpacing = 0.90f;
                SetBestFit(lbl, 10, 10);
                var fill = Bar((RectTransform)b.transform, "Progress", new Vector2(4f, -34f), new Vector2(64f, 6f), EmeraldActive);
                b.gameObject.SetActive(false);
                _queueSlots.Add(new QueueSlotWidgets { Btn = b, Icon = ri, Fill = fill, Label = lbl });
            }

            // Grade de telemetria 2x2 na coluna direita (preenche os 196px livres!)
            _telemetryDivider = AddVerticalHairline(_singlePanel, "TelDivider", 554f, -16f, 172f).GetComponent<Image>();
            _telemetryGrid = NewRect("TelemetryGrid", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(564f, -190f), new Vector2(748f, -14f));
            string[] telDefaultKeys = { "hud.selection_stats_dmg", "hud.selection_stats_arm", "hud.selection_stats_rng", "hud.selection_stats_spd" };
            string[][] telDefault7 =
            {
                new[] { "DMG", "DANO", "DANO", "伤害", "DÉG.", "SCH.", "ضرر" },
                new[] { "ARM", "ARM.", "ARM.", "护甲", "ARM.", "RÜST.", "درع" },
                new[] { "RNG", "ALC.", "ALC.", "射程", "PORT.", "RW.", "مدى" },
                new[] { "SPD", "VEL.", "VEL.", "速度", "VIT.", "TEMPO", "سرعة" }
            };
            Color[] telColors = { new Color(1f, 0.72f, 0.44f), new Color(0.76f, 0.86f, 0.98f), CyanTelemetry, EmeraldActive };
            for (int ti = 0; ti < 4; ti++)
            {
                int col = ti % 2;
                int row = ti / 2;
                var tile = Panel("Tel" + ti, _telemetryGrid, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(col * 94f, -row * 86f), new Vector2(88f, 78f), new Vector2(0f, 1f));
                tile.GetComponent<Image>().color = ObsidianDeep;
                tile.gameObject.AddComponent<Outline>().effectColor = GoldBorderDim;
                var td = telDefault7[ti];
                _telLabel[ti] = Label(tile, "Lbl", LocOr7(telDefaultKeys[ti], td[0], td[1], td[2], td[3], td[4], td[5], td[6]),
                    10, TextAnchor.MiddleCenter, new Vector2(4f, -10f), new Vector2(80f, 18f), GoldText);
                _telLabel[ti].fontStyle = FontStyle.Bold;
                SetBestFit(_telLabel[ti], 10, 11);
                var accent = NewRect("Accent", tile, new Vector2(0.25f, 1f), new Vector2(0.75f, 1f), new Vector2(0f, -31f), new Vector2(0f, -30f));
                var aImg = accent.gameObject.AddComponent<Image>();
                aImg.sprite = WhiteSprite; aImg.color = HairlineGold; aImg.raycastTarget = false;
                _telValue[ti] = Label(tile, "Val", "-", 20, TextAnchor.MiddleCenter, new Vector2(4f, -34f), new Vector2(80f, 36f), telColors[ti], useTitleFont: true);
                SetBestFit(_telValue[ti], 12, 20);
            }

            // MULTI SELECTION (SC2 compact cards, zero 48px clipping!)
            _multiPanel = NewRect("Multi", _selectionInner, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _multiSummaryTxt = Label(_multiPanel, "MultiSummary", "", 11, TextAnchor.MiddleLeft, new Vector2(12f, -3f), new Vector2(540f, 20f), GoldText, useTitleFont: true);
            SetBestFit(_multiSummaryTxt, 10, 12);
            _multiPrevBtn = MakeButton(_multiPanel, "MultiPrev", new Vector2(578f, -3f), new Vector2(42f, 19f), () => ChangeMultiPage(-1));
            var mpvTxt = Label((RectTransform)_multiPrevBtn.transform, "Txt", "<", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(42f, 19f), GoldText);
            mpvTxt.fontStyle = FontStyle.Bold;
            _multiPageTxt = Label(_multiPanel, "MultiPageLbl", "1 / 1", 10, TextAnchor.MiddleCenter, new Vector2(624f, -3f), new Vector2(78f, 19f), IvoryText);
            _multiNextBtn = MakeButton(_multiPanel, "MultiNext", new Vector2(706f, -3f), new Vector2(42f, 19f), () => ChangeMultiPage(1));
            var mnxTxt = Label((RectTransform)_multiNextBtn.transform, "Txt", ">", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(42f, 19f), GoldText);
            mnxTxt.fontStyle = FontStyle.Bold;
            _multiPrevBtn.gameObject.SetActive(false);
            _multiNextBtn.gameObject.SetActive(false);
            _multiPageTxt.gameObject.SetActive(false);

            for (int i = 0; i < MultiCardsPerPage; i++)
            {
                int idx = i;
                var b = MakeButton(_multiPanel, "Card" + i, new Vector2(10f + (i % 8) * 93f, -26f - (i / 8) * 57f), new Vector2(88f, 53f), () => { if (idx < _multiIds.Count) OnSelectionCardClicked?.Invoke(_multiIds[idx]); });
                var bg = b.GetComponent<Image>();
                var ol = b.GetComponent<Outline>();

                var portBg = Panel("PortBg", b.transform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(3f, -3f), new Vector2(28f, 28f), new Vector2(0f, 1f));
                portBg.GetComponent<Image>().color = ObsidianDeep;
                portBg.gameObject.AddComponent<Outline>().effectColor = GoldBorderDim;
                var portGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
                portGo.transform.SetParent(portBg, false);
                var mprt = (RectTransform)portGo.transform;
                mprt.anchorMin = Vector2.zero; mprt.anchorMax = Vector2.one;
                mprt.offsetMin = new Vector2(1f, 1f); mprt.offsetMax = new Vector2(-1f, -1f);
                var mPort = portGo.GetComponent<RawImage>();
                mPort.raycastTarget = false;
                mPort.enabled = false;
                // aspect preservado via FitRawImageInBox em RenderMultiPage

                var lbl = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleLeft, new Vector2(34f, -3f), new Vector2(51f, 28f), IvoryText);
                lbl.lineSpacing = 0.88f;
                SetBestFit(lbl, 10, 10);
                var hp = Bar((RectTransform)b.transform, "Hp", new Vector2(4f, -35f), new Vector2(80f, 6f), EmeraldActive);
                var mp = Bar((RectTransform)b.transform, "Mp", new Vector2(4f, -43f), new Vector2(80f, 4f), CyanTelemetry);
                _multiCards.Add((b, hp, mp, mPort, portBg.gameObject, lbl, lbl.rectTransform, bg, ol));
            }
        }

        private void BuildCommandIsland()
        {
            _commandCard = GlassPanel("CommandIsland", Root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-SquadHudLayoutMetrics.OuterMargin, SquadHudLayoutMetrics.OuterMargin),
                new Vector2(CommandIslandW, CommandIslandH), new Vector2(1f, 0f),
                targetCornerPx: 20f, fallbackOutline: GoldBorder);

            _cmdPageBar = GlassPanel("CommandPageBar", Root, new Vector2(1f, 0f), new Vector2(1f, 0f),
                new Vector2(-SquadHudLayoutMetrics.OuterMargin, SquadHudLayoutMetrics.OuterMargin + CommandIslandH + 4f),
                new Vector2(CommandIslandW, CommandPageBarH), new Vector2(1f, 0f),
                targetCornerPx: 8f, fallbackOutline: GoldBorder);
            _cmdPrevBtn = MakeButton(_cmdPageBar, "CmdPrev", new Vector2(4f, -2f), new Vector2(82f, 20f), () => ChangeCommandPage(-1));
            _cmdPrevTxt = Label((RectTransform)_cmdPrevBtn.transform, "Txt", CmdPrevLabel(), 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(82f, 20f), GoldText);
            SetBestFit(_cmdPrevTxt, 10, 10);
            _cmdPageTxt = Label(_cmdPageBar, "PageLbl", "1 / 1", 10, TextAnchor.MiddleCenter, new Vector2(90f, 0f), new Vector2(160f, CommandPageBarH), IvoryText);
            _cmdPageTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_cmdPageTxt, 10, 11);
            _cmdNextBtn = MakeButton(_cmdPageBar, "CmdNext", new Vector2(CommandIslandW - 86f, -2f), new Vector2(82f, 20f), () => ChangeCommandPage(1));
            _cmdNextTxt = Label((RectTransform)_cmdNextBtn.transform, "Txt", CmdNextLabel(), 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(82f, 20f), GoldText);
            SetBestFit(_cmdNextTxt, 10, 10);
            _cmdPageBar.gameObject.SetActive(false);

            // Grid 4x3 dentro de 340x212: slots 76x64 com icone QUADRADO 42x42 (preserveAspect=true!)
            const float slotW = 76f;
            const float slotH = 64f;
            const float gapX = 6f;
            const float gapY = 4f;
            const float padX = 9f;
            const float padY = 6f;

            for (int i = 0; i < 12; i++)
            {
                int idx = i;
                var b = MakeButton(_commandCard, "Cmd" + i, new Vector2(padX + (i % 4) * (slotW + gapX), -padY - (i / 4) * (slotH + gapY)), new Vector2(slotW, slotH), () => ClickCommand(idx));
                _cmdBtn[i] = b;
                _cmdBg[i] = b.GetComponent<Image>();
                _cmdOutline[i] = b.GetComponent<Outline>();
                AddSlicedFrameOverlay(b.transform, "SlotFrame", CardSlotFramePath, CardSlotBorder, 12f, slotW, slotH, 0.56f, fallbackOutline: null);

                _cmdRightRelay[i] = b.gameObject.AddComponent<SquadCommandRightClickRelay>();
                _cmdRightRelay[i].OnRightClick = () => RightClickCommand(idx);
                AddHoverEffect(b.gameObject, _cmdOutline[i], GoldBorderBright, 1.055f);

                // Icone quadrado 42x42 centralizado com preserveAspect (zero distorcao 1.24x!)
                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(b.transform, false);
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1f);
                irt.pivot = new Vector2(0.5f, 1f);
                irt.anchoredPosition = new Vector2(0f, -3f);
                irt.sizeDelta = new Vector2(SquadHudLayoutMetrics.CommandSlotSize, SquadHudLayoutMetrics.CommandSlotSize);
                _cmdIcon[i] = iconGo.GetComponent<RawImage>();
                _cmdIcon[i].raycastTarget = false;

                // Overlay radial de cooldown inset
                var cdGo = new GameObject("Cooldown", typeof(RectTransform), typeof(Image));
                cdGo.transform.SetParent(b.transform, false);
                var crt = (RectTransform)cdGo.transform;
                crt.anchorMin = crt.anchorMax = new Vector2(0.5f, 1f);
                crt.pivot = new Vector2(0.5f, 1f);
                crt.anchoredPosition = new Vector2(0f, -3f);
                crt.sizeDelta = new Vector2(42f, 42f);
                _cmdCd[i] = cdGo.GetComponent<Image>();
                _cmdCd[i].sprite = WhiteSprite;
                _cmdCd[i].color = new Color(0.031f, 0.031f, 0.027f, 0.72f);
                _cmdCd[i].raycastTarget = false;
                _cmdCd[i].type = Image.Type.Filled;
                _cmdCd[i].fillMethod = Image.FillMethod.Radial360;
                _cmdCd[i].fillOrigin = 2;
                _cmdCd[i].fillClockwise = false;
                _cmdCd[i].fillAmount = 0f;
                _cmdCd[i].enabled = false;

                // Faixa inferior para o rotulo
                var scrimGo = new GameObject("LabelScrim", typeof(RectTransform), typeof(Image));
                scrimGo.transform.SetParent(b.transform, false);
                var srt = (RectTransform)scrimGo.transform;
                srt.anchorMin = new Vector2(0f, 0f); srt.anchorMax = new Vector2(1f, 0f);
                srt.pivot = new Vector2(0.5f, 0f);
                srt.offsetMin = new Vector2(2f, 2f); srt.offsetMax = new Vector2(-2f, 19f);
                var scrimImg = scrimGo.GetComponent<Image>();
                scrimImg.sprite = WhiteSprite;
                scrimImg.color = new Color(0.031f, 0.031f, 0.027f, 0.92f);
                scrimImg.raycastTarget = false;

                _cmdCdText[i] = Label((RectTransform)b.transform, "CooldownTxt", "", 14, TextAnchor.MiddleCenter, new Vector2(2f, -12f), new Vector2(slotW - 4f, 24f), GoldBorderBright);
                _cmdCdText[i].fontStyle = FontStyle.Bold;
                var cdOutline = _cmdCdText[i].gameObject.AddComponent<Outline>();
                cdOutline.effectColor = Color.black;
                cdOutline.effectDistance = new Vector2(1f, -1f);
                _cmdCdText[i].enabled = false;

                _cmdLabel[i] = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleCenter, new Vector2(3f, -45f), new Vector2(slotW - 6f, 17f), IvoryText);
                _cmdLabel[i].fontStyle = FontStyle.Bold;
                _cmdLabel[i].lineSpacing = 0.88f;
                SetBestFit(_cmdLabel[i], 10, 10);

                // Chip Hotkey no canto superior esquerdo (fora do centro do icone 42x42!)
                var keyGo = new GameObject("KeyChip", typeof(RectTransform), typeof(Image));
                keyGo.transform.SetParent(b.transform, false);
                var krt = (RectTransform)keyGo.transform;
                krt.anchorMin = krt.anchorMax = new Vector2(0f, 1f);
                krt.pivot = new Vector2(0f, 1f);
                krt.anchoredPosition = new Vector2(2f, -2f);
                krt.sizeDelta = new Vector2(17f, 14f);
                var kbg = keyGo.GetComponent<Image>();
                kbg.sprite = WhiteSprite;
                kbg.color = new Color(0.031f, 0.031f, 0.027f, 0.94f);
                kbg.raycastTarget = false;
                keyGo.AddComponent<Outline>().effectColor = new Color(0.847f, 0.706f, 0.424f, 0.72f);
                _cmdKey[i] = Label(keyGo.transform, "Key", "", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(17f, 14f), GoldText);
                _cmdKey[i].fontStyle = FontStyle.Bold;
                SetBestFit(_cmdKey[i], 10, 10);
                _cmdKeyChip[i] = keyGo;

                // CostPill compacto na borda inferior acima do rotulo (nao cobre o centro do icone!)
                var costGo = new GameObject("CostPill", typeof(RectTransform), typeof(Image));
                costGo.transform.SetParent(b.transform, false);
                var costRt = (RectTransform)costGo.transform;
                costRt.anchorMin = costRt.anchorMax = new Vector2(1f, 0f);
                costRt.pivot = new Vector2(1f, 0f);
                costRt.anchoredPosition = new Vector2(-2f, 20f);
                costRt.sizeDelta = new Vector2(46f, 13f);
                _cmdCostBg[i] = costGo.GetComponent<Image>();
                _cmdCostBg[i].sprite = WhiteSprite;
                _cmdCostBg[i].color = new Color(0.031f, 0.031f, 0.027f, 0.95f);
                _cmdCostBg[i].raycastTarget = false;
                costGo.AddComponent<Outline>().effectColor = GoldBorder;
                _cmdCostTxt[i] = Label(costGo.transform, "Txt", "", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(46f, 13f), GoldText);
                _cmdCostTxt[i].fontStyle = FontStyle.Bold;
                _cmdCostTxt[i].horizontalOverflow = HorizontalWrapMode.Overflow;
                SetBestFit(_cmdCostTxt[i], 10, 10);
                _cmdCostPill[i] = costGo;
                costGo.SetActive(false);

                // Perimetro luminoso de Autocast (4 bordas reais de 2px — nunca invisivel por useGraphicAlpha!)
                var ringGo = NewRect("AutocastRing", b.transform, Vector2.zero, Vector2.one, new Vector2(1f, 1f), new Vector2(-1f, -1f));
                AddBorderEdge(ringGo, "Top", new Vector2(0f, 1f), Vector2.one, new Vector2(0f, -2f), Vector2.zero, EmeraldActive);
                AddBorderEdge(ringGo, "Bot", Vector2.zero, new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 2f), EmeraldActive);
                AddBorderEdge(ringGo, "Left", Vector2.zero, new Vector2(0f, 1f), Vector2.zero, new Vector2(2f, 0f), EmeraldActive);
                AddBorderEdge(ringGo, "Right", new Vector2(1f, 0f), Vector2.one, new Vector2(-2f, 0f), Vector2.zero, EmeraldActive);
                _cmdAutocastRing[i] = ringGo.gameObject;
                ringGo.gameObject.SetActive(false);

                var autoDotGo = new GameObject("AutocastBadge", typeof(RectTransform), typeof(Image));
                autoDotGo.transform.SetParent(b.transform, false);
                var adrt = (RectTransform)autoDotGo.transform;
                adrt.anchorMin = adrt.anchorMax = new Vector2(1f, 1f);
                adrt.pivot = new Vector2(1f, 1f);
                adrt.anchoredPosition = new Vector2(-2f, -2f);
                adrt.sizeDelta = new Vector2(15f, 15f);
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
        }

        private void BuildHeroCards()
        {
            for (int i = 0; i < MaxHeroCards; i++)
            {
                var b = MakeButton(Root, "Hero" + i, Vector2.zero, new Vector2(HeroCardBaseWidth, HeroCardBaseHeight), null);
                var rt = (RectTransform)b.transform;
                rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
                rt.pivot = new Vector2(0f, 1f);
                rt.anchoredPosition = new Vector2(SquadHudLayoutMetrics.LeftRailMargin, -94f - i * (HeroCardBaseHeight + HeroCardBaseGap));
                int idx = i;
                b.onClick.AddListener(() => ClickHero(idx));
                var frame = b.GetComponent<Image>();
                var hOutline = b.GetComponent<Outline>();
                AddSlicedFrameOverlay(rt, "HeroSlotFrame", CardSlotFramePath, CardSlotBorder, 12f, HeroCardBaseWidth, HeroCardBaseHeight, 0.62f, fallbackOutline: null);

                var pf = Panel("HeroPortraitFrame", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(6f, -6f), new Vector2(44f, 44f), new Vector2(0f, 1f));
                pf.GetComponent<Image>().color = ObsidianDeep;
                pf.gameObject.AddComponent<Outline>().effectColor = GoldBorder;
                var portGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
                portGo.transform.SetParent(pf, false);
                var hprt = (RectTransform)portGo.transform;
                hprt.anchorMin = Vector2.zero; hprt.anchorMax = Vector2.one;
                hprt.offsetMin = new Vector2(1f, 1f); hprt.offsetMax = new Vector2(-1f, -1f);
                var hPort = portGo.GetComponent<RawImage>(); hPort.raycastTarget = false; hPort.color = Color.black;
                var hInit = Label(pf, "Initials", "", 15, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(44f, 44f), GoldText, useTitleFont: true);

                // Name (x=56), LevelUpBadge (right=-44 -> x=136..180), Level (x=188..218) => 8px CLEAR GAP!
                var name = Label(rt, "Name", "", 11, TextAnchor.MiddleLeft, new Vector2(56f, -4f), new Vector2(128f, 19f), GoldText);
                name.fontStyle = FontStyle.Bold;
                name.lineSpacing = 0.88f;
                SetBestFit(name, 10, 11);

                var lvl = Label(rt, "Level", "", 13, TextAnchor.MiddleRight, new Vector2(188f, -4f), new Vector2(30f, 19f), IvoryText, useTitleFont: true);
                SetBestFit(lvl, 10, 13);

                var hp = Bar(rt, "Hp", new Vector2(56f, -26f), new Vector2(160f, 9f), EmeraldActive);
                var mp = Bar(rt, "Mp", new Vector2(56f, -38f), new Vector2(160f, 6f), CyanTelemetry);
                var xp = Bar(rt, "Xp", new Vector2(56f, -46f), new Vector2(160f, 4f), new Color(0.76f, 0.56f, 1f));

                var lvBadgeGo = new GameObject("LevelUpBadge", typeof(RectTransform), typeof(Image));
                lvBadgeGo.transform.SetParent(rt, false);
                var lbrt = (RectTransform)lvBadgeGo.transform;
                lbrt.anchorMin = lbrt.anchorMax = new Vector2(1f, 1f);
                lbrt.pivot = new Vector2(1f, 1f);
                lbrt.anchoredPosition = new Vector2(-44f, -5f);
                lbrt.sizeDelta = new Vector2(44f, 16f);
                var lbBg = lvBadgeGo.GetComponent<Image>();
                lbBg.sprite = WhiteSprite;
                lbBg.color = ObsidianAmber;
                lbBg.raycastTarget = false;
                lvBadgeGo.AddComponent<Outline>().effectColor = GoldBorderBright;
                AddHudIcon(lvBadgeGo.transform, "IconUp", PcIconsRoot + "icon_pc_upgrade", new Vector2(2f, -2f), 12f, preserveAspect: true);
                var lbTxt = Label(lvBadgeGo.transform, "Txt", "LV+", 10, TextAnchor.MiddleCenter, new Vector2(14f, 0f), new Vector2(29f, 16f), GoldBorderBright);
                lbTxt.fontStyle = FontStyle.Bold;
                SetBestFit(lbTxt, 10, 10);
                lvBadgeGo.SetActive(false);

                AddHoverEffect(b.gameObject, hOutline, GoldBorderBright, 1.03f);
                _heroCards.Add((b, hPort, hInit, name, hp, mp, xp, lvl, frame, hOutline, lvBadgeGo, lbTxt));
                _heroIds.Add(0);
            }
        }

        private void BuildGlobalQueueBar()
        {
            _globalQueueBar = GlassPanel("GlobalQueueBar", Root, new Vector2(0f, 1f), new Vector2(0f, 1f),
                new Vector2(SquadHudLayoutMetrics.LeftRailMargin, -404f),
                new Vector2(HeroCardBaseWidth, SquadHudLayoutMetrics.GlobalQueuePreferredHeight), new Vector2(0f, 1f),
                targetCornerPx: 14f, fallbackOutline: GoldBorder);
            _globalQueueBar.gameObject.AddComponent<RectMask2D>();
            AddHudIcon(_globalQueueBar, "IconGlobalQueue", PcIconsRoot + "icon_pc_wave", new Vector2(8f, -5f), 16f, preserveAspect: true);
            _globalQueueTitleTxt = Label(_globalQueueBar, "Title", GlobalQueueTitleText(), 10, TextAnchor.MiddleLeft, new Vector2(28f, -2f), new Vector2(150f, 22f), GoldText, useTitleFont: true);
            SetBestFit(_globalQueueTitleTxt, 10, 11);

            _globalQueueOverflowPill = new GameObject("OverflowPill", typeof(RectTransform), typeof(Image));
            _globalQueueOverflowPill.transform.SetParent(_globalQueueBar, false);
            var ovRt = (RectTransform)_globalQueueOverflowPill.transform;
            ovRt.anchorMin = ovRt.anchorMax = new Vector2(1f, 1f);
            ovRt.pivot = new Vector2(1f, 1f);
            ovRt.anchoredPosition = new Vector2(-6f, -5f);
            ovRt.sizeDelta = new Vector2(36f, 16f);
            var ovBg = _globalQueueOverflowPill.GetComponent<Image>();
            ovBg.sprite = WhiteSprite;
            ovBg.color = ObsidianAmber;
            ovBg.raycastTarget = false;
            _globalQueueOverflowPill.AddComponent<Outline>().effectColor = GoldBorderBright;
            _globalQueueOverflowTxt = Label(_globalQueueOverflowPill.transform, "Txt", "+0", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(36f, 16f), GoldText);
            _globalQueueOverflowTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_globalQueueOverflowTxt, 10, 10);
            _globalQueueOverflowPill.SetActive(false);

            _globalQueueEmptyTxt = Label(_globalQueueBar, "Empty", GlobalQueueEmptyText(), 11, TextAnchor.MiddleCenter, new Vector2(8f, -32f), new Vector2(HeroCardBaseWidth - 16f, 34f), MutedSlate);
            SetBestFit(_globalQueueEmptyTxt, 10, 11);

            var gqScrollGo = new GameObject("GlobalQueueScroll", typeof(RectTransform), typeof(ScrollRect));
            gqScrollGo.transform.SetParent(_globalQueueBar, false);
            var gqScrollRt = (RectTransform)gqScrollGo.transform;
            gqScrollRt.anchorMin = Vector2.zero; gqScrollRt.anchorMax = Vector2.one;
            gqScrollRt.offsetMin = new Vector2(4f, 4f); gqScrollRt.offsetMax = new Vector2(-4f, -26f);

            var gqVpGo = new GameObject("Viewport", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
            gqVpGo.transform.SetParent(gqScrollGo.transform, false);
            var gqVpRt = (RectTransform)gqVpGo.transform;
            gqVpRt.anchorMin = Vector2.zero; gqVpRt.anchorMax = Vector2.one;
            gqVpRt.offsetMin = Vector2.zero; gqVpRt.offsetMax = new Vector2(-9f, 0f);
            gqVpGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.004f);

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
            gqSbRt.offsetMin = new Vector2(-6f, 2f); gqSbRt.offsetMax = new Vector2(-1f, -2f);
            var gqSbBg = gqSbGo.GetComponent<Image>();
            gqSbBg.sprite = WhiteSprite;
            gqSbBg.color = ObsidianDeep;
            var gqSlide = NewRect("SlidingArea", gqSbGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var gqHandleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            gqHandleGo.transform.SetParent(gqSlide, false);
            var gqHandleRt = (RectTransform)gqHandleGo.transform;
            gqHandleRt.anchorMin = Vector2.zero; gqHandleRt.anchorMax = Vector2.one;
            gqHandleRt.offsetMin = Vector2.zero; gqHandleRt.offsetMax = Vector2.zero;
            var gqHandleImg = gqHandleGo.GetComponent<Image>();
            gqHandleImg.sprite = WhiteSprite;
            gqHandleImg.color = GoldBorder;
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
        }

        private void BuildSelectionBox()
        {
            var box = new GameObject("SelectionBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(Root, false);
            _selBox = (RectTransform)box.transform;
            _selBox.anchorMin = _selBox.anchorMax = Vector2.zero; _selBox.pivot = Vector2.zero;
            var bimg = box.GetComponent<Image>();
            bimg.color = new Color(0.847f, 0.706f, 0.424f, 0.12f);
            bimg.raycastTarget = false;
            box.AddComponent<Outline>().effectColor = new Color(0.95f, 0.85f, 0.56f, 0.90f);
            box.SetActive(false);
        }

        private void BuildTooltip()
        {
            _tooltip = GlassPanel("Tooltip", Root, Vector2.zero, Vector2.zero,
                new Vector2(20f, 20f), new Vector2(360f, 96f), Vector2.zero,
                targetCornerPx: 14f, fallbackOutline: GoldBorder);
            _tooltip.GetComponent<Image>().raycastTarget = false;
            var tipCanvas = _tooltip.gameObject.GetComponent<Canvas>() ?? _tooltip.gameObject.AddComponent<Canvas>();
            tipCanvas.overrideSorting = true;
            tipCanvas.sortingOrder = 435;

            var iconGo = new GameObject("TipIcon", typeof(RectTransform), typeof(RawImage));
            iconGo.transform.SetParent(_tooltip, false);
            _tooltipIconRt = (RectTransform)iconGo.transform;
            _tooltipIconRt.anchorMin = _tooltipIconRt.anchorMax = new Vector2(0f, 1f);
            _tooltipIconRt.pivot = new Vector2(0f, 1f);
            _tooltipIconRt.anchoredPosition = new Vector2(12f, -10f);
            _tooltipIconRt.sizeDelta = new Vector2(20f, 20f);
            _tooltipIcon = iconGo.GetComponent<RawImage>();
            _tooltipIcon.raycastTarget = false;
            _tooltipIcon.enabled = false;
            // aspect preservado via FitRawImageInBox em UpdateTooltip

            _tooltipTitle = Label(_tooltip, "TipTitle", "", 13, TextAnchor.MiddleLeft, new Vector2(12f, -9f), new Vector2(336f, 22f), GoldText, useTitleFont: true);
            SetBestFit(_tooltipTitle, 11, 14);

            var divGo = new GameObject("TipDivider", typeof(RectTransform), typeof(Image));
            divGo.transform.SetParent(_tooltip, false);
            var drt = (RectTransform)divGo.transform;
            drt.anchorMin = new Vector2(0f, 1f); drt.anchorMax = new Vector2(1f, 1f);
            drt.pivot = new Vector2(0.5f, 1f);
            drt.offsetMin = new Vector2(12f, -35f); drt.offsetMax = new Vector2(-12f, -34f);
            _tooltipDivider = divGo.GetComponent<Image>();
            _tooltipDivider.sprite = WhiteSprite;
            _tooltipDivider.color = new Color(0.847f, 0.706f, 0.424f, 0.48f);
            _tooltipDivider.raycastTarget = false;

            _tooltipText = Label(_tooltip, "Txt", "", 12, TextAnchor.UpperLeft, new Vector2(12f, -40f), new Vector2(336f, 52f), IvoryText);
            _tooltipText.supportRichText = true;
            _tooltipText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltipText.lineSpacing = 1.12f;
            SetBestFit(_tooltipText, 10, 12);
            _tooltip.gameObject.SetActive(false);
        }

        private void BuildModal()
        {
            // Scrim fullscreen rgba(2,4,8,0.72) com click-to-close em modais seguros (Pause/Settings)
            var scrimGo = new GameObject("ModalScrim", typeof(RectTransform), typeof(Image), typeof(Button));
            scrimGo.transform.SetParent(Root, false);
            _modalScrim = (RectTransform)scrimGo.transform;
            _modalScrim.anchorMin = Vector2.zero; _modalScrim.anchorMax = Vector2.one;
            _modalScrim.offsetMin = Vector2.zero; _modalScrim.offsetMax = Vector2.zero;
            var scrimImg = scrimGo.GetComponent<Image>();
            scrimImg.sprite = WhiteSprite;
            scrimImg.color = ModalScrimColor;
            _modalScrimBtn = scrimGo.GetComponent<Button>();
            _modalScrimBtn.transition = Selectable.Transition.None;
            _modalScrimBtn.onClick.AddListener(HandleBackdropClick);
            scrimGo.SetActive(false);

            _modal = Panel("Modal", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 560f), new Vector2(0.5f, 0.5f));
            _modal.GetComponent<Image>().color = ObsidianFill;
            _modal.gameObject.AddComponent<Outline>().effectColor = GoldBorder;

            var bgArtGo = new GameObject("ModalBgArt", typeof(RectTransform), typeof(RawImage));
            bgArtGo.transform.SetParent(_modal, false);
            var bgArtRt = (RectTransform)bgArtGo.transform;
            bgArtRt.anchorMin = Vector2.zero; bgArtRt.anchorMax = Vector2.one;
            bgArtRt.offsetMin = Vector2.zero; bgArtRt.offsetMax = Vector2.zero;
            _modalBgArt = bgArtGo.GetComponent<RawImage>();
            _modalBgArt.color = new Color(1f, 1f, 1f, 0.24f);
            _modalBgArt.raycastTarget = false;

            var frameGo = new GameObject("ModalFrameOverlay", typeof(RectTransform), typeof(Image));
            frameGo.transform.SetParent(_modal, false);
            var frt = (RectTransform)frameGo.transform;
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
            frt.offsetMin = new Vector2(-12f, -12f); frt.offsetMax = new Vector2(12f, 12f);
            _modalFrameOverlay = frameGo.GetComponent<Image>();
            _modalFrameOverlay.raycastTarget = false;
            _modalFrameOverlay.type = Image.Type.Sliced;
            _modalFrameOverlay.enabled = false;

            _modalTitle = Label(_modal, "Title", "", 34, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, GoldText, useTitleFont: true);
            {
                var trt = _modalTitle.rectTransform;
                trt.anchorMin = new Vector2(0f, 1f); trt.anchorMax = new Vector2(1f, 1f);
                trt.pivot = new Vector2(0.5f, 1f);
                trt.offsetMin = new Vector2(64f, -78f); trt.offsetMax = new Vector2(-64f, -22f);
                SetBestFit(_modalTitle, 20, 34);
            }
            var titleOl = _modalTitle.gameObject.AddComponent<Outline>();
            titleOl.effectColor = new Color(0f, 0f, 0f, 0.88f);

            var titleDivGo = new GameObject("TitleDivider", typeof(RectTransform), typeof(Image));
            titleDivGo.transform.SetParent(_modal, false);
            var tdrt = (RectTransform)titleDivGo.transform;
            tdrt.anchorMin = new Vector2(0f, 1f); tdrt.anchorMax = new Vector2(1f, 1f);
            tdrt.pivot = new Vector2(0.5f, 1f);
            tdrt.offsetMin = new Vector2(56f, -84f); tdrt.offsetMax = new Vector2(-56f, -82f);
            _modalTitleDivider = titleDivGo.GetComponent<Image>();
            _modalTitleDivider.sprite = WhiteSprite;
            _modalTitleDivider.color = GoldBorder;
            _modalTitleDivider.raycastTarget = false;

            // Botao Fechar (X PNG real) no canto superior direito
            _modalCloseBtn = MakeButton(_modal, "ModalCloseBtn", Vector2.zero, new Vector2(32f, 32f), HandleCloseButtonClick);
            var cbrt = (RectTransform)_modalCloseBtn.transform;
            cbrt.anchorMin = cbrt.anchorMax = new Vector2(1f, 1f);
            cbrt.pivot = new Vector2(1f, 1f);
            cbrt.anchoredPosition = new Vector2(-20f, -20f);
            cbrt.sizeDelta = new Vector2(32f, 32f);
            _modalCloseBtn.GetComponent<Image>().color = ObsidianDeep;
            var cbOl = _modalCloseBtn.GetComponent<Outline>();
            if (cbOl != null) cbOl.effectColor = GoldBorder;
            var closeIcon = AddHudIcon(cbrt, "IconClose", IconCloseXPath, new Vector2(8f, -8f), 16f, preserveAspect: true);
            if (closeIcon == null || !closeIcon.enabled)
                Label(cbrt, "Txt", "X", 14, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(32f, 32f), GoldText, useTitleFont: true);
            AddHoverEffect(_modalCloseBtn.gameObject, cbOl, GoldBorderBright, 1.08f);

            // Faixa opcional de KPIs para Vitoria/Derrota
            _modalKpiStrip = NewRect("ModalKpiStrip", _modal, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(48f, -158f), new Vector2(-48f, -92f));
            _modalKpiStrip.gameObject.SetActive(false);

            // Faixa opcional de recompensa destacada para Vitoria/Derrota
            _modalRewardStrip = Panel("ModalRewardStrip", _modal, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, Vector2.zero, new Vector2(0.5f, 0f));
            _modalRewardStrip.offsetMin = new Vector2(48f, 96f); _modalRewardStrip.offsetMax = new Vector2(-48f, 134f);
            _modalRewardStrip.GetComponent<Image>().color = ObsidianAmber;
            _modalRewardStrip.gameObject.AddComponent<Outline>().effectColor = GoldBorderBright;
            _modalRewardTxt = Label(_modalRewardStrip, "Txt", "", 13, TextAnchor.MiddleCenter, Vector2.zero, Vector2.zero, GoldBorderBright, useTitleFont: true);
            _modalRewardTxt.rectTransform.anchorMin = Vector2.zero; _modalRewardTxt.rectTransform.anchorMax = Vector2.one;
            _modalRewardTxt.rectTransform.offsetMin = new Vector2(12f, 2f); _modalRewardTxt.rectTransform.offsetMax = new Vector2(-12f, -2f);
            SetBestFit(_modalRewardTxt, 10, 14);
            _modalRewardStrip.gameObject.SetActive(false);

            // Area rolavel do corpo do modal
            var scrollGo = new GameObject("ModalBodyScroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect));
            scrollGo.transform.SetParent(_modal, false);
            _modalBodyScrollRt = (RectTransform)scrollGo.transform;
            _modalBodyScrollRt.anchorMin = Vector2.zero; _modalBodyScrollRt.anchorMax = Vector2.one;
            _modalBodyScrollRt.offsetMin = new Vector2(48f, 96f); _modalBodyScrollRt.offsetMax = new Vector2(-48f, -92f);
            var scBg = scrollGo.GetComponent<Image>();
            scBg.sprite = WhiteSprite;
            scBg.color = new Color(0.031f, 0.031f, 0.027f, 0.44f);

            var viewportGo = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewportGo.transform.SetParent(scrollGo.transform, false);
            var vpRt = (RectTransform)viewportGo.transform;
            vpRt.anchorMin = Vector2.zero; vpRt.anchorMax = Vector2.one;
            vpRt.offsetMin = new Vector2(12f, 8f); vpRt.offsetMax = new Vector2(-20f, -8f);

            var bodyGo = new GameObject("Body", typeof(RectTransform), typeof(Text), typeof(ContentSizeFitter));
            bodyGo.transform.SetParent(viewportGo.transform, false);
            var bodyRt = (RectTransform)bodyGo.transform;
            bodyRt.anchorMin = new Vector2(0f, 1f); bodyRt.anchorMax = new Vector2(1f, 1f);
            bodyRt.pivot = new Vector2(0.5f, 1f);
            bodyRt.anchoredPosition = Vector2.zero;
            bodyRt.sizeDelta = Vector2.zero;
            _modalBody = bodyGo.GetComponent<Text>();
            _modalBody.font = _font;
            _modalBody.fontSize = 16;
            _modalBody.alignment = TextAnchor.UpperLeft;
            _modalBody.color = IvoryText;
            _modalBody.supportRichText = true;
            _modalBody.raycastTarget = false;
            _modalBody.horizontalOverflow = HorizontalWrapMode.Wrap;
            _modalBody.verticalOverflow = VerticalWrapMode.Overflow;
            _modalBody.lineSpacing = 1.18f;
            var bodyFitter = bodyGo.GetComponent<ContentSizeFitter>();
            bodyFitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            bodyFitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var sbGo = new GameObject("ScrollbarVertical", typeof(RectTransform), typeof(Image), typeof(Scrollbar));
            sbGo.transform.SetParent(scrollGo.transform, false);
            var sbRt = (RectTransform)sbGo.transform;
            sbRt.anchorMin = new Vector2(1f, 0f); sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-12f, 6f); sbRt.offsetMax = new Vector2(-4f, -6f);
            sbGo.GetComponent<Image>().sprite = WhiteSprite;
            sbGo.GetComponent<Image>().color = ObsidianDeep;
            var slideArea = NewRect("SlidingArea", sbGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var handleGo = new GameObject("Handle", typeof(RectTransform), typeof(Image));
            handleGo.transform.SetParent(slideArea, false);
            var handleRt = (RectTransform)handleGo.transform;
            handleRt.anchorMin = Vector2.zero; handleRt.anchorMax = Vector2.one;
            handleRt.offsetMin = Vector2.zero; handleRt.offsetMax = Vector2.zero;
            var handleImg = handleGo.GetComponent<Image>();
            handleImg.sprite = WhiteSprite;
            handleImg.color = GoldBorder;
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

            // Slot embutido para sliders/toggles de Configuracoes (SquadBattleController parenteia aqui sem sobrepor texto!)
            ModalSettingsContainer = NewRect("ModalSettingsContainer", _modal, Vector2.zero, new Vector2(1f, 0f), new Vector2(48f, 96f), new Vector2(-48f, 332f));
            ModalSettingsContainer.gameObject.SetActive(false);

            _modalButtons = NewRect("Buttons", _modal, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 20f), new Vector2(0f, 86f));
            _modal.gameObject.SetActive(false);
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
                _musicBtnTxt.color = clamped <= 0.001f ? MutedSlate : IvoryText;
            }
            if (_musicOutline != null)
                _musicOutline.effectColor = clamped <= 0.001f ? GoldBorderDim : GoldBorder;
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
                        router.SetMusicVolume(clamped);
                    else
                        GameSettingsManager.SetMusicVolume(clamped);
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
            if (!SquadTopHudRules.ShowMusicVolumeButton || _musicPopup == null) return;
            bool next = !_musicPopup.gameObject.activeSelf;
            _musicPopup.gameObject.SetActive(next);
            if (next)
            {
                SetMusicVolumeDisplay(GameSettingsManager.MusicVolume);
                AnchorMusicPopupUnderButton();
                _musicPopup.SetAsLastSibling();
            }
        }

        private void AnchorMusicPopupUnderButton()
        {
            if (_musicPopup == null || _musicBtn == null || Root == null) return;
            var btnRt = (RectTransform)_musicBtn.transform;
            var corners = new Vector3[4];
            btnRt.GetWorldCorners(corners);
            // corners[0]=BL, [1]=TL, [2]=TR, [3]=BR -> centro inferior em coordenadas locais de Root
            Vector3 bottomCenterLocal = Root.InverseTransformPoint((corners[0] + corners[3]) * 0.5f);
            float halfW = Root.rect.width * 0.5f;
            float halfH = Root.rect.height * 0.5f;
            float popupW = _musicPopup.sizeDelta.x;
            float desiredX = Mathf.Clamp(bottomCenterLocal.x - popupW * 0.5f, -halfW + 8f, halfW - popupW - 8f);
            float popupH = _musicPopup.sizeDelta.y;
            float topY = Mathf.Clamp(bottomCenterLocal.y - 6f, -halfH + popupH + 8f, halfH - _lastTopH - 8f);
            _musicPopup.anchoredPosition = new Vector2(desiredX, topY);
        }

        private void BuildMusicVolumePopup()
        {
            _musicPopup = GlassPanel("MusicVolumePopup", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(248f, 52f), new Vector2(0f, 1f),
                targetCornerPx: 12f, fallbackOutline: GoldBorder);
            AddHudIcon(_musicPopup, "IconMusic", AudioTabIconPath, new Vector2(10f, -17f), 18f, preserveAspect: true);
            _musicPopupTitleTxt = Label(_musicPopup, "Title", MusicLabelText(), 11, TextAnchor.MiddleLeft, new Vector2(32f, -14f), new Vector2(56f, 24f), GoldText);
            _musicPopupTitleTxt.fontStyle = FontStyle.Bold;
            SetBestFit(_musicPopupTitleTxt, 10, 11);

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
            bgGo.GetComponent<Image>().sprite = WhiteSprite;
            bgGo.GetComponent<Image>().color = new Color(0.110f, 0.094f, 0.071f, 0.96f);

            var fillArea = NewRect("Fill Area", sliderGo.transform, new Vector2(0f, 0.30f), new Vector2(1f, 0.70f), new Vector2(2f, 0f), new Vector2(-2f, 0f));
            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            fillGo.transform.SetParent(fillArea, false);
            var fillRt = (RectTransform)fillGo.transform;
            fillRt.anchorMin = Vector2.zero; fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = Vector2.zero; fillRt.offsetMax = Vector2.zero;
            fillGo.GetComponent<Image>().sprite = WhiteSprite;
            fillGo.GetComponent<Image>().color = GoldBorderBright;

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
            _musicPopupPctTxt = Label(_musicPopup, "Pct", pct + "%", 11, TextAnchor.MiddleRight, new Vector2(204f, -14f), new Vector2(36f, 24f), IvoryText);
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
                OnSpeedChanged.Invoke(next);
            else if (SquadBattleController.Active != null && SquadBattleController.Active.Session != null)
                SquadBattleController.Active.Session.TimeScale = next;
        }

        private void TogglePauseFromHud()
        {
            if (OnPauseToggled != null)
                OnPauseToggled.Invoke();
            else
                OnMenuClicked?.Invoke();
        }

        public void SetMatchClockControls(float simTimeScale, bool isPaused)
        {
            float safeScale = (float.IsNaN(simTimeScale) || float.IsInfinity(simTimeScale) || simTimeScale <= 0f) ? 1f : simTimeScale;
            _currentGameSpeed = safeScale;
            _isGamePaused = isPaused;

            if (_speedTxt != null)
            {
                string lbl, iconPath;
                Color txtCol, outCol, bgCol;
                if (safeScale >= 1.85f)
                {
                    lbl = "2x";
                    iconPath = IconSpeedFastPath;
                    txtCol = new Color(1f, 0.74f, 0.40f);
                    outCol = new Color(1f, 0.58f, 0.24f, 0.92f);
                    bgCol = ObsidianAmber;
                }
                else if (safeScale >= 1.35f)
                {
                    lbl = "1.5x";
                    iconPath = IconSpeedFastPath;
                    txtCol = GoldText;
                    outCol = GoldBorderBright;
                    bgCol = ObsidianAmber;
                }
                else
                {
                    lbl = "1x";
                    iconPath = IconSpeed1xPath;
                    txtCol = CyanTelemetry;
                    outCol = GoldBorder;
                    bgCol = ObsidianDeep;
                }
                _speedTxt.text = lbl;
                _speedTxt.color = txtCol;
                if (_speedOutline != null) _speedOutline.effectColor = outCol;
                if (_speedBg != null) _speedBg.color = bgCol;
                if (_speedIcon != null)
                {
                    var sTex = LoadTextureCached(iconPath);
                    _speedIcon.texture = sTex;
                    _speedIcon.enabled = sTex != null;
                }
            }

            if (_pauseTxt != null)
            {
                string iconPath = isPaused ? RadioPlayIconPath : IconPausePath;
                if (_pauseIcon != null)
                {
                    var pTex = LoadTextureCached(iconPath);
                    _pauseIcon.texture = pTex;
                    _pauseIcon.enabled = pTex != null;
                    var pRt = _pauseIcon.rectTransform;
                    pRt.anchoredPosition = new Vector2(22f, -9f);
                    pRt.sizeDelta = new Vector2(18f, 18f);
                }
                bool hasIcon = _pauseIcon != null && _pauseIcon.enabled;
                _pauseTxt.enabled = !hasIcon;
                _pauseTxt.rectTransform.anchoredPosition = Vector2.zero;
                _pauseTxt.rectTransform.sizeDelta = new Vector2(62f, 36f);
                _pauseTxt.text = isPaused ? ">" : "II";
                _pauseTxt.color = isPaused ? CrimsonDanger : GoldText;
                if (_pauseBg != null) _pauseBg.color = isPaused ? ObsidianDanger : ObsidianDeep;
                if (_pauseOutline != null) _pauseOutline.effectColor = isPaused ? CrimsonDanger : GoldBorder;
            }
        }

        // ── Controles do minimapa (publicos aditivos) ────────────────────

        public void SetMinimapCameraLocked(bool locked)
        {
            IsMinimapCameraLocked = locked;
            if (_miniCamLockBtnBg != null) _miniCamLockBtnBg.color = locked ? ObsidianActive : ObsidianDeep;
            if (_miniCamLockBtnOutline != null) _miniCamLockBtnOutline.effectColor = locked ? EmeraldActive : GoldBorder;
        }

        public void SetMinimapGridVisible(bool visible)
        {
            IsMinimapGridVisible = visible;
            if (_minimapGridOverlay != null) _minimapGridOverlay.gameObject.SetActive(visible);
            if (_miniGridBtnBg != null) _miniGridBtnBg.color = visible ? ObsidianAmber : ObsidianDeep;
            if (_miniGridBtnOutline != null) _miniGridBtnOutline.effectColor = visible ? GoldBorderBright : GoldBorderDim;
        }

        public bool IsPointerOverMinimapControlButton(Vector2 screen)
        {
            for (int i = 0; i < _miniCtrlRects.Length; i++)
            {
                var rt = _miniCtrlRects[i];
                if (rt != null && rt.gameObject.activeInHierarchy &&
                    RectTransformUtility.RectangleContainsScreenPoint(rt, screen, null))
                    return true;
            }
            return false;
        }

        public void SetMinimapFrustumQuad(Vector2[] normCorners)
        {
            if (_minimapFrustumOverlay == null || MinimapRect == null) return;
            bool valid = normCorners != null && normCorners.Length >= 4;
            if (_minimapFrustumOverlay.gameObject.activeSelf != valid)
                _minimapFrustumOverlay.gameObject.SetActive(valid);
            if (!valid) return;

            var rect = MinimapRect.rect;
            float rw = rect.width;
            float rh = rect.height;
            if (rw <= 1f || rh <= 1f) return;

            for (int i = 0; i < 4; i++)
            {
                var edge = _minimapFrustumEdges[i];
                if (edge == null) continue;
                Vector2 n0 = normCorners[i];
                Vector2 n1 = normCorners[(i + 1) & 3];
                Vector2 p0 = new Vector2(Mathf.Clamp01(n0.x) * rw, Mathf.Clamp01(n0.y) * rh);
                Vector2 p1 = new Vector2(Mathf.Clamp01(n1.x) * rw, Mathf.Clamp01(n1.y) * rh);
                Vector2 d = p1 - p0;
                float len = d.magnitude;
                var ert = edge.rectTransform;
                ert.anchoredPosition = p0;
                ert.sizeDelta = new Vector2(len, 1.8f);
                ert.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            }
        }

        // ── Layout da Barra Tatica unificada ─────────────────────────────

        private void EnsureRelayChipCount(int count)
        {
            if (_tacticalBar == null) return;
            while (_relayBg.Count < count)
            {
                int ri = _relayBg.Count;
                var rPanel = Panel("RelayChip" + ri, _tacticalBar, new Vector2(0f, 1f), new Vector2(0f, 1f),
                    new Vector2(8f + ri * 138f, -4f), new Vector2(132f, 26f), new Vector2(0f, 1f));
                var bg = rPanel.GetComponent<Image>();
                bg.color = ObsidianDeep;
                var ol = rPanel.gameObject.AddComponent<Outline>();
                ol.effectColor = GoldBorder;
                var txt = Label(rPanel, "Txt", $"{RelayWord()} {RelayShortName(ri)}: {RelayOwnerNeutral()}", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(132f, 26f), GoldText);
                txt.fontStyle = FontStyle.Bold;
                SetBestFit(txt, 10, 11);
                _relayBg.Add(bg);
                _relayOutline.Add(ol);
                _relayTxt.Add(txt);
            }
        }

        private void LayoutTacticalBar(int visibleRelayCount)
        {
            if (!SquadTopHudRules.ShowTacticalBar || _tacticalBar == null) return;
            int relCount = Mathf.Max(0, visibleRelayCount);
            _lastVisibleRelayCount = relCount;
            float chipW = relCount <= 2
                ? SquadHudLayoutMetrics.RelayChipWidthWide
                : relCount == 3
                    ? SquadHudLayoutMetrics.RelayChipWidthThree
                    : Mathf.Clamp(SquadHudLayoutMetrics.RelayChipMultiBudgetWidth / relCount - SquadHudLayoutMetrics.RelayChipGap,
                        SquadHudLayoutMetrics.RelayChipMinWidth, SquadHudLayoutMetrics.RelayChipWidthThree);
            float tx = 8f;
            for (int i = 0; i < _relayBg.Count; i++)
            {
                bool active = i < relCount;
                var bg = _relayBg[i];
                if (bg == null) continue;
                bg.gameObject.SetActive(active);
                if (!active) continue;
                bg.rectTransform.anchoredPosition = new Vector2(tx, -4f);
                bg.rectTransform.sizeDelta = new Vector2(chipW, 26f);
                if (i < _relayTxt.Count && _relayTxt[i] != null)
                    _relayTxt[i].rectTransform.sizeDelta = new Vector2(chipW, 26f);
                tx += chipW + 6f;
            }

            if (_tacDiv1 != null) { _tacDiv1.anchoredPosition = new Vector2(tx + 2f, -7f); tx += 9f; }
            if (_orbitalBtn != null) { ((RectTransform)_orbitalBtn.transform).anchoredPosition = new Vector2(tx, -4f); tx += 118f; }
            if (_attackMoveBtn != null) { ((RectTransform)_attackMoveBtn.transform).anchoredPosition = new Vector2(tx, -4f); tx += 102f; }
            if (_quickBuildBtn != null) { ((RectTransform)_quickBuildBtn.transform).anchoredPosition = new Vector2(tx, -4f); tx += 116f; }
            if (_tacDiv2 != null) { _tacDiv2.anchoredPosition = new Vector2(tx + 2f, -7f); tx += 9f; }

            for (int ci = 0; ci < _conquestTabBtns.Length; ci++)
            {
                if (_conquestTabBtns[ci] != null)
                {
                    ((RectTransform)_conquestTabBtns[ci].transform).anchoredPosition = new Vector2(tx, -4f);
                    tx += 47f;
                }
            }
            if (_tacDiv3 != null) { _tacDiv3.anchoredPosition = new Vector2(tx + 2f, -7f); tx += 9f; }

            for (int gi = 0; gi < ControlGroupCount; gi++)
            {
                if (_groupBtn[gi] != null)
                    ((RectTransform)_groupBtn[gi].transform).anchoredPosition = new Vector2(tx, -4f);
                tx += 34f;
            }

            float newNaturalW = Mathf.Max(SquadHudLayoutMetrics.TacticalBarBaseWidth, tx + 6f);
            bool widthChanged = Mathf.Abs(newNaturalW - _lastTacNaturalW) > 0.5f;
            _lastTacNaturalW = newNaturalW;
            _tacticalBar.sizeDelta = new Vector2(newNaturalW, TacticalBaseHeight);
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
                rrt.sizeDelta = new Vector2(-6f, 30f);
                var rbg = rowGo.GetComponent<Image>();
                rbg.sprite = WhiteSprite;
                rbg.color = ObsidianDeep;
                rowGo.AddComponent<Outline>().effectColor = GoldBorderDim;
                var relay = rowGo.GetComponent<SquadGlobalQueueClickRelay>();
                relay.OnLeftClick = () =>
                {
                    if (rowIdx < _globalQueueItems.Count) OnGlobalQueueLeftClicked?.Invoke(_globalQueueItems[rowIdx]);
                };
                relay.OnRightClick = () =>
                {
                    if (rowIdx < _globalQueueItems.Count) OnGlobalQueueRightClicked?.Invoke(_globalQueueItems[rowIdx]);
                };

                var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                iconGo.transform.SetParent(rrt, false);
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = irt.anchorMax = new Vector2(0f, 0.5f);
                irt.pivot = new Vector2(0f, 0.5f);
                irt.anchoredPosition = new Vector2(5f, 0f);
                irt.sizeDelta = new Vector2(20f, 20f);
                var ri = iconGo.GetComponent<RawImage>();
                ri.raycastTarget = false;

                var lbl = Label(rrt, "Lbl", "", 10, TextAnchor.MiddleLeft, new Vector2(30f, -2f), new Vector2(166f, 17f), IvoryText);
                SetBestFit(lbl, 10, 11);
                var fill = Bar(rrt, "Prog", new Vector2(30f, -21f), new Vector2(166f, 5f), EmeraldActive);
                rowGo.SetActive(false);
                _globalQueueRows.Add(new GlobalQueueRowWidgets
                {
                    Go = rowGo,
                    Rt = rrt,
                    Icon = ri,
                    Fill = fill,
                    Label = lbl,
                    Relay = relay
                });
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

        // ── Helpers de Assets, 9-Slice e Primitivos uGUI ─────────────────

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
            string cacheKey = resourcePath + "|" + border.x + "," + border.y + "," + border.z + "," + border.w;
            if (FrameSpriteCache.TryGetValue(cacheKey, out var cached) && cached != null)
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
            FrameSpriteCache[cacheKey] = sprite;
            return sprite;
        }

        private static float ComputePpum(Vector4 border, float targetCornerPx, float elemW, float elemH)
        {
            float maxBorder = Mathf.Max(border.x, border.y, border.z, border.w);
            if (maxBorder <= 1f) return 1f;
            float safeCorner = targetCornerPx;
            if (elemH > 1f) safeCorner = Mathf.Min(safeCorner, elemH * 0.44f);
            if (elemW > 1f) safeCorner = Mathf.Min(safeCorner, elemW * 0.44f);
            safeCorner = Mathf.Max(4f, safeCorner);
            return Mathf.Max(0.25f, maxBorder / safeCorner);
        }

        private static bool ApplySlicedFrame(Image img, string resourcePath, Vector4 border, float targetCornerPx, float elemW, float elemH, Color tint)
        {
            if (img == null) return false;
            var sprite = LoadSlicedFrameSprite(resourcePath, border);
            if (sprite == null) return false;
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ComputePpum(border, targetCornerPx, elemW, elemH);
            img.color = tint;
            return true;
        }

        private static Image AddSlicedFrameOverlay(Transform parent, string name, string resourcePath, Vector4 border, float targetCornerPx, float elemW, float elemH, float alpha, Color? fallbackOutline = null)
        {
            var sprite = LoadSlicedFrameSprite(resourcePath, border);
            if (sprite == null)
            {
                if (fallbackOutline.HasValue && parent != null && parent.GetComponent<Outline>() == null)
                    parent.gameObject.AddComponent<Outline>().effectColor = fallbackOutline.Value;
                return null;
            }
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = ComputePpum(border, targetCornerPx, elemW, elemH);
            img.color = new Color(1f, 1f, 1f, alpha);
            img.raycastTarget = false;
            return img;
        }

        private static void ApplyGoldButtonFrame(Button btn, float w, float h, bool crimson = false)
        {
            if (btn == null) return;
            var img = btn.GetComponent<Image>();
            if (img == null) return;
            string path = crimson ? FrameBtnCrimsonPath : FrameBtnGoldPath;
            Vector4 border = crimson ? BtnCrimsonBorder : BtnGoldBorder;
            if (ApplySlicedFrame(img, path, border, Mathf.Min(14f, h * 0.42f), w, h, Color.white))
            {
                var ol = btn.GetComponent<Outline>();
                if (ol != null) ol.enabled = false;
            }
        }

        private static Texture2D GetProceduralGridIcon()
        {
            if (_gridIconTex != null) return _gridIconTex;
            const int sz = 32;
            var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false) { name = "HudMinimapGridIcon", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[sz * sz];
            var clear = new Color32(0, 0, 0, 0);
            var gold = new Color32(236, 206, 134, 255);
            for (int i = 0; i < px.Length; i++) px[i] = clear;
            int[] lines = { 3, 4, 11, 12, 19, 20, 27, 28 };
            for (int y = 3; y <= 28; y++)
            {
                for (int x = 3; x <= 28; x++)
                {
                    bool hit = false;
                    for (int li = 0; li < lines.Length; li++)
                    {
                        if (x == lines[li] || y == lines[li]) { hit = true; break; }
                    }
                    if (hit) px[y * sz + x] = gold;
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _gridIconTex = tex;
            return tex;
        }

        private static void SetBestFit(Text t, int minSize, int maxSize)
        {
            if (t == null) return;
            int safeMin = Mathf.Max(10, minSize);
            int safeMax = Mathf.Max(safeMin, maxSize);
            t.resizeTextForBestFit = true;
            t.resizeTextMinSize = safeMin;
            t.resizeTextMaxSize = safeMax;
        }

        private static void AddHoverEffect(GameObject target, Outline outline, Color hoverOutline, float hoverScale)
        {
            if (target == null) return;
            var fx = target.AddComponent<SquadUiHoverEffect>();
            fx.HoverScale = hoverScale;
            fx.TargetOutline = outline;
            fx.HoverOutlineColor = hoverOutline;
            fx.EnableOutlineHighlight = outline != null;
        }

        private static RawImage AddHudIcon(Transform parent, string name, string resourcePath, Vector2 pos, float size, bool preserveAspect = false)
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
            if (preserveAspect)
                FitRawImageInBox(ri, tex, size, size);
            return ri;
        }

        private static void FitRawImageInBox(RawImage ri, Texture tex, float boxW, float boxH)
        {
            if (ri == null) return;
            if (tex == null || tex.width <= 0 || tex.height <= 0)
            {
                ri.rectTransform.sizeDelta = new Vector2(boxW, boxH);
                return;
            }
            float aspect = tex.width / (float)tex.height;
            float w = boxW;
            float h = w / aspect;
            if (h > boxH)
            {
                h = boxH;
                w = h * aspect;
            }
            ri.rectTransform.sizeDelta = new Vector2(Mathf.Max(1f, w), Mathf.Max(1f, h));
        }

        private static void AddBorderEdge(Transform parent, string name, Vector2 aMin, Vector2 aMax, Vector2 offMin, Vector2 offMax, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = aMin; rt.anchorMax = aMax;
            rt.offsetMin = offMin; rt.offsetMax = offMax;
            var img = go.GetComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = color;
            img.raycastTarget = false;
        }

        private static RectTransform AddVerticalHairline(Transform parent, string name, float x, float y, float height)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.sizeDelta = new Vector2(1f, height);
            var img = go.GetComponent<Image>();
            img.sprite = WhiteSprite;
            img.color = HairlineGold;
            img.raycastTarget = false;
            return rt;
        }

        private static RectTransform NewTopZone(string name, Transform parent, float x, float width)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(x, -2f);
            rt.sizeDelta = new Vector2(width, TopBarBaseHeight - 4f);
            return rt;
        }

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

        private RectTransform GlassPanel(string name, Transform parent, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2 pivot, float targetCornerPx, Color fallbackOutline)
        {
            var rt = Panel(name, parent, aMin, aMax, pos, size, pivot);
            rt.GetComponent<Image>().color = ObsidianFill;
            AddSlicedFrameOverlay(rt, "GlassFrame", FrameGlassPanelPath, GlassPanelBorder, targetCornerPx, size.x, size.y, 0.88f, fallbackOutline);
            return rt;
        }

        private Text Label(Transform parent, string name, string text, int size, TextAnchor anchor, Vector2 pos, Vector2 boxSize, Color color, bool useTitleFont = false)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos; rt.sizeDelta = boxSize;
            var t = go.GetComponent<Text>();
            t.font = useTitleFont && _titleFont != null ? _titleFont : _font;
            t.fontSize = Mathf.Max(10, size);
            t.alignment = anchor;
            t.color = color;
            t.text = text;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }

        private Image Bar(Transform parent, string name, Vector2 pos, Vector2 size, Color fill)
        {
            var bg = new GameObject(name + "Bg", typeof(RectTransform), typeof(Image));
            bg.transform.SetParent(parent, false);
            var rt = (RectTransform)bg.transform;
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = pos; rt.sizeDelta = size;
            var bgi = bg.GetComponent<Image>(); bgi.color = new Color(0f, 0f, 0f, 0.78f); bgi.raycastTarget = false; bgi.sprite = WhiteSprite;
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
            var img = go.GetComponent<Image>(); img.color = ObsidianSlot; img.sprite = WhiteSprite;
            go.AddComponent<Outline>().effectColor = GoldBorderDim;
            var b = go.GetComponent<Button>();
            var cb = b.colors;
            cb.highlightedColor = new Color(1.24f, 1.18f, 1.06f);
            cb.pressedColor = new Color(0.84f, 0.78f, 0.64f);
            b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        // ── Strings localizadas (7 idiomas via ConquestLocalization + PR-A keys) ──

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

        private static string MenuButtonCompactLabel()
        {
            string full = MenuButtonLabel();
            int bracket = full.IndexOf('[');
            return bracket > 0 ? full.Substring(0, bracket).TrimEnd() : full;
        }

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
            "GLOBAL QUEUE",
            "FILA GLOBAL",
            "FILA GLOBAL",
            "全局队列",
            "FILE GLOBALE",
            "GLOB. SCHLANGE",
            "قائمة الإنتاج");
        private static string GlobalQueueEmptyText() => LocOr7(
            "hud.gq_empty",
            "No active orders.",
            "Nenhuma ordem ativa.",
            "Nenhuma ordem ativa.",
            "当前无进行中命令。",
            "Aucun ordre actif.",
            "Keine aktiven Befehle.",
            "لا توجد أوامر نشطة.");

        // ── Layout Responsivo (guiado por SquadHudLayoutMetrics!) ────────

        public void SetActiveHeroCount(int activeHeroCount)
        {
            int clamped = Mathf.Clamp(activeHeroCount, 0, MaxHeroCards);
            bool crossedF4 = (_lastActiveHeroCount >= 4) != (clamped >= 4);
            _lastActiveHeroCount = clamped;
            if (_lastLayoutW > 100f && _lastLayoutH > 100f)
                ApplyResponsiveLayout(_lastLayoutW, _lastLayoutH);
            if (crossedF4 && _armyText != null)
                _armyText.text = ArmyCountText(_lastArmyCount);
        }

        private void ApplyResponsiveLayout(float rootW, float rootH)
        {
            if (rootW < 100f || rootH < 100f) return;
            _lastLayoutW = rootW;
            _lastLayoutH = rootH;

            bool tnActive = _cachedTnOverlay != null && _cachedTnOverlay.gameObject.activeInHierarchy;
            bool buildStripOpen = _cachedTnBuildStripRt != null && _cachedTnBuildStripRt.gameObject.activeInHierarchy;
            int activeHeroes = _lastActiveHeroCount >= 0 ? _lastActiveHeroCount : 0;

            var layout = SquadHudLayoutMetrics.Compute(
                rootW, rootH,
                _lastVisibleRelayCount,
                activeHeroes,
                hasGlobalQueue: true,
                isTerraNovaActive: tnActive,
                isBuildStripOpen: buildStripOpen);

            // 1. TopBar (minimalista obsidian-gold, h=42, largura dinamica centralizada)
            _lastTopH = layout.TopBar.Height;
            _lastTopAvailW = layout.TopBar.Width;
            if (_topBar != null)
            {
                float barW = SquadTopHudRules.ComputeTopBarContentWidth(_lastShowWaveBadge, _lastShowIdleWorkersChip);
                float topScale = Mathf.Clamp(_lastTopAvailW / Mathf.Max(1f, barW), 0.52f, 1f);
                _topBar.localScale = new Vector3(topScale, topScale, 1f);
                _topBar.sizeDelta = new Vector2(barW, SquadTopHudRules.TopBarHeight);
                _topBar.anchoredPosition = new Vector2(0f, layout.TopBar.ToAnchoredTopY());
            }

            // 2. Unified TacticalBar (oculta quando !SquadTopHudRules.ShowTacticalBar)
            if (_tacticalBar != null)
            {
                bool showTac = SquadTopHudRules.ShowTacticalBar && !layout.TacticalBar.IsEmpty;
                if (_tacticalBar.gameObject.activeSelf != showTac)
                    _tacticalBar.gameObject.SetActive(showTac);
                if (showTac)
                {
                    float tacNaturalW = Mathf.Max(SquadHudLayoutMetrics.TacticalBarBaseWidth, _lastTacNaturalW);
                    float tacScale = Mathf.Clamp(layout.TacticalBar.Width / tacNaturalW, 0.50f, 1f);
                    _tacticalBar.localScale = new Vector3(tacScale, tacScale, 1f);
                    _tacticalBar.sizeDelta = new Vector2(tacNaturalW, TacticalBaseHeight);
                    _tacticalBar.anchoredPosition = new Vector2(layout.TacticalBar.ToCenterOffsetX(rootW), layout.TacticalBar.ToAnchoredTopY());
                }
            }
            SetLastTopChromeBottom(layout.TacticalBar.IsEmpty ? layout.TopBar.Bottom : layout.TacticalBar.Bottom);

            // 3. 3 Floating Bottom Islands (Minimap / Selection / Command)
            float bezel = layout.MinimapBezel;
            float miniOuter = layout.MinimapInnerSize + bezel * 2f;
            if (_miniFrame != null)
            {
                _miniFrame.anchoredPosition = new Vector2(layout.MinimapIsland.X, layout.MinimapIsland.ToBottomLeftY(rootH));
                _miniFrame.sizeDelta = new Vector2(miniOuter, miniOuter);
            }
            if (MinimapRect != null)
            {
                MinimapRect.offsetMin = new Vector2(bezel, bezel);
                MinimapRect.offsetMax = new Vector2(-bezel, -bezel);
            }

            if (_commandCard != null)
            {
                _commandCard.anchoredPosition = new Vector2(-(rootW - layout.CommandIsland.Right), layout.CommandIsland.ToBottomLeftY(rootH));
                _commandCard.sizeDelta = new Vector2(layout.CommandIsland.Width, layout.CommandIsland.Height);
            }
            float cmdPageBarBottomY = layout.CommandIsland.ToBottomLeftY(rootH) + layout.CommandIsland.Height + 4f;
            if (_cmdPageBar != null)
            {
                _cmdPageBar.anchoredPosition = new Vector2(-(rootW - layout.CommandIsland.Right), cmdPageBarBottomY);
                _cmdPageBar.sizeDelta = new Vector2(layout.CommandIsland.Width, CommandPageBarH);
            }
            bool cmdBarVisible = _cmdPageBar != null && _cmdPageBar.gameObject.activeSelf;
            _commandPageBarTop = cmdBarVisible ? (rootH - (cmdPageBarBottomY + CommandPageBarH)) : layout.CommandIsland.Top;

            var sel = layout.SelectionIsland;
            _selectionIslandRect = new Rect(sel.X, sel.Y, sel.Width, sel.Height);
            if (_selectionPanel != null)
            {
                _selectionPanel.anchoredPosition = new Vector2(sel.X, sel.ToBottomLeftY(rootH));
                _selectionPanel.sizeDelta = new Vector2(sel.Width, sel.Height);
            }
            if (_selectionInner != null)
            {
                float innerScale = Mathf.Clamp(Mathf.Min(sel.Width / SelectionInnerBaseW, sel.Height / SelectionInnerBaseH), 0.56f, 1f);
                _selectionInner.localScale = new Vector3(innerScale, innerScale, 1f);
            }

            float minTopEdge = Mathf.Min(layout.MinimapIsland.Top, Mathf.Min(layout.SelectionIsland.Top, layout.CommandIsland.Top));
            _lastBottomBarHeight = Mathf.Max(0f, rootH - minTopEdge);

            // 4. HeroStrip & GlobalQueueBar (respeitando layout rail esquerdo sem invadir MinimapIsland!)
            float hScale = layout.HeroStripScale > 0.1f ? layout.HeroStripScale : 1f;
            _lastHeroScale = hScale;
            float heroTopY = _lastTopChromeBottom + SquadHudLayoutMetrics.RailTopGap;
            for (int hi = 0; hi < _heroCards.Count; hi++)
            {
                var hb = _heroCards[hi].btn;
                if (hb == null) continue;
                var hrt = (RectTransform)hb.transform;
                var nextScale = new Vector3(hScale, hScale, 1f);
                var hfx = hb.GetComponent<SquadUiHoverEffect>();
                if (hfx != null) hfx.SetBaseScale(nextScale);
                else hrt.localScale = nextScale;
                hrt.anchoredPosition = new Vector2(SquadHudLayoutMetrics.LeftRailMargin, -heroTopY - hi * (HeroCardBaseHeight + HeroCardBaseGap) * hScale);
            }

            if (_globalQueueBar != null)
            {
                var gq = layout.GlobalQueue;
                if (!gq.IsEmpty)
                {
                    _globalQueueBar.anchoredPosition = new Vector2(gq.X, gq.ToAnchoredTopY());
                    _globalQueueBar.sizeDelta = new Vector2(gq.Width, gq.Height);
                    _globalQueueRight = gq.Right;
                    ApplyGlobalQueueRowVisibility();
                }
                else
                {
                    _globalQueueRight = activeHeroes > 0 ? (SquadHudLayoutMetrics.LeftRailMargin + HeroCardBaseWidth) : 0f;
                }
            }

            // 5. Status Chips, HazardBanner, Toasts & CenterHint (empilhamento limpo sem sobreposicao)
            float chipY = -(_lastTopChromeBottom + 8f);
            if (_underAttackChip != null) _underAttackChip.anchoredPosition = new Vector2(-12f, chipY);
            if (_popCapWarnChip != null) _popCapWarnChip.anchoredPosition = new Vector2(-234f, chipY);

            _lastCenterOffsetX = layout.CenterHint.IsEmpty ? 0f : layout.CenterHint.ToCenterOffsetX(rootW);
            _lastCenterAvailW = layout.CenterHint.IsEmpty ? Mathf.Min(640f, rootW - 48f) : Mathf.Max(280f, layout.CenterHint.Width);
            _lastCenterHintW = layout.CenterHint.IsEmpty ? Mathf.Min(620f, _lastCenterAvailW) : layout.CenterHint.Width;
            _lastTopStackBaseY = (tnActive && !layout.TerraNovaEnemyBar.IsEmpty)
                ? layout.TerraNovaEnemyBar.Bottom + SquadHudLayoutMetrics.CenterHintGap
                : _lastTopChromeBottom + SquadHudLayoutMetrics.CenterHintGap;
            PositionTopCenterStack();

            if (SquadTopHudRules.ShowMusicVolumeButton && _musicPopup != null && _musicPopup.gameObject.activeSelf)
                AnchorMusicPopupUnderButton();

            if (_modal != null)
            {
                _modal.sizeDelta = new Vector2(Mathf.Min(880f, rootW - 40f), Mathf.Min(560f, rootH - 40f));
                if (_modalFrameOverlay != null && _modalFrameOverlay.enabled)
                    _modalFrameOverlay.pixelsPerUnitMultiplier = ComputePpum(_currentModalFrameBorder, 68f, _modal.sizeDelta.x, _modal.sizeDelta.y);
                SyncModalSettingsLayout();
            }

            ApplyBuildPaletteLayout(rootW, rootH);

            _lastTooltipRootW = -1f;
        }

        private void SetLastTopChromeBottom(float topChromeBottom)
        {
            _lastTopChromeBottom = topChromeBottom;
            _lastTacBottom = topChromeBottom;
        }

        private void PositionTopCenterStack()
        {
            bool hazardActive = _hazardBanner != null && _hazardBanner.gameObject.activeSelf;
            bool hintActive = _centerHintPill != null && _centerHintPill.gameObject.activeSelf;
            float y = _lastTopStackBaseY;

            if (_hazardBanner != null)
            {
                float hw = Mathf.Min(600f, _lastCenterAvailW);
                _hazardBanner.sizeDelta = new Vector2(hw, 34f);
                _hazardBanner.anchoredPosition = new Vector2(_lastCenterOffsetX, -y);
                if (_hazardBannerTxt != null)
                    _hazardBannerTxt.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, hw - 44f), 34f);
                if (hazardActive)
                    y += SquadTopHudRules.HazardBannerStackStep;
            }

            if (_centerHintPill != null)
            {
                float chw = _lastCenterHintW > 1f ? _lastCenterHintW : Mathf.Min(620f, _lastCenterAvailW);
                _centerHintPill.sizeDelta = new Vector2(chw, 32f);
                _centerHintPill.anchoredPosition = new Vector2(_lastCenterOffsetX, -y);
                if (_centerHint != null)
                    _centerHint.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, chw - 24f), 32f);
            }

            float alertStartY = SquadTopHudRules.ComputeAlertStackTopY(_lastTopStackBaseY, hazardActive, hintActive);
            int maxAlerts = Mathf.Min(_alertToasts.Count, SquadTopHudRules.MaxVisibleAlerts);
            for (int i = 0; i < _alertToasts.Count; i++)
            {
                var toast = _alertToasts[i];
                if (toast == null || toast.Rt == null) continue;
                if (i >= maxAlerts)
                {
                    if (toast.Go != null && toast.Go.activeSelf) toast.Go.SetActive(false);
                    continue;
                }
                float tw = Mathf.Min(640f, _lastCenterAvailW);
                toast.Rt.sizeDelta = new Vector2(tw, 28f);
                toast.Rt.anchoredPosition = new Vector2(_lastCenterOffsetX, -(alertStartY + i * 32f));
                if (toast.Label != null)
                    toast.Label.rectTransform.sizeDelta = new Vector2(Mathf.Max(120f, tw - 42f), 28f);
            }
        }

        private void ApplyGlobalQueueRowVisibility()
        {
            if (_globalQueueBar == null) return;
            float barH = _globalQueueBar.sizeDelta.y;
            int count = _globalQueueItems.Count;
            bool hasAny = count > 0;
            if (_globalQueueEmptyTxt != null) _globalQueueEmptyTxt.gameObject.SetActive(!hasAny && barH >= 58f);
            if (_globalQueueScroll != null) _globalQueueScroll.gameObject.SetActive(hasAny);

            EnsureGlobalQueueRows(count);
            if (_globalQueueContent != null)
                _globalQueueContent.sizeDelta = new Vector2(0f, Mathf.Max(0f, count * 34f + 4f));
            for (int i = 0; i < _globalQueueRows.Count; i++)
            {
                bool show = i < count;
                if (_globalQueueRows[i].Go.activeSelf != show) _globalQueueRows[i].Go.SetActive(show);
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
            if (_globalQueueOverflowPill.activeSelf != (hidden > 0))
                _globalQueueOverflowPill.SetActive(hidden > 0);
            if (hidden > 0)
                _globalQueueOverflowTxt.text = $"+{hidden}";
        }

        private void RefreshStaticLocalization()
        {
            _lastLang = ActiveLang;
            if (_menuTxt != null) _menuTxt.text = MenuButtonCompactLabel();
            if (_quickBuildTxt != null && SquadTopHudRules.ShowTacticalBar) _quickBuildTxt.text = "[B] " + QuickBuildWord();
            if (_cmdPrevTxt != null) _cmdPrevTxt.text = CmdPrevLabel();
            if (_cmdNextTxt != null) _cmdNextTxt.text = CmdNextLabel();
            if (_globalQueueTitleTxt != null) _globalQueueTitleTxt.text = GlobalQueueTitleText();
            if (_globalQueueEmptyTxt != null) _globalQueueEmptyTxt.text = GlobalQueueEmptyText();
            if (_musicPopupTitleTxt != null && SquadTopHudRules.ShowMusicVolumeButton) _musicPopupTitleTxt.text = MusicLabelText();
            if (_popCapWarnTxt != null && SquadTopHudRules.ShowPopCapWarnChip) _popCapWarnTxt.text = SupplyFullText();
            if (_underAttackTxt != null) _underAttackTxt.text = UnderAttackChipText(_lastUnderAttackCount);
            RefreshTelemetryLabelsLocalization();
            _hasBadgeCache = false;
            _lastTooltipKey = null;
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

        private void RefreshTelemetryLabelsLocalization()
        {
            if (_telLabel[0] != null) _telLabel[0].text = LocOr7("hud.selection_stats_dmg", "DMG", "DANO", "DANO", "伤害", "DÉG.", "SCH.", "ضرر");
            if (_telLabel[1] != null) _telLabel[1].text = LocOr7("hud.selection_stats_arm", "ARM", "ARM.", "ARM.", "护甲", "ARM.", "RÜST.", "درع");
            if (_telLabel[2] != null) _telLabel[2].text = LocOr7("hud.selection_stats_rng", "RNG", "ALC.", "ALC.", "射程", "PORT.", "RW.", "مدى");
            if (_telLabel[3] != null) _telLabel[3].text = LocOr7("hud.selection_stats_spd", "SPD", "VEL.", "VEL.", "速度", "VIT.", "TEMPO", "سرعة");
        }

        // ── Atualizacoes de Estado ───────────────────────────────────────

        public void SetWaveStatus(bool active, int nextWaveNum, float secondsLeft, string laneLabel)
        {
            _hasWaveState = true;
            _lastWaveActive = active;
            _lastWaveNum = nextWaveNum;
            _lastWaveSec = secondsLeft;
            _lastWaveLane = laneLabel ?? "";

            bool showWave = SquadTopHudRules.ShowManualWaveBadge || SquadTopHudRules.ShouldShowWaveBadge(active, nextWaveNum, secondsLeft);
            if (showWave != _lastShowWaveBadge)
            {
                _lastShowWaveBadge = showWave;
                LayoutTopBarCompact();
            }

            if (!showWave || _waveBadge == null) return;
            int sec = Mathf.CeilToInt(Mathf.Max(0f, secondsLeft));
            _waveBadge.text = active
                ? $"#{nextWaveNum} \u00B7 {sec}s"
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

        private static Texture ResolveQueueItemIcon(string itemId, bool isUpgrade)
        {
            Texture tex = null;
            if (!string.IsNullOrEmpty(itemId))
            {
                if (isUpgrade)
                {
                    var upg = SquadCatalog.Upgrade(itemId);
                    if (upg != null && !string.IsNullOrEmpty(upg.IconKey))
                        tex = LoadCommandIconCached(upg.IconKey);
                }
                else
                {
                    var u = SquadCatalog.Unit(itemId);
                    if (u != null)
                    {
                        if (!string.IsNullOrEmpty(u.PortraitPath)) tex = LoadTextureCached(u.PortraitPath);
                        if (tex == null && !string.IsNullOrEmpty(u.IconKey)) tex = LoadCommandIconCached(u.IconKey);
                    }
                    if (tex == null)
                    {
                        var b = SquadCatalog.Building(itemId);
                        if (b != null)
                        {
                            if (!string.IsNullOrEmpty(b.ThumbnailPath)) tex = LoadTextureCached(b.ThumbnailPath);
                            if (tex == null && !string.IsNullOrEmpty(b.IconKey)) tex = LoadCommandIconCached(b.IconKey);
                        }
                    }
                }
            }
            return tex ?? LoadTextureCached(PcIconsRoot + (isUpgrade ? "icon_pc_upgrade" : "icon_pc_army"));
        }

        private void RefreshGlobalQueueLabels()
        {
            for (int i = 0; i < _globalQueueRows.Count && i < _globalQueueItems.Count; i++)
            {
                var item = _globalQueueItems[i];
                _globalQueueRows[i].Label.text = $"{ResolveLocalizedQueueItemName(item)} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)";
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
                var icon = ResolveQueueItemIcon(item.ItemId, item.IsUpgrade);
                row.Icon.texture = icon;
                row.Icon.enabled = icon != null;
                FitRawImageInBox(row.Icon, icon, 20f, 20f);
                row.Label.text = $"{ResolveLocalizedQueueItemName(item)} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)";
                row.Fill.fillAmount = Mathf.Clamp01(item.Progress01);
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

            if (selection != null && selection.Version != _lastCmdSelVersion)
            {
                _lastCmdSelVersion = selection.Version;
                _cmdPage = 0;
                _multiPage = 0;
                RenderCommandPage();
            }

            if (OnPauseToggled == null && sim.Paused != _isGamePaused)
                SetMatchClockControls(_currentGameSpeed, sim.Paused);

            if (SquadTopHudRules.ShowTacticalBar)
            {
                string relayWord = RelayWord();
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
                    string ownerLabel;
                    Color bg, txtCol, borderCol;
                    if (r.Contested)
                    {
                        ownerLabel = RelayOwnerContest();
                        bg = ObsidianAmber;
                        txtCol = GoldBorderBright;
                        borderCol = new Color(1f, 0.78f, 0.25f, 0.94f);
                    }
                    else if (r.Owner == human)
                    {
                        ownerLabel = "ANU";
                        bg = ObsidianActive;
                        txtCol = EmeraldActive;
                        borderCol = new Color(0.32f, 0.96f, 0.68f, 0.88f);
                    }
                    else if (r.Owner != SquadFaction.Neutral)
                    {
                        ownerLabel = RelayOwnerArchon();
                        bg = ObsidianDanger;
                        txtCol = CrimsonDanger;
                        borderCol = CrimsonDanger;
                    }
                    else
                    {
                        int pct = Mathf.RoundToInt(Mathf.Clamp01(r.CaptureProgress01) * 100f);
                        ownerLabel = pct > 0 ? $"{pct}%" : RelayOwnerNeutral();
                        bg = ObsidianDeep;
                        txtCol = GoldText;
                        borderCol = GoldBorder;
                    }
                    _relayBg[i].color = bg;
                    if (i < _relayOutline.Count && _relayOutline[i] != null)
                        _relayOutline[i].effectColor = borderCol;
                    _relayTxt[i].color = txtCol;
                    _relayTxt[i].text = $"{relayWord} {RelayShortName(i)}: {ownerLabel}";
                }

                if (_orbitalBg != null && _orbitalTxt != null)
                {
                    bool ready = sim.CanCallOrbitalStrike(human);
                    float rem = sim.GetOrbitalStrikeCooldownRemaining(human);
                    if (orbitalStrikeArmed)
                    {
                        _orbitalBg.color = ObsidianAmber;
                        if (_orbitalOutline != null) _orbitalOutline.effectColor = GoldBorderBright;
                        _orbitalTxt.color = GoldBorderBright;
                        _orbitalTxt.text = LocOr7("tactical.orbital_targeting", "[O] TARGETING", "[O] MIRA ATIVA", "[O] MIRA ATIVA", "[O] 瞄准中", "[O] CIBLAGE", "[O] ZIELEN", "[O] تصويب");
                    }
                    else if (ready)
                    {
                        _orbitalBg.color = ObsidianDeep;
                        if (_orbitalOutline != null) _orbitalOutline.effectColor = CyanTelemetry;
                        _orbitalTxt.color = CyanTelemetry;
                        string readyWord = LocOr7("tactical.orbital_ready", "READY", "PRONTO", "PRONTO", "就绪", "PRÊT", "BEREIT", "جاهز");
                        _orbitalTxt.text = $"[O] {readyWord}";
                    }
                    else
                    {
                        _orbitalBg.color = ObsidianDeep;
                        if (_orbitalOutline != null) _orbitalOutline.effectColor = GoldBorderDim;
                        _orbitalTxt.color = MutedSlate;
                        _orbitalTxt.text = $"[O] {Mathf.CeilToInt(rem)}s";
                    }
                }

                if (_attackMoveBg != null && _attackMoveTxt != null)
                {
                    _attackMoveBg.color = attackMoveActive ? ObsidianDanger : ObsidianDeep;
                    if (_attackMoveOutline != null)
                        _attackMoveOutline.effectColor = attackMoveActive ? CrimsonDanger : new Color(1f, 0.58f, 0.30f, 0.62f);
                    _attackMoveTxt.color = attackMoveActive ? new Color(1f, 0.90f, 0.62f) : new Color(1f, 0.76f, 0.48f);
                    _attackMoveTxt.text = AttackMoveBtnLabel(attackMoveActive);
                }

                if (selection != null)
                {
                    for (int gi = 0; gi < ControlGroupCount; gi++)
                    {
                        if (_groupBg[gi] == null || _groupTxt[gi] == null) continue;
                        int groupNum = gi < 9 ? gi + 1 : 0;
                        int cnt = selection.Group(groupNum).Count;
                        _groupBg[gi].color = cnt > 0 ? ObsidianAmber : ObsidianDeep;
                        if (_groupOutline[gi] != null)
                            _groupOutline[gi].effectColor = cnt > 0 ? GoldBorder : GoldBorderDim;
                        _groupTxt[gi].color = cnt > 0 ? GoldText : MutedSlate;
                        _groupTxt[gi].text = $"{groupNum}:{cnt}";
                    }
                }
            }
            else if (sim.Relays != null)
            {
                _lastVisibleRelayCount = sim.Relays.Count;
            }

            if (_underAttackChip != null && _underAttackTxt != null)
            {
                int recentAlerts = 0;
                if (sim.UnderAttackAlerts != null)
                {
                    for (int i = 0; i < sim.UnderAttackAlerts.Count; i++)
                        if (sim.Time - sim.UnderAttackAlerts[i].Time <= 35f) recentAlerts++;
                }
                _lastUnderAttackCount = recentAlerts;
                bool showUa = recentAlerts > 0 && !sim.IsOver;
                if (_underAttackChip.gameObject.activeSelf != showUa)
                    _underAttackChip.gameObject.SetActive(showUa);
                if (showUa)
                    _underAttackTxt.text = UnderAttackChipText(recentAlerts);
            }

            if (_hazardBanner != null && _hazardBannerTxt != null)
            {
                bool showHazard = sim.BiomeHazardTelegraphActive && sim.ActiveHazardKind != SquadBiomeHazardKind.None;
                bool wasHazard = _hazardBanner.gameObject.activeSelf;
                if (wasHazard != showHazard)
                {
                    _hazardBanner.gameObject.SetActive(showHazard);
                    PositionTopCenterStack();
                }
                if (showHazard)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                    bool isCryo = sim.ActiveHazardKind == SquadBiomeHazardKind.CryoStorm;
                    _hazardBannerBorder.color = isCryo
                        ? Color.Lerp(new Color(0.078f, 0.071f, 0.055f, 0.94f), new Color(0.110f, 0.094f, 0.071f, 0.96f), pulse)
                        : Color.Lerp(new Color(0.14f, 0.04f, 0.03f, 0.94f), new Color(0.26f, 0.07f, 0.03f, 0.96f), pulse);
                    if (_hazardBannerOutline != null)
                        _hazardBannerOutline.effectColor = isCryo ? CyanTelemetry : new Color(1f, 0.48f, 0.18f, 0.95f);
                    _hazardBannerTxt.color = isCryo ? new Color(0.78f, 0.96f, 1f) : GoldText;
                    string hazardPrefix = LocOr7(
                        "pc.hazard_banner_prefix",
                        "BIOME HAZARD",
                        "PERIGO DE BIOMA",
                        "PERIGO DE BIOMA",
                        "生态危机",
                        "DANGER BIOME",
                        "BIOM-GEFAHR",
                        "خطر حيوي");
                    string hazardBody = LocFormat7(
                        "hazard.banner_fmt",
                        "{0} in {1}s!",
                        "{0} em {1}s!",
                        "{0} em {1}s!",
                        "{0} 将在 {1}秒后袭来！",
                        "{0} dans {1}s !",
                        "{0} in {1}s!",
                        "{0} خلال {1}ث!",
                        HazardNameLoc(sim.ActiveHazardKind),
                        sim.BiomeHazardTelegraphRemaining.ToString("0.0"));
                    if (!string.IsNullOrEmpty(hazardBody) && hazardBody.StartsWith("["))
                    {
                        int closeIdx = hazardBody.IndexOf(']');
                        if (closeIdx > 0 && closeIdx < hazardBody.Length - 1)
                            hazardBody = hazardBody.Substring(closeIdx + 1).TrimStart();
                    }
                    _hazardBannerTxt.text = hazardPrefix + " \u00B7 " + hazardBody;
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
                rt.sizeDelta = new Vector2(9f, 9f);
                rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
                var img = go.GetComponent<Image>();
                img.sprite = WhiteSprite;
                img.raycastTarget = false;
                go.AddComponent<Outline>().effectColor = Color.black;
                _minimapRelayDots.Add(img);
            }
            var rect = MinimapRect.rect;
            for (int i = 0; i < _minimapRelayDots.Count; i++)
            {
                var dot = _minimapRelayDots[i];
                bool active = i < relays.Count;
                dot.gameObject.SetActive(active);
                if (!active) continue;
                var r = relays[i];
                dot.rectTransform.anchoredPosition = new Vector2(
                    Mathf.Clamp01(r.Pos.X / worldSize) * rect.width,
                    Mathf.Clamp01(r.Pos.Z / worldSize) * rect.height);
                if (r.Contested)
                    dot.color = Color.Lerp(GoldBorderBright, Color.white, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 9f));
                else if (r.Owner == human) dot.color = EmeraldActive;
                else if (r.Owner != SquadFaction.Neutral) dot.color = CrimsonDanger;
                else dot.color = GoldText;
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
                    return LocOr7("", "ANOMALY", "ANOMALIA", "ANOMALIA", "异常事件", "ANOMALIE", "ANOMALIE", "شذوذ");
            }
        }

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
                _supply.color = popFull ? CrimsonDanger : IvoryText;
            }
            bool showPopWarn = SquadTopHudRules.ShowPopCapWarnChip && popFull;
            if (_popCapWarnChip != null && _popCapWarnChip.gameObject.activeSelf != showPopWarn)
                _popCapWarnChip.gameObject.SetActive(showPopWarn);

            if (SquadTopHudRules.ShowUpkeepBadge && _upkeepTxt != null && _upkeepBg != null)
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
                    bandIdx = 0; iconName = "icon_pc_upkeep_none";
                    bgCol = ObsidianDeep; txtCol = EmeraldActive; borderCol = new Color(0.32f, 0.92f, 0.56f, 0.80f);
                }
                else if (upkeepMultiplier >= 0.65f)
                {
                    bandIdx = 1; iconName = "icon_pc_upkeep_low";
                    bgCol = ObsidianAmber; txtCol = GoldBorderBright; borderCol = GoldBorderBright;
                }
                else
                {
                    bandIdx = 2; iconName = "icon_pc_upkeep_high";
                    bgCol = ObsidianDanger; txtCol = CrimsonDanger; borderCol = CrimsonDanger;
                }
                _upkeepBg.color = bgCol;
                if (_upkeepOutline != null) _upkeepOutline.effectColor = borderCol;
                _upkeepTxt.color = txtCol;
                if (!string.IsNullOrWhiteSpace(upkeepBandLabel))
                    _upkeepTxt.text = $"{pct}% {upkeepBandLabel.Trim()}";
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

            if (SquadTopHudRules.ShowClockInTopBar && _clock != null)
            {
                int totalSec = Mathf.Max(0, Mathf.FloorToInt(seconds));
                _clock.text = $"{totalSec / 3600:00}:{(totalSec % 3600) / 60:00}:{totalSec % 60:00}";
            }

            bool showIdle = SquadTopHudRules.ShowZeroIdleWorkers || SquadTopHudRules.ShouldShowIdleWorkersChip(idleWorkers);
            if (showIdle != _lastShowIdleWorkersChip)
            {
                _lastShowIdleWorkersChip = showIdle;
                LayoutTopBarCompact();
            }
            if (showIdle)
            {
                if (_idleWorkers != null)
                {
                    _idleWorkers.text = idleWorkers.ToString();
                    _idleWorkers.color = idleWorkers > 0 ? GoldBorderBright : MutedSlate;
                }
                if (_idleBg != null) _idleBg.color = idleWorkers > 0 ? ObsidianAmber : ObsidianDeep;
                if (_idleOutline != null) _idleOutline.effectColor = idleWorkers > 0 ? GoldBorderBright : GoldBorderDim;
            }

            if (SquadTopHudRules.ShowSelectArmyButton)
            {
                if (_armyText != null) _armyText.text = ArmyCountText(armyCount);
                if (_armyBg != null) _armyBg.color = ObsidianDeep;
                if (_armyOutline != null) _armyOutline.effectColor = armyCount > 0 ? GoldBorder : GoldBorderDim;
            }
        }

        public void PushAlert(string text, Color? color = null)
        {
            int maxAlerts = Mathf.Min(_alertToasts.Count, SquadTopHudRules.MaxVisibleAlerts);
            if (string.IsNullOrEmpty(text) || maxAlerts <= 0) return;
            for (int i = _alertToasts.Count - 1; i >= maxAlerts; i--)
                if (_alertToasts[i] != null && _alertToasts[i].Go != null && _alertToasts[i].Go.activeSelf)
                    _alertToasts[i].Go.SetActive(false);
            for (int i = maxAlerts - 1; i > 0; i--)
            {
                var prev = _alertToasts[i - 1];
                var cur = _alertToasts[i];
                cur.RawText = prev.RawText;
                cur.AccentColor = prev.AccentColor;
                cur.SpawnTime = prev.SpawnTime;
                cur.Label.text = cur.RawText;
                cur.Label.color = IvoryText;
                cur.Stripe.color = cur.AccentColor;
                if (cur.Icon != null && prev.Icon != null)
                {
                    cur.Icon.texture = prev.Icon.texture;
                    cur.Icon.enabled = prev.Icon.enabled;
                    cur.Icon.color = prev.Icon.color;
                }
                bool active = !string.IsNullOrEmpty(cur.RawText);
                cur.Go.SetActive(active);
                if (active) cur.Group.alpha = prev.Group.alpha;
            }
            var first = _alertToasts[0];
            Color accent = color ?? GoldText;
            first.RawText = text;
            first.AccentColor = accent;
            first.SpawnTime = Time.unscaledTime;
            first.Label.text = text;
            first.Label.color = IvoryText;
            first.Stripe.color = accent;
            first.Group.alpha = 1f;
            if (first.Icon != null)
            {
                bool isDanger = accent.r > 0.85f && accent.g < 0.55f;
                var tex = LoadTextureCached(PcIconsRoot + (isDanger ? "icon_pc_warning" : "icon_pc_star"));
                first.Icon.texture = tex;
                first.Icon.enabled = tex != null;
                first.Icon.color = accent;
            }
            first.Go.SetActive(true);
            PositionTopCenterStack();
            if (IsEndScreenOpen && first.Rt != null)
                first.Rt.SetAsLastSibling();
        }

        public void SetCenterHint(string text)
        {
            bool hasText = !string.IsNullOrEmpty(text);
            if (_centerHint != null) _centerHint.text = text ?? "";
            if (_centerHintPill != null)
            {
                bool wasActive = _centerHintPill.gameObject.activeSelf;
                _centerHintPill.gameObject.SetActive(hasText);
                if (_centerHintGroup != null) _centerHintGroup.alpha = hasText ? 1f : 0f;
                _centerHintExpireAt = hasText ? Time.unscaledTime + SquadTopHudRules.CenterHintAutoFadeSeconds : 0f;
                if (wasActive != hasText)
                    PositionTopCenterStack();
            }
        }

        public void SetSelectionBox(bool on, Vector2 a, Vector2 b)
        {
            _selBox.gameObject.SetActive(on);
            if (!on) return;
            float k = Root.rect.width / Mathf.Max(1f, Screen.width);
            var min = Vector2.Min(a, b) * k;
            var max = Vector2.Max(a, b) * k;
            _selBox.anchoredPosition = min;
            _selBox.sizeDelta = max - min;
        }

        // ── Command Card 4x3 Paginado + Autocast + Cost Pill ─────────────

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
            bool paletteShown = UpdateBuildPalette(_commands);
            if (paletteShown)
            {
                if (_commandCard != null) _commandCard.gameObject.SetActive(false);
                if (_cmdPageBar != null) _cmdPageBar.gameObject.SetActive(false);
                return;
            }
            if (_commandCard != null) _commandCard.gameObject.SetActive(true);

            int totalPages = Mathf.Max(1, Mathf.CeilToInt(_commands.Count / 12f));
            _cmdPage = Mathf.Clamp(_cmdPage, 0, totalPages - 1);
            int start = _cmdPage * 12;

            if (_cmdPageBar != null)
            {
                bool showPaging = totalPages > 1;
                bool changedVis = _cmdPageBar.gameObject.activeSelf != showPaging;
                _cmdPageBar.gameObject.SetActive(showPaging);
                if (showPaging && _cmdPageTxt != null)
                    _cmdPageTxt.text = LocOr7(
                        "",
                        $"PAGE {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"PÁG. {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"PÁG. {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"第 {_cmdPage + 1}/{totalPages} 页 ({_commands.Count})",
                        $"PAGE {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"SEITE {_cmdPage + 1} / {totalPages} ({_commands.Count})",
                        $"صفحة {_cmdPage + 1} / {totalPages} ({_commands.Count})");
                if (changedVis && _lastLayoutH > 100f)
                {
                    float bottomY = _cmdPageBar.anchoredPosition.y;
                    _commandPageBarTop = showPaging ? (_lastLayoutH - (bottomY + CommandPageBarH)) : (_lastLayoutH - (_commandCard.anchoredPosition.y + _commandCard.sizeDelta.y));
                }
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
                FitRawImageInBox(_cmdIcon[i], icon, SquadHudLayoutMetrics.CommandSlotSize, SquadHudLayoutMetrics.CommandSlotSize);
                _cmdIcon[i].color = c.Enabled ? Color.white : new Color(0.36f, 0.36f, 0.38f);
                _cmdLabel[i].text = icon != null ? ShortLabel(c.Label, 14) : c.Label;
                _cmdLabel[i].color = c.Enabled ? IvoryText : MutedSlate;
                bool hasKey = !string.IsNullOrEmpty(c.Hotkey);
                if (_cmdKeyChip[i] != null) _cmdKeyChip[i].SetActive(hasKey);
                _cmdKey[i].text = c.Hotkey ?? "";

                if (c.Highlight)
                {
                    _cmdBg[i].color = ObsidianActive;
                    if (_cmdOutline[i] != null) _cmdOutline[i].effectColor = EmeraldActive;
                }
                else if (c.Enabled)
                {
                    _cmdBg[i].color = ObsidianSlot;
                    if (_cmdOutline[i] != null) _cmdOutline[i].effectColor = GoldBorder;
                }
                else
                {
                    _cmdBg[i].color = new Color(0.031f, 0.031f, 0.027f, 0.90f);
                    if (_cmdOutline[i] != null) _cmdOutline[i].effectColor = GoldBorderDim;
                }

                ApplyCommandCooldownVisual(i, c);

                bool showAuto = c.SupportsAutocast;
                if (_cmdAutocastRing[i] != null)
                    _cmdAutocastRing[i].SetActive(showAuto && c.AutocastEnabled);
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
                            : (c.AutocastEnabled ? EmeraldActive : MutedSlate);
                    }
                }

                if (_cmdCostPill[i] != null && _cmdCostTxt[i] != null)
                {
                    string pillText = FormatCompactCostPill(c.CostText, out bool isMana, out bool hasOrganic);
                    if (string.IsNullOrEmpty(pillText) && !string.IsNullOrEmpty(c.Tooltip))
                    {
                        int manaCost = TryExtractManaFromTooltip(c.Tooltip);
                        if (manaCost > 0) { pillText = manaCost + "MP"; isMana = true; }
                    }
                    bool showPill = !string.IsNullOrEmpty(pillText);
                    _cmdCostPill[i].SetActive(showPill);
                    if (showPill)
                    {
                        var prt = (RectTransform)_cmdCostPill[i].transform;
                        float pillW = Mathf.Clamp(pillText.Length * 5.8f + 9f, 24f, 70f);
                        prt.anchoredPosition = new Vector2(-2f, 20f);
                        prt.sizeDelta = new Vector2(pillW, 13f);
                        _cmdCostTxt[i].rectTransform.sizeDelta = new Vector2(pillW, 13f);
                        _cmdCostTxt[i].text = pillText;
                        Color accent = isMana ? CyanTelemetry : (hasOrganic ? EmeraldActive : GoldText);
                        _cmdCostTxt[i].color = c.Enabled ? accent : new Color(0.68f, 0.54f, 0.48f);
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

                if (up.Contains("MANA") || up.Contains("MP") || up.Contains("PM") || up.Contains("法力") || up.Contains("المانا")) { hasMana = true; manaVal = num; }
                else if (up.Contains("ORG") || up.Contains("MATÉRIA") || up.Contains("MATERIA") || up.Contains("BIOMASS") || up.Contains("BIO") || up.Contains("有机") || up.Contains("ORGANIQUE") || up.Contains("ORGANISCH") || up.Contains("عضوي")) { hasOrg = true; orgVal = num; }
                else if (up.Contains("SUP") || up.Contains("POP") || up.Contains("补给") || up.Contains("RAVIT") || up.Contains("VERS") || up.Contains("إمداد")) { hasSup = true; }
                else if (up.Contains("MET") || up.Contains("METAL") || up.Contains("METAIS") || up.Contains("金属") || up.Contains("MÉTAUX") || up.Contains("معادن")) { hasMet = true; metVal = num; }
                else if (up.Contains("MIN") || up.Contains("CRIST") || up.Contains("CRYST") || up.Contains("矿物") || up.Contains("MINÉR") || up.Contains("بلورات")) { hasMin = true; minVal = num; }
            }

            if (hasMana && !hasMin && !hasMet && !hasOrg)
            {
                if (manaVal <= 0) return "";
                isMana = true;
                return manaVal + "MP";
            }
            if (hasOrg && orgVal > 0) { hasOrganic = true; return (hasMin ? minVal : 0) + "/" + (hasMet ? metVal : 0) + "/" + orgVal; }
            if (hasMet && metVal > 0) return (hasMin ? minVal : 0) + "/" + metVal;
            if (hasMin && minVal > 0) return minVal.ToString();

            string fullUp = costText.Trim().ToUpperInvariant();
            bool anyManaWord = fullUp.Contains("MANA") || fullUp.Contains("MP") || fullUp.Contains("PM") || fullUp.Contains("法力") || fullUp.Contains("المانا");
            var nums = new List<string>(4);
            int curStart = -1;
            for (int i = 0; i <= costText.Length; i++)
            {
                bool digit = i < costText.Length && costText[i] >= '0' && costText[i] <= '9';
                if (digit && curStart < 0) curStart = i;
                else if (!digit && curStart >= 0) { nums.Add(costText.Substring(curStart, i - curStart)); curStart = -1; }
            }
            if (nums.Count == 0) return "";
            if (anyManaWord && nums.Count == 1) { isMana = true; return nums[0] + "MP"; }
            if (nums.Count >= 3 && !hasSup) { hasOrganic = true; return nums[0] + "/" + nums[1] + "/" + nums[2]; }
            if (nums.Count >= 2) return nums[0] + "/" + nums[1];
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
                else if (!digit && start >= 0) return int.TryParse(text.Substring(start, i - start), out value);
            }
            return false;
        }

        private static bool IsWordLetterOrUnderscore(char c) => char.IsLetter(c) || c == '_';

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
                    bool enforceBoundary = ti <= 2;
                    int searchFrom = 0;
                    while (searchFrom <= up.Length - tag.Length)
                    {
                        int idx = up.IndexOf(tag, searchFrom, StringComparison.Ordinal);
                        if (idx < 0) break;
                        searchFrom = idx + tag.Length;
                        if (enforceBoundary)
                        {
                            int after = idx + tag.Length;
                            if ((idx > 0 && IsWordLetterOrUnderscore(up[idx - 1])) || (after < up.Length && IsWordLetterOrUnderscore(up[after])))
                                continue;
                        }
                        int p = idx + tag.Length;
                        while (p < up.Length && (up[p] == ' ' || up[p] == ':' || up[p] == '=')) p++;
                        if (p < up.Length && up[p] >= '0' && up[p] <= '9')
                        {
                            int end = p;
                            while (end < up.Length && up[end] >= '0' && up[end] <= '9') end++;
                            if (int.TryParse(up.Substring(p, end - p), out int afterVal) && afterVal > 0 && afterVal <= 9999)
                                return afterVal;
                        }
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
            float rem = c.CooldownRemainingGetter != null ? Mathf.Max(0f, c.CooldownRemainingGetter()) : Mathf.Max(0f, c.CooldownRemaining);
            float fill = c.CooldownDuration > 0f ? Mathf.Clamp01(rem / c.CooldownDuration) : Mathf.Clamp01(c.Cooldown01);
            if (_cmdCd[slotIdx] != null) { _cmdCd[slotIdx].fillAmount = fill; _cmdCd[slotIdx].enabled = fill > 0.001f; }
            if (_cmdCdText[slotIdx] != null)
            {
                bool showNum = rem > 0.05f && fill > 0.001f;
                _cmdCdText[slotIdx].enabled = showNum;
                if (showNum) _cmdCdText[slotIdx].text = rem >= 10f ? $"{Mathf.CeilToInt(rem)}s" : $"{rem:0.0}s";
            }
        }

        private static string ShortLabel(string s, int maxLen = 22)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string clean = s.Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            if (clean.Length <= maxLen) return clean;
            string compact = clean.Replace(" de ", " ").Replace(" do ", " ").Replace(" da ", " ").Replace(" dos ", " ").Replace(" das ", " ").Replace(" the ", " ").Replace(" of ", " ");
            if (compact.Length <= maxLen) return compact;
            int cut = compact.LastIndexOf(' ', maxLen);
            if (cut >= Math.Min(6, maxLen)) return compact.Substring(0, cut).TrimEnd();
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

        // ── Hero Cards (F1..F5) ──────────────────────────────────────────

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
                if (c == null) { _heroIds[i] = 0; _heroTooltips[i] = null; continue; }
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
                    {
                        string lvBadge = LocOr7("hud.badge_lv_up", "LV+", "NV+", "NV+", "升+", "NIV+", "ST+", "م+");
                        string sklBadge = LocOr7("hud.badge_skl_up", "SKL+", "HAB+", "HAB+", "技+", "COMP+", "FÄH+", "مهارة+");
                        hc.badgeTxt.text = lvGlow ? lvBadge : (c.HasSkillUnlock ? sklBadge : $"G{c.EquippedGearCount}");
                    }
                }

                hc.portrait.texture = c.Portrait;
                hc.portrait.color = c.Portrait != null ? (c.Dead ? new Color(0.5f, 0.4f, 0.4f, 0.9f) : Color.white) : Color.black;
                hc.initials.text = c.Portrait != null ? "" : MakeInitials(c.Name);
                hc.name.text = $"F{i + 1} {c.Name}";
                // Badge termina em x=180 (-44), Level comeca em x=188 -> gap minimo de 8px!
                hc.name.rectTransform.sizeDelta = new Vector2(showBadge ? 78f : 128f, 19f);
                hc.level.text = c.Dead ? Mathf.CeilToInt(c.ReviveSeconds) + "s" : c.Level.ToString();
                hc.level.color = c.Dead ? CrimsonDanger : (lvGlow ? GoldBorderBright : IvoryText);
                hc.level.rectTransform.anchoredPosition = new Vector2(c.Dead ? 186f : 188f, -4f);
                hc.level.rectTransform.sizeDelta = new Vector2(c.Dead ? 34f : 30f, 19f);
                hc.level.gameObject.SetActive(true);
                hc.hp.fillAmount = c.Dead ? 0f : c.Hp01;
                hc.hp.color = Color.Lerp(CrimsonDanger, EmeraldActive, c.Hp01);
                hc.mp.fillAmount = c.Mp01;
                hc.xp.fillAmount = c.Xp01;
                hc.frame.color = c.Selected ? ObsidianActive : c.Dead ? ObsidianDanger : ObsidianSlot;
                if (hc.outline != null && !_heroCardGlowRequested[i])
                    hc.outline.effectColor = c.Selected ? EmeraldActive : (c.Dead ? CrimsonDanger : GoldBorder);

                string statusLine = c.Dead
                    ? $"Revive: {Mathf.CeilToInt(c.ReviveSeconds)}s"
                    : $"HP {Mathf.RoundToInt(c.Hp01 * 100f)}%  |  MP {Mathf.RoundToInt(c.Mp01 * 100f)}%  |  XP {Mathf.RoundToInt(c.Xp01 * 100f)}%";
                string extra = lvGlow ? "\n<color=#ffe08a>Level Up ready</color>" : (c.HasSkillUnlock ? "\n<color=#7ef2c8>Skill unlock ready</color>" : (c.EquippedGearCount > 0 ? $"\nGear: {c.EquippedGearCount}" : ""));
                _heroTooltips[i] = $"<b>[F{i + 1}] {c.Name} (Lv.{c.Level})</b>\n{statusLine}{extra}";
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

        // ── Selection Panel (Single / Telemetry / Queue / Multi) ─────────

        private static string CompactTwoLineStats(string raw, out bool truncated)
        {
            truncated = false;
            if (string.IsNullOrEmpty(raw)) return "";
            var parts = raw.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            var lines = new List<string>(2);
            for (int i = 0; i < parts.Length; i++)
            {
                string trimmed = parts[i].Trim();
                if (trimmed.Length == 0) continue;
                if (lines.Count < 2) lines.Add(trimmed);
                else { truncated = true; break; }
            }
            if (lines.Count == 0) return "";
            if (lines.Count == 1) return lines[0];
            return truncated ? lines[0] + "\n" + lines[1] + " [+]" : lines[0] + "\n" + lines[1];
        }

        public void SetSelectionTelemetry(int damage, float armor, float range, float speed, bool visible)
        {
            if (_telemetryGrid != null) _telemetryGrid.gameObject.SetActive(visible);
            if (_telemetryDivider != null) _telemetryDivider.gameObject.SetActive(visible);
            if (!visible) return;
            if (_telValue[0] != null) _telValue[0].text = damage > 0 ? damage.ToString() : "-";
            if (_telValue[1] != null) _telValue[1].text = armor.ToString("0.#");
            if (_telValue[2] != null) _telValue[2].text = range > 0.05f ? range.ToString("0.#") : "-";
            if (_telValue[3] != null) _telValue[3].text = speed > 0.05f ? speed.ToString("0.#") : "-";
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
            _singlePanel.gameObject.SetActive(true);
            _multiPanel.gameObject.SetActive(false);
            _selName.text = name;
            _portrait.texture = portrait;
            _portrait.color = portrait != null ? Color.white : Color.black;
            _portraitInitials.text = portrait != null ? "" : initials;
            _selHpText.text = hpText;
            _selHpFill.transform.parent.gameObject.SetActive(true);
            _selHpFill.fillAmount = hp01;
            _selHpFill.color = Color.Lerp(CrimsonDanger, EmeraldActive, hp01);
            _selMpFill.transform.parent.gameObject.SetActive(mp01 >= 0f); _selMpFill.fillAmount = Mathf.Max(0f, mp01);
            _selXpFill.transform.parent.gameObject.SetActive(xp01 >= 0f); _selXpFill.fillAmount = Mathf.Max(0f, xp01);

            _selStatsFullText = stats ?? "";
            _selStats.text = CompactTwoLineStats(_selStatsFullText, out _selStatsTruncated);

            // Auto-preenche grade de telemetria 2x2 e icones PNG da fila local a partir da entidade selecionada
            SquadEntity selEnt = null;
            if (_lastTacticalSim != null && _lastTacticalSel != null && _lastTacticalSel.Selected.Count == 1)
            {
                foreach (var sid in _lastTacticalSel.Selected)
                {
                    selEnt = _lastTacticalSim.GetAlive(sid);
                    break;
                }
            }
            if (selEnt != null && !selEnt.IsResource)
            {
                int dmg = _lastTacticalSim.EffectiveDamage(selEnt);
                float arm = _lastTacticalSim.EffectiveArmor(selEnt);
                float rng = _lastTacticalSim.AttackRangeOf(selEnt);
                float spd = selEnt.IsBuilding ? 0f : _lastTacticalSim.MoveSpeedOf(selEnt);
                SetSelectionTelemetry(dmg, arm, rng, spd, true);
            }
            else
            {
                SetSelectionTelemetry(0, 0f, 0f, 0f, false);
            }

            bool hasQueue = queue != null && queue.Count > 0;
            for (int i = 0; i < _queueSlots.Count; i++)
            {
                bool on = hasQueue && i < queue.Count;
                var slot = _queueSlots[i];
                slot.Btn.gameObject.SetActive(on);
                if (!on) { _queueTooltips[i] = null; continue; }
                string itemName = queue[i].label ?? "";
                int pct = Mathf.RoundToInt(Mathf.Clamp01(queue[i].progress) * 100f);
                slot.Label.text = $"{ShortLabel(itemName, 9)}\n{pct}%";
                slot.Fill.fillAmount = Mathf.Clamp01(queue[i].progress);
                _queueTooltips[i] = QueueCancelTooltipText(itemName, pct);

                Texture qTex = null;
                if (selEnt != null && selEnt.Production != null && i < selEnt.Production.Count)
                {
                    var prod = selEnt.Production[i];
                    qTex = ResolveQueueItemIcon(prod.Id, prod.IsUpgrade);
                }
                else
                {
                    qTex = LoadTextureCached(PcIconsRoot + "icon_pc_army");
                }
                slot.Icon.texture = qTex;
                slot.Icon.enabled = qTex != null;
                FitRawImageInBox(slot.Icon, qTex, 24f, 24f);
            }
        }

        public void SetSelectionBadges(SquadAltitudeLayer layer, SquadUnitTags tags, SquadAttackType atkType, SquadArmorType armType)
        {
            if (_selBadgeRow == null) return;
            if (layer == SquadAltitudeLayer.None) { ClearSelectionBadges(); return; }
            GameLanguage lang = ActiveLang;
            if (_hasBadgeCache && _lastBadgeLayer == layer && _lastBadgeTags == tags && _lastBadgeAtk == atkType && _lastBadgeArm == armType && _lastBadgeLang == lang)
                return;

            _hasBadgeCache = true;
            _lastBadgeLayer = layer;
            _lastBadgeTags = tags;
            _lastBadgeAtk = atkType;
            _lastBadgeArm = armType;
            _lastBadgeLang = lang;

            const float maxRowWidth = 378f;
            const float chipSpacing = 3f;
            float usedWidth = 0f;
            int poolUsed = 0;

            void EmitChip(string iconPath, string text, Color bg, Color fg)
            {
                var tex = LoadTextureCached(iconPath);
                float lblW = Mathf.Max(26f, text.Length * 6.4f + 8f);
                var chip = GetOrCreateBadgeChip(poolUsed);
                float chromeW = tex != null ? 21f : 8f;
                float chipW = Mathf.Min(maxRowWidth, Mathf.Ceil(lblW + chromeW));
                lblW = Mathf.Max(24f, chipW - chromeW);
                float gap = poolUsed > 0 ? chipSpacing : 0f;
                if (poolUsed > 0 && usedWidth + gap + chipW > maxRowWidth) return;

                poolUsed++;
                chip.Go.SetActive(true);
                chip.Bg.color = bg;
                chip.Outline.effectColor = new Color(fg.r, fg.g, fg.b, 0.68f);
                chip.Icon.gameObject.SetActive(tex != null);
                if (tex != null) chip.Icon.texture = tex;
                chip.Label.color = fg;
                chip.Label.text = text;
                chip.LabelRt.sizeDelta = new Vector2(lblW, 15f);
                chip.Rt.sizeDelta = new Vector2(chipW, 19f);
                usedWidth += gap + chipW;
            }

            if (layer == SquadAltitudeLayer.Cosmic)
                EmitChip(PcIconsRoot + "icon_pc_layer_cosmic", LocOr7("layer.cosmic", "COSMIC", "CÓSMICA", "CÓSMICA", "宇宙", "COSMIQUE", "KOSMISCH", "كوني"), ObsidianDeep, new Color(0.90f, 0.72f, 1f));
            else if (layer == SquadAltitudeLayer.Air)
                EmitChip(PcIconsRoot + "icon_pc_layer_air", LocOr7("layer.air", "AIR", "AÉREA", "AÉREA", "空中", "AIR", "LUFT", "جوي"), ObsidianDeep, CyanTelemetry);
            else
                EmitChip(PcIconsRoot + "icon_pc_layer_ground", LocOr7("layer.ground", "GROUND", "SOLO", "SOLO", "地面", "SOL", "BODEN", "أرضي"), ObsidianDeep, new Color(0.80f, 0.92f, 0.68f));

            if (atkType == SquadAttackType.Spell)
                EmitChip(PcIconsRoot + "icon_pc_atk_spell", LocOr7("atk.spell", "SPELL ATK", "ATQ MAGIA", "ATQ MAGIA", "法术攻击", "ATQ SORT", "ZAUBERANGR.", "هجوم سحري"), ObsidianDeep, new Color(0.82f, 0.68f, 1f));
            if (armType == SquadArmorType.Divine)
                EmitChip(PcIconsRoot + "icon_pc_arm_divine", LocOr7("arm.divine", "DIVINE ARM", "ARM DIVINA", "ARM DIVINA", "神圣护甲", "ARM. DIVINE", "GÖTTL. RÜST.", "درع إلهي"), ObsidianDeep, GoldText);

            int added = 0;
            void TryTag(SquadUnitTags flag, string iconName, string key, string en, string br, string pt, string ch, string fr, string al, string ar)
            {
                if (added >= 4 || (tags & flag) == 0) return;
                EmitChip(PcIconsRoot + iconName, LocOr7(key, en, br, pt, ch, fr, al, ar), ObsidianDeep, IvoryText);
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

                _badgePool.Add(new BadgeChipWidgets { Go = go, Rt = (RectTransform)go.transform, Bg = img, Outline = outline, Icon = ri, IconRt = irt, Label = t, LabelRt = lrt });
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
            _singlePanel.gameObject.SetActive(false);
            _multiPanel.gameObject.SetActive(true);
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
                card.portBackdrop.SetActive(hasPort);
                card.portrait.texture = port;
                card.portrait.enabled = hasPort;
                if (hasPort) FitRawImageInBox(card.portrait, port, 26f, 26f);
                if (hasPort)
                {
                    card.labelRt.anchoredPosition = new Vector2(34f, -3f);
                    card.labelRt.sizeDelta = new Vector2(51f, 28f);
                    card.label.alignment = TextAnchor.MiddleLeft;
                }
                else
                {
                    card.labelRt.anchoredPosition = new Vector2(4f, -3f);
                    card.labelRt.sizeDelta = new Vector2(80f, 28f);
                    card.label.alignment = TextAnchor.MiddleCenter;
                }
                card.label.text = ShortLabel(item.label, hasPort ? 12 : 16);
                card.hp.fillAmount = Mathf.Clamp01(item.hp01);
                card.hp.color = Color.Lerp(CrimsonDanger, EmeraldActive, item.hp01);

                bool hasMp = ent != null && ent.MaxMana > 0f;
                card.mp.transform.parent.gameObject.SetActive(hasMp);
                if (hasMp) card.mp.fillAmount = Mathf.Clamp01(ent.Mana / ent.MaxMana);

                card.bg.color = item.active ? ObsidianActive : ObsidianSlot;
                if (card.outline != null)
                    card.outline.effectColor = item.active ? EmeraldActive : GoldBorderDim;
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
            SetSelectionTelemetry(0, 0f, 0f, 0f, false);
            _lastSelectionMode = SelectionMode.None;
            _lastSingleKey = "";
            _lastMultiHash = 0;
            if (changed) { _cmdPage = 0; _multiPage = 0; RenderCommandPage(); }
            _showingNothing = true;
            _selHpFill.transform.parent.gameObject.SetActive(false);
        }

        // ── Barras de vida flutuantes ────────────────────────────────────

        public void BeginBars() { _barsUsed = 0; }

        public void DrawBar(Vector2 screen, float width, float hp01, Color color)
        {
            if (_barsUsed >= _barPool.Count)
            {
                var bg = new GameObject("Bar", typeof(RectTransform), typeof(Image));
                bg.transform.SetParent(_barsRoot, false);
                var rt = (RectTransform)bg.transform; rt.anchorMin = rt.anchorMax = Vector2.zero; rt.pivot = new Vector2(0.5f, 0.5f);
                var bgi = bg.GetComponent<Image>(); bgi.color = new Color(0f, 0f, 0f, 0.78f); bgi.raycastTarget = false; bgi.sprite = WhiteSprite;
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
            b.rt.sizeDelta = new Vector2(width, 9f);
            b.fill.fillAmount = hp01;
            b.fill.color = color;
        }

        public void EndBars()
        {
            for (int i = _barsUsed; i < _barPool.Count; i++)
                if (_barPool[i].rt.gameObject.activeSelf) _barPool[i].rt.gameObject.SetActive(false);
        }

        // ── Modais AAA (Scrim + Close X + Settings Slot + KPIs) ──────────

        private static bool ContainsAnyIgnoreCase(string source, string[] terms)
        {
            if (string.IsNullOrEmpty(source) || terms == null) return false;
            for (int i = 0; i < terms.Length; i++)
                if (!string.IsNullOrEmpty(terms[i]) && source.IndexOf(terms[i], StringComparison.OrdinalIgnoreCase) >= 0)
                    return true;
            return false;
        }

        private static bool IsWordChar(char c) => char.IsLetterOrDigit(c) || c == '_';

        private static bool ContainsWholeWordIgnoreCase(string source, string word)
        {
            if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(word)) return false;
            int idx = 0;
            while ((idx = source.IndexOf(word, idx, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                bool startOk = idx == 0 || !IsWordChar(source[idx - 1]);
                int end = idx + word.Length;
                bool endOk = end >= source.Length || !IsWordChar(source[end]);
                if (startOk && endOk) return true;
                idx = end;
            }
            return false;
        }

        private static bool ContainsDrawKeyword(string source)
        {
            if (string.IsNullOrEmpty(source)) return false;
            for (int i = 0; i < DrawKeywords.Length; i++)
            {
                string term = DrawKeywords[i];
                if (string.IsNullOrEmpty(term)) continue;
                if (string.Equals(term, "DRAW", StringComparison.OrdinalIgnoreCase))
                {
                    if (ContainsWholeWordIgnoreCase(source, term))
                        return true;
                }
                else if (source.IndexOf(term, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return true;
                }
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
                if (ContainsWholeWordIgnoreCase(ov, "draw") || ov.IndexOf("empate", StringComparison.OrdinalIgnoreCase) >= 0) return;
                if (ov.IndexOf("defeat", StringComparison.OrdinalIgnoreCase) >= 0 || ov.IndexOf("loss", StringComparison.OrdinalIgnoreCase) >= 0) { isDefeat = true; return; }
                if (ov.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0 || ov.IndexOf("win", StringComparison.OrdinalIgnoreCase) >= 0) { isVictory = true; return; }
                return;
            }
            if (string.IsNullOrEmpty(title)) return;
            if (ContainsDrawKeyword(title)) return;
            if (ContainsAnyIgnoreCase(title, DefeatKeywords)) { isDefeat = true; return; }
            if (ContainsAnyIgnoreCase(title, VictoryKeywords)) { isVictory = true; return; }
            for (int i = 0; i < AllLanguages.Length; i++)
            {
                string defWord = ConquestLocalization.Get(AllLanguages[i], "modal.defeat");
                if (!string.IsNullOrEmpty(defWord) && title.IndexOf(defWord, StringComparison.OrdinalIgnoreCase) >= 0) { isDefeat = true; return; }
                string vicWord = ConquestLocalization.Get(AllLanguages[i], "modal.victory");
                if (!string.IsNullOrEmpty(vicWord) && title.IndexOf(vicWord, StringComparison.OrdinalIgnoreCase) >= 0) { isVictory = true; return; }
            }
        }

        public void SetModalBackdropDismissEnabled(bool enabled)
        {
            _modalAllowBackdropClose = enabled;
            if (_modalCloseBtn != null) _modalCloseBtn.gameObject.SetActive(enabled);
        }

        private void HandleBackdropClick()
        {
            if (!_modalAllowBackdropClose || !ClassicModalOpen) return;
            HideModal();
            OnModalClosedByUser?.Invoke();
        }

        private void HandleCloseButtonClick()
        {
            if (!ClassicModalOpen) return;
            HideModal();
            OnModalClosedByUser?.Invoke();
        }

        private bool HasActiveSettingsChild()
        {
            if (ModalSettingsContainer == null || ModalSettingsContainer.childCount == 0) return false;
            for (int i = 0; i < ModalSettingsContainer.childCount; i++)
                if (ModalSettingsContainer.GetChild(i).gameObject.activeSelf)
                    return true;
            return false;
        }

        private void SyncModalSettingsLayout()
        {
            if (_modal == null || _modalBodyScrollRt == null) return;
            bool hasSettings = HasActiveSettingsChild();
            _lastModalHasSettings = hasSettings;
            if (ModalSettingsContainer != null && ModalSettingsContainer.gameObject.activeSelf != hasSettings)
                ModalSettingsContainer.gameObject.SetActive(hasSettings);

            bool hasKpis = _modalKpiStrip != null && _modalKpiStrip.gameObject.activeSelf;
            bool hasReward = _modalRewardStrip != null && _modalRewardStrip.gameObject.activeSelf;
            float topOff = hasKpis ? -164f : -92f;
            float botOff = hasSettings ? 340f : (hasReward ? 140f : 96f);
            _modalBodyScrollRt.offsetMin = new Vector2(48f, botOff);
            _modalBodyScrollRt.offsetMax = new Vector2(-48f, topOff);
        }

        public void ShowModal(string title, string body, params (string label, Action onClick)[] buttons)
        {
            DetectModalTheme(title, null, out bool isVictory, out bool isDefeat);
            ShowModalThemed(title, body, isVictory ? BgVictoryPath : isDefeat ? BgDefeatPath : BgWarRoomPath, isDefeat ? FrameArchonPath : FrameAnuPath, buttons);
        }

        public void ShowModal(string title, string body, bool isDefeat, params (string label, Action onClick)[] buttons)
            => ShowModal(title, body, isDefeat ? "defeat" : null, buttons);

        public void ShowModal(string title, string body, string themeOverride, params (string label, Action onClick)[] buttons)
        {
            DetectModalTheme(title, themeOverride, out bool isVictory, out bool isDefeat);
            ShowModalThemed(title, body, isVictory ? BgVictoryPath : isDefeat ? BgDefeatPath : BgWarRoomPath, isDefeat ? FrameArchonPath : FrameAnuPath, buttons);
        }

        public void ShowModalThemed(string title, string body, string bgResourcePath, string frameResourcePath, params (string label, Action onClick)[] buttons)
        {
            if (_musicPopup != null && _musicPopup.gameObject.activeSelf)
                _musicPopup.gameObject.SetActive(false);
            HideTooltip();

            bool isDraw = !string.IsNullOrEmpty(title) && ContainsDrawKeyword(title);
            bool isVictory = !isDraw && !string.IsNullOrEmpty(bgResourcePath) && bgResourcePath.IndexOf("victory", StringComparison.OrdinalIgnoreCase) >= 0;
            bool isDefeat = !isDraw && ((!string.IsNullOrEmpty(bgResourcePath) && bgResourcePath.IndexOf("defeat", StringComparison.OrdinalIgnoreCase) >= 0)
                         || (!string.IsNullOrEmpty(frameResourcePath) && frameResourcePath.IndexOf("archon", StringComparison.OrdinalIgnoreCase) >= 0));
            if (isDraw)
            {
                bgResourcePath = BgWarRoomPath;
                frameResourcePath = FrameAnuPath;
            }

            if (_modalScrim != null)
            {
                _modalScrim.gameObject.SetActive(true);
                _modalScrim.SetAsLastSibling();
            }
            _modal.gameObject.SetActive(true);
            _modal.SetAsLastSibling();
            _modalTitle.text = title ?? "";
            _modalTitle.color = isDefeat ? CrimsonDanger : GoldText;
            if (_modalTitleDivider != null) _modalTitleDivider.color = isDefeat ? CrimsonDanger : GoldBorder;

            // Safe modals (Pause/Settings) permitem clique no scrim/X para fechar; Vitoria/Derrota/Empate exigem CTA explicito
            bool allowDismiss = !isVictory && !isDefeat && !isDraw;
            SetModalBackdropDismissEnabled(allowDismiss);

            if (Root != null && Root.rect.width > 100f && Root.rect.height > 100f)
                _modal.sizeDelta = new Vector2(Mathf.Min(880f, Root.rect.width - 40f), Mathf.Min(560f, Root.rect.height - 40f));

            string displayBody = body ?? "";
            if (isVictory || isDefeat || isDraw)
                displayBody = PopulateOutcomeKpisAndReward(displayBody, isDefeat);
            else
            {
                if (_modalKpiStrip != null) _modalKpiStrip.gameObject.SetActive(false);
                if (_modalRewardStrip != null) _modalRewardStrip.gameObject.SetActive(false);
            }
            _modalBody.text = displayBody;
            SyncModalSettingsLayout();

            if (_modalBodyScroll != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(_modalBody.rectTransform);
                _modalBodyScroll.verticalNormalizedPosition = 1f;
            }

            if (_modalBgArt != null)
            {
                var bgTex = LoadTextureCached(bgResourcePath) ?? LoadTextureCached(BgWarRoomPath);
                _modalBgArt.texture = bgTex;
                _modalBgArt.enabled = bgTex != null;
                _modalBgArt.color = bgTex != null ? new Color(1f, 1f, 1f, isVictory || isDefeat || isDraw ? 0.34f : 0.22f) : Color.clear;
            }
            if (_modalFrameOverlay != null)
            {
                Vector4 border = isDefeat ? ModalArchonBorder : ModalAnuBorder;
                var sprite = LoadSlicedFrameSprite(frameResourcePath, border);
                if (sprite == null)
                {
                    border = ModalAnuBorder;
                    sprite = LoadSlicedFrameSprite(FrameAnuPath, border);
                }
                _currentModalFrameBorder = border;
                _modalFrameOverlay.sprite = sprite;
                _modalFrameOverlay.pixelsPerUnitMultiplier = ComputePpum(border, 68f, _modal.sizeDelta.x, _modal.sizeDelta.y);
                _modalFrameOverlay.enabled = sprite != null;
            }

            for (int i = _modalButtons.childCount - 1; i >= 0; i--) Destroy(_modalButtons.GetChild(i).gameObject);
            if (buttons == null || buttons.Length == 0) return;

            float modalW = Mathf.Max(360f, _modal.sizeDelta.x);
            float gap = 16f;
            float maxTotal = modalW - 48f;
            float desiredW = buttons.Length >= 4 ? 196f : 246f;
            float w = Mathf.Max(90f, Mathf.Min(desiredW, (maxTotal - gap * (buttons.Length - 1)) / buttons.Length));
            float total = buttons.Length * w + (buttons.Length - 1) * gap;
            float centerX = modalW * 0.5f;
            for (int i = 0; i < buttons.Length; i++)
            {
                var act = buttons[i].onClick;
                string btnLabel = buttons[i].label ?? "";
                var b = MakeButton(_modalButtons, "Btn" + i, new Vector2(centerX - total * 0.5f + i * (w + gap), -8f), new Vector2(w, 52f), () => act?.Invoke());
                bool isDangerBtn = IsDangerButtonLabel(btnLabel);
                ApplyGoldButtonFrame(b, w, 52f, crimson: isDangerBtn);
                string btnIcon = PickModalButtonIcon(btnLabel);
                var iconRi = AddHudIcon((RectTransform)b.transform, "Icon", btnIcon, new Vector2(12f, -16f), 20f, preserveAspect: true);
                bool hasIcon = iconRi != null && iconRi.enabled;
                var lbl = Label((RectTransform)b.transform, "Txt", btnLabel, 14, TextAnchor.MiddleCenter,
                    new Vector2(hasIcon ? 34f : 6f, 0f), new Vector2(w - (hasIcon ? 42f : 12f), 52f),
                    isDangerBtn ? IvoryText : GoldText, useTitleFont: true);
                SetBestFit(lbl, 10, 14);
                AddHoverEffect(b.gameObject, b.GetComponent<Outline>(), isDangerBtn ? CrimsonDanger : GoldBorderBright, 1.04f);
            }
        }

        private string PopulateOutcomeKpisAndReward(string rawBody, bool isDefeat)
        {
            if (_modalKpiStrip == null) return rawBody;
            for (int i = _modalKpiStrip.childCount - 1; i >= 0; i--) Destroy(_modalKpiStrip.GetChild(i).gameObject);

            var lines = (rawBody ?? "").Replace("\r\n", "\n").Split('\n');
            var kpis = new List<(string label, string val)>(3);
            var rewardLines = new List<string>(2);
            var keepLines = new List<string>(lines.Length);

            for (int i = 0; i < lines.Length; i++)
            {
                string ln = lines[i].Trim();
                if (ln.Length == 0) { keepLines.Add(""); continue; }
                string up = ln.ToUpperInvariant();
                if ((up.Contains("SOB") || up.Contains("SOBERAN") || up.Contains("SOVEREIGN") || up.Contains("REWARD") || up.Contains("RECOMPENSA")) && rewardLines.Count < 2)
                {
                    rewardLines.Add(ln);
                    continue;
                }
                int colon = ln.IndexOf(':');
                if (kpis.Count < 3 && colon > 1 && colon < 28 && colon < ln.Length - 1)
                {
                    string k = ln.Substring(0, colon).Trim();
                    string v = ln.Substring(colon + 1).Trim();
                    if (v.Length <= 24)
                    {
                        kpis.Add((k, v));
                        continue;
                    }
                }
                keepLines.Add(lines[i]);
            }

            bool showKpis = kpis.Count > 0;
            _modalKpiStrip.gameObject.SetActive(showKpis);
            if (showKpis)
            {
                float stripW = Mathf.Max(300f, _modal.sizeDelta.x - 96f);
                float gap = 12f;
                float cardW = (stripW - gap * (kpis.Count - 1)) / kpis.Count;
                for (int i = 0; i < kpis.Count; i++)
                {
                    var card = Panel("Kpi" + i, _modalKpiStrip, new Vector2(0f, 1f), new Vector2(0f, 1f),
                        new Vector2(i * (cardW + gap), 0f), new Vector2(cardW, 62f), new Vector2(0f, 1f));
                    card.GetComponent<Image>().color = ObsidianDeep;
                    card.gameObject.AddComponent<Outline>().effectColor = isDefeat ? CrimsonDanger : GoldBorder;
                    var kl = Label(card, "Lbl", kpis[i].label.ToUpperInvariant(), 10, TextAnchor.MiddleCenter, new Vector2(6f, -8f), new Vector2(cardW - 12f, 16f), MutedSlate);
                    kl.fontStyle = FontStyle.Bold;
                    SetBestFit(kl, 10, 11);
                    var kv = Label(card, "Val", kpis[i].val, 18, TextAnchor.MiddleCenter, new Vector2(6f, -26f), new Vector2(cardW - 12f, 30f), isDefeat ? IvoryText : GoldBorderBright, useTitleFont: true);
                    SetBestFit(kv, 11, 18);
                }
            }

            bool showReward = rewardLines.Count > 0 && _modalRewardStrip != null && _modalRewardTxt != null;
            if (_modalRewardStrip != null) _modalRewardStrip.gameObject.SetActive(showReward);
            if (showReward)
                _modalRewardTxt.text = string.Join("   |   ", rewardLines);

            return string.Join("\n", keepLines).Trim();
        }

        private static bool IsDangerButtonLabel(string label)
        {
            string up = (label ?? "").ToUpperInvariant();
            if (up.Contains("VOLTAR") || up.Contains("RETURN") || up.Contains("MAPA") || up.Contains("STAR MAP"))
                return false;
            return up.Contains("SAIR") || up.Contains("EXIT") || up.Contains("SURRENDER") || up.Contains("RENDER")
                || up.Contains("ABANDON") || up.Contains("DESIST") || up.Contains("AUFGEB")
                || up.Contains("投降") || up.Contains("退出") || up.Contains("放弃") || up.Contains("استسلام") || up.Contains("خروج");
        }

        private static bool ContainsWholeWord(string upperText, string word)
        {
            if (string.IsNullOrEmpty(upperText) || string.IsNullOrEmpty(word)) return false;
            int idx = 0;
            while ((idx = upperText.IndexOf(word, idx, StringComparison.Ordinal)) >= 0)
            {
                bool leftOk = idx == 0 || !char.IsLetterOrDigit(upperText[idx - 1]);
                int end = idx + word.Length;
                bool rightOk = end >= upperText.Length || !char.IsLetterOrDigit(upperText[end]);
                if (leftOk && rightOk) return true;
                idx = end;
            }
            return false;
        }

        private static string PickModalButtonIcon(string label)
        {
            string up = (label ?? "").ToUpperInvariant();
            if (up.Contains("SAIR") || up.Contains("FECHAR") || up.Contains("CANCEL") || up.Contains("CLOSE") || up.Contains("EXIT")
                || up.Contains("RENDER") || up.Contains("SURRENDER") || up.Contains("ABANDON") || up.Contains("AUFGEB") || up.Contains("SCHLIESS") || up.Contains("FERMER") || up.Contains("关闭") || up.Contains("取消") || up.Contains("إغلاق") || up.Contains("إلغاء"))
                return IconCloseXPath;
            if (up.Contains("ARCONDE") || up.Contains("ARCHON") || up.Contains("执政官") || up.Contains("الأركون"))
                return PcIconsRoot + "icon_pc_archon_gate";
            if (up.Contains("CONFIG") || up.Contains("SETTING") || up.Contains("OPÇ") || up.Contains("AJUST") || up.Contains("设置") || up.Contains("EINSTELL") || up.Contains("إعداد"))
                return IconSettingsPath;
            if (up.Contains("CONTINU") || up.Contains("CONFIR") || up.Contains("RETOM") || ContainsWholeWord(up, "OK") || up.Contains("RESUME") || ContainsWholeWord(up, "YES")
                || up.Contains("RETRY") || up.Contains("REMATCH") || up.Contains("REVANCH") || up.Contains("DESFORRA") || up.Contains("继续") || up.Contains("确认") || up.Contains("重试") || up.Contains("متابعة") || up.Contains("تأكيد"))
                return PcIconsRoot + "icon_pc_check";
            return PcIconsRoot + "icon_pc_star";
        }

        public void HideModal()
        {
            if (_modal != null) _modal.gameObject.SetActive(false);
            if (_modalScrim != null) _modalScrim.gameObject.SetActive(false);
        }

        public void ShowConquestOutcomeScreen(SquadOutcomeScreenViewModel vm)
        {
            HideModal();
            HideTooltip();
            if (_musicPopup != null && _musicPopup.gameObject.activeSelf)
                _musicPopup.gameObject.SetActive(false);
            if (_endScreen != null)
            {
                _endScreen.transform.SetAsLastSibling();
                _endScreen.Show(vm);
            }
        }

        public void HideEndScreen() => _endScreen?.Hide();

        public void UnlockEndScreenActions() => _endScreen?.UnlockActions();

        // ── Integracao TerraNova Overlay & Telemetria ────────────────────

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
            if (needOverlay) _cachedTnOverlay = tnTransform.GetComponent<TerraNovaRtsHudOverlay>();
            if (_cachedTnDockRt == null || !_cachedTnDockRt) _cachedTnDockRt = tnTransform.Find("TerraNovaRtsDock") as RectTransform;
            if (_cachedTnBuildStripRt == null || !_cachedTnBuildStripRt) _cachedTnBuildStripRt = tnTransform.Find("TerraNovaBuildStrip") as RectTransform;
            if (needTut) _cachedTnTutorialCardRt = tnTransform.Find("TerraNovaTutorialCard") as RectTransform;
        }

        private void RefreshEconomyTelemetry()
        {
            if (_lastTacticalSim == null) return;
            var econ = SquadTechTreeAndCounterRules.ComputeEconomy(_lastTacticalSim, _lastTacticalHuman);
            if (econ == null) return;
            _lastEconSnap = econ;
            if (SquadTopHudRules.ShowSubRatesInTopBar)
            {
                if (_mineralsRate != null) _mineralsRate.text = $"+{econ.MineralsPerMin}/m";
                if (_metalsRate != null) _metalsRate.text = $"+{econ.MetalsPerMin}/m";
                if (_organicRate != null)
                    _organicRate.text = econ.ActiveOrganicMiners > 0 ? $"+{econ.OrganicPerMin}/m ({econ.ActiveOrganicMiners})" : $"+{econ.OrganicPerMin}/m";
            }
            if (SquadTopHudRules.ShowUpkeepBadge && _hasResourcesState && _upkeepTxt != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(econ.UpkeepMultiplier) * 100f);
                bool keepCallerLabel = !string.IsNullOrWhiteSpace(_lastUpkeepBandLabel) && econ.SupplyUsed == _lastSupplyUsed;
                if (keepCallerLabel) _upkeepTxt.text = $"{pct}% {_lastUpkeepBandLabel.Trim()}";
                else
                {
                    string rangeLbl = econ.UpkeepEnabled ? $" ({econ.UpkeepBandLabel})" : "";
                    _upkeepTxt.text = $"{pct}% {UpkeepBandLoc(econ.UpkeepBandIndex)}{rangeLbl}";
                }
            }
        }

        public bool IsPointerOverHud(Vector2 screen)
        {
            if (IsEndScreenOpen) return true;
            if (IsPointerOverBuildPalette(screen)) return true;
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

        // ── Update Loop ──────────────────────────────────────────────────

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

            if (ClassicModalOpen && HasActiveSettingsChild() != _lastModalHasSettings)
                SyncModalSettingsLayout();

            EnsureTerraNovaOverlayCache(dt);
            bool curTutActive = _cachedTnTutorialCardRt != null && _cachedTnTutorialCardRt.gameObject.activeInHierarchy;
            if (curTutActive != _lastCompactTutActive && _lastLayoutW > 100f)
            {
                _lastCompactTutActive = curTutActive;
                ApplyResponsiveLayout(_lastLayoutW, _lastLayoutH);
            }

            if (OnSpeedChanged == null && SquadBattleController.Active != null && SquadBattleController.Active.Session != null)
            {
                float ts = SquadBattleController.Active.Session.TimeScale;
                if (Mathf.Abs(ts - _currentGameSpeed) > 0.01f)
                    SetMatchClockControls(ts, _isGamePaused);
            }

            _economyRefreshTimer -= dt;
            if (_economyRefreshTimer <= 0f)
            {
                _economyRefreshTimer = 0.5f;
                RefreshEconomyTelemetry();
            }

            // Auto-fade do CenterHintPill
            if (_centerHintPill != null && _centerHintPill.gameObject.activeSelf)
            {
                float remaining = _centerHintExpireAt - now;
                if (remaining <= 0f)
                {
                    _centerHintPill.gameObject.SetActive(false);
                    if (_centerHint != null) _centerHint.text = "";
                    if (_centerHintGroup != null) _centerHintGroup.alpha = 0f;
                    PositionTopCenterStack();
                }
                else if (_centerHintGroup != null)
                {
                    _centerHintGroup.alpha = remaining < 0.45f ? Mathf.Clamp01(remaining / 0.45f) : 1f;
                }
            }

            // Pulso em chips de aviso e herois com level-up
            float pulse = 0.5f + 0.5f * Mathf.Sin(now * 6.8f);
            if (SquadTopHudRules.ShowPopCapWarnChip && _popCapWarnChip != null && _popCapWarnChip.gameObject.activeSelf && _popCapWarnOutline != null)
            {
                _popCapWarnOutline.effectColor = Color.Lerp(new Color(0.95f, 0.44f, 0.16f, 0.72f), GoldBorderBright, pulse);
                if (_popCapWarnBg != null) _popCapWarnBg.color = Color.Lerp(ObsidianFill, ObsidianAmber, pulse * 0.65f);
            }
            if (_underAttackChip != null && _underAttackChip.gameObject.activeSelf && _underAttackOutline != null)
            {
                _underAttackOutline.effectColor = Color.Lerp(new Color(0.85f, 0.18f, 0.24f, 0.75f), CrimsonDanger, pulse);
                if (_underAttackBg != null) _underAttackBg.color = Color.Lerp(ObsidianFill, ObsidianDanger, pulse * 0.75f);
            }
            for (int hi = 0; hi < _heroCards.Count; hi++)
            {
                if (!_heroCardGlowRequested[hi]) continue;
                var hc = _heroCards[hi];
                if (hc.btn == null || !hc.btn.gameObject.activeSelf || hc.outline == null) continue;
                hc.outline.effectColor = Color.Lerp(GoldBorder, GoldBorderBright, pulse);
            }

            // Fade dos toast pills ativos (limitados a SquadTopHudRules.MaxVisibleAlerts)
            int maxAlerts = Mathf.Min(_alertToasts.Count, SquadTopHudRules.MaxVisibleAlerts);
            for (int i = 0; i < _alertToasts.Count; i++)
            {
                var toast = _alertToasts[i];
                if (toast == null || !toast.Go.activeSelf) continue;
                if (i >= maxAlerts)
                {
                    toast.Go.SetActive(false);
                    continue;
                }
                float age = now - toast.SpawnTime;
                float a = Mathf.Clamp01(1f - (age - 4f) / 1.5f);
                if (a <= 0.005f) toast.Go.SetActive(false);
                else toast.Group.alpha = a;
            }

            // Sweep radial e contagem de recarga suaves
            int start = _cmdPage * 12;
            for (int i = 0; i < 12; i++)
            {
                int cmdIdx = start + i;
                if (cmdIdx >= _commands.Count) { ApplyCommandCooldownVisual(i, null); continue; }
                var c = _commands[cmdIdx];
                if (c != null && _cmdBtn[i].gameObject.activeInHierarchy)
                    ApplyCommandCooldownVisual(i, c);
            }

            UpdateTooltip();
        }

        // ── Tooltip rico ancorado perto do cursor/elemento ───────────────

        private void HideTooltip()
        {
            if (_tooltip != null && _tooltip.gameObject.activeSelf)
                _tooltip.gameObject.SetActive(false);
            _lastTooltipKey = null;
        }

        partial void CollectBuildPaletteTooltip(Vector2 screenPos, ref string tip, ref Texture tipIcon, ref RectTransform anchorRt);

        private void UpdateTooltip()
        {
            if (ModalOpen || IsEndScreenOpen)
            {
                HideTooltip();
                return;
            }
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null)
            {
                HideTooltip();
                return;
            }

            var mp = mouse.position.ReadValue();
            string tip = null;
            Texture tipIcon = null;
            RectTransform anchorRt = null;

            // 1. Command Card
            int start = _cmdPage * 12;
            for (int i = 0; i < 12; i++)
            {
                int cmdIdx = start + i;
                if (cmdIdx >= _commands.Count) break;
                if (_commands[cmdIdx] == null || !_cmdBtn[i].gameObject.activeInHierarchy) continue;
                var rt = (RectTransform)_cmdBtn[i].transform;
                if (RectTransformUtility.RectangleContainsScreenPoint(rt, mp, null))
                {
                    var c = _commands[cmdIdx];
                    string autoHint = "";
                    if (c.SupportsAutocast)
                    {
                        string autoTxt = c.AutocastEnabled
                            ? LocOr7("cmd.autocast_on", "Autocast: ON", "Auto-Conjurar: ATIVO", "Auto-Conjurar: ATIVO", "自动施法：开", "Lancement auto : ACTIVÉ", "Auto-Wirken: EIN", "إلقاء تلقائي: تشغيل")
                            : LocOr7("cmd.autocast_off", "Autocast: OFF", "Auto-Conjurar: DESATIVADO", "Auto-Conjurar: DESATIVADO", "自动施法：关", "Lancement auto : DÉSACTIVÉ", "Auto-Wirken: AUS", "إلقاء تلقائي: إيقاف");
                        string toggleHint = LocOr7("cmd.autocast_toggle_hint", "Right-click to toggle", "Clique dir. alterna", "Clique dir. alterna", "右键切换", "Clic droit pour basculer", "Rechtsklick zum Umschalten", "نقرة يمين للتبديل");
                        autoHint = $"\n<color={(c.AutocastEnabled ? "#7ef2b8" : "#9aa4b2")}>{autoTxt} ({toggleHint})</color>";
                    }
                    tip = "<b>" + c.Label + "</b>" + (string.IsNullOrEmpty(c.Hotkey) ? "" : " [" + c.Hotkey + "]")
                        + (string.IsNullOrEmpty(c.CostText) ? "" : "\n<color=#58D8FF>" + c.CostText + "</color>")
                        + (string.IsNullOrEmpty(c.Tooltip) ? "" : "\n" + c.Tooltip) + autoHint;
                    tipIcon = c.Icon != null ? c.Icon : LoadCommandIconCached(c.IconKey);
                    anchorRt = rt;
                    break;
                }
            }

            if (tip == null)
                CollectBuildPaletteTooltip(mp, ref tip, ref tipIcon, ref anchorRt);

            // 2. Fila local Queue0..4
            if (tip == null && _singlePanel != null && _singlePanel.gameObject.activeInHierarchy)
            {
                for (int i = 0; i < _queueSlots.Count; i++)
                {
                    var slot = _queueSlots[i];
                    if (slot.Btn == null || !slot.Btn.gameObject.activeInHierarchy) continue;
                    var rt = (RectTransform)slot.Btn.transform;
                    if (!string.IsNullOrEmpty(_queueTooltips[i]) && RectTransformUtility.RectangleContainsScreenPoint(rt, mp, null))
                    {
                        tip = _queueTooltips[i];
                        tipIcon = slot.Icon != null ? slot.Icon.texture : null;
                        anchorRt = rt;
                        break;
                    }
                }
            }

            // 3. _selStats truncado
            if (tip == null && _selStatsTruncated && _selStats != null && _selStats.gameObject.activeInHierarchy &&
                !string.IsNullOrEmpty(_selStatsFullText) && RectTransformUtility.RectangleContainsScreenPoint(_selStats.rectTransform, mp, null))
            {
                tip = $"<b>{_selName?.text}</b>\n{_selStatsFullText}";
                tipIcon = _portrait != null ? _portrait.texture : null;
                anchorRt = _selStats.rectTransform;
            }

            // 4. Hero cards
            if (tip == null)
            {
                for (int i = 0; i < _heroCards.Count; i++)
                {
                    var hb = _heroCards[i].btn;
                    if (hb == null || !hb.gameObject.activeInHierarchy || string.IsNullOrEmpty(_heroTooltips[i])) continue;
                    var rt = (RectTransform)hb.transform;
                    if (RectTransformUtility.RectangleContainsScreenPoint(rt, mp, null))
                    {
                        tip = _heroTooltips[i];
                        tipIcon = _heroCards[i].portrait != null ? _heroCards[i].portrait.texture : null;
                        anchorRt = rt;
                        break;
                    }
                }
            }

            // 5. Minimap 4 corner buttons (PR-A keys!)
            if (tip == null)
            {
                if (IsHovered(_miniGridBtn, mp, out anchorRt))
                {
                    tip = LocOr7("hud.minimap_grid_tip", "<b>Toggle Tactical Grid</b>\nShows or hides minimap sector grid lines.", "<b>Alternar Grade Tática</b>\nExibe ou oculta as linhas de setor no minimapa.", "<b>Alternar Grelha Tática</b>\nMostra ou oculta as linhas de setor no minimapa.", "<b>切换战术网格</b>\n显示或隐藏小地图区域网格线。", "<b>Basculer grille tactique</b>\nAffiche ou masque la grille des secteurs sur la minicarte.", "<b>Taktisches Raster umschalten</b>\nZeigt oder verbirgt Sektorlinien auf der Minikarte.", "<b>تبديل الشبكة التكتيكية</b>\nيُظهر أو يُخفي خطوط القطاعات على الخريطة المصغرة.");
                    tipIcon = GetProceduralGridIcon();
                }
                else if (IsHovered(_miniPingBtn, mp, out anchorRt))
                {
                    tip = LocOr7("hud.minimap_ping_tip", "<b>Tactical Ping</b>\nClick minimap or terrain to signal an alert.", "<b>Sinal Tático</b>\nClique no minimapa ou no terreno para emitir um alerta.", "<b>Sinal Tático</b>\nClique no minimapa ou no terreno para emitir um alerta.", "<b>战术信号</b>\n点击小地图或地面发出警报标记。", "<b>Signal tactique</b>\nCliquez sur la minicarte ou le terrain pour alerter.", "<b>Taktisches Signal</b>\nAuf Minikarte oder Gelände klicken, um zu markieren.", "<b>إشارة تكتيكية</b>\nانقر على الخريطة المصغرة أو التضاريس لإرسال تنبيه.");
                    tipIcon = LoadTextureCached(IconPingPath);
                }
                else if (IsHovered(_miniCamLockBtn, mp, out anchorRt))
                {
                    tip = LocOr7("hud.minimap_cam_lock_tip", "<b>Toggle Camera Follow</b>\nLocks or unlocks camera tracking on your hero.", "<b>Alternar Seguir Câmera</b>\nTrava ou libera o acompanhamento do seu herói.", "<b>Alternar Seguir Câmara</b>\nBloqueia ou liberta o acompanhamento do seu herói.", "<b>切换镜头跟随</b>\n锁定或解除对英雄的镜头追踪。", "<b>Basculer suivi caméra</b>\nVerrouille ou libère le suivi de votre héros.", "<b>Kameraverfolgung umschalten</b>\nSperrt oder löst die Kamerafolge Ihres Helden.", "<b>تبديل تتبع الكاميرا</b>\nيثبّت أو يحرّر تتبع الكاميرا لبطلك.");
                    tipIcon = LoadTextureCached(IconLockCamPath);
                }
                else if (IsHovered(_miniHomeBtn, mp, out anchorRt))
                {
                    tip = LocOr7("hud.minimap_home_tip", "<b>Center on Base</b>\nJumps the camera back to your main base.", "<b>Centralizar na Base</b>\nRetorna a câmera para sua base principal.", "<b>Centrar na Base</b>\nRetorna a câmara para a sua base principal.", "<b>聚焦基地</b>\n将视角切回你的主基地。", "<b>Centrer sur la base</b>\nRamène la caméra vers votre base principale.", "<b>Auf Basis zentrieren</b>\nSetzt die Kamera auf Ihre Hauptbasis zurück.", "<b>التركيز على القاعدة</b>\nيعيد الكاميرا إلى قاعدتك الرئيسية.");
                    tipIcon = LoadTextureCached(IconCenterCamPath);
                }
            }

            // 6. TopBar chips (TODOS com tooltips!)
            if (tip == null)
            {
                if (IsRectHovered(_crystalHoverRect, mp))
                {
                    int rate = _lastEconSnap != null ? _lastEconSnap.MineralsPerMin : 0;
                    string lbl = LocOr7("hud.resource_crystals", "Crystals", "Cristais", "Cristais", "水晶", "Cristaux", "Kristalle", "بلورات");
                    tip = $"<b>{lbl}</b>\n{_lastMinerals}  (+{rate}/min)";
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_crystal");
                    anchorRt = _crystalHoverRect;
                }
                else if (IsRectHovered(_metalHoverRect, mp))
                {
                    int rate = _lastEconSnap != null ? _lastEconSnap.MetalsPerMin : 0;
                    string lbl = LocOr7("hud.resource_metals", "Metals", "Metais", "Metais", "金属", "Métaux", "Metalle", "فلزات");
                    tip = $"<b>{lbl}</b>\n{_lastMetals}  (+{rate}/min)";
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_metal");
                    anchorRt = _metalHoverRect;
                }
                else if (IsRectHovered(_organicHoverRect, mp))
                {
                    string baseTip = LocOr7("hud.org_tip", "<b>Organic Matter</b>\nUsed for living troops and biological upgrades.", "<b>Matéria Orgânica</b>\nUsada em tropas vivas e melhorias biológicas.", "<b>Matéria Orgânica</b>\nUsada em tropas vivas e melhorias biológicas.", "<b>有机质</b>\n用于生物兵种与生命科技升级。", "<b>Matière organique</b>\nUtilisée pour les troupes vivantes et améliorations biologiques.", "<b>Organische Materie</b>\nFür lebende Truppen und biologische Ausbauten.", "<b>المادة العضوية</b>\nتُستخدم للقوات الحية والترقيات الحيوية.");
                    if (_lastEconSnap != null)
                        baseTip += $"\n<color=#7ef2b8>{_lastEconSnap.OrganicStored}  (+{_lastEconSnap.OrganicPerMin}/min | {_lastEconSnap.ActiveOrganicMiners})</color>";
                    tip = baseTip;
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_organic");
                    anchorRt = _organicHoverRect;
                }
                else if (IsRectHovered(_supplyHoverRect, mp))
                {
                    string lbl = LocOr7("res.supply", "Supply", "Suprimento", "Suprimento", "补给", "Ravit.", "Versorg.", "الإمداد");
                    tip = $"<b>{lbl}</b>\n{_lastSupplyUsed} / {_lastSupplyCap}";
                    if (_lastEconSnap != null)
                    {
                        int pct = Mathf.RoundToInt(Mathf.Clamp01(_lastEconSnap.UpkeepMultiplier) * 100f);
                        string bandName = UpkeepBandLoc(_lastEconSnap.UpkeepBandIndex);
                        string rangeLbl = _lastEconSnap.UpkeepEnabled && !string.IsNullOrEmpty(_lastEconSnap.UpkeepBandLabel)
                            ? $" ({_lastEconSnap.UpkeepBandLabel})"
                            : "";
                        string upkeepLbl = LocOr7("hud.upkeep_label", "Upkeep", "Manutenção", "Manutenção", "维护", "Entretien", "Unterhalt", "الصيانة");
                        tip += $"\n{upkeepLbl}: {pct}% {bandName}{rangeLbl}";
                    }
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_supply");
                    anchorRt = _supplyHoverRect;
                }
                else if (IsRectHovered(_upkeepPanel, mp) && _lastEconSnap != null)
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(_lastEconSnap.UpkeepMultiplier) * 100f);
                    string state = _lastEconSnap.UpkeepEnabled
                        ? LocOr7("", "ON", "ATIVO", "ATIVO", "开", "ACTIF", "EIN", "تشغيل")
                        : LocOr7("", "OFF", "DESATIVADO", "DESATIVADO", "关", "DÉSACTIVÉ", "AUS", "إيقاف");
                    tip = LocFormat7("hud.upkeep_tip",
                        "<b>Upkeep ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nMiners: {6}  |  Idle: {7}",
                        "<b>Manutenção ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nColetores: {6}  |  Ociosos: {7}",
                        "<b>Manutenção ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nTrabalhadores: {6}  |  Ociosos: {7}",
                        "<b>维护 ({0})</b>: {1}% [{2}]\n+{3}/m 矿  |  +{4}/m 金  |  +{5}/m 有机\n工人: {6}  |  空闲: {7}",
                        "<b>Entretien ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Mét  |  +{5}/m Org\nOuvriers : {6}  |  Inactifs : {7}",
                        "<b>Unterhalt ({0})</b>: {1}% [{2}]\n+{3}/m Min  |  +{4}/m Met  |  +{5}/m Org\nSammler: {6}  |  Untätig: {7}",
                        "<b>الصيانة ({0})</b>: {1}% [{2}]\n+{3}/m معادن  |  +{4}/m فلزات  |  +{5}/m عضوي\nالعمال: {6}  |  خاملون: {7}",
                        state, pct, _lastEconSnap.UpkeepBandLabel,
                        _lastEconSnap.MineralsPerMin, _lastEconSnap.MetalsPerMin, _lastEconSnap.OrganicPerMin,
                        _lastEconSnap.ActiveMiners, _lastEconSnap.IdleWorkers);
                    tipIcon = _upkeepIcon != null ? _upkeepIcon.texture : null;
                    anchorRt = _upkeepPanel;
                }
                else if (IsRectHovered(_clockHoverRect, mp))
                {
                    tip = $"<b>{(_clock != null ? _clock.text : "00:00:00")}</b>\n{_currentGameSpeed:0.#}x";
                    anchorRt = _clockHoverRect;
                }
                else if (IsRectHovered(_waveHoverRect, mp))
                {
                    int sec = Mathf.CeilToInt(Mathf.Max(0f, _lastWaveSec));
                    string waveWord = LocOr7("hud.wave", "Wave", "Onda", "Vaga", "波次", "Vague", "Welle", "موجة");
                    string laneSuffix = string.IsNullOrEmpty(_lastWaveLane) ? "" : $" \u00B7 {_lastWaveLane}";
                    tip = $"<b>{waveWord} #{_lastWaveNum}</b>\n{sec}s{laneSuffix}";
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_wave");
                    anchorRt = _waveHoverRect;
                }
                else if (IsHovered(_idleBtn, mp, out anchorRt))
                {
                    tip = $"<b>{IdleWorkersText(_lastIdleWorkers)}</b>";
                    tipIcon = LoadTextureCached(IconIdleWorkerPath);
                }
                else if (IsHovered(_armyBtn, mp, out anchorRt))
                {
                    tip = $"<b>{ArmyCountText(_lastArmyCount)}</b>";
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_army");
                }
                else if (IsHovered(_speedBtn, mp, out anchorRt))
                {
                    tip = LocOr7("hud.speed_tip", "<b>Match Speed</b>\nClick to cycle: 1x / 1.5x / 2x.", "<b>Velocidade da Partida</b>\nClique para alternar: 1x / 1,5x / 2x.", "<b>Velocidade da Partida</b>\nClique para alternar: 1x / 1,5x / 2x.", "<b>比赛速度</b>\n点击切换：1x / 1.5x / 2x。", "<b>Vitesse de la partie</b>\nCliquez pour alterner : 1x / 1,5x / 2x.", "<b>Spieltempo</b>\nKlicken zum Wechseln: 1x / 1,5x / 2x.", "<b>سرعة المباراة</b>\nانقر للتبديل: 1x / 1.5x / 2x.")
                        + $"\n<color=#58D8FF>{_currentGameSpeed:0.#}x</color>";
                    tipIcon = _speedIcon != null ? _speedIcon.texture : null;
                }
                else if (IsHovered(_pauseBtn, mp, out anchorRt))
                {
                    tip = _isGamePaused
                        ? LocOr7("hud.resume_tip", "<b>Paused</b>\nClick to resume.", "<b>Pausado</b>\nClique para retomar.", "<b>Pausado</b>\nClique para retomar.", "<b>已暂停</b>\n点击继续。", "<b>En pause</b>\nCliquer pour reprendre.", "<b>Pausiert</b>\nKlicken zum Fortsetzen.", "<b>متوقف</b>\nانقر للمتابعة.")
                        : LocOr7("hud.pause_tip", "<b>Pause</b>\nClick to pause match.", "<b>Pausar</b>\nClique para pausar a partida.", "<b>Pausar</b>\nClique para pausar a partida.", "<b>暂停</b>\n点击暂停比赛。", "<b>Pause</b>\nCliquer pour mettre en pause.", "<b>Pause</b>\nKlicken zum Pausieren.", "<b>إيقاف مؤقت</b>\nانقر لإيقاف المباراة.");
                    tipIcon = _pauseIcon != null ? _pauseIcon.texture : null;
                }
                else if (IsHovered(_musicBtn, mp, out anchorRt))
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(GameSettingsManager.MusicVolume) * 100f);
                    tip = $"<b>{MusicLabelText()}</b>\n{pct}%";
                    tipIcon = LoadTextureCached(AudioTabIconPath);
                }
                else if (IsHovered(_menuBtn, mp, out anchorRt))
                {
                    tip = $"<b>{MenuButtonLabel()}</b>";
                    tipIcon = LoadTextureCached(IconSettingsPath);
                }
                else if (_globalQueueOverflowPill != null && _globalQueueOverflowPill.activeInHierarchy &&
                         RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_globalQueueOverflowPill.transform, mp, null))
                {
                    tip = LocOr7("hud.gq_scroll_tip", "<b>Global Queue</b>\nScroll to view all orders. Right-click to cancel.", "<b>Fila Global</b>\nRole para ver todas as ordens. Botão direito cancela.", "<b>Fila Global</b>\nDesloque para ver todas as ordens. Botão direito cancela.", "<b>全局队列</b>\n滚动查看全部命令。右键取消。", "<b>File globale</b>\nFaites défiler pour voir tous les ordres. Clic droit annule.", "<b>Globale Schlange</b>\nScrollen für alle Befehle. Rechtsklick bricht ab.", "<b>القائمة العامة</b>\nمرّر لعرض كل الأوامر. انقر يمينًا للإلغاء.")
                        + $"\n<color=#58D8FF>{_globalQueueItems.Count}</color>";
                    tipIcon = LoadTextureCached(PcIconsRoot + "icon_pc_wave");
                    anchorRt = (RectTransform)_globalQueueOverflowPill.transform;
                }
            }

            // 7. TacticalBar quick conquest pills (mostra nome completo localizado!)
            if (tip == null && SquadTopHudRules.ShowTacticalBar)
            {
                string[] cqIcons =
                {
                    PcIconsRoot + "icon_pc_upgrade",
                    PcIconsRoot + "icon_pc_army",
                    PcIconsRoot + "icon_pc_air_unit",
                    PcIconsRoot + "icon_pc_tech_tree",
                    PcIconsRoot + "icon_pc_archon_gate",
                    IconBestiaryPath
                };
                for (int ci = 0; ci < _conquestTabBtns.Length; ci++)
                {
                    if (IsHovered(_conquestTabBtns[ci], mp, out anchorRt))
                    {
                        tip = $"<b>{ConquestBarLabel(ci, _totalGroundClasses)}</b>";
                        tipIcon = LoadTextureCached(cqIcons[ci]);
                        break;
                    }
                }
            }

            bool showTip = tip != null;
            if (_tooltip.gameObject.activeSelf != showTip) _tooltip.gameObject.SetActive(showTip);
            if (!showTip) { _lastTooltipKey = null; return; }

            float rootW = Root != null && Root.rect.width > 0f ? Root.rect.width : SquadHudLayoutMetrics.ReferenceWidth;
            float rootH = Root != null && Root.rect.height > 0f ? Root.rect.height : SquadHudLayoutMetrics.ReferenceHeight;

            if (!string.Equals(tip, _lastTooltipKey, StringComparison.Ordinal) ||
                Mathf.Abs(rootW - _lastTooltipRootW) > 0.5f ||
                Mathf.Abs(rootH - _lastTooltipRootH) > 0.5f ||
                anchorRt != _tooltipAnchorRt)
            {
                _lastTooltipKey = tip;
                _lastTooltipRootW = rootW;
                _lastTooltipRootH = rootH;
                _tooltipAnchorRt = anchorRt;

                SplitTooltipTitleBody(tip, out string titleText, out string bodyText);
                bool hasIcon = tipIcon != null;
                _tooltipIcon.texture = tipIcon;
                _tooltipIcon.enabled = hasIcon;
                if (hasIcon) FitRawImageInBox(_tooltipIcon, tipIcon, 20f, 20f);
                float titleLeft = hasIcon ? 38f : 12f;
                float panelW = Mathf.Clamp(Mathf.Max(220f, Mathf.Min(380f, rootW - 24f)), 220f, 380f);

                _tooltipTitle.rectTransform.anchoredPosition = new Vector2(titleLeft, -9f);
                _tooltipTitle.rectTransform.sizeDelta = new Vector2(panelW - titleLeft - 12f, 22f);
                _tooltipTitle.text = titleText;

                bool hasBody = !string.IsNullOrEmpty(bodyText);
                _tooltipDivider.gameObject.SetActive(hasBody);
                _tooltipText.gameObject.SetActive(hasBody);
                float panelH;
                if (hasBody)
                {
                    _tooltipText.text = bodyText;
                    float textW = panelW - 24f;
                    var gs = _tooltipText.GetGenerationSettings(new Vector2(textW, 0f));
                    gs.resizeTextForBestFit = false;
                    gs.fontSize = 12;
                    float ppu = Mathf.Max(0.001f, _tooltipText.pixelsPerUnit);
                    float prefH = Mathf.Ceil(_tooltipText.cachedTextGeneratorForLayout.GetPreferredHeight(bodyText, gs) / ppu);
                    panelH = Mathf.Clamp(44f + prefH + 10f, 68f, Mathf.Min(280f, rootH - 24f));
                    _tooltipText.rectTransform.sizeDelta = new Vector2(textW, Mathf.Max(20f, panelH - 48f));
                }
                else
                {
                    panelH = 38f;
                }
                _tooltip.sizeDelta = new Vector2(panelW, panelH);
                _tooltip.SetAsLastSibling();
            }

            // Posiciona proximo ao cursor (clamped dentro do canvas, zero offscreen!)
            RectTransformUtility.ScreenPointToLocalPointInRectangle(Root, mp, null, out Vector2 localMp);
            float blX = localMp.x + rootW * 0.5f;
            float blY = localMp.y + rootH * 0.5f;
            float tw = _tooltip.sizeDelta.x;
            float th = _tooltip.sizeDelta.y;
            float x = blX + 16f;
            float y = blY + 16f;
            if (x + tw > rootW - 8f) x = blX - tw - 14f;
            if (y + th > rootH - 8f) y = blY - th - 14f;
            x = Mathf.Clamp(x, 8f, Mathf.Max(8f, rootW - tw - 8f));
            y = Mathf.Clamp(y, 8f, Mathf.Max(8f, rootH - th - 8f));
            _tooltip.anchoredPosition = new Vector2(x, y);
        }

        private static bool IsRectHovered(RectTransform rt, Vector2 screenPos)
            => rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);

        private static bool IsHovered(Button btn, Vector2 screenPos, out RectTransform rt)
        {
            rt = btn != null ? (RectTransform)btn.transform : null;
            return rt != null && rt.gameObject.activeInHierarchy && RectTransformUtility.RectangleContainsScreenPoint(rt, screenPos, null);
        }

        private static void SplitTooltipTitleBody(string raw, out string title, out string body)
        {
            title = "";
            body = "";
            if (string.IsNullOrEmpty(raw)) return;
            int nl = raw.IndexOf('\n');
            if (nl < 0)
            {
                title = StripBoldTags(raw).Trim();
                body = "";
                return;
            }
            string first = raw.Substring(0, nl).Trim();
            string rest = raw.Substring(nl + 1).Trim();
            title = StripBoldTags(first);
            body = rest;
        }

        private static string StripBoldTags(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            return s.Replace("<b>", "").Replace("</b>", "");
        }
    }
}
