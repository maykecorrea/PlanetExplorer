using System;
using System.Collections.Generic;
using PlanetDiscover.Core.SquadBattle;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation.SquadBattle
{
    /// <summary>
    /// Tracks pointer enter/exit on an enlarged Build Palette card so hover tooltips
    /// stay synchronized with <see cref="SquadHud"/> without per-frame allocations.
    /// </summary>
    public sealed class SquadBuildPaletteCardHoverRelay : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
    {
        public int CardIndex;
        public Action<int> OnHoverEnter;
        public Action<int> OnHoverExit;

        public void OnPointerEnter(PointerEventData eventData)
        {
            OnHoverEnter?.Invoke(CardIndex);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            OnHoverExit?.Invoke(CardIndex);
        }

        private void OnDisable()
        {
            OnHoverExit?.Invoke(CardIndex);
        }
    }

    public sealed partial class SquadHud
    {
        // Strict neutral obsidian palette (b - r <= 2 on every dark background, zero dark-blue tint)
        private static readonly Color BpOuterBg = new Color(0.031f, 0.031f, 0.035f, 0.96f);       // #080809
        private static readonly Color BpHeaderBg = new Color(0.047f, 0.047f, 0.051f, 0.98f);      // #0C0C0D
        private static readonly Color BpCardBg = new Color(0.043f, 0.043f, 0.047f, 0.98f);        // #0B0B0C
        private static readonly Color BpCardDimBg = new Color(0.027f, 0.027f, 0.031f, 0.95f);     // #070708
        private static readonly Color BpCardLockedBg = new Color(0.035f, 0.024f, 0.024f, 0.96f);  // #090606
        private static readonly Color BpArtBg = new Color(0.024f, 0.024f, 0.027f, 1.00f);         // #060607
        private static readonly Color BpCostBg = new Color(0.027f, 0.027f, 0.031f, 0.98f);        // #070708
        private static readonly Color BpFooterBg = new Color(0.020f, 0.020f, 0.024f, 0.99f);      // #050506
        private static readonly Color BpKeycapBg = new Color(0.047f, 0.047f, 0.043f, 0.97f);      // #0C0C0B
        private static readonly Color BpChipBg = new Color(0.035f, 0.035f, 0.035f, 0.96f);        // #090909
        private static readonly Color BpCloseBg = new Color(0.063f, 0.055f, 0.047f, 0.98f);       // #100E0C

        private static readonly Color BpOuterGold = new Color(0.847f, 0.706f, 0.424f, 0.92f);
        private static readonly Color BpAccentGoldTop = new Color(0.886f, 0.765f, 0.455f, 0.65f);
        private static readonly Color BpInnerHairline = new Color(0.58f, 0.48f, 0.30f, 0.30f);
        private static readonly Color BpDividerGold = new Color(0.58f, 0.48f, 0.30f, 0.42f);
        private static readonly Color BpSoftRed = new Color(1.00f, 0.541f, 0.502f, 1f);           // #FF8A80
        private static readonly Color BpMutedWarm = new Color(0.68f, 0.65f, 0.60f, 1f);
        private static readonly Color BpSupplyColor = new Color(0.54f, 0.88f, 0.66f, 1f);
        private static readonly Color BpTitleIvory = new Color(0.957f, 0.937f, 0.894f, 1f);       // #F4EFE4
        private static readonly Color BpTitleDisabled = new Color(0.60f, 0.57f, 0.52f, 1f);
        private static readonly Color BpArtUnaffordableTint = new Color(0.58f, 0.56f, 0.56f, 1f);
        private static readonly Color BpArtLockedTint = new Color(0.40f, 0.37f, 0.37f, 1f);

        private const int BpSortingOrder = 420;
        private const float BpOuterMargin = 14f;
        private const float BpTopReserve = 96f;
        private const float BpHeaderHeight = SquadBuildPaletteRules.PanelPadTop; // 60f
        private const float BpTopRowHeight = 106f;
        private const float BpFooterHeight = 36f;
        private const float BpArtWidth = 156f;
        private const float BpArtHeight = 98f;
        private const float BpArtInnerPad = 4f;
        private const float BpCostWidth = 104f;
        private const float BpCostHeight = 98f;
        private const float BpSidePad = 7f;
        private const float BpSplitGap = 6f;
        private const float BpKeycapW = 26f;
        private const float BpKeycapH = 22f;
        private const float BpResIconSize = 22f;
        private const float BpHeaderEmblemSize = 28f;
        private const float BpCloseIconSize = 18f;
        private const float BpCardHoverScale = 1.028f;

        private sealed class BuildPaletteCardWidgets
        {
            public GameObject Go;
            public RectTransform Rt;
            public Image Bg;
            public Outline Outline;
            public Button Button;
            public Image ArtBg;
            public Outline ArtOutline;
            public RawImage ArtIcon;
            public GameObject KeycapGo;
            public Text KeycapTxt;
            public RectTransform MineralRowRt;
            public RawImage MineralIcon;
            public Text MineralTxt;
            public RectTransform MetalRowRt;
            public RawImage MetalIcon;
            public Text MetalTxt;
            public Image TagDivider;
            public Text TagTxt;
            public Text NameTxt;
            public SquadCommandButton BoundCmd;
            public bool LastEnabled;
            public bool LastLocked;
            public bool HasBoundState;
        }

        private RectTransform _buildPaletteRoot;
        private Canvas _buildPaletteCanvas;
        private RawImage _bpEmblemIcon;
        private Text _bpTitleTxt;
        private Text _bpHintTxt;
        private RawImage _bpHeaderMinIcon;
        private Text _bpHeaderMinTxt;
        private RawImage _bpHeaderMetIcon;
        private Text _bpHeaderMetTxt;
        private Button _bpCloseBtn;
        private RawImage _bpCloseIcon;
        private Text _bpCloseKeyTxt;
        private Text _bpCloseLabelTxt;
        private Action _bpBackAction;

        private readonly BuildPaletteCardWidgets[] _bpCards = new BuildPaletteCardWidgets[SquadBuildPaletteRules.MaxVisibleCards];
        private readonly List<SquadCommandButton> _bpVisibleItems = new List<SquadCommandButton>(SquadBuildPaletteRules.MaxVisibleCards);

        private int _bpPlayerMinerals;
        private int _bpPlayerMetals;
        private bool _bpIsVoidFaction;
        private int _bpHoveredCardIdx = -1;
        private SquadCommandButton _bpHoveredCmd;
        private RectTransform _bpHoveredAnchor;

        /// <summary>
        /// Supplies live faction and resource context used to render the enlarged Build Palette header
        /// and card affordability indicators.
        /// </summary>
        public void SetBuildPaletteContext(int playerMinerals, int playerMetals, bool isVoidFaction)
        {
            _bpPlayerMinerals = Math.Max(0, playerMinerals);
            _bpPlayerMetals = Math.Max(0, playerMetals);
            _bpIsVoidFaction = isVoidFaction;

            if (_buildPaletteRoot != null && _buildPaletteRoot.gameObject.activeSelf)
                RefreshBuildPaletteHeader();
        }

        private void BuildBuildPalette()
        {
            if (Root == null) return;
            if (_buildPaletteRoot != null) return;

            var rootGo = new GameObject("BuildPalettePanel", typeof(RectTransform), typeof(Image), typeof(Canvas), typeof(GraphicRaycaster));
            rootGo.layer = Root.gameObject.layer;
            rootGo.transform.SetParent(Root, false);

            _buildPaletteRoot = (RectTransform)rootGo.transform;
            _buildPaletteRoot.anchorMin = new Vector2(1f, 0f);
            _buildPaletteRoot.anchorMax = new Vector2(1f, 0f);
            _buildPaletteRoot.pivot = new Vector2(1f, 0f);
            _buildPaletteRoot.sizeDelta = new Vector2(SquadBuildPaletteRules.PanelWidthBase, SquadBuildPaletteRules.PanelHeightBase);
            _buildPaletteRoot.anchoredPosition = new Vector2(-BpOuterMargin, BpOuterMargin);

            var rootImg = rootGo.GetComponent<Image>();
            rootImg.sprite = WhiteSprite;
            rootImg.color = BpOuterBg;
            rootImg.raycastTarget = true; // Absorb clicks so terrain/selection never fires behind the palette

            var outerOutline = rootGo.AddComponent<Outline>();
            outerOutline.effectColor = BpOuterGold;
            outerOutline.effectDistance = new Vector2(1.5f, -1.5f);
            outerOutline.useGraphicAlpha = false;

            _buildPaletteCanvas = rootGo.GetComponent<Canvas>();
            _buildPaletteCanvas.overrideSorting = true;
            _buildPaletteCanvas.sortingOrder = BpSortingOrder;

            var raycaster = rootGo.GetComponent<GraphicRaycaster>();
            raycaster.blockingObjects = GraphicRaycaster.BlockingObjects.None;

            // Inner recessed hairline frame (4px inset)
            BuildFrameHairlines(_buildPaletteRoot, "InnerBezel", 4f, BpInnerHairline);

            // Subtle top gold accent hairline
            AddBorderEdge(_buildPaletteRoot, "TopGoldAccent",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(1f, -2f), new Vector2(-1f, 0f), BpAccentGoldTop);

            BuildBuildPaletteHeader();
            BuildBuildPaletteGrid();

            float initW = Root.rect.width > 100f ? Root.rect.width : SquadHudLayoutMetrics.ReferenceWidth;
            float initH = Root.rect.height > 100f ? Root.rect.height : SquadHudLayoutMetrics.ReferenceHeight;
            ApplyBuildPaletteLayout(initW, initH);

            rootGo.SetActive(false);
        }

        private void BuildBuildPaletteHeader()
        {
            var headerGo = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerGo.transform.SetParent(_buildPaletteRoot, false);
            var headerRt = (RectTransform)headerGo.transform;
            headerRt.anchorMin = new Vector2(0f, 1f);
            headerRt.anchorMax = new Vector2(1f, 1f);
            headerRt.pivot = new Vector2(0.5f, 1f);
            headerRt.offsetMin = new Vector2(1f, -BpHeaderHeight);
            headerRt.offsetMax = new Vector2(-1f, -1f);
            var headerImg = headerGo.GetComponent<Image>();
            headerImg.sprite = WhiteSprite;
            headerImg.color = BpHeaderBg;
            headerImg.raycastTarget = true;

            // Bottom gold-dim divider separating header from card grid
            AddBorderEdge(headerRt, "HeaderDivider",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(12f, 0f), new Vector2(-12f, 1f), BpDividerGold);

            // Emblem icon (28x28)
            var emblemTex = LoadTextureCached(SquadBuildPaletteRules.BuildEmblemIconPath);
            _bpEmblemIcon = CreateCenteredRawImage(headerRt, "BuildEmblem",
                new Vector2(18f, -16f), new Vector2(BpHeaderEmblemSize, BpHeaderEmblemSize), emblemTex);

            // Title (18 Bold gold)
            _bpTitleTxt = Label(headerRt, "PaletteTitle", "", 18, TextAnchor.MiddleLeft,
                new Vector2(54f, -8f), new Vector2(360f, 26f), GoldText, useTitleFont: true);
            _bpTitleTxt.fontStyle = FontStyle.Bold;
            _bpTitleTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bpTitleTxt.verticalOverflow = VerticalWrapMode.Overflow;
            SetBestFit(_bpTitleTxt, 13, 18);

            // Subtitle hint (11 muted)
            _bpHintTxt = Label(headerRt, "PaletteHint", "", 11, TextAnchor.MiddleLeft,
                new Vector2(54f, -34f), new Vector2(410f, 18f), BpMutedWarm);
            _bpHintTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bpHintTxt.verticalOverflow = VerticalWrapMode.Overflow;
            SetBestFit(_bpHintTxt, 10, 12);

            // Live mineral resource chip
            BuildHeaderResourceChip(headerRt, "MineralChip", new Vector2(502f, -13f),
                SquadBuildPaletteRules.MineralsIconPath, GoldText, out _bpHeaderMinIcon, out _bpHeaderMinTxt);

            // Live metal resource chip
            BuildHeaderResourceChip(headerRt, "MetalChip", new Vector2(628f, -13f),
                SquadBuildPaletteRules.MetalsIconPath, BpTitleIvory, out _bpHeaderMetIcon, out _bpHeaderMetTxt);

            // Close button [V] Voltar (anchored top-right inside header)
            var closeGo = new GameObject("CloseBackBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeGo.transform.SetParent(headerRt, false);
            var closeRt = (RectTransform)closeGo.transform;
            closeRt.anchorMin = new Vector2(1f, 1f);
            closeRt.anchorMax = new Vector2(1f, 1f);
            closeRt.pivot = new Vector2(1f, 1f);
            closeRt.anchoredPosition = new Vector2(-18f, -12f);
            closeRt.sizeDelta = new Vector2(124f, 36f);

            var closeBg = closeGo.GetComponent<Image>();
            closeBg.sprite = WhiteSprite;
            closeBg.color = BpCloseBg;
            closeBg.raycastTarget = true;

            var closeOutline = closeGo.AddComponent<Outline>();
            closeOutline.effectColor = GoldBorder;
            closeOutline.effectDistance = new Vector2(1f, -1f);
            closeOutline.useGraphicAlpha = false;

            _bpCloseBtn = closeGo.GetComponent<Button>();
            var cb = _bpCloseBtn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.16f, 1.12f, 1.04f, 1f);
            cb.pressedColor = new Color(0.86f, 0.82f, 0.74f, 1f);
            cb.selectedColor = Color.white;
            _bpCloseBtn.colors = cb;
            _bpCloseBtn.onClick.AddListener(OnBuildPaletteCloseClicked);

            AddHoverEffect(closeGo, closeOutline, GoldBorderBright, 1.032f);

            var closeTex = LoadTextureCached(SquadBuildPaletteRules.CloseIconPath);
            _bpCloseIcon = CreateCenteredRawImage(closeRt, "CloseIcon",
                new Vector2(10f, -9f), new Vector2(BpCloseIconSize, BpCloseIconSize), closeTex);

            var closeKeyGo = new GameObject("CloseKeycap", typeof(RectTransform), typeof(Image));
            closeKeyGo.transform.SetParent(closeRt, false);
            var closeKeyRt = (RectTransform)closeKeyGo.transform;
            closeKeyRt.anchorMin = closeKeyRt.anchorMax = new Vector2(0f, 1f);
            closeKeyRt.pivot = new Vector2(0f, 1f);
            closeKeyRt.anchoredPosition = new Vector2(33f, -8f);
            closeKeyRt.sizeDelta = new Vector2(22f, 20f);
            var closeKeyImg = closeKeyGo.GetComponent<Image>();
            closeKeyImg.sprite = WhiteSprite;
            closeKeyImg.color = BpKeycapBg;
            closeKeyImg.raycastTarget = false;
            var closeKeyOl = closeKeyGo.AddComponent<Outline>();
            closeKeyOl.effectColor = BpDividerGold;
            closeKeyOl.effectDistance = new Vector2(1f, -1f);

            _bpCloseKeyTxt = Label(closeKeyRt, "KeyTxt", "V", 11, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(22f, 20f), GoldText, useTitleFont: true);
            _bpCloseKeyTxt.fontStyle = FontStyle.Bold;
            _bpCloseKeyTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bpCloseKeyTxt.verticalOverflow = VerticalWrapMode.Overflow;

            _bpCloseLabelTxt = Label(closeRt, "CloseLabel", "", 12, TextAnchor.MiddleLeft,
                new Vector2(60f, -4f), new Vector2(58f, 28f), BpTitleIvory, useTitleFont: true);
            _bpCloseLabelTxt.fontStyle = FontStyle.Bold;
            _bpCloseLabelTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            _bpCloseLabelTxt.verticalOverflow = VerticalWrapMode.Overflow;
            SetBestFit(_bpCloseLabelTxt, 10, 12);
        }

        private void BuildHeaderResourceChip(Transform parent, string name, Vector2 topLeftPos, string iconPath, Color valueColor, out RawImage iconOut, out Text valueOut)
        {
            var chipGo = new GameObject(name, typeof(RectTransform), typeof(Image));
            chipGo.transform.SetParent(parent, false);
            var chipRt = (RectTransform)chipGo.transform;
            chipRt.anchorMin = chipRt.anchorMax = new Vector2(0f, 1f);
            chipRt.pivot = new Vector2(0f, 1f);
            chipRt.anchoredPosition = topLeftPos;
            chipRt.sizeDelta = new Vector2(116f, 34f);

            var chipImg = chipGo.GetComponent<Image>();
            chipImg.sprite = WhiteSprite;
            chipImg.color = BpChipBg;
            chipImg.raycastTarget = false;

            var chipOl = chipGo.AddComponent<Outline>();
            chipOl.effectColor = BpDividerGold;
            chipOl.effectDistance = new Vector2(1f, -1f);

            var iconTex = LoadTextureCached(iconPath);
            iconOut = CreateCenteredRawImage(chipRt, "Icon",
                new Vector2(10f, -6f), new Vector2(BpResIconSize, BpResIconSize), iconTex);

            valueOut = Label(chipRt, "Value", "0", 15, TextAnchor.MiddleLeft,
                new Vector2(38f, -4f), new Vector2(70f, 26f), valueColor, useTitleFont: true);
            valueOut.fontStyle = FontStyle.Bold;
            valueOut.horizontalOverflow = HorizontalWrapMode.Wrap;
            valueOut.verticalOverflow = VerticalWrapMode.Overflow;
            SetBestFit(valueOut, 11, 15);
        }

        private void BuildBuildPaletteGrid()
        {
            var mineralsTex = LoadTextureCached(SquadBuildPaletteRules.MineralsIconPath);
            var metalsTex = LoadTextureCached(SquadBuildPaletteRules.MetalsIconPath);

            float cardW = SquadBuildPaletteRules.CardWidthBase;
            float cardH = SquadBuildPaletteRules.CardHeightBase;

            for (int i = 0; i < SquadBuildPaletteRules.MaxVisibleCards; i++)
            {
                int row = i / SquadBuildPaletteRules.Columns;
                int col = i % SquadBuildPaletteRules.Columns;
                float x = SquadBuildPaletteRules.PanelPadX + col * (cardW + SquadBuildPaletteRules.GridGapX);
                float y = -(SquadBuildPaletteRules.PanelPadTop + row * (cardH + SquadBuildPaletteRules.GridGapY));

                _bpCards[i] = CreateBuildPaletteCard(i, new Vector2(x, y), new Vector2(cardW, cardH), mineralsTex, metalsTex);
            }
        }

        private BuildPaletteCardWidgets CreateBuildPaletteCard(int index, Vector2 pos, Vector2 size, Texture2D mineralsTex, Texture2D metalsTex)
        {
            var w = new BuildPaletteCardWidgets();

            var cardGo = new GameObject("BuildCard_" + index, typeof(RectTransform), typeof(Image), typeof(Button));
            cardGo.transform.SetParent(_buildPaletteRoot, false);
            var cardRt = (RectTransform)cardGo.transform;
            cardRt.anchorMin = cardRt.anchorMax = new Vector2(0f, 1f);
            cardRt.pivot = new Vector2(0.5f, 0.5f);
            // Adjust anchoredPosition for center pivot so top-left aligns exactly with (pos.x, pos.y)
            cardRt.anchoredPosition = new Vector2(pos.x + size.x * 0.5f, pos.y - size.y * 0.5f);
            cardRt.sizeDelta = size;

            var cardBg = cardGo.GetComponent<Image>();
            cardBg.sprite = WhiteSprite;
            cardBg.color = BpCardBg;
            cardBg.raycastTarget = true;

            var cardOutline = cardGo.AddComponent<Outline>();
            cardOutline.effectColor = GoldBorder;
            cardOutline.effectDistance = new Vector2(1.25f, -1.25f);
            cardOutline.useGraphicAlpha = false;

            var btn = cardGo.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.08f, 1.06f, 1.02f, 1f);
            cb.pressedColor = new Color(0.88f, 0.85f, 0.80f, 1f);
            cb.selectedColor = Color.white;
            btn.colors = cb;
            btn.interactable = true; // Keep hover/tooltip active even when unaffordable or locked
            int capturedIndex = index;
            btn.onClick.AddListener(() => OnBuildPaletteCardClicked(capturedIndex));

            AddHoverEffect(cardGo, cardOutline, GoldBorderBright, BpCardHoverScale);

            var hoverRelay = cardGo.AddComponent<SquadBuildPaletteCardHoverRelay>();
            hoverRelay.CardIndex = index;
            hoverRelay.OnHoverEnter = OnBuildPaletteCardHoverEnter;
            hoverRelay.OnHoverExit = OnBuildPaletteCardHoverExit;

            // Top Split Row (106px height, top inset 3px)
            float topRowTopY = -3f;
            float artY = topRowTopY - (BpTopRowHeight - BpArtHeight) * 0.5f; // -7f
            float costX = BpSidePad + BpArtWidth + BpSplitGap;                // 169f

            // Left 2D Artwork Viewport (156x98, #060607 recessed frame)
            var artFrameGo = new GameObject("ArtViewport", typeof(RectTransform), typeof(Image));
            artFrameGo.transform.SetParent(cardRt, false);
            var artFrameRt = (RectTransform)artFrameGo.transform;
            artFrameRt.anchorMin = artFrameRt.anchorMax = new Vector2(0f, 1f);
            artFrameRt.pivot = new Vector2(0f, 1f);
            artFrameRt.anchoredPosition = new Vector2(BpSidePad, artY);
            artFrameRt.sizeDelta = new Vector2(BpArtWidth, BpArtHeight);
            var artBg = artFrameGo.GetComponent<Image>();
            artBg.sprite = WhiteSprite;
            artBg.color = BpArtBg;
            artBg.raycastTarget = false;
            var artOutline = artFrameGo.AddComponent<Outline>();
            artOutline.effectColor = BpDividerGold;
            artOutline.effectDistance = new Vector2(1f, -1f);

            var artGo = new GameObject("BuildingArt2D", typeof(RectTransform), typeof(RawImage));
            artGo.transform.SetParent(artFrameRt, false);
            var artRt = (RectTransform)artGo.transform;
            artRt.anchorMin = artRt.anchorMax = new Vector2(0.5f, 0.5f);
            artRt.pivot = new Vector2(0.5f, 0.5f);
            artRt.anchoredPosition = Vector2.zero;
            artRt.sizeDelta = new Vector2(BpArtWidth - BpArtInnerPad * 2f, BpArtHeight - BpArtInnerPad * 2f);
            var artIcon = artGo.GetComponent<RawImage>();
            artIcon.raycastTarget = false;
            artIcon.enabled = false;

            // Top-left sleek hotkey keycap (26x22) inside artwork viewport
            var keyGo = new GameObject("HotkeyCap", typeof(RectTransform), typeof(Image));
            keyGo.transform.SetParent(artFrameRt, false);
            var keyRt = (RectTransform)keyGo.transform;
            keyRt.anchorMin = keyRt.anchorMax = new Vector2(0f, 1f);
            keyRt.pivot = new Vector2(0f, 1f);
            keyRt.anchoredPosition = new Vector2(4f, -4f);
            keyRt.sizeDelta = new Vector2(BpKeycapW, BpKeycapH);
            var keyImg = keyGo.GetComponent<Image>();
            keyImg.sprite = WhiteSprite;
            keyImg.color = BpKeycapBg;
            keyImg.raycastTarget = false;
            var keyOl = keyGo.AddComponent<Outline>();
            keyOl.effectColor = GoldBorder;
            keyOl.effectDistance = new Vector2(1f, -1f);

            var keyTxt = Label(keyRt, "Key", "", 12, TextAnchor.MiddleCenter,
                Vector2.zero, new Vector2(BpKeycapW, BpKeycapH), GoldText, useTitleFont: true);
            keyTxt.fontStyle = FontStyle.Bold;
            keyTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            keyTxt.verticalOverflow = VerticalWrapMode.Overflow;
            SetBestFit(keyTxt, 10, 12);

            // Right Side Cost Column (104x98, #070708 recessed pill)
            var costGo = new GameObject("SideCostColumn", typeof(RectTransform), typeof(Image));
            costGo.transform.SetParent(cardRt, false);
            var costRt = (RectTransform)costGo.transform;
            costRt.anchorMin = costRt.anchorMax = new Vector2(0f, 1f);
            costRt.pivot = new Vector2(0f, 1f);
            costRt.anchoredPosition = new Vector2(costX, artY);
            costRt.sizeDelta = new Vector2(BpCostWidth, BpCostHeight);
            var costBg = costGo.GetComponent<Image>();
            costBg.sprite = WhiteSprite;
            costBg.color = BpCostBg;
            costBg.raycastTarget = false;
            var costOl = costGo.AddComponent<Outline>();
            costOl.effectColor = BpDividerGold;
            costOl.effectDistance = new Vector2(1f, -1f);

            // Crystal/Mineral cost row
            var minRowRt = CreateCostRow(costRt, "MineralCostRow", new Vector2(0f, -9f), mineralsTex, GoldText, out var minIcon, out var minTxt);

            // Metal cost row (hidden cleanly when CostMetals <= 0)
            var metRowRt = CreateCostRow(costRt, "MetalCostRow", new Vector2(0f, -38f), metalsTex, BpTitleIvory, out var metIcon, out var metTxt);

            // Subtle divider above supply/footprint/req tag
            var tagDivGo = new GameObject("TagDivider", typeof(RectTransform), typeof(Image));
            tagDivGo.transform.SetParent(costRt, false);
            var tagDivRt = (RectTransform)tagDivGo.transform;
            tagDivRt.anchorMin = new Vector2(0f, 1f);
            tagDivRt.anchorMax = new Vector2(1f, 1f);
            tagDivRt.pivot = new Vector2(0.5f, 1f);
            tagDivRt.offsetMin = new Vector2(8f, -70f);
            tagDivRt.offsetMax = new Vector2(-8f, -69f);
            var tagDivImg = tagDivGo.GetComponent<Image>();
            tagDivImg.sprite = WhiteSprite;
            tagDivImg.color = BpInnerHairline;
            tagDivImg.raycastTarget = false;

            var tagTxt = Label(costRt, "MetaTag", "", 10, TextAnchor.MiddleCenter,
                new Vector2(4f, -71f), new Vector2(BpCostWidth - 8f, 24f), BpMutedWarm);
            tagTxt.fontStyle = FontStyle.Bold;
            tagTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            tagTxt.verticalOverflow = VerticalWrapMode.Overflow;
            tagTxt.lineSpacing = 0.92f;
            SetBestFit(tagTxt, 10, 11);

            // Bottom Name Footer Strip (36px, #050506 + 1px top gold-dim divider)
            var footerGo = new GameObject("NameFooter", typeof(RectTransform), typeof(Image));
            footerGo.transform.SetParent(cardRt, false);
            var footerRt = (RectTransform)footerGo.transform;
            footerRt.anchorMin = new Vector2(0f, 0f);
            footerRt.anchorMax = new Vector2(1f, 0f);
            footerRt.pivot = new Vector2(0.5f, 0f);
            footerRt.offsetMin = new Vector2(1f, 1f);
            footerRt.offsetMax = new Vector2(-1f, 1f + BpFooterHeight);
            var footerImg = footerGo.GetComponent<Image>();
            footerImg.sprite = WhiteSprite;
            footerImg.color = BpFooterBg;
            footerImg.raycastTarget = false;

            AddBorderEdge(footerRt, "FooterDivider",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0f, -1f), new Vector2(0f, 0f), BpDividerGold);

            var nameGo = new GameObject("BuildingFullName", typeof(RectTransform), typeof(Text));
            nameGo.transform.SetParent(footerRt, false);
            var nameRt = (RectTransform)nameGo.transform;
            nameRt.anchorMin = Vector2.zero;
            nameRt.anchorMax = Vector2.one;
            nameRt.offsetMin = new Vector2(6f, 2f);
            nameRt.offsetMax = new Vector2(-6f, -2f);
            var nameTxt = nameGo.GetComponent<Text>();
            nameTxt.font = _titleFont != null ? _titleFont : _font;
            nameTxt.fontSize = 13;
            nameTxt.fontStyle = FontStyle.Bold;
            nameTxt.alignment = TextAnchor.MiddleCenter;
            nameTxt.color = BpTitleIvory;
            nameTxt.raycastTarget = false;
            nameTxt.horizontalOverflow = HorizontalWrapMode.Wrap;
            nameTxt.verticalOverflow = VerticalWrapMode.Overflow;
            nameTxt.lineSpacing = 0.94f;
            SetBestFit(nameTxt, 10, 14);

            w.Go = cardGo;
            w.Rt = cardRt;
            w.Bg = cardBg;
            w.Outline = cardOutline;
            w.Button = btn;
            w.ArtBg = artBg;
            w.ArtOutline = artOutline;
            w.ArtIcon = artIcon;
            w.KeycapGo = keyGo;
            w.KeycapTxt = keyTxt;
            w.MineralRowRt = minRowRt;
            w.MineralIcon = minIcon;
            w.MineralTxt = minTxt;
            w.MetalRowRt = metRowRt;
            w.MetalIcon = metIcon;
            w.MetalTxt = metTxt;
            w.TagDivider = tagDivImg;
            w.TagTxt = tagTxt;
            w.NameTxt = nameTxt;
            return w;
        }

        private RectTransform CreateCostRow(Transform parent, string name, Vector2 pos, Texture2D iconTex, Color valueColor, out RawImage iconOut, out Text valueOut)
        {
            var rowGo = new GameObject(name, typeof(RectTransform));
            rowGo.transform.SetParent(parent, false);
            var rowRt = (RectTransform)rowGo.transform;
            rowRt.anchorMin = rowRt.anchorMax = new Vector2(0f, 1f);
            rowRt.pivot = new Vector2(0f, 1f);
            rowRt.anchoredPosition = pos;
            rowRt.sizeDelta = new Vector2(BpCostWidth, 26f);

            iconOut = CreateCenteredRawImage(rowRt, "Icon",
                new Vector2(9f, -2f), new Vector2(BpResIconSize, BpResIconSize), iconTex);

            valueOut = Label(rowRt, "Cost", "0", 16, TextAnchor.MiddleLeft,
                new Vector2(36f, 0f), new Vector2(BpCostWidth - 42f, 26f), valueColor, useTitleFont: true);
            valueOut.fontStyle = FontStyle.Bold;
            valueOut.horizontalOverflow = HorizontalWrapMode.Wrap;
            valueOut.verticalOverflow = VerticalWrapMode.Overflow;
            SetBestFit(valueOut, 12, 16);

            return rowRt;
        }

        private static RawImage CreateCenteredRawImage(Transform parent, string name, Vector2 topLeftPos, Vector2 boxSize, Texture tex)
        {
            var holderGo = new GameObject(name + "Box", typeof(RectTransform));
            holderGo.transform.SetParent(parent, false);
            var holderRt = (RectTransform)holderGo.transform;
            holderRt.anchorMin = holderRt.anchorMax = new Vector2(0f, 1f);
            holderRt.pivot = new Vector2(0f, 1f);
            holderRt.anchoredPosition = topLeftPos;
            holderRt.sizeDelta = boxSize;

            var imgGo = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            imgGo.transform.SetParent(holderRt, false);
            var imgRt = (RectTransform)imgGo.transform;
            imgRt.anchorMin = imgRt.anchorMax = new Vector2(0.5f, 0.5f);
            imgRt.pivot = new Vector2(0.5f, 0.5f);
            imgRt.anchoredPosition = Vector2.zero;
            imgRt.sizeDelta = boxSize;

            var ri = imgGo.GetComponent<RawImage>();
            ri.texture = tex;
            ri.enabled = tex != null;
            ri.raycastTarget = false;
            if (tex != null)
                FitRawImageInBox(ri, tex, boxSize.x, boxSize.y);
            return ri;
        }

        private static void BuildFrameHairlines(Transform parent, string prefix, float inset, Color color)
        {
            AddBorderEdge(parent, prefix + "_Top",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(inset, -inset - 1f), new Vector2(-inset, -inset), color);
            AddBorderEdge(parent, prefix + "_Bottom",
                new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(inset, inset), new Vector2(-inset, inset + 1f), color);
            AddBorderEdge(parent, prefix + "_Left",
                new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(inset, inset), new Vector2(inset + 1f, -inset), color);
            AddBorderEdge(parent, prefix + "_Right",
                new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(-inset - 1f, inset), new Vector2(-inset, -inset), color);
        }

        private void ApplyBuildPaletteLayout(float rootW, float rootH)
        {
            if (_buildPaletteRoot == null) return;
            var rect = SquadBuildPaletteRules.ComputePaletteRect(rootW, rootH, BpOuterMargin, BpTopReserve);
            _buildPaletteRoot.sizeDelta = new Vector2(SquadBuildPaletteRules.PanelWidthBase, SquadBuildPaletteRules.PanelHeightBase);
            _buildPaletteRoot.localScale = new Vector3(rect.Scale, rect.Scale, 1f);
            float rightOffset = -(rootW - rect.Right);
            float bottomOffset = rootH - rect.Bottom;
            _buildPaletteRoot.anchoredPosition = new Vector2(rightOffset, bottomOffset);
        }

        private bool UpdateBuildPalette(List<SquadCommandButton> allCommands)
        {
            _bpVisibleItems.Clear();
            _bpBackAction = null;

            if (allCommands != null)
            {
                for (int i = 0; i < allCommands.Count; i++)
                {
                    var cmd = allCommands[i];
                    if (cmd == null) continue;
                    if (cmd.IsBuildItem)
                    {
                        if (_bpVisibleItems.Count < SquadBuildPaletteRules.MaxVisibleCards)
                            _bpVisibleItems.Add(cmd);
                    }
                    else if (_bpBackAction == null && string.Equals(cmd.Hotkey, "V", StringComparison.OrdinalIgnoreCase))
                    {
                        _bpBackAction = cmd.OnClick;
                    }
                }
            }

            if (_buildPaletteRoot == null)
                return false;

            if (_bpVisibleItems.Count == 0)
            {
                ClearBuildPaletteHover();
                if (_buildPaletteRoot.gameObject.activeSelf)
                    _buildPaletteRoot.gameObject.SetActive(false);
                return false;
            }

            if (!_buildPaletteRoot.gameObject.activeSelf)
                _buildPaletteRoot.gameObject.SetActive(true);

            if (_buildPaletteCanvas != null)
            {
                if (!_buildPaletteCanvas.overrideSorting) _buildPaletteCanvas.overrideSorting = true;
                if (_buildPaletteCanvas.sortingOrder != BpSortingOrder) _buildPaletteCanvas.sortingOrder = BpSortingOrder;
            }

            if (Root != null && Root.rect.width > 100f && Root.rect.height > 100f)
                ApplyBuildPaletteLayout(Root.rect.width, Root.rect.height);

            RefreshBuildPaletteHeader();

            for (int i = 0; i < SquadBuildPaletteRules.MaxVisibleCards; i++)
            {
                var card = _bpCards[i];
                if (card == null) continue;

                bool active = i < _bpVisibleItems.Count;
                if (card.Go.activeSelf != active)
                    card.Go.SetActive(active);

                if (!active)
                {
                    card.BoundCmd = null;
                    card.HasBoundState = false;
                    if (_bpHoveredCardIdx == i) ClearBuildPaletteHover();
                    continue;
                }

                BindBuildPaletteCard(i, card, _bpVisibleItems[i]);
            }

            return true;
        }

        private void RefreshBuildPaletteHeader()
        {
            if (_bpTitleTxt != null)
            {
                _bpTitleTxt.text = _bpIsVoidFaction
                    ? LocOr7("bp.title_archon",
                        "ARCHON BUILDINGS", "CONSTRUÇÕES ARCONDE", "CONSTRUÇÕES ARCONDE",
                        "执政官建筑", "BÂTIMENTS ARCHONTE", "ARCHON-GEBÄUDE", "مباني الأركون")
                    : LocOr7("bp.title_anu",
                        "ANU BUILDINGS", "CONSTRUÇÕES ANU", "CONSTRUÇÕES ANU",
                        "ANU 建筑", "BÂTIMENTS ANU", "ANU-GEBÄUDE", "مباني أنو");
            }

            if (_bpHintTxt != null)
            {
                _bpHintTxt.text = LocOr7("bp.hint",
                    "Click a building or press its hotkey",
                    "Clique em uma construção ou pressione a tecla",
                    "Clique numa construção ou prima a tecla",
                    "点击建筑或按快捷键",
                    "Cliquez un bâtiment ou pressez la touche",
                    "Gebäude klicken oder Taste drücken",
                    "انقر على مبنى أو اضغط مفتاحه");
            }

            if (_bpCloseLabelTxt != null)
            {
                _bpCloseLabelTxt.text = LocOr7("bp.back",
                    "Back", "Voltar", "Voltar", "返回", "Retour", "Zurück", "رجوع");
            }

            if (_bpHeaderMinTxt != null)
                _bpHeaderMinTxt.text = _bpPlayerMinerals.ToString();

            if (_bpHeaderMetTxt != null)
                _bpHeaderMetTxt.text = _bpPlayerMetals.ToString();
        }

        private void BindBuildPaletteCard(int index, BuildPaletteCardWidgets card, SquadCommandButton cmd)
        {
            card.BoundCmd = cmd;
            if (_bpHoveredCardIdx == index)
                _bpHoveredCmd = cmd;

            bool isLocked = !string.IsNullOrWhiteSpace(cmd.MissingReqLabel);
            bool affordMin = cmd.CostMinerals <= 0 || cmd.CanAffordMinerals || _bpPlayerMinerals >= cmd.CostMinerals;
            bool affordMet = cmd.CostMetals <= 0 || cmd.CanAffordMetals || _bpPlayerMetals >= cmd.CostMetals;
            bool isEnabled = cmd.Enabled;

            // Artwork (unique 512x512 icon_mod_* preserved in aspect)
            var artTex = cmd.Icon != null ? cmd.Icon : LoadCommandIconCached(cmd.IconKey);
            card.ArtIcon.texture = artTex;
            card.ArtIcon.enabled = artTex != null;
            if (artTex != null)
                FitRawImageInBox(card.ArtIcon, artTex, BpArtWidth - BpArtInnerPad * 2f, BpArtHeight - BpArtInnerPad * 2f);
            card.ArtIcon.color = isEnabled ? Color.white : (isLocked ? BpArtLockedTint : BpArtUnaffordableTint);

            // Hotkey keycap
            bool hasKey = !string.IsNullOrEmpty(cmd.Hotkey);
            if (card.KeycapGo.activeSelf != hasKey)
                card.KeycapGo.SetActive(hasKey);
            if (hasKey)
            {
                card.KeycapTxt.text = cmd.Hotkey;
                card.KeycapTxt.color = isEnabled ? GoldText : BpMutedWarm;
            }

            // Side cost column
            bool showMin = cmd.CostMinerals > 0 || cmd.CostMetals <= 0;
            bool showMet = cmd.CostMetals > 0;
            if (card.MineralRowRt.gameObject.activeSelf != showMin)
                card.MineralRowRt.gameObject.SetActive(showMin);
            if (card.MetalRowRt.gameObject.activeSelf != showMet)
                card.MetalRowRt.gameObject.SetActive(showMet);

            if (showMin)
            {
                float minY = showMet ? -9f : -23f;
                card.MineralRowRt.anchoredPosition = new Vector2(0f, minY);
                card.MineralTxt.text = cmd.CostMinerals.ToString();
                card.MineralTxt.color = affordMin ? GoldText : BpSoftRed;
            }
            if (showMet)
            {
                card.MetalRowRt.anchoredPosition = new Vector2(0f, -38f);
                card.MetalTxt.text = cmd.CostMetals.ToString();
                card.MetalTxt.color = affordMet ? BpTitleIvory : BpSoftRed;
            }

            // Bottom subtle tag (+Sup / NxN / Req: Name)
            string tagText;
            Color tagColor;
            if (isLocked)
            {
                string reqShort = CompactRequirementLabel(cmd.MissingReqLabel);
                tagText = LocFormat7("bp.req_fmt",
                    "Req: {0}", "Req: {0}", "Req: {0}", "需要: {0}", "Req : {0}", "Ben.: {0}", "يتطلب: {0}",
                    reqShort);
                tagColor = BpSoftRed;
            }
            else if (cmd.SupplyProvided > 0)
            {
                tagText = LocFormat7("bp.sup_fmt",
                    "+{0} Sup", "+{0} Sup", "+{0} Sup", "+{0} 补给", "+{0} Sup", "+{0} Vers.", "+{0} إمداد",
                    cmd.SupplyProvided);
                tagColor = BpSupplyColor;
            }
            else
            {
                tagText = SquadBuildPaletteRules.FormatSupplyOrFootprintTag(0, cmd.FootprintTiles);
                tagColor = BpMutedWarm;
            }

            bool hasTag = !string.IsNullOrEmpty(tagText);
            card.TagDivider.gameObject.SetActive(hasTag);
            card.TagTxt.gameObject.SetActive(hasTag);
            if (hasTag)
            {
                card.TagTxt.text = tagText;
                card.TagTxt.color = tagColor;
            }

            // Full untruncated building name underneath (ZERO ShortLabel / ZERO Truncate)
            card.NameTxt.text = SquadBuildPaletteRules.ResolveDisplayTitle(cmd.Label);
            card.NameTxt.color = isEnabled ? BpTitleIvory : BpTitleDisabled;

            // Card state colors (preserve active hover bright border while hovered in same state)
            card.Bg.color = isEnabled ? BpCardBg : (isLocked ? BpCardLockedBg : BpCardDimBg);
            bool stateChanged = !card.HasBoundState || card.LastEnabled != isEnabled || card.LastLocked != isLocked;
            if (_bpHoveredCardIdx != index || stateChanged)
                card.Outline.effectColor = isEnabled ? GoldBorder : GoldBorderDim;
            card.ArtOutline.effectColor = isEnabled ? BpDividerGold : BpInnerHairline;
            card.LastEnabled = isEnabled;
            card.LastLocked = isLocked;
            card.HasBoundState = true;
        }

        private static string CompactRequirementLabel(string fullReqName)
        {
            if (string.IsNullOrWhiteSpace(fullReqName)) return string.Empty;
            string clean = fullReqName.Trim();
            if (clean.Length <= 11) return clean;
            int space = clean.IndexOf(' ');
            if (space > 0) return clean.Substring(0, space);
            return clean;
        }

        private void OnBuildPaletteCardClicked(int index)
        {
            if (index < 0 || index >= _bpCards.Length) return;
            var card = _bpCards[index];
            var cmd = card != null ? card.BoundCmd : null;
            if (cmd != null && cmd.Enabled)
                cmd.OnClick?.Invoke();
        }

        private void OnBuildPaletteCloseClicked()
        {
            _bpBackAction?.Invoke();
        }

        private void OnBuildPaletteCardHoverEnter(int index)
        {
            if (index < 0 || index >= _bpCards.Length) return;
            var card = _bpCards[index];
            if (card == null || card.BoundCmd == null || !card.Go.activeInHierarchy) return;
            _bpHoveredCardIdx = index;
            _bpHoveredCmd = card.BoundCmd;
            _bpHoveredAnchor = card.Rt;
        }

        private void OnBuildPaletteCardHoverExit(int index)
        {
            if (_bpHoveredCardIdx == index)
                ClearBuildPaletteHover();
        }

        private void ClearBuildPaletteHover()
        {
            _bpHoveredCardIdx = -1;
            _bpHoveredCmd = null;
            _bpHoveredAnchor = null;
        }

        private bool IsPointerOverBuildPalette(Vector2 screen)
        {
            return _buildPaletteRoot != null
                && _buildPaletteRoot.gameObject.activeInHierarchy
                && RectTransformUtility.RectangleContainsScreenPoint(_buildPaletteRoot, screen, null);
        }

        partial void CollectBuildPaletteTooltip(Vector2 screenPos, ref string tip, ref Texture tipIcon, ref RectTransform anchorRt)
        {
            if (tip != null) return;
            if (TryGetBuildPaletteTooltip(screenPos, out string bpTip, out Texture bpIcon, out RectTransform bpAnchor))
            {
                tip = bpTip;
                tipIcon = bpIcon;
                anchorRt = bpAnchor;
            }
        }

        private bool TryGetBuildPaletteTooltip(Vector2 screenPos, out string tip, out Texture tipIcon, out RectTransform anchorRt)
        {
            tip = null;
            tipIcon = null;
            anchorRt = null;

            if (_buildPaletteRoot == null || !_buildPaletteRoot.gameObject.activeInHierarchy)
                return false;

            SquadCommandButton hovered = null;
            RectTransform matchedRt = null;

            for (int i = 0; i < _bpCards.Length; i++)
            {
                var card = _bpCards[i];
                if (card == null || card.BoundCmd == null || !card.Go.activeInHierarchy) continue;
                if (RectTransformUtility.RectangleContainsScreenPoint(card.Rt, screenPos, null))
                {
                    hovered = card.BoundCmd;
                    matchedRt = card.Rt;
                    break;
                }
            }

            if (hovered == null && _bpHoveredCmd != null && _bpHoveredAnchor != null && _bpHoveredAnchor.gameObject.activeInHierarchy)
            {
                if (RectTransformUtility.RectangleContainsScreenPoint(_bpHoveredAnchor, screenPos, null))
                {
                    hovered = _bpHoveredCmd;
                    matchedRt = _bpHoveredAnchor;
                }
            }

            if (hovered == null) return false;

            string title = SquadBuildPaletteRules.ResolveDisplayTitle(hovered.Label);
            string body = hovered.Tooltip ?? string.Empty;
            if (!string.IsNullOrEmpty(title) && body.StartsWith(title + "\n", StringComparison.Ordinal))
                body = body.Substring(title.Length + 1);

            tip = "<b>" + title + "</b>"
                + (string.IsNullOrEmpty(hovered.Hotkey) ? "" : " [" + hovered.Hotkey + "]")
                + (string.IsNullOrEmpty(hovered.CostText) ? "" : "\n<color=#58D8FF>" + hovered.CostText + "</color>")
                + (string.IsNullOrEmpty(body) ? "" : "\n" + body);
            tipIcon = hovered.Icon != null ? hovered.Icon : LoadCommandIconCached(hovered.IconKey);
            anchorRt = matchedRt;
            return true;
        }
    }
}
