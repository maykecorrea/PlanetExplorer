using PlanetDiscover.Core;
using PlanetDiscover.Presentation.Party;
using PlanetDiscover.Presentation.UI;
using UnityEngine;
using UnityEngine.UI;

namespace PlanetDiscover.Presentation
{
    /// <summary>
    /// Moldura, cabecalho, controles, viagem rapida, legenda com icones PNG reais,
    /// rosa dos ventos e barra de escala metrica no padrao visual AAA do HUD
    /// (obsidiana profunda + ouro escovado envelhecido + filigrana sutil verde-agua).
    /// </summary>
    public sealed partial class KharDunHudMinimap
    {
        private static readonly int[] ScaleBarStepsMeters = { 5, 10, 20, 25, 40, 50, 100, 200 };

        private int _lastScaleMeters = -1;
        private float _lastMissionBarWidth = -1f;
        private Text[] _legendLabels;
        private Image[] _legendIcons;
        private float _legendBuiltForLang = -1f;
        private float _hintBuiltForLang = -1f;
        private Sprite _goldWellRimSprite;

        private void BuildAaaFrameAndHeader()
        {
            if (_root == null) return;

            var glassTr = _root.Find("Glass");
            var glassImg = glassTr != null ? glassTr.GetComponent<Image>() : null;
            if (glassImg != null)
            {
                var backingSp = KharDunMapVisualAssets.ModalCleanBacking;
                if (backingSp != null)
                {
                    glassImg.sprite = backingSp;
                    glassImg.type = Image.Type.Sliced;
                    glassImg.pixelsPerUnitMultiplier = 2.0f;
                    glassImg.fillCenter = true;
                    glassImg.color = Color.white;
                }
                else
                {
                    glassImg.sprite = null;
                    glassImg.type = Image.Type.Simple;
                    glassImg.color = KharDunMapVisualAssets.ObsidianFill;
                }
                glassImg.raycastTarget = false;
                HudRightRailStyle.Stretch(glassImg, -3f);
            }

            if (_glow != null)
            {
                _glow.color = new Color(0.965f, 0.816f, 0.447f, 0.14f);
                _glow.raycastTarget = false;
                HudRightRailStyle.Stretch(_glow, -8f);
            }

            var frameSp = KharDunMapVisualAssets.FrameChroniclesTracker;
            _frameImg = HudRightRailStyle.AddImage(_root, "AaaGoldFrame", frameSp, Color.white, sliced: true);
            _frameImg.raycastTarget = false;
            if (frameSp != null)
            {
                _frameImg.type = Image.Type.Sliced;
                _frameImg.pixelsPerUnitMultiplier = 2.0f;
                _frameImg.fillCenter = false;
                _frameImg.enabled = true;
            }
            else
            {
                _frameImg.enabled = false;
            }
            HudRightRailStyle.Stretch(_frameImg, -8f);

            var headerSp = KharDunMapVisualAssets.HeaderChroniclesBar;
            _headerBarImg = HudRightRailStyle.AddImage(_root, "AaaHeaderBar", headerSp, Color.white, sliced: true);
            _headerBarImg.raycastTarget = false;
            if (headerSp != null)
            {
                _headerBarImg.type = Image.Type.Sliced;
                _headerBarImg.pixelsPerUnitMultiplier = 2.2f;
                _headerBarImg.fillCenter = true;
            }
            else
            {
                _headerBarImg.type = Image.Type.Simple;
                _headerBarImg.color = KharDunMapVisualAssets.ObsidianSoft;
            }
            var hbrt = (RectTransform)_headerBarImg.transform;
            hbrt.anchorMin = new Vector2(0f, 1f);
            hbrt.anchorMax = new Vector2(1f, 1f);
            hbrt.pivot = new Vector2(0.5f, 1f);
            hbrt.offsetMin = new Vector2(6f, -(HudRightRailStyle.PadS + HudRightRailStyle.MinimapHeaderHeight + 4f));
            hbrt.offsetMax = new Vector2(-6f, -4f);

            var crestSp = KharDunMapVisualAssets.CrestEmblem;
            _headerCrestImg = HudRightRailStyle.AddImage(
                _root,
                "AaaHeaderCrest",
                crestSp,
                new Color(1f, 0.96f, 0.84f, 0.95f),
                sliced: false);
            _headerCrestImg.preserveAspect = true;
            _headerCrestImg.raycastTarget = false;
            HudRightRailStyle.Place(
                _headerCrestImg,
                new Vector2(0f, 1f),
                new Vector2(0f, 1f),
                new Vector2(0f, 0.5f),
                new Vector2(16f, -(HudRightRailStyle.PadS + ExpandedHeaderHeight * 0.5f)),
                new Vector2(26f, 26f));
            _headerCrestImg.enabled = crestSp != null;
            _headerCrestImg.gameObject.SetActive(false);

            if (_zone != null)
            {
                _zone.font = PartyUiKit.TitleFont != null ? PartyUiKit.TitleFont : _font;
                // Cinzel Decorative Bold ja e nativamente negrito; aplicar Bold distorce o glifo.
                _zone.fontStyle = FontStyle.Normal;
                _zone.color = KharDunMapVisualAssets.GoldText;
                _zone.alignment = TextAnchor.MiddleLeft;
                _zone.horizontalOverflow = HorizontalWrapMode.Wrap;
                _zone.verticalOverflow = VerticalWrapMode.Truncate;
                _zone.resizeTextForBestFit = true;
                _zone.resizeTextMinSize = 9;
                _zone.resizeTextMaxSize = 12;
                EnsureOutlineAndShadow(
                    _zone,
                    new Color(0.012f, 0.016f, 0.032f, 0.94f),
                    new Vector2(1.1f, -1.1f),
                    new Color(0f, 0f, 0f, 0.92f),
                    new Vector2(1f, -2f));
            }

            if (_keyNCap == null && _root != null)
            {
                var foundKey = _root.Find("KeyN") as RectTransform;
                if (foundKey != null) _keyNCap = foundKey;
            }
            StyleKeycapAaa(_keyNCap);
            OrderRootChromeLayers();
        }

        private void StyleAaaWellAndControls()
        {
            if (_well != null)
            {
                var wellBg = _well.GetComponent<Image>();
                if (wellBg != null)
                {
                    wellBg.sprite = null;
                    wellBg.type = Image.Type.Simple;
                    wellBg.color = new Color(0.027f, 0.043f, 0.078f, 0.98f);
                }

                var rimTr = _well.Find("WellRim");
                _wellRimImg = rimTr != null ? rimTr.GetComponent<Image>() : null;
                if (_wellRimImg != null)
                {
                    if (_goldWellRimSprite == null)
                    {
                        _goldWellRimSprite = HudRightRailStyle.Rounded(
                            "aaa_gold_well_rim",
                            48,
                            4f,
                            0f,
                            1.2f,
                            new Color(0f, 0f, 0f, 0f),
                            new Color(0f, 0f, 0f, 0f),
                            Color.white,
                            new Color(0f, 0f, 0f, 0f),
                            new Color(0.412f, 0.725f, 0.780f, 0.14f));
                    }
                    _wellRimImg.sprite = _goldWellRimSprite;
                    _wellRimImg.type = Image.Type.Sliced;
                    _wellRimImg.color = new Color(0.839f, 0.690f, 0.361f, 0.56f);
                    _wellRimImg.raycastTarget = false;
                }
            }

            if (_closeBtn != null)
            {
                _closeBtnImg = _closeBtn.GetComponent<Image>();
                var closeText = _closeBtn.GetComponentInChildren<Text>(true);
                var closeSp = KharDunMapVisualAssets.CloseButtonX;
                var btn = _closeBtn.GetComponent<Button>();

                if (_closeBtnImg != null && closeSp != null)
                {
                    _closeBtnImg.sprite = closeSp;
                    _closeBtnImg.type = Image.Type.Simple;
                    _closeBtnImg.preserveAspect = true;
                    _closeBtnImg.color = Color.white;
                    _closeBtn.sizeDelta = new Vector2(28f, 28f);
                    if (closeText != null) closeText.gameObject.SetActive(false);
                }
                else
                {
                    if (_closeBtnImg != null)
                    {
                        var fallbackSp = KharDunMapVisualAssets.ButtonSlatePlate != null
                            ? KharDunMapVisualAssets.ButtonSlatePlate
                            : KharDunMapVisualAssets.RoundedPillBackdrop();
                        _closeBtnImg.sprite = fallbackSp;
                        _closeBtnImg.type = fallbackSp != null ? Image.Type.Sliced : Image.Type.Simple;
                        _closeBtnImg.pixelsPerUnitMultiplier = 3.2f;
                        _closeBtnImg.color = Color.white;
                    }
                    if (closeText != null)
                    {
                        closeText.gameObject.SetActive(true);
                        closeText.color = KharDunMapVisualAssets.GoldText;
                        closeText.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                    }
                }

                if (btn != null)
                {
                    var cb = btn.colors;
                    cb.normalColor = Color.white;
                    cb.highlightedColor = new Color(1.14f, 1.04f, 0.86f, 1f);
                    cb.pressedColor = new Color(0.80f, 0.68f, 0.44f, 1f);
                    cb.selectedColor = Color.white;
                    btn.colors = cb;
                }
            }

            if (_zoomHost != null)
            {
                StyleZoomButton(_zoomHost.Find("ZoomOut") as RectTransform, isGold: false, ppuMult: 3.8f);
                StyleZoomButton(_zoomHost.Find("ZoomIn") as RectTransform, isGold: false, ppuMult: 3.8f);
                StyleZoomButton(_recenterBtn, isGold: true, ppuMult: 3.2f);
            }

            if (_zoomLabel != null)
            {
                _zoomLabel.color = KharDunMapVisualAssets.GoldText;
                _zoomLabel.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                EnsureOutlineAndShadow(
                    _zoomLabel,
                    new Color(0.012f, 0.016f, 0.032f, 0.92f),
                    new Vector2(1f, -1f),
                    new Color(0f, 0f, 0f, 0.85f),
                    new Vector2(1f, -1f));
            }

            if (_missionBar != null)
            {
                var pillSp = KharDunMapVisualAssets.PillBadge != null
                    ? KharDunMapVisualAssets.PillBadge
                    : KharDunMapVisualAssets.RoundedPillBackdrop();
                if (pillSp != null)
                {
                    _missionBar.sprite = pillSp;
                    _missionBar.type = Image.Type.Sliced;
                    _missionBar.pixelsPerUnitMultiplier = 2.2f;
                    _missionBar.color = new Color(1f, 1f, 1f, 0.97f);
                }
                else
                {
                    _missionBar.sprite = null;
                    _missionBar.type = Image.Type.Simple;
                    _missionBar.color = KharDunMapVisualAssets.ObsidianFill;
                }
                _missionBar.raycastTarget = false;

                var starSp = KharDunMapVisualAssets.QuestStarIcon;
                var existingStar = _missionBar.transform.Find("AaaMissionStar");
                if (existingStar != null)
                {
                    _missionStarIcon = existingStar.GetComponent<Image>();
                }
                else
                {
                    _missionStarIcon = HudRightRailStyle.AddImage(
                        _missionBar.transform,
                        "AaaMissionStar",
                        starSp,
                        KharDunMapVisualAssets.GoldBright,
                        sliced: false);
                }
                if (_missionStarIcon != null)
                {
                    _missionStarIcon.sprite = starSp;
                    _missionStarIcon.preserveAspect = true;
                    _missionStarIcon.raycastTarget = false;
                    _missionStarIcon.enabled = starSp != null;
                    HudRightRailStyle.Place(
                        _missionStarIcon,
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(0f, 0.5f),
                        new Vector2(10f, 0f),
                        new Vector2(14f, 14f));
                }

                if (_missionBarText != null)
                {
                    _missionBarText.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                    _missionBarText.color = KharDunMapVisualAssets.GoldText;
                    EnsureOutlineAndShadow(
                        _missionBarText,
                        new Color(0.012f, 0.016f, 0.032f, 0.94f),
                        new Vector2(1f, -1f),
                        new Color(0f, 0f, 0f, 0.88f),
                        new Vector2(1f, -1f));
                }
            }

            if (_hint != null)
            {
                _hint.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                _hint.fontStyle = FontStyle.Normal;
                _hint.color = new Color(0.624f, 0.706f, 0.800f, 0.90f);
                _hint.horizontalOverflow = HorizontalWrapMode.Wrap;
                _hint.verticalOverflow = VerticalWrapMode.Overflow;
                _hint.resizeTextForBestFit = true;
                _hint.resizeTextMinSize = 8;
                _hint.resizeTextMaxSize = 11;
                var sh = _hint.GetComponent<Shadow>();
                if (sh != null)
                {
                    sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                    sh.effectDistance = new Vector2(1f, -1f);
                }
            }

            if (_northTag != null)
            {
                var northText = _northTag.GetComponent<Text>();
                if (northText != null)
                {
                    northText.font = PartyUiKit.TitleFont != null ? PartyUiKit.TitleFont : _font;
                    northText.fontStyle = FontStyle.Normal;
                    northText.color = KharDunMapVisualAssets.GoldBright;
                    EnsureOutlineAndShadow(
                        northText,
                        new Color(0.012f, 0.016f, 0.032f, 0.96f),
                        new Vector2(1f, -1f),
                        new Color(0f, 0f, 0f, 0.90f),
                        new Vector2(1f, -1f));
                }
            }
        }

        private void BuildAaaFastTravelPanel()
        {
            if (_fastTravelHost == null) return;

            var backingSp = KharDunMapVisualAssets.ModalCleanBacking;
            _fastTravelPanelBg = HudRightRailStyle.AddImage(
                _fastTravelHost,
                "AaaPanelBg",
                backingSp,
                backingSp != null ? new Color(1f, 1f, 1f, 0.97f) : KharDunMapVisualAssets.ObsidianFill,
                sliced: backingSp != null);
            _fastTravelPanelBg.raycastTarget = true;
            if (backingSp != null)
            {
                _fastTravelPanelBg.type = Image.Type.Sliced;
                _fastTravelPanelBg.pixelsPerUnitMultiplier = 2.6f;
                _fastTravelPanelBg.fillCenter = true;
            }
            HudRightRailStyle.Stretch(_fastTravelPanelBg, 0f);
            _fastTravelPanelBg.transform.SetAsFirstSibling();

            var lineSp = KharDunMapVisualAssets.SubtleLineSprite();
            var divLine = HudRightRailStyle.AddImage(
                _fastTravelPanelBg.transform,
                "AaaHeaderDivider",
                lineSp,
                new Color(KharDunMapVisualAssets.GoldBorder.r, KharDunMapVisualAssets.GoldBorder.g, KharDunMapVisualAssets.GoldBorder.b, 0.34f),
                sliced: lineSp != null);
            divLine.raycastTarget = false;
            var dlRt = (RectTransform)divLine.transform;
            dlRt.anchorMin = new Vector2(0f, 1f);
            dlRt.anchorMax = new Vector2(1f, 1f);
            dlRt.pivot = new Vector2(0.5f, 1f);
            dlRt.offsetMin = new Vector2(12f, -29f);
            dlRt.offsetMax = new Vector2(-12f, -28f);

            var wpSp = KharDunMapVisualAssets.WaypointIcon;
            if (wpSp != null)
            {
                var hdrIcon = HudRightRailStyle.AddImage(
                    _fastTravelHost,
                    "AaaHeaderIcon",
                    wpSp,
                    Color.white,
                    sliced: false);
                hdrIcon.preserveAspect = true;
                hdrIcon.raycastTarget = false;
                HudRightRailStyle.Place(
                    hdrIcon,
                    new Vector2(0f, 1f),
                    new Vector2(0f, 1f),
                    new Vector2(0f, 0.5f),
                    new Vector2(12f, -19f),
                    new Vector2(14f, 14f));
            }

            if (_fastTravelHeader != null)
            {
                _fastTravelHeader.font = PartyUiKit.TitleFont != null ? PartyUiKit.TitleFont : _font;
                _fastTravelHeader.fontStyle = FontStyle.Normal;
                _fastTravelHeader.fontSize = 11;
                _fastTravelHeader.color = KharDunMapVisualAssets.GoldText;
                _fastTravelHeader.alignment = TextAnchor.MiddleLeft;
                _fastTravelHeader.horizontalOverflow = HorizontalWrapMode.Overflow;
                _fastTravelHeader.verticalOverflow = VerticalWrapMode.Truncate;
                var hdrRt = (RectTransform)_fastTravelHeader.transform;
                hdrRt.anchorMin = hdrRt.anchorMax = new Vector2(0f, 1f);
                hdrRt.pivot = new Vector2(0f, 1f);
                float headerX = wpSp != null ? 30f : 12f;
                hdrRt.anchoredPosition = new Vector2(headerX, -11f);
                hdrRt.sizeDelta = new Vector2(228f - headerX - 12f, 16f);
                EnsureOutlineAndShadow(
                    _fastTravelHeader,
                    new Color(0.012f, 0.016f, 0.032f, 0.94f),
                    new Vector2(1f, -1f),
                    new Color(0f, 0f, 0f, 0.90f),
                    new Vector2(1f, -1.5f));
            }
        }

        private void StyleAaaFastTravelChip(FastTravelChipRef chip)
        {
            if (chip == null || chip.Root == null) return;

            const float rowW = 206f;
            const float rowH = 28f;
            chip.Root.sizeDelta = new Vector2(rowW, rowH);

            var bg = chip.Root.GetComponent<Image>();
            var rowSp = KharDunMapVisualAssets.WaypointRowIdle != null
                ? KharDunMapVisualAssets.WaypointRowIdle
                : KharDunMapVisualAssets.RoundedPillBackdrop();

            // Fundo solido no pai (raycastTarget/targetGraphic) e moldura vazada acima como irmao 0,
            // pois filhos uGUI sempre desenham sobre o Image do pai.
            // Cor base levemente mais clara multiplicada por Button.colors resulta em obsidiana
            // rgba(0.055,0.082,0.132,0.94) no repouso e brilho dourado visivel no hover.
            if (bg != null)
            {
                bg.sprite = null;
                bg.type = Image.Type.Simple;
                bg.color = new Color(0.22f, 0.24f, 0.28f, 0.96f);
                bg.raycastTarget = true;
            }

            if (chip.Button != null)
            {
                chip.Button.targetGraphic = bg;
                var cb = chip.Button.colors;
                cb.normalColor = new Color(0.25f, 0.34f, 0.47f, 0.98f);
                cb.highlightedColor = new Color(0.96f, 0.82f, 0.45f, 1f);
                cb.pressedColor = new Color(0.84f, 0.64f, 0.28f, 1f);
                cb.selectedColor = new Color(0.68f, 0.62f, 0.48f, 1f);
                chip.Button.colors = cb;
            }

            var borderTr = chip.Root.Find("AaaChipBorder");
            Image borderImg = borderTr != null ? borderTr.GetComponent<Image>() : null;
            if (borderImg == null)
            {
                borderImg = HudRightRailStyle.AddImage(
                    chip.Root,
                    "AaaChipBorder",
                    rowSp,
                    new Color(0.94f, 0.90f, 0.80f, 0.96f),
                    sliced: rowSp != null);
            }
            if (borderImg != null)
            {
                borderImg.sprite = rowSp;
                borderImg.type = rowSp != null ? Image.Type.Sliced : Image.Type.Simple;
                borderImg.pixelsPerUnitMultiplier = 2.8f;
                borderImg.fillCenter = false;
                borderImg.color = new Color(0.94f, 0.90f, 0.80f, 0.96f);
                borderImg.raycastTarget = false;
                borderImg.enabled = rowSp != null;
                HudRightRailStyle.Stretch(borderImg, -1f);
                borderImg.transform.SetAsFirstSibling();
            }

            var wpSp = KharDunMapVisualAssets.WaypointIcon;
            var existingIcon = chip.Root.Find("AaaRowIcon");
            if (wpSp != null && existingIcon == null)
            {
                var rowIcon = HudRightRailStyle.AddImage(
                    chip.Root,
                    "AaaRowIcon",
                    wpSp,
                    Color.white,
                    sliced: false);
                rowIcon.preserveAspect = true;
                rowIcon.raycastTarget = false;
                HudRightRailStyle.Place(
                    rowIcon,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(8f, 0f),
                    new Vector2(14f, 14f));
            }

            if (chip.Label != null)
            {
                chip.Label.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                chip.Label.fontStyle = FontStyle.Normal;
                chip.Label.color = KharDunMapVisualAssets.SlateText;
                chip.Label.resizeTextForBestFit = true;
                chip.Label.resizeTextMinSize = 9;
                chip.Label.resizeTextMaxSize = 11;
                chip.Label.fontSize = 11;
                var lrt = (RectTransform)chip.Label.transform;
                lrt.anchorMin = Vector2.zero;
                lrt.anchorMax = Vector2.one;
                lrt.offsetMin = new Vector2(wpSp != null ? 27f : 10f, 1f);
                lrt.offsetMax = new Vector2(-8f, -1f);
                EnsureOutlineAndShadow(
                    chip.Label,
                    new Color(0.012f, 0.016f, 0.032f, 0.92f),
                    new Vector2(1f, -1f),
                    new Color(0f, 0f, 0f, 0.85f),
                    new Vector2(1f, -1f));
                chip.Label.transform.SetAsLastSibling();
            }
        }

        private void UpdateAaaFastTravelCard(bool expanded, int used)
        {
            if (_fastTravelHost == null || !expanded || used <= 0) return;

            const float panelW = 228f;
            const float pad = 11f;
            const float rowH = 28f;
            const float rowStep = 32f;
            const float rowsTop = 34f;

            for (int i = 0; i < used && i < _fastTravelChips.Count; i++)
            {
                var chip = _fastTravelChips[i];
                if (chip == null || chip.Root == null) continue;
                chip.Root.anchoredPosition = new Vector2(pad, -rowsTop - i * rowStep);
                chip.Root.sizeDelta = new Vector2(panelW - pad * 2f, rowH);
            }

            float panelH = rowsTop + (used - 1) * rowStep + rowH + pad;
            _fastTravelHost.sizeDelta = new Vector2(panelW, panelH);
            _fastTravelHost.anchoredPosition = new Vector2(14f, _hasActiveMission ? -50f : -14f);
            if (_fastTravelPanelBg != null) _fastTravelPanelBg.transform.SetAsFirstSibling();
            _fastTravelHost.SetAsLastSibling();
        }

        private void BuildAaaFooterLegend()
        {
            if (_root == null) return;

            var hostGo = new GameObject("AaaLegendRow", typeof(RectTransform));
            hostGo.transform.SetParent(_root, false);
            _legendRowHost = (RectTransform)hostGo.transform;
            _legendRowHost.anchorMin = new Vector2(0f, 0f);
            _legendRowHost.anchorMax = new Vector2(0.58f, 0f);
            _legendRowHost.pivot = new Vector2(0f, 0f);
            _legendRowHost.offsetMin = new Vector2(28f, 15f);
            _legendRowHost.offsetMax = new Vector2(0f, 37f);

            const int count = 8;
            _legendIcons = new Image[count];
            _legendLabels = new Text[count];

            Sprite[] sprites =
            {
                KharDunMapVisualAssets.EnemyIcon != null ? KharDunMapVisualAssets.EnemyIcon : HudRightRailStyle.GlowDot,
                KharDunMapVisualAssets.BossSkullIcon != null ? KharDunMapVisualAssets.BossSkullIcon : HudRightRailStyle.GlowDiamond,
                KharDunMapVisualAssets.ChestIcon != null ? KharDunMapVisualAssets.ChestIcon : HudRightRailStyle.GlowDiamond,
                KharDunMapVisualAssets.ExitPortalIcon != null ? KharDunMapVisualAssets.ExitPortalIcon : HudRightRailStyle.GlowDiamond,
                KharDunMapVisualAssets.BaseCrestIcon != null ? KharDunMapVisualAssets.BaseCrestIcon : HudRightRailStyle.GlowDiamond,
                KharDunMapVisualAssets.QuestStarIcon != null ? KharDunMapVisualAssets.QuestStarIcon : HudRightRailStyle.GlowDiamond,
                KharDunMapVisualAssets.AllyIcon != null ? KharDunMapVisualAssets.AllyIcon : HudRightRailStyle.GlowDot,
                HudRightRailStyle.GoldenCrystalIcon
            };
            Color[] fallbackTints =
            {
                new Color(1f, 0.30f, 0.32f, 1f),
                KharDunMapVisualAssets.CrimsonBoss,
                new Color(1f, 0.82f, 0.30f, 1f),
                new Color(0.60f, 0.50f, 1f, 1f),
                new Color(0.24f, 0.96f, 0.58f, 1f),
                KharDunMapVisualAssets.GoldBright,
                new Color(0.40f, 0.70f, 1f, 1f),
                Color.white
            };
            bool[] hasPainted =
            {
                KharDunMapVisualAssets.EnemyIcon != null,
                KharDunMapVisualAssets.BossSkullIcon != null,
                KharDunMapVisualAssets.ChestIcon != null,
                KharDunMapVisualAssets.ExitPortalIcon != null,
                KharDunMapVisualAssets.BaseCrestIcon != null,
                KharDunMapVisualAssets.QuestStarIcon != null,
                KharDunMapVisualAssets.AllyIcon != null,
                true
            };

            Font bodyFont = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
            for (int i = 0; i < count; i++)
            {
                var icon = HudRightRailStyle.AddImage(
                    _legendRowHost,
                    "LegIcon_" + i,
                    sprites[i],
                    hasPainted[i] ? Color.white : fallbackTints[i],
                    sliced: false);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                HudRightRailStyle.Place(
                    icon,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    Vector2.zero,
                    new Vector2(14f, 14f));
                _legendIcons[i] = icon;

                Color textColor = i == 7
                    ? KharDunMapVisualAssets.GoldText
                    : new Color(0.847f, 0.894f, 0.941f, 0.96f);
                var lbl = HudRightRailStyle.AddText(
                    _legendRowHost,
                    "LegLbl_" + i,
                    bodyFont,
                    "",
                    11,
                    textColor,
                    TextAnchor.MiddleLeft,
                    FontStyle.Normal);
                lbl.horizontalOverflow = HorizontalWrapMode.Overflow;
                lbl.verticalOverflow = VerticalWrapMode.Overflow;
                lbl.raycastTarget = false;
                HudRightRailStyle.Place(
                    lbl,
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    new Vector2(0f, 0.5f),
                    Vector2.zero,
                    new Vector2(64f, 18f));
                _legendLabels[i] = lbl;
            }

            RefreshLegendLabelsAndPositions();
            _legendRowHost.gameObject.SetActive(false);
        }

        private void BuildAaaCompassAndScaleBar()
        {
            if (_well == null) return;

            var compassGo = new GameObject("AaaCompass", typeof(RectTransform));
            compassGo.transform.SetParent(_well, false);
            _compassHost = (RectTransform)compassGo.transform;
            _compassHost.anchorMin = _compassHost.anchorMax = new Vector2(1f, 1f);
            _compassHost.pivot = new Vector2(1f, 1f);
            _compassHost.anchoredPosition = new Vector2(-18f, -18f);
            _compassHost.sizeDelta = new Vector2(68f, 68f);

            var halo = HudRightRailStyle.AddImage(
                _compassHost,
                "Backdrop",
                HudRightRailStyle.GlowDot,
                new Color(0.020f, 0.035f, 0.070f, 0.58f),
                sliced: false);
            halo.raycastTarget = false;
            HudRightRailStyle.Stretch(halo, -6f);

            var roseSp = KharDunMapVisualAssets.CompassRose;
            _compassRoseImg = HudRightRailStyle.AddImage(
                _compassHost,
                "Rose",
                roseSp,
                new Color(1f, 0.96f, 0.86f, 0.95f),
                sliced: false);
            _compassRoseImg.preserveAspect = true;
            _compassRoseImg.raycastTarget = false;
            _compassRoseImg.enabled = roseSp != null;
            HudRightRailStyle.Stretch(_compassRoseImg, 7f);

            Font titleFont = PartyUiKit.TitleFont != null ? PartyUiKit.TitleFont : _font;
            AddCardinalLabel(_compassHost, "N", "N", new Vector2(0f, 30f), 11, KharDunMapVisualAssets.GoldBright, titleFont);
            AddCardinalLabel(_compassHost, "L", "L", new Vector2(30f, 0f), 9, KharDunMapVisualAssets.GoldText, titleFont);
            AddCardinalLabel(_compassHost, "S", "S", new Vector2(0f, -30f), 9, KharDunMapVisualAssets.GoldText, titleFont);
            AddCardinalLabel(_compassHost, "O", "O", new Vector2(-30f, 0f), 9, KharDunMapVisualAssets.GoldText, titleFont);
            _compassHost.gameObject.SetActive(false);

            var scaleGo = new GameObject("AaaScaleBar", typeof(RectTransform));
            scaleGo.transform.SetParent(_well, false);
            _scaleBarHost = (RectTransform)scaleGo.transform;
            _scaleBarHost.anchorMin = _scaleBarHost.anchorMax = new Vector2(0f, 0f);
            _scaleBarHost.pivot = new Vector2(0f, 0f);
            _scaleBarHost.anchoredPosition = new Vector2(16f, 14f);
            _scaleBarHost.sizeDelta = new Vector2(160f, 28f);

            var lineSp = KharDunMapVisualAssets.SubtleLineSprite();
            var bgPlate = HudRightRailStyle.AddImage(
                _scaleBarHost,
                "Backdrop",
                KharDunMapVisualAssets.RoundedPillBackdrop(),
                new Color(0.027f, 0.043f, 0.078f, 0.56f),
                sliced: KharDunMapVisualAssets.RoundedPillBackdrop() != null);
            bgPlate.raycastTarget = false;
            HudRightRailStyle.Stretch(bgPlate, 0f);

            var barImg = HudRightRailStyle.AddImage(
                _scaleBarHost,
                "Line",
                lineSp,
                KharDunMapVisualAssets.GoldBorder,
                sliced: lineSp != null);
            barImg.raycastTarget = false;
            _scaleBarLine = HudRightRailStyle.Place(
                barImg,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0.5f),
                new Vector2(10f, 8f),
                new Vector2(100f, 2f));

            AddScaleTick(_scaleBarLine, "TickL", new Vector2(0f, 0.5f), new Vector2(2f, 7f), KharDunMapVisualAssets.GoldBright, lineSp);
            AddScaleTick(_scaleBarLine, "TickMid", new Vector2(0.5f, 0.5f), new Vector2(1f, 5f), KharDunMapVisualAssets.GoldBorder, lineSp);
            AddScaleTick(_scaleBarLine, "TickR", new Vector2(1f, 0.5f), new Vector2(2f, 7f), KharDunMapVisualAssets.GoldBright, lineSp);

            _scaleBarLabel = HudRightRailStyle.AddText(
                _scaleBarHost,
                "Label",
                PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font,
                "20m",
                10,
                KharDunMapVisualAssets.GoldText,
                TextAnchor.LowerCenter,
                FontStyle.Normal);
            _scaleBarLabel.raycastTarget = false;
            HudRightRailStyle.Place(
                _scaleBarLabel,
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(0f, 0f),
                new Vector2(10f, 11f),
                new Vector2(100f, 14f));
            EnsureOutlineAndShadow(
                _scaleBarLabel,
                new Color(0.012f, 0.016f, 0.032f, 0.94f),
                new Vector2(1f, -1f),
                new Color(0f, 0f, 0f, 0.86f),
                new Vector2(1f, -1f));

            _lastScaleMeters = -1;
            _scaleBarHost.gameObject.SetActive(false);
            BuildAaaEnemyLevelBadge();
        }

        private void ApplyAaaChromeMode(bool expanded)
        {
            if (_keyNCap != null)
                _keyNCap.gameObject.SetActive(!expanded);

            float header = expanded ? ExpandedHeaderHeight : HudRightRailStyle.MinimapHeaderHeight;
            float footer = expanded ? ExpandedFooterHeight : 0f;

            if (_well != null)
            {
                _well.offsetMin = new Vector2(expanded ? 12f : 10f, (expanded ? 12f : 10f) + footer);
                _well.offsetMax = new Vector2(expanded ? -12f : -10f, -(8f + header + (expanded ? 10f : 6f)));
            }

            if (_frameImg != null && _frameImg.sprite != null)
                _frameImg.pixelsPerUnitMultiplier = expanded ? 1.75f : 2.3f;

            if (_headerBarImg != null)
            {
                var hbrt = (RectTransform)_headerBarImg.transform;
                hbrt.anchorMin = new Vector2(0f, 1f);
                hbrt.anchorMax = new Vector2(1f, 1f);
                hbrt.pivot = new Vector2(0.5f, 1f);
                hbrt.offsetMin = new Vector2(expanded ? 8f : 6f, -(8f + header + (expanded ? 8f : 4f)));
                hbrt.offsetMax = new Vector2(expanded ? -8f : -6f, expanded ? -12f : -4f);
                if (_headerBarImg.sprite != null)
                {
                    _headerBarImg.pixelsPerUnitMultiplier = expanded ? 3.2f : 2.6f;
                    _headerBarImg.color = expanded ? Color.white : new Color(0.92f, 0.90f, 0.86f, 0.96f);
                }
            }

            bool showCrest = expanded && _headerCrestImg != null && _headerCrestImg.sprite != null;
            if (_headerCrestImg != null)
            {
                _headerCrestImg.gameObject.SetActive(showCrest);
                if (showCrest)
                {
                    var crt = (RectTransform)_headerCrestImg.transform;
                    crt.anchoredPosition = new Vector2(18f, -29f);
                    crt.sizeDelta = new Vector2(24f, 24f);
                }
            }

            if (_zone != null)
            {
                var zrt = (RectTransform)_zone.transform;
                zrt.offsetMin = new Vector2(showCrest ? 46f : (expanded ? 22f : 14f), expanded ? -41f : -(8f + header));
                zrt.offsetMax = new Vector2(expanded ? -62f : -34f, expanded ? -21f : -6f);
                _zone.fontSize = expanded ? 16 : 11;
                _zone.resizeTextMinSize = expanded ? 11 : 9;
                _zone.resizeTextMaxSize = expanded ? 16 : 12;
            }

            if (_closeBtn != null)
            {
                bool hasCloseArt = _closeBtnImg != null && _closeBtnImg.sprite == KharDunMapVisualAssets.CloseButtonX && KharDunMapVisualAssets.CloseButtonX != null;
                _closeBtn.anchoredPosition = new Vector2(-14f, -10f);
                _closeBtn.sizeDelta = hasCloseArt ? new Vector2(28f, 28f) : new Vector2(26f, 22f);
            }

            if (_compassHost != null) _compassHost.gameObject.SetActive(expanded);
            if (_scaleBarHost != null) _scaleBarHost.gameObject.SetActive(expanded);
            if (_legendRowHost != null)
            {
                _legendRowHost.offsetMin = new Vector2(expanded ? 28f : 16f, expanded ? 15f : 4f);
                _legendRowHost.offsetMax = new Vector2(0f, expanded ? 37f : ExpandedFooterHeight - 2f);
                _legendRowHost.gameObject.SetActive(expanded);
                if (expanded) RefreshLegendLabelsAndPositions();
            }

            if (_hint != null)
            {
                var hrt = (RectTransform)_hint.transform;
                hrt.anchorMin = new Vector2(0.58f, 0f);
                hrt.anchorMax = new Vector2(1f, 0f);
                hrt.offsetMin = new Vector2(0f, expanded ? 15f : 6f);
                hrt.offsetMax = new Vector2(expanded ? -28f : -18f, expanded ? 37f : ExpandedFooterHeight - 6f);
                if (expanded) RefreshExpandedHintText();
            }

            if (expanded && _legendRowHost != null)
            {
                if (_legend != null) _legend.gameObject.SetActive(false);
                if (_collectorLegendHost != null) _collectorLegendHost.gameObject.SetActive(false);
            }

            if (expanded && _northTag != null)
                _northTag.gameObject.SetActive(false);

            ApplyMissionBarMode(expanded);

            if (_zoomHost != null)
                _zoomHost.anchoredPosition = expanded ? new Vector2(-14f, 14f) : new Vector2(-6f, 6f);

            ApplyAaaEnemyLevelBadgeMode(expanded);
            OrderRootChromeLayers();
        }

        private void RefreshExpandedHintText()
        {
            if (_hint == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            float langKey = (float)(int)lang;
            if (Mathf.Approximately(_hintBuiltForLang, langKey)) return;
            _hintBuiltForLang = langKey;
            _hint.text = ResolveExpandedHintText();
        }

        private void UpdateAaaChromeTick(float tNow, float pxPerCell, float tileSize, float yaw, bool expanded)
        {
            if (_glow != null)
            {
                float breath = 0.5f + 0.5f * Mathf.Sin(tNow * 1.45f);
                _glow.color = new Color(0.965f, 0.816f, 0.447f, Mathf.Lerp(0.08f, 0.15f, breath));
            }

            if (expanded)
                RefreshExpandedHintText();

            if (expanded && _northTag != null && _northTag.gameObject.activeSelf)
                _northTag.gameObject.SetActive(false);

            if (expanded && _compassRoseImg != null)
                _compassRoseImg.rectTransform.localEulerAngles = new Vector3(0f, 0f, -yaw);

            if (expanded && _missionBar != null && _missionBar.gameObject.activeSelf)
            {
                float targetW = ComputeExpandedMissionBarWidth();
                if (Mathf.Abs(targetW - _lastMissionBarWidth) > 2f)
                {
                    _lastMissionBarWidth = targetW;
                    ((RectTransform)_missionBar.transform).sizeDelta = new Vector2(targetW, 32f);
                }
            }

            if (_hasActiveMission && _missionStarIcon != null && _missionStarIcon.enabled)
            {
                float starPulse = 0.5f + 0.5f * Mathf.Sin(tNow * 3.6f);
                _missionStarIcon.rectTransform.localScale = Vector3.one * (0.94f + starPulse * 0.14f);
                _missionStarIcon.color = Color.Lerp(KharDunMapVisualAssets.GoldBright, Color.white, starPulse * 0.35f);
            }

            if (expanded && _scaleBarHost != null && _scaleBarLine != null && _scaleBarLabel != null && pxPerCell > 0.01f && tileSize > 0.01f)
            {
                float pxPerMeter = pxPerCell / tileSize;
                int chosenMeters = ScaleBarStepsMeters[ScaleBarStepsMeters.Length - 1];
                float bestDiff = float.MaxValue;
                for (int i = 0; i < ScaleBarStepsMeters.Length; i++)
                {
                    int candidate = ScaleBarStepsMeters[i];
                    float candidatePx = candidate * pxPerMeter;
                    if (candidatePx >= 80f && candidatePx <= 140f)
                    {
                        chosenMeters = candidate;
                        break;
                    }
                    float diff = Mathf.Abs(candidatePx - 108f);
                    if (diff < bestDiff)
                    {
                        bestDiff = diff;
                        chosenMeters = candidate;
                    }
                }

                float barPx = Mathf.Clamp(chosenMeters * pxPerMeter, 56f, 148f);
                _scaleBarLine.sizeDelta = new Vector2(barPx, 2f);
                _scaleBarHost.sizeDelta = new Vector2(barPx + 20f, 28f);
                ((RectTransform)_scaleBarLabel.transform).sizeDelta = new Vector2(Mathf.Max(48f, barPx), 14f);

                if (chosenMeters != _lastScaleMeters)
                {
                    _lastScaleMeters = chosenMeters;
                    _scaleBarLabel.text = chosenMeters + "m";
                }
            }

            UpdateAaaEnemyLevelBadgeTick(tNow, expanded);
        }

        private void ApplyMissionBarMode(bool expanded)
        {
            if (_missionBar == null) return;
            var mbrt = (RectTransform)_missionBar.transform;
            bool hasStar = _missionStarIcon != null && _missionStarIcon.enabled;

            if (expanded)
            {
                float targetW = ComputeExpandedMissionBarWidth();
                _lastMissionBarWidth = targetW;
                mbrt.anchorMin = new Vector2(0.5f, 1f);
                mbrt.anchorMax = new Vector2(0.5f, 1f);
                mbrt.pivot = new Vector2(0.5f, 1f);
                mbrt.anchoredPosition = new Vector2(0f, -10f);
                mbrt.sizeDelta = new Vector2(targetW, 32f);
                if (_missionBar.sprite != null) _missionBar.pixelsPerUnitMultiplier = 1.6f;

                if (_missionStarIcon != null)
                {
                    var srt = _missionStarIcon.rectTransform;
                    srt.anchoredPosition = new Vector2(14f, 0f);
                    srt.sizeDelta = new Vector2(18f, 18f);
                }

                if (_missionBarText != null)
                {
                    var trt = (RectTransform)_missionBarText.transform;
                    trt.offsetMin = new Vector2(hasStar ? 36f : 14f, 2f);
                    trt.offsetMax = new Vector2(-14f, -2f);
                    _missionBarText.resizeTextMinSize = 11;
                    _missionBarText.resizeTextMaxSize = 15;
                }
            }
            else
            {
                _lastMissionBarWidth = -1f;
                mbrt.anchorMin = new Vector2(0f, 1f);
                mbrt.anchorMax = new Vector2(1f, 1f);
                mbrt.pivot = new Vector2(0.5f, 1f);
                mbrt.offsetMin = new Vector2(4f, -22f);
                mbrt.offsetMax = new Vector2(-4f, -4f);
                if (_missionBar.sprite != null) _missionBar.pixelsPerUnitMultiplier = 2.4f;

                if (_missionStarIcon != null)
                {
                    var srt = _missionStarIcon.rectTransform;
                    srt.anchoredPosition = new Vector2(7f, 0f);
                    srt.sizeDelta = new Vector2(12f, 12f);
                }

                if (_missionBarText != null)
                {
                    var trt = (RectTransform)_missionBarText.transform;
                    trt.offsetMin = new Vector2(hasStar ? 21f : 5f, 1f);
                    trt.offsetMax = new Vector2(-5f, -1f);
                    _missionBarText.resizeTextMinSize = 8;
                    _missionBarText.resizeTextMaxSize = 10;
                }
            }
        }

        private float ComputeExpandedMissionBarWidth()
        {
            if (_root == null || _root.rect.width < 120f) return 540f;
            return Mathf.Clamp(_root.rect.width - 520f, 320f, 540f);
        }

        private void RefreshLegendLabelsAndPositions()
        {
            if (_legendIcons == null || _legendLabels == null) return;
            var lang = GameSettingsManager.CurrentLanguage;
            float langKey = (float)(int)lang;
            if (Mathf.Approximately(_legendBuiltForLang, langKey)) return;
            _legendBuiltForLang = langKey;

            string[] labels =
            {
                LocalizationCatalog.T("Inimigo", "Enemy", lang),
                LocalizationCatalog.T("Chefe", "Boss", lang),
                LocalizationCatalog.T("Baú", "Chest", lang),
                LocalizationCatalog.T("Saída", "Exit", lang),
                LocalizationCatalog.T("Base", "Base", lang),
                LocalizationCatalog.T("Missão", "Quest", lang),
                LocalizationCatalog.T("Aliado", "Ally", lang),
                LocalizationCatalog.T("Coletor", "Collector", lang)
            };

            float x = 0f;
            for (int i = 0; i < _legendLabels.Length; i++)
            {
                var icon = _legendIcons[i];
                var lbl = _legendLabels[i];
                if (icon == null || lbl == null) continue;

                lbl.text = labels[i];
                ((RectTransform)icon.transform).anchoredPosition = new Vector2(x, 0f);
                float labelX = x + 17f;
                float measured = lbl.preferredWidth > 1f ? lbl.preferredWidth + 2f : labels[i].Length * 6.4f + 4f;
                float textW = Mathf.Max(28f, measured);
                var lrt = (RectTransform)lbl.transform;
                lrt.anchoredPosition = new Vector2(labelX, 0f);
                lrt.sizeDelta = new Vector2(textW, 18f);
                x = labelX + textW + 10f;
            }
        }

        private void OrderRootChromeLayers()
        {
            if (_root == null) return;

            var glassTr = _root.Find("Glass");
            if (glassTr != null) glassTr.SetSiblingIndex(0);
            if (_glow != null) _glow.transform.SetSiblingIndex(1);
            if (_well != null) _well.transform.SetSiblingIndex(2);
            if (_headerBarImg != null) _headerBarImg.transform.SetSiblingIndex(3);
            if (_frameImg != null) _frameImg.transform.SetSiblingIndex(4);
            if (_headerCrestImg != null) _headerCrestImg.transform.SetAsLastSibling();
            if (_zone != null) _zone.transform.SetAsLastSibling();
            if (_keyNCap != null) _keyNCap.SetAsLastSibling();
            if (_legendRowHost != null) _legendRowHost.SetAsLastSibling();
            if (_hint != null) _hint.transform.SetAsLastSibling();
            if (_closeBtn != null) _closeBtn.SetAsLastSibling();
            if (_beamHost != null) _beamHost.SetAsLastSibling();
        }

        private void StyleZoomButton(RectTransform btnRt, bool isGold, float ppuMult)
        {
            if (btnRt == null) return;
            var img = btnRt.GetComponent<Image>();
            var btn = btnRt.GetComponent<Button>();
            var txt = btnRt.GetComponentInChildren<Text>(true);

            Sprite plateSp = isGold
                ? KharDunMapVisualAssets.ButtonGoldPlate
                : KharDunMapVisualAssets.ButtonSlatePlate;
            if (plateSp == null) plateSp = KharDunMapVisualAssets.RoundedPillBackdrop();

            if (img != null)
            {
                if (plateSp != null)
                {
                    img.sprite = plateSp;
                    img.type = Image.Type.Sliced;
                    img.pixelsPerUnitMultiplier = ppuMult;
                    img.color = Color.white;
                }
                else
                {
                    img.sprite = null;
                    img.type = Image.Type.Simple;
                    img.color = isGold ? KharDunMapVisualAssets.GoldBorder : KharDunMapVisualAssets.ObsidianSoft;
                }
            }

            if (btn != null)
            {
                var cb = btn.colors;
                cb.normalColor = Color.white;
                cb.highlightedColor = isGold
                    ? new Color(1.08f, 1.04f, 0.90f, 1f)
                    : new Color(1.22f, 1.10f, 0.88f, 1f);
                cb.pressedColor = isGold
                    ? new Color(0.84f, 0.72f, 0.44f, 1f)
                    : new Color(0.78f, 0.70f, 0.56f, 1f);
                cb.selectedColor = Color.white;
                btn.colors = cb;
            }

            if (txt != null)
            {
                txt.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                if (isGold && KharDunMapVisualAssets.ButtonGoldPlate != null)
                {
                    txt.color = KharDunMapVisualAssets.DarkOnGold;
                    var existingOutline = txt.GetComponent<Outline>();
                    if (existingOutline != null) existingOutline.enabled = false;
                    var sh = txt.GetComponent<Shadow>();
                    if (sh != null)
                    {
                        sh.effectColor = new Color(1f, 0.92f, 0.65f, 0.35f);
                        sh.effectDistance = new Vector2(0f, -0.6f);
                    }
                }
                else
                {
                    txt.color = KharDunMapVisualAssets.GoldText;
                    EnsureOutlineAndShadow(
                        txt,
                        new Color(0.012f, 0.016f, 0.032f, 0.94f),
                        new Vector2(1f, -1f),
                        new Color(0f, 0f, 0f, 0.88f),
                        new Vector2(1f, -1f));
                }
            }
        }

        private void StyleKeycapAaa(RectTransform keyRt)
        {
            if (keyRt == null) return;
            var img = keyRt.GetComponent<Image>();
            var pillSp = KharDunMapVisualAssets.RoundedPillBackdrop();
            if (img != null && pillSp != null)
            {
                img.sprite = pillSp;
                img.type = Image.Type.Sliced;
                img.pixelsPerUnitMultiplier = 2.6f;
                img.color = Color.white;
            }
            var txt = keyRt.GetComponentInChildren<Text>(true);
            if (txt != null)
            {
                txt.font = PartyUiKit.BodyFont != null ? PartyUiKit.BodyFont : _font;
                txt.color = KharDunMapVisualAssets.GoldText;
            }
        }

        private static void AddCardinalLabel(Transform parent, string name, string text, Vector2 pos, int fontSize, Color color, Font font)
        {
            var lbl = HudRightRailStyle.AddText(parent, name, font, text, fontSize, color, TextAnchor.MiddleCenter, FontStyle.Normal);
            lbl.raycastTarget = false;
            HudRightRailStyle.Place(lbl, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(16f, 16f));
            EnsureOutlineAndShadow(
                lbl,
                new Color(0.012f, 0.016f, 0.032f, 0.96f),
                new Vector2(1f, -1f),
                new Color(0f, 0f, 0f, 0.90f),
                new Vector2(1f, -1f));
        }

        private static void AddScaleTick(Transform parent, string name, Vector2 anchor, Vector2 size, Color color, Sprite sprite)
        {
            var tick = HudRightRailStyle.AddImage(parent, name, sprite, color, sliced: false);
            tick.raycastTarget = false;
            HudRightRailStyle.Place(tick, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, size);
        }

        private static void EnsureOutlineAndShadow(Text text, Color outlineColor, Vector2 outlineDist, Color shadowColor, Vector2 shadowDist)
        {
            if (text == null) return;
            var outline = text.GetComponent<Outline>();
            if (outline == null) outline = text.gameObject.AddComponent<Outline>();
            outline.enabled = true;
            outline.effectColor = outlineColor;
            outline.effectDistance = outlineDist;

            var shadow = text.GetComponent<Shadow>();
            if (shadow == null) shadow = text.gameObject.AddComponent<Shadow>();
            shadow.enabled = true;
            shadow.effectColor = shadowColor;
            shadow.effectDistance = shadowDist;
        }
    }
}
