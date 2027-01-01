using System;
using System.Collections.Generic;
using PlanetDiscover.Core;
using PlanetDiscover.Core.Items;
using PlanetDiscover.Core.Localization;
using PlanetDiscover.Core.SquadBattle;
using PlanetDiscover.Presentation.Audio;
using PlanetDiscover.Presentation.Input;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    public enum SquadOutcomeButtonStyle
    {
        PrimaryGold = 0,
        SecondaryOutline = 1,
        Neutral = 2,
        Crimson = 3
    }

    public sealed class SquadOutcomeButtonSpec
    {
        public string Label;
        public string IconPath;
        public string ShortcutHint;
        public SquadOutcomeButtonStyle Style;
        public Action OnClick;
    }

    public sealed class SquadOutcomeItemPreview
    {
        public SquadLootItemEntry Entry;
        public string DisplayName;
        public string Subtitle;
        public string Description;
        public string IconPath;
        public int SellValue;
        public ItemHoverComparisonReport Comparison;
    }

    public sealed class SquadOutcomeScreenViewModel
    {
        public SquadMatchOutcomeKind Outcome;
        public string Title;
        public string Subtitle;
        public string PlanetName;
        public string ModeBadge;
        public string PassiveNote;
        public bool IsFirstClear;
        public bool IsRepeatSkirmish;
        public bool IsSiegeDefense;
        public bool IsSkirmishOnly;
        public int RewardSovereigns;
        public int RewardMetals;
        public int RewardMinerals;
        public int RewardOrganic;
        public int RewardCrystalDust;
        public SquadMatchTelemetry Telemetry;
        public SquadMatchLootBundle LootBundle;
        public List<SquadOutcomeItemPreview> ItemPreviews = new List<SquadOutcomeItemPreview>();
        public int ProjectedLevelsGained;
        public bool HasOverflowWarning;
        public int OverflowPreviewCount;
        public List<SquadOutcomeButtonSpec> Buttons = new List<SquadOutcomeButtonSpec>();
        public Action OnPrimaryShortcut;
        public Action OnRematchShortcut;
        public Action OnReturnShortcut;
    }

    /// <summary>
    /// Tela AAA de fim de batalha da Conquista Planetaria (Vitoria / Derrota / Empate / Rendicao)
    /// em uGUI obsidian-gold (zero cast azulado, arte 16:9 com AspectRatioFitter EnvelopeParent,
    /// contadores animados, grade de espolios com molduras de raridade, badge de comparacao e tooltip flutuante).
    /// </summary>
    public sealed class SquadEndScreenView : MonoBehaviour
    {
        // -- Asset paths -----------------------------------------------------------------
        private const string BgVictoryPath = "Textures/UI/PlanetaryConquest/bg_conquest_victory";
        private const string BgDefeatPath = "Textures/UI/PlanetaryConquest/bg_conquest_defeat";
        private const string BgWarRoomPath = "Textures/UI/PlanetaryConquest/bg_conquest_war_room";
        private const string FrameAnuPath = "Textures/UI/PlanetaryConquest/frame_conquest_modal_anu";
        private const string FrameArchonPath = "Textures/UI/PlanetaryConquest/frame_conquest_modal_archon";
        private const string FrameBtnGoldPath = "Textures/UI/ConquestHud/Frames/frame_pc_btn_gold_9s";
        private const string FrameBtnCrimsonPath = "Textures/UI/ConquestHud/Frames/frame_pc_btn_crimson_9s";

        private const string CrestVictoryPath = "Textures/UI/panels/loot_screen_03_victory_header_crest";
        private const string CrestDefeatPath = "Textures/UI/BossWarning/icon_boss_warn_skull_sigil";
        private const string CrestDrawPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_cmd_shield";

        private const string StarActivePath = "Textures/UI/Market/icon_market_star_active";
        private const string StarIdlePath = "Textures/UI/Market/icon_market_star_idle";

        private const string IconArmyPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_army";
        private const string IconGeneralPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_tag_heroic";
        private const string IconStarPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_star";
        private const string IconWavePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_wave";
        private const string IconGatePath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_archon_gate";
        private const string IconCloseXPath = "Textures/UI/ConquestHud/Icons/icon_pc_close_x";

        private const string IconSovereignPath = "Textures/UI/panels/icon_sovereign_coin_3d";
        private const string IconStardustPath = "Textures/UI/GemSanctuary/icon_stardust";
        private const string IconMetalPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_metal";
        private const string IconMineralPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_crystal";
        private const string IconOrganicPath = "Textures/UI/PlanetaryConquest/Icons/icon_pc_organic";
        private const string IconXpPath = "Textures/UI/panels/icon_xp";
        private const string IconWarningPath = "Textures/UI/Icons/icon_ui_warning_overload";

        private const string CompareUpPath = "Textures/UI/Items/icon_equip_compare_up";
        private const string CompareDownPath = "Textures/UI/Items/icon_equip_compare_down";
        private const string CompareEqualPath = "Textures/UI/Items/icon_equip_compare_equal";
        private const string FallbackItemPath = "Textures/UI/Items/relic_dimensional_ring";

        private static readonly string[] RankEmblemPaths =
        {
            "Textures/UI/Market/emblem_market_rank_tier_1_bronze",
            "Textures/UI/Market/emblem_market_rank_tier_2_silver",
            "Textures/UI/Market/emblem_market_rank_tier_3_gold",
            "Textures/UI/Market/emblem_market_rank_tier_4_platinum",
            "Textures/UI/Market/emblem_market_rank_tier_5_sovereign"
        };

        // Exact spriteBorder values matching repo .png.meta definitions
        private static readonly Vector4 ModalAnuBorder = new Vector4(240f, 240f, 240f, 240f);
        private static readonly Vector4 ModalArchonBorder = new Vector4(256f, 250f, 256f, 250f);
        private static readonly Vector4 BtnGoldBorder = new Vector4(78f, 28f, 78f, 28f);
        private static readonly Vector4 BtnCrimsonBorder = new Vector4(94f, 30f, 94f, 30f);

        // -- Timings ---------------------------------------------------------------------
        private const float GracePeriodSeconds = 0.45f;
        private const float FadeDurationSeconds = 0.28f;
        private const float RankPopDelaySeconds = 0.18f;
        private const float RankPopDurationSeconds = 0.30f;
        private const float CountUpDurationSeconds = 0.60f;
        private const float LootCardStaggerSeconds = 0.07f;
        private const float LootCardPopDurationSeconds = 0.22f;
        private const float LootCardWidth = 84f;
        private const float LootCardHeight = 98f;
        private const float TooltipWidth = 310f;
        private const float TooltipPadding = 12f;

        // -- Zero-blue obsidian-gold palette (all dark fills enforce b - r <= 3) ---------
        private static readonly Color VeilBackdrop = Hex(0x050504, 0.88f);
        private static readonly Color ObsidianVoid = Hex(0x060606, 0.96f);
        private static readonly Color ObsidianShell = Hex(0x080807, 0.94f);
        private static readonly Color ObsidianPanel = Hex(0x0E0C09, 0.92f);
        private static readonly Color ObsidianTile = Hex(0x14120E, 0.94f);
        private static readonly Color ObsidianTileAlt = Hex(0x1F1A13, 0.95f);
        private static readonly Color ObsidianTooltip = Hex(0x0B0907, 0.98f);
        private static readonly Color ObsidianHairline = Hex(0x382F22, 0.88f);
        private static readonly Color ObsidianBorderSoft = Hex(0x4E3F24, 0.82f);

        private static readonly Color DefeatWell = Hex(0x14090C, 0.94f);
        private static readonly Color DefeatVeilTint = Hex(0x14090C, 0.56f);
        private static readonly Color SurrenderWell = Hex(0x120B0C, 0.95f);
        private static readonly Color SurrenderVeilTint = Hex(0x0E0909, 0.66f);
        private static readonly Color DrawWell = Hex(0x16120B, 0.94f);
        private static readonly Color DrawVeilTint = Hex(0x14110B, 0.58f);
        private static readonly Color VictoryVeilTint = Hex(0x0A0806, 0.48f);

        private static readonly Color GoldChampagne = Hex(0xD8B46C, 1f);
        private static readonly Color GoldBright = Hex(0xF0CF86, 1f);
        private static readonly Color GoldCream = Hex(0xFFF0C2, 1f);
        private static readonly Color GoldDeep = Hex(0xB38E43, 1f);

        private static readonly Color CrimsonAccent = Hex(0xC42A52, 1f);
        private static readonly Color CrimsonRose = Hex(0xF07298, 1f);
        private static readonly Color AshCrimson = Hex(0x9E4B59, 1f);

        private static readonly Color BronzeDraw = Hex(0xC7A876, 1f);

        private static readonly Color EmeraldWell = Hex(0x111710, 0.94f);
        private static readonly Color EmeraldBorder = Hex(0x52B87A, 0.90f);
        private static readonly Color EmeraldText = Hex(0x6CD093, 1f);

        private static readonly Color IvoryText = Hex(0xF4EFE4, 1f);
        private static readonly Color ParchmentText = Hex(0xCFC5B2, 1f);
        private static readonly Color MutedText = Hex(0xA89F8F, 1f);
        private static readonly Color SubtleText = Hex(0x827A6C, 1f);

        private static readonly Color OverflowWell = Hex(0x1B1309, 0.94f);
        private static readonly Color OverflowBorder = Hex(0xD8B46C, 0.88f);

        private static readonly Color HistoricalRose = Hex(0xFF78C8, 1f);
        private static readonly Color BossCrimson = Hex(0xF53D5C, 1f);

        // -- Fonts & cached assets -------------------------------------------------------
        private Font _titleFont;
        private Font _bodyFont;
        private Canvas _parentCanvas;
        private readonly Dictionary<string, Texture2D> _texCache = new Dictionary<string, Texture2D>(48);
        private readonly Dictionary<string, Sprite> _spriteCache = new Dictionary<string, Sprite>(48);
        private readonly Dictionary<string, Sprite> _slicedCache = new Dictionary<string, Sprite>(8);
        private readonly List<UnityEngine.Object> _ownedObjects = new List<UnityEngine.Object>(32);

        // -- UI hierarchy refs -----------------------------------------------------------
        private RectTransform _overlayRoot;
        private CanvasGroup _canvasGroup;
        private Button _backdropBtn;
        private Image _backdropImg;

        private RectTransform _modalRoot;
        private Image _modalBaseBg;
        private RectTransform _artMaskRt;
        private Image _artImage;
        private AspectRatioFitter _artFitter;
        private Image _artVeilTop;
        private Image _artVeilBottom;
        private Image _modalFrameOverlay;

        // Header
        private RectTransform _headerRt;
        private Image _crestGlow;
        private Image _crestImg;
        private RectTransform _headerCenterRt;
        private Text _titleTxt;
        private Image _titleAccentBar;
        private Text _subtitleTxt;
        private RectTransform _pillStripRt;
        private GameObject _planetPillGo;
        private Text _planetPillTxt;
        private GameObject _durationPillGo;
        private Text _durationPillTxt;
        private GameObject _modePillGo;
        private Image _modePillBg;
        private Outline _modePillOutline;
        private Text _modePillTxt;
        private RectTransform _starStripRt;
        private readonly Image[] _starImgs = new Image[3];

        // Rank block
        private RectTransform _rankBlockRt;
        private Image _rankGlow;
        private RectTransform _rankEmblemRt;
        private Image _rankEmblemImg;
        private Text _rankHeadingTxt;
        private Text _rankLetterTxt;
        private Text _rankDescTxt;
        private GameObject _rankScorePillGo;
        private Text _rankScoreTxt;

        // Dividers
        private RectTransform _topDividerRt;
        private Image _topDividerLine;
        private Image _topDividerDiamond;
        private RectTransform _bottomDividerRt;
        private Image _bottomDividerLine;

        // Left Column (42%)
        private RectTransform _leftColRt;
        private RectTransform _leftSectionHdrRt;
        private Text _leftSectionTitleTxt;
        private RectTransform _kpiGridRt;
        private readonly RectTransform[] _kpiCards = new RectTransform[4];
        private readonly Image[] _kpiCardBgs = new Image[4];
        private readonly Image[] _kpiCardIcons = new Image[4];
        private readonly Text[] _kpiCardLabels = new Text[4];
        private readonly Text[] _kpiCardValues = new Text[4];
        private RectTransform _telGridRt;
        private readonly RectTransform[] _telCells = new RectTransform[6];
        private readonly Text[] _telLabels = new Text[6];
        private readonly Text[] _telValues = new Text[6];
        private RectTransform _progPanelRt;
        private Image _progPanelBg;
        private Text _progTitleTxt;
        private Image _progIconImg;
        private Text _progXpTxt;
        private Text _progJpTxt;
        private GameObject _progLevelBadgeGo;
        private Text _progLevelBadgeTxt;
        private Text _progNoteTxt;

        // Right Column (58%)
        private RectTransform _rightColRt;
        private RectTransform _resPanelRt;
        private Image _resPanelBg;
        private Text _resSectionTitleTxt;
        private GameObject _passivePillGo;
        private Text _passivePillTxt;
        private RectTransform _resTilesRowRt;
        private RectTransform _sobTileRt;
        private Image _sobTileGlow;
        private Image _sobTileIcon;
        private Text _sobTileLabel;
        private Text _sobTileValue;
        private RectTransform _subResGridRt;
        private readonly RectTransform[] _subResTiles = new RectTransform[4];
        private readonly Image[] _subResIcons = new Image[4];
        private readonly Text[] _subResLabels = new Text[4];
        private readonly Text[] _subResValues = new Text[4];
        private RectTransform _breakdownScrollRt;
        private ScrollRect _breakdownScroll;
        private RectTransform _breakdownContentRt;

        // Loot Panel
        private RectTransform _lootPanelRt;
        private Image _lootPanelBg;
        private Text _lootTitleTxt;
        private GameObject _lootCountPillGo;
        private Text _lootCountTxt;
        private GameObject _lootStatusPillGo;
        private Image _lootStatusPillBg;
        private Outline _lootStatusPillOutline;
        private Text _lootStatusTxt;
        private RectTransform _overflowBannerRt;
        private Text _overflowTxt;
        private RectTransform _lootScrollRt;
        private ScrollRect _lootScroll;
        private RectTransform _lootContentRt;
        private GridLayoutGroup _lootGrid;
        private RectTransform _lootEmptyRt;
        private Image _lootEmptyIcon;
        private Text _lootEmptyTxt;

        // Footer
        private RectTransform _footerRt;
        private Text _footerHintTxt;
        private RectTransform _footerBtnRowRt;

        // Floating tooltip (outside ScrollRect, top sibling of _overlayRoot)
        private RectTransform _tooltipRt;
        private Image _tooltipBg;
        private Image _tooltipTopStripe;
        private Outline _tooltipOutline;
        private RectTransform _tooltipBodyRt;
        private Text _tooltipTitleTxt;
        private Text _tooltipMetaTxt;
        private GameObject _tooltipValueRowGo;
        private Image _tooltipCoinIcon;
        private Text _tooltipValueTxt;
        private GameObject _tooltipCompareBannerGo;
        private Image _tooltipCompareBg;
        private Outline _tooltipCompareOutline;
        private Image _tooltipCompareIcon;
        private Text _tooltipCompareTxt;
        private RectTransform _tooltipStatsRt;
        private Text _tooltipDescTxt;
        private Text _tooltipExtraTxt;
        private SquadOutcomeItemPreview _hoveredPreview;
        private bool _tooltipVisible;

        // Dynamic item card animation state
        private sealed class LootCardAnimEntry
        {
            public RectTransform Rt;
            public float Delay;
            public bool TickPlayed;
            public bool PopDone;
            public LootCardPointerRelay Relay;
        }
        private readonly List<LootCardAnimEntry> _lootCardAnims = new List<LootCardAnimEntry>(16);

        // Runtime state
        private SquadOutcomeScreenViewModel _vm;
        private bool _isOpen;
        private bool _actionTriggered;
        private bool _animSkipped;
        private bool _rewardSoundPlayed;
        private int _lootTicksPlayed;
        private float _openedAt;
        private float _lastLayoutW = -1f;
        private float _lastLayoutH = -1f;
        private int _lastCountStep = -1;
        private Color _activeAccentColor = GoldChampagne;
        private Color _activeGlowColor = GoldBright;
        private Vector4 _activeFrameBorder = ModalAnuBorder;
        private int _targetKills;
        private int _targetLosses;
        private int _targetGenerals;
        private int _targetRelaysHeld;
        private int _targetRelaysCaptured;
        private int _targetCamps;
        private int _targetStructures;
        private int _targetTroops;
        private int _targetCreeps;
        private int _targetWaves;
        private int _targetSupplyPeak;
        private int _targetEconGathered;
        private float _targetDuration;
        private int _targetXp;
        private int _targetJp;
        private int _targetSob;
        private int _targetDust;
        private int _targetMetals;
        private int _targetMinerals;
        private int _targetOrganic;
        private int _targetRankScore;
        private int _targetStars;
        private SquadMatchRank _targetRank;
        private bool _isVictoryCrest;

        private static Sprite _whiteSprite;
        private static Texture2D _radialGlowTex;
        private static Sprite _radialGlowSprite;

        public bool IsOpen => _isOpen && gameObject.activeInHierarchy;

        // -- Factory ---------------------------------------------------------------------

        public static SquadEndScreenView Create(Transform parent, Font titleFont, Font bodyFont)
        {
            var go = new GameObject("SquadEndScreenOverlay", typeof(RectTransform), typeof(CanvasGroup));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            Stretch(rt);

            var view = go.AddComponent<SquadEndScreenView>();
            view._overlayRoot = rt;
            view._canvasGroup = go.GetComponent<CanvasGroup>();
            view._parentCanvas = parent != null ? parent.GetComponentInParent<Canvas>() : null;
            view._titleFont = Resources.Load<Font>("Fonts/PlanetDiscoverCosmicTitle") ?? titleFont ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            view._bodyFont = Resources.Load<Font>("Fonts/PlanetDiscoverRunic") ?? bodyFont ?? view._titleFont;

            view.BuildHierarchy();
            go.SetActive(false);
            return view;
        }

        private void OnDisable()
        {
            HideTooltip();
        }

        private void OnDestroy()
        {
            for (int i = 0; i < _ownedObjects.Count; i++)
            {
                if (_ownedObjects[i] != null)
                    Destroy(_ownedObjects[i]);
            }
            _ownedObjects.Clear();
            _spriteCache.Clear();
            _slicedCache.Clear();
            _texCache.Clear();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (_isOpen && _modalRoot != null)
                ApplyResponsiveLayout(force: false);
        }

        // -- Public API ------------------------------------------------------------------

        public void Show(SquadOutcomeScreenViewModel vm)
        {
            if (vm == null) return;
            _vm = vm;
            _isOpen = true;
            _actionTriggered = false;
            _animSkipped = false;
            _rewardSoundPlayed = false;
            _lootTicksPlayed = 0;
            _lastCountStep = -1;
            _hoveredPreview = null;
            HideTooltip();

            gameObject.SetActive(true);
            transform.SetAsLastSibling();
            _parentCanvas = GetComponentInParent<Canvas>();

            _openedAt = Time.unscaledTime;
            _canvasGroup.alpha = 0f;
            _canvasGroup.interactable = true;
            _canvasGroup.blocksRaycasts = true;
            _modalRoot.localScale = new Vector3(0.94f, 0.94f, 1f);

            ExtractTargets(vm);
            ApplyOutcomeTheme(vm);
            PopulateHeader(vm);
            PopulateStaticLabels(vm);
            PopulateBreakdown(vm);
            PopulateLoot(vm);
            PopulateButtons(vm);
            ApplyResponsiveLayout(force: true);
            ApplyAnimatedCounters(0f);
            UpdateStarPop(0f);
            UpdateRankPop(0f);
            UpdateLootCardPops(0f);
            UpdateFooterHint(completed: false);
        }

        public void Hide()
        {
            _isOpen = false;
            _actionTriggered = false;
            _hoveredPreview = null;
            HideTooltip();
            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = false;
                _canvasGroup.blocksRaycasts = false;
            }
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Re-enables End Screen buttons and keyboard shortcuts when a single-shot action
        /// (such as rematch or exit) fails and keeps the modal open.
        /// </summary>
        public void UnlockActions()
        {
            _actionTriggered = false;
            if (!IsOpen) return;
            if (_canvasGroup != null)
            {
                _canvasGroup.interactable = true;
                _canvasGroup.blocksRaycasts = true;
            }
            if (_footerBtnRowRt != null)
            {
                var buttons = _footerBtnRowRt.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i] != null)
                        buttons[i].interactable = true;
                }
            }
        }

        public bool HandleEscape()
        {
            if (!IsOpen || _actionTriggered) return false;
            if (GameInputBindings.IsTextInputFocused() || UIInputBlocker.IsModalOpenFor("GlobalOnlineChatInput")) return false;
            if (Time.unscaledTime - _openedAt < GracePeriodSeconds) return true;
            if (_vm != null && _vm.OnReturnShortcut != null)
            {
                FireSingleShot(_vm.OnReturnShortcut);
                return true;
            }
            return false;
        }

        // -- Animation & Shortcuts Loop --------------------------------------------------

        private void Update()
        {
            if (!IsOpen) return;

            if (_overlayRoot != null)
            {
                float rw = _overlayRoot.rect.width;
                float rh = _overlayRoot.rect.height;
                if (Mathf.Abs(rw - _lastLayoutW) > 1f || Mathf.Abs(rh - _lastLayoutH) > 1f)
                    ApplyResponsiveLayout(force: true);
            }

            float elapsed = Mathf.Max(0f, Time.unscaledTime - _openedAt);

            // Fade + easeOutCubic scale entrance
            float fadeT = _animSkipped ? 1f : Mathf.Clamp01(elapsed / FadeDurationSeconds);
            float easeFade = EaseOutCubic(fadeT);
            _canvasGroup.alpha = easeFade;
            float modalScale = Mathf.Lerp(0.94f, 1.00f, easeFade);
            _modalRoot.localScale = new Vector3(modalScale, modalScale, 1f);

            // Reward sound once panel is visible
            if (!_rewardSoundPlayed && (_animSkipped || elapsed >= 0.08f))
            {
                _rewardSoundPlayed = true;
                if (_vm != null && _vm.Outcome == SquadMatchOutcomeKind.Victory)
                    PlayUiSound("ui_coin_shimmer", 0.72f);
                else
                    PlayUiSound("ui_modal_open", 0.65f);
            }

            // Rank emblem pop (0.18s delay)
            UpdateRankPop(elapsed);

            // Star pop on victory
            UpdateStarPop(elapsed);

            // Ambient glow pulse
            float pulse = 0.5f + 0.5f * Mathf.Sin(elapsed * 2.2f);
            if (_crestGlow != null)
                _crestGlow.color = WithAlpha(_activeGlowColor, Mathf.Lerp(0.14f, 0.30f, pulse));
            if (_rankGlow != null)
                _rankGlow.color = WithAlpha(_activeGlowColor, Mathf.Lerp(0.16f, 0.36f, pulse));
            if (_sobTileGlow != null && _targetSob > 0)
                _sobTileGlow.color = WithAlpha(GoldBright, Mathf.Lerp(0.10f, 0.24f, pulse));

            // KPI & Currency count-up (0.60s)
            float countT = _animSkipped ? 1f : Mathf.Clamp01(elapsed / CountUpDurationSeconds);
            int step = _animSkipped ? 1000 : Mathf.FloorToInt(countT * 60f);
            if (step != _lastCountStep)
            {
                _lastCountStep = step;
                ApplyAnimatedCounters(EaseOutCubic(countT));
            }

            // Loot card staggered pop
            UpdateLootCardPops(elapsed);

            bool animDone = _animSkipped || (elapsed >= GetTotalRevealDuration());
            UpdateFooterHint(animDone);

            // Keep tooltip glued to pointer cleanly
            if (_tooltipVisible && _hoveredPreview != null)
            {
                var mouse = Mouse.current;
                if (mouse != null)
                    PositionTooltip(mouse.position.ReadValue());
            }

            HandleKeyboardShortcuts(elapsed);
        }

        private float GetTotalRevealDuration()
        {
            float lootEnd = _lootCardAnims.Count > 0
                ? CountUpDurationSeconds * 0.45f + (_lootCardAnims.Count - 1) * LootCardStaggerSeconds + LootCardPopDurationSeconds
                : 0f;
            return Mathf.Max(CountUpDurationSeconds, Mathf.Max(RankPopDelaySeconds + RankPopDurationSeconds, lootEnd));
        }

        private void SkipAnimationToEnd()
        {
            if (_animSkipped) return;
            _animSkipped = true;
            _canvasGroup.alpha = 1f;
            _modalRoot.localScale = Vector3.one;
            ApplyAnimatedCounters(1f);
            UpdateRankPop(10f);
            UpdateStarPop(10f);
            UpdateLootCardPops(10f);
            UpdateFooterHint(true);
        }

        private void HandleKeyboardShortcuts(float elapsed)
        {
            if (GameInputBindings.IsTextInputFocused() || UIInputBlocker.IsModalOpenFor("GlobalOnlineChatInput")) return;
            var kb = Keyboard.current;
            if (kb == null) return;

            if (kb.spaceKey.wasPressedThisFrame && !_animSkipped)
            {
                SkipAnimationToEnd();
                return;
            }

            if (_actionTriggered) return;
            if (elapsed < GracePeriodSeconds) return;

            if (kb.escapeKey.wasPressedThisFrame)
            {
                if (_vm != null && _vm.OnReturnShortcut != null)
                    FireSingleShot(_vm.OnReturnShortcut);
                return;
            }

            if (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame)
            {
                if (_vm != null && _vm.OnPrimaryShortcut != null)
                    FireSingleShot(_vm.OnPrimaryShortcut);
                return;
            }

            if (kb.rKey.wasPressedThisFrame)
            {
                if (_vm != null && _vm.OnRematchShortcut != null)
                    FireSingleShot(_vm.OnRematchShortcut);
            }
        }

        private void FireSingleShot(Action action)
        {
            if (_actionTriggered || action == null) return;
            _actionTriggered = true;
            if (_footerBtnRowRt != null)
            {
                var buttons = _footerBtnRowRt.GetComponentsInChildren<Button>(true);
                for (int i = 0; i < buttons.Length; i++)
                {
                    if (buttons[i] != null)
                        buttons[i].interactable = false;
                }
            }
            HideTooltip();
            PlayUiSound("ui_confirm_chime", 0.65f);
            action.Invoke();
        }

        // -- Build Static Hierarchy ------------------------------------------------------

        private void BuildHierarchy()
        {
            // Fullscreen obsidian veil button (clicking empty backdrop skips reveal animations)
            var backdropRt = Stretch(CreateRect(_overlayRoot, "Backdrop"));
            _backdropImg = backdropRt.gameObject.AddComponent<Image>();
            _backdropImg.sprite = GetWhiteSprite();
            _backdropImg.color = VeilBackdrop;
            _backdropImg.raycastTarget = true;
            _backdropBtn = backdropRt.gameObject.AddComponent<Button>();
            _backdropBtn.transition = Selectable.Transition.None;
            _backdropBtn.onClick.AddListener(SkipAnimationToEnd);

            // Centered modal card
            _modalRoot = CreateRect(_overlayRoot, "OutcomeModal");
            _modalRoot.anchorMin = new Vector2(0.5f, 0.5f);
            _modalRoot.anchorMax = new Vector2(0.5f, 0.5f);
            _modalRoot.pivot = new Vector2(0.5f, 0.5f);
            _modalRoot.anchoredPosition = Vector2.zero;
            _modalRoot.sizeDelta = new Vector2(1080f, 660f);

            _modalBaseBg = _modalRoot.gameObject.AddComponent<Image>();
            _modalBaseBg.sprite = GetWhiteSprite();
            _modalBaseBg.color = ObsidianShell;
            _modalBaseBg.raycastTarget = true;

            // Aspect-preserving artwork container clipped via RectMask2D
            _artMaskRt = Stretch(CreateRect(_modalRoot, "ArtMask"), 6f, 6f, 6f, 6f);
            _artMaskRt.gameObject.AddComponent<RectMask2D>();

            var artRt = CreateRect(_artMaskRt, "OutcomeArtwork");
            Stretch(artRt);
            _artImage = artRt.gameObject.AddComponent<Image>();
            _artImage.raycastTarget = false;
            _artImage.preserveAspect = false;
            _artImage.color = new Color(1f, 1f, 1f, 0.42f);
            _artFitter = artRt.gameObject.AddComponent<AspectRatioFitter>();
            _artFitter.aspectMode = AspectRatioFitter.AspectMode.EnvelopeParent;
            _artFitter.aspectRatio = 16f / 9f;

            // Top and bottom obsidian veils for crisp text readability over artwork
            var veilTopRt = CreateRect(_artMaskRt, "ArtVeilTop");
            veilTopRt.anchorMin = new Vector2(0f, 0.48f);
            veilTopRt.anchorMax = new Vector2(1f, 1f);
            veilTopRt.offsetMin = Vector2.zero;
            veilTopRt.offsetMax = Vector2.zero;
            _artVeilTop = veilTopRt.gameObject.AddComponent<Image>();
            _artVeilTop.sprite = GetWhiteSprite();
            _artVeilTop.color = VictoryVeilTint;
            _artVeilTop.raycastTarget = false;

            var veilBotRt = CreateRect(_artMaskRt, "ArtVeilBottom");
            veilBotRt.anchorMin = new Vector2(0f, 0f);
            veilBotRt.anchorMax = new Vector2(1f, 0.72f);
            veilBotRt.offsetMin = Vector2.zero;
            veilBotRt.offsetMax = Vector2.zero;
            _artVeilBottom = veilBotRt.gameObject.AddComponent<Image>();
            _artVeilBottom.sprite = GetWhiteSprite();
            _artVeilBottom.color = Hex(0x060606, 0.86f);
            _artVeilBottom.raycastTarget = false;

            // Build sections inside modal
            BuildHeader();
            BuildDividers();
            BuildLeftColumn();
            BuildRightColumn();
            BuildFooter();

            // Ornamental 9-slice frame overlay on top of content edges (non-raycast)
            var frameRt = Stretch(CreateRect(_modalRoot, "OrnateFrameOverlay"));
            _modalFrameOverlay = frameRt.gameObject.AddComponent<Image>();
            _modalFrameOverlay.type = Image.Type.Sliced;
            _modalFrameOverlay.raycastTarget = false;
            _modalFrameOverlay.color = new Color(1f, 1f, 1f, 0.94f);
            frameRt.SetAsLastSibling();

            // Floating clamped tooltip (OUTSIDE ScrollRect, rendered on top of modal)
            BuildTooltip();
        }

        private void BuildHeader()
        {
            _headerRt = CreateRect(_modalRoot, "HeaderBand");

            // Crest glow + icon
            var crestGlowRt = Place(CreateRect(_headerRt, "CrestGlow"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(92f, 92f));
            _crestGlow = crestGlowRt.gameObject.AddComponent<Image>();
            _crestGlow.sprite = GetRadialGlowSprite();
            _crestGlow.color = WithAlpha(GoldBright, 0.16f);
            _crestGlow.raycastTarget = false;

            var crestRt = Place(CreateRect(_headerRt, "OutcomeCrest"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(68f, 68f));
            _crestImg = crestRt.gameObject.AddComponent<Image>();
            _crestImg.preserveAspect = true;
            _crestImg.raycastTarget = false;

            // Center title / subtitle / pills
            _headerCenterRt = CreateRect(_headerRt, "HeaderCenter");
            var titleRt = CreateRect(_headerCenterRt, "Title");
            titleRt.anchorMin = new Vector2(0f, 1f);
            titleRt.anchorMax = new Vector2(1f, 1f);
            titleRt.pivot = new Vector2(0f, 1f);
            titleRt.anchoredPosition = new Vector2(0f, -2f);
            titleRt.sizeDelta = new Vector2(0f, 36f);
            _titleTxt = MakeText(titleRt, "", _titleFont, 27, GoldCream, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Overflow, true, 16, 28, true);

            var accentRt = CreateRect(_headerCenterRt, "TitleAccent");
            accentRt.anchorMin = new Vector2(0f, 1f);
            accentRt.anchorMax = new Vector2(0f, 1f);
            accentRt.pivot = new Vector2(0f, 1f);
            accentRt.anchoredPosition = new Vector2(0f, -38f);
            accentRt.sizeDelta = new Vector2(210f, 2f);
            _titleAccentBar = accentRt.gameObject.AddComponent<Image>();
            _titleAccentBar.sprite = GetWhiteSprite();
            _titleAccentBar.color = GoldChampagne;
            _titleAccentBar.raycastTarget = false;

            var subRt = CreateRect(_headerCenterRt, "Subtitle");
            subRt.anchorMin = new Vector2(0f, 1f);
            subRt.anchorMax = new Vector2(1f, 1f);
            subRt.pivot = new Vector2(0f, 1f);
            subRt.anchoredPosition = new Vector2(0f, -43f);
            subRt.sizeDelta = new Vector2(0f, 28f);
            _subtitleTxt = MakeText(subRt, "", _bodyFont, 13, ParchmentText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 10, 13, true);

            _pillStripRt = CreateRect(_headerCenterRt, "PillStrip");
            _pillStripRt.anchorMin = new Vector2(0f, 0f);
            _pillStripRt.anchorMax = new Vector2(1f, 0f);
            _pillStripRt.pivot = new Vector2(0f, 0f);
            _pillStripRt.anchoredPosition = new Vector2(0f, 2f);
            _pillStripRt.sizeDelta = new Vector2(0f, 24f);
            var hlg = _pillStripRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = false;
            hlg.childControlHeight = false;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;

            _planetPillGo = CreatePill(_pillStripRt, "PlanetPill", ObsidianTileAlt, GoldBorderTint(0.55f), IvoryText, 128f, out _planetPillTxt);
            _durationPillGo = CreatePill(_pillStripRt, "DurationPill", ObsidianTile, ObsidianBorderSoft, ParchmentText, 76f, out _durationPillTxt);
            _modePillGo = CreatePill(_pillStripRt, "ModePill", ObsidianTileAlt, GoldChampagne, GoldBright, 132f, out _modePillTxt, out _modePillBg, out _modePillOutline);

            // Victory star strip inside pill strip
            _starStripRt = CreateRect(_pillStripRt, "StarStrip");
            _starStripRt.sizeDelta = new Vector2(78f, 24f);
            var starLe = _starStripRt.gameObject.AddComponent<LayoutElement>();
            starLe.preferredWidth = 78f;
            starLe.preferredHeight = 24f;
            for (int i = 0; i < 3; i++)
            {
                var srt = Place(CreateRect(_starStripRt, "Star" + i), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(12f + i * 26f, 0f), new Vector2(22f, 22f));
                var simg = srt.gameObject.AddComponent<Image>();
                simg.preserveAspect = true;
                simg.raycastTarget = false;
                _starImgs[i] = simg;
            }

            // Right Rank Block
            _rankBlockRt = CreateRect(_headerRt, "RankBlock");
            var rankBg = _rankBlockRt.gameObject.AddComponent<Image>();
            rankBg.sprite = GetWhiteSprite();
            rankBg.color = Hex(0x0E0C09, 0.86f);
            rankBg.raycastTarget = false;
            var rankOl = _rankBlockRt.gameObject.AddComponent<Outline>();
            rankOl.effectColor = ObsidianBorderSoft;
            rankOl.effectDistance = new Vector2(1f, -1f);

            var rGlowRt = Place(CreateRect(_rankBlockRt, "RankGlow"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 0f), new Vector2(74f, 74f));
            _rankGlow = rGlowRt.gameObject.AddComponent<Image>();
            _rankGlow.sprite = GetRadialGlowSprite();
            _rankGlow.color = WithAlpha(GoldBright, 0.16f);
            _rankGlow.raycastTarget = false;

            _rankEmblemRt = Place(CreateRect(_rankBlockRt, "RankEmblem"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(40f, 0f), new Vector2(68f, 68f));
            _rankEmblemImg = _rankEmblemRt.gameObject.AddComponent<Image>();
            _rankEmblemImg.preserveAspect = true;
            _rankEmblemImg.raycastTarget = false;

            var rankTextColRt = CreateRect(_rankBlockRt, "RankTextCol");
            Stretch(rankTextColRt, 80f, 5f, 8f, 5f);
            rankTextColRt.gameObject.AddComponent<RectMask2D>();
            var rankVlg = rankTextColRt.gameObject.AddComponent<VerticalLayoutGroup>();
            rankVlg.spacing = 1f;
            rankVlg.childAlignment = TextAnchor.MiddleLeft;
            rankVlg.childControlWidth = true;
            rankVlg.childControlHeight = false;
            rankVlg.childForceExpandWidth = true;
            rankVlg.childForceExpandHeight = false;

            var rHeadRt = CreateRect(rankTextColRt, "RankHeading");
            rHeadRt.sizeDelta = new Vector2(0f, 13f);
            var rHeadLe = rHeadRt.gameObject.AddComponent<LayoutElement>();
            rHeadLe.preferredHeight = 13f;
            _rankHeadingTxt = MakeText(rHeadRt, "", _bodyFont, 11, MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, true);

            var rLetRt = CreateRect(rankTextColRt, "RankLetter");
            rLetRt.sizeDelta = new Vector2(0f, 23f);
            var rLetLe = rLetRt.gameObject.AddComponent<LayoutElement>();
            rLetLe.preferredHeight = 23f;
            _rankLetterTxt = MakeText(rLetRt, "S", _titleFont, 24, GoldCream, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Overflow, true, 16, 26, true);

            var rDescRt = CreateRect(rankTextColRt, "RankDesc");
            rDescRt.sizeDelta = new Vector2(0f, 15f);
            var rDescLe = rDescRt.gameObject.AddComponent<LayoutElement>();
            rDescLe.preferredHeight = 15f;
            _rankDescTxt = MakeText(rDescRt, "", _bodyFont, 11, ParchmentText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, true);

            _rankScorePillGo = new GameObject("RankScorePill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            _rankScorePillGo.transform.SetParent(rankTextColRt, false);
            var rspRt = (RectTransform)_rankScorePillGo.transform;
            rspRt.sizeDelta = new Vector2(96f, 19f);
            var rspLe = _rankScorePillGo.GetComponent<LayoutElement>();
            rspLe.preferredHeight = 19f;
            var rspBg = _rankScorePillGo.GetComponent<Image>();
            rspBg.sprite = GetWhiteSprite();
            rspBg.color = ObsidianTileAlt;
            rspBg.raycastTarget = false;
            var rspOl = _rankScorePillGo.GetComponent<Outline>();
            rspOl.effectColor = GoldBorderTint(0.65f);
            rspOl.effectDistance = new Vector2(1f, -1f);
            var rspTxtRt = Stretch(CreateRect(rspRt, "Txt"), 4f, 0f, 4f, 0f);
            _rankScoreTxt = MakeText(rspTxtRt, "0 pts", _titleFont, 11, GoldBright, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);
        }

        private void BuildDividers()
        {
            _topDividerRt = CreateRect(_modalRoot, "TopDivider");
            _topDividerLine = _topDividerRt.gameObject.AddComponent<Image>();
            _topDividerLine.sprite = GetWhiteSprite();
            _topDividerLine.color = ObsidianHairline;
            _topDividerLine.raycastTarget = false;

            var diaRt = Place(CreateRect(_topDividerRt, "Diamond"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
            diaRt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            _topDividerDiamond = diaRt.gameObject.AddComponent<Image>();
            _topDividerDiamond.sprite = GetWhiteSprite();
            _topDividerDiamond.color = GoldChampagne;
            _topDividerDiamond.raycastTarget = false;

            _bottomDividerRt = CreateRect(_modalRoot, "BottomDivider");
            _bottomDividerLine = _bottomDividerRt.gameObject.AddComponent<Image>();
            _bottomDividerLine.sprite = GetWhiteSprite();
            _bottomDividerLine.color = ObsidianHairline;
            _bottomDividerLine.raycastTarget = false;
        }

        private void BuildLeftColumn()
        {
            _leftColRt = CreateRect(_modalRoot, "LeftColumn");

            // Section header
            _leftSectionHdrRt = CreateRect(_leftColRt, "LeftSectionHeader");
            var lhdrTxtRt = Stretch(CreateRect(_leftSectionHdrRt, "Txt"), 2f, 0f, 2f, 0f);
            _leftSectionTitleTxt = MakeText(lhdrTxtRt, "", _titleFont, 12, GoldChampagne, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Overflow, true, 9, 12, true);

            // 2x2 KPI Cards
            _kpiGridRt = CreateRect(_leftColRt, "KpiGrid");
            string[] kpiIcons = { IconArmyPath, IconGeneralPath, IconStarPath, IconWavePath };
            for (int i = 0; i < 4; i++)
            {
                var cardRt = CreateRect(_kpiGridRt, "KpiCard" + i);
                var bg = cardRt.gameObject.AddComponent<Image>();
                bg.sprite = GetWhiteSprite();
                bg.color = ObsidianTile;
                bg.raycastTarget = false;
                var ol = cardRt.gameObject.AddComponent<Outline>();
                ol.effectColor = ObsidianBorderSoft;
                ol.effectDistance = new Vector2(1f, -1f);

                var topBar = CreateRect(cardRt, "TopAccent");
                topBar.anchorMin = new Vector2(0f, 1f);
                topBar.anchorMax = new Vector2(1f, 1f);
                topBar.pivot = new Vector2(0.5f, 1f);
                topBar.anchoredPosition = Vector2.zero;
                topBar.sizeDelta = new Vector2(0f, 2f);
                var tbImg = topBar.gameObject.AddComponent<Image>();
                tbImg.sprite = GetWhiteSprite();
                tbImg.color = WithAlpha(GoldChampagne, 0.55f);
                tbImg.raycastTarget = false;

                var iconRt = Place(CreateRect(cardRt, "Icon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28f, 0f), new Vector2(32f, 32f));
                var iconImg = iconRt.gameObject.AddComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                SetImageSprite(iconImg, kpiIcons[i]);

                var lblRt = Place(CreateRect(cardRt, "Label"), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(52f, -10f), new Vector2(-60f, 18f));
                var lbl = MakeText(lblRt, "", _bodyFont, 11, MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Overflow, true, 8, 11, false);

                var valRt = Place(CreateRect(cardRt, "Value"), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(52f, -9f), new Vector2(-60f, -24f));
                var val = MakeText(valRt, "0", _titleFont, 21, IvoryText, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Overflow, true, 12, 22, true);

                _kpiCards[i] = cardRt;
                _kpiCardBgs[i] = bg;
                _kpiCardIcons[i] = iconImg;
                _kpiCardLabels[i] = lbl;
                _kpiCardValues[i] = val;
            }

            // 2x3 Tactical Telemetry Grid
            _telGridRt = CreateRect(_leftColRt, "TelemetryGrid");
            for (int i = 0; i < 6; i++)
            {
                var cellRt = CreateRect(_telGridRt, "TelCell" + i);
                cellRt.gameObject.AddComponent<RectMask2D>();
                var cbg = cellRt.gameObject.AddComponent<Image>();
                cbg.sprite = GetWhiteSprite();
                cbg.color = ObsidianPanel;
                cbg.raycastTarget = false;
                var col = cellRt.gameObject.AddComponent<Outline>();
                col.effectColor = ObsidianHairline;
                col.effectDistance = new Vector2(1f, -1f);

                var lblRt = CreateRect(cellRt, "Lbl");
                lblRt.anchorMin = new Vector2(0f, 0f);
                lblRt.anchorMax = new Vector2(1f, 1f);
                lblRt.pivot = new Vector2(0f, 0.5f);
                lblRt.offsetMin = new Vector2(8f, 2f);
                lblRt.offsetMax = new Vector2(-76f, -2f);
                var lbl = MakeText(lblRt, "", _bodyFont, 11, MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, false);

                var valRt = CreateRect(cellRt, "Val");
                valRt.anchorMin = new Vector2(1f, 0f);
                valRt.anchorMax = new Vector2(1f, 1f);
                valRt.pivot = new Vector2(1f, 0.5f);
                valRt.offsetMin = new Vector2(-72f, 2f);
                valRt.offsetMax = new Vector2(-8f, -2f);
                var val = MakeText(valRt, "0", _titleFont, 12, GoldBright, TextAnchor.MiddleRight, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 13, false);

                _telCells[i] = cellRt;
                _telLabels[i] = lbl;
                _telValues[i] = val;
            }

            // Progression Strip
            _progPanelRt = CreateRect(_leftColRt, "ProgressionPanel");
            _progPanelBg = _progPanelRt.gameObject.AddComponent<Image>();
            _progPanelBg.sprite = GetWhiteSprite();
            _progPanelBg.color = ObsidianPanel;
            _progPanelBg.raycastTarget = false;
            var pOl = _progPanelRt.gameObject.AddComponent<Outline>();
            pOl.effectColor = ObsidianBorderSoft;
            pOl.effectDistance = new Vector2(1f, -1f);

            var pHdrRt = Place(CreateRect(_progPanelRt, "Hdr"), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(10f, -6f), new Vector2(-20f, 16f));
            pHdrRt.gameObject.AddComponent<RectMask2D>();
            _progTitleTxt = MakeText(pHdrRt, "", _titleFont, 11, GoldChampagne, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, true);

            var pIconRt = Place(CreateRect(_progPanelRt, "XpIcon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, -1f), new Vector2(38f, 38f));
            _progIconImg = pIconRt.gameObject.AddComponent<Image>();
            _progIconImg.preserveAspect = true;
            _progIconImg.raycastTarget = false;
            SetImageSprite(_progIconImg, IconXpPath);

            var progRowRt = CreateRect(_progPanelRt, "ProgRewardsRow");
            progRowRt.anchorMin = new Vector2(0f, 0.5f);
            progRowRt.anchorMax = new Vector2(1f, 0.5f);
            progRowRt.pivot = new Vector2(0.5f, 0.5f);
            progRowRt.offsetMin = new Vector2(56f, -5f);
            progRowRt.offsetMax = new Vector2(-10f, 17f);
            progRowRt.gameObject.AddComponent<RectMask2D>();
            var progHlg = progRowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            progHlg.spacing = 8f;
            progHlg.childAlignment = TextAnchor.MiddleLeft;
            progHlg.childControlWidth = true;
            progHlg.childControlHeight = true;
            progHlg.childForceExpandWidth = false;
            progHlg.childForceExpandHeight = false;

            var xpRt = CreateRect(progRowRt, "XpText");
            var xpLe = xpRt.gameObject.AddComponent<LayoutElement>();
            xpLe.minWidth = 54f;
            xpLe.flexibleWidth = 1f;
            xpLe.preferredHeight = 22f;
            _progXpTxt = MakeText(xpRt, "+0 XP", _titleFont, 15, GoldCream, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 16, true);

            var jpRt = CreateRect(progRowRt, "JpText");
            var jpLe = jpRt.gameObject.AddComponent<LayoutElement>();
            jpLe.minWidth = 54f;
            jpLe.flexibleWidth = 1f;
            jpLe.preferredHeight = 22f;
            _progJpTxt = MakeText(jpRt, "+0 JP", _titleFont, 15, ParchmentText, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 16, true);

            _progLevelBadgeGo = new GameObject("LevelUpBadge", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            _progLevelBadgeGo.transform.SetParent(progRowRt, false);
            var lvRt = (RectTransform)_progLevelBadgeGo.transform;
            var lvLe = _progLevelBadgeGo.GetComponent<LayoutElement>();
            lvLe.minWidth = 78f;
            lvLe.preferredWidth = 104f;
            lvLe.flexibleWidth = 0f;
            lvLe.preferredHeight = 22f;
            var lvBg = _progLevelBadgeGo.GetComponent<Image>();
            lvBg.sprite = GetWhiteSprite();
            lvBg.color = EmeraldWell;
            lvBg.raycastTarget = false;
            var lvOl = _progLevelBadgeGo.GetComponent<Outline>();
            lvOl.effectColor = EmeraldBorder;
            lvOl.effectDistance = new Vector2(1f, -1f);
            var lvTxtRt = Stretch(CreateRect(lvRt, "Txt"), 4f, 0f, 4f, 0f);
            _progLevelBadgeTxt = MakeText(lvTxtRt, "", _titleFont, 11, EmeraldText, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            var pNoteRt = Place(CreateRect(_progPanelRt, "Note"), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 0f), new Vector2(56f, 5f), new Vector2(-66f, 26f));
            pNoteRt.gameObject.AddComponent<RectMask2D>();
            _progNoteTxt = MakeText(pNoteRt, "", _bodyFont, 11, SubtleText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, false);
        }

        private void BuildRightColumn()
        {
            _rightColRt = CreateRect(_modalRoot, "RightColumn");

            // Currency & Breakdown Panel
            _resPanelRt = CreateRect(_rightColRt, "ResourcesPanel");
            _resPanelBg = _resPanelRt.gameObject.AddComponent<Image>();
            _resPanelBg.sprite = GetWhiteSprite();
            _resPanelBg.color = ObsidianPanel;
            _resPanelBg.raycastTarget = false;
            var resOl = _resPanelRt.gameObject.AddComponent<Outline>();
            resOl.effectColor = ObsidianBorderSoft;
            resOl.effectDistance = new Vector2(1f, -1f);

            var resHdrRowRt = CreateRect(_resPanelRt, "ResHeaderRow");
            resHdrRowRt.anchorMin = new Vector2(0f, 1f);
            resHdrRowRt.anchorMax = new Vector2(1f, 1f);
            resHdrRowRt.pivot = new Vector2(0.5f, 1f);
            resHdrRowRt.offsetMin = new Vector2(12f, -25f);
            resHdrRowRt.offsetMax = new Vector2(-10f, -5f);
            resHdrRowRt.gameObject.AddComponent<RectMask2D>();
            var resHdrHlg = resHdrRowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            resHdrHlg.spacing = 8f;
            resHdrHlg.childAlignment = TextAnchor.MiddleLeft;
            resHdrHlg.childControlWidth = true;
            resHdrHlg.childControlHeight = true;
            resHdrHlg.childForceExpandWidth = false;
            resHdrHlg.childForceExpandHeight = false;

            var rHdrRt = CreateRect(resHdrRowRt, "Hdr");
            var rHdrLe = rHdrRt.gameObject.AddComponent<LayoutElement>();
            rHdrLe.minWidth = 96f;
            rHdrLe.flexibleWidth = 1f;
            rHdrLe.preferredHeight = 20f;
            _resSectionTitleTxt = MakeText(rHdrRt, "", _titleFont, 12, GoldChampagne, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 12, true);

            _passivePillGo = new GameObject("PassivePill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            _passivePillGo.transform.SetParent(resHdrRowRt, false);
            var ppRt = (RectTransform)_passivePillGo.transform;
            ppRt.sizeDelta = new Vector2(180f, 20f);
            var ppLe = _passivePillGo.GetComponent<LayoutElement>();
            ppLe.minWidth = 96f;
            ppLe.preferredWidth = 180f;
            ppLe.flexibleWidth = 0f;
            ppLe.preferredHeight = 20f;
            var ppBg = _passivePillGo.GetComponent<Image>();
            ppBg.sprite = GetWhiteSprite();
            ppBg.color = EmeraldWell;
            ppBg.raycastTarget = false;
            var ppOl = _passivePillGo.GetComponent<Outline>();
            ppOl.effectColor = EmeraldBorder;
            ppOl.effectDistance = new Vector2(1f, -1f);
            var ppTxtRt = Stretch(CreateRect(ppRt, "Txt"), 6f, 0f, 6f, 0f);
            _passivePillTxt = MakeText(ppTxtRt, "", _bodyFont, 11, EmeraldText, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            // Currency Tiles Row (Hero SOB left + 2x2 sub-resources right)
            _resTilesRowRt = CreateRect(_resPanelRt, "CurrencyTilesRow");

            _sobTileRt = CreateRect(_resTilesRowRt, "HeroSobTile");
            var sobBg = _sobTileRt.gameObject.AddComponent<Image>();
            sobBg.sprite = GetWhiteSprite();
            sobBg.color = ObsidianTileAlt;
            sobBg.raycastTarget = false;
            var sobOl = _sobTileRt.gameObject.AddComponent<Outline>();
            sobOl.effectColor = GoldChampagne;
            sobOl.effectDistance = new Vector2(1f, -1f);

            var sobGlowRt = Stretch(CreateRect(_sobTileRt, "Glow"), 2f, 2f, 2f, 2f);
            _sobTileGlow = sobGlowRt.gameObject.AddComponent<Image>();
            _sobTileGlow.sprite = GetWhiteSprite();
            _sobTileGlow.color = WithAlpha(GoldBright, 0.14f);
            _sobTileGlow.raycastTarget = false;

            var sobIconRt = Place(CreateRect(_sobTileRt, "Icon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(30f, 0f), new Vector2(44f, 44f));
            _sobTileIcon = sobIconRt.gameObject.AddComponent<Image>();
            _sobTileIcon.preserveAspect = true;
            _sobTileIcon.raycastTarget = false;
            SetImageSprite(_sobTileIcon, IconSovereignPath);

            var sobLblRt = Place(CreateRect(_sobTileRt, "Label"), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 1f), new Vector2(58f, -14f), new Vector2(-64f, 16f));
            sobLblRt.gameObject.AddComponent<RectMask2D>();
            _sobTileLabel = MakeText(sobLblRt, "", _bodyFont, 11, GoldChampagne, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, false);

            var sobValRt = Place(CreateRect(_sobTileRt, "Value"), new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(58f, -8f), new Vector2(-64f, -24f));
            _sobTileValue = MakeText(sobValRt, "+0", _titleFont, 22, GoldCream, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Overflow, true, 12, 24, true);

            _subResGridRt = CreateRect(_resTilesRowRt, "SubResGrid");
            string[] subIcons = { IconStardustPath, IconMetalPath, IconMineralPath, IconOrganicPath };
            for (int i = 0; i < 4; i++)
            {
                var rt = CreateRect(_subResGridRt, "SubRes" + i);
                var bg = rt.gameObject.AddComponent<Image>();
                bg.sprite = GetWhiteSprite();
                bg.color = ObsidianTile;
                bg.raycastTarget = false;
                var ol = rt.gameObject.AddComponent<Outline>();
                ol.effectColor = ObsidianHairline;
                ol.effectDistance = new Vector2(1f, -1f);

                var ir = Place(CreateRect(rt, "Icon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(18f, 0f), new Vector2(24f, 24f));
                var img = ir.gameObject.AddComponent<Image>();
                img.preserveAspect = true;
                img.raycastTarget = false;
                SetImageSprite(img, subIcons[i]);

                var lr = CreateRect(rt, "Label");
                lr.anchorMin = new Vector2(0f, 0f);
                lr.anchorMax = new Vector2(0.54f, 1f);
                lr.pivot = new Vector2(0f, 0.5f);
                lr.offsetMin = new Vector2(34f, 2f);
                lr.offsetMax = new Vector2(-2f, -2f);
                lr.gameObject.AddComponent<RectMask2D>();
                var lbl = MakeText(lr, "", _bodyFont, 11, MutedText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, false);

                var vr = CreateRect(rt, "Value");
                vr.anchorMin = new Vector2(0.56f, 0f);
                vr.anchorMax = new Vector2(1f, 1f);
                vr.pivot = new Vector2(1f, 0.5f);
                vr.offsetMin = new Vector2(0f, 2f);
                vr.offsetMax = new Vector2(-8f, -2f);
                vr.gameObject.AddComponent<RectMask2D>();
                var val = MakeText(vr, "+0", _titleFont, 13, IvoryText, TextAnchor.MiddleRight, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 13, false);

                _subResTiles[i] = rt;
                _subResIcons[i] = img;
                _subResLabels[i] = lbl;
                _subResValues[i] = val;
            }

            // Breakdown ScrollRect
            _breakdownScrollRt = CreateRect(_resPanelRt, "BreakdownScroll");
            var brkBg = _breakdownScrollRt.gameObject.AddComponent<Image>();
            brkBg.sprite = GetWhiteSprite();
            brkBg.color = Hex(0x090806, 0.72f);
            brkBg.raycastTarget = true;
            var brkMask = _breakdownScrollRt.gameObject.AddComponent<RectMask2D>();
            brkMask.enabled = true;

            _breakdownContentRt = CreateRect(_breakdownScrollRt, "Content");
            _breakdownContentRt.anchorMin = new Vector2(0f, 1f);
            _breakdownContentRt.anchorMax = new Vector2(1f, 1f);
            _breakdownContentRt.pivot = new Vector2(0.5f, 1f);
            _breakdownContentRt.anchoredPosition = Vector2.zero;
            _breakdownContentRt.sizeDelta = new Vector2(0f, 0f);

            var bvlg = _breakdownContentRt.gameObject.AddComponent<VerticalLayoutGroup>();
            bvlg.padding = new RectOffset(8, 8, 3, 3);
            bvlg.spacing = 2f;
            bvlg.childControlWidth = true;
            bvlg.childControlHeight = false;
            bvlg.childForceExpandWidth = true;
            bvlg.childForceExpandHeight = false;
            var bcsf = _breakdownContentRt.gameObject.AddComponent<ContentSizeFitter>();
            bcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _breakdownScroll = _breakdownScrollRt.gameObject.AddComponent<ScrollRect>();
            _breakdownScroll.viewport = _breakdownScrollRt;
            _breakdownScroll.content = _breakdownContentRt;
            _breakdownScroll.horizontal = false;
            _breakdownScroll.vertical = true;
            _breakdownScroll.movementType = ScrollRect.MovementType.Clamped;
            _breakdownScroll.scrollSensitivity = 20f;

            // War Spoils / Loot Panel
            _lootPanelRt = CreateRect(_rightColRt, "LootPanel");
            _lootPanelBg = _lootPanelRt.gameObject.AddComponent<Image>();
            _lootPanelBg.sprite = GetWhiteSprite();
            _lootPanelBg.color = ObsidianPanel;
            _lootPanelBg.raycastTarget = false;
            var lOl = _lootPanelRt.gameObject.AddComponent<Outline>();
            lOl.effectColor = ObsidianBorderSoft;
            lOl.effectDistance = new Vector2(1f, -1f);

            var lootHdrRowRt = CreateRect(_lootPanelRt, "LootHeaderRow");
            lootHdrRowRt.anchorMin = new Vector2(0f, 1f);
            lootHdrRowRt.anchorMax = new Vector2(1f, 1f);
            lootHdrRowRt.pivot = new Vector2(0.5f, 1f);
            lootHdrRowRt.offsetMin = new Vector2(12f, -25f);
            lootHdrRowRt.offsetMax = new Vector2(-10f, -5f);
            lootHdrRowRt.gameObject.AddComponent<RectMask2D>();
            var lootHdrHlg = lootHdrRowRt.gameObject.AddComponent<HorizontalLayoutGroup>();
            lootHdrHlg.spacing = 6f;
            lootHdrHlg.childAlignment = TextAnchor.MiddleLeft;
            lootHdrHlg.childControlWidth = true;
            lootHdrHlg.childControlHeight = true;
            lootHdrHlg.childForceExpandWidth = false;
            lootHdrHlg.childForceExpandHeight = false;

            var ltHdrRt = CreateRect(lootHdrRowRt, "Hdr");
            var ltHdrLe = ltHdrRt.gameObject.AddComponent<LayoutElement>();
            ltHdrLe.minWidth = 80f;
            ltHdrLe.flexibleWidth = 1f;
            ltHdrLe.preferredHeight = 20f;
            _lootTitleTxt = MakeText(ltHdrRt, "", _titleFont, 12, GoldChampagne, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 12, true);

            _lootCountPillGo = new GameObject("LootCountPill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            _lootCountPillGo.transform.SetParent(lootHdrRowRt, false);
            var lcRt = (RectTransform)_lootCountPillGo.transform;
            var lcLe = _lootCountPillGo.GetComponent<LayoutElement>();
            lcLe.minWidth = 68f;
            lcLe.preferredWidth = 84f;
            lcLe.flexibleWidth = 0f;
            lcLe.preferredHeight = 20f;
            var lcBg = _lootCountPillGo.GetComponent<Image>();
            lcBg.sprite = GetWhiteSprite();
            lcBg.color = ObsidianTileAlt;
            lcBg.raycastTarget = false;
            var lcOl = _lootCountPillGo.GetComponent<Outline>();
            lcOl.effectColor = ObsidianBorderSoft;
            lcOl.effectDistance = new Vector2(1f, -1f);
            _lootCountTxt = MakeText(Stretch(CreateRect(lcRt, "Txt"), 4f, 0f, 4f, 0f), "", _bodyFont, 11, ParchmentText, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            _lootStatusPillGo = new GameObject("LootStatusPill", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            _lootStatusPillGo.transform.SetParent(lootHdrRowRt, false);
            var lsRt = (RectTransform)_lootStatusPillGo.transform;
            var lsLe = _lootStatusPillGo.GetComponent<LayoutElement>();
            lsLe.minWidth = 76f;
            lsLe.preferredWidth = 98f;
            lsLe.flexibleWidth = 0f;
            lsLe.preferredHeight = 20f;
            _lootStatusPillBg = _lootStatusPillGo.GetComponent<Image>();
            _lootStatusPillBg.sprite = GetWhiteSprite();
            _lootStatusPillBg.color = EmeraldWell;
            _lootStatusPillBg.raycastTarget = false;
            _lootStatusPillOutline = _lootStatusPillGo.GetComponent<Outline>();
            _lootStatusPillOutline.effectColor = EmeraldBorder;
            _lootStatusPillOutline.effectDistance = new Vector2(1f, -1f);
            _lootStatusTxt = MakeText(Stretch(CreateRect(lsRt, "Txt"), 4f, 0f, 4f, 0f), "", _titleFont, 11, EmeraldText, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            // Overflow warning banner
            _overflowBannerRt = CreateRect(_lootPanelRt, "OverflowBanner");
            var ovBg = _overflowBannerRt.gameObject.AddComponent<Image>();
            ovBg.sprite = GetWhiteSprite();
            ovBg.color = OverflowWell;
            ovBg.raycastTarget = false;
            var ovOl = _overflowBannerRt.gameObject.AddComponent<Outline>();
            ovOl.effectColor = OverflowBorder;
            ovOl.effectDistance = new Vector2(1f, -1f);
            var ovIconRt = Place(CreateRect(_overflowBannerRt, "Icon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(16f, 0f), new Vector2(18f, 18f));
            var ovIconImg = ovIconRt.gameObject.AddComponent<Image>();
            ovIconImg.preserveAspect = true;
            ovIconImg.raycastTarget = false;
            SetImageSprite(ovIconImg, IconWarningPath);
            var ovTxtRt = Stretch(CreateRect(_overflowBannerRt, "Txt"), 32f, 2f, 8f, 2f);
            _overflowTxt = MakeText(ovTxtRt, "", _bodyFont, 10, GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 8, 11, false);
            _overflowBannerRt.gameObject.SetActive(false);

            // Scrollable loot grid
            _lootScrollRt = CreateRect(_lootPanelRt, "LootScroll");
            var lscrBg = _lootScrollRt.gameObject.AddComponent<Image>();
            lscrBg.sprite = GetWhiteSprite();
            lscrBg.color = Hex(0x090806, 0.72f);
            lscrBg.raycastTarget = true;
            _lootScrollRt.gameObject.AddComponent<RectMask2D>();

            _lootContentRt = CreateRect(_lootScrollRt, "LootContent");
            _lootContentRt.anchorMin = new Vector2(0f, 1f);
            _lootContentRt.anchorMax = new Vector2(1f, 1f);
            _lootContentRt.pivot = new Vector2(0.5f, 1f);
            _lootContentRt.anchoredPosition = Vector2.zero;
            _lootContentRt.sizeDelta = new Vector2(0f, 0f);

            _lootGrid = _lootContentRt.gameObject.AddComponent<GridLayoutGroup>();
            _lootGrid.cellSize = new Vector2(LootCardWidth, LootCardHeight);
            _lootGrid.spacing = new Vector2(8f, 8f);
            _lootGrid.padding = new RectOffset(8, 8, 8, 8);
            _lootGrid.startCorner = GridLayoutGroup.Corner.UpperLeft;
            _lootGrid.startAxis = GridLayoutGroup.Axis.Horizontal;
            _lootGrid.childAlignment = TextAnchor.UpperLeft;
            _lootGrid.constraint = GridLayoutGroup.Constraint.Flexible;
            var lcsf = _lootContentRt.gameObject.AddComponent<ContentSizeFitter>();
            lcsf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _lootScroll = _lootScrollRt.gameObject.AddComponent<ScrollRect>();
            _lootScroll.viewport = _lootScrollRt;
            _lootScroll.content = _lootContentRt;
            _lootScroll.horizontal = false;
            _lootScroll.vertical = true;
            _lootScroll.movementType = ScrollRect.MovementType.Clamped;
            _lootScroll.scrollSensitivity = 28f;

            // Empty state panel
            _lootEmptyRt = CreateRect(_lootPanelRt, "LootEmptyState");
            var empIconRt = Place(CreateRect(_lootEmptyRt, "Icon"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 18f), new Vector2(40f, 40f));
            _lootEmptyIcon = empIconRt.gameObject.AddComponent<Image>();
            _lootEmptyIcon.preserveAspect = true;
            _lootEmptyIcon.raycastTarget = false;
            _lootEmptyIcon.color = new Color(1f, 1f, 1f, 0.45f);
            var empTxtRt = Place(CreateRect(_lootEmptyRt, "Txt"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -22f), new Vector2(360f, 40f));
            _lootEmptyTxt = MakeText(empTxtRt, "", _bodyFont, 12, MutedText, TextAnchor.MiddleCenter, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 10, 13, false);
            _lootEmptyRt.gameObject.SetActive(false);
        }

        private void BuildFooter()
        {
            _footerRt = CreateRect(_modalRoot, "FooterBar");

            var hintRt = Place(CreateRect(_footerRt, "Hint"), new Vector2(0f, 0.5f), new Vector2(0.305f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(0f, 40f));
            _footerHintTxt = MakeText(hintRt, "", _bodyFont, 11, SubtleText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 8, 11, false);

            _footerBtnRowRt = Place(CreateRect(_footerRt, "ButtonRow"), new Vector2(0.32f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), Vector2.zero, Vector2.zero);
        }

        private void BuildTooltip()
        {
            _tooltipRt = CreateRect(_overlayRoot, "FloatingItemTooltip");
            _tooltipRt.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipRt.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipRt.pivot = new Vector2(0f, 1f);
            _tooltipRt.sizeDelta = new Vector2(TooltipWidth, 180f);

            _tooltipBg = _tooltipRt.gameObject.AddComponent<Image>();
            _tooltipBg.sprite = GetWhiteSprite();
            _tooltipBg.color = ObsidianTooltip;
            _tooltipBg.raycastTarget = false;
            _tooltipOutline = _tooltipRt.gameObject.AddComponent<Outline>();
            _tooltipOutline.effectColor = GoldChampagne;
            _tooltipOutline.effectDistance = new Vector2(1.5f, -1.5f);

            var stripeRt = CreateRect(_tooltipRt, "TopStripe");
            stripeRt.anchorMin = new Vector2(0f, 1f);
            stripeRt.anchorMax = new Vector2(1f, 1f);
            stripeRt.pivot = new Vector2(0.5f, 1f);
            stripeRt.anchoredPosition = Vector2.zero;
            stripeRt.sizeDelta = new Vector2(0f, 3f);
            _tooltipTopStripe = stripeRt.gameObject.AddComponent<Image>();
            _tooltipTopStripe.sprite = GetWhiteSprite();
            _tooltipTopStripe.color = GoldChampagne;
            _tooltipTopStripe.raycastTarget = false;

            _tooltipBodyRt = CreateRect(_tooltipRt, "Body");
            _tooltipBodyRt.anchorMin = new Vector2(0f, 1f);
            _tooltipBodyRt.anchorMax = new Vector2(1f, 1f);
            _tooltipBodyRt.pivot = new Vector2(0.5f, 1f);
            _tooltipBodyRt.anchoredPosition = new Vector2(0f, -3f);
            _tooltipBodyRt.sizeDelta = new Vector2(0f, 0f);

            var vlg = _tooltipBodyRt.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset((int)TooltipPadding, (int)TooltipPadding, 10, 10);
            vlg.spacing = 4f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            var csf = _tooltipBodyRt.gameObject.AddComponent<ContentSizeFitter>();
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _tooltipTitleTxt = CreateTooltipText(_tooltipBodyRt, "Title", _titleFont, 14, GoldCream, FontStyle.Bold);
            _tooltipMetaTxt = CreateTooltipText(_tooltipBodyRt, "Meta", _bodyFont, 10, MutedText, FontStyle.Normal);

            // Sell value row with coin PNG
            _tooltipValueRowGo = new GameObject("ValueRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _tooltipValueRowGo.transform.SetParent(_tooltipBodyRt, false);
            var vrHlg = _tooltipValueRowGo.GetComponent<HorizontalLayoutGroup>();
            vrHlg.spacing = 5f;
            vrHlg.childAlignment = TextAnchor.MiddleLeft;
            vrHlg.childControlWidth = true;
            vrHlg.childControlHeight = true;
            vrHlg.childForceExpandWidth = false;
            vrHlg.childForceExpandHeight = false;
            var vrLe = _tooltipValueRowGo.AddComponent<LayoutElement>();
            vrLe.preferredHeight = 16f;
            var vcRt = CreateRect(_tooltipValueRowGo.transform, "Coin");
            vcRt.sizeDelta = new Vector2(14f, 14f);
            var vcLe = vcRt.gameObject.AddComponent<LayoutElement>();
            vcLe.minWidth = 14f;
            vcLe.preferredWidth = 14f;
            vcLe.minHeight = 14f;
            vcLe.preferredHeight = 14f;
            vcLe.flexibleWidth = 0f;
            _tooltipCoinIcon = vcRt.gameObject.AddComponent<Image>();
            _tooltipCoinIcon.preserveAspect = true;
            _tooltipCoinIcon.raycastTarget = false;
            SetImageSprite(_tooltipCoinIcon, IconSovereignPath);
            var vtRt = CreateRect(_tooltipValueRowGo.transform, "Txt");
            vtRt.sizeDelta = new Vector2(240f, 16f);
            var vtLe = vtRt.gameObject.AddComponent<LayoutElement>();
            vtLe.flexibleWidth = 1f;
            vtLe.minHeight = 16f;
            _tooltipValueTxt = MakeText(vtRt, "", _bodyFont, 11, GoldBright, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            // Equipped comparison banner
            _tooltipCompareBannerGo = new GameObject("CompareBanner", typeof(RectTransform), typeof(Image), typeof(Outline), typeof(HorizontalLayoutGroup), typeof(RectMask2D));
            _tooltipCompareBannerGo.transform.SetParent(_tooltipBodyRt, false);
            _tooltipCompareBg = _tooltipCompareBannerGo.GetComponent<Image>();
            _tooltipCompareBg.sprite = GetWhiteSprite();
            _tooltipCompareBg.color = ObsidianTile;
            _tooltipCompareBg.raycastTarget = false;
            _tooltipCompareOutline = _tooltipCompareBannerGo.GetComponent<Outline>();
            _tooltipCompareOutline.effectColor = EmeraldBorder;
            _tooltipCompareOutline.effectDistance = new Vector2(1f, -1f);
            var cbHlg = _tooltipCompareBannerGo.GetComponent<HorizontalLayoutGroup>();
            cbHlg.padding = new RectOffset(6, 6, 4, 4);
            cbHlg.spacing = 6f;
            cbHlg.childAlignment = TextAnchor.MiddleLeft;
            cbHlg.childControlWidth = true;
            cbHlg.childControlHeight = true;
            cbHlg.childForceExpandWidth = false;
            cbHlg.childForceExpandHeight = false;
            var cbLe = _tooltipCompareBannerGo.AddComponent<LayoutElement>();
            cbLe.minHeight = 26f;
            cbLe.flexibleHeight = 0f;
            var ciRt = CreateRect(_tooltipCompareBannerGo.transform, "Icon");
            ciRt.sizeDelta = new Vector2(16f, 16f);
            var ciLe = ciRt.gameObject.AddComponent<LayoutElement>();
            ciLe.minWidth = 16f;
            ciLe.preferredWidth = 16f;
            ciLe.minHeight = 16f;
            ciLe.preferredHeight = 16f;
            ciLe.flexibleWidth = 0f;
            _tooltipCompareIcon = ciRt.gameObject.AddComponent<Image>();
            _tooltipCompareIcon.preserveAspect = true;
            _tooltipCompareIcon.raycastTarget = false;
            var ctRt = CreateRect(_tooltipCompareBannerGo.transform, "Txt");
            var ctLe = ctRt.gameObject.AddComponent<LayoutElement>();
            ctLe.preferredWidth = 248f;
            ctLe.flexibleWidth = 1f;
            ctLe.minHeight = 18f;
            _tooltipCompareTxt = MakeText(ctRt, "", _bodyFont, 11, EmeraldText, TextAnchor.MiddleLeft, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            // Stat lines container
            _tooltipStatsRt = CreateRect(_tooltipBodyRt, "Stats");
            var svlg = _tooltipStatsRt.gameObject.AddComponent<VerticalLayoutGroup>();
            svlg.spacing = 2f;
            svlg.childControlWidth = true;
            svlg.childControlHeight = true;
            svlg.childForceExpandWidth = true;
            svlg.childForceExpandHeight = false;

            _tooltipDescTxt = CreateTooltipText(_tooltipBodyRt, "Desc", _bodyFont, 11, ParchmentText, FontStyle.Normal);
            _tooltipExtraTxt = CreateTooltipText(_tooltipBodyRt, "Extra", _bodyFont, 11, GoldChampagne, FontStyle.Italic);

            _tooltipRt.gameObject.SetActive(false);
        }

        // -- Responsive Layout Math ------------------------------------------------------

        private void ApplyResponsiveLayout(bool force)
        {
            if (_overlayRoot == null || _modalRoot == null) return;
            float rootW = _overlayRoot.rect.width;
            float rootH = _overlayRoot.rect.height;
            if (rootW < 100f || rootH < 100f)
            {
                rootW = Screen.width > 100 ? Screen.width : 1280f;
                rootH = Screen.height > 100 ? Screen.height : 720f;
            }
            if (!force && Mathf.Abs(rootW - _lastLayoutW) <= 1f && Mathf.Abs(rootH - _lastLayoutH) <= 1f) return;
            _lastLayoutW = rootW;
            _lastLayoutH = rootH;

            float modalW = Mathf.Clamp(rootW - 44f, 640f, 1080f);
            float modalH = Mathf.Clamp(rootH - 36f, 440f, 660f);
            _modalRoot.sizeDelta = new Vector2(modalW, modalH);

            // Recompute 9-slice ppum on resize so corner ornaments never squash
            if (_modalFrameOverlay != null && _modalFrameOverlay.sprite != null)
            {
                float targetCorner = Mathf.Clamp(modalH * 0.095f, 44f, 64f);
                _modalFrameOverlay.pixelsPerUnitMultiplier = ComputePpum(_activeFrameBorder, targetCorner, modalW, modalH);
            }

            float padX = modalW >= 920f ? 32f : 22f;
            float padTop = modalH >= 580f ? 26f : 18f;
            float padBot = modalH >= 580f ? 24f : 16f;
            float innerW = modalW - padX * 2f;

            // Header
            float headerH = modalH >= 580f ? 102f : 88f;
            PlaceTopStretch(_headerRt, padX, padTop, innerW, headerH);
            float rankW = modalW >= 920f ? 216f : 192f;
            Place(_rankBlockRt, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(1f, 0.5f), new Vector2(0f, 0f), new Vector2(rankW, -4f));
            ApplyHeaderCrestLayout(rankW);

            // Top divider
            float topDivY = padTop + headerH + 6f;
            PlaceTopStretch(_topDividerRt, padX, topDivY, innerW, 2f);

            // Footer
            float footerH = modalH >= 580f ? 52f : 44f;
            PlaceBottomStretch(_footerRt, padX, padBot, innerW, footerH);
            float botDivY = padBot + footerH + 6f;
            PlaceBottomStretch(_bottomDividerRt, padX, botDivY, innerW, 2f);

            // 2-Column Body (42% / 58%)
            float bodyTop = topDivY + 10f;
            float bodyBot = botDivY + 10f;
            float bodyH = Mathf.Max(220f, modalH - bodyTop - bodyBot);
            float colGap = 14f;
            float leftW = Mathf.Floor((innerW - colGap) * 0.42f);
            float rightW = innerW - colGap - leftW;

            PlaceTopStretch(_leftColRt, padX, bodyTop, leftW, bodyH);
            PlaceTopStretch(_rightColRt, padX + leftW + colGap, bodyTop, rightW, bodyH);

            // Left column internals
            float lHdrH = 18f;
            PlaceTopStretch(_leftSectionHdrRt, 0f, 0f, leftW, lHdrH);
            float lAvail = bodyH - lHdrH - 6f;
            float progH = Mathf.Clamp(lAvail * 0.27f, 82f, 110f);
            float telH = Mathf.Clamp(lAvail * 0.32f, 94f, 128f);
            float kpiH = Mathf.Max(90f, lAvail - progH - telH - 16f);

            PlaceTopStretch(_kpiGridRt, 0f, lHdrH + 4f, leftW, kpiH);
            float kGap = 8f;
            float kw = (leftW - kGap) * 0.5f;
            float kh = (kpiH - kGap) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Place(_kpiCards[i], new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(col * (kw + kGap), -(row * (kh + kGap))), new Vector2(kw, kh));
            }

            float telTop = lHdrH + 4f + kpiH + 8f;
            PlaceTopStretch(_telGridRt, 0f, telTop, leftW, telH);
            float tGap = 6f;
            float tw = (leftW - tGap) * 0.5f;
            float th = (telH - tGap * 2f) / 3f;
            for (int i = 0; i < 6; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Place(_telCells[i], new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(col * (tw + tGap), -(row * (th + tGap))), new Vector2(tw, th));
            }

            PlaceBottomStretch(_progPanelRt, 0f, 0f, leftW, progH);

            // Right column internals
            float resH = Mathf.Clamp(bodyH * 0.43f, 148f, 186f);
            float lootGap = 10f;
            float lootH = Mathf.Max(140f, bodyH - resH - lootGap);

            PlaceTopStretch(_resPanelRt, 0f, 0f, rightW, resH);
            float resRowY = 28f;
            float resRowH = Mathf.Clamp(resH * 0.42f, 64f, 78f);
            PlaceTopStretch(_resTilesRowRt, 10f, resRowY, rightW - 20f, resRowH);
            float rowInnerW = rightW - 20f;
            float sobW = Mathf.Clamp(rowInnerW * 0.34f, 148f, 198f);
            float subW = rowInnerW - sobW - 8f;
            Place(_sobTileRt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(sobW, 0f));
            Place(_subResGridRt, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(0f, 0.5f), new Vector2(sobW + 8f, 0f), new Vector2(subW, 0f));
            float sgGap = 6f;
            float sw = (subW - sgGap) * 0.5f;
            float sh = (resRowH - sgGap) * 0.5f;
            for (int i = 0; i < 4; i++)
            {
                int col = i % 2;
                int row = i / 2;
                Place(_subResTiles[i], new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(col * (sw + sgGap), -(row * (sh + sgGap))), new Vector2(sw, sh));
            }

            float brkTop = resRowY + resRowH + 6f;
            float brkH = Mathf.Max(28f, resH - brkTop - 8f);
            PlaceTopStretch(_breakdownScrollRt, 10f, brkTop, rightW - 20f, brkH);

            PlaceBottomStretch(_lootPanelRt, 0f, 0f, rightW, lootH);
            float lootBodyTop = 30f;
            if (_overflowBannerRt != null && _overflowBannerRt.gameObject.activeSelf)
            {
                PlaceTopStretch(_overflowBannerRt, 10f, lootBodyTop, rightW - 20f, 28f);
                lootBodyTop += 34f;
            }
            float lootScrollH = Mathf.Max(60f, lootH - lootBodyTop - 10f);
            PlaceTopStretch(_lootScrollRt, 10f, lootBodyTop, rightW - 20f, lootScrollH);
            PlaceTopStretch(_lootEmptyRt, 10f, lootBodyTop, rightW - 20f, lootScrollH);

            LayoutFooterButtons(footerH);
        }

        private void ApplyHeaderCrestLayout(float rankW)
        {
            if (_crestImg != null)
            {
                var crestRt = _crestImg.rectTransform;
                if (_isVictoryCrest)
                    Place(crestRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(120f, 48f));
                else
                    Place(crestRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(68f, 68f));
            }
            if (_crestGlow != null)
            {
                var glowRt = _crestGlow.rectTransform;
                if (_isVictoryCrest)
                    Place(glowRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(62f, 0f), new Vector2(148f, 84f));
                else
                    Place(glowRt, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(36f, 0f), new Vector2(92f, 92f));
            }
            if (_headerCenterRt != null)
            {
                float crestLeft = _isVictoryCrest ? 134f : 82f;
                Place(_headerCenterRt, new Vector2(0f, 0f), new Vector2(1f, 1f), new Vector2(0f, 0.5f), new Vector2(crestLeft, 0f), new Vector2(-(crestLeft + rankW + 12f), 0f));
            }
        }

        // -- Populate Data & Theme -------------------------------------------------------

        private void ExtractTargets(SquadOutcomeScreenViewModel vm)
        {
            var t = vm.Telemetry;
            var b = vm.LootBundle;
            _targetKills = t != null ? Math.Max(0, t.Kills) : 0;
            _targetLosses = t != null ? Math.Max(0, t.Losses) : 0;
            _targetGenerals = t != null ? Math.Max(0, t.GeneralsDefeated) : 0;
            _targetRelaysHeld = t != null ? Math.Max(0, t.RelaysHeldAtEnd) : 0;
            _targetRelaysCaptured = t != null ? Math.Max(0, t.RelaysCaptured) : 0;
            _targetCamps = t != null ? Math.Max(0, t.CampsCleared) : 0;
            _targetStructures = t != null ? Math.Max(0, t.StructuresBuilt) : 0;
            _targetTroops = t != null ? Math.Max(0, t.TroopsTrained) : 0;
            _targetCreeps = t != null ? Math.Max(0, t.CreepsKilled) : 0;
            _targetWaves = t != null ? Math.Max(0, t.WavesDispatched) : 0;
            _targetSupplyPeak = t != null ? Math.Max(0, t.PeakSupplyUsed) : 0;
            _targetEconGathered = t != null ? Math.Max(0, t.MetalsGathered + t.MineralsGathered + t.OrganicGathered) : 0;
            _targetDuration = t != null ? Mathf.Max(0f, t.DurationSeconds) : 0f;

            _targetXp = b != null ? Math.Max(0, b.HeroXpAwarded) : 0;
            _targetJp = b != null ? Math.Max(0, b.HeroJpAwarded) : 0;
            _targetRank = b != null ? b.Rank : SquadMatchRank.D;
            _targetRankScore = b != null ? Math.Max(0, b.RankScore) : 0;
            _targetStars = vm.Outcome == SquadMatchOutcomeKind.Victory ? Mathf.Clamp(b != null ? b.Stars : 1, 1, 3) : 0;

            _targetSob = Math.Max(0, vm.RewardSovereigns);
            _targetDust = Math.Max(0, vm.RewardCrystalDust);
            _targetMetals = Math.Max(0, vm.RewardMetals);
            _targetMinerals = Math.Max(0, vm.RewardMinerals);
            _targetOrganic = Math.Max(0, vm.RewardOrganic);
        }

        private void ApplyOutcomeTheme(SquadOutcomeScreenViewModel vm)
        {
            string bgPath;
            string framePath;
            string crestPath;
            Color frameTint = Color.white;
            Color topVeil;
            Color botVeil = Hex(0x060606, 0.88f);
            Color baseBg;
            Color titleColor;
            Color pillBg;
            Color pillOutline;
            Color pillTxt;

            switch (vm.Outcome)
            {
                case SquadMatchOutcomeKind.Victory:
                    bgPath = BgVictoryPath;
                    framePath = FrameAnuPath;
                    _activeFrameBorder = ModalAnuBorder;
                    crestPath = CrestVictoryPath;
                    topVeil = VictoryVeilTint;
                    baseBg = ObsidianShell;
                    _activeAccentColor = GoldChampagne;
                    _activeGlowColor = GoldBright;
                    titleColor = GoldCream;
                    pillBg = EmeraldWell;
                    pillOutline = EmeraldBorder;
                    pillTxt = EmeraldText;
                    break;
                case SquadMatchOutcomeKind.Defeat:
                    bgPath = BgDefeatPath;
                    framePath = FrameArchonPath;
                    _activeFrameBorder = ModalArchonBorder;
                    crestPath = CrestDefeatPath;
                    topVeil = DefeatVeilTint;
                    baseBg = DefeatWell;
                    _activeAccentColor = CrimsonAccent;
                    _activeGlowColor = CrimsonRose;
                    titleColor = CrimsonRose;
                    pillBg = DefeatWell;
                    pillOutline = CrimsonAccent;
                    pillTxt = CrimsonRose;
                    break;
                case SquadMatchOutcomeKind.Draw:
                    bgPath = BgWarRoomPath;
                    framePath = FrameAnuPath;
                    _activeFrameBorder = ModalAnuBorder;
                    frameTint = BronzeDraw;
                    crestPath = CrestDrawPath;
                    topVeil = DrawVeilTint;
                    baseBg = DrawWell;
                    _activeAccentColor = BronzeDraw;
                    _activeGlowColor = BronzeDraw;
                    titleColor = BronzeDraw;
                    pillBg = DrawWell;
                    pillOutline = BronzeDraw;
                    pillTxt = ParchmentText;
                    break;
                default: // Surrender
                    bgPath = BgDefeatPath;
                    framePath = FrameArchonPath;
                    _activeFrameBorder = ModalArchonBorder;
                    frameTint = AshCrimson;
                    crestPath = CrestDefeatPath;
                    topVeil = SurrenderVeilTint;
                    baseBg = SurrenderWell;
                    _activeAccentColor = AshCrimson;
                    _activeGlowColor = AshCrimson;
                    titleColor = Hex(0xD89BA5, 1f);
                    pillBg = SurrenderWell;
                    pillOutline = AshCrimson;
                    pillTxt = Hex(0xD89BA5, 1f);
                    break;
            }

            _modalBaseBg.color = baseBg;
            _artVeilTop.color = topVeil;
            _artVeilBottom.color = botVeil;
            _titleTxt.color = titleColor;
            _titleAccentBar.color = _activeAccentColor;
            _topDividerDiamond.color = _activeAccentColor;
            _modePillBg.color = pillBg;
            _modePillOutline.effectColor = pillOutline;
            _modePillTxt.color = pillTxt;

            SetImageSprite(_artImage, bgPath, BgWarRoomPath);
            _artImage.color = vm.Outcome == SquadMatchOutcomeKind.Surrender
                ? new Color(0.68f, 0.56f, 0.58f, 0.36f)
                : new Color(1f, 1f, 1f, vm.Outcome == SquadMatchOutcomeKind.Victory ? 0.44f : 0.36f);

            SetImageSprite(_crestImg, crestPath);
            _crestImg.color = vm.Outcome == SquadMatchOutcomeKind.Draw ? BronzeDraw : Color.white;
            _isVictoryCrest = vm.Outcome == SquadMatchOutcomeKind.Victory;
            ApplyHeaderCrestLayout((_modalRoot != null && _modalRoot.sizeDelta.x >= 920f) ? 216f : 192f);

            var frameSprite = LoadSlicedSprite(framePath, _activeFrameBorder) ?? LoadSlicedSprite(FrameAnuPath, ModalAnuBorder);
            if (_modalFrameOverlay != null)
            {
                _modalFrameOverlay.sprite = frameSprite;
                _modalFrameOverlay.color = new Color(frameTint.r, frameTint.g, frameTint.b, 0.94f);
                _modalFrameOverlay.enabled = frameSprite != null;
            }

            for (int i = 0; i < 4; i++)
            {
                var ol = _kpiCards[i].GetComponent<Outline>();
                if (ol != null) ol.effectColor = WithAlpha(_activeAccentColor, 0.42f);
                var tb = _kpiCards[i].Find("TopAccent")?.GetComponent<Image>();
                if (tb != null) tb.color = WithAlpha(_activeAccentColor, 0.72f);
            }
        }

        private void PopulateHeader(SquadOutcomeScreenViewModel vm)
        {
            string fallbackTitle = vm.Outcome == SquadMatchOutcomeKind.Draw
                ? Loc("end.draw_title", "DRAW", "EMPATE")
                : vm.Outcome == SquadMatchOutcomeKind.Surrender
                    ? Loc("end.surrender_title", "SURRENDER", "RENDIÇÃO")
                    : vm.Outcome == SquadMatchOutcomeKind.Victory
                        ? Loc("modal.victory", "VICTORY", "VITÓRIA")
                        : Loc("modal.defeat", "DEFEAT", "DERROTA");
            _titleTxt.text = (string.IsNullOrEmpty(vm.Title) ? fallbackTitle : vm.Title).ToUpperInvariant();

            string fallbackSub = vm.Outcome == SquadMatchOutcomeKind.Draw
                ? Loc("end.draw_subtitle", "Neither citadel survived the clash.", "Nenhuma cidadela resistiu ao confronto.")
                : vm.Outcome == SquadMatchOutcomeKind.Surrender
                    ? Loc("end.surrender_subtitle", "You withdrew before battle ended.", "Você retirou suas forças antes do fim.")
                    : "";
            _subtitleTxt.text = string.IsNullOrEmpty(vm.Subtitle) ? fallbackSub : vm.Subtitle;

            // Planet pill
            string planet = !string.IsNullOrEmpty(vm.PlanetName)
                ? vm.PlanetName
                : (vm.Telemetry != null && !string.IsNullOrEmpty(vm.Telemetry.PlanetNamePt) ? vm.Telemetry.PlanetNamePt : "");
            _planetPillGo.SetActive(!string.IsNullOrEmpty(planet));
            _planetPillTxt.text = planet;
            ResizePillWidth(_planetPillGo, planet, 90f, 220f);

            // Duration pill
            _durationPillGo.SetActive(true);
            string durStr = FormatDuration(_targetDuration);
            _durationPillTxt.text = durStr;
            ResizePillWidth(_durationPillGo, durStr, 62f, 96f);

            // Mode badge pill
            _modePillGo.SetActive(!string.IsNullOrEmpty(vm.ModeBadge));
            _modePillTxt.text = vm.ModeBadge ?? "";
            ResizePillWidth(_modePillGo, vm.ModeBadge ?? "", 88f, 210f);

            // Victory stars (1..3)
            bool showStars = vm.Outcome == SquadMatchOutcomeKind.Victory;
            _starStripRt.gameObject.SetActive(showStars);
            if (showStars)
            {
                for (int i = 0; i < 3; i++)
                    SetImageSprite(_starImgs[i], i < _targetStars ? StarActivePath : StarIdlePath);
            }

            // Rank emblem
            int tier = Mathf.Clamp(SquadConquestLootCatalog.RankToEmblemTier(_targetRank), 1, 5);
            SetImageSprite(_rankEmblemImg, RankEmblemPaths[tier - 1]);
            _rankHeadingTxt.text = Loc("end.rank_label", "Rank", "Classificação").ToUpperInvariant();
            _rankLetterTxt.text = _targetRank.ToString();
            _rankLetterTxt.color = tier >= 5 ? GoldCream : tier >= 4 ? GoldBright : tier >= 3 ? GoldChampagne : ParchmentText;
            _rankDescTxt.text = GetRankDesc(_targetRank);
        }

        private void PopulateStaticLabels(SquadOutcomeScreenViewModel vm)
        {
            _leftSectionTitleTxt.text = Loc("end.section_battle_report", "BATTLE REPORT", "RELATÓRIO DE BATALHA");

            _kpiCardLabels[0].text = Loc("end.stat_kills", "Kills", "Abates") + " / " + Loc("end.stat_losses", "Losses", "Perdas");
            _kpiCardLabels[1].text = Loc("end.stat_generals", "Archon Generals", "Generais Arcondes");
            _kpiCardLabels[2].text = Loc("end.stat_relays", "Relays", "Relés");
            _kpiCardLabels[3].text = Loc("end.stat_camps", "Camps Cleared", "Acampamentos") + " / " + Loc("end.stat_structures", "Structures", "Estruturas");

            _telLabels[0].text = Loc("end.stat_troops", "Troops Trained", "Tropas Treinadas");
            _telLabels[1].text = Loc("end.stat_creeps", "Creeps Defeated", "Criaturas");
            _telLabels[2].text = Loc("end.stat_waves", "Waves", "Ondas");
            _telLabels[3].text = Loc("end.stat_supply_peak", "Peak Supply", "Suprimento Máx.");
            _telLabels[4].text = Loc("end.stat_economy", "Economy", "Economia");
            _telLabels[5].text = Loc("end.stat_duration", "Duration", "Duração");

            _progTitleTxt.text = Loc("end.section_progression", "SQUAD PROGRESSION", "PROGRESSÃO DO ESQUADRÃO");
            _progNoteTxt.text = Loc("end.squad_xp_note", "Lead hero receives 100% XP/JP; surviving allies share combat XP.", "O herói líder recebe 100% de XP/JP; aliados vivos compartilham XP de combate.");

            bool showLvl = vm.ProjectedLevelsGained > 0;
            _progLevelBadgeGo.SetActive(showLvl);
            if (showLvl)
                _progLevelBadgeTxt.text = SafeFormat(Loc("end.level_up_fmt", "+{0} LV", "SUBIU +{0} NV"), vm.ProjectedLevelsGained);

            _resSectionTitleTxt.text = Loc("end.section_resources", "RESOURCES AWARDED", "RECURSOS OBTIDOS");
            bool showPassive = !string.IsNullOrEmpty(vm.PassiveNote);
            _passivePillGo.SetActive(showPassive);
            if (showPassive)
            {
                _passivePillTxt.text = vm.PassiveNote;
                float targetW = Mathf.Clamp(vm.PassiveNote.Length * 6.5f + 22f, 120f, 240f);
                var ppRt = (RectTransform)_passivePillGo.transform;
                ppRt.sizeDelta = new Vector2(targetW, 20f);
                var ppLe = _passivePillGo.GetComponent<LayoutElement>();
                if (ppLe != null) ppLe.preferredWidth = targetW;
            }

            _sobTileLabel.text = Loc("res.sovereigns", "Sovereigns", "Soberanos").ToUpperInvariant();
            _subResLabels[0].text = Loc("res.crystal_dust", "Crystal Dust", "Pó de Cristal");
            _subResLabels[1].text = Loc("res.metals", "Metals", "Metais");
            _subResLabels[2].text = Loc("res.minerals", "Minerals", "Minerais");
            _subResLabels[3].text = Loc("res.organic", "Organic", "Orgânico");
        }

        private void PopulateBreakdown(SquadOutcomeScreenViewModel vm)
        {
            ClearChildren(_breakdownContentRt);
            var rows = vm.LootBundle != null ? vm.LootBundle.Breakdown : null;
            if (rows == null || rows.Count == 0)
            {
                var emptyRow = CreateRect(_breakdownContentRt, "NoBreakdown");
                emptyRow.sizeDelta = new Vector2(0f, 22f);
                var msg = vm.Outcome == SquadMatchOutcomeKind.Draw
                    ? Loc("end.loot_empty_draw", "No spoils awarded on a draw.", "Nenhum espólio concedido em empate.")
                    : vm.Outcome == SquadMatchOutcomeKind.Surrender
                        ? Loc("end.loot_empty_surrender", "No spoils awarded after surrendering.", "Nenhum espólio concedido após rendição.")
                        : Loc("end.loot_empty_suppressed", "No spoils recovered.", "Nenhum espólio recuperado.");
                MakeText(Stretch(emptyRow, 4f, 0f, 4f, 0f), msg, _bodyFont, 11, SubtleText, TextAnchor.MiddleLeft, FontStyle.Italic, HorizontalWrapMode.Wrap, true, 11, 11, false);
                _breakdownScroll.verticalNormalizedPosition = 1f;
                return;
            }

            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row == null) continue;
                var rowRt = CreateRect(_breakdownContentRt, "Brk" + i);
                rowRt.sizeDelta = new Vector2(0f, 24f);
                var le = rowRt.gameObject.AddComponent<LayoutElement>();
                le.preferredHeight = 24f;

                if (i % 2 == 1)
                {
                    var stripe = rowRt.gameObject.AddComponent<Image>();
                    stripe.sprite = GetWhiteSprite();
                    stripe.color = Hex(0x14120E, 0.45f);
                    stripe.raycastTarget = false;
                }

                string label = !string.IsNullOrEmpty(row.LabelKey) ? ConquestLocalization.T(row.LabelKey) : "";
                var lRt = CreateRect(rowRt, "Lbl");
                lRt.anchorMin = new Vector2(0f, 0f);
                lRt.anchorMax = new Vector2(0.45f, 1f);
                lRt.pivot = new Vector2(0f, 0.5f);
                lRt.offsetMin = new Vector2(4f, 1f);
                lRt.offsetMax = new Vector2(-2f, -1f);
                lRt.gameObject.AddComponent<RectMask2D>();
                MakeText(lRt, label, _bodyFont, 11, ParchmentText, TextAnchor.MiddleLeft, FontStyle.Normal, HorizontalWrapMode.Wrap, true, 11, 11, false);

                string vals = FormatBreakdownValues(row);
                var vRt = CreateRect(rowRt, "Val");
                vRt.anchorMin = new Vector2(0.46f, 0f);
                vRt.anchorMax = new Vector2(1f, 1f);
                vRt.pivot = new Vector2(1f, 0.5f);
                vRt.offsetMin = new Vector2(2f, 1f);
                vRt.offsetMax = new Vector2(-4f, -1f);
                vRt.gameObject.AddComponent<RectMask2D>();
                MakeText(vRt, vals, _bodyFont, 11, GoldBright, TextAnchor.MiddleRight, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);
            }

            _breakdownScroll.verticalNormalizedPosition = 1f;
        }

        private void PopulateLoot(SquadOutcomeScreenViewModel vm)
        {
            ClearChildren(_lootContentRt);
            _lootCardAnims.Clear();

            _lootTitleTxt.text = Loc("end.section_war_spoils", "WAR SPOILS", "ESPÓLIOS DE GUERRA");

            var previews = vm.ItemPreviews;
            int count = previews != null ? previews.Count : 0;

            _lootCountPillGo.SetActive(count > 0);
            if (count > 0)
                _lootCountTxt.text = SafeFormat(Loc("end.loot_count_fmt", "{0} items", "{0} itens"), count);

            bool anyClaimed = false;
            if (previews != null)
            {
                for (int i = 0; i < count; i++)
                {
                    if (previews[i] != null && previews[i].Entry != null && previews[i].Entry.AddedCount > 0)
                    {
                        anyClaimed = true;
                        break;
                    }
                }
            }
            _lootStatusPillGo.SetActive(count > 0);
            if (count > 0)
            {
                _lootStatusTxt.text = anyClaimed
                    ? Loc("end.loot_claimed_badge", "CLAIMED", "COLETADO")
                    : Loc("end.loot_pending_badge", "PENDING", "PENDENTE");
                _lootStatusPillBg.color = anyClaimed ? EmeraldWell : ObsidianTileAlt;
                _lootStatusPillOutline.effectColor = anyClaimed ? EmeraldBorder : GoldChampagne;
                _lootStatusTxt.color = anyClaimed ? EmeraldText : GoldBright;
            }

            bool showOverflow = vm.HasOverflowWarning && vm.OverflowPreviewCount > 0;
            _overflowBannerRt.gameObject.SetActive(showOverflow);
            if (showOverflow)
                _overflowTxt.text = SafeFormat(Loc("end.loot_overflow_fmt", "{0} item(s) could not fit in your backpack and await space.", "{0} item(ns) não couberam na mochila e aguardam espaço."), vm.OverflowPreviewCount);

            if (count == 0)
            {
                _lootScrollRt.gameObject.SetActive(false);
                _lootEmptyRt.gameObject.SetActive(true);
                SetImageSprite(_lootEmptyIcon, vm.Outcome == SquadMatchOutcomeKind.Victory ? IconStarPath : vm.Outcome == SquadMatchOutcomeKind.Draw ? CrestDrawPath : CrestDefeatPath);
                _lootEmptyTxt.text = ResolveEmptyLootMessage(vm);
                return;
            }

            _lootScrollRt.gameObject.SetActive(true);
            _lootEmptyRt.gameObject.SetActive(false);

            for (int i = 0; i < count; i++)
            {
                var p = previews[i];
                if (p == null) continue;
                var cardRt = CreateLootCard(p, i);
                cardRt.localScale = Vector3.zero;
                _lootCardAnims.Add(new LootCardAnimEntry
                {
                    Rt = cardRt,
                    Delay = CountUpDurationSeconds * 0.45f + i * LootCardStaggerSeconds,
                    TickPlayed = false,
                    PopDone = false,
                    Relay = cardRt.GetComponent<LootCardPointerRelay>()
                });
            }

            _lootScroll.verticalNormalizedPosition = 1f;
        }

        private RectTransform CreateLootCard(SquadOutcomeItemPreview preview, int index)
        {
            var entry = preview.Entry;
            string itemId = entry != null ? entry.ItemId : "";
            var def = !string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId) : null;
            var rarity = entry != null ? entry.Rarity : (def != null ? def.RarityTier : EquipmentRarityTier.Normal);
            Color rarityCol = ResolveItemAccentColor(def, rarity);
            int qty = entry != null ? Math.Max(1, entry.Quantity) : 1;

            var cardGo = new GameObject("LootCard_" + index, typeof(RectTransform), typeof(Image), typeof(Outline));
            cardGo.transform.SetParent(_lootContentRt, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.sizeDelta = new Vector2(LootCardWidth, LootCardHeight);

            var bgImg = cardGo.GetComponent<Image>();
            bgImg.sprite = GetWhiteSprite();
            bgImg.color = ObsidianTile;
            bgImg.raycastTarget = true;

            var borderOl = cardGo.GetComponent<Outline>();
            borderOl.effectColor = WithAlpha(rarityCol, 0.85f);
            borderOl.effectDistance = new Vector2(1.5f, -1.5f);

            // Soft rarity glow inside frame
            var glowRt = Stretch(CreateRect(cardRt, "RarityGlow"), 3f, 20f, 3f, 3f);
            var glowImg = glowRt.gameObject.AddComponent<Image>();
            glowImg.sprite = GetWhiteSprite();
            glowImg.color = WithAlpha(rarityCol, 0.14f);
            glowImg.raycastTarget = false;

            // Ornate tier frame art (loot_slot_tier1..4)
            var frameRt = Stretch(CreateRect(cardRt, "TierFrame"), 2f, 20f, 2f, 2f);
            var frameImg = frameRt.gameObject.AddComponent<Image>();
            frameImg.preserveAspect = false;
            frameImg.raycastTarget = false;
            SetImageSprite(frameImg, OrnateUiFrames.ItemSlotResourcePathFor(rarity));

            // Crisp rarity bar and thin inner border above opaque slot frames
            var topRarityRt = CreateRect(cardRt, "RarityTopBar");
            topRarityRt.anchorMin = new Vector2(0f, 1f);
            topRarityRt.anchorMax = new Vector2(1f, 1f);
            topRarityRt.pivot = new Vector2(0.5f, 1f);
            topRarityRt.offsetMin = new Vector2(2f, -5f);
            topRarityRt.offsetMax = new Vector2(-2f, -2f);
            var topRarityImg = topRarityRt.gameObject.AddComponent<Image>();
            topRarityImg.sprite = GetWhiteSprite();
            topRarityImg.color = WithAlpha(rarityCol, 0.96f);
            topRarityImg.raycastTarget = false;

            var innerEdgeCol = WithAlpha(rarityCol, 0.80f);
            var leftRarityRt = CreateRect(cardRt, "RarityBorderLeft");
            leftRarityRt.anchorMin = new Vector2(0f, 0f);
            leftRarityRt.anchorMax = new Vector2(0f, 1f);
            leftRarityRt.offsetMin = new Vector2(2f, 20f);
            leftRarityRt.offsetMax = new Vector2(4f, -5f);
            var leftRarityImg = leftRarityRt.gameObject.AddComponent<Image>();
            leftRarityImg.sprite = GetWhiteSprite();
            leftRarityImg.color = innerEdgeCol;
            leftRarityImg.raycastTarget = false;

            var rightRarityRt = CreateRect(cardRt, "RarityBorderRight");
            rightRarityRt.anchorMin = new Vector2(1f, 0f);
            rightRarityRt.anchorMax = new Vector2(1f, 1f);
            rightRarityRt.offsetMin = new Vector2(-4f, 20f);
            rightRarityRt.offsetMax = new Vector2(-2f, -5f);
            var rightRarityImg = rightRarityRt.gameObject.AddComponent<Image>();
            rightRarityImg.sprite = GetWhiteSprite();
            rightRarityImg.color = innerEdgeCol;
            rightRarityImg.raycastTarget = false;

            var botRarityRt = CreateRect(cardRt, "RarityBorderBottom");
            botRarityRt.anchorMin = new Vector2(0f, 0f);
            botRarityRt.anchorMax = new Vector2(1f, 0f);
            botRarityRt.offsetMin = new Vector2(2f, 19f);
            botRarityRt.offsetMax = new Vector2(-2f, 21f);
            var botRarityImg = botRarityRt.gameObject.AddComponent<Image>();
            botRarityImg.sprite = GetWhiteSprite();
            botRarityImg.color = innerEdgeCol;
            botRarityImg.raycastTarget = false;

            // Real item sprite
            var iconRt = Place(CreateRect(cardRt, "ItemIcon"), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f), new Vector2(0f, -39f), new Vector2(52f, 52f));
            var iconImg = iconRt.gameObject.AddComponent<Image>();
            iconImg.preserveAspect = true;
            iconImg.raycastTarget = false;
            ApplyItemSprite(iconImg, preview, def);

            // Quantity pill bottom-right inside icon area
            if (qty > 1)
            {
                var qGo = new GameObject("QtyPill", typeof(RectTransform), typeof(Image), typeof(Outline));
                qGo.transform.SetParent(cardRt, false);
                var qRt = Place((RectTransform)qGo.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-4f, 23f), new Vector2(36f, 18f));
                var qBg = qGo.GetComponent<Image>();
                qBg.sprite = GetWhiteSprite();
                qBg.color = Hex(0x060606, 0.90f);
                qBg.raycastTarget = false;
                var qOl = qGo.GetComponent<Outline>();
                qOl.effectColor = WithAlpha(rarityCol, 0.72f);
                qOl.effectDistance = new Vector2(1f, -1f);
                string qStr = SafeFormat(Loc("end.loot_qty_fmt", "x{0}", "x{0}"), qty);
                MakeText(Stretch(CreateRect(qRt, "Txt"), 2f, 0f, 2f, 0f), qStr, _titleFont, 11, IvoryText, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);
            }

            // Comparison badge top-right
            var compType = preview.Comparison != null ? preview.Comparison.ComparisonType : ItemComparisonType.None;
            string compIconPath = ItemComparisonLocalization.ResolveComparisonIconResourcePath(compType);
            if (!string.IsNullOrEmpty(compIconPath))
            {
                var cGo = new GameObject("CompareBadge", typeof(RectTransform), typeof(Image), typeof(Outline));
                cGo.transform.SetParent(cardRt, false);
                var cRt = Place((RectTransform)cGo.transform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-4f, -4f), new Vector2(19f, 19f));
                var cBg = cGo.GetComponent<Image>();
                cBg.sprite = GetWhiteSprite();
                cBg.color = ObsidianVoid;
                cBg.raycastTarget = false;
                var cOl = cGo.GetComponent<Outline>();
                cOl.effectColor = compType == ItemComparisonType.Better ? EmeraldBorder
                    : compType == ItemComparisonType.Worse ? CrimsonAccent : GoldChampagne;
                cOl.effectDistance = new Vector2(1f, -1f);
                var cIconRt = Stretch(CreateRect(cRt, "Icon"), 2f, 2f, 2f, 2f);
                var cIcon = cIconRt.gameObject.AddComponent<Image>();
                cIcon.preserveAspect = true;
                cIcon.raycastTarget = false;
                SetImageSprite(cIcon, compIconPath);
            }

            // Bottom source tag strip
            var tagRt = CreateRect(cardRt, "SourceTag");
            tagRt.anchorMin = new Vector2(0f, 0f);
            tagRt.anchorMax = new Vector2(1f, 0f);
            tagRt.pivot = new Vector2(0.5f, 0f);
            tagRt.anchoredPosition = Vector2.zero;
            tagRt.sizeDelta = new Vector2(0f, 20f);
            tagRt.gameObject.AddComponent<RectMask2D>();
            var tagBg = tagRt.gameObject.AddComponent<Image>();
            tagBg.sprite = GetWhiteSprite();
            tagBg.color = Hex(0x0B0907, 0.96f);
            tagBg.raycastTarget = false;
            string tagLabel = ResolveSourceTagLabel(entry != null ? entry.SourceTag : "");
            MakeText(Stretch(CreateRect(tagRt, "Txt"), 3f, 0f, 3f, 0f), tagLabel, _bodyFont, 11, rarityCol, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);

            var relay = cardGo.AddComponent<LootCardPointerRelay>();
            relay.Init(this, preview, borderOl, rarityCol);

            return cardRt;
        }

        private void PopulateButtons(SquadOutcomeScreenViewModel vm)
        {
            ClearChildren(_footerBtnRowRt);
            LayoutFooterButtons(_footerRt.rect.height > 10f ? _footerRt.rect.height : 52f);
        }

        private void LayoutFooterButtons(float footerH)
        {
            ClearChildren(_footerBtnRowRt);
            if (_vm == null || _vm.Buttons == null || _vm.Buttons.Count == 0) return;

            int count = _vm.Buttons.Count;
            float footerW = _footerRt != null ? _footerRt.rect.width : 0f;
            if (footerW < 120f)
                footerW = _modalRoot.sizeDelta.x - (_modalRoot.sizeDelta.x >= 920f ? 64f : 44f);

            float gap = footerW < 760f ? 6f : (count >= 4 ? 8f : 12f);
            float btnH = Mathf.Clamp(footerH - 6f, 36f, 46f);
            float minBtnW = 100f;
            float maxBtnW = count >= 4 ? 184f : 224f;
            float neededMinRowW = count * minBtnW + gap * (count - 1);
            float targetRowW = Mathf.Clamp(Mathf.Max(footerW * 0.70f, neededMinRowW), Mathf.Min(footerW, neededMinRowW), footerW);
            float btnW = count > 0
                ? Mathf.Clamp((targetRowW - gap * (count - 1)) / count, minBtnW, maxBtnW)
                : minBtnW;
            if (count * btnW + gap * (count - 1) > footerW)
                btnW = Mathf.Max(minBtnW, (footerW - gap * (count - 1)) / count);
            float actualRowW = count * btnW + gap * (count - 1);

            if (_footerBtnRowRt != null)
            {
                _footerBtnRowRt.anchorMin = new Vector2(1f, 0f);
                _footerBtnRowRt.anchorMax = new Vector2(1f, 1f);
                _footerBtnRowRt.pivot = new Vector2(1f, 0.5f);
                _footerBtnRowRt.offsetMin = new Vector2(-actualRowW, 0f);
                _footerBtnRowRt.offsetMax = Vector2.zero;
            }
            if (_footerHintTxt != null)
            {
                float hintW = Mathf.Max(0f, footerW - actualRowW - 12f);
                bool showHint = hintW >= 96f;
                _footerHintTxt.gameObject.SetActive(showHint);
                if (showHint)
                {
                    var hrt = _footerHintTxt.rectTransform;
                    hrt.anchorMin = new Vector2(0f, 0.5f);
                    hrt.anchorMax = new Vector2(0f, 0.5f);
                    hrt.pivot = new Vector2(0f, 0.5f);
                    hrt.anchoredPosition = Vector2.zero;
                    hrt.sizeDelta = new Vector2(hintW, 40f);
                }
            }

            float startX = 0f;

            for (int i = count - 1; i >= 0; i--)
            {
                var spec = _vm.Buttons[i];
                if (spec == null) continue;
                int revIdx = count - 1 - i;
                float xPos = startX - revIdx * (btnW + gap);

                var go = new GameObject("OutcomeBtn_" + i, typeof(RectTransform), typeof(Image), typeof(Button));
                go.transform.SetParent(_footerBtnRowRt, false);
                var rt = Place((RectTransform)go.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(xPos, 0f), new Vector2(btnW, btnH));
                var img = go.GetComponent<Image>();
                var btn = go.GetComponent<Button>();
                btn.transition = Selectable.Transition.None;

                Color textColor;
                Color hoverColor;
                bool useSliced = false;

                switch (spec.Style)
                {
                    case SquadOutcomeButtonStyle.PrimaryGold:
                        var goldSp = LoadSlicedSprite(FrameBtnGoldPath, BtnGoldBorder);
                        if (goldSp != null)
                        {
                            img.sprite = goldSp;
                            img.type = Image.Type.Sliced;
                            img.pixelsPerUnitMultiplier = ComputePpum(BtnGoldBorder, Mathf.Min(13f, btnH * 0.42f), btnW, btnH);
                            img.color = Color.white;
                            useSliced = true;
                        }
                        else
                        {
                            img.sprite = GetWhiteSprite();
                            img.color = ObsidianTileAlt;
                        }
                        textColor = GoldCream;
                        hoverColor = GoldBright;
                        break;
                    case SquadOutcomeButtonStyle.Crimson:
                        var crimSp = LoadSlicedSprite(FrameBtnCrimsonPath, BtnCrimsonBorder);
                        if (crimSp != null)
                        {
                            img.sprite = crimSp;
                            img.type = Image.Type.Sliced;
                            img.pixelsPerUnitMultiplier = ComputePpum(BtnCrimsonBorder, Mathf.Min(13f, btnH * 0.42f), btnW, btnH);
                            img.color = Color.white;
                            useSliced = true;
                        }
                        else
                        {
                            img.sprite = GetWhiteSprite();
                            img.color = DefeatWell;
                        }
                        textColor = IvoryText;
                        hoverColor = CrimsonRose;
                        break;
                    case SquadOutcomeButtonStyle.SecondaryOutline:
                        img.sprite = GetWhiteSprite();
                        img.color = Hex(0x14120E, 0.94f);
                        textColor = GoldBright;
                        hoverColor = GoldCream;
                        break;
                    default: // Neutral
                        img.sprite = GetWhiteSprite();
                        img.color = Hex(0x12100C, 0.94f);
                        textColor = ParchmentText;
                        hoverColor = GoldChampagne;
                        break;
                }

                Outline ol = null;
                if (!useSliced)
                {
                    ol = go.AddComponent<Outline>();
                    ol.effectColor = spec.Style == SquadOutcomeButtonStyle.SecondaryOutline ? GoldChampagne
                        : spec.Style == SquadOutcomeButtonStyle.PrimaryGold ? GoldBright
                        : spec.Style == SquadOutcomeButtonStyle.Crimson ? CrimsonAccent
                        : ObsidianBorderSoft;
                    ol.effectDistance = new Vector2(1.2f, -1.2f);
                }

                bool compactBtn = btnW < 156f;
                float iconSize = compactBtn ? 14f : 18f;
                float iconCenterX = compactBtn ? 11f : 15f;
                string iconPath = !string.IsNullOrEmpty(spec.IconPath) ? spec.IconPath : PickFallbackButtonIcon(spec.Style, i);
                bool hasIcon = false;
                if (!string.IsNullOrEmpty(iconPath))
                {
                    var ir = Place(CreateRect(rt, "Icon"), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(iconCenterX, 0f), new Vector2(iconSize, iconSize));
                    var iImg = ir.gameObject.AddComponent<Image>();
                    iImg.preserveAspect = true;
                    iImg.raycastTarget = false;
                    hasIcon = SetImageSprite(iImg, iconPath);
                    if (!hasIcon) ir.gameObject.SetActive(false);
                }

                // Keep at least 72px for button label text by omitting inline shortcut chip below 136px width.
                bool hasHint = !string.IsNullOrEmpty(spec.ShortcutHint);
                bool showInlineBadge = hasHint && btnW >= 136f;
                float badgeW = compactBtn ? 34f : 42f;
                float badgeRightInset = compactBtn ? 4f : 6f;
                float rightPad = showInlineBadge ? (badgeW + badgeRightInset + (compactBtn ? 2f : 3f)) : (compactBtn ? 5f : 8f);
                float leftPad = hasIcon ? (compactBtn ? 21f : 28f) : (compactBtn ? 5f : 8f);
                var lblRt = Stretch(CreateRect(rt, "Txt"), leftPad, 2f, rightPad, 2f);
                lblRt.gameObject.AddComponent<RectMask2D>();
                MakeText(lblRt, spec.Label ?? "", _titleFont, compactBtn ? 11 : 12, textColor, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, compactBtn ? 11 : 13, true);

                if (showInlineBadge)
                {
                    var hkGo = new GameObject("ShortcutBadge", typeof(RectTransform), typeof(Image), typeof(Outline));
                    hkGo.transform.SetParent(rt, false);
                    var hkRt = Place((RectTransform)hkGo.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-badgeRightInset, 0f), new Vector2(badgeW, compactBtn ? 18f : 20f));
                    var hkBg = hkGo.GetComponent<Image>();
                    hkBg.sprite = GetWhiteSprite();
                    hkBg.color = Hex(0x060606, 0.85f);
                    hkBg.raycastTarget = false;
                    var hkOl = hkGo.GetComponent<Outline>();
                    hkOl.effectColor = WithAlpha(textColor, 0.45f);
                    hkOl.effectDistance = new Vector2(1f, -1f);
                    float hkPad = compactBtn ? 1f : 2f;
                    MakeText(Stretch(CreateRect(hkRt, "Txt"), hkPad, 0f, hkPad, 0f), spec.ShortcutHint, _bodyFont, 11, WithAlpha(textColor, 0.90f), TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);
                }

                var cb = spec.OnClick;
                btn.onClick.AddListener(() => FireSingleShot(cb));

                var hover = go.AddComponent<OutcomeBtnHoverRelay>();
                hover.Init(ol, hoverColor, 1.04f);
            }
        }

        // -- Animated Visual Updates -----------------------------------------------------

        private void ApplyAnimatedCounters(float t)
        {
            int kills = Mathf.RoundToInt(_targetKills * t);
            int losses = Mathf.RoundToInt(_targetLosses * t);
            int generals = Mathf.RoundToInt(_targetGenerals * t);
            int relHeld = Mathf.RoundToInt(_targetRelaysHeld * t);
            int relCap = Mathf.RoundToInt(_targetRelaysCaptured * t);
            int camps = Mathf.RoundToInt(_targetCamps * t);
            int structs = Mathf.RoundToInt(_targetStructures * t);

            _kpiCardValues[0].text = kills + " / " + losses;
            _kpiCardValues[1].text = generals.ToString();
            _kpiCardValues[2].text = relCap > relHeld ? (relHeld + " / " + relCap) : relHeld.ToString();
            _kpiCardValues[3].text = camps + " / " + structs;

            _telValues[0].text = Mathf.RoundToInt(_targetTroops * t).ToString();
            _telValues[1].text = Mathf.RoundToInt(_targetCreeps * t).ToString();
            _telValues[2].text = Mathf.RoundToInt(_targetWaves * t).ToString();
            _telValues[3].text = Mathf.RoundToInt(_targetSupplyPeak * t).ToString();
            _telValues[4].text = FormatCompactInt(Mathf.RoundToInt(_targetEconGathered * t));
            _telValues[5].text = FormatDuration(_targetDuration * t);

            int xp = Mathf.RoundToInt(_targetXp * t);
            int jp = Mathf.RoundToInt(_targetJp * t);
            _progXpTxt.text = SafeFormat(Loc("end.xp_reward_fmt", "+{0} XP", "+{0} XP"), FormatCompactInt(xp));
            _progJpTxt.text = SafeFormat(Loc("end.jp_reward_fmt", "+{0} JP", "+{0} JP"), FormatCompactInt(jp));

            _sobTileValue.text = "+" + FormatCompactInt(Mathf.RoundToInt(_targetSob * t));
            _subResValues[0].text = "+" + FormatCompactInt(Mathf.RoundToInt(_targetDust * t));
            _subResValues[1].text = "+" + FormatCompactInt(Mathf.RoundToInt(_targetMetals * t));
            _subResValues[2].text = "+" + FormatCompactInt(Mathf.RoundToInt(_targetMinerals * t));
            _subResValues[3].text = "+" + FormatCompactInt(Mathf.RoundToInt(_targetOrganic * t));

            int score = Mathf.RoundToInt(_targetRankScore * t);
            _rankScoreTxt.text = SafeFormat(Loc("end.rank_score_fmt", "{0} pts", "{0} pts"), score);
        }

        private void UpdateRankPop(float elapsed)
        {
            if (_rankEmblemRt == null) return;
            if (_animSkipped)
            {
                _rankEmblemRt.localScale = Vector3.one;
                return;
            }
            float local = elapsed - RankPopDelaySeconds;
            if (local <= 0f)
            {
                _rankEmblemRt.localScale = Vector3.zero;
                return;
            }
            float u = Mathf.Clamp01(local / RankPopDurationSeconds);
            float scale = EaseOutBack(u);
            _rankEmblemRt.localScale = new Vector3(scale, scale, 1f);
        }

        private void UpdateStarPop(float elapsed)
        {
            if (!_starStripRt.gameObject.activeSelf) return;
            for (int i = 0; i < 3; i++)
            {
                var rt = _starImgs[i].rectTransform;
                if (_animSkipped)
                {
                    rt.localScale = Vector3.one;
                    continue;
                }
                float local = elapsed - (0.24f + i * 0.11f);
                if (local <= 0f)
                {
                    rt.localScale = Vector3.zero;
                    continue;
                }
                float s = EaseOutBack(Mathf.Clamp01(local / 0.24f));
                rt.localScale = new Vector3(s, s, 1f);
            }
        }

        private void UpdateLootCardPops(float elapsed)
        {
            for (int i = 0; i < _lootCardAnims.Count; i++)
            {
                var entry = _lootCardAnims[i];
                if (entry == null || entry.Rt == null || entry.PopDone) continue;
                if (_animSkipped)
                {
                    if (entry.Relay == null || !entry.Relay.IsHovered)
                        entry.Rt.localScale = Vector3.one;
                    entry.TickPlayed = true;
                    entry.PopDone = true;
                    if (entry.Relay != null) entry.Relay.MarkPopDone();
                    continue;
                }
                float local = elapsed - entry.Delay;
                if (local <= 0f)
                {
                    entry.Rt.localScale = Vector3.zero;
                    continue;
                }
                if (!entry.TickPlayed)
                {
                    entry.TickPlayed = true;
                    if (_lootTicksPlayed < 4)
                    {
                        _lootTicksPlayed++;
                        PlayUiSound("world_loot_drop", 0.34f);
                    }
                }
                float u = Mathf.Clamp01(local / LootCardPopDurationSeconds);
                if (entry.Relay == null || !entry.Relay.IsHovered)
                {
                    float s = EaseOutBack(u);
                    entry.Rt.localScale = new Vector3(s, s, 1f);
                }
                if (u >= 1f)
                {
                    entry.PopDone = true;
                    if (entry.Relay != null) entry.Relay.MarkPopDone();
                }
            }
        }

        private void UpdateFooterHint(bool completed)
        {
            if (_footerHintTxt == null) return;
            if (!completed)
            {
                _footerHintTxt.text = Loc("end.loot_skip_anim_hint", "Click or press Space to skip reveal", "Clique ou pressione Espaço para pular a revelação");
                _footerHintTxt.color = SubtleText;
            }
            else if (_vm != null && _vm.ItemPreviews != null && _vm.ItemPreviews.Count > 0)
            {
                _footerHintTxt.text = Loc("end.loot_auto_stored", "Items are transferred directly to your fleet backpack.", "Os itens são enviados diretamente para a mochila da sua frota.");
                _footerHintTxt.color = MutedText;
            }
            else
            {
                _footerHintTxt.text = "";
            }
        }

        // -- Floating Clamped Item Tooltip -----------------------------------------------

        internal void ShowTooltipForItem(SquadOutcomeItemPreview preview, Vector2 screenPos)
        {
            if (preview == null || _tooltipRt == null) return;
            _hoveredPreview = preview;
            _tooltipVisible = true;

            var entry = preview.Entry;
            string itemId = entry != null ? entry.ItemId : "";
            var def = !string.IsNullOrEmpty(itemId) ? ItemCatalog.Get(itemId) : null;
            var rarity = entry != null ? entry.Rarity : (def != null ? def.RarityTier : EquipmentRarityTier.Normal);
            Color rarityCol = ResolveItemAccentColor(def, rarity);
            var lang = LocalizationCatalog.ActiveLanguage;

            _tooltipTopStripe.color = rarityCol;
            _tooltipOutline.effectColor = WithAlpha(rarityCol, 0.90f);

            string title = !string.IsNullOrEmpty(preview.DisplayName)
                ? preview.DisplayName
                : (def != null ? TreasureChestDisplayCatalog.CleanItemDisplayName(def.Name, def) : itemId);
            _tooltipTitleTxt.text = SanitizeUiText(title);
            _tooltipTitleTxt.color = rarityCol;

            string meta = !string.IsNullOrEmpty(preview.Subtitle)
                ? preview.Subtitle
                : BuildFallbackMeta(def, entry, rarity);
            _tooltipMetaTxt.text = SanitizeUiText(meta);
            _tooltipMetaTxt.gameObject.SetActive(!string.IsNullOrEmpty(_tooltipMetaTxt.text));

            int sellVal = preview.SellValue > 0 ? preview.SellValue
                : (def != null && def.CanSell ? Math.Max(1, Mathf.RoundToInt(def.BasePrice * 0.25f)) : 0);
            _tooltipValueRowGo.SetActive(sellVal > 0);
            if (sellVal > 0)
                _tooltipValueTxt.text = sellVal + " " + Loc("res.sovereigns", "Sovereigns", "Soberanos");

            // Comparison banner (PNG icon + clean verdict text, zero forbidden glyphs)
            var comp = preview.Comparison;
            bool showComp = comp != null && comp.IsEquippable && comp.ComparisonType != ItemComparisonType.None;
            _tooltipCompareBannerGo.SetActive(showComp);
            if (showComp)
            {
                string compPath = ItemComparisonLocalization.ResolveComparisonIconResourcePath(comp.ComparisonType);
                SetImageSprite(_tooltipCompareIcon, compPath);
                Color cc = comp.ComparisonType == ItemComparisonType.Better ? EmeraldText
                    : comp.ComparisonType == ItemComparisonType.Worse ? CrimsonRose : GoldBright;
                _tooltipCompareOutline.effectColor = comp.ComparisonType == ItemComparisonType.Better ? EmeraldBorder
                    : comp.ComparisonType == ItemComparisonType.Worse ? CrimsonAccent : GoldChampagne;
                _tooltipCompareBg.color = comp.ComparisonType == ItemComparisonType.Better ? EmeraldWell
                    : comp.ComparisonType == ItemComparisonType.Worse ? DefeatWell : ObsidianTileAlt;
                _tooltipCompareTxt.color = cc;

                string shortLbl = ItemComparisonLocalization.GetComparisonTypeShortLabel(comp.ComparisonType, lang);
                if (string.IsNullOrEmpty(shortLbl))
                {
                    shortLbl = comp.ComparisonType == ItemComparisonType.Better
                        ? Loc("end.loot_compare_better", "Upgrade", "Melhor")
                        : comp.ComparisonType == ItemComparisonType.Worse
                            ? Loc("end.loot_compare_worse", "Lower", "Inferior")
                            : Loc("end.loot_compare_equal", "Equal", "Igual");
                }
                string vsLine = !string.IsNullOrEmpty(comp.EquippedName)
                    ? shortLbl + "  vs  " + SanitizeUiText(comp.EquippedName)
                    : shortLbl + "  (" + SanitizeUiText(comp.TargetSlotDisplayName) + ")";
                _tooltipCompareTxt.text = vsLine;
            }

            // Clean per-stat delta lines (formatted directly from numeric values to avoid Unicode triangles)
            ClearChildren(_tooltipStatsRt);
            int addedLines = 0;
            if (comp != null && comp.StatLines != null)
            {
                for (int i = 0; i < comp.StatLines.Count && addedLines < 8; i++)
                {
                    var sl = comp.StatLines[i];
                    if (sl == null) continue;
                    string lineTxt = FormatStatLineClean(sl);
                    if (string.IsNullOrEmpty(lineTxt)) continue;
                    Color lc = sl.Direction == ItemStatComparisonDirection.Upgrade ? EmeraldText
                        : sl.Direction == ItemStatComparisonDirection.Downgrade ? CrimsonRose : ParchmentText;
                    var t = CreateTooltipText(_tooltipStatsRt, "Stat" + addedLines, _bodyFont, 10, lc, FontStyle.Normal);
                    t.text = lineTxt;
                    addedLines++;
                }
            }
            _tooltipStatsRt.gameObject.SetActive(addedLines > 0);

            string desc = !string.IsNullOrEmpty(preview.Description)
                ? preview.Description
                : (def != null ? TreasureChestDisplayCatalog.ResolveItemDescription(def.Id, def, lang) : "");
            _tooltipDescTxt.text = SanitizeUiText(desc);
            _tooltipDescTxt.gameObject.SetActive(!string.IsNullOrEmpty(_tooltipDescTxt.text));

            string extra = "";
            if (comp != null && !string.IsNullOrEmpty(comp.PassiveOrEffectNote))
                extra = SanitizeUiText(comp.PassiveOrEffectNote);
            else if (entry != null && !string.IsNullOrEmpty(entry.SourceTag))
                extra = ResolveSourceTagLabel(entry.SourceTag);
            _tooltipExtraTxt.text = extra;
            _tooltipExtraTxt.gameObject.SetActive(!string.IsNullOrEmpty(extra));

            _tooltipRt.gameObject.SetActive(true);
            _tooltipRt.SetAsLastSibling();
            LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipBodyRt);
            float bodyH = Mathf.Max(60f, _tooltipBodyRt.sizeDelta.y + 4f);
            _tooltipRt.sizeDelta = new Vector2(TooltipWidth, bodyH);
            PositionTooltip(screenPos);
        }

        internal void MoveTooltip(Vector2 screenPos)
        {
            if (_tooltipVisible)
                PositionTooltip(screenPos);
        }

        internal void HideTooltip()
        {
            _tooltipVisible = false;
            _hoveredPreview = null;
            if (_tooltipRt != null)
                _tooltipRt.gameObject.SetActive(false);
        }

        private void PositionTooltip(Vector2 screenPos)
        {
            if (_overlayRoot == null || _tooltipRt == null) return;
            Camera cam = (_parentCanvas != null && _parentCanvas.renderMode != RenderMode.ScreenSpaceOverlay)
                ? _parentCanvas.worldCamera
                : null;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlayRoot, screenPos, cam, out Vector2 localPt))
                return;

            float tipW = _tooltipRt.sizeDelta.x;
            float tipH = _tooltipRt.sizeDelta.y;
            Rect r = _overlayRoot.rect;
            const float margin = 12f;
            float x = localPt.x + 16f;
            float y = localPt.y - 14f;

            if (x + tipW > r.xMax - margin)
                x = localPt.x - tipW - 14f;
            if (y - tipH < r.yMin + margin)
                y = localPt.y + tipH + 14f;

            float minX = r.xMin + margin;
            float maxX = r.xMax - margin - tipW;
            x = maxX >= minX ? Mathf.Clamp(x, minX, maxX) : minX;

            float minY = r.yMin + margin + tipH;
            float maxY = r.yMax - margin;
            y = maxY >= minY ? Mathf.Clamp(y, minY, maxY) : maxY;
            _tooltipRt.anchoredPosition = new Vector2(x, y);
        }

        // -- Helper Builders & Formatting ------------------------------------------------

        private static string FormatStatLineClean(ItemStatDiffLine sl)
        {
            string valStr = sl.IsPercent
                ? string.Format("{0:0.#}%", sl.CandidateValue * 100f)
                : string.Format("{0:0.#}", sl.CandidateValue);
            string label = SanitizeUiText(sl.StatLabel);
            if (Mathf.Abs(sl.Delta) < 0.0001f)
                return label + ": " + valStr;
            string sign = sl.Delta > 0f ? "+" : "";
            string deltaStr = sl.IsPercent
                ? string.Format("{0}{1:0.#}%", sign, sl.Delta * 100f)
                : string.Format("{0}{1:0.#}", sign, sl.Delta);
            return label + ": " + valStr + "  (" + deltaStr + ")";
        }

        private string FormatBreakdownValues(SquadRewardBreakdownRow row)
        {
            var parts = new List<string>(5);
            if (row.Sovereigns != 0) parts.Add("+" + FormatCompactInt(row.Sovereigns) + " " + Loc("res.sovereigns", "SOB", "SOB"));
            if (row.CrystalDust != 0) parts.Add("+" + FormatCompactInt(row.CrystalDust) + " " + Loc("res.dust", "Dust", "Pó"));
            if (row.Metals != 0) parts.Add("+" + FormatCompactInt(row.Metals) + " " + Loc("res.metals", "Metals", "Metais"));
            if (row.Minerals != 0) parts.Add("+" + FormatCompactInt(row.Minerals) + " " + Loc("res.minerals", "Minerals", "Minerais"));
            if (row.Organic != 0) parts.Add("+" + FormatCompactInt(row.Organic) + " " + Loc("res.organic", "Organic", "Orgânico"));
            return parts.Count > 0 ? string.Join("  |  ", parts) : "0";
        }

        private string BuildFallbackMeta(ItemDefinition def, SquadLootItemEntry entry, EquipmentRarityTier rarity)
        {
            var lang = LocalizationCatalog.ActiveLanguage;
            var parts = new List<string>(3);
            parts.Add(TreasureChestModalTextCatalog.RarityName(rarity, lang));
            if (def != null && def.EquipSlot != EquipmentSlot.None)
                parts.Add(EquipmentManager.GetSlotDisplayName(def.EquipSlot));
            else if (entry != null && !string.IsNullOrEmpty(entry.Category))
                parts.Add(ResolveCategoryLabel(entry.Category));
            if (def != null && def.Weight > 0f)
                parts.Add(string.Format("{0:0.#} kg", def.Weight));
            return string.Join("  |  ", parts);
        }

        private static string ResolveCategoryLabel(string category)
        {
            string norm = (category ?? "").Trim().ToLowerInvariant();
            switch (norm)
            {
                case "gem":
                    return ConquestLocalization.PickForLanguage("Gem", "Gema", "Gema", "宝石", "Gemme", "Edelstein", "جوهرة");
                case "equipment":
                    return ConquestLocalization.PickForLanguage("Equipment", "Equipamento", "Equipamento", "装备", "Équipement", "Ausrüstung", "معدات");
                case "consumable":
                    return ConquestLocalization.PickForLanguage("Consumable", "Consumível", "Consumível", "消耗品", "Consommable", "Verbrauchsgut", "مستهلك");
                case "material":
                case "ore":
                    return ConquestLocalization.PickForLanguage("Material", "Material", "Material", "材料", "Matériau", "Material", "مادة");
                case "food":
                    return ConquestLocalization.PickForLanguage("Provisions", "Provisões", "Provisões", "补给品", "Provisions", "Vorräte", "مؤن");
                case "key":
                    return ConquestLocalization.PickForLanguage("Key", "Chave", "Chave", "钥匙", "Clé", "Schlüssel", "مفتاح");
                default:
                    return string.IsNullOrEmpty(norm) ? "" : LocalizationCatalog.TranslateText(norm.Replace('_', ' '));
            }
        }

        private string ResolveSourceTagLabel(string tag)
        {
            string norm = (tag ?? "").Trim().ToLowerInvariant();
            switch (norm)
            {
                case "first_clear": return Loc("end.loot_tag_first_clear", "First Clear", "1ª Vitória");
                case "general": return Loc("end.loot_tag_general", "General", "General");
                case "siege": return Loc("end.loot_tag_siege", "Siege", "Cerco");
                case "repeat": return Loc("end.loot_tag_repeat", "Repeat", "Repetição");
                case "salvage": return Loc("end.loot_tag_salvage", "Salvage", "Sucata");
                case "camp": return Loc("end.loot_tag_camp", "Camp", "Acamp.");
                case "skirmish": return Loc("end.loot_tag_skirmish", "Skirmish", "Escaramuça");
                default:
                    if (string.IsNullOrEmpty(norm))
                        return Loc("end.loot_tag_skirmish", "Spoil", "Espólio");
                    const string sentinel = "\u0001";
                    string localized = ConquestLocalization.Get(LocalizationCatalog.ActiveLanguage, "end.loot_tag_" + norm, sentinel, sentinel);
                    if (!string.Equals(localized, sentinel, StringComparison.Ordinal))
                        return localized;
                    return LocalizationCatalog.TranslateText(norm.Replace('_', ' '));
            }
        }

        private string ResolveEmptyLootMessage(SquadOutcomeScreenViewModel vm)
        {
            if (vm.Outcome == SquadMatchOutcomeKind.Draw)
                return Loc("end.loot_empty_draw", "No spoils awarded on a draw.", "Nenhum espólio concedido em caso de empate.");
            if (vm.Outcome == SquadMatchOutcomeKind.Surrender)
                return Loc("end.loot_empty_surrender", "No spoils awarded after surrendering.", "Nenhum espólio concedido após rendição.");
            if (vm.LootBundle != null && !string.IsNullOrEmpty(vm.LootBundle.SuppressedReason) && vm.LootBundle.SuppressedReason != SquadConquestLootCatalog.SuppressedNone)
            {
                if (vm.LootBundle.SuppressedReason == "siege_defeat")
                    return Loc("end.loot_empty_none", "No spoils recovered from this failed defense.", "Nenhum espólio recuperado nesta defesa.");
                if (vm.LootBundle.SuppressedReason == SquadConquestLootCatalog.SuppressedCooldown)
                {
                    const string sentinel = "\u0001";
                    string keyMsg = ConquestLocalization.Get(LocalizationCatalog.ActiveLanguage, "end.defeat_subtitle_cooldown", sentinel, sentinel);
                    if (!string.Equals(keyMsg, sentinel, StringComparison.Ordinal))
                        return keyMsg;
                    return ConquestLocalization.PickForLanguage(
                        "Salvage is temporarily on cooldown. Regroup and try again later.",
                        "A recuperação de sucata está em recarga temporária. Tente novamente em instantes.",
                        "A recuperação de sucata está em recarga temporária. Tente novamente em instantes.",
                        "回收战利品暂时处于冷却中，请稍后再试。",
                        "La récupération de butin est temporairement en recharge.",
                        "Die Bergung von Beute befindet sich kurzzeitig in Abklingzeit.",
                        "استعادة الغنائم في فترة تهدئة مؤقتة. حاول مرة أخرى لاحقًا.");
                }
                return Loc("end.loot_empty_suppressed", "No spoils recovered from this brief battle.", "Nenhum espólio recuperado nesta batalha curta.");
            }
            return Loc("end.loot_empty_none", "No additional items dropped.", "Nenhum item adicional obtido.");
        }

        private string GetRankDesc(SquadMatchRank rank)
        {
            switch (rank)
            {
                case SquadMatchRank.S: return Loc("end.rank_s_desc", "Supreme Mastery", "Maestria Suprema");
                case SquadMatchRank.A: return Loc("end.rank_a_desc", "Decisive Command", "Comando Decisivo");
                case SquadMatchRank.B: return Loc("end.rank_b_desc", "Solid Operation", "Operação Sólida");
                case SquadMatchRank.C: return Loc("end.rank_c_desc", "Hard-Fought", "Confronto Disputado");
                default: return Loc("end.rank_d_desc", "Pyrrhic Survival", "Sobrevivência");
            }
        }

        private static string PickFallbackButtonIcon(SquadOutcomeButtonStyle style, int idx)
        {
            if (style == SquadOutcomeButtonStyle.PrimaryGold) return IconStarPath;
            if (style == SquadOutcomeButtonStyle.Crimson) return IconCloseXPath;
            if (style == SquadOutcomeButtonStyle.SecondaryOutline) return IconArmyPath;
            return idx == 0 ? IconGatePath : IconCloseXPath;
        }

        private static Color ResolveItemAccentColor(ItemDefinition def, EquipmentRarityTier rarity)
        {
            if (def != null && HistoricalItemRules.IsHistorical(def))
                return HistoricalRose;
            if (def != null && BossUniqueItemRules.IsBossExclusive(def))
                return BossCrimson;
            return CosmicTheme.RarityColor(rarity);
        }

        private void ApplyItemSprite(Image target, SquadOutcomeItemPreview preview, ItemDefinition def)
        {
            if (target == null) return;
            if (preview != null && !string.IsNullOrEmpty(preview.IconPath) && SetImageSprite(target, preview.IconPath))
                return;
            string itemId = preview != null && preview.Entry != null ? preview.Entry.ItemId : "";
            if (!string.IsNullOrEmpty(itemId) && SetImageSprite(target, "Textures/UI/Items/" + itemId))
                return;
            string fallback = TreasureChestDisplayCatalog.ResolveIconFallbackResourcePath(def);
            if (!string.IsNullOrEmpty(fallback) && SetImageSprite(target, fallback))
                return;
            SetImageSprite(target, FallbackItemPath);
        }

        private bool SetImageSprite(Image img, string resourcePath, string fallbackPath = null)
        {
            if (img == null) return false;
            var sp = LoadSpriteCached(resourcePath);
            if (sp == null && !string.IsNullOrEmpty(fallbackPath))
                sp = LoadSpriteCached(fallbackPath);
            img.sprite = sp;
            img.enabled = sp != null;
            return sp != null;
        }

        private Sprite LoadSpriteCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_spriteCache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;

            var sp = Resources.Load<Sprite>(resourcePath);
            if (sp == null)
            {
                var tex = LoadTextureCached(resourcePath);
                if (tex != null)
                {
                    sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
                    sp.name = "PD_EndScreen_" + tex.name;
                    _ownedObjects.Add(sp);
                }
            }
            _spriteCache[resourcePath] = sp;
            return sp;
        }

        private Sprite LoadSlicedSprite(string resourcePath, Vector4 border)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            string key = resourcePath + "|" + border;
            if (_slicedCache.TryGetValue(key, out var cached) && cached != null) return cached;
            var tex = LoadTextureCached(resourcePath);
            if (tex == null) return null;
            var b = new Vector4(
                Mathf.Min(border.x, tex.width * 0.45f),
                Mathf.Min(border.y, tex.height * 0.45f),
                Mathf.Min(border.z, tex.width * 0.45f),
                Mathf.Min(border.w, tex.height * 0.45f));
            var sp = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, b);
            sp.name = "PD_EndSliced_" + tex.name;
            _ownedObjects.Add(sp);
            _slicedCache[key] = sp;
            return sp;
        }

        private Texture2D LoadTextureCached(string resourcePath)
        {
            if (string.IsNullOrEmpty(resourcePath)) return null;
            if (_texCache.TryGetValue(resourcePath, out var cached) && cached != null) return cached;
            var tex = Resources.Load<Texture2D>(resourcePath);
            _texCache[resourcePath] = tex;
            return tex;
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

        private static void PlayUiSound(string key, float volume)
        {
            if (!Application.isPlaying) return;
            try
            {
                if (MysticAudioRuntimeService.Instance != null)
                    MysticAudioRuntimeService.PlayGeneral(key, Vector3.zero, volume, is2D: true);
            }
            catch (Exception)
            {
                // Headless or audio device unavailable; ignore safely
            }
        }

        private static string SanitizeUiText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            var sb = new System.Text.StringBuilder(raw.Length);
            for (int i = 0; i < raw.Length; i++)
            {
                int cp = char.IsHighSurrogate(raw, i) && i + 1 < raw.Length && char.IsLowSurrogate(raw, i + 1)
                    ? char.ConvertToUtf32(raw, i++)
                    : raw[i];
                if (cp >= 0x1F000 || cp == 0xFE0F
                    || (cp >= 0x2300 && cp <= 0x23FF)
                    || (cp >= 0x25B2 && cp <= 0x25BC)
                    || (cp >= 0x2600 && cp <= 0x26FF && cp != 0x2605)
                    || (cp >= 0x2700 && cp <= 0x27BF && cp != 0x2713 && cp != 0x2715 && cp != 0x2726)
                    || (cp >= 0x27F0 && cp <= 0x27FF)
                    || (cp >= 0x2900 && cp <= 0x2BFF))
                    continue;
                if (cp > 0xFFFF) continue;
                sb.Append((char)cp);
            }
            return sb.ToString().Trim();
        }

        private static string Loc(string key, string fallbackEn, string fallbackPt)
        {
            return ConquestLocalization.T(key, fallbackPt, fallbackEn);
        }

        private static string SafeFormat(string fmt, object arg)
        {
            if (string.IsNullOrEmpty(fmt)) return arg != null ? arg.ToString() : "";
            try { return string.Format(fmt, arg); }
            catch (FormatException) { return fmt; }
        }

        private static string FormatDuration(float seconds)
        {
            int total = Mathf.Max(0, Mathf.FloorToInt(seconds));
            int mins = total / 60;
            int secs = total % 60;
            return mins.ToString("00") + ":" + secs.ToString("00");
        }

        private static string FormatCompactInt(int value)
        {
            if (value < 10000) return value.ToString();
            return value.ToString("N0");
        }

        private static float EaseOutCubic(float t)
        {
            float inv = 1f - Mathf.Clamp01(t);
            return 1f - inv * inv * inv;
        }

        private static float EaseOutBack(float t)
        {
            const float c1 = 1.70158f;
            const float c3 = c1 + 1f;
            float x = Mathf.Clamp01(t) - 1f;
            return 1f + c3 * x * x * x + c1 * x * x;
        }

        private static Color Hex(int rgb, float a = 1f)
        {
            return new Color(((rgb >> 16) & 0xFF) / 255f, ((rgb >> 8) & 0xFF) / 255f, (rgb & 0xFF) / 255f, a);
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }

        private static Color GoldBorderTint(float a)
        {
            return WithAlpha(GoldChampagne, a);
        }

        private static Sprite GetWhiteSprite()
        {
            if (_whiteSprite != null) return _whiteSprite;
            var tex = Texture2D.whiteTexture;
            _whiteSprite = Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
            return _whiteSprite;
        }

        private static Sprite GetRadialGlowSprite()
        {
            if (_radialGlowSprite != null && _radialGlowTex != null) return _radialGlowSprite;
            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, mipChain: false)
            {
                name = "PD_EndScreen_RadialGlow",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var pixels = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            float invHalf = 1f / half;
            for (int y = 0; y < size; y++)
            {
                float dy = (y - half) * invHalf;
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) * invHalf;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Pow(Mathf.Clamp01(1f - dist), 2.2f);
                    byte a = (byte)Mathf.RoundToInt(alpha * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }
            tex.SetPixels32(pixels);
            tex.Apply(updateMipmaps: false, makeNoLongerReadable: true);
            _radialGlowTex = tex;
            _radialGlowSprite = Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f);
            _radialGlowSprite.name = "PD_EndScreen_RadialGlowSprite";
            return _radialGlowSprite;
        }

        private static RectTransform CreateRect(Transform parent, string name)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static RectTransform Stretch(RectTransform rt, float l = 0f, float b = 0f, float r = 0f, float t = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = new Vector2(l, b);
            rt.offsetMax = new Vector2(-r, -t);
            return rt;
        }

        private static RectTransform Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            return rt;
        }

        private static void PlaceTopStretch(RectTransform rt, float left, float top, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = new Vector2(left, -top);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static void PlaceBottomStretch(RectTransform rt, float left, float bottom, float width, float height)
        {
            rt.anchorMin = new Vector2(0f, 0f);
            rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
            rt.anchoredPosition = new Vector2(left, bottom);
            rt.sizeDelta = new Vector2(width, height);
        }

        private static GameObject CreatePill(Transform parent, string name, Color bgColor, Color borderColor, Color textColor, float width, out Text txt)
        {
            return CreatePill(parent, name, bgColor, borderColor, textColor, width, out txt, out _, out _);
        }

        private static GameObject CreatePill(Transform parent, string name, Color bgColor, Color borderColor, Color textColor, float width, out Text txt, out Image bgImg, out Outline ol)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Outline), typeof(LayoutElement));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.sizeDelta = new Vector2(width, 22f);
            var le = go.GetComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = 22f;
            bgImg = go.GetComponent<Image>();
            bgImg.sprite = GetWhiteSprite();
            bgImg.color = bgColor;
            bgImg.raycastTarget = false;
            ol = go.GetComponent<Outline>();
            ol.effectColor = borderColor;
            ol.effectDistance = new Vector2(1f, -1f);
            txt = MakeText(Stretch(CreateRect(rt, "Txt"), 6f, 0f, 6f, 0f), "", Resources.Load<Font>("Fonts/PlanetDiscoverRunic") ?? Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), 11, textColor, TextAnchor.MiddleCenter, FontStyle.Bold, HorizontalWrapMode.Wrap, true, 11, 11, false);
            return go;
        }

        private void ResizePillWidth(GameObject pillGo, string text, float minW, float maxW)
        {
            if (pillGo == null) return;
            float w = Mathf.Clamp((text != null ? text.Length : 0) * 6.8f + 22f, minW, maxW);
            var rt = (RectTransform)pillGo.transform;
            rt.sizeDelta = new Vector2(w, 22f);
            var le = pillGo.GetComponent<LayoutElement>();
            if (le != null) le.preferredWidth = w;
            var txt = pillGo.GetComponentInChildren<Text>();
            if (txt != null && _bodyFont != null) txt.font = _bodyFont;
        }

        private static Text CreateTooltipText(Transform parent, string name, Font font, int size, Color color, FontStyle style)
        {
            var rt = CreateRect(parent, name);
            var t = MakeText(rt, "", font, size, color, TextAnchor.MiddleLeft, style, HorizontalWrapMode.Wrap, false, size, size, false);
            return t;
        }

        private static Text MakeText(
            RectTransform rt,
            string text,
            Font font,
            int size,
            Color color,
            TextAnchor align,
            FontStyle style,
            HorizontalWrapMode hWrap,
            bool bestFit,
            int minSize,
            int maxSize,
            bool addShadow)
        {
            var t = rt.gameObject.AddComponent<Text>();
            t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.fontStyle = style;
            t.raycastTarget = false;
            t.horizontalOverflow = hWrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.resizeTextForBestFit = bestFit;
            t.resizeTextMinSize = Mathf.Max(11, minSize);
            t.resizeTextMaxSize = Mathf.Max(t.resizeTextMinSize, maxSize);
            t.supportRichText = false;
            if (addShadow)
            {
                var sh = rt.gameObject.AddComponent<Shadow>();
                sh.effectColor = Hex(0x050504, 0.90f);
                sh.effectDistance = new Vector2(1.2f, -1.2f);
            }
            return t;
        }

        private static void ClearChildren(Transform parent)
        {
            if (parent == null) return;
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }

        // -- Pointer Helper Components ---------------------------------------------------

        private sealed class LootCardPointerRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerMoveHandler
        {
            private SquadEndScreenView _owner;
            private SquadOutcomeItemPreview _preview;
            private Outline _outline;
            private Color _rarityColor;
            private bool _hovered;
            private bool _popDone;

            public bool IsHovered => _hovered;

            public void Init(SquadEndScreenView owner, SquadOutcomeItemPreview preview, Outline outline, Color rarityColor)
            {
                _owner = owner;
                _preview = preview;
                _outline = outline;
                _rarityColor = rarityColor;
            }

            public void MarkPopDone()
            {
                _popDone = true;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                if (_outline != null) _outline.effectColor = Color.Lerp(_rarityColor, Color.white, 0.40f);
                _owner?.ShowTooltipForItem(_preview, eventData.position);
            }

            public void OnPointerMove(PointerEventData eventData)
            {
                if (_hovered) _owner?.MoveTooltip(eventData.position);
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                if (_outline != null) _outline.effectColor = WithAlpha(_rarityColor, 0.85f);
                _owner?.HideTooltip();
            }

            private void Update()
            {
                if (!_hovered && !_popDone) return;
                Vector3 target = _hovered ? new Vector3(1.06f, 1.06f, 1f) : Vector3.one;
                if ((transform.localScale - target).sqrMagnitude < 0.000004f)
                {
                    transform.localScale = target;
                    return;
                }
                transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime));
            }
        }

        private sealed class OutcomeBtnHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
        {
            private Outline _outline;
            private Color _baseOutline;
            private Color _hoverOutline;
            private float _hoverScale = 1.04f;
            private bool _hovered;

            public void Init(Outline outline, Color hoverOutline, float hoverScale)
            {
                _outline = outline;
                if (_outline != null) _baseOutline = _outline.effectColor;
                _hoverOutline = hoverOutline;
                _hoverScale = hoverScale;
            }

            public void OnPointerEnter(PointerEventData eventData)
            {
                _hovered = true;
                if (_outline != null) _outline.effectColor = _hoverOutline;
            }

            public void OnPointerExit(PointerEventData eventData)
            {
                _hovered = false;
                if (_outline != null) _outline.effectColor = _baseOutline;
            }

            private void Update()
            {
                Vector3 target = _hovered ? new Vector3(_hoverScale, _hoverScale, 1f) : Vector3.one;
                if ((transform.localScale - target).sqrMagnitude < 0.000004f)
                {
                    transform.localScale = target;
                    return;
                }
                transform.localScale = Vector3.Lerp(transform.localScale, target, 1f - Mathf.Exp(-16f * Time.unscaledDeltaTime));
            }
        }
    }
}
