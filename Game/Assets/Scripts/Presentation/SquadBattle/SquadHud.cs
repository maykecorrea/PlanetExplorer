using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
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
        public Action OnClick;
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

    /// <summary>
    /// HUD RTS em uGUI (gerado em código, sem prefabs): barra de recursos, retratos dos campeões, minimapa,
    /// painel da seleção, fila de produção, cartão de comando 4x3 com atalhos e dicas, alertas, barras de vida
    /// flutuantes, caixa de seleção, barra tática (Relés, Ataque Orbital [O], Attack-Move [A], Grupos [1..4],
    /// banner de Perigo de Bioma) e telas de pausa / vitória / derrota.
    /// </summary>
    public sealed class SquadHud : MonoBehaviour
    {
        public static readonly Color PanelColor = new Color(0.04f, 0.06f, 0.10f, 0.88f);
        public static readonly Color FrameColor = new Color(0.55f, 0.82f, 1f, 0.55f);
        public static readonly Color GoldText = new Color(1f, 0.86f, 0.5f);

        public RectTransform Root { get; private set; }
        public RectTransform MinimapRect { get; private set; }
        public RawImage MinimapImage { get; private set; }
        public Action<int, bool> OnHeroCardClicked;     // id, double
        public Action<int> OnSelectionCardClicked;     // id
        public Action<int> OnQueueSlotClicked;          // index
        public Action OnIdleWorkerClicked;
        public Action OnMenuClicked;
        public Action<int> OnOpenConquestModal; // 0=Upgrades, 1=Classes, 2=Monsters/Ships, 3=Archon
        public Action OnOrbitalStrikeClicked;
        public Action OnAttackMoveClicked;
        public Action<int> OnControlGroupClicked; // 1..4

        private Font _font;
        private Text _minerals, _metals, _supply, _clock, _idleWorkers, _waveBadge;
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
        private readonly Image[] _groupBg = new Image[4];
        private readonly Text[] _groupTxt = new Text[4];
        private RectTransform _hazardBanner;
        private Text _hazardBannerTxt;
        private Image _hazardBannerBorder;
        private readonly List<Image> _minimapRelayDots = new List<Image>();

        private readonly List<Text> _alerts = new List<Text>();
        private readonly List<float> _alertTimes = new List<float>();
        private Text _centerHint;
        private RectTransform _selBox;
        private Image[] _cmdBg = new Image[12];
        private RawImage[] _cmdIcon = new RawImage[12];
        private Text[] _cmdLabel = new Text[12];
        private Text[] _cmdKey = new Text[12];
        private Image[] _cmdCd = new Image[12];
        private Button[] _cmdBtn = new Button[12];
        private List<SquadCommandButton> _commands = new List<SquadCommandButton>();
        private RectTransform _tooltip;
        private Text _tooltipText;
        // Seleção
        private RectTransform _singlePanel, _multiPanel;
        private RawImage _portrait;
        private Text _portraitInitials, _selName, _selStats, _selHpText;
        private Image _selHpFill, _selMpFill, _selXpFill;
        private readonly List<(Button btn, Image hp, Text label)> _multiCards = new List<(Button, Image, Text)>();
        private readonly List<(Button btn, Image fill, Text label)> _queueSlots = new List<(Button, Image, Text)>();
        private readonly List<int> _multiIds = new List<int>();
        // Campeões
        private readonly List<(Button btn, Text name, Image hp, Image mp, Image xp, Text level, Image frame)> _heroCards = new List<(Button, Text, Image, Image, Image, Text, Image)>();
        private readonly List<int> _heroIds = new List<int>();
        private float _lastHeroClick; private int _lastHeroClickId;
        // Barras de vida
        private RectTransform _barsRoot;
        private readonly List<(RectTransform rt, Image fill, Image bg)> _barPool = new List<(RectTransform, Image, Image)>();
        private int _barsUsed;
        // Modais
        private RectTransform _modal;
        private Text _modalTitle, _modalBody;
        private RectTransform _modalButtons;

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

        // ── Construção da UI ─────────────────────────────────────────

        private void Build()
        {
            _font = PlanetDiscover.Presentation.Party.PartyUiKit.BodyFont;
            Root = (RectTransform)transform;
            _barsRoot = NewRect("HealthBars", Root, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

            // Barra superior
            var top = Panel("TopBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(1140f, 46f), new Vector2(0.5f, 1f));
            _minerals = Label(top, "Minerals", "", 19, TextAnchor.MiddleLeft, new Vector2(18f, 0f), new Vector2(190f, 40f), new Color(0.55f, 0.95f, 1f));
            _metals = Label(top, "Metals", "", 19, TextAnchor.MiddleLeft, new Vector2(210f, 0f), new Vector2(170f, 40f), new Color(1f, 0.7f, 0.35f));
            _supply = Label(top, "Supply", "", 19, TextAnchor.MiddleLeft, new Vector2(385f, 0f), new Vector2(210f, 40f), Color.white);
            _clock = Label(top, "Clock", "", 19, TextAnchor.MiddleLeft, new Vector2(600f, 0f), new Vector2(96f, 40f), GoldText);
            _waveBadge = Label(top, "WaveBadge", "", 16, TextAnchor.MiddleLeft, new Vector2(700f, 0f), new Vector2(210f, 40f), new Color(0.65f, 1f, 0.85f));
            var idleBtn = MakeButton(top, "IdleWorkers", new Vector2(920f, -4f), new Vector2(120f, 38f), () => OnIdleWorkerClicked?.Invoke());
            _idleWorkers = Label((RectTransform)idleBtn.transform, "Txt", "", 15, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(120f, 38f), Color.white);
            var menuBtn = MakeButton(top, "Menu", new Vector2(1048f, -4f), new Vector2(84f, 38f), () => OnMenuClicked?.Invoke());
            Label((RectTransform)menuBtn.transform, "Txt", "MENU", 15, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(84f, 38f), GoldText);

            // Faixa tática de Conquista Planetária (4 botões AAA diretos para o Modal Interativo)
            _conquestBar = Panel("ConquestBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(920f, 38f), new Vector2(0.5f, 1f));
            _conquestBar.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.14f, 0.90f);
            AddConquestBarBtn(_conquestBar, "BtnUpgrades", 8f, 220f, "[U] UPGRADES DA BASE", GoldText, () => OnOpenConquestModal?.Invoke(0));
            AddConquestBarBtn(_conquestBar, "BtnClasses", 236f, 224f, "[T] 22 CLASSES & ÚNICOS", new Color(0.55f, 0.95f, 1f), () => OnOpenConquestModal?.Invoke(1));
            AddConquestBarBtn(_conquestBar, "BtnMonShips", 468f, 224f, "[Y] MONSTROS & NAVES", new Color(0.52f, 1f, 0.72f), () => OnOpenConquestModal?.Invoke(2));
            AddConquestBarBtn(_conquestBar, "BtnArchon", 700f, 212f, "[G] BASE ARCONDE", new Color(1f, 0.56f, 0.74f), () => OnOpenConquestModal?.Invoke(3));

            // Barra Tática RTS: 2 Relés + Ataque Orbital [O] + Attack-Move [A] + Grupos de Controle [1..4]
            _tacticalBar = Panel("TacticalBar", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(920f, 34f), new Vector2(0.5f, 1f));
            _tacticalBar.GetComponent<Image>().color = new Color(0.04f, 0.07f, 0.12f, 0.88f);
            float tx = 8f;
            for (int ri = 0; ri < 2; ri++)
            {
                var rPanel = Panel("RelayChip" + ri, _tacticalBar, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(tx, -3f), new Vector2(142f, 28f), new Vector2(0f, 1f));
                _relayBg[ri] = rPanel.GetComponent<Image>();
                _relayBg[ri].color = new Color(0.18f, 0.16f, 0.08f, 0.92f);
                rPanel.gameObject.AddComponent<Outline>().effectColor = new Color(0.85f, 0.72f, 0.35f, 0.55f);
                _relayTxt[ri] = Label(rPanel, "Txt", $"RELE {ri + 1}: NEUTRO", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(142f, 28f), GoldText);
                tx += 148f;
            }
            _orbitalBtn = MakeButton(_tacticalBar, "BtnOrbitalStrike", new Vector2(tx, -3f), new Vector2(190f, 28f), () => OnOrbitalStrikeClicked?.Invoke());
            _orbitalBg = _orbitalBtn.GetComponent<Image>();
            _orbitalTxt = Label((RectTransform)_orbitalBtn.transform, "Txt", "[O] ORBITAL: PRONTO", 12, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(190f, 28f), new Color(0.45f, 0.96f, 1f));
            tx += 196f;
            _attackMoveBtn = MakeButton(_tacticalBar, "BtnAttackMove", new Vector2(tx, -3f), new Vector2(150f, 28f), () => OnAttackMoveClicked?.Invoke());
            _attackMoveBg = _attackMoveBtn.GetComponent<Image>();
            _attackMoveTxt = Label((RectTransform)_attackMoveBtn.transform, "Txt", "[A] ATQ-MOVER", 12, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(150f, 28f), new Color(1f, 0.72f, 0.45f));
            tx += 158f;
            for (int gi = 0; gi < 4; gi++)
            {
                int groupNum = gi + 1;
                var gb = MakeButton(_tacticalBar, "GroupChip" + groupNum, new Vector2(tx, -3f), new Vector2(60f, 28f), () => OnControlGroupClicked?.Invoke(groupNum));
                _groupBg[gi] = gb.GetComponent<Image>();
                _groupTxt[gi] = Label((RectTransform)gb.transform, "Txt", $"[{groupNum}]:0", 11, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(60f, 28f), new Color(0.76f, 0.86f, 0.96f));
                tx += 65f;
            }

            // Banner de alerta de Perigo de Bioma
            _hazardBanner = Panel("BiomeHazardBanner", Root, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -134f), new Vector2(620f, 34f), new Vector2(0.5f, 1f));
            _hazardBannerBorder = _hazardBanner.GetComponent<Image>();
            _hazardBannerBorder.color = new Color(0.32f, 0.08f, 0.04f, 0.94f);
            _hazardBanner.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.48f, 0.18f, 0.95f);
            _hazardBannerTxt = Label(_hazardBanner, "Txt", "", 15, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(620f, 34f), new Color(1f, 0.86f, 0.56f));
            _hazardBanner.gameObject.SetActive(false);

            // Alertas
            for (int i = 0; i < 5; i++)
            {
                var t = Label(Root, "Alert" + i, "", 22, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(1100f, 32f), GoldText);
                var rt = t.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f); rt.pivot = new Vector2(0.5f, 1f);
                rt.anchoredPosition = new Vector2(0f, -172f - i * 30f);
                t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                _alerts.Add(t); _alertTimes.Add(-99f);
            }
            _centerHint = Label(Root, "CenterHint", "", 22, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(900f, 34f), new Color(0.7f, 1f, 0.8f));
            { var rt = _centerHint.rectTransform; rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f); rt.pivot = new Vector2(0.5f, 0f); rt.anchoredPosition = new Vector2(0f, 262f); }
            _centerHint.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);

            // Painel inferior com arte AAA gerada (`bg_conquest_hud_bar`)
            var bottom = Panel("BottomBar", Root, new Vector2(0f, 0f), new Vector2(1f, 0f), Vector2.zero, new Vector2(0f, 248f), new Vector2(0.5f, 0f));
            bottom.offsetMin = new Vector2(0f, 0f); bottom.offsetMax = new Vector2(0f, 248f);
            var hudBarTex = Resources.Load<Texture2D>("Textures/UI/PlanetaryConquest/bg_conquest_hud_bar");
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

            // Seleção (centro)
            var center = Panel("SelectionPanel", bottom, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-150f, 12f), new Vector2(760f, 224f), new Vector2(0.5f, 0f));
            center.GetComponent<Image>().color = new Color(0.06f, 0.09f, 0.14f, 0.92f);
            _singlePanel = NewRect("Single", center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            var portraitFrame = Panel("PortraitFrame", _singlePanel, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(14f, -14f), new Vector2(150f, 150f), new Vector2(0f, 1f));
            portraitFrame.GetComponent<Image>().color = FrameColor;
            var p = new GameObject("Portrait", typeof(RectTransform), typeof(RawImage));
            p.transform.SetParent(portraitFrame, false);
            var prt = (RectTransform)p.transform; prt.anchorMin = Vector2.zero; prt.anchorMax = Vector2.one; prt.offsetMin = new Vector2(3, 3); prt.offsetMax = new Vector2(-3, -3);
            _portrait = p.GetComponent<RawImage>(); _portrait.color = new Color(0.12f, 0.16f, 0.24f);
            _portraitInitials = Label(portraitFrame, "Initials", "", 52, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(150f, 150f), new Color(1f, 1f, 1f, 0.85f));
            _selName = Label(_singlePanel, "Name", "", 24, TextAnchor.UpperLeft, new Vector2(180f, -14f), new Vector2(560f, 32f), GoldText);
            _selHpText = Label(_singlePanel, "HpText", "", 16, TextAnchor.UpperLeft, new Vector2(180f, -48f), new Vector2(560f, 22f), Color.white);
            _selHpFill = Bar(_singlePanel, "Hp", new Vector2(180f, -72f), new Vector2(360f, 12f), new Color(0.3f, 0.95f, 0.4f));
            _selMpFill = Bar(_singlePanel, "Mp", new Vector2(180f, -88f), new Vector2(360f, 8f), new Color(0.35f, 0.6f, 1f));
            _selXpFill = Bar(_singlePanel, "Xp", new Vector2(180f, -100f), new Vector2(360f, 6f), new Color(0.75f, 0.5f, 1f));
            _selStats = Label(_singlePanel, "Stats", "", 16, TextAnchor.UpperLeft, new Vector2(180f, -112f), new Vector2(560f, 110f), new Color(0.85f, 0.9f, 1f));
            _selStats.verticalOverflow = VerticalWrapMode.Overflow;
            for (int i = 0; i < 5; i++)
            {
                int idx = i;
                var b = MakeButton(_singlePanel, "Queue" + i, new Vector2(180f + i * 74f, -150f), new Vector2(68f, 60f), () => OnQueueSlotClicked?.Invoke(idx));
                var fill = Bar((RectTransform)b.transform, "Progress", new Vector2(4f, -50f), new Vector2(60f, 6f), new Color(0.4f, 1f, 0.6f));
                var lbl = Label((RectTransform)b.transform, "Lbl", "", 12, TextAnchor.MiddleCenter, new Vector2(0f, -4f), new Vector2(68f, 44f), Color.white);
                _queueSlots.Add((b, fill, lbl));
            }
            _multiPanel = NewRect("Multi", center, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            for (int i = 0; i < 24; i++)
            {
                int idx = i;
                var b = MakeButton(_multiPanel, "Card" + i, new Vector2(14f + (i % 8) * 92f, -14f - (i / 8) * 68f), new Vector2(86f, 62f), () => { if (idx < _multiIds.Count) OnSelectionCardClicked?.Invoke(_multiIds[idx]); });
                var lbl = Label((RectTransform)b.transform, "Lbl", "", 13, TextAnchor.MiddleCenter, new Vector2(0f, -2f), new Vector2(86f, 46f), Color.white);
                var hp = Bar((RectTransform)b.transform, "Hp", new Vector2(4f, -52f), new Vector2(78f, 6f), new Color(0.3f, 0.95f, 0.4f));
                _multiCards.Add((b, hp, lbl));
            }

            // Cartão de comando (direita)
            var card = Panel("CommandCard", bottom, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(4 * 84f + 16f, 3 * 72f + 8f), new Vector2(1f, 0f));
            card.GetComponent<Image>().color = new Color(0.06f, 0.09f, 0.14f, 0.92f);
            for (int i = 0; i < 12; i++)
            {
                int idx = i;
                var b = MakeButton(card, "Cmd" + i, new Vector2(8f + (i % 4) * 84f, -6f - (i / 4) * 72f), new Vector2(78f, 66f), () => ClickCommand(idx));
                _cmdBtn[i] = b;
                _cmdBg[i] = b.GetComponent<Image>();
                var icon = new GameObject("Icon", typeof(RectTransform), typeof(RawImage));
                icon.transform.SetParent(b.transform, false);
                var irt = (RectTransform)icon.transform; irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one; irt.offsetMin = new Vector2(3, 3); irt.offsetMax = new Vector2(-3, -3);
                _cmdIcon[i] = icon.GetComponent<RawImage>(); _cmdIcon[i].raycastTarget = false;
                _cmdLabel[i] = Label((RectTransform)b.transform, "Lbl", "", 12, TextAnchor.MiddleCenter, new Vector2(0f, -10f), new Vector2(78f, 50f), Color.white);
                _cmdKey[i] = Label((RectTransform)b.transform, "Key", "", 14, TextAnchor.UpperLeft, new Vector2(4f, -2f), new Vector2(30f, 20f), GoldText);
                var cd = new GameObject("Cooldown", typeof(RectTransform), typeof(Image));
                cd.transform.SetParent(b.transform, false);
                var crt = (RectTransform)cd.transform; crt.anchorMin = Vector2.zero; crt.anchorMax = Vector2.one; crt.offsetMin = Vector2.zero; crt.offsetMax = Vector2.zero;
                _cmdCd[i] = cd.GetComponent<Image>(); _cmdCd[i].color = new Color(0f, 0f, 0f, 0.6f); _cmdCd[i].raycastTarget = false;
                _cmdCd[i].type = Image.Type.Filled; _cmdCd[i].fillMethod = Image.FillMethod.Radial360; _cmdCd[i].fillOrigin = 2; _cmdCd[i].fillClockwise = false; _cmdCd[i].sprite = WhiteSprite;
            }
            _tooltip = Panel("Tooltip", Root, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 262f), new Vector2(420f, 120f), new Vector2(1f, 0f));
            _tooltipText = Label(_tooltip, "Txt", "", 16, TextAnchor.UpperLeft, new Vector2(12f, -10f), new Vector2(396f, 100f), Color.white);
            _tooltipText.verticalOverflow = VerticalWrapMode.Overflow;
            _tooltip.gameObject.SetActive(false);

            // Campeões (topo-esquerda)
            for (int i = 0; i < 3; i++)
            {
                var b = MakeButton(Root, "Hero" + i, Vector2.zero, new Vector2(230f, 74f), null);
                var rt = (RectTransform)b.transform; rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f); rt.pivot = new Vector2(0f, 1f); rt.anchoredPosition = new Vector2(12f, -60f - i * 82f);
                int idx = i;
                b.onClick.AddListener(() => ClickHero(idx));
                var frame = b.GetComponent<Image>();
                var name = Label(rt, "Name", "", 17, TextAnchor.UpperLeft, new Vector2(10f, -6f), new Vector2(170f, 24f), GoldText);
                var lvl = Label(rt, "Level", "", 22, TextAnchor.MiddleRight, new Vector2(168f, -4f), new Vector2(54f, 30f), Color.white);
                var hp = Bar(rt, "Hp", new Vector2(10f, -36f), new Vector2(210f, 10f), new Color(0.3f, 0.95f, 0.4f));
                var mp = Bar(rt, "Mp", new Vector2(10f, -50f), new Vector2(210f, 7f), new Color(0.35f, 0.6f, 1f));
                var xp = Bar(rt, "Xp", new Vector2(10f, -61f), new Vector2(210f, 5f), new Color(0.75f, 0.5f, 1f));
                _heroCards.Add((b, name, hp, mp, xp, lvl, frame));
                _heroIds.Add(0);
            }

            // Caixa de seleção
            var box = new GameObject("SelectionBox", typeof(RectTransform), typeof(Image));
            box.transform.SetParent(Root, false);
            _selBox = (RectTransform)box.transform;
            _selBox.anchorMin = _selBox.anchorMax = Vector2.zero; _selBox.pivot = Vector2.zero;
            var bimg = box.GetComponent<Image>(); bimg.color = new Color(0.3f, 1f, 0.5f, 0.12f); bimg.raycastTarget = false;
            box.AddComponent<Outline>().effectColor = new Color(0.4f, 1f, 0.6f, 0.9f);
            box.SetActive(false);

            // Modal (pausa / vitória / derrota / ajuda)
            _modal = Panel("Modal", Root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(720f, 520f), new Vector2(0.5f, 0.5f));
            _modal.GetComponent<Image>().color = new Color(0.03f, 0.05f, 0.09f, 0.96f);
            _modal.gameObject.AddComponent<Outline>().effectColor = FrameColor;
            _modalTitle = Label(_modal, "Title", "", 44, TextAnchor.UpperCenter, new Vector2(0f, -26f), new Vector2(720f, 60f), GoldText);
            _modalBody = Label(_modal, "Body", "", 18, TextAnchor.UpperLeft, new Vector2(40f, -100f), new Vector2(640f, 320f), Color.white);
            _modalBody.verticalOverflow = VerticalWrapMode.Overflow;
            _modalButtons = NewRect("Buttons", _modal, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 20f), new Vector2(0f, 90f));
            _modal.gameObject.SetActive(false);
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

        private void AddConquestBarBtn(Transform parent, string name, float x, float width, string label, Color textColor, Action onClick)
        {
            var btn = MakeButton(parent, name, new Vector2(x, -4f), new Vector2(width, 30f), onClick);
            Label((RectTransform)btn.transform, "Txt", label, 13, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(width, 30f), textColor);
        }

        public void SetWaveStatus(bool active, int nextWaveNum, float secondsLeft, string laneLabel)
        {
            if (_waveBadge == null) return;
            _waveBadge.text = active
                ? $"Onda #{nextWaveNum} ({Mathf.CeilToInt(Mathf.Max(0f, secondsLeft))}s · {laneLabel})"
                : "";
        }

        public void SetTacticalStatus(
            SquadBattleSim sim,
            SquadFaction human,
            SquadSelection selection,
            bool attackMoveActive,
            bool orbitalStrikeArmed)
        {
            if (sim == null) return;

            // 1. Indicadores dos 2 Relés Táticos
            for (int i = 0; i < 2; i++)
            {
                if (_relayBg[i] == null || _relayTxt[i] == null) continue;
                bool exists = sim.Relays != null && i < sim.Relays.Count;
                _relayBg[i].gameObject.SetActive(exists);
                if (!exists) continue;
                var r = sim.Relays[i];
                string shortName = i == 0 ? "ALFA" : "BETA";
                string ownerLabel;
                Color bg, txtCol;
                if (r.Contested)
                {
                    ownerLabel = "DISPUTA";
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
                    ownerLabel = "ARCONDE";
                    bg = new Color(0.34f, 0.08f, 0.12f, 0.96f);
                    txtCol = new Color(1f, 0.56f, 0.62f);
                }
                else
                {
                    int pct = Mathf.RoundToInt(Mathf.Clamp01(r.CaptureProgress01) * 100f);
                    ownerLabel = pct > 0 ? $"{pct}%" : "NEUTRO";
                    bg = new Color(0.18f, 0.16f, 0.08f, 0.92f);
                    txtCol = GoldText;
                }
                _relayBg[i].color = bg;
                _relayTxt[i].color = txtCol;
                _relayTxt[i].text = $"RELE {shortName}: {ownerLabel}";
            }

            // 2. Botão/Cooldown de Ataque Orbital [O]
            if (_orbitalBg != null && _orbitalTxt != null)
            {
                bool ready = sim.CanCallOrbitalStrike(human);
                float rem = sim.GetOrbitalStrikeCooldownRemaining(human);
                if (orbitalStrikeArmed)
                {
                    _orbitalBg.color = new Color(0.10f, 0.36f, 0.46f, 0.98f);
                    _orbitalTxt.color = new Color(1f, 0.96f, 0.56f);
                    _orbitalTxt.text = "[O] MIRA ORBITAL ATIVA";
                }
                else if (ready)
                {
                    _orbitalBg.color = new Color(0.08f, 0.28f, 0.36f, 0.95f);
                    _orbitalTxt.color = new Color(0.45f, 0.96f, 1f);
                    _orbitalTxt.text = "[O] ORBITAL: PRONTO";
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
                _attackMoveTxt.text = attackMoveActive ? "[A] ATQ-MOVER: ON" : "[A] ATQ-MOVER";
            }

            // 4. Chips de Grupos de Controle [1..4]
            if (selection != null)
            {
                for (int gi = 0; gi < 4; gi++)
                {
                    if (_groupBg[gi] == null || _groupTxt[gi] == null) continue;
                    int cnt = selection.Group(gi + 1).Count;
                    _groupBg[gi].color = cnt > 0
                        ? new Color(0.14f, 0.26f, 0.38f, 0.95f)
                        : new Color(0.09f, 0.11f, 0.16f, 0.85f);
                    _groupTxt[gi].color = cnt > 0 ? Color.white : new Color(0.55f, 0.62f, 0.74f);
                    _groupTxt[gi].text = $"[{gi + 1}]:{cnt}";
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
                    _hazardBannerTxt.text = $"[PERIGO DE BIOMA] {HazardNamePt(sim.ActiveHazardKind)} em {sim.BiomeHazardTelegraphRemaining:0.0}s!";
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

        private static string HazardNamePt(SquadBiomeHazardKind kind)
        {
            switch (kind)
            {
                case SquadBiomeHazardKind.MagmaPulse: return "PULSO DE MAGMA";
                case SquadBiomeHazardKind.IonicTide: return "MARÉ IÔNICA";
                case SquadBiomeHazardKind.SporeStorm: return "TEMPESTADE DE ESPOROS";
                case SquadBiomeHazardKind.AetherFissure: return "FISSURA DE ÉTER";
                default: return "ANOMALIA";
            }
        }

        // ── Atualização ─────────────────────────────────────────────

        public void SetResources(int minerals, int metals, int supplyUsed, int supplyCap, float seconds, int idleWorkers)
        {
            _minerals.text = "[R] Cristais  " + minerals;
            _metals.text = "Metal  " + metals;
            _supply.text = "População  " + supplyUsed + "/" + supplyCap;
            _supply.color = supplyUsed >= supplyCap ? new Color(1f, 0.4f, 0.4f) : Color.white;
            int s = Mathf.FloorToInt(seconds);
            _clock.text = (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
            _idleWorkers.text = idleWorkers > 0 ? "Ociosos: " + idleWorkers : "Ociosos: 0";
            _idleWorkers.color = idleWorkers > 0 ? new Color(1f, 0.85f, 0.4f) : new Color(0.6f, 0.65f, 0.7f);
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

        public void SetCommands(List<SquadCommandButton> cmds)
        {
            _commands = cmds ?? new List<SquadCommandButton>();
            for (int i = 0; i < 12; i++)
            {
                var c = i < _commands.Count ? _commands[i] : null;
                _cmdBtn[i].gameObject.SetActive(c != null);
                if (c == null) continue;
                var icon = c.Icon != null ? c.Icon : SquadVisualKit.LoadIcon(c.IconKey);
                _cmdIcon[i].texture = icon;
                _cmdIcon[i].enabled = icon != null;
                _cmdIcon[i].color = c.Enabled ? Color.white : new Color(0.35f, 0.35f, 0.35f);
                _cmdLabel[i].text = icon != null ? "" : c.Label;
                _cmdLabel[i].color = c.Enabled ? Color.white : new Color(0.5f, 0.5f, 0.55f);
                _cmdKey[i].text = c.Hotkey ?? "";
                _cmdBg[i].color = c.Highlight ? new Color(0.25f, 0.42f, 0.3f, 0.95f) : c.Enabled ? new Color(0.12f, 0.17f, 0.26f, 0.95f) : new Color(0.08f, 0.09f, 0.12f, 0.95f);
                _cmdCd[i].fillAmount = Mathf.Clamp01(c.Cooldown01);
            }
        }

        private void ClickCommand(int i)
        {
            if (i < _commands.Count && _commands[i] != null && _commands[i].Enabled) _commands[i].OnClick?.Invoke();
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
                hc.name.text = "F" + (i + 1) + "  " + c.Name;
                hc.level.text = c.Dead ? Mathf.CeilToInt(c.ReviveSeconds) + "s" : c.Level.ToString();
                hc.level.color = c.Dead ? new Color(1f, 0.45f, 0.45f) : Color.white;
                hc.hp.fillAmount = c.Dead ? 0f : c.Hp01;
                hc.hp.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), c.Hp01);
                hc.mp.fillAmount = c.Mp01; hc.xp.fillAmount = c.Xp01;
                hc.frame.color = c.Selected ? new Color(0.2f, 0.34f, 0.24f, 0.95f) : c.Dead ? new Color(0.2f, 0.08f, 0.08f, 0.95f) : new Color(0.12f, 0.17f, 0.26f, 0.95f);
            }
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
            // Restaura a barra de HP (ShowNothing desativa o container pai!)
            _selHpFill.transform.parent.gameObject.SetActive(true);
            _selHpFill.fillAmount = hp01;
            _selHpFill.color = Color.Lerp(new Color(1f, 0.25f, 0.2f), new Color(0.3f, 0.95f, 0.4f), hp01);
            _selMpFill.transform.parent.gameObject.SetActive(mp01 >= 0f); _selMpFill.fillAmount = Mathf.Max(0f, mp01);
            _selXpFill.transform.parent.gameObject.SetActive(xp01 >= 0f); _selXpFill.fillAmount = Mathf.Max(0f, xp01);
            bool hasQueue = queue != null && queue.Count > 0;
            _selStats.text = stats;
            _selStats.rectTransform.sizeDelta = new Vector2(560f, hasQueue ? 36f : 110f);
            for (int i = 0; i < _queueSlots.Count; i++)
            {
                bool on = hasQueue && i < queue.Count;
                _queueSlots[i].btn.gameObject.SetActive(on);
                if (!on) continue;
                _queueSlots[i].label.text = queue[i].label;
                _queueSlots[i].fill.fillAmount = queue[i].progress;
            }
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
            ShowSingle("Expedição ANU", "ANU", null, 0f, "Selecione unidades: arraste uma caixa ou clique.", -1f, -1f,
                "Botão direito: mover/atacar/coletar.  [U] Upgrades  [T] 22 Classes  [Y] Monstros/Naves  [G] Base Arconde  [O] Orbital  [A] Atq-Mover.", null);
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

        // Modais
        public bool ModalOpen => _modal.gameObject.activeSelf;
        public void ShowModal(string title, string body, params (string label, Action onClick)[] buttons)
        {
            _modal.gameObject.SetActive(true);
            _modalTitle.text = title; _modalBody.text = body;
            for (int i = _modalButtons.childCount - 1; i >= 0; i--) Destroy(_modalButtons.GetChild(i).gameObject);
            float w = 240f, gap = 18f, total = buttons.Length * w + (buttons.Length - 1) * gap;
            for (int i = 0; i < buttons.Length; i++)
            {
                var act = buttons[i].onClick;
                var b = MakeButton(_modalButtons, "Btn" + i, new Vector2(360f - total * 0.5f + i * (w + gap), -10f), new Vector2(w, 56f), () => act?.Invoke());
                Label((RectTransform)b.transform, "Txt", buttons[i].label, 17, TextAnchor.MiddleCenter, Vector2.zero, new Vector2(w, 56f), GoldText);
            }
        }
        public void HideModal() { _modal.gameObject.SetActive(false); }

        public bool IsPointerOverHud(Vector2 screen)
        {
            foreach (var rt in new[] { "BottomBar", "TopBar", "ConquestBar", "TacticalBar", "Modal", "Hero0", "Hero1", "Hero2", "Tooltip", "TerraNovaRtsOverlay/TerraNovaRtsDock", "TerraNovaRtsOverlay/TerraNovaBuildStrip" })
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
            // Dica do botão sob o mouse
            var mouse = UnityEngine.InputSystem.Mouse.current;
            if (mouse == null) return;
            var mp = mouse.position.ReadValue();
            string tip = null;
            for (int i = 0; i < 12 && i < _commands.Count; i++)
            {
                if (_commands[i] == null || !_cmdBtn[i].gameObject.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint((RectTransform)_cmdBtn[i].transform, mp, null))
                {
                    var c = _commands[i];
                    tip = "<b>" + c.Label + "</b>" + (string.IsNullOrEmpty(c.Hotkey) ? "" : "  [" + c.Hotkey + "]") +
                          (string.IsNullOrEmpty(c.CostText) ? "" : "\n<color=#9ef>" + c.CostText + "</color>") +
                          (string.IsNullOrEmpty(c.Tooltip) ? "" : "\n" + c.Tooltip);
                    break;
                }
            }
            _tooltip.gameObject.SetActive(tip != null);
            if (tip != null) { _tooltipText.supportRichText = true; _tooltipText.text = tip; }
        }
    }
}
