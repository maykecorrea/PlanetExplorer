using System;
using System.Collections.Generic;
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
    /// HUD RTS nivel WC3 / StarCraft 2 em uGUI: barra superior com Cristais/Metal/Organico/Suprimento/Upkeep,
    /// botao [F4]/[Z] Exercito, badge de ociosos [.], 5 botoes de conquista com contagem dinamica,
    /// barra tatica com 2 Reles, [O] Orbital, [A] Atq-Mover, [B] Construir, 9 grupos [1..9],
    /// Barra Global de Producao, retratos dos campeoes, minimapa, selecao com badges (camada/tags/Spell/Divine),
    /// fila local, cartao de comando 4x3 paginado com Autocast (clique direito), tooltips ricos e modais com arte real.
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

        public static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.10f, 0.88f);
        public static readonly Color FrameColor = new Color(0.55f, 0.82f, 1f, 0.55f);
        public static readonly Color GoldText = new Color(1f, 0.86f, 0.5f);

        private static bool IsEnglish => GameSettingsManager.CurrentLanguage == GameLanguage.EN;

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
        public Action<int> OnControlGroupClicked; // 1..9
        public Action<SquadGlobalQueueItem> OnGlobalQueueLeftClicked;
        public Action<SquadGlobalQueueItem> OnGlobalQueueRightClicked;

        private Font _font;
        private Text _minerals, _metals, _organic, _supply, _upkeepTxt, _clock, _idleWorkers, _armyText, _waveBadge;
        private Image _upkeepBg, _idleBg, _armyBg;
        private RawImage _upkeepIcon;
        private RectTransform _conquestBar;
        private RectTransform _tacticalBar;
        private readonly Image[] _relayBg = new Image[2];
        private readonly Text[] _relayTxt = new Text[2];
        private Button _orbitalBtn;
        private Image _orbitalBg;
        private Text _orbitalTxt;
        private Button _attackMoveBtn;
        private Image _attackMoveBg;
        private Text _attackMoveTxt;
        private Button _quickBuildBtn;
        private readonly Image[] _groupBg = new Image[9];
        private readonly Text[] _groupTxt = new Text[9];
        private RectTransform _hazardBanner;
        private Text _hazardBannerTxt;
        private Image _hazardBannerBorder;
        private readonly List<Image> _minimapRelayDots = new List<Image>();

        // Barra Global de Producao (SC2-style, canto esquerdo abaixo dos herois)
        private RectTransform _globalQueueBar;
        private Text _globalQueueEmptyTxt;
        private readonly List<(GameObject go, Image fill, Text label, SquadGlobalQueueClickRelay relay)> _globalQueueRows =
            new List<(GameObject, Image, Text, SquadGlobalQueueClickRelay)>();
        private readonly List<SquadGlobalQueueItem> _globalQueueItems = new List<SquadGlobalQueueItem>();

        private readonly List<Text> _alerts = new List<Text>();
        private readonly List<float> _alertTimes = new List<float>();
        private Text _centerHint;
        private RectTransform _selBox;

        // Command Card 4x3 + Paginacao + Autocast
        private readonly Image[] _cmdBg = new Image[12];
        private readonly RawImage[] _cmdIcon = new RawImage[12];
        private readonly RawImage[] _cmdAutocastIcon = new RawImage[12];
        private readonly Image[] _cmdAutocastDot = new Image[12];
        private readonly Text[] _cmdLabel = new Text[12];
        private readonly Text[] _cmdKey = new Text[12];
        private readonly Image[] _cmdCd = new Image[12];
        private readonly Text[] _cmdCdText = new Text[12];
        private readonly Button[] _cmdBtn = new Button[12];
        private readonly SquadCommandRightClickRelay[] _cmdRightRelay = new SquadCommandRightClickRelay[12];
        private RectTransform _cmdPageBar;
        private Button _cmdPrevBtn, _cmdNextBtn;
        private Text _cmdPageTxt;
        private int _cmdPage;
        private int _lastCmdCount;
        private string _lastCmdFirstLabel = "";
        private List<SquadCommandButton> _commands = new List<SquadCommandButton>();
        private RectTransform _tooltip;
        private Text _tooltipText;
        private string _lastTooltipText;
        private float _lastTooltipRootW, _lastTooltipRootH, _lastTooltipBaseY;

        // Selecao
        private RectTransform _singlePanel, _multiPanel, _selBadgeRow;
        private RawImage _portrait;
        private Text _portraitInitials, _selName, _selStats, _selHpText;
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
        private bool _lastBadgeEn;
        private readonly List<(Button btn, Image hp, Text label)> _multiCards = new List<(Button, Image, Text)>();
        private readonly List<(Button btn, Image fill, Text label)> _queueSlots = new List<(Button, Image, Text)>();
        private readonly List<int> _multiIds = new List<int>();

        // Campeoes com retratos RawImage
        private readonly List<(Button btn, RawImage portrait, Text initials, Text name, Image hp, Image mp, Image xp, Text level, Image frame)> _heroCards =
            new List<(Button, RawImage, Text, Text, Image, Image, Image, Text, Image)>();
        private readonly List<int> _heroIds = new List<int>();
        private float _lastHeroClick;
        private int _lastHeroClickId;

        // Barras de vida
        private RectTransform _barsRoot;
        private readonly List<(RectTransform rt, Image fill, Image bg)> _barPool = new List<(RectTransform, Image, Image)>();
        private int _barsUsed;

        // Modais com arte/moldura real
        private RectTransform _modal;
        private RawImage _modalBgArt;
        private Image _modalFrameOverlay;
        private Text _modalTitle, _modalBody;
        private RectTransform _modalButtons;

        private static readonly Dictionary<string, Texture2D> TextureCache = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, Texture> CommandIconCache = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);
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
            bool en = IsEnglish;
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            Root = (RectTransform)transform;
            _barsRoot = NewRect("HealthBars", Root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Barra superior (1540px): Cristais + Metal + Organico + Suprimento + Upkeep + Relogio + Onda + Ociosos + Exercito + MENU
            var top = Panel("TopBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1540f, 46f), new Vector2(0.5f, 1f));
            AddHudIcon(top, "IconCrystal", PcIconsRoot + "icon_pc_crystal", new Vector2(12f, -12f), 22f);
            _minerals = Label(top, "Minerals", "0", 17, TextAnchor.MiddleLeft, new Vector2(38f, 0f), new Vector2(104f, 44f), new Color(0.55f, 0.95f, 1f));
            AddHudIcon(top, "IconMetal", PcIconsRoot + "icon_pc_metal", new Vector2(146f, -12f), 22f);
            _metals = Label(top, "Metals", "0", 17, TextAnchor.MiddleLeft, new Vector2(172f, 0f), new Vector2(94f, 44f), new Color(1f, 0.7f, 0.35f));
            AddHudIcon(top, "IconOrganic", PcIconsRoot + "icon_pc_organic", new Vector2(270f, -12f), 22f);
            _organic = Label(top, "Organic", "0", 17, TextAnchor.MiddleLeft, new Vector2(296f, 0f), new Vector2(88f, 44f), new Color(0.45f, 0.98f, 0.65f));
            AddHudIcon(top, "IconSupply", PcIconsRoot + "icon_pc_supply", new Vector2(388f, -12f), 22f);
            _supply = Label(top, "Supply", "0/0", 17, TextAnchor.MiddleLeft, new Vector2(414f, 0f), new Vector2(92f, 44f), Color.white);

            // Badge Upkeep (WC3 0-50 = 100%, 51-80 = 70%, 81+ = 40%)
            var upPanel = Panel("UpkeepBadge", top, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(510f, -7f), new Vector2(150f, 32f), new Vector2(0f, 1f));
            _upkeepBg = upPanel.GetComponent<Image>();
            _upkeepBg.color = new Color(0.08f, 0.24f, 0.16f, 0.95f);
            upPanel.gameObject.AddComponent<Outline>().effectColor = new Color(0.32f, 0.92f, 0.56f, 0.75f);
            _upkeepIcon = AddHudIcon(upPanel, "IconUpkeep", PcIconsRoot + "icon_pc_upkeep_none", new Vector2(6f, -6f), 20f);
            _upkeepTxt = Label(upPanel, "UpkeepTxt", en ? "100% NONE" : "100% LIVRE", 12, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(118f, 32f), new Color(0.55f, 1f, 0.72f));

            _clock = Label(top, "Clock", "00:00", 17, TextAnchor.MiddleCenter, new Vector2(666f, 0f), new Vector2(78f, 44f), GoldText);
            AddHudIcon(top, "IconWave", PcIconsRoot + "icon_pc_wave", new Vector2(748f, -13f), 20f);
            _waveBadge = Label(top, "WaveBadge", "", 13, TextAnchor.MiddleLeft, new Vector2(772f, 0f), new Vector2(210f, 44f), new Color(0.65f, 1f, 0.85f));

            var idleBtn = MakeButton(top, "IdleWorkers", new Vector2(988f, -4f), new Vector2(160f, 38f), () => OnIdleWorkerClicked?.Invoke());
            _idleBg = idleBtn.GetComponent<Image>();
            AddHudIcon((RectTransform)idleBtn.transform, "IconWorker", PcIconsRoot + "icon_pc_worker", new Vector2(6f, -9f), 20f);
            _idleWorkers = Label((RectTransform)idleBtn.transform, "Txt", en ? "Idle: 0 [.]" : "Ociosos: 0 [.]", 13, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(130f, 38f), Color.white);

            var armyBtn = MakeButton(top, "SelectArmy", new Vector2(1156f, -4f), new Vector2(190f, 38f), () => OnSelectArmyClicked?.Invoke());
            _armyBg = armyBtn.GetComponent<Image>();
            _armyBg.color = new Color(0.10f, 0.24f, 0.34f, 0.96f);
            AddHudIcon((RectTransform)armyBtn.transform, "IconArmy", PcIconsRoot + "icon_pc_army", new Vector2(6f, -9f), 20f);
            _armyText = Label((RectTransform)armyBtn.transform, "Txt", en ? "[F4/Z] Army: 0" : "[F4/Z] Exército: 0", 13, TextAnchor.MiddleCenter, new Vector2(26f, 0f), new Vector2(160f, 38f), new Color(0.84f, 0.96f, 1f));

            var menuBtn = MakeButton(top, "Menu", new Vector2(1354f, -4f), new Vector2(174f, 38f), () => OnMenuClicked?.Invoke());
            AddCardSlotFrame(menuBtn.transform, 0.55f);
            Label((RectTransform)menuBtn.transform, "Txt", en ? "MENU [ESC]" : "MENU [ESC]", 13, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(174f, 38f), GoldText);

            // Faixa tatica de Conquista Planetaria (contagem dinamica de classes, sem hardcode! 6 abas incl. Bestiario)
            int totalGroundClasses = ComputeDynamicGroundClassCount();
            _conquestBar = Panel("ConquestBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-48f, -54f), new Vector2(1140f, 38f), new Vector2(0.5f, 1f));
            _conquestBar.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.14f, 0.90f);
            AddConquestBarBtn(_conquestBar, "BtnUpgrades", 8f, 178f, PcIconsRoot + "icon_pc_upgrade", en ? "[U] UPGRADES" : "[U] UPGRADES", GoldText, () => OnOpenConquestModal?.Invoke(0));
            AddConquestBarBtn(_conquestBar, "BtnClasses", 192f, 194f, PcIconsRoot + "icon_pc_army", en ? $"[T] CLASSES ({totalGroundClasses})" : $"[T] CLASSES ({totalGroundClasses})", new Color(0.55f, 0.95f, 1f), () => OnOpenConquestModal?.Invoke(1));
            AddConquestBarBtn(_conquestBar, "BtnMonShips", 392f, 210f, PcIconsRoot + "icon_pc_air_unit", en ? "[N] MONSTERS/SHIPS" : "[N] MONSTROS/NAVES", new Color(0.52f, 1f, 0.72f), () => OnOpenConquestModal?.Invoke(2));
            AddConquestBarBtn(_conquestBar, "BtnTechTree", 608f, 178f, PcIconsRoot + "icon_pc_tech_tree", en ? "[K] TECH TREE" : "[K] ÁRVORE TECH", new Color(0.60f, 0.96f, 0.86f), () => OnOpenConquestModal?.Invoke(4));
            AddConquestBarBtn(_conquestBar, "BtnArchon", 792f, 192f, PcIconsRoot + "icon_pc_archon_gate", en ? "[I] ARCHON BASE" : "[I] BASE ARCONDE", new Color(1f, 0.56f, 0.74f), () => OnOpenConquestModal?.Invoke(3));
            AddConquestBarBtn(_conquestBar, "BtnBestiary", 990f, 142f, PcIconsRoot + "icon_pc_warning", en ? "[L] BESTIARY" : "[L] BESTIÁRIO", new Color(1f, 0.82f, 0.45f), () => OnOpenConquestModal?.Invoke(5));

            // Barra Tatica RTS: 2 Reles + Orbital [O] + Atq-Mover [A] + Construir [B] + 9 Grupos [1..9]
            _tacticalBar = Panel("TacticalBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-60f, -96f), new Vector2(1198f, 36f), new Vector2(0.5f, 1f));
            _tacticalBar.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 0.88f);
            float tx = 8f;
            for (int ri = 0; ri < 2; ri++)
            {
                var rPanel = Panel("RelayChip" + ri, _tacticalBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(tx, -4f), new Vector2(132f, 28f), new Vector2(0f, 1f));
                _relayBg[ri] = rPanel.GetComponent<Image>();
                _relayBg[ri].color = new Color(0.18f, 0.16f, 0.08f, 0.92f);
                rPanel.gameObject.AddComponent<Outline>().effectColor = new Color(0.85f, 0.72f, 0.35f, 0.55f);
                _relayTxt[ri] = Label(rPanel, "Txt", en ? $"RELAY {ri + 1}: NEUTRAL" : $"RELÉ {ri + 1}: NEUTRO", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(132f, 28f), GoldText);
                tx += 138f;
            }
            _orbitalBtn = MakeButton(_tacticalBar, "BtnOrbitalStrike", new Vector2(tx, -4f), new Vector2(172f, 28f), () => OnOrbitalStrikeClicked?.Invoke());
            _orbitalBg = _orbitalBtn.GetComponent<Image>();
            AddHudIcon((RectTransform)_orbitalBtn.transform, "IconOrbital", PcIconsRoot + "icon_pc_orbital", new Vector2(5f, -5f), 18f);
            _orbitalTxt = Label((RectTransform)_orbitalBtn.transform, "Txt", "[O] ORBITAL", 11, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(146f, 28f), new Color(0.45f, 0.96f, 1f));
            tx += 178f;

            _attackMoveBtn = MakeButton(_tacticalBar, "BtnAttackMove", new Vector2(tx, -4f), new Vector2(134f, 28f), () => OnAttackMoveClicked?.Invoke());
            _attackMoveBg = _attackMoveBtn.GetComponent<Image>();
            AddHudIcon((RectTransform)_attackMoveBtn.transform, "IconAtkMove", PcIconsRoot + "icon_pc_attack_move", new Vector2(5f, -5f), 18f);
            _attackMoveTxt = Label((RectTransform)_attackMoveBtn.transform, "Txt", en ? "[A] ATK-MOVE" : "[A] ATQ-MOVER", 11, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(110f, 28f), new Color(1f, 0.72f, 0.45f));
            tx += 140f;

            _quickBuildBtn = MakeButton(_tacticalBar, "BtnQuickBuild", new Vector2(tx, -4f), new Vector2(136f, 28f), () => OnQuickBuildClicked?.Invoke());
            _quickBuildBtn.GetComponent<Image>().color = new Color(0.14f, 0.24f, 0.16f, 0.95f);
            AddHudIcon((RectTransform)_quickBuildBtn.transform, "IconBuild", PcIconsRoot + "icon_pc_build", new Vector2(5f, -5f), 18f);
            Label((RectTransform)_quickBuildBtn.transform, "Txt", en ? "[B] BUILD" : "[B] CONSTRUIR", 11, TextAnchor.MiddleCenter, new Vector2(22f, 0f), new Vector2(112f, 28f), new Color(0.66f, 1f, 0.76f));
            tx += 142f;

            for (int gi = 0; gi < 9; gi++)
            {
                int groupNum = gi + 1;
                var gb = MakeButton(_tacticalBar, "GroupChip" + groupNum, new Vector2(tx, -4f), new Vector2(46f, 28f), () => OnControlGroupClicked?.Invoke(groupNum));
                _groupBg[gi] = gb.GetComponent<Image>();
                _groupTxt[gi] = Label((RectTransform)gb.transform, "Txt", $"{groupNum}:0", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(46f, 28f), new Color(0.76f, 0.86f, 0.96f));
                tx += 50f;
            }

            // Banner de alerta de Perigo de Bioma (abaixo de TerraNovaEnemyBaseBar em -138..-178)
            _hazardBanner = Panel("BiomeHazardBanner", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-60f, -184f), new Vector2(640f, 34f), new Vector2(0.5f, 1f));
            _hazardBannerBorder = _hazardBanner.GetComponent<Image>();
            _hazardBannerBorder.color = new Color(0.32f, 0.08f, 0.04f, 0.94f);
            _hazardBanner.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.48f, 0.18f, 0.95f);
            AddHudIcon(_hazardBanner, "IconWarn", PcIconsRoot + "icon_pc_warning", new Vector2(10f, -6f), 22f);
            _hazardBannerTxt = Label(_hazardBanner, "Txt", "", 15, TextAnchor.MiddleCenter, new Vector2(28f, 0f), new Vector2(604f, 34f), new Color(1f, 0.86f, 0.56f));
            _hazardBanner.gameObject.SetActive(false);

            // Alertas (abaixo do BiomeHazardBanner e fora do rail do tutorial)
            for (int i = 0; i < 5; i++)
            {
                var t = Label(Root, "Alert" + i, "", 21, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1040f, 30f), GoldText);
                var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(-60f, -224f - i * 29f);
                t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                _alerts.Add(t); _alertTimes.Add(-99f);
            }
            _centerHint = Label(Root, "CenterHint", "", 20, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(960f, 34f), new Color(0.7f, 1f, 0.8f));
            { var rt = _centerHint.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(-40f, 362f); }
            _centerHint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

            // Painel inferior com arte AAA gerada (`bg_conquest_hud_bar`)
            var bottom = Panel("BottomBar", Root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 248f), new Vector2(0.5f, 0f));
            bottom.offsetMin = new Vector2(0f, 0f); bottom.offsetMax = new Vector2(0f, 248f);
            var hudBarTex = LoadTextureCached(PcRoot + "bg_conquest_hud_bar");
            if (hudBarTex != null)
            {
                var bgRaw = new GameObject("AaaDockBg", typeof(RectTransform), typeof(RawImage));
                bgRaw.transform.SetParent(bottom, false);
                var brt = (RectTransform)bgRaw.transform;
                brt.anchorMin = Vector2.zero; brt.anchorMax = Vector2.one; brt.offsetMin = Vector2.zero; brt.offsetMax = Vector2.zero;
                var ri = bgRaw.GetComponent<RawImage>();
                ri.texture = hudBarTex;
                ri.color = new Color(1f, 1f, 1f, 0.42f);
                ri.raycastTarget = false;
            }

            // Minimapa
            var miniFrame = Panel("MinimapFrame", bottom, Vector2.zero, Vector2.zero, new Vector2(12f, 12f), new Vector2(224f, 224f), Vector2.zero);
            miniFrame.GetComponent<Image>().color = FrameColor;
            var mini = new GameObject("Minimap", typeof(RectTransform), typeof(RawImage));
            mini.transform.SetParent(miniFrame, false);
            MinimapRect = (RectTransform)mini.transform;
            MinimapRect.anchorMin = Vector2.zero; MinimapRect.anchorMax = Vector2.one; MinimapRect.offsetMin = new Vector2(3f, 3f); MinimapRect.offsetMax = new Vector2(-3f, -3f);
            MinimapImage = mini.GetComponent<RawImage>();

            // Selecao (centro) com faixa de badges Camada / Tags / Spell / Divine
            var center = Panel("SelectionPanel", bottom, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 12f), new Vector2(760f, 224f), new Vector2(0.5f, 0f));
            center.GetComponent<Image>().color = new Color(0.06f, 0.09f, 0.14f, 0.92f);
            AddCardSlotFrame(center, 0.35f);
            _singlePanel = NewRect("Single", center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var portraitFrame = Panel("PortraitFrame", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(150f, 150f), new Vector2(0f, 1f));
            portraitFrame.GetComponent<Image>().color = FrameColor;
            var p = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            p.transform.SetParent(portraitFrame, false);
            var prt = (RectTransform)p.transform; prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(3, 3); prt.offsetMax = new Vector2(-3, -3);
            _portrait = p.GetComponent<RawImage>(); _portrait.color = new Color(0.12f, 0.16f, 0.24f);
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

            _selStats = Label(_singlePanel, "Stats", "", 13, TextAnchor.UpperLeft, new Vector2(180f, -120f), new Vector2(560f, 96f), new Color(0.85f, 0.9f, 1f));
            _selStats.lineSpacing = 0.92f;
            _selStats.resizeTextForBestFit = true;
            _selStats.resizeTextMinSize = 10;
            _selStats.resizeTextMaxSize = 13;
            _selStats.verticalOverflow = VerticalWrapMode.Truncate;
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var b = MakeButton(_singlePanel, "Queue" + i, new Vector2(180f + i * 74f, -164f), new Vector2(68f, 50f), () => OnQueueSlotClicked?.Invoke(idx));
                var fill = Bar((RectTransform)b.transform, "Progress", new Vector2(4f, -40f), new Vector2(60f, 6f), new Color(0.4f, 1f, 0.6f));
                var lbl = Label((RectTransform)b.transform, "Lbl", "", 11, TextAnchor.MiddleCenter, new Vector2(2f, -2f), new Vector2(64f, 36f), Color.white);
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 9;
                lbl.resizeTextMaxSize = 11;
                _queueSlots.Add((b, fill, lbl));
            }
            _multiPanel = NewRect("Multi", center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 24; i++)
            {
                int idx = i;
                var b = MakeButton(_multiPanel, "Card" + i, new Vector2(14f + (i % 8) * 92f, -14f - (i / 8) * 68f), new Vector2(86f, 62f), () => { if (idx < _multiIds.Count) OnSelectionCardClicked?.Invoke(_multiIds[idx]); });
                var lbl = Label((RectTransform)b.transform, "Lbl", "", 11, TextAnchor.MiddleCenter, new Vector2(2f, -2f), new Vector2(82f, 46f), Color.white);
                lbl.resizeTextForBestFit = true;
                lbl.resizeTextMinSize = 9;
                lbl.resizeTextMaxSize = 11;
                var hp = Bar((RectTransform)b.transform, "Hp", new Vector2(4f, -52f), new Vector2(78f, 6f), new Color(0.3f, 0.95f, 0.4f));
                _multiCards.Add((b, hp, lbl));
            }

            // Cartao de comando 4x3 (direita) com barra de paginacao (< 1/N >) e indicador de Autocast (clique direito)
            var card = Panel("CommandCard", bottom, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(4 * 84f + 16f, 3 * 72f + 8f), new Vector2(1f, 0f));
            card.GetComponent<Image>().color = new Color(0.06f, 0.09f, 0.14f, 0.92f);
            AddCardSlotFrame(card, 0.35f);

            _cmdPageBar = Panel("CommandPageBar", bottom, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 240f), new Vector2(4 * 84f + 16f, 24f), new Vector2(1f, 0f));
            _cmdPageBar.GetComponent<Image>().color = new Color(0.05f, 0.09f, 0.16f, 0.95f);
            _cmdPageBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.55f, 0.82f, 1f, 0.55f);
            _cmdPrevBtn = MakeButton(_cmdPageBar, "CmdPrev", new Vector2(4f, -2f), new Vector2(56f, 20f), () => ChangeCommandPage(-1));
            Label((RectTransform)_cmdPrevBtn.transform, "Txt", "< PREV", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(56f, 20f), GoldText);
            _cmdPageTxt = Label(_cmdPageBar, "PageLbl", "1 / 1", 11, TextAnchor.MiddleCenter, new Vector2(64f, 0f), new Vector2(224f, 24f), new Color(0.86f, 0.95f, 1f));
            _cmdNextBtn = MakeButton(_cmdPageBar, "CmdNext", new Vector2(292f, -2f), new Vector2(56f, 20f), () => ChangeCommandPage(1));
            Label((RectTransform)_cmdNextBtn.transform, "Txt", "NEXT >", 10, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(56f, 20f), GoldText);
            _cmdPageBar.gameObject.SetActive(false);

            for (int i = 0; i < 12; i++)
            {
                int idx = i;
                var b = MakeButton(card, "Cmd" + i, new Vector2(8f + (i % 4) * 84f, -6f - (i / 4) * 72f), new Vector2(78f, 66f), () => ClickCommand(idx));
                _cmdBtn[i] = b;
                _cmdBg[i] = b.GetComponent<Image>();
                AddCardSlotFrame(b.transform, 0.48f);
                _cmdRightRelay[i] = b.gameObject.AddComponent<SquadCommandRightClickRelay>();
                _cmdRightRelay[i].OnRightClick = () => RightClickCommand(idx);

                var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icon.transform.SetParent(b.transform, false);
                var irt = (RectTransform)icon.transform; irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(15, 21); irt.offsetMax = new Vector2(-15, -6);
                _cmdIcon[i] = icon.GetComponent<RawImage>(); _cmdIcon[i].raycastTarget = false;

                // Sweep radial de recarga ATRAS do rotulo, hotkey e badge de autocast para manter legibilidade maxima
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
                scrimImg.color = new Color(0.02f, 0.04f, 0.09f, 0.80f);
                scrimImg.raycastTarget = false;

                _cmdCdText[i] = Label((RectTransform)b.transform, "CooldownTxt", "", 15, TextAnchor.MiddleCenter, new Vector2(4f, -12f), new Vector2(70f, 28f), new Color(1f, 0.94f, 0.72f));
                _cmdCdText[i].fontStyle = FontStyle.Bold;
                var cdOutline = _cmdCdText[i].gameObject.AddComponent<Outline>();
                cdOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                cdOutline.effectDistance = new Vector2(1f, -1f);
                _cmdCdText[i].enabled = false;

                _cmdLabel[i] = Label((RectTransform)b.transform, "Lbl", "", 10, TextAnchor.MiddleCenter, new Vector2(3f, -42f), new Vector2(72f, 22f), Color.white);
                _cmdLabel[i].fontStyle = FontStyle.Bold;
                _cmdLabel[i].lineSpacing = 0.86f;
                _cmdLabel[i].resizeTextForBestFit = true;
                _cmdLabel[i].resizeTextMinSize = 8;
                _cmdLabel[i].resizeTextMaxSize = 10;
                var lblOutline = _cmdLabel[i].gameObject.AddComponent<Outline>();
                lblOutline.effectColor = new Color(0f, 0f, 0f, 0.94f);
                lblOutline.effectDistance = new Vector2(1f, -1f);

                _cmdKey[i] = Label((RectTransform)b.transform, "Key", "", 12, TextAnchor.UpperLeft, new Vector2(4f, -2f), new Vector2(28f, 16f), GoldText);
                _cmdKey[i].fontStyle = FontStyle.Bold;
                var keyOutline = _cmdKey[i].gameObject.AddComponent<Outline>();
                keyOutline.effectColor = new Color(0f, 0f, 0f, 0.95f);
                keyOutline.effectDistance = new Vector2(1f, -1f);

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

            // Tooltip estilo WC3/SC2 com altura dinamica limitada a tela (nunca vaza sobre CommandPageBar/BottomBar/TutorialCard)
            _tooltip = Panel("Tooltip", Root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 272f), new Vector2(460f, 120f), new Vector2(1f, 0f));
            _tooltip.GetComponent<Image>().color = new Color(0.03f, 0.06f, 0.11f, 0.96f);
            _tooltip.gameObject.AddComponent<Outline>().effectColor = new Color(0.95f, 0.78f, 0.36f, 0.72f);
            _tooltipText = Label(_tooltip, "Txt", "", 14, TextAnchor.UpperLeft, new Vector2(12f, -10f), new Vector2(436f, 100f), Color.white);
            _tooltipText.supportRichText = true;
            _tooltipText.resizeTextForBestFit = true;
            _tooltipText.resizeTextMinSize = 11;
            _tooltipText.resizeTextMaxSize = 14;
            _tooltipText.verticalOverflow = VerticalWrapMode.Truncate;
            _tooltip.gameObject.SetActive(false);

            // Campeoes (topo-esquerda: F1 / F2 / F3 preservados, agora com retrato RawImage e sem sobreposicao nome/nivel)
            for (int i = 0; i < 3; i++)
            {
                var b = MakeButton(Root, "Hero" + i, Vector2.zero, new Vector2(236f, 74f), null);
                var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(12f, -60f - i * 82f);
                int idx = i;
                b.onClick.AddListener(() => ClickHero(idx));
                var frame = b.GetComponent<Image>();
                AddCardSlotFrame(rt, 0.58f);

                var pf = Panel("HeroPortraitFrame", rt, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(7f, -9f), new Vector2(54f, 56f), new Vector2(0f, 1f));
                pf.GetComponent<Image>().color = new Color(0.08f, 0.12f, 0.20f, 1f);
                pf.gameObject.AddComponent<Outline>().effectColor = FrameColor;
                var portGo = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
                portGo.transform.SetParent(pf, false);
                var hprt = (RectTransform)portGo.transform; hprt.anchorMin = Vector2.zero; hprt.anchorMax = Vector2.one; hprt.offsetMin = new Vector2(1, 1); hprt.offsetMax = new Vector2(-1, -1);
                var hPort = portGo.GetComponent<RawImage>(); hPort.raycastTarget = false; hPort.color = new Color(0.14f, 0.18f, 0.28f, 1f);
                var hInit = Label(pf, "Initials", "", 18, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(54f, 56f), GoldText);

                var name = Label(rt, "Name", "", 13, TextAnchor.MiddleLeft, new Vector2(68f, -6f), new Vector2(118f, 26f), GoldText);
                name.lineSpacing = 0.88f;
                name.resizeTextForBestFit = true;
                name.resizeTextMinSize = 9;
                name.resizeTextMaxSize = 13;
                var lvl = Label(rt, "Level", "", 17, TextAnchor.MiddleRight, new Vector2(192f, -6f), new Vector2(36f, 24f), Color.white);
                var hp = Bar(rt, "Hp", new Vector2(68f, -36f), new Vector2(158f, 10f), new Color(0.3f, 0.95f, 0.4f));
                var mp = Bar(rt, "Mp", new Vector2(68f, -50f), new Vector2(158f, 7f), new Color(0.35f, 0.6f, 1f));
                var xp = Bar(rt, "Xp", new Vector2(68f, -61f), new Vector2(158f, 5f), new Color(0.75f, 0.5f, 1f));
                _heroCards.Add((b, hPort, hInit, name, hp, mp, xp, lvl, frame));
                _heroIds.Add(0);
            }

            // Barra Global de Producao (SC2-style no canto esquerdo abaixo dos herois)
            _globalQueueBar = Panel("GlobalQueueBar", Root, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(12f, -312f), new Vector2(236f, 252f), new Vector2(0f, 1f));
            _globalQueueBar.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 0.90f);
            _globalQueueBar.gameObject.AddComponent<Outline>().effectColor = new Color(0.38f, 0.80f, 0.96f, 0.55f);
            AddHudIcon(_globalQueueBar, "IconGlobalQueue", PcIconsRoot + "icon_pc_wave", new Vector2(8f, -5f), 18f);
            Label(_globalQueueBar, "Title", en ? "GLOBAL QUEUE (RMB=CANCEL)" : "FILA GLOBAL (DIR=CANC.)", 10, TextAnchor.MiddleLeft, new Vector2(30f, -2f), new Vector2(200f, 24f), GoldText);
            _globalQueueEmptyTxt = Label(_globalQueueBar, "Empty", en ? "No active orders." : "Nenhuma ordem ativa.", 12, TextAnchor.MiddleCenter, new Vector2(8f, -36f), new Vector2(220f, 34f), new Color(0.56f, 0.68f, 0.80f));
            for (int qi = 0; qi < 6; qi++)
            {
                int rowIdx = qi;
                var rowGo = new GameObject("GQItem_" + qi, typeof(RectTransform), typeof(Image), typeof(SquadGlobalQueueClickRelay));
                rowGo.transform.SetParent(_globalQueueBar, false);
                var rrt = (RectTransform)rowGo.transform;
                rrt.anchorMin = rrt.anchorMax = new Vector2(0f, 1f);
                rrt.pivot = new Vector2(0f, 1f);
                rrt.anchoredPosition = new Vector2(8f, -30f - qi * 36f);
                rrt.sizeDelta = new Vector2(220f, 32f);
                var rbg = rowGo.GetComponent<Image>();
                rbg.sprite = WhiteSprite;
                rbg.color = new Color(0.10f, 0.18f, 0.28f, 0.95f);
                rowGo.AddComponent<Outline>().effectColor = new Color(0.40f, 0.84f, 0.98f, 0.45f);
                var relay = rowGo.GetComponent<SquadGlobalQueueClickRelay>();
                relay.OnLeftClick = () =>
                {
                    if (rowIdx < _globalQueueItems.Count) OnGlobalQueueLeftClicked?.Invoke(_globalQueueItems[rowIdx]);
                };
                relay.OnRightClick = () =>
                {
                    if (rowIdx < _globalQueueItems.Count) OnGlobalQueueRightClicked?.Invoke(_globalQueueItems[rowIdx]);
                };
                var lbl = Label(rrt, "Lbl", "", 11, TextAnchor.MiddleLeft, new Vector2(6f, -1f), new Vector2(208f, 20f), Color.white);
                var fill = Bar(rrt, "Prog", new Vector2(6f, -23f), new Vector2(208f, 5f), new Color(0.32f, 0.96f, 0.64f));
                rowGo.SetActive(false);
                _globalQueueRows.Add((rowGo, fill, lbl, relay));
            }

            // Caixa de selecao
            var box = new GameObject("SelectionBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(Root, false);
            _selBox = (RectTransform)box.transform;
            _selBox.anchorMin = _selBox.anchorMax = Vector2.zero; _selBox.pivot = Vector2.zero;
            var bimg = box.GetComponent<Image>(); bimg.color = new Color(0.3f, 1f, 0.5f, 0.12f); bimg.raycastTarget = false;
            box.AddComponent<Outline>().effectColor = new Color(0.4f, 1f, 0.6f, 0.9f);
            box.SetActive(false);

            // Modal com arte de fundo real (bg_conquest_victory / defeat / war_room) e moldura 9-slice (frame_conquest_modal_anu/archon)
            _modal = Panel("Modal", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(880f, 560f), new Vector2(0.5f, 0.5f));
            _modal.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 0.96f);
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

            _modalTitle = Label(_modal, "Title", "", 36, TextAnchor.UpperCenter, new Vector2(40f, -28f), new Vector2(800f, 52f), GoldText);
            _modalTitle.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.85f);
            _modalBody = Label(_modal, "Body", "", 17, TextAnchor.UpperLeft, new Vector2(56f, -98f), new Vector2(768f, 340f), Color.white);
            _modalBody.verticalOverflow = VerticalWrapMode.Truncate;
            _modalBody.resizeTextForBestFit = true;
            _modalBody.resizeTextMinSize = 11;
            _modalBody.resizeTextMaxSize = 17;
            _modalButtons = NewRect("Buttons", _modal, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 24f), new Vector2(0f, 94f));
            _modal.gameObject.SetActive(false);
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
            var img = go.GetComponent<Image>(); img.color = new Color(0.12f, 0.17f, 0.26f, 0.95f); img.sprite = WhiteSprite;
            go.AddComponent<Outline>().effectColor = new Color(0.45f, 0.7f, 1f, 0.35f);
            var b = go.GetComponent<Button>();
            var cb = b.colors; cb.highlightedColor = new Color(1.25f, 1.25f, 1.4f); cb.pressedColor = new Color(0.8f, 0.9f, 1f); b.colors = cb;
            if (onClick != null) b.onClick.AddListener(() => onClick());
            return b;
        }

        private void AddConquestBarBtn(Transform parent, string name, float x, float width, string iconPath, string label, Color textColor, Action onClick)
        {
            var btn = MakeButton(parent, name, new Vector2(x, -4f), new Vector2(width, 30f), onClick);
            AddCardSlotFrame(btn.transform, 0.45f);
            AddHudIcon((RectTransform)btn.transform, "Icon", iconPath, new Vector2(7f, -6f), 18f);
            var txt = Label((RectTransform)btn.transform, "Txt", label, 12, TextAnchor.MiddleCenter, new Vector2(24f, 0f), new Vector2(width - 28f, 30f), textColor);
            txt.resizeTextForBestFit = true;
            txt.resizeTextMinSize = 9;
            txt.resizeTextMaxSize = 12;
        }

        public void SetWaveStatus(bool active, int nextWaveNum, float secondsLeft, string laneLabel)
        {
            if (_waveBadge == null) return;
            bool en = IsEnglish;
            _waveBadge.text = active
                ? (en ? $"Wave #{nextWaveNum} ({Mathf.CeilToInt(Mathf.Max(0f, secondsLeft))}s | {laneLabel})" : $"Onda #{nextWaveNum} ({Mathf.CeilToInt(Mathf.Max(0f, secondsLeft))}s | {laneLabel})")
                : (en ? "Waves: Manual" : "Ondas: Manual");
        }

        public void SetGlobalProductionQueue(List<SquadGlobalQueueItem> items)
        {
            _globalQueueItems.Clear();
            if (items != null) _globalQueueItems.AddRange(items);
            bool hasAny = _globalQueueItems.Count > 0;
            if (_globalQueueEmptyTxt != null) _globalQueueEmptyTxt.gameObject.SetActive(!hasAny);
            for (int i = 0; i < _globalQueueRows.Count; i++)
            {
                var row = _globalQueueRows[i];
                bool show = i < _globalQueueItems.Count;
                row.go.SetActive(show);
                if (!show) continue;
                var item = _globalQueueItems[i];
                row.label.text = $"{item.ItemNamePt} ({Mathf.RoundToInt(item.Progress01 * 100f)}%)";
                row.fill.fillAmount = Mathf.Clamp01(item.Progress01);
            }
        }

        public void SetTacticalStatus(
            SquadBattleSim sim,
            SquadFaction human,
            SquadSelection selection,
            bool attackMoveActive,
            bool orbitalStrikeArmed)
        {
            if (sim == null) return;
            bool en = IsEnglish;

            // 1. Indicadores dos 2 Reles Taticos
            for (int i = 0; i < 2; i++)
            {
                if (_relayBg[i] == null || _relayTxt[i] == null) continue;
                bool exists = sim.Relays != null && i < sim.Relays.Count;
                _relayBg[i].gameObject.SetActive(exists);
                if (!exists) continue;
                var r = sim.Relays[i];
                string shortName = i == 0 ? (en ? "ALPHA" : "ALFA") : "BETA";
                string ownerLabel;
                Color bg, txtCol;
                if (r.Contested)
                {
                    ownerLabel = en ? "CONTEST" : "DISPUTA";
                    bg = new Color(0.36f, 0.24f, 0.06f, 0.96f);
                    txtCol = new Color(1f, 0.85f, 0.42f);
                }
                else if (r.Owner == human)
                {
                    ownerLabel = "ANU";
                    bg = new Color(0.08f, 0.28f, 0.22f, 0.96f);
                    txtCol = new Color(0.45f, 1f, 0.78f);
                }
                else if (r.Owner != SquadFaction.Neutral)
                {
                    ownerLabel = en ? "ARCHON" : "ARCONDE";
                    bg = new Color(0.34f, 0.08f, 0.12f, 0.96f);
                    txtCol = new Color(1f, 0.56f, 0.62f);
                }
                else
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(r.CaptureProgress01) * 100f);
                    ownerLabel = pct > 0 ? $"{pct}%" : (en ? "NEUTRAL" : "NEUTRO");
                    bg = new Color(0.18f, 0.16f, 0.08f, 0.92f);
                    txtCol = GoldText;
                }
                _relayBg[i].color = bg;
                _relayTxt[i].color = txtCol;
                _relayTxt[i].text = en ? $"RELAY {shortName}: {ownerLabel}" : $"RELÉ {shortName}: {ownerLabel}";
            }

            // 2. Botao/Cooldown de Ataque Orbital [O]
            if (_orbitalBg != null && _orbitalTxt != null)
            {
                bool ready = sim.CanCallOrbitalStrike(human);
                float rem = sim.GetOrbitalStrikeCooldownRemaining(human);
                if (orbitalStrikeArmed)
                {
                    _orbitalBg.color = new Color(0.10f, 0.36f, 0.46f, 0.98f);
                    _orbitalTxt.color = new Color(1f, 0.96f, 0.56f);
                    _orbitalTxt.text = en ? "[O] TARGETING" : "[O] MIRA ATIVA";
                }
                else if (ready)
                {
                    _orbitalBg.color = new Color(0.08f, 0.28f, 0.36f, 0.95f);
                    _orbitalTxt.color = new Color(0.45f, 0.96f, 1f);
                    _orbitalTxt.text = "[O] ORBITAL: OK";
                }
                else
                {
                    _orbitalBg.color = new Color(0.12f, 0.13f, 0.18f, 0.90f);
                    _orbitalTxt.color = new Color(0.62f, 0.68f, 0.78f);
                    _orbitalTxt.text = $"[O] ORBITAL: {Mathf.CeilToInt(rem)}s";
                }
            }

            // 3. Indicador de modo Attack-Move [A]
            if (_attackMoveBg != null && _attackMoveTxt != null)
            {
                _attackMoveBg.color = attackMoveActive
                    ? new Color(0.46f, 0.14f, 0.10f, 0.98f)
                    : new Color(0.16f, 0.14f, 0.12f, 0.92f);
                _attackMoveTxt.color = attackMoveActive
                    ? new Color(1f, 0.92f, 0.62f)
                    : new Color(1f, 0.72f, 0.45f);
                _attackMoveTxt.text = attackMoveActive
                    ? (en ? "[A] ATK: ON" : "[A] ATQ: ON")
                    : (en ? "[A] ATK-MOVE" : "[A] ATQ-MOVER");
            }

            // 4. 9 Badges de Grupos de Controle [1..9]
            if (selection != null)
            {
                for (int gi = 0; gi < 9; gi++)
                {
                    if (_groupBg[gi] == null || _groupTxt[gi] == null) continue;
                    int cnt = selection.Group(gi + 1).Count;
                    _groupBg[gi].color = cnt > 0
                        ? new Color(0.14f, 0.28f, 0.40f, 0.96f)
                        : new Color(0.08f, 0.10f, 0.15f, 0.85f);
                    _groupTxt[gi].color = cnt > 0 ? GoldText : new Color(0.55f, 0.62f, 0.74f);
                    _groupTxt[gi].text = $"{gi + 1}:{cnt}";
                }
            }

            // 5. Banner de alerta de Perigo de Bioma
            if (_hazardBanner != null && _hazardBannerTxt != null)
            {
                bool showHazard = sim.BiomeHazardTelegraphActive && sim.ActiveHazardKind != SquadBiomeHazardKind.None;
                _hazardBanner.gameObject.SetActive(showHazard);
                if (showHazard)
                {
                    float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 10f);
                    _hazardBannerBorder.color = Color.Lerp(
                        new Color(0.28f, 0.06f, 0.04f, 0.94f),
                        new Color(0.48f, 0.14f, 0.05f, 0.96f),
                        pulse);
                    _hazardBannerTxt.text = en
                        ? $"[BIOME HAZARD] {HazardNameLoc(sim.ActiveHazardKind, true)} in {sim.BiomeHazardTelegraphRemaining:0.0}s!"
                        : $"[PERIGO DE BIOMA] {HazardNameLoc(sim.ActiveHazardKind, false)} em {sim.BiomeHazardTelegraphRemaining:0.0}s!";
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

        private static string HazardNameLoc(SquadBiomeHazardKind kind, bool en)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse: return en ? "MAGMA PULSE" : "PULSO DE MAGMA";
                case SquadBiomeHazardKind.IonicTide: return en ? "IONIC TIDE" : "MARÉ IÔNICA";
                case SquadBiomeHazardKind.SporeStorm: return en ? "SPORE STORM" : "TEMPESTADE DE ESPOROS";
                case SquadBiomeHazardKind.AetherFissure: return en ? "AETHER FISSURE" : "FISSURA DE ÉTER";
                default: return en ? "ANOMALY" : "ANOMALIA";
            }
        }

        // ── Atualizacao (retrocompativel + novo overload com Organic & Upkeep!) ───

        public void SetResources(int minerals, int metals, int supplyUsed, int supplyCap, float seconds, int idleWorkers, int armyCount = 0)
        {
            float upkeepMult = SquadCombatRules.UpkeepMultiplier(supplyUsed, false);
            string band = supplyUsed > 80 ? (IsEnglish ? "HIGH" : "ALTO") : supplyUsed > 50 ? (IsEnglish ? "LOW" : "BAIXO") : (IsEnglish ? "NONE" : "LIVRE");
            SetResources(minerals, metals, 0, supplyUsed, supplyCap, seconds, idleWorkers, armyCount, upkeepMult, band);
        }

        public void SetResources(int minerals, int metals, int organic, int supplyUsed, int supplyCap, float seconds, int idleWorkers, int armyCount, float upkeepMultiplier, string upkeepBandLabel)
        {
            bool en = IsEnglish;
            if (_minerals != null) _minerals.text = minerals.ToString();
            if (_metals != null) _metals.text = metals.ToString();
            if (_organic != null) _organic.text = organic.ToString();
            if (_supply != null)
            {
                _supply.text = $"{supplyUsed}/{supplyCap}";
                _supply.color = supplyUsed >= supplyCap ? new Color(1f, 0.4f, 0.4f) : Color.white;
            }

            // Upkeep badge WC3 (verde 100%, ambar 70%, vermelho 40%)
            if (_upkeepTxt != null && _upkeepBg != null)
            {
                int pct = Mathf.RoundToInt(Mathf.Clamp01(upkeepMultiplier) * 100f);
                string iconName;
                Color bgCol, txtCol, borderCol;
                if (upkeepMultiplier >= 0.99f)
                {
                    iconName = "icon_pc_upkeep_none";
                    bgCol = new Color(0.08f, 0.24f, 0.16f, 0.95f);
                    txtCol = new Color(0.55f, 1f, 0.72f);
                    borderCol = new Color(0.32f, 0.92f, 0.56f, 0.75f);
                }
                else if (upkeepMultiplier >= 0.65f)
                {
                    iconName = "icon_pc_upkeep_low";
                    bgCol = new Color(0.32f, 0.22f, 0.06f, 0.95f);
                    txtCol = new Color(1f, 0.85f, 0.42f);
                    borderCol = new Color(0.98f, 0.76f, 0.26f, 0.85f);
                }
                else
                {
                    iconName = "icon_pc_upkeep_high";
                    bgCol = new Color(0.36f, 0.09f, 0.12f, 0.95f);
                    txtCol = new Color(1f, 0.56f, 0.60f);
                    borderCol = new Color(0.98f, 0.36f, 0.40f, 0.90f);
                }
                _upkeepBg.color = bgCol;
                var ol = _upkeepBg.GetComponent<Outline>();
                if (ol != null) ol.effectColor = borderCol;
                _upkeepTxt.color = txtCol;
                string bandSafe = string.IsNullOrEmpty(upkeepBandLabel)
                    ? (pct >= 99 ? (en ? "NONE" : "LIVRE") : pct >= 65 ? (en ? "LOW" : "BAIXO") : (en ? "HIGH" : "ALTO"))
                    : upkeepBandLabel.ToUpperInvariant();
                _upkeepTxt.text = $"{pct}% {bandSafe}";
                if (_upkeepIcon != null)
                {
                    var uTex = LoadTextureCached(PcIconsRoot + iconName);
                    _upkeepIcon.texture = uTex;
                    _upkeepIcon.enabled = uTex != null;
                }
            }

            int s = Mathf.FloorToInt(seconds);
            if (_clock != null) _clock.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
            if (_idleWorkers != null)
            {
                _idleWorkers.text = en ? $"Idle: {idleWorkers} [.]" : $"Ociosos: {idleWorkers} [.]";
                _idleWorkers.color = idleWorkers > 0 ? new Color(1f, 0.90f, 0.45f) : new Color(0.68f, 0.74f, 0.82f);
            }
            if (_idleBg != null)
                _idleBg.color = idleWorkers > 0 ? new Color(0.36f, 0.24f, 0.06f, 0.96f) : new Color(0.10f, 0.14f, 0.22f, 0.92f);
            if (_armyText != null)
                _armyText.text = en ? $"[F4/Z] Army: {armyCount}" : $"[F4/Z] Exército: {armyCount}";
            if (_armyBg != null)
                _armyBg.color = armyCount > 0 ? new Color(0.12f, 0.28f, 0.38f, 0.96f) : new Color(0.10f, 0.13f, 0.20f, 0.88f);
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

        public void SetCommands(List<SquadCommandButton> cmds)
        {
            _commands = cmds ?? new List<SquadCommandButton>();
            string firstLabel = _commands.Count > 0 && _commands[0] != null ? (_commands[0].Label ?? "") : "";
            if (_commands.Count != _lastCmdCount || !string.Equals(firstLabel, _lastCmdFirstLabel, StringComparison.Ordinal))
            {
                _cmdPage = 0;
                _lastCmdCount = _commands.Count;
                _lastCmdFirstLabel = firstLabel;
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
                    _cmdPageTxt.text = IsEnglish
                        ? $"PAGE {_cmdPage + 1} / {totalPages}  ({_commands.Count} cmds)"
                        : $"PÁG. {_cmdPage + 1} / {totalPages}  ({_commands.Count} cmds)";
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
                _cmdLabel[i].color = c.Enabled ? Color.white : new Color(0.5f, 0.5f, 0.55f);
                _cmdKey[i].text = c.Hotkey ?? "";
                _cmdBg[i].color = c.Highlight ? new Color(0.25f, 0.42f, 0.3f, 0.95f) : c.Enabled ? new Color(0.12f, 0.17f, 0.26f, 0.95f) : new Color(0.08f, 0.09f, 0.12f, 0.95f);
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
            }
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

        private static string ShortLabel(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            string clean = s.Trim();
            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
            const int maxLen = 22;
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
            if (cut >= 7) return compact.Substring(0, cut).TrimEnd();
            return compact.Substring(0, maxLen - 1).TrimEnd() + ".";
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
            for (int i = 0; i < _heroCards.Count; i++)
            {
                var c = cards != null && i < cards.Count ? cards[i] : null;
                var hc = _heroCards[i];
                hc.btn.gameObject.SetActive(c != null);
                if (c == null) { _heroIds[i] = 0; continue; }
                _heroIds[i] = c.EntityId;
                hc.portrait.texture = c.Portrait;
                hc.portrait.color = c.Portrait != null ? (c.Dead ? new Color(0.5f, 0.4f, 0.4f, 0.9f) : Color.white) : new Color(0.14f, 0.18f, 0.28f, 1f);
                hc.initials.text = c.Portrait != null ? "" : MakeInitials(c.Name);
                hc.name.text = "F" + (i + 1) + " " + c.Name;
                hc.level.text = c.Dead ? Mathf.CeilToInt(c.ReviveSeconds) + "s" : c.Level.ToString();
                hc.level.color = c.Dead ? new Color(1f, 0.45f, 0.45f) : Color.white;
                hc.hp.fillAmount = c.Dead ? 0f : c.Hp01;
                hc.hp.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), c.Hp01);
                hc.mp.fillAmount = c.Mp01;
                hc.xp.fillAmount = c.Xp01;
                hc.frame.color = c.Selected ? new Color(0.2f, 0.34f, 0.24f, 0.95f) : c.Dead ? new Color(0.2f, 0.08f, 0.08f, 0.95f) : new Color(0.12f, 0.17f, 0.26f, 0.95f);
            }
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

        public void ShowSingle(string name, string initials, Texture portrait, float hp01, string hpText, float mp01, float xp01, string stats, List<(string label, float progress)> queue)
        {
            _singlePanel.gameObject.SetActive(true); _multiPanel.gameObject.SetActive(false);
            _selName.text = name;
            _portrait.texture = portrait;
            _portrait.color = portrait != null ? Color.white : new Color(0.12f, 0.16f, 0.24f);
            _portraitInitials.text = portrait != null ? "" : initials;
            _selHpText.text = hpText;
            _selHpFill.transform.parent.gameObject.SetActive(true);
            _selHpFill.fillAmount = hp01;
            _selHpFill.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), hp01);
            _selMpFill.transform.parent.gameObject.SetActive(mp01 >= 0f); _selMpFill.fillAmount = Mathf.Max(0f, mp01);
            _selXpFill.transform.parent.gameObject.SetActive(xp01 >= 0f); _selXpFill.fillAmount = Mathf.Max(0f, xp01);
            bool hasQueue = queue != null && queue.Count > 0;
            _selStats.text = stats;
            _selStats.rectTransform.sizeDelta = new Vector2(560f, hasQueue ? 40f : 96f);
            for (int i = 0; i < _queueSlots.Count; i++)
            {
                bool on = hasQueue && i < queue.Count;
                _queueSlots[i].btn.gameObject.SetActive(on);
                if (!on) continue;
                _queueSlots[i].label.text = queue[i].label;
                _queueSlots[i].fill.fillAmount = queue[i].progress;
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
            bool en = IsEnglish;
            if (_hasBadgeCache
                && _lastBadgeLayer == layer
                && _lastBadgeTags == tags
                && _lastBadgeAtk == atkType
                && _lastBadgeArm == armType
                && _lastBadgeEn == en)
            {
                return;
            }

            _hasBadgeCache = true;
            _lastBadgeLayer = layer;
            _lastBadgeTags = tags;
            _lastBadgeAtk = atkType;
            _lastBadgeArm = armType;
            _lastBadgeEn = en;

            const float maxRowWidth = 558f;
            const float chipSpacing = 3f;
            float usedWidth = 0f;
            int poolUsed = 0;

            void EmitChip(string iconPath, string text, Color bg, Color fg)
            {
                var tex = LoadTextureCached(iconPath);
                float lblW = Mathf.Max(28f, text.Length * 6.6f + 8f);
                var chip = GetOrCreateBadgeChip(poolUsed);
                if (chip.Label != null && chip.Label.font != null && chip.Label.cachedTextGeneratorForLayout != null)
                {
                    try
                    {
                        var genSettings = chip.Label.GetGenerationSettings(Vector2.zero);
                        genSettings.resizeTextForBestFit = false;
                        genSettings.fontSize = 9;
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
                chip.Outline.effectColor = new Color(fg.r, fg.g, fg.b, 0.55f);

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
                EmitChip(PcIconsRoot + "icon_pc_layer_cosmic", en ? "COSMIC" : "CÓSMICA", new Color(0.28f, 0.12f, 0.46f, 0.95f), new Color(0.90f, 0.72f, 1f));
            else if (layer == SquadAltitudeLayer.Air)
                EmitChip(PcIconsRoot + "icon_pc_layer_air", en ? "AIR" : "AÉREA", new Color(0.10f, 0.30f, 0.46f, 0.95f), new Color(0.60f, 0.94f, 1f));
            else
                EmitChip(PcIconsRoot + "icon_pc_layer_ground", en ? "GROUND" : "SOLO", new Color(0.16f, 0.22f, 0.15f, 0.95f), new Color(0.80f, 0.92f, 0.68f));

            // Novos tipos 7x7: Spell / Divine
            if (atkType == SquadAttackType.Spell)
                EmitChip(PcIconsRoot + "icon_pc_atk_spell", en ? "SPELL ATK" : "ATQ MAGIA", new Color(0.24f, 0.14f, 0.42f, 0.95f), new Color(0.82f, 0.68f, 1f));
            if (armType == SquadArmorType.Divine)
                EmitChip(PcIconsRoot + "icon_pc_arm_divine", en ? "DIVINE ARM" : "ARM DIVINA", new Color(0.36f, 0.26f, 0.08f, 0.95f), GoldText);

            // Tags SC2 (max 5 e limitadas pela largura da barra para nunca estourar 562px)
            int added = 0;
            void TryTag(SquadUnitTags flag, string iconName, string labelPt, string labelEn)
            {
                if (added >= 5 || (tags & flag) == 0) return;
                EmitChip(PcIconsRoot + iconName, en ? labelEn : labelPt, new Color(0.10f, 0.16f, 0.26f, 0.92f), new Color(0.80f, 0.90f, 1f));
                added++;
            }

            TryTag(SquadUnitTags.Detector, "icon_pc_tag_detector", "DETECTOR", "DETECTOR");
            TryTag(SquadUnitTags.Cloaked, "icon_pc_tag_cloaked", "FURTIVO", "CLOAKED");
            TryTag(SquadUnitTags.MagicImmune, "icon_pc_tag_magic_immune", "IMUNE MAG.", "MAGIC IMM.");
            TryTag(SquadUnitTags.Heroic, "icon_pc_tag_heroic", "HERÓICO", "HEROIC");
            TryTag(SquadUnitTags.Massive, "icon_pc_tag_massive", "MASSIVO", "MASSIVE");
            TryTag(SquadUnitTags.Suicide, "icon_pc_tag_suicide", "SUICIDA", "SUICIDE");
            TryTag(SquadUnitTags.AirTransport, "icon_pc_tag_transport", "TRANSP.", "TRANSP.");
            TryTag(SquadUnitTags.Psionic, "icon_pc_tag_psionic", "PSIÔNICO", "PSIONIC");
            TryTag(SquadUnitTags.Mechanical, "icon_pc_tag_mechanical", "MEC.", "MECH.");
            TryTag(SquadUnitTags.Biological, "icon_pc_tag_biological", "BIO.", "BIO.");
            TryTag(SquadUnitTags.ArmoredTag, "icon_pc_tag_armored", "BLIND.", "ARMOR.");
            TryTag(SquadUnitTags.LightTag, "icon_pc_tag_light", "LEVE", "LIGHT");
            TryTag(SquadUnitTags.Structure, "icon_pc_tag_structure", "ESTRUT.", "STRUCT.");
            TryTag(SquadUnitTags.Summoned, "icon_pc_tag_summoned", "INVOC.", "SUMMON.");
            TryTag(SquadUnitTags.Hover, "icon_pc_tag_hover", "FLUTUA", "HOVER");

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
                t.fontSize = 9;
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

        public void ShowMulti(List<(int id, string label, float hp01, bool active)> items)
        {
            _singlePanel.gameObject.SetActive(false); _multiPanel.gameObject.SetActive(true);
            _multiIds.Clear();
            for (int i = 0; i < _multiCards.Count; i++)
            {
                bool on = i < items.Count;
                _multiCards[i].btn.gameObject.SetActive(on);
                if (!on) continue;
                _multiIds.Add(items[i].id);
                _multiCards[i].label.text = items[i].label;
                _multiCards[i].hp.fillAmount = items[i].hp01;
                _multiCards[i].hp.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), items[i].hp01);
                _multiCards[i].btn.GetComponent<Image>().color = items[i].active ? new Color(0.2f, 0.32f, 0.24f, 0.95f) : new Color(0.12f, 0.17f, 0.26f, 0.95f);
            }
        }

        public void ShowNothing()
        {
            bool en = IsEnglish;
            ClearSelectionBadges();
            ShowSingle(
                en ? "ANU Expedition" : "Expedição ANU",
                "ANU", null, 0f,
                en ? "Select units: drag a box or click." : "Selecione unidades: arraste uma caixa ou clique.",
                -1f, -1f,
                en
                    ? "Right-click: move/attack/gather. [F4]/[Z] Army  [.] Idle  [B] Build  [U] Upgrades  [T] Classes  [N] Monsters/Ships  [K] Tech Tree  [I] Archon  [L] Bestiary  [O] Orbital"
                    : "Botão direito: mover/atacar/coletar. [F4]/[Z] Exército  [.] Ocioso  [B] Construir  [U] Upgrades  [T] Classes  [N] Monstros/Naves  [K] Tech Tree  [I] Arconde  [L] Bestiário  [O] Orbital",
                null);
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

        public void ShowModal(string title, string body, params (string label, Action onClick)[] buttons)
        {
            string up = (title ?? "").ToUpperInvariant();
            bool isDefeat = up.Contains("DERROTA") || up.Contains("DEFEAT");
            ShowModal(title, body, isDefeat, buttons);
        }

        public void ShowModal(string title, string body, bool isDefeat, params (string label, Action onClick)[] buttons)
        {
            string up = (title ?? "").ToUpperInvariant();
            bool isVictory = !isDefeat && (up.Contains("VITÓRIA") || up.Contains("VITORIA") || up.Contains("VICTORY"));
            string bgPath = isVictory ? BgVictoryPath : isDefeat ? BgDefeatPath : BgWarRoomPath;
            string framePath = isDefeat ? FrameArchonPath : FrameAnuPath;
            ShowModalThemed(title, body, bgPath, framePath, buttons);
        }

        public void ShowModalThemed(string title, string body, string bgResourcePath, string frameResourcePath, params (string label, Action onClick)[] buttons)
        {
            _modal.gameObject.SetActive(true);
            _modalTitle.text = title;
            _modalBody.text = body;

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

            float w = buttons.Length >= 4 ? 196f : 246f;
            float gap = 16f;
            float total = buttons.Length * w + (buttons.Length - 1) * gap;
            for (int i = 0; i < buttons.Length; i++)
            {
                var act = buttons[i].onClick;
                var b = MakeButton(_modalButtons, "Btn" + i, new Vector2(440f - total * 0.5f + i * (w + gap), -10f), new Vector2(w, 56f), () => act?.Invoke());
                AddCardSlotFrame(b.transform, 0.58f);
                string btnIcon = PickModalButtonIcon(buttons[i].label);
                var iconRi = AddHudIcon((RectTransform)b.transform, "Icon", btnIcon, new Vector2(12f, -18f), 20f);
                bool hasIcon = iconRi != null && iconRi.enabled;
                Label((RectTransform)b.transform, "Txt", buttons[i].label, 15, TextAnchor.MiddleCenter,
                    new Vector2(hasIcon ? 30f : 4f, 0f), new Vector2(w - (hasIcon ? 38f : 8f), 56f), GoldText);
            }
        }

        private static string PickModalButtonIcon(string label)
        {
            string up = (label ?? "").ToUpperInvariant();
            if (up.Contains("SAIR") || up.Contains("FECHAR") || up.Contains("CANCEL") || up.Contains("CLOSE") || up.Contains("VOLTAR") || up.Contains("EXIT"))
                return PcIconsRoot + "icon_pc_close";
            if (up.Contains("ARCONDE") || up.Contains("ARCHON"))
                return PcIconsRoot + "icon_pc_archon_gate";
            if (up.Contains("CONTINU") || up.Contains("CONFIR") || up.Contains("RETOM") || up.Contains("OK") || up.Contains("RESUME") || up.Contains("YES"))
                return PcIconsRoot + "icon_pc_check";
            return PcIconsRoot + "icon_pc_star";
        }

        public void HideModal() { _modal.gameObject.SetActive(false); }

        public bool IsPointerOverHud(Vector2 screen)
        {
            foreach (var rt in new[] { "BottomBar", "BottomBar/CommandPageBar", "TopBar", "ConquestBar", "TacticalBar", "GlobalQueueBar", "Modal", "Hero0", "Hero1", "Hero2", "Tooltip", "TerraNovaRtsOverlay/TerraNovaRtsDock", "TerraNovaRtsOverlay/TerraNovaBuildStrip" })
            {
                var t = Root.Find(rt) as RectTransform;
                if (t == null || !t.gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(t, screen, null)) return true;
            }
            var tnOv = Root.GetComponentInChildren<TerraNovaRtsHudOverlay>(false);
            if (tnOv != null && tnOv.IsPointerOver(screen)) return true;
            return false;
        }

        private void Update()
        {
            for (int i = 0; i < _alerts.Count; i++)
            {
                float age = Time.unscaledTime - _alertTimes[i];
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

            // Dica do botao sob o mouse (respeitando paginacao, Autocast e limites da tela!)
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            var mp = mouse.position.ReadValue();
            string tip = null;
            bool en = IsEnglish;
            for (int i = 0; i < 12; i++)
            {
                int cmdIdx = start + i;
                if (cmdIdx >= _commands.Count) break;
                if (_commands[cmdIdx] == null || !_cmdBtn[i].gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_cmdBtn[i].transform, mp, null))
                {
                    var c = _commands[cmdIdx];
                    string autoHint = c.SupportsAutocast
                        ? (en
                            ? (c.AutocastEnabled ? "\n<color=#8f8>Autocast: ON (Right-click to toggle)</color>" : "\n<color=#aaa>Autocast: OFF (Right-click to toggle)</color>")
                            : (c.AutocastEnabled ? "\n<color=#8f8>Autocast: LIGADO (Clique dir. alterna)</color>" : "\n<color=#aaa>Autocast: DESLIGADO (Clique dir. alterna)</color>"))
                        : "";
                    tip = "<b>" + c.Label + "</b>" + (string.IsNullOrEmpty(c.Hotkey) ? "" : "  [" + c.Hotkey + "]") +
                          (string.IsNullOrEmpty(c.CostText) ? "" : "\n<color=#9ef>" + c.CostText + "</color>") +
                          (string.IsNullOrEmpty(c.Tooltip) ? "" : "\n" + c.Tooltip) + autoHint;
                    break;
                }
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
            float baseY = 272f;
            bool textChanged = !string.Equals(tip, _lastTooltipText, StringComparison.Ordinal);
            bool boundsChanged = Mathf.Abs(rootW - _lastTooltipRootW) > 0.5f
                || Mathf.Abs(rootH - _lastTooltipRootH) > 0.5f
                || Mathf.Abs(baseY - _lastTooltipBaseY) > 0.5f;
            if (textChanged || boundsChanged)
            {
                _lastTooltipText = tip;
                _lastTooltipRootW = rootW;
                _lastTooltipRootH = rootH;
                _lastTooltipBaseY = baseY;
                _tooltipText.supportRichText = true;
                _tooltipText.text = tip;

                float panelW = Mathf.Min(460f, Mathf.Max(260f, rootW - 24f));
                float textW = panelW - 24f;
                var genSettings = _tooltipText.GetGenerationSettings(new Vector2(textW, 0f));
                genSettings.resizeTextForBestFit = false;
                genSettings.fontSize = 14;
                float ppu = Mathf.Max(0.001f, _tooltipText.pixelsPerUnit);
                float prefH = Mathf.Ceil(_tooltipText.cachedTextGeneratorForLayout.GetPreferredHeight(tip, genSettings) / ppu);
                float maxPanelH = Mathf.Max(80f, rootH - baseY - 396f);
                float panelH = Mathf.Clamp(prefH + 24f, 64f, maxPanelH);
                _tooltip.anchoredPosition = new Vector2(-12f, baseY);
                _tooltip.sizeDelta = new Vector2(panelW, panelH);
                _tooltipText.rectTransform.sizeDelta = new Vector2(textW, Mathf.Max(40f, panelH - 20f));
            }
        }
    }
}
